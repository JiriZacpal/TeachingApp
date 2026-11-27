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
        bool archived = false)
    {
        if (!Enum.IsDefined(semester))
        {
            throw new ArgumentOutOfRangeException(nameof(semester), "Neznámý typ semestru.");
        }

        Id = id;
        CourseId = courseId;
        AcademicYearId = academicYearId;
        Semester = semester;
        Update(name, archived);
    }

    public Guid Id { get; private set; }

    public Guid CourseId { get; private set; }

    public Guid AcademicYearId { get; private set; }

    public SemesterType Semester { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public bool Archived { get; private set; }

    public Course Course { get; private set; } = null!;

    public AcademicYear AcademicYear { get; private set; } = null!;

    public void Update(string name, bool archived)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        Name = name.Trim();
        Archived = archived;
    }
}
