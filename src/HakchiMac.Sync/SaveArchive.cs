using System.Text;
using HakchiMac.Clovershell;

namespace HakchiMac.Sync;

public sealed record SavesSummary(string Path, long Bytes, int? Entries = null);

/// <summary>
/// Backup/restore de todo el perfil de la consola (saves y save-states viven
/// en clover/profiles/0 dentro de la partición de datos nandc).
/// </summary>
public static class SaveArchive
{
    public const string MountPath = "/tmp/nandc";
    public const string ProfilesRelative = "clover/profiles/0";

    private static string Profiles => $"{MountPath}/{ProfilesRelative}";

    public static SavesSummary Backup(CloverClient client, string outputPath)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(outputPath));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var temp = outputPath + ".part";

        Mount(client);
        try
        {
            using var output = File.Create(temp);
            using var stderr = new MemoryStream();
            var code = client.Execute(
                $"tar -cf - -C {Profiles} .",
                null, output, stderr, 0);
            if (code != 0)
                throw new InvalidOperationException(
                    $"no se pudieron leer los saves (exit {code}): {Encoding.UTF8.GetString(stderr.ToArray()).Trim()}");
        }
        finally
        {
            Umount(client);
        }

        if (!File.Exists(temp) || new FileInfo(temp).Length == 0)
        {
            try { File.Delete(temp); } catch { }
            throw new InvalidOperationException("el backup de saves salió vacío");
        }

        File.Move(temp, outputPath, overwrite: true);
        return new SavesSummary(outputPath, new FileInfo(outputPath).Length);
    }

    public static SavesSummary Restore(CloverClient client, string inputPath)
    {
        if (!File.Exists(inputPath))
            throw new FileNotFoundException("no existe el backup de saves", inputPath);

        Mount(client, createProfiles: true);
        try
        {
            using var input = File.OpenRead(inputPath);
            using var stderr = new MemoryStream();
            var code = client.Execute(
                $"tar -xf - -C {Profiles}",
                input, null, stderr, 0);
            if (code != 0)
                throw new InvalidOperationException(
                    $"no se pudieron restaurar los saves (exit {code}): {Encoding.UTF8.GetString(stderr.ToArray()).Trim()}");
        }
        finally
        {
            Umount(client);
        }

        return new SavesSummary(inputPath, new FileInfo(inputPath).Length);
    }

    private static void Mount(CloverClient client, bool createProfiles = false)
    {
        var sb = new StringBuilder();
        sb.Append($"mkdir -p {MountPath}; ");
        sb.Append($"if ! test -d {MountPath}/hakchi; then mount /dev/nandc {MountPath} || exit 9; fi; ");
        sb.Append($"test -d {MountPath}/clover || exit 10; ");
        if (createProfiles) sb.Append($"mkdir -p {Profiles}; ");
        else sb.Append($"test -d {Profiles} || exit 11; ");

        using var stdout = new MemoryStream();
        using var stderr = new MemoryStream();
        var code = client.Execute(sb.ToString(), null, stdout, stderr, 15000);
        if (code != 0)
        {
            var err = Encoding.UTF8.GetString(stderr.ToArray()).Trim();
            throw new InvalidOperationException(
                $"no se pudo preparar la partición de datos para saves (exit {code}){(err.Length > 0 ? ": " + err : "")}");
        }
    }

    private static void Umount(CloverClient client)
    {
        try
        {
            using var stdout = new MemoryStream();
            using var stderr = new MemoryStream();
            client.Execute($"sync; umount {MountPath} 2>/dev/null || true; sync", null, stdout, stderr, 30000);
        }
        catch
        {
            // best-effort: el error original del backup/restore manda
        }
    }
}
