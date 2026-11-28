using System.Drawing;
using BMC.M5ToughDemo.Core;
using BMC.M5ToughDemo.Savers;

namespace BMC.M5ToughDemo.Scenes
{
    /// <summary>
    /// Swipeable 3D-ish carousel over an animated synthwave landscape.
    /// </summary>
    public class MainMenuScene : Scene
    {
        private static int _lastSel;

        private readonly string[] _names = new string[] { "DASHBOARD", "REALTIME", "GAMES", "MY PET", "GALLERY", "INFO" };
        private readonly string[] _subs = new string[]
        {
            "Sensor & board monitor", "Cuaca, berita, pasar", "Board & arcade games",
            "Virtual pet Mochi", "Screensaver collection", "Board, memory, credits"
        };
        private readonly Color[] _cols = new Color[]
        {
            Theme.Accent, Color.FromArgb(40, 200, 140), Theme.Accent2, Color.FromArgb(255, 150, 60), Theme.Accent3, Color.FromArgb(70, 140, 255)
        };

        private int _sel;
        private int _pos;       // 1024 per item
        private int _dragBase;
        private bool _dragging;
        private long _openAt = -1;
        private bool _baked;        // carousel painted into the static layer while at rest

        // colours are precomputed: building a Color costs ~0.15 ms on the device
        private static readonly Color GridC = Color.FromArgb(200, 40, 200);
        private static readonly Color GridV = Theme.Dim(GridC, 170);
        private static readonly Color[] GridH = BuildGridH();
        private static readonly Color SkyA = Color.FromArgb(10, 4, 40), SkyB = Color.FromArgb(120, 20, 110);
        private static readonly Color SunB = Color.FromArgb(255, 40, 140);
        private static readonly Color MountA = MountA, MountB = MountB;
        private static readonly Color GroundA = Color.FromArgb(30, 6, 50), GroundB = Color.FromArgb(6, 2, 16);
        private Color[] _cardHi, _cardLo, _cardPulse;
        private const int GridTop = 150, BandTop = 194;

        private static Color[] BuildGridH()
        {
            var r = new Color[17];
            for (int i = 0; i <= 16; i++) r[i] = Theme.Dim(GridC, 80 + i * 64 / 6);
            return r;
        }

        public override string Title { get { return "Menu"; } }

        public override bool Layered { get { return true; } }

        public override void Enter()
        {
            _sel = _lastSel;
            _pos = _sel * 1024;
            _baked = false;
            _cardHi = new Color[_cols.Length];
            _cardLo = new Color[_cols.Length];
            _cardPulse = new Color[_cols.Length];
            for (int i = 0; i < _cols.Length; i++)
            {
                _cardHi[i] = Theme.Mix(_cols[i], Theme.White, 40);
                _cardLo[i] = Theme.Dim(_cols[i], 70);
                _cardPulse[i] = Theme.Dim(_cols[i], 200);
            }
            Input.LastActivity = App.Now;
        }

        private bool AtRest { get { return !_dragging && _openAt < 0 && _pos == _sel * 1024 && !Input.IsHeld; } }

        /// <summary>Move the carousel into / out of the cached static layer (called from Update).</summary>
        private void SyncBake()
        {
            bool rest = AtRest;
            if (rest && !_baked)
            {
                Gfx pg = App.PatchStatic(0, 26, Gfx.W, Gfx.H - 26);
                if (pg == null) return;
                pg.Clip(0, GridTop, Gfx.W, BandTop - GridTop);
                DrawGrid(pg);
                pg.Unclip();
                DrawCards(pg);
                _baked = true;
            }
            else if (!rest && _baked)
            {
                Gfx pg = App.PatchStatic(0, 26, Gfx.W, Gfx.H - 26);
                _baked = false;
                if (pg == null) { InvalidateStatic(); return; }
                pg.Clip(0, 26, Gfx.W, Gfx.H - 26);
                DrawSky(pg);
                pg.Unclip();
            }
        }

        private Scene Create(int i)
        {
            switch (i)
            {
                case 0: return new DashboardScene();
                case 1: return new RealtimeScene();
                case 2: return new GamesMenuScene();
                case 3: return new PetScene();
                case 4: return new GalleryScene();
                default: return new InfoScene();
            }
        }

