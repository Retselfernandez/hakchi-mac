using System.Runtime.InteropServices;

namespace HakchiMac.Usb;

public sealed record UsbEndpoint(byte Address, ushort MaxPacket, byte Attributes, byte Interval)
{
    public bool IsIn => (Address & 0x80) != 0;
    public string Direction => IsIn ? "IN" : "OUT";

    public string TransferType => (Attributes & 0x03) switch
    {
        0 => "control",
        1 => "isochronous",
        2 => "bulk",
        3 => "interrupt",
        _ => "?"
    };
}

public sealed record UsbDeviceInfo(
    byte Bus,
    byte Address,
    ushort Vid,
    ushort Pid,
    byte DeviceClass,
    string Speed,
    string? Manufacturer,
    string? Product,
    string? Serial,
    IReadOnlyList<UsbEndpoint> Endpoints)
{
    public string Id => $"{Vid:x4}:{Pid:x4}";
    public bool Is(ushort vid, ushort pid) => Vid == vid && Pid == pid;
}

public sealed class UsbException(string message, int code) : Exception($"{message} ({LibUsb.ErrorName(code)})")
{
    public int Code { get; } = code;
}

public interface IUsbTransport : IDisposable
{
    bool IsOpen { get; }
    IReadOnlyList<UsbEndpoint> Endpoints { get; }
    bool Open(ushort vid, ushort pid);
    void Close();
    int Write(byte[] buffer, int offset, int count, int timeoutMs);
    int Read(byte[] buffer, int offset, int count, int timeoutMs);
}

internal static class Bootstrap
{
    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void Init() => LibUsb.EnsureLoaded();
}

public static class UsbBus
{    public static List<UsbDeviceInfo> Enumerate()
    {
        using var ctx = new UsbContext();
        var result = new List<UsbDeviceInfo>(ctx.Count);

        for (var i = 0; i < ctx.Count; i++)
        {
            try
            {
                result.Add(Describe(ctx.DeviceAt(i)));
            }
            catch
            {
                // A device can disappear mid-enumeration; skip it.
            }
        }

        return result;
    }

    public static bool Exists(ushort vid, ushort pid) =>
        Enumerate().Any(d => d.Is(vid, pid));

    private static UsbDeviceInfo Describe(IntPtr dev)
    {
        var rc = LibUsb.libusb_get_device_descriptor(dev, out var desc);
        if (rc != 0)
            throw new UsbException("libusb_get_device_descriptor", rc);

        string? manufacturer = null, product = null, serial = null;

        // Do not poke the console while it is in FEL: keep enumeration passive.
        if (desc.idVendor != 0x1F3A && LibUsb.libusb_open(dev, out var handle) == 0)
        {
            manufacturer = GetString(handle, desc.iManufacturer);
            product = GetString(handle, desc.iProduct);
            serial = GetString(handle, desc.iSerialNumber);
            LibUsb.libusb_close(handle);
        }

        return new UsbDeviceInfo(
            LibUsb.libusb_get_bus_number(dev),
            LibUsb.libusb_get_device_address(dev),
            desc.idVendor,
            desc.idProduct,
            desc.bDeviceClass,
            LibUsb.SpeedName(LibUsb.libusb_get_device_speed(dev)),
            manufacturer,
            product,
            serial,
            Endpoints(dev, desc.bNumConfigurations));
    }

