namespace TeachingApp.Application.DTOs;

// Test contract only: production identifier and field semantics require verification with UPOL.
public sealed record StagCourseDto(string ExternalId, string Department, string Code, string Name);
public sealed record StagImportRow(StagCourseDto Incoming, CourseDto? Existing, string Action);
public sealed record StagImportPreview(IReadOnlyList<StagImportRow> Rows);
