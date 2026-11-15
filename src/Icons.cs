using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;

namespace GPUfanBox
{
    /// <summary>Zeichnet Programm- und Tray-Symbole zur Laufzeit (keine Bilddateien nötig).</summary>
    internal static class Icons
    {
        public static readonly Color Accent = Color.FromArgb(14, 165, 233);

        public static Icon CreateAppIcon()
        {
            var bitmaps = new List<Bitmap>();
            try
            {
                foreach (int size in new[] { 16, 20, 24, 32, 48 }) bitmaps.Add(RenderAppIcon(size));
                return new Icon(new MemoryStream(BuildIco(bitmaps)));
            }
            finally
            {
                foreach (var b in bitmaps) b.Dispose();
            }
        }

        public static Bitmap RenderAppIcon(int size)
        {
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                float s = size;
                var rect = new RectangleF(s * 0.03f, s * 0.03f, s * 0.94f, s * 0.94f);
                using (var path = RoundedRect(rect, s * 0.22f))
                using (var bg = new LinearGradientBrush(rect, Color.FromArgb(45, 52, 64), Color.FromArgb(17, 20, 27), 90f))
                    g.FillPath(bg, path);

                var state = g.Save();
                g.TranslateTransform(s / 2f, s / 2f);
                using (var blade = new LinearGradientBrush(new PointF(0, -s * 0.4f), new PointF(0, s * 0.4f),
                           Color.FromArgb(125, 211, 252), Accent))
                {
                    for (int i = 0; i < 4; i++)
                    {
                        using (var p = BladePath(s)) g.FillPath(blade, p);
                        g.RotateTransform(90f);
                    }
                }
                g.Restore(state);

                float hub = s * 0.2f;
                using (var hubBrush = new SolidBrush(Color.FromArgb(236, 242, 248)))
                    g.FillEllipse(hubBrush, s / 2f - hub / 2f, s / 2f - hub / 2f, hub, hub);
            }
            return bmp;
        }

        /// <summary>Kleines Tray-Symbol mit der aktuellen Temperatur.</summary>
        public static Icon CreateTempIcon(int? temp, Color color, int size)
        {
            using (var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    using (var path = RoundedRect(new RectangleF(0, 0, size, size), size * 0.22f))
                    using (var b = new SolidBrush(color))
                        g.FillPath(b, path);

                    string txt = temp.HasValue ? temp.Value.ToString() : "?";
                    float fs = size * (txt.Length >= 3 ? 0.48f : 0.70f);
                    using (var f = new Font("Segoe UI", fs, FontStyle.Bold, GraphicsUnit.Pixel))
                    using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                        g.DrawString(txt, f, Brushes.White, new RectangleF(-size * 0.1f, size * 0.03f, size * 1.2f, size), sf);
                }
                return new Icon(new MemoryStream(BuildIco(new[] { bmp })));
            }
        }

        private static GraphicsPath BladePath(float s)
        {
            float r = s * 0.40f;
            var p = new GraphicsPath();
            p.AddBezier(0, 0, r * 0.15f, -r * 0.62f, r * 0.85f, -r * 0.72f, r * 0.98f, -r * 0.18f);
            p.AddBezier(r * 0.98f, -r * 0.18f, r * 0.75f, r * 0.02f, r * 0.35f, r * 0.12f, 0, 0);
            p.CloseFigure();
            return p;
        }

        public static GraphicsPath RoundedRect(RectangleF r, float radius)
        {
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        // ---------- ICO-Datei erzeugen (32-Bit-DIB, ab 256 px als PNG) ----------

        public static byte[] BuildIco(IList<Bitmap> images)
        {
            var blobs = new List<byte[]>();
            foreach (var b in images) blobs.Add(b.Width >= 256 ? Png(b) : Dib(b));

            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write((short)0);
                w.Write((short)1);
                w.Write((short)images.Count);
                int offset = 6 + 16 * images.Count;
                for (int i = 0; i < images.Count; i++)
                {
                    w.Write((byte)(images[i].Width >= 256 ? 0 : images[i].Width));
                    w.Write((byte)(images[i].Height >= 256 ? 0 : images[i].Height));
                    w.Write((byte)0);
                    w.Write((byte)0);
                    w.Write((short)1);
                    w.Write((short)32);
                    w.Write(blobs[i].Length);
                    w.Write(offset);
                    offset += blobs[i].Length;
                }
                foreach (var blob in blobs) w.Write(blob);
                return ms.ToArray();
            }
        }

        private static byte[] Png(Bitmap b)
        {
            using (var ms = new MemoryStream())
            {
                b.Save(ms, ImageFormat.Png);
                return ms.ToArray();
            }
        }

        private static byte[] Dib(Bitmap bmp)
        {
            int w = bmp.Width, h = bmp.Height;
            var pixels = new byte[w * h * 4];
            var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                for (int y = 0; y < h; y++)
                    Marshal.Copy(data.Scan0 + y * data.Stride, pixels, (h - 1 - y) * w * 4, w * 4); // DIB: von unten nach oben
            }
            finally
            {
                bmp.UnlockBits(data);
            }

            int maskStride = (w + 31) / 32 * 4;
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write(40);            // BITMAPINFOHEADER
                bw.Write(w);
                bw.Write(h * 2);         // Farbe + Maske
                bw.Write((short)1);
                bw.Write((short)32);
                bw.Write(0);
                bw.Write(pixels.Length + maskStride * h);
                bw.Write(0);
                bw.Write(0);
                bw.Write(0);
                bw.Write(0);
                bw.Write(pixels);
                bw.Write(new byte[maskStride * h]); // AND-Maske leer, Alphakanal zählt
                return ms.ToArray();
            }
        }

#if ICONTOOL
        // Wird nur vom Build-Skript benutzt, um app.ico für die EXE zu erzeugen.
        private static void Main(string[] args)
        {
            var list = new List<Bitmap>();
            foreach (int size in new[] { 16, 20, 24, 32, 40, 48, 64, 256 }) list.Add(RenderAppIcon(size));
            File.WriteAllBytes(args[0], BuildIco(list));
        }
#endif
    }
}
