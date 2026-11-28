using TeachingApp.Application.Interfaces;
using TeachingApp.Domain.Entities;
using TeachingApp.Domain.Enums;

namespace TeachingApp.Application.Services;

public sealed class AcademicSemesterService(IAcademicSemesterRepository semesters, IAcademicYearRepository years)
{
    public Task<IReadOnlyList<AcademicSemester>> GetByYearAsync(Guid yearId, CancellationToken cancellationToken = default) =>
        semesters.GetByYearAsync(yearId, cancellationToken);

    public async Task SaveAsync(Guid yearId, SemesterType type, DateOnly teachingStart, DateOnly teachingEnd,
        DateOnly examStart, DateOnly examEnd, CancellationToken cancellationToken = default)
    {
        var year = await years.GetByIdAsync(yearId, cancellationToken) ?? throw new KeyNotFoundException("Rok nebyl nalezen.");
        if (year.Archived) throw new InvalidOperationException("Archivovaný rok nejprve obnovte.");
        var semester = new AcademicSemester(yearId, type, teachingStart, teachingEnd, examStart, examEnd);
        if (teachingStart < year.StartsOn || examEnd > year.EndsOn)
            throw new ArgumentException("Výuka a zkouškové musí ležet uvnitř akademického roku.");
        var others = await semesters.GetByYearAsync(yearId, cancellationToken);
        if (others.Any(other => other.Semester != type && teachingStart <= other.ExamEnd && other.TeachingStart <= examEnd))
            throw new ArgumentException("Období ZS a LS se nesmějí překrývat.");
        await semesters.SaveAsync(semester, cancellationToken);
    }
}
