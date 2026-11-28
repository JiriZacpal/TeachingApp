using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using TeachingApp.Application.Services;
using TeachingApp.Desktop.Features.Dashboard;
using TeachingApp.Desktop.Services;
using TeachingApp.Infrastructure;
using TeachingApp.Infrastructure.Persistence;

namespace TeachingApp.Tests;

public sealed class ShellTests
{
    [Fact]
    public void Navigation_service_changes_destination_and_reports_current_view()
    {
        var navigation = new NavigationService();

        NavigationDestination? reportedDestination = null;
        navigation.DestinationChanged += (_, destination) => reportedDestination = destination;

        navigation.NavigateTo(NavigationDestination.Courses);
        navigation.NavigateTo(NavigationDestination.Courses);

        Assert.Equal(NavigationDestination.Courses, navigation.CurrentDestination);
        Assert.Equal(NavigationDestination.Courses, reportedDestination);
    }

    [Fact]
    public async Task Dashboard_loads_real_academic_year_and_course_count()
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = $"TeachingApp-{Guid.NewGuid():N}",
            Mode = SqliteOpenMode.Memory,
            Cache = SqliteCacheMode.Shared,
            ForeignKeys = true
        }.ToString();
        await using var anchorConnection = new SqliteConnection(connectionString);
        await anchorConnection.OpenAsync();

        var services = new ServiceCollection();
        services.AddTeachingAppInfrastructure(connectionString);
        services.AddTransient<AcademicYearService>();
        services.AddTransient<CourseService>();
        services.AddTransient<CourseEditionService>();
        services.AddTransient<DashboardViewModel>();
        await using var provider = services.BuildServiceProvider();

        await provider.GetRequiredService<IDatabaseInitializer>().InitializeAsync();
        await provider.GetRequiredService<AcademicYearService>().CreateAsync(
            "2026/2027",
            new DateOnly(2026, 9, 1),
            new DateOnly(2027, 8, 31));
        await provider.GetRequiredService<CourseService>().CreateAsync(
            "KMI",
            "ALG",
            "Algoritmy");

        var dashboard = provider.GetRequiredService<DashboardViewModel>();
        await dashboard.LoadAsync();

        Assert.Equal("2026/2027", dashboard.CurrentAcademicYear);
        Assert.Equal(1, dashboard.CourseCount);
        Assert.Equal("Údaje načteny", dashboard.StatusText);
    }
}
