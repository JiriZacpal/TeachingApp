namespace TeachingApp.Application.DTOs;

public sealed record MaterialDto(Guid Id, Guid EditionId, Guid LessonId, string Kind, string Title, Guid? SourceMaterialId, bool IsMain, string? RelativePath);
public sealed record MaterialRevisionDto(Guid Id, Guid MaterialId, string Sha256, string? StorageKey, DateTimeOffset CreatedAt);
public sealed record MaterialLocalMetadataDto(Guid MaterialId, string Availability, string? Sha256, DateTimeOffset? CheckedAt, bool PublishRequested);
public sealed record LocalExportRecordDto(Guid Id, Guid MaterialId, Guid? RevisionId, string Profile, string InputFingerprint, string Result, string? OutputRelativePath, DateTimeOffset CompletedAt);
