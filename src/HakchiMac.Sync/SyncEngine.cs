using System.Formats.Tar;
using System.Text;
using System.Text.RegularExpressions;
using HakchiMac.Clovershell;

namespace HakchiMac.Sync;

/// <summary>
/// Sincroniza la biblioteca con la partición de datos de la consola a través
/// de Clovershell (kernel de RAM). La UI de hakchi lee /var/games, que es un
/// bind mount de hakchi/games/&lt;sftype&gt;-&lt;sfregion&gt;.
/// </summary>
public static partial class SyncEngine
{
    private const long CapacityReserveBytes = 2L * 1024 * 1024;

    public static SyncSummary Run(
        CloverClient? client,
        SyncOptions options,
        Action<SyncProgress>? progress = null)
    {
        var report = progress ?? (_ => { });
        var warnings = new List<string>();

        if (options.DryRun)
        {
            var dryRegion = options.RegionOverride ?? "nes-usa";
            var dryPlan = BuildPlan(options, dryRegion, warnings, report);
            report(new SyncProgress("done", 100, "Simulación completada",
                $"{dryPlan.Added} juegos añadidos · {dryPlan.Originals} originales · {dryPlan.FolderPages} carpetas."));
            return new SyncSummary(
                dryRegion, true, dryPlan.Added, dryPlan.Originals, dryPlan.FolderPages,
                0, 0, 0, 0, dryPlan.TotalBytes, warnings, dryPlan);
        }

        if (client is null)
            throw new InvalidOperationException("se requiere la consola en Clovershell (kernel de RAM) para sincronizar");

        var region = options.RegionOverride;
        if (string.IsNullOrWhiteSpace(region))
            region = QueryRegion(client, warnings);

        var plan = BuildPlan(options, region, warnings, report);
        report(new SyncProgress("mount", 10, "Montando partición de datos", "Montando /dev/nandc en " + options.MountPath + "."));

        var qMount = Quote(options.MountPath);
        var mount = ExecuteRetry(client,
            $"mkdir -p {qMount}; if ! test -d {qMount}/hakchi; then mount /dev/nandc {qMount} || exit 9; fi; test -d {qMount}/hakchi",
            15000, attempts: 2);
        if (mount.Code != 0)
            throw new InvalidOperationException(
                $"no se pudo montar /dev/nandc (exit {mount.Code}): {mount.Stderr.Trim()}");

        var storage = $"{options.GameStorageRoot}/{region}";
        var qStorage = Quote(storage);
        var mk = ExecuteRetry(client, $"mkdir -p {qStorage}", 15000);
        if (mk.Code != 0)
            throw new InvalidOperationException($"no se pudo crear {storage}: {mk.Stderr.Trim()}");

        var previous = SyncManifest.Load(options.ManifestPath);
        var token = previous is { Token.Length: > 0 } ? previous.Token : Guid.NewGuid().ToString("N");
        var markerPath = $"{storage}/.hakchi-mac.sync";
        var remoteToken = ExecuteRetry(client, $"cat {Quote(markerPath)} 2>/dev/null || true", 5000)
            .Stdout.Trim();
        var tokenMatches = previous is not null &&
                           string.Equals(remoteToken, previous.Token, StringComparison.Ordinal);

        var diff = SyncDiff.Compute(plan, previous, tokenMatches, options.Prune);

        var available = QueryAvailableBytes(client, options.MountPath);
        EnsureCapacity(available, diff.UploadBytes);

        report(new SyncProgress("plan", 15, "Plan listo",
            $"{plan.Added} juegos · {plan.Originals} originales · {diff.Upload.Count} archivos a subir · {diff.Skipped} sin cambios.",
            [$"{diff.Upload.Count} nuevos/cambiados", $"{Mb(diff.UploadBytes)}"]));

        // 1) Directorios necesarios
        var dirs = CollectDirectories(plan);
        foreach (var batch in ChunkByLength(dirs.Select(d => $"{storage}/{d}"), 500))
        {
            var cmd = "mkdir -p " + string.Join(" ", batch.Select(Quote));
            var r = ExecuteRetry(client, cmd, 15000);
            if (r.Code != 0)
                throw new InvalidOperationException($"mkdir falló: {r.Stderr.Trim()}");
        }

        // 2) Limpieza de juegos/carpetas que ya no están en la selección.
        // Además del manifiesto, se revisa la carpeta remota para migrar layouts
        // antiguos o juegos añadidos por herramientas previas.
        var extraRemove = new List<string>();
        if (options.Prune)
        {
            var desiredTop = plan.Files
                .Select(f => f.RelativePath.Split('/')[0])
                .ToHashSet(StringComparer.Ordinal);
            var listing = ExecuteRetry(client, $"ls -1 {qStorage} 2>/dev/null || true", 10000);
            foreach (var raw in listing.Stdout.Split('\n'))
            {
                var name = raw.Trim();
                if (name.Length == 0) continue;
                if (!RemoteEntryPattern().IsMatch(name)) continue;
                if (!desiredTop.Contains(name)) extraRemove.Add(name);
            }
        }

        var removeDirs = diff.RemoveDirs.Concat(extraRemove)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(d => d, StringComparer.Ordinal)
            .ToList();

        var deleted = 0;
        if (removeDirs.Count > 0 || diff.DeleteFiles.Count > 0)
        {
            report(new SyncProgress("cleanup", 20, "Limpiando juegos quitados",
                $"{removeDirs.Count} directorios y {diff.DeleteFiles.Count} archivos obsoletos."));
        }

        foreach (var dir in removeDirs)
        {
            if (!SafeRelativeDelete().IsMatch(dir)) continue;
            var r = ExecuteRetry(client, $"rm -rf {Quote($"{storage}/{dir}")}", 15000);
            if (r.Code != 0)
                throw new InvalidOperationException($"no se pudo borrar {dir}: {r.Stderr.Trim()}");
            deleted++;
        }

        foreach (var batch in ChunkByLength(diff.DeleteFiles.Select(f => $"{storage}/{f}"), 500))
        {
            var cmd = "rm -f " + string.Join(" ", batch.Select(Quote));
            var r = ExecuteRetry(client, cmd, 15000);
            if (r.Code != 0)
                throw new InvalidOperationException($"no se pudieron borrar archivos obsoletos: {r.Stderr.Trim()}");
            deleted += batch.Count;
        }

        // 3) Subida en tandas (tar por stdin; si falla, archivo por archivo)
        var uploadedBytes = 0L;
        var batches = ChunkUploads(diff.Upload, maxBytes: 3 * 1024 * 1024, maxFiles: 40).ToList();
        for (var i = 0; i < batches.Count; i++)
        {
            var batch = batches[i];
            var batchBytes = batch.Sum(f => f.Size);
            var percent = diff.UploadBytes == 0
                ? 85
                : 25 + 60.0 * Math.Min(1, (uploadedBytes + batchBytes) / (double)diff.UploadBytes);
            report(new SyncProgress("upload", percent, "Subiendo juegos",
                $"Tanda {i + 1}/{batches.Count} · {batch.Count} archivos · {Mb(batchBytes)}",
                [$"{uploadedBytes / 1048576.0:0.0} MB / {diff.UploadBytes / 1048576.0:0.0} MB"]));

            UploadBatch(client, storage, batch, options.WorkDir, i);
            uploadedBytes += batchBytes;
        }

        // 4) Marca de sincronización (permite sync incremental seguro)
        var markerBytes = Encoding.UTF8.GetBytes(token);
        var markerResult = ExecuteRetry(client, $"cat > {Quote(markerPath)}", 15000,
            () => new MemoryStream(markerBytes, writable: false));
        if (markerResult.Code != 0)
            throw new InvalidOperationException($"no se pudo escribir la marca de sync: {markerResult.Stderr.Trim()}");

        report(new SyncProgress("sync", 93, "Guardando cambios", "sync + desmontando la partición de datos."));
        var umount = ExecuteRetry(client, $"sync; umount {qMount}; sync", 30000,
            attempts: 3, retryNonZero: true);
        if (umount.Code != 0)
            throw new InvalidOperationException($"no se pudo desmontar {options.MountPath}: {umount.Stderr.Trim()}");

        SyncManifest.Save(options.ManifestPath, SyncManifest.FromPlan(plan, token));

        if (options.Reboot)
        {
            report(new SyncProgress("reboot", 98, "Reiniciando consola", "La consola volverá al hakchi instalado."));
            try
            {
                client.Execute("reboot -f", null, null, null, 5000, waitForResult: false);
            }
            catch (Exception ex)
            {
                warnings.Add("no se pudo reiniciar automáticamente: " + ex.Message);
            }
        }

        report(new SyncProgress("done", 100, "Juegos sincronizados",
            $"{plan.Added} añadidos · {plan.Originals} originales · {diff.Upload.Count} archivos subidos · {deleted} eliminados."));

        return new SyncSummary(
            region, false, plan.Added, plan.Originals, plan.FolderPages,
            diff.Upload.Count, diff.Skipped, deleted, diff.UploadBytes, plan.TotalBytes,
            warnings, plan);
    }

