namespace HakchiMac.Sync;

/// <summary>CRC-32 (IEEE 802.3, mismo que zlib.crc32) para generar códigos de juego.</summary>
public static class Crc32
{
    private static readonly uint[] Table = BuildTable();

    private static uint[] BuildTable()
    {
        var table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            var c = i;
            for (var k = 0; k < 8; k++)
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            table[i] = c;
        }
        return table;
    }

    public static uint Compute(ReadOnlySpan<byte> data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in data)
            crc = Table[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return crc ^ 0xFFFFFFFFu;
    }

    /// <summary>Mismo patrón que hakchi2 CE: CLV-{prefix}-{5 letras derivadas del CRC32}.</summary>
    public static string GenerateCode(uint crc, char prefix)
    {
        Span<char> letters = stackalloc char[5];
        for (var i = 0; i < 5; i++)
            letters[i] = (char)('A' + (int)((crc >> (5 * i)) % 26));
        return $"CLV-{prefix}-{new string(letters)}";
    }
}
