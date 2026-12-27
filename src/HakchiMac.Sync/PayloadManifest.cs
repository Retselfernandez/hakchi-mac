using System.Security.Cryptography;

namespace HakchiMac.Sync;

/// <summary>
/// Hashes SHA-256 de los payloads GPL que se envían a la consola. Cualquier
/// cambio en vendor/ debe ir acompañado de una actualización consciente aquí.
/// </summary>
public static class PayloadManifest
{
    public static readonly IReadOnlyDictionary<string, string> Expected =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["fes1.bin"] = "2ccd22b8db392153643ba06e9189a81df7a11412044fabb092368a25c31685da",
            ["uboot.bin"] = "5cfacb297b962a388d947e3be553692bb1e9df9edc1125ca5a769166d3a89564",
            ["boot.img"] = "edda3c8e0fc8c4738ebd39692f56ade8338816237192c1fb0e04e971d8b88632",
            ["basehmods.tar"] = "7f7a6b8ef26783753b63f60bdf40ba8bd9278ae7ca9d89715b9103aa0b7dc77c",
            ["hakchi.hmod"] = "003994b46504959895f40b0b9e91b16951ef4a638feb6312314c8fc4fdbff592",
            ["originals.tar"] = "0efedafca10a47dedbfcb1ff503172b9c682beaed786a5a45364f534ee74a228"
        };

    /// <summary>Ruta relativa al repo para el comando `hakchi payload verify`.</summary>
    public static readonly IReadOnlyDictionary<string, string> VendorPaths =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["fes1.bin"] = Path.Combine("vendor", "fes1.bin"),
            ["uboot.bin"] = Path.Combine("vendor", "hmod", "boot", "uboot.bin"),
            ["boot.img"] = Path.Combine("vendor", "hmod", "boot", "boot-clover.img"),
            ["basehmods.tar"] = Path.Combine("vendor", "basehmods.tar"),
            ["hakchi.hmod"] = Path.Combine("vendor", "hakchi.hmod"),
            ["originals.tar"] = Path.Combine("vendor", "originals.tar")
        };

    public static string Sha256(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    public static string Verify(string logicalName, string path)
    {
        if (!Expected.TryGetValue(logicalName, out var expected))
            throw new InvalidOperationException($"payload sin hash esperado en el manifiesto: {logicalName}");
        if (!File.Exists(path))
            throw new FileNotFoundException($"no existe el payload {logicalName}", path);

        var actual = Sha256(path);
        if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"payload {logicalName} no coincide con el manifiesto SHA-256 " +
                $"(esperado {expected[..16]}…, obtenido {actual[..16]}…): {path}");
        }

        return actual;
    }

    /// <summary>Verifica el conjunto de payloads de vendor/. Devuelve [(nombre, sha)].</summary>
    public static IReadOnlyList<(string Name, string Sha256)> VerifyVendor(string repoRoot)
    {
        var results = new List<(string, string)>();
        foreach (var (logical, relative) in VendorPaths)
        {
            var full = Path.Combine(repoRoot, relative);
            results.Add((logical, Verify(logical, full)));
        }

        return results;
    }
}