    /// <summary>Lanza si los bytes a subir no caben dejando una reserva de seguridad.</summary>
    public static void EnsureCapacity(long? availableBytes, long uploadBytes)
    {
        if (availableBytes is not null && uploadBytes + CapacityReserveBytes > availableBytes.Value)
        {
            var free = Math.Max(0, availableBytes.Value - CapacityReserveBytes);
            throw new InvalidOperationException(
                $"espacio insuficiente en la consola: se necesitan {Mb(uploadBytes)} y hay {Mb(free)} libres");
        }
    }

    // ---- plan local -----------------------------------------------------

    private static SyncPlan BuildPlan(
        SyncOptions options,
        string region,
        List<string> warnings,
        Action<SyncProgress> report)
    {
        report(new SyncProgress("plan", 2, "Preparando juegos", "Leyendo selección y juegos originales."));

        var tarPath = options.OriginalsTarPath ?? OriginalsBundle.FindDefaultPath()
            ?? throw new InvalidOperationException(
                "no se encontró vendor/originals.tar (o payloads/originals.tar en la app)");
        var bundle = OriginalsBundle.Load(tarPath);
        var (originals, folderUsed) = bundle.GetForRegion(region);
        if (originals.Count == 0)
            throw new InvalidOperationException($"no hay .desktop originales para la región {region} en {tarPath}");
        if (!string.Equals(folderUsed, region, StringComparison.Ordinal))
            warnings.Add($"sin originales propios para {region}; se usan los de {folderUsed}");

        var packaged = new List<PackagedGame>();
        if (!options.OnlyOriginals)
        {
            var ids = options.SelectedIds ?? SyncCatalog.LoadSelection(options.SelectionPath);
            var inputs = SyncCatalog.Resolve(options.LibraryRoot, ids, warnings);
            var index = 0;
            foreach (var input in inputs)
            {
                index++;
                report(new SyncProgress("packaging", 3 + 6.0 * index / Math.Max(1, inputs.Count),
                    "Empaquetando juegos", $"{input.Title} ({index}/{inputs.Count})"));
                var game = GamePackager.Build(input, warnings, options.WorkDir);
                if (game is not null) packaged.Add(game);
            }
        }

        FolderArt? art = null;
        if (options.Folders == SyncFolderMode.Auto)
        {
            var artDir = Path.Combine(options.WorkDir, "folder-art");
            if (!bundle.Images.TryGetValue("folder_images/folder.png", out var folderPng) ||
                !bundle.Images.TryGetValue("folder_images/folder_back.png", out var backPng))
            {
                throw new InvalidOperationException("originals.tar no contiene las imágenes de carpeta");
            }

            art = new FolderArt(
                GamePackager.ResizePng(folderPng, 228, artDir, "folder_big"),
                GamePackager.ResizePng(folderPng, 40, artDir, "folder_small"),
                GamePackager.ResizePng(backPng, 228, artDir, "back_big"),
                GamePackager.ResizePng(backPng, 40, artDir, "back_small"));
        }

        report(new SyncProgress("plan", 9, "Generando menú", "Calculando páginas, carpetas y archivos."));
        return SyncPlanner.Build(region, originals, packaged, options.Folders, options.MaxPerFolder, art, warnings);
    }

