using System.Buffers.Binary;
using System.Text;
using HakchiMac.Clovershell;

namespace HakchiMac.Sync;

/// <summary>
/// Splash de arranque de hakchi. El preinit muestra rootfs/etc/boot.png antes
/// que rootfs/etc/hakchi.png, así que basta copiar boot.png en la partición de
/// datos (nandc) sin modificar el hmod ni el kernel.
/// </summary>
public static class SplashImage
{
    public const int Width = 1280;
    public const int Height = 720;
    public const string RelativePath = "hakchi/rootfs/etc/boot.png";
    public const long MaxBytes = 8L * 1024 * 1024;

    public static string DefaultPath(string repoRoot) => Path.Combine(repoRoot, "ui", "splash.png");

    public static byte[] ReadValidated(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException("no existe el archivo de splash", path);
        var bytes = File.ReadAllBytes(path);
        Validate(bytes);
        return bytes;
    }

    public static void Validate(byte[] png)
    {
        if (png.Length < 33)
            throw new InvalidOperationException("el splash no es un PNG válido (demasiado pequeño)");
        if (png.Length > MaxBytes)
            throw new InvalidOperationException($"el splash supera el máximo de {MaxBytes / 1024 / 1024} MB");
        ReadOnlySpan<byte> sig = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        if (!png.AsSpan(0, 8).SequenceEqual(sig))
            throw new InvalidOperationException("el splash no es un PNG (firma incorrecta)");
        if (BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(8)) != 13 ||
            Encoding.ASCII.GetString(png, 12, 4) != "IHDR")
            throw new InvalidOperationException("el splash no tiene cabecera IHDR válida");
        var width = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16));
        var height = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20));
        if (width != Width || height != Height)
            throw new InvalidOperationException(
                $"el splash debe ser {Width}x{Height} (recibido {width}x{height})");
    }

    public static void Apply(CloverClient client, byte[] png, string mountPath = "/tmp/nandc", bool reboot = false)
    {
        Validate(png);
        var target = $"{mountPath}/{RelativePath}";
        var dir = $"{mountPath}/hakchi/rootfs/etc";

        WithMounted(client, mountPath, () =>
        {
            Run(client, $"mkdir -p {Quote(dir)}", 15000);
            using var input = new MemoryStream(png, writable: false);
            var code = client.Execute($"cat > {Quote(target)}", input, null, null, 0);
            if (code != 0)
                throw new InvalidOperationException($"no se pudo escribir {target} (exit {code})");

            var size = client.ExecuteSimple($"wc -c < {Quote(target)}", 10000).Trim();
            if (!long.TryParse(size, out var remoteBytes) || remoteBytes != png.Length)
                throw new InvalidOperationException(
                    $"tamaño remoto incorrecto tras subir el splash ({size} != {png.Length})");
        });

        if (reboot) Reboot(client);
    }

    public static void Reset(CloverClient client, string mountPath = "/tmp/nandc", bool reboot = false)
    {
        var target = $"{mountPath}/{RelativePath}";
        WithMounted(client, mountPath, () =>
        {
            var code = client.Execute($"rm -f {Quote(target)}", null, null, null, 15000);
            if (code != 0)
                throw new InvalidOperationException($"no se pudo borrar {target} (exit {code})");
        });

        if (reboot) Reboot(client);
    }

    private static void WithMounted(CloverClient client, string mountPath, Action body)
    {
        var q = Quote(mountPath);
        Run(client,
            $"mkdir -p {q}; if ! test -d {q}/hakchi; then mount /dev/nandc {q} || exit 9; fi; test -d {q}/hakchi/rootfs || exit 10",
            15000);

        Exception? bodyError = null;
        try
        {
            body();
        }
        catch (Exception ex)
        {
            bodyError = ex;
        }

        Exception? umountError = null;
        try
        {
            Run(client, $"sync; umount {q}; sync", 30000);
        }
        catch (Exception ex)
        {
            umountError = ex;
        }

        if (bodyError is not null) throw bodyError;
        if (umountError is not null) throw umountError;
    }

    private static void Run(CloverClient client, string command, int timeoutMs)
    {
        using var stdout = new MemoryStream();
        using var stderr = new MemoryStream();
        var code = client.Execute(command, null, stdout, stderr, timeoutMs);
        if (code != 0)
        {
            var err = Encoding.UTF8.GetString(stderr.ToArray()).Trim();
            throw new InvalidOperationException($"comando falló (exit {code}){(
                err.Length > 0 ? ": " + err : "")}");
        }
    }

    private static void Reboot(CloverClient client)
    {
        try
        {
            client.Execute("reboot -f", null, null, null, 5000, waitForResult: false);
        }
        catch
        {
            // el reinicio puede cortar la conexión antes de responder
        }
    }

    private static string Quote(string value) => "'" + value.Replace("'", "'\\''") + "'";
}
