using System;
using System.Drawing;
using nanoFramework.UI;

namespace BMC.M5ToughDemo.Core
{
    /// <summary>
    /// Thin drawing layer over nanoFramework Bitmap.
    /// Performance notes (measured on M5Stack Tough):
    ///  - every native call costs ~0.3 ms regardless of size, so minimise call count;
    ///  - full-screen fills/blits cost 25-45 ms, so avoid repainting static content;
    ///  - when <see cref="Dirty"/> is set, every primitive records the screen area it touches,
    ///    which lets <see cref="App"/> restore and flush only those areas.
    /// </summary>
    public class Gfx
    {
        public const int W = 320;
        public const int H = 240;
        public const ushort Opaque = 256;

        /// <summary>Native drawing calls issued (diagnostics).</summary>
        public static int Calls;

        public Bitmap B;
        public Font Font;
        public int FontH = 16;
        public int CharW = 9;

        /// <summary>When non-null, touched areas are recorded here.</summary>
        public DirtyRects Dirty;

        private int _cx0, _cy0, _cx1 = W, _cy1 = H;
        private int _suspend;

        /// <summary>
        /// Mark a known area once and skip per-primitive tracking until EndArea:
        /// dirty bookkeeping runs in managed code, so batching it saves real time.
        /// </summary>
        public void BeginArea(int x, int y, int w, int h)
        {
            Mark(x, y, w, h);
            _suspend++;
        }

        public void EndArea() { if (_suspend > 0) _suspend--; }

        public Gfx(Bitmap target, Font font)
        {
            B = target;
            Font = font;
            if (font != null)
            {
                try
                {
                    FontH = font.Height;
                    int w, h;
                    font.ComputeExtent("MMMMMMMMMM", out w, out h);
                    CharW = w / 10;
                    if (CharW < 4) CharW = 8;
                }
                catch { FontH = 16; }
            }
        }

        // ------------------------------------------------------------ dirty tracking
        public void Mark(int x, int y, int w, int h)
        {
            if (Dirty == null || _suspend > 0) return;
            int x0 = x, y0 = y, x1 = x + w, y1 = y + h;
            if (x0 < _cx0) x0 = _cx0;
            if (y0 < _cy0) y0 = _cy0;
            if (x1 > _cx1) x1 = _cx1;
            if (y1 > _cy1) y1 = _cy1;
            if (x1 > x0 && y1 > y0) Dirty.Add(x0, y0, x1, y1);
        }

        private void MarkLine(int x0, int y0, int x1, int y1, int pad)
        {
            if (Dirty == null) return;
            int ax = x0 < x1 ? x0 : x1, bx = x0 < x1 ? x1 : x0;
            int ay = y0 < y1 ? y0 : y1, by = y0 < y1 ? y1 : y0;
            Mark(ax - pad, ay - pad, bx - ax + 1 + pad * 2, by - ay + 1 + pad * 2);
        }

        // ------------------------------------------------------------ basic shapes
        public void Clear(Color c) { Calls++; Mark(0, 0, W, H); B.FillRectangle(0, 0, W, H, c, Opaque); }

        public void Rect(int x, int y, int w, int h, Color c)
        {
            if (w <= 0 || h <= 0) return;
            Calls++; Mark(x, y, w, h);
            B.FillRectangle(x, y, w, h, c, Opaque);
        }

        /// <summary>Translucent rectangle, alpha 0..256</summary>
        public void RectA(int x, int y, int w, int h, Color c, int alpha)
        {
            if (w <= 0 || h <= 0 || alpha <= 0) return;
            Calls++; Mark(x, y, w, h);
            B.FillRectangle(x, y, w, h, c, (ushort)(alpha > 256 ? 256 : alpha));
        }

        public void Frame(int x, int y, int w, int h, Color c)
        {
            if (w <= 0 || h <= 0) return;
            Calls++; Mark(x, y, w, h);
            B.DrawRectangle(x, y, w, h, 1, c);
        }

        public void Round(int x, int y, int w, int h, int r, Color c)
        {
            if (w <= 0 || h <= 0) return;
            Calls++; Mark(x, y, w, h);
            B.FillRoundRectangle(x, y, w, h, r, r, c, Opaque);
        }

        public void RoundA(int x, int y, int w, int h, int r, Color c, int alpha)
        {
            if (w <= 0 || h <= 0 || alpha <= 0) return;
            Calls++; Mark(x, y, w, h);
            B.FillRoundRectangle(x, y, w, h, r, r, c, (ushort)(alpha > 256 ? 256 : alpha));
        }

