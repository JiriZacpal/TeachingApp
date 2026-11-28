namespace TeachingApp.Application.DTOs;

public sealed record AcademicYearDto(Guid Id, string Name, DateOnly StartsOn, DateOnly EndsOn, bool Archived = false);
