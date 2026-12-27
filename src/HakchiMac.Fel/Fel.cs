// Ported from FelLib (https://github.com/TeamShinkansen/FelLib), GPL-3.0.
// The only change is the USB layer: LibUsbDotNet's Windows-only UsbDevice API
// is replaced by HakchiMac.Usb.IUsbTransport (libusb-1.0, works on macOS).

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Runtime.InteropServices;
using HakchiMac.Usb;
using HakchiMac.Fel.UMassBbb;

namespace HakchiMac.Fel
{
    public class Fel : IDisposable
    {
        public delegate void WriteLineHandler(string message);
        public event WriteLineHandler WriteLine;

        public byte[] Fes1Bin;
        byte[] uBootBin;

        public enum CurrentAction { RunningCommand, ReadingMemory, WritingMemory }
        public delegate void OnFelProgress(CurrentAction action, string command);

        readonly IUsbTransport usb;
        const int ReadTimeout = 1000;
        const int WriteTimeout = 1000;
        public const int MaxBulkSize = 0x10000;
        UInt16 vid = 0x1F3A, pid = 0xEFE8;
        bool DramInitDone = false;
        bool isFel;

        int cmdOffset = -1;
        public const UInt32 fes1_base_m = 0x2000;
        public const UInt32 dram_base = 0x40000000;
        public const UInt32 uboot_base_m = dram_base + 0x7000000u;
        public const UInt32 uboot_base_f = 0x100000u;
        public const UInt32 sector_size = 0x20000u;
        public const UInt32 uboot_maxsize_f = (sector_size * 0x10);
        public const UInt32 kernel_base_f = sector_size * 0x30;
        public const UInt32 kernel_max_size = sector_size * 0x20;
        public const UInt32 transfer_base_m = dram_base + 0x7400000u;
        public const UInt32 transfer_max_size = sector_size * 0x100;
        const string fastboot = "efex_test";

        public Fel() : this(new LibUsbTransport()) { }

        public Fel(IUsbTransport transport)
        {
            usb = transport ?? throw new ArgumentNullException(nameof(transport));
        }

        public bool IsOpen => usb.IsOpen;
        public IReadOnlyList<UsbEndpoint> Endpoints => usb.Endpoints;

        public byte[] UBootBin
        {
            get => uBootBin;
            set
            {
                uBootBin = value;
                var prefix = "bootcmd=";
                for (int i = 0; i < uBootBin.Length - prefix.Length; i++)
                    if (Encoding.ASCII.GetString(uBootBin, i, prefix.Length) == prefix)
                    {
                        cmdOffset = i + prefix.Length;
                        break;
                    }
            }
        }

        public static bool DeviceExists(UInt16 vid = 0x1F3A, UInt16 pid = 0xEFE8)
        {
            try
            {
                return UsbBus.Exists(vid, pid);
            }
            catch (Exception)
            {
                return false;
            }
        }

        public bool Open(UInt16 vid = 0x1F3A, UInt16 pid = 0xEFE8, bool isFel = true)
        {
            try
            {
                this.vid = vid;
                this.pid = pid;
                Close();

                if (!usb.Open(vid, pid))
                {
                    WriteLine?.Invoke($"No se pudo abrir {vid:x4}:{pid:x4} ({(usb as LibUsbTransport)?.LastError ?? "error"})");
                    return false;
                }

                int inEndp = -1;
                int outEndp = -1;
                WriteLine?.Invoke("Checking USB endpoints...");
                foreach (var endp in usb.Endpoints)
                {
                    if (endp.IsIn)
                    {
                        inEndp = endp.Address;
                        WriteLine?.Invoke("IN endpoint found: " + inEndp);
                        WriteLine?.Invoke("IN endpoint maxsize: " + endp.MaxPacket);
                    }
                    else
                    {
                        outEndp = endp.Address;
                        WriteLine?.Invoke("OUT endpoint found: " + outEndp);
                        WriteLine?.Invoke("OUT endpoint maxsize: " + endp.MaxPacket);
                    }
                }

                this.isFel = isFel;
                return isFel ? OpenFel(inEndp, outEndp) : OpenBurn(inEndp, outEndp);
            }
            catch (Exception ex)
            {
                WriteLine?.Invoke("Error: " + ex.Message);
                Close();
                return false;
            }
        }

