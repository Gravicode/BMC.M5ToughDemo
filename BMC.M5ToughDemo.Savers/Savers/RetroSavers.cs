using System.Drawing;
using BMC.M5ToughDemo.Core;

namespace BMC.M5ToughDemo.Savers
{
    /// <summary>Warp-speed starfield (Win 3.x style).</summary>
    public class StarfieldSaver : Saver
    {
        private const int N = 130;
        private readonly int[] _x = new int[N], _y = new int[N], _z = new int[N], _px = new int[N], _py = new int[N];

        public override string Name { get { return "STARFIELD"; } }

        public override string Style { get { return "Win 3.1"; } }

        public override void Init(Gfx c)
        {
            for (int i = 0; i < N; i++) Reset(i, FMath.Rand(64, 1024));
        }

        private void Reset(int i, int z)
        {
            _x[i] = FMath.Rand(-1600, 1600);
            _y[i] = FMath.Rand(-1200, 1200);
            _z[i] = z;
            _px[i] = -1;
        }

        public override void Step(Gfx c, int dt, long t)
        {
            c.Clear(Theme.Black);
            int speed = 6 + (FMath.Sin((int)(t / 30)) + 1024) * 10 / 1024;
            for (int i = 0; i < N; i++)
            {
                _z[i] -= speed * dt / 16;
                if (_z[i] < 16) { Reset(i, 1024); continue; }
                int sx = 160 + _x[i] * 64 / _z[i];
                int sy = 120 + _y[i] * 64 / _z[i];
                if (sx < 0 || sx >= 320 || sy < 0 || sy >= 240) { Reset(i, 1024); continue; }
                int b = 255 - _z[i] / 4;
                Color col = Color.FromArgb(b, b, FMath.Min(255, b + 30));
                if (_px[i] >= 0) c.Line(_px[i], _py[i], sx, sy, col);
                int s = _z[i] < 200 ? 2 : 1;
                c.Rect(sx, sy, s, s, col);
                _px[i] = sx; _py[i] = sy;
            }
        }
    }

    /// <summary>Bouncing polygons with echo trails (Mystify style).</summary>
    public class MystifySaver : Saver
    {
        private const int V = 4, Echo = 6, Shapes = 2;
        private readonly int[] _x = new int[Shapes * V], _y = new int[Shapes * V], _vx = new int[Shapes * V], _vy = new int[Shapes * V];
        private readonly int[] _hx = new int[Shapes * V * Echo], _hy = new int[Shapes * V * Echo];
        private int _head;
        private long _lastSnap;

        public override string Name { get { return "MYSTIFY"; } }

        public override string Style { get { return "Win 3.1"; } }

        public override void Init(Gfx c)
        {
            for (int i = 0; i < Shapes * V; i++)
            {
                _x[i] = FMath.Rand(320) << 8; _y[i] = FMath.Rand(240) << 8;
                _vx[i] = FMath.Rand(200, 500) * (FMath.Rand(2) == 0 ? 1 : -1);
                _vy[i] = FMath.Rand(200, 500) * (FMath.Rand(2) == 0 ? 1 : -1);
            }
            for (int k = 0; k < Echo; k++)
                for (int i = 0; i < Shapes * V; i++) { _hx[k * Shapes * V + i] = _x[i] >> 8; _hy[k * Shapes * V + i] = _y[i] >> 8; }
        }

