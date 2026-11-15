using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace GPUfanBox
{
    internal static class Ui
    {
        private static float? _dpi;

        public static float Dpi
        {
            get
            {
                if (_dpi == null)
                    using (var g = Graphics.FromHwnd(IntPtr.Zero)) _dpi = g.DpiX;
                return _dpi.Value;
            }
        }

        /// <summary>Skaliert 96-dpi-Pixel auf die aktuelle Bildschirmskalierung.</summary>
        public static int S(int px) => (int)Math.Round(px * Dpi / 96f);

        public static Color ParentBack(Control c) => c.Parent?.BackColor ?? Theme.Current.Back;
    }

    /// <summary>Basis für selbst gezeichnete Bedienelemente.</summary>
    internal abstract class PaintedControl : Control
    {
        protected PaintedControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        }

        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected static void FillRound(Graphics g, Color c, RectangleF r, float radius)
        {
            using (var path = Icons.RoundedRect(r, radius))
            using (var b = new SolidBrush(c))
                g.FillPath(b, path);
        }

        protected static void DrawRound(Graphics g, Color c, RectangleF r, float radius, float width = 1f)
        {
            using (var path = Icons.RoundedRect(r, radius))
            using (var p = new Pen(c, width))
                g.DrawPath(p, path);
        }
    }

    /// <summary>Kachel mit großem Messwert und kleiner Beschriftung.</summary>
    internal sealed class StatTile : PaintedControl
    {
        private string _value = "–";
        private string _caption = "";
        private Color? _valueColor;
        private readonly Font _valueFont = new Font("Segoe UI Semibold", 17f);
        private readonly Font _captionFont = new Font("Segoe UI", 8.5f);

        public string Value { get => _value; set { if (_value != value) { _value = value; Invalidate(); } } }
        public string Caption { get => _caption; set { if (_caption != value) { _caption = value; Invalidate(); } } }
        public Color? ValueColor { get => _valueColor; set { if (_valueColor != value) { _valueColor = value; Invalidate(); } } }

        protected override void OnPaint(PaintEventArgs e)
        {
            var t = Theme.Current;
            var g = e.Graphics;
            g.Clear(Ui.ParentBack(this));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            FillRound(g, t.Surface, new RectangleF(0, 0, Width - 1, Height - 1), Ui.S(10));

            int pad = Ui.S(12);
            var flags = TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
            int capH = TextRenderer.MeasureText("Ag", _captionFont).Height;
            TextRenderer.DrawText(g, _value, _valueFont, new Rectangle(pad, Ui.S(8), Width - 2 * pad, Height - capH - Ui.S(12)),
                _valueColor ?? t.Text, flags | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, _caption, _captionFont, new Rectangle(pad, Height - capH - Ui.S(9), Width - 2 * pad, capH), t.Muted, flags);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _valueFont.Dispose(); _captionFont.Dispose(); }
            base.Dispose(disposing);
        }
    }

    /// <summary>Umschalter mit mehreren Segmenten (ersetzt Optionsfelder).</summary>
    internal sealed class SegmentedControl : PaintedControl
    {
        private string[] _items = new string[0];
        private int _selected = -1;
        private int _hover = -1;

        public event EventHandler SelectedIndexChanged;

        public SegmentedControl()
        {
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
        }

        public string[] Items
        {
            get => _items;
            set { _items = value ?? new string[0]; UpdateSize(); Invalidate(); }
        }

        public int SelectedIndex
        {
            get => _selected;
            set
            {
                if (value == _selected || value < 0 || value >= _items.Length) return;
                _selected = value;
                Invalidate();
                SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>Auswahl setzen, ohne das Ereignis auszulösen.</summary>
        public void SetSelected(int index)
        {
            _selected = index;
            Invalidate();
        }

        private int[] Widths() => _items.Select(s => TextRenderer.MeasureText(s, Font).Width + 2 * Ui.S(12)).ToArray();

        private void UpdateSize()
        {
            int h = TextRenderer.MeasureText("Ag", Font).Height + Ui.S(12);
            Size = new Size(Widths().Sum() + Ui.S(6), h);
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            UpdateSize();
        }

        private Rectangle SegmentRect(int i)
        {
            var w = Widths();
            int x = Ui.S(3);
            for (int k = 0; k < i; k++) x += w[k];
            return new Rectangle(x, Ui.S(3), w[i], Height - Ui.S(6));
        }

        private int HitTest(Point p)
        {
            for (int i = 0; i < _items.Length; i++)
                if (SegmentRect(i).Contains(p)) return i;
            return -1;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var t = Theme.Current;
            var g = e.Graphics;
            g.Clear(Ui.ParentBack(this));
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var outer = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            FillRound(g, t.Surface, outer, Ui.S(8));
            DrawRound(g, Focused && ShowFocusCues ? t.Accent : t.Border, outer, Ui.S(8));

            for (int i = 0; i < _items.Length; i++)
            {
                var r = SegmentRect(i);
                Color fg = Enabled ? t.Text : t.Muted;
                if (i == _selected)
                {
                    FillRound(g, Enabled ? t.Accent : t.Muted, r, Ui.S(6));
                    fg = t.AccentText;
                }
                else if (i == _hover && Enabled)
                {
                    FillRound(g, t.SurfaceHover, r, Ui.S(6));
                }
                TextRenderer.DrawText(g, _items[i], Font, r, fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = HitTest(e.Location);
            if (h != _hover) { _hover = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover >= 0) { _hover = -1; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Focus();
            int h = HitTest(e.Location);
            if (h >= 0) SelectedIndex = h;
        }

        protected override bool IsInputKey(Keys keyData) =>
            keyData == Keys.Left || keyData == Keys.Right || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Left) SelectedIndex = Math.Max(0, _selected - 1);
            else if (e.KeyCode == Keys.Right) SelectedIndex = Math.Min(_items.Length - 1, _selected + 1);
        }
    }

    /// <summary>Schieberegler im App-Design (ersetzt TrackBar).</summary>
    internal sealed class Slider : PaintedControl
    {
        private int _min;
        private int _max = 100;
        private int _value = 50;
        private bool _drag;

        public event EventHandler ValueChanged;

        public Slider()
        {
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            Height = Ui.S(30);
        }

        public int Minimum
        {
            get => _min;
            set { _min = value; if (_max < _min) _max = _min; Invalidate(); Value = _value; }
        }

        public int Maximum
        {
            get => _max;
            set { _max = value; if (_min > _max) _min = _max; Invalidate(); Value = _value; }
        }

        public int Value
        {
            get => _value;
            set
            {
                int v = Math.Max(_min, Math.Min(_max, value));
                if (v == _value) return;
                _value = v;
                Invalidate();
                ValueChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        private int ThumbR => Ui.S(8);

        private Rectangle Track
        {
            get
            {
                int m = ThumbR + Ui.S(3);
                return new Rectangle(m, Height / 2 - Ui.S(2), Math.Max(1, Width - 2 * m), Ui.S(4));
            }
        }

        private float X(int v) => Track.Left + (_max == _min ? 0 : (v - _min) / (float)(_max - _min) * Track.Width);

        protected override void OnPaint(PaintEventArgs e)
        {
            var t = Theme.Current;
            var g = e.Graphics;
            g.Clear(Ui.ParentBack(this));
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var tr = Track;
            var accent = Enabled ? t.Accent : t.Muted;
            FillRound(g, t.IsDark ? t.SurfaceHover : t.Border, tr, tr.Height / 2f);
            float x = X(_value);
            FillRound(g, accent, new RectangleF(tr.Left, tr.Top, x - tr.Left, tr.Height), tr.Height / 2f);

            // Skala alle 10 %
            using (var p = new Pen(t.Muted))
                for (int v = (_min + 9) / 10 * 10; v <= _max; v += 10)
                {
                    float tx = X(v);
                    g.DrawLine(p, tx, tr.Bottom + Ui.S(5), tx, tr.Bottom + Ui.S(8));
                }

            float r = ThumbR;
            float cy = tr.Top + tr.Height / 2f;
            if (Focused && ShowFocusCues)
                using (var halo = new SolidBrush(Color.FromArgb(70, accent)))
                    g.FillEllipse(halo, x - r - Ui.S(3), cy - r - Ui.S(3), 2 * r + Ui.S(6), 2 * r + Ui.S(6));
            using (var b = new SolidBrush(accent))
                g.FillEllipse(b, x - r, cy - r, 2 * r, 2 * r);
            using (var b = new SolidBrush(t.Back))
                g.FillEllipse(b, x - r / 2.6f, cy - r / 2.6f, r / 1.3f, r / 1.3f);
        }

        private void SetFromX(int px)
        {
            var tr = Track;
            Value = _min + (int)Math.Round((px - tr.Left) / (double)tr.Width * (_max - _min));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || !Enabled) return;
            Focus();
            _drag = true;
            Capture = true;
            SetFromX(e.X);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_drag) SetFromX(e.X);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _drag = false;
            Capture = false;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (Enabled) Value += Math.Sign(e.Delta);
        }

        protected override bool IsInputKey(Keys keyData) =>
            keyData == Keys.Left || keyData == Keys.Right || keyData == Keys.Up || keyData == Keys.Down || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            switch (e.KeyCode)
            {
                case Keys.Left: case Keys.Down: Value -= 1; break;
                case Keys.Right: case Keys.Up: Value += 1; break;
                case Keys.PageDown: Value -= 5; break;
                case Keys.PageUp: Value += 5; break;
                case Keys.Home: Value = _min; break;
                case Keys.End: Value = _max; break;
            }
        }
    }

    /// <summary>Ein/Aus-Schalter mit Beschriftung (ersetzt CheckBox).</summary>
    internal sealed class ToggleSwitch : PaintedControl
    {
        private bool _checked;

        public event EventHandler CheckedChanged;

        public ToggleSwitch()
        {
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
        }

        public bool Checked
        {
            get => _checked;
            set
            {
                if (_checked == value) return;
                _checked = value;
                Invalidate();
                CheckedChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public void SetChecked(bool value)
        {
            _checked = value;
            Invalidate();
        }

        private int SwitchW => Ui.S(36);
        private int SwitchH => Ui.S(20);

        private void UpdateSize()
        {
            var sz = TextRenderer.MeasureText(Text, Font);
            Size = new Size(SwitchW + Ui.S(10) + sz.Width + Ui.S(2), Math.Max(SwitchH, sz.Height) + Ui.S(6));
        }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); UpdateSize(); Invalidate(); }
        protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); UpdateSize(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var t = Theme.Current;
            var g = e.Graphics;
            g.Clear(Ui.ParentBack(this));
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var sw = new RectangleF(Ui.S(1), (Height - SwitchH) / 2f, SwitchW, SwitchH);
            Color track = _checked ? t.Accent : (t.IsDark ? t.SurfaceHover : t.Border);
            FillRound(g, track, sw, SwitchH / 2f);
            if (Focused && ShowFocusCues) DrawRound(g, t.Text, RectangleF.Inflate(sw, Ui.S(2), Ui.S(2)), SwitchH / 2f + Ui.S(2));

            float d = SwitchH - Ui.S(6);
            float kx = _checked ? sw.Right - d - Ui.S(3) : sw.Left + Ui.S(3);
            using (var b = new SolidBrush(_checked ? t.AccentText : (t.IsDark ? t.Muted : Color.White)))
                g.FillEllipse(b, kx, sw.Top + Ui.S(3), d, d);

            var textRect = new Rectangle(SwitchW + Ui.S(10), 0, Width - SwitchW - Ui.S(10), Height);
            TextRenderer.DrawText(g, Text, Font, textRect, Enabled ? t.Text : t.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            Focus();
            Checked = !Checked;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space) Checked = !Checked;
        }
    }

    /// <summary>Klickbares Bild (Ko-fi-Knopf), hochwertig auf die gewünschte Höhe skaliert.</summary>
    internal sealed class ImageButton : PaintedControl
    {
        private readonly Image _image;
        private bool _hover, _pressed;

        public ImageButton(Image image, int imageHeight)
        {
            _image = image;
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            int pad = Ui.S(2);
            int w = (int)Math.Round(imageHeight * (float)image.Width / image.Height);
            Size = new Size(w + 2 * pad, imageHeight + 2 * pad);
        }

        /// <summary>In die EXE eingebettetes Bild laden (null, falls nicht vorhanden).</summary>
        public static Image FromResource(string name)
        {
            try
            {
                using (var st = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
                {
                    if (st == null) return null;
                    using (var img = Image.FromStream(st)) return new Bitmap(img);
                }
            }
            catch
            {
                return null;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Ui.ParentBack(this));
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int pad = Ui.S(2);
            var r = new Rectangle(pad, pad, Width - 2 * pad, Height - 2 * pad);
            // Darüberfahren: etwas heller, Drücken: etwas dunkler
            float scale = _pressed ? 0.88f : 1f;
            float add = _hover && !_pressed ? 0.07f : 0f;
            var m = new ColorMatrix(new[]
            {
                new[] { scale, 0, 0, 0, 0 },
                new[] { 0, scale, 0, 0, 0 },
                new[] { 0, 0, scale, 0, 0 },
                new[] { 0, 0, 0, Enabled ? 1f : 0.5f, 0 },
                new[] { add, add, add, 0, 1f }
            });
            using (var ia = new ImageAttributes())
            {
                ia.SetWrapMode(WrapMode.TileFlipXY); // keine hellen Ränder beim Skalieren
                ia.SetColorMatrix(m);
                g.DrawImage(_image, r, 0, 0, _image.Width, _image.Height, GraphicsUnit.Pixel, ia);
            }

            if (Focused && ShowFocusCues)
                DrawRound(g, Theme.Current.Text, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), r.Height * 0.21f + pad);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; _pressed = false; Invalidate(); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            _pressed = true;
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _pressed = false;
            Invalidate();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) OnClick(EventArgs.Empty);
        }

        protected override bool IsInputKey(Keys keyData) => keyData == Keys.Enter || base.IsInputKey(keyData);
    }

    /// <summary>Grafischer Editor für die Lüfterkurve (Temperatur → Drehzahl).</summary>
    internal sealed class CurveEditor : PaintedControl
    {
        public const int TempMin = 20;
        public const int TempMax = 100;
        private const int MaxPoints = 10;

        private List<Point> _points = Settings.DefaultCurve();
        private int _drag = -1;
        private int _hover = -1;
        private int? _currentTemp;
        private int? _currentLevel;
        private int _minLevel = 30;
        private bool _active = true;
        private readonly Font _small = new Font("Segoe UI", 8f);

        public event EventHandler CurveChanged;

        public CurveEditor()
        {
            SetStyle(ControlStyles.Selectable, true);
        }

        public List<Point> Points
        {
            get => new List<Point>(_points);
            set { _points = value.OrderBy(p => p.X).ToList(); Invalidate(); }
        }

        public bool Active { get => _active; set { if (_active != value) { _active = value; Invalidate(); } } }

        public void SetLive(int? temp, int? level, int minLevel)
        {
            if (_currentTemp == temp && _currentLevel == level && _minLevel == minLevel) return;
            _currentTemp = temp;
            _currentLevel = level;
            _minLevel = minLevel;
            Invalidate();
        }

        private Rectangle Plot
        {
            get
            {
                int l = Ui.S(42), t = Ui.S(10), r = Ui.S(12), b = Ui.S(24);
                return new Rectangle(l, t, Math.Max(10, Width - l - r), Math.Max(10, Height - t - b));
            }
        }

        private PointF ToScreen(double temp, double level)
        {
            var p = Plot;
            return new PointF(
                p.Left + (float)((temp - TempMin) / (TempMax - TempMin) * p.Width),
                p.Bottom - (float)(level / 100.0 * p.Height));
        }

        private Point FromScreen(Point pt)
        {
            var p = Plot;
            double temp = TempMin + (pt.X - p.Left) / (double)p.Width * (TempMax - TempMin);
            double level = (p.Bottom - pt.Y) / (double)p.Height * 100.0;
            return new Point((int)Math.Round(temp), (int)Math.Round(level));
        }

        private int HitTest(Point pt)
        {
            int radius = Ui.S(9);
            for (int i = 0; i < _points.Count; i++)
            {
                var s = ToScreen(_points[i].X, _points[i].Y);
                if (Math.Abs(s.X - pt.X) <= radius && Math.Abs(s.Y - pt.Y) <= radius) return i;
            }
            return -1;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var th = Theme.Current;
            var g = e.Graphics;
            g.Clear(th.Back);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var plot = Plot;

            // Bereich unterhalb des Treiber-Minimums
            var minTop = ToScreen(TempMin, _minLevel);
            using (var hatch = new HatchBrush(HatchStyle.LightUpwardDiagonal, th.Hatch, th.Back))
                g.FillRectangle(hatch, plot.Left, minTop.Y, plot.Width, plot.Bottom - minTop.Y);

            // Raster + Achsen
            using (var gridPen = new Pen(th.Grid))
            {
                for (int t = TempMin; t <= TempMax; t += 10)
                {
                    var x = ToScreen(t, 0).X;
                    g.DrawLine(gridPen, x, plot.Top, x, plot.Bottom);
                    var r = new Rectangle((int)x - Ui.S(20), plot.Bottom + Ui.S(4), Ui.S(40), Ui.S(16));
                    TextRenderer.DrawText(g, t + "°", _small, r, th.Muted, TextFormatFlags.HorizontalCenter);
                }
                for (int l = 0; l <= 100; l += 20)
                {
                    var y = ToScreen(TempMin, l).Y;
                    g.DrawLine(gridPen, plot.Left, y, plot.Right, y);
                    var r = new Rectangle(0, (int)y - Ui.S(8), plot.Left - Ui.S(6), Ui.S(16));
                    TextRenderer.DrawText(g, L.Pct(l), _small, r, th.Muted, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
                }
            }

            // Notfall-Linie
            var ex = ToScreen(FanController.EmergencyTemp, 0).X;
            using (var pen = new Pen(Color.FromArgb(170, th.Danger), Ui.S(1)) { DashStyle = DashStyle.Dash })
                g.DrawLine(pen, ex, plot.Top, ex, plot.Bottom);
            TextRenderer.DrawText(g, L.CurveEmergency, _small, new Point((int)ex + Ui.S(3), plot.Bottom - Ui.S(16)), th.Danger);

            // Kurve
            var line = new List<PointF> { ToScreen(TempMin, _points[0].Y) };
            line.AddRange(_points.Select(p => ToScreen(p.X, p.Y)));
            line.Add(ToScreen(TempMax, _points[_points.Count - 1].Y));
            var accent = _active ? th.Accent : th.CurveInactive;

            var area = new List<PointF>(line) { new PointF(plot.Right, plot.Bottom), new PointF(plot.Left, plot.Bottom) };
            using (var fill = new SolidBrush(Color.FromArgb(_active ? (th.IsDark ? 50 : 40) : 20, accent)))
                g.FillPolygon(fill, area.ToArray());
            using (var pen = new Pen(accent, Ui.S(2)) { LineJoin = LineJoin.Round })
                g.DrawLines(pen, line.ToArray());

            // Punkte
            for (int i = 0; i < _points.Count; i++)
            {
                var s = ToScreen(_points[i].X, _points[i].Y);
                float r = (i == _drag || i == _hover) ? Ui.S(7) : Ui.S(5);
                using (var b = new SolidBrush(th.Back))
                    g.FillEllipse(b, s.X - r, s.Y - r, 2 * r, 2 * r);
                using (var pen = new Pen(accent, Ui.S(2)))
                    g.DrawEllipse(pen, s.X - r, s.Y - r, 2 * r, 2 * r);
            }

            // aktueller Betriebspunkt
            if (_currentTemp.HasValue)
            {
                int t = Math.Max(TempMin, Math.Min(TempMax, _currentTemp.Value));
                var top = ToScreen(t, 100);
                using (var pen = new Pen(Color.FromArgb(160, th.Marker), Ui.S(1)) { DashStyle = DashStyle.Dot })
                    g.DrawLine(pen, top.X, plot.Top, top.X, plot.Bottom);
                if (_currentLevel.HasValue)
                {
                    var c = ToScreen(t, _currentLevel.Value);
                    float r = Ui.S(5);
                    using (var b = new SolidBrush(th.Marker))
                        g.FillEllipse(b, c.X - r, c.Y - r, 2 * r, 2 * r);
                }
            }

            // Wert am gezogenen/überfahrenen Punkt
            int show = _drag >= 0 ? _drag : _hover;
            if (show >= 0)
            {
                var p = _points[show];
                string txt = p.Y == 0 ? L.CurvePointDriver(p.X) : L.CurvePoint(p.X, p.Y);
                var s = ToScreen(p.X, p.Y);
                var size = TextRenderer.MeasureText(txt, Font);
                int bx = (int)Math.Min(Math.Max(plot.Left, s.X - size.Width / 2f), plot.Right - size.Width - Ui.S(8));
                int by = (int)(s.Y - size.Height - Ui.S(16));
                if (by < plot.Top) by = (int)s.Y + Ui.S(12);
                var box = new Rectangle(bx, by, size.Width + Ui.S(8), size.Height + Ui.S(4));
                FillRound(g, Color.FromArgb(235, th.TooltipBack), box, Ui.S(4));
                TextRenderer.DrawText(g, txt, Font, box, th.TooltipText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            int hit = HitTest(e.Location);
            if (e.Button == MouseButtons.Left && hit >= 0)
            {
                _drag = hit;
                Capture = true;
                Invalidate();
            }
            else if (e.Button == MouseButtons.Right && hit >= 0 && _points.Count > 2)
            {
                _points.RemoveAt(hit);
                _hover = -1;
                Invalidate();
                CurveChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button != MouseButtons.Left || HitTest(e.Location) >= 0 || _points.Count >= MaxPoints) return;
            var v = FromScreen(e.Location);
            if (v.X <= TempMin || v.X >= TempMax || _points.Any(p => p.X == v.X)) return;
            _points.Add(new Point(v.X, Math.Max(0, Math.Min(100, v.Y))));
            _points = _points.OrderBy(p => p.X).ToList();
            Invalidate();
            CurveChanged?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_drag >= 0)
            {
                var v = FromScreen(e.Location);
                int lo = _drag > 0 ? _points[_drag - 1].X + 1 : TempMin;
                int hi = _drag < _points.Count - 1 ? _points[_drag + 1].X - 1 : TempMax;
                int x = Math.Max(lo, Math.Min(hi, v.X));
                int y = Math.Max(0, Math.Min(100, v.Y));
                if (_points[_drag].X != x || _points[_drag].Y != y)
                {
                    _points[_drag] = new Point(x, y);
                    Invalidate();
                }
                return;
            }
            int hit = HitTest(e.Location);
            if (hit != _hover)
            {
                _hover = hit;
                Cursor = hit >= 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_drag < 0) return;
            _drag = -1;
            Capture = false;
            Invalidate();
            CurveChanged?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover >= 0 && _drag < 0) { _hover = -1; Invalidate(); }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _small.Dispose();
            base.Dispose(disposing);
        }
    }
}
