using TeachingApp.Application.DTOs;
using TeachingApp.Application.Interfaces;
using TeachingApp.Domain.Entities;

namespace TeachingApp.Application.Services;

public sealed class AcademicYearService(IAcademicYearRepository repository)
{
    public async Task<AcademicYearDto> CreateAsync(
        string name,
        DateOnly startsOn,
        DateOnly endsOn,
        CancellationToken cancellationToken = default)
    {
        Validate(name, startsOn, endsOn);
        var normalizedName = name.Trim();

        if (await repository.ExistsWithNameAsync(normalizedName, cancellationToken: cancellationToken))
        {
            throw new InvalidOperationException($"Akademický rok „{normalizedName}“ již existuje.");
        }

        var academicYear = new AcademicYear(Guid.NewGuid(), normalizedName, startsOn, endsOn);
        await repository.AddAsync(academicYear, cancellationToken);
        return ToDto(academicYear);
    }

    public async Task<AcademicYearDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var academicYear = await repository.GetByIdAsync(id, cancellationToken);
        return academicYear is null ? null : ToDto(academicYear);
    }

    public async Task<IReadOnlyList<AcademicYearDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var academicYears = await repository.GetAllAsync(cancellationToken);
        return academicYears.Select(ToDto).ToArray();
    }

    public async Task<AcademicYearDto> UpdateAsync(
        Guid id,
        string name,
        DateOnly startsOn,
        DateOnly endsOn,
        CancellationToken cancellationToken = default)
    {
        Validate(name, startsOn, endsOn);
        var normalizedName = name.Trim();
        var academicYear = await repository.GetByIdAsync(id, cancellationToken)
            ?? throw new KeyNotFoundException($"Akademický rok {id} nebyl nalezen.");

        if (academicYear.Archived)
            throw new InvalidOperationException("Archivovaný rok nejprve obnovte.");

        if (await repository.ExistsWithNameAsync(normalizedName, id, cancellationToken))
        {
            throw new InvalidOperationException($"Akademický rok „{normalizedName}“ již existuje.");
        }

        academicYear.Update(normalizedName, startsOn, endsOn);
        await repository.UpdateAsync(academicYear, cancellationToken);
        return ToDto(academicYear);
    }

    public async Task SetArchivedAsync(Guid id, bool archived, CancellationToken cancellationToken = default)
    {
        var year = await repository.GetByIdAsync(id, cancellationToken)
            ?? throw new KeyNotFoundException("Akademický rok nebyl nalezen.");
        year.SetArchived(archived);
        await repository.UpdateAsync(year, cancellationToken);
    }

    // Keep history even when older callers request deletion.
    public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
        SetArchivedAsync(id, true, cancellationToken);

    private static AcademicYearDto ToDto(AcademicYear academicYear) =>
        new(academicYear.Id, academicYear.Name, academicYear.StartsOn, academicYear.EndsOn, academicYear.Archived);

    private static void Validate(string name, DateOnly startsOn, DateOnly endsOn)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if (startsOn > endsOn)
        {
            throw new ArgumentException("Datum začátku musí předcházet datu konce.", nameof(startsOn));
        }
    }
}
