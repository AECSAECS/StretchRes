using System;
using System.Windows.Forms;

namespace StretchRes
{
    static class Program
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        [STAThread]
        static int Main(string[] args)
        {
#if CLI
            return Cli.Run(args);
#else
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Length == 2 && args[0] == "--snap")
            {
                // Renders the window to a PNG (used to check the UI) and exits.
                using (var f = new MainForm())
                {
                    f.Show(); Application.DoEvents(); System.Threading.Thread.Sleep(300); Application.DoEvents();
                    // DrawToBitmap includes the title bar and borders, so capture the whole window.
                    using (var bmp = new System.Drawing.Bitmap(f.Width, f.Height))
                    {
                        f.DrawToBitmap(bmp, new System.Drawing.Rectangle(0, 0, bmp.Width, bmp.Height));
                        bmp.Save(args[1], System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                Amd.Shutdown();
                return 0;
            }
            try { Application.Run(new MainForm()); }
            finally { Amd.Shutdown(); }
            return 0;
#endif
        }
    }
}
