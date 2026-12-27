using System.Buffers.Binary;
using System.Text;

namespace HakchiMac.Sync;

public enum SnesRomType : byte
{
    LoRom = 0x14,
    HiRom = 0x15
}

public sealed record SnesSfromResult(
    byte[] Sfrom,
    uint Crc32,
    int SaveCount,
    string GameTitle,
    SnesRomType RomType,
    ushort PresetId,
    byte Chip,
    bool ProblemGame);

/// <summary>
/// Conversión a SFROM para Canoe (SNES Classic), portada de SnesGame.cs de
/// hakchi2 CE: detección LoROM/HiROM, cabecera copiadora de 512 bytes,
/// presets conocidos, chips SFX/DSP1/SA1 y cabeceras SfromHeader1/2.
/// </summary>
public static partial class SnesSfrom
{
    private const int Header1Size = 48;
    private const int Header2Size = 48;

    private static readonly Dictionary<string, ushort> KnownPresets = new(StringComparer.Ordinal)
    {
        ["SUPER MARIOWORLD"] = 0x1011,
        ["F-ZERO"] = 0x1018,
        ["SUPER MARIO KART"] = 0x10BD,
        ["Super Metroid"] = 0x1040,
        ["EARTH BOUND"] = 0x1070,
        ["Kirby's Dream Course"] = 0x1058,
        ["DONKEY KONG COUNTRY"] = 0x1077,
        ["KIRBY SUPER DELUXE"] = 0x109F,
        ["Super Punch-Out!!"] = 0x10A9,
        ["MEGAMAN X"] = 0x1109,
        ["SUPER GHOULS'N GHOST"] = 0x1003,
        ["Street Fighter2 Turb"] = 0x1065,
        ["SUPER MARIO RPG"] = 0x109E,
        ["FINAL FANTASY 3"] = 0x10DC,
        ["SUPER CASTLEVANIA 4"] = 0x1030,
        ["CONTRA3 THE ALIEN WA"] = 0x1036,
        ["STAR FOX"] = 0x1242,
        ["STARFOX2"] = 0x123C,
        ["SHVC FIREEMBLEM"] = 0x102B,
        ["SUPER DONKEY KONG"] = 0x1023,
        ["ROCKMAN X"] = 0x110A,
        ["CHOHMAKAIMURA"] = 0x1004,
        ["SeikenDensetsu 2"] = 0x10B2,
        ["FINAL FANTASY 6"] = 0x10DD,
        ["CONTRA SPIRITS"] = 0x1037,
        ["ganbare goemon"] = 0x1048,
        ["SUPER FORMATION SOCC"] = 0x1240,
        ["YOSSY'S ISLAND"] = 0x1243,
        ["FINAL FIGHT"] = 0x100E,
        ["DIDDY'S KONG QUEST"] = 0x105D,
        ["BREATH OF FIRE 2"] = 0x1068,
        ["FINAL FIGHT 2"] = 0x10E1,
        ["MEGAMAN X2"] = 0x1117,
        ["FINAL FIGHT 3"] = 0x10E3,
        ["GENGHIS KHAN 2"] = 0x10C4,
        ["CASTLEVANIA DRACULA"] = 0x1131,
        ["STREET FIGHTER ALPHA"] = 0x10DF,
        ["MEGAMAN 7"] = 0x113A,
        ["MEGAMAN X3"] = 0x113D,
        ["Breath of Fire"] = 0x1144
    };

    private static readonly HashSet<byte> SfxTypes = [0x13, 0x14, 0x15, 0x1A];
    private static readonly HashSet<byte> Dsp1Types = [0x03, 0x05];
    private static readonly HashSet<byte> Sa1Types = [0x34, 0x35];

    public static SnesSfromResult FromSfrom(byte[] sfrom)
    {
        if (sfrom.Length < Header1Size + Header2Size || sfrom.Length < 0x1000)
            throw new InvalidOperationException("archivo .sfrom demasiado pequeño o corrupto");
        // El CRC de un .sfrom ya convertido se calcula sobre el archivo completo,
        // igual que hakchi2 CE al importar una ROM que ya viene en SFROM.
        return new SnesSfromResult(
            sfrom, Crc32.Compute(sfrom), SaveCountFromSfrom(sfrom), "", SnesRomType.LoRom, 0, 0, false);
    }

