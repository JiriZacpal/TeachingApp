using TeachingApp.Domain.Entities;

namespace TeachingApp.Application.Interfaces;

public interface IAcademicYearRepository
{
    Task<AcademicYear?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AcademicYear>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<bool> ExistsWithNameAsync(
        string name,
        Guid? exceptId = null,
        CancellationToken cancellationToken = default);

    Task AddAsync(AcademicYear academicYear, CancellationToken cancellationToken = default);

    Task UpdateAsync(AcademicYear academicYear, CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
