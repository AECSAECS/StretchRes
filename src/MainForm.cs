// Main window: one menu with native plus every custom resolution you made. Picking one switches the desktop
// to it, which is what stretches games that run at the desktop resolution (borderless). Below it: GPU scaling
// and a form to add new custom resolutions.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace StretchRes
{
    public class MainForm : Form
    {
        List<DisplayInfo> displays = new List<DisplayInfo>();
        DisplayInfo display;

        Label lblSub, lblStatus;
        DropButton dRes;
        StatCard cW, cH, cHz;
        Segmented seg;
        FlatButton bAdd;

        public MainForm()
        {
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) Ui.Scale = g.DpiX / 96f;
            Func<float, int> S = Ui.S;

            Text = "StretchRes";
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            BackColor = Ui.Bg; ForeColor = Ui.Text; Font = Ui.Body;
            ClientSize = new Size(S(460), S(420));
            StartPosition = FormStartPosition.CenterScreen;

            int x = S(20), w = S(420);

            Controls.Add(new Label { Text = "StretchRes", Location = new Point(x - S(2), S(12)), AutoSize = true, Font = Ui.Title, ForeColor = Ui.Text, BackColor = Ui.Bg });
            lblSub = new Label { Location = new Point(x, S(44)), AutoSize = true, Font = Ui.Label9, ForeColor = Ui.Muted, BackColor = Ui.Bg, Cursor = Cursors.Hand };
            lblSub.Click += (s, e) => ChooseDisplay();
            lblSub.MouseEnter += (s, e) => lblSub.ForeColor = Ui.Text;
            lblSub.MouseLeave += (s, e) => lblSub.ForeColor = Ui.Muted;
            Controls.Add(lblSub);

            Controls.Add(Caption("Resolution", x, S(76)));
            dRes = new DropButton { Location = new Point(x, S(96)), Size = new Size(w, S(52)) };
            dRes.Click += (s, e) => ShowResMenu();
            Controls.Add(dRes);

            Controls.Add(Caption("Scaling", x, S(162)));
            seg = new Segmented { Items = new[] { "Stretched", "Black bars", "Centered", "Integer" }, Location = new Point(x, S(182)), Size = new Size(w, S(34)), SelectedIndex = -1 };
            seg.SelectedIndexChanged += (s, e) => DoScale();
            Controls.Add(seg);

            Controls.Add(Caption("Add a resolution", x, S(230)));
            int cw = (w - S(16)) / 3;
            cW = new StatCard("Width", null) { Location = new Point(x, S(250)), Size = new Size(cw, S(58)), Value = 1440 };
            cH = new StatCard("Height", null) { Location = new Point(x + cw + S(8), S(250)), Size = new Size(cw, S(58)), Value = 1080 };
            cHz = new StatCard("Refresh", "Hz") { Location = new Point(x + (cw + S(8)) * 2, S(250)), Size = new Size(w - (cw + S(8)) * 2, S(58)), Value = 60 };
            cW.Committed += (s, e) => EditNumber(cW, 320, 16384);
            cH.Committed += (s, e) => EditNumber(cH, 200, 16384);
            cHz.Committed += (s, e) => EditNumber(cHz, 23, 1000);
            Controls.Add(cW); Controls.Add(cH); Controls.Add(cHz);

            bAdd = new FlatButton { Text = "Add resolution", Glyph = Ui.GlyphAdd, Bold = true, Fill = Ui.Accent, HoverFill = Ui.AccentHover, ForeColor = Color.White, Location = new Point(x, S(318)), Size = new Size(w, S(40)) };
            bAdd.Click += (s, e) => DoAdd();
            Controls.Add(bAdd);

            lblStatus = new Label { Location = new Point(x, S(368)), Size = new Size(w, S(48)), Font = Ui.Small, ForeColor = Ui.Muted, BackColor = Ui.Bg };
            Controls.Add(lblStatus);

            Load += (s, e) => Init();
        }

        static Label Caption(string text, int x, int y)
        {
            return new Label { Text = text, Location = new Point(x, y), AutoSize = true, Font = Ui.Label9, ForeColor = Ui.Sub, BackColor = Ui.Bg };
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Ui.DarkTitle(this); }

        void Init()
        {
            displays = Native.GetDisplays();
            display = displays.Find(d => d.Primary) ?? (displays.Count > 0 ? displays[0] : null);
            if (display == null) { Status("No active displays found.", true); return; }
            LoadDisplay();
            Status(display.AdapterName + " · " + Controller.DescribeScaling(display), false);
        }

        void LoadDisplay()
        {
            var sc = Controller.GetScale(display);
            seg.SelectedIndex = sc.HasValue ? (int)sc.Value : -1;
            cHz.Value = 60;
            RefreshView();
        }

        /// <summary>Re-reads the display and shows its current resolution in the header and the menu card.</summary>
        void RefreshView()
        {
            displays = Native.GetDisplays();
            var d = displays.Find(x => x.GdiName == display.GdiName);
            if (d != null) display = d;
            lblSub.Text = (string.IsNullOrEmpty(display.MonitorName) ? "Display" : display.MonitorName) + " · " + display.AdapterName + "  ▾";

            var cur = Native.GetCurrentMode(display.GdiName);
            var nat = NativeMode();
            bool native = cur.Width == nat.Width && cur.Height == nat.Height;
            dRes.Text = cur.Width + "×" + cur.Height + "  ·  " + cur.Hz + " Hz";
            dRes.Sub = native ? "Native. Pick a stretched resolution from this menu."
                              : "Stretched on the desktop. Pick native (" + nat.Width + "×" + nat.Height + ") to go back.";
        }

        /// <summary>The panel's native mode: the largest resolution at its highest refresh rate.</summary>
        Mode NativeMode()
        {
            var best = new Mode();
            foreach (var m in Native.GetModes(display.GdiName))
            {
                long a = (long)m.Width * m.Height, b = (long)best.Width * best.Height;
                if (a > b || (a == b && m.Hz > best.Hz)) best = m;
            }
            return best;
        }

        List<Mode> Customs()
        {
            try { return Controller.ListCustom(display); }
            catch (Exception ex) { Status(ex.Message, true); return new List<Mode>(); }
        }

        void ShowResMenu()
        {
            if (display == null) return;
            var cur = Native.GetCurrentMode(display.GdiName);
            var nat = NativeMode();
            var customs = Customs();
            var m = Ui.Menu();

            var itNat = Ui.AddItem(m, nat.Width + "×" + nat.Height + "   Native", (s, e) => SwitchTo(nat.Width, nat.Height, nat.Hz));
            if (cur.Width == nat.Width && cur.Height == nat.Height) itNat.Font = Ui.BodySemi;
            if (customs.Count > 0) m.Items.Add(new ToolStripSeparator());
            foreach (var c in customs)
            {
                var cc = c;
                var it = Ui.AddItem(m, c.Width + "×" + c.Height, (s, e) => SwitchTo(cc.Width, cc.Height, 0));
                if (cur.Width == c.Width && cur.Height == c.Height) it.Font = Ui.BodySemi;
            }
            if (customs.Count == 0)
            {
                var none = Ui.AddItem(m, "No custom resolutions yet. Add one below.", null);
                none.Enabled = false;
            }
            else
            {
                m.Items.Add(new ToolStripSeparator());
                var del = new ToolStripMenuItem("Delete") { ForeColor = Ui.Text, Padding = new Padding(4, 3, 4, 3) };
                var dd = (ToolStripDropDownMenu)del.DropDown;
                dd.Renderer = m.Renderer; dd.ShowImageMargin = false; dd.BackColor = Ui.Card; dd.ForeColor = Ui.Text; dd.Font = Ui.Body;
                foreach (var c in customs)
                {
                    var cc = c;
                    var it = new ToolStripMenuItem(c.Width + "×" + c.Height) { ForeColor = Ui.Text, Padding = new Padding(4, 3, 4, 3) };
                    it.Click += (s, e) => DoDelete(cc);
                    dd.Items.Add(it);
                }
                m.Items.Add(del);
            }
            m.MinimumSize = new Size(dRes.Width, 0);
            m.Show(dRes, new Point(0, dRes.Height + 2));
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
                    if (hz == 0) { Status(w + "×" + h + " isn't in Windows' list yet. Sign out and back in, then try again.", true); return; }
                }
                if (cur.Width == w && cur.Height == h && cur.Hz == hz) { Status("Already at " + w + "×" + h + " @ " + hz + " Hz.", false); return; }

                // Not saved to the registry: a restart or sign-out also returns to normal.
                string err = Native.SetMode(display.GdiName, w, h, hz, false);
                if (err != null) { Status(err, true); return; }
                RefreshView();
                var nat = NativeMode();
                Status(w == nat.Width && h == nat.Height ? "Back to native " + w + "×" + h + " @ " + hz + " Hz."
                                                         : "Desktop is now " + w + "×" + h + " @ " + hz + " Hz. Start your game.", false);
            });
        }

        void EditNumber(StatCard card, int min, int max)
        {
            int v = card.Value;
            if (v < min || v > max) { Status("Enter a value from " + min + " to " + max + ".", true); card.Reject(Math.Max(min, Math.Min(max, v))); }
        }

        void Status(string msg, bool error)
        {
            lblStatus.ForeColor = error ? Ui.Danger : Ui.Muted;
            lblStatus.Text = msg;
        }

        void ChooseDisplay()
        {
            displays = Native.GetDisplays();
            var m = Ui.Menu();
            foreach (var d in displays)
            {
                var dd = d;
                var it = Ui.AddItem(m, (string.IsNullOrEmpty(d.MonitorName) ? d.GdiName : d.MonitorName) + "   " + d.Width + "×" + d.Height + " @ " + d.Hz + " Hz",
                    (s, e) => { display = dd; LoadDisplay(); Status(dd.AdapterName + " · " + Controller.DescribeScaling(dd), false); });
                if (display != null && d.GdiName == display.GdiName) it.Font = Ui.BodySemi;
            }
            m.Show(lblSub, new Point(0, lblSub.Height + 2));
        }

        void Busy(Action a)
        {
            if (display == null) return;
            Cursor = Cursors.WaitCursor;
            try { a(); }
            catch (Exception ex) { Status(ex.Message, true); }
            finally { Cursor = Cursors.Default; }
        }

        void DoScale()
        {
            if (seg.SelectedIndex < 0) return;
            Busy(() => Status(Controller.SetScale(display, (ScaleMode)seg.SelectedIndex), false));
        }

        void DoAdd()
        {
            int w = cW.Value, h = cH.Value, hz = cHz.Value;
            Busy(() =>
            {
                // GPU scaling makes the driver stretch the lower resolution to the panel.
                if (seg.SelectedIndex < 0) { Controller.SetScale(display, ScaleMode.FullPanel); seg.SelectedIndex = (int)ScaleMode.FullPanel; }

                if (Customs().Exists(c => c.Width == w && c.Height == h))
                {
                    Status(w + "×" + h + " is already in the menu above.", false);
                    return;
                }
                Controller.AddCustom(display, w, h, hz, () => ConfirmForm.Ask(this));
                // The driver re-enumerates modes asynchronously; wait up to ~8 s for Windows to list it.
                bool listed = false;
                for (int i = 0; i < 16 && !listed; i++)
                {
                    System.Threading.Thread.Sleep(500);
                    Application.DoEvents();
                    listed = Native.GetModes(display.GdiName).Exists(m => m.Width == w && m.Height == h);
                }
                if (listed)
                    Status("Added " + w + "×" + h + ". Pick it from the Resolution menu to stretch the desktop and your game.", false);
                else
                    Status("Saved to the driver, but Windows hasn't listed it yet. Sign out and back in.", true);
            });
        }

        void DoDelete(Mode c)
        {
            Busy(() =>
            {
                var cur = Native.GetCurrentMode(display.GdiName);
                if (cur.Width == c.Width && cur.Height == c.Height)
                {
                    Status("The desktop is using " + c.Width + "×" + c.Height + ". Switch to native first, then delete it.", true);
                    return;
                }
                Status(Controller.RemoveCustom(display, c.Width, c.Height, c.Hz), false);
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
