using TeachingApp.Application.DTOs;
using TeachingApp.Application.Interfaces;
using TeachingApp.Domain.Entities;
namespace TeachingApp.Application.Services;
public sealed class LessonService(ILessonRepository lessons, IContentRepository content)
{
    public async Task<LessonDto> CreateAsync(Guid editionId, int position, string title, string outline = "", CancellationToken cancellationToken = default)
    {
        if (editionId == Guid.Empty) throw new ArgumentException("Vyberte verzi předmětu.", nameof(editionId));
        var lesson = new Lesson(Guid.NewGuid(), editionId, position, title, outline);
        await lessons.AddAsync(lesson, cancellationToken);
        return new(lesson.Id, lesson.EditionId, lesson.Position, lesson.Title, lesson.Outline, null);
    }
    public async Task<IReadOnlyList<LessonDto>> GetByEditionAsync(Guid editionId, CancellationToken cancellationToken = default)
    {
        var result = new List<LessonDto>();
        foreach (var lesson in await lessons.GetByEditionAsync(editionId, cancellationToken))
            result.Add(new(lesson.Id, lesson.EditionId, lesson.Position, lesson.Title, lesson.Outline, await content.GetLessonPathAsync(lesson.Id, cancellationToken), lesson.Summary));
        return result;
    }
    public async Task<LessonDto> InsertAsync(Guid editionId, int index, string title, string outline = "", string? relativePath = null, string summary = "", CancellationToken cancellationToken = default)
    {
        var lesson = new Lesson(Guid.NewGuid(), editionId, index + 1, title, outline, summary);
        await lessons.InsertAtAsync(lesson, index, relativePath, cancellationToken);
        return new(lesson.Id, editionId, lesson.Position, lesson.Title, lesson.Outline, relativePath, lesson.Summary);
    }
    public Task SaveAsync(Guid id, string title, string outline, string summary, string? relativePath, CancellationToken cancellationToken = default) => lessons.SaveDetailsAsync(id, title, outline, summary, relativePath, cancellationToken);
    public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default) => lessons.DeleteAsync(id, cancellationToken);
    public Task ReorderAsync(Guid editionId, IReadOnlyList<Guid> orderedIds, CancellationToken cancellationToken = default) => lessons.ReorderAsync(editionId, orderedIds, cancellationToken);
    public Task SetDirectoryAsync(Guid lessonId, string? path, CancellationToken cancellationToken = default) => content.SetLessonPathAsync(lessonId, path, cancellationToken);
}
