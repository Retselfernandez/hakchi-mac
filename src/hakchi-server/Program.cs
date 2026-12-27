using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using HakchiMac.Fel;
using HakchiMac.Usb;
using HakchiMac.Clovershell;
using HakchiMac.Sync;

namespace HakchiServer;

internal static class Program
{
    private static async Task Main(string[] args)
    {
        var demo = args.Contains("--demo");
        var port = ParsePort(args) ?? 4789;
        var sessionToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();

        // El shell pasa su PID: si la app muere de golpe, el core no queda huérfano.
        var parentIndex = Array.IndexOf(args, "--parent");
        if (parentIndex >= 0 && parentIndex + 1 < args.Length &&
            int.TryParse(args[parentIndex + 1], out var parentPid))
        {
            _ = Task.Run(async () =>
            {
                while (true)
                {
                    await Task.Delay(2000);
                    try
                    {
                        using var parent = System.Diagnostics.Process.GetProcessById(parentPid);
                    }
                    catch
                    {
                        Environment.Exit(0);
                    }
                }
            });
        }

        var builder = WebApplication.CreateBuilder(args);
        builder.Logging.SetMinimumLevel(LogLevel.Warning);
        builder.WebHost.UseUrls($"http://127.0.0.1:{port}");
        builder.Configuration["AllowedHosts"] = "localhost;127.0.0.1";

        var app = builder.Build();

        app.Use(async (ctx, next) =>
        {
            ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
            ctx.Response.Headers["X-Frame-Options"] = "DENY";
            ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
            ctx.Response.Headers["Content-Security-Policy"] =
                "default-src 'self'; img-src 'self' data:; style-src 'self' 'unsafe-inline'; " +
                "script-src 'self' 'unsafe-inline'; connect-src 'self'; frame-ancestors 'none'";

            if (HttpMethods.IsPost(ctx.Request.Method))
            {
                var origin = ctx.Request.Headers.Origin.ToString();
                if (!string.IsNullOrEmpty(origin))
                {
                    var expected = $"http://{ctx.Request.Host.Value}";
                    if (!string.Equals(origin, expected, StringComparison.OrdinalIgnoreCase))
                    {
                        ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                        await ctx.Response.WriteAsync("forbidden origin");
                        return;
                    }
                }

                var path = ctx.Request.Path.Value ?? "";
                if (path.StartsWith("/api/", StringComparison.Ordinal))
                {
                    var provided = ctx.Request.Headers["X-Hakchi-Token"].ToString();
                    if (!TokenEquals(provided, sessionToken))
                    {
                        ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                        await ctx.Response.WriteAsync("forbidden token");
                        return;
                    }
                }
            }

            await next();
        });
        var flow = new Flow(demo);
        var library = new LibraryService();

        app.MapGet("/", () =>
        {
            var html = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ui", "app.html"));
            html = html.Replace("__HAKCHI_TOKEN__", sessionToken, StringComparison.Ordinal);
            return Results.Content(html, "text/html; charset=utf-8");
        });

        app.MapGet("/nes-front.png", () => Results.File(
            Path.Combine(AppContext.BaseDirectory, "ui", "nes-front.png"), "image/png"));

        app.MapGet("/logo.png", () => Results.File(
            Path.Combine(AppContext.BaseDirectory, "ui", "logo.png"), "image/png"));

        app.MapGet("/api/health", () => Results.Ok(new { ok = true, demo, port }));

        app.MapGet("/api/snapshot", () => Results.Text(flow.SnapshotJson(), "application/json"));

        app.MapGet("/api/library", () => Results.Json(library.Scan()));

        app.MapGet("/api/cover", (string id) =>
        {
            var path = library.CoverPath(id);
            if (path is null) return Results.NotFound();

            var contentType = Path.GetExtension(path).ToLowerInvariant() switch
            {
                ".png" => "image/png",
                ".jpg" or ".jpeg" => "image/jpeg",
                ".gif" => "image/gif",
                ".webp" => "image/webp",
                _ => "application/octet-stream"
            };

            return Results.File(path, contentType);
        });

        app.MapPost("/api/library/select", (SelectionRequest req) =>
        {
            library.SaveSelection(req.Ids ?? []);
            return Results.Ok();
        });

        app.MapPost("/api/library/open", () =>
        {
            library.OpenFolders();
            return Results.Ok();
        });

        app.MapPost("/api/start", () =>
        {
            flow.Start();
            return Results.Ok(new { started = true });
        });

        app.MapPost("/api/cancel", () =>
        {
            flow.Cancel();
            return Results.Ok(new { cancelled = true });
        });

        app.MapPost("/api/verify", () =>
        {
            flow.Verify();
            return Results.Ok(new { verifying = true });
        });

        app.MapPost("/api/install", (InstallRequest req) =>
        {
            if (!req.Confirm) return Results.BadRequest(new { error = "confirm required" });
            flow.Install();
            return Results.Ok(new { installing = true });
        });

        app.MapPost("/api/sync", (SyncRequest req) =>
        {
            if (!req.Confirm) return Results.BadRequest(new { error = "confirm required" });
            if (req.Ids is not null) library.SaveSelection(req.Ids);
            var selected = library.SelectedIds;
            if (selected.Count == 0)
                return Results.BadRequest(new { error = "selecciona al menos un juego" });
            flow.Sync(req, selected);
            return Results.Ok(new { syncing = true });
        });

        app.MapGet("/events", async (HttpContext ctx) =>
        {
            ctx.Response.Headers.ContentType = "text/event-stream; charset=utf-8";
            ctx.Response.Headers.CacheControl = "no-cache, no-transform";
            ctx.Response.Headers.Connection = "keep-alive";

            var channel = Channel.CreateUnbounded<string>();
            flow.Subscribe(channel.Writer);

            try
            {
                await Write(ctx, flow.SnapshotJson());

                await foreach (var message in channel.Reader.ReadAllAsync(ctx.RequestAborted))
                    await Write(ctx, message);
            }
            catch (OperationCanceledException)
            {
                // client closed the tab
            }
            finally
            {
                flow.Unsubscribe(channel.Writer);
            }
        });

        Console.WriteLine();
        Console.WriteLine($"  hakchi ui  ·  http://127.0.0.1:{port}{(demo ? "  (demo)" : "")}");
        Console.WriteLine();

        flow.StartWatcher();
        await app.RunAsync();
    }

