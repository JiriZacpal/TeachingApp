namespace TeachingApp.Infrastructure.Settings;

public static class PathValidator
{
    public static string? Validate(string path, string kind)
    {
        if (string.IsNullOrWhiteSpace(path)) return "Cesta není vyplněna.";
        try
        {
            if (!Path.IsPathFullyQualified(path)) return "Zadejte úplnou cestu.";
            _ = Path.GetFullPath(path);
            return kind switch
            {
                "directory" => Directory.Exists(path) ? null : "Adresář neexistuje nebo není dostupný.",
                "database" => Directory.Exists(Path.GetDirectoryName(path)) && !Directory.Exists(path)
                    ? null : "Složka databáze neexistuje nebo cesta označuje adresář.",
                "code" => File.Exists(path) && Path.GetFileName(path).Equals("Code.exe", StringComparison.OrdinalIgnoreCase)
                    ? null : "Vyberte existující Code.exe (VS Code).",
                "python" => File.Exists(path) && Path.GetFileName(path).StartsWith("python", StringComparison.OrdinalIgnoreCase)
                    && Path.GetExtension(path).Equals(".exe", StringComparison.OrdinalIgnoreCase)
                    ? null : "Vyberte existující python.exe nebo python3.exe.",
                _ => "Neznámý typ cesty."
            };
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException or UnauthorizedAccessException)
        {
            return "Cesta není platná nebo dostupná.";
        }
    }
}
