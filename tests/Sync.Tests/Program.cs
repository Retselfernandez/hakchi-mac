using System.Buffers.Binary;
using System.Text;
using HakchiMac.Sync;

namespace SyncTests;

internal static class Program
{
    private static int _failures;

    private static void Check(string name, bool condition, string? detail = null)
    {
        Console.WriteLine($"{(condition ? "PASS" : "FAIL")}  {name}{(condition || detail is null ? "" : " :: " + detail)}");
        if (!condition) _failures++;
    }

    private static PackagedGame Game(string code, string title) => new(
        code,
        title,
        title.ToLowerInvariant(),
        "NES",
        [
            new PackagedGameFile($"{code}.desktop", Encoding.UTF8.GetBytes($"desktop {code}")),
            new PackagedGameFile($"{code}.nes", Encoding.ASCII.GetBytes($"rom {code}"))
        ]);

    private static List<OriginalDesktop> Originals(int count) => Enumerable.Range(0, count)
        .Select(i =>
        {
            var code = $"CLV-P-{i:D5}";
            var title = $"Original {i:D2}";
            return new OriginalDesktop(code, "nes-usa", title, title.ToLowerInvariant(),
                Encoding.UTF8.GetBytes($"orig {code}"));
        })
        .ToList();

    private static SyncPlan BuildPlan(
        IReadOnlyList<OriginalDesktop> originals,
        IReadOnlyList<PackagedGame> added,
        SyncFolderMode mode = SyncFolderMode.None,
        int maxPerFolder = 30)
    {
        var warnings = new List<string>();
        return SyncPlanner.Build("nes-usa", originals, added, mode, maxPerFolder,
            mode == SyncFolderMode.Auto
                ? new FolderArt([1], [2], [3], [4])
                : null,
            warnings);
    }

    private static byte[] SnesRom(
        int size, bool hiRom, string title, byte romType = 0x00, byte sramSize = 0,
        byte romMakeup = 0, byte[]? copierHeader = null)
    {
        var rom = new byte[size];
        var off = hiRom ? 0xFFC0 : 0x7FC0;
        var t = Encoding.ASCII.GetBytes(title);
        Array.Fill(rom, (byte)0x20, off, 21);
        Array.Copy(t, 0, rom, off, Math.Min(21, t.Length));
        rom[off + 21] = romMakeup;
        rom[off + 22] = romType;
        rom[off + 23] = 0x09;
        rom[off + 24] = sramSize;
        rom[off + 25] = 0x01;
        const ushort checksum = 0x1234;
        BinaryPrimitives.WriteUInt16LittleEndian(rom.AsSpan(off + 28), (ushort)(checksum ^ 0xFFFF));
        BinaryPrimitives.WriteUInt16LittleEndian(rom.AsSpan(off + 30), checksum);
        if (copierHeader is null) return rom;
        var withHeader = new byte[copierHeader.Length + rom.Length];
        Array.Copy(copierHeader, withHeader, copierHeader.Length);
        Array.Copy(rom, 0, withHeader, copierHeader.Length, rom.Length);
        return withHeader;
    }

