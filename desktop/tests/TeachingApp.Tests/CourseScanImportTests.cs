using System.IO;
using TeachingApp.Infrastructure.Settings;
using TeachingApp.Application.Settings;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TeachingApp.Application.Services;
using TeachingApp.Domain.Entities;
using TeachingApp.Domain.Enums;
using TeachingApp.Infrastructure.Persistence;
using TeachingApp.Infrastructure.Persistence.Repositories;

namespace TeachingApp.Tests;

public sealed class CourseScanImportTests
{
    [Fact]
    public async Task LinkedDirectoriesAreNeitherScannedNorResolved()
    {
        var root = Path.Combine(Path.GetTempPath(), "teaching-link-" + Guid.NewGuid().ToString("N"));
        var course = Path.Combine(root, "course"); var outside = Path.Combine(root, "outside"); var link = Path.Combine(course, "link");
        Directory.CreateDirectory(course); Directory.CreateDirectory(outside);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(outside, "secret.ipynb"), "outside");
            // A junction does not require the Windows symbolic-link privilege.
            var start = new System.Diagnostics.ProcessStartInfo(Environment.GetEnvironmentVariable("COMSPEC") ?? "cmd.exe")
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var arg in new[] { "/d", "/c", "mklink", "/J", link, outside }) start.ArgumentList.Add(arg);
            using var process = System.Diagnostics.Process.Start(start)!;
            var stdout = process.StandardOutput.ReadToEndAsync(); var stderr = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            Assert.True(process.ExitCode == 0, "Vytvoření testovacího junction selhalo: " + await stdout + await stderr);
            var scan = await new CourseScanner().ScanAsync(course);
            Assert.Empty(scan.Materials);
            var settings = new SettingsService(root); settings.Save(new AppSettings { TeachingRoot = root, DatabasePath = Path.Combine(root, "test.db") });
            var directories = new CourseDirectoryService(new Factory("Data Source=:memory:"), settings);
            Assert.Throws<InvalidOperationException>(() => directories.ResolveCourseFile("course", "link/secret.ipynb"));
        }
        finally { if (Directory.Exists(link)) Directory.Delete(link); Directory.Delete(root, true); }
    }
    [Fact]
    public async Task ImportIsIdempotentAndRollsBackInvalidSelection()
    {
        var cs = new SqliteConnectionStringBuilder { DataSource = $"scan-{Guid.NewGuid():N}", Mode = SqliteOpenMode.Memory, Cache = SqliteCacheMode.Shared, ForeignKeys = true }.ToString();
        await using var anchor = new SqliteConnection(cs); await anchor.OpenAsync();
        var factory = new Factory(cs); await new DatabaseInitializer(factory).InitializeAsync();
        var year = await new AcademicYearService(new AcademicYearRepository(factory)).CreateAsync("2026/2027", new DateOnly(2026, 9, 1), new DateOnly(2027, 8, 31));
        var course = await new CourseService(new CourseRepository(factory)).CreateAsync("KMI", "ALG", "Algoritmy");
        var edition = await new CourseEditionService(new CourseEditionRepository(factory), new CourseRepository(factory), new AcademicYearRepository(factory)).CreateAsync(course.Id, year.Id, SemesterType.Winter, "Algoritmy");
        var content = new ContentRepository(factory); var lessonService = new LessonService(new LessonRepository(factory), content);
        var service = new CourseScanImportService(factory, lessonService, content);
        var hash = new string('a', 64);
        var first = new ScanImportItem("01/a.ipynb", hash, "notebook", "Ručně upravený název", null, "Úvod", 1);
        await service.ImportAsync(edition.Id, [first]);
        await service.ImportAsync(edition.Id, [first with { Title = "Přepsaný" }]);
        var inventory = await service.InventoryAsync(edition.Id);
        Assert.Single(inventory.Lessons); var material = Assert.Single(inventory.Materials);
        Assert.Equal("Ručně upravený název", material.Material.Title);
        Assert.Equal(hash, material.Hash);
        var lessonId = Assert.Single(inventory.Lessons).Id;
        await service.ImportAsync(edition.Id, [new("01/dalsi.pdf", hash, "handout_pdf", "Podklad", lessonId, null, 1)]);
        Assert.Equal(2, (await content.GetMaterialsAsync(lessonId)).Count);
        await service.RemapAsync(edition.Id, material.Material.Id, "01/prejmenovano.ipynb");
        Assert.Contains((await service.InventoryAsync(edition.Id)).Materials, m => m.Material.Id == material.Material.Id && m.Material.RelativePath == "01/prejmenovano.ipynb");
        await Assert.ThrowsAsync<ArgumentException>(() => service.ImportAsync(edition.Id, [
            new("02/b.ipynb", hash, "notebook", "B", null, "Druhá", 2),
            new("03/c.ipynb", hash, "bad", "C", null, "Třetí", 3)]));
        inventory = await service.InventoryAsync(edition.Id);
        Assert.Single(inventory.Lessons); Assert.Equal(2, inventory.Materials.Count);
        await service.ImportAsync(edition.Id, [
            new("02_promenne/úvod.ipynb", hash, "notebook", "Úvod", null, "02_promenne", 2),
            new("02_promenne/priklady/úkol.py", hash, "example", "Úkol", null, "02_promenne", 3),
            new("03.ipynb", hash, "notebook", "Další", null, "03", 4)]);
        inventory = await service.InventoryAsync(edition.Id);
        var imported = Assert.Single(inventory.Lessons, l => l.Title == "02_promenne");
        Assert.Equal("02_promenne", imported.RelativePath);
        Assert.Equal(2, inventory.Materials.Count(m => m.Material.LessonId == imported.Id));
        Assert.Contains(inventory.Lessons, l => l.Title == "03" && l.RelativePath == null);
        var root = Path.Combine(Path.GetTempPath(), "teaching-material-" + Guid.NewGuid());
        Directory.CreateDirectory(Path.Combine(root, "kurz", "01"));
        try
        {
            var file = Path.Combine(root, "kurz", "01", "prejmenovano.ipynb");
            await File.WriteAllTextAsync(file, "první obsah");
            var settings = new SettingsService(root);
            settings.Save(new AppSettings { TeachingRoot = root, DatabasePath = Path.Combine(root, "test.db") });
            var paths = new CourseDirectoryService(factory, settings);
            Assert.Throws<ArgumentException>(() => paths.ResolveCourseFile("kurz", "../mimo.txt"));
            var overview = new MaterialOverviewService(content, paths, new MaterialManagementService(factory, paths));
            await overview.GetAsync(lessonId, "kurz", true);
            var firstHash = (await content.GetMetadataAsync(material.Material.Id))!.Sha256;
            await File.WriteAllTextAsync(file, "změněný obsah");
            await overview.GetAsync(lessonId, "kurz", true);
            var secondHash = (await content.GetMetadataAsync(material.Material.Id))!.Sha256;
            Assert.NotEqual(firstHash, secondHash);
            Assert.Contains(await content.GetRevisionsAsync(material.Material.Id), x => x.Sha256 == firstHash);
            File.Delete(file);
            await overview.GetAsync(lessonId, "kurz", true);
            Assert.Equal("missing", (await content.GetMetadataAsync(material.Material.Id))!.Availability);
            Assert.Equal(2, (await content.GetMaterialsAsync(lessonId)).Count);
            var answer = Path.Combine(root, "kurz", "01", "reseni.py");
            await File.WriteAllTextAsync(answer, "print(1)");
            var management = new MaterialManagementService(factory, paths);
            var answerId = await management.SaveAsync(edition.Id, lessonId, null, "example", "Řešení", "kurz", answer, false, true);
            Assert.True(await management.IsSolutionAsync(answerId));
            await Assert.ThrowsAsync<InvalidOperationException>(() => management.SaveAsync(edition.Id, lessonId, null, "example", "Duplicitní", "kurz", answer, false, false));
            await Assert.ThrowsAsync<SqliteException>(() => content.SaveMetadataAsync(new(answerId, "available", null, DateTimeOffset.UtcNow, true)));
            await management.RemoveAsync(edition.Id, answerId);
            Assert.True(File.Exists(answer));
            Assert.DoesNotContain(await content.GetMaterialsAsync(lessonId), x => x.Id == answerId);
            await using var db = factory.CreateDbContext();
            Assert.True(await db.Materials.AnyAsync(x => x.Id == answerId));
        }
        finally { Directory.Delete(root, true); }
    }
    private sealed class Factory(string cs) : IDbContextFactory<TeachingAppDbContext>
    {
        public TeachingAppDbContext CreateDbContext() => new(new DbContextOptionsBuilder<TeachingAppDbContext>().UseSqlite(cs).Options);
    }
}





