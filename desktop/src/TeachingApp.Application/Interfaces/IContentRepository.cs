using TeachingApp.Application.DTOs;
namespace TeachingApp.Application.Interfaces;
public interface IContentRepository
{
    Task<MaterialDto> AddMaterialAsync(Guid editionId, Guid lessonId, string kind, string title, string? relativePath, Guid? sourceMaterialId = null, bool isMain = false, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<MaterialDto>> GetMaterialsAsync(Guid lessonId, CancellationToken cancellationToken = default);
    Task<MaterialRevisionDto> AddRevisionAsync(Guid materialId, string sha256, string? storageKey = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<MaterialRevisionDto>> GetRevisionsAsync(Guid materialId, CancellationToken cancellationToken = default);
    Task SaveMetadataAsync(MaterialLocalMetadataDto metadata, CancellationToken cancellationToken = default);
    Task<MaterialLocalMetadataDto?> GetMetadataAsync(Guid materialId, CancellationToken cancellationToken = default);
    Task AddExportAsync(LocalExportRecordDto record, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<LocalExportRecordDto>> GetExportsAsync(Guid materialId, CancellationToken cancellationToken = default);
    Task SetLessonPathAsync(Guid lessonId, string? relativePath, CancellationToken cancellationToken = default);
    Task<string?> GetLessonPathAsync(Guid lessonId, CancellationToken cancellationToken = default);
}
