using System.Diagnostics;
using System.Text;

namespace HakchiMac.Sync;

public sealed record PackagedGameFile(string Name, byte[] Bytes);

public sealed record PackagedGame(
    string Code,
    string Title,
    string SortTitle,
    string Platform,
    IReadOnlyList<PackagedGameFile> Files);

/// <summary>Empaqueta ROMs de la biblioteca al formato de carpeta de juego de hakchi.</summary>
public static class GamePackager
{
    public static Func<string, string, byte[]> DefaultCoverConverter => ConvertWithSips;

    public static PackagedGame? Build(
        SyncGameInput game,
        List<string> warnings,
        string workDir,
        Func<string, string, byte[]>? convertCover = null)
    {
        convertCover ??= DefaultCoverConverter;

        if (!string.Equals(game.Platform, "NES", StringComparison.OrdinalIgnoreCase))
        {
            warnings.Add($"{game.Title}: {game.Platform} no soportado todavía (requiere consola SNES/RetroArch)");
            return null;
        }

        var ext = Path.GetExtension(game.RomPath).ToLowerInvariant();
        if (ext != ".nes")
        {
            warnings.Add($"{game.Title}: formato {ext} no soportado todavía (solo .nes con Kachikachi)");
            return null;
        }

        var rom = File.ReadAllBytes(game.RomPath);
        var crc = Crc32.Compute(rom);
        var code = Crc32.GenerateCode(crc, 'H');
        var title = game.Title;
        var desktop = DesktopBuilder.Utf8NoBom(DesktopBuilder.NesGame(code, title));

        var files = new List<PackagedGameFile>
        {
            new($"{code}.desktop", desktop),
            new($"{code}.nes", rom)
        };

        if (game.CoverPath is not null && File.Exists(game.CoverPath))
        {
            var output = Path.Combine(workDir, "covers", $"{code}.png");
            Directory.CreateDirectory(Path.GetDirectoryName(output)!);
            var png = convertCover(game.CoverPath, output);
            if (png.Length > 0)
                files.Add(new PackagedGameFile($"{code}.png", png));
            else
                warnings.Add($"{title}: no se pudo convertir la carátula");
        }
        else
        {
            warnings.Add($"{title}: sin carátula");
        }

        return new PackagedGame(code, title, title.ToLowerInvariant(), "NES", files);
    }

    private static byte[] ConvertWithSips(string source, string output)
    {
        var psi = new ProcessStartInfo("sips")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        psi.ArgumentList.Add("-Z");
        psi.ArgumentList.Add("512");
        psi.ArgumentList.Add("-s");
        psi.ArgumentList.Add("format");
        psi.ArgumentList.Add("png");
        psi.ArgumentList.Add(source);
        psi.ArgumentList.Add("--out");
        psi.ArgumentList.Add(output);

        try
        {
            using var process = Process.Start(psi);
            if (process is not null)
            {
                process.WaitForExit(15000);
                if (process.ExitCode == 0 && File.Exists(output) && new FileInfo(output).Length > 0)
                    return File.ReadAllBytes(output);
            }
        }
        catch
        {
            // cae al fallback de abajo
        }

        // Si sips falla pero ya era PNG, se puede usar tal cual.
        if (Path.GetExtension(source).Equals(".png", StringComparison.OrdinalIgnoreCase))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(output)!);
            File.Copy(source, output, overwrite: true);
            return File.ReadAllBytes(output);
        }

        return [];
    }

    /// <summary>Redimensiona una imagen PNG de carpeta (228x204 / 40x40 como hakchi2 CE).</summary>
    public static byte[] ResizePng(byte[] input, int maxSize, string workDir, string name)
    {
        Directory.CreateDirectory(workDir);
        var source = Path.Combine(workDir, name + ".src.png");
        var output = Path.Combine(workDir, name + ".png");
        File.WriteAllBytes(source, input);

        var psi = new ProcessStartInfo("sips")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        psi.ArgumentList.Add("-Z");
        psi.ArgumentList.Add(maxSize.ToString());
        psi.ArgumentList.Add("-s");
        psi.ArgumentList.Add("format");
        psi.ArgumentList.Add("png");
        psi.ArgumentList.Add(source);
        psi.ArgumentList.Add("--out");
        psi.ArgumentList.Add(output);

        try
        {
            using var process = Process.Start(psi);
            if (process is not null)
            {
                process.WaitForExit(15000);
                if (process.ExitCode == 0 && File.Exists(output))
                    return File.ReadAllBytes(output);
            }
        }
        catch
        {
            // usa el PNG original
        }

        return input;
    }
}