    // ---- consola --------------------------------------------------------

    private static string QueryRegion(CloverClient client, List<string> warnings)
    {
        try
        {
            var r = ExecuteRetry(client, "hakchi eval 'echo \"$sftype-$sfregion\"'", 10000);
            foreach (var raw in r.Stdout.Split('\n').Reverse())
            {
                var line = raw.Trim();
                if (RegionPattern().IsMatch(line)) return line;
            }
        }
        catch
        {
            // sigue con la lectura directa de /newroot/etc/clover
        }

        try
        {
            var board = ExecuteRetry(client, "cat /newroot/etc/clover/boardtype 2>/dev/null", 5000)
                .Stdout.Trim();
            var region = ExecuteRetry(client, "cat /newroot/etc/clover/REGION 2>/dev/null", 5000)
                .Stdout.Trim();
            var issue = ExecuteRetry(client,
                "grep -qF dp-hvcj /newroot/etc/issue 2>/dev/null && echo hvcj || true", 5000)
                .Stdout.Trim();

            if (board.Length > 0 || region.Length > 0)
            {
                var sftype = board == "dp-shvc" ? "snes" : issue.Contains("hvcj", StringComparison.Ordinal) ? "hvcj" : "nes";
                var sfregion = region switch
                {
                    "JPN" => "jpn",
                    "EUR" => "eur",
                    _ => "usa"
                };
                return $"{sftype}-{sfregion}";
            }
        }
        catch
        {
            // sigue al fallback
        }

        warnings.Add("no se pudo detectar la región de la consola; usando nes-usa");
        return "nes-usa";
    }

