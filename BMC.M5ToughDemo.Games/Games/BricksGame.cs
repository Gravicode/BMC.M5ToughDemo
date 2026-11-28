using System.Drawing;
using BMC.M5ToughDemo.Core;

namespace BMC.M5ToughDemo.Games
{
    /// <summary>Brick breaker: drag anywhere to move the paddle, tap to launch.</summary>
    public class BricksGame : GameBase
    {
        private const int Cols = 10, Rows = 6, BW = 30, BH = 11, BX0 = 10, BY0 = 40;
        private readonly int[] _hp = new int[Cols * Rows];
        private int _padX = 160, _padW = 56;
        private const int PadY = 218;
        private int _bx, _by, _vx, _vy; // 8-bit fixed
        private bool _stuck;
        private int _lives;
        private int _level;
        private readonly int[] _trailX = new int[6], _trailY = new int[6];
        private int _trailI;
        private long _hitFlash;

        public override string Title { get { return "Bricks"; } }

        protected override string Key { get { return "brick"; } }

        protected override Color Accent { get { return Theme.Orange; } }

        protected override void Restart()
        {
            _lives = 3;
            _level = 1;
            Score = 0;
            BuildLevel();
            InvalidateStatic();
            ClearParticles();
        }

        private void BuildLevel()
        {
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                {
                    int hp = 1;
                    if (_level >= 2 && r < 2) hp = 2;
                    if (_level >= 3 && (c + r) % 4 == 0) hp = 3;
                    if (_level % 2 == 0 && (c == 0 || c == Cols - 1) && r > 3) hp = 0;
                    _hp[r * Cols + c] = hp;
                }
            InvalidateStatic();
            Serve();
        }

        private void Serve()
        {
            _stuck = true;
            _bx = _padX << 8;
            _by = (PadY - 6) << 8;
        }

        public override void Update(int dt)
        {
            UpdateParticles(dt);
            if (CommonUpdate()) return;

            if (Input.IsHeld) _padX = FMath.Clamp(Input.X, _padW / 2, Gfx.W - _padW / 2);

            if (_stuck)
            {
                _bx = _padX << 8;
                _by = (PadY - 6) << 8;
                if (Input.Released)
                {
                    _stuck = false;
                    int speed = 560 + _level * 40;
                    _vx = (FMath.Rand(2) == 0 ? -1 : 1) * speed / 2;
                    _vy = -speed;
                }
                return;
            }

            // sub-steps for robust collisions
            int steps = 3;
            for (int s = 0; s < steps; s++)
            {
                _bx += _vx * dt / (16 * steps);
                _by += _vy * dt / (16 * steps);
                int x = _bx >> 8, y = _by >> 8;

                if (x < 4) { x = 4; _bx = x << 8; _vx = FMath.Abs(_vx); }
                if (x > Gfx.W - 4) { x = Gfx.W - 4; _bx = x << 8; _vx = -FMath.Abs(_vx); }
                if (y < 30) { y = 30; _by = y << 8; _vy = FMath.Abs(_vy); }

                // paddle
                if (_vy > 0 && y >= PadY - 4 && y <= PadY + 4 && x >= _padX - _padW / 2 - 4 && x <= _padX + _padW / 2 + 4)
                {
                    int off = (x - _padX) * 1024 / (_padW / 2); // -1024..1024
                    int speed = 560 + _level * 40;
                    _vx = off * speed * 8 / 10 >> 10;
                    _vy = -FMath.ISqrt(FMath.Max(speed * speed - _vx * _vx, speed * speed / 4));
                    _by = (PadY - 5) << 8;
                    _hitFlash = Age;
                }

                // bricks
                if (y >= BY0 && y < BY0 + Rows * BH)
                {
                    int c = (x - BX0) / BW, r = (y - BY0) / BH;
                    if (c >= 0 && c < Cols && r >= 0 && r < Rows)
                    {
                        int i = r * Cols + c;
                        if (_hp[i] > 0)
                        {
                            _hp[i]--;
                            RepaintBrick(r, c);
                            Score += 10 * _level;
                            int bxc = BX0 + c * BW + BW / 2, byc = BY0 + r * BH + BH / 2;
                            Burst(bxc, byc, _hp[i] == 0 ? 10 : 4, BrickColor(r, 1), 35);
                            // reflect on the axis of least penetration
                            int dx = FMath.Abs(x - bxc) * BH, dy = FMath.Abs(y - byc) * BW;
                            if (dx > dy) _vx = -_vx; else _vy = -_vy;
                            break;
                        }
                    }
                }

                if (y > Gfx.H + 6)
                {
                    _lives--;
                    if (_lives <= 0) { EndGame("GAME OVER", Theme.Bad, true); return; }
                    Serve();
                    return;
                }
            }

            _trailX[_trailI] = _bx >> 8;
            _trailY[_trailI] = _by >> 8;
            _trailI = (_trailI + 1) % _trailX.Length;

            bool left = false;
            for (int i = 0; i < _hp.Length; i++) if (_hp[i] > 0) { left = true; break; }
            if (!left)
            {
                _level++;
                Score += 100;
                App.Toast("LEVEL " + _level, Theme.Gold);
                BuildLevel();
            }
        }