    public static SnesSfromResult Convert(byte[] input)
    {
        if (input.Length < 0x8000)
            throw new InvalidOperationException("ROM SNES demasiado pequeña (mínimo 32 KB)");

        var rom = input;
        // Cabecera de copiador de 512 bytes: si el tamaño no es múltiplo de 1024.
        if (input.Length % 1024 != 0)
        {
            if (input.Length <= 512)
                throw new InvalidOperationException("ROM SNES con tamaño inválido");
            rom = input[512..];
        }

        var crc = Crc32.Compute(rom);
        var header = DetectHeader(rom, out var romType, out var title);

        var presetId = (ushort)0;
        var chip = (byte)0;
        if (SfxTypes.Contains(header.RomType)) chip = 0x0C;
        if (!KnownPresets.TryGetValue(title, out presetId))
        {
            if (Dsp1Types.Contains(header.RomType)) presetId = 0x10BD;
            if (Sa1Types.Contains(header.RomType)) presetId = 0x109C;
        }

        var h1 = BuildHeader1(rom.Length);
        var h2 = BuildHeader2(rom.Length, presetId, romType, chip);
        var sfrom = new byte[h1.Length + rom.Length + h2.Length];
        Buffer.BlockCopy(h1, 0, sfrom, 0, h1.Length);
        Buffer.BlockCopy(rom, 0, sfrom, h1.Length, rom.Length);
        Buffer.BlockCopy(h2, 0, sfrom, h1.Length + rom.Length, h2.Length);

        var saveCount = header.SramSize > 0 ? 3 : 0;
        return new SnesSfromResult(sfrom, crc, saveCount, title, romType, presetId, chip, false);
    }

    private sealed record RomHeader(
        string Title, byte RomMakeup, byte RomType, byte RomSize, byte SramSize,
        byte Country, byte License, byte Version, ushort ChecksumComplement, ushort Checksum);

    private static RomHeader ReadHeader(byte[] data, int offset)
    {
        if (data.Length < offset + 32)
            throw new InvalidOperationException("ROM SNES demasiado pequeña para leer la cabecera");

        var span = data.AsSpan(offset, 32);
        var titleBytes = span[..21];
        string title;
        if (titleBytes.IndexOf((byte)0) >= 0 || titleBytes.IndexOf((byte)0xFF) >= 0 || titleBytes[0] == 0x20)
        {
            title = "";
        }
        else
        {
            var len = 21;
            while (len > 0 && titleBytes[len - 1] == 0x20) len--;
            title = Encoding.ASCII.GetString(titleBytes[..len]);
        }

        return new RomHeader(
            title,
            span[21], span[22], span[23], span[24], span[25], span[26], span[27],
            BinaryPrimitives.ReadUInt16LittleEndian(span[28..30]),
            BinaryPrimitives.ReadUInt16LittleEndian(span[30..32]));
    }

    private static RomHeader DetectHeader(byte[] rom, out SnesRomType romType, out string title)
    {
        var lo = ReadHeader(rom, 0x7FC0);
        var hi = rom.Length >= 0xFFC0 + 32
            ? ReadHeader(rom, 0xFFC0)
            : new RomHeader("", 0, 0, 0, 0, 0, 0, 0, 0, 0);
        var titleLo = lo.Title;
        var titleHi = hi.Title;

        var loValid = (lo.Checksum ^ 0xFFFF) == lo.ChecksumComplement;
        var hiValid = (hi.Checksum ^ 0xFFFF) == hi.ChecksumComplement;

        if (loValid && (!hiValid || hi.Checksum == 0 || hi.ChecksumComplement == 0))
            romType = SnesRomType.LoRom;
        else if ((!loValid || lo.Checksum == 0 || lo.ChecksumComplement == 0) && hiValid)
            romType = SnesRomType.HiRom;
        else if (titleLo.Length != 0 && titleHi.Length == 0)
            romType = SnesRomType.LoRom;
        else if (titleLo.Length == 0 && titleHi.Length != 0)
            romType = SnesRomType.HiRom;
        else if (titleLo.Length == 0 && titleHi.Length == 0)
            throw new InvalidOperationException("cabecera SNES inválida: sin título ni checksum válidos");
        else if (titleLo == titleHi && (lo.RomMakeup & 1) == 0)
            romType = SnesRomType.LoRom;
        else if (titleLo == titleHi && (hi.RomMakeup & 1) == 1)
            romType = SnesRomType.HiRom;
        else
        {
            var loPrintable = titleLo.Length == 0 || titleLo.All(c => c is >= '\x1F' and <= '\x7F');
            var hiPrintable = titleHi.Length == 0 || titleHi.All(c => c is >= '\x1F' and <= '\x7F');
            if (loPrintable && !hiPrintable) romType = SnesRomType.LoRom;
            else if (!loPrintable && hiPrintable) romType = SnesRomType.HiRom;
            else throw new InvalidOperationException("no se pudo detectar LoROM/HiROM; la ROM parece corrupta");
        }

        if (romType == SnesRomType.LoRom)
        {
            title = titleLo;
            return lo;
        }

        title = titleHi;
        return hi;
    }

