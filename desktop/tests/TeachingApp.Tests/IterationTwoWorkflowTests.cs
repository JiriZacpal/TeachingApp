using System.IO;
using System.IO.Compression;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using TeachingApp.Application.Services;
using TeachingApp.Application.Settings;
using TeachingApp.Domain.Enums;
using TeachingApp.Infrastructure.Persistence;
using TeachingApp.Infrastructure.Persistence.Repositories;
using TeachingApp.Infrastructure.Settings;

namespace TeachingApp.Tests;

public sealed class IterationTwoWorkflowTests
{
    [Fact]
    public async Task ImportEditExportApprovePackageAndReopenPersistedDatabase()
    {
        var python = Environment.GetEnvironmentVariable("TEACHINGAPP_EXPORT_TEST_PYTHON");
        if (string.IsNullOrEmpty(python)) return;
        var root = Path.Combine(Path.GetTempPath(), "teaching-workflow-" + Guid.NewGuid().ToString("N"));
        var courseRoot = Path.Combine(root, "výuka", "kurz s mezerou");
        Directory.CreateDirectory(Path.Combine(courseRoot, "02_promenne"));
        const string notebook = """{"nbformat":4,"nbformat_minor":5,"metadata":{},"cells":[{"cell_type":"markdown","id":"private","metadata":{"tags":["teacher-only"]},"source":"PRIVATE_MARKER"},{"cell_type":"markdown","id":"public","metadata":{},"source":"Veřejný obsah"}]}""";
        var nestedPath = Path.Combine(courseRoot, "02_promenne", "prezentace.ipynb");
        await File.WriteAllTextAsync(nestedPath, notebook);
        await File.WriteAllTextAsync(Path.Combine(courseRoot, "01_uvod.ipynb"), notebook);
        var dbPath = Path.Combine(root, "workflow.db");
        var factory = new Factory(dbPath);
        try
        {
            await new DatabaseInitializer(factory).InitializeAsync();
            var year = await new AcademicYearService(new AcademicYearRepository(factory)).CreateAsync("2026/2027", new(2026, 9, 1), new(2027, 8, 31));
            var courses = new CourseRepository(factory);
            var course = await new CourseService(courses).CreateAsync("KMI", "TEST", "Testovací kurz");
            var edition = await new CourseEditionService(new CourseEditionRepository(factory), courses, new AcademicYearRepository(factory)).CreateAsync(course.Id, year.Id, SemesterType.Winter, "Testovací kurz");
            var settings = new SettingsService(root); settings.Save(new AppSettings { TeachingRoot = Path.Combine(root, "výuka"), DatabasePath = dbPath, PythonPath = python });
            var directories = new CourseDirectoryService(factory, settings); await directories.SaveAsync(edition.Id, courseRoot);
            var content = new ContentRepository(factory); var lessons = new LessonService(new LessonRepository(factory), content);
            var import = new CourseScanImportService(factory, lessons, content); var scan = await new CourseScanner().ScanAsync(courseRoot);
            Assert.Empty(scan.Errors); Assert.Equal(2, scan.Materials.Count);
            await import.ImportAsync(edition.Id, scan.Materials.Select((item, index) => new ScanImportItem(item.RelativePath, item.Sha256, item.Kind, item.SuggestedLesson!, null, item.SuggestedLesson, index)).ToArray());
            var lesson = Assert.Single(await lessons.GetByEditionAsync(edition.Id), x => x.Title == "02_promenne");
            Assert.Equal("02_promenne", lesson.RelativePath);
            await lessons.SaveAsync(lesson.Id, lesson.Title, "# Osnova", "Stručný obsah", lesson.RelativePath);
            var material = Assert.Single(await content.GetMaterialsAsync(lesson.Id));
            var notebookService = new NotebookService(); var document = notebookService.Load(nestedPath);
            ((JsonObject)document.Cells[1]!["metadata"]!)["slideshow"] = new JsonObject { ["slide_type"] = "slide" };
            notebookService.Save(document);
            var exporter = new NotebookExportService(content, directories, settings, factory);
            var exported = await exporter.ExportAsync(material, "kurz s mezerou", "student-ipynb");
            Assert.DoesNotContain("PRIVATE_MARKER", await File.ReadAllTextAsync(exported));
            var output = Assert.Single(await content.GetMaterialsAsync(lesson.Id), x => x.SourceMaterialId == material.Id);
            var management = new MaterialManagementService(factory, directories);
            var publication = new PublicationService(content, directories, management, factory);
            await publication.SetApprovalAsync(lesson.Id, "kurz s mezerou", [output.Id], true);
            var package = Path.Combine(root, "students.zip");
            await publication.CreatePackageAsync(lesson.Id, "kurz s mezerou", package, [output.Id]);
            using (var zip = ZipFile.OpenRead(package)) { Assert.Equal("prezentace_student.ipynb", Assert.Single(zip.Entries).FullName); }
            var reopened = new Factory(dbPath); await new DatabaseInitializer(reopened).InitializeAsync();
            var restoredLessons = new LessonService(new LessonRepository(reopened), new ContentRepository(reopened));
            var restored = Assert.Single(await restoredLessons.GetByEditionAsync(edition.Id), x => x.Id == lesson.Id);
            Assert.Equal("# Osnova", restored.Outline);
            var restoredContent = new ContentRepository(reopened);
            Assert.Equal(2, (await restoredContent.GetMaterialsAsync(lesson.Id)).Count);
            Assert.True((await restoredContent.GetMetadataAsync(output.Id))!.PublishRequested);
        }
        finally { SqliteConnection.ClearAllPools(); Directory.Delete(root, true); }
    }

    private sealed class Factory(string path) : IDbContextFactory<TeachingAppDbContext>
    {
        public TeachingAppDbContext CreateDbContext() => new(new DbContextOptionsBuilder<TeachingAppDbContext>().UseSqlite("Data Source=" + path).Options);
    }
}
