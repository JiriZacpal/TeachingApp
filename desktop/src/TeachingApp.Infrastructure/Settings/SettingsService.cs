using System.Text.Json;
using TeachingApp.Application.Settings;

namespace TeachingApp.Infrastructure.Settings;

public sealed class SettingsService
{
    private readonly string _filePath;
    public SettingsService(string? directory = null)
    {
        var root = directory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TeachingApp");
        _filePath = Path.Combine(root, "settings.json");
        Current = new AppSettings { DatabasePath = Path.Combine(root, "teachingapp.db") };
    }

    public AppSettings Current { get; private set; }

    public void Load()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        if (!File.Exists(_filePath)) return;
        var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_filePath))
            ?? throw new InvalidDataException("Soubor nastavení je prázdný.");
        if (PathValidator.Validate(settings.DatabasePath, "database") is { } error)
            throw new InvalidDataException("Neplatná cesta databáze v nastavení: " + error);
        Current = settings;
    }

    public void Save(AppSettings settings)
    {
        if (PathValidator.Validate(settings.DatabasePath, "database") is { } error)
            throw new InvalidDataException(error);
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        var temporaryPath = _filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write))
            {
                JsonSerializer.Serialize(stream, settings, new JsonSerializerOptions { WriteIndented = true });
                stream.Flush(true);
            }
            File.Move(temporaryPath, _filePath, true);
            Current = settings;
        }
        finally { if (File.Exists(temporaryPath)) File.Delete(temporaryPath); }
    }

    // Called before any repositories or database connections are created.
    public void ApplyPendingDatabaseChange(DatabaseBackupService backup)
    {
        if (Current.PendingDatabasePath is not { } destination) return;
        if (PathValidator.Validate(destination, "database") is { } error)
            throw new InvalidDataException(error);
        backup.Backup(Current.DatabasePath, destination);
        try { Save(Current with { DatabasePath = destination, PendingDatabasePath = null }); }
        catch
        {
            // The old configuration and source database remain authoritative.
            File.Delete(destination);
            throw;
        }
    }
}
