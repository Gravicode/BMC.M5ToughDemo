using System.Drawing;
using BMC.M5ToughDemo.Core;

namespace BMC.M5ToughDemo.Games
{
    /// <summary>Vertical shooter: drag to move, auto-fire, waves of enemies.</summary>
    public class StarDefenderGame : GameBase
    {
        private const int MaxE = 14, MaxB = 16, MaxEB = 10, Stars = 40, ShipY = 210;
        private int _shipX = 160;
        private readonly int[] _ex = new int[MaxE], _ey = new int[MaxE], _ebx = new int[MaxE], _etype = new int[MaxE], _ehp = new int[MaxE];
        private readonly long[] _ephase = new long[MaxE];
        private readonly bool[] _eon = new bool[MaxE];
        private readonly int[] _bx = new int[MaxB], _by = new int[MaxB];
        private readonly bool[] _bon = new bool[MaxB];
        private readonly int[] _qx = new int[MaxEB], _qy = new int[MaxEB];
        private readonly bool[] _qon = new bool[MaxEB];
        private readonly int[] _sx = new int[Stars], _sy = new int[Stars], _ss = new int[Stars];
        private long _nextShot, _nextSpawn, _invulnUntil;
        private int _lives, _wave, _spawned;

        public override string Title { get { return "StarDefender"; } }

        protected override string Key { get { return "star"; } }

        protected override Color Accent { get { return Theme.Accent2; } }

        protected override void Restart()
        {
            for (int i = 0; i < MaxE; i++) _eon[i] = false;
            for (int i = 0; i < MaxB; i++) _bon[i] = false;
            for (int i = 0; i < MaxEB; i++) _qon[i] = false;
            for (int i = 0; i < Stars; i++) { _sx[i] = FMath.Rand(320); _sy[i] = FMath.Rand(240) << 8; _ss[i] = 1 + FMath.Rand(3); }
            _lives = 3;
            _wave = 1;
            _spawned = 0;
            Score = 0;
            _nextSpawn = Age + 800;
            _invulnUntil = Age + 1500;
            ClearParticles();
        }

        public override void Update(int dt)
        {
            UpdateParticles(dt);
            for (int i = 0; i < Stars; i++)
            {
                _sy[i] += _ss[i] * 60 * dt / 16;
                if ((_sy[i] >> 8) > 240) { _sy[i] = (26 << 8); _sx[i] = FMath.Rand(320); }
            }
            if (CommonUpdate()) return;

            if (Input.IsHeld) _shipX += (Input.X - _shipX) * FMath.Min(dt, 40) / 60;
            _shipX = FMath.Clamp(_shipX, 12, 308);

            if (Age >= _nextShot)
            {
                _nextShot = Age + 230;
                Fire(_shipX - 6); Fire(_shipX + 6);
            }
            for (int i = 0; i < MaxB; i++)
            {
                if (!_bon[i]) continue;
                _by[i] -= 7 * dt / 16;
                if (_by[i] < 28) _bon[i] = false;
            }

            // spawn waves
            int waveSize = 6 + _wave * 2;
            if (Age >= _nextSpawn && _spawned < waveSize)
            {
                for (int i = 0; i < MaxE; i++)
                {
                    if (_eon[i]) continue;
                    _eon[i] = true;
                    _etype[i] = FMath.Rand(_wave >= 3 ? 3 : 2);
                    _ehp[i] = _etype[i] == 2 ? 3 : 1;
                    _ebx[i] = FMath.Rand(30, 290);
                    _ex[i] = _ebx[i];
                    _ey[i] = 20 << 8;
                    _ephase[i] = Age;
                    _spawned++;
                    break;
                }
                _nextSpawn = Age + FMath.Max(250, 800 - _wave * 60);
            }
            bool any = false;
            for (int i = 0; i < MaxE; i++)
            {
                if (!_eon[i]) continue;
                any = true;
                long t = Age - _ephase[i];
                int sp = _etype[i] == 1 ? 40 : 26;
                _ey[i] += (sp + _wave * 3) * dt / 16 * 4;
                int amp = _etype[i] == 1 ? 50 : 30;
                _ex[i] = _ebx[i] + (FMath.Sin((int)(t / 4)) * amp >> 10);
                int ey = _ey[i] >> 8;
                if (ey > 250) { _eon[i] = false; continue; }
                if (FMath.Rand(1000) < 6 + _wave) EnemyFire(_ex[i], ey + 8);
                // hit by bullets
                for (int b = 0; b < MaxB; b++)
                {
                    if (!_bon[b]) continue;
                    if (FMath.Abs(_bx[b] - _ex[i]) < 12 && FMath.Abs(_by[b] - ey) < 10)
                    {
                        _bon[b] = false;
                        _ehp[i]--;
                        Burst(_ex[i], ey, 4, Theme.White, 25);
                        if (_ehp[i] <= 0)
                        {
                            _eon[i] = false;
                            Score += _etype[i] == 2 ? 50 : 10;
                            Burst(_ex[i], ey, 18, EnemyColor(_etype[i]), 55);
                        }
                        break;
                    }
                }
                // collide with ship
                if (_eon[i] && Age > _invulnUntil && FMath.Abs(_ex[i] - _shipX) < 16 && FMath.Abs(ey - ShipY) < 14)
                {
                    _eon[i] = false;
                    Hit();
                }
            }
            for (int i = 0; i < MaxEB; i++)
            {
                if (!_qon[i]) continue;
                _qy[i] += 4 * dt / 16;
                if (_qy[i] > 240) { _qon[i] = false; continue; }
                if (Age > _invulnUntil && FMath.Abs(_qx[i] - _shipX) < 10 && FMath.Abs(_qy[i] - ShipY) < 10)
                {
                    _qon[i] = false;
                    Hit();
                }
            }
            if (_spawned >= waveSize && !any)
            {
                _wave++;
                _spawned = 0;
                _nextSpawn = Age + 1500;
                Score += 100;
                App.Toast("WAVE " + _wave, Theme.Accent2);
            }
        }

