using System.Formats.Tar;

namespace HakchiMac.Sync;

public sealed record OriginalDesktop(string Code, string Region, string Name, string SortTitle, byte[] DesktopBytes);

/// <summary>
/// Carga vendor/originals.tar: .desktop de los juegos originales por región e
/// imágenes de carpeta que usa el menú (extraídas de hakchi2 CE).
/// </summary>
public sealed class OriginalsBundle
{
    private readonly Dictionary<string, Dictionary<string, OriginalDesktop>> _byRegion;
    public IReadOnlyDictionary<string, byte[]> Images { get; }

    private OriginalsBundle(
        Dictionary<string, Dictionary<string, OriginalDesktop>> byRegion,
        Dictionary<string, byte[]> images)
    {
        _byRegion = byRegion;
        Images = images;
    }

    public static string? FindDefaultPath()
    {
        var env = Environment.GetEnvironmentVariable("HAKCHI_ORIGINALS_TAR");
        if (!string.IsNullOrWhiteSpace(env) && File.Exists(env)) return env;

        var bundled = Path.Combine(AppContext.BaseDirectory, "payloads", "originals.tar");
        if (File.Exists(bundled)) return bundled;

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "vendor", "originals.tar");
            if (File.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }

        return null;
    }

    public static OriginalsBundle Load(string path)
    {
        var byRegion = new Dictionary<string, Dictionary<string, OriginalDesktop>>(StringComparer.Ordinal);
        var images = new Dictionary<string, byte[]>(StringComparer.Ordinal);

        using var fs = File.OpenRead(path);
        using var reader = new TarReader(fs);

        while (reader.GetNextEntry() is { } entry)
        {
            if (entry.EntryType is not (TarEntryType.RegularFile or TarEntryType.V7RegularFile))
                continue;
            if (entry.DataStream is null) continue;

            var name = entry.Name.Replace('\\', '/').TrimStart('.', '/');
            using var ms = new MemoryStream();
            entry.DataStream.CopyTo(ms);
            var bytes = ms.ToArray();

            if (name.StartsWith("folder_images/", StringComparison.Ordinal))
            {
                images[name] = bytes;
                continue;
            }

            var parts = name.Split('/');
            if (parts.Length != 2 || !parts[1].EndsWith(".desktop", StringComparison.Ordinal))
                continue;

            var region = parts[0];
            var code = parts[1][..^".desktop".Length];
            var text = System.Text.Encoding.UTF8.GetString(bytes);
            var title = ParseField(text, "Name") ?? code;
            var sort = ParseField(text, "SortRawTitle") ?? title.ToLowerInvariant();

            if (!byRegion.TryGetValue(region, out var map))
                byRegion[region] = map = new Dictionary<string, OriginalDesktop>(StringComparer.Ordinal);
            map[code] = new OriginalDesktop(code, region, title, sort, bytes);
        }

        return new OriginalsBundle(byRegion, images);
    }

    /// <summary>Originales de la región destino; nes-eur cae a nes-usa si no hay set propio.</summary>
    public (IReadOnlyList<OriginalDesktop> Games, string FolderUsed) GetForRegion(string region)
    {
        if (_byRegion.TryGetValue(region, out var map))
            return (map.Values.OrderBy(g => g.Code, StringComparer.Ordinal).ToList(), region);

        string? fallback = null;
        if (region.StartsWith("nes-", StringComparison.Ordinal)) fallback = "nes-usa";
        else if (region.StartsWith("hvcj-", StringComparison.Ordinal)) fallback = "hvcj-jpn";
        else if (region.StartsWith("snes-", StringComparison.Ordinal)) fallback = "snes-usa";

        if (fallback is not null && _byRegion.TryGetValue(fallback, out var fb))
            return (fb.Values.OrderBy(g => g.Code, StringComparer.Ordinal).ToList(), fallback);

        return ([], region);
    }

    private static string? ParseField(string text, string field)
    {
        foreach (var line in text.Split('\n'))
        {
            if (line.StartsWith(field + "=", StringComparison.Ordinal))
                return line[(field.Length + 1)..].Trim();
        }
        return null;
    }
}