        public override void Update(int dt)
        {
            int n = _names.Length;

            if (_openAt >= 0)
            {
                SyncBake();
                if (Age - _openAt > 220)
                {
                    _lastSel = _sel;
                    App.Go(Create(_sel));
                }
                return;
            }

            if (Input.Pressed)
            {
                _dragBase = _pos;
                _dragging = false;
            }

            if (Input.IsHeld && Input.Dragging)
            {
                _dragging = true;
                _pos = _dragBase - (Input.X - Input.StartX) * 1024 / 150;
                _pos = FMath.Clamp(_pos, -400, (n - 1) * 1024 + 400);
            }

            if (Input.Released && _dragging)
            {
                int target = (_pos + 512) >> 10;
                if (Input.Swipe == Input.SwipeLeft && target == _sel) target++;
                if (Input.Swipe == Input.SwipeRight && target == _sel) target--;
                _sel = FMath.Clamp(target, 0, n - 1);
                _dragging = false;
            }
            else if (Input.Tapped)
            {
                if (Input.In(Input.StartX, Input.StartY, 75, 40, 170, 150)) _openAt = Age;
                else if (Input.StartX < 75 && Input.StartY > 30 && Input.StartY < 200) _sel = FMath.Max(0, _sel - 1);
                else if (Input.StartX > 245 && Input.StartY > 30 && Input.StartY < 200) _sel = FMath.Min(n - 1, _sel + 1);
                else if (Input.StartY > 200)
                {
                    // tap on the dots
                    int dx = (Input.StartX - (160 - n * 7)) / 14;
                    if (dx >= 0 && dx < n) _sel = dx;
                }
            }

            if (!_dragging)
            {
                int target = _sel * 1024;
                int diff = target - _pos;
                _pos += diff * FMath.Min(dt, 50) / 90;
                if (FMath.Abs(diff) < 8) _pos = target;
            }

            if (StaticDirty) _baked = false;
            SyncBake();

            if (App.Now - Input.LastActivity > Config.IdleSaverMs)
            {
                Input.LastActivity = App.Now;
                App.Go(new SaverScene(FMath.Rand(SaverScene.Count), true));
            }
        }

        // ------------------------------------------------------------------ drawing
        private void DrawSky(Gfx g)
        {
            g.VGradient(0, 0, Gfx.W, 150, SkyA, SkyB);
            // stars
            uint s = 1234567;
            for (int i = 0; i < 60; i++)
            {
                s = s * 1103515245 + 12345;
                int x = (int)((s >> 8) % 320);
                s = s * 1103515245 + 12345;
                int y = (int)((s >> 8) % 110);
                g.Pixel(x, y, i % 5 == 0 ? Theme.Accent : Theme.White);
            }
            // sun with gradient and stripes
            g.Mark(108, 60, 105, 105);
            g.B.DrawEllipse(Theme.Orange, 1, 160, 112, 52, 52, Theme.Yellow, 160, 60, SunB, 160, 164, Gfx.Opaque);
            for (int i = 0; i < 6; i++)
            {
                int y = 120 + i * 7;
                g.Rect(100, y, 120, 2 + i / 2, SkyB);
            }
            // mountains
            g.Triangle(-10, 150, 50, 112, 110, 150, MountA);
            g.Triangle(40, 150, 90, 124, 150, 150, MountB);
            g.Triangle(200, 150, 260, 108, 330, 150, MountA);
            g.Triangle(170, 150, 220, 128, 260, 150, MountB);
            g.VGradient(0, 150, Gfx.W, 90, GroundA, GroundB);
            g.HLine(0, 150, Gfx.W, Theme.Accent2);
        }

        private void DrawGrid(Gfx g)
        {
            int phase = (int)(Age % 1200) * 1024 / 1200;
            for (int k = 0; k < 9; k++)
            {
                int f = (k * 1024 + phase) / 9; // 0..1024
                int y = GridTop + (f * f / 1024) * 90 / 1024;
                g.HLine(0, y, Gfx.W, GridH[f >> 6]);
            }
            for (int i = -9; i <= 9; i++)
            {
                g.Line(160 + i * 10, GridTop, 160 + i * 60, 240, GridV);
            }
        }