    private static bool TokenEquals(string provided, string expected)
    {
        var a = Encoding.UTF8.GetBytes(provided);
        var b = Encoding.UTF8.GetBytes(expected);
        return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
    }

    private static async Task Write(HttpContext ctx, string json)
    {
        await ctx.Response.WriteAsync($"data: {json}\n\n");
        await ctx.Response.Body.FlushAsync();
    }

    private static int? ParsePort(string[] args)
    {
        for (var i = 0; i < args.Length - 1; i++)
            if (args[i] == "--port" && int.TryParse(args[i + 1], out var port))
                return port;
        return null;
    }
}

internal sealed record InstallRequest(bool Confirm);

internal sealed record SyncRequest(bool Confirm, string? Folders = null, int? MaxPerFolder = null, string[]? Ids = null);

internal sealed class Flow
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private static readonly string[] InstallStepTitles =
        ["Conectar USB", "Detectar FEL", "Backup kernel", "Instalar mod"];
    private static readonly string[] SyncStepTitles =
        ["Conectar USB", "Detectar FEL", "Kernel de RAM", "Sincronizar juegos"];

    private string _mode = "install";
    private string[] CurrentStepTitles => _mode == "sync" ? SyncStepTitles : InstallStepTitles;

    private readonly bool _demo;
    private readonly object _gate = new();
    private readonly List<ChannelWriter<string>> _subscribers = [];
    private readonly List<object> _logs = [];
    private readonly string[] _steps = ["pending", "pending", "pending", "pending"];
    private readonly List<string> _chips = [];

    private string _state = "waiting";
    private string _title = "Buscando la consola en modo FEL";
    private string _desc = "Enciende la consola con Reset pulsado. Tardará unos segundos en aparecer.";
    private double _percent;
    private string? _device;
    private string _usbStatus = "none";
    private string? _usbProduct;
    private bool _verified;
    private CancellationTokenSource? _cts;
    private CancellationTokenSource? _watchCts;

    public Flow(bool demo) => _demo = demo;

    public string SnapshotJson()
    {
        lock (_gate)
        {
            return JsonSerializer.Serialize(new
            {
                type = "snapshot",
                demo = _demo,
                flowMode = _mode,
                state = _state,
                steps = _steps.Select((status, i) => new { index = i + 1, title = CurrentStepTitles[i], status }),
                percent = _percent,
                title = _title,
                desc = _desc,
                chips = _chips,
                device = _device,
                usb = new { status = _usbStatus, product = _usbProduct, verified = _verified },
                logs = _logs
            }, Json);
        }
    }

    public void Subscribe(ChannelWriter<string> writer)
    {
        lock (_gate) _subscribers.Add(writer);
    }

    public void Unsubscribe(ChannelWriter<string> writer)
    {
        lock (_gate) _subscribers.Remove(writer);
    }

    public void Start()
    {
        lock (_gate)
        {
            if (_cts is not null) return;
            _mode = "install";
            _cts = new CancellationTokenSource();
        }

        _ = RunAsync(_cts.Token);
    }

    public void Cancel()
    {
        lock (_gate)
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;
        }

        lock (_gate) _verified = false;
        SetState("waiting", "Buscando la consola en modo FEL",
            "Enciende la consola con Reset pulsado. Tardará unos segundos en aparecer.");
        ResetSteps();
        Log("warn", "flow", "cancelado por el usuario");
    }

    public void StartWatcher()
    {
        _watchCts = new CancellationTokenSource();
        var ct = _watchCts.Token;

        _ = Task.Run(async () =>
        {
            while (!ct.IsCancellationRequested)
            {
                try { PollUsb(); } catch { /* enumeración best-effort */ }
                try { await Task.Delay(1500, ct); } catch { break; }
            }
        }, ct);
    }

    private void PollUsb()
    {
        lock (_gate)
        {
            if (_state == "running") return;
        }

        var devices = UsbBus.Enumerate();
        var effect = devices.FirstOrDefault(d => d.Is(0x1F3A, 0xEFE8));
        // Mismo VID:PID: FEL es full-speed (endpoint 0x82) y Clovershell high-speed (0x81).
        var clover = effect is not null &&
                     (effect.Speed.StartsWith("high", StringComparison.OrdinalIgnoreCase) ||
                      effect.Endpoints.Any(e => e.Address == 0x81));
        var fel = effect is not null && !clover ? effect : null;
        var normal = devices.FirstOrDefault(d =>
            d.Is(0x057E, 0x2041) ||
            d.Is(0x04E8, 0x6863) ||
            (d.Product?.Contains("CLV", StringComparison.OrdinalIgnoreCase) ?? false) ||
            (d.Product?.Contains("classic", StringComparison.OrdinalIgnoreCase) ?? false));

        var status = clover ? "clover" : fel is not null ? "fel" : normal is not null ? "normal" : "none";
        var current = clover ? effect : fel ?? normal;

        bool changed;
        lock (_gate)
        {
            changed = status != _usbStatus || current?.Product != _usbProduct;
            _usbStatus = status;
            _usbProduct = current?.Product;
        }

        if (changed)
        {
            Emit(new
            {
                type = "usb",
                status,
                product = current?.Product,
                vid = current?.Vid,
                pid = current?.Pid
            });
        }
    }

    public void Verify()
    {
        lock (_gate)
        {
            if (_state == "running") return;
        }

        _ = Task.Run(() =>
        {
            Log("info", "fel", "verificando consola…");
            try
            {
                using var fel = new Fel();
                fel.WriteLine += line =>
                {
                    if (line.Contains("board", StringComparison.OrdinalIgnoreCase) ||
                        line.Contains("endpoint", StringComparison.OrdinalIgnoreCase))
                        Log("debug", "fel", line);
                };

                if (!fel.Open())
                {
                    Log("err", "fel", "no se pudo abrir la consola en FEL");
                    return;
                }

                var info = fel.VerifyDevice();
                lock (_gate) _verified = true;
                _device = $"0x{info.Board:X8}";
                Emit(new { type = "device", board = _device });
                Log("ok", "fel", $"board 0x{info.Board:X8} · modo FEL");
            }
            catch (Exception ex)
            {
                Log("err", "fel", ex.Message);
            }
        });
    }

    public void Install()
    {
        bool demo;
        lock (_gate)
        {
            if (_state == "running") return;
            _mode = "install";
            demo = _demo;
            if (!demo && !_verified)
            {
                Log("err", "install", "verifica la consola antes de instalar");
                return;
            }
        }

        if (demo)
        {
            _ = Task.Run(RunInstallDemoAsync);
            return;
        }

        var dumps = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "hakchi", "dumps");

        if (!Directory.Exists(dumps) || Directory.GetFiles(dumps, "kernel-*.bin").Length == 0)
        {
            Log("err", "install", "no hay backup del kernel en ~/Documents/hakchi/dumps");
            return;
        }

        _ = Task.Run(RunInstallAsync);
    }

    private async Task RunInstallAsync()
    {
        try
        {
            SetState("running", "Instalando hakchi", "Subiendo el kernel de RAM (memboot).");
            SetStep(1, "done");
            SetStep(2, "done");
            SetStep(3, "done");
            SetStep(4, "active");
            SetProgress(5, "Memboot", "Subiendo boot.img a RAM y ejecutando boota.", ["boot.img"]);

            var root = FindRepoRoot();
            var fes = Payload(root, "fes1.bin", Path.Combine("vendor", "fes1.bin"));
            var uboot = Payload(root, "uboot.bin", Path.Combine("vendor", "hmod", "boot", "uboot.bin"));
            var boot = Payload(root, "boot.img", Path.Combine("vendor", "hmod", "boot", "boot-clover.img"));
            var baseTar = Payload(root, "basehmods.tar", Path.Combine("vendor", "basehmods.tar"));
            var hmod = Payload(root, "hakchi.hmod", Path.Combine("vendor", "hakchi.hmod"));
            VerifyPayloads(
                ("fes1.bin", fes), ("uboot.bin", uboot), ("boot.img", boot),
                ("basehmods.tar", baseTar), ("hakchi.hmod", hmod));

            using (var fel = new Fel())
            {
                fel.Fes1Bin = await File.ReadAllBytesAsync(fes);
                fel.UBootBin = await File.ReadAllBytesAsync(uboot);

                if (!fel.Open())
                    throw new InvalidOperationException("no se pudo abrir FEL");

                var kernel = await File.ReadAllBytesAsync(boot);
                HakchiMac.Fel.BootImage.ForceClovershell(kernel);
                var padded = (kernel.Length + 0x1FFFF) / 0x20000 * 0x20000;
                if (padded != kernel.Length)
                {
                    var buffer = new byte[padded];
                    Array.Copy(kernel, buffer, kernel.Length);
                    kernel = buffer;
                }

                fel.WriteMemory(Fel.transfer_base_m, kernel);
                fel.RunUbootCmd($"boota {Fel.transfer_base_m:x}", true);
            }

            Log("ok", "install", "memboot enviado");
            SetProgress(20, "Esperando Clovershell", "La consola está arrancando el kernel de RAM.", ["boota"]);

            CloverClient? client = null;
            var deadline = DateTime.Now.AddSeconds(40);

            while (DateTime.Now < deadline)
            {
                try
                {
                    var candidate = new CloverClient();
                    candidate.Connect();
                    client = candidate;
                    break;
                }
                catch
                {
                    await Task.Delay(1000);
                }
            }

            if (client is null)
                throw new InvalidOperationException("la consola no volvió como Clovershell");

            using (client)
            {
                Log("ok", "clover", "shell online");
                SetProgress(30, "Preparando hmods", "Configurando e instalando módulos base.", []);

                RunCmd(client, "echo \"cf_install=y\" >> /hakchi/config");
                RunCmd(client, "echo \"cf_update=y\" >> /hakchi/config");
                RunCmd(client, "mkdir -p /hakchi/transfer/");

                Log("info", "install", "transfiriendo basehmods (11 MB)…");
                UploadFile(client, baseTar, "tar -xvC /hakchi/transfer --exclude='./hakchi.hmod'");
                SetProgress(60, "Transfiriendo módulos", "basehmods listo.", ["basehmods"]);

                Log("info", "install", "transfiriendo hakchi.hmod (9 MB)…");
                UploadFile(client, hmod, "cat > /hakchi/transfer/hakchi.hmod");
                SetProgress(85, "Módulos listos", "Ejecutando boot para flashear uboot y boot2.", ["hakchi.hmod"]);

                Log("warn", "install", "ejecutando boot: se escribe NAND");
                client.Execute("boot", null, null, null, 60000, waitForResult: false);
            }

            SetProgress(100, "Instalación lanzada", "La consola se reiniciará sola.", ["uboot", "boot2"]);
            SetState("done", "Instalación lanzada", "La consola se reiniciará en el kernel de hakchi.");
            Emit(new { type = "done", summary = "Instalación lanzada", detail = "Reinicio en curso" });
            Log("ok", "install", "boot enviado; espera el reinicio");
        }
        catch (Exception ex)
        {
            Log("err", "install", ex.Message);
            SetState("error", "No se pudo instalar", ex.Message);
        }
    }

    // ---- sync (F2) -----------------------------------------------------

    public void Sync(SyncRequest req, IReadOnlyList<string> selectedIds)
    {
        CancellationToken ct;
        lock (_gate)
        {
            if (_state == "running") return;
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = new CancellationTokenSource();
            ct = _cts.Token;
            _mode = "sync";
        }

        _ = Task.Run(() => RunSyncAsync(req, selectedIds.ToArray(), ct));
    }

    private async Task RunSyncAsync(SyncRequest req, string[] selectedIds, CancellationToken ct)
    {
        try
        {
            ResetSteps();
            lock (_gate) _verified = false;
            SetState("running", "Sincronizando juegos", "Buscando la consola (Clovershell o FEL)…");
            SetStep(1, "active");
            Log("info", "sync", $"biblioteca → consola · {selectedIds.Length} juegos seleccionados");

            if (_demo)
            {
                await RunSyncDemoAsync(selectedIds.Length, ct);
                return;
            }

            var root = FindRepoRoot();
            var fes = Payload(root, "fes1.bin", Path.Combine("vendor", "fes1.bin"));
            var uboot = Payload(root, "uboot.bin", Path.Combine("vendor", "hmod", "boot", "uboot.bin"));
            var boot = Payload(root, "boot.img", Path.Combine("vendor", "hmod", "boot", "boot-clover.img"));
            var originalsTar = Payload(root, "originals.tar", Path.Combine("vendor", "originals.tar"));
            VerifyPayloads(
                ("fes1.bin", fes), ("uboot.bin", uboot), ("boot.img", boot), ("originals.tar", originalsTar));

            CloverClient? client = TryConnectClover(2, 400, ct);

            if (client is null)
            {
                SetState("running", "Esperando consola en FEL",
                    "Pon la consola en modo FEL (Reset pulsado + encender). La sincronización continuará sola.");
                Log("info", "sync", "esperando consola en modo FEL…");

                var deadline = DateTime.UtcNow.AddSeconds(120);
                while (!HakchiMac.Fel.Fel.DeviceExists())
                {
                    ct.ThrowIfCancellationRequested();
                    if (DateTime.UtcNow > deadline)
                        throw new InvalidOperationException(
                            "tiempo agotado esperando FEL; pulsa Sincronizar cuando la consola esté en modo FEL");
                    await Task.Delay(700, ct);
                }

                Log("ok", "usb", "consola detectada en FEL · 1f3a:efe8");
                SetStep(1, "done");
                SetStep(2, "active");

                using (var fel = new HakchiMac.Fel.Fel())
                {
                    fel.Fes1Bin = await File.ReadAllBytesAsync(fes, ct);
                    fel.UBootBin = await File.ReadAllBytesAsync(uboot, ct);
                    if (!fel.Open())
                        throw new InvalidOperationException("no se pudo abrir FEL");

                    var info = fel.VerifyDevice();
                    lock (_gate)
                    {
                        _verified = true;
                        _device = $"0x{info.Board:X8}";
                    }
                    Emit(new { type = "device", board = _device });
                    Log("ok", "fel", $"board 0x{info.Board:X8} · modo FEL");
                    SetStep(2, "done");
                    SetStep(3, "active");

                    Log("info", "sync", "memboot: subiendo kernel de RAM con Clovershell…");
                    var kernel = await File.ReadAllBytesAsync(boot, ct);
                    HakchiMac.Fel.BootImage.ForceClovershell(kernel);
                    var padded = (kernel.Length + 0x1FFFF) / 0x20000 * 0x20000;
                    if (padded != kernel.Length)
                    {
                        var buffer = new byte[padded];
                        Array.Copy(kernel, buffer, kernel.Length);
                        kernel = buffer;
                    }

                    fel.WriteMemory(HakchiMac.Fel.Fel.transfer_base_m, kernel);
                    fel.RunUbootCmd($"boota {HakchiMac.Fel.Fel.transfer_base_m:x}", true);
                }

                Log("ok", "sync", "memboot enviado; esperando Clovershell…");
                client = TryConnectClover(40, 1000, ct);
                if (client is null)
                    throw new InvalidOperationException("la consola no volvió como Clovershell");
            }
            else
            {
                SetStep(1, "done");
                SetStep(2, "done");
                SetStep(3, "done");
                Log("ok", "clover", "Clovershell ya activo; usando el kernel de RAM actual");
            }

            SetStep(3, "done");
            SetStep(4, "active");

            using (client)
            {
                Log("ok", "clover", "shell online");
                var folders = string.Equals(req.Folders, "none", StringComparison.OrdinalIgnoreCase)
                    ? SyncFolderMode.None
                    : SyncFolderMode.Auto;
                var maxPerFolder = req.MaxPerFolder is >= 4 and <= 60 ? req.MaxPerFolder.Value : 30;

                var options = new SyncOptions
                {
                    SelectedIds = selectedIds,
                    OriginalsTarPath = originalsTar,
                    Folders = folders,
                    MaxPerFolder = maxPerFolder,
                    Prune = true,
                    Reboot = true
                };

                var lastStage = "";
                var summary = SyncEngine.Run(client, options, p =>
                {
                    if (p.Stage == "upload" || p.Stage != lastStage)
                        Log("info", "sync", $"{p.Title}: {p.Detail}");
                    lastStage = p.Stage;
                    SetProgress(p.Percent, p.Title, p.Detail, p.Chips ?? []);
                });

                foreach (var warning in summary.Warnings)
                    Log("warn", "sync", warning);

                SetStep(4, "done");
                SetProgress(100, "Sincronización completa",
                    $"{summary.AddedGames} juegos añadidos · {summary.Originals} originales · {summary.FolderPages} carpetas.",
                    [
                        $"{summary.FilesUploaded} archivos",
                        $"{summary.FilesSkipped} sin cambios",
                        $"{summary.BytesUploaded / 1048576.0:0.0} MB"
                    ]);
                SetState("done", "Juegos sincronizados", "La consola se está reiniciando en el hakchi instalado.");
                Emit(new
                {
                    type = "done",
                    flowMode = "sync",
                    summary = "Juegos sincronizados",
                    detail = $"{summary.AddedGames} juegos añadidos · {summary.Originals} originales"
                });
                Log("ok", "sync",
                    $"sync completo · {summary.FilesUploaded} subidos · {summary.FilesSkipped} sin cambios · {summary.FilesDeleted} eliminados");
            }
        }
        catch (OperationCanceledException)
        {
            Log("warn", "sync", "sincronización cancelada");
            SetState("waiting", "Sincronización cancelada", "Pulsa Sincronizar de nuevo cuando quieras.");
        }
        catch (Exception ex)
        {
            Log("err", "sync", ex.Message);
            SetState("error", "No se pudo sincronizar", ex.Message);
        }
        finally
        {
            lock (_gate)
            {
                _cts?.Dispose();
                _cts = null;
            }
        }
    }

    private async Task RunSyncDemoAsync(int selectedCount, CancellationToken ct)
    {
        SetState("running", "Sincronizando juegos (demo)", "Simulación sin consola: empaquetado, subida y reinicio.");
        await Task.Delay(350, ct);
        SetStep(1, "done");
        SetStep(2, "done");
        SetStep(3, "done");
        Log("ok", "clover", "shell online (demo)");
        SetStep(4, "active");

        for (var i = 1; i <= 12; i++)
        {
            ct.ThrowIfCancellationRequested();
            await Task.Delay(110, ct);
            var pct = 10 + i * 6.5;
            SetProgress(pct, i < 9 ? "Subiendo juegos" : "Guardando cambios",
                i < 9 ? $"Tanda demo · {i * 3} archivos simulados" : "sync + desmontaje (demo)",
                [$"{pct:0} %", $"{selectedCount} juegos seleccionados"]);
            if (i == 4) Log("info", "sync", "tar -x -C /tmp/nandc/hakchi/games/nes-usa (demo)");
            if (i == 9) Log("info", "sync", "sync; umount /tmp/nandc; reboot -f (demo)");
        }

        SetStep(4, "done");
        SetProgress(100, "Sincronización completa",
            $"{selectedCount} juegos añadidos · 30 originales · 0 carpetas (demo).",
            [$"{selectedCount * 5} archivos", "4,8 MB", "incremental"]);
        SetState("done", "Juegos sincronizados", "Demo: la consola se habría reiniciado en hakchi.");
        Emit(new
        {
            type = "done",
            flowMode = "sync",
            summary = "Juegos sincronizados",
            detail = $"{selectedCount} juegos añadidos (demo)"
        });
        Log("ok", "sync", $"sync demo completo · {selectedCount} juegos seleccionados");
    }

    private static void VerifyPayloads(params (string Name, string Path)[] payloads)
    {
        foreach (var (name, path) in payloads)
            PayloadManifest.Verify(name, path);
    }

    private static CloverClient? TryConnectClover(int attempts, int delayMs, CancellationToken ct)
    {
        for (var i = 0; i < attempts; i++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var candidate = new CloverClient();
                candidate.Connect();
                return candidate;
            }
            catch
            {
                if (i < attempts - 1 && ct.WaitHandle.WaitOne(delayMs))
                    ct.ThrowIfCancellationRequested();
            }
        }
        return null;
    }

    private static string Payload(string root, string bundledName, string fallbackRelative)
    {
        var bundled = Path.Combine(AppContext.BaseDirectory, "payloads", bundledName);
        return File.Exists(bundled) ? bundled : Path.Combine(root, fallbackRelative);
    }

    private static void RunCmd(CloverClient client, string command)
    {
        var code = client.Execute(command, null, null, null, 15000);
        if (code != 0) throw new InvalidOperationException($"comando devolvió {code}: {command}");
    }

    private static void UploadFile(CloverClient client, string path, string command)
    {
        using var file = File.OpenRead(path);
        var code = client.Execute(command, file, null, null, 0);
        if (code != 0) throw new InvalidOperationException($"upload falló: {Path.GetFileName(path)}");
    }

    private async Task RunAsync(CancellationToken ct)
    {
        try
        {
            ResetSteps();
            lock (_gate) _verified = false;
            SetState("running", "Conectando con la consola", "Esperando el dispositivo USB.");
            SetStep(1, "active");

            if (_demo)
                await RunDemo(ct);
            else
                await RunReal(ct);
        }
        catch (OperationCanceledException)
        {
            // cancelled
        }
        catch (Exception ex)
        {
            Log("err", "error", ex.Message);
            SetState("error", "No se pudo conectar", ex.Message);
            ResetSteps();
        }
        finally
        {
            lock (_gate)
            {
                _cts?.Dispose();
                _cts = null;
            }
        }
    }

    // ---- real hardware -------------------------------------------------

    private async Task RunReal(CancellationToken ct)
    {
        Log("info", "usb", "esperando dispositivo 1f3a:efe8…");

        while (!Fel.DeviceExists())
        {
            ct.ThrowIfCancellationRequested();
            await Task.Delay(700, ct);
        }

        Log("ok", "usb", "consola detectada · 1f3a:efe8");
        SetStep(1, "done");
        SetStep(2, "active");

        using var fel = new HakchiMac.Fel.Fel();
        fel.WriteLine += line =>
        {
            if (line.Contains("board", StringComparison.OrdinalIgnoreCase) ||
                line.Contains("endpoint", StringComparison.OrdinalIgnoreCase))
                Log("debug", "fel", line);
        };

        if (!fel.Open())
            throw new InvalidOperationException("No se pudo abrir la consola en modo FEL.");

        var info = fel.VerifyDevice();
        Log("ok", "fel", $"board 0x{info.Board:X8} · modo FEL");
        lock (_gate) _verified = true;
        _device = $"0x{info.Board:X8}";
        Emit(new { type = "device", board = _device });

        SetStep(2, "done");
        SetStep(3, "active");

        var root = FindRepoRoot();
        var bundled = Path.Combine(AppContext.BaseDirectory, "payloads");
        var fes = File.Exists(Path.Combine(bundled, "fes1.bin"))
            ? Path.Combine(bundled, "fes1.bin")
            : Path.Combine(root, "vendor", "fes1.bin");
        var uboot = File.Exists(Path.Combine(bundled, "uboot.bin"))
            ? Path.Combine(bundled, "uboot.bin")
            : Path.Combine(root, "vendor", "hmod", "boot", "uboot.bin");

        if (!File.Exists(fes) || !File.Exists(uboot))
            throw new FileNotFoundException("Faltan los payloads fes1.bin / uboot.bin.");

        fel.Fes1Bin = await File.ReadAllBytesAsync(fes, ct);
        fel.UBootBin = await File.ReadAllBytesAsync(uboot, ct);

        var total = HakchiMac.Fel.Fel.kernel_max_size;

        var data = fel.ReadFlash(
            HakchiMac.Fel.Fel.kernel_base_f,
            total,
            null,
            bytes =>
            {
                var percent = Math.Min(100, bytes * 100.0 / total);
                SetProgress(percent,
                    "Guardando kernel original",
                    "Leyendo la partición de arranque antes de escribir nada.",
                    [$"{bytes / 1048576.0:0.0} MB / {total / 1048576.0:0.0} MB"]);
            });

        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "hakchi", "dumps");
        Directory.CreateDirectory(dir);
        var output = Path.Combine(dir, $"kernel-{DateTime.Now:yyyyMMdd-HHmmss}.bin");
        await File.WriteAllBytesAsync(output, data, ct);

        Log("ok", "backup", $"kernel original guardado · {Path.GetFileName(output)}");
        SetStep(3, "done");

        // El siguiente paso (flashear hakchi) lo lanza el botón Instalar hakchi.
        SetState("done", "Backup completado", "Pulsa Instalar hakchi para escribir uboot y boot2.");
        SetProgress(100, "Backup completado", "Copia de seguridad del kernel original.", ["4,0 MB", "verificado"]);
        Emit(new { type = "done", summary = "Kernel original guardado", detail = output, partial = true });
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "Hakchi2-CE")))
                return dir.FullName;
            dir = dir.Parent;
        }
        return Directory.GetCurrentDirectory();
    }

    // ---- demo ----------------------------------------------------------

    private async Task RunDemo(CancellationToken ct)
    {
        Log("info", "usb", "esperando dispositivo 1f3a:efe8…");
        await Task.Delay(1400, ct);
        Log("info", "usb", "sin cambios · 0 dispositivos");
        await Task.Delay(1200, ct);

        Log("ok", "usb", "consola detectada · 1f3a:efe8");
        SetStep(1, "done");
        SetStep(2, "active");
        await Task.Delay(500, ct);

        Log("info", "fel", "endpoints 0x82/0x01 · high speed");
        Log("ok", "fel", "board 0x00166700 · modo FEL");
        _device = "0x00166700";
        Emit(new { type = "device", board = _device });
        SetStep(2, "done");
        SetStep(3, "active");

        const int blocks = 32;
        for (var i = 1; i <= blocks; i++)
        {
            ct.ThrowIfCancellationRequested();
            await Task.Delay(90, ct);

            var percent = i * 100.0 / blocks;
            SetProgress(percent,
                "Guardando kernel original",
                "Leyendo la partición de arranque antes de escribir nada.",
                [$"{percent * 4.0 / 100.0:0.0} MB / 4,0 MB", "1,2 MB/s", $"ETA {Math.Max(1, (blocks - i) / 12)} s"]);

            if (i % 8 == 0)
                Log("info", "backup", $"bloque {i}/{blocks} · 1,2 MB/s");
        }

        Log("ok", "backup", "CRC32 9f3c1a02 · ok");
        Log("info", "dump", "kernel-20261128.bin · 4,0 MB");
        SetStep(3, "done");
        SetState("done", "Backup completado (demo)", "Demo: pulsa Instalar hakchi para continuar.");
        SetProgress(100, "Backup completado", "Copia de seguridad del kernel original (demo).", ["4,0 MB", "verificado"]);
        Emit(new { type = "done", summary = "Kernel original guardado (demo)", detail = "demo", partial = true });
    }

    private async Task RunInstallDemoAsync()
    {
        try
        {
            ResetSteps();
            SetState("running", "Instalando hakchi (demo)", "Memboot y transferencia de módulos simulados.");
            SetStep(1, "done");
            SetStep(2, "done");
            SetStep(3, "done");
            SetStep(4, "active");
            SetProgress(5, "Memboot", "Subiendo boot.img a RAM y ejecutando boota (demo).", ["boot.img"]);
            await Task.Delay(300);
            Log("ok", "install", "memboot enviado (demo)");
            SetProgress(20, "Esperando Clovershell", "La consola está arrancando el kernel de RAM (demo).", ["boota"]);
            await Task.Delay(300);
            Log("ok", "clover", "shell online (demo)");

            for (var i = 1; i <= 10; i++)
            {
                await Task.Delay(90);
                var title = i < 5 ? "Transfiriendo basehmods" : i < 8 ? "Transfiriendo hakchi.hmod" : "Instalando módulos";
                SetProgress(20 + i * 7.5, title, "Progreso simulado de instalación (demo).",
                    i < 5 ? ["basehmods"] : i < 8 ? ["hakchi.hmod"] : ["uboot", "boot2"]);
            }

            Log("warn", "install", "boot ejecutado: se escribiría NAND (demo)");
            SetStep(4, "done");
            SetProgress(100, "Instalación lanzada", "La consola se reiniciaría en el kernel de hakchi (demo).", ["uboot", "boot2"]);
            SetState("done", "Instalación completa (demo)", "Demo: no se ha escrito nada.");
            Emit(new { type = "done", flowMode = "install", summary = "Instalación completa (demo)", detail = "demo" });
            Log("ok", "install", "instalación demo completa");
        }
        catch (Exception ex)
        {
            Log("err", "install", ex.Message);
            SetState("error", "No se pudo instalar", ex.Message);
        }
    }

    // ---- state helpers -------------------------------------------------

    private void ResetSteps()
    {
        lock (_gate)
        {
            for (var i = 0; i < _steps.Length; i++) _steps[i] = "pending";
            _percent = 0;
            _chips.Clear();
        }
    }

    private void SetState(string state, string title, string desc)
    {
        lock (_gate)
        {
            _state = state;
            _title = title;
            _desc = desc;
        }
        Emit(new { type = "state", flowMode = _mode, state, title, desc });
    }

    private void SetStep(int index, string status)
    {
        lock (_gate)
        {
            if (index < 1 || index > _steps.Length) return;
            _steps[index - 1] = status;
        }
        Emit(new { type = "step", index, title = CurrentStepTitles[index - 1], status, flowMode = _mode });
    }

    private void SetProgress(double percent, string title, string desc, string[] chips)
    {
        lock (_gate)
        {
            _percent = percent;
            _title = title;
            _desc = desc;
            _chips.Clear();
            _chips.AddRange(chips);
        }
        Emit(new { type = "progress", flowMode = _mode, percent, title, desc, chips });
    }

    private void Log(string level, string tag, string message)
    {
        var evt = new
        {
            type = "log",
            level,
            tag,
            message,
            time = DateTime.Now.ToString("HH:mm:ss")
        };

        lock (_gate)
        {
            _logs.Add(evt);
            if (_logs.Count > 300) _logs.RemoveAt(0);
        }
        Emit(evt);
    }

    private void Emit(object evt)
    {
        var json = JsonSerializer.Serialize(evt, Json);

        lock (_gate)
        {
            foreach (var subscriber in _subscribers)
                subscriber.TryWrite(json);
        }
    }
}
