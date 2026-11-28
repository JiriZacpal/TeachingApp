using TeachingApp.Domain.Entities;

namespace TeachingApp.Application.Interfaces;

public interface IAcademicSemesterRepository
{
    Task<IReadOnlyList<AcademicSemester>> GetByYearAsync(Guid yearId, CancellationToken cancellationToken = default);
    Task SaveAsync(AcademicSemester semester, CancellationToken cancellationToken = default);
}
