using Microsoft.Data.Sqlite;

namespace TeachingApp.Infrastructure.Settings;

public sealed class DatabaseBackupService
{
    public void Backup(string sourcePath, string destinationPath)
    {
        sourcePath = Path.GetFullPath(sourcePath);
        destinationPath = Path.GetFullPath(destinationPath);
        if (string.Equals(sourcePath, destinationPath, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Záloha nesmí přepsat používanou databázi.");
        if (File.Exists(destinationPath) || Directory.Exists(destinationPath))
            throw new IOException("Cílová cesta již existuje. Vyberte nový soubor.");

        var temporaryPath = destinationPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var source = Open(sourcePath, SqliteOpenMode.ReadOnly))
            using (var target = Open(temporaryPath, SqliteOpenMode.ReadWriteCreate))
            {
                source.BackupDatabase(target);
            }
            using (var verification = Open(temporaryPath, SqliteOpenMode.ReadOnly))
            {
                using var command = verification.CreateCommand();
                command.CommandText = "PRAGMA integrity_check;";
                using var reader = command.ExecuteReader();
                if (!reader.Read() || reader.GetString(0) != "ok" || reader.Read())
                    throw new InvalidDataException("Záloha neprošla kontrolou integrity SQLite.");
            }
            File.Move(temporaryPath, destinationPath, false);
        }
        finally
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
        }
    }

    private static SqliteConnection Open(string path, SqliteOpenMode mode)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, Mode = mode, Pooling = false
        }.ToString());
        try { connection.Open(); return connection; }
        catch { connection.Dispose(); throw; }
    }
}
