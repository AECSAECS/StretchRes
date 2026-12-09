// Draws the StretchRes logo and writes assets\StretchRes.ico (16-256 px) and assets\logo.png (256 px).
// Logo: a blue rounded square with a dark monitor outline and a two-headed "stretch" arrow inside.
// Build and run: .\tools\make-icon.ps1
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

static class MakeIcon
{
    static readonly Color Blue = Color.FromArgb(0x4c, 0x9b, 0xff), Ink = Color.FromArgb(0x0b, 0x1a, 0x2e);

    static GraphicsPath Round(RectangleF r, float rad)
    {
        var p = new GraphicsPath(); float d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }

    public static Bitmap Draw(int s)
    {
        var bmp = new Bitmap(s, s, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);
            float u = s / 32f; // design grid: 32 x 32
            using (var b = new SolidBrush(Blue)) using (var p = Round(new RectangleF(0, 0, s, s), 7 * u)) g.FillPath(b, p);

            float w = Math.Max(1.5f, 2.2f * u);
            using (var pen = new Pen(Ink, w) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var ink = new SolidBrush(Ink))
            {
                // Monitor and stand
                using (var p = Round(new RectangleF(5 * u, 7 * u, 22 * u, 14.5f * u), 2 * u)) g.DrawPath(pen, p);
                g.DrawLine(pen, 16 * u, 21.5f * u, 16 * u, 24.5f * u);
                g.DrawLine(pen, 11.5f * u, 25 * u, 20.5f * u, 25 * u);
                // Two-headed arrow across the screen
                float y = 14.25f * u;
                g.DrawLine(pen, 9.5f * u, y, 22.5f * u, y);
                g.FillPolygon(ink, new[] { new PointF(8 * u, y), new PointF(11.5f * u, y - 3 * u), new PointF(11.5f * u, y + 3 * u) });
                g.FillPolygon(ink, new[] { new PointF(24 * u, y), new PointF(20.5f * u, y - 3 * u), new PointF(20.5f * u, y + 3 * u) });
            }
        }
        return bmp;
    }

    // One ICO entry as a classic 32-bit DIB (BGRA bottom-up + 1-bit AND mask).
    static byte[] Dib(Bitmap bmp)
    {
        int s = bmp.Width, maskStride = ((s + 31) / 32) * 4;
        var ms = new MemoryStream(); var w = new BinaryWriter(ms);
        w.Write(40); w.Write(s); w.Write(s * 2); w.Write((short)1); w.Write((short)32);
        w.Write(0); w.Write(s * s * 4 + maskStride * s); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
        for (int y = s - 1; y >= 0; y--)
            for (int x = 0; x < s; x++) { var c = bmp.GetPixel(x, y); w.Write(c.B); w.Write(c.G); w.Write(c.R); w.Write(c.A); }
        for (int y = s - 1; y >= 0; y--)
        {
            var row = new byte[maskStride];
            for (int x = 0; x < s; x++) if (bmp.GetPixel(x, y).A == 0) row[x / 8] |= (byte)(0x80 >> (x % 8));
            w.Write(row);
        }
        return ms.ToArray();
    }

    static void Main(string[] args)
    {
        string dir = args.Length > 0 ? args[0] : "assets";
        Directory.CreateDirectory(dir);
        int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 256 };
        var data = new byte[sizes.Length][];
        for (int i = 0; i < sizes.Length; i++)
            using (var b = Draw(sizes[i]))
            {
                if (sizes[i] == 256) { var ms = new MemoryStream(); b.Save(ms, ImageFormat.Png); data[i] = ms.ToArray(); b.Save(Path.Combine(dir, "logo.png"), ImageFormat.Png); }
                else data[i] = Dib(b);
            }
        using (var f = new BinaryWriter(File.Create(Path.Combine(dir, "StretchRes.ico"))))
        {
            f.Write((short)0); f.Write((short)1); f.Write((short)sizes.Length);
            int off = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                f.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i])); f.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                f.Write((byte)0); f.Write((byte)0); f.Write((short)1); f.Write((short)32);
                f.Write(data[i].Length); f.Write(off); off += data[i].Length;
            }
            foreach (var d in data) f.Write(d);
        }
        Console.WriteLine("Wrote " + Path.Combine(dir, "StretchRes.ico") + " and logo.png");
    }
}
