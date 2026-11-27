using TeachingApp.Domain.Entities;
using TeachingApp.Domain.Enums;

namespace TeachingApp.Application.Interfaces;

public interface ICourseEditionRepository
{
    Task<CourseEdition?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CourseEdition>> GetAllAsync(
        Guid? courseId = null,
        Guid? academicYearId = null,
        SemesterType? semester = null,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(
        Guid courseId,
        Guid academicYearId,
        SemesterType semester,
        Guid? exceptId = null,
        CancellationToken cancellationToken = default);

    Task AddAsync(CourseEdition edition, CancellationToken cancellationToken = default);

    Task UpdateAsync(CourseEdition edition, CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
