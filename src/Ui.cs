// Dark theme + custom-drawn controls (design "C").
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace StretchRes
{
    static class Ui
    {
        public static float Scale = 1f;
        public static int S(float v) { return (int)Math.Round(v * Scale); }

        public static Color Hex(string h)
        {
            return Color.FromArgb(Convert.ToInt32(h.Substring(0, 2), 16), Convert.ToInt32(h.Substring(2, 2), 16), Convert.ToInt32(h.Substring(4, 2), 16));
        }

        public static readonly Color Bg = Hex("121318"), TitleBar = Hex("0d0e12"), Side = Hex("17181e"), Card = Hex("1c1d24"),
            CardHover = Hex("25262f"), Hover = Hex("1f2028"), Selected = Hex("2a2550"), Accent = Hex("534ab7"), AccentHover = Hex("6158c8"),
            Text = Hex("e6e6ea"), Muted = Hex("8d8f99"), Sub = Hex("7d7f89"), SubSel = Hex("afa9ec"), SegText = Hex("b9bbc4"),
            Dashed = Hex("3a3c47"), DashedText = Hex("9a9ca6"), BadgeBg = Hex("142f2a"), BadgeText = Hex("5dcaa5"),
            Danger = Hex("f09595"), Ok = Hex("5dcaa5");

        public static readonly Font Body = new Font("Segoe UI", 9.75f), BodySemi = new Font("Segoe UI Semibold", 9.75f),
            Label9 = new Font("Segoe UI", 9f), Small = new Font("Segoe UI", 8.25f), Title = new Font("Segoe UI Semibold", 13.5f),
            Value = new Font("Segoe UI Semibold", 12f);

        static Font _icon;
        public static Font Icon
        {
            get
            {
                if (_icon == null)
                {
                    string name = "Segoe MDL2 Assets";
                    using (var fc = new InstalledFontCollection())
                        foreach (var f in fc.Families) if (f.Name == "Segoe Fluent Icons") name = f.Name;
                    _icon = new Font(name, 9.75f);
                }
                return _icon;
            }
        }

        public const string GlyphAdd = "", GlyphUndo = "", GlyphDown = "", GlyphDelete = "", GlyphInfo = "";

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Fill(Graphics g, Color c, Rectangle r, int rad)
        {
            using (var b = new SolidBrush(c))
            using (var p = Round(new RectangleF(r.X, r.Y, r.Width - 1, r.Height - 1), rad))
                g.FillPath(b, p);
        }

        public static void Hq(Graphics g) { g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; }

        public static void Text_(Graphics g, string s, Font f, Rectangle r, Color c, TextFormatFlags flags)
        {
            TextRenderer.DrawText(g, s, f, r, c, flags | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);
        public static void DarkTitle(Form f)
        {
            try
            {
                int on = 1; DwmSetWindowAttribute(f.Handle, 20, ref on, 4);           // immersive dark mode
                int cap = TitleBar.R | (TitleBar.G << 8) | (TitleBar.B << 16); DwmSetWindowAttribute(f.Handle, 35, ref cap, 4); // caption color (Win11)
                int txt = Muted.R | (Muted.G << 8) | (Muted.B << 16); DwmSetWindowAttribute(f.Handle, 36, ref txt, 4);         // title text color
            }
            catch { }
        }

        class DarkColors : ProfessionalColorTable
        {
            public override Color MenuItemSelected { get { return Selected; } }
            public override Color MenuItemBorder { get { return Selected; } }
            public override Color MenuBorder { get { return Dashed; } }
            public override Color ToolStripDropDownBackground { get { return Card; } }
            public override Color ImageMarginGradientBegin { get { return Card; } }
            public override Color ImageMarginGradientMiddle { get { return Card; } }
            public override Color ImageMarginGradientEnd { get { return Card; } }
            public override Color SeparatorDark { get { return Dashed; } }
            public override Color SeparatorLight { get { return Card; } }
        }

        public static ContextMenuStrip Menu()
        {
            var m = new ContextMenuStrip { Renderer = new ToolStripProfessionalRenderer(new DarkColors()), ShowImageMargin = false, BackColor = Card, ForeColor = Text, Font = Body };
            return m;
        }

        public static ToolStripMenuItem AddItem(ContextMenuStrip m, string text, EventHandler h)
        {
            var it = new ToolStripMenuItem(text) { ForeColor = Text, Padding = new Padding(4, 3, 4, 3) };
            it.Click += h;
            m.Items.Add(it);
            return it;
        }
    }

    /// <summary>Base for owner-drawn controls: double-buffered, tracks hover.</summary>
    class UiControl : Control
    {
        protected bool Hot;
        public UiControl()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            Cursor = Cursors.Hand;
        }
        protected Color Surface { get { var rp = Parent as RoundPanel; return rp != null ? rp.Fill : (Parent != null ? Parent.BackColor : BackColor); } }
        protected Graphics Begin(PaintEventArgs e) { e.Graphics.Clear(Surface); Ui.Hq(e.Graphics); return e.Graphics; }
        protected override void OnMouseEnter(EventArgs e) { Hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { Hot = false; Invalidate(); base.OnMouseLeave(e); }
    }

    /// <summary>Panel with a rounded filled background.</summary>
    class RoundPanel : Panel
    {
        public Color Fill = Ui.Card;
        public int Radius = 8;
        public RoundPanel() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true); }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent != null ? Parent.BackColor : BackColor);
            Ui.Hq(e.Graphics);
            Ui.Fill(e.Graphics, Fill, ClientRectangle, Ui.S(Radius));
        }
    }

    class FlatButton : UiControl
    {
        public Color Fill = Ui.Card, HoverFill = Ui.CardHover;
        public string Glyph;
        public bool Bold;
        public FlatButton() { ForeColor = Ui.SegText; }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            Ui.Fill(g, Hot ? HoverFill : Fill, ClientRectangle, Ui.S(8));
            var font = Bold ? Ui.BodySemi : Ui.Body;
            var ts = TextRenderer.MeasureText(Text, font, Size.Empty, TextFormatFlags.NoPadding);
            int gw = 0, gap = 0;
            if (!string.IsNullOrEmpty(Glyph)) { gw = TextRenderer.MeasureText(Glyph, Ui.Icon, Size.Empty, TextFormatFlags.NoPadding).Width; gap = Ui.S(7); }
            int x = (Width - (gw + gap + ts.Width)) / 2;
            if (gw > 0) Ui.Text_(g, Glyph, Ui.Icon, new Rectangle(x, 0, gw + 2, Height), ForeColor, TextFormatFlags.VerticalCenter);
            Ui.Text_(g, Text, font, new Rectangle(x + gw + gap, 0, ts.Width + 4, Height), ForeColor, TextFormatFlags.VerticalCenter);
        }
    }

    class Segmented : UiControl
    {
        public string[] Items = new string[0];
        int _sel, _hover = -1;
        public event EventHandler SelectedIndexChanged;
        public int SelectedIndex
        {
            get { return _sel; }
            set { if (_sel != value) { _sel = value; Invalidate(); } }
        }
        Rectangle Seg(int i)
        {
            int pad = Ui.S(3), n = Math.Max(Items.Length, 1);
            int w = (Width - pad * 2 - pad * (n - 1)) / n;
            return new Rectangle(pad + i * (w + pad), pad, w, Height - pad * 2);
        }
        int Hit(Point p) { for (int i = 0; i < Items.Length; i++) if (Seg(i).Contains(p)) return i; return -1; }
        protected override void OnMouseMove(MouseEventArgs e) { int h = Hit(e.Location); if (h != _hover) { _hover = h; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = -1; base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            int h = Hit(e.Location);
            if (h >= 0 && h != _sel) { _sel = h; Invalidate(); if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty); }
            base.OnMouseDown(e);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            Ui.Fill(g, Ui.Card, ClientRectangle, Ui.S(8));
            for (int i = 0; i < Items.Length; i++)
            {
                var r = Seg(i);
                if (i == _sel) Ui.Fill(g, Ui.Accent, r, Ui.S(6));
                else if (i == _hover) Ui.Fill(g, Ui.CardHover, r, Ui.S(6));
                Ui.Text_(g, Items[i], Ui.Label9, r, i == _sel ? Color.White : Ui.SegText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }
    }

    /// <summary>Wide card that opens a menu: big value on the left, a hint below it, a chevron on the right.</summary>
    class DropButton : UiControl
    {
        string _sub = "";
        public string Sub { get { return _sub; } set { _sub = value ?? ""; Invalidate(); } }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            Ui.Fill(g, Hot ? Ui.CardHover : Ui.Card, ClientRectangle, Ui.S(8));
            int pad = Ui.S(14);
            Ui.Text_(g, Text, Ui.Value, new Rectangle(pad, Ui.S(7), Width - pad * 3, Ui.S(24)), Ui.Text, TextFormatFlags.Left);
            Ui.Text_(g, _sub, Ui.Small, new Rectangle(pad, Ui.S(31), Width - pad * 3, Ui.S(16)), Ui.Sub, TextFormatFlags.Left);
            Ui.Text_(g, Ui.GlyphDown, Ui.Icon, new Rectangle(Width - pad - Ui.S(14), 0, Ui.S(16), Height), Ui.SegText, TextFormatFlags.VerticalCenter);
        }
    }

    /// <summary>Rounded card with a caption and an editable number (e.g. "Width / 1440").</summary>
    class StatCard : RoundPanel
    {
        readonly TextBox box;
        int _value;
        public event EventHandler Committed;

        public StatCard(string caption, string suffix)
        {
            Controls.Add(new Label { Text = caption, Font = Ui.Small, ForeColor = Ui.Sub, BackColor = Ui.Card, AutoSize = true, Location = new Point(Ui.S(11), Ui.S(8)) });
            box = new TextBox { BorderStyle = BorderStyle.None, BackColor = Ui.Card, ForeColor = Ui.Text, Font = Ui.Value, Location = new Point(Ui.S(11), Ui.S(27)), Width = Ui.S(suffix == null ? 120 : 44), MaxLength = 5 };
            box.KeyPress += (s, e) => { if (!char.IsDigit(e.KeyChar) && !char.IsControl(e.KeyChar)) e.Handled = true; };
            box.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Commit(); } };
            box.Leave += (s, e) => Commit();
            Controls.Add(box);
            if (suffix != null)
            {
                var suf = new Label { Text = suffix.Trim(), Font = Ui.Value, ForeColor = Ui.Text, BackColor = Ui.Card, AutoSize = true, Location = new Point(Ui.S(11) + box.Width, Ui.S(27)), Padding = Padding.Empty, Margin = Padding.Empty };
                Controls.Add(suf);
                box.TextChanged += (s, e) =>
                {
                    int tw = TextRenderer.MeasureText(box.Text.Length > 0 ? box.Text : "0", Ui.Value, Size.Empty, TextFormatFlags.NoPadding).Width;
                    box.Width = tw + Ui.S(2);
                    suf.Left = box.Right; // the Label's own left padding gives the natural space
                };
            }
            Cursor = Cursors.IBeam;
            Click += (s, e) => box.Focus();
        }

        public int Value { get { return _value; } set { _value = value; box.Text = value.ToString(); } }

        void Commit()
        {
            int v;
            if (!int.TryParse(box.Text, out v)) { box.Text = _value.ToString(); return; }
            if (v == _value) return;
            int old = _value; _value = v;
            if (Committed != null) Committed(this, EventArgs.Empty);
            if (_value == old) box.Text = old.ToString(); // rejected by handler
        }

        public void Reject(int old) { _value = old; box.Text = old.ToString(); }
    }
}
