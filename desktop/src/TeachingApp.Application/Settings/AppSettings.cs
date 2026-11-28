namespace TeachingApp.Application.Settings;

public sealed record AppSettings
{
    public string TeachingRoot { get; init; } = "";
    public string DatabasePath { get; init; } = "";
    public string? PendingDatabasePath { get; init; }
    public string VsCodePath { get; init; } = "";
    public string PythonPath { get; init; } = "";
    public Guid? SelectedAcademicYearId { get; init; }
    public TeachingApp.Domain.Enums.SemesterType SelectedSemester { get; init; } = TeachingApp.Domain.Enums.SemesterType.Winter;
}
