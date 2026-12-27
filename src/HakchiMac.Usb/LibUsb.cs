using System.Reflection;
using System.Runtime.InteropServices;

namespace HakchiMac.Usb;

/// <summary>
/// Minimal libusb-1.0 binding: enough to enumerate devices, open them,
/// claim an interface and do bulk transfers. This is the same surface that
/// FelLib's Fel.cs needs, so whatever works here will work for the port.
/// </summary>
public static class LibUsb
{
    private const string Lib = "libusb-1.0";
    private static bool _resolverInstalled;

    public static void EnsureLoaded()
    {
        if (_resolverInstalled) return;
        _resolverInstalled = true;
        NativeLibrary.SetDllImportResolver(typeof(LibUsb).Assembly, Resolve);
        // Force a call so a missing library fails here, not mid-operation.
        var n = libusb_error_name(0);
        _ = Marshal.PtrToStringAnsi(n);
    }

    private static IntPtr Resolve(string name, Assembly assembly, DllImportSearchPath? searchPath)
    {
        if (name != Lib) return IntPtr.Zero;

        string[] candidates =
        [
            "/opt/homebrew/lib/libusb-1.0.dylib",   // Apple Silicon
            "/usr/local/lib/libusb-1.0.dylib",      // Intel
            "/opt/local/lib/libusb-1.0.dylib",      // MacPorts
            "libusb-1.0.dylib",
            "libusb-1.0.0.dylib",
            "libusb-1.0"
        ];

        foreach (var candidate in candidates)
            if (NativeLibrary.TryLoad(candidate, out var handle))
                return handle;

        throw new DllNotFoundException(
            "libusb-1.0 not found. Install it with: brew install libusb");
    }

    // ---- structs -------------------------------------------------------

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct DeviceDescriptor
    {
        public byte bLength;
        public byte bDescriptorType;
        public ushort bcdUSB;
        public byte bDeviceClass;
        public byte bDeviceSubClass;
        public byte bDeviceProtocol;
        public byte bMaxPacketSize0;
        public ushort idVendor;
        public ushort idProduct;
        public ushort bcdDevice;
        public byte iManufacturer;
        public byte iProduct;
        public byte iSerialNumber;
        public byte bNumConfigurations;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct ConfigDescriptor
    {
        public byte bLength;
        public byte bDescriptorType;
        public ushort wTotalLength;
        public byte bNumInterfaces;
        public byte bConfigurationValue;
        public byte iConfiguration;
        public byte bmAttributes;
        public byte MaxPower;
        public IntPtr interfaces;
        public IntPtr extra;
        public int extra_length;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Interface
    {
        public IntPtr altsetting;
        public int num_altsetting;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct InterfaceDescriptor
    {
        public byte bLength;
        public byte bDescriptorType;
        public byte bInterfaceNumber;
        public byte bAlternateSetting;
        public byte bNumEndpoints;
        public byte bInterfaceClass;
        public byte bInterfaceSubClass;
        public byte bInterfaceProtocol;
        public byte iInterface;
        public IntPtr endpoint;
        public IntPtr extra;
        public int extra_length;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct EndpointDescriptor
    {
        public byte bLength;
        public byte bDescriptorType;
        public byte bEndpointAddress;
        public byte bmAttributes;
        public ushort wMaxPacketSize;
        public byte bInterval;
        public byte bRefresh;
        public byte bSynchAddress;
        public IntPtr extra;
        public int extra_length;
    }

    // ---- enums / helpers ----------------------------------------------

    [StructLayout(LayoutKind.Sequential)]
    public struct Version
    {
        public ushort major;
        public ushort minor;
        public ushort micro;
        public ushort nano;
        public IntPtr rc;
        public IntPtr describe;
    }

    public static string ErrorName(int code)
    {
        var ptr = libusb_error_name(code);
        return Marshal.PtrToStringAnsi(ptr) ?? $"error {code}";
    }

    public static string SpeedName(int speed) => speed switch
    {
        1 => "low (1.5Mb)",
        2 => "full (12Mb)",
        3 => "high (480Mb)",
        4 => "super (5Gb)",
        _ => "unknown"
    };

    // ---- P/Invoke ------------------------------------------------------

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    public static extern int libusb_init(out IntPtr ctx);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    public static extern void libusb_exit(IntPtr ctx);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    public static extern nint libusb_get_device_list(IntPtr ctx, out IntPtr list);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    public static extern void libusb_free_device_list(IntPtr list, int unrefDevices);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    public static extern int libusb_get_device_descriptor(IntPtr dev, out DeviceDescriptor desc);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    public static extern int libusb_get_config_descriptor(IntPtr dev, byte configIndex, out IntPtr config);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    public static extern void libusb_free_config_descriptor(IntPtr config);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    public static extern int libusb_open(IntPtr dev, out IntPtr handle);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    public static extern void libusb_close(IntPtr handle);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    public static extern int libusb_set_configuration(IntPtr handle, int configuration);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    public static extern int libusb_claim_interface(IntPtr handle, int interfaceNumber);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    public static extern int libusb_release_interface(IntPtr handle, int interfaceNumber);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    public static extern int libusb_get_string_descriptor_ascii(
        IntPtr handle, byte descIndex, byte[] data, int length);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    public static extern int libusb_bulk_transfer(
        IntPtr handle, byte endpoint, byte[] data, int length, out int transferred, uint timeout);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    public static extern byte libusb_get_bus_number(IntPtr dev);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    public static extern byte libusb_get_device_address(IntPtr dev);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    public static extern int libusb_get_device_speed(IntPtr dev);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    public static extern IntPtr libusb_get_version();

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr libusb_error_name(int code);
}
