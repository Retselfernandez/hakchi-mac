using System.Text;
using HakchiMac.Usb;

namespace HakchiMac.Clovershell;

public sealed class CloverException(string message) : Exception(message);

/// <summary>
/// Cliente mínimo de Clovershell (el shell que expone el kernel de RAM de hakchi).
/// Protocolo: tramas cmd(1) + arg(1) + len(2 LE) + payload sobre endpoints
/// 0x81 (IN) / 0x01 (OUT).
/// </summary>
public sealed class CloverClient : IDisposable
{
    private const ushort Vid = 0x1F3A;
    private const ushort Pid = 0xEFE8;

    private enum Cmd : byte
    {
        Ping = 0,
        Pong = 1,
        ShellNewReq = 2,
        ShellNewResp = 3,
        ShellIn = 4,
        ShellOut = 5,
        ShellClosed = 6,
        ShellKill = 7,
        ShellKillAll = 8,
        ExecNewReq = 9,
        ExecNewResp = 10,
        ExecPid = 11,
        ExecStdin = 12,
        ExecStdout = 13,
        ExecStderr = 14,
        ExecResult = 15,
        ExecKill = 16,
        ExecKillAll = 17,
        ExecStdinFlowStat = 18,
        ExecStdinFlowStatReq = 19
    }

    private sealed class ExecSession
    {
        public required string Command;
        public int Id = -1;
        public Stream? Stdin;
        public Stream? Stdout;
        public Stream? Stderr;
        public int Result;
        public bool Finished;
        public bool Disconnected;
        public int Queued;
        public int PipeSize;
        public readonly ManualResetEventSlim Started = new(false);
        public readonly ManualResetEventSlim Done = new(false);
        public readonly ManualResetEventSlim Stat = new(false);
    }

    private readonly IUsbTransport _usb;
    private readonly object _rxGate = new();
    private readonly List<byte> _rx = [];
    private readonly List<ExecSession> _pending = [];
    private readonly Dictionary<byte, ExecSession> _sessions = [];
    private readonly ManualResetEventSlim _pong = new(false);

    private byte[]? _pingPayload;
    private Thread? _reader;
    private volatile bool _online;

    public CloverClient() : this(new LibUsbTransport()) { }

    public CloverClient(IUsbTransport usb) => _usb = usb;

    public bool IsOnline => _online;
    public IReadOnlyList<UsbEndpoint> Endpoints => _usb.Endpoints;

    public bool Connect()
    {
        Close();

        if (!_usb.Open(Vid, Pid))
            throw new CloverException("no se pudo abrir la consola (¿está en Clovershell?)");

        var inEp = _usb.Endpoints.FirstOrDefault(e => e.IsIn)?.Address ?? 0;
        var outEp = _usb.Endpoints.FirstOrDefault(e => !e.IsIn)?.Address ?? 0;

        if (inEp != 0x81 || outEp != 0x01)
            throw new CloverException($"endpoints inesperados: IN=0x{inEp:X2} OUT=0x{outEp:X2}");

        _online = true;
        _reader = new Thread(ReaderLoop)
        {
            IsBackground = true,
            Name = "clover-reader"
        };
        _reader.Start();

        // Cierra sesiones colgadas de un uso anterior.
        WriteFrame(Cmd.ExecKillAll, 0, []);
        WriteFrame(Cmd.ShellKillAll, 0, []);
        Thread.Sleep(150);
        return true;
    }

    public void Close()
    {
        _online = false;
        try { _reader?.Join(1000); } catch { }
        _reader = null;
        _usb.Close();
    }

    public int Ping()
    {
        var data = new byte[4];
        Random.Shared.NextBytes(data);

        _pingPayload = null;
        _pong.Reset();
        WriteFrame(Cmd.Ping, 0, data);

        if (!_pong.Wait(1000)) return -1;
        return _pingPayload is not null && _pingPayload.SequenceEqual(data) ? 0 : -1;
    }

    public int Execute(
        string command,
        Stream? stdin = null,
        Stream? stdout = null,
        Stream? stderr = null,
        int timeoutMs = 0,
        bool waitForResult = true)
    {
        if (!_online) throw new CloverException("clovershell offline");

        var session = new ExecSession
        {
            Command = command,
            Stdin = stdin,
            Stdout = stdout,
            Stderr = stderr
        };

        lock (_pending) _pending.Add(session);
        WriteFrame(Cmd.ExecNewReq, 0, Encoding.UTF8.GetBytes(command));

        if (!session.Started.Wait(3000))
        {
            lock (_pending) _pending.Remove(session);
            throw new CloverException("exec request timeout");
        }

        try
        {
            if (stdin is not null) StreamStdin(session);

            if (!waitForResult)
            {
                Thread.Sleep(400);
                return 0;
            }

            if (timeoutMs > 0)
            {
                if (!session.Done.Wait(timeoutMs))
                    throw new CloverException("exec read timeout");
            }
            else
            {
                session.Done.Wait();
            }

            if (session.Disconnected)
                throw new CloverException("conexión perdida durante el comando");

            return session.Result;
        }
        finally
        {
            lock (_sessions) _sessions.Remove((byte)session.Id);
        }
    }

    public string ExecuteSimple(string command, int timeoutMs = 5000)
    {
        using var stdout = new MemoryStream();
        using var stderr = new MemoryStream();
        Execute(command, null, stdout, stderr, timeoutMs);
        return Encoding.UTF8.GetString(stdout.ToArray()).Trim();
    }

