using Microsoft.EntityFrameworkCore;
using TeachingApp.Application.Interfaces;
using TeachingApp.Domain.Entities;

namespace TeachingApp.Infrastructure.Persistence.Repositories;

public sealed class AcademicYearRepository(IDbContextFactory<TeachingAppDbContext> contextFactory)
    : IAcademicYearRepository
{
    public async Task<AcademicYear?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.AcademicYears.AsNoTracking().FirstOrDefaultAsync(
            year => year.Id == id,
            cancellationToken);
    }

    public async Task<IReadOnlyList<AcademicYear>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.AcademicYears.AsNoTracking()
            .OrderBy(year => year.StartsOn)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> ExistsWithNameAsync(
        string name,
        Guid? exceptId = null,
        CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.AcademicYears.AnyAsync(
            year => year.Name.ToUpper() == name.ToUpper() && (!exceptId.HasValue || year.Id != exceptId.Value),
            cancellationToken);
    }

    public async Task AddAsync(AcademicYear academicYear, CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        context.AcademicYears.Add(academicYear);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(AcademicYear academicYear, CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var existing = await context.AcademicYears.FindAsync(new object[] { academicYear.Id }, cancellationToken)
            ?? throw new KeyNotFoundException($"Akademický rok {academicYear.Id} nebyl nalezen.");
        if (await context.AcademicSemesters.AnyAsync(s => s.AcademicYearId == academicYear.Id &&
            (s.TeachingStart < academicYear.StartsOn || s.ExamEnd > academicYear.EndsOn), cancellationToken))
            throw new ArgumentException("Rozsah roku nesmí vyloučit uložené semestry. Nejprve upravte jejich termíny.");
        context.Entry(existing).CurrentValues.SetValues(academicYear);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var academicYear = await context.AcademicYears.FindAsync(new object[] { id }, cancellationToken)
            ?? throw new KeyNotFoundException($"Akademický rok {id} nebyl nalezen.");
        academicYear.SetArchived(true);
        await context.SaveChangesAsync(cancellationToken);
    }
}