        private void Hit()
        {
            _lives--;
            Burst(_shipX, ShipY, 30, Theme.Orange, 60);
            _invulnUntil = Age + 1800;
            if (_lives <= 0) EndGame("GAME OVER", Theme.Bad, true);
        }

        private void Fire(int x)
        {
            for (int i = 0; i < MaxB; i++)
            {
                if (_bon[i]) continue;
                _bon[i] = true; _bx[i] = x; _by[i] = ShipY - 12;
                return;
            }
        }

        private void EnemyFire(int x, int y)
        {
            for (int i = 0; i < MaxEB; i++)
            {
                if (_qon[i]) continue;
                _qon[i] = true; _qx[i] = x; _qy[i] = y;
                return;
            }
        }

        private static Color EnemyColor(int t) { return t == 0 ? Theme.Good : (t == 1 ? Theme.Orange : Theme.Accent3); }

        protected override string HeaderTitle { get { return "STAR DEF"; } }

        protected override string HeaderRight { get { return "SCORE " + Score + "  BEST " + Best; } }

        private static readonly Color SpaceA = Color.FromArgb(4, 0, 20), SpaceB = Color.FromArgb(20, 0, 40);
        private static readonly Color HullC = HullC;
        private static readonly Color[] EnemyDim = new Color[] { Theme.Dim(EnemyColor(0), 160), Theme.Dim(EnemyColor(1), 160), Theme.Dim(EnemyColor(2), 160) };

        protected override void DrawField(Gfx g)
        {
            g.VGradient(0, 0, Gfx.W, Gfx.H, SpaceA, SpaceB);
        }

        protected override void DrawDynamic(Gfx g)
        {
            for (int i = 0; i < Stars; i++)
            {
                Color c = _ss[i] == 3 ? Theme.White : (_ss[i] == 2 ? Theme.TextDim : Theme.TextFaint);
                g.Rect(_sx[i], _sy[i] >> 8, 1, _ss[i], c);
            }
            for (int i = 0; i < MaxB; i++) if (_bon[i]) { g.Rect(_bx[i] - 1, _by[i] - 5, 2, 8, Theme.Accent); g.Pixel(_bx[i], _by[i] - 6, Theme.White); }
            for (int i = 0; i < MaxEB; i++) if (_qon[i]) g.Ball(_qx[i], _qy[i], 3, Theme.Yellow, Theme.Red);
            for (int i = 0; i < MaxE; i++)
            {
                if (!_eon[i]) continue;
                int x = _ex[i], y = _ey[i] >> 8;
                Color c = EnemyColor(_etype[i]);
                if (_etype[i] == 0)
                {
                    g.Ellipse(x, y, 12, 6, c);
                    g.Ball(x, y - 4, 6, Theme.Accent, Theme.Blue);
                    int blink = (int)((Age / 150 + i) % 3);
                    for (int k = -1; k <= 1; k++) g.Circle(x + k * 7, y + 2, 1, k + 1 == blink ? Theme.Yellow : Theme.White);
                }
                else if (_etype[i] == 1)
                {
                    g.Triangle(x, y + 10, x - 11, y - 8, x + 11, y - 8, c);
                    g.Circle(x, y - 3, 3, Theme.Red);
                }
                else
                {
                    g.Round(x - 13, y - 8, 26, 16, 5, c);
                    g.Rect(x - 16, y - 3, 32, 4, EnemyDim[_etype[i]]);
                    g.Circle(x, y, 4, Theme.White);
                    for (int k = 0; k < _ehp[i]; k++) g.Rect(x - 6 + k * 5, y - 12, 4, 2, Theme.Good);
                }
            }
            // ship
            bool show = Age > _invulnUntil || (Age / 100) % 2 == 0;
            if (show && !(Over && _lives <= 0))
            {
                int x = _shipX, y = ShipY;
                int fl = (int)(Age / 50 % 3);
                g.Triangle(x - 4, y + 10, x + 4, y + 10, x, y + 16 + fl * 2, Theme.Orange);
                g.Triangle(x, y - 14, x - 14, y + 10, x + 14, y + 10, HullC);
                g.Triangle(x, y - 6, x - 6, y + 8, x + 6, y + 8, Theme.Accent2);
                g.Ball(x, y - 2, 3, Theme.White, Theme.Accent);
            }
            DrawParticles(g);
            for (int i = 0; i < _lives; i++) g.Triangle(310 - i * 14, 30, 304 - i * 14, 40, 316 - i * 14, 40, Theme.Accent);
            g.PText("WAVE " + _wave, 6, 32, 1, Theme.TextDim);
        }
    }
}
