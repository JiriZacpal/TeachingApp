using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using TeachingApp.Application.Interfaces;
using TeachingApp.Domain.Entities;
using TeachingApp.Domain.Enums;

namespace TeachingApp.Infrastructure.Persistence.Repositories;

public sealed class CourseEditionRepository(IDbContextFactory<TeachingAppDbContext> contextFactory)
    : ICourseEditionRepository
{
    public async Task<CourseEdition?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.CourseEditions.AsNoTracking().FirstOrDefaultAsync(
            edition => edition.Id == id,
            cancellationToken);
    }

    public async Task<IReadOnlyList<CourseEdition>> GetAllAsync(
        Guid? courseId = null,
        Guid? academicYearId = null,
        SemesterType? semester = null,
        CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var query = context.CourseEditions.AsNoTracking().AsQueryable();

        if (courseId.HasValue)
        {
            query = query.Where(edition => edition.CourseId == courseId.Value);
        }

        if (academicYearId.HasValue)
        {
            query = query.Where(edition => edition.AcademicYearId == academicYearId.Value);
        }

        if (semester.HasValue)
        {
            query = query.Where(edition => edition.Semester == semester.Value);
        }

        return await query
            .OrderBy(edition => edition.AcademicYearId)
            .ThenBy(edition => edition.Semester)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> ExistsAsync(
        Guid courseId,
        Guid academicYearId,
        SemesterType semester,
        Guid? exceptId = null,
        CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.CourseEditions.AnyAsync(
            edition => edition.CourseId == courseId &&
                       edition.AcademicYearId == academicYearId &&
                       edition.Semester == semester &&
                       (!exceptId.HasValue || edition.Id != exceptId.Value),
            cancellationToken);
    }

    public async Task AddAsync(CourseEdition edition, CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        context.CourseEditions.Add(edition);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(CourseEdition edition, CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var existing = await context.CourseEditions.FindAsync(new object[] { edition.Id }, cancellationToken)
            ?? throw new KeyNotFoundException($"Verze předmětu {edition.Id} nebyla nalezena.");
        context.Entry(existing).CurrentValues.SetValues(edition);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var edition = await context.CourseEditions.FindAsync(new object[] { id }, cancellationToken)
            ?? throw new KeyNotFoundException($"Verze předmětu {id} nebyla nalezena.");
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        // The path is only a local mapping; no filesystem content is deleted.
        await context.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM local_course_paths WHERE edition_id = {id.ToString()}", cancellationToken);
        context.CourseEditions.Remove(edition);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteExtendedErrorCode: 787 })
        {
            throw new InvalidOperationException("Verze obsahuje navázaná data. Odstraňte je nejprve, nebo verzi archivujte.", ex);
        }
    }
}
