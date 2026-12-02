using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TeachingApp.Infrastructure.Persistence;

public sealed class NotebookConflictException : IOException
{
    public NotebookConflictException() : base("Notebook byl změněn jinou aplikací. Načtěte jej znovu nebo ukládání zrušte.") { }
}

public sealed class NotebookService
{
    public NotebookDocument Load(string path)
    {
        var bytes = File.ReadAllBytes(path);
        return Parse(path, bytes);
    }

    private static NotebookDocument Parse(string path, byte[] bytes)
    {
        try
        {
            var root = JsonNode.Parse(bytes) as JsonObject ?? throw new InvalidDataException("Notebook musí být JSON objekt.");
            if (root["nbformat"]?.GetValue<int>() != 4) throw new InvalidDataException("Podporován je pouze nbformat 4.");
            if (root["cells"] is not JsonArray cells || root["metadata"] is not JsonObject) throw new InvalidDataException("Notebook nemá platné cells nebo metadata.");
            foreach (var node in cells)
            {
                if (node is not JsonObject cell || cell["metadata"] is not JsonObject || cell["cell_type"]?.GetValue<string>() is not ("markdown" or "code" or "raw")) throw new InvalidDataException("Notebook obsahuje neplatnou nebo nepodporovanou buňku.");
                var metadata = (JsonObject)cell["metadata"]!;
                if (metadata["tags"] is not null && (metadata["tags"] is not JsonArray tagArray || tagArray.Any(t => t is not JsonValue v || !v.TryGetValue<string>(out _)))) throw new InvalidDataException("Neplatné tagy buňky.");
                if (metadata["slideshow"] is not null && metadata["slideshow"] is not JsonObject) throw new InvalidDataException("Neplatná metadata slideshow.");
                if (cell["source"] is not JsonValue && cell["source"] is not JsonArray) throw new InvalidDataException("Neplatný source buňky.");
                if (cell["source"] is JsonValue value) _ = value.GetValue<string>();
                if (cell["source"] is JsonArray lines) foreach (var line in lines) _ = line?.GetValue<string>() ?? throw new InvalidDataException("Neplatný řádek source.");
            }
            return new NotebookDocument(path, root, Convert.ToHexString(SHA256.HashData(bytes)));
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException) { throw new InvalidDataException("Neplatný JSON nebo struktura notebooku: " + ex.Message, ex); }
    }

    public void Save(NotebookDocument document)
    {
        var path = document.Path;
        var temp = Path.Combine(Path.GetDirectoryName(path)!, "." + Path.GetFileName(path) + "." + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            var bytes = System.Text.Encoding.UTF8.GetBytes(document.Root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { stream.Write(bytes); stream.Flush(true); }
            _ = Parse(temp, File.ReadAllBytes(temp));
            // Keep the original open against writers until the replacement, and verify its exact bytes.
            using (var original = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
            {
                if (Convert.ToHexString(SHA256.HashData(original)) != document.Hash) throw new NotebookConflictException();
                File.Replace(temp, path, path + ".bak", true);
            }
            document.Hash = Convert.ToHexString(SHA256.HashData(bytes));
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}

public sealed class NotebookDocument(string path, JsonObject root, string hash)
{
    public string Path { get; } = path;
    public JsonObject Root { get; } = root;
    public string Hash { get; internal set; } = hash;
    public JsonArray Cells => (JsonArray)Root["cells"]!;
}