        bool OpenFel(int inEndp, int outEndp)
        {
            if (inEndp != 0x82 || outEndp != 0x01)
            {
                WriteLine?.Invoke("Uncorrect FEL device/mode");
                return false;
            }

            WriteLine?.Invoke("Trying to verify device");
            var info = VerifyDevice();
            if (info.Board != 0x00166700)
            {
                WriteLine?.Invoke("Invalid board ID: 0x" + info.Board.ToString("X8"));
                return false;
            }

            return true;
        }

        bool OpenBurn(int inEndp, int outEndp)
        {
            if (inEndp != 0x81 || outEndp != 0x02)
            {
                WriteLine?.Invoke("Device not in burn mode");
                return false;
            }

            return true;
        }

        public void Close()
        {
            usb.Close();
        }

        private void WriteToUSB(byte[] buffer)
        {
            WriteLine?.Invoke(string.Format("-> {0} bytes", buffer.Length));
            int pos = 0;
            while (pos < buffer.Length)
            {
                int l = usb.Write(buffer, pos, buffer.Length - pos, WriteTimeout);
                if (l <= 0)
                    throw new Exception("Can't write to USB");
                pos += l;
            }
        }

        private int ReadFromUSB(byte[] buffer, int offset, int length)
        {
            var l = usb.Read(buffer, offset, length, ReadTimeout);
            if (l <= 0)
                throw new Exception("USB read error");
            WriteLine?.Invoke(string.Format("<- {0} bytes", l));
            return l;
        }

        private byte[] ReadFromUSB(UInt32 length)
        {
            var result = new byte[length];
            int pos = 0;
            while (pos < length)
            {
                pos += ReadFromUSB(result, pos, (int)(length - pos));
            }
            return result;
        }

        private void FelWrite(byte[] buffer)
        {
            if (!isFel) throw new InvalidOperationException("Not operating in FEL mode");
            var req = new AWUSBRequest();
            req.Cmd = AWUSBRequest.RequestType.AW_USB_WRITE;
            req.Len = (uint)buffer.Length;
            WriteToUSB(req.Data);
            WriteToUSB(buffer);
            var resp = new AWUSBResponse(ReadFromUSB(13));
            if (resp.CswStatus != 0) throw new FelException("FEL write error");
        }

        private byte[] FelRead(UInt32 length)
        {
            if (!isFel) throw new InvalidOperationException("Not operating in FEL mode");
            var req = new AWUSBRequest();
            req.Cmd = AWUSBRequest.RequestType.AW_USB_READ;
            req.Len = length;
            WriteToUSB(req.Data);

            var result = ReadFromUSB(length);
            var resp = new AWUSBResponse(ReadFromUSB(13));
            if (resp.CswStatus != 0) throw new FelException("FEL read error");
            return result;
        }

        private void FelRequest(AWFELStandardRequest.RequestType command)
        {
            var req = new AWFELStandardRequest();
            req.Cmd = command;
            FelWrite(req.Data);
        }

        private void FelRequest(AWFELStandardRequest.RequestType command, UInt32 address, UInt32 length)
        {
            var req = new AWFELMessage();
            req.Cmd = command;
            req.Address = address;
            req.Len = length;
            FelWrite(req.Data);
        }

        public AWFELVerifyDeviceResponse VerifyDevice()
        {
            FelRequest(AWFELStandardRequest.RequestType.FEL_VERIFY_DEVICE);
            byte[] resp;
            try
            {
                resp = FelRead(32);
            }
            catch
            {
                resp = new byte[32];
            }
            // Status response is mandatory: read it before returning.
            _ = new AWFELStatusResponse(FelRead(8));
            return new AWFELVerifyDeviceResponse(resp);
        }

        public void WriteMemory(UInt32 address, byte[] buffer, OnFelProgress callback = null)
        {
            if (address >= dram_base)
                InitDram();

            UInt32 length = (UInt32)buffer.Length;
            if (length != (length & ~((UInt32)3)))
            {
                length = (length + 3) & ~((UInt32)3);
                var newBuffer = new byte[length];
                Array.Copy(buffer, 0, newBuffer, 0, buffer.Length);
                buffer = newBuffer;
            }

            int pos = 0;
            while (pos < buffer.Length)
            {
                callback?.Invoke(CurrentAction.WritingMemory, null);
                var buf = new byte[Math.Min(buffer.Length - pos, MaxBulkSize)];
                Array.Copy(buffer, pos, buf, 0, buf.Length);
                FelRequest(AWFELStandardRequest.RequestType.FEL_DOWNLOAD, (UInt32)(address + pos), (uint)buf.Length);
                FelWrite(buf);
                var status = new AWFELStatusResponse(FelRead(8));
                if (status.State != 0) throw new FelException("FEL write error");
                pos += buf.Length;
            }
        }

