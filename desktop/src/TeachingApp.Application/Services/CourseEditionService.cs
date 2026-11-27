using TeachingApp.Application.DTOs;
using TeachingApp.Application.Interfaces;
using TeachingApp.Domain.Entities;
using TeachingApp.Domain.Enums;

namespace TeachingApp.Application.Services;

public sealed class CourseEditionService(
    ICourseEditionRepository editions,
    ICourseRepository courses,
    IAcademicYearRepository academicYears)
{
    public async Task<CourseEditionDto> CreateAsync(
        Guid courseId,
        Guid academicYearId,
        SemesterType semester,
        string name,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!Enum.IsDefined(semester))
        {
            throw new ArgumentOutOfRangeException(nameof(semester), "Neznámý typ semestru.");
        }

        await EnsureReferencesExistAsync(courseId, academicYearId, cancellationToken);

        if (await editions.ExistsAsync(courseId, academicYearId, semester, cancellationToken: cancellationToken))
        {
            throw new InvalidOperationException("Verze tohoto předmětu pro daný akademický rok a semestr již existuje.");
        }

        var edition = new CourseEdition(
            Guid.NewGuid(),
            courseId,
            academicYearId,
            semester,
            name);
        await editions.AddAsync(edition, cancellationToken);
        return ToDto(edition);
    }

    public async Task<CourseEditionDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var edition = await editions.GetByIdAsync(id, cancellationToken);
        return edition is null ? null : ToDto(edition);
    }

    public async Task<IReadOnlyList<CourseEditionDto>> GetAllAsync(
        Guid? courseId = null,
        Guid? academicYearId = null,
        SemesterType? semester = null,
        CancellationToken cancellationToken = default)
    {
        var results = await editions.GetAllAsync(courseId, academicYearId, semester, cancellationToken);
        return results.Select(ToDto).ToArray();
    }

    public async Task<CourseEditionDto> UpdateAsync(
        Guid id,
        string name,
        bool archived,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var edition = await editions.GetByIdAsync(id, cancellationToken)
            ?? throw new KeyNotFoundException($"Verze předmětu {id} nebyla nalezena.");
        edition.Update(name, archived);
        await editions.UpdateAsync(edition, cancellationToken);
        return ToDto(edition);
    }

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
        editions.DeleteAsync(id, cancellationToken);

    private async Task EnsureReferencesExistAsync(
        Guid courseId,
        Guid academicYearId,
        CancellationToken cancellationToken)
    {
        if (await courses.GetByIdAsync(courseId, cancellationToken) is null)
        {
            throw new KeyNotFoundException($"Předmět {courseId} nebyl nalezen.");
        }

        if (await academicYears.GetByIdAsync(academicYearId, cancellationToken) is null)
        {
            throw new KeyNotFoundException($"Akademický rok {academicYearId} nebyl nalezen.");
        }
    }

    private static CourseEditionDto ToDto(CourseEdition edition) =>
        new(
            edition.Id,
            edition.CourseId,
            edition.AcademicYearId,
            edition.Semester,
            edition.Name,
            edition.Archived);
}