        public override void DrawStatic(Gfx g)
        {
            DrawSky(g);
            g.RectA(0, 0, Gfx.W, 24, Theme.Black, 120);
            g.PTextShadow(Config.AppName, 8, 6, 2, Theme.Text, Theme.Accent2);
            _baked = false;
        }

        private void DrawCards(Gfx g)
        {
            int n = _names.Length;
            // far cards first
            for (int pass = 2; pass >= 0; pass--)
            {
                for (int i = 0; i < n; i++)
                {
                    int d = i * 1024 - _pos;
                    int ad = FMath.Abs(d);
                    int band = ad < 512 ? 0 : (ad < 1536 ? 1 : 2);
                    if (band != pass) continue;
                    if (ad > 2300) continue;
                    DrawCard(g, i, d);
                }
            }
        }

        private void DrawDots(Gfx g)
        {
            int n = _names.Length;
            g.BeginArea(0, 206, Gfx.W, 26);
            int dx0 = 160 - n * 7;
            for (int i = 0; i < n; i++)
            {
                if (i == _sel) g.Round(dx0 + i * 14 + 1, 222, 12, 6, 3, _cols[i]);
                else g.Circle(dx0 + i * 14 + 7, 225, 2, Theme.TextDim);
            }
            g.PTextC(_subs[_sel], 160, 208, 1, Theme.Text);
            g.EndArea();
        }

        public override void Draw(Gfx g)
        {
            if (_baked)
            {
                // cards live in the static layer; only the near part of the floor grid moves
                g.Clip(0, BandTop, Gfx.W, Gfx.H - BandTop);
                g.BeginArea(0, BandTop, Gfx.W, Gfx.H - BandTop);
                DrawGrid(g);
                g.EndArea();
                g.Unclip();
            }
            else
            {
                g.Clip(0, GridTop, Gfx.W, Gfx.H - GridTop);
                g.BeginArea(0, GridTop, Gfx.W, Gfx.H - GridTop);
                DrawGrid(g);
                g.EndArea();
                g.Unclip();
                DrawCards(g);
            }
            DrawDots(g);
            Ui.StatusIcons(g, Gfx.W - 4, 3);
        }

        private void DrawCard(Gfx g, int i, int d)
        {
            int ad = FMath.Abs(d);
            int scale = 1024 - FMath.Min(ad, 2048) * 300 / 1024; // 1024 .. 424
            if (_openAt >= 0 && i == _sel) scale += (int)((Age - _openAt) * 3);
            int cx = 160 + d * 150 / 1024;
            int cy = 112;
            int w = 160 * scale / 1024;
            int h = 150 * scale / 1024;
            int x = cx - w / 2, y = cy - h / 2;
            Color c = _cols[i];
            bool center = ad < 512;

            // shadow + body
            g.RoundA(x + 4, y + 6, w, h, 14, Theme.Black, 120);
            g.Mark(x, y, w, h);
            g.B.DrawRectangle(center ? Theme.White : c, 1, x, y, w, h, 14, 14, _cardHi[i], x, y, _cardLo[i], x, y + h, Gfx.Opaque);
            // glossy top
            g.RoundA(x + 4, y + 3, w - 8, h / 3, 10, Theme.White, 30);

            int s = 40 * scale / 1024;
            DrawIcon(g, i, cx, y + h * 2 / 5, s);

            int ts = center ? 2 : 1;
            g.PTextCShadow(_names[i], cx, y + h - 12 - 7 * ts, ts, Theme.White, Theme.Black);

            if (center)
            {
                g.RoundFrame(x - 3, y - 3, w + 6, h + 6, 16, _cardPulse[i]);
            }
        }

