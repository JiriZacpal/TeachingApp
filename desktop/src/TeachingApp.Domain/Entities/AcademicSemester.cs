using TeachingApp.Domain.Enums;

namespace TeachingApp.Domain.Entities;

public sealed class AcademicSemester
{
    private AcademicSemester() { }
    public AcademicSemester(Guid academicYearId, SemesterType semester, DateOnly teachingStart,
        DateOnly teachingEnd, DateOnly examStart, DateOnly examEnd)
    {
        if (!Enum.IsDefined(semester)) throw new ArgumentException("Neplatný semestr.");
        if (teachingStart > teachingEnd || teachingEnd >= examStart || examStart > examEnd)
            throw new ArgumentException("Výuka musí začínat před svým koncem; zkouškové musí následovat po výuce a mít platný konec.");
        AcademicYearId = academicYearId; Semester = semester;
        TeachingStart = teachingStart; TeachingEnd = teachingEnd; ExamStart = examStart; ExamEnd = examEnd;
    }
    public Guid AcademicYearId { get; private set; }
    public SemesterType Semester { get; private set; }
    public DateOnly TeachingStart { get; private set; }
    public DateOnly TeachingEnd { get; private set; }
    public DateOnly ExamStart { get; private set; }
    public DateOnly ExamEnd { get; private set; }
}
