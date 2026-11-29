using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using TeachingApp.Desktop.Features;
using TeachingApp.Desktop.Features.Settings;
using TeachingApp.Desktop.Features.Periods;
using TeachingApp.Desktop.Features.Dashboard;
using TeachingApp.Desktop.Features.Courses;
using TeachingApp.Desktop.Features.Lessons;
using TeachingApp.Desktop.Services;
using TeachingApp.Application.Services;

namespace TeachingApp.Desktop;

public sealed partial class MainWindowViewModel : ObservableObject
{
    private readonly IServiceProvider _serviceProvider;
    private readonly INavigationService _navigationService;

    [ObservableProperty]
    private object? _currentView;

    [ObservableProperty]
    private string _currentPageTitle = "Přehled";

    [ObservableProperty]
    private string _statusText = "Připraveno";

    public MainWindowViewModel(
        IServiceProvider serviceProvider,
        INavigationService navigationService,
        PeriodSelectionService period)
    {
        _serviceProvider = serviceProvider;
        _navigationService = navigationService;
        Period = period;
        _navigationService.DestinationChanged += OnDestinationChanged;
        NavigationItems =
        [
            new NavigationItem("Přehled", "▦", NavigationDestination.Dashboard, true),
            new NavigationItem("Předměty", "▯", NavigationDestination.Courses, true),
            new NavigationItem("Kurzy", "▤", NavigationDestination.CourseWorkspace, true),
            new NavigationItem("Rozvrh", "▦", NavigationDestination.Schedule, false),
            new NavigationItem("Materiály", "▱", NavigationDestination.Materials, false),
            new NavigationItem("Studenti", "♙", NavigationDestination.Students, false),
            new NavigationItem("Hodnocení", "✓", NavigationDestination.Assessment, false),
            new NavigationItem("Zkoušení", "⌂", NavigationDestination.Examination, false),
            new NavigationItem("Úkoly", "☑", NavigationDestination.Tasks, false),
            new NavigationItem("Synchronizace", "↻", NavigationDestination.Synchronization, false),
            new NavigationItem("Nastavení", "⚙", NavigationDestination.Settings, true),
            new NavigationItem("Akademické roky", "▦", NavigationDestination.Periods, true)
        ];
        NavigateCommand = new RelayCommand<NavigationDestination>(Navigate);
        OnDestinationChanged(this, NavigationDestination.Dashboard);
    }

    public string Title => "TeachingHub";
    public PeriodSelectionService Period { get; }

    public ObservableCollection<NavigationItem> NavigationItems { get; }

    public RelayCommand<NavigationDestination> NavigateCommand { get; }

    private void Navigate(NavigationDestination destination)
    {
        _navigationService.NavigateTo(destination);
    }

    private void OnDestinationChanged(object? sender, NavigationDestination destination)
    {
        foreach (var item in NavigationItems)
        {
            item.IsSelected = item.Destination == destination;
        }

        CurrentPageTitle = destination switch
        {
            NavigationDestination.Dashboard => "Přehled",
            NavigationDestination.Courses => "Předměty",
            NavigationDestination.CourseWorkspace => "Kurzy",
            NavigationDestination.Schedule => "Rozvrh",
            NavigationDestination.Materials => "Materiály",
            NavigationDestination.Students => "Studující",
            NavigationDestination.Assessment => "Hodnocení",
            NavigationDestination.Examination => "Zkoušení",
            NavigationDestination.Tasks => "Úkoly",
            NavigationDestination.Synchronization => "Synchronizace",
            NavigationDestination.Settings => "Nastavení",
            NavigationDestination.Periods => "Akademické roky a semestry",
            _ => "TeachingApp"
        };

        CurrentView = destination switch
        {
            NavigationDestination.Dashboard =>
                _serviceProvider.GetRequiredService<DashboardView>(),
            NavigationDestination.Courses => _serviceProvider.GetRequiredService<CoursesView>(),
            NavigationDestination.CourseWorkspace => _serviceProvider.GetRequiredService<CourseWorkspaceView>(),
            NavigationDestination.Schedule => new PlaceholderView("Rozvrh"),
            NavigationDestination.Materials => new PlaceholderView("Materiály"),
            NavigationDestination.Students => new PlaceholderView("Studující"),
            NavigationDestination.Assessment => new PlaceholderView("Hodnocení"),
            NavigationDestination.Examination => new PlaceholderView("Zkoušení"),
            NavigationDestination.Tasks => new PlaceholderView("Úkoly"),
            NavigationDestination.Synchronization => new PlaceholderView("Synchronizace"),
            NavigationDestination.Settings => _serviceProvider.GetRequiredService<SettingsView>(),
            NavigationDestination.Periods => _serviceProvider.GetRequiredService<AcademicPeriodsView>(),
            _ => _serviceProvider.GetRequiredService<DashboardView>()
        };
        StatusText = destination is NavigationDestination.Dashboard or NavigationDestination.Settings or NavigationDestination.Periods or NavigationDestination.Courses or NavigationDestination.CourseWorkspace
            ? "Připraveno"
            : "Modul zatím není dostupný";
    }
}

public sealed partial class NavigationItem : ObservableObject
{
    public NavigationItem(
        string title,
        string icon,
        NavigationDestination destination,
        bool isAvailable)
    {
        Title = title;
        Icon = icon;
        Destination = destination;
        IsAvailable = isAvailable;
    }

    public string Title { get; }

    public string Icon { get; }

    public NavigationDestination Destination { get; }

    public bool IsAvailable { get; }

    [ObservableProperty]
    private bool _isSelected;
}
