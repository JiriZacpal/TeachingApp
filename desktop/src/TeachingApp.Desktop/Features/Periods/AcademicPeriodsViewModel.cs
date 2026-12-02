using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TeachingApp.Application.DTOs;
using TeachingApp.Application.Interfaces;
using TeachingApp.Application.Services;
using TeachingApp.Desktop.Services;
using TeachingApp.Infrastructure.Persistence;

namespace TeachingApp.Desktop.Features.Periods;

public sealed partial class AcademicPeriodsViewModel : ObservableObject
{
    private readonly AcademicYearService _years;
    private readonly AcademicSemesterService _semesters;
    private readonly CourseEditionService _editions;
    private readonly ICourseEditionCopyService _copy;
    private readonly PeriodSelectionService _period;
    private readonly IDialogService _dialogs;
    private readonly CourseDirectoryService? _directories;
    private int _semesterRequest;
    private int _sourceRequest;
    public ObservableCollection<AcademicYearDto> Years { get; } = [];
    public ObservableCollection<EditionChoice> SourceEditions { get; } = [];
    public IReadOnlyList<SemesterOption> SemesterOptions => PeriodSelectionService.Semesters;
    [ObservableProperty] private AcademicYearDto? _selectedYear;
    [ObservableProperty] private string _yearName = "";
    [ObservableProperty] private DateTime? _yearStart;
    [ObservableProperty] private DateTime? _yearEnd;
    [ObservableProperty] private SemesterOption _selectedSemester = PeriodSelectionService.Semesters[0];
    [ObservableProperty] private DateTime? _teachingStart;
    [ObservableProperty] private DateTime? _teachingEnd;
    [ObservableProperty] private DateTime? _examStart;
    [ObservableProperty] private DateTime? _examEnd;
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _newYearName = "";
    [ObservableProperty] private DateTime? _newYearStart;
    [ObservableProperty] private DateTime? _newYearEnd;
    [ObservableProperty] private AcademicYearDto? _sourceYear;
    [ObservableProperty] private bool _isSourceLoading;
    [ObservableProperty] private bool _isSemesterLoading;
    [ObservableProperty] private bool _copyFiles;

    public AcademicPeriodsViewModel(AcademicYearService years, AcademicSemesterService semesters,
        CourseEditionService editions, ICourseEditionCopyService copy, PeriodSelectionService period, IDialogService dialogs, CourseDirectoryService? directories = null)
    {
        _years = years; _semesters = semesters; _editions = editions; _copy = copy; _period = period; _dialogs = dialogs; _directories = directories;
    }

    public async Task LoadAsync()
    {
        try
        {
            var selected = SelectedYear?.Id;
            var source = SourceYear?.Id;
            var all = await _years.GetAllAsync();
            Years.Clear(); foreach (var year in all.OrderByDescending(y => y.StartsOn)) Years.Add(year);
            SelectedYear = Years.FirstOrDefault(y => y.Id == selected);
            SourceYear = Years.FirstOrDefault(y => y.Id == source);
        }
        catch (Exception ex) { Status = "Načtení roků se nezdařilo: " + ex.Message; }
    }

    partial void OnSelectedYearChanged(AcademicYearDto? value)
    {
        YearName = value?.Name ?? "";
        YearStart = value?.StartsOn.ToDateTime(TimeOnly.MinValue);
        YearEnd = value?.EndsOn.ToDateTime(TimeOnly.MinValue);
        _ = LoadSemesterAsync();
    }
    partial void OnSelectedSemesterChanged(SemesterOption value) => _ = LoadSemesterAsync();
    private async Task LoadSemesterAsync()
    {
        var request = ++_semesterRequest;
        var yearId = SelectedYear?.Id;
        var type = SelectedSemester.Value;
        TeachingStart = TeachingEnd = ExamStart = ExamEnd = null;
        IsSemesterLoading = yearId != null;
        if (yearId is null) return;
        try
        {
            var semesters = await _semesters.GetByYearAsync(yearId.Value);
            if (request != _semesterRequest) return;
            var semester = semesters.FirstOrDefault(s => s.Semester == type);
            TeachingStart = semester?.TeachingStart.ToDateTime(TimeOnly.MinValue);
            TeachingEnd = semester?.TeachingEnd.ToDateTime(TimeOnly.MinValue);
            ExamStart = semester?.ExamStart.ToDateTime(TimeOnly.MinValue);
            ExamEnd = semester?.ExamEnd.ToDateTime(TimeOnly.MinValue);
        }
        catch (Exception ex) { if (request == _semesterRequest) Status = "Načtení semestru se nezdařilo: " + ex.Message; }
        finally { if (request == _semesterRequest) IsSemesterLoading = false; }
    }

    [RelayCommand] private void New() { if (!IsBusy) { SelectedYear = null; YearName = ""; YearStart = YearEnd = null; } }

    [RelayCommand]
    private Task SaveYearAsync() => ExecuteAsync(async () =>
    {
        if (SelectedYear?.Archived == true) throw new InvalidOperationException("Archivovaný rok nejprve obnovte.");
        var saved = SelectedYear == null
            ? await _years.CreateAsync(YearName, Date(YearStart), Date(YearEnd))
            : await _years.UpdateAsync(SelectedYear.Id, YearName, Date(YearStart), Date(YearEnd));
        await LoadAsync(); SelectedYear = Years.First(y => y.Id == saved.Id);
        await _period.ReloadAsync(); Status = "Akademický rok uložen.";
    });

