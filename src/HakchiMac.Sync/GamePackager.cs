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

/// <summary>Empaqueta ROMs NES/FDS/SNES al formato de carpeta de juego de hakchi.</summary>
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

        if (string.Equals(game.Platform, "SNES", StringComparison.OrdinalIgnoreCase))
            return BuildSnes(game, warnings, workDir, convertCover);

        if (!string.Equals(game.Platform, "NES", StringComparison.OrdinalIgnoreCase))
        {
            warnings.Add($"{game.Title}: plataforma {game.Platform} no soportada");
            return null;
        }

        var ext = Path.GetExtension(game.RomPath).ToLowerInvariant();
        return ext switch
        {
            ".nes" => BuildNes(game, warnings, workDir, convertCover),
            ".fds" => BuildFds(game, warnings, workDir, convertCover),
            _ => Skip(warnings, $"{game.Title}: formato {ext} no soportado (NES .nes/.fds o SNES .sfc/.smc)")
        };
    }

    private static PackagedGame? Skip(List<string> warnings, string message)
    {
        warnings.Add(message);
        return null;
    }

    private static PackagedGame? BuildNes(
        SyncGameInput game, List<string> warnings, string workDir, Func<string, string, byte[]> convertCover)
    {
        byte[] rom;
        try { rom = File.ReadAllBytes(game.RomPath); }
        catch (Exception ex) { return Skip(warnings, $"{game.Title}: no se pudo leer: {ex.Message}"); }

        var crc = Crc32.Compute(rom);
        var code = Crc32.GenerateCode(crc, 'H');
        var files = new List<PackagedGameFile>
        {
            new($"{code}.desktop", DesktopBuilder.Utf8NoBom(DesktopBuilder.NesGame(code, game.Title))),
            new($"{code}.nes", rom)
        };
        AddCover(game, code, files, warnings, workDir, convertCover);
        return new PackagedGame(code, game.Title, game.Title.ToLowerInvariant(), "NES", files);
    }

    private static PackagedGame? BuildFds(
        SyncGameInput game, List<string> warnings, string workDir, Func<string, string, byte[]> convertCover)
    {
        byte[] raw;
        try { raw = File.ReadAllBytes(game.RomPath); }
        catch (Exception ex) { return Skip(warnings, $"{game.Title}: no se pudo leer: {ex.Message}"); }

        // Igual que FdsGame.Patch: quita la cabecera "FDS" de 16 bytes si existe.
        var rom = raw.Length >= 16 && raw[0] == (byte)'F' && raw[1] == (byte)'D' && raw[2] == (byte)'S'
            ? raw[16..]
            : raw;
        if (rom.Length == 0)
            return Skip(warnings, $"{game.Title}: .fds vacío");

        var crc = Crc32.Compute(rom);
        var code = Crc32.GenerateCode(crc, 'D');
        var files = new List<PackagedGameFile>
        {
            new($"{code}.desktop", DesktopBuilder.Utf8NoBom(DesktopBuilder.FdsGame(code, game.Title))),
            new($"{code}.fds", rom)
        };
        AddCover(game, code, files, warnings, workDir, convertCover);
        return new PackagedGame(code, game.Title, game.Title.ToLowerInvariant(), "NES", files);
    }

    private static PackagedGame? BuildSnes(
        SyncGameInput game, List<string> warnings, string workDir, Func<string, string, byte[]> convertCover)
    {
        var ext = Path.GetExtension(game.RomPath).ToLowerInvariant();
        if (ext is not (".sfc" or ".smc" or ".sfrom"))
            return Skip(warnings, $"{game.Title}: formato SNES {ext} no soportado");

        SnesSfromResult result;
        try
        {
            var raw = File.ReadAllBytes(game.RomPath);
            result = ext == ".sfrom" ? SnesSfrom.FromSfrom(raw) : SnesSfrom.Convert(raw);
        }
        catch (Exception ex)
        {
            return Skip(warnings, $"{game.Title}: no se pudo convertir a SFROM: {ex.Message}");
        }

        var code = Crc32.GenerateCode(result.Crc32, 'U');
        var files = new List<PackagedGameFile>
        {
            new($"{code}.desktop", DesktopBuilder.Utf8NoBom(DesktopBuilder.SnesGame(code, game.Title, result.SaveCount))),
            new($"{code}.sfrom", result.Sfrom)
        };
        AddCover(game, code, files, warnings, workDir, convertCover);
        return new PackagedGame(code, game.Title, game.Title.ToLowerInvariant(), "SNES", files);
    }

    private static void AddCover(
        SyncGameInput game, string code, List<PackagedGameFile> files, List<string> warnings,
        string workDir, Func<string, string, byte[]> convertCover)
    {
        if (game.CoverPath is null || !File.Exists(game.CoverPath))
        {
            warnings.Add($"{game.Title}: sin carátula");
            return;
        }

        try
        {
            var output = Path.Combine(workDir, "covers", $"{code}.png");
            Directory.CreateDirectory(Path.GetDirectoryName(output)!);
            var png = convertCover(game.CoverPath, output);
            if (png.Length > 0)
                files.Add(new PackagedGameFile($"{code}.png", png));
            else
                warnings.Add($"{game.Title}: no se pudo convertir la carátula");
        }
        catch (Exception ex)
        {
            warnings.Add($"{game.Title}: carátula falló: {ex.Message}");
        }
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