        public override void Step(Gfx c, int dt, long t)
        {
            for (int i = 0; i < Shapes * V; i++)
            {
                _x[i] += _vx[i] * dt / 16; _y[i] += _vy[i] * dt / 16;
                if (_x[i] < 0) { _x[i] = 0; _vx[i] = -_vx[i]; }
                if (_x[i] > 319 << 8) { _x[i] = 319 << 8; _vx[i] = -_vx[i]; }
                if (_y[i] < 0) { _y[i] = 0; _vy[i] = -_vy[i]; }
                if (_y[i] > 239 << 8) { _y[i] = 239 << 8; _vy[i] = -_vy[i]; }
            }
            if (t - _lastSnap > 60)
            {
                _lastSnap = t;
                _head = (_head + 1) % Echo;
                for (int i = 0; i < Shapes * V; i++) { _hx[_head * Shapes * V + i] = _x[i] >> 8; _hy[_head * Shapes * V + i] = _y[i] >> 8; }
            }
            c.Clear(Theme.Black);
            int[] xs = new int[V], ys = new int[V];
            for (int k = 0; k < Echo; k++)
            {
                int slot = (_head - k + Echo) % Echo;
                int fade = 256 - k * 36;
                for (int s = 0; s < Shapes; s++)
                {
                    for (int v = 0; v < V; v++) { xs[v] = _hx[slot * Shapes * V + s * V + v]; ys[v] = _hy[slot * Shapes * V + s * V + v]; }
                    Color col = Theme.Dim(Theme.Rainbow[((int)(t / 30) + s * 128) & 255], fade);
                    c.Polygon(xs, ys, V, col);
                }
            }
        }
    }

    /// <summary>Four-pane coloured tiles flying toward the viewer.</summary>
    public class FlyingPanesSaver : Saver
    {
        private const int N = 22;
        private readonly int[] _x = new int[N], _y = new int[N], _z = new int[N];

        public override string Name { get { return "FLYING PANES"; } }

        public override string Style { get { return "Win 3.1"; } }

        public override void Init(Gfx c)
        {
            for (int i = 0; i < N; i++) Reset(i, FMath.Rand(100, 1024));
        }

        private void Reset(int i, int z)
        {
            _x[i] = FMath.Rand(-1400, 1400); _y[i] = FMath.Rand(-1000, 1000); _z[i] = z;
        }

        public override void Step(Gfx c, int dt, long t)
        {
            c.Clear(Theme.Black);
            // simple painter's order: draw far ones first by z-bucketing
            for (int bucket = 3; bucket >= 0; bucket--)
            {
                for (int i = 0; i < N; i++)
                {
                    if (_z[i] / 256 != bucket) continue;
                    int sx = 160 + _x[i] * 80 / _z[i], sy = 120 + _y[i] * 80 / _z[i];
                    int s = 3000 / _z[i];
                    if (s < 2) continue;
                    int wave = FMath.Sin((int)(t / 2) + i * 90) * s / 6 >> 10;
                    int g = FMath.Max(1, s / 8);
                    c.Rect(sx - s, sy - s + wave, s - g, s - g, Theme.Red);
                    c.Rect(sx + g, sy - s - wave, s - g, s - g, Theme.Green);
                    c.Rect(sx - s, sy + g + wave, s - g, s - g, Theme.Blue);
                    c.Rect(sx + g, sy + g - wave, s - g, s - g, Theme.Yellow);
                }
            }
            for (int i = 0; i < N; i++)
            {
                _z[i] -= 5 * dt / 16;
                if (_z[i] < 40) Reset(i, 1023);
            }
        }
    }

    /// <summary>Morphing bezier curves (Win 95 "curves and colors" style).</summary>
    public class BezierSaver : Saver
    {
        private readonly int[] _x = new int[4], _y = new int[4], _vx = new int[4], _vy = new int[4];

        public override string Name { get { return "BEZIER"; } }

        public override string Style { get { return "Win 95"; } }

        public override bool Persistent { get { return true; } }

        public override void Init(Gfx c)
        {
            c.Clear(Theme.Black);
            for (int i = 0; i < 4; i++)
            {
                _x[i] = FMath.Rand(320) << 8; _y[i] = FMath.Rand(240) << 8;
                _vx[i] = FMath.Rand(250, 600) * (i % 2 == 0 ? 1 : -1);
                _vy[i] = FMath.Rand(250, 600) * (i < 2 ? 1 : -1);
            }
        }

