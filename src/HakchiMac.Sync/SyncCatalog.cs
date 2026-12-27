using System.Text.Json;
using System.Text.RegularExpressions;

namespace HakchiMac.Sync;

/// <summary>Lee la selección guardada y resuelve ROM/carátula para cada juego.</summary>
public static partial class SyncCatalog
{
    public static string DefaultLibraryRoot
    {
        get
        {
            var env = Environment.GetEnvironmentVariable("HAKCHI_ROMS");
            if (!string.IsNullOrWhiteSpace(env)) return env;
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "Documents", "hakchi", "roms");
        }
    }

    public static string DefaultSelectionPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        "Library", "Application Support", "hakchi", "selection.json");

    public static IReadOnlyList<string> LoadSelection(string path)
    {
        if (!File.Exists(path)) return [];
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            if (!doc.RootElement.TryGetProperty("ids", out var ids) || ids.ValueKind != JsonValueKind.Array)
                return [];
            return ids.EnumerateArray()
                .Where(x => x.ValueKind == JsonValueKind.String)
                .Select(x => x.GetString()!)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .ToList();
        }
        catch
        {
            return [];
        }
    }

    public static IReadOnlyList<SyncGameInput> Resolve(
        string libraryRoot,
        IEnumerable<string> ids,
        List<string> warnings)
    {
        var result = new List<SyncGameInput>();
        var root = Path.GetFullPath(libraryRoot);

        foreach (var id in ids.Distinct(StringComparer.Ordinal))
        {
            var normalized = id.Replace('\\', '/').TrimStart('/');
            var slash = normalized.IndexOf('/');
            if (slash <= 0 || slash == normalized.Length - 1)
            {
                warnings.Add($"id inválido: {id}");
                continue;
            }

            var subfolder = normalized[..slash];
            var relative = normalized[(slash + 1)..];
            var subRoot = Path.GetFullPath(Path.Combine(root, subfolder));
            var full = Path.GetFullPath(Path.Combine(subRoot, relative));
            if (!full.StartsWith(subRoot + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            {
                warnings.Add($"ruta fuera de la biblioteca: {id}");
                continue;
            }

            if (!File.Exists(full))
            {
                warnings.Add($"no existe el archivo: {id}");
                continue;
            }

            var platform = subfolder.ToLowerInvariant() switch
            {
                "nes" => "NES",
                "snes" => "SNES",
                _ => subfolder.ToUpperInvariant()
            };

            var baseName = Path.GetFileNameWithoutExtension(full);
            var cover = FindCover(root, Path.GetDirectoryName(full)!, baseName);
            result.Add(new SyncGameInput(
                normalized,
                platform,
                CleanTitle(baseName),
                full,
                cover));
        }

        return result;
    }

    public static string CleanTitle(string name)
    {
        var title = Regex.Replace(name, @"\([^)]*\)|\[[^\]]*\]", " ");
        title = title.Replace('_', ' ');
        title = Regex.Replace(title, @"\s+", " ").Trim(' ', '-');
        if (title.Length == 0) title = name.Trim();
        // hakchi2 CE: un apóstrofo seguido de dígito rompe el menú de la consola.
        return Regex.Replace(title, @"'(\d)", "`$1");
    }

    private static string? FindCover(string root, string romDir, string baseName)
    {
        string[] extensions = [".png", ".jpg", ".jpeg", ".webp", ".gif"];
        foreach (var ext in extensions)
        {
            var p = Path.Combine(root, "covers", baseName + ext);
            if (File.Exists(p)) return p;
        }
        foreach (var ext in extensions)
        {
            var p = Path.Combine(romDir, baseName + ext);
            if (File.Exists(p)) return p;
        }
        return null;
    }
}
