using Microsoft.EntityFrameworkCore;
using TeachingApp.Application.DTOs;
using TeachingApp.Application.Interfaces;
using TeachingApp.Domain.Entities;

namespace TeachingApp.Infrastructure.Persistence;

// Shared by the new-year wizard and future course-version UI (TA-31).
public sealed class CourseEditionCopyService(IDbContextFactory<TeachingAppDbContext> factory) : ICourseEditionCopyService
{
    public async Task<AcademicYearDto> CreateYearAsync(string name, DateOnly startsOn, DateOnly endsOn,
        IReadOnlyCollection<Guid> sourceEditionIds, CancellationToken cancellationToken = default)
    {
        var year = new AcademicYear(Guid.NewGuid(), name, startsOn, endsOn);
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (await db.AcademicYears.AnyAsync(y => y.Name.ToUpper() == year.Name.ToUpper(), cancellationToken))
            throw new InvalidOperationException("Akademický rok s tímto názvem již existuje.");
        if (sourceEditionIds.Count != sourceEditionIds.Distinct().Count())
            throw new ArgumentException("Zdrojová verze byla vybrána vícekrát.");
        var sources = await db.CourseEditions.AsNoTracking().Where(e => sourceEditionIds.Contains(e.Id)).ToListAsync(cancellationToken);
        if (sources.Count != sourceEditionIds.Count) throw new KeyNotFoundException("Některá zdrojová verze již neexistuje.");
        if (sources.Select(s => s.AcademicYearId).Distinct().Count() > 1)
            throw new ArgumentException("Vybírejte verze z jednoho zdrojového akademického roku.");
        if (sources.GroupBy(s => new { s.CourseId, s.Semester }).Any(g => g.Count() > 1))
            throw new ArgumentException("Výběr obsahuje duplicitní předmět a semestr.");
        db.AcademicYears.Add(year);
        foreach (var source in sources)
        {
            var edition = new CourseEdition(Guid.NewGuid(), source.CourseId, year.Id, source.Semester, source.Name);
            db.CourseEditions.Add(edition);
            var lessons = await db.Lessons.AsNoTracking().Where(l => l.EditionId == source.Id).ToListAsync(cancellationToken);
            db.Lessons.AddRange(lessons.Select(l => new Lesson(Guid.NewGuid(), edition.Id, l.Position, l.Title, l.Outline)));
        }
        // Deliberately whitelist configuration: no enrollments, attendance, points or results.
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new AcademicYearDto(year.Id, year.Name, year.StartsOn, year.EndsOn);
    }
}