        public override void Step(Gfx c, int dt, long t)
        {
            c.RectA(0, 0, 320, 240, Theme.Black, 26);
            for (int i = 0; i < 4; i++)
            {
                _x[i] += _vx[i] * dt / 16; _y[i] += _vy[i] * dt / 16;
                if (_x[i] < 0 || _x[i] > 319 << 8) { _vx[i] = -_vx[i]; _x[i] = FMath.Clamp(_x[i], 0, 319 << 8); }
                if (_y[i] < 0 || _y[i] > 239 << 8) { _vy[i] = -_vy[i]; _y[i] = FMath.Clamp(_y[i], 0, 239 << 8); }
            }
            for (int curve = 0; curve < 2; curve++)
            {
                int off = curve * 14;
                Color col = Theme.Rainbow[((int)(t / 20) + curve * 60) & 255];
                int px = 0, py = 0;
                for (int s = 0; s <= 24; s++)
                {
                    int u = s * 1024 / 24, iu = 1024 - u;
                    long b0 = (long)iu * iu * iu >> 20, b1 = 3L * u * iu * iu >> 20, b2 = 3L * u * u * iu >> 20, b3 = (long)u * u * u >> 20;
                    int x = (int)((b0 * (_x[0] >> 8) + b1 * (_x[1] >> 8) + b2 * (_x[2] >> 8) + b3 * (_x[3] >> 8)) >> 10) + off;
                    int y = (int)((b0 * (_y[0] >> 8) + b1 * (_y[1] >> 8) + b2 * (_y[2] >> 8) + b3 * (_y[3] >> 8)) >> 10);
                    if (s > 0) c.Line(px, py, x, y, col);
                    px = x; py = y;
                }
            }
        }
    }

    /// <summary>Growing 3D pipes (Win 95 style) in oblique projection.</summary>
    public class PipesSaver : Saver
    {
        private const int GX = 9, GY = 7, GZ = 6;
        private readonly bool[] _occ = new bool[GX * GY * GZ];
        private int _x, _y, _z, _dir;
        private Color _col;
        private int _segments;
        private long _nextStep;
        private int _fade;
        private static readonly int[] DX = new int[] { 1, -1, 0, 0, 0, 0 };
        private static readonly int[] DY = new int[] { 0, 0, 1, -1, 0, 0 };
        private static readonly int[] DZ = new int[] { 0, 0, 0, 0, 1, -1 };

        public override string Name { get { return "3D PIPES"; } }

        public override string Style { get { return "Win 95"; } }

        public override bool Persistent { get { return true; } }

        public override void Init(Gfx c)
        {
            c.Clear(Theme.Black);
            for (int i = 0; i < _occ.Length; i++) _occ[i] = false;
            _segments = 0;
            _fade = 0;
            NewPipe(c);
        }

        private void NewPipe(Gfx c)
        {
            for (int tries = 0; tries < 50; tries++)
            {
                _x = FMath.Rand(GX); _y = FMath.Rand(GY); _z = FMath.Rand(GZ);
                if (!_occ[Idx(_x, _y, _z)]) break;
            }
            _occ[Idx(_x, _y, _z)] = true;
            _dir = FMath.Rand(6);
            _col = Theme.Hsv(FMath.Rand(360), 220, 255);
            int sx, sy;
            Project(_x, _y, _z, out sx, out sy);
            c.Ball(sx, sy, 7, Theme.Mix(_col, Theme.White, 120), Theme.Dim(_col, 120));
        }

        private int Idx(int x, int y, int z) { return (z * GY + y) * GX + x; }

        private void Project(int x, int y, int z, out int sx, out int sy)
        {
            sx = 24 + x * 30 + z * 14;
            sy = 214 - y * 26 - z * 12;
        }

        private bool Free(int x, int y, int z)
        {
            return x >= 0 && y >= 0 && z >= 0 && x < GX && y < GY && z < GZ && !_occ[Idx(x, y, z)];
        }

