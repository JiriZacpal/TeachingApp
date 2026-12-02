using System.Data.Common;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

namespace TeachingApp.Infrastructure.Persistence;

public sealed class DatabaseInitializer(IDbContextFactory<TeachingAppDbContext> contextFactory)
    : IDatabaseInitializer
{
    private const string MigrationTable = "__teachingapp_migrations";
    private static readonly Regex CreatedObjectPattern = new(
        @"\bCREATE\s+(?:UNIQUE\s+)?(?:TABLE|INDEX|VIEW|TRIGGER)\s+(?:IF\s+NOT\s+EXISTS\s+)?[""'\[]?([A-Za-z_][A-Za-z0-9_]*)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly IReadOnlyDictionary<string, string[]> RequiredColumns =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["academic_years"] = ["id", "name", "starts_on", "ends_on"],
            ["academic_semesters"] = ["academic_year_id", "semester_type", "teaching_start", "teaching_end", "exam_start", "exam_end"],
            ["courses"] = ["id", "department", "code", "name", "stag_id"],
            ["course_editions"] = ["id", "course_id", "academic_year_id", "semester", "name", "archived"],
            ["lessons"] = ["id", "edition_id", "position", "title", "outline"],
            ["local_settings"] = ["key", "value"],
            ["local_course_paths"] = ["edition_id", "relative_path"],
            ["local_material_paths"] = ["material_id", "relative_path"],
            ["sync_outbox"] =
            [
                "operation_id", "entity_type", "entity_id", "base_version", "payload_json",
                "status", "attempts", "last_error", "created_at"
            ],
            ["sync_state"] = ["key", "value"]
        };
    private static readonly Migration[] Migrations =
    [
        new("0001_shared_initial", "TeachingApp.Infrastructure.Migrations.0001_initial.sql"),
        new("0002_local_sqlite", "TeachingApp.Infrastructure.Migrations.0002_local.sql"),
        new("0003_academic_periods", "TeachingApp.Infrastructure.Migrations.0003_academic_periods.sql"),
        new("0004_courses", "TeachingApp.Infrastructure.Migrations.0004_courses.sql"),
        new("0005_course_validation", "TeachingApp.Infrastructure.Migrations.0005_course_validation.sql"),
        new("0006_content_model", "TeachingApp.Infrastructure.Migrations.0006_content_model.sql"),
        new("0007_lesson_summary", "TeachingApp.Infrastructure.Migrations.0007_lesson_summary.sql"),
        new("0008_material_state", "TeachingApp.Infrastructure.Migrations.0008_material_state.sql"),
        new("0009_publication_approvals", "TeachingApp.Infrastructure.Migrations.0009_publication_approvals.sql")
    ];

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var connection = context.Database.GetDbConnection();

        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        await ExecuteNonQueryAsync(connection, null, "PRAGMA foreign_keys = ON;", cancellationToken);
        if (await ReadIntAsync(connection, "PRAGMA foreign_keys;", cancellationToken) != 1)
        {
            throw new InvalidOperationException("SQLite nepovolilo vynucování cizích klíčů.");
        }

        if (!await MigrationTableExistsAsync(connection, cancellationToken))
        {
            await InitializeMigrationHistoryAsync(connection, cancellationToken);
        }

        var appliedMigrations = await ReadAppliedMigrationsAsync(connection, cancellationToken);
        var knownMigrations = Migrations.Select(migration => migration.Id).ToHashSet(StringComparer.Ordinal);
        var unknownMigrations = appliedMigrations.Except(knownMigrations, StringComparer.Ordinal).ToArray();
        if (unknownMigrations.Length != 0)
        {
            throw new InvalidOperationException(
                $"Databáze obsahuje nepodporované novější migrace: {string.Join(", ", unknownMigrations)}.");
        }

        foreach (var migration in Migrations)
        {
            if (appliedMigrations.Contains(migration.Id))
            {
                continue;
            }

            var script = await ReadMigrationAsync(migration.ResourceName, cancellationToken);
            var expectedObjects = GetCreatedObjectNames(script);
            if (migration.Id is "0004_courses" or "0006_content_model" or "0007_lesson_summary")
            {
                await ApplyMigrationAsync(connection, migration.Id, script, cancellationToken);
                appliedMigrations.Add(migration.Id);
                continue;
            }
            var existingObjects = await ReadObjectNamesAsync(connection, cancellationToken);
            var presentObjects = expectedObjects.Intersect(existingObjects, StringComparer.OrdinalIgnoreCase).ToArray();

            if (presentObjects.Length == expectedObjects.Count)
            {
                await ValidateRequiredColumnsAsync(connection, expectedObjects, cancellationToken);
                if (migration.Id == "0003_academic_periods")
                    await ValidatePeriodsSchemaAsync(connection, cancellationToken);
                await RecordBaselineAsync(connection, migration.Id, cancellationToken);
            }
            else if (presentObjects.Length != 0 ||
                     (migration.Id == Migrations[0].Id && existingObjects.Count != 0))
            {
                throw new InvalidOperationException(
                    $"Databáze neodpovídá celé známé verzi schématu ({migration.Id}). " +
                    "Nebyla změněna; před ruční opravou vytvořte její zálohu.");
            }
            else
            {
                await ApplyMigrationAsync(connection, migration.Id, script, cancellationToken);
            }

            appliedMigrations.Add(migration.Id);
        }

        await ValidatePeriodsSchemaAsync(connection, cancellationToken);
        await EnsureForeignKeyIntegrityAsync(connection, cancellationToken);
    }

    private static async Task ValidatePeriodsSchemaAsync(DbConnection connection, CancellationToken cancellationToken)
    {
        await ValidateRequiredColumnsAsync(connection, new HashSet<string> { "academic_semesters" }, cancellationToken);
        if (await ReadIntAsync(connection,
            "SELECT COUNT(*) FROM pragma_table_info('academic_years') WHERE name='archived';", cancellationToken) != 1)
            throw new InvalidOperationException("Schéma akademických období není úplné: chybí příznak archivace roku.");
    }

    private static async Task<HashSet<string>> ReadAppliedMigrationsAsync(
        DbConnection connection,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT migration_id FROM \"{MigrationTable}\";";
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var applied = new HashSet<string>(StringComparer.Ordinal);
        while (await reader.ReadAsync(cancellationToken))
        {
            applied.Add(reader.GetString(0));
        }

        return applied;
    }

    private static async Task<bool> MigrationTableExistsAsync(
        DbConnection connection,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT EXISTS(SELECT 1 FROM sqlite_master WHERE type='table' AND name=@migrationTable);";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "@migrationTable";
        parameter.Value = MigrationTable;
        command.Parameters.Add(parameter);
        return Convert.ToInt32(
            await command.ExecuteScalarAsync(cancellationToken),
            System.Globalization.CultureInfo.InvariantCulture) == 1;
    }

    private static async Task InitializeMigrationHistoryAsync(
        DbConnection connection,
        CancellationToken cancellationToken)
    {
        var baselineMigrations = new List<string>();
        var existingObjects = await ReadObjectNamesAsync(connection, cancellationToken);

        if (existingObjects.Count != 0)
        {
            var sharedMigration = Migrations[0];
            var sharedScript = await ReadMigrationAsync(sharedMigration.ResourceName, cancellationToken);
            var sharedObjects = GetCreatedObjectNames(sharedScript);
            if (!sharedObjects.IsSubsetOf(existingObjects))
            {
                throw new InvalidOperationException(
                    $"Databáze neodpovídá celé známé verzi schématu ({sharedMigration.Id}). " +
                    "Nebyla změněna; před ruční opravou vytvořte její zálohu.");
            }

            await ValidateRequiredColumnsAsync(connection, sharedObjects, cancellationToken);
            baselineMigrations.Add(sharedMigration.Id);

            var localMigration = Migrations[1];
            var localScript = await ReadMigrationAsync(localMigration.ResourceName, cancellationToken);
            var localObjects = GetCreatedObjectNames(localScript);
            var presentLocalObjects = localObjects.Intersect(existingObjects, StringComparer.OrdinalIgnoreCase);
            var presentLocalObjectCount = presentLocalObjects.Count();
            if (presentLocalObjectCount != 0 && presentLocalObjectCount != localObjects.Count)
            {
                throw new InvalidOperationException(
                    $"Databáze neodpovídá celé známé verzi schématu ({localMigration.Id}). " +
                    "Nebyla změněna; před ruční opravou vytvořte její zálohu.");
            }

            if (presentLocalObjectCount == localObjects.Count)
            {
                await ValidateRequiredColumnsAsync(connection, localObjects, cancellationToken);
                baselineMigrations.Add(localMigration.Id);
            }
        }

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await ExecuteNonQueryAsync(
            connection,
            transaction,
            $"CREATE TABLE \"{MigrationTable}\" (migration_id TEXT PRIMARY KEY NOT NULL, applied_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP);",
            cancellationToken);
        foreach (var migrationId in baselineMigrations)
        {
            await InsertMigrationRecordAsync(connection, transaction, migrationId, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task<HashSet<string>> ReadObjectNamesAsync(
        DbConnection connection,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT name FROM sqlite_master WHERE type IN ('table','index','view','trigger') " +
            "AND name NOT LIKE 'sqlite_%' AND name <> @migrationTable;";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "@migrationTable";
        parameter.Value = MigrationTable;
        command.Parameters.Add(parameter);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (await reader.ReadAsync(cancellationToken))
        {
            names.Add(reader.GetString(0));
        }

        return names;
    }

    private static HashSet<string> GetCreatedObjectNames(string script)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match match in CreatedObjectPattern.Matches(script))
        {
            names.Add(match.Groups[1].Value);
        }

        if (names.Count == 0)
        {
            throw new InvalidOperationException("SQL migrační skript neobsahuje žádné databázové objekty.");
        }

        return names;
    }

    private static async Task ValidateRequiredColumnsAsync(
        DbConnection connection,
        IReadOnlySet<string> expectedObjects,
        CancellationToken cancellationToken)
    {
        foreach (var (table, requiredColumns) in RequiredColumns)
        {
            if (!expectedObjects.Contains(table))
            {
                continue;
            }

            await using var command = connection.CreateCommand();
            command.CommandText = $"PRAGMA table_info(\"{table}\");";
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            var actualColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            while (await reader.ReadAsync(cancellationToken))
            {
                actualColumns.Add(reader.GetString(1));
            }

            if (requiredColumns.Any(column => !actualColumns.Contains(column)))
            {
                throw new InvalidOperationException(
                    $"Tabulka {table} neodpovídá očekávanému schématu. " +
                    "Databáze nebyla změněna; před ruční opravou vytvořte její zálohu.");
            }
        }
    }

    private static async Task ApplyMigrationAsync(
        DbConnection connection,
        string migrationId,
        string script,
        CancellationToken cancellationToken)
    {
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await ExecuteNonQueryAsync(connection, transaction, script, cancellationToken);
        await InsertMigrationRecordAsync(connection, transaction, migrationId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task RecordBaselineAsync(
        DbConnection connection,
        string migrationId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await InsertMigrationRecordAsync(connection, transaction, migrationId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task InsertMigrationRecordAsync(
        DbConnection connection,
        DbTransaction transaction,
        string migrationId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"INSERT INTO \"{MigrationTable}\" (migration_id) VALUES (@migrationId);";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "@migrationId";
        parameter.Value = migrationId;
        command.Parameters.Add(parameter);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<string> ReadMigrationAsync(
        string resourceName,
        CancellationToken cancellationToken)
    {
        await using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Vestavěný migrační skript {resourceName} nebyl nalezen.");
        using var reader = new StreamReader(stream);
        return await reader.ReadToEndAsync(cancellationToken);
    }

    private static async Task ExecuteNonQueryAsync(
        DbConnection connection,
        DbTransaction? transaction,
        string sql,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<int> ReadIntAsync(
        DbConnection connection,
        string sql,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        var value = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture);
    }

    private static async Task EnsureForeignKeyIntegrityAsync(
        DbConnection connection,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA foreign_key_check;";
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (await reader.ReadAsync(cancellationToken))
        {
            throw new InvalidOperationException("Databáze obsahuje porušené cizí klíče.");
        }
    }

    private sealed record Migration(string Id, string ResourceName);
}


