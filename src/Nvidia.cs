// NVIDIA support through NVAPI (nvapi64.dll, shipped with GeForce drivers).
// Function IDs and struct layouts follow the public NVAPI SDK (github.com/NVIDIA/nvapi,
// nvapi.h / nvapi_interface.h), which uses #pragma pack(8).
using System;
using System.Runtime.InteropServices;
using System.Text;

namespace StretchRes
{
    [StructLayout(LayoutKind.Sequential)]
    public struct NV_TIMINGEXT
    {
        public uint flag; public ushort rr; public uint rrx1k; public uint aspect; public ushort rep; public uint status;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 40)] public byte[] name;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct NV_TIMING
    {
        public ushort HVisible, HBorder, HFrontPorch, HSyncWidth, HTotal; public byte HSyncPol;
        public ushort VVisible, VBorder, VFrontPorch, VSyncWidth, VTotal; public byte VSyncPol;
        public ushort interlaced; public uint pclk;
        public NV_TIMINGEXT etc;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct NV_TIMING_INPUT
    {
        // NV_TIMING_FLAG is 12 bytes under MSVC: {isInterlaced:4, reserved0:12}, a union of 8-bit fields,
        // then scaling:8, each in its own NvU32 unit. NV_TIMING_INPUT is therefore 32 bytes.
        public uint version, width, height; public float rr; public uint flag0, flag1, flag2; public int type;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct NV_CUSTOM_DISPLAY
    {
        public uint version, width, height, depth; public int colorFormat;
        public float srcX, srcY, srcW, srcH;
        public float xRatio, yRatio;
        public NV_TIMING timing;
        public uint flags; // bit0 = hwModeSetOnly
    }

    public class NvException : Exception
    {
        public NvException(string what, int status) : base(what + " failed: " + Nvidia.ErrorText(status)) { }
        public NvException(string msg) : base(msg) { }
    }

    public static class Nvidia
    {
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr QueryInterfaceFn(uint id);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int VoidFn();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int ErrMsgFn(int status, StringBuilder buf);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Ansi)] delegate int IdByNameFn(string name, out uint id);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int GetTimingFn(uint id, IntPtr input, IntPtr timing);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int TryCustomFn(uint[] ids, uint count, IntPtr cust);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int SaveCustomFn(uint[] ids, uint count, uint outputOnly, uint monitorOnly);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int RevertFn(uint[] ids, uint count);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int EnumCustomFn(uint id, uint index, IntPtr cust);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int DeleteCustomFn(uint[] ids, uint count, IntPtr cust);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int GetConfigFn(ref uint count, IntPtr paths);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int SetConfigFn(uint count, IntPtr paths, uint flags);

        const uint ID_Initialize = 0x0150e828, ID_GetErrorMessage = 0x6c2d048c, ID_GetDisplayIdByDisplayName = 0xae457190,
            ID_TryCustomDisplay = 0x1f7db630, ID_SaveCustomDisplay = 0x49882876, ID_RevertCustomDisplayTrial = 0xcbbd40f0,
            ID_EnumCustomDisplay = 0xa2072d59, ID_DeleteCustomDisplay = 0x552e5b9b, ID_GetTiming = 0x175167e9,
            ID_GetDisplayConfig = 0x11abccf8, ID_SetDisplayConfig = 0x5d8cf8de;

        const int NVAPI_END_ENUMERATION = -7;
        const int NVAPI_INCOMPATIBLE_STRUCT_VERSION = -9;
        const int NV_TIMING_OVERRIDE_AUTO = 1, NV_TIMING_OVERRIDE_EDID = 2, NV_TIMING_OVERRIDE_CVT_RB = 6;

        static QueryInterfaceFn _qi;
        static string _initError;
        static bool _ok;

        static T Fn<T>(uint id) where T : class
        {
            IntPtr p = _qi(id);
            if (p == IntPtr.Zero) throw new NvException("This NVAPI function is not available in the installed driver (id 0x" + id.ToString("x8") + ").");
            return Marshal.GetDelegateForFunctionPointer(p, typeof(T)) as T;
        }

        public static string InitError { get { return _initError; } }

        public static bool Init()
        {
            if (_ok) return true;
            if (_initError != null) return false;
            IntPtr dll = Native.LoadLibrary("nvapi64.dll");
            if (dll == IntPtr.Zero) { _initError = "nvapi64.dll not found (NVIDIA driver not installed?)"; return false; }
            IntPtr q = Native.GetProcAddress(dll, "nvapi_QueryInterface");
            if (q == IntPtr.Zero) { _initError = "nvapi_QueryInterface export missing"; return false; }
            _qi = (QueryInterfaceFn)Marshal.GetDelegateForFunctionPointer(q, typeof(QueryInterfaceFn));
            int r = Fn<VoidFn>(ID_Initialize)();
            if (r != 0) { _initError = "NvAPI_Initialize failed (" + r + ")"; return false; }
            CheckLayouts();
            _ok = true;
            return true;
        }

        static void CheckLayouts()
        {
            // Guard against marshalling mismatches with the C headers.
            if (Marshal.SizeOf(typeof(NV_TIMING)) != 96 || Marshal.SizeOf(typeof(NV_CUSTOM_DISPLAY)) != 144 ||
                Marshal.SizeOf(typeof(NV_TIMING_INPUT)) != 32)
                throw new NvException("Internal error: NVAPI struct sizes do not match the SDK.");
        }

        static uint Ver(int size, int ver) { return (uint)size | ((uint)ver << 16); }

        public static string ErrorText(int status)
        {
            try
            {
                var sb = new StringBuilder(64);
                if (_qi != null && Fn<ErrMsgFn>(ID_GetErrorMessage)(status, sb) == 0) return sb.ToString() + " (" + status + ")";
            }
            catch { }
            return "NVAPI status " + status;
        }

        static void Check(int r, string what) { if (r != 0) throw new NvException(what, r); }

        public static uint DisplayId(string gdiName)
        {
            if (!Init()) throw new NvException(_initError);
            uint id;
            Check(Fn<IdByNameFn>(ID_GetDisplayIdByDisplayName)(gdiName, out id), "GetDisplayIdByDisplayName");
            return id;
        }

        static T ToStruct<T>(IntPtr p) { return (T)Marshal.PtrToStructure(p, typeof(T)); }

        /// <summary>Which timing the last successful TryCustom used (for status/diagnostics).</summary>
        public static string LastStrategy = "";

        static NV_CUSTOM_DISPLAY MakeCustom(int w, int h, NV_TIMING t)
        {
            return new NV_CUSTOM_DISPLAY
            {
                version = Ver(144, 1), width = (uint)w, height = (uint)h, depth = 32, colorFormat = 0,
                srcX = 0, srcY = 0, srcW = 1, srcH = 1, xRatio = 1, yRatio = 1, timing = t, flags = 0
            };
        }

        /// <summary>
        /// Keeps the panel's native signal (same totals and pixel clock, so the same scan rates) and only shrinks
        /// the active area. A fresh CVT-RB timing at a high refresh rate can exceed the monitor's EDID range limits,
        /// and the driver then hides the mode from Windows even though it was saved.
        /// </summary>
        static bool NativeBlanking(uint id, int w, int h, int nw, int nh, int hz, out NV_CUSTOM_DISPLAY cd)
        {
            cd = new NV_CUSTOM_DISPLAY();
            if (nw <= 0 || nh <= 0 || w > nw || h > nh) return false;
            NV_TIMING t;
            if (!TryGetTiming(id, nw, nh, hz, NV_TIMING_OVERRIDE_EDID, out t) &&
                !TryGetTiming(id, nw, nh, hz, NV_TIMING_OVERRIDE_AUTO, out t)) return false;
            if (t.HVisible != nw || t.VVisible != nh || t.pclk == 0) return false;
            if (w + t.HFrontPorch + t.HSyncWidth >= t.HTotal || h + t.VFrontPorch + t.VSyncWidth >= t.VTotal) return false;
            t.HVisible = (ushort)w; t.VVisible = (ushort)h;   // the extra blanking goes to the back porch
            cd = MakeCustom(w, h, t);
            return true;
        }

        static bool TryGetTiming(uint id, int w, int h, int hz, int type, out NV_TIMING t)
        {
            t = new NV_TIMING();
            try { t = GetTiming(id, w, h, hz, type); return true; }
            catch (NvException) { return false; }
        }

        static NV_CUSTOM_DISPLAY BuildCustom(uint id, int w, int h, int hz)
        {
            return MakeCustom(w, h, GetTiming(id, w, h, hz, NV_TIMING_OVERRIDE_CVT_RB));
        }

        static NV_TIMING GetTiming(uint id, int w, int h, int hz, int type)
        {
            var input = new NV_TIMING_INPUT
            {
                version = Ver(32, 1), width = (uint)w, height = (uint)h, rr = hz, type = type
            };
            IntPtr pIn = Marshal.AllocHGlobal(32), pT = Marshal.AllocHGlobal(96);
            try
            {
                Marshal.StructureToPtr(input, pIn, false);
                for (int i = 0; i < 96; i++) Marshal.WriteByte(pT, i, 0);
                var getTiming = Fn<GetTimingFn>(ID_GetTiming);
                int r = getTiming(id, pIn, pT);
                if (r == NVAPI_INCOMPATIBLE_STRUCT_VERSION)
                {
                    // Fallback: packed 4-byte flag (24-byte struct), in case a driver expects it.
                    for (int i = 16; i < 32; i++) Marshal.WriteByte(pIn, i, 0);
                    Marshal.WriteInt32(pIn, 0, (int)Ver(24, 1));
                    Marshal.WriteInt32(pIn, 20, type);
                    for (int i = 0; i < 96; i++) Marshal.WriteByte(pT, i, 0);
                    r = getTiming(id, pIn, pT);
                }
                Check(r, "GetTiming (type " + type + ")");
                return ToStruct<NV_TIMING>(pT);
            }
            finally { Marshal.FreeHGlobal(pIn); Marshal.FreeHGlobal(pT); }
        }

        static int TryApply(uint id, NV_CUSTOM_DISPLAY cd)
        {
            IntPtr p = Marshal.AllocHGlobal(144);
            try
            {
                Marshal.StructureToPtr(cd, p, false);
                return Fn<TryCustomFn>(ID_TryCustomDisplay)(new[] { id }, 1, p);
            }
            finally { Marshal.FreeHGlobal(p); }
        }

        /// <summary>Applies the custom resolution on the hardware (trial). Call SaveCustom or RevertCustom next.
        /// Prefers the panel's native timing with a smaller active area, then falls back to CVT-RB.</summary>
        public static void TryCustom(string gdiName, int w, int h, int hz, int nativeW, int nativeH)
        {
            uint id = DisplayId(gdiName);
            NV_CUSTOM_DISPLAY cd;
            if (NativeBlanking(id, w, h, nativeW, nativeH, hz, out cd) && TryApply(id, cd) == 0)
            { LastStrategy = "native timing"; return; }
            Check(TryApply(id, BuildCustom(id, w, h, hz)), "TryCustomDisplay");
            LastStrategy = "CVT-RB";
        }

        public static void SaveCustom(string gdiName)
        {
            uint id = DisplayId(gdiName);
            Check(Fn<SaveCustomFn>(ID_SaveCustomDisplay)(new[] { id }, 1, 1, 1), "SaveCustomDisplay");
        }

        public static void RevertCustom(string gdiName)
        {
            uint id = DisplayId(gdiName);
            Check(Fn<RevertFn>(ID_RevertCustomDisplayTrial)(new[] { id }, 1), "RevertCustomDisplayTrial");
        }

        public static System.Collections.Generic.List<NV_CUSTOM_DISPLAY> ListCustom(string gdiName)
        {
            uint id = DisplayId(gdiName);
            var list = new System.Collections.Generic.List<NV_CUSTOM_DISPLAY>();
            IntPtr p = Marshal.AllocHGlobal(144);
            try
            {
                for (uint i = 0; i < 64; i++)
                {
                    for (int b = 0; b < 144; b++) Marshal.WriteByte(p, b, 0);
                    Marshal.WriteInt32(p, 0, (int)Ver(144, 1));
                    int r = Fn<EnumCustomFn>(ID_EnumCustomDisplay)(id, i, p);
                    if (r == NVAPI_END_ENUMERATION) break;
                    Check(r, "EnumCustomDisplay");
                    list.Add(ToStruct<NV_CUSTOM_DISPLAY>(p));
                }
            }
            finally { Marshal.FreeHGlobal(p); }
            return list;
        }

        public static void DeleteCustom(string gdiName, int w, int h, int hz)
        {
            uint id = DisplayId(gdiName);
            foreach (var cd in ListCustom(gdiName))
            {
                int rr = cd.timing.etc.rr;
                if (cd.width == w && cd.height == h && (hz <= 0 || Math.Abs(rr - hz) <= 1))
                {
                    IntPtr p = Marshal.AllocHGlobal(144);
                    try
                    {
                        Marshal.StructureToPtr(cd, p, false);
                        Check(Fn<DeleteCustomFn>(ID_DeleteCustomDisplay)(new[] { id }, 1, p), "DeleteCustomDisplay");
                        return;
                    }
                    finally { Marshal.FreeHGlobal(p); }
                }
            }
            throw new NvException("No matching custom resolution found.");
        }

        // ---- Scaling via NvAPI_DISP_Get/SetDisplayConfig -----------------------
        // x64 layouts: PATH_INFO_V2 = 48 bytes (targetInfoCount @8, targetInfo @16, sourceModeInfo @24),
        // PATH_TARGET_INFO_V2 = 24 bytes (displayId @0, details @8, targetId @16),
        // ADVANCED_TARGET_INFO = 128 bytes (scaling @8), SOURCE_MODE_INFO = 32 bytes.
        const int PATH = 48, TARGET = 24, ADV = 128, SRC = 32;

        static int ToNv(ScaleMode m)
        {
            switch (m)
            {
                case ScaleMode.FullPanel: return 2;      // Force GPU - Full Screen
                case ScaleMode.PreserveAspect: return 5; // Force GPU - Aspect Ratio
                case ScaleMode.Centered: return 3;       // Force GPU - No scaling
                default: return 8;                       // Force GPU - Integer
            }
        }

        public static string ScalingName(int s)
        {
            switch (s)
            {
                case 0: return "Default"; case 1: return "Display - Full screen"; case 2: return "GPU - Full screen";
                case 3: return "GPU - No scaling"; case 5: return "GPU - Aspect ratio"; case 6: return "Display - Aspect ratio";
                case 7: return "Display - No scaling"; case 8: return "GPU - Integer"; default: return s.ToString();
            }
        }

        class Config : IDisposable
        {
            public IntPtr Paths; public uint Count;
            readonly System.Collections.Generic.List<IntPtr> _allocs = new System.Collections.Generic.List<IntPtr>();
            public IntPtr Alloc(int bytes)
            {
                IntPtr p = Marshal.AllocHGlobal(bytes);
                for (int i = 0; i < bytes; i++) Marshal.WriteByte(p, i, 0);
                _allocs.Add(p); return p;
            }
            public void Dispose() { foreach (var p in _allocs) Marshal.FreeHGlobal(p); _allocs.Clear(); }
        }

        static Config GetConfig()
        {
            if (!Init()) throw new NvException(_initError);
            var get = Fn<GetConfigFn>(ID_GetDisplayConfig);
            var c = new Config();
            uint n = 0;
            Check(get(ref n, IntPtr.Zero), "GetDisplayConfig (count)");
            c.Count = n;
            c.Paths = c.Alloc(PATH * (int)n);
            for (int i = 0; i < n; i++)
            {
                IntPtr p = c.Paths + i * PATH;
                Marshal.WriteInt32(p, 0, (int)Ver(PATH, 2));
                Marshal.WriteIntPtr(p, 24, c.Alloc(SRC));
            }
            Check(get(ref n, c.Paths), "GetDisplayConfig (paths)");
            for (int i = 0; i < n; i++)
            {
                IntPtr p = c.Paths + i * PATH;
                int tc = Marshal.ReadInt32(p, 8);
                IntPtr targets = c.Alloc(TARGET * Math.Max(tc, 1));
                for (int t = 0; t < tc; t++)
                {
                    IntPtr adv = c.Alloc(ADV);
                    Marshal.WriteInt32(adv, 0, (int)Ver(ADV, 1));
                    Marshal.WriteIntPtr(targets + t * TARGET, 8, adv);
                }
                Marshal.WriteIntPtr(p, 16, targets);
            }
            Check(get(ref n, c.Paths), "GetDisplayConfig (targets)");
            return c;
        }

        static IntPtr FindDetails(Config c, uint displayId)
        {
            for (int i = 0; i < c.Count; i++)
            {
                IntPtr p = c.Paths + i * PATH;
                int tc = Marshal.ReadInt32(p, 8);
                IntPtr targets = Marshal.ReadIntPtr(p, 16);
                for (int t = 0; t < tc; t++)
                    if ((uint)Marshal.ReadInt32(targets + t * TARGET, 0) == displayId)
                        return Marshal.ReadIntPtr(targets + t * TARGET, 8);
            }
            return IntPtr.Zero;
        }

        public static int GetScaling(string gdiName)
        {
            uint id = DisplayId(gdiName);
            using (var c = GetConfig())
            {
                IntPtr d = FindDetails(c, id);
                if (d == IntPtr.Zero) throw new NvException("Display not found in the NVIDIA display configuration.");
                return Marshal.ReadInt32(d, 8);
            }
        }

        public static void SetScaling(string gdiName, ScaleMode mode)
        {
            uint id = DisplayId(gdiName);
            using (var c = GetConfig())
            {
                IntPtr d = FindDetails(c, id);
                if (d == IntPtr.Zero) throw new NvException("Display not found in the NVIDIA display configuration.");
                Marshal.WriteInt32(d, 8, ToNv(mode));
                Check(Fn<SetConfigFn>(ID_SetDisplayConfig)(c.Count, c.Paths, 0), "SetDisplayConfig");
            }
        }
    }
}
