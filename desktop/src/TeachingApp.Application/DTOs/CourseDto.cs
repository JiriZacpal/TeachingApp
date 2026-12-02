namespace TeachingApp.Application.DTOs;

public sealed record CourseDto(Guid Id, string Department, string Code, string Name, string? StagId, bool Archived = false);
