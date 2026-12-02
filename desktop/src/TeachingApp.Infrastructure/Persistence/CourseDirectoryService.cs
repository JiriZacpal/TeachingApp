using System.Diagnostics;
using TeachingApp.Domain.Enums;
using System.IO;
using Microsoft.EntityFrameworkCore;
using TeachingApp.Infrastructure.Settings;

namespace TeachingApp.Infrastructure.Persistence;

public sealed class CourseDirectoryService(IDbContextFactory<TeachingAppDbContext> factory, SettingsService settings)
{
    public string Root => settings.Current.TeachingRoot;
    public async Task<string?> GetAsync(Guid editionId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT relative_path FROM local_course_paths WHERE edition_id = @id";
        var parameter = command.CreateParameter(); parameter.ParameterName = "@id"; parameter.Value = editionId.ToString(); command.Parameters.Add(parameter);
        return (string?)await command.ExecuteScalarAsync();
    }
    public async Task SaveAsync(Guid editionId, string selectedDirectory)
    {
        var root = ValidateRoot();
        if (!Path.IsPathFullyQualified(selectedDirectory)) throw new ArgumentException("Vyberte úplnou cestu k adresáři.", nameof(selectedDirectory));
        var full = Path.GetFullPath(selectedDirectory);
        if (!Directory.Exists(full)) throw new DirectoryNotFoundException("Vybraný adresář neexistuje.");
        var relative = Path.GetRelativePath(root, full);
        if (Path.IsPathRooted(relative) || relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new ArgumentException("Adresář musí být uvnitř složky výuky.");
        ValidateNoLinks(root, relative);
        await using var db = await factory.CreateDbContextAsync();
        if (!await db.CourseEditions.AnyAsync(e => e.Id == editionId)) throw new KeyNotFoundException("Verze předmětu neexistuje.");
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO local_course_paths (edition_id, relative_path) VALUES ({editionId.ToString()}, {relative}) ON CONFLICT(edition_id) DO UPDATE SET relative_path=excluded.relative_path");
    }
    public async Task ClearAsync(Guid editionId)
    {
        await using var db = await factory.CreateDbContextAsync();
        if (!await db.CourseEditions.AnyAsync(e => e.Id == editionId)) throw new KeyNotFoundException("Verze předmětu neexistuje.");
        await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM local_course_paths WHERE edition_id = {editionId.ToString()}");
    }

    public async Task<string> CopyToNewFolderAsync(string sourceRelativePath, string parentDirectory, CancellationToken ct = default)
    {
        var source = Resolve(sourceRelativePath);
        var root = ValidateRoot();
        var parent = Path.GetFullPath(parentDirectory);
        var relativeParent = Path.GetRelativePath(root, parent);
        if (Path.IsPathRooted(relativeParent) || relativeParent == ".." || relativeParent.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new ArgumentException("Cílová složka musí být uvnitř složky výuky.");
        var validatedParent = Resolve(relativeParent);
        var relativeToSource = Path.GetRelativePath(source, validatedParent);
        if (relativeToSource == "." || (!Path.IsPathRooted(relativeToSource) && relativeToSource != ".." && !relativeToSource.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)))
            throw new ArgumentException("Cílová složka nesmí být uvnitř zdrojové složky.");
        var target = Path.Combine(validatedParent, Path.GetFileName(source) + "-kopie-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(target);
        try
        {
            var pending = new Stack<(string Source, string Target)>(); pending.Push((source, target));
            while (pending.TryPop(out var pair))
            {
                ct.ThrowIfCancellationRequested();
                foreach (var entry in Directory.EnumerateFileSystemEntries(pair.Source))
                {
                    ct.ThrowIfCancellationRequested();
                    var attributes = File.GetAttributes(entry);
                    if ((attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Kopírovaná složka obsahuje propojení: " + entry);
                    var destination = Path.Combine(pair.Target, Path.GetFileName(entry));
                    if ((attributes & FileAttributes.Directory) != 0) { Directory.CreateDirectory(destination); pending.Push((entry, destination)); }
                    else
                    {
                        await using var input = new FileStream(entry, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
                        await using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.Asynchronous);
                        await input.CopyToAsync(output, ct);
                    }
                }
            }
            return Path.GetRelativePath(root, target);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        { throw new IOException("Kopírování se nezdařilo. Nedokončená kopie zůstala v " + target + ": " + ex.Message, ex); }
    }

    public IReadOnlyList<string> FindCandidates(SemesterType semester, string code)
    {
        if (!Enum.IsDefined(semester)) throw new ArgumentOutOfRangeException(nameof(semester));
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        // The code is a single directory name, never a path or wildcard.
        if (code.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '_' or '-')))
            throw new ArgumentException("Neplatná zkratka předmětu.", nameof(code));
        var root = ValidateRoot();
        var semesterName = semester == SemesterType.Winter ? "ZS" : "LS";
        var candidates = new List<string>();
        foreach (var semesterDirectory in Directory.EnumerateDirectories(root))
        {
            if (!string.Equals(Path.GetFileName(semesterDirectory), semesterName, StringComparison.OrdinalIgnoreCase)) continue;
            ValidateNoLinks(root, Path.GetRelativePath(root, semesterDirectory));
            foreach (var folder in Directory.EnumerateDirectories(semesterDirectory))
            {
                if (!string.Equals(Path.GetFileName(folder), code, StringComparison.OrdinalIgnoreCase)) continue;
                var relative = Path.GetRelativePath(root, folder);
                ValidateNoLinks(root, relative);
                candidates.Add(relative);
            }
        }
        return candidates.OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ThenBy(path => path, StringComparer.Ordinal).ToArray();
    }

    public ProcessStartInfo CreateExplorerStartInfo(string relative)
    {
        var folder = Resolve(relative);
        var executable = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        var start = new ProcessStartInfo(executable) { UseShellExecute = false };
        start.ArgumentList.Add(folder);
        return start;
    }

    public ProcessStartInfo CreateVsCodeStartInfo(string relative)
    {
        var folder = Resolve(relative);
        var executable = settings.Current.VsCodePath;
        if (PathValidator.Validate(executable, "code") is { } error)
            throw new InvalidOperationException("VS Code není dostupné. " + error + " Opravte cestu v Nastavení.");
        var start = new ProcessStartInfo(executable) { UseShellExecute = false };
        start.ArgumentList.Add(folder);
        return start;
    }
    public ProcessStartInfo CreateVsCodeFileStartInfo(string courseRelativePath, string? lessonRelativePath, string fileRelativePath)
    {
        var folder = ResolveLessonDirectory(courseRelativePath, lessonRelativePath);
        var file = ResolveCourseFile(courseRelativePath, fileRelativePath);
        var executable = settings.Current.VsCodePath;
        if (PathValidator.Validate(executable, "code") is { } error)
            throw new InvalidOperationException("VS Code není dostupné. " + error + " Opravte cestu v Nastavení.");
        var start = new ProcessStartInfo(executable) { UseShellExecute = false };
        start.ArgumentList.Add(folder); start.ArgumentList.Add(file);
        return start;
    }
    public string Resolve(string relative)
    {
        var root = ValidateRoot();
        if (Path.IsPathRooted(relative)) throw new InvalidOperationException("Uložená cesta není relativní.");
        var full = Path.GetFullPath(Path.Combine(root, relative));
        var check = Path.GetRelativePath(root, full);
        if (check == ".." || check.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) || Path.IsPathRooted(check)) throw new InvalidOperationException("Uložená cesta je mimo složku výuky.");
        ValidateNoLinks(root, check);
        if (!Directory.Exists(full)) throw new DirectoryNotFoundException("Uložený adresář neexistuje.");
        return full;
    }
    public string ResolveLessonDirectory(string courseRelativePath, string? lessonRelativePath)
    {
        var course = Resolve(courseRelativePath);
        if (string.IsNullOrWhiteSpace(lessonRelativePath)) return course;
        var relative = Repositories.ContentRepository.ValidatePath(lessonRelativePath)
            ?? throw new ArgumentException("Neplatná cesta lekce.");
        var target = Path.GetFullPath(Path.Combine(course, relative));
        var check = Path.GetRelativePath(course, target);
        if (Path.IsPathRooted(check) || check == ".." || check.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new InvalidOperationException("Složka lekce musí být uvnitř složky předmětu.");
        return Resolve(Path.Combine(courseRelativePath, relative));
    }
    public string ResolveCourseFile(string courseRelativePath, string fileRelativePath)
    {
        var course = Resolve(courseRelativePath);
        var relative = Repositories.ContentRepository.ValidatePath(fileRelativePath)
            ?? throw new ArgumentException("Cesta souboru není zadána.");
        var target = Path.GetFullPath(Path.Combine(course, relative));
        var check = Path.GetRelativePath(course, target);
        if (Path.IsPathRooted(check) || check == ".." || check.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new InvalidOperationException("Soubor musí být uvnitř složky předmětu.");
        var current = course;
        foreach (var part in relative.Split('/'))
        {
            current = Path.Combine(current, part);
            if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("Cesta nesmí procházet přes propojení.");
        }
        if (!File.Exists(target)) throw new FileNotFoundException("Soubor není dostupný.", target);
        return target;
    }
    private string ValidateRoot() => Path.IsPathFullyQualified(Root) && Directory.Exists(Root) ? Path.GetFullPath(Root) : throw new InvalidOperationException("Nejprve nastavte existující úplnou cestu ke složce výuky v Nastavení.");
    private static void ValidateNoLinks(string root, string relative)
    {
        var current = root;
        foreach (var segment in relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
        {
            if (segment == "." || segment.Length == 0) continue;
            current = Path.Combine(current, segment);
            if (Directory.Exists(current) && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("Cesta nesmí procházet přes propojený adresář.");
        }
    }
}



