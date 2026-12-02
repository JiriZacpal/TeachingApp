using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace TeachingApp.Infrastructure.Persistence;

public sealed class PresenterSession : IDisposable
{
    private readonly Process process;
    private readonly Task<string> stderr;
    private PresenterSession(Process process, Task<string> stderr, Uri address) { this.process = process; this.stderr = stderr; Address = address; }
    public Uri Address { get; }
    public bool HasExited => process.HasExited;

    public static async Task<PresenterSession> StartAsync(string python, string script, string notebook, bool allowEdit, CancellationToken ct = default)
    {
        if (!File.Exists(python)) throw new FileNotFoundException("V Nastavení zvolte existující Python.", python);
        if (!File.Exists(script)) throw new FileNotFoundException("TeachingPresenter nebyl nalezen.", script);
        if (!File.Exists(notebook)) throw new FileNotFoundException("Notebook nebyl nalezen.", notebook);
        var start = new ProcessStartInfo(python) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8 };
        foreach (var arg in new[] { "-u", script, "serve", notebook, "--no-browser", "--port", "0" }) start.ArgumentList.Add(arg);
        if (allowEdit) start.ArgumentList.Add("--allow-edit");
        var process = Process.Start(start) ?? throw new InvalidOperationException("TeachingPresenter se nepodařilo spustit.");
        var stderr = DrainAsync(process.StandardError);
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            var line = await process.StandardOutput.ReadLineAsync(timeout.Token);
            if (line == null) throw new InvalidOperationException("TeachingPresenter skončil: " + await stderr);
            using var response = JsonDocument.Parse(line);
            var root = response.RootElement;
            if (root.GetProperty("event").GetString() != "ready" || !Uri.TryCreate(root.GetProperty("url").GetString(), UriKind.Absolute, out var url) || url.Scheme != "http" || url.Host != "127.0.0.1" || url.Port is <= 0 or > 65535 || url.AbsolutePath != "/" || !string.IsNullOrEmpty(url.Query) || !string.IsNullOrEmpty(url.UserInfo))
                throw new InvalidDataException("TeachingPresenter vrátil neplatnou adresu.");
            _ = DrainAsync(process.StandardOutput);
            return new PresenterSession(process, stderr, url);
        }
        catch { Stop(process); throw; }
    }

    private static async Task<string> DrainAsync(StreamReader reader)
    {
        var text = new StringBuilder(); var buffer = new char[4096]; int count;
        while ((count = await reader.ReadAsync(buffer)) != 0) if (text.Length < 16000) text.Append(buffer, 0, Math.Min(count, 16000 - text.Length));
        return text.ToString();
    }
    private static void Stop(Process process)
    {
        try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
        process.Dispose();
    }
    public void Dispose() { Stop(process); GC.SuppressFinalize(this); }
}
