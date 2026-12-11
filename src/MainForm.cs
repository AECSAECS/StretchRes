// Main window, layout "B · Compact flyout": a card with the desktop's current resolution and a Native button,
// a list of resolutions (native + every custom one; click to switch the desktop instantly), an Add row,
// a Scaling dropdown and a footer with the display. Switching the desktop is what stretches borderless games.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace StretchRes
{
    public class MainForm : Form
    {
        static readonly string[] ScaleNames = { "Stretched (fill screen)", "Black bars (keep aspect)", "Centered (no scaling)", "Integer (sharp pixels)" };

        List<DisplayInfo> displays = new List<DisplayInfo>();
        DisplayInfo display;

        RoundPanel card, listCard;
        Label lblNowCap, lblNow, lblNowSub, capRes, capAdd, capScale, lblX, lblFoot;
        FlatButton bNative, bAdd;
        Field fW, fH;
        SelectButton selScale;
        readonly List<ResRow> rows = new List<ResRow>();
        readonly Timer statusTimer = new Timer { Interval = 6000 };
        string footInfo = "";

        public MainForm()
        {
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) Ui.Scale = g.DpiX / 96f;
            Func<float, int> S = Ui.S;

            Text = "StretchRes";
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            BackColor = Ui.Bg; ForeColor = Ui.Text; Font = Ui.Body;
            ClientSize = new Size(S(360), S(508));
            StartPosition = FormStartPosition.CenterScreen;

            card = new RoundPanel { Fill = Ui.Card, BackColor = Ui.Bg };
            lblNowCap = new Label { Text = "Desktop now", Font = Ui.Small, ForeColor = Ui.Muted, BackColor = Ui.Card, AutoSize = true, Location = new Point(S(16), S(14)) };
            lblNow = new Label { Font = Ui.Big, ForeColor = Ui.Text, BackColor = Ui.Card, AutoSize = true, Location = new Point(S(13), S(29)) };
            lblNowSub = new Label { Font = Ui.Label9, ForeColor = Ui.Accent, BackColor = Ui.Card, AutoSize = true, Location = new Point(S(16), S(64)) };
            bNative = new FlatButton { Text = "Native", Border = Ui.Border, Size = new Size(S(72), S(32)) };
            bNative.Click += (s, e) => { var n = NativeMode(); SwitchTo(n.Width, n.Height, n.Hz); };
            card.Controls.AddRange(new Control[] { lblNowCap, lblNow, lblNowSub, bNative });
            Controls.Add(card);

            capRes = Caption("Resolutions");
            listCard = new RoundPanel { Fill = Ui.Card, BackColor = Ui.Bg };
            Controls.Add(capRes); Controls.Add(listCard);

            capAdd = Caption("Add");
            fW = new Field { Value = 1440 };
            fH = new Field { Value = 1080 };
            lblX = new Label { Text = "×", Font = Ui.Body, ForeColor = Ui.Muted, BackColor = Ui.Bg, AutoSize = true };
            bAdd = new FlatButton { Text = "Add", Bold = true, Fill = Ui.Accent, HoverFill = Ui.AccentHover, ForeColor = Ui.OnAccent };
            bAdd.Click += (s, e) => DoAdd();
            fH.Box.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; DoAdd(); } };
            Controls.AddRange(new Control[] { capAdd, fW, lblX, fH, bAdd });

            capScale = Caption("Scaling");
            selScale = new SelectButton { Text = "Choose scaling" };
            selScale.Click += (s, e) => ShowScaleMenu();
            Controls.Add(capScale); Controls.Add(selScale);

            lblFoot = new Label { Font = Ui.Small, ForeColor = Ui.Muted, BackColor = Ui.Bg, AutoEllipsis = true, Cursor = Cursors.Hand };
            lblFoot.Click += (s, e) => ChooseDisplay();
            Controls.Add(lblFoot);
            statusTimer.Tick += (s, e) => { statusTimer.Stop(); lblFoot.ForeColor = Ui.Muted; lblFoot.Text = footInfo; };

            Load += (s, e) => Init();
        }

        static Label Caption(string text)
        {
            return new Label { Text = text, AutoSize = true, Font = Ui.Label9, ForeColor = Ui.Muted, BackColor = Ui.Bg };
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Ui.DarkTitle(this); }

        /// <summary>Stacks every block top to bottom (16 px padding, 14 px gaps) and sizes the window to fit.</summary>
        void Relayout()
        {
            Func<float, int> S = Ui.S;
            int x = S(16), w = ClientSize.Width - S(32), y = S(16), gap = S(14);

            card.SetBounds(x, y, w, S(95));
            bNative.Location = new Point(w - S(16) - bNative.Width, (card.Height - bNative.Height) / 2);
            y += card.Height + gap;

            capRes.Location = new Point(x, y); y += S(22);
            int rowH = S(44), shown = Math.Max(1, Math.Min(rows.Count, 6));
            listCard.SetBounds(x, y, w, S(8) + rowH * shown);
            listCard.AutoScroll = rows.Count > 6;
            for (int i = 0; i < rows.Count; i++)
                rows[i].SetBounds(S(4), S(4) + i * rowH, w - S(8) - (rows.Count > 6 ? SystemInformation.VerticalScrollBarWidth : 0), rowH);
            y += listCard.Height + gap;

            capAdd.Location = new Point(x, y); y += S(22);
            int bw = S(64), xw = S(20), fw = (w - bw - xw - S(16)) / 2, h = S(36);
            fW.SetBounds(x, y, fw, h);
            lblX.Location = new Point(x + fw + S(8) + (xw - lblX.PreferredWidth) / 2, y + (h - lblX.PreferredHeight) / 2);
            fH.SetBounds(x + fw + S(8) + xw, y, fw, h);
            bAdd.SetBounds(x + w - bw, y, bw, h);
            y += h + gap;

            capScale.Location = new Point(x, y); y += S(22);
            selScale.SetBounds(x, y, w, h);
            y += h + gap;

            lblFoot.SetBounds(x, y, w, S(20));
            y += S(20) + S(14);
            ClientSize = new Size(ClientSize.Width, y);
        }

        void Init()
        {
            displays = Native.GetDisplays();
            display = displays.Find(d => d.Primary) ?? (displays.Count > 0 ? displays[0] : null);
            if (display == null) { Relayout(); Status("No active displays found.", true); return; }
            RefreshView();
        }

        /// <summary>Re-reads the display, its scaling and its custom resolutions, and redraws everything.</summary>
        void RefreshView()
        {
            displays = Native.GetDisplays();
            var d = displays.Find(x => x.GdiName == display.GdiName);
            if (d != null) display = d;

            var cur = Native.GetCurrentMode(display.GdiName);
            var nat = NativeMode();
            bool native = cur.Width == nat.Width && cur.Height == nat.Height;
            var sc = Controller.GetScale(display);

            lblNow.Text = cur.Width + "×" + cur.Height;
            lblNowSub.Text = (native ? "Native" : sc.HasValue ? ScaleNames[(int)sc.Value].Split(' ')[0] : "Custom") + " · " + cur.Hz + " Hz";
            lblNowSub.ForeColor = native ? Ui.Muted : Ui.Accent;
            bNative.Enabled = !native;
            selScale.Text = sc.HasValue ? ScaleNames[(int)sc.Value] : "Choose scaling";

            foreach (var r in rows) { listCard.Controls.Remove(r); r.Dispose(); }
            rows.Clear();
            AddRow(nat.Width, nat.Height, "Native", native, false, null);
            foreach (var c in Customs())
            {
                if (c.Width == nat.Width && c.Height == nat.Height) continue;
                AddRow(c.Width, c.Height, Aspect(c.Width, c.Height), cur.Width == c.Width && cur.Height == c.Height, true, c);
            }

            footInfo = (string.IsNullOrEmpty(display.MonitorName) ? display.GdiName : display.MonitorName) + " · " +
                       display.AdapterName.Replace("AMD Radeon ", "").Replace("NVIDIA GeForce ", "") +
                       (sc.HasValue && sc.Value != ScaleMode.Centered ? " · GPU scaling on" : "") + (displays.Count > 1 ? "  ▾" : "");
            if (!statusTimer.Enabled) { lblFoot.ForeColor = Ui.Muted; lblFoot.Text = footInfo; }
            Relayout();
        }

        void AddRow(int w, int h, string meta, bool on, bool canDelete, Mode? custom)
        {
            var row = new ResRow { Title = w + "×" + h, Meta = meta, Checked = on, CanDelete = canDelete };
            int ww = w, hh = h;
            row.Click += (s, e) => SwitchTo(ww, hh, 0);
            if (custom.HasValue) { var c = custom.Value; row.DeleteClicked += (s, e) => DoDelete(c); }
            rows.Add(row);
            listCard.Controls.Add(row);
        }

        static string Aspect(int w, int h)
        {
            int a = w, b = h;
            while (b != 0) { int t = a % b; a = b; b = t; }
            int x = w / a, y = h / a;
            if (x == 8 && y == 5) { x = 16; y = 10; }
            return x <= 32 && y <= 32 ? x + ":" + y : "";
        }

        /// <summary>The panel's native mode: the monitor's preferred (EDID) resolution at its highest refresh rate.
        /// Falls back to the largest listed resolution if Windows can't report it.</summary>
        Mode NativeMode()
        {
            var pref = Native.GetPreferredMode(display.GdiName);
            var modes = Native.GetModes(display.GdiName);
            var best = new Mode();
            foreach (var m in modes)
            {
                if (pref.Width > 0)
                {
                    if (m.Width == pref.Width && m.Height == pref.Height && m.Hz > best.Hz) best = m;
                    continue;
                }
                long a = (long)m.Width * m.Height, b = (long)best.Width * best.Height;
                if (a > b || (a == b && m.Hz > best.Hz)) best = m;
            }
            if (best.Width == 0 && pref.Width > 0) best = pref;
            return best;
        }

        List<Mode> Customs()
        {
            try { return Controller.ListCustom(display); }
            catch (Exception ex) { Status(ex.Message, true); return new List<Mode>(); }
        }

        void SwitchTo(int w, int h, int hz)
        {
            Busy(() =>
            {
                var cur = Native.GetCurrentMode(display.GdiName);
                if (hz == 0)
                {
                    // Keep the panel's refresh rate if the resolution offers it, otherwise use its highest.
                    foreach (var m in Native.GetModes(display.GdiName))
                        if (m.Width == w && m.Height == h && (m.Hz == cur.Hz || (hz != cur.Hz && m.Hz > hz))) hz = m.Hz;
                    if (hz == 0)
                    {
                        Status(display.Vendor == GpuVendor.Nvidia
                            ? "Windows doesn't list " + w + "×" + h + ". Delete it and add it again. If it persists, run StretchResCli diag."
                            : w + "×" + h + " isn't in Windows' list yet. Sign out and back in.", true);
                        return;
                    }
                }
                if (cur.Width == w && cur.Height == h && cur.Hz == hz) return;
                // Not saved to the registry: a restart or sign-out also returns to normal.
                string err = Native.SetMode(display.GdiName, w, h, hz, false);
                if (err != null) { Status(err, true); return; }
                RefreshView();
            });
        }

        void ShowScaleMenu()
        {
            if (display == null) return;
            var m = Ui.Menu();
            var sc = Controller.GetScale(display);
            for (int i = 0; i < ScaleNames.Length; i++)
            {
                var mode = (ScaleMode)i;
                var it = Ui.AddItem(m, ScaleNames[i], (s, e) => Busy(() => { Controller.SetScale(display, mode); RefreshView(); }));
                if (sc.HasValue && sc.Value == mode) it.Font = Ui.BodySemi;
            }
            m.MinimumSize = new Size(selScale.Width, 0);
            m.Show(selScale, new Point(0, selScale.Height + 2));
        }

        void Status(string msg, bool error)
        {
            lblFoot.ForeColor = error ? Ui.Danger : Ui.Muted;
            lblFoot.Text = msg;
            statusTimer.Stop(); statusTimer.Start();
        }

        void ChooseDisplay()
        {
            displays = Native.GetDisplays();
            if (displays.Count < 2) return;
            var m = Ui.Menu();
            foreach (var d in displays)
            {
                var dd = d;
                var it = Ui.AddItem(m, (string.IsNullOrEmpty(d.MonitorName) ? d.GdiName : d.MonitorName) + "   " + d.Width + "×" + d.Height + " @ " + d.Hz + " Hz",
                    (s, e) => { display = dd; RefreshView(); });
                if (display != null && d.GdiName == display.GdiName) it.Font = Ui.BodySemi;
            }
            m.Show(lblFoot, new Point(0, -m.PreferredSize.Height - 2));
        }

        void Busy(Action a)
        {
            if (display == null) return;
            Cursor = Cursors.WaitCursor;
            try { a(); }
            catch (Exception ex) { Status(ex.Message, true); }
            finally { Cursor = Cursors.Default; }
        }

        void DoAdd()
        {
            // AMD: 60 Hz is enough (with GPU scaling the driver offers it at every panel rate; it refuses high-rate
            // custom timings anyway). NVIDIA saves a custom mode only at the rate it was created with, so use the
            // panel's native rate there (Controller falls back to 60 Hz if the driver refuses it).
            int w = fW.Value, h = fH.Value, hz = 60;
            if (display != null && display.Vendor == GpuVendor.Nvidia) { int n = NativeMode().Hz; if (n > 0) hz = n; }
            if (w < 320 || w > 16384 || h < 200 || h > 16384) { Status("Width 320–16384, height 200–16384.", true); return; }
            Busy(() =>
            {
                // GPU scaling makes the driver stretch the lower resolution to the panel.
                if (!Controller.GetScale(display).HasValue) Controller.SetScale(display, ScaleMode.FullPanel);
                if (Customs().Exists(c => c.Width == w && c.Height == h)) { Status(w + "×" + h + " is already in the list.", false); return; }
                Controller.AddCustom(display, w, h, hz, () => ConfirmForm.Ask(this));
                // The driver re-enumerates modes asynchronously; wait up to ~8 s for Windows to list it.
                bool listed = false;
                for (int i = 0; i < 16 && !listed; i++)
                {
                    System.Threading.Thread.Sleep(500);
                    Application.DoEvents();
                    listed = Native.GetModes(display.GdiName).Exists(m => m.Width == w && m.Height == h);
                }
                RefreshView();
                if (listed) Status("Added " + w + "×" + h + ". Click it to use it.", false);
                else Status("Saved, but Windows hasn't listed it yet. Sign out and back in.", true);
            });
        }

        void DoDelete(Mode c)
        {
            Busy(() =>
            {
                var cur = Native.GetCurrentMode(display.GdiName);
                if (cur.Width == c.Width && cur.Height == c.Height) { Status("Switch to Native before deleting " + c.Width + "×" + c.Height + ".", true); return; }
                Controller.RemoveCustom(display, c.Width, c.Height, c.Hz);
                RefreshView();
                Status("Deleted " + c.Width + "×" + c.Height + ".", false);
            });
        }
    }

    /// <summary>"Keep this resolution?" dialog that reverts automatically after 15 seconds.</summary>
    public class ConfirmForm : Form
    {
        int left = 15;

        public static bool Ask(IWin32Window owner)
        {
            using (var f = new ConfirmForm()) return f.ShowDialog(owner) == DialogResult.Yes;
        }

        ConfirmForm()
        {
            Func<float, int> S = Ui.S;
            Text = "StretchRes";
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Ui.Bg; ForeColor = Ui.Text; Font = Ui.Body;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            ClientSize = new Size(S(380), S(140));
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true; MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false; KeyPreview = true;

            Controls.Add(new Label { Text = "Does the screen look right?", Font = Ui.BodySemi, ForeColor = Ui.Text, AutoSize = true, Location = new Point(S(20), S(18)) });
            var lbl = new Label { Font = Ui.Label9, ForeColor = Ui.Muted, AutoSize = true, Location = new Point(S(20), S(44)) };
            Controls.Add(lbl);
            var keep = new FlatButton { Text = "Keep", Bold = true, Fill = Ui.Accent, HoverFill = Ui.AccentHover, ForeColor = Color.White, Location = new Point(S(152), S(86)), Size = new Size(S(100), S(36)) };
            var rev = new FlatButton { Text = "Revert", Location = new Point(S(260), S(86)), Size = new Size(S(100), S(36)) };
            keep.Click += (s, e) => DialogResult = DialogResult.Yes;
            rev.Click += (s, e) => DialogResult = DialogResult.No;
            Controls.Add(keep); Controls.Add(rev);
            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) DialogResult = DialogResult.Yes;
                else if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.No;
            };

            var t = new Timer { Interval = 1000 };
            Action upd = () => lbl.Text = "Testing the new resolution. Reverting in " + left + " s.";
            upd();
            t.Tick += (s, e) => { left--; upd(); if (left <= 0) { t.Stop(); DialogResult = DialogResult.No; } };
            Shown += (s, e) => t.Start();
            FormClosed += (s, e) => t.Dispose();
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Ui.DarkTitle(this); }
    }
}
