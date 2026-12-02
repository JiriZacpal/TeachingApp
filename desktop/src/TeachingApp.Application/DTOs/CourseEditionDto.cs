using TeachingApp.Domain.Enums;

namespace TeachingApp.Application.DTOs;

public sealed record CourseEditionDto(
    Guid Id,
    Guid CourseId,
    Guid AcademicYearId,
    SemesterType Semester,
    string Name,
    bool Archived,
    CompletionType Completion = CompletionType.None);
