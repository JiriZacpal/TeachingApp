using Microsoft.EntityFrameworkCore;
using TeachingApp.Application.DTOs;
using TeachingApp.Domain.Entities;

namespace TeachingApp.Infrastructure.Persistence;

public sealed class StagCourseImportService(IDbContextFactory<TeachingAppDbContext> factory)
{
    public async Task<StagImportPreview> PreviewAsync(IReadOnlyList<StagCourseDto> input, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var existing = await db.Courses.AsNoTracking().ToListAsync(cancellationToken);
        return BuildPreview(input, existing);
    }

    public async Task ApplyAsync(StagImportPreview approved, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(approved);
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var existing = await db.Courses.ToListAsync(cancellationToken);
        var current = BuildPreview(approved.Rows.Select(r => r.Incoming).ToArray(), existing);
        if (!approved.Rows.SequenceEqual(current.Rows))
            throw new InvalidOperationException("Data se od náhledu změnila. Připravte a potvrďte nový náhled.");
        foreach (var row in current.Rows)
        {
            if (row.Action == "Beze změny") continue;
            var source = row.Incoming;
            if (row.Existing is null) db.Courses.Add(new Course(Guid.NewGuid(), source.Department, source.Code, source.Name, source.ExternalId));
            else existing.Single(c => c.Id == row.Existing.Id).Update(source.Department, source.Code, source.Name, source.ExternalId);
        }
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static StagImportPreview BuildPreview(IReadOnlyList<StagCourseDto> input, List<Course> existing)
    {
        ArgumentNullException.ThrowIfNull(input);
        var normalized = new List<StagCourseDto>();
        foreach (var item in input)
        {
            if (item is null || string.IsNullOrWhiteSpace(item.ExternalId) || item.ExternalId.Contains('\0'))
                throw new ArgumentException("Každý importovaný předmět musí mít platné externí ID.");
            var valid = new Course(Guid.NewGuid(), item.Department, item.Code, item.Name, item.ExternalId);
            normalized.Add(new(valid.StagId!, valid.Department, valid.Code, valid.Name));
        }
        if (normalized.GroupBy(x => x.ExternalId, StringComparer.Ordinal).Any(g => g.Count() > 1))
            throw new InvalidOperationException("Import obsahuje duplicitní externí ID.");
        if (normalized.GroupBy(x => (x.Department, x.Code)).Any(g => g.Count() > 1))
            throw new InvalidOperationException("Import obsahuje duplicitní katedru a zkratku.");
        var rows = new List<StagImportRow>();
        foreach (var item in normalized)
        {
            var course = existing.SingleOrDefault(c => c.StagId?.Trim() == item.ExternalId);
            if (existing.Any(c => c.Id != course?.Id && c.Department == item.Department && c.Code == item.Code))
                throw new InvalidOperationException($"Předmět {item.Department}/{item.Code} již existuje s jiným externím ID. Import byl zastaven.");
            var previous = course is null ? null : new CourseDto(course.Id, course.Department, course.Code, course.Name, course.StagId, course.Archived);
            var action = previous is null ? "Založit" : previous.Department == item.Department && previous.Code == item.Code && previous.Name == item.Name && previous.StagId == item.ExternalId ? "Beze změny" : "Upravit";
            rows.Add(new(item, previous, action));
        }
        return new(rows);
    }
}
