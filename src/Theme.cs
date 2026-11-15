using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GPUfanBox
{
    internal enum ThemeMode { System, Light, Dark }

    /// <summary>Farbpalette für helles und dunkles Design.</summary>
    internal sealed class Theme
    {
        public bool IsDark;
        public Color Back, Surface, SurfaceHover, SurfacePressed, Border;
        public Color Text, Muted, Grid, Hatch;
        public Color Accent, AccentText, CurveInactive;
        public Color Danger, Warn, Good, Marker;
        public Color TooltipBack, TooltipText;

        public static readonly Theme Light = new Theme
        {
            IsDark = false,
            Back = Color.White,
            Surface = Color.FromArgb(243, 244, 246),
            SurfaceHover = Color.FromArgb(229, 231, 235),
            SurfacePressed = Color.FromArgb(209, 213, 219),
            Border = Color.FromArgb(209, 213, 219),
            Text = Color.FromArgb(17, 24, 39),
            Muted = Color.FromArgb(107, 114, 128),
            Grid = Color.FromArgb(229, 231, 235),
            Hatch = Color.FromArgb(226, 228, 233),
            Accent = Color.FromArgb(2, 132, 199),
            AccentText = Color.White,
            CurveInactive = Color.FromArgb(156, 163, 175),
            Danger = Color.FromArgb(220, 38, 38),
            Warn = Color.FromArgb(202, 138, 4),
            Good = Color.FromArgb(22, 163, 74),
            Marker = Color.FromArgb(234, 88, 12),
            TooltipBack = Color.FromArgb(17, 24, 39),
            TooltipText = Color.White
        };

        public static readonly Theme Dark = new Theme
        {
            IsDark = true,
            Back = Color.FromArgb(32, 32, 32),
            Surface = Color.FromArgb(45, 45, 48),
            SurfaceHover = Color.FromArgb(58, 58, 62),
            SurfacePressed = Color.FromArgb(72, 72, 78),
            Border = Color.FromArgb(72, 72, 78),
            Text = Color.FromArgb(243, 244, 246),
            Muted = Color.FromArgb(156, 163, 175),
            Grid = Color.FromArgb(56, 56, 60),
            Hatch = Color.FromArgb(54, 54, 58),
            Accent = Color.FromArgb(56, 189, 248),
            AccentText = Color.FromArgb(8, 22, 34),
            CurveInactive = Color.FromArgb(107, 114, 128),
            Danger = Color.FromArgb(248, 113, 113),
            Warn = Color.FromArgb(250, 204, 21),
            Good = Color.FromArgb(74, 222, 128),
            Marker = Color.FromArgb(251, 146, 60),
            TooltipBack = Color.FromArgb(243, 244, 246),
            TooltipText = Color.FromArgb(17, 24, 39)
        };

        public static Theme Current = Light;

        public Color TempColor(int? t) => t == null ? Muted : t >= 75 ? Danger : t >= 60 ? Warn : Good;

        /// <summary>Windows-Einstellung "Standard-App-Modus: Dunkel"?</summary>
        public static bool SystemUsesDark()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                    return k?.GetValue("AppsUseLightTheme") is int v && v == 0;
            }
            catch
            {
                return false;
            }
        }

        public static Theme Resolve(ThemeMode mode) =>
            mode == ThemeMode.Dark || (mode == ThemeMode.System && SystemUsesDark()) ? Dark : Light;

        // ---------- dunkle Titelleiste (Windows 10 20H1+ / Windows 11) ----------

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        public static void ApplyTitleBar(Form form, bool dark)
        {
            if (!form.IsHandleCreated) return;
            try
            {
                int v = dark ? 1 : 0;
                if (DwmSetWindowAttribute(form.Handle, 20, ref v, sizeof(int)) != 0)
                    DwmSetWindowAttribute(form.Handle, 19, ref v, sizeof(int)); // ältere Windows-10-Builds
                // Rahmen neu zeichnen lassen
                SetWindowPos(form.Handle, IntPtr.Zero, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0004 | 0x0010 | 0x0020);
            }
            catch
            {
                // ältere Windows-Versionen: Titelleiste bleibt hell
            }
        }
    }

    /// <summary>Kontextmenü im passenden Design.</summary>
    internal sealed class ThemedMenuRenderer : ToolStripProfessionalRenderer
    {
        private readonly Theme _t;

        public ThemedMenuRenderer(Theme t) : base(new ThemedColors(t))
        {
            _t = t;
            RoundedEdges = false;
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? _t.Text : _t.Muted;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = _t.Text;
            base.OnRenderArrow(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var r = e.ImageRectangle;
            var g = e.Graphics;
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(_t.Accent, Math.Max(2f, Ui.S(2))) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                g.DrawLines(pen, new[]
                {
                    new PointF(r.Left + r.Width * 0.22f, r.Top + r.Height * 0.52f),
                    new PointF(r.Left + r.Width * 0.42f, r.Top + r.Height * 0.72f),
                    new PointF(r.Left + r.Width * 0.80f, r.Top + r.Height * 0.30f)
                });
            }
            g.SmoothingMode = old;
        }

        private sealed class ThemedColors : ProfessionalColorTable
        {
            private readonly Theme t;

            public ThemedColors(Theme theme)
            {
                t = theme;
                UseSystemColors = false;
            }

            public override Color ToolStripDropDownBackground => t.Back;
            public override Color ImageMarginGradientBegin => t.Back;
            public override Color ImageMarginGradientMiddle => t.Back;
            public override Color ImageMarginGradientEnd => t.Back;
            public override Color MenuBorder => t.Border;
            public override Color MenuItemBorder => t.SurfaceHover;
            public override Color MenuItemSelected => t.SurfaceHover;
            public override Color MenuItemSelectedGradientBegin => t.SurfaceHover;
            public override Color MenuItemSelectedGradientEnd => t.SurfaceHover;
            public override Color MenuItemPressedGradientBegin => t.SurfacePressed;
            public override Color MenuItemPressedGradientEnd => t.SurfacePressed;
            public override Color SeparatorDark => t.Border;
            public override Color SeparatorLight => t.Back;
            public override Color CheckBackground => t.Back;
            public override Color CheckSelectedBackground => t.SurfaceHover;
            public override Color CheckPressedBackground => t.SurfacePressed;
            public override Color ButtonSelectedBorder => t.SurfaceHover;
        }
    }
}
