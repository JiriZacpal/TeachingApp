using System.Windows;
using System.Windows.Controls;
using TeachingApp.Application.DTOs;
using TeachingApp.Application.Services;
using TeachingApp.Desktop.Services;
using TeachingApp.Domain.Enums;

namespace TeachingApp.Desktop.Features.Lessons;

public partial class CourseWorkspaceView : UserControl
{
    private readonly CourseService courses;
    private readonly CourseEditionService editions;
    private readonly AcademicYearService years;
    private readonly PeriodSelectionService period;
    private readonly LessonsView lessonView;
    private CourseOption? activeCourse;
    private bool revertingCourse;
    public CourseWorkspaceView(CourseService courses, CourseEditionService editions, AcademicYearService years, PeriodSelectionService period, LessonsView lessonView)
    {
        this.courses = courses; this.editions = editions; this.years = years; this.period = period; this.lessonView = lessonView;
        InitializeComponent(); LessonContent.Content = lessonView;
    }
    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var courseData = (await courses.GetAllAsync()).Where(c => !c.Archived).ToDictionary(c => c.Id);
            var yearData = (await years.GetAllAsync()).Where(y => !y.Archived).ToDictionary(y => y.Id);
            var options = (await editions.GetAllAsync()).Where(e => !e.Archived && courseData.ContainsKey(e.CourseId) && yearData.ContainsKey(e.AcademicYearId))
                .Select(e => new CourseOption(e, courseData[e.CourseId], yearData[e.AcademicYearId]))
                .OrderBy(c => c.Course.Department).ThenBy(c => c.Course.Code).ThenByDescending(c => c.Year.StartsOn).ThenBy(c => c.Edition.Semester).ToArray();
            CoursePicker.ItemsSource = options;
            CoursePicker.SelectedItem = options.FirstOrDefault(o => o.Edition.AcademicYearId == period.SelectedYear?.Id && o.Edition.Semester == period.SelectedSemester.Value) ?? options.FirstOrDefault();
            Status.Text = options.Length == 0 ? "Nejsou evidovány žádné aktivní verze předmětů." : "";
            if (options.Length == 0) await lessonView.SelectEditionAsync(null);
        }
        catch (Exception ex) { Status.Text = "Kurzy se nepodařilo načíst: " + ex.Message; }
    }
    private async void CourseChanged(object sender, SelectionChangedEventArgs e)
    {
        if (revertingCourse) return;
        var next = CoursePicker.SelectedItem as CourseOption;
        if (activeCourse != null && next?.Edition.Id != activeCourse.Edition.Id && !lessonView.CanLeave())
        {
            revertingCourse = true; CoursePicker.SelectedItem = activeCourse; revertingCourse = false; return;
        }
        if (activeCourse != null && next?.Edition.Id != activeCourse.Edition.Id) lessonView.DiscardEditor();
        activeCourse = next;
        await lessonView.SelectEditionAsync(next?.Edition.Id);
    }
    public bool CanLeave() => lessonView.CanLeave();
    private sealed record CourseOption(CourseEditionDto Edition, CourseDto Course, AcademicYearDto Year)
    {
        public string Label => $"{Course.Department}/{Course.Code} – {Course.Name} · {Year.Name} · {(Edition.Semester == SemesterType.Winter ? "ZS" : "LS")}";
    }
}