        private Color BrickColor(int r, int hp)
        {
            Color c = Theme.Rainbow[(r * 36 + _level * 40) & 255];
            return hp >= 3 ? Theme.Gray : (hp == 2 ? Theme.Mix(c, Theme.White, 90) : c);
        }

        protected override string HeaderTitle { get { return "BRICKS"; } }

        protected override string HeaderRight { get { return "SCORE " + Score + "  BEST " + Best; } }

        private static readonly Color BgA = Color.FromArgb(20, 10, 40), BgB = Color.FromArgb(5, 5, 15);
        private static readonly Color LifeLo = Theme.Dim(Theme.Red, 120);

        protected override void DrawField(Gfx g)
        {
            g.VGradient(0, 0, Gfx.W, Gfx.H, BgA, BgB);
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                {
                    int hp = _hp[r * Cols + c];
                    if (hp <= 0) continue;
                    DrawBrick(g, r, c, hp);
                }
        }

        private void DrawBrick(Gfx g, int r, int c, int hp)
        {
            int x = BX0 + c * BW, y = BY0 + r * BH;
            Color col = BrickColor(r, hp);
            g.Mark(x, y, BW, BH);
            g.B.DrawRectangle(Theme.Mix(col, Theme.White, 100), 1, x + 1, y + 1, BW - 2, BH - 2, 2, 2, Theme.Mix(col, Theme.White, 70), x, y, Theme.Dim(col, 150), x, y + BH, Gfx.Opaque);
        }

        /// <summary>Update one brick directly in the cached static layer.</summary>
        private void RepaintBrick(int r, int c)
        {
            int x = BX0 + c * BW, y = BY0 + r * BH;
            Gfx pg = App.PatchStatic(x, y, BW, BH);
            if (pg == null) { InvalidateStatic(); return; }
            pg.AnchoredVGradient(x, y, BW, BH, BgA, 0, BgB, Gfx.H);
            int hp = _hp[r * Cols + c];
            if (hp > 0) DrawBrick(pg, r, c, hp);
        }

        protected override void DrawDynamic(Gfx g)
        {
            if (!_stuck)
            {
                for (int k = 0; k < _trailX.Length; k++)
                {
                    int idx = (_trailI + k) % _trailX.Length;
                    g.CircleA(_trailX[idx], _trailY[idx], 1 + k / 2, Theme.Accent, 30 + k * 25);
                }
            }
            g.Ball(_bx >> 8, _by >> 8, 4, Theme.White, Theme.Accent);

            bool flash = Age - _hitFlash < 120;
            g.Mark(_padX - _padW / 2, PadY, _padW, 8);
            g.B.DrawRectangle(flash ? Theme.White : Theme.Accent, 1, _padX - _padW / 2, PadY, _padW, 8, 4, 4, Theme.White, 0, PadY, Theme.Accent, 0, PadY + 8, Gfx.Opaque);
            DrawParticles(g);

            for (int i = 0; i < _lives; i++) g.Ball(Gfx.W - 12 - i * 12, 34, 4, Theme.Red, LifeLo);
            g.PText("LV " + _level, 6, 30, 1, Theme.TextDim);
            if (_stuck && !Over) g.PTextC("DRAG TO AIM - RELEASE TO LAUNCH", 160, 150, 1, (Age / 400) % 2 == 0 ? Theme.Text : Theme.TextDim);
        }
    }
}
