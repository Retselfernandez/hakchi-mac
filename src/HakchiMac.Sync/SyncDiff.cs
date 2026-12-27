using System.Text.RegularExpressions;

namespace HakchiMac.Sync;

public sealed record SyncChangeSet(
    IReadOnlyList<PlannedFile> Upload,
    IReadOnlyList<string> DeleteFiles,
    IReadOnlyList<string> RemoveDirs,
    long UploadBytes,
    long TotalBytes,
    int Skipped);

/// <summary>Cálculo puro del sync incremental y de la limpieza de juegos quitados.</summary>
public static partial class SyncDiff
{
    public static SyncChangeSet Compute(
        SyncPlan plan,
        SyncManifest? previous,
        bool remoteTokenMatches,
        bool prune)
    {
        var desired = plan.Files.ToDictionary(f => f.RelativePath, StringComparer.Ordinal);
        var upload = new List<PlannedFile>();
        var skipped = 0;

        var canCompare = remoteTokenMatches &&
                         previous is not null &&
                         string.Equals(previous.Region, plan.Region, StringComparison.Ordinal);

        foreach (var file in plan.Files)
        {
            if (canCompare &&
                previous!.Files.TryGetValue(file.RelativePath, out var old) &&
                old.Size == file.Size &&
                string.Equals(old.Sha256, file.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                skipped++;
                continue;
            }
            upload.Add(file);
        }

        var deleteFiles = new List<string>();
        var removeDirs = new List<string>();

        if (prune && previous is not null &&
            string.Equals(previous.Region, plan.Region, StringComparison.Ordinal))
        {
            var desiredPaths = desired.Keys.ToList();
            var removeDirSet = new HashSet<string>(StringComparer.Ordinal);
            var deleteFileSet = new HashSet<string>(StringComparer.Ordinal);

            foreach (var stale in previous.Files.Keys.OrderBy(p => p, StringComparer.Ordinal))
            {
                if (desired.ContainsKey(stale)) continue;
                if (!SafeRelativePath().IsMatch(stale)) continue;

                var parts = stale.Split('/');
                if (parts.Length == 0) continue;

                if (parts[0].Length == 3 && parts[0].All(char.IsDigit) &&
                    !desiredPaths.Any(p => p.StartsWith(parts[0] + "/", StringComparison.Ordinal)))
                {
                    if (SafeDirName().IsMatch(parts[0]))
                        removeDirSet.Add(parts[0]);
                    continue;
                }

                var gameDir = parts[0].Length == 3 && parts[0].All(char.IsDigit) && parts.Length >= 2
                    ? parts[0] + "/" + parts[1]
                    : parts[0];

                var stillDesired = desiredPaths.Any(p =>
                    p.StartsWith(gameDir + "/", StringComparison.Ordinal));

                if (!stillDesired)
                {
                    if (SafeGameDir().IsMatch(gameDir))
                        removeDirSet.Add(gameDir);
                }
                else
                {
                    deleteFileSet.Add(stale);
                }
            }

            deleteFiles.AddRange(deleteFileSet.OrderBy(p => p, StringComparer.Ordinal));
            removeDirs.AddRange(removeDirSet.OrderBy(p => p, StringComparer.Ordinal));
        }

        return new SyncChangeSet(
            upload,
            deleteFiles,
            removeDirs,
            upload.Sum(f => f.Size),
            plan.TotalBytes,
            skipped);
    }

    [GeneratedRegex(@"^[A-Za-z0-9._-]+(/[A-Za-z0-9._-]+)*$")]
    private static partial Regex SafeRelativePath();

    [GeneratedRegex(@"^\d{3}$")]
    private static partial Regex SafeDirName();

    [GeneratedRegex(@"^(\d{3}/)?CLV-[A-Za-z0-9-]+$")]
    private static partial Regex SafeGameDir();
}
