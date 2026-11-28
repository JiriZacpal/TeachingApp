using System.IO;
using Microsoft.Data.Sqlite;
using TeachingApp.Infrastructure.Settings;

namespace TeachingApp.Tests;

public sealed class SettingsTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "TeachingApp-settings-" + Guid.NewGuid().ToString("N"));
    public SettingsTests() => Directory.CreateDirectory(_directory);
    public void Dispose() => Directory.Delete(_directory, true);

    [Fact]
    public void Settings_survive_a_new_service_instance()
    {
        var service = new SettingsService(_directory);
        service.Load();
        var settings = service.Current with { TeachingRoot = _directory, VsCodePath = @"C:\Tools\Code.exe", PythonPath = @"C:\Tools\python.exe" };
        service.Save(settings);
        var restarted = new SettingsService(_directory);
        restarted.Load();
        Assert.Equal(settings, restarted.Current);
    }

    [Fact]
    public void Corrupt_settings_are_not_silently_replaced()
    {
        var path = Path.Combine(_directory, "settings.json");
        File.WriteAllText(path, "{broken");
        Assert.Throws<System.Text.Json.JsonException>(() => new SettingsService(_directory).Load());
        Assert.Equal("{broken", File.ReadAllText(path));
    }

    [Fact]
    public void Backup_includes_committed_WAL_data_and_passes_integrity_check()
    {
        var sourcePath = Path.Combine(_directory, "source.db");
        using var source = Open(sourcePath);
        Execute(source, "PRAGMA journal_mode=WAL; PRAGMA wal_autocheckpoint=0; CREATE TABLE sample(value TEXT); INSERT INTO sample VALUES ('preserved');");
        var target = Path.Combine(_directory, "backup.db");
        new DatabaseBackupService().Backup(sourcePath, target);
        using var verification = Open(target);
        using var command = verification.CreateCommand();
        command.CommandText = "SELECT value FROM sample;";
        Assert.Equal("preserved", command.ExecuteScalar());
        command.CommandText = "PRAGMA integrity_check;";
        Assert.Equal("ok", command.ExecuteScalar());
    }

    [Fact]
    public void Relocation_occurs_on_restart_and_preserves_source_data()
    {
        var service = new SettingsService(_directory);
        service.Load();
        var original = service.Current.DatabasePath;
        using (var source = Open(original)) Execute(source, "CREATE TABLE sample(value TEXT); INSERT INTO sample VALUES ('preserved');");
        var destination = Path.Combine(_directory, "relocated.db");
        service.Save(service.Current with { PendingDatabasePath = destination });
        Assert.Equal(original, service.Current.DatabasePath);
        Assert.False(File.Exists(destination));
        var restarted = new SettingsService(_directory);
        restarted.Load();
        restarted.ApplyPendingDatabaseChange(new DatabaseBackupService());
        Assert.Equal(destination, restarted.Current.DatabasePath);
        Assert.Null(restarted.Current.PendingDatabasePath);
        Assert.True(File.Exists(original));
        using var target = Open(destination);
        using var command = target.CreateCommand();
        command.CommandText = "SELECT value FROM sample;";
        Assert.Equal("preserved", command.ExecuteScalar());
        var reloaded = new SettingsService(_directory);
        reloaded.Load();
        Assert.Equal(destination, reloaded.Current.DatabasePath);
    }

    [Fact]
    public void Existing_destination_is_never_overwritten_and_configuration_stays_unchanged()
    {
        var service = new SettingsService(_directory);
        service.Load();
        using (var source = Open(service.Current.DatabasePath)) Execute(source, "CREATE TABLE sample(value TEXT);");
        var destination = Path.Combine(_directory, "existing.db");
        File.WriteAllText(destination, "do not overwrite");
        service.Save(service.Current with { PendingDatabasePath = destination });
        var original = service.Current;
        Assert.Throws<IOException>(() => service.ApplyPendingDatabaseChange(new DatabaseBackupService()));
        Assert.Equal(original, service.Current);
        Assert.Equal("do not overwrite", File.ReadAllText(destination));
    }

    [Fact]
    public void Missing_source_does_not_create_an_empty_database_or_backup()
    {
        var source = Path.Combine(_directory, "missing.db");
        var target = Path.Combine(_directory, "backup.db");
        Assert.Throws<SqliteException>(() => new DatabaseBackupService().Backup(source, target));
        Assert.False(File.Exists(source));
        Assert.False(File.Exists(target));
    }

    [Theory]
    [InlineData("", "directory")]
    [InlineData("relative.db", "database")]
    [InlineData("C:\\missing-tools\\python.exe", "python")]
    [InlineData("C:\\missing-tools\\Code.exe", "code")]
    public void Invalid_paths_have_clear_errors(string path, string kind) => Assert.NotNull(PathValidator.Validate(path, kind));

    [Fact]
    public void Corrupt_database_does_not_publish_a_backup()
    {
        var source = Path.Combine(_directory, "corrupt.db");
        var target = Path.Combine(_directory, "backup.db");
        File.WriteAllText(source, "not sqlite");
        Assert.Throws<SqliteException>(() => new DatabaseBackupService().Backup(source, target));
        Assert.False(File.Exists(target));
        Assert.Empty(Directory.GetFiles(_directory, "*.tmp"));
    }

    [Fact]
    public void Backup_refuses_to_overwrite_its_source()
    {
        var source = Path.Combine(_directory, "source.db");
        using var connection = Open(source);
        Execute(connection, "CREATE TABLE sample(value TEXT);");
        Assert.Throws<InvalidOperationException>(() => new DatabaseBackupService().Backup(source, source));
    }

    private static SqliteConnection Open(string path)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        connection.Open();
        return connection;
    }
    private static void Execute(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