    private static long? QueryAvailableBytes(CloverClient client, string mount)
    {
        try
        {
            var r = ExecuteRetry(client, $"df -k {Quote(mount)}", 10000);
            var lines = r.Stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            for (var i = lines.Length - 1; i >= 0; i--)
            {
                var parts = Whitespace().Split(lines[i]);
                if (parts.Length >= 5 && long.TryParse(parts[3], out var kb))
                    return kb * 1024;
            }
        }
        catch
        {
            // sin df no bloqueamos el sync
        }
        return null;
    }

    private static void UploadBatch(
        CloverClient client,
        string storage,
        IReadOnlyList<PlannedFile> batch,
        string workDir,
        int batchIndex)
    {
        Directory.CreateDirectory(workDir);
        var tarPath = Path.Combine(workDir, $"upload-{batchIndex}.tar");
        CreateTar(tarPath, batch);

        try
        {
            try
            {
                var result = ExecuteRetry(client, $"tar -x -C {Quote(storage)}", 0,
                    () => File.OpenRead(tarPath), attempts: 2);
                if (result.Code == 0) return;
            }
            catch (CloverException)
            {
                // cae al fallback archivo por archivo
            }
        }
        finally
        {
            try { File.Delete(tarPath); } catch { }
        }

        // Fallback validado en la consola: un `cat > archivo` por archivo.
        foreach (var file in batch)
        {
            var remote = $"{storage}/{file.RelativePath}";
            var result = ExecuteRetry(client, $"cat > {Quote(remote)}", 0,
                () => new MemoryStream(file.Bytes, writable: false));
            if (result.Code != 0)
                throw new InvalidOperationException(
                    $"falló la subida de {file.RelativePath} (exit {result.Code}): {result.Stderr.Trim()}");
        }
    }

    private static void CreateTar(string path, IReadOnlyList<PlannedFile> files)
    {
        using var fs = File.Create(path);
        using var writer = new TarWriter(fs, TarEntryFormat.Ustar, leaveOpen: false);
        foreach (var file in files)
        {
            var entry = new UstarTarEntry(TarEntryType.RegularFile, file.RelativePath)
            {
                DataStream = new MemoryStream(file.Bytes, writable: false),
                Mode = UnixFileMode.UserRead | UnixFileMode.UserWrite |
                       UnixFileMode.GroupRead | UnixFileMode.OtherRead,
                ModificationTime = DateTimeOffset.UtcNow
            };
            writer.WriteEntry(entry);
        }
    }

