// AMD support through ADLX (amdadlx64.dll, shipped with Adrenalin drivers).
// ADLX interfaces are C vtables; slot indexes below follow the ADLX SDK headers
// (SDK/Include/IDisplays.h, IDisplaySettings.h, ISystem.h, ICollections.h).
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace StretchRes
{
    [StructLayout(LayoutKind.Sequential)]
    public struct ADLX_CustomResolution
    {
        public int resWidth, resHeight, refreshRate;
        public int presentation;     // 0 progressive, 1 interlaced
        public int timingStandard;   // 0 CVT, 1 CVT_RB, 2 GTF, 3 DMT, 4 MANUAL
        public int GPixelClock;      // adlx_long (32-bit on Windows)
        // ADLX_TimingInfo
        public int timingFlags, hTotal, vTotal, hDisplay, vDisplay, hFrontPorch, vFrontPorch, hSyncWidth, vSyncWidth, hPolarity, vPolarity;

        public override string ToString()
        {
            return string.Format("{0}x{1}@{2} std={3} pclk={4} H(total {5} fp {6} sync {7} pol {8}) V(total {9} fp {10} sync {11} pol {12}) flags={13} scan={14}",
                resWidth, resHeight, refreshRate, timingStandard, GPixelClock, hTotal, hFrontPorch, hSyncWidth, hPolarity,
                vTotal, vFrontPorch, vSyncWidth, vPolarity, timingFlags, presentation);
        }
    }

    public class AmdDisplay
    {
        public IntPtr Ptr;
        public string Name;
        public int NativeW, NativeH;
        public double Refresh;
    }

    public class AmdException : Exception
    {
        public AmdException(string what, int code) : base(what + " failed: " + Amd.ResultName(code)) { }
        public AmdException(string msg) : base(msg) { }
    }

    public static class Amd
    {
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int InitFn(ulong version, out IntPtr system);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int TermFn();
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int ReleaseFn(IntPtr self);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int GetPtrFn(IntPtr self, out IntPtr result);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int GetForDisplayFn(IntPtr self, IntPtr display, out IntPtr result);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate uint SizeFn(IntPtr self);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int AtFn(IntPtr self, uint index, out IntPtr result);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int RefIntFn(IntPtr self, ref int value);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int SetBoolFn(IntPtr self, byte value);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int SetIntFn(IntPtr self, int value);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Ref2IntFn(IntPtr self, ref int a, ref int b);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int RefDoubleFn(IntPtr self, ref double value);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int PtrArgFn(IntPtr self, IntPtr arg);

        const ulong ADLX_FULL_VERSION = (2UL << 48) | 125UL;

        // vtable slots (0-based)
        const int I_Release = 1;
        const int Sys_GetDisplaysServices = 3;
        const int DS_GetDisplays = 4, DS_GetGPUScaling = 11, DS_GetScalingMode = 12, DS_GetIntegerScaling = 13, DS_GetCustomResolution = 18;
        const int List_Size = 3, List_AtTyped = 11;
        const int Disp_Name = 6, Disp_NativeResolution = 8, Disp_RefreshRate = 9;
        const int Feat_IsSupported = 3, Feat_IsEnabled = 4, Feat_SetEnabled = 5;   // GPU/Integer scaling
        const int SM_GetMode = 4, SM_SetMode = 5;                                    // scaling mode
        const int CR_GetResolutionList = 4, CR_GetCurrentApplied = 5, CR_Create = 6, CR_Delete = 7;
        const int Res_GetValue = 3, Res_SetValue = 4;

        static IntPtr _system = IntPtr.Zero, _services = IntPtr.Zero;
        static TermFn _term;
        static string _initError;

        static T Fn<T>(IntPtr obj, int slot) where T : class
        {
            IntPtr vtbl = Marshal.ReadIntPtr(obj);
            IntPtr f = Marshal.ReadIntPtr(vtbl, slot * IntPtr.Size);
            return Marshal.GetDelegateForFunctionPointer(f, typeof(T)) as T;
        }

        public static void Release(IntPtr obj)
        {
            if (obj != IntPtr.Zero) Fn<ReleaseFn>(obj, I_Release)(obj);
        }

        public static string ResultName(int r)
        {
            string[] n = { "OK", "ALREADY_ENABLED", "ALREADY_INITIALIZED", "FAIL", "INVALID_ARGS", "BAD_VER", "UNKNOWN_INTERFACE",
                           "TERMINATED", "ADL_INIT_ERROR", "NOT_FOUND", "INVALID_OBJECT", "ORPHAN_OBJECTS", "NOT_SUPPORTED",
                           "PENDING_OPERATION", "GPU_INACTIVE", "GPU_IN_USE", "TIMEOUT_OPERATION", "NOT_ACTIVE", "RESET_NEEDED" };
            return (r >= 0 && r < n.Length ? "ADLX_" + n[r] : "ADLX error") + " (" + r + ")";
        }

        static bool Ok(int r) { return r == 0 || r == 1 || r == 2; }
        static void Check(int r, string what) { if (!Ok(r)) throw new AmdException(what, r); }

        public static bool Init()
        {
            if (_services != IntPtr.Zero) return true;
            if (_initError != null) return false;
            IntPtr dll = Native.LoadLibrary("amdadlx64.dll");
            if (dll == IntPtr.Zero) { _initError = "amdadlx64.dll not found (AMD Adrenalin driver not installed?)"; return false; }
            IntPtr pInit = Native.GetProcAddress(dll, "ADLXInitialize");
            IntPtr pTerm = Native.GetProcAddress(dll, "ADLXTerminate");
            if (pInit == IntPtr.Zero) { _initError = "ADLXInitialize export missing"; return false; }
            if (pTerm != IntPtr.Zero) _term = (TermFn)Marshal.GetDelegateForFunctionPointer(pTerm, typeof(TermFn));
            var init = (InitFn)Marshal.GetDelegateForFunctionPointer(pInit, typeof(InitFn));
            int r = init(ADLX_FULL_VERSION, out _system);
            if (!Ok(r) || _system == IntPtr.Zero) { _initError = "ADLXInitialize: " + ResultName(r); return false; }
            r = Fn<GetPtrFn>(_system, Sys_GetDisplaysServices)(_system, out _services);
            if (!Ok(r)) { _initError = "GetDisplaysServices: " + ResultName(r); _services = IntPtr.Zero; return false; }
            return true;
        }

        public static string InitError { get { return _initError; } }

        public static void Shutdown()
        {
            if (_services != IntPtr.Zero) { Release(_services); _services = IntPtr.Zero; }
            if (_term != null) { _term(); _term = null; }
            _system = IntPtr.Zero;
        }

        /// <summary>Lists AMD displays. Caller must Release each Ptr.</summary>
        public static List<AmdDisplay> GetDisplays()
        {
            var res = new List<AmdDisplay>();
            if (!Init()) return res;
            IntPtr list;
            Check(Fn<GetPtrFn>(_services, DS_GetDisplays)(_services, out list), "GetDisplays");
            try
            {
                uint n = Fn<SizeFn>(list, List_Size)(list);
                for (uint i = 0; i < n; i++)
                {
                    IntPtr d;
                    if (!Ok(Fn<AtFn>(list, List_AtTyped)(list, i, out d))) continue;
                    var ad = new AmdDisplay { Ptr = d };
                    IntPtr name;
                    if (Ok(Fn<GetPtrFn>(d, Disp_Name)(d, out name)) && name != IntPtr.Zero) ad.Name = Marshal.PtrToStringAnsi(name);
                    int w = 0, h = 0; Fn<Ref2IntFn>(d, Disp_NativeResolution)(d, ref w, ref h); ad.NativeW = w; ad.NativeH = h;
                    double rr = 0; Fn<RefDoubleFn>(d, Disp_RefreshRate)(d, ref rr); ad.Refresh = rr;
                    res.Add(ad);
                }
            }
            finally { Release(list); }
            return res;
        }

        public static void ReleaseAll(List<AmdDisplay> ds) { foreach (var d in ds) Release(d.Ptr); }

        /// <summary>Picks the ADLX display matching a Windows display (by EDID name, falling back to the only one).</summary>
        public static AmdDisplay Match(List<AmdDisplay> ds, DisplayInfo info)
        {
            if (ds.Count == 0) return null;
            if (ds.Count == 1) return ds[0];
            foreach (var d in ds)
                if (!string.IsNullOrEmpty(info.MonitorName) && string.Equals(d.Name, info.MonitorName, StringComparison.OrdinalIgnoreCase))
                    return d;
            return null;
        }

        static IntPtr Feature(IntPtr display, int slot, string what)
        {
            IntPtr f;
            Check(Fn<GetForDisplayFn>(_services, slot)(_services, display, out f), what);
            return f;
        }

        static bool ReadBool(IntPtr obj, int slot)
        {
            int v = 0; Fn<RefIntFn>(obj, slot)(obj, ref v);
            return (v & 0xFF) != 0;
        }

        // ---- GPU scaling ---------------------------------------------------
        public static bool? GetGpuScaling(IntPtr display)
        {
            IntPtr f = Feature(display, DS_GetGPUScaling, "GetGPUScaling");
            try { if (!ReadBool(f, Feat_IsSupported)) return null; return ReadBool(f, Feat_IsEnabled); }
            finally { Release(f); }
        }

        public static void SetGpuScaling(IntPtr display, bool on)
        {
            IntPtr f = Feature(display, DS_GetGPUScaling, "GetGPUScaling");
            try
            {
                if (!ReadBool(f, Feat_IsSupported)) throw new AmdException("GPU scaling is not supported on this display.");
                Check(Fn<SetBoolFn>(f, Feat_SetEnabled)(f, (byte)(on ? 1 : 0)), "Set GPU scaling");
            }
            finally { Release(f); }
        }

        // ---- Integer scaling -----------------------------------------------
        public static bool? GetIntegerScaling(IntPtr display)
        {
            IntPtr f = Feature(display, DS_GetIntegerScaling, "GetIntegerScaling");
            try { if (!ReadBool(f, Feat_IsSupported)) return null; return ReadBool(f, Feat_IsEnabled); }
            finally { Release(f); }
        }

        public static void SetIntegerScaling(IntPtr display, bool on)
        {
            IntPtr f = Feature(display, DS_GetIntegerScaling, "GetIntegerScaling");
            try
            {
                if (!ReadBool(f, Feat_IsSupported)) throw new AmdException("Integer scaling is not supported on this display (needs GPU scaling on).");
                Check(Fn<SetBoolFn>(f, Feat_SetEnabled)(f, (byte)(on ? 1 : 0)), "Set integer scaling");
            }
            finally { Release(f); }
        }

        // ---- Scaling mode: 0 preserve aspect, 1 full panel, 2 centered --------
        public static int? GetScalingMode(IntPtr display)
        {
            IntPtr f = Feature(display, DS_GetScalingMode, "GetScalingMode");
            try { if (!ReadBool(f, Feat_IsSupported)) return null; int m = -1; Check(Fn<RefIntFn>(f, SM_GetMode)(f, ref m), "GetMode"); return m; }
            finally { Release(f); }
        }

        public static void SetScalingMode(IntPtr display, int mode)
        {
            IntPtr f = Feature(display, DS_GetScalingMode, "GetScalingMode");
            try
            {
                if (!ReadBool(f, Feat_IsSupported)) throw new AmdException("Scaling mode is not supported (turn GPU scaling on first).");
                Check(Fn<SetIntFn>(f, SM_SetMode)(f, mode), "Set scaling mode");
            }
            finally { Release(f); }
        }

        /// <summary>One-shot: GPU scaling on + requested mode.</summary>
        public static void ApplyScale(IntPtr display, ScaleMode mode)
        {
            if (GetGpuScaling(display) != true) SetGpuScaling(display, true);
            if (mode == ScaleMode.Integer)
            {
                SetIntegerScaling(display, true);
                return;
            }
            if (GetIntegerScaling(display) == true) SetIntegerScaling(display, false);
            SetScalingMode(display, mode == ScaleMode.FullPanel ? 1 : mode == ScaleMode.PreserveAspect ? 0 : 2);
        }

        // ---- Custom resolutions --------------------------------------------
        static ADLX_CustomResolution ReadRes(IntPtr res)
        {
            IntPtr buf = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(ADLX_CustomResolution)));
            try
            {
                Marshal.StructureToPtr(new ADLX_CustomResolution(), buf, false);
                Check(Fn<PtrArgFn>(res, Res_GetValue)(res, buf), "Resolution.GetValue");
                return (ADLX_CustomResolution)Marshal.PtrToStructure(buf, typeof(ADLX_CustomResolution));
            }
            finally { Marshal.FreeHGlobal(buf); }
        }

        static void WriteRes(IntPtr res, ADLX_CustomResolution v)
        {
            // SetValue takes the struct by value; on x64 a 68-byte struct is passed as a pointer to a copy.
            IntPtr buf = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(ADLX_CustomResolution)));
            try
            {
                Marshal.StructureToPtr(v, buf, false);
                Check(Fn<PtrArgFn>(res, Res_SetValue)(res, buf), "Resolution.SetValue");
            }
            finally { Marshal.FreeHGlobal(buf); }
        }

        public static ADLX_CustomResolution GetCurrentTiming(IntPtr display)
        {
            IntPtr cr = Feature(display, DS_GetCustomResolution, "GetCustomResolution");
            try
            {
                IntPtr res;
                Check(Fn<GetPtrFn>(cr, CR_GetCurrentApplied)(cr, out res), "GetCurrentAppliedResolution");
                try { return ReadRes(res); } finally { Release(res); }
            }
            finally { Release(cr); }
        }

        public static List<ADLX_CustomResolution> ListCustom(IntPtr display)
        {
            var result = new List<ADLX_CustomResolution>();
            IntPtr cr = Feature(display, DS_GetCustomResolution, "GetCustomResolution");
            try
            {
                if (!ReadBool(cr, Feat_IsSupported)) throw new AmdException("Custom resolutions are not supported on this display.");
                IntPtr list;
                Check(Fn<GetPtrFn>(cr, CR_GetResolutionList)(cr, out list), "GetResolutionList");
                try
                {
                    uint n = Fn<SizeFn>(list, List_Size)(list);
                    for (uint i = 0; i < n; i++)
                    {
                        IntPtr r;
                        if (!Ok(Fn<AtFn>(list, List_AtTyped)(list, i, out r))) continue;
                        try { result.Add(ReadRes(r)); } finally { Release(r); }
                    }
                }
                finally { Release(list); }
            }
            finally { Release(cr); }
            return result;
        }

        /// <summary>
        /// Adds a custom resolution. Starts from the currently applied timing (so pixel-clock units and
        /// sync polarities match what the driver expects) and fills in CVT reduced-blanking timings.
        /// </summary>
        public static void CreateCustom(IntPtr display, int w, int h, int hz)
        {
            IntPtr cr = Feature(display, DS_GetCustomResolution, "GetCustomResolution");
            try
            {
                if (!ReadBool(cr, Feat_IsSupported)) throw new AmdException("Custom resolutions are not supported on this display.");
                IntPtr res;
                Check(Fn<GetPtrFn>(cr, CR_GetCurrentApplied)(cr, out res), "GetCurrentAppliedResolution");
                try
                {
                    var cur = ReadRes(res);
                    var errors = new List<string>();
                    foreach (var cand in Candidates(cur, w, h, hz))
                    {
                        WriteRes(res, cand.Value);
                        int r = Fn<PtrArgFn>(cr, CR_Create)(cr, res);
                        if (Ok(r)) { LastStrategy = cand.Key; return; }
                        errors.Add(cand.Key + ": " + ResultName(r));
                    }
                    throw new AmdException("The driver rejected every timing for " + w + "x" + h + "@" + hz + " -> " + string.Join("; ", errors));
                }
                finally { Release(res); }
            }
            finally { Release(cr); }
        }

        public static string LastStrategy;

        /// <summary>Timing variants to try, most standard first.</summary>
        static IEnumerable<KeyValuePair<string, ADLX_CustomResolution>> Candidates(ADLX_CustomResolution cur, int w, int h, int hz)
        {
            var t = Cvt.ReducedBlanking(w, h, hz);
            var cvt = cur;
            cvt.resWidth = w; cvt.resHeight = h; cvt.refreshRate = hz; cvt.presentation = 0;
            cvt.hDisplay = w; cvt.vDisplay = h;
            cvt.hTotal = t.HTotal; cvt.vTotal = t.VTotal;
            cvt.hFrontPorch = t.HFrontPorch; cvt.vFrontPorch = t.VFrontPorch;
            cvt.hSyncWidth = t.HSync; cvt.vSyncWidth = t.VSync;
            cvt.hPolarity = 0; cvt.vPolarity = 1; // CVT-RB: +hsync, -vsync
            cvt.GPixelClock = PixelClockInDriverUnits(cur, t.PixelClockKHz);

            var a = cvt; a.timingStandard = 1;            // CVT-RB
            yield return new KeyValuePair<string, ADLX_CustomResolution>("CVT-RB", a);
            var b = cvt; b.timingStandard = 4;            // MANUAL with CVT-RB numbers
            yield return new KeyValuePair<string, ADLX_CustomResolution>("manual CVT-RB", b);

            // Keep the panel's native blanking/porches, shrink only the active width/height.
            var n = cur;
            n.timingStandard = 4;
            n.resWidth = w; n.resHeight = h; n.refreshRate = hz;
            n.hDisplay = w; n.vDisplay = h;
            n.hTotal = w + (cur.hTotal - cur.hDisplay);
            n.vTotal = h + (cur.vTotal - cur.vDisplay);
            double khz = (double)n.hTotal * n.vTotal * hz / 1000.0;
            n.GPixelClock = PixelClockInDriverUnits(cur, (long)khz);
            yield return new KeyValuePair<string, ADLX_CustomResolution>("manual native-blanking", n);

            var c = cvt; c.timingStandard = 0;            // plain CVT standard, let the driver fill in
            yield return new KeyValuePair<string, ADLX_CustomResolution>("CVT", c);
        }

        /// <summary>Works out the unit ADLX uses for GPixelClock by comparing the current mode's clock with its timings.</summary>
        static int PixelClockInDriverUnits(ADLX_CustomResolution cur, long khz)
        {
            double actualKHz = (double)cur.hTotal * cur.vTotal * Math.Max(cur.refreshRate, 1) / 1000.0;
            if (cur.GPixelClock > 0 && actualKHz > 0)
            {
                double unit = actualKHz / cur.GPixelClock; // kHz per unit: ~10 => 10 kHz units, ~1 => kHz
                double[] known = { 1, 10, 1000 };
                double best = 10;
                foreach (var k in known) if (Math.Abs(Math.Log(unit / k)) < Math.Abs(Math.Log(unit / best))) best = k;
                return (int)Math.Round(khz / best);
            }
            return (int)(khz / 10);
        }

        public static void DeleteCustom(IntPtr display, int w, int h, int hz)
        {
            IntPtr cr = Feature(display, DS_GetCustomResolution, "GetCustomResolution");
            try
            {
                IntPtr list;
                Check(Fn<GetPtrFn>(cr, CR_GetResolutionList)(cr, out list), "GetResolutionList");
                try
                {
                    uint n = Fn<SizeFn>(list, List_Size)(list);
                    for (uint i = 0; i < n; i++)
                    {
                        IntPtr r;
                        if (!Ok(Fn<AtFn>(list, List_AtTyped)(list, i, out r))) continue;
                        try
                        {
                            var v = ReadRes(r);
                            if (v.resWidth == w && v.resHeight == h && (hz <= 0 || v.refreshRate == hz))
                            {
                                Check(Fn<PtrArgFn>(cr, CR_Delete)(cr, r), "DeleteResolution");
                                return;
                            }
                        }
                        finally { Release(r); }
                    }
                }
                finally { Release(list); }
                throw new AmdException("No matching custom resolution found.");
            }
            finally { Release(cr); }
        }
    }
}
