using System.IO;
using System.Security.Cryptography;
using TeachingApp.Application.DTOs;
using TeachingApp.Application.Interfaces;

namespace TeachingApp.Infrastructure.Persistence;

public sealed record MaterialOverview(MaterialDto Material, string Availability, long? Size, int Revisions, string ExportStatus, bool PublishRequested, bool IsSolution)
{
    public string Group => Material.Kind switch
    {
        "slides_html" or "slides_pdf" => "Prezentace",
        "notebook" or "handout_pdf" => "Studijní materiály",
        "example" => "Příklady",
        "assignment" => "Zadání",
        _ => "Ostatní"
    };
}

public sealed class MaterialOverviewService(IContentRepository content, CourseDirectoryService directories, MaterialManagementService management)
{
    public async Task<IReadOnlyList<MaterialOverview>> GetAsync(Guid lessonId, string? coursePath, bool refresh, CancellationToken ct = default)
    {
        var result = new List<MaterialOverview>();
        foreach (var material in await content.GetMaterialsAsync(lessonId, ct))
        {
            ct.ThrowIfCancellationRequested();
            var metadata = await content.GetMetadataAsync(material.Id, ct) ?? new(material.Id, "unknown", null, null, false);
            var revisions = await content.GetRevisionsAsync(material.Id, ct);
            long? size = null; var availability = metadata.Availability;
            if (coursePath != null && material.RelativePath != null)
            {
                try
                {
                    var path = directories.ResolveCourseFile(coursePath, material.RelativePath);
                    size = new FileInfo(path).Length; availability = "available";
                    if (refresh)
                    {
                        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
                        var hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, ct)).ToLowerInvariant();
                        await management.InvalidateChangedApprovalsAsync(material.Id, hash, ct);
                        if (metadata.Sha256 != null && metadata.Sha256 != hash && !revisions.Any(x => x.Sha256 == metadata.Sha256))
                            await content.AddRevisionAsync(material.Id, metadata.Sha256, cancellationToken: ct);
                        if (!revisions.Any(x => x.Sha256 == hash)) await content.AddRevisionAsync(material.Id, hash, cancellationToken: ct);
                        metadata = metadata with { Availability = availability, Sha256 = hash, CheckedAt = DateTimeOffset.UtcNow };
                        await content.SaveMetadataAsync(metadata, ct);
                        revisions = await content.GetRevisionsAsync(material.Id, ct);
                    }
                }
                catch (FileNotFoundException) { availability = "missing"; }
                catch (DirectoryNotFoundException) { availability = "missing"; }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException) { availability = "inaccessible"; }
            }
            if (refresh && availability != metadata.Availability)
                await content.SaveMetadataAsync(metadata with { Availability = availability, CheckedAt = DateTimeOffset.UtcNow }, ct);
            var exports = await content.GetExportsAsync(material.Id, ct);
            var latest = exports.LastOrDefault();
            var exportStatus = latest == null ? "bez exportu" : latest.Result != "succeeded" ? latest.Result : "nelze ověřit";
            if (latest?.Result == "succeeded" && metadata.Sha256 != null && latest.RevisionId is { } revisionId)
            {
                var inputRevision = revisions.FirstOrDefault(r => r.Id == revisionId);
                if (inputRevision != null && !string.Equals(inputRevision.Sha256, metadata.Sha256, StringComparison.OrdinalIgnoreCase)) exportStatus = "zastaralý (změněný soubor)";
            }
            result.Add(new(material, availability, size, revisions.Count, exportStatus, metadata.PublishRequested, await management.IsSolutionAsync(material.Id, ct)));
        }
        return result;
    }
}




