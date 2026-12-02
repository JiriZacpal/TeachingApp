using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TeachingApp.Domain.Entities;
using TeachingApp.Infrastructure.Persistence.Repositories;

namespace TeachingApp.Infrastructure.Persistence;

public sealed class MaterialManagementService(IDbContextFactory<TeachingAppDbContext> factory, CourseDirectoryService directories)
{
    public async Task<Guid> SaveAsync(Guid editionId, Guid lessonId, Guid? materialId, string kind, string title, string coursePath, string selectedFile, bool isMain, bool isSolution, CancellationToken ct = default)
    {
        var courseRoot = directories.Resolve(coursePath);
        var relative = Path.GetRelativePath(courseRoot, Path.GetFullPath(selectedFile)).Replace('\\', '/');
        var normalized = ContentRepository.ValidatePath(relative) ?? throw new ArgumentException("Vyberte soubor.");
        directories.ResolveCourseFile(coursePath, normalized);
        var id = materialId ?? Guid.NewGuid();
        _ = new Material(id, editionId, lessonId, kind, title, null, isMain);
        await using var db = await factory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await db.Lessons.AnyAsync(l => l.Id == lessonId && l.EditionId == editionId, ct)) throw new ArgumentException("Lekce nepatří k vybrané verzi.");
        if (materialId != null && !await db.Materials.AnyAsync(m => m.Id == id && m.EditionId == editionId, ct)) throw new ArgumentException("Materiál nepatří k vybrané verzi.");
        await using (var command = db.Database.GetDbConnection().CreateCommand())
        {
            command.Transaction = db.Database.CurrentTransaction!.GetDbTransaction();
            command.CommandText = "SELECT p.relative_path FROM local_material_paths p JOIN materials m ON m.id=p.material_id WHERE m.edition_id=@edition AND m.id<>@id";
            var ep = command.CreateParameter(); ep.ParameterName = "@edition"; ep.Value = editionId.ToString(); command.Parameters.Add(ep);
            var ip = command.CreateParameter(); ip.ParameterName = "@id"; ip.Value = id.ToString(); command.Parameters.Add(ip);
            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct)) if (string.Equals(reader.GetString(0).Replace('\\', '/'), normalized, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Soubor je již evidován v této verzi předmětu.");
        }
        var key = id.ToString(); var lesson = lessonId.ToString(); var edition = editionId.ToString(); var cleanTitle = title.Trim();
        if (materialId == null)
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO materials(id,edition_id,lesson_id,kind,title,is_main) VALUES({key},{edition},{lesson},{kind},{cleanTitle},{isMain})", ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO local_material_metadata(material_id) VALUES({key})", ct);
        }
        else
        {
            // Source links are edition-scoped; the database also enforces notebook uniqueness.
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE materials SET lesson_id={lesson},kind={kind},title={cleanTitle},is_main={isMain} WHERE id={key} AND edition_id={edition}", ct);
        }
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO local_material_paths(material_id,relative_path) VALUES({key},{normalized}) ON CONFLICT(material_id) DO UPDATE SET relative_path=excluded.relative_path", ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM local_publication_approvals WHERE material_id={key}", ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE local_material_metadata SET publish_requested=0 WHERE material_id={key}", ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO local_material_state(material_id,removed,is_solution) VALUES({key},0,{isSolution}) ON CONFLICT(material_id) DO UPDATE SET removed=0,is_solution=excluded.is_solution", ct);

        await tx.CommitAsync(ct);
        return id;
    }
    public async Task RemoveAsync(Guid editionId, Guid materialId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        if (!await db.Materials.AnyAsync(m => m.Id == materialId && m.EditionId == editionId, ct)) throw new ArgumentException("Materiál nepatří k této verzi.");
        var key = materialId.ToString();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO local_material_state(material_id,removed) VALUES({key},1) ON CONFLICT(material_id) DO UPDATE SET removed=1", ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE materials SET is_main=0 WHERE id={key}", ct);
        await tx.CommitAsync(ct);
    }
    public async Task InvalidateChangedApprovalsAsync(Guid materialId, string hash, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var id = materialId.ToString();
        await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM local_publication_approvals WHERE (material_id={id} AND material_sha256<>{hash}) OR (material_id IN (SELECT id FROM materials WHERE source_material_id={id}) AND (source_sha256 IS NULL OR source_sha256<>{hash}))", ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE local_material_metadata SET publish_requested=0 WHERE (material_id={id} OR material_id IN (SELECT id FROM materials WHERE source_material_id={id})) AND NOT EXISTS (SELECT 1 FROM local_publication_approvals a WHERE a.material_id=local_material_metadata.material_id)", ct);
        await tx.CommitAsync(ct);
    }
    public async Task<bool> IsSolutionAsync(Guid materialId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct); await db.Database.OpenConnectionAsync(ct);
        await using var command = db.Database.GetDbConnection().CreateCommand(); command.CommandText = "SELECT is_solution FROM local_material_state WHERE material_id=@id";
        var p = command.CreateParameter(); p.ParameterName = "@id"; p.Value = materialId.ToString(); command.Parameters.Add(p);
        var value = await command.ExecuteScalarAsync(ct); return value != null && Convert.ToInt32(value) != 0;
    }
}


