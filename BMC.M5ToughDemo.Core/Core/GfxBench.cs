using System;
using System.Diagnostics;
using System.Drawing;
using nanoFramework.UI;

namespace BMC.M5ToughDemo.Core
{
    /// <summary>Times individual drawing primitives on the device (diagnostics only).</summary>
    public static class GfxBench
    {
        private static void Report(string name, long t0, int n)
        {
            long dt = Environment.TickCount64 - t0;
            Log.W("[Bench] " + name + " " + (dt * 1000 / n) + " us/op");
        }

        public static void Run(Gfx g, Bitmap bg)
        {
            Bitmap b = g.B;
            Color c = Color.FromArgb(255, 40, 80, 160);
            Color d = Color.FromArgb(255, 200, 30, 90);
            long t;
            int n;

            n = 10; t = Environment.TickCount64;
            for (int i = 0; i < n; i++) b.FillRectangle(0, 0, 320, 240, c, 256);
            Report("FillRect full opaque", t, n);

            n = 10; t = Environment.TickCount64;
            for (int i = 0; i < n; i++) b.Clear();
            Report("Clear", t, n);

            n = 10; t = Environment.TickCount64;
            for (int i = 0; i < n; i++) b.FillRectangle(0, 0, 320, 240, c, 128);
            Report("FillRect full alpha128", t, n);

            n = 200; t = Environment.TickCount64;
            for (int i = 0; i < n; i++) b.FillRectangle(10, 10, 20, 20, c, 256);
            Report("FillRect 20x20", t, n);

            n = 500; t = Environment.TickCount64;
            for (int i = 0; i < n; i++) b.FillRectangle(10, 10, 2, 2, c, 256);
            Report("FillRect 2x2", t, n);

            n = 10; t = Environment.TickCount64;
            for (int i = 0; i < n; i++) b.FillGradientRectangle(0, 0, 320, 240, c, 0, 0, d, 0, 240, 256);
            Report("Gradient full", t, n);

            n = 10; t = Environment.TickCount64;
            for (int i = 0; i < n; i++) b.DrawRectangle(c, 0, 0, 0, 320, 240, 0, 0, c, 0, 0, d, 0, 240, 256);
            Report("DrawRectangle grad full", t, n);

            if (bg != null)
            {
                n = 10; t = Environment.TickCount64;
                for (int i = 0; i < n; i++) b.DrawImage(0, 0, bg, 0, 0, 320, 240, 256);
                Report("DrawImage full", t, n);

                n = 10; t = Environment.TickCount64;
                for (int i = 0; i < n; i++) b.DrawImage(0, 0, bg, 0, 0, 320, 240);
                Report("DrawImage full noalpha", t, n);
            }

            n = 100; t = Environment.TickCount64;
            for (int i = 0; i < n; i++) b.DrawEllipse(c, 1, 100, 100, 20, 20, c, 0, 0, c, 0, 0, 256);
            Report("Ellipse r20 filled", t, n);

            n = 100; t = Environment.TickCount64;
            for (int i = 0; i < n; i++) b.DrawEllipse(d, 1, 100, 100, 20, 20, c, 80, 80, d, 120, 120, 256);
            Report("Ellipse r20 gradient", t, n);

            n = 100; t = Environment.TickCount64;
            for (int i = 0; i < n; i++) b.FillRoundRectangle(10, 10, 100, 40, 8, 8, c, 256);
            Report("RoundRect 100x40", t, n);

            n = 100; t = Environment.TickCount64;
            for (int i = 0; i < n; i++) b.FillRoundRectangle(10, 10, 100, 40, 8, 8, c, 128);
            Report("RoundRect 100x40 a128", t, n);

            n = 200; t = Environment.TickCount64;
            for (int i = 0; i < n; i++) b.DrawLine(c, 1, 0, 0, 200, 100);
            Report("Line 200", t, n);

            if (g.Font != null)
            {
                n = 50; t = Environment.TickCount64;
                for (int i = 0; i < n; i++) b.DrawText("Hello World 123", g.Font, c, 10, 10);
                Report("DrawText 15ch", t, n);
            }

            n = 50; t = Environment.TickCount64;
            for (int i = 0; i < n; i++) g.PText("HELLO WORLD 123", 10, 10, 2, c);
            Report("PText cached 15ch x2", t, n);

            n = 5; t = Environment.TickCount64;
            for (int i = 0; i < n; i++) g.PTextDirect("HELLO WORLD 123", 10, 10, 2, c);
            Report("PText direct 15ch x2", t, n);

            n = 20; t = Environment.TickCount64;
            for (int i = 0; i < n; i++) g.PText("MISS" + i, 10, 10, 2, c);
            Report("PText miss 5ch", t, n);

            // transparency check: background must survive between glyph pixels
            b.FillRectangle(0, 0, 100, 30, d, 256);
            g.PText("I", 0, 0, 2, c);
            Color px = b.GetPixel(8, 2);   // right of the glyph column -> should be background
            Color py = b.GetPixel(4, 2);   // inside 'I' stem -> text colour
            Log.W("[Bench] transparency bg=" + px.R + "," + px.G + "," + px.B + " glyph=" + py.R + "," + py.G + "," + py.B);

            n = 2000; t = Environment.TickCount64;
            int acc = 0;
            for (int i = 0; i < n; i++) acc += FMath.Sin(i) >> 3;
            Report("managed loop iter (Sin)", t, n);

            n = 500; t = Environment.TickCount64;
            for (int i = 0; i < n; i++) { Color x = Color.FromArgb(255, i & 255, 20, 30); acc += x.R; }
            Report("Color.FromArgb", t, n);

            n = 500; t = Environment.TickCount64;
            for (int i = 0; i < n; i++) { Color x = Color.FromArgb(unchecked((int)0xFF000000) | (i & 255) << 16 | 0x141E); acc += x.R; }
            Report("Color.FromArgb(int)", t, n);

            n = 500; t = Environment.TickCount64;
            for (int i = 0; i < n; i++) { acc += i & 255; }
            Report("empty loop", t, n);

            n = 10; t = Environment.TickCount64;
            for (int i = 0; i < n; i++) b.Flush();
            Report("Flush full", t, n);

            n = 100; t = Environment.TickCount64;
            for (int i = 0; i < n; i++) b.SetClippingRectangle(0, 100, 320, 40);
            Report("SetClip", t, n);

            n = 100; t = Environment.TickCount64;
            for (int i = 0; i < n; i++) b.FillRectangle(0, 120, 320, 1, c, 256);
            Report("HLine 320 clipped", t, n);

            n = 100; t = Environment.TickCount64;
            for (int i = 0; i < n; i++) b.DrawLine(c, 1, 100, 150, 40, 240);
            Report("Line diag clipped", t, n);
            b.SetClippingRectangle(0, 0, 320, 240);

            n = 100; t = Environment.TickCount64;
            for (int i = 0; i < n; i++) b.DrawLine(c, 1, 100, 150, 40, 240);
            Report("Line diag 90", t, n);

            n = 100; t = Environment.TickCount64;
            for (int i = 0; i < n; i++) b.FillRectangle(0, 120, 320, 1, c, 256);
            Report("HLine 320", t, n);

            n = 100; t = Environment.TickCount64;
            for (int i = 0; i < n; i++) b.DrawLine(c, 4, 10, 10, 60, 40);
            Report("Line thick4", t, n);

            n = 50; t = Environment.TickCount64;
            for (int i = 0; i < n; i++) b.Flush(0, 0, 100, 40);
            Report("Flush 100x40", t, n);

            n = 50; t = Environment.TickCount64;
            for (int i = 0; i < n; i++) b.Flush(0, 0, 320, 40);
            Report("Flush 320x40", t, n);

            if (bg != null)
            {
                n = 50; t = Environment.TickCount64;
                for (int i = 0; i < n; i++) b.DrawImage(0, 0, bg, 0, 0, 100, 40, 256);
                Report("Restore 100x40", t, n);
            }

            n = 50; t = Environment.TickCount64;
            for (int i = 0; i < n; i++) { string str = (i / 10) + ":" + (i % 60); acc += str.Length; }
            Report("string concat", t, n);
            Log.W("[Bench] done " + acc);
        }
    }
}
