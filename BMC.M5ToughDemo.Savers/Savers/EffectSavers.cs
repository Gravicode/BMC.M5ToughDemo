using System.Drawing;
using BMC.M5ToughDemo.Core;

namespace BMC.M5ToughDemo.Savers
{
    /// <summary>Classic sine plasma rendered as low-res blocks.</summary>
    public class PlasmaSaver : Saver
    {
        private const int CW = 10, CH = 10, NX = 32, NY = 24;

        public override string Name { get { return "PLASMA"; } }

        public override string Style { get { return "Demoscene"; } }

        public override void Step(Gfx c, int dt, long t)
        {
            int t1 = (int)(t / 6), t2 = (int)(t / 9), t3 = (int)(t / 5);
            int cx = 16 + (FMath.Sin(t2) * 10 >> 10), cy = 12 + (FMath.Cos(t1) * 8 >> 10);
            int shift = (int)(t / 12);
            for (int y = 0; y < NY; y++)
            {
                int sy = FMath.Sin(y * 22 + t2);
                for (int x = 0; x < NX; x++)
                {
                    int dx = x - cx, dy = y - cy;
                    int v = FMath.Sin(x * 26 + t1) + sy + FMath.Sin((x + y) * 16 + t3) + FMath.Sin((dx * dx + dy * dy) * 3 - t1 * 2);
                    int idx = ((v >> 4) + shift) & 255;
                    c.Rect(x * CW, y * CH, CW, CH, Theme.Plasma[idx]);
                }
            }
        }
    }

    /// <summary>Digital rain.</summary>
    public class MatrixSaver : Saver
    {
        private const int Cols = 26, CW = 12;
        private readonly int[] _y = new int[Cols], _speed = new int[Cols];
        private long _next;

        public override string Name { get { return "MATRIX"; } }

        public override string Style { get { return "Cyber"; } }

        public override bool Persistent { get { return true; } }

        public override void Init(Gfx c)
        {
            c.Clear(Theme.Black);
            for (int i = 0; i < Cols; i++) { _y[i] = -FMath.Rand(240); _speed[i] = FMath.Rand(1, 3); }
        }

        public override void Step(Gfx c, int dt, long t)
        {
            if (t < _next) return;
            _next = t + 55;
            c.RectA(0, 0, 320, 240, Theme.Black, 34);
            for (int i = 0; i < Cols; i++)
            {
                _y[i] += _speed[i] * 8;
                if (_y[i] > 260 && FMath.Rand(10) == 0) { _y[i] = -FMath.Rand(80); _speed[i] = FMath.Rand(1, 3); }
                if (_y[i] < 0) continue;
                char ch = (char)FMath.Rand(33, 90);
                int x = i * CW + 1;
                c.Rect(x - 1, _y[i] - 16, 11, 16, Theme.Black);
                c.PText(((char)FMath.Rand(33, 90)).ToString(), x, _y[i] - 16, 2, Color.FromArgb(0, 200, 60));
                c.PText(ch.ToString(), x, _y[i], 2, Color.FromArgb(200, 255, 210));
            }
        }
    }

    /// <summary>Old-school fire effect.</summary>
    public class FireSaver : Saver
    {
        private const int NX = 40, NY = 26, CW = 8, CH = 8;
        private readonly int[] _h = new int[NX * NY];

        public override string Name { get { return "FIRE"; } }

        public override string Style { get { return "Demoscene"; } }

        public override void Step(Gfx c, int dt, long t)
        {
            int bottom = (NY - 1) * NX;
            for (int x = 0; x < NX; x++)
            {
                int hot = FMath.Rand(100) < 60 ? 255 : FMath.Rand(80, 200);
                // wind-blown base
                int edge = FMath.Abs(x - NX / 2) * 6;
                _h[bottom + x] = FMath.Max(0, hot - edge);
            }
            for (int y = 0; y < NY - 1; y++)
            {
                int row = y * NX, below = row + NX;
                int below2 = y < NY - 2 ? below + NX : below;
                for (int x = 0; x < NX; x++)
                {
                    int l = x > 0 ? x - 1 : x, r = x < NX - 1 ? x + 1 : x;
                    int v = (_h[below + l] + _h[below + x] + _h[below + r] + _h[below2 + x]) >> 2;
                    v -= 7;
                    _h[row + x] = v > 0 ? v : 0;
                }
            }
            c.Clear(Theme.Black);
            for (int y = 4; y < NY; y++)
            {
                int row = y * NX;
                for (int x = 0; x < NX; x++)
                {
                    int v = _h[row + x];
                    if (v < 24) continue;
                    c.Rect(x * CW, y * CH - 32, CW, CH, Theme.Fire[v]);
                }
            }
            c.PTextCShadow("HANGAT!", 160, 30, 2, Theme.Gold, Theme.Black);
        }
    }
}