        public override void Step(Gfx c, int dt, long t)
        {
            if (_fade > 0)
            {
                c.RectA(0, 0, 320, 240, Theme.Black, 40);
                _fade -= dt;
                if (_fade <= 0) Init(c);
                return;
            }
            if (t < _nextStep) return;
            _nextStep = t + 45;

            // maybe turn
            int d = _dir;
            if (FMath.Rand(100) < 30 || !Free(_x + DX[d], _y + DY[d], _z + DZ[d]))
            {
                int start = FMath.Rand(6);
                d = -1;
                for (int k = 0; k < 6; k++)
                {
                    int nd = (start + k) % 6;
                    if (Free(_x + DX[nd], _y + DY[nd], _z + DZ[nd])) { d = nd; break; }
                }
                if (d < 0)
                {
                    NewPipe(c);
                    return;
                }
            }
            int sx0, sy0, sx1, sy1;
            Project(_x, _y, _z, out sx0, out sy0);
            int nx = _x + DX[d], ny = _y + DY[d], nz = _z + DZ[d];
            Project(nx, ny, nz, out sx1, out sy1);
            // shaded cylinder: parallel lines from dark edge to bright center
            bool vertical = DY[d] != 0;
            for (int k = -4; k <= 4; k++)
            {
                int shade = 256 - FMath.Abs(k) * 40;
                Color lc = k == -1 ? Theme.Mix(_col, Theme.White, 140) : Theme.Dim(_col, shade);
                if (vertical) c.Line(sx0 + k, sy0, sx1 + k, sy1, lc);
                else c.Line(sx0, sy0 + k, sx1, sy1 + k, lc);
            }
            if (d != _dir) c.Ball(sx0, sy0, 6, Theme.Mix(_col, Theme.White, 120), Theme.Dim(_col, 110));
            _dir = d;
            _x = nx; _y = ny; _z = nz;
            _occ[Idx(_x, _y, _z)] = true;
            _segments++;
            if (_segments % 40 == 0) NewPipe(c);
            if (_segments > 220) _fade = 1800;
        }
    }

    /// <summary>Demo-scene sine scroller over copper bars (Marquee style).</summary>
    public class MarqueeSaver : Saver
    {
        private const string Msg = "   GRAVICODE STUDIOS  *  DIPIMPIN OLEH KANG FADHIL  *  TOUGH OS  *  .NET NANOFRAMEWORK ON M5STACK TOUGH  *  ";

        public override string Name { get { return "MARQUEE"; } }

        public override string Style { get { return "Win 3.1"; } }

        public override void Step(Gfx c, int dt, long t)
        {
            c.Clear(Theme.Black);
            // copper bars
            for (int b = 0; b < 4; b++)
            {
                int y = 120 + (FMath.Sin((int)(t / 4) + b * 180) * 90 >> 10);
                Color col = Theme.Rainbow[(b * 64 + (int)(t / 20)) & 255];
                c.VGradient(0, y - 8, 320, 8, Theme.Black, col);
                c.VGradient(0, y, 320, 8, col, Theme.Black);
            }
            // scroller
            int scale = 4, adv = 6 * scale;
            int pos = (int)(t / 8);
            int first = pos / adv;
            int off = pos % adv;
            for (int i = 0; i < 320 / adv + 2; i++)
            {
                char ch = Msg[(first + i) % Msg.Length];
                int x = i * adv - off;
                int y = 106 + (FMath.Sin(x * 3 + (int)(t / 3)) * 40 >> 10);
                c.PText(ch.ToString(), x + 2, y + 2, scale, Theme.Black);
                c.PText(ch.ToString(), x, y, scale, Theme.Hsv(x + (int)(t / 6), 180, 255));
            }
            // star dots
            for (int i = 0; i < 30; i++)
            {
                int x = (int)((i * 97 - t / (4 + i % 3)) % 320);
                if (x < 0) x += 320;
                c.Pixel(x, (i * 53) % 240, Theme.White);
            }
        }
    }
}