    private static byte[] BuildHeader1(int romSize)
    {
        var h = new byte[Header1Size];
        var fileSize = (uint)(romSize + Header1Size + Header2Size);
        var romEnd = (uint)(Header1Size + romSize);
        BinaryPrimitives.WriteUInt32LittleEndian(h.AsSpan(0x00), 0x00000100);
        BinaryPrimitives.WriteUInt32LittleEndian(h.AsSpan(0x04), fileSize);
        BinaryPrimitives.WriteUInt32LittleEndian(h.AsSpan(0x08), 0x00000030);
        BinaryPrimitives.WriteUInt32LittleEndian(h.AsSpan(0x0C), romEnd);
        BinaryPrimitives.WriteUInt32LittleEndian(h.AsSpan(0x10), fileSize);
        BinaryPrimitives.WriteUInt32LittleEndian(h.AsSpan(0x14), romEnd);
        BinaryPrimitives.WriteUInt32LittleEndian(h.AsSpan(0x18), fileSize);
        BinaryPrimitives.WriteUInt32LittleEndian(h.AsSpan(0x1C), 0);
        BinaryPrimitives.WriteUInt32LittleEndian(h.AsSpan(0x20), romEnd + 27);
        Encoding.ASCII.GetBytes("WUP-XXXX").CopyTo(h, 0x24);
        BinaryPrimitives.WriteUInt32LittleEndian(h.AsSpan(0x2C), 0);
        return h;
    }

    private static byte[] BuildHeader2(int romSize, ushort presetId, SnesRomType romType, byte chip)
    {
        var h = new byte[Header2Size];
        h[0x00] = 60; // FPS
        BinaryPrimitives.WriteUInt32LittleEndian(h.AsSpan(0x01), (uint)romSize);
        BinaryPrimitives.WriteUInt32LittleEndian(h.AsSpan(0x05), 0); // PcmSize
        BinaryPrimitives.WriteUInt32LittleEndian(h.AsSpan(0x09), 0); // FooterSize
        BinaryPrimitives.WriteUInt16LittleEndian(h.AsSpan(0x0D), presetId);
        h[0x0F] = 2; // MaxControllers
        h[0x10] = 0x5A; // Volume
        h[0x11] = (byte)romType;
        BinaryPrimitives.WriteUInt32LittleEndian(h.AsSpan(0x12), chip);
        BinaryPrimitives.WriteUInt32LittleEndian(h.AsSpan(0x1B), 1); // Unknown3
        BinaryPrimitives.WriteUInt32LittleEndian(h.AsSpan(0x1F), 1); // Unknown4
        return h;
    }

    private static int SaveCountFromSfrom(byte[] sfrom)
    {
        // Buscar el footer: Header2 empieza en RomEnd (offset 0x0C de Header1).
        if (sfrom.Length < Header1Size + Header2Size) return 0;
        var romEnd = BinaryPrimitives.ReadUInt32LittleEndian(sfrom.AsSpan(0x0C));
        if (romEnd + 0x0D + 2 > sfrom.Length) return 0;
        // No hay SramSize en SfromHeader2; se deriva del ROM interno buscando el header.
        try
        {
            var romStart = Header1Size;
            var romLen = (int)romEnd - Header1Size;
            if (romLen < 0x8000) return 0;
            var rom = sfrom.AsSpan(romStart, romLen).ToArray();
            var rt = DetectHeader(rom, out _, out _);
            return rt.SramSize > 0 ? 3 : 0;
        }
        catch
        {
            return 0;
        }
    }
}