    /// <summary>
    /// Ejecuta un comando con reintentos y backoff ante errores transitorios
    /// de USB/Clover; si retryNonZero, también reintenta códigos de salida != 0.
    /// </summary>
    private static (int Code, string Stdout, string Stderr) ExecuteRetry(
        CloverClient client,
        string command,
        int timeoutMs,
        Func<Stream?>? stdinFactory = null,
        int attempts = 3,
        bool retryNonZero = false)
    {
        Exception? lastError = null;
        (int Code, string Stdout, string Stderr) lastResult = default;

        for (var i = 0; i < attempts; i++)
        {
            try
            {
                using var stdin = stdinFactory?.Invoke();
                lastResult = Execute(client, command, stdin, timeoutMs);
                if (!retryNonZero || lastResult.Code == 0)
                    return lastResult;
                lastError = new InvalidOperationException(
                    $"exit {lastResult.Code}: {lastResult.Stderr.Trim()}");
            }
            catch (CloverException ex)
            {
                lastError = ex;
            }

            if (i < attempts - 1)
                Thread.Sleep(250 * (i + 1));
        }

        if (lastError is CloverException clover)
            throw clover;
        return lastResult;
    }

    private static (int Code, string Stdout, string Stderr) Execute(
        CloverClient client,
        string command,
        Stream? stdin,
        int timeoutMs)
    {
        using var stdout = new MemoryStream();
        using var stderr = new MemoryStream();
        var code = client.Execute(command, stdin, stdout, stderr, timeoutMs);
        return (code,
            Encoding.UTF8.GetString(stdout.ToArray()),
            Encoding.UTF8.GetString(stderr.ToArray()));
    }

    // ---- helpers --------------------------------------------------------

    private static HashSet<string> CollectDirectories(SyncPlan plan)
    {
        var dirs = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in plan.Files)
        {
            var parts = file.RelativePath.Split('/');
            for (var i = 1; i < parts.Length; i++)
                dirs.Add(string.Join("/", parts.Take(i)));
        }

        return dirs
            .OrderBy(d => d.Count(c => c == '/'))
            .ThenBy(d => d, StringComparer.Ordinal)
            .ToHashSet(StringComparer.Ordinal);
    }

    private static IEnumerable<List<T>> ChunkByLength<T>(IEnumerable<T> items, int maxCommandLength)
        where T : class
    {
        var current = new List<T>();
        var length = 0;
        foreach (var item in items)
        {
            var text = item is string s ? Quote(s) : item.ToString() ?? "";
            if (current.Count > 0 && length + text.Length + 1 > maxCommandLength)
            {
                yield return current;
                current = new List<T>();
                length = 0;
            }
            current.Add(item);
            length += text.Length + 1;
        }
        if (current.Count > 0) yield return current;
    }

    private static IEnumerable<List<PlannedFile>> ChunkUploads(
        IReadOnlyList<PlannedFile> files,
        long maxBytes,
        int maxFiles)
    {
        var current = new List<PlannedFile>();
        long bytes = 0;
        foreach (var file in files)
        {
            if (current.Count > 0 && (current.Count >= maxFiles || bytes + file.Size > maxBytes))
            {
                yield return current;
                current = new List<PlannedFile>();
                bytes = 0;
            }
            current.Add(file);
            bytes += file.Size;
        }
        if (current.Count > 0) yield return current;
    }

    private static string Quote(string value) => "'" + value.Replace("'", "'\\''") + "'";

    private static string Mb(long bytes) => $"{bytes / 1048576.0:0.0} MB";

    [GeneratedRegex(@"^(nes|snes|hvcj|md)-[a-z]+$")]
    private static partial Regex RegionPattern();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    [GeneratedRegex(@"^([A-Za-z0-9._-]+/)*[A-Za-z0-9._-]+$")]
    private static partial Regex SafeRelativeDelete();

    [GeneratedRegex(@"^(CLV-[A-Za-z0-9-]+|\d{3})$")]
    private static partial Regex RemoteEntryPattern();
}
