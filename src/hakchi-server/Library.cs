using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace HakchiServer;

internal sealed record GameDto(
    string Id,
    string Title,
    string Platform,
    string File,
    long Size,
    int? Mapper,
    string Region,
    bool Compatible,
    string Note,
    string? Cover);

internal sealed record SelectionRequest(string[]? Ids);

internal sealed partial class LibraryService
{
    // Partición escribible real de la consola, menos espacio reservado para saves.
    public const long CapacityBytes = 384L * 1024 * 1024;
    public const long ReservedBytes = 30L * 1024 * 1024;

    private readonly string _root;
    private readonly string _selectionFile;
    private static readonly JsonSerializerOptions SelectionJson = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly ConcurrentDictionary<string, string> _coverPaths = new();
    private readonly object _selectionGate = new();
    private HashSet<string> _selected;

    public IReadOnlyList<string> SelectedIds
    {
        get { lock (_selectionGate) return _selected.ToArray(); }
    }

    public LibraryService()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        _root = Environment.GetEnvironmentVariable("HAKCHI_ROMS")
            ?? Path.Combine(home, "Documents", "hakchi", "roms");

        var support = Path.Combine(home, "Library", "Application Support", "hakchi");
        Directory.CreateDirectory(support);
        _selectionFile = Path.Combine(support, "selection.json");
        _selected = LoadSelection();
    }

    public object Scan()
    {
        _coverPaths.Clear();

        var games = ScanFolder("NES", "nes", [".nes", ".fds"])
            .Concat(ScanFolder("SNES", "snes", [".sfc", ".smc"]))
            .OrderBy(g => g.Platform)
            .ThenBy(g => g.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var ids = games.Select(g => g.Id).ToHashSet();
        HashSet<string> selectedSnapshot;
        lock (_selectionGate)
        {
            _selected.IntersectWith(ids);
            selectedSnapshot = new HashSet<string>(_selected);
        }

        var used = games.Where(g => selectedSnapshot.Contains(g.Id)).Sum(g => g.Size);

        return new
        {
            folders = new
            {
                root = _root,
                nes = Path.Combine(_root, "nes"),
                snes = Path.Combine(_root, "snes"),
                covers = Path.Combine(_root, "covers")
            },
            games,
            selected = selectedSnapshot.ToArray(),
            capacityBytes = CapacityBytes,
            reservedBytes = ReservedBytes,
            usedBytes = used
        };
    }

    public void SaveSelection(IEnumerable<string> ids)
    {
        lock (_selectionGate)
        {
            _selected = ids.ToHashSet();

            try
            {
                File.WriteAllText(_selectionFile,
                    JsonSerializer.Serialize(new { ids = _selected.ToArray() }));
            }
            catch
            {
                // La selección es best-effort: no rompemos la UI por un fallo de disco.
            }
        }
    }

    public string? CoverPath(string id) =>
        _coverPaths.TryGetValue(id, out var path) ? path : null;

    public void OpenFolders()
    {
        Directory.CreateDirectory(Path.Combine(_root, "nes"));
        Directory.CreateDirectory(Path.Combine(_root, "snes"));
        Directory.CreateDirectory(Path.Combine(_root, "covers"));

        var start = new ProcessStartInfo("open") { UseShellExecute = false };
        start.ArgumentList.Add(_root);
        Process.Start(start);
    }

    // ---- escaneo -------------------------------------------------------

    private List<GameDto> ScanFolder(string platform, string subfolder, string[] extensions)
    {
        var dir = Path.Combine(_root, subfolder);
        Directory.CreateDirectory(dir);

        var result = new List<GameDto>();

        IEnumerable<string> files;
        try
        {
            files = Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories);
        }
        catch
        {
            return result;
        }

        foreach (var file in files)
        {
            var ext = Path.GetExtension(file).ToLowerInvariant();
            if (!extensions.Contains(ext)) continue;

            var info = new FileInfo(file);
            if (info.Length == 0) continue;

            var relative = Path.GetRelativePath(dir, file);
            var id = subfolder + "/" + relative;
            var (title, region) = ParseName(Path.GetFileNameWithoutExtension(file));

            int? mapper = null;
            bool compatible;
            string note;

            if (platform == "NES")
            {
                (mapper, compatible, note) = ParseNes(file, ext);
                if (region == "PAL")
                {
                    compatible = false;
                    note = note.Length > 0 ? note : "PAL: puede fallar";
                }
            }
            else
            {
                compatible = region != "PAL";
                note = compatible ? "" : "PAL: puede fallar";
            }

            var cover = FindCover(dir, file);
            if (cover is not null) _coverPaths[id] = cover;

            result.Add(new GameDto(
                id, title, platform, Path.GetFileName(file),
                info.Length, mapper, region, compatible, note,
                cover is null ? null : "/api/cover?id=" + Uri.EscapeDataString(id)));
        }

        return result;
    }

    private string? FindCover(string romDir, string romFile)
    {
        var baseName = Path.GetFileNameWithoutExtension(romFile);
        string[] extensions = [".png", ".jpg", ".jpeg", ".webp", ".gif"];

        foreach (var ext in extensions)
        {
            var path = Path.Combine(_root, "covers", baseName + ext);
            if (File.Exists(path)) return path;
        }

        foreach (var ext in extensions)
        {
            var path = Path.Combine(romDir, baseName + ext);
            if (File.Exists(path)) return path;
        }

        return null;
    }

    private static (int? mapper, bool compatible, string note) ParseNes(string path, string ext)
    {
        if (ext == ".fds") return (null, true, "FDS");

        try
        {
            using var stream = File.OpenRead(path);
            Span<byte> header = stackalloc byte[16];
            if (stream.Read(header) < 16 ||
                header[0] != (byte)'N' || header[1] != (byte)'E' ||
                header[2] != (byte)'S' || header[3] != 0x1A)
            {
                return (null, false, "cabecera iNES inválida");
            }

            var mapper = (header[7] & 0xF0) | (header[6] >> 4);
            var supported = mapper is 0 or 1 or 2 or 3 or 4 or 5 or 7 or 9 or 10 or 86 or 87 or 184;

            return (mapper, supported, supported ? "" : $"mapper {mapper} no soportado");
        }
        catch
        {
            return (null, false, "no se pudo leer");
        }
    }

    private static (string title, string region) ParseName(string name)
    {
        var region = RegionOf(name);

        var title = Regex.Replace(name, @"\([^)]*\)|\[[^\]]*\]", " ");
        title = Regex.Replace(title, @"\s+", " ").Trim(' ', '-', '_');

        if (title.Length == 0) title = name.Trim();
        return (title, region);
    }

    private static string RegionOf(string name)
    {
        var match = Regex.Match(name, @"\((U|USA|J|JAPAN|E|EUROPE|WORLD|UE|JU)\)",
            RegexOptions.IgnoreCase);

        if (!match.Success) return "—";

        return match.Groups[1].Value.ToUpperInvariant() switch
        {
            "U" or "USA" or "WORLD" or "UE" or "JU" => "NTSC",
            "J" or "JAPAN" => "NTSC-J",
            "E" or "EUROPE" => "PAL",
            _ => "—"
        };
    }

    private HashSet<string> LoadSelection()
    {
        try
        {
            if (!File.Exists(_selectionFile)) return [];

            using var stream = File.OpenRead(_selectionFile);
            var data = JsonSerializer.Deserialize<SelectionRequest>(stream, SelectionJson);
            return data?.Ids?.ToHashSet() ?? [];
        }
        catch
        {
            return [];
        }
    }
}