    private static int Main()
    {
        // --- manifiesto de payloads ---
        var repo = new DirectoryInfo(AppContext.BaseDirectory);
        while (repo is not null && !File.Exists(Path.Combine(repo.FullName, "vendor", "fes1.bin")))
            repo = repo.Parent;
        Check("repo localizado para payloads", repo is not null);
        if (repo is not null)
        {
            var payloads = PayloadManifest.VerifyVendor(repo.FullName);
            Check("manifiesto: 6 payloads", payloads.Count == 6, payloads.Count.ToString());
            Check("manifiesto: boot.img = boot-clover",
                PayloadManifest.Verify("boot.img", Path.Combine(repo.FullName, "vendor", "hmod", "boot", "boot-clover.img"))
                    == PayloadManifest.Expected["boot.img"]);
            var bad = Path.Combine(Path.GetTempPath(), $"payload-{Guid.NewGuid():N}.bin");
            File.WriteAllBytes(bad, [1, 2, 3, 4]);
            var rejected = false;
            try { PayloadManifest.Verify("fes1.bin", bad); }
            catch (InvalidOperationException) { rejected = true; }
            finally { try { File.Delete(bad); } catch { } }
            Check("manifiesto: payload corrupto rechazado", rejected);
            var unknownRejected = false;
            try { PayloadManifest.Verify("no-existe.bin", Path.Combine(repo.FullName, "vendor", "fes1.bin")); }
            catch (InvalidOperationException) { unknownRejected = true; }
            Check("manifiesto: payload desconocido rechazado", unknownRejected);
        }

        // --- CRC / código ---
        Check("crc32 estándar", Crc32.Compute(Encoding.ASCII.GetBytes("123456789")) == 0xCBF43926u);
        Check("code circus", Crc32.GenerateCode(0x963dd3c3, 'H') == "CLV-H-JOGPL",
            Crc32.GenerateCode(0x963dd3c3, 'H'));
        Check("code little nemo", Crc32.GenerateCode(0x8c841880, 'H') == "CLV-H-WISCM",
            Crc32.GenerateCode(0x8c841880, 'H'));
        Check("code mc kids", Crc32.GenerateCode(0x4dc970a2, 'H') == "CLV-H-EJSUW",
            Crc32.GenerateCode(0x4dc970a2, 'H'));

        // --- títulos ---
        Check("título limpio",
            SyncCatalog.CleanTitle("Little Nemo - The Dream Master (U)") == "Little Nemo - The Dream Master");
        Check("apóstrofo seguro",
            SyncCatalog.CleanTitle("Kid'1 (U)") == "Kid`1");

        // --- .desktop ---
        var desktop = DesktopBuilder.NesGame("CLV-H-JOGPL", "Circus Charlie");
        Check("desktop NES Exec",
            desktop.Contains("Exec=/bin/clover-kachikachi-wr /var/games/CLV-H-JOGPL/CLV-H-JOGPL.nes --guest-overscan-dimensions 0,0,9,3 --initial-fadein-durations 3,2 --volume 75 --enable-armet"));
        Check("desktop NES Path/Icon",
            desktop.Contains("Path=/var/saves/CLV-H-JOGPL") &&
            desktop.Contains("Icon=/var/games/CLV-H-JOGPL/CLV-H-JOGPL.png") &&
            desktop.Contains("Code=CLV-H-JOGPL") &&
            desktop.Contains("SortRawTitle=circus charlie"));

        var folder = DesktopBuilder.Folder("CLV-S-00001", 1, "Más juegos", back: false);
        Check("desktop carpeta",
            folder.Contains("Exec=/bin/chmenu 001 /var/games") &&
            folder.Contains("Code=CLV-S-00001") &&
            folder.Contains("TestID=777") &&
            folder.Contains("Icon=/var/games/CLV-S-00001/CLV-S-00001.png") &&
            folder.Contains("Path=/var/saves/FOLDER"));

        var back = DesktopBuilder.Folder("CLV-S-00000", 0, "Volver", back: true);
        Check("desktop volver",
            back.Contains("Exec=/bin/chmenu 000 /var/games") &&
            back.Contains("SortRawTitle=яvolver"));

        // --- bundle de originales ---
        var tar = OriginalsBundle.FindDefaultPath();
        Check("vendor/originals.tar localizado", tar is not null, tar);
        if (tar is not null)
        {
            var bundle = OriginalsBundle.Load(tar);
            var (nes, used) = bundle.GetForRegion("nes-usa");
            Check("30 originales nes-usa", nes.Count == 30 && used == "nes-usa", $"{nes.Count}/{used}");
            Check("imágenes de carpeta", bundle.Images.ContainsKey("folder_images/folder.png") &&
                                          bundle.Images.ContainsKey("folder_images/folder_back.png"));
            var fallback = bundle.GetForRegion("nes-eur");
            Check("fallback nes-eur -> nes-usa", fallback.Games.Count == 30 && fallback.FolderUsed == "nes-usa");
        }

        // --- planner sin carpetas ---
        var originals = Originals(30);
        var added = new List<PackagedGame>
        {
            Game("CLV-H-AAAAA", "Added A"),
            Game("CLV-H-BBBBB", "Added B"),
            Game("CLV-H-CCCCC", "Added C")
        };
        var plain = BuildPlan(originals, added);
        Check("plan plano: 36 archivos", plain.Files.Count == 36, plain.Files.Count.ToString());
        Check("plan plano: sin carpetas",
            plain.FolderPages == 0 &&
            plain.Files.All(f => !f.RelativePath.StartsWith("CLV-S-", StringComparison.Ordinal)));
        Check("plan plano: original raíz",
            plain.Files.Any(f => f.RelativePath == "CLV-P-00000/CLV-P-00000.desktop"));
        Check("plan plano: juego añadido",
            plain.Files.Any(f => f.RelativePath == "CLV-H-AAAAA/CLV-H-AAAAA.nes") &&
            plain.Files.Any(f => f.RelativePath == "CLV-H-AAAAA/CLV-H-AAAAA.desktop"));
        Check("plan plano: total bytes", plain.TotalBytes == plain.Files.Sum(f => f.Size));

        // --- planner con carpetas ---
        var folded = BuildPlan(originals, added, SyncFolderMode.Auto, 30);
        Check("carpetas: 1 página", folded.FolderPages == 1, folded.FolderPages.ToString());
        Check("carpetas: 42 archivos", folded.Files.Count == 42, folded.Files.Count.ToString());
        Check("carpetas: entrada en raíz",
            folded.Files.Any(f => f.RelativePath == "CLV-S-00001/CLV-S-00001.desktop") &&
            folded.Files.Any(f => f.RelativePath == "CLV-S-00001/CLV-S-00001.png") &&
            folded.Files.Any(f => f.RelativePath == "CLV-S-00001/CLV-S-00001_small.png"));
        Check("carpetas: página 001",
            folded.Files.Any(f => f.RelativePath == "001/CLV-S-00000/CLV-S-00000.desktop") &&
            folded.Files.Any(f => f.RelativePath == "001/CLV-S-00000/CLV-S-00000.png"));
        var rootGames = folded.Files
            .Select(f => f.RelativePath.Split('/'))
            .Where(p => p[0].StartsWith("CLV-", StringComparison.Ordinal) &&
                        !p[0].StartsWith("CLV-S-", StringComparison.Ordinal) &&
                        p.Length >= 2 && p[1].EndsWith(".desktop", StringComparison.Ordinal))
            .Select(p => p[0])
            .ToHashSet();
        var childGames = folded.Files
            .Select(f => f.RelativePath.Split('/'))
            .Where(p => p[0] == "001" &&
                        !p[1].StartsWith("CLV-S-", StringComparison.Ordinal) &&
                        p.Length >= 3 && p[2].EndsWith(".desktop", StringComparison.Ordinal))
            .Select(p => p[1])
            .ToHashSet();
        Check("carpetas: 29 juegos en raíz", rootGames.Count == 29, rootGames.Count.ToString());
        Check("carpetas: 4 juegos en 001", childGames.Count == 4, childGames.Count.ToString());
        Check("carpetas: todos los juegos una vez",
            rootGames.Count + childGames.Count == 33 && !rootGames.Overlaps(childGames));
        var rootEntries = rootGames.Concat(["CLV-S-00001"]).Distinct().Count();
        Check("carpetas: 30 entradas en raíz", rootEntries == 30, rootEntries.ToString());
        var folderDesktop = Encoding.UTF8.GetString(
            folded.Files.First(f => f.RelativePath == "CLV-S-00001/CLV-S-00001.desktop").Bytes);
        Check("carpetas: Exec chmenu 001", folderDesktop.Contains("Exec=/bin/chmenu 001 /var/games"));
        var backDesktop = Encoding.UTF8.GetString(
            folded.Files.First(f => f.RelativePath == "001/CLV-S-00000/CLV-S-00000.desktop").Bytes);
        Check("carpetas: Exec chmenu 000", backDesktop.Contains("Exec=/bin/chmenu 000 /var/games"));


        // --- SNES / SFROM ---
        var loRom = SnesRom(0x8000, hiRom: false, "TEST GAME", sramSize: 1);
        var snesResult = SnesSfrom.Convert(loRom);
        Check("snes: longitud sfrom", snesResult.Sfrom.Length == 0x8000 + 96, snesResult.Sfrom.Length.ToString());
        Check("snes: LoRom detectado", snesResult.RomType == SnesRomType.LoRom);
        Check("snes: título", snesResult.GameTitle == "TEST GAME", snesResult.GameTitle);
        Check("snes: crc de ROM original", snesResult.Crc32 == Crc32.Compute(loRom));
        Check("snes: SaveCount con SRAM", snesResult.SaveCount == 3, snesResult.SaveCount.ToString());
        Check("snes: código CLV-U",
            Crc32.GenerateCode(snesResult.Crc32, 'U').StartsWith("CLV-U-", StringComparison.Ordinal));
        Check("snes: header1 Unknown1", BinaryPrimitives.ReadUInt32LittleEndian(snesResult.Sfrom.AsSpan(0x00)) == 0x100);
        Check("snes: header1 FileSize", BinaryPrimitives.ReadUInt32LittleEndian(snesResult.Sfrom.AsSpan(0x04)) == snesResult.Sfrom.Length);
        Check("snes: header1 RomEnd", BinaryPrimitives.ReadUInt32LittleEndian(snesResult.Sfrom.AsSpan(0x0C)) == 48 + 0x8000);
        Check("snes: header1 FooterStart", BinaryPrimitives.ReadUInt32LittleEndian(snesResult.Sfrom.AsSpan(0x10)) == snesResult.Sfrom.Length);
        Check("snes: header1 Header2", BinaryPrimitives.ReadUInt32LittleEndian(snesResult.Sfrom.AsSpan(0x14)) == 48 + 0x8000);
        Check("snes: header1 Header3", BinaryPrimitives.ReadUInt32LittleEndian(snesResult.Sfrom.AsSpan(0x18)) == snesResult.Sfrom.Length);
        Check("snes: header1 Flags", BinaryPrimitives.ReadUInt32LittleEndian(snesResult.Sfrom.AsSpan(0x20)) == 48 + 0x8000 + 27);
        Check("snes: VCGameID", Encoding.ASCII.GetString(snesResult.Sfrom, 0x24, 8) == "WUP-XXXX");
        var h2 = 48 + 0x8000;
        Check("snes: header2 FPS/Size", snesResult.Sfrom[h2] == 60 &&
            BinaryPrimitives.ReadUInt32LittleEndian(snesResult.Sfrom.AsSpan(h2 + 1)) == 0x8000);
        Check("snes: header2 preset/ctrl/vol/type",
            BinaryPrimitives.ReadUInt16LittleEndian(snesResult.Sfrom.AsSpan(h2 + 0x0D)) == 0 &&
            snesResult.Sfrom[h2 + 0x0F] == 2 && snesResult.Sfrom[h2 + 0x10] == 0x5A &&
            snesResult.Sfrom[h2 + 0x11] == 0x14);
        Check("snes: header2 unknown3/4",
            BinaryPrimitives.ReadUInt32LittleEndian(snesResult.Sfrom.AsSpan(h2 + 0x1B)) == 1 &&
            BinaryPrimitives.ReadUInt32LittleEndian(snesResult.Sfrom.AsSpan(h2 + 0x1F)) == 1);
        Check("snes: sin SRAM SaveCount 0",
            SnesSfrom.Convert(SnesRom(0x8000, false, "NO SRAM", sramSize: 0)).SaveCount == 0);

        var hiResult = SnesSfrom.Convert(SnesRom(0x10000, hiRom: true, "HI GAME", romMakeup: 1));
        Check("snes: HiRom detectado", hiResult.RomType == SnesRomType.HiRom && hiResult.GameTitle == "HI GAME",
            $"{hiResult.RomType}/{hiResult.GameTitle}");
        Check("snes: header2 HiRom", hiResult.Sfrom[48 + 0x10000 + 0x11] == 0x15);

        var presetResult = SnesSfrom.Convert(SnesRom(0x8000, false, "SUPER MARIOWORLD"));
        Check("snes: preset conocido", presetResult.PresetId == 0x1011, presetResult.PresetId.ToString("X4"));
        var sfx = SnesSfrom.Convert(SnesRom(0x8000, false, "SFX GAME", romType: 0x13));
        Check("snes: chip SFX", sfx.Chip == 0x0C, sfx.Chip.ToString("X2"));
        var dsp = SnesSfrom.Convert(SnesRom(0x8000, false, "DSP GAME", romType: 0x03));
        Check("snes: preset DSP1", dsp.PresetId == 0x10BD, dsp.PresetId.ToString("X4"));
        var sa1 = SnesSfrom.Convert(SnesRom(0x8000, false, "SA1 GAME", romType: 0x34));
        Check("snes: preset SA1", sa1.PresetId == 0x109C, sa1.PresetId.ToString("X4"));

        var header = new byte[512];
        Array.Fill(header, (byte)0xAA);
        var withCopier = SnesRom(0x8000, false, "COPIER GAME", copierHeader: header);
        Check("snes: tamaño con cabecera copiadora no múltiplo de 1024", withCopier.Length % 1024 != 0);
        var copierResult = SnesSfrom.Convert(withCopier);
        Check("snes: quita cabecera copiadora",
            copierResult.Sfrom.Length == 0x8000 + 96 &&
            copierResult.Crc32 == Crc32.Compute(loRom[..0x8000].Length == 0x8000
                ? withCopier[512..] : withCopier));
        Check("snes: copier header fuera del sfrom",
            Encoding.ASCII.GetString(copierResult.Sfrom, 48 + 0x7FC0, 11) == "COPIER GAME");

        var corruptRejected = false;
        try { SnesSfrom.Convert(new byte[0x10000]); }
        catch (InvalidOperationException) { corruptRejected = true; }
        Check("snes: rom corrupta rechazada", corruptRejected);

        // --- GamePackager SNES/FDS ---
        var tempDir = Path.Combine(Path.GetTempPath(), $"sync-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var sfcPath = Path.Combine(tempDir, "Test Game (U).sfc");
            File.WriteAllBytes(sfcPath, loRom);
            var coverPath = Path.Combine(tempDir, "cover.jpg");
            File.WriteAllBytes(coverPath, [0xFF, 0xD8, 0xFF]);
            var warningsSnes = new List<string>();
            var sn = GamePackager.Build(
                new SyncGameInput("snes/Test Game (U).sfc", "SNES", "Test Game", sfcPath, coverPath),
                warningsSnes, tempDir, (_, _) => Encoding.ASCII.GetBytes("PNG"));
            Check("packager SNES: código CLV-U", sn is not null && sn.Code.StartsWith("CLV-U-", StringComparison.Ordinal),
                sn?.Code ?? "null");
            Check("packager SNES: archivos",
                sn is not null && sn.Files.Any(f => f.Name == $"{sn.Code}.sfrom") &&
                sn.Files.Any(f => f.Name == $"{sn.Code}.desktop") &&
                sn.Files.Any(f => f.Name == $"{sn.Code}.png"));
            var snDesktop = Encoding.UTF8.GetString(sn!.Files.First(f => f.Name.EndsWith(".desktop")).Bytes);
            Check("packager SNES: desktop",
                snDesktop.Contains($"Exec=/bin/clover-canoe-shvc-wr -rom /var/games/{sn.Code}/{sn.Code}.sfrom --volume 100 -rollback-snapshot-period 600") &&
                snDesktop.Contains("SaveCount=3"));
            Check("packager SNES: sfrom completo",
                sn.Files.First(f => f.Name.EndsWith(".sfrom")).Bytes.Length == 0x8000 + 96);

            var fdsPath = Path.Combine(tempDir, "Disk Game (J).fds");
            var fdsRaw = new byte[16 + 32];
            Encoding.ASCII.GetBytes("FDS\x1a").CopyTo(fdsRaw, 0);
            for (var i = 16; i < fdsRaw.Length; i++) fdsRaw[i] = (byte)(i - 16);
            File.WriteAllBytes(fdsPath, fdsRaw);
            var fds = GamePackager.Build(
                new SyncGameInput("nes/Disk Game (J).fds", "NES", "Disk Game", fdsPath, null),
                new List<string>(), tempDir, (_, _) => [1]);
            Check("packager FDS: código CLV-D", fds is not null && fds.Code.StartsWith("CLV-D-", StringComparison.Ordinal),
                fds?.Code ?? "null");
            Check("packager FDS: quita cabecera",
                fds is not null && fds.Files.First(f => f.Name.EndsWith(".fds")).Bytes.SequenceEqual(fdsRaw[16..]));
            var fdsDesktop = Encoding.UTF8.GetString(fds!.Files.First(f => f.Name.EndsWith(".desktop")).Bytes);
            Check("packager FDS: desktop",
                fdsDesktop.Contains($"Exec=/bin/clover-kachikachi-wr /var/games/{fds.Code}/{fds.Code}.fds --guest-overscan-dimensions 0,0,9,3 --initial-fadein-durations 10,2 --volume 75 --enable-armet --fds-auto-disk-side-switch-on-keypress"));
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }

        // --- splash de arranque ---
        if (repo is not null)
        {
            var splashBytes = SplashImage.ReadValidated(Path.Combine(repo.FullName, "ui", "splash.png"));
            Check("splash: ui/splash.png 1280x720", splashBytes.Length > 0 &&
                System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(splashBytes.AsSpan(16)) == 1280 &&
                System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(splashBytes.AsSpan(20)) == 720);

            var fakePng = new byte[40];
            new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(fakePng, 0);
            BinaryPrimitives.WriteUInt32BigEndian(fakePng.AsSpan(8), 13);
            Encoding.ASCII.GetBytes("IHDR").CopyTo(fakePng, 12);
            BinaryPrimitives.WriteInt32BigEndian(fakePng.AsSpan(16), 1280);
            BinaryPrimitives.WriteInt32BigEndian(fakePng.AsSpan(20), 720);
            SplashImage.Validate(fakePng);
            Check("splash: cabecera PNG válida", true);

            var wrongSize = (byte[])fakePng.Clone();
            BinaryPrimitives.WriteInt32BigEndian(wrongSize.AsSpan(16), 1024);
            var wrongRejected = false;
            try { SplashImage.Validate(wrongSize); }
            catch (InvalidOperationException) { wrongRejected = true; }
            Check("splash: dimensiones incorrectas rechazadas", wrongRejected);

            var badSig = (byte[])fakePng.Clone();
            badSig[0] = 0;
            var sigRejected = false;
            try { SplashImage.Validate(badSig); }
            catch (InvalidOperationException) { sigRejected = true; }
            Check("splash: firma incorrecta rechazada", sigRejected);
        }

        // --- diff incremental ---
        var planA = new SyncPlan
        {
            Region = "nes-usa",
            Warnings = [],
            Files =
            [
                new PlannedFile("CLV-H-AAAAA/CLV-H-AAAAA.desktop", Encoding.ASCII.GetBytes("a")),
                new PlannedFile("CLV-H-AAAAA/CLV-H-AAAAA.nes", Encoding.ASCII.GetBytes("rom-a")),
                new PlannedFile("CLV-H-BBBBB/CLV-H-BBBBB.desktop", Encoding.ASCII.GetBytes("b")),
                new PlannedFile("CLV-H-BBBBB/CLV-H-BBBBB.nes", Encoding.ASCII.GetBytes("rom-b"))
            ]
        };
        var prev = SyncManifest.FromPlan(planA, "tok");
        var prevExtra = SyncManifest.FromPlan(planA, "tok");
        prevExtra.Files["CLV-H-AAAAA/old.png"] = new ManifestFile { Size = 1, Sha256 = "x" };

        var planB = new SyncPlan
        {
            Region = "nes-usa",
            Warnings = [],
            Files =
            [
                new PlannedFile("CLV-H-AAAAA/CLV-H-AAAAA.desktop", Encoding.ASCII.GetBytes("a")),
                new PlannedFile("CLV-H-AAAAA/CLV-H-AAAAA.nes", Encoding.ASCII.GetBytes("rom-a2")),
                new PlannedFile("CLV-H-CCCCC/CLV-H-CCCCC.desktop", Encoding.ASCII.GetBytes("c")),
                new PlannedFile("CLV-H-CCCCC/CLV-H-CCCCC.nes", Encoding.ASCII.GetBytes("rom-c"))
            ]
        };

        var diff = SyncDiff.Compute(planB, prev, remoteTokenMatches: true, prune: true);
        Check("diff: 3 subidas", diff.Upload.Count == 3, diff.Upload.Count.ToString());
        Check("diff: 1 sin cambios", diff.Skipped == 1, diff.Skipped.ToString());
        Check("diff: borra CLV-H-BBBBB", diff.RemoveDirs.SequenceEqual(["CLV-H-BBBBB"]),
            string.Join(",", diff.RemoveDirs));
        Check("diff: bytes a subir",
            diff.UploadBytes == planB.Files.Sum(f => f.Size) - 1);
        Check("diff: total plan", diff.TotalBytes == planB.TotalBytes);

        var forced = SyncDiff.Compute(planB, prev, remoteTokenMatches: false, prune: true);
        Check("diff: token distinto sube todo",
            forced.Upload.Count == planB.Files.Count && forced.Skipped == 0,
            $"{forced.Upload.Count}/{forced.Skipped}");
        Check("diff: token distinto sigue borrando", forced.RemoveDirs.SequenceEqual(["CLV-H-BBBBB"]));

        var noPrune = SyncDiff.Compute(planB, prev, remoteTokenMatches: true, prune: false);
        Check("diff: sin prune no borra",
            noPrune.RemoveDirs.Count == 0 && noPrune.DeleteFiles.Count == 0);

        var extraDiff = SyncDiff.Compute(planA, prevExtra, remoteTokenMatches: true, prune: true);
        Check("diff: archivo obsoleto en juego vivo",
            extraDiff.DeleteFiles.SequenceEqual(["CLV-H-AAAAA/old.png"]) &&
            extraDiff.RemoveDirs.Count == 0,
            string.Join(",", extraDiff.DeleteFiles) + "|" + string.Join(",", extraDiff.RemoveDirs));

        // --- manifiesto JSON ---
        var manifestPath = Path.Combine(Path.GetTempPath(), $"hakchi-manifest-{Guid.NewGuid():N}.json");
        try
        {
            SyncManifest.Save(manifestPath, SyncManifest.FromPlan(planA, "tok"));
            var loaded = SyncManifest.Load(manifestPath);
            Check("manifiesto roundtrip",
                loaded is not null && loaded.Token == "tok" && loaded.Region == "nes-usa" &&
                loaded.Files.Count == planA.Files.Count &&
                loaded.Files["CLV-H-AAAAA/CLV-H-AAAAA.nes"].Sha256 ==
                    planA.Files.First(f => f.RelativePath == "CLV-H-AAAAA/CLV-H-AAAAA.nes").Sha256);
        }
        finally
        {
            try { File.Delete(manifestPath); } catch { }
        }

        // --- capacidad ---
        SyncEngine.EnsureCapacity(null, 1_000_000_000); // sin df no bloquea
        SyncEngine.EnsureCapacity(10 * 1024 * 1024, 7 * 1024 * 1024); // 7+2 <= 10
        var capacityThrew = false;
        try { SyncEngine.EnsureCapacity(10 * 1024 * 1024, 9 * 1024 * 1024); }
        catch (InvalidOperationException) { capacityThrew = true; }
        Check("capacidad insuficiente lanza", capacityThrew);

        // --- duplicados ---
        var warnings = new List<string>();
        var dupPlan = SyncPlanner.Build("nes-usa", [], [Game("CLV-H-AAAAA", "Uno"), Game("CLV-H-AAAAA", "Dos")],
            SyncFolderMode.None, 30, null, warnings);
        Check("código duplicado se omite", dupPlan.Added == 1 && dupPlan.Files.Count == 2);

        Console.WriteLine();
        Console.WriteLine(_failures == 0 ? "todo OK" : $"{_failures} fallo(s)");
        return _failures == 0 ? 0 : 1;
    }
}
