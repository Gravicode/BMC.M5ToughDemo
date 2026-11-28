using System.Drawing;
using BMC.M5ToughDemo.Core;

namespace BMC.M5ToughDemo.Savers
{
    /// <summary>Classic media-player style spectrum analyzer with LED segments and falling peaks.</summary>
    public class SpectrumSaver : Saver
    {
        private const int Bands = 24, Base = 186, MaxH = 150;
        private readonly int[] _v = new int[Bands], _peak = new int[Bands], _peakHold = new int[Bands];
        private readonly int[] _noise = new int[Bands];
        private int _scroll;

        public override string Name { get { return "SPECTRUM"; } }

        public override string Style { get { return "Visualizer"; } }

        public override void Step(Gfx c, int dt, long t)
        {
            int beat = Saver.Beat(t);
            int hat = Saver.Beat(t * 2 + 234);
            int bar = (int)(t / 3750) % 4; // changes "song section" every 8 beats
            for (int i = 0; i < Bands; i++)
            {
                _noise[i] += FMath.Rand(-90, 90);
                _noise[i] = FMath.Clamp(_noise[i], 0, 500);
                int f = 1024 - i * 1024 / Bands;
                int target = (beat * f >> 10) * (f >> 2) >> 8;      // bass
                target += _noise[i] * (300 + (bar * 150)) >> 10;    // mid
                if (i > Bands / 2) target += hat * (i - Bands / 2) / 22; // hats
                target += FMath.Abs(FMath.Sin((int)(t / 7) + i * 60)) * 150 >> 10;
                target = FMath.Clamp(target, 10, 1024);
                if (target > _v[i]) _v[i] += (target - _v[i]) * 3 / 4;
                else _v[i] -= FMath.Min(_v[i] - target, 30 * dt / 16);
                int h = _v[i] * MaxH >> 10;
                if (h >= _peak[i]) { _peak[i] = h; _peakHold[i] = 300; }
                else if (_peakHold[i] > 0) _peakHold[i] -= dt;
                else _peak[i] = FMath.Max(0, _peak[i] - dt / 8);
            }

            c.Clear(Theme.Black);
            // frame like an old media player skin
            c.Round(2, 2, 316, 236, 6, Color.FromArgb(40, 40, 56));
            c.VGradient(6, 6, 308, 18, Color.FromArgb(70, 70, 100), Color.FromArgb(30, 30, 50));
            _scroll = (int)(t / 40);
            string title = "*** GRAVICODE - NEON NIGHTS (128 BPM) ***  ";
            int tw = PixelFont.Width(title, 1) + 6;
            c.Clip(10, 6, 230, 18);
            int ox = -(_scroll % tw);
            c.PText(title, 10 + ox, 11, 1, Theme.Good);
            c.PText(title, 10 + ox + tw, 11, 1, Theme.Good);
            c.Unclip();
            int sec = (int)(t / 1000);
            c.PTextR((sec / 60) + ":" + Net.TextUtil.Pad2(sec % 60), 310, 11, 1, Theme.Good);
            c.Rect(6, 28, 308, 204, Theme.Black);

            int bw = 12, gap = 1, x0 = 4 + (320 - Bands * (bw + gap)) / 2;
            int split = Base - MaxH * 6 / 10;
            for (int i = 0; i < Bands; i++)
            {
                int h = _v[i] * MaxH >> 10;
                int x = x0 + i * (bw + gap);
                int top = Base - h;
                // lower segment green->yellow, upper yellow->red (anchored so colours stay put)
                int lowTop = FMath.Max(top, split);
                c.AnchoredVGradient(x, lowTop, bw, Base - lowTop, Theme.Yellow, split, Theme.Green, Base);
                if (top < split) c.AnchoredVGradient(x, top, bw, split - top, Theme.Red, Base - MaxH, Theme.Yellow, split);
                // reflection
                c.RectA(x, Base + 2, bw, h / 4, Theme.Green, 50);
                // peak
                c.Rect(x, Base - _peak[i] - 3, bw, 2, Theme.Mix(Theme.Gray, Theme.White, 180));
            }
            // LED segment gaps
            for (int y = Base - 1; y > Base - MaxH - 4; y -= 4) c.HLine(x0, y, Bands * (bw + gap), Theme.Black);
            c.HLine(8, Base + 1, 304, Color.FromArgb(40, 60, 40));
        }
    }

