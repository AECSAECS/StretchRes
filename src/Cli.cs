// Command-line interface (StretchResCli.exe). Handy for per-game scripts / shortcuts.
using System;
using System.Collections.Generic;

namespace StretchRes
{
    public static class Cli
    {
        const string Usage =
@"StretchRes CLI - custom resolutions and GPU scaling for AMD / NVIDIA

  StretchResCli list                         List displays, current mode and scaling
  StretchResCli diag                         Detailed driver info (timings, custom modes)
  StretchResCli modes                        List available resolutions
  StretchResCli custom                       List custom resolutions
  StretchResCli add <W> <H> [Hz]             Create a custom resolution (Hz defaults to current)
  StretchResCli remove <W> <H> [Hz]          Delete a custom resolution
  StretchResCli set <W> <H> [Hz] [--temp]    Switch the desktop resolution (--temp = don't save)
  StretchResCli scale <full|aspect|center|integer>
                                             Set GPU scaling mode (full = stretched)
  StretchResCli stretch <W> <H> [Hz]         add (if needed) + scale full + set, in one go

Options:  --display N   Use display N from 'list' (default: primary)
Example:  StretchResCli stretch 1440 1080";

        public static int Run(string[] argv)
        {
            var args = new List<string>(argv);
            int displayIdx = -1;
            int di = args.IndexOf("--display");
            if (di >= 0 && di + 1 < args.Count) { displayIdx = int.Parse(args[di + 1]); args.RemoveRange(di, 2); }
            bool temp = args.Remove("--temp");

            if (args.Count == 0 || args[0] == "help" || args[0] == "-h" || args[0] == "--help") { Console.WriteLine(Usage); return 0; }

            try
            {
                var displays = Native.GetDisplays();
                if (displays.Count == 0) throw new Exception("No active displays found.");
                DisplayInfo d = null;
                if (displayIdx >= 0)
                {
                    if (displayIdx >= displays.Count) throw new Exception("No display " + displayIdx + ".");
                    d = displays[displayIdx];
                }
                else d = displays.Find(x => x.Primary) ?? displays[0];

                string cmd = args[0].ToLowerInvariant();
                switch (cmd)
                {
                    case "list":
                        for (int i = 0; i < displays.Count; i++)
                            Console.WriteLine("[" + i + "] " + displays[i] + "\n     " + Controller.DescribeScaling(displays[i]));
                        return 0;
                    case "diag":
                        foreach (var x in displays) Console.WriteLine(Controller.Diagnostics(x));
                        return 0;
                    case "modes":
                        foreach (var m in Native.GetModes(d.GdiName)) Console.WriteLine("  " + m);
                        return 0;
                    case "custom":
                        foreach (var m in Controller.ListCustom(d)) Console.WriteLine("  " + m);
                        return 0;
                    case "add":
                        {
                            int w, h, hz; ParseRes(args, d, out w, out h, out hz);
                            Console.WriteLine(Controller.AddCustom(d, w, h, hz, null));
                            return 0;
                        }
                    case "remove":
                        {
                            int w = int.Parse(args[1]), h = int.Parse(args[2]), hz = args.Count > 3 ? int.Parse(args[3]) : 0;
                            Console.WriteLine(Controller.RemoveCustom(d, w, h, hz));
                            return 0;
                        }
                    case "set":
                        {
                            int w, h, hz; ParseRes(args, d, out w, out h, out hz);
                            string err = Native.SetMode(d.GdiName, w, h, hz, !temp);
                            if (err != null) throw new Exception(err);
                            Console.WriteLine("Desktop set to " + w + "x" + h + " @ " + hz + " Hz.");
                            return 0;
                        }
                    case "scale":
                        if (args.Count < 2) throw new Exception("scale needs: full | aspect | center | integer");
                        Console.WriteLine(Controller.SetScale(d, ParseScale(args[1])));
                        return 0;
                    case "stretch":
                        {
                            int w, h, hz; ParseRes(args, d, out w, out h, out hz);
                            Console.WriteLine(Controller.SetScale(d, ScaleMode.FullPanel));
                            bool exists = Native.GetModes(d.GdiName).Exists(m => m.Width == w && m.Height == h && m.Hz == hz);
                            if (!exists)
                            {
                                Console.WriteLine(Controller.AddCustom(d, w, h, hz, null));
                                System.Threading.Thread.Sleep(1500); // let the driver re-enumerate modes
                            }
                            string err = Native.SetMode(d.GdiName, w, h, hz, !temp);
                            if (err != null) throw new Exception(err);
                            Console.WriteLine("Desktop set to " + w + "x" + h + " @ " + hz + " Hz, stretched to full screen.");
                            return 0;
                        }
                    default:
                        Console.WriteLine(Usage);
                        return 1;
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("Error: " + ex.Message);
                return 2;
            }
            finally { Amd.Shutdown(); }
        }

        static void ParseRes(List<string> a, DisplayInfo d, out int w, out int h, out int hz)
        {
            if (a.Count < 3) throw new Exception("Expected: <width> <height> [Hz]");
            w = int.Parse(a[1]); h = int.Parse(a[2]);
            hz = a.Count > 3 ? int.Parse(a[3]) : d.Hz;
            if (w < 320 || h < 200 || w > 16384 || h > 16384 || hz < 23 || hz > 1000) throw new Exception("Resolution or refresh rate out of range.");
        }

        public static ScaleMode ParseScale(string s)
        {
            switch (s.ToLowerInvariant())
            {
                case "full": case "fullscreen": case "stretch": case "stretched": return ScaleMode.FullPanel;
                case "aspect": case "preserve": return ScaleMode.PreserveAspect;
                case "center": case "centered": return ScaleMode.Centered;
                case "integer": case "int": return ScaleMode.Integer;
            }
            throw new Exception("Unknown scale mode '" + s + "'. Use full, aspect, center or integer.");
        }
    }
}
