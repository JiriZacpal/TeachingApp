using TeachingApp.Application.DTOs;

namespace TeachingApp.Application.Interfaces;

public interface ICourseEditionCopyService
{
    Task<AcademicYearDto> CreateYearAsync(string name, DateOnly startsOn, DateOnly endsOn,
        IReadOnlyCollection<Guid> sourceEditionIds, CancellationToken cancellationToken = default);
}
