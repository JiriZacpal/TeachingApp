using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TeachingApp.Application.DTOs;
using TeachingApp.Application.Interfaces;
using TeachingApp.Infrastructure.Settings;

namespace TeachingApp.Infrastructure.Persistence;

public sealed class NotebookExportService(IContentRepository content, CourseDirectoryService directories, SettingsService settings, IDbContextFactory<TeachingAppDbContext> factory)
{
    private static readonly IReadOnlyDictionary<string, (string Kind, string Title)> Profiles = new Dictionary<string, (string, string)>
    {
        ["teacher-html"] = ("slides_html", "Prezentace HTML"), ["student-handout-pdf"] = ("handout_pdf", "Studijní text PDF"),
        ["student-slides-pdf"] = ("slides_pdf", "Prezentace pro studenty PDF"), ["student-ipynb"] = ("other", "Notebook pro studenty")
    };
    public async Task<string> GetDestinationAsync(MaterialDto source, string coursePath, string profile, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(source.RelativePath)) throw new ArgumentException("Zdrojový notebook nemá přiřazený soubor.");
        var stem = Path.GetFileNameWithoutExtension(source.RelativePath.Replace('/', Path.DirectorySeparatorChar));
        var name = stem + (profile switch { "teacher-html" => "_prezentace.html", "student-handout-pdf" => "_student.pdf", "student-slides-pdf" => "_student_prezentace.pdf", "student-ipynb" => "_student.ipynb", _ => throw new ArgumentException("Unknown export profile.") });
        await using var db = await factory.CreateDbContextAsync(ct);
        await db.Database.OpenConnectionAsync(ct);
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT relative_path FROM local_lesson_paths WHERE lesson_id=@id";
        var parameter = command.CreateParameter(); parameter.ParameterName = "@id"; parameter.Value = source.LessonId.ToString(); command.Parameters.Add(parameter);
        var lessonPath = (string?)await command.ExecuteScalarAsync(ct);
        var lessonDirectory = directories.ResolveLessonDirectory(coursePath, lessonPath);
        return Path.Combine(lessonDirectory, "export", name);
    }
    public async Task<string> ExportAsync(MaterialDto source, string coursePath, string profile, CancellationToken ct = default, bool overwrite = false)
    {
        if (!Profiles.TryGetValue(profile, out var spec) || source.Kind != "notebook" || source.RelativePath == null) throw new ArgumentException("Neplatný profil nebo zdrojový notebook.");
        var python = settings.Current.PythonPath;
        if (PathValidator.Validate(python, "python") is { } error) throw new InvalidOperationException(error);
        var sourcePath = directories.ResolveCourseFile(coursePath, source.RelativePath);
        var courseRoot = directories.Resolve(coursePath);
        var script = Path.Combine(AppContext.BaseDirectory, "notebook-exporter", "exporter.py");
        if (!File.Exists(script)) throw new FileNotFoundException("Exportér nebyl nalezen.", script);
        var sourceHash = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(sourcePath, ct))).ToLowerInvariant();
        var fingerprint = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes("v1|" + profile + "|" + sourceHash))).ToLowerInvariant();
        var revisions = await content.GetRevisionsAsync(source.Id, ct);
        var revision = revisions.FirstOrDefault(r => r.Sha256.Equals(sourceHash, StringComparison.OrdinalIgnoreCase)) ?? await content.AddRevisionAsync(source.Id, sourceHash, cancellationToken: ct);
        var target = await GetDestinationAsync(source, coursePath, profile, ct);
        if (string.Equals(Path.GetFullPath(target), Path.GetFullPath(sourcePath), StringComparison.OrdinalIgnoreCase)) throw new IOException("Výstup nesmí přepsat zdrojový notebook.");
        var exportRoot = Path.GetDirectoryName(target)!;
        Directory.CreateDirectory(exportRoot);
        if ((File.GetAttributes(exportRoot) & FileAttributes.ReparsePoint) != 0) throw new IOException("Export directory cannot be a link.");
        if (File.Exists(target) && !overwrite) throw new IOException("Výstup již existuje: " + target);
        var stage = Path.Combine(Path.GetDirectoryName(exportRoot)!, ".teachingapp-stage-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        var backup = Path.Combine(stage, "previous-output.backup");
        var installed = false;
        var replaced = false;
        var committed = false;
        var preserveStage = false;
        try
        {
            var result = await new ExportProcessRunner().RunAsync(python, [script, "--input", sourcePath, "--profile", profile, "--staging", stage], TimeSpan.FromMinutes(3), ct);
            if (result.ExitCode != 0) throw new InvalidOperationException("Export selhal: " + result.StandardOutput + " " + result.StandardError);
            using var json = JsonDocument.Parse(result.StandardOutput);
            var root = json.RootElement;
            if (!root.GetProperty("ok").GetBoolean() || root.GetProperty("profile").GetString() != profile || root.GetProperty("input_sha256").GetString() != sourceHash) throw new InvalidDataException("Neplatná odpověď exportéru.");
            fingerprint = root.GetProperty("input_fingerprint").GetString() ?? throw new InvalidDataException("Chybí fingerprint exportu.");
            if (fingerprint.Length != 64 || fingerprint.Any(c => !char.IsAsciiHexDigit(c))) throw new InvalidDataException("Neplatný fingerprint exportu.");
            fingerprint = fingerprint.ToLowerInvariant();
            var name = root.GetProperty("output").GetString();
            if (string.IsNullOrEmpty(name) || Path.GetFileName(name) != name) throw new InvalidDataException("Neplatná cesta výsledku.");
            var stagedFile = Path.Combine(stage, name);
            var expectedHash = root.GetProperty("output_sha256").GetString();
            if (!File.Exists(stagedFile) || Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(stagedFile, ct))).ToLowerInvariant() != expectedHash) throw new InvalidDataException("Výsledek exportu neprošel kontrolou hashe.");
            if (Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(sourcePath, ct))).ToLowerInvariant() != sourceHash) throw new IOException("Zdroj se během exportu změnil.");
            ct.ThrowIfCancellationRequested();
            if (!string.Equals(name, Path.GetFileName(target), StringComparison.Ordinal)) throw new InvalidDataException("Unexpected export filename.");
            if (File.Exists(target))
            {
                if (!overwrite) throw new IOException("Výstup již existuje: " + target);
                if ((File.GetAttributes(target) & FileAttributes.ReparsePoint) != 0) throw new IOException("Výstup nesmí být propojením.");
                File.Replace(stagedFile, target, backup); replaced = true;
            }
            else File.Move(stagedFile, target);
            installed = true;
            var outputPath = target;
            var relative = Path.GetRelativePath(courseRoot, outputPath).Replace('\\', '/');
            // The pointer to the new file, publication state and export record change together.
            await using var db = await factory.CreateDbContextAsync(ct);
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.Transaction = db.Database.CurrentTransaction!.GetDbTransaction();
            command.CommandText = "SELECT id FROM materials WHERE lesson_id=@lesson AND source_material_id=@source AND kind=@kind AND title=@title AND NOT EXISTS (SELECT 1 FROM local_material_state s WHERE s.material_id=materials.id AND s.removed=1) LIMIT 1";
            foreach (var pair in new[] { ("@lesson", source.LessonId.ToString()), ("@source", source.Id.ToString()), ("@kind", spec.Kind), ("@title", spec.Title) })
            {
                var parameter = command.CreateParameter(); parameter.ParameterName = pair.Item1; parameter.Value = pair.Item2; command.Parameters.Add(parameter);
            }
            var existingId = (string?)await command.ExecuteScalarAsync(ct);
            var outputId = existingId ?? Guid.NewGuid().ToString();
            if (existingId == null)
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO materials(id,edition_id,lesson_id,kind,title,source_material_id,is_main) VALUES({outputId},{source.EditionId.ToString()},{source.LessonId.ToString()},{spec.Kind},{spec.Title},{source.Id.ToString()},0)", ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO local_material_paths(material_id,relative_path) VALUES({outputId},{relative}) ON CONFLICT(material_id) DO UPDATE SET relative_path=excluded.relative_path", ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM local_publication_approvals WHERE material_id={outputId}", ct);
            var now = DateTimeOffset.UtcNow.ToString("O");
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO local_material_metadata(material_id,availability,sha256,checked_at,publish_requested) VALUES({outputId},{"available"},{expectedHash},{now},0) ON CONFLICT(material_id) DO UPDATE SET availability=excluded.availability,sha256=excluded.sha256,checked_at=excluded.checked_at,publish_requested=0", ct);
            var exportId = Guid.NewGuid().ToString();
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO local_export_records(id,material_id,revision_id,profile,input_fingerprint,result,output_relative_path,completed_at) VALUES({exportId},{source.Id.ToString()},{revision.Id.ToString()},{profile},{fingerprint},{"succeeded"},{relative},{now})", ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO local_export_output_hashes(export_id,sha256) VALUES({exportId},{expectedHash})", ct);
            await transaction.CommitAsync(ct);
            committed = true;
            return outputPath;
        }
        catch (Exception failure)
        {
            if (installed && !committed)
            {
                try
                {
                    if (replaced && File.Exists(backup)) File.Move(backup, target, true);
                    else if (!replaced && File.Exists(target)) File.Delete(target);
                }
                catch (Exception restoreError) { preserveStage = true; throw new IOException("Původní výstup se nepodařilo obnovit. Záloha je v: " + backup, restoreError); }
            }
            try
            {
                await content.AddExportAsync(new(Guid.NewGuid(), source.Id, revision.Id, profile, fingerprint,
                    failure is OperationCanceledException ? "cancelled" : "failed", null, DateTimeOffset.UtcNow), CancellationToken.None);
            }
            catch { /* Preserve the original export error if the database is unavailable. */ }
            throw;
        }
        finally { if (!preserveStage && Directory.Exists(stage)) Directory.Delete(stage, true); }
    }
}



