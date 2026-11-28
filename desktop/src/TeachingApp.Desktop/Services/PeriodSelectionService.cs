using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using TeachingApp.Application.DTOs;
using TeachingApp.Application.Services;
using TeachingApp.Domain.Enums;
using TeachingApp.Infrastructure.Settings;

namespace TeachingApp.Desktop.Services;

public sealed record SemesterOption(SemesterType Value, string Label);

public sealed class PeriodSelectionService(AcademicYearService years, SettingsService settings) : ObservableObject
{
    private bool _loading;
    private AcademicYearDto? _selectedYear;
    private SemesterOption _selectedSemester = Semesters[0];
    private string _error = "";
    public static IReadOnlyList<SemesterOption> Semesters { get; } =
        [new(SemesterType.Winter, "ZS"), new(SemesterType.Summer, "LS")];
    public ObservableCollection<AcademicYearDto> Years { get; } = [];
    public IReadOnlyList<SemesterOption> SemesterOptions => Semesters;
    public event EventHandler? Changed;
    public string Error { get => _error; private set => SetProperty(ref _error, value); }
    public AcademicYearDto? SelectedYear
    {
        get => _selectedYear;
        set
        {
            if (_loading || value is null || value.Id == _selectedYear?.Id) return;
            try
            {
                settings.Save(settings.Current with { SelectedAcademicYearId = value.Id, SelectedSemester = SelectedSemester.Value });
                SetProperty(ref _selectedYear, value); Error = ""; Changed?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex) { Error = "Výběr se nepodařilo uložit: " + ex.Message; OnPropertyChanged(); }
        }
    }
    public SemesterOption SelectedSemester
    {
        get => _selectedSemester;
        set
        {
            if (_loading || value is null || !Semesters.Contains(value) || value == _selectedSemester) return;
            try
            {
                settings.Save(settings.Current with { SelectedAcademicYearId = SelectedYear?.Id, SelectedSemester = value.Value });
                SetProperty(ref _selectedSemester, value); Error = ""; Changed?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex) { Error = "Výběr se nepodařilo uložit: " + ex.Message; OnPropertyChanged(); }
        }
    }
    public async Task ReloadAsync()
    {
        var all = await years.GetAllAsync();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var selected = all.FirstOrDefault(y => y.Id == settings.Current.SelectedAcademicYearId)
            ?? all.FirstOrDefault(y => !y.Archived && y.StartsOn <= today && today <= y.EndsOn)
            ?? all.Where(y => !y.Archived).OrderByDescending(y => y.StartsOn).FirstOrDefault()
            ?? all.LastOrDefault();
        _loading = true;
        try
        {
            Years.Clear(); foreach (var year in all.OrderByDescending(y => y.StartsOn)) Years.Add(year);
            _selectedYear = selected;
            _selectedSemester = Semesters.FirstOrDefault(s => s.Value == settings.Current.SelectedSemester) ?? Semesters[0];
            OnPropertyChanged(nameof(SelectedYear)); OnPropertyChanged(nameof(SelectedSemester));
        }
        finally { _loading = false; }
        if (selected != null && selected.Id != settings.Current.SelectedAcademicYearId)
        {
            try { settings.Save(settings.Current with { SelectedAcademicYearId = selected.Id, SelectedSemester = SelectedSemester.Value }); Error = ""; }
            catch (Exception ex) { Error = "Výchozí období se nepodařilo uložit: " + ex.Message; }
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