        private byte[] ReadMemory(UInt32 address, UInt32 length, OnFelProgress callback = null, Action<long> byteProgress = null)
        {
            if (address >= dram_base)
                InitDram();

            length = (length + 3) & ~((UInt32)3);

            var result = new List<byte>();
            while (length > 0)
            {
                callback?.Invoke(CurrentAction.ReadingMemory, null);
                var l = Math.Min(length, MaxBulkSize);
                FelRequest(AWFELStandardRequest.RequestType.FEL_UPLOAD, address, l);
                var r = FelRead((UInt32)l);
                result.AddRange(r);
                byteProgress?.Invoke(result.Count);
                var status = new AWFELStatusResponse(FelRead(8));
                if (status.State != 0) throw new FelException("FEL read error");
                length -= l;
                address += l;
            }
            return result.ToArray();
        }

        public bool InitDram(bool force = false)
        {
            if (DramInitDone && !force) return true;
            const UInt32 testSize = 0x80;
            if (Fes1Bin == null || Fes1Bin.Length < testSize)
                throw new FelException("Can't init DRAM, incorrect Fes1 binary");
            var buf = ReadMemory((UInt32)(fes1_base_m + Fes1Bin.Length - testSize), testSize);
            var buf2 = new byte[testSize];
            Array.Copy(Fes1Bin, Fes1Bin.Length - buf.Length, buf2, 0, testSize);
            if (buf.SequenceEqual(buf2))
            {
                return DramInitDone = true;
            }
            WriteMemory(fes1_base_m, Fes1Bin);
            Exec(fes1_base_m);
            Thread.Sleep(2000);
            return DramInitDone = true;
        }

        public byte[] ReadFlash(UInt32 address, UInt32 length, OnFelProgress callback = null, Action<long> byteProgress = null)
        {
            var result = new List<byte>();
            string command;
            if ((address % sector_size) != 0)
                throw new FelException(string.Format("Invalid flash address : 0x{0:X8}", address));
            if ((length % sector_size) != 0)
                throw new FelException(string.Format("Invalid flash length: 0x{0:X8}", length));
            long done = 0;
            while (length > 0)
            {
                var reqLen = Math.Min(length, transfer_max_size);
                command = string.Format("sunxi_flash phy_read {0:x} {1:x} {2:x};{3}", transfer_base_m, address / sector_size, (int)Math.Floor((double)reqLen / (double)sector_size), fastboot);
                RunUbootCmd(command, false, callback);
                var buf = ReadMemory(transfer_base_m + address % sector_size, reqLen, callback, n => byteProgress?.Invoke(done + n));
                done += buf.Length;
                result.AddRange(buf);
                address += (uint)buf.Length;
                length -= (uint)buf.Length;
            }
            return result.ToArray();
        }

        public void WriteFlash(UInt32 address, byte[] buffer, OnFelProgress callback = null)
        {
            var length = (uint)buffer.Length;
            uint pos = 0;
            if ((address % sector_size) != 0)
                throw new FelException(string.Format("Invalid flash address : 0x{0:X8}", address));
            if ((length % sector_size) != 0)
                throw new FelException(string.Format("Invalid flash length: 0x{0:X8}", length));
            while (length > 0)
            {
                var wrLength = Math.Min(length, transfer_max_size / 8);
                var newBuf = new byte[wrLength];
                Array.Copy(buffer, pos, newBuf, 0, wrLength);
                WriteMemory(transfer_base_m, newBuf, callback);
                var command = string.Format("sunxi_flash phy_write {0:x} {1:x} {2:x};{3}", transfer_base_m, address / sector_size, (int)Math.Floor((double)wrLength / (double)sector_size), fastboot);
                RunUbootCmd(command, false, callback);
                pos += (uint)wrLength;
                address += (uint)wrLength;
                length -= (uint)wrLength;
            }
        }

