using Microsoft.EntityFrameworkCore;
using TeachingApp.Application.Interfaces;
using TeachingApp.Domain.Entities;

namespace TeachingApp.Infrastructure.Persistence.Repositories;

public sealed class AcademicSemesterRepository(IDbContextFactory<TeachingAppDbContext> factory) : IAcademicSemesterRepository
{
    public async Task<IReadOnlyList<AcademicSemester>> GetByYearAsync(Guid yearId, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.AcademicSemesters.AsNoTracking().Where(s => s.AcademicYearId == yearId).ToListAsync(cancellationToken);
    }
    public async Task SaveAsync(AcademicSemester semester, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var existing = await db.AcademicSemesters.FindAsync([semester.AcademicYearId, semester.Semester], cancellationToken);
        if (existing is null) db.AcademicSemesters.Add(semester);
        else db.Entry(existing).CurrentValues.SetValues(semester);
        await db.SaveChangesAsync(cancellationToken);
    }
}
