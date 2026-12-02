using TeachingApp.Application.DTOs;
using TeachingApp.Domain.Enums;

namespace TeachingApp.Application.Interfaces;

public interface ICourseEditionCopyService
{
    Task<CourseEditionDto> CopyAsync(Guid sourceId, Guid targetYearId, SemesterType semester, CancellationToken cancellationToken = default);
    Task<CourseEditionDto> CopyToFolderAsync(Guid sourceId, Guid targetYearId, SemesterType semester, string targetRelativePath, CancellationToken cancellationToken = default);
    Task<AcademicYearDto> CreateYearAsync(string name, DateOnly startsOn, DateOnly endsOn,
        IReadOnlyCollection<Guid> sourceEditionIds, CancellationToken cancellationToken = default);
    Task<AcademicYearDto> CreateYearWithFoldersAsync(string name, DateOnly startsOn, DateOnly endsOn,
        IReadOnlyCollection<Guid> sourceEditionIds, IReadOnlyDictionary<Guid, string> targetFolders, CancellationToken cancellationToken = default);
}
