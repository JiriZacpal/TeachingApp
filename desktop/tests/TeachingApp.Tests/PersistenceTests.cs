using System.Reflection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.IO;
using TeachingApp.Application.Services;
using TeachingApp.Domain.Entities;
using TeachingApp.Domain.Enums;
using TeachingApp.Infrastructure;
using TeachingApp.Infrastructure.Persistence;
using TeachingApp.Infrastructure.Persistence.Repositories;

namespace TeachingApp.Tests;

public sealed class PersistenceTests
{
    [Fact]
    public async Task Validation_migration_rolls_back_if_existing_data_is_invalid()
    {
        var cs = new SqliteConnectionStringBuilder { DataSource = $"migration-{Guid.NewGuid():N}", Mode = SqliteOpenMode.Memory, Cache = SqliteCacheMode.Shared, ForeignKeys = true }.ToString();
        await using var connection = new SqliteConnection(cs); await connection.OpenAsync();
        var initializer = new DatabaseInitializer(new TestContextFactory(cs));
        await initializer.InitializeAsync();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "DROP TRIGGER course_validation_0005_insert; DROP TRIGGER course_validation_0005_update; DROP TRIGGER edition_validation_0005_insert; DROP TRIGGER edition_validation_0005_update; DROP INDEX ux_courses_stag_whitespace; DELETE FROM __teachingapp_migrations WHERE migration_id='0005_course_validation'; INSERT INTO courses(id,department,code,name) VALUES('legacy','KMI','BAD',char(160));";
            await command.ExecuteNonQueryAsync();
        }
        await Assert.ThrowsAsync<SqliteException>(() => initializer.InitializeAsync());
        await using var check = connection.CreateCommand();
        check.CommandText = "SELECT (SELECT count(*) FROM courses WHERE id='legacy') || ':' || (SELECT count(*) FROM sqlite_master WHERE name='course_validation_0005_preflight') || ':' || (SELECT count(*) FROM __teachingapp_migrations WHERE migration_id='0005_course_validation')";
        Assert.Equal("1:0:0", await check.ExecuteScalarAsync());
    }
    [Fact]
    public async Task Legacy_courses_migrate_without_losing_existing_editions()
    {
        var cs = new SqliteConnectionStringBuilder { DataSource = $"legacy-{Guid.NewGuid():N}", Mode = SqliteOpenMode.Memory, Cache = SqliteCacheMode.Shared, ForeignKeys = true }.ToString();
        await using var connection = new SqliteConnection(cs); await connection.OpenAsync();
        var assembly = typeof(DatabaseInitializer).Assembly;
        await ExecuteEmbeddedScriptAsync(connection, assembly, "TeachingApp.Infrastructure.Migrations.0001_initial.sql");
        await ExecuteEmbeddedScriptAsync(connection, assembly, "TeachingApp.Infrastructure.Migrations.0002_local.sql");
        await ExecuteEmbeddedScriptAsync(connection, assembly, "TeachingApp.Infrastructure.Migrations.0003_academic_periods.sql");
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "INSERT INTO courses(id,department,code,name) VALUES ('legacy','kmi','alg','Algoritmy');";
            await command.ExecuteNonQueryAsync();
        }
        await new DatabaseInitializer(new TestContextFactory(cs)).InitializeAsync();
        await using var check = connection.CreateCommand();
        check.CommandText = "SELECT department || '/' || code || '/' || archived FROM courses WHERE id='legacy'";
        Assert.Equal("KMI/ALG/0", await check.ExecuteScalarAsync());
    }
    [Fact]
    public async Task Initialization_is_repeatable_and_foreign_keys_are_enforced()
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

        var contextFactory = new TestContextFactory(connectionString);
        var initializer = new DatabaseInitializer(contextFactory);
        await initializer.InitializeAsync();

        var academicYearService = new AcademicYearService(new AcademicYearRepository(contextFactory));
        var createdYear = await academicYearService.CreateAsync(
            "2026/2027",
            new DateOnly(2026, 9, 1),
            new DateOnly(2027, 8, 31));

        await initializer.InitializeAsync();

        var persistedYear = await academicYearService.GetByIdAsync(createdYear.Id);
        Assert.Equal(createdYear, persistedYear);

        await using var context = contextFactory.CreateDbContext();
        context.CourseEditions.Add(new CourseEdition(
            Guid.NewGuid(),
            Guid.NewGuid(),
            createdYear.Id,
            SemesterType.Winter,
            "Neexistující předmět"));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task Course_codes_are_normalized_and_duplicates_are_rejected()
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = $"TeachingApp-{Guid.NewGuid():N}", Mode = SqliteOpenMode.Memory,
            Cache = SqliteCacheMode.Shared, ForeignKeys = true
        }.ToString();
        await using var anchor = new SqliteConnection(connectionString);
        await anchor.OpenAsync();
        var factory = new TestContextFactory(connectionString);
        await new DatabaseInitializer(factory).InitializeAsync();
        var service = new CourseService(new CourseRepository(factory));
        var course = await service.CreateAsync(" kmi ", " alg ", "Algoritmy");
        Assert.Equal("KMI", course.Department);
        Assert.Equal("ALG", course.Code);
        Assert.Equal(course, await service.GetByIdAsync(course.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAsync("KMI", "AlG", "Jiný"));
    }
    [Fact]
    public async Task Course_edition_service_rejects_duplicate_course_period()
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

        var contextFactory = new TestContextFactory(connectionString);
        await new DatabaseInitializer(contextFactory).InitializeAsync();

        var academicYearService = new AcademicYearService(new AcademicYearRepository(contextFactory));
        var academicYear = await academicYearService.CreateAsync(
            "2026/2027",
            new DateOnly(2026, 9, 1),
            new DateOnly(2027, 8, 31));
        var courseService = new CourseService(new CourseRepository(contextFactory));
        var course = await courseService.CreateAsync("KMI", "ALG", "Algoritmy");
        var editionRepository = new CourseEditionRepository(contextFactory);
        var editionService = new CourseEditionService(
            editionRepository,
            new CourseRepository(contextFactory),
            new AcademicYearRepository(contextFactory));

        await editionService.CreateAsync(course.Id, academicYear.Id, SemesterType.Winter, "Algoritmy");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => editionService.CreateAsync(course.Id, academicYear.Id, SemesterType.Winter, "Algoritmy 2"));
    }

    [Fact]
    public async Task Initialization_adopts_existing_schema_and_preserves_its_data()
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

        var assembly = typeof(DatabaseInitializer).Assembly;
        await ExecuteEmbeddedScriptAsync(
            anchorConnection,
            assembly,
            "TeachingApp.Infrastructure.Migrations.0001_initial.sql");
        await ExecuteEmbeddedScriptAsync(
            anchorConnection,
            assembly,
            "TeachingApp.Infrastructure.Migrations.0002_local.sql");

        var expectedId = Guid.NewGuid();
        await using (var seedCommand = anchorConnection.CreateCommand())
        {
            seedCommand.CommandText =
                "INSERT INTO academic_years (id, name, starts_on, ends_on) " +
                "VALUES (@id, 'Existing year', '2025-09-01', '2026-08-31');";
            seedCommand.Parameters.AddWithValue("@id", expectedId.ToString());
            await seedCommand.ExecuteNonQueryAsync();
        }

        var contextFactory = new TestContextFactory(connectionString);
        await new DatabaseInitializer(contextFactory).InitializeAsync();

        var academicYearService = new AcademicYearService(new AcademicYearRepository(contextFactory));
        var preservedYears = await academicYearService.GetAllAsync();
        var preservedYear = Assert.Single(preservedYears);
        Assert.Equal(expectedId, preservedYear.Id);
        Assert.Equal("Existing year", preservedYear.Name);
        Assert.Equal(preservedYear, await academicYearService.GetByIdAsync(expectedId));
    }

    [Fact]
    public async Task Infrastructure_persistence_services_resolve_from_dependency_injection()
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = $"TeachingApp-{Guid.NewGuid():N}",
            Mode = SqliteOpenMode.Memory,
            Cache = SqliteCacheMode.Shared
        }.ToString();
        await using var anchorConnection = new SqliteConnection(connectionString);
        await anchorConnection.OpenAsync();

        var services = new ServiceCollection();
        services.AddTeachingAppInfrastructure(connectionString);
        services.AddTransient<AcademicYearService>();
        using var provider = services.BuildServiceProvider();

        await provider.GetRequiredService<IDatabaseInitializer>().InitializeAsync();
        var academicYear = await provider.GetRequiredService<AcademicYearService>().CreateAsync(
            "2026/2027",
            new DateOnly(2026, 9, 1),
            new DateOnly(2027, 8, 31));

        Assert.NotNull(await provider.GetRequiredService<AcademicYearService>().GetByIdAsync(academicYear.Id));
    }

    [Fact]
    public async Task Initialization_rejects_an_incomplete_existing_database_without_modifying_it()
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = $"TeachingApp-{Guid.NewGuid():N}",
            Mode = SqliteOpenMode.Memory,
            Cache = SqliteCacheMode.Shared
        }.ToString();
        await using var anchorConnection = new SqliteConnection(connectionString);
        await anchorConnection.OpenAsync();
        await using (var command = anchorConnection.CreateCommand())
        {
            command.CommandText =
                "CREATE TABLE courses (id TEXT PRIMARY KEY NOT NULL, name TEXT NOT NULL);" +
                "INSERT INTO courses (id, name) VALUES ('preserve-me', 'Existing data');";
            await command.ExecuteNonQueryAsync();
        }

        var contextFactory = new TestContextFactory(connectionString);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => new DatabaseInitializer(contextFactory).InitializeAsync());

        await using var verification = anchorConnection.CreateCommand();
        verification.CommandText =
            "SELECT " +
            "(SELECT COUNT(*) FROM courses WHERE id='preserve-me' AND name='Existing data'), " +
            "(SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='__teachingapp_migrations');";
        await using var reader = await verification.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        Assert.Equal(1, reader.GetInt32(0));
        Assert.Equal(0, reader.GetInt32(1));
    }

    private static async Task ExecuteEmbeddedScriptAsync(
        SqliteConnection connection,
        Assembly assembly,
        string resourceName)
    {
        await using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Migrační skript {resourceName} nebyl nalezen.");
        using var reader = new StreamReader(stream);
        await using var command = connection.CreateCommand();
        command.CommandText = await reader.ReadToEndAsync();
        await command.ExecuteNonQueryAsync();
    }

    private sealed class TestContextFactory(string connectionString) : IDbContextFactory<TeachingAppDbContext>
    {
        private readonly DbContextOptions<TeachingAppDbContext> _options =
            new DbContextOptionsBuilder<TeachingAppDbContext>()
                .UseSqlite(connectionString)
                .Options;

        public TeachingAppDbContext CreateDbContext() => new(_options);

        public Task<TeachingAppDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(CreateDbContext());
    }
}
