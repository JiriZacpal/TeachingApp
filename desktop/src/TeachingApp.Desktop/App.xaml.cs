using System.IO;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using TeachingApp.Application.Services;
using TeachingApp.Infrastructure;
using TeachingApp.Infrastructure.Settings;
using TeachingApp.Desktop.Features.Settings;
using TeachingApp.Infrastructure.Persistence;
using TeachingApp.Desktop.Features.Dashboard;
using TeachingApp.Desktop.Services;
using TeachingApp.Desktop.Features.Periods;
using TeachingApp.Desktop.Features.Courses;
using TeachingApp.Desktop.Features.Lessons;

namespace TeachingApp.Desktop;

public partial class App : System.Windows.Application
{
    private ServiceProvider? _serviceProvider;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += HandleDispatcherException;
        AppDomain.CurrentDomain.UnhandledException += HandleDomainException;
        TaskScheduler.UnobservedTaskException += HandleUnobservedTaskException;

        try
        {
            ConfigureLogging();
            var settings = new SettingsService();
            settings.Load();
            var backup = new DatabaseBackupService();
            try
            {
                settings.ApplyPendingDatabaseChange(backup);
            }
            catch (Exception exception)
            {
                LogException(exception, "database relocation");
                MessageBox.Show(
                    "Změna umístění databáze se nezdařila: " + exception.Message +
                    "\nAplikace použije původní databázi. V Nastavení můžete opravit cílovou cestu nebo změnu zrušit výběrem původní cesty.",
                    "TeachingApp", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            var databasePath = settings.Current.DatabasePath;
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = databasePath,
                ForeignKeys = true
            }.ToString();

            var services = new ServiceCollection();
            services.AddSingleton(settings);
            services.AddSingleton(backup);
            services.AddSingleton<SettingsViewModel>();
            services.AddTransient<SettingsView>();
            services.AddTeachingAppInfrastructure(connectionString);
            services.AddTransient<AcademicYearService>();
            services.AddTransient<CourseService>();
            services.AddTransient<CourseEditionService>();
            services.AddTransient<AcademicSemesterService>();
            services.AddSingleton<PeriodSelectionService>();
            services.AddTransient<AcademicPeriodsViewModel>();
            services.AddTransient<AcademicPeriodsView>();
            services.AddTransient<CoursesView>();
            services.AddTransient<LessonsView>();
            services.AddTransient<CourseWorkspaceView>();
            services.AddTransient<CourseDirectoryService>();
            services.AddTransient<MaterialOverviewService>();
            services.AddTransient<MaterialManagementService>();
            services.AddTransient<NotebookExportService>();
            services.AddTransient<PublicationService>();
            services.AddTransient<StagCourseImportService>();
            services.AddSingleton<INavigationService, NavigationService>();
            services.AddSingleton<IDialogService, DialogService>();
            services.AddSingleton<DashboardViewModel>();
            services.AddTransient<DashboardView>();
            services.AddSingleton<MainWindowViewModel>();
            services.AddSingleton<MainWindow>();
            _serviceProvider = services.BuildServiceProvider();

            await _serviceProvider.GetRequiredService<IDatabaseInitializer>().InitializeAsync();
            await _serviceProvider.GetRequiredService<PeriodSelectionService>().ReloadAsync();
            var mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
            MainWindow = mainWindow;
            mainWindow.Show();
        }
        catch (Exception exception)
        {
            LogException(exception, "application startup");
            MessageBox.Show(
                "Aplikaci se nepodařilo spustit. " + exception.Message + "\nPodrobnosti jsou uložené v místním logu aplikace.",
                "TeachingApp",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _serviceProvider?.Dispose();
        Log.CloseAndFlush();
        base.OnExit(e);
    }

    private static void ConfigureLogging()
    {
        var logDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TeachingApp",
            "logs");
        Directory.CreateDirectory(logDirectory);

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(
                Path.Combine(logDirectory, "teachingapp-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14,
                shared: true)
            .CreateLogger();
    }

    private static void LogException(Exception exception, string context)
    {
        Log.Error(
            "Unhandled exception during {Context}. Type={ExceptionType}; HResult={HResult}; StackTrace={StackTrace}",
            context,
            exception.GetType().FullName,
            exception.HResult,
            exception.StackTrace);
    }

    private void HandleDispatcherException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogException(e.Exception, "WPF dispatcher");
        MessageBox.Show(
            "V aplikaci nastala neočekávaná chyba. Aplikace se ukončí; podrobnosti jsou uložené v místním logu.",
            "TeachingApp",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
        Shutdown(-1);
    }

    private static void HandleDomainException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception)
        {
            LogException(exception, "application domain");
        }
        else
        {
            Log.Error("Unhandled non-exception object in application domain.");
        }
    }

    private static void HandleUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        LogException(e.Exception, "unobserved task");
    }
}





