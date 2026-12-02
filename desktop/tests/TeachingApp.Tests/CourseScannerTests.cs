using System.IO;
using TeachingApp.Infrastructure.Persistence;

namespace TeachingApp.Tests;

public sealed class CourseScannerTests
{
    [Fact]
    public async Task FindsAndNaturallyOrdersMaterialsWithoutScanningExportOrHiddenFolders()
    {
        var root = Path.Combine(Path.GetTempPath(), "teaching-scan-" + Guid.NewGuid());
        Directory.CreateDirectory(Path.Combine(root, "02_promenne", "assets"));
        Directory.CreateDirectory(Path.Combine(root, "10_dalsi"));
        Directory.CreateDirectory(Path.Combine(root, "export"));
        Directory.CreateDirectory(Path.Combine(root, ".git"));
        try
        {
            await File.WriteAllTextAsync(Path.Combine(root, "02_promenne", "a.ipynb"), "hello");
            await File.WriteAllTextAsync(Path.Combine(root, "02_promenne", "assets", "a.pdf"), "asset");
            await File.WriteAllTextAsync(Path.Combine(root, "10_dalsi", "b.ipynb"), "world");
            await File.WriteAllTextAsync(Path.Combine(root, "export", "output.pdf"), "export");
            await File.WriteAllTextAsync(Path.Combine(root, ".git", "ignored.ipynb"), "ignored");
            var result = await new CourseScanner().ScanAsync(root);
            Assert.Empty(result.Errors);
            Assert.Equal(3, result.Materials.Count);
            Assert.Equal("02_promenne/a.ipynb", result.Materials[0].RelativePath);
            Assert.Equal("02_promenne", result.Materials[0].SuggestedLesson);
            Assert.Equal("2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824", result.Materials[0].Sha256);
            Assert.True(result.Materials[1].NeedsReview);
            Assert.StartsWith("10_dalsi/", result.Materials[2].RelativePath);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task ScanningLessonFolderDoesNotIncludeSiblingLessons()
    {
        var root = Path.Combine(Path.GetTempPath(), "teaching-scope-" + Guid.NewGuid());
        var selected = Path.Combine(root, "01_uvod");
        var other = Path.Combine(root, "02_dalsi");
        Directory.CreateDirectory(selected); Directory.CreateDirectory(other);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(selected, "one.ipynb"), "one");
            await File.WriteAllTextAsync(Path.Combine(other, "two.ipynb"), "two");
            var scan = await new CourseScanner().ScanAsync(selected);
            Assert.Equal("one.ipynb", Assert.Single(scan.Materials).RelativePath);
        }
        finally { Directory.Delete(root, true); }
    }
    [Fact]
    public async Task CancellationIsPropagated()
    {
        using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new CourseScanner().ScanAsync(Path.GetTempPath(), cancellation.Token));
    }

    [Fact]
    public async Task MissingRootIsReported()
    {
        var result = await new CourseScanner().ScanAsync(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString()));
        Assert.Empty(result.Materials); Assert.Single(result.Errors);
    }
}


