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

        // Palette of mockup B ("compact flyout"): neutral dark with a blue accent.
        public static readonly Color Bg = Hex("1f1f1f"), TitleBar = Hex("1a1a1a"), Card = Hex("2b2b2b"), CardHover = Hex("333333"),
            Selected = Hex("383838"), Border = Hex("3d3d3d"), Button = Hex("323232"), ButtonHover = Hex("3a3a3a"),
            Accent = Hex("4c9bff"), AccentHover = Hex("6aadff"), OnAccent = Hex("0b1a2e"),
            Text = Hex("ffffff"), Muted = Hex("a0a0a0"), Sub = Hex("a0a0a0"), SegText = Hex("ffffff"),
            Dashed = Hex("3d3d3d"), Danger = Hex("ff9a9a");

        // 13 px body, 12 px labels, 11 px small, 24 px big value (at 96 dpi).
        public static readonly Font Body = new Font("Segoe UI", 9.75f), BodySemi = new Font("Segoe UI Semibold", 9.75f),
            Label9 = new Font("Segoe UI", 9f), Small = new Font("Segoe UI", 8.25f), Title = new Font("Segoe UI Semibold", 13.5f),
            Value = new Font("Segoe UI Semibold", 12f), Big = new Font("Segoe UI Semibold", 18f);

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
        public Color Fill = Ui.Button, HoverFill = Ui.ButtonHover, Border = Color.Empty;
        public string Glyph;
        public bool Bold;
        public int Radius = 6;
        public FlatButton() { ForeColor = Ui.Text; }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            Ui.Fill(g, Hot && Enabled ? HoverFill : Fill, ClientRectangle, Ui.S(Radius));
            if (Border != Color.Empty)
                using (var pen = new Pen(Border))
                using (var p = Ui.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Ui.S(Radius)))
                    g.DrawPath(pen, p);
            var fg = Enabled ? ForeColor : Ui.Muted;
            var font = Bold ? Ui.BodySemi : Ui.Body;
            var ts = TextRenderer.MeasureText(Text, font, Size.Empty, TextFormatFlags.NoPadding);
            int gw = 0, gap = 0;
            if (!string.IsNullOrEmpty(Glyph)) { gw = TextRenderer.MeasureText(Glyph, Ui.Icon, Size.Empty, TextFormatFlags.NoPadding).Width; gap = string.IsNullOrEmpty(Text) ? 0 : Ui.S(7); }
            int x = (Width - (gw + gap + ts.Width)) / 2;
            if (gw > 0) Ui.Text_(g, Glyph, Ui.Icon, new Rectangle(x, 0, gw + 2, Height), fg, TextFormatFlags.VerticalCenter);
            if (!string.IsNullOrEmpty(Text)) Ui.Text_(g, Text, font, new Rectangle(x + gw + gap, 0, ts.Width + 4, Height), fg, TextFormatFlags.VerticalCenter);
        }
    }

    /// <summary>44 px list row: radio dot, title, small meta text on the right, optional delete button.</summary>
    class ResRow : UiControl
    {
        public string Title = "", Meta = "";
        public bool Checked, CanDelete;
        public event EventHandler DeleteClicked;
        bool hotDel;

        Rectangle DelRect { get { int s = Ui.S(32); return new Rectangle(Width - Ui.S(4) - s, (Height - s) / 2, s, s); } }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool h = CanDelete && DelRect.Contains(e.Location);
            if (h != hotDel) { hotDel = h; Invalidate(); }
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e) { hotDel = false; base.OnMouseLeave(e); }
        protected override void OnClick(EventArgs e)
        {
            var me = e as MouseEventArgs;
            if (CanDelete && me != null && DelRect.Contains(me.Location)) { if (DeleteClicked != null) DeleteClicked(this, EventArgs.Empty); return; }
            base.OnClick(e);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            if (Checked || Hot) Ui.Fill(g, Checked ? Ui.Selected : Ui.CardHover, ClientRectangle, Ui.S(6));
            int d = Ui.S(16), x = Ui.S(12), y = (Height - d) / 2;
            if (Checked)
            {
                using (var b = new SolidBrush(Ui.Accent)) g.FillEllipse(b, x, y, d, d);
                int h = Ui.S(6);
                using (var b = new SolidBrush(Ui.Selected)) g.FillEllipse(b, x + (d - h) / 2f, y + (d - h) / 2f, h, h);
            }
            else using (var pen = new Pen(Ui.Muted, Ui.S(1.5f))) g.DrawEllipse(pen, x + 0.75f, y + 0.75f, d - 1.5f, d - 1.5f);

            int right = CanDelete ? DelRect.Left - Ui.S(4) : Width - Ui.S(12);
            int mw = TextRenderer.MeasureText(Meta, Ui.Small, Size.Empty, TextFormatFlags.NoPadding).Width;
            Ui.Text_(g, Meta, Ui.Small, new Rectangle(right - mw, 0, mw + 2, Height), Ui.Muted, TextFormatFlags.VerticalCenter);
            int tx = x + d + Ui.S(12);
            Ui.Text_(g, Title, Checked ? Ui.BodySemi : Ui.Body, new Rectangle(tx, 0, right - mw - tx - Ui.S(8), Height), Ui.Text, TextFormatFlags.VerticalCenter);
            if (CanDelete)
            {
                var r = DelRect;
                if (hotDel) Ui.Fill(g, Ui.ButtonHover, r, Ui.S(6));
                Ui.Text_(g, Ui.GlyphDelete, Ui.Icon, r, hotDel ? Ui.Text : Ui.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }
    }

    /// <summary>36 px number field: card fill, 1 px border, 2 px accent underline while focused.</summary>
    class Field : Control
    {
        public readonly TextBox Box;
        public Field()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Box = new TextBox { BorderStyle = BorderStyle.None, BackColor = Ui.Card, ForeColor = Ui.Text, Font = Ui.Body, MaxLength = 5 };
            Box.KeyPress += (s, e) => { if (!char.IsDigit(e.KeyChar) && !char.IsControl(e.KeyChar)) e.Handled = true; };
            Box.GotFocus += (s, e) => Invalidate();
            Box.LostFocus += (s, e) => Invalidate();
            Controls.Add(Box);
            Cursor = Cursors.IBeam;
            Click += (s, e) => Box.Focus();
        }
        public int Value { get { int v; return int.TryParse(Box.Text, out v) ? v : 0; } set { Box.Text = value.ToString(); } }
        protected override void OnLayout(LayoutEventArgs e)
        {
            Box.SetBounds(Ui.S(10), (Height - Box.PreferredHeight) / 2, Width - Ui.S(20), Box.PreferredHeight);
            base.OnLayout(e);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Ui.Bg); Ui.Hq(g);
            Ui.Fill(g, Ui.Border, ClientRectangle, Ui.S(6));
            Ui.Fill(g, Ui.Card, new Rectangle(1, 1, Width - 2, Height - 2), Ui.S(5));
            if (Box.Focused)
                using (var b = new SolidBrush(Ui.Accent)) g.FillRectangle(b, Ui.S(4), Height - Ui.S(2), Width - Ui.S(8), Ui.S(2));
        }
    }

    /// <summary>36 px dropdown-style button: text on the left, chevron on the right, 1 px border.</summary>
    class SelectButton : UiControl
    {
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            Ui.Fill(g, Ui.Border, ClientRectangle, Ui.S(6));
            Ui.Fill(g, Hot ? Ui.CardHover : Ui.Card, new Rectangle(1, 1, Width - 2, Height - 2), Ui.S(5));
            int pad = Ui.S(12);
            Ui.Text_(g, Text, Ui.Body, new Rectangle(pad, 0, Width - pad * 3, Height), Ui.Text, TextFormatFlags.VerticalCenter);
            Ui.Text_(g, Ui.GlyphDown, Ui.Icon, new Rectangle(Width - pad - Ui.S(14), 0, Ui.S(16), Height), Ui.Muted, TextFormatFlags.VerticalCenter);
        }
    }
}
