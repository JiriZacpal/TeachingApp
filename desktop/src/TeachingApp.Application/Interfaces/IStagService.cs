using TeachingApp.Application.DTOs;
namespace TeachingApp.Application.Interfaces;
public interface IStagService
{
    Task<IReadOnlyList<StagCourseDto>> GetCoursesAsync(CancellationToken cancellationToken = default);
}