    /// <summary>Phosphor oscilloscope with persistence.</summary>
    public class ScopeSaver : Saver
    {
        private readonly int[] _ys = new int[81];

        public override string Name { get { return "OSCILLOSCOPE"; } }

        public override string Style { get { return "Visualizer"; } }

        public override bool Persistent { get { return true; } }

        public override void Step(Gfx c, int dt, long t)
        {
            c.RectA(0, 0, 320, 240, Theme.Black, 70);
            // graticule
            if ((t / 50) % 4 == 0)
            {
                for (int x = 0; x < 320; x += 40) c.VLine(x, 0, 240, Color.FromArgb(0, 40, 20));
                for (int y = 0; y < 240; y += 40) c.HLine(0, y, 320, Color.FromArgb(0, 40, 20));
            }
            int beat = Saver.Beat(t);
            int f1 = 12 + (FMath.Sin((int)(t / 40)) * 6 >> 10);
            int f2 = 31 + (FMath.Sin((int)(t / 70)) * 10 >> 10);
            for (int i = 0; i <= 80; i++)
            {
                int a = i * f1 + (int)(t / 2);
                int y = FMath.Sin(a) * (40 + (beat * 40 >> 10)) >> 10;
                y += FMath.Sin(i * f2 - (int)(t / 3)) * 18 >> 10;
                y += FMath.Rand(-2, 2);
                _ys[i] = 120 + y;
            }
            Color hi = Color.FromArgb(120, 255, 160), mid = Color.FromArgb(0, 200, 90);
            for (int i = 1; i <= 80; i++)
            {
                int x0 = (i - 1) * 4, x1 = i * 4;
                c.Line(x0, _ys[i - 1] + 1, x1, _ys[i] + 1, mid);
                c.Line(x0, _ys[i - 1], x1, _ys[i], hi);
            }
            // lissajous in the corner
            int la = (int)(t / 3);
            int lx = 270 + (FMath.Sin(la * 3) * 34 >> 10), ly = 50 + (FMath.Sin(la * 2 + 200) * 34 >> 10);
            c.Rect(lx, ly, 2, 2, Theme.Accent);
        }
    }

    /// <summary>Zooming, rotating polygon tunnel (milkdrop-ish).</summary>
    public class VortexSaver : Saver
    {
        public override string Name { get { return "VORTEX"; } }

        public override string Style { get { return "Visualizer"; } }

        public override bool Persistent { get { return true; } }

        public override void Step(Gfx c, int dt, long t)
        {
            c.RectA(0, 0, 320, 240, Theme.Black, 50);
            int beat = Saver.Beat(t);
            int cx = 160 + (FMath.Sin((int)(t / 13)) * 40 >> 10), cy = 120 + (FMath.Cos((int)(t / 17)) * 30 >> 10);
            int sides = 3 + (int)(t / 6000) % 4;
            int[] xs = new int[8], ys = new int[8];
            for (int ring = 0; ring < 7; ring++)
            {
                int z = (int)((t / 3 + ring * 180) % 1260);
                int r = z * z / 4000 + 4 + (beat * 6 >> 10);
                if (r > 260) continue;
                int rot = (int)(t / 5) + ring * 40;
                for (int k = 0; k < sides; k++)
                {
                    int a = rot + k * 1024 / sides;
                    xs[k] = cx + (FMath.Cos(a) * r >> 10);
                    ys[k] = cy + (FMath.Sin(a) * r >> 10);
                }
                Color col = Theme.Rainbow[((int)(t / 8) + ring * 36) & 255];
                c.Polygon(xs, ys, sides, col);
                if (r > 30) c.Polygon(xs, ys, sides, col);
            }
            for (int k = 0; k < 6; k++)
            {
                int a = (int)(t / 2) + k * 170;
                int r = (int)((t / 4 + k * 40) % 160);
                c.Rect(cx + (FMath.Cos(a) * r >> 10), cy + (FMath.Sin(a) * r >> 10), 2, 2, Theme.White);
            }
        }
    }
}
