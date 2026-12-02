using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace TeachingApp.Infrastructure.Persistence;

public sealed record ScannedMaterial(string RelativePath, string Kind, string Sha256, string? SuggestedLesson, bool NeedsReview);
public sealed record CourseScanResult(IReadOnlyList<ScannedMaterial> Materials, IReadOnlyList<string> Errors);

/// <summary>Read-only discovery; paths are relative to the mapped course directory.</summary>
public sealed partial class CourseScanner
{
    private static readonly HashSet<string> Ignored = new(StringComparer.OrdinalIgnoreCase)
        { ".git", ".svn", ".hg", ".ipynb_checkpoints", "__pycache__", "node_modules", ".venv", "venv", "export", "exports", "dist", "build" };
    private static readonly HashSet<string> NonLessons = new(StringComparer.OrdinalIgnoreCase)
        { "priklady", "příklady", "assets", "asset", "images", "img", "data" };

    public async Task<CourseScanResult> ScanAsync(string root, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        root = Path.GetFullPath(root);
        var files = new List<ScannedMaterial>(); var errors = new List<string>();
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var attrs = File.GetAttributes(root);
            if ((attrs & FileAttributes.Directory) == 0 || (attrs & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Kořen kurzu musí být běžný adresář bez propojení.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { return new(files, new[] { $"{root}: {ex.Message}" }); }
        var pending = new Stack<string>(); pending.Push(root);
        while (pending.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested(); var directory = pending.Pop();
            string[] entries;
            try { entries = Directory.GetFileSystemEntries(directory); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { errors.Add($"{Path.GetRelativePath(root, directory)}: {ex.Message}"); continue; }
            foreach (var path in entries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var relative = Path.GetRelativePath(root, path).Replace('\\', '/');
                try
                {
                    var attributes = File.GetAttributes(path); var name = Path.GetFileName(path);
                    if ((attributes & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint)) != 0 || name.StartsWith('.')) continue;
                    if ((attributes & FileAttributes.Directory) != 0)
                    { if (!Ignored.Contains(name)) pending.Push(path); continue; }
                    var extension = Path.GetExtension(name).ToLowerInvariant();
                    var kind = extension switch { ".ipynb" => "notebook", ".html" or ".htm" => "slides_html", ".pdf" => "handout_pdf", ".pptx" or ".ppt" or ".zip" => "other", ".py" or ".cs" or ".java" => "example", _ => null };
                    if (kind == null) continue;
                    var parts = relative.Split('/');
                    var asset = parts.Take(parts.Length - 1).Any(p => NonLessons.Contains(p));
                    if (parts.Any(p => p.Contains("zadani", StringComparison.OrdinalIgnoreCase) || p.Contains("zadání", StringComparison.OrdinalIgnoreCase))) kind = "assignment";
                    else if (parts.Any(p => p.Equals("priklady", StringComparison.OrdinalIgnoreCase) || p.Equals("příklady", StringComparison.OrdinalIgnoreCase))) kind = "example";
                    string? lesson = parts.Length > 1 && NumberedDirectory().IsMatch(parts[0]) && !NonLessons.Contains(parts[0]) ? parts[0] : parts.Length == 1 && extension == ".ipynb" ? Path.GetFileNameWithoutExtension(name) : null;
                    await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
                    var hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken)).ToLowerInvariant();
                    files.Add(new(relative, kind, hash, lesson, asset || lesson == null));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                { errors.Add($"{relative}: {ex.Message}"); }
            }
        }
        var ambiguousLessons = files.Where(f => f.Kind == "notebook" && f.SuggestedLesson != null).GroupBy(f => f.SuggestedLesson!, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < files.Count; i++) if (files[i].SuggestedLesson is { } lesson && ambiguousLessons.Contains(lesson)) files[i] = files[i] with { NeedsReview = true };
        files.Sort((a, b) => NaturalCompare(a.RelativePath, b.RelativePath));
        return new(files, errors);
    }
    private static int NaturalCompare(string a, string b)
    {
        var aa = NaturalParts().Matches(a); var bb = NaturalParts().Matches(b);
        for (var i = 0; i < Math.Min(aa.Count, bb.Count); i++)
        {
            var x = aa[i].Value; var y = bb[i].Value; int c;
            if (char.IsAsciiDigit(x[0]) && char.IsAsciiDigit(y[0]))
            { var xx = x.TrimStart('0'); var yy = y.TrimStart('0'); c = xx.Length.CompareTo(yy.Length); if (c == 0) c = string.CompareOrdinal(xx, yy); if (c == 0) c = x.Length.CompareTo(y.Length); }
            else c = StringComparer.OrdinalIgnoreCase.Compare(x, y);
            if (c != 0) return c;
        }
        var count = aa.Count.CompareTo(bb.Count); return count != 0 ? count : StringComparer.Ordinal.Compare(a, b);
    }
    [GeneratedRegex(@"^\d+([_\- .]|$)")] private static partial Regex NumberedDirectory();
    [GeneratedRegex(@"\d+|\D+")] private static partial Regex NaturalParts();
}