        public void RoundFrame(int x, int y, int w, int h, int r, Color c)
        {
            if (w <= 0 || h <= 0) return;
            Calls++; Mark(x, y, w, h);
            B.DrawRoundRectangle(x, y, w, h, 1, r, r, c);
        }

        public void VGradient(int x, int y, int w, int h, Color top, Color bottom)
        {
            if (w <= 0 || h <= 0) return;
            Calls++; Mark(x, y, w, h);
            B.FillGradientRectangle(x, y, w, h, top, x, y, bottom, x, y + h, Opaque);
        }

        public void HGradient(int x, int y, int w, int h, Color left, Color right)
        {
            if (w <= 0 || h <= 0) return;
            Calls++; Mark(x, y, w, h);
            B.FillGradientRectangle(x, y, w, h, left, x, y, right, x + w, y, Opaque);
        }

        /// <summary>Vertical gradient where colors are anchored to (gy0..gy1), useful for VU bars.</summary>
        public void AnchoredVGradient(int x, int y, int w, int h, Color c0, int gy0, Color c1, int gy1)
        {
            if (w <= 0 || h <= 0) return;
            Calls++; Mark(x, y, w, h);
            B.FillGradientRectangle(x, y, w, h, c0, x, gy0, c1, x, gy1, Opaque);
        }

        public void Line(int x0, int y0, int x1, int y1, Color c)
        {
            Calls++; MarkLine(x0, y0, x1, y1, 1);
            B.DrawLine(c, 1, x0, y0, x1, y1);
        }

        public void ThickLine(int x0, int y0, int x1, int y1, Color c, int t)
        {
            if (t <= 1) { Line(x0, y0, x1, y1, c); return; }
            MarkLine(x0, y0, x1, y1, t);
            // parallel thin lines are faster than the native thick pen on this target
            int dx = FMath.Abs(x1 - x0), dy = FMath.Abs(y1 - y0);
            int h = t / 2;
            for (int i = -h; i < t - h; i++)
            {
                Calls++;
                if (dx > dy) B.DrawLine(c, 1, x0, y0 + i, x1, y1 + i);
                else B.DrawLine(c, 1, x0 + i, y0, x1 + i, y1);
            }
        }

        public void HLine(int x, int y, int w, Color c) { if (w > 0) { Calls++; Mark(x, y, w, 1); B.FillRectangle(x, y, w, 1, c, Opaque); } }

        public void VLine(int x, int y, int h, Color c) { if (h > 0) { Calls++; Mark(x, y, 1, h); B.FillRectangle(x, y, 1, h, c, Opaque); } }

        public void Circle(int cx, int cy, int r, Color c)
        {
            if (r <= 0) { Pixel(cx, cy, c); return; }
            Calls++; Mark(cx - r - 1, cy - r - 1, r * 2 + 3, r * 2 + 3);
            B.DrawEllipse(c, 1, cx, cy, r, r, c, 0, 0, c, 0, 0, Opaque);
        }

        public void CircleA(int cx, int cy, int r, Color c, int alpha)
        {
            if (r <= 0 || alpha <= 0) return;
            Calls++; Mark(cx - r - 1, cy - r - 1, r * 2 + 3, r * 2 + 3);
            B.DrawEllipse(c, 0, cx, cy, r, r, c, 0, 0, c, 0, 0, (ushort)(alpha > 256 ? 256 : alpha));
        }

        public void Ellipse(int cx, int cy, int rx, int ry, Color c)
        {
            if (rx <= 0 || ry <= 0) return;
            Calls++; Mark(cx - rx - 1, cy - ry - 1, rx * 2 + 3, ry * 2 + 3);
            B.DrawEllipse(c, 1, cx, cy, rx, ry, c, 0, 0, c, 0, 0, Opaque);
        }

        public void CircleFrame(int cx, int cy, int r, Color c)
        {
            if (r <= 0) return;
            Calls++; Mark(cx - r - 1, cy - r - 1, r * 2 + 3, r * 2 + 3);
            B.DrawEllipse(c, cx, cy, r, r);
        }

        /// <summary>Radial-ish gradient ball (gradient top-left to bottom-right).</summary>
        public void Ball(int cx, int cy, int r, Color light, Color dark)
        {
            if (r <= 0) return;
            Calls++; Mark(cx - r - 1, cy - r - 1, r * 2 + 3, r * 2 + 3);
            B.DrawEllipse(dark, 1, cx, cy, r, r, light, cx - r, cy - r, dark, cx + r, cy + r, Opaque);
        }

        public void Pixel(int x, int y, Color c) { Calls++; Mark(x, y, 1, 1); B.SetPixel(x, y, c); }

