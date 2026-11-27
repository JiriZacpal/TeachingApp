using System.IO;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using TeachingApp.Application.Services;
using TeachingApp.Infrastructure;
using TeachingApp.Infrastructure.Persistence;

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
            var databasePath = GetDatabasePath();
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = databasePath,
                ForeignKeys = true
            }.ToString();

            var services = new ServiceCollection();
            services.AddTeachingAppInfrastructure(connectionString);
            services.AddTransient<AcademicYearService>();
            services.AddTransient<CourseService>();
            services.AddTransient<CourseEditionService>();
            services.AddSingleton<MainWindowViewModel>();
            services.AddSingleton<MainWindow>();
            _serviceProvider = services.BuildServiceProvider();

            await _serviceProvider.GetRequiredService<IDatabaseInitializer>().InitializeAsync();
            var mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
            MainWindow = mainWindow;
            mainWindow.Show();
        }
        catch (Exception exception)
        {
            LogException(exception, "application startup");
            MessageBox.Show(
                "Aplikaci se nepodařilo spustit. Podrobnosti jsou uložené v místním logu aplikace.",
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

    private static string GetDatabasePath()
    {
        var dataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TeachingApp");
        Directory.CreateDirectory(dataDirectory);
        return Path.Combine(dataDirectory, "teachingapp.db");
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

