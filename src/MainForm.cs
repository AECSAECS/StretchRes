// Main window: create custom resolutions so games can use them. Never changes the desktop resolution.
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

        SideList list;
        Label lblName, lblSub, lblStatus;
        Badge badge;
        StatCard cW, cH, cHz;
        Segmented seg;
        FlatButton bSave, bDelete;

        public MainForm()
        {
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) Ui.Scale = g.DpiX / 96f;
            Func<float, int> S = Ui.S;

            Text = "StretchRes";
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            BackColor = Ui.Bg; ForeColor = Ui.Text; Font = Ui.Body;
            ClientSize = new Size(S(720), S(360));
            StartPosition = FormStartPosition.CenterScreen;

            list = new SideList { Location = Point.Empty, Size = new Size(S(200), ClientSize.Height), BackColor = Ui.Side };
            list.SelectionChanged += (s, e) => ShowSelected();
            list.NewClicked += (s, e) => NewResolution();
            var menu = Ui.Menu();
            Ui.AddItem(menu, "Delete", (s, e) => DoDelete());
            menu.Opening += (s, e) => { if (list.HitIndex(list.PointToClient(Cursor.Position)) < 0) e.Cancel = true; };
            list.ContextMenuStrip = menu;
            Controls.Add(list);

            int x = S(220), w = S(480);

            lblName = new Label { Location = new Point(x - S(2), S(12)), Size = new Size(S(360), S(30)), Font = Ui.Title, ForeColor = Ui.Text, BackColor = Ui.Bg, AutoEllipsis = true };
            Controls.Add(lblName);
            lblSub = new Label { Location = new Point(x, S(44)), AutoSize = true, Font = Ui.Label9, ForeColor = Ui.Muted, BackColor = Ui.Bg, Cursor = Cursors.Hand };
            lblSub.Click += (s, e) => ChooseDisplay();
            lblSub.MouseEnter += (s, e) => lblSub.ForeColor = Ui.Text;
            lblSub.MouseLeave += (s, e) => lblSub.ForeColor = Ui.Muted;
            Controls.Add(lblSub);
            badge = new Badge { Text = "In game list", Location = new Point(x + w - S(96), S(22)), Size = new Size(S(96), S(24)), Visible = false };
            Controls.Add(badge);

            int cw = (w - S(16)) / 3;
            cW = new StatCard("Width", null) { Location = new Point(x, S(76)), Size = new Size(cw, S(58)) };
            cH = new StatCard("Height", null) { Location = new Point(x + cw + S(8), S(76)), Size = new Size(cw, S(58)) };
            cHz = new StatCard("Refresh", "Hz") { Location = new Point(x + (cw + S(8)) * 2, S(76)), Size = new Size(w - (cw + S(8)) * 2, S(58)) };
            cW.Committed += (s, e) => EditNumber(cW, 320, 16384);
            cH.Committed += (s, e) => EditNumber(cH, 200, 16384);
            cHz.Committed += (s, e) => EditNumber(cHz, 23, 1000);
            Controls.Add(cW); Controls.Add(cH); Controls.Add(cHz);

            seg = new Segmented { Items = new[] { "Stretched", "Black bars", "Centered", "Integer" }, Location = new Point(x, S(146)), Size = new Size(w, S(34)), SelectedIndex = -1 };
            seg.SelectedIndexChanged += (s, e) => DoScale();
            Controls.Add(seg);

            var row = new RoundPanel { Location = new Point(x, S(192)), Size = new Size(w, S(38)), BackColor = Ui.Bg };
            row.Controls.Add(new Label { Text = Ui.GlyphInfo, Font = Ui.Icon, ForeColor = Ui.Muted, BackColor = Ui.Card, AutoSize = true, Location = new Point(S(10), S(11)) });
            row.Controls.Add(new Label { Text = "In-game, pick the resolution in exclusive Fullscreen (borderless adds black bars).", Font = Ui.Label9, ForeColor = Ui.SegText, BackColor = Ui.Card, AutoSize = true, Location = new Point(S(32), S(10)) });
            Controls.Add(row);

            bDelete = new FlatButton { Text = "Delete", Glyph = Ui.GlyphDelete, Location = new Point(x + w - S(110), S(244)), Size = new Size(S(110), S(40)) };
            bDelete.Click += (s, e) => DoDelete();
            bSave = new FlatButton { Text = "Save resolution", Bold = true, Fill = Ui.Accent, HoverFill = Ui.AccentHover, ForeColor = Color.White, Location = new Point(x, S(244)), Size = new Size(w - S(118), S(40)) };
            bSave.Click += (s, e) => DoSave();
            Controls.Add(bDelete); Controls.Add(bSave);

            lblStatus = new Label { Location = new Point(x, S(296)), Size = new Size(w, S(56)), Font = Ui.Small, ForeColor = Ui.Muted, BackColor = Ui.Bg };
            Controls.Add(lblStatus);

            Load += (s, e) => Init();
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
            lblSub.Text = (string.IsNullOrEmpty(display.MonitorName) ? "Display" : display.MonitorName) + " · " + display.Width + "×" + display.Height + " @ " + display.Hz + " Hz  ▾";
            var sc = Controller.GetScale(display);
            seg.SelectedIndex = sc.HasValue ? (int)sc.Value : -1;
            ReloadList(null);
            NewResolution();
        }

        void ReloadList(Mode? select)
        {
            var modes = Native.GetModes(display.GdiName);
            list.Items = new List<SideItem>();
            try
            {
                foreach (var c in Controller.ListCustom(display))
                {
                    int max = 0;
                    foreach (var m in modes) if (m.Width == c.Width && m.Height == c.Height && m.Hz > max) max = m.Hz;
                    list.Items.Add(new SideItem
                    {
                        Title = c.Width + "×" + c.Height,
                        Sub = max > 0 ? "In game list · up to " + max + " Hz" : "Saved at " + c.Hz + " Hz · not listed yet",
                        Mode = c
                    });
                }
            }
            catch (Exception ex) { Status(ex.Message, true); }
            list.SelectedIndex = -1;
            if (select.HasValue)
                for (int i = 0; i < list.Items.Count; i++)
                    if (list.Items[i].Mode.Width == select.Value.Width && list.Items[i].Mode.Height == select.Value.Height) list.SelectedIndex = i;
            list.Invalidate();
        }

        void NewResolution()
        {
            list.SelectedIndex = -1;
            lblName.Text = "New resolution";
            cW.Value = 1440; cH.Value = 1080; cHz.Value = display != null ? display.Hz : 60;
            UpdateBadge();
        }

        void ShowSelected()
        {
            if (list.SelectedIndex < 0) return;
            var m = list.Items[list.SelectedIndex].Mode;
            lblName.Text = m.Width + "×" + m.Height;
            cW.Value = m.Width; cH.Value = m.Height; cHz.Value = display.Hz;
            UpdateBadge();
        }

        void EditNumber(StatCard card, int min, int max)
        {
            int v = card.Value;
            if (v < min || v > max) { Status("Enter a value from " + min + " to " + max + ".", true); card.Reject(Math.Max(min, Math.Min(max, v))); }
            if (list.SelectedIndex >= 0)
            {
                var m = list.Items[list.SelectedIndex].Mode;
                if (m.Width != cW.Value || m.Height != cH.Value) { list.SelectedIndex = -1; lblName.Text = "New resolution"; }
            }
            UpdateBadge();
        }

        void UpdateBadge()
        {
            if (display == null) { badge.Visible = false; return; }
            int w = cW.Value, h = cH.Value, hz = cHz.Value;
            badge.Visible = Native.GetModes(display.GdiName).Exists(m => m.Width == w && m.Height == h && m.Hz == hz);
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
            finally { Cursor = Cursors.Default; UpdateBadge(); }
        }

        void DoScale()
        {
            if (seg.SelectedIndex < 0) return;
            Busy(() =>
            {
                Status(Controller.SetScale(display, (ScaleMode)seg.SelectedIndex), false);
                ReloadList(list.SelectedIndex >= 0 ? (Mode?)list.Items[list.SelectedIndex].Mode : null);
            });
        }

        void DoSave()
        {
            int w = cW.Value, h = cH.Value, hz = cHz.Value;
            Busy(() =>
            {
                var notes = new List<string>();
                // GPU scaling makes the driver stretch the game's resolution to the panel.
                var mode = seg.SelectedIndex >= 0 ? (ScaleMode)seg.SelectedIndex : ScaleMode.FullPanel;
                if (seg.SelectedIndex < 0) { notes.Add(Controller.SetScale(display, mode)); seg.SelectedIndex = (int)mode; }

                if (Native.GetModes(display.GdiName).Exists(m => m.Width == w && m.Height == h && m.Hz == hz))
                {
                    Status(w + "×" + h + " @ " + hz + " Hz is already in your game's resolution list.", false);
                    return;
                }
                Controller.AddCustom(display, w, h, hz, () => ConfirmForm.Ask(this));
                // The driver re-enumerates modes asynchronously; wait up to ~8 s for Windows to list it.
                int bestHz = 0;
                for (int i = 0; i < 16 && bestHz != hz; i++)
                {
                    System.Threading.Thread.Sleep(500);
                    Application.DoEvents();
                    bestHz = 0;
                    foreach (var m in Native.GetModes(display.GdiName))
                        if (m.Width == w && m.Height == h && (m.Hz == hz || (bestHz != hz && m.Hz > bestHz))) bestHz = m.Hz;
                }
                if (bestHz > 0)
                    Status("Saved. " + w + "×" + h + " @ " + bestHz + " Hz is in your game's list. Restart the game if it's already open, " +
                           "and set it to exclusive fullscreen.", false);
                else
                    Status("Saved to the driver, but Windows hasn't listed it yet. Restart the game, or sign out and back in.", true);
                ReloadList(new Mode { Width = w, Height = h, Hz = hz });
                if (list.SelectedIndex >= 0) lblName.Text = w + "×" + h;
            });
        }

        void DoDelete()
        {
            Mode? target = null;
            if (list.SelectedIndex >= 0) target = list.Items[list.SelectedIndex].Mode;
            else
                foreach (var it in list.Items)
                    if (it.Mode.Width == cW.Value && it.Mode.Height == cH.Value) target = it.Mode;
            if (target == null) { Status("Select a saved resolution on the left to delete it.", true); return; }
            var t = target.Value;
            Busy(() =>
            {
                Status(Controller.RemoveCustom(display, t.Width, t.Height, t.Hz), false);
                ReloadList(null);
                NewResolution();
            });
        }
    }

    /// <summary>"Keep this resolution?" dialog that reverts automatically after 15 seconds (NVIDIA trial step).</summary>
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
