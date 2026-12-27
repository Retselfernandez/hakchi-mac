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
