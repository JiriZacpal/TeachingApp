using TeachingApp.Domain.Entities;

namespace TeachingApp.Application.Interfaces;

public interface ILessonRepository
{
    Task<Lesson?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Lesson>> GetByEditionAsync(Guid editionId, CancellationToken cancellationToken = default);

    Task AddAsync(Lesson lesson, CancellationToken cancellationToken = default);

    Task UpdateAsync(Lesson lesson, CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
    Task InsertAtAsync(Lesson lesson, int index, string? relativePath = null, CancellationToken cancellationToken = default);
    Task SaveDetailsAsync(Guid id, string title, string outline, string summary, string? relativePath, CancellationToken cancellationToken = default);
    Task ReorderAsync(Guid editionId, IReadOnlyList<Guid> orderedIds, CancellationToken cancellationToken = default);
}
