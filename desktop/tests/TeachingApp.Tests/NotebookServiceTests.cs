using System.IO;
using System.Text.Json.Nodes;
using TeachingApp.Infrastructure.Persistence;
using TeachingApp.Desktop.Features.Lessons;

namespace TeachingApp.Tests;

public sealed class NotebookServiceTests
{
    private const string Notebook = """{"nbformat":4,"nbformat_minor":5,"metadata":{"custom":42},"extra":"kept","cells":[{"cell_type":"code","id":"abc","metadata":{"tags":["foreign"],"other":true},"source":["a\n","b"],"outputs":[{"output_type":"stream","name":"stdout","text":"hi"}],"execution_count":1},{"cell_type":"markdown","metadata":{},"source":"hello","attachments":{"x":{"image/png":"data"}}},{"cell_type":"raw","metadata":{"custom":"kept"},"source":"raw content"}]}""";
    [Fact]
    public void CellDetailChangesContentAndPreservesOutputsAndForeignMetadata()
    {
        var cell = (JsonObject)JsonNode.Parse(Notebook)!["cells"]![0]!;
        var rowType = typeof(NotebookEditor).GetNestedType("CellRow", System.Reflection.BindingFlags.NonPublic)!;
        var row = Activator.CreateInstance(rowType, cell, 1)!;
        rowType.GetProperty("Source")!.SetValue(row, "# Nový nadpis\nprint(1)\n");
        Assert.Equal("Nový nadpis", rowType.GetProperty("Preview")!.GetValue(row));
        rowType.GetProperty("Student")!.SetValue(row, false);
        rowType.GetMethod("Apply")!.Invoke(row, null);
        Assert.IsType<JsonArray>(cell["source"]);
        Assert.Equal("# Nový nadpis\nprint(1)\n", string.Concat(((JsonArray)cell["source"]!).Select(x => x!.GetValue<string>())));
        Assert.Equal("hi", cell["outputs"]![0]!["text"]!.GetValue<string>());
        Assert.True(cell["metadata"]!["other"]!.GetValue<bool>());
        Assert.Contains("foreign", cell["metadata"]!["tags"]!.ToJsonString());
        Assert.Contains("teacher-only", cell["metadata"]!["tags"]!.ToJsonString());
    }
    [Fact]
    public void SavePreservesContentAndCreatesBackup()
    {
        var dir = Path.Combine(Path.GetTempPath(), "notebook-test-" + Guid.NewGuid()); Directory.CreateDirectory(dir);
        try { var path = Path.Combine(dir, "a.ipynb"); File.WriteAllText(path, Notebook); var service = new NotebookService(); var doc = service.Load(path); ((JsonObject)doc.Cells[0]!["metadata"]!)["slideshow"] = new JsonObject { ["slide_type"] = "slide" }; service.Save(doc); var saved = JsonNode.Parse(File.ReadAllText(path))!; Assert.Equal("kept", saved["extra"]!.GetValue<string>()); Assert.Equal("a\n", saved["cells"]![0]!["source"]![0]!.GetValue<string>()); Assert.Equal("hi", saved["cells"]![0]!["outputs"]![0]!["text"]!.GetValue<string>()); Assert.Equal("data", saved["cells"]![1]!["attachments"]!["x"]!["image/png"]!.GetValue<string>()); Assert.Equal("raw content", saved["cells"]![2]!["source"]!.GetValue<string>()); Assert.Equal("kept", saved["cells"]![2]!["metadata"]!["custom"]!.GetValue<string>()); Assert.Equal(Notebook, File.ReadAllText(path + ".bak")); }
        finally { Directory.Delete(dir, true); }
    }
    [Fact]
    public void ExternalChangePreventsSave()
    {
        var dir = Path.Combine(Path.GetTempPath(), "notebook-test-" + Guid.NewGuid()); Directory.CreateDirectory(dir);
        try { var path = Path.Combine(dir, "a.ipynb"); File.WriteAllText(path, Notebook); var service = new NotebookService(); var doc = service.Load(path); File.WriteAllText(path, "external"); Assert.Throws<NotebookConflictException>(() => service.Save(doc)); Assert.Equal("external", File.ReadAllText(path)); Assert.False(File.Exists(path + ".bak")); }
        finally { Directory.Delete(dir, true); }
    }
    [Theory]
    [InlineData("{")]
    [InlineData("{\"nbformat\":3,\"metadata\":{},\"cells\":[]}")]
    public void RejectsInvalidNotebook(string text)
    {
        var path = Path.GetTempFileName(); try { File.WriteAllText(path, text); Assert.Throws<InvalidDataException>(() => new NotebookService().Load(path)); } finally { File.Delete(path); }
    }
}