        public void Exec(UInt32 address)
        {
            FelRequest(AWFELStandardRequest.RequestType.FEL_RUN, address, 0);
            var status = new AWFELStatusResponse(FelRead(8));
            if (status.State != 0) throw new FelException("FEL run error");
        }

        public void RunUbootCmd(string command, bool noreturn = false, OnFelProgress callback = null)
        {
            callback?.Invoke(CurrentAction.RunningCommand, command);
            if (cmdOffset < 0) throw new Exception("Invalid Uboot binary, command variable not found");
            const UInt32 testSize = 0x20;
            if (UBootBin == null || UBootBin.Length < testSize)
                throw new FelException("Can't init Uboot, incorrect Uboot binary");
            var buf = ReadMemory(uboot_base_m, testSize);
            var buf2 = new byte[testSize];
            Array.Copy(UBootBin, 0, buf2, 0, testSize);
            if (!buf.SequenceEqual(buf2))
                WriteMemory(uboot_base_m, UBootBin);
            var cmdBuff = Encoding.ASCII.GetBytes(command + "\0");
            WriteMemory((uint)(uboot_base_m + cmdOffset), cmdBuff);
            Exec((uint)uboot_base_m);
            if (noreturn) return;
            Close();
            for (int i = 0; i < 10; i++)
            {
                Thread.Sleep(500);
                callback?.Invoke(CurrentAction.RunningCommand, command);
            }
            int errorCount = 0;
            while (true)
            {
                if (!Open(vid, pid))
                {
                    errorCount++;
                    if (errorCount >= 10)
                    {
                        Close();
                        throw new Exception("No answer from device");
                    }
                    Thread.Sleep(2000);
                }
                else break;
            }
        }

        void EnsureOpen()
        {
            if (!usb.IsOpen)
                throw new InvalidOperationException("Not connected");
        }

        // https://stackoverflow.com/a/3278956
        byte[] StructToBytes<T>(T str) where T : struct
        {
            int size = Marshal.SizeOf(str);
            byte[] arr = new byte[size];

            IntPtr ptr = Marshal.AllocHGlobal(size);
            Marshal.StructureToPtr(str, ptr, false);
            Marshal.Copy(ptr, arr, 0, size);
            Marshal.DestroyStructure(ptr, typeof(T));
            Marshal.FreeHGlobal(ptr);
            return arr;
        }

        T BytesToStruct<T>(byte[] arr) where T : struct
        {
            int size = Marshal.SizeOf(typeof(T));
            IntPtr ptr = Marshal.AllocHGlobal(size);
            Marshal.Copy(arr, 0, ptr, size);
            T str = (T)Marshal.PtrToStructure(ptr, typeof(T));
            Marshal.FreeHGlobal(ptr);
            return str;
        }

        string SendBurnHandshake(byte op)
        {
            EnsureOpen();
            if (isFel) throw new InvalidOperationException("Not operating in burn mode");
            CommandBlockWrapper cbw = CommandBlockWrapper.Create(true);
            cbw.dCBWTag = 0x4b485348 + (uint)op;
            cbw.dCBWDataTransferLength = 32;
            cbw.bCBWCBLength = 2;
            cbw.CBWCB[0] = 0xf8;
            cbw.CBWCB[1] = op;
            WriteToUSB(StructToBytes(cbw));

            byte[] handshakeResponse = ReadFromUSB(32);

            byte[] cswBytes = ReadFromUSB((uint)Marshal.SizeOf(typeof(CommandStatusWrapper)));
            CommandStatusWrapper csw = BytesToStruct<CommandStatusWrapper>(cswBytes);

            if (csw.dCSWSignature != CommandStatusWrapper.SIGNATURE) return null;
            if (csw.dCSWTag != cbw.dCBWTag) return null;
            if (csw.bCSWStatus != 0) return null;

            return Encoding.ASCII.GetString(handshakeResponse).TrimEnd('\0');
        }

        public bool UsbUpdateProbe() => SendBurnHandshake(0) == "usb_update_probe_ok";

        public bool UsbUpdateExit() => SendBurnHandshake(1) == "usb_update_exit";

        public bool UsbUpdateEnterFel() => SendBurnHandshake(2) == "usb_update_efex";

        public void Dispose() => Close();
    }
}
