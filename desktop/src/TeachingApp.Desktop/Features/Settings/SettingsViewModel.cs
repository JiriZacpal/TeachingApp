using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using TeachingApp.Desktop.Services;
using TeachingApp.Infrastructure.Settings;

namespace TeachingApp.Desktop.Features.Settings;

public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly SettingsService _settings;
    private readonly DatabaseBackupService _backup;
    private readonly IDialogService _dialogs;
    [ObservableProperty] private string _teachingRoot;
    [ObservableProperty] private string _databasePath;
    [ObservableProperty] private string _vsCodePath;
    [ObservableProperty] private string _pythonPath;
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private bool _isBusy;
    public string ActiveDatabasePath => _settings.Current.DatabasePath;
    public string TeachingRootError => PathValidator.Validate(TeachingRoot, "directory") ?? "Cesta je platná.";
    public string DatabasePathError => PathValidator.Validate(DatabasePath, "database") ?? "Cesta je platná.";
    public string VsCodePathError => PathValidator.Validate(VsCodePath, "code") ?? "Cesta je platná.";
    public string PythonPathError => PathValidator.Validate(PythonPath, "python") ?? "Cesta je platná.";
    partial void OnTeachingRootChanged(string value) => OnPropertyChanged(nameof(TeachingRootError));
    partial void OnDatabasePathChanged(string value) => OnPropertyChanged(nameof(DatabasePathError));
    partial void OnVsCodePathChanged(string value) => OnPropertyChanged(nameof(VsCodePathError));
    partial void OnPythonPathChanged(string value) => OnPropertyChanged(nameof(PythonPathError));

    public SettingsViewModel(SettingsService settings, DatabaseBackupService backup, IDialogService dialogs)
    {
        _settings = settings; _backup = backup; _dialogs = dialogs;
        _teachingRoot = settings.Current.TeachingRoot;
        _databasePath = settings.Current.PendingDatabasePath ?? settings.Current.DatabasePath;
        _vsCodePath = settings.Current.VsCodePath;
        _pythonPath = settings.Current.PythonPath;
        if (settings.Current.PendingDatabasePath != null) Status = "Změna databáze čeká na restart aplikace.";
    }

    [RelayCommand]
    private void Browse(string kind)
    {
        var owner = System.Windows.Application.Current.MainWindow;
        if (kind == "directory")
        {
            var dialog = new OpenFolderDialog { Title = "Kořenová složka výuky" };
            if (dialog.ShowDialog(owner) == true) TeachingRoot = dialog.FolderName;
        }
        else if (kind == "database")
        {
            var dialog = new SaveFileDialog { Title = "Nové umístění databáze", Filter = "SQLite databáze|*.db", FileName = "teachingapp.db", OverwritePrompt = true };
            if (dialog.ShowDialog(owner) == true) DatabasePath = dialog.FileName;
        }
        else
        {
            var dialog = new OpenFileDialog { Title = kind == "code" ? "Vyberte Code.exe" : "Vyberte python.exe", Filter = "Spustitelný soubor|*.exe" };
            if (dialog.ShowDialog(owner) == true)
            {
                if (kind == "code") VsCodePath = dialog.FileName; else PythonPath = dialog.FileName;
            }
        }
    }

    [RelayCommand]
    private async Task DiagnosePythonAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            if (PathValidator.Validate(PythonPath, "python") is { } error) throw new InvalidOperationException(error);
            var script = Path.Combine(AppContext.BaseDirectory, "notebook-exporter", "exporter.py");
            var result = await new TeachingApp.Infrastructure.Persistence.ExportProcessRunner().RunAsync(PythonPath, [script, "--diagnose"], TimeSpan.FromSeconds(30));
            using var json = System.Text.Json.JsonDocument.Parse(result.StandardOutput);
            var checks = json.RootElement.GetProperty("checks").EnumerateArray().Select(c => $"{c.GetProperty("name").GetString()}: {(c.GetProperty("ok").GetBoolean() ? "OK" : "chybí / nesprávná verze")} ({c.GetProperty("actual")})");
            Status = string.Join(Environment.NewLine, checks) + Environment.NewLine + (result.ExitCode == 0 ? "Prostředí je připraveno." : "Návod k instalaci: " + Path.Combine(AppContext.BaseDirectory, "notebook-exporter", "README.md"));
        }
        catch (Exception ex) { Status = "Diagnostika Pythonu selhala: " + ex.Message + " Návod: " + Path.Combine(AppContext.BaseDirectory, "notebook-exporter", "README.md"); }
        finally { IsBusy = false; }
    }
    [RelayCommand]
    private void Save()
    {
        if (IsBusy) return;
        var errors = new[]
        {
            ("Složka výuky", TeachingRoot, "directory"), ("Databáze", DatabasePath, "database"),
            ("VS Code", VsCodePath, "code"), ("Python", PythonPath, "python")
        }.Select(item => (item.Item1, Error: PathValidator.Validate(item.Item2, item.Item3)))
            .Where(item => item.Error != null).Select(item => item.Item1 + ": " + item.Error).ToArray();
        if (errors.Length > 0) { Status = string.Join(Environment.NewLine, errors); return; }
        try
        {
            var destination = Path.GetFullPath(DatabasePath);
            var changed = !string.Equals(destination, Path.GetFullPath(ActiveDatabasePath), StringComparison.OrdinalIgnoreCase);
            if (changed)
            {
                if (File.Exists(destination)) throw new IOException("Cílová databáze již existuje. Zvolte nový soubor; přepsání není povoleno.");
                if (!_dialogs.Confirm("Změna umístění databáze", "Při příštím spuštění se aktuální data přenesou do nové databáze a ověří se jejich integrita. Původní databáze zůstane zachována. Pokračovat?")) return;
            }
            _settings.Save(_settings.Current with
            {
                TeachingRoot = Path.GetFullPath(TeachingRoot), VsCodePath = Path.GetFullPath(VsCodePath),
                PythonPath = Path.GetFullPath(PythonPath), PendingDatabasePath = changed ? destination : null
            });
            Status = changed ? "Nastavení uloženo. Změna databáze se provede při příštím spuštění." : "Nastavení uloženo.";
        }
        catch (Exception ex) { Status = "Nastavení se nepodařilo uložit: " + ex.Message; }
    }

    [RelayCommand]
    private async Task BackupAsync()
    {
        if (IsBusy) return;
        var dialog = new SaveFileDialog
        {
            Title = "Uložit zálohu databáze", Filter = "SQLite databáze|*.db",
            FileName = $"teachingapp-backup-{DateTime.Now:yyyyMMdd-HHmmss}.db"
        };
        if (dialog.ShowDialog(System.Windows.Application.Current.MainWindow) != true) return;
        IsBusy = true;
        try
        {
            await Task.Run(() => _backup.Backup(ActiveDatabasePath, dialog.FileName));
            Status = "Záloha vytvořena a integrita ověřena: " + dialog.FileName;
        }
        catch (Exception ex) { Status = "Záloha se nezdařila: " + ex.Message; }
        finally { IsBusy = false; }
    }
}

