using System.IO;
using TeachingApp.Infrastructure.Persistence;

namespace TeachingApp.Tests;

public sealed class ExportProcessRunnerTests
{
    [Fact]
    public async Task CapturesOutputAndExitCodeWithoutShell()
    {
        var runner = new ExportProcessRunner();
        var result = await runner.RunAsync("dotnet", ["--version"], TimeSpan.FromSeconds(30));
        Assert.Equal(0, result.ExitCode);
        Assert.False(string.IsNullOrWhiteSpace(result.StandardOutput));
    }

    [Fact]
    public async Task CancellationStopsProcess()
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe");
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new ExportProcessRunner().RunAsync(path, ["-NoProfile", "-Command", "Start-Sleep -Seconds 30"], TimeSpan.FromSeconds(10), cancellation.Token));
    }

    [Fact]
    public async Task TimeoutStopsProcess()
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe");
        await Assert.ThrowsAsync<TimeoutException>(() => new ExportProcessRunner().RunAsync(path, ["-NoProfile", "-Command", "Start-Sleep -Seconds 30"], TimeSpan.FromMilliseconds(500)));
    }
}

