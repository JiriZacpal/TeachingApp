using System.IO;
using System.IO.Compression;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TeachingApp.Application.Services;
using TeachingApp.Application.Settings;
using TeachingApp.Domain.Enums;
using TeachingApp.Infrastructure.Persistence;
using TeachingApp.Infrastructure.Persistence.Repositories;
using TeachingApp.Infrastructure.Settings;

namespace TeachingApp.Tests;

public sealed class PublicationTests
{
    [Fact]
    public async Task PackageRequiresCurrentExplicitApprovalAndNeverIncludesSolutions()
    {
        var cs = new SqliteConnectionStringBuilder { DataSource = $"publication-{Guid.NewGuid():N}", Mode = SqliteOpenMode.Memory, Cache = SqliteCacheMode.Shared, ForeignKeys = true }.ToString();
        await using var anchor = new SqliteConnection(cs); await anchor.OpenAsync();
        var factory = new Factory(cs); await new DatabaseInitializer(factory).InitializeAsync();
        var year = await new AcademicYearService(new AcademicYearRepository(factory)).CreateAsync("2026/2027", new DateOnly(2026, 9, 1), new DateOnly(2027, 8, 31));
        var course = await new CourseService(new CourseRepository(factory)).CreateAsync("KMI", "ALG", "Algoritmy");
        var edition = await new CourseEditionService(new CourseEditionRepository(factory), new CourseRepository(factory), new AcademicYearRepository(factory)).CreateAsync(course.Id, year.Id, SemesterType.Winter, "Algoritmy");
        var content = new ContentRepository(factory); var lesson = await new LessonService(new LessonRepository(factory), content).CreateAsync(edition.Id, 1, "Lekce");
        var root = Path.Combine(Path.GetTempPath(), "publication-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(Path.Combine(root, "course"));
        try
        {
            var example = Path.Combine(root, "course", "example.py"); var solution = Path.Combine(root, "course", "solution.py");
            await File.WriteAllTextAsync(example, "student"); await File.WriteAllTextAsync(solution, "secret");
            var settings = new SettingsService(root); settings.Save(new AppSettings { TeachingRoot = root, DatabasePath = Path.Combine(root, "app.db") });
            var dirs = new CourseDirectoryService(factory, settings); var management = new MaterialManagementService(factory, dirs);
            var exampleId = await management.SaveAsync(edition.Id, lesson.Id, null, "example", "Příklad", "course", example, false, false);
            var solutionId = await management.SaveAsync(edition.Id, lesson.Id, null, "example", "Řešení", "course", solution, false, true);
            var service = new PublicationService(content, dirs, management, factory);
            var output = Path.Combine(root, "package.zip");
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreatePackageAsync(lesson.Id, "course", output, [exampleId]));
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.SetApprovalAsync(lesson.Id, "course", [solutionId], true));
            await service.SetApprovalAsync(lesson.Id, "course", [exampleId], true);
            await service.CreatePackageAsync(lesson.Id, "course", output, [exampleId]);
            using (var zip = ZipFile.OpenRead(output)) { Assert.Single(zip.Entries); Assert.Equal("example.py", zip.Entries[0].FullName); }
            await File.WriteAllTextAsync(example, "changed");
            Assert.False(Assert.Single(await service.InspectAsync(lesson.Id, "course"), x => x.Material.Id == exampleId).Approved);
            Assert.False((await content.GetMetadataAsync(exampleId))!.PublishRequested);
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreatePackageAsync(lesson.Id, "course", Path.Combine(root, "new.zip"), [exampleId]));
        }
        finally { Directory.Delete(root, true); }
    }
    private sealed class Factory(string cs) : IDbContextFactory<TeachingAppDbContext>
    {
        public TeachingAppDbContext CreateDbContext() => new(new DbContextOptionsBuilder<TeachingAppDbContext>().UseSqlite(cs).Options);
    }
}
