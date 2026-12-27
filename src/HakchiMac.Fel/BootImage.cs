using System.Text;

namespace HakchiMac.Fel;

/// <summary>
/// Utilidades sobre la imagen de arranque Android (boot.img) de la consola.
/// </summary>
public static class BootImage
{
    public const int CmdlineOffset = 64;
    public const int CmdlineSize = 512;

    /// <summary>
    /// Fuerza el shell por USB (Clovershell) en lugar del shell por red (RNDIS).
    /// Equivale a ForceClovershell de hakchi2 CE: reemplaza "hakchi-shell" por
    /// "hakchi-clovershell" dentro de la cmdline del header.
    /// </summary>
    public static void ForceClovershell(byte[] kernel)
    {
        if (kernel.Length < CmdlineOffset + CmdlineSize)
            throw new InvalidOperationException("boot.img demasiado pequeño");

        var original = Encoding.ASCII
            .GetString(kernel, CmdlineOffset, CmdlineSize)
            .TrimEnd('\0');

        // Si el boot.img no es de hakchi, no tocamos nada.
        if (!original.Contains("hakchi-shell", StringComparison.Ordinal) &&
            !original.Contains("hakchi-clovershell", StringComparison.Ordinal))
            return;

        var cmdline = original
            .Replace("hakchi-shell", "")
            .Trim();

        if (!cmdline.Contains("hakchi-clovershell", StringComparison.Ordinal))
            cmdline = (cmdline + " hakchi-clovershell").Trim();

        var bytes = Encoding.ASCII.GetBytes(cmdline);
        if (bytes.Length >= CmdlineSize)
            throw new InvalidOperationException("cmdline del kernel demasiado larga");

        Array.Clear(kernel, CmdlineOffset, CmdlineSize);
        Array.Copy(bytes, 0, kernel, CmdlineOffset, bytes.Length);
    }
}
