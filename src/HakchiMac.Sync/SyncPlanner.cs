namespace HakchiMac.Sync;

public sealed record FolderArt(byte[] Big, byte[] Small, byte[] BackBig, byte[] BackSmall);

/// <summary>
/// Construye el plan completo de archivos que debe haber en la carpeta de
/// juegos de la consola, incluyendo originales y carpetas opcionales.
/// </summary>
public static class SyncPlanner
{
    private sealed record GameEntry(string Code, string SortTitle, IReadOnlyList<PlannedFile> Files);

    public static SyncPlan Build(
        string region,
        IReadOnlyList<OriginalDesktop> originals,
        IReadOnlyList<PackagedGame> added,
        SyncFolderMode folders,
        int maxPerFolder,
        FolderArt? art,
        List<string> warnings)
    {
        if (maxPerFolder < 4)
            throw new InvalidOperationException("maxPerFolder debe ser al menos 4");

        var files = new List<PlannedFile>();
        var entries = new List<GameEntry>();
        var seenCodes = new HashSet<string>(StringComparer.Ordinal);

        foreach (var o in originals)
        {
            if (!seenCodes.Add(o.Code))
                continue;
            entries.Add(new GameEntry(
                o.Code,
                o.SortTitle,
                [new PlannedFile($"{o.Code}/{o.Code}.desktop", o.DesktopBytes)]));
        }

        var addedCount = 0;
        foreach (var g in added)
        {
            if (!seenCodes.Add(g.Code))
            {
                warnings.Add($"{g.Title}: código {g.Code} duplicado, se omite");
                continue;
            }

            addedCount++;
            entries.Add(new GameEntry(
                g.Code,
                g.SortTitle,
                g.Files.Select(f => new PlannedFile($"{g.Code}/{f.Name}", f.Bytes)).ToList()));
        }

        entries = entries
            .OrderBy(e => e.SortTitle, StringComparer.OrdinalIgnoreCase)
            .ThenBy(e => e.Code, StringComparer.Ordinal)
            .ToList();

        var count = entries.Count;
        List<GameEntry> rootGames;
        var childPages = new List<List<GameEntry>>();
        var folderCount = 0;

        if (folders == SyncFolderMode.Auto && count > maxPerFolder)
        {
            if (art is null)
                throw new InvalidOperationException("faltan las imágenes de carpeta para Folders=auto");

            var rootCap = maxPerFolder;
            for (var iter = 0; iter < 200; iter++)
            {
                var remaining = Math.Max(0, count - rootCap);
                folderCount = remaining == 0
                    ? 0
                    : (remaining + (maxPerFolder - 2)) / (maxPerFolder - 1);
                var newRootCap = maxPerFolder - folderCount;
                if (newRootCap < 1)
                    throw new InvalidOperationException(
                        $"demasiados juegos ({count}) para páginas de {maxPerFolder} con una sola carpeta");
                if (folderCount == 0)
                {
                    rootCap = count;
                    break;
                }
                if (newRootCap == rootCap)
                    break;
                rootCap = newRootCap;
            }

            while (count > rootCap + folderCount * (maxPerFolder - 1))
            {
                folderCount++;
                rootCap = maxPerFolder - folderCount;
                if (rootCap < 1)
                    throw new InvalidOperationException(
                        $"demasiados juegos ({count}) para páginas de {maxPerFolder}");
            }

            var rootTake = Math.Min(rootCap, count);
            rootGames = entries.Take(rootTake).ToList();
            var rest = entries.Skip(rootTake).ToList();
            var childCap = maxPerFolder - 1;
            for (var i = 0; i < rest.Count; i += childCap)
                childPages.Add(rest.GetRange(i, Math.Min(childCap, rest.Count - i)));
        }
        else
        {
            rootGames = entries;
        }

        // Juegos de la página raíz (directamente en la raíz de games/<region>).
        foreach (var game in rootGames)
            files.AddRange(Prefix(game.Files, ""));

        // Páginas hijas: 001/, 002/, ... con un botón "Volver" (childIndex 000).
        for (var page = 0; page < childPages.Count; page++)
        {
            var menuIndex = page + 1;
            var menuDir = $"{menuIndex:D3}";
            foreach (var game in childPages[page])
                files.AddRange(Prefix(game.Files, menuDir + "/"));

            AddFolderFiles(
                files,
                $"{menuDir}/CLV-S-00000",
                "CLV-S-00000",
                childIndex: 0,
                name: "Volver",
                back: true,
                art!.BackBig,
                art.BackSmall);
        }

        // Carpetas en la raíz que apuntan a cada página hija.
        for (var page = 0; page < childPages.Count; page++)
        {
            var menuIndex = page + 1;
            var code = $"CLV-S-{menuIndex:D5}";
            var name = childPages.Count == 1 ? "Más juegos" : $"Juegos {menuIndex + 1}";
            AddFolderFiles(
                files,
                code,
                code,
                childIndex: menuIndex,
                name: name,
                back: false,
                art!.Big,
                art.Small);
        }

        return new SyncPlan
        {
            Region = region,
            Files = files,
            Warnings = warnings,
            Originals = originals.Select(o => o.Code).Distinct().Count(),
            Added = addedCount,
            FolderPages = childPages.Count
        };
    }

    private static IEnumerable<PlannedFile> Prefix(IEnumerable<PlannedFile> files, string prefix) =>
        files.Select(f => new PlannedFile(prefix + f.RelativePath, f.Bytes));

    private static void AddFolderFiles(
        List<PlannedFile> files,
        string dir,
        string code,
        int childIndex,
        string name,
        bool back,
        byte[] big,
        byte[] small)
    {
        files.Add(new PlannedFile($"{dir}/{code}.desktop",
            DesktopBuilder.Utf8NoBom(DesktopBuilder.Folder(code, childIndex, name, back))));
        files.Add(new PlannedFile($"{dir}/{code}.png", big));
        files.Add(new PlannedFile($"{dir}/{code}_small.png", small));
    }
}