    [RelayCommand]
    private Task ToggleArchiveAsync() => ExecuteAsync(async () =>
    {
        var year = SelectedYear ?? throw new InvalidOperationException("Vyberte rok.");
        if (!_dialogs.Confirm(year.Archived ? "Obnovit rok" : "Archivovat rok", $"{year.Name}: historie, předměty a výsledky zůstanou zachovány. Pokračovat?")) return;
        await _years.SetArchivedAsync(year.Id, !year.Archived);
        await LoadAsync(); await _period.ReloadAsync(); Status = "Stav archivace uložen. Historie zůstala zachována.";
    });

    [RelayCommand]
    private Task SaveSemesterAsync() => ExecuteAsync(async () =>
    {
        if (IsSemesterLoading) throw new InvalidOperationException("Počkejte na načtení semestru.");
        var year = SelectedYear ?? throw new InvalidOperationException("Nejprve vyberte uložený rok.");
        await _semesters.SaveAsync(year.Id, SelectedSemester.Value, Date(TeachingStart), Date(TeachingEnd), Date(ExamStart), Date(ExamEnd));
        Status = "Termíny semestru uloženy.";
    });

    partial void OnSourceYearChanged(AcademicYearDto? value) => _ = LoadSourceAsync(value);
    private async Task LoadSourceAsync(AcademicYearDto? year)
    {
        var request = ++_sourceRequest;
        SourceEditions.Clear(); IsSourceLoading = year != null;
        if (year is null) return;
        try
        {
            var editions = await _editions.GetAllAsync(academicYearId: year.Id);
            if (request != _sourceRequest) return;
            foreach (var edition in editions.OrderBy(e => e.Name).ThenBy(e => e.Semester)) SourceEditions.Add(new EditionChoice(edition));
        }
        catch (Exception ex) { if (request == _sourceRequest) Status = "Načtení zdrojových předmětů se nezdařilo: " + ex.Message; }
        finally { if (request == _sourceRequest) IsSourceLoading = false; }
    }

    [RelayCommand] private void ClearSource() { if (!IsBusy) SourceYear = null; }

    [RelayCommand]
    private Task FinishWizardAsync() => ExecuteAsync(async () =>
    {
        if (IsSourceLoading) throw new InvalidOperationException("Počkejte na načtení zdrojových předmětů.");
        var start = Date(NewYearStart); var end = Date(NewYearEnd);
        if (string.IsNullOrWhiteSpace(NewYearName) || start > end) throw new ArgumentException("Vyplňte název roku a platný rozsah dat.");
        var selected = SourceEditions.Where(e => e.IsSelected).ToArray();
        var summary = selected.Length == 0 ? "Bez převzetí předmětů." : string.Join("\n", selected.Select(e => e.Label));
        var folderMode = CopyFiles && selected.Length > 0 ? "Vzniknou samostatné kopie složek ve vybraném adresáři." : "Soubory zůstanou sdílené se zdrojem.";
        if (!_dialogs.Confirm("Založit nový akademický rok", $"{NewYearName.Trim()} ({start:dd.MM.yyyy}–{end:dd.MM.yyyy})\n{summary}\nPřevezmou se verze, lekce a vazby materiálů. {folderMode} Studenti, body ani docházka se nepřenesou. Semestrální termíny zadáte samostatně. Pokračovat?")) return;
        var ids = selected.Select(e => e.Edition.Id).ToArray();
        AcademicYearDto year;
        if (CopyFiles && ids.Length > 0)
        {
            var directories = _directories ?? throw new InvalidOperationException("Služba složek není dostupná.");
            var parent = _dialogs.ChooseFolder("Vyberte nadřazenou složku pro kopie", directories.Root);
            if (parent == null) return;
            var copied = new Dictionary<Guid, string>();
            try
            {
                foreach (var id in ids)
                {
                    var source = await directories.GetAsync(id) ?? throw new InvalidOperationException("Některá verze nemá namapovanou složku.");
                    copied.Add(id, await Task.Run(() => directories.CopyToNewFolderAsync(source, parent)));
                }
                year = await _copy.CreateYearWithFoldersAsync(NewYearName, start, end, ids, copied);
            }
            catch (Exception ex) { throw new InvalidOperationException(ex.Message + " Vytvořené složky zůstaly zachovány: " + string.Join(", ", copied.Values), ex); }
        }
        else year = await _copy.CreateYearAsync(NewYearName, start, end, ids);
        NewYearName = ""; NewYearStart = NewYearEnd = null; SourceYear = null;
        await LoadAsync(); await _period.ReloadAsync();
        SelectedYear = Years.First(y => y.Id == year.Id); _period.SelectedYear = SelectedYear;
        Status = $"Rok vytvořen, převzato verzí: {selected.Length}. Doplňte termíny ZS a LS.";
    });

    private async Task ExecuteAsync(Func<Task> action)
    {
        if (IsBusy) return;
        IsBusy = true;
        try { await action(); }
        catch (Exception ex) { Status = "Operace se nezdařila: " + ex.Message; }
        finally { IsBusy = false; }
    }
    private static DateOnly Date(DateTime? value) => value is { } date ? DateOnly.FromDateTime(date) : throw new ArgumentException("Vyplňte všechna požadovaná data.");
}

public sealed partial class EditionChoice(CourseEditionDto edition) : ObservableObject
{
    public CourseEditionDto Edition { get; } = edition;
    public string Label => $"{Edition.Name} ({(Edition.Semester == TeachingApp.Domain.Enums.SemesterType.Winter ? "ZS" : "LS")})";
    [ObservableProperty] private bool _isSelected;
}
