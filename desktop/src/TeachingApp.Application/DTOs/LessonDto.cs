namespace TeachingApp.Application.DTOs;
public sealed record LessonDto(Guid Id, Guid EditionId, int Position, string Title, string Outline, string? RelativePath, string Summary = "");
