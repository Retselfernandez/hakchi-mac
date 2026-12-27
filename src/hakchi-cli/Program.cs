using System.Globalization;
using System.Text;
using HakchiMac.Fel;
using HakchiMac.Usb;
using HakchiMac.Clovershell;
using HakchiMac.Sync;

namespace HakchiCli;

internal static class Program
{
    private const string Reset = "\x1b[0m";
    private const string Bold = "\x1b[1m";
    private const string Dim = "\x1b[2m";
    private const string Yellow = "\x1b[33m";
    private const string Green = "\x1b[32m";
    private const string Red = "\x1b[31m";
    private const string Cyan = "\x1b[36m";

    private const ushort FelVid = 0x1F3A;
    private const ushort FelPid = 0xEFE8;

    private static int Main(string[] args)
    {
        if (args.Length == 0 || args[0] is "-h" or "--help" or "help")
            return Help();

        try
        {
            return (args[0], args.ElementAtOrDefault(1)) switch
            {
                ("usb", "list" or null) => UsbList(),
                ("usb", "watch") => UsbWatch(),
                ("fel", "info") => FelInfo(),
                ("fel", "dump") => FelDump(args.Skip(2).ToArray()),
                ("fel", "memboot") => FelMemboot(args.Skip(2).ToArray()),
                ("clover", "ping") => CloverPing(),
                ("clover", "exec") => CloverExec(args.Skip(2).ToArray()),
                ("clover", "upload") => CloverUpload(args.Skip(2).ToArray()),
                ("clover", "check-kernel") => CloverKernel(args.Skip(2).ToArray(), flash: false),
                ("clover", "flash-kernel") => CloverKernel(args.Skip(2).ToArray(), flash: true),
                ("clover", "install") => CloverInstall(args.Skip(2).ToArray()),
                ("clover", "grow") => CloverGrow(args.Skip(2).ToArray()),
                ("clover", "verify") => CloverVerify(),
                ("clover", "backup2") => CloverBackup2(args.Skip(2).ToArray()),
                ("install", _) => HakchiInstall(args.Skip(1).ToArray()),
                ("sync", _) => SyncCommand(args.Skip(1).ToArray()),
                ("restore", _) => RestoreCommand(args.Skip(1).ToArray()),
                ("saves", "backup") => SavesBackup(args.Skip(2).ToArray()),
                ("saves", "restore") => SavesRestore(args.Skip(2).ToArray()),
                ("payload", "verify") or ("payloads", "verify") => PayloadVerify(),
                ("splash", "set") => SplashSet(args.Skip(2).ToArray(), reset: false),
                ("splash", "reset") => SplashSet(args.Skip(2).ToArray(), reset: true),
                ("splash", _) => SplashHelp(),
                _ => Help()
            };
        }
        catch (DllNotFoundException ex)
        {
            Error(ex.Message);
            return 3;
        }
    }

    private static int Help()
    {
        Console.WriteLine();
        Console.WriteLine($"{Bold}hakchi{Reset} - herramientas macOS para NES/SNES Classic (PoC)");
        Console.WriteLine();
        Console.WriteLine("  hakchi usb list              Enumera dispositivos USB");
        Console.WriteLine("  hakchi usb watch             Espera a que aparezca la consola en modo FEL");
        Console.WriteLine("  hakchi fel info              Verifica la consola y muestra su board ID");
        Console.WriteLine("  hakchi fel dump --fes F --uboot U --out kernel.bin [--address 0x600000] [--length 0x400000]");
        Console.WriteLine("  hakchi fel memboot --boot boot.img --fes F --uboot U");
        Console.WriteLine("  hakchi clover ping");
        Console.WriteLine("  hakchi clover exec \"comando\"");
        Console.WriteLine("  hakchi clover upload <local> <remoto>");
        Console.WriteLine("  hakchi clover check-kernel <imagen>         (sube y valida, sin escribir)");
        Console.WriteLine("  hakchi clover flash-kernel <imagen> --yes   (DESTRUCTIVO: escribe NAND)");
        Console.WriteLine("  hakchi clover install [--yes]               (prepara hmods; --yes flashea)");
        Console.WriteLine("  hakchi clover grow [--yes]                  (expande partición; reinicia)");
        Console.WriteLine("  hakchi clover verify                        (estado tras instalar)");
        Console.WriteLine("  hakchi clover backup2 [--out archivo]       (guarda backup2 de NAND)");
        Console.WriteLine("  hakchi install [--yes]                      (FEL -> memboot -> hmods -> boot)");
        Console.WriteLine("  hakchi sync [--dry-run] [--folders auto] [--max-per-folder N] [--only-originals]");
        Console.WriteLine("              [--region R] [--no-prune] [--reboot]  (requiere Clovershell)");
        Console.WriteLine("  hakchi restore [--yes] [--dump <archivo>] [--list]  (restaura kernel stock)");
        Console.WriteLine("  hakchi saves backup [--out archivo.tar]      (saves + save-states)");
        Console.WriteLine("  hakchi saves restore <archivo.tar> --yes");
        Console.WriteLine("  hakchi payload verify                        (SHA-256 de los payloads de vendor/)");
        Console.WriteLine("  hakchi splash set [archivo.png] [--dry-run] [--reboot]  (splash de arranque propio)");
        Console.WriteLine("  hakchi splash reset [--reboot]               (vuelve al splash de hakchi)");
        Console.WriteLine();
        Console.WriteLine($"{Dim}clover requiere la consola arrancada con memboot.{Reset}");
        Console.WriteLine();
        Console.WriteLine($"Modo FEL: {Cyan}1f3a:efe8{Reset}   (encender manteniendo Reset)");
        Console.WriteLine();
        return 0;
    }

