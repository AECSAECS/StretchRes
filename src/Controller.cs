// Vendor-independent operations used by both the GUI and the CLI.
using System;
using System.Collections.Generic;
using System.Text;

namespace StretchRes
{
    public static class Controller
    {
        static T WithAmd<T>(DisplayInfo d, Func<IntPtr, T> f)
        {
            if (!Amd.Init()) throw new AmdException(Amd.InitError);
            var all = Amd.GetDisplays();
            try
            {
                var m = Amd.Match(all, d);
                if (m == null) throw new AmdException("Could not match " + d.GdiName + " to an AMD display.");
                return f(m.Ptr);
            }
            finally { Amd.ReleaseAll(all); }
        }

        static void WithAmd(DisplayInfo d, Action<IntPtr> f) { WithAmd<int>(d, p => { f(p); return 0; }); }

        /// <summary>
        /// Adds a custom resolution. For NVIDIA the mode is applied as a trial first;
        /// <paramref name="confirm"/> is asked whether to keep it (return false to revert).
        /// </summary>
        public static string AddCustom(DisplayInfo d, int w, int h, int hz, Func<bool> confirm)
        {
            switch (d.Vendor)
            {
                case GpuVendor.Amd:
                    try { WithAmd(d, p => Amd.CreateCustom(p, w, h, hz)); }
                    catch (AmdException)
                    {
                        if (hz == 60) throw;
                        // AMD often refuses high-refresh custom timings. A 60 Hz custom mode is enough: with
                        // GPU scaling on, the driver exposes it at every refresh rate the panel supports.
                        WithAmd(d, p => Amd.CreateCustom(p, w, h, 60));
                        return string.Format("Driver refused {2} Hz custom timing; added {0}x{1} @ 60 Hz instead. " +
                            "With GPU scaling on it is also offered at your panel's refresh rates ({2} Hz).", w, h, hz);
                    }
                    return string.Format("Added custom resolution {0}x{1} @ {2} Hz ({3} timing).", w, h, hz, Amd.LastStrategy);
                case GpuVendor.Nvidia:
                    {
                        // NVIDIA can only save a custom mode after trying it on the hardware, so the screen
                        // switches briefly. The trial can disturb a multi-monitor layout (the display drops out
                        // and another one becomes primary), so the whole layout is snapshotted and put back.
                        var old = Native.GetCurrentMode(d.GdiName);
                        var layout = Native.SnapshotLayout();
                        var nat = Native.GetPreferredMode(d.GdiName);
                        string note = "";
                        try
                        {
                            try { Nvidia.TryCustom(d.GdiName, w, h, hz, nat.Width, nat.Height); }
                            catch (NvException)
                            {
                                if (hz == 60) throw;
                                Nvidia.TryCustom(d.GdiName, w, h, 60, nat.Width, nat.Height);
                                note = " (driver refused " + hz + " Hz)";
                                hz = 60;
                            }
                            bool keep = confirm == null || confirm();
                            if (!keep) { Nvidia.RevertCustom(d.GdiName); return "Reverted; the custom resolution was not saved."; }
                            Nvidia.SaveCustom(d.GdiName);
                        }
                        finally
                        {
                            System.Threading.Thread.Sleep(500);
                            // Each mode set blanks the screens, so only re-apply what actually changed.
                            if (!Native.SameLayout(layout, Native.SnapshotLayout()) && !Native.RestoreLayout(layout))
                                Native.SetMode(d.GdiName, old.Width, old.Height, old.Hz, true);
                        }
                        return string.Format("Saved custom resolution {0}x{1} @ {2} Hz ({3} timing){4}.", w, h, hz, Nvidia.LastStrategy, note);
                    }
                default:
                    throw new Exception("Custom resolutions need an AMD or NVIDIA GPU (this display is on " + d.AdapterName + ").");
            }
        }

        public static string RemoveCustom(DisplayInfo d, int w, int h, int hz)
        {
            if (d.Vendor == GpuVendor.Amd) WithAmd(d, p => Amd.DeleteCustom(p, w, h, hz));
            else if (d.Vendor == GpuVendor.Nvidia) Nvidia.DeleteCustom(d.GdiName, w, h, hz);
            else throw new Exception("Unsupported GPU.");
            return string.Format("Removed custom resolution {0}x{1}.", w, h);
        }

        public static List<Mode> ListCustom(DisplayInfo d)
        {
            var list = new List<Mode>();
            if (d.Vendor == GpuVendor.Amd)
                WithAmd(d, p => { foreach (var r in Amd.ListCustom(p)) list.Add(new Mode { Width = r.resWidth, Height = r.resHeight, Hz = r.refreshRate }); });
            else if (d.Vendor == GpuVendor.Nvidia)
                foreach (var c in Nvidia.ListCustom(d.GdiName)) list.Add(new Mode { Width = (int)c.width, Height = (int)c.height, Hz = c.timing.etc.rr });
            return list;
        }

        public static string SetScale(DisplayInfo d, ScaleMode mode)
        {
            if (d.Vendor == GpuVendor.Amd)
            {
                WithAmd(d, p => Amd.ApplyScale(p, mode));
                // Keep Windows' own per-display scaling in step, so games that switch modes don't get aspect-ratio bars.
                if (mode != ScaleMode.Integer && Native.CcdGetScaling(d.GdiName) != CcdName(mode))
                    Native.CcdSetScaling(d.GdiName, mode);
                return "AMD: GPU scaling on, mode = " + mode + ".";
            }
            if (d.Vendor == GpuVendor.Nvidia)
            {
                try
                {
                    Nvidia.SetScaling(d.GdiName, mode);
                    return "NVIDIA: scaling set to " + Nvidia.ScalingName(Nvidia.GetScaling(d.GdiName)) + ".";
                }
                catch (Exception ex)
                {
                    if (mode == ScaleMode.Integer) throw;
                    string err = Native.CcdSetScaling(d.GdiName, mode);
                    if (err != null) throw new Exception(ex.Message + " / Windows fallback: " + err);
                    return "NVAPI failed (" + ex.Message + "); set through Windows display config instead.";
                }
            }
            string e = Native.CcdSetScaling(d.GdiName, mode);
            if (e != null) throw new Exception(e);
            return "Scaling set through Windows display config.";
        }