        /// <summary>Arc of dots/segments. a0,a1 angles 0..1023 (0 = right, clockwise as screen y down).</summary>
        public void ArcDots(int cx, int cy, int r, int a0, int a1, int steps, int dotR, Color c)
        {
            if (steps < 1) steps = 1;
            for (int i = 0; i <= steps; i++)
            {
                int a = a0 + (a1 - a0) * i / steps;
                int x = cx + (FMath.Cos(a) * r >> 10);
                int y = cy + (FMath.Sin(a) * r >> 10);
                if (dotR <= 1) Rect(x - 1, y - 1, 2, 2, c);
                else Circle(x, y, dotR, c);
            }
        }

        /// <summary>Thick arc using radial line segments (good for gauges).</summary>
        public void ArcThick(int cx, int cy, int r0, int r1, int a0, int a1, int steps, Color c)
        {
            if (steps < 1) steps = 1;
            for (int i = 0; i <= steps; i++)
            {
                int a = a0 + (a1 - a0) * i / steps;
                int ca = FMath.Cos(a), sa = FMath.Sin(a);
                Line(cx + (ca * r0 >> 10), cy + (sa * r0 >> 10), cx + (ca * r1 >> 10), cy + (sa * r1 >> 10), c);
            }
        }

        public void Polygon(int[] xs, int[] ys, int n, Color c)
        {
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Line(xs[i], ys[i], xs[j], ys[j], c);
            }
        }

        /// <summary>Filled triangle via horizontal spans (managed, use for small shapes).</summary>
        public void Triangle(int x0, int y0, int x1, int y1, int x2, int y2, Color c)
        {
            int t;
            if (y0 > y1) { t = y0; y0 = y1; y1 = t; t = x0; x0 = x1; x1 = t; }
            if (y1 > y2) { t = y1; y1 = y2; y2 = t; t = x1; x1 = x2; x2 = t; }
            if (y0 > y1) { t = y0; y0 = y1; y1 = t; t = x0; x0 = x1; x1 = t; }
            int minx = FMath.Min(x0, FMath.Min(x1, x2)), maxx = FMath.Max(x0, FMath.Max(x1, x2));
            if (y2 == y0) { HLine(minx, y0, maxx - minx + 1, c); return; }
            Mark(minx, y0, maxx - minx + 1, y2 - y0 + 1);
            // spans of 2 rows per call halve the native call count with no visible difference
            for (int y = y0; y <= y2; y += 2)
            {
                if (y < -1 || y >= H) continue;
                int xa = x0 + (x2 - x0) * (y - y0) / (y2 - y0);
                int xb;
                if (y < y1) xb = (y1 == y0) ? x1 : x0 + (x1 - x0) * (y - y0) / (y1 - y0);
                else xb = (y2 == y1) ? x1 : x1 + (x2 - x1) * (y - y1) / (y2 - y1);
                if (xa > xb) { t = xa; xa = xb; xb = t; }
                Calls++;
                B.FillRectangle(xa, y, xb - xa + 1, y + 1 <= y2 ? 2 : 1, c, Opaque);
            }
        }

        // ------------------------------------------------------------ text (native font)
        public void Text(string s, int x, int y, Color c)
        {
            if (s == null || s.Length == 0) return;
            if (Font == null) { PText(s, x, y + 4, 1, c); return; }
            Calls++; Mark(x, y, s.Length * CharW + 2, FontH);
            B.DrawText(s, Font, c, x, y);
        }

        /// <summary>Text width. The system font is monospaced, so no native call is needed.</summary>
        public int TextW(string s)
        {
            if (s == null || s.Length == 0) return 0;
            if (Font == null) return PixelFont.Width(s, 1);
            return s.Length * CharW;
        }

        public void TextC(string s, int cx, int y, Color c) { Text(s, cx - TextW(s) / 2, y, c); }

        public void TextR(string s, int rx, int y, Color c) { Text(s, rx - TextW(s), y, c); }

        public void TextShadow(string s, int x, int y, Color c)
        {
            Text(s, x + 1, y + 1, Theme.Black);
            Text(s, x, y, c);
        }