    private static List<UsbEndpoint> Endpoints(IntPtr dev, byte configCount)
    {
        var result = new List<UsbEndpoint>();

        for (byte c = 0; c < configCount; c++)
        {
            if (LibUsb.libusb_get_config_descriptor(dev, c, out var cfgPtr) != 0)
                continue;

            try
            {
                var cfg = Marshal.PtrToStructure<LibUsb.ConfigDescriptor>(cfgPtr);

                for (var i = 0; i < cfg.bNumInterfaces; i++)
                {
                    var ifacePtr = IntPtr.Add(cfg.interfaces, i * Marshal.SizeOf<LibUsb.Interface>());
                    var iface = Marshal.PtrToStructure<LibUsb.Interface>(ifacePtr);

                    for (var a = 0; a < iface.num_altsetting; a++)
                    {
                        var altPtr = IntPtr.Add(iface.altsetting, a * Marshal.SizeOf<LibUsb.InterfaceDescriptor>());
                        var alt = Marshal.PtrToStructure<LibUsb.InterfaceDescriptor>(altPtr);

                        for (var e = 0; e < alt.bNumEndpoints; e++)
                        {
                            var epPtr = IntPtr.Add(alt.endpoint, e * Marshal.SizeOf<LibUsb.EndpointDescriptor>());
                            var ep = Marshal.PtrToStructure<LibUsb.EndpointDescriptor>(epPtr);
                            result.Add(new UsbEndpoint(ep.bEndpointAddress, ep.wMaxPacketSize, ep.bmAttributes, ep.bInterval));
                        }
                    }
                }
            }
            finally
            {
                LibUsb.libusb_free_config_descriptor(cfgPtr);
            }
        }

        return result;
    }

    private static string? GetString(IntPtr handle, byte index)
    {
        if (index == 0) return null;

        var buffer = new byte[255];
        var rc = LibUsb.libusb_get_string_descriptor_ascii(handle, index, buffer, buffer.Length);
        return rc <= 0 ? null : System.Text.Encoding.UTF8.GetString(buffer, 0, rc);
    }
}

internal sealed class UsbContext : IDisposable
{
    private IntPtr _ctx;
    private IntPtr _list;
    private bool _disposed;

    public int Count { get; }

    public UsbContext()
    {
        var rc = LibUsb.libusb_init(out _ctx);
        if (rc != 0)
            throw new UsbException("libusb_init", rc);

        var count = LibUsb.libusb_get_device_list(_ctx, out _list);
        if (count < 0)
            throw new UsbException("libusb_get_device_list", (int)count);

        Count = (int)count;
    }

    public IntPtr DeviceAt(int index) => Marshal.ReadIntPtr(_list, index * IntPtr.Size);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_list != IntPtr.Zero) LibUsb.libusb_free_device_list(_list, 1);
        if (_ctx != IntPtr.Zero) LibUsb.libusb_exit(_ctx);
    }
}

/// <summary>
/// Bulk-transfer transport over libusb-1.0. This replaces LibUsbDotNet's
/// Windows-only UsbDevice API used by the original FelLib.
/// </summary>
public sealed class LibUsbTransport : IUsbTransport
{
    private IntPtr _ctx;
    private IntPtr _handle = IntPtr.Zero;
    private byte _inEndpoint;
    private byte _outEndpoint;

    public bool IsOpen => _handle != IntPtr.Zero;
    public IReadOnlyList<UsbEndpoint> Endpoints { get; private set; } = [];
    public string? LastError { get; private set; }

    public bool Open(ushort vid, ushort pid)
    {
        Close();
        LastError = null;
        LibUsb.EnsureLoaded();

        var rc = LibUsb.libusb_init(out _ctx);
        if (rc != 0)
        {
            LastError = LibUsb.ErrorName(rc);
            return false;
        }

        var count = LibUsb.libusb_get_device_list(_ctx, out var list);
        if (count < 0)
        {
            LastError = LibUsb.ErrorName((int)count);
            return false;
        }

        try
        {
            IntPtr target = IntPtr.Zero;
            for (var i = 0; i < (int)count; i++)
            {
                var candidate = Marshal.ReadIntPtr(list, i * IntPtr.Size);
                if (LibUsb.libusb_get_device_descriptor(candidate, out var desc) != 0) continue;
                if (desc.idVendor == vid && desc.idProduct == pid)
                {
                    target = candidate;
                    break;
                }
            }

            if (target == IntPtr.Zero)
            {
                LastError = $"no device {vid:x4}:{pid:x4}";
                return false;
            }

            Endpoints = ReadEndpoints(target);

            rc = LibUsb.libusb_open(target, out _handle);
            if (rc != 0)
            {
                LastError = LibUsb.ErrorName(rc);
                _handle = IntPtr.Zero;
                return false;
            }
        }
        finally
        {
            LibUsb.libusb_free_device_list(list, 1);
        }

        // The device may already be configured; only a hard failure matters.
        var setCfg = LibUsb.libusb_set_configuration(_handle, 1);
        if (setCfg != 0 && setCfg != -6 /* BUSY */)
        {
            LastError = $"set_configuration: {LibUsb.ErrorName(setCfg)}";
            Close();
            return false;
        }

        var claim = LibUsb.libusb_claim_interface(_handle, 0);
        if (claim != 0)
        {
            LastError = $"claim_interface: {LibUsb.ErrorName(claim)}";
            Close();
            return false;
        }

        var inEp = Endpoints.FirstOrDefault(e => e.IsIn);
        var outEp = Endpoints.FirstOrDefault(e => !e.IsIn);
        if (inEp is null || outEp is null)
        {
            LastError = "device has no bulk IN/OUT endpoints";
            Close();
            return false;
        }

        _inEndpoint = inEp.Address;
        _outEndpoint = outEp.Address;
        return true;
    }