        static string CcdName(ScaleMode m)
        {
            return m == ScaleMode.FullPanel ? "Stretched (full screen)" : m == ScaleMode.PreserveAspect ? "Aspect ratio" : "Centered";
        }

        /// <summary>Current GPU scaling mode, or null if GPU scaling is off / unknown.</summary>
        public static ScaleMode? GetScale(DisplayInfo d)
        {
            try
            {
                if (d.Vendor == GpuVendor.Amd)
                    return WithAmd<ScaleMode?>(d, p =>
                    {
                        if (Amd.GetGpuScaling(p) != true) return null;
                        if (Amd.GetIntegerScaling(p) == true) return ScaleMode.Integer;
                        var m = Amd.GetScalingMode(p);
                        if (m == 0) return ScaleMode.PreserveAspect;
                        if (m == 1) return ScaleMode.FullPanel;
                        if (m == 2) return ScaleMode.Centered;
                        return null;
                    });
                if (d.Vendor == GpuVendor.Nvidia)
                {
                    switch (Nvidia.GetScaling(d.GdiName))
                    {
                        case 1: case 2: return ScaleMode.FullPanel;
                        case 5: case 6: return ScaleMode.PreserveAspect;
                        case 3: case 7: return ScaleMode.Centered;
                        case 8: return ScaleMode.Integer;
                    }
                    return null;
                }
                string s = Native.CcdGetScaling(d.GdiName);
                if (s.StartsWith("Stretched")) return ScaleMode.FullPanel;
                if (s.StartsWith("Aspect")) return ScaleMode.PreserveAspect;
                if (s.StartsWith("Centered")) return ScaleMode.Centered;
            }
            catch { }
            return null;
        }

        public static string DescribeScaling(DisplayInfo d)
        {
            try
            {
                if (d.Vendor == GpuVendor.Amd)
                    return WithAmd(d, p =>
                    {
                        var gs = Amd.GetGpuScaling(p);
                        var sb = new StringBuilder("GPU scaling: " + (gs == null ? "n/a" : gs.Value ? "On" : "Off"));
                        if (gs == true)
                        {
                            var ism = Amd.GetIntegerScaling(p);
                            var sm = Amd.GetScalingMode(p);
                            string[] names = { "Preserve aspect ratio", "Full panel", "Centered" };
                            sb.Append(" | Mode: " + (sm == null ? "n/a" : (sm >= 0 && sm < 3 ? names[sm.Value] : sm.ToString())));
                            sb.Append(" | Integer: " + (ism == null ? "n/a" : ism.Value ? "On" : "Off"));
                        }
                        return sb.ToString();
                    });
                if (d.Vendor == GpuVendor.Nvidia)
                    return "NVIDIA scaling: " + Nvidia.ScalingName(Nvidia.GetScaling(d.GdiName));
            }
            catch (Exception ex) { return "Scaling: unavailable (" + ex.Message + ")"; }
            return "Windows scaling: " + Native.CcdGetScaling(d.GdiName);
        }

        public static string Diagnostics(DisplayInfo d)
        {
            var sb = new StringBuilder();
            sb.AppendLine(d.ToString());
            sb.AppendLine("  Vendor: " + d.Vendor + "   Windows scaling: " + Native.CcdGetScaling(d.GdiName));
            sb.AppendLine("  " + DescribeScaling(d));
            if (d.Vendor == GpuVendor.Amd)
            {
                try
                {
                    WithAmd(d, p => { sb.AppendLine("  Current timing: " + Amd.GetCurrentTiming(p)); });
                    foreach (var m in ListCustom(d)) sb.AppendLine("  Custom: " + m);
                }
                catch (Exception ex) { sb.AppendLine("  ADLX: " + ex.Message); }
            }
            else if (d.Vendor == GpuVendor.Nvidia)
            {
                try
                {
                    sb.AppendLine("  NVAPI display id: 0x" + Nvidia.DisplayId(d.GdiName).ToString("x8"));
                    var pref = Native.GetPreferredMode(d.GdiName);
                    sb.AppendLine("  Preferred (EDID) mode: " + pref);
                    foreach (var c in Nvidia.ListCustom(d.GdiName))
                    {
                        var t = c.timing;
                        bool listed = Native.GetModes(d.GdiName).Exists(m => m.Width == c.width && m.Height == c.height);
                        sb.AppendLine(string.Format("  Custom: {0}x{1} @ {2} Hz  signal {8}x{9} total {3}x{4}  pclk {5} kHz  hfreq {6:0.0} kHz  in Windows list: {7}",
                            c.width, c.height, t.etc.rr, t.HTotal, t.VTotal, t.pclk * 10,
                            t.HTotal > 0 ? t.pclk * 10.0 / t.HTotal : 0, listed ? "yes" : "NO", t.HVisible, t.VVisible));
                    }
                }
                catch (Exception ex) { sb.AppendLine("  NVAPI: " + ex.Message); }
            }
            return sb.ToString();
        }
    }
}
