using System.IO.Compression;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using TeachingApp.Application.DTOs;
using TeachingApp.Application.Interfaces;

namespace TeachingApp.Infrastructure.Persistence;

public sealed record PublicationItem(MaterialDto Material, string Status, bool Approved, string? Hash, string? SourceHash, string? Profile, string? Revision)
{
    public bool Eligible => Status == "Připraveno ke zveřejnění";
}

public sealed class PublicationService(IContentRepository content, CourseDirectoryService directories, MaterialManagementService management, IDbContextFactory<TeachingAppDbContext> factory)
{
    private static async Task<string> HashAsync(string path, CancellationToken ct)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
        return Convert.ToHexString(await SHA256.HashDataAsync(stream, ct)).ToLowerInvariant();
    }
    public async Task<IReadOnlyList<PublicationItem>> InspectAsync(Guid lessonId, string coursePath, CancellationToken ct = default)
    {
        var materials = await content.GetMaterialsAsync(lessonId, ct);
        var result = new List<PublicationItem>();
        foreach (var item in materials)
        {
            ct.ThrowIfCancellationRequested();
            string? hash = null, sourceHash = null, profile = null, revision = null;
            var reason = "";
            try
            {
                if (item.RelativePath == null) throw new InvalidOperationException("Chybí cesta souboru");
                hash = await HashAsync(directories.ResolveCourseFile(coursePath, item.RelativePath), ct);
                if (await management.IsSolutionAsync(item.Id, ct)) reason = "Řešení není určeno studentům";
                else if (item.SourceMaterialId is { } sourceId)
                {
                    var source = materials.FirstOrDefault(m => m.Id == sourceId);
                    if (source?.RelativePath == null) reason = "Chybí zdroj exportu";
                    else
                    {
                        sourceHash = await HashAsync(directories.ResolveCourseFile(coursePath, source.RelativePath), ct);
                        var record = (await content.GetExportsAsync(sourceId, ct)).LastOrDefault(x => x.Result == "succeeded" && string.Equals(x.OutputRelativePath, item.RelativePath, StringComparison.OrdinalIgnoreCase));
                        profile = record?.Profile;
                        if (record?.RevisionId is not { } revisionId) reason = "Chybí ověřený záznam exportu";
                        else
                        {
                            var input = (await content.GetRevisionsAsync(sourceId, ct)).FirstOrDefault(x => x.Id == revisionId);
                            revision = input?.Sha256;
                            if (input == null || !string.Equals(input.Sha256, sourceHash, StringComparison.OrdinalIgnoreCase)) reason = "Export je zastaralý";
                            else if (profile is not ("student-ipynb" or "student-slides-pdf" or "student-handout-pdf")) reason = "Výstup není studentský";
                            else
                            {
                                await using var checkDb = await factory.CreateDbContextAsync(ct);
                                await checkDb.Database.OpenConnectionAsync(ct);
                                await using var check = checkDb.Database.GetDbConnection().CreateCommand();
                                check.CommandText = "SELECT sha256 FROM local_export_output_hashes WHERE export_id=@id";
                                var p = check.CreateParameter(); p.ParameterName = "@id"; p.Value = record.Id.ToString(); check.Parameters.Add(p);
                                var expected = (string?)await check.ExecuteScalarAsync(ct);
                                if (expected == null || expected != hash) reason = "Výstup se změnil nebo chybí jeho ověřený hash";
                            }
                        }
                    }
                }
                else if (item.Kind != "example") reason = "Není studentský výstup ani příklad";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException) { reason = "Soubor nelze ověřit: " + ex.Message; }
            var approved = false; string? previousHash = null, previousSourceHash = null;
            await using (var db = await factory.CreateDbContextAsync(ct))
            {
                await db.Database.OpenConnectionAsync(ct);
                await using var cmd = db.Database.GetDbConnection().CreateCommand();
                cmd.CommandText = "SELECT material_sha256, source_sha256 FROM local_publication_approvals WHERE material_id=@id";
                var parameter = cmd.CreateParameter(); parameter.ParameterName = "@id"; parameter.Value = item.Id.ToString(); cmd.Parameters.Add(parameter);
                await using var reader = await cmd.ExecuteReaderAsync(ct);
                if (await reader.ReadAsync(ct)) { previousHash = reader.GetString(0); previousSourceHash = reader.IsDBNull(1) ? null : reader.GetString(1); approved = reason.Length == 0 && previousHash == hash && previousSourceHash == sourceHash; }
            }
            if (!approved && previousHash != null)
            {
                await using var invalidate = await factory.CreateDbContextAsync(ct);
                var id = item.Id.ToString();
                await using var tx = await invalidate.Database.BeginTransactionAsync(ct);
                await invalidate.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM local_publication_approvals WHERE material_id={id} AND material_sha256={previousHash} AND (source_sha256={previousSourceHash} OR (source_sha256 IS NULL AND {previousSourceHash} IS NULL))", ct);
                await invalidate.Database.ExecuteSqlInterpolatedAsync($"UPDATE local_material_metadata SET publish_requested=0 WHERE material_id={id} AND NOT EXISTS (SELECT 1 FROM local_publication_approvals WHERE material_id={id})", ct);
                await tx.CommitAsync(ct);
            }
            if (!approved && reason.Length == 0) reason = "Nezveřejňovat";
            result.Add(new(item, approved ? "Připraveno ke zveřejnění" : reason, approved, hash, sourceHash, profile, revision));
        }
        return result;
    }
    public async Task SetApprovalAsync(Guid lessonId, string coursePath, IEnumerable<Guid> ids, bool approve, CancellationToken ct = default)
    {
        var wanted = ids.Distinct().ToHashSet();
        var snapshot = await InspectAsync(lessonId, coursePath, ct);
        var targets = snapshot.Where(i => wanted.Contains(i.Material.Id)).ToArray();
        if (targets.Length != wanted.Count) throw new InvalidOperationException("Některý materiál již není v lekci.");
        if (approve && targets.Any(i => i.Hash == null || i.Status is not ("Nezveřejňovat" or "Připraveno ke zveřejnění"))) throw new InvalidOperationException("Schválit lze jen dostupné a aktuální studentské výstupy nebo příklady bez řešení.");
        await using var db = await factory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        foreach (var item in targets)
        {
            var id = item.Material.Id.ToString();
            if (approve)
            {
                var time = DateTimeOffset.UtcNow.ToString("O");
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO local_publication_approvals(material_id,material_sha256,source_sha256,approved_at) VALUES({id},{item.Hash},{item.SourceHash},{time}) ON CONFLICT(material_id) DO UPDATE SET material_sha256=excluded.material_sha256,source_sha256=excluded.source_sha256,approved_at=excluded.approved_at", ct);
            }
            else await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM local_publication_approvals WHERE material_id={id}", ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE local_material_metadata SET publish_requested={approve} WHERE material_id={id}", ct);
        }
        await tx.CommitAsync(ct);
    }
    public async Task CreatePackageAsync(Guid lessonId, string coursePath, string destination, IReadOnlyCollection<Guid> selectedIds, CancellationToken ct = default)
    {
        if (selectedIds.Count == 0) throw new InvalidOperationException("Není vybrán žádný materiál.");
        var items = await InspectAsync(lessonId, coursePath, ct);
        var selected = items.Where(i => selectedIds.Contains(i.Material.Id)).ToArray();
        if (selected.Length != selectedIds.Distinct().Count() || selected.Any(i => !i.Eligible)) throw new InvalidOperationException("Výběr obsahuje neschválený nebo zastaralý materiál.");
        var names = selected.Select(i => Path.GetFileName(i.Material.RelativePath!)).ToArray();
        if (names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Length) throw new InvalidOperationException("Některé vybrané soubory mají stejný název.");
        var final = Path.GetFullPath(destination);
        if (File.Exists(final)) throw new IOException("Cílový soubor již existuje; vyberte nový název.");
        var temporary = Path.Combine(Path.GetDirectoryName(final)!, "." + Guid.NewGuid().ToString("N") + ".tmp");
        var locked = new List<FileStream>();
        try
        {
            foreach (var item in selected)
            {
                async Task LockAndCheck(string relative, string expected)
                {
                    var stream = new FileStream(directories.ResolveCourseFile(coursePath, relative), FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.Asynchronous); locked.Add(stream);
                    if (Convert.ToHexString(await SHA256.HashDataAsync(stream, ct)).ToLowerInvariant() != expected) throw new IOException("Soubor se během přípravy změnil.");
                }
                await LockAndCheck(item.Material.RelativePath!, item.Hash!);
                if (item.Material.SourceMaterialId is { } sourceId)
                {
                    var source = items.FirstOrDefault(x => x.Material.Id == sourceId)?.Material ?? throw new IOException("Zdroj není dostupný.");
                    await LockAndCheck(source.RelativePath!, item.SourceHash!);
                }
            }
            await using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.Asynchronous))
            using (var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
            {
                foreach (var item in selected)
                {
                    var path = directories.ResolveCourseFile(coursePath, item.Material.RelativePath!);
                    await using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.Asynchronous);
                    using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                    await using var entry = zip.CreateEntry(Path.GetFileName(path), CompressionLevel.Optimal).Open();
                    var buffer = new byte[81920]; int read;
                    while ((read = await input.ReadAsync(buffer, ct)) != 0) { hasher.AppendData(buffer, 0, read); await entry.WriteAsync(buffer.AsMemory(0, read), ct); }
                    if (Convert.ToHexString(hasher.GetHashAndReset()).ToLowerInvariant() != item.Hash) throw new IOException("Materiál se během přípravy změnil.");
                }
            }
            var verified = await InspectAsync(lessonId, coursePath, ct);
            if (selected.Any(i => !verified.Any(v => v.Material.Id == i.Material.Id && v.Eligible && v.Hash == i.Hash && v.SourceHash == i.SourceHash))) throw new IOException("Zdroj nebo schválení se během přípravy změnilo.");
            ct.ThrowIfCancellationRequested(); File.Move(temporary, final);
        }
        finally { foreach (var stream in locked) await stream.DisposeAsync(); if (File.Exists(temporary)) File.Delete(temporary); }
    }
}