    // ---- stdin con control de flujo ------------------------------------

    private void StreamStdin(ExecSession session)
    {
        var buffer = new byte[8 * 1024];
        long sentSinceCheck = 0;
        int read;

        while ((read = session.Stdin!.Read(buffer, 0, buffer.Length)) > 0)
        {
            WriteFrame(Cmd.ExecStdin, (byte)session.Id, buffer[..read]);
            sentSinceCheck += read;

            if (sentSinceCheck > 32 * 1024)
            {
                Throttle(session);
                sentSinceCheck = 0;
            }
        }

        WriteFrame(Cmd.ExecStdin, (byte)session.Id, []);
    }

    private void Throttle(ExecSession session)
    {
        for (var attempt = 0; attempt < 50; attempt++)
        {
            session.Stat.Reset();
            WriteFrame(Cmd.ExecStdinFlowStatReq, (byte)session.Id, []);

            if (!session.Stat.Wait(100)) continue;
            if (session.Queued <= 16 * 1024) return;

            Thread.Sleep(20);
        }
    }

    // ---- lectura y framing ---------------------------------------------

    private void ReaderLoop()
    {
        var buffer = new byte[64 * 1024];

        try
        {
        while (_online)
        {
            int count;
            try
            {
                count = _usb.Read(buffer, 0, buffer.Length, 200);
            }
            catch (UsbException ex) when (ex.Code == -7)
            {
                continue;
            }
            catch
            {
                break;
            }

            if (count <= 0) continue;

            lock (_rxGate)
            {
                for (var i = 0; i < count; i++) _rx.Add(buffer[i]);
                ParseFrames();
            }
        }
        }
        finally
        {
            _online = false;
            lock (_sessions)
            {
                foreach (var session in _sessions.Values)
                {
                    session.Disconnected = true;
                    session.Done.Set();
                }
                _sessions.Clear();
            }
            lock (_pending)
            {
                foreach (var session in _pending) session.Started.Set();
            }
        }
    }

    private void ParseFrames()
    {
        while (_rx.Count >= 4)
        {
            var length = _rx[2] | (_rx[3] << 8);
            if (_rx.Count < 4 + length) break;

            var cmd = (Cmd)_rx[0];
            var arg = _rx[1];
            var payload = new byte[length];
            if (length > 0) _rx.CopyTo(4, payload, 0, length);
            _rx.RemoveRange(0, 4 + length);

            Dispatch(cmd, arg, payload);
        }
    }

    private void Dispatch(Cmd cmd, byte arg, byte[] payload)
    {
        switch (cmd)
        {
            case Cmd.Pong:
                _pingPayload = payload;
                _pong.Set();
                break;

            case Cmd.ExecNewResp:
            {
                var command = Encoding.UTF8.GetString(payload);
                ExecSession? session;
                lock (_pending)
                {
                    session = _pending.FirstOrDefault(s => s.Id < 0 && s.Command == command);
                    if (session is not null) _pending.Remove(session);
                }
                if (session is null) break;

                session.Id = arg;
                lock (_sessions) _sessions[(byte)arg] = session;
                session.Started.Set();
                break;
            }

            case Cmd.ExecStdout:
                if (TrySession(arg, out var outSession) && outSession is not null)
                    outSession.Stdout?.Write(payload, 0, payload.Length);
                break;

            case Cmd.ExecStderr:
                if (TrySession(arg, out var errSession) && errSession is not null)
                    errSession.Stderr?.Write(payload, 0, payload.Length);
                break;

            case Cmd.ExecResult:
                if (TrySession(arg, out var doneSession) && doneSession is not null)
                {
                    doneSession.Result = payload.Length > 0 ? payload[0] : -1;
                    doneSession.Finished = true;
                    doneSession.Done.Set();
                }
                break;

            case Cmd.ExecStdinFlowStat:
                if (TrySession(arg, out var statSession) && statSession is not null && payload.Length >= 8)
                {
                    statSession.Queued = payload[0] | (payload[1] << 8) | (payload[2] << 16) | (payload[3] << 24);
                    statSession.PipeSize = payload[4] | (payload[5] << 8) | (payload[6] << 16) | (payload[7] << 24);
                    statSession.Stat.Set();
                }
                break;
        }
    }

    private bool TrySession(byte id, out ExecSession? session)
    {
        lock (_sessions) return _sessions.TryGetValue(id, out session);
    }

    // ---- escritura -----------------------------------------------------

    private void WriteFrame(Cmd cmd, byte arg, byte[] payload)
    {
        if (!_online) throw new CloverException("clovershell offline");

        var frame = new byte[payload.Length + 4];
        frame[0] = (byte)cmd;
        frame[1] = arg;
        frame[2] = (byte)(payload.Length & 0xFF);
        frame[3] = (byte)((payload.Length >> 8) & 0xFF);
        if (payload.Length > 0) Array.Copy(payload, 0, frame, 4, payload.Length);

        var pos = 0;
        var retries = 0;

        while (pos < frame.Length)
        {
            try
            {
                pos += _usb.Write(frame, pos, frame.Length - pos, 1000);
            }
            catch (UsbException ex) when (ex.Code == -7)
            {
                if (++retries > 10) throw new CloverException("USB write timeout");
                Thread.Sleep(50);
            }
        }
    }

    public void Dispose() => Close();
}
