// Win32 display APIs: mode enumeration/switching (GDI) and scaling via the
// Windows display configuration (CCD) API. Vendor-neutral.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace StretchRes
{
    public enum ScaleMode { FullPanel, PreserveAspect, Centered, Integer }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
        public int dmFields;
        public int dmPositionX, dmPositionY;
        public int dmDisplayOrientation, dmDisplayFixedOutput;
        public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
        public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct DISPLAY_DEVICE
    {
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }

    public enum GpuVendor { Unknown, Amd, Nvidia, Intel }

    public class DisplayInfo
    {
        public string GdiName;        // \\.\DISPLAY1
        public string AdapterName;    // "AMD Radeon RX 7800 XT"
        public string MonitorName;    // friendly EDID name from CCD
        public GpuVendor Vendor;
        public bool Primary;
        public int Width, Height, Hz;
        public override string ToString()
        {
            return string.Format("{0}  {1} on {2}{3}  [{4}x{5} @ {6}Hz]", GdiName.Replace(@"\\.\", ""),
                string.IsNullOrEmpty(MonitorName) ? "Monitor" : MonitorName, AdapterName,
                Primary ? " (primary)" : "", Width, Height, Hz);
        }
    }

    public struct Mode : IComparable<Mode>
    {
        public int Width, Height, Hz;
        public override string ToString() { return string.Format("{0} x {1} @ {2} Hz", Width, Height, Hz); }
        public int CompareTo(Mode o)
        {
            if (Width != o.Width) return o.Width.CompareTo(Width);
            if (Height != o.Height) return o.Height.CompareTo(Height);
            return o.Hz.CompareTo(Hz);
        }
    }

    public static class Native
    {
        const int ENUM_CURRENT_SETTINGS = -1;
        const int DISPLAY_DEVICE_ATTACHED_TO_DESKTOP = 1, DISPLAY_DEVICE_PRIMARY_DEVICE = 4;
        const int DM_BITSPERPEL = 0x40000, DM_PELSWIDTH = 0x80000, DM_PELSHEIGHT = 0x100000, DM_DISPLAYFREQUENCY = 0x400000;
        const int CDS_UPDATEREGISTRY = 1;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern bool EnumDisplayDevices(string lpDevice, int iDevNum, ref DISPLAY_DEVICE dd, int flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern bool EnumDisplaySettingsEx(string name, int mode, ref DEVMODE dm, int flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int ChangeDisplaySettingsEx(string name, ref DEVMODE dm, IntPtr hwnd, int flags, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int ChangeDisplaySettingsEx(string name, IntPtr dm, IntPtr hwnd, int flags, IntPtr lParam);

        static DEVMODE NewDevMode()
        {
            var dm = new DEVMODE();
            dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
            return dm;
        }

        public static List<DisplayInfo> GetDisplays()
        {
            var names = GetMonitorNames();
            var list = new List<DisplayInfo>();
            var dd = new DISPLAY_DEVICE(); dd.cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE));
            for (int i = 0; EnumDisplayDevices(null, i, ref dd, 0); i++)
            {
                if ((dd.StateFlags & DISPLAY_DEVICE_ATTACHED_TO_DESKTOP) != 0)
                {
                    var d = new DisplayInfo();
                    d.GdiName = dd.DeviceName;
                    d.AdapterName = dd.DeviceString;
                    d.Primary = (dd.StateFlags & DISPLAY_DEVICE_PRIMARY_DEVICE) != 0;
                    string id = (dd.DeviceID ?? "").ToUpperInvariant();
                    d.Vendor = id.Contains("VEN_1002") ? GpuVendor.Amd : id.Contains("VEN_10DE") ? GpuVendor.Nvidia :
                               id.Contains("VEN_8086") ? GpuVendor.Intel : GpuVendor.Unknown;
                    string mn; if (names.TryGetValue(d.GdiName, out mn)) d.MonitorName = mn;
                    var m = GetCurrentMode(d.GdiName);
                    d.Width = m.Width; d.Height = m.Height; d.Hz = m.Hz;
                    list.Add(d);
                }
                dd = new DISPLAY_DEVICE(); dd.cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE));
            }
            return list;
        }

        public static Mode GetCurrentMode(string gdi)
        {
            var dm = NewDevMode();
            var m = new Mode();
            if (EnumDisplaySettingsEx(gdi, ENUM_CURRENT_SETTINGS, ref dm, 0))
            { m.Width = dm.dmPelsWidth; m.Height = dm.dmPelsHeight; m.Hz = dm.dmDisplayFrequency; }
            return m;
        }

        public static List<Mode> GetModes(string gdi)
        {
            var set = new HashSet<long>();
            var list = new List<Mode>();
            var dm = NewDevMode();
            for (int i = 0; EnumDisplaySettingsEx(gdi, i, ref dm, 0); i++)
            {
                if (dm.dmBitsPerPel != 32) continue;
                long key = (long)dm.dmPelsWidth * 100000000L + (long)dm.dmPelsHeight * 10000L + dm.dmDisplayFrequency;
                if (set.Add(key)) list.Add(new Mode { Width = dm.dmPelsWidth, Height = dm.dmPelsHeight, Hz = dm.dmDisplayFrequency });
            }
            list.Sort();
            return list;
        }

        /// <summary>Changes the desktop mode. Returns null on success or an error string.</summary>
        public static string SetMode(string gdi, int w, int h, int hz, bool persist)
        {
            var dm = NewDevMode();
            dm.dmPelsWidth = w; dm.dmPelsHeight = h; dm.dmBitsPerPel = 32;
            dm.dmFields = DM_PELSWIDTH | DM_PELSHEIGHT | DM_BITSPERPEL;
            if (hz > 0) { dm.dmDisplayFrequency = hz; dm.dmFields |= DM_DISPLAYFREQUENCY; }
            int r = ChangeDisplaySettingsEx(gdi, ref dm, IntPtr.Zero, persist ? CDS_UPDATEREGISTRY : 0, IntPtr.Zero);
            if (r == 0) return null;
            switch (r)
            {
                case -2: return "The mode is not supported by the display (DISP_CHANGE_BADMODE). Create it as a custom resolution first.";
                case 1: return "A restart is required (DISP_CHANGE_RESTART).";
                default: return "ChangeDisplaySettingsEx failed with code " + r;
            }
        }

        // ------------------------------------------------------------------
        // CCD (QueryDisplayConfig / SetDisplayConfig)
        // DISPLAYCONFIG_PATH_INFO = 72 bytes, DISPLAYCONFIG_MODE_INFO = 64 bytes.
        // Target scaling is at offset 44 of the path.
        // ------------------------------------------------------------------
        const uint QDC_ONLY_ACTIVE_PATHS = 2;
        const uint SDC_APPLY = 0x80, SDC_USE_SUPPLIED_DISPLAY_CONFIG = 0x20, SDC_SAVE_TO_DATABASE = 0x200, SDC_ALLOW_CHANGES = 0x400;
        const int PATH_SIZE = 72, MODE_SIZE = 64;

        [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags, out uint numPaths, out uint numModes);
        [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags, ref uint numPaths, byte[] paths, ref uint numModes, byte[] modes, IntPtr topology);
        [DllImport("user32.dll")] static extern int SetDisplayConfig(uint numPaths, byte[] paths, uint numModes, byte[] modes, uint flags);
        [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(byte[] packet);

        static bool QueryPaths(out byte[] paths, out uint np, out byte[] modes, out uint nm)
        {
            paths = null; modes = null; np = nm = 0;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                if (GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS, out np, out nm) != 0) return false;
                paths = new byte[np * PATH_SIZE]; modes = new byte[nm * MODE_SIZE];
                int r = QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS, ref np, paths, ref nm, modes, IntPtr.Zero);
                if (r == 0) return true;
                if (r != 122) return false; // ERROR_INSUFFICIENT_BUFFER -> retry
            }
            return false;
        }

        static string SourceGdiName(byte[] paths, int i)
        {
            // DISPLAYCONFIG_SOURCE_DEVICE_NAME: header(20) + WCHAR[32]
            var pkt = new byte[84];
            BitConverter.GetBytes(1).CopyTo(pkt, 0);       // GET_SOURCE_NAME
            BitConverter.GetBytes(84).CopyTo(pkt, 4);
            Array.Copy(paths, i * PATH_SIZE + 0, pkt, 8, 8);  // source adapter LUID
            Array.Copy(paths, i * PATH_SIZE + 8, pkt, 16, 4); // source id
            if (DisplayConfigGetDeviceInfo(pkt) != 0) return null;
            return System.Text.Encoding.Unicode.GetString(pkt, 20, 64).TrimEnd('\0');
        }

        static string TargetFriendlyName(byte[] paths, int i)
        {
            // DISPLAYCONFIG_TARGET_DEVICE_NAME = 420 bytes; friendly name WCHAR[64] at offset 36
            var pkt = new byte[420];
            BitConverter.GetBytes(2).CopyTo(pkt, 0);        // GET_TARGET_NAME
            BitConverter.GetBytes(420).CopyTo(pkt, 4);
            Array.Copy(paths, i * PATH_SIZE + 20, pkt, 8, 8);  // target adapter LUID
            Array.Copy(paths, i * PATH_SIZE + 28, pkt, 16, 4); // target id
            if (DisplayConfigGetDeviceInfo(pkt) != 0) return null;
            return System.Text.Encoding.Unicode.GetString(pkt, 36, 128).TrimEnd('\0');
        }

        static Dictionary<string, string> GetMonitorNames()
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            byte[] p, m; uint np, nm;
            if (!QueryPaths(out p, out np, out m, out nm)) return d;
            for (int i = 0; i < np; i++)
            {
                string g = SourceGdiName(p, i), n = TargetFriendlyName(p, i);
                if (g != null && n != null && !d.ContainsKey(g)) d[g] = n;
            }
            return d;
        }

        public class Layout { public byte[] Paths, Modes; public uint NumPaths, NumModes; }

        /// <summary>Captures the active multi-monitor layout (which displays are on, positions, primary, modes).</summary>
        public static Layout SnapshotLayout()
        {
            byte[] p, m; uint np, nm;
            if (!QueryPaths(out p, out np, out m, out nm)) return null;
            return new Layout { Paths = p, Modes = m, NumPaths = np, NumModes = nm };
        }

        /// <summary>True if both snapshots describe the same displays, positions and modes.</summary>
        public static bool SameLayout(Layout a, Layout b)
        {
            if (a == null || b == null || a.NumPaths != b.NumPaths || a.NumModes != b.NumModes) return false;
            for (int i = 0; i < a.Paths.Length; i++) if (a.Paths[i] != b.Paths[i]) return false;
            for (int i = 0; i < a.Modes.Length; i++) if (a.Modes[i] != b.Modes[i]) return false;
            return true;
        }

        /// <summary>Re-applies a layout from SnapshotLayout. Returns false if it could not be applied.</summary>
        public static bool RestoreLayout(Layout l)
        {
            if (l == null) return false;
            return SetDisplayConfig(l.NumPaths, l.Paths, l.NumModes, l.Modes,
                SDC_APPLY | SDC_USE_SUPPLIED_DISPLAY_CONFIG | SDC_SAVE_TO_DATABASE | SDC_ALLOW_CHANGES) == 0;
        }

        /// <summary>The monitor's preferred (EDID native) resolution via CCD, or a zero Mode if unavailable.
        /// Unlike "largest mode in the list" this ignores DSR / GPU-scaled modes above native.</summary>
        public static Mode GetPreferredMode(string gdi)
        {
            var res = new Mode();
            byte[] p, m; uint np, nm;
            if (!QueryPaths(out p, out np, out m, out nm)) return res;
            for (int i = 0; i < np; i++)
            {
                if (!string.Equals(SourceGdiName(p, i), gdi, StringComparison.OrdinalIgnoreCase)) continue;
                // DISPLAYCONFIG_TARGET_PREFERRED_MODE = header(20) + width(4) + height(4) + pad(4) + VIDEO_SIGNAL_INFO(48) = 80
                var pkt = new byte[80];
                BitConverter.GetBytes(3).CopyTo(pkt, 0);        // GET_TARGET_PREFERRED_MODE
                BitConverter.GetBytes(80).CopyTo(pkt, 4);
                Array.Copy(p, i * PATH_SIZE + 20, pkt, 8, 8);   // target adapter LUID
                Array.Copy(p, i * PATH_SIZE + 28, pkt, 16, 4);  // target id
                if (DisplayConfigGetDeviceInfo(pkt) != 0) return res;
                res.Width = BitConverter.ToInt32(pkt, 20);
                res.Height = BitConverter.ToInt32(pkt, 24);
                uint num = BitConverter.ToUInt32(pkt, 48), den = BitConverter.ToUInt32(pkt, 52);
                res.Hz = den != 0 ? (int)Math.Round((double)num / den) : 0;
                return res;
            }
            return res;
        }

        // DISPLAYCONFIG_SCALING: IDENTITY=1, CENTERED=2, STRETCHED=3, ASPECTRATIOCENTEREDMAX=4
        public static string CcdGetScaling(string gdi)
        {
            byte[] p, m; uint np, nm;
            if (!QueryPaths(out p, out np, out m, out nm)) return "unknown";
            for (int i = 0; i < np; i++)
                if (string.Equals(SourceGdiName(p, i), gdi, StringComparison.OrdinalIgnoreCase))
                {
                    int s = BitConverter.ToInt32(p, i * PATH_SIZE + 44);
                    switch (s) { case 1: return "Identity"; case 2: return "Centered"; case 3: return "Stretched (full screen)";
                                 case 4: return "Aspect ratio"; case 5: return "Custom"; case 128: return "Preferred"; default: return s.ToString(); }
                }
            return "unknown";
        }

        /// <summary>Sets scaling through Windows CCD (works on most drivers; no integer scaling).</summary>
        public static string CcdSetScaling(string gdi, ScaleMode mode)
        {
            int s;
            switch (mode)
            {
                case ScaleMode.FullPanel: s = 3; break;
                case ScaleMode.PreserveAspect: s = 4; break;
                case ScaleMode.Centered: s = 2; break;
                default: return "Integer scaling is not available through Windows; use the GPU driver.";
            }
            byte[] p, m; uint np, nm;
            if (!QueryPaths(out p, out np, out m, out nm)) return "QueryDisplayConfig failed.";
            bool found = false;
            for (int i = 0; i < np; i++)
                if (string.Equals(SourceGdiName(p, i), gdi, StringComparison.OrdinalIgnoreCase))
                { BitConverter.GetBytes(s).CopyTo(p, i * PATH_SIZE + 44); found = true; }
            if (!found) return "Display not found in the active configuration.";
            int r = SetDisplayConfig(np, p, nm, m, SDC_APPLY | SDC_USE_SUPPLIED_DISPLAY_CONFIG | SDC_SAVE_TO_DATABASE | SDC_ALLOW_CHANGES);
            return r == 0 ? null : "SetDisplayConfig failed with code " + r;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern IntPtr LoadLibrary(string name);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi)] public static extern IntPtr GetProcAddress(IntPtr mod, string name);
    }
}
