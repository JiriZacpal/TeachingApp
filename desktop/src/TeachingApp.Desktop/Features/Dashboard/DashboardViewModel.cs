using CommunityToolkit.Mvvm.ComponentModel;
using TeachingApp.Application.Services;
using TeachingApp.Application.Interfaces;
using TeachingApp.Application.DTOs;
using TeachingApp.Desktop.Services;
using System.Collections.ObjectModel;

namespace TeachingApp.Desktop.Features.Dashboard;

public sealed partial class DashboardViewModel : ObservableObject
{
    private readonly AcademicYearService _academicYearService;
    private readonly CourseService _courseService;
    private readonly CourseEditionService _editionService;
    private readonly ILessonRepository _lessonRepository;
    private readonly PeriodSelectionService? _period;
    private int _loadVersion;
    public ObservableCollection<CourseEditionDto> Editions { get; } = [];

    [ObservableProperty]
    private string _currentAcademicYear = "Načítání...";

    [ObservableProperty]
    private int _courseCount;

    [ObservableProperty]
    private int _editionCount;

    [ObservableProperty]
    private int _lessonCount;

    [ObservableProperty]
    private string _taskCountText = "—";

    [ObservableProperty]
    private string _statusText = "Načítám údaje";

    [ObservableProperty]
    private string _statusDetail = "Probíhá načtení místní databáze.";

    [ObservableProperty]
    private bool _isLoading;

    public DashboardViewModel(
        AcademicYearService academicYearService,
        CourseService courseService,
        CourseEditionService editionService,
        ILessonRepository lessonRepository,
        PeriodSelectionService? period = null)
    {
        _academicYearService = academicYearService;
        _courseService = courseService;
        _editionService = editionService;
        _lessonRepository = lessonRepository;
        _period = period;
        if (period != null) period.Changed += (_, _) => _ = LoadAsync();
    }

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        var version = ++_loadVersion;
        var selectedYear = _period?.SelectedYear;
        var selectedSemester = _period?.SelectedSemester;

        try
        {
            IsLoading = true;
            StatusText = "Načítám údaje";
            Editions.Clear();
            CourseCount = EditionCount = LessonCount = 0;

            var academicYearsTask = _academicYearService.GetAllAsync(cancellationToken);
            var coursesTask = _courseService.GetAllAsync(cancellationToken);
            var editionsTask = _editionService.GetAllAsync(academicYearId: selectedYear?.Id,
                semester: selectedSemester?.Value, cancellationToken: cancellationToken);
            await Task.WhenAll(academicYearsTask, coursesTask, editionsTask);

            var academicYears = await academicYearsTask;
            var courses = await coursesTask;
            var editions = _period != null && selectedYear is null ? [] : await editionsTask;
            var lessonCounts = await Task.WhenAll(editions.Select(edition =>
                _lessonRepository.GetByEditionAsync(edition.Id, cancellationToken)));
            var lessonCount = lessonCounts.Sum(lessons => lessons.Count);
            var today = DateOnly.FromDateTime(DateTime.Today);
            var currentYear = academicYears.FirstOrDefault(year =>
                year.StartsOn <= today && today <= year.EndsOn);
            currentYear ??= academicYears
                .OrderByDescending(year => year.StartsOn)
                .FirstOrDefault();
            if (version != _loadVersion) return;
            if (_period != null) currentYear = selectedYear;

            CurrentAcademicYear = currentYear?.Name ?? "Není evidován";
            CourseCount = _period == null ? courses.Count : editions.Select(e => e.CourseId).Distinct().Count();
            EditionCount = editions.Count;
            LessonCount = lessonCount;
            Editions.Clear(); foreach (var edition in editions) Editions.Add(edition);
            TaskCountText = "—";
            StatusText = "Údaje načteny";
            StatusDetail = "Rozvrh dnešní výuky zatím nebyl evidován.";
        }
        catch (OperationCanceledException)
        {
            if (version != _loadVersion) return;
            StatusText = "Načítání zrušeno";
            StatusDetail = "Načtení přehledu bylo zrušeno.";
        }
        catch (Exception exception)
        {
            if (version != _loadVersion) return;
            Serilog.Log.Error(
                exception,
                "Nepodařilo se načíst dashboard. ExceptionType={ExceptionType}; HResult={HResult}",
                exception.GetType().FullName,
                exception.HResult);
            StatusText = "Chyba načtení";
            StatusDetail = "Údaje přehledu se nepodařilo načíst. Zkontrolujte místní log aplikace.";
        }
        finally
        {
            if (version == _loadVersion) IsLoading = false;
        }
    }
}