    public void Close()
    {
        if (_handle != IntPtr.Zero)
        {
            LibUsb.libusb_release_interface(_handle, 0);
            LibUsb.libusb_close(_handle);
            _handle = IntPtr.Zero;
        }

        if (_ctx != IntPtr.Zero)
        {
            LibUsb.libusb_exit(_ctx);
            _ctx = IntPtr.Zero;
        }

        Endpoints = [];
    }

    public int Write(byte[] buffer, int offset, int count, int timeoutMs)
    {
        EnsureOpen();
        var slice = new byte[count];
        Buffer.BlockCopy(buffer, offset, slice, 0, count);

        var rc = LibUsb.libusb_bulk_transfer(_handle, _outEndpoint, slice, count, out var transferred, (uint)timeoutMs);
        if (rc != 0) throw new UsbException("bulk write", rc);
        return transferred;
    }

    public int Read(byte[] buffer, int offset, int count, int timeoutMs)
    {
        EnsureOpen();
        var slice = new byte[count];

        var rc = LibUsb.libusb_bulk_transfer(_handle, _inEndpoint, slice, count, out var transferred, (uint)timeoutMs);
        if (rc != 0) throw new UsbException("bulk read", rc);
        Buffer.BlockCopy(slice, 0, buffer, offset, transferred);
        return transferred;
    }

    public void Dispose() => Close();

    private void EnsureOpen()
    {
        if (_handle == IntPtr.Zero)
            throw new InvalidOperationException("USB device is not open");
    }

    private static List<UsbEndpoint> ReadEndpoints(IntPtr dev)
    {
        var result = new List<UsbEndpoint>();

        if (LibUsb.libusb_get_config_descriptor(dev, 0, out var cfgPtr) != 0)
            return result;

        try
        {
            var cfg = Marshal.PtrToStructure<LibUsb.ConfigDescriptor>(cfgPtr);

            for (var i = 0; i < cfg.bNumInterfaces; i++)
            {
                var ifacePtr = IntPtr.Add(cfg.interfaces, i * Marshal.SizeOf<LibUsb.Interface>());
                var iface = Marshal.PtrToStructure<LibUsb.Interface>(ifacePtr);

                for (var a = 0; a < iface.num_altsetting; a++)
                {
                    var altPtr = IntPtr.Add(iface.altsetting, a * Marshal.SizeOf<LibUsb.InterfaceDescriptor>());
                    var alt = Marshal.PtrToStructure<LibUsb.InterfaceDescriptor>(altPtr);

                    for (var e = 0; e < alt.bNumEndpoints; e++)
                    {
                        var epPtr = IntPtr.Add(alt.endpoint, e * Marshal.SizeOf<LibUsb.EndpointDescriptor>());
                        var ep = Marshal.PtrToStructure<LibUsb.EndpointDescriptor>(epPtr);
                        result.Add(new UsbEndpoint(ep.bEndpointAddress, ep.wMaxPacketSize, ep.bmAttributes, ep.bInterval));
                    }
                }
            }
        }
        finally
        {
            LibUsb.libusb_free_config_descriptor(cfgPtr);
        }

        return result;
    }
}
