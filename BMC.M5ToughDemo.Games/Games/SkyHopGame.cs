using System.Drawing;
using BMC.M5ToughDemo.Core;

namespace BMC.M5ToughDemo.Games
{
    /// <summary>Tap-to-flap side scroller with parallax background.</summary>
    public class SkyHopGame : GameBase
    {
        private const int Ground = 214, Top = 28, BirdX = 80, PipeW = 34, Np = 3, Spacing = 130;
        private int _y, _v;               // 8-bit fixed
        private readonly int[] _pipeX = new int[Np], _gapY = new int[Np];
        private readonly bool[] _passed = new bool[Np];
        private int _scroll;              // 8-bit fixed world scroll
        private bool _started;
        private long _flapAt;
        private int _gap = 74;

        public override string Title { get { return "SkyHop"; } }

        protected override string Key { get { return "sky"; } }

        protected override Color Accent { get { return Theme.Blue; } }

        protected override void Restart()
        {
            _y = 110 << 8;
            _v = 0;
            _started = false;
            _scroll = 0;
            _gap = 74;
            Score = 0;
            for (int i = 0; i < Np; i++)
            {
                _pipeX[i] = 340 + i * Spacing;
                _gapY[i] = NewGap();
                _passed[i] = false;
            }
            ClearParticles();
        }

        private int NewGap() { return FMath.Rand(Top + 20 + _gap / 2, Ground - 20 - _gap / 2); }

        public override void Update(int dt)
        {
            UpdateParticles(dt);
            if (CommonUpdate()) return;
            if (Input.Pressed)
            {
                _started = true;
                _v = -1150;
                _flapAt = Age;
            }
            if (!_started) { _y = (110 << 8) + (FMath.Sin((int)(Age / 2)) * 6 << 8 >> 10); return; }

            _v += 70 * dt / 16;
            if (_v > 1800) _v = 1800;
            _y += _v * dt / 16;
            int speed = 2 * 256 + Score * 6;
            int dx = speed * dt / 16;
            _scroll += dx;

            int by = _y >> 8;
            for (int i = 0; i < Np; i++)
            {
                _pipeX[i] -= dx >> 8;
                if (_pipeX[i] < -PipeW)
                {
                    int maxX = 0;
                    for (int k = 0; k < Np; k++) if (_pipeX[k] > maxX) maxX = _pipeX[k];
                    _pipeX[i] = maxX + Spacing;
                    _gapY[i] = NewGap();
                    _passed[i] = false;
                    if (_gap > 58) _gap--;
                }
                if (!_passed[i] && _pipeX[i] + PipeW < BirdX)
                {
                    _passed[i] = true;
                    Score++;
                    Burst(BirdX, by, 6, Theme.Gold, 25);
                }
                // collision (circle vs rects, simplified)
                if (BirdX + 9 > _pipeX[i] && BirdX - 9 < _pipeX[i] + PipeW)
                {
                    if (by - 8 < _gapY[i] - _gap / 2 || by + 8 > _gapY[i] + _gap / 2) Crash(by);
                }
            }
            if (by > Ground - 9) Crash(Ground - 9);
            if (by < Top) { _y = Top << 8; _v = 0; }
        }

        private void Crash(int by)
        {
            Burst(BirdX, by, 30, Theme.Yellow, 60);
            EndGame("CRASHED!", Theme.Bad, true);
        }

        protected override string HeaderTitle { get { return "SKY HOP"; } }

        private static readonly Color SkyA = Color.FromArgb(70, 170, 255), SkyB = Color.FromArgb(200, 235, 255);
        private static readonly Color SunC = Color.FromArgb(255, 245, 180);
        private static readonly Color HillC = Color.FromArgb(90, 190, 110);
        private static readonly Color PipeL = Color.FromArgb(120, 230, 90), PipeD = Color.FromArgb(30, 120, 30);
        private static readonly Color SandC = Color.FromArgb(220, 190, 110), GrassC = Color.FromArgb(90, 200, 60), StripeC = Color.FromArgb(190, 160, 90);
        private static readonly Color BirdShadow = Theme.Dim(Theme.Orange, 160), WingC = Color.FromArgb(255, 250, 200);

        protected override void DrawField(Gfx g)
        {
            // sky, sun, clouds and hills are static scenery; only pipes, ground and bird move
            g.VGradient(0, Top, Gfx.W, Ground - Top, SkyA, SkyB);
            g.CircleA(260, 64, 26, Theme.Yellow, 90);
            g.Circle(260, 64, 16, SunC);
            for (int i = 0; i < 4; i++)
            {
                int x = i * 95 + 20;
                int y = 50 + (i * 37) % 60;
                g.Ellipse(x, y, 26, 10, Theme.White);
                g.Ellipse(x + 16, y - 6, 16, 10, Theme.White);
            }
            for (int i = 0; i < 5; i++) g.Ellipse(i * 80 - 10, Ground, 60, 34 + (i % 2) * 12, HillC);
            g.Rect(0, Ground, Gfx.W, Gfx.H - Ground, SandC);
            g.Rect(0, Ground, Gfx.W, 5, GrassC);
        }

        protected override void DrawDynamic(Gfx g)
        {
            int sc = _scroll >> 8;
            for (int i = 0; i < Np; i++)
            {
                int x = _pipeX[i];
                if (x > Gfx.W + 4 || x + PipeW < -4) continue;
                int gt = _gapY[i] - _gap / 2, gb = _gapY[i] + _gap / 2;
                g.Mark(x - 3, Top, PipeW + 6, Ground - Top);
                g.B.FillGradientRectangle(x, Top, PipeW, gt - Top, PipeL, x, 0, PipeD, x + PipeW, 0, Gfx.Opaque);
                g.B.FillGradientRectangle(x - 3, gt - 12, PipeW + 6, 12, PipeL, x, 0, PipeD, x + PipeW, 0, Gfx.Opaque);
                g.B.FillGradientRectangle(x, gb, PipeW, Ground - gb, PipeL, x, 0, PipeD, x + PipeW, 0, Gfx.Opaque);
                g.B.FillGradientRectangle(x - 3, gb, PipeW + 6, 12, PipeL, x, 0, PipeD, x + PipeW, 0, Gfx.Opaque);
            }
            for (int x = -(sc % 20); x < Gfx.W; x += 20) g.Rect(x, Ground + 8, 10, 3, StripeC);

            int by = _y >> 8;
            int tilt = FMath.Clamp(_v / 90, -6, 10);
            g.Ellipse(BirdX + 1, by + 2, 11, 9, BirdShadow);
            g.Ball(BirdX, by, 10, Theme.Yellow, Theme.Orange);
            bool flap = Age - _flapAt < 150 || (!_started && (Age / 200) % 2 == 0);
            g.Ellipse(BirdX - 4, by + (flap ? -5 : 3), 6, 4, WingC);
            g.Circle(BirdX + 4, by - 3, 3, Theme.White);
            g.Circle(BirdX + 5, by - 3, 1, Theme.Black);
            g.Triangle(BirdX + 8, by + tilt / 3, BirdX + 16, by + 2 + tilt / 2, BirdX + 8, by + 5, Theme.Red);
            DrawParticles(g);

            g.PTextCShadow(Score.ToString(), 160, 40, 3, Theme.White, Theme.Black);
            if (!_started && !Over) g.PTextCShadow("TAP TO FLAP", 160, 150, 2, Theme.White, Theme.Black);
        }
    }
}
