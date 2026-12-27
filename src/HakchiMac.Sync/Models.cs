namespace HakchiMac.Sync;

public enum SyncFolderMode
{
    None,
    Auto
}

public sealed record SyncGameInput(
    string Id,
    string Platform,
    string Title,
    string RomPath,
    string? CoverPath);

public sealed record SyncProgress(
    string Stage,
    double Percent,
    string Title,
    string Detail,
    string[]? Chips = null);

public sealed record SyncSummary(
    string Region,
    bool DryRun,
    int AddedGames,
    int Originals,
    int FolderPages,
    int FilesUploaded,
    int FilesSkipped,
    int FilesDeleted,
    long BytesUploaded,
    long TotalBytes,
    IReadOnlyList<string> Warnings,
    SyncPlan? Plan = null);

public sealed class SyncOptions
{
    public string LibraryRoot { get; init; } = SyncCatalog.DefaultLibraryRoot;
    public string SelectionPath { get; init; } = SyncCatalog.DefaultSelectionPath;
    public IReadOnlyList<string>? SelectedIds { get; init; }
    public bool OnlyOriginals { get; init; }
    public SyncFolderMode Folders { get; init; } = SyncFolderMode.None;
    public int MaxPerFolder { get; init; } = 30;
    public bool DryRun { get; init; }
    public bool Prune { get; init; } = true;
    public bool Reboot { get; init; }
    public string? RegionOverride { get; init; }
    public string? OriginalsTarPath { get; init; }
    public string ManifestPath { get; init; } = SyncManifest.DefaultPath;
    public string WorkDir { get; init; } = Path.Combine(Path.GetTempPath(), "hakchi-sync");
    public string GameStorageRoot { get; init; } = "/tmp/nandc/hakchi/games";
    public string MountPath { get; init; } = "/tmp/nandc";
}

public sealed record PlannedFile(string RelativePath, byte[] Bytes)
{
    private string? _sha256;

    public long Size => Bytes.Length;
    public string Sha256 => _sha256 ??= Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Bytes)).ToLowerInvariant();
}

public sealed class SyncPlan
{
    public required string Region { get; init; }
    public required IReadOnlyList<PlannedFile> Files { get; init; }
    public required IReadOnlyList<string> Warnings { get; init; }
    public int Originals { get; init; }
    public int Added { get; init; }
    public int FolderPages { get; init; }
    public long TotalBytes => Files.Sum(f => f.Size);
}