    // ---- usb -----------------------------------------------------------

    private static int UsbList()
    {
        var devices = UsbBus.Enumerate();

        Console.WriteLine();
        Console.WriteLine($"{Bold}BUS:ADDR  VID:PID    CLASE  VEL        PRODUCTO{Reset}");

        foreach (var d in devices.OrderBy(d => d.Bus).ThenBy(d => d.Address))
        {
            var isFel = d.Is(FelVid, FelPid);
            var color = isFel ? Yellow : Reset;
            var marker = isFel ? $"  {Yellow}<<< FEL{Reset}" : "";
            var product = d.Product ?? d.Manufacturer ?? "-";
            if (product.Length > 40) product = product[..37] + "...";
            var busAddr = $"{d.Bus,3}:{d.Address}";

            Console.WriteLine($"{color}{busAddr,-9} {d.Id,-10} {d.DeviceClass:X2}     {d.Speed,-10} {product}{Reset}{marker}");
        }

        Console.WriteLine();
        Console.WriteLine($"{Dim}{devices.Count} dispositivo(s){Reset}");
        Console.WriteLine();
        return devices.Any(d => d.Is(FelVid, FelPid)) ? 0 : 2;
    }

    private static int UsbWatch()
    {
        Console.WriteLine($"{Bold}Esperando la consola en modo FEL...{Reset}");
        Console.WriteLine($"{Dim}Conecta el micro-USB y enciende manteniendo Reset pulsado. Ctrl+C para salir.{Reset}");
        Console.WriteLine();

        using var stop = new ManualResetEventSlim(false);
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Set(); };

        string? last = null;
        var seen = false;

        while (!stop.IsSet)
        {
            var devices = UsbBus.Enumerate();
            var signature = string.Join(";", devices.OrderBy(d => d.Bus).ThenBy(d => d.Address)
                .Select(d => $"{d.Bus}:{d.Address}:{d.Id}"));

            if (signature != last)
            {
                last = signature;
                var fel = devices.FirstOrDefault(d => d.Is(FelVid, FelPid));

                if (fel is not null)
                {
                    Console.WriteLine($"{Green}[{DateTime.Now:HH:mm:ss}] FEL detectado{Reset}  bus {fel.Bus} addr {fel.Address}  {fel.Id}  {fel.Speed}");
                    seen = true;
                }
                else
                {
                    Console.WriteLine($"{Dim}[{DateTime.Now:HH:mm:ss}] {devices.Count} dispositivos, sin FEL{(seen ? " (desconectada)" : "")}{Reset}");
                    seen = false;
                }
            }

            stop.Wait(700);
        }

