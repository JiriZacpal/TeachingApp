using TeachingApp.Application.DTOs;
using TeachingApp.Application.Interfaces;
using TeachingApp.Domain.Entities;

namespace TeachingApp.Application.Services;

public sealed class CourseService(ICourseRepository repository)
{
    public async Task<CourseDto> CreateAsync(
        string department,
        string code,
        string name,
        string? stagId = null,
        CancellationToken cancellationToken = default, bool archived = false)
    {
        Validate(department, code, name);
        department = department.Trim().ToUpperInvariant();
        code = code.Trim().ToUpperInvariant();
        name = name.Trim();
        stagId = NormalizeOptional(stagId);

        if (await repository.ExistsWithDepartmentAndCodeAsync(department, code, cancellationToken: cancellationToken))
        {
            throw new InvalidOperationException($"Předmět {department}/{code} již existuje.");
        }

        if (stagId is not null &&
            await repository.ExistsWithStagIdAsync(stagId, cancellationToken: cancellationToken))
        {
            throw new InvalidOperationException($"Externí identifikátor STAG „{stagId}“ již existuje.");
        }

        var course = new Course(Guid.NewGuid(), department, code, name, stagId);
        course.SetArchived(archived);
        await repository.AddAsync(course, cancellationToken);
        return ToDto(course);
    }

    public async Task<CourseDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var course = await repository.GetByIdAsync(id, cancellationToken);
        return course is null ? null : ToDto(course);
    }

    public async Task<IReadOnlyList<CourseDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var courses = await repository.GetAllAsync(cancellationToken);
        return courses.Select(ToDto).ToArray();
    }

    public async Task<CourseDto> UpdateAsync(
        Guid id,
        string department,
        string code,
        string name,
        string? stagId = null,
        CancellationToken cancellationToken = default, bool? archived = null)
    {
        Validate(department, code, name);
        department = department.Trim().ToUpperInvariant();
        code = code.Trim().ToUpperInvariant();
        name = name.Trim();
        stagId = NormalizeOptional(stagId);
        var course = await repository.GetByIdAsync(id, cancellationToken)
            ?? throw new KeyNotFoundException($"Předmět {id} nebyl nalezen.");

        if (await repository.ExistsWithDepartmentAndCodeAsync(department, code, id, cancellationToken))
        {
            throw new InvalidOperationException($"Předmět {department}/{code} již existuje.");
        }

        if (stagId is not null && await repository.ExistsWithStagIdAsync(stagId, id, cancellationToken))
        {
            throw new InvalidOperationException($"Externí identifikátor STAG „{stagId}“ již existuje.");
        }

        course.Update(department, code, name, stagId);
        if (archived.HasValue) course.SetArchived(archived.Value);
        await repository.UpdateAsync(course, cancellationToken);
        return ToDto(course);
    }

    public async Task SetArchivedAsync(Guid id, bool archived, CancellationToken cancellationToken = default)
    {
        var course = await repository.GetByIdAsync(id, cancellationToken) ?? throw new KeyNotFoundException("Předmět nebyl nalezen.");
        course.SetArchived(archived);
        await repository.UpdateAsync(course, cancellationToken);
    }
    public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default) => SetArchivedAsync(id, true, cancellationToken);

    public Task DeletePermanentlyAsync(Guid id, CancellationToken cancellationToken = default) =>
        repository.DeleteAsync(id, cancellationToken);

    private static CourseDto ToDto(Course course) =>
        new(course.Id, course.Department, course.Code, course.Name, course.StagId, course.Archived);

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void Validate(string department, string code, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(department);
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
    }
}