        /// <summary>Draw text wrapped into a box; returns used height.</summary>
        public int TextBox(string s, int x, int y, int w, int maxLines, Color c)
        {
            if (s == null) return 0;
            int lineH = FontH;
            int perLine = w / CharW;
            if (perLine < 1) perLine = 1;
            int lines = 0;
            int start = 0;
            int len = s.Length;
            while (start < len && lines < maxLines)
            {
                int end = start;
                int lastSpace = -1;
                while (end < len && end - start < perLine)
                {
                    if (s[end] == '\n') break;
                    if (s[end] == ' ') lastSpace = end;
                    end++;
                }
                int cut = end;
                if (end < len && s[end] != '\n' && s[end] != ' ' && lastSpace > start) cut = lastSpace;
                string line = s.Substring(start, cut - start);
                if (lines == maxLines - 1 && cut < len)
                {
                    if (line.Length > perLine - 3) line = line.Substring(0, FMath.Max(0, perLine - 3));
                    line += "...";
                }
                Text(line, x, y + lines * lineH, c);
                lines++;
                start = cut;
                while (start < len && (s[start] == ' ' || s[start] == '\n')) start++;
            }
            return lines * lineH;
        }

        // ------------------------------------------------------------ pixel font
        public void PText(string s, int x, int y, int scale, Color c)
        {
            if (s == null || s.Length == 0) return;
            if (scale < 1) scale = 1;
            if (s.Length > TextCache.SlotChars)
            {
                // long strings are cached in chunks
                for (int i = 0; i < s.Length; i += TextCache.SlotChars)
                {
                    string part = s.Substring(i, FMath.Min(TextCache.SlotChars, s.Length - i));
                    PText(part, x + i * 6 * scale, y, scale, c);
                }
                return;
            }
            int sy, tw;
            Bitmap tb = TextCache.Get(s, c, out sy, out tw);
            if (tb != null)
            {
                Calls++; Mark(x, y, tw * scale, 7 * scale);
                if (scale == 1) B.DrawImage(x, y, tb, 0, sy, tw, 7, Opaque);
                else B.StretchImage(x, y, tw * scale, 7 * scale, tb, 0, sy, tw, 7, Opaque);
                return;
            }
            PTextDirect(s, x, y, scale, c);
        }

        /// <summary>Uncached run-based pixel text (slow: one native call per glyph run).</summary>
        public void PTextDirect(string s, int x, int y, int scale, Color c)
        {
            if (s == null) return;
            int len = s.Length;
            int adv = 6 * scale;
            Mark(x, y, len * adv, 7 * scale);
            for (int i = 0; i < len; i++)
            {
                char ch = s[i];
                if (ch != ' ')
                {
                    int[] runs = PixelFont.GetRuns(ch);
                    for (int k = 0; k < runs.Length; k++)
                    {
                        int r = runs[k];
                        int row = r >> 8, col = (r >> 4) & 15, ln = r & 15;
                        Calls++;
                        B.FillRectangle(x + col * scale, y + row * scale, ln * scale, scale, c, Opaque);
                    }
                }
                x += adv;
            }
        }

        public void PTextC(string s, int cx, int y, int scale, Color c)
        {
            PText(s, cx - PixelFont.Width(s, scale) / 2, y, scale, c);
        }

        public void PTextR(string s, int rx, int y, int scale, Color c)
        {
            PText(s, rx - PixelFont.Width(s, scale), y, scale, c);
        }

        public void PTextShadow(string s, int x, int y, int scale, Color c, Color shadow)
        {
            int o = scale > 1 ? scale / 2 + 1 : 1;
            PText(s, x + o, y + o, scale, shadow);
            PText(s, x, y, scale, c);
        }

        public void PTextCShadow(string s, int cx, int y, int scale, Color c, Color shadow)
        {
            PTextShadow(s, cx - PixelFont.Width(s, scale) / 2, y, scale, c, shadow);
        }

        // ------------------------------------------------------------ images
        public void Image(Bitmap src, int x, int y)
        {
            if (src == null) return;
            Calls++; Mark(x, y, src.Width, src.Height);
            B.DrawImage(x, y, src, 0, 0, src.Width, src.Height, Opaque);
        }

        /// <summary>Copy a region of src to the same position (used to restore cached backgrounds).</summary>
        public void Restore(Bitmap src, int x, int y, int w, int h)
        {
            if (src == null || w <= 0 || h <= 0) return;
            Calls++; Mark(x, y, w, h);
            B.DrawImage(x, y, src, x, y, w, h, Opaque);
        }

        public void Clip(int x, int y, int w, int h)
        {
            _cx0 = x < 0 ? 0 : x; _cy0 = y < 0 ? 0 : y;
            _cx1 = x + w > W ? W : x + w; _cy1 = y + h > H ? H : y + h;
            Calls++;
            B.SetClippingRectangle(x, y, w, h);
        }

        public void Unclip()
        {
            _cx0 = 0; _cy0 = 0; _cx1 = W; _cy1 = H;
            Calls++;
            B.SetClippingRectangle(0, 0, W, H);
        }

        public void Flush() { B.Flush(); }

        public void Flush(int x, int y, int w, int h) { B.Flush(x, y, w, h); }
    }
}
