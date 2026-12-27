using System.Text;
using HakchiMac.Clovershell;
using HakchiMac.Fel;
using HakchiMac.Usb;

namespace CloverTest;

/// <summary>
/// Emula el dispositivo Clovershell: parsea tramas de salida y responde
/// PING y EXEC. Sirve para validar el cliente sin hardware.
/// </summary>
internal sealed class FakeTransport : IUsbTransport
{
    private readonly object _gate = new();
    private readonly Queue<byte> _in = new();
    private readonly List<byte> _frame = [];
    private bool _open;

    public bool IsOpen => _open;

    public IReadOnlyList<UsbEndpoint> Endpoints { get; } =
    [
        new UsbEndpoint(0x81, 64, 2, 0),
        new UsbEndpoint(0x01, 64, 2, 0)
    ];

    public bool Open(ushort vid, ushort pid)
    {
        _open = true;
        return true;
    }

    public void Close() => _open = false;

    public int Write(byte[] buffer, int offset, int count, int timeoutMs)
    {
        lock (_gate)
        {
            for (var i = 0; i < count; i++) _frame.Add(buffer[offset + i]);

            while (_frame.Count >= 4)
            {
                var length = _frame[2] | (_frame[3] << 8);
                if (_frame.Count < 4 + length) break;

                var cmd = _frame[0];
                var arg = _frame[1];
                var payload = _frame.GetRange(4, length).ToArray();
                _frame.RemoveRange(0, 4 + length);

                Handle(cmd, arg, payload);
            }
        }

        return count;
    }

    private void Handle(byte cmd, byte arg, byte[] payload)
    {
        switch (cmd)
        {
            case 0: // PING
                Enqueue(1, 0, payload);
                break;

            case 9: // EXEC_NEW_REQ
                Enqueue(10, 7, payload);                 // NEW_RESP (eco del comando)
                Enqueue(13, 7, Encoding.UTF8.GetBytes("ok\n"));
                Enqueue(14, 7, []);                      // stderr EOF
                Enqueue(15, 7, [0]);                     // exit 0
                break;

            case 12: // EXEC_STDIN
                break;

            case 19: // FLOW_STAT_REQ
                Enqueue(18, arg, [0, 0, 0, 0, 0, 0, 1, 0]);
                break;
        }
    }

    private void Enqueue(byte cmd, byte arg, byte[] payload)
    {
        lock (_gate)
        {
            _in.Enqueue(cmd);
            _in.Enqueue(arg);
            _in.Enqueue((byte)(payload.Length & 0xFF));
            _in.Enqueue((byte)((payload.Length >> 8) & 0xFF));
            foreach (var b in payload) _in.Enqueue(b);
        }
    }

    public int Read(byte[] buffer, int offset, int count, int timeoutMs)
    {
        var deadline = Environment.TickCount64 + timeoutMs;

        while (true)
        {
            lock (_gate)
            {
                if (_in.Count > 0)
                {
                    var n = Math.Min(count, _in.Count);
                    for (var i = 0; i < n; i++) buffer[offset + i] = _in.Dequeue();
                    return n;
                }
            }

            if (Environment.TickCount64 > deadline)
                throw new UsbException("bulk read", -7);

            Thread.Sleep(5);
        }
    }

    public void Dispose() => Close();
}

internal static class Program
{
    private static int _failures;

    private static void Check(string name, bool condition, string? detail = null)
    {
        Console.WriteLine($"{(condition ? "PASS" : "FAIL")}  {name}{(condition ? "" : ": " + detail)}");
        if (!condition) _failures++;
    }

    private static string FindRepoFile(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, relative);
            if (File.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }
        throw new FileNotFoundException(relative);
    }

    private static int Main()
    {
        using var client = new CloverClient(new FakeTransport());
        client.Connect();

        Check("conexión", client.IsOnline);
        Check("endpoints", client.Endpoints.Count == 2);
        Check("ping", client.Ping() >= 0);

        using var stdout = new MemoryStream();
        using var stderr = new MemoryStream();
        var code = client.Execute("uname -a", null, stdout, stderr, 2000);

        Check("exit code", code == 0, code.ToString());
        Check("stdout", Encoding.UTF8.GetString(stdout.ToArray()) == "ok\n",
            Encoding.UTF8.GetString(stdout.ToArray()));
        Check("stderr vacío", stderr.Length == 0, stderr.Length.ToString());

        var simple = client.ExecuteSimple("ls /");
        Check("execute simple", simple == "ok", simple);

        // boot.img: la cmdline debe pasar de hakchi-shell a hakchi-clovershell
        var bootPath = FindRepoFile("vendor/hmod/boot/boot.img");
        var boot = File.ReadAllBytes(bootPath);
        BootImage.ForceClovershell(boot);
        var cmdline = Encoding.ASCII.GetString(boot, BootImage.CmdlineOffset, BootImage.CmdlineSize).TrimEnd('\0');
        Check("bootimg -> clovershell",
            cmdline.Contains("hakchi-clovershell") && !cmdline.Contains("hakchi-shell"),
            cmdline);

        // Un boot.img que no es de hakchi no debe modificarse
        var foreign = new byte[4096];
        Encoding.ASCII.GetBytes("root=/dev/nandb console=tty0").CopyTo(foreign, BootImage.CmdlineOffset);
        BootImage.ForceClovershell(foreign);
        var foreignCmdline = Encoding.ASCII.GetString(foreign, BootImage.CmdlineOffset, BootImage.CmdlineSize).TrimEnd('\0');
        Check("bootimg ajeno intacto", foreignCmdline == "root=/dev/nandb console=tty0", foreignCmdline);

        Console.WriteLine();
        Console.WriteLine(_failures == 0 ? "todo OK" : $"{_failures} fallo(s)");
        return _failures == 0 ? 0 : 1;
    }
}
