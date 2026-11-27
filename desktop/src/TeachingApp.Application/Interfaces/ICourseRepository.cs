using TeachingApp.Domain.Entities;

namespace TeachingApp.Application.Interfaces;

public interface ICourseRepository
{
    Task<Course?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Course>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<bool> ExistsWithDepartmentAndCodeAsync(
        string department,
        string code,
        Guid? exceptId = null,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsWithStagIdAsync(
        string stagId,
        Guid? exceptId = null,
        CancellationToken cancellationToken = default);

    Task AddAsync(Course course, CancellationToken cancellationToken = default);

    Task UpdateAsync(Course course, CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
