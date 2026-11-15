using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GPUfanBox
{
    internal sealed class MainForm : Form
    {
        private readonly Settings _s;
        private readonly FanController _ctl = new FanController();
        private readonly Timer _timer = new Timer { Interval = 1000 };

        private bool _allowShow;
        private bool _exiting;
        private bool _shutDown;
        private bool _dirty;
        private bool _updatingUi;

        private Label _title;
        private ComboBox _gpuBox;
        private StatTile _tileTemp, _tileFan, _tileRpm;
        private Label _modeLabel, _manualLabel, _sliderValue, _hint, _themeLabel, _langLabel, _status;
        private SegmentedControl _modeSeg, _themeSeg, _langSeg;
        private Slider _slider;
        private CurveEditor _curve;
        private Button _reset, _exit;
        private ToggleSwitch _autostart;
        private ImageButton _kofi;
        private readonly ToolTip _tip = new ToolTip();

        private NotifyIcon _tray;
        private ContextMenuStrip _menu;
        private ToolStripMenuItem _miOpen, _miAuto, _miManual, _miCurve, _miQuit;
        private Icon _trayIcon;
        private string _trayIconKey;

        public MainForm(Settings settings, bool startHidden)
        {
            _s = settings;
            _allowShow = !startHidden;

            Font = new Font("Segoe UI", 9f);
            AutoScaleMode = AutoScaleMode.None;
            Icon = Icons.CreateAppIcon();
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(Ui.S(600), Ui.S(690));
            MinimumSize = new Size(Ui.S(560), Ui.S(600));

            BuildUi();
            BuildTray();
            LoadSettingsIntoUi();
            ApplyLanguage();
            ApplyTheme();

            SystemEvents.SessionEnding += OnSessionEnding;
            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

            _timer.Tick += (s, e) =>
            {
                RunTick();
                if (_dirty) { _s.Save(); _dirty = false; }
            };
            RunTick();
            _timer.Start();
        }

        // ---------- Aufbau ----------

        private static TableLayoutPanel Row(int columns, int bottomMargin)
        {
            var p = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = columns, AutoSize = true, Margin = new Padding(0, 0, 0, bottomMargin) };
            return p;
        }

        private static Label InlineLabel(bool bold = false) => new Label
        {
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Font = bold ? new Font("Segoe UI Semibold", 9f) : null,
            Margin = new Padding(0, 0, Ui.S(8), 0)
        };

        private void BuildUi()
        {
            SuspendLayout();
            int S(int v) => Ui.S(v);

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                Padding = new Padding(S(16), S(12), S(16), S(12))
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            // Kopfzeile
            var header = Row(2, S(8));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _title = new Label { AutoSize = true, Font = new Font("Segoe UI Semibold", 12f), Anchor = AnchorStyles.Left, Margin = new Padding(0) };
            _gpuBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = S(200), Visible = false, Anchor = AnchorStyles.Right };
            _gpuBox.SelectedIndexChanged += (s, e) =>
            {
                if (_updatingUi || _gpuBox.SelectedIndex < 0) return;
                _s.GpuIndex = _gpuBox.SelectedIndex;
                _dirty = true;
                RunTick();
            };
            header.Controls.Add(_title, 0, 0);
            header.Controls.Add(_gpuBox, 1, 0);

            // Messwerte
            var tiles = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 3, Height = S(78), Margin = new Padding(0, 0, 0, S(10)) };
            for (int i = 0; i < 3; i++) tiles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            _tileTemp = new StatTile { Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(5), 0) };
            _tileFan = new StatTile { Dock = DockStyle.Fill, Margin = new Padding(S(5), 0, S(5), 0) };
            _tileRpm = new StatTile { Dock = DockStyle.Fill, Margin = new Padding(S(5), 0, 0, 0) };
            tiles.Controls.Add(_tileTemp, 0, 0);
            tiles.Controls.Add(_tileFan, 1, 0);
            tiles.Controls.Add(_tileRpm, 2, 0);

            // Modus
            var modes = Row(2, S(8));
            modes.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            modes.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _modeLabel = InlineLabel(true);
            _modeSeg = new SegmentedControl { Anchor = AnchorStyles.Left, Margin = new Padding(0) };
            _modeSeg.SelectedIndexChanged += (s, e) =>
            {
                if (_updatingUi) return;
                _s.Mode = (FanMode)_modeSeg.SelectedIndex;
                _dirty = true;
                UpdateModeUi();
                RunTick();
            };
            modes.Controls.Add(_modeLabel, 0, 0);
            modes.Controls.Add(_modeSeg, 1, 0);

            // Manuell
            var manual = Row(3, S(4));
            manual.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            manual.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            manual.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(56)));
            _manualLabel = InlineLabel();
            _slider = new Slider { Minimum = 30, Maximum = 100, Dock = DockStyle.Fill, Margin = new Padding(0) };
            _sliderValue = new Label { AutoSize = true, Anchor = AnchorStyles.Right, Font = new Font("Segoe UI Semibold", 10f) };
            _slider.ValueChanged += (s, e) =>
            {
                _sliderValue.Text = L.Pct(_slider.Value);
                if (_updatingUi) return;
                _s.ManualPercent = _slider.Value;
                _dirty = true;
                if (_s.Mode == FanMode.Manual) RunTick();
            };
            manual.Controls.Add(_manualLabel, 0, 0);
            manual.Controls.Add(_slider, 1, 0);
            manual.Controls.Add(_sliderValue, 2, 0);

            // Kurve
            _curve = new CurveEditor { Dock = DockStyle.Fill, MinimumSize = new Size(0, S(180)), Margin = new Padding(0, S(2), 0, S(2)) };
            _curve.CurveChanged += (s, e) =>
            {
                _s.Curve = _curve.Points;
                _dirty = true;
                if (_s.Mode == FanMode.Curve) RunTick();
            };

            var curveBar = Row(2, S(8));
            curveBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            curveBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _hint = new Label { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, S(2), S(8), 0) };
            _reset = new Button { AutoSize = true, Anchor = AnchorStyles.Right, Padding = new Padding(S(8), S(2), S(8), S(2)) };
            _reset.Click += (s, e) =>
            {
                _curve.Points = Settings.DefaultCurve();
                _s.Curve = _curve.Points;
                _dirty = true;
                if (_s.Mode == FanMode.Curve) RunTick();
            };
            curveBar.Controls.Add(_hint, 0, 0);
            curveBar.Controls.Add(_reset, 1, 0);

            // Autostart + Ko-fi-Knopf
            var startRow = Row(3, S(6));
            startRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            startRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            startRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _autostart = new ToggleSwitch { Anchor = AnchorStyles.Left, Margin = new Padding(0) };
            _autostart.CheckedChanged += OnAutostartChanged;
            startRow.Controls.Add(_autostart, 0, 0);
            var kofiImage = ImageButton.FromResource("GPUfanBox.kofi.png");
            if (kofiImage != null)
            {
                _kofi = new ImageButton(kofiImage, S(28)) { Anchor = AnchorStyles.Right, Margin = new Padding(S(8), 0, 0, 0) };
                _kofi.Click += (s, e) => DesktopShell.OpenUrl(this, L.KofiUrl);
                startRow.Controls.Add(_kofi, 2, 0);
            }

            // Design + Sprache
            var look = Row(4, S(10));
            for (int i = 0; i < 4; i++) look.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _themeLabel = InlineLabel();
            _themeSeg = new SegmentedControl { Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, S(22), 0) };
            _themeSeg.SelectedIndexChanged += (s, e) =>
            {
                if (_updatingUi) return;
                _s.Theme = (ThemeMode)_themeSeg.SelectedIndex;
                _dirty = true;
                ApplyTheme();
            };
            _langLabel = InlineLabel();
            _langSeg = new SegmentedControl { Anchor = AnchorStyles.Left, Margin = new Padding(0) };
            _langSeg.SelectedIndexChanged += (s, e) =>
            {
                if (_updatingUi) return;
                _s.Language = (AppLanguage)_langSeg.SelectedIndex;
                L.Current = _s.Language;
                _dirty = true;
                ApplyLanguage();
            };
            look.Controls.Add(_themeLabel, 0, 0);
            look.Controls.Add(_themeSeg, 1, 0);
            look.Controls.Add(_langLabel, 2, 0);
            look.Controls.Add(_langSeg, 3, 0);

            // Fußzeile
            var footer = Row(2, 0);
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _status = new Label { Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(0, 0, S(8), 0) };
            _exit = new Button { AutoSize = true, Anchor = AnchorStyles.Right, Padding = new Padding(S(10), S(2), S(10), S(2)) };
            _exit.Click += (s, e) => ExitApp();
            footer.Controls.Add(_status, 0, 0);
            footer.Controls.Add(_exit, 1, 0);

            var rows = new Control[] { header, tiles, modes, manual, _curve, curveBar, startRow, look, footer };
            for (int i = 0; i < rows.Length; i++)
            {
                root.RowStyles.Add(rows[i] == _curve ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
                root.Controls.Add(rows[i], 0, i);
            }
            root.RowCount = rows.Length;

            Controls.Add(root);
            ResumeLayout(true);
        }

        private void BuildTray()
        {
            _menu = new ContextMenuStrip();
            _miOpen = new ToolStripMenuItem("", null, (s, e) => ShowFromTray()) { Font = new Font(_menu.Font, FontStyle.Bold) };
            _miAuto = new ToolStripMenuItem("", null, (s, e) => SetMode(FanMode.Auto));
            _miManual = new ToolStripMenuItem("", null, (s, e) => SetMode(FanMode.Manual));
            _miCurve = new ToolStripMenuItem("", null, (s, e) => SetMode(FanMode.Curve));
            _miQuit = new ToolStripMenuItem("", null, (s, e) => ExitApp());
            _menu.Items.AddRange(new ToolStripItem[] { _miOpen, new ToolStripSeparator(), _miAuto, _miManual, _miCurve, new ToolStripSeparator(), _miQuit });
            _menu.Opening += (s, e) =>
            {
                _miAuto.Checked = _s.Mode == FanMode.Auto;
                _miManual.Checked = _s.Mode == FanMode.Manual;
                _miCurve.Checked = _s.Mode == FanMode.Curve;
            };

            _tray = new NotifyIcon { Icon = Icon, Text = "GPU", ContextMenuStrip = _menu, Visible = true };
            _tray.MouseClick += (s, e) =>
            {
                if (e.Button != MouseButtons.Left) return;
                if (Visible && WindowState != FormWindowState.Minimized) HideToTray();
                else ShowFromTray();
            };
        }

        private void LoadSettingsIntoUi()
        {
            _updatingUi = true;
            _slider.Value = _s.ManualPercent;
            _curve.Points = _s.Curve;
            _autostart.SetChecked(Autostart.IsEnabled());
            _updatingUi = false;
        }

        /// <summary>Alle Texte in der aktuellen Sprache setzen.</summary>
        private void ApplyLanguage()
        {
            _updatingUi = true;
            SuspendLayout();

            Text = L.AppName + " " + Program.Version;
            if (_ctl.GpuNames.Length == 0) _title.Text = L.SearchingGpu;
            _tileTemp.Caption = L.TileTemp;
            _modeLabel.Text = L.ModeLabel;
            _modeSeg.Items = new[] { L.ModeAuto, L.ModeManual, L.ModeCurve };
            _modeSeg.SetSelected((int)_s.Mode);
            _manualLabel.Text = L.ManualLabel;
            _sliderValue.Text = L.Pct(_slider.Value);
            _hint.Text = L.CurveHint;
            _reset.Text = L.ResetCurve;
            _autostart.Text = L.Autostart;
            _themeLabel.Text = L.ThemeLabel;
            _themeSeg.Items = new[] { L.ThemeSystem, L.ThemeLight, L.ThemeDark };
            _themeSeg.SetSelected((int)_s.Theme);
            _langLabel.Text = L.LanguageLabel;
            _langSeg.Items = new[] { "Deutsch", "English" };
            _langSeg.SetSelected((int)_s.Language);
            _exit.Text = L.Exit;
            if (_kofi != null)
            {
                _tip.SetToolTip(_kofi, L.KofiTip);
                _kofi.AccessibleName = L.KofiAccessible;
            }

            _miOpen.Text = L.TrayOpen;
            _miAuto.Text = L.TrayAuto;
            _miManual.Text = L.ModeManual;
            _miCurve.Text = L.ModeCurve;
            _miQuit.Text = L.TrayExit;

            ResumeLayout(true);
            _updatingUi = false;

            _curve.Invalidate();
            UpdateModeUi();
            UpdateReadouts();
        }

        /// <summary>Helles oder dunkles Design auf alle Elemente anwenden.</summary>
        private void ApplyTheme()
        {
            var t = Theme.Resolve(_s.Theme);
            Theme.Current = t;

            SuspendLayout();
            BackColor = t.Back;
            ForeColor = t.Text;
            ThemeControls(Controls, t);
            _hint.ForeColor = t.Muted;
            ResumeLayout(true);

            _menu.Renderer = new ThemedMenuRenderer(t);
            _menu.BackColor = t.Back;
            _menu.ForeColor = t.Text;

            UpdateModeUi();
            UpdateReadouts();
            Theme.ApplyTitleBar(this, t.IsDark);
            Invalidate(true);
        }

        private static void ThemeControls(Control.ControlCollection controls, Theme t)
        {
            foreach (Control c in controls)
            {
                if (c is Button b)
                {
                    b.FlatStyle = FlatStyle.Flat;
                    b.UseVisualStyleBackColor = false;
                    b.BackColor = t.Surface;
                    b.ForeColor = t.Text;
                    b.FlatAppearance.BorderColor = t.Border;
                    b.FlatAppearance.MouseOverBackColor = t.SurfaceHover;
                    b.FlatAppearance.MouseDownBackColor = t.SurfacePressed;
                }
                else if (c is ComboBox cb)
                {
                    cb.FlatStyle = FlatStyle.Flat;
                    cb.BackColor = t.Surface;
                    cb.ForeColor = t.Text;
                }
                else
                {
                    c.BackColor = t.Back;
                    c.ForeColor = t.Text;
                }
                if (c.HasChildren) ThemeControls(c.Controls, t);
                c.Invalidate();
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyTitleBar(this, Theme.Current.IsDark);
        }

        // ---------- Ereignisse ----------

        private void SetMode(FanMode mode) => _modeSeg.SelectedIndex = (int)mode;

        private void UpdateModeUi()
        {
            var t = Theme.Current;
            _slider.Enabled = _s.Mode == FanMode.Manual;
            _sliderValue.ForeColor = _s.Mode == FanMode.Manual ? t.Text : t.Muted;
            _curve.Active = _s.Mode == FanMode.Curve;
        }

        private void OnAutostartChanged(object sender, EventArgs e)
        {
            if (_updatingUi) return;
            try
            {
                Autostart.Set(_autostart.Checked);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, L.AutostartError + "\n" + ex.Message, L.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _autostart.SetChecked(Autostart.IsEnabled());
            }
        }

        private void OnSessionEnding(object sender, SessionEndingEventArgs e) => Shutdown();

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume) _ctl.ForceReapply();
        }

        /// <summary>Windows-Design gewechselt → bei "System" mitziehen.</summary>
        private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (_shutDown || _s.Theme != ThemeMode.System || Theme.Resolve(ThemeMode.System) == Theme.Current) return;
            if (InvokeRequired) BeginInvoke(new Action(ApplyTheme));
            else ApplyTheme();
        }

        // ---------- Regelung + Anzeige ----------

        private void RunTick()
        {
            if (_shutDown) return;
            _ctl.Tick(_s);
            UpdateReadouts();
        }

        private void UpdateReadouts()
        {
            var th = Theme.Current;
            int? t = _ctl.Temperature;
            var coolers = _ctl.Coolers;

            if (_ctl.GpuNames.Length > 0)
            {
                _title.Text = _ctl.GpuNames[Math.Min(_ctl.GpuIndex, _ctl.GpuNames.Length - 1)];
                if (_ctl.GpuNames.Length > 1 && _gpuBox.Items.Count != _ctl.GpuNames.Length)
                {
                    _updatingUi = true;
                    _gpuBox.Items.Clear();
                    for (int i = 0; i < _ctl.GpuNames.Length; i++) _gpuBox.Items.Add(L.GpuItem(i + 1, _ctl.GpuNames[i]));
                    _gpuBox.SelectedIndex = _ctl.GpuIndex;
                    _gpuBox.Visible = true;
                    _updatingUi = false;
                }
            }

            _tileTemp.Value = t.HasValue ? L.Deg(t.Value) : "–";
            _tileTemp.ValueColor = th.TempColor(t);

            int? level = null;
            if (coolers.Length > 0)
            {
                level = (int)Math.Round(coolers.Average(c => c.Level));
                _tileFan.Value = L.Pct(level.Value);
                _tileRpm.Value = string.Join(" · ", coolers.Select(c => c.Rpm.ToString()));
                _tileRpm.Caption = coolers.Length > 1 ? L.TileRpmMulti(coolers.Length) : L.TileRpm;

                int min = _ctl.MinLevel;
                if (_slider.Minimum != min && min < _slider.Maximum)
                {
                    _updatingUi = true;
                    _slider.Minimum = min;
                    _updatingUi = false;
                    _sliderValue.Text = L.Pct(_slider.Value);
                }
            }
            else
            {
                _tileFan.Value = "–";
                _tileRpm.Value = "–";
                _tileRpm.Caption = L.TileRpm;
            }
            _tileFan.Caption = _ctl.Target.HasValue ? L.TileFanTarget(_ctl.Target.Value) : L.TileFanDriver;
            _curve.SetLive(t, level, _ctl.MinLevel);

            // Statuszeile
            string status;
            Color color = th.Muted;
            if (_ctl.Error != null)
            {
                status = "⚠ " + _ctl.Error;
                color = th.Danger;
            }
            else if (_ctl.Emergency)
            {
                status = L.StatusEmergency(FanController.EmergencyTemp);
                color = th.Danger;
            }
            else if (_s.Mode == FanMode.Manual)
            {
                status = L.StatusManual(_ctl.Target, FanController.EmergencyTemp);
            }
            else if (_s.Mode == FanMode.Curve)
            {
                status = _ctl.Target.HasValue ? L.StatusCurve(_ctl.Target.Value, FanController.EmergencyTemp) : L.StatusCurveDriver;
            }
            else
            {
                status = L.StatusAuto;
            }
            _status.Text = status;
            _status.ForeColor = color;

            UpdateTray(t, level);
        }

        private void UpdateTray(int? t, int? level)
        {
            if (_tray == null) return;
            string tip = L.TrayTip(t.HasValue ? L.Deg(t.Value) : "–", level.HasValue ? L.Pct(level.Value) : "–", _s.Mode);
            _tray.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;

            // Tray-Symbol immer in kräftigen Farben, unabhängig vom Fensterdesign
            var color = _ctl.Error != null ? Theme.Light.Muted : Theme.Light.TempColor(t);
            string key = t + "|" + color.ToArgb();
            if (key == _trayIconKey) return;
            _trayIconKey = key;
            var old = _trayIcon;
            _trayIcon = Icons.CreateTempIcon(t, color, SystemInformation.SmallIconSize.Width);
            _tray.Icon = _trayIcon;
            old?.Dispose();
        }

        // ---------- Fenster / Tray ----------

        protected override void SetVisibleCore(bool value)
        {
            if (!_allowShow)
            {
                value = false;
                if (!IsHandleCreated) CreateHandle();
            }
            base.SetVisibleCore(value);
        }

        public void ShowFromTray()
        {
            _allowShow = true;
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
        }

        private void HideToTray()
        {
            Hide();
            if (!_s.TrayHintShown)
            {
                _s.TrayHintShown = true;
                _dirty = true;
                _tray.ShowBalloonTip(4000, L.BalloonTitle, L.BalloonText, ToolTipIcon.Info);
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState == FormWindowState.Minimized && _tray != null) HideToTray();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_exiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                HideToTray();
                return;
            }
            Shutdown();
            base.OnFormClosing(e);
        }

        public void ExitApp()
        {
            if (_exiting) return;
            _exiting = true;
            Shutdown();
            Close();
        }

        /// <summary>Regelung stoppen, Lüfter an den Treiber zurückgeben, Einstellungen speichern.</summary>
        public void Shutdown()
        {
            if (_shutDown) return;
            _shutDown = true;
            _timer.Stop();
            _ctl.RestoreAuto();
            _s.Save();
            SystemEvents.SessionEnding -= OnSessionEnding;
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            if (_tray != null)
            {
                _tray.Visible = false;
                _tray.Dispose();
            }
        }
    }
}
