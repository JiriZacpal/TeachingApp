using System.IO;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TeachingApp.Application.Services;
using TeachingApp.Application.Settings;
using TeachingApp.Domain.Enums;
using TeachingApp.Infrastructure.Persistence;
using TeachingApp.Infrastructure.Persistence.Repositories;
using TeachingApp.Infrastructure.Settings;

namespace TeachingApp.Tests;

public sealed class NotebookExportIntegrationTests
{
    [Fact]
    public async Task RegistersRepeatedExportsOnceAndKeepsPreviousFileAfterFailure()
    {
        var python = Environment.GetEnvironmentVariable("TEACHINGAPP_EXPORT_TEST_PYTHON");
        if (string.IsNullOrEmpty(python)) return; // Opt-in: requires the documented Python environment.
        var cs = new SqliteConnectionStringBuilder { DataSource = $"export-{Guid.NewGuid():N}", Mode = SqliteOpenMode.Memory, Cache = SqliteCacheMode.Shared, ForeignKeys = true }.ToString();
        await using var anchor = new SqliteConnection(cs); await anchor.OpenAsync();
        var factory = new Factory(cs); await new DatabaseInitializer(factory).InitializeAsync();
        var year = await new AcademicYearService(new AcademicYearRepository(factory)).CreateAsync("2026/2027", new DateOnly(2026, 9, 1), new DateOnly(2027, 8, 31));
        var course = await new CourseService(new CourseRepository(factory)).CreateAsync("KMI", "ALG", "Algoritmy");
        var edition = await new CourseEditionService(new CourseEditionRepository(factory), new CourseRepository(factory), new AcademicYearRepository(factory)).CreateAsync(course.Id, year.Id, SemesterType.Winter, "Algoritmy");
        var content = new ContentRepository(factory); var lessons = new LessonService(new LessonRepository(factory), content);
        var lesson = await lessons.CreateAsync(edition.Id, 1, "Lekce");
        var root = Path.Combine(Path.GetTempPath(), "teaching-export-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(Path.Combine(root, "course"));
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "course", "lesson"));
            await new LessonRepository(factory).SaveDetailsAsync(lesson.Id, "Lekce", "", "", "lesson");
            var sourcePath = Path.Combine(root, "course", "test.ipynb");
            await File.WriteAllTextAsync(sourcePath, """{"nbformat":4,"nbformat_minor":5,"metadata":{},"cells":[{"cell_type":"markdown","id":"secret","metadata":{"tags":["teacher-only"]},"source":"SECRET_MARKER"},{"cell_type":"markdown","id":"public","metadata":{},"source":"public"}]}""");
            var source = await content.AddMaterialAsync(edition.Id, lesson.Id, "notebook", "Zdroj", "test.ipynb", isMain: true);
            var settings = new SettingsService(root); settings.Save(new AppSettings { TeachingRoot = root, DatabasePath = Path.Combine(root, "test.db"), PythonPath = python });
            var directories = new CourseDirectoryService(factory, settings);
            var service = new NotebookExportService(content, directories, settings, factory);
            var first = await service.ExportAsync(source, "course", "student-ipynb");
            Assert.StartsWith(Path.Combine(root, "course", "lesson", "export") + Path.DirectorySeparatorChar, first, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("SECRET_MARKER", await File.ReadAllTextAsync(first));
            await Assert.ThrowsAsync<IOException>(() => service.ExportAsync(source, "course", "student-ipynb"));
            var second = await service.ExportAsync(source, "course", "student-ipynb", overwrite: true);
            var output = Assert.Single(await content.GetMaterialsAsync(lesson.Id), m => m.SourceMaterialId == source.Id);
            Assert.False((await content.GetMetadataAsync(output.Id))!.PublishRequested);
            var management = new MaterialManagementService(factory, directories);
            var publication = new PublicationService(content, directories, management, factory);
            await publication.SetApprovalAsync(lesson.Id, "course", [output.Id], true);
            Assert.True(Assert.Single(await publication.InspectAsync(lesson.Id, "course"), x => x.Material.Id == output.Id).Approved);
            await service.ExportAsync(source, "course", "student-ipynb", overwrite: true);
            Assert.False(Assert.Single(await publication.InspectAsync(lesson.Id, "course"), x => x.Material.Id == output.Id).Approved);
            await publication.SetApprovalAsync(lesson.Id, "course", [output.Id], true);
            await File.AppendAllTextAsync(sourcePath, " ");
            Assert.False(Assert.Single(await publication.InspectAsync(lesson.Id, "course"), x => x.Material.Id == output.Id).Approved);
            Assert.False((await content.GetMetadataAsync(output.Id))!.PublishRequested);
            Assert.Equal(3, (await content.GetExportsAsync(source.Id)).Count);
            output = Assert.Single(await content.GetMaterialsAsync(lesson.Id), m => m.SourceMaterialId == source.Id);
            var previous = await File.ReadAllBytesAsync(second);
            await File.WriteAllTextAsync(sourcePath, "invalid");
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.ExportAsync(source, "course", "student-ipynb", overwrite: true));
            Assert.Equal(previous, await File.ReadAllBytesAsync(second));
            Assert.True(File.Exists(first)); Assert.True(File.Exists(second));
            Assert.Equal(output.RelativePath, Assert.Single(await content.GetMaterialsAsync(lesson.Id), m => m.SourceMaterialId == source.Id).RelativePath);
            await File.WriteAllTextAsync(sourcePath, """{"nbformat":4,"nbformat_minor":5,"metadata":{},"cells":[{"cell_type":"markdown","id":"public","metadata":{"slideshow":{"slide_type":"slide"}},"source":"Public slide"},{"cell_type":"markdown","id":"private","metadata":{"tags":["teacher-only"]},"source":"SECRET_MARKER"}]}""");
            foreach (var profile in new[] { "teacher-html", "student-handout-pdf", "student-slides-pdf" })
            {
                var result = await service.ExportAsync(source, "course", profile);
                Assert.True(File.Exists(result));
                if (profile != "teacher-html") Assert.Equal("%PDF-", System.Text.Encoding.ASCII.GetString((await File.ReadAllBytesAsync(result))[..5]));
            }
            var materials = await content.GetMaterialsAsync(lesson.Id);
            Assert.Equal(4, materials.Count(m => m.SourceMaterialId == source.Id));
            Assert.Equal(new[] { "test_prezentace.html", "test_student.ipynb", "test_student.pdf", "test_student_prezentace.pdf" }, Directory.GetFiles(Path.Combine(root, "course", "lesson", "export")).Select(Path.GetFileName).OrderBy(x => x, StringComparer.Ordinal).ToArray());
            Assert.Empty(Directory.GetDirectories(Path.Combine(root, "course", "lesson", "export")));
            foreach (var item in materials.Where(m => m.SourceMaterialId == source.Id)) Assert.False((await content.GetMetadataAsync(item.Id))!.PublishRequested);
        }
        finally { Directory.Delete(root, true); }
    }
    private sealed class Factory(string cs) : IDbContextFactory<TeachingAppDbContext>
    {
        public TeachingAppDbContext CreateDbContext() => new(new DbContextOptionsBuilder<TeachingAppDbContext>().UseSqlite(cs).Options);
    }
}

