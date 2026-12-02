using System.Data.Common;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using TeachingApp.Application.DTOs;
using TeachingApp.Application.Interfaces;
using TeachingApp.Domain.Entities;

namespace TeachingApp.Infrastructure.Persistence.Repositories;

public sealed class ContentRepository(IDbContextFactory<TeachingAppDbContext> factory) : IContentRepository
{
    public async Task<MaterialDto> AddMaterialAsync(Guid editionId, Guid lessonId, string kind, string title, string? relativePath, Guid? sourceMaterialId = null, bool isMain = false, CancellationToken cancellationToken = default)
    {
        var material = new Material(Guid.NewGuid(), editionId, lessonId, kind, title, sourceMaterialId, isMain);
        var path = ValidatePath(relativePath);
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var id = material.Id.ToString(); var edition = editionId.ToString(); var lesson = lessonId.ToString(); var source = sourceMaterialId?.ToString();
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO materials(id,edition_id,lesson_id,kind,title,source_material_id,is_main) VALUES({id},{edition},{lesson},{material.Kind},{material.Title},{source},{isMain})", cancellationToken);
        if (path != null) await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO local_material_paths(material_id,relative_path) VALUES({id},{path})", cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO local_material_metadata(material_id) VALUES({id})", cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return new(material.Id, editionId, lessonId, kind, material.Title, sourceMaterialId, isMain, path);
    }
    public Task<IReadOnlyList<MaterialDto>> GetMaterialsAsync(Guid lessonId, CancellationToken cancellationToken = default) =>
        QueryAsync("SELECT m.id,m.edition_id,m.lesson_id,m.kind,m.title,m.source_material_id,m.is_main,p.relative_path FROM materials m LEFT JOIN local_material_paths p ON p.material_id=m.id WHERE m.lesson_id=@id AND NOT EXISTS (SELECT 1 FROM local_material_state s WHERE s.material_id=m.id AND s.removed=1) ORDER BY m.title,m.id", lessonId, r =>
            new MaterialDto(Guid.Parse(r.GetString(0)), Guid.Parse(r.GetString(1)), Guid.Parse(r.GetString(2)), r.GetString(3), r.GetString(4), r.IsDBNull(5) ? null : Guid.Parse(r.GetString(5)), r.GetInt64(6) != 0, r.IsDBNull(7) ? null : r.GetString(7)), cancellationToken);
    public async Task<MaterialRevisionDto> AddRevisionAsync(Guid materialId, string sha256, string? storageKey = null, CancellationToken cancellationToken = default)
    {
        var hash = ValidateHash(sha256); var id = Guid.NewGuid(); var created = DateTimeOffset.UtcNow;
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO material_revisions(id,material_id,sha256,storage_key,created_at) VALUES({id.ToString()},{materialId.ToString()},{hash},{storageKey},{created.ToString("O")})", cancellationToken);
        return new(id, materialId, hash, storageKey, created);
    }
    public Task<IReadOnlyList<MaterialRevisionDto>> GetRevisionsAsync(Guid materialId, CancellationToken cancellationToken = default) =>
        QueryAsync("SELECT id,material_id,sha256,storage_key,created_at FROM material_revisions WHERE material_id=@id ORDER BY created_at,id", materialId, r => new MaterialRevisionDto(Guid.Parse(r.GetString(0)), Guid.Parse(r.GetString(1)), r.GetString(2), r.IsDBNull(3) ? null : r.GetString(3), ParseDate(r.GetString(4))), cancellationToken);
    public async Task SaveMetadataAsync(MaterialLocalMetadataDto metadata, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        if (metadata.Availability is not ("unknown" or "available" or "missing" or "inaccessible")) throw new ArgumentException("Neznámý stav dostupnosti.");
        var hash = metadata.Sha256 == null ? null : ValidateHash(metadata.Sha256);
        var time = metadata.CheckedAt?.ToUniversalTime().ToString("O"); var id = metadata.MaterialId.ToString();
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO local_material_metadata(material_id,availability,sha256,checked_at,publish_requested) VALUES({id},{metadata.Availability},{hash},{time},{metadata.PublishRequested}) ON CONFLICT(material_id) DO UPDATE SET availability=excluded.availability,sha256=excluded.sha256,checked_at=excluded.checked_at,publish_requested=excluded.publish_requested", cancellationToken);
    }
    public async Task<MaterialLocalMetadataDto?> GetMetadataAsync(Guid materialId, CancellationToken cancellationToken = default) =>
        (await QueryAsync("SELECT material_id,availability,sha256,checked_at,publish_requested FROM local_material_metadata WHERE material_id=@id", materialId, r => new MaterialLocalMetadataDto(Guid.Parse(r.GetString(0)), r.GetString(1), r.IsDBNull(2) ? null : r.GetString(2), r.IsDBNull(3) ? null : ParseDate(r.GetString(3)), r.GetInt64(4) != 0), cancellationToken)).SingleOrDefault();
    public async Task AddExportAsync(LocalExportRecordDto record, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(record); if (record.Id == Guid.Empty || record.MaterialId == Guid.Empty || record.RevisionId == Guid.Empty) throw new ArgumentException("Neplatné identifikátory exportu.");
        ArgumentException.ThrowIfNullOrWhiteSpace(record.Profile);
        if (record.Profile.Contains('\0')) throw new ArgumentException("Neplatný profil exportu.");
        if (record.Result is not ("succeeded" or "failed" or "cancelled")) throw new ArgumentException("Neplatný výsledek exportu.");
        var fingerprint = ValidateHash(record.InputFingerprint); var path = ValidatePath(record.OutputRelativePath); var revision = record.RevisionId?.ToString();
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO local_export_records(id,material_id,revision_id,profile,input_fingerprint,result,output_relative_path,completed_at) VALUES({record.Id.ToString()},{record.MaterialId.ToString()},{revision},{record.Profile.Trim()},{fingerprint},{record.Result},{path},{record.CompletedAt.ToUniversalTime().ToString("O")})", cancellationToken);
    }
    public Task<IReadOnlyList<LocalExportRecordDto>> GetExportsAsync(Guid materialId, CancellationToken cancellationToken = default) =>
        QueryAsync("SELECT id,material_id,revision_id,profile,input_fingerprint,result,output_relative_path,completed_at FROM local_export_records WHERE material_id=@id ORDER BY completed_at,id", materialId, r => new LocalExportRecordDto(Guid.Parse(r.GetString(0)), Guid.Parse(r.GetString(1)), r.IsDBNull(2) ? null : Guid.Parse(r.GetString(2)), r.GetString(3), r.GetString(4), r.GetString(5), r.IsDBNull(6) ? null : r.GetString(6), ParseDate(r.GetString(7))), cancellationToken);
    public async Task SetLessonPathAsync(Guid lessonId, string? relativePath, CancellationToken cancellationToken = default)
    {
        var path = ValidatePath(relativePath); await using var db = await factory.CreateDbContextAsync(cancellationToken);
        if (!await db.Lessons.AnyAsync(l => l.Id == lessonId, cancellationToken)) throw new KeyNotFoundException("Lekce neexistuje.");
        if (path == null) await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM local_lesson_paths WHERE lesson_id={lessonId.ToString()}", cancellationToken);
        else await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO local_lesson_paths(lesson_id,relative_path) VALUES({lessonId.ToString()},{path}) ON CONFLICT(lesson_id) DO UPDATE SET relative_path=excluded.relative_path", cancellationToken);
    }
    public async Task<string?> GetLessonPathAsync(Guid lessonId, CancellationToken cancellationToken = default) =>
        (await QueryAsync("SELECT relative_path FROM local_lesson_paths WHERE lesson_id=@id", lessonId, r => r.GetString(0), cancellationToken)).SingleOrDefault();
    private async Task<IReadOnlyList<T>> QueryAsync<T>(string sql, Guid id, Func<DbDataReader, T> map, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken); var connection = db.Database.GetDbConnection(); await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand(); command.CommandText = sql; var parameter = command.CreateParameter(); parameter.ParameterName = "@id"; parameter.Value = id.ToString(); command.Parameters.Add(parameter);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken); var result = new List<T>();
        while (await reader.ReadAsync(cancellationToken)) result.Add(map(reader)); return result;
    }
    private static DateTimeOffset ParseDate(string value) => DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
    private static string ValidateHash(string value)
    {
        if (value == null || value.Length != 64 || value.Any(c => !char.IsAsciiHexDigit(c))) throw new ArgumentException("Hash musí být SHA-256 v hexadecimálním tvaru.");
        return value.ToLowerInvariant();
    }
    internal static string? ValidatePath(string? value)
    {
        if (value == null) return null;
        if (string.IsNullOrWhiteSpace(value) || Path.IsPathRooted(value) || value.Contains(':') || value.Contains('\0')) throw new ArgumentException("Cesta musí být neprázdná relativní cesta.");
        var parts = value.Split(['/', '\\']);
        if (parts.Any(p => p.Length == 0 || p is "." or ".." || p.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)) throw new ArgumentException("Cesta obsahuje neplatný segment.");
        return string.Join('/', parts);
    }
}