        return seen ? 0 : 2;
    }

    // ---- fel -----------------------------------------------------------

    private static int FelInfo()
    {
        using var fel = new Fel();
        fel.WriteLine += line => Console.WriteLine($"{Dim}  {line}{Reset}");

        Console.WriteLine();
        if (!fel.Open())
        {
            Error("No se pudo abrir la consola en modo FEL.");
            Console.WriteLine($"{Dim}Comprueba: cable de datos, sin hub, Reset pulsado al encender.{Reset}");
            return 2;
        }

        var info = fel.VerifyDevice();

        Console.WriteLine();
        Console.WriteLine($"{Green}{Bold}Consola en modo FEL{Reset}");
        Console.WriteLine($"  Board ID : {Bold}0x{info.Board:X8}{Reset}{(info.Board == 0x00166700 ? $"  {Green}(NES/SNES Classic){Reset}" : $"  {Red}(inesperado){Reset}")}");
        Console.WriteLine($"  Firmware : 0x{info.FW:X8}");
        Console.WriteLine($"  Modo     : 0x{info.Mode:X4}");
        Console.WriteLine();

        return info.Board == 0x00166700 ? 0 : 4;
    }

    private static int FelDump(string[] args)
    {
        var fes = Option(args, "--fes");
        var uboot = Option(args, "--uboot");
        var output = Option(args, "--out") ?? "kernel.bin";
        var address = ParseUInt32(Option(args, "--address")) ?? Fel.kernel_base_f;
        var length = ParseUInt32(Option(args, "--length")) ?? Fel.kernel_max_size;

        if (fes is null || uboot is null)
        {
            Error("faltan --fes y --uboot (payloads de hakchi2 CE, carpeta data/).");
            return 1;
        }

        if (!File.Exists(fes) || !File.Exists(uboot))
        {
            Error("no se encuentra el payload indicado.");
            return 1;
        }

        using var fel = new Fel();
        fel.Fes1Bin = File.ReadAllBytes(fes);
        fel.UBootBin = File.ReadAllBytes(uboot);
        fel.WriteLine += line => Console.WriteLine($"{Dim}  {line}{Reset}");

        Console.WriteLine($"{Bold}Lectura de flash{Reset}  address=0x{address:X8}  length=0x{length:X8}");

        if (!fel.Open())
        {
            Error("No se pudo abrir la consola en modo FEL.");
            return 2;
        }

        var lastAction = (Fel.CurrentAction?)null;
        var data = fel.ReadFlash(address, length, (action, command) =>
        {
            if (action != lastAction)
            {
                lastAction = action;
                Console.WriteLine($"{Dim}  {action}: {command}{Reset}");
            }
        });

        File.WriteAllBytes(output, data);
        Console.WriteLine($"{Green}OK{Reset} {data.Length} bytes -> {output}");
        return 0;
    }

    private static int FelMemboot(string[] args)
    {
        var boot = Option(args, "--boot");
        var fes = Option(args, "--fes");
        var uboot = Option(args, "--uboot");

        if (boot is null || fes is null || uboot is null)
        {
            Error("faltan --boot, --fes y --uboot.");
            return 1;
        }

        if (!File.Exists(boot) || !File.Exists(fes) || !File.Exists(uboot))
        {
            Error("no se encuentra alguno de los archivos indicados.");
            return 1;
        }

        using var fel = new Fel();
        fel.Fes1Bin = File.ReadAllBytes(fes);
        fel.UBootBin = File.ReadAllBytes(uboot);
        fel.WriteLine += line => Console.WriteLine($"{Dim}  {line}{Reset}");

        Console.WriteLine($"{Bold}Memboot{Reset}  {Path.GetFileName(boot)}");
        Console.WriteLine($"{Dim}Sube el kernel a RAM y ejecuta boota. No escribe flash.{Reset}");

        if (!fel.Open())
        {
            Error("No se pudo abrir la consola en modo FEL.");
            return 2;
        }

        var kernel = File.ReadAllBytes(boot);
        BootImage.ForceClovershell(kernel);
        var padded = (kernel.Length + 0x1FFFF) / 0x20000 * 0x20000;
        if (padded != kernel.Length)
        {
            var buffer = new byte[padded];
            Array.Copy(kernel, buffer, kernel.Length);
            kernel = buffer;
        }

        fel.WriteMemory(Fel.transfer_base_m, kernel, (action, _) =>
            Console.WriteLine($"{Dim}  {action}…{Reset}"));

        Console.WriteLine($"{Dim}  {kernel.Length} bytes en 0x{Fel.transfer_base_m:X8}{Reset}");

        fel.RunUbootCmd($"boota {Fel.transfer_base_m:x}", true);

        Console.WriteLine($"{Green}OK{Reset} memboot enviado; la consola debería arrancar el kernel de RAM.");
        return 0;
    }

    // ---- clovershell ---------------------------------------------------

    private static int CloverPing()
    {
        try
        {
            using var client = new CloverClient();
            client.Connect();

            var ms = client.Ping();
            if (ms < 0)
            {
                Error("sin respuesta al ping de clovershell.");
                return 4;
            }

            Console.WriteLine($"{Green}OK{Reset} clovershell online · {client.Endpoints.Count} endpoints");
            return 0;
        }
        catch (CloverException ex)
        {
            Error(ex.Message);
            return 2;
        }
    }

    private static int CloverExec(string[] args)
    {
        var command = string.Join(" ", args);
        if (string.IsNullOrWhiteSpace(command))
        {
            Error("uso: hakchi clover exec \"comando\"");
            return 1;
        }

        try
        {
            using var client = new CloverClient();
            client.Connect();

            using var stdout = new MemoryStream();
            using var stderr = new MemoryStream();
            var code = client.Execute(command, null, stdout, stderr, 15000);

            Console.Write(Encoding.UTF8.GetString(stdout.ToArray()));
            var error = Encoding.UTF8.GetString(stderr.ToArray());
            if (error.Length > 0) Console.Error.Write(error);

            Console.WriteLine($"{Dim}exit {code}{Reset}");
            return code;
        }
        catch (CloverException ex)
        {
            Error(ex.Message);
            return 2;
        }
    }

    private static int CloverUpload(string[] args)
    {
        if (args.Length < 2)
        {
            Error("uso: hakchi clover upload <local> <remoto>");
            return 1;
        }

        var local = args[0];
        var remote = args[1];

        if (!File.Exists(local))
        {
            Error($"no existe {local}");
            return 1;
        }

        try
        {
            using var client = new CloverClient();
            client.Connect();

            using var file = File.OpenRead(local);
            using var stdout = new MemoryStream();
            using var stderr = new MemoryStream();

            var command = $"cat > '{remote.Replace("'", "'\\''")}'";
            var code = client.Execute(command, file, stdout, stderr, 0);

            var error = Encoding.UTF8.GetString(stderr.ToArray());
            if (error.Length > 0) Console.Error.Write(error);

            if (code != 0)
            {
                Error($"la consola devolvió exit {code}");
                return code;
            }

            var size = client.ExecuteSimple($"wc -c < '{remote.Replace("'", "'\\''")}'");
            Console.WriteLine($"{Green}OK{Reset} {local} -> {remote} · {size} bytes");
            return 0;
        }
        catch (CloverException ex)
        {
            Error(ex.Message);
            return 2;
        }
    }

    private static int CloverKernel(string[] args, bool flash)
    {
        var path = args.FirstOrDefault(a => !a.StartsWith("--"));
        var confirmed = args.Contains("--yes");

        if (path is null)
        {
            Error(flash
                ? "uso: hakchi clover flash-kernel <imagen> --yes"
                : "uso: hakchi clover check-kernel <imagen>");
            return 1;
        }

        if (!File.Exists(path))
        {
            Error($"no existe {path}");
            return 1;
        }

        var image = File.ReadAllBytes(path);
        if (image.Length == 0 || image.Length > HakchiMac.Fel.Fel.kernel_max_size)
        {
            Error($"tamaño inválido: {image.Length} bytes (máximo 4 MB)");
            return 1;
        }

        var isBootImg = image.Length >= 8 &&
                        image[0] == 'A' && image[1] == 'N' && image[2] == 'D' &&
                        image[3] == 'R' && image[4] == 'O' && image[5] == 'I' &&
                        image[6] == 'D' && image[7] == '!';

        Console.WriteLine($"{Bold}{(flash ? "FLASH KERNEL" : "CHECK KERNEL")}{Reset}  {Path.GetFileName(path)}");
        Console.WriteLine($"{Dim}  {image.Length} bytes · bootimg: {(isBootImg ? "sí" : "no")} · sha256 {Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(image))[..16]}…{Reset}");

        if (flash && !confirmed)
        {
            Error("operación destructiva. Añade --yes si estás seguro (y con backup guardado).");
            return 1;
        }

        try
        {
            using var client = new CloverClient();
            client.Connect();

            Console.WriteLine($"{Dim}  subiendo a /kernel.img…{Reset}");
            using (var file = File.OpenRead(path))
            using (var stdout = new MemoryStream())
            using (var stderr = new MemoryStream())
            {
                var code = client.Execute("cat > /kernel.img", file, stdout, stderr, 0);
                if (code != 0)
                {
                    Error($"fallo al subir: exit {code} {Encoding.UTF8.GetString(stderr.ToArray())}");
                    return code;
                }
            }

            var check = client.ExecuteSimple("sntool check /kernel.img", 15000);
            Console.WriteLine($"{Dim}  sntool check: {check}{Reset}");

            if (!flash)
            {
                Console.WriteLine($"{Green}OK{Reset} imagen subida y validada. No se ha escrito nada.");
                return 0;
            }

            var prep = client.ExecuteSimple("sntool kernel /kernel.img", 15000);
            Console.WriteLine($"{Dim}  sntool kernel: {prep}{Reset}");

            Console.WriteLine($"{Yellow}  escribiendo NAND (flashBoot2)… no desconectes{Reset}");
            using (var stdout = new MemoryStream())
            using (var stderr = new MemoryStream())
            {
                var code = client.Execute("hakchi flashBoot2 /kernel.img", null, stdout, stderr, 120000);
                if (code != 0)
                {
                    Error($"flashBoot2 falló: exit {code} {Encoding.UTF8.GetString(stderr.ToArray())}");
                    return code;
                }
            }

            Console.WriteLine($"{Green}OK{Reset} kernel escrito. La consola puede reiniciarse sola.");
            return 0;
        }
        catch (CloverException ex)
        {
            Error(ex.Message);
            return 2;
        }
    }

    private static int CloverInstall(string[] args)
    {
        var confirmed = args.Contains("--yes");
        var root = FindRepoRoot();
        var baseTar = Option(args, "--base") ?? Path.Combine(root, "vendor", "basehmods.tar");
        var hmod = Option(args, "--hmod") ?? Path.Combine(root, "vendor", "hakchi.hmod");

        if (!CheckInputs(baseTar, hmod)) return 1;

        try
        {
            using var client = new CloverClient();
            client.Connect();
            return RunInstall(client, confirmed, baseTar, hmod);
        }
        catch (CloverException ex)
        {
            Error(ex.Message);
            return 2;
        }
    }

    private static int HakchiInstall(string[] args)
    {
        var confirmed = args.Contains("--yes");
        var root = FindRepoRoot();
        var baseTar = Path.Combine(root, "vendor", "basehmods.tar");
        var hmod = Path.Combine(root, "vendor", "hakchi.hmod");
        var bootImg = Path.Combine(root, "vendor", "hmod", "boot", "boot-clover.img");
        var fes = Path.Combine(root, "vendor", "fes1.bin");
        var uboot = Path.Combine(root, "vendor", "hmod", "boot", "uboot.bin");

        if (!CheckInputs(baseTar, hmod)) return 1;

        if (!File.Exists(bootImg) || !File.Exists(fes) || !File.Exists(uboot))
        {
            Error("faltan boot.img / fes1.bin / uboot.bin.");
            return 1;
        }

        try
        {
            PayloadManifest.Verify("fes1.bin", fes);
            PayloadManifest.Verify("uboot.bin", uboot);
            PayloadManifest.Verify("boot.img", bootImg);
            PayloadManifest.Verify("basehmods.tar", baseTar);
            PayloadManifest.Verify("hakchi.hmod", hmod);
        }
        catch (Exception ex)
        {
            Error(ex.Message);
            return 1;
        }

        if (!WaitForFel()) return 1;

        Console.WriteLine($"{Dim}  memboot…{Reset}");
        try
        {
            using var fel = new Fel();
            fel.Fes1Bin = File.ReadAllBytes(fes);
            fel.UBootBin = File.ReadAllBytes(uboot);

            if (!fel.Open())
            {
                Error("no se pudo abrir FEL.");
                return 2;
            }

            var kernel = File.ReadAllBytes(bootImg);
            BootImage.ForceClovershell(kernel);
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
        catch (Exception ex)
        {
            Error($"memboot: {ex.Message}");
            return 2;
        }

        Console.WriteLine($"{Dim}  esperando Clovershell…{Reset}");
        var deadline = DateTime.Now.AddSeconds(40);
        CloverClient? client = null;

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
                Thread.Sleep(1000);
            }
        }

        if (client is null)
        {
            Error("la consola no volvió como Clovershell. Comprueba el cable y reintenta.");
            return 3;
        }

        using (client)
        {
            return RunInstall(client, confirmed, baseTar, hmod);
        }
    }

    private static bool CheckInputs(string baseTar, string hmod)
    {
        if (!File.Exists(baseTar) || !File.Exists(hmod))
        {
            Error("faltan vendor/basehmods.tar o vendor/hakchi.hmod.");
            return false;
        }

        var dumps = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Documents", "hakchi", "dumps");

        if (!Directory.Exists(dumps) || Directory.GetFiles(dumps, "kernel-*.bin").Length == 0)
        {
            Error("no hay backup del kernel en ~/Documents/hakchi/dumps. Hazlo antes de instalar.");
            return false;
        }

        return true;
    }

    private static bool WaitForFel()
    {
        Console.WriteLine($"{Bold}Esperando FEL{Reset}");
        Console.WriteLine($"{Dim}  apaga, mantén Reset, enciende y suelta a los 2-3 s{Reset}");

        var deadline = DateTime.Now.AddSeconds(90);
        while (DateTime.Now < deadline)
        {
            var devices = UsbBus.Enumerate();
            if (devices.Any(d => d.Is(0x1F3A, 0xEFE8)))
            {
                Thread.Sleep(2000); // dejar que el dispositivo se estabilice
                return true;
            }

            Thread.Sleep(700);
        }

        Error("no apareció FEL en 90 s.");
        return false;
    }

    private static int RunInstall(CloverClient client, bool confirmed, string baseTar, string hmod)
    {
        try
        {
            PayloadManifest.Verify("basehmods.tar", baseTar);
            PayloadManifest.Verify("hakchi.hmod", hmod);
        }
        catch (Exception ex)
        {
            Error(ex.Message);
            return 1;
        }

        Console.WriteLine($"{Bold}Instalación de hakchi{Reset}");
        Console.WriteLine($"{Dim}  basehmods: {Path.GetFileName(baseTar)} · hmod: {Path.GetFileName(hmod)}{Reset}");

        if (Run(client, "echo \"cf_install=y\" >> /hakchi/config") != 0) return 1;
        if (Run(client, "echo \"cf_update=y\" >> /hakchi/config") != 0) return 1;
        if (Run(client, "mkdir -p /hakchi/transfer/") != 0) return 1;

        Console.WriteLine($"{Dim}  transfiriendo basehmods…{Reset}");
        var code = Upload(client, baseTar, "tar -xvC /hakchi/transfer --exclude='./hakchi.hmod'");
        if (code != 0) { Error($"basehmods: exit {code}"); return code; }

        Console.WriteLine($"{Dim}  transfiriendo hakchi.hmod…{Reset}");
        code = Upload(client, hmod, "cat > /hakchi/transfer/hakchi.hmod");
        if (code != 0) { Error($"hakchi.hmod: exit {code}"); return code; }

        if (!confirmed)
        {
            Console.WriteLine($"{Green}OK{Reset} hmods preparados. No se ha flasheado nada.");
            Console.WriteLine($"{Dim}  Repite con --yes para ejecutar boot y escribir uboot/boot2.{Reset}");
            return 0;
        }

        Console.WriteLine($"{Yellow}  ejecutando boot: flash de uboot y boot2. No desconectes.{Reset}");
        client.Execute("boot", null, null, null, 60000, waitForResult: false);
        Console.WriteLine($"{Green}OK{Reset} instalación lanzada. La consola se reiniciará sola.");
        return 0;
    }

    private static int Run(CloverClient client, string command)
    {
        using var stdout = new MemoryStream();
        using var stderr = new MemoryStream();
        var code = client.Execute(command, null, stdout, stderr, 15000);

        var text = Encoding.UTF8.GetString(stdout.ToArray()).Trim();
        if (text.Length > 0) Console.WriteLine($"{Dim}  {text}{Reset}");
        if (code != 0) Console.Error.Write(Encoding.UTF8.GetString(stderr.ToArray()));

        return code;
    }

    private static int Upload(CloverClient client, string path, string command)
    {
        using var file = File.OpenRead(path);
        using var stdout = new MemoryStream();
        using var stderr = new MemoryStream();
        var code = client.Execute(command, file, stdout, stderr, 0);
        if (code != 0) Console.Error.Write(Encoding.UTF8.GetString(stderr.ToArray()));
        return code;
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "vendor", "basehmods.tar")))
                return dir.FullName;
            dir = dir.Parent;
        }
        return Environment.CurrentDirectory;
    }

    private static int CloverGrow(string[] args)
    {
        var apply = args.Contains("--yes");

        try
        {
            using var client = new CloverClient();
            client.Connect();

            Console.WriteLine($"{Bold}Partición de datos{Reset}");
            var dry = client.ExecuteSimple("sunxi-part grow --dry-run", 15000);
            Console.WriteLine($"{Dim}{dry}{Reset}");

            if (!apply)
            {
                Console.WriteLine($"{Dim}  dry-run: no se ha cambiado nada. Usa --yes para aplicar.{Reset}");
                return 0;
            }

            Console.WriteLine($"{Yellow}  aplicando sunxi-part grow…{Reset}");
            client.Execute("sunxi-part grow", null, null, null, 60000, waitForResult: false);

            Console.WriteLine($"{Green}OK{Reset} orden enviada. La consola puede reiniciarse;");
            Console.WriteLine($"{Dim}  vuelve a entrar en FEL, memboot y repite la instalación.{Reset}");
            return 0;
        }
        catch (CloverException ex)
        {
            Error(ex.Message);
            return 2;
        }
    }

    private static int CloverVerify()
    {
        try
        {
            using var client = new CloverClient();
            client.Connect();

            Console.WriteLine($"{Bold}Estado de la consola{Reset}");

            foreach (var command in new[]
                     {
                         "uname -a",
                         "df -h",
                         "cat /hakchi/version 2>/dev/null",
                         "ls -la /hakchi 2>/dev/null"
                     })
            {
                try
                {
                    var output = client.ExecuteSimple(command, 15000);
                    Console.WriteLine($"\n{Dim}$ {command}{Reset}");
                    Console.WriteLine(output);
                }
                catch (CloverException ex)
                {
                    Console.WriteLine($"{Red}$ {command}: {ex.Message}{Reset}");
                }
            }

            return 0;
        }
        catch (CloverException ex)
        {
            Error(ex.Message);
            return 2;
        }
    }


    // ---- sync (F2) -----------------------------------------------------

    private static int SyncCommand(string[] args)
    {
        if (args.Contains("--help") || args.Contains("-h"))
        {
            Console.WriteLine("uso: hakchi sync [--dry-run] [--only-originals] [--folders none|auto]");
            Console.WriteLine("                  [--max-per-folder 30] [--region nes-usa] [--no-prune]");
            Console.WriteLine("                  [--reboot] [--library-dir P] [--selection P]");
            Console.WriteLine("                  [--manifest P] [--originals P]");
            return 0;
        }

        var foldersArg = (Option(args, "--folders") ?? "none").ToLowerInvariant();
        if (foldersArg is not ("auto" or "none"))
        {
            Error("--folders debe ser auto o none");
            return 1;
        }

        var maxPerFolder = 30;
        var maxArg = Option(args, "--max-per-folder");
        if (maxArg is not null && (!int.TryParse(maxArg, out maxPerFolder) || maxPerFolder < 4))
        {
            Error("--max-per-folder debe ser un entero >= 4");
            return 1;
        }

        var repoRoot = FindRepoRoot();
        var options = new SyncOptions
        {
            LibraryRoot = Option(args, "--library-dir") ?? SyncCatalog.DefaultLibraryRoot,
            SelectionPath = Option(args, "--selection") ?? SyncCatalog.DefaultSelectionPath,
            ManifestPath = Option(args, "--manifest") ?? SyncManifest.DefaultPath,
            OriginalsTarPath = Option(args, "--originals") ?? Path.Combine(repoRoot, "vendor", "originals.tar"),
            OnlyOriginals = args.Contains("--only-originals"),
            Folders = foldersArg == "auto" ? SyncFolderMode.Auto : SyncFolderMode.None,
            MaxPerFolder = maxPerFolder,
            DryRun = args.Contains("--dry-run"),
            Prune = !args.Contains("--no-prune"),
            Reboot = args.Contains("--reboot"),
            RegionOverride = Option(args, "--region")
        };

        if (!File.Exists(options.OriginalsTarPath))
        {
            Error($"no existe {options.OriginalsTarPath}");
            return 1;
        }

        var lastStage = "";
        try
        {
            PayloadManifest.Verify("originals.tar", options.OriginalsTarPath);
        }
        catch (Exception ex)
        {
            Error(ex.Message);
            return 1;
        }

        Action<SyncProgress> progress = p =>
        {
            if (p.Stage == "upload" || p.Stage != lastStage || p.Percent >= 99)
            {
                Console.WriteLine($"{Dim}[{p.Percent:0}%] {p.Title}: {p.Detail}{Reset}");
                lastStage = p.Stage;
            }
        };

        try
        {
            SyncSummary summary;
            if (options.DryRun)
            {
                summary = SyncEngine.Run(null, options, progress);
            }
            else
            {
                using var client = new CloverClient();
                client.Connect();
                summary = SyncEngine.Run(client, options, progress);
            }

            PrintSyncSummary(summary);
            if (!options.DryRun)
            {
                if (options.Reboot)
                    Console.WriteLine($"{Dim}  Reinicio automático enviado (reboot -f).{Reset}");
                else
                    Console.WriteLine($"{Dim}  Reinicia la consola (desconecta/reconecta) para ver los juegos, o usa --reboot.{Reset}");
            }
            return 0;
        }
        catch (CloverException ex)
        {
            Error(ex.Message);
            return 2;
        }
        catch (Exception ex)
        {
            Error(ex.Message);
            return 1;
        }
    }

    private static void PrintSyncSummary(SyncSummary summary)
    {
        Console.WriteLine();
        Console.WriteLine($"{Bold}{(summary.DryRun ? "SYNC (simulación)" : "SYNC")}{Reset}  región {summary.Region}");

        if (summary.Plan is { } plan)
        {
            var addedNames = new List<(string Code, string Name)>();
            foreach (var file in plan.Files)
            {
                if (!file.RelativePath.EndsWith(".desktop", StringComparison.Ordinal)) continue;
                if (!(file.RelativePath.Contains("CLV-H-", StringComparison.Ordinal) ||
                      file.RelativePath.Contains("CLV-U-", StringComparison.Ordinal) ||
                      file.RelativePath.Contains("CLV-D-", StringComparison.Ordinal))) continue;
                var text = Encoding.UTF8.GetString(file.Bytes);
                var name = text.Split('\n')
                    .FirstOrDefault(l => l.StartsWith("Name=", StringComparison.Ordinal))?[5..] ?? "?";
                var code = file.RelativePath.Split('/')[^1].Replace(".desktop", "");
                addedNames.Add((code, name));
            }

            foreach (var (code, name) in addedNames.OrderBy(a => a.Code, StringComparer.Ordinal))
                Console.WriteLine($"  {Green}+{Reset} {name}  {Dim}({code}){Reset}");

            Console.WriteLine($"  {Dim}archivos totales: {plan.Files.Count} · {plan.TotalBytes / 1024.0 / 1024.0:0.00} MB · " +
                              $"originales: {plan.Originals} · añadidos: {plan.Added} · carpetas: {plan.FolderPages}{Reset}");
        }

        if (!summary.DryRun)
        {
            Console.WriteLine($"  {Green}OK{Reset} subidos {summary.FilesUploaded} · sin cambios {summary.FilesSkipped} · " +
                              $"eliminados {summary.FilesDeleted} · {summary.BytesUploaded / 1024.0 / 1024.0:0.00} MB");
        }

        foreach (var warning in summary.Warnings)
            Console.WriteLine($"{Yellow}  aviso:{Reset} {warning}");
    }

    // ---- restore stock kernel -----------------------------------------

    private static int RestoreCommand(string[] args)
    {
        var dumpsDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "hakchi", "dumps");
        var dump = Option(args, "--dump");
        var list = args.Contains("--list");
        var confirmed = args.Contains("--yes");

        if (list)
        {
            Console.WriteLine($"{Bold}Backups disponibles{RandomTag()}{Reset} ({dumpsDir})");
            if (!Directory.Exists(dumpsDir))
            {
                Console.WriteLine($"{Dim}  sin backups todavía{Reset}");
                return 0;
            }
            foreach (var file in Directory.GetFiles(dumpsDir, "kernel-*.bin").OrderByDescending(File.GetLastWriteTimeUtc))
                Console.WriteLine($"  {Path.GetFileName(file)}  {new FileInfo(file).Length / 1024.0 / 1024.0:0.0} MB  {File.GetLastWriteTime(file):yyyy-MM-dd HH:mm}");
            return 0;
        }

        if (dump is null)
        {
            if (!Directory.Exists(dumpsDir))
            {
                Error($"no existe {dumpsDir}");
                return 1;
            }

            dump = Directory.GetFiles(dumpsDir, "kernel-*.bin")
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .FirstOrDefault();
            if (dump is null)
            {
                Error("no hay backups kernel-*.bin en ~/Documents/hakchi/dumps");
                return 1;
            }
        }

        if (!File.Exists(dump))
        {
            Error($"no existe {dump}");
            return 1;
        }

        Console.WriteLine($"{Bold}Restaurar kernel original{RandomTag()}{Reset}  {Path.GetFileName(dump)}");
        Console.WriteLine($"{Dim}  Se escribirá el kernel stock (flashBoot2) y se quitará hakchi del arranque.{Reset}");
        if (!confirmed)
        {
            Console.WriteLine($"{Yellow}  Operación destructiva: repite con --yes para flashear.{Reset}");
            return 1;
        }

        return CloverKernel([dump, "--yes"], flash: true);
    }

    private static string RandomTag() => "";

    // ---- saves ---------------------------------------------------------

    private static int SavesBackup(string[] args)
    {
        var output = Option(args, "--out") ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "hakchi", $"saves-{DateTime.Now:yyyyMMdd-HHmmss}.tar");

        try
        {
            using var client = new CloverClient();
            client.Connect();
            Console.WriteLine($"{Bold}Backup de saves{Reset}  (perfil de la consola)");
            var summary = SaveArchive.Backup(client, output);
            Console.WriteLine($"{Green}OK{Reset} {summary.Path} · {summary.Bytes / 1024.0:0.0} KB");
            Console.WriteLine($"{Dim}  Incluye saves y save-states de todos los juegos.{Reset}");
            return 0;
        }
        catch (CloverException ex)
        {
            Error(ex.Message);
            return 2;
        }
        catch (Exception ex)
        {
            Error(ex.Message);
            return 1;
        }
    }

    private static int SavesRestore(string[] args)
    {
        var input = args.FirstOrDefault(a => !a.StartsWith("--"));
        var confirmed = args.Contains("--yes");
        if (input is null)
        {
            Error("uso: hakchi saves restore <archivo.tar> --yes");
            return 1;
        }
        if (!File.Exists(input))
        {
            Error($"no existe {input}");
            return 1;
        }
        if (!confirmed)
        {
            Console.WriteLine($"{Yellow}Restaurar saves sobrescribe los saves actuales de la consola.{Reset}");
            Console.WriteLine($"{Dim}  Repite con --yes para aplicar.{Reset}");
            return 1;
        }

        try
        {
            using var client = new CloverClient();
            client.Connect();
            Console.WriteLine($"{Bold}Restaurar saves{Reset}  {Path.GetFileName(input)}");
            var summary = SaveArchive.Restore(client, input);
            Console.WriteLine($"{Green}OK{Reset} saves restaurados desde {summary.Path}");
            Console.WriteLine($"{Dim}  Reinicia la consola para ver los saves.{Reset}");
            return 0;
        }
        catch (CloverException ex)
        {
            Error(ex.Message);
            return 2;
        }
        catch (Exception ex)
        {
            Error(ex.Message);
            return 1;
        }
    }

    private static int PayloadVerify()
    {
        var root = FindRepoRoot();
        try
        {
            Console.WriteLine($"{Bold}Payloads SHA-256{Reset}  ({Path.Combine(root, "vendor")})");
            foreach (var (name, sha) in PayloadManifest.VerifyVendor(root))
                Console.WriteLine($"  {Green}OK{Reset} {name,-16} {Dim}{sha[..16]}…{Reset}");
            return 0;
        }
        catch (Exception ex)
        {
            Error(ex.Message);
            return 1;
        }
    }

    private static int CloverBackup2(string[] args)
    {
        var output = Option(args, "--out") ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "hakchi", "dumps", $"backup2-{DateTime.Now:yyyyMMdd-HHmmss}.img");
        var full = Path.GetFullPath(output);
        var temp = full + ".part";

        try
        {
            using var client = new CloverClient();
            client.Connect();

            var have = client.Execute("hakchi haveBackup2", null, null, null, 10000);
            Console.WriteLine($"{Dim}  haveBackup2: exit {have}{Reset}");

            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            using (var fs = File.Create(temp))
            using (var stderr = new MemoryStream())
            {
                var code = client.Execute("hakchi getBackup2", null, fs, stderr, 0);
                if (code != 0 || fs.Length == 0)
                    throw new InvalidOperationException(
                        $"hakchi getBackup2 falló (exit {code}): {Encoding.UTF8.GetString(stderr.ToArray()).Trim()}");
            }

            using (var fs = File.OpenRead(temp))
            {
                var magic = new byte[8];
                fs.ReadExactly(magic);
                if (Encoding.ASCII.GetString(magic) != "ANDROID!")
                    throw new InvalidOperationException("backup2 no es un Android bootimg válido");
            }

            File.Move(temp, full, overwrite: true);
            Console.WriteLine($"{Green}OK{Reset} backup2 guardado · {full} · {new FileInfo(full).Length / 1024.0 / 1024.0:0.0} MB");
            return 0;
        }
        catch (CloverException ex)
        {
            try { File.Delete(temp); } catch { }
            Error(ex.Message);
            return 2;
        }
        catch (Exception ex)
        {
            try { File.Delete(temp); } catch { }
            Error(ex.Message);
            return 1;
        }
    }

    // ---- splash de arranque --------------------------------------------

    private static int SplashHelp()
    {
        Console.WriteLine("uso: hakchi splash set [archivo.png] [--dry-run] [--reboot]");
        Console.WriteLine("     hakchi splash reset [--reboot]");
        Console.WriteLine();
        Console.WriteLine($"{Dim}Sube el PNG 1280x720 a nandc:hakchi/rootfs/etc/boot.png sin tocar el hmod.{Reset}");
        Console.WriteLine($"{Dim}Requiere Clovershell (kernel de RAM) salvo con --dry-run.{Reset}");
        return 0;
    }

    private static int SplashSet(string[] args, bool reset)
    {
        var dryRun = args.Contains("--dry-run");
        var reboot = args.Contains("--reboot");
        var file = Option(args, "--file") ?? args.FirstOrDefault(a => !a.StartsWith("--"))
            ?? SplashImage.DefaultPath(FindRepoRoot());

        byte[]? png = null;
        if (!reset)
        {
            try
            {
                png = SplashImage.ReadValidated(file);
            }
            catch (Exception ex)
            {
                Error(ex.Message);
                return 1;
            }

            Console.WriteLine($"{Bold}Splash de arranque{Reset}  {file}");
            Console.WriteLine($"{Dim}  {SplashImage.Width}x{SplashImage.Height} · {png.Length / 1024} KB · destino nandc:{SplashImage.RelativePath}{Reset}");
        }
        else
        {
            Console.WriteLine($"{Bold}Splash de arranque{Reset}  reset");
            Console.WriteLine($"{Dim}  Se borrará nandc:{SplashImage.RelativePath} (vuelve el splash original de hakchi).{Reset}");
        }

        if (dryRun)
        {
            Console.WriteLine($"{Dim}  dry-run: no se ha tocado la consola.{Reset}");
            return 0;
        }

        try
        {
            using var client = new CloverClient();
            client.Connect();
            if (reset)
                SplashImage.Reset(client, reboot: reboot);
            else
                SplashImage.Apply(client, png!, reboot: reboot);

            Console.WriteLine($"{Green}OK{Reset} {(reset ? "splash restaurado a hakchi" : "splash propio aplicado")} en la partición de datos.");
            if (reboot)
                Console.WriteLine($"{Dim}  Reinicio enviado (reboot -f); el splash se verá al arrancar.{Reset}");
            else
                Console.WriteLine($"{Dim}  Se verá en el próximo arranque de la consola.{Reset}");
            return 0;
        }
        catch (CloverException ex)
        {
            Error(ex.Message);
            return 2;
        }
        catch (Exception ex)
        {
            Error(ex.Message);
            return 1;
        }
    }

    // ---- helpers -------------------------------------------------------

    private static string? Option(string[] args, string name)
    {
        for (var i = 0; i < args.Length - 1; i++)
            if (args[i] == name)
                return args[i + 1];
        return null;
    }

    private static uint? ParseUInt32(string? value)
    {
        if (value is null) return null;
        value = value.Trim();
        if (value.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return uint.Parse(value[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return uint.Parse(value, CultureInfo.InvariantCulture);
    }

    private static void Error(string message) =>
        Console.Error.WriteLine($"{Red}error:{Reset} {message}");
}
