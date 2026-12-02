using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore;
using TeachingApp.Application.DTOs;
using TeachingApp.Application.Interfaces;
using TeachingApp.Domain.Entities;
using TeachingApp.Infrastructure.Persistence.Repositories;

namespace TeachingApp.Infrastructure.Persistence;

public sealed record ScanExistingMaterial(MaterialDto Material, string? Hash, string Availability);
public sealed record ScanInventory(IReadOnlyList<ScanExistingMaterial> Materials, IReadOnlyList<TeachingApp.Application.DTOs.LessonDto> Lessons);
public sealed record ScanImportItem(string RelativePath, string Hash, string Kind, string Title, Guid? LessonId, string? NewLesson, int Position);

/// <summary>Persists a confirmed selection in one transaction, preserving all existing material fields.</summary>
public sealed class CourseScanImportService(IDbContextFactory<TeachingAppDbContext> factory, TeachingApp.Application.Services.LessonService lessons, IContentRepository content)
{
    public async Task<ScanInventory> InventoryAsync(Guid editionId, CancellationToken ct = default)
    {
        var lessonList = await lessons.GetByEditionAsync(editionId, ct);
        var materials = new List<ScanExistingMaterial>();
        foreach (var lesson in lessonList)
            foreach (var material in await content.GetMaterialsAsync(lesson.Id, ct))
            {
                var metadata = await content.GetMetadataAsync(material.Id, ct);
                materials.Add(new(material, metadata?.Sha256, metadata?.Availability ?? "unknown"));
            }
        return new(materials, lessonList);
    }

    public async Task RemapAsync(Guid editionId, Guid materialId, string relativePath, CancellationToken ct = default)
    {
        var path = ContentRepository.ValidatePath(relativePath)!;
        await using var db = await factory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await db.Materials.AnyAsync(m => m.Id == materialId && m.EditionId == editionId, ct))
            throw new ArgumentException("Materiál nepatří k vybrané verzi.");
        var materials = await db.Materials.AsNoTracking().Where(m => m.EditionId == editionId && m.Id != materialId).ToListAsync(ct);
        var connection = db.Database.GetDbConnection();
        foreach (var material in materials)
        {
            await using var command = connection.CreateCommand(); command.Transaction = db.Database.CurrentTransaction!.GetDbTransaction();
            command.CommandText = "SELECT relative_path FROM local_material_paths WHERE material_id=@id";
            var parameter = command.CreateParameter(); parameter.ParameterName = "@id"; parameter.Value = material.Id.ToString(); command.Parameters.Add(parameter);
            if (await command.ExecuteScalarAsync(ct) is string existing && string.Equals(existing.Replace('\\', '/'), path, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Tato cesta je již přiřazena jinému materiálu.");
        }
        var id = materialId.ToString();
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO local_material_paths(material_id,relative_path) VALUES({id},{path}) ON CONFLICT(material_id) DO UPDATE SET relative_path=excluded.relative_path", ct);
        await tx.CommitAsync(ct);
    }
    public async Task ImportAsync(Guid editionId, IReadOnlyList<ScanImportItem> items, CancellationToken ct = default)
    {
        if (items.Select(x => x.RelativePath.Replace('\\', '/')).Distinct(StringComparer.OrdinalIgnoreCase).Count() != items.Count)
            throw new ArgumentException("Výběr obsahuje opakovanou cestu.");
        await using var db = await factory.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (!await db.CourseEditions.AnyAsync(e => e.Id == editionId, ct)) throw new InvalidOperationException("Verze předmětu neexistuje.");
        var existingLessons = await db.Lessons.Where(l => l.EditionId == editionId).ToListAsync(ct);
        var materials = await db.Materials.AsNoTracking().Where(m => m.EditionId == editionId).ToListAsync(ct);
        var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var connection = db.Database.GetDbConnection();
        foreach (var material in materials)
        {
            await using var command = connection.CreateCommand(); command.Transaction = db.Database.CurrentTransaction!.GetDbTransaction();
            command.CommandText = "SELECT relative_path FROM local_material_paths WHERE material_id=@id";
            var parameter = command.CreateParameter(); parameter.ParameterName = "@id"; parameter.Value = material.Id.ToString(); command.Parameters.Add(parameter);
            if (await command.ExecuteScalarAsync(ct) is string path) existing.Add(path.Replace('\\', '/'));
        }
        var newLessons = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items.OrderBy(i => i.Position))
        {
            ct.ThrowIfCancellationRequested();
            var path = ContentRepository.ValidatePath(item.RelativePath)!;
            if (existing.Contains(path)) continue;
            if (item.Hash.Length != 64 || item.Hash.Any(c => !char.IsAsciiHexDigit(c))) throw new ArgumentException("Neplatný SHA-256.");
            Guid lessonId;
            if (item.LessonId is { } selected)
            {
                if (!existingLessons.Any(l => l.Id == selected)) throw new ArgumentException("Cílová lekce nepatří k vybrané verzi.");
                lessonId = selected;
            }
            else
            {
                var title = item.NewLesson?.Trim();
                if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("Vyplňte cílovou lekci.");
                if (!newLessons.TryGetValue(title, out lessonId))
                {
                    var same = existingLessons.Where(l => string.Equals(l.Title, title, StringComparison.OrdinalIgnoreCase)).ToArray();
                    if (same.Length > 1) throw new ArgumentException("Název cílové lekce není jednoznačný.");
                    if (same.Length == 1) lessonId = same[0].Id;
                    else
                    {
                        lessonId = Guid.NewGuid();
                        var position = existingLessons.Select(l => l.Position).DefaultIfEmpty(0).Max() + 1;
                        var lesson = new Lesson(lessonId, editionId, position, title);
                        db.Lessons.Add(lesson); await db.SaveChangesAsync(ct); existingLessons.Add(lesson);
                        var pathParts = path.Split('/');
                        if (pathParts.Length > 1 && string.Equals(pathParts[0], title, StringComparison.OrdinalIgnoreCase))
                            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO local_lesson_paths(lesson_id,relative_path) VALUES({lessonId.ToString()},{pathParts[0]})", ct);
                    }
                    newLessons.Add(title, lessonId);
                }
            }
            var material = new Material(Guid.NewGuid(), editionId, lessonId, item.Kind, item.Title, null, false);
            db.Materials.Add(material); await db.SaveChangesAsync(ct);
            var key = material.Id.ToString(); var hash = item.Hash.ToLowerInvariant(); var now = DateTimeOffset.UtcNow.ToString("O");
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO local_material_paths(material_id,relative_path) VALUES({key},{path})", ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO local_material_metadata(material_id,availability,sha256,checked_at) VALUES({key},'available',{hash},{now})", ct);
            existing.Add(path);
        }
        await transaction.CommitAsync(ct);
    }
}