        public static void DrawIcon(Gfx g, int i, int cx, int cy, int s)
        {
            Color w = Theme.White;
            long t = App.Now;
            switch (i)
            {
                case 0: // gauge
                    g.ArcThick(cx, cy + s / 4, s - 8, s - 2, 384, 896, 18, Theme.Dim(w, 120));
                    g.ArcThick(cx, cy + s / 4, s - 8, s - 2, 384, 384 + 256 + (FMath.Sin((int)(t / 6)) >> 2), 12, w);
                    int a = 512 + 128 + (FMath.Sin((int)(t / 5)) >> 3);
                    g.ThickLine(cx, cy + s / 4, cx + (FMath.Cos(a) * (s - 12) >> 10), cy + s / 4 + (FMath.Sin(a) * (s - 12) >> 10), Theme.Yellow, 3);
                    g.Circle(cx, cy + s / 4, s / 8, w);
                    break;
                case 1: // globe + signal
                    g.CircleFrame(cx, cy, s / 2, w);
                    g.Ellipse(cx, cy, s / 5, s / 2, Theme.Dim(w, 100));
                    g.CircleFrame(cx, cy, s / 2 - 1, w);
                    g.HLine(cx - s / 2, cy, s, w);
                    g.HLine(cx - s / 2 + 4, cy - s / 4, s - 8, Theme.Dim(w, 160));
                    g.HLine(cx - s / 2 + 4, cy + s / 4, s - 8, Theme.Dim(w, 160));
                    int ph = (int)(t / 120 % 3);
                    for (int k = 0; k < 3; k++)
                        g.CircleFrame(cx + s / 2, cy - s / 2, 4 + k * 5, k == ph ? Theme.Yellow : Theme.Dim(w, 90));
                    break;
                case 2: // gamepad
                    g.Round(cx - s * 2 / 3, cy - s / 3, s * 4 / 3, s * 2 / 3, s / 3, w);
                    g.Rect(cx - s / 2 + 2, cy - 2, s / 3, 5, Theme.DarkGray);
                    g.Rect(cx - s / 2 + s / 6, cy - s / 6 - 2, 5, s / 3, Theme.DarkGray);
                    g.Circle(cx + s / 3, cy - s / 9, s / 10 + 1, Theme.Red);
                    g.Circle(cx + s / 5, cy + s / 7, s / 10 + 1, Theme.Blue);
                    break;
                case 3: // pet blob
                    int bob = FMath.Sin((int)(t / 3)) * 3 >> 10;
                    g.Ball(cx, cy + bob, s / 2, Color.FromArgb(255, 220, 170), Color.FromArgb(240, 120, 60));
                    g.Circle(cx - s / 6, cy - 2 + bob, s / 12 + 1, Theme.Black);
                    g.Circle(cx + s / 6, cy - 2 + bob, s / 12 + 1, Theme.Black);
                    g.Circle(cx - s / 6 + 1, cy - 4 + bob, 1, w);
                    g.Circle(cx + s / 6 + 1, cy - 4 + bob, 1, w);
                    g.CircleA(cx - s / 3, cy + s / 8 + bob, s / 10, Theme.Accent2, 120);
                    g.CircleA(cx + s / 3, cy + s / 8 + bob, s / 10, Theme.Accent2, 120);
                    break;
                case 4: // monitor with waves
                    g.Round(cx - s / 2 - 4, cy - s / 3 - 4, s + 8, s * 2 / 3 + 4, 4, w);
                    g.Rect(cx - s / 2, cy - s / 3, s, s * 2 / 3 - 4, Theme.Black);
                    for (int k = 0; k < 8; k++)
                    {
                        int hh = 3 + (FMath.Abs(FMath.Sin((int)(t / 4) + k * 90)) * (s / 3) >> 10);
                        g.Rect(cx - s / 2 + 3 + k * (s - 6) / 8, cy + s / 3 - 6 - hh, (s - 6) / 8 - 1, hh, Theme.Rainbow[k * 30]);
                    }
                    g.Rect(cx - 4, cy + s / 3, 8, 5, w);
                    g.Rect(cx - s / 4, cy + s / 3 + 5, s / 2, 3, w);
                    break;
                default: // info
                    g.Circle(cx, cy, s / 2, w);
                    g.Circle(cx, cy, s / 2 - 3, Color.FromArgb(70, 140, 255));
                    g.Circle(cx, cy - s / 4, s / 12 + 1, w);
                    g.Rect(cx - s / 14 - 1, cy - s / 10, s / 7 + 2, s / 2 - 2, w);
                    break;
            }
        }
    }
}
