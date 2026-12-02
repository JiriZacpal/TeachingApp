using TeachingApp.Domain.Enums;

namespace TeachingApp.Domain.Entities;

public sealed class CourseEdition
{
    private CourseEdition()
    {
        Name = string.Empty;
    }

    public CourseEdition(
        Guid id,
        Guid courseId,
        Guid academicYearId,
        SemesterType semester,
        string name,
        bool archived = false,
        CompletionType completion = CompletionType.None)
    {
        if (!Enum.IsDefined(semester))
        {
            throw new ArgumentOutOfRangeException(nameof(semester), "Neznámý typ semestru.");
        }

        Id = id;
        CourseId = courseId;
        AcademicYearId = academicYearId;
        Semester = semester;
        Update(name, archived, completion);
    }

    public Guid Id { get; private set; }

    public Guid CourseId { get; private set; }

    public Guid AcademicYearId { get; private set; }

    public SemesterType Semester { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public bool Archived { get; private set; }

    public CompletionType Completion { get; private set; }

    public Course Course { get; private set; } = null!;

    public AcademicYear AcademicYear { get; private set; } = null!;

    public void SetPeriod(Guid academicYearId, SemesterType semester)
    {
        if (academicYearId == Guid.Empty) throw new ArgumentException("Vyberte akademický rok.", nameof(academicYearId));
        SetSemester(semester);
        AcademicYearId = academicYearId;
    }

    public void SetSemester(SemesterType semester)
    {
        if (!Enum.IsDefined(semester)) throw new ArgumentOutOfRangeException(nameof(semester));
        Semester = semester;
    }

    public void Update(string name, bool archived, CompletionType? completion = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (name.Contains('\0')) throw new ArgumentException("Název nesmí obsahovat nulový znak.", nameof(name));

        if (completion.HasValue && !Enum.IsDefined(completion.Value)) throw new ArgumentOutOfRangeException(nameof(completion));
        if (completion.HasValue) Completion = completion.Value;
        Name = name.Trim();
        Archived = archived;
    }
}
