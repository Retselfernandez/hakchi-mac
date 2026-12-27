using System.Text.Json;

namespace HakchiMac.Sync;

public sealed class ManifestFile
{
    public long Size { get; set; }
    public string Sha256 { get; set; } = "";
}

/// <summary>Registro local de lo último sincronizado con una consola.</summary>
public sealed class SyncManifest
{
    public string Region { get; set; } = "";
    public string Token { get; set; } = "";
    public Dictionary<string, ManifestFile> Files { get; set; } = new(StringComparer.Ordinal);

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        "Library", "Application Support", "hakchi", "sync-manifest.json");

    public static SyncManifest? Load(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            var manifest = JsonSerializer.Deserialize<SyncManifest>(File.ReadAllText(path), Json);
            if (manifest is null) return null;
            manifest.Files = new Dictionary<string, ManifestFile>(
                manifest.Files ?? [], StringComparer.Ordinal);
            return manifest;
        }
        catch
        {
            return null;
        }
    }

    public static void Save(string path, SyncManifest manifest)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(path, JsonSerializer.Serialize(manifest, Json));
    }

    public static SyncManifest FromPlan(SyncPlan plan, string token)
    {
        var manifest = new SyncManifest { Region = plan.Region, Token = token };
        foreach (var file in plan.Files)
            manifest.Files[file.RelativePath] = new ManifestFile { Size = file.Size, Sha256 = file.Sha256 };
        return manifest;
    }
}
