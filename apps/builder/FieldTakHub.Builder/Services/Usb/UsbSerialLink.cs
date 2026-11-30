using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace FieldTakHub.Builder.Services.Usb
{
    /// <summary>Port COM z rejestru: nazwa („COM7”) i nazwa urządzenia sterownika („\Device\Silabser0”).</summary>
    internal sealed record SerialPortEntry(string Port, string Device);

    /// <summary>
    /// Port szeregowy płytki przez Win32: 115200 8N1, DTR i RTS włączone (jak Meshtastic CLI i aplikacja Meshtastic —
    /// płytki ESP32 z układem USB nie restartują się, płytki nRF52 wysyłają dane dopiero przy DTR).
    /// </summary>
    internal sealed class UsbSerialLink : IDisposable
    {
        public const int ErrorFileNotFound = 2;
        public const int ErrorPathNotFound = 3;
        public const int ErrorAccessDenied = 5;
        public const int ErrorSharingViolation = 32;

        private const uint GenericRead = 0x80000000;
        private const uint GenericWrite = 0x40000000;
        private const uint OpenExisting = 3;
        private const uint PurgeRxClear = 0x0008;
        private const uint PurgeTxClear = 0x0004;

        [StructLayout(LayoutKind.Sequential)]
        private struct Dcb
        {
            public uint DCBlength;
            public uint BaudRate;
            public uint Flags;
            public ushort wReserved;
            public ushort XonLim;
            public ushort XoffLim;
            public byte ByteSize;
            public byte Parity;
            public byte StopBits;
            public byte XonChar;
            public byte XoffChar;
            public byte ErrorChar;
            public byte EofChar;
            public byte EvtChar;
            public ushort wReserved1;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct CommTimeouts
        {
            public uint ReadIntervalTimeout;
            public uint ReadTotalTimeoutMultiplier;
            public uint ReadTotalTimeoutConstant;
            public uint WriteTotalTimeoutMultiplier;
            public uint WriteTotalTimeoutConstant;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateFileW(string lpFileName, uint dwDesiredAccess, uint dwShareMode, IntPtr lpSecurityAttributes, uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetCommState(IntPtr hFile, ref Dcb lpDCB);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetCommState(IntPtr hFile, ref Dcb lpDCB);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetCommTimeouts(IntPtr hFile, ref CommTimeouts lpCommTimeouts);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool PurgeComm(IntPtr hFile, uint dwFlags);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool WriteFile(IntPtr hFile, byte[] lpBuffer, uint nNumberOfBytesToWrite, out uint lpNumberOfBytesWritten, IntPtr lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ReadFile(IntPtr hFile, byte[] lpBuffer, uint nNumberOfBytesToRead, out uint lpNumberOfBytesRead, IntPtr lpOverlapped);

        private IntPtr _handle;

        public string Port { get; }

        private UsbSerialLink(string port, IntPtr handle)
        {
            Port = port;
            _handle = handle;
        }

        /// <summary>Porty COM z rejestru, po numerze. Błąd odczytu rejestru — pusta lista.</summary>
        public static List<SerialPortEntry> Ports()
        {
            var list = new List<SerialPortEntry>();
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DEVICEMAP\SERIALCOMM");
                if (key != null)
                {
                    foreach (string device in key.GetValueNames())
                    {
                        string port = key.GetValue(device)?.ToString()?.Trim() ?? "";
                        if (port.Length > 0 && list.All(p => !string.Equals(p.Port, port, StringComparison.OrdinalIgnoreCase)))
                            list.Add(new SerialPortEntry(port, device));
                    }
                }
            }
            catch (System.Security.SecurityException) { }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
            return list.OrderBy(p => PortNumber(p.Port)).ThenBy(p => p.Port, StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static int PortNumber(string port) =>
            port.StartsWith("COM", StringComparison.OrdinalIgnoreCase) &&
            int.TryParse(port.Substring(3), NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : 9999;

        /// <summary>Otwiera port na wyłączność; null i kod błędu Windows, gdy się nie da (5 — port zajęty, 2 — portu nie ma).</summary>
        public static UsbSerialLink? Open(string port, out int error)
        {
            error = 0;
            IntPtr handle = CreateFileW(@"\\.\" + port, GenericRead | GenericWrite, 0, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
            if (handle == IntPtr.Zero || handle == new IntPtr(-1))
            {
                error = Marshal.GetLastWin32Error();
                return null;
            }

            var dcb = new Dcb { DCBlength = (uint)Marshal.SizeOf<Dcb>() };
            if (GetCommState(handle, ref dcb))
            {
                dcb.BaudRate = 115200;
                dcb.ByteSize = 8;
                dcb.Parity = 0;
                dcb.StopBits = 0;
                // fBinary, DTR_CONTROL_ENABLE, RTS_CONTROL_ENABLE.
                dcb.Flags = 0x0001 | 0x0010 | 0x1000;
                SetCommState(handle, ref dcb);
            }
            var timeouts = new CommTimeouts
            {
                ReadIntervalTimeout = 35,
                ReadTotalTimeoutMultiplier = 5,
                ReadTotalTimeoutConstant = 120,
                WriteTotalTimeoutMultiplier = 5,
                WriteTotalTimeoutConstant = 500
            };
            SetCommTimeouts(handle, ref timeouts);
            PurgeComm(handle, PurgeRxClear | PurgeTxClear);
            return new UsbSerialLink(port, handle);
        }

        /// <summary>Zapis całej wiadomości; przerwany (kabel odłączony) — IOException.</summary>
        public void Write(byte[] bytes)
        {
            if (_handle == IntPtr.Zero) throw new IOException("port " + Port + " jest zamknięty");
            if (!WriteFile(_handle, bytes, (uint)bytes.Length, out uint written, IntPtr.Zero) || written != (uint)bytes.Length)
            {
                int error = Marshal.GetLastWin32Error();
                throw new IOException("zapis do " + Port + " przerwany (" + written.ToString(CultureInfo.InvariantCulture) + "/" +
                                      bytes.Length.ToString(CultureInfo.InvariantCulture) + " B, kod Windows " + error.ToString(CultureInfo.InvariantCulture) + ")");
            }
        }

        /// <summary>Odczyt tego, co przyszło (do ok. 120 ms czekania); 0 — nic. Port zniknął — IOException.</summary>
        public int Read(byte[] buffer)
        {
            if (_handle == IntPtr.Zero) throw new IOException("port " + Port + " jest zamknięty");
            if (!ReadFile(_handle, buffer, (uint)buffer.Length, out uint read, IntPtr.Zero))
            {
                int error = Marshal.GetLastWin32Error();
                throw new IOException("odczyt z " + Port + " przerwany (kod Windows " + error.ToString(CultureInfo.InvariantCulture) + ")");
            }
            return (int)read;
        }

        public void Dispose()
        {
            if (_handle != IntPtr.Zero)
            {
                CloseHandle(_handle);
                _handle = IntPtr.Zero;
            }
        }
    }
}
