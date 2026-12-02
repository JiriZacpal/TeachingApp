using System.IO;
using System.Net.Http;
using TeachingApp.Infrastructure.Persistence;

namespace TeachingApp.Tests;

public sealed class PresenterIntegrationTests
{
    [Fact]
    public async Task StartsLocalPresentationAndStopsOnDispose()
    {
        var python = Environment.GetEnvironmentVariable("TEACHINGAPP_EXPORT_TEST_PYTHON");
        if (string.IsNullOrEmpty(python)) return;
        var path = Path.Combine(Path.GetTempPath(), "presenter-" + Guid.NewGuid().ToString("N") + ".ipynb");
        await File.WriteAllTextAsync(path, """{"nbformat":4,"nbformat_minor":5,"metadata":{},"cells":[{"cell_type":"markdown","metadata":{"slideshow":{"slide_type":"slide"},"teacherapp":{"type":"trace","trace":{"steps":[{"line":1,"caption":"První krok","globals":{"x":"1"},"locals":null,"output":"","returned":""}]}}},"source":"# Test\n```python\nx = 1\n```"}]}""");
        try
        {
            var script = Path.Combine(AppContext.BaseDirectory, "TeachingPresenter", "presenter.py");
            using var session = await PresenterSession.StartAsync(python, script, path, false);
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            var html = await client.GetStringAsync(session.Address);
            Assert.Contains("Test", html);
            Assert.Contains("trace-widget", html);
            Assert.Contains("První krok", html);
            var address = session.Address;
            session.Dispose();
            await Assert.ThrowsAnyAsync<HttpRequestException>(() => client.GetStringAsync(address));
        }
        finally { File.Delete(path); }
    }
}
