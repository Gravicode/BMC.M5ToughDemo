using System.Drawing;
using BMC.M5ToughDemo.Core;

namespace BMC.M5ToughDemo.Games
{
    /// <summary>Snake with interpolated smooth movement. Swipe, or tap left/right of / above/below the head.</summary>
    public class SnakeGame : GameBase
    {
        private const int GW = 20, GH = 12, CS = 16, OY = 30;
        private const int Max = GW * GH;
        private readonly int[] _x = new int[Max], _y = new int[Max];
        private readonly int[] _px = new int[Max], _py = new int[Max];
        private int _len;
        private int _dir, _nextDir; // 0 right 1 down 2 left 3 up
        private int _fx, _fy;
        private int _bx = -1, _by;
        private long _bonusUntil;
        private int _stepMs;
        private int _acc;
        private int _grow;
        private long _eatAt;

        public override string Title { get { return "Snake"; } }

        protected override string Key { get { return "snake"; } }

        protected override Color Accent { get { return Theme.Good; } }

        protected override void Restart()
        {
            _len = 4;
            for (int i = 0; i < _len; i++) { _x[i] = 6 - i; _y[i] = 6; _px[i] = _x[i] - 1; _py[i] = 6; }
            _dir = _nextDir = 0;
            _stepMs = 150;
            _acc = 0;
            _grow = 0;
            Score = 0;
            _bx = -1;
            PlaceFood();
            ClearParticles();
        }

        private bool OnSnake(int x, int y)
        {
            for (int i = 0; i < _len; i++) if (_x[i] == x && _y[i] == y) return true;
            return false;
        }

        private void PlaceFood()
        {
            for (int tries = 0; tries < 200; tries++)
            {
                int x = FMath.Rand(GW), y = FMath.Rand(GH);
                if (!OnSnake(x, y) && !(x == _bx && y == _by)) { _fx = x; _fy = y; return; }
            }
        }

        public override void Update(int dt)
        {
            UpdateParticles(dt);
            if (CommonUpdate()) return;

            // input
            int want = -1;
            if (Input.Swipe == Input.SwipeRight) want = 0;
            else if (Input.Swipe == Input.SwipeDown) want = 1;
            else if (Input.Swipe == Input.SwipeLeft) want = 2;
            else if (Input.Swipe == Input.SwipeUp) want = 3;
            else if (Input.Tapped && Input.StartY > OY)
            {
                int hx = _x[0] * CS + CS / 2, hy = OY + _y[0] * CS + CS / 2;
                int dx = Input.StartX - hx, dy = Input.StartY - hy;
                if (_dir == 0 || _dir == 2) want = dy > 0 ? 1 : 3;
                else want = dx > 0 ? 0 : 2;
            }
            if (want >= 0 && (want + 2) % 4 != _dir) _nextDir = want;

            _acc += dt;
            while (_acc >= _stepMs && !Over)
            {
                _acc -= _stepMs;
                Step();
            }
            if (_bx >= 0 && Age > _bonusUntil) _bx = -1;
        }

        private void Step()
        {
            _dir = _nextDir;
            int nx = _x[0] + (_dir == 0 ? 1 : (_dir == 2 ? -1 : 0));
            int ny = _y[0] + (_dir == 1 ? 1 : (_dir == 3 ? -1 : 0));
            if (nx < 0 || ny < 0 || nx >= GW || ny >= GH || OnSnakeBody(nx, ny))
            {
                Burst(_x[0] * CS + 8, OY + _y[0] * CS + 8, 30, Theme.Good, 60);
                EndGame("GAME OVER", Theme.Bad, true);
                return;
            }
            if (_grow > 0 && _len < Max)
            {
                _len++;
                _grow--;
                _x[_len - 1] = _x[_len - 2];
                _y[_len - 1] = _y[_len - 2];
            }
            for (int i = _len - 1; i > 0; i--)
            {
                _px[i] = _x[i]; _py[i] = _y[i];
                _x[i] = _x[i - 1]; _y[i] = _y[i - 1];
            }
            _px[0] = _x[0]; _py[0] = _y[0];
            _x[0] = nx; _y[0] = ny;

            if (nx == _fx && ny == _fy)
            {
                Score += 10;
                _grow += 2;
                _eatAt = Age;
                Burst(nx * CS + 8, OY + ny * CS + 8, 14, Theme.Red, 40);
                PlaceFood();
                if (_stepMs > 70) _stepMs -= 4;
                if (_bx < 0 && FMath.Rand(4) == 0)
                {
                    _bx = FMath.Rand(GW); _by = FMath.Rand(GH);
                    if (OnSnake(_bx, _by)) _bx = -1;
                    _bonusUntil = Age + 5000;
                }
            }
            if (_bx >= 0 && nx == _bx && ny == _by)
            {
                Score += 50;
                _grow += 3;
                Burst(nx * CS + 8, OY + ny * CS + 8, 24, Theme.Gold, 60);
                _bx = -1;
            }
        }

        private bool OnSnakeBody(int x, int y)
        {
            for (int i = 0; i < _len - 1; i++) if (_x[i] == x && _y[i] == y) return true;
            return false;
        }

        protected override string HeaderTitle { get { return "SNAKE"; } }

        protected override string HeaderRight { get { return "SCORE " + Score + "  BEST " + Best; } }

        private static readonly Color FieldA = Color.FromArgb(6, 30, 16), FieldB = Color.FromArgb(2, 12, 6);
        private static readonly Color GridC = Color.FromArgb(14, 46, 26);
        private static readonly Color FoodA = Color.FromArgb(255, 120, 120), FoodB = Color.FromArgb(160, 0, 0);
        private Color[] _segCol = new Color[0];

        protected override void DrawField(Gfx g)
        {
            g.VGradient(0, OY, Gfx.W, GH * CS, FieldA, FieldB);
            for (int x = 0; x <= GW; x += 2) g.VLine(x * CS, OY, GH * CS, GridC);
            for (int y = 0; y <= GH; y += 2) g.HLine(0, OY + y * CS, Gfx.W, GridC);
            g.Rect(0, OY + GH * CS, Gfx.W, Gfx.H - OY - GH * CS, Theme.BgBottom);
            g.PText("Swipe or tap beside the head", 6, 226, 1, Theme.TextFaint);
        }

        protected override void DrawDynamic(Gfx g)
        {
            // food
            int pulse = FMath.Sin((int)(Age / 2)) * 2 >> 10;
            g.Ball(_fx * CS + 8, OY + _fy * CS + 9, 6 + pulse, FoodA, FoodB);
            g.Rect(_fx * CS + 8, OY + _fy * CS + 1, 2, 4, Theme.Good);
            if (_bx >= 0 && ((_bonusUntil - Age) > 1500 || (Age / 120) % 2 == 0))
            {
                int bx = _bx * CS + 8, by = OY + _by * CS + 8;
                g.CircleA(bx, by, 10, Theme.Gold, 70);
                g.Ball(bx, by, 6, Theme.Yellow, Theme.Orange);
            }

            // segment colours only change with the length
            if (_segCol.Length != _len)
            {
                _segCol = new Color[_len];
                for (int i = 0; i < _len; i++)
                    _segCol[i] = Theme.Dim(Theme.Mix(Theme.Good, Theme.Accent, (i * 20) & 255), 256 - i * 120 / FMath.Max(1, _len));
            }

            // snake (interpolated)
            int t = FMath.Clamp(_acc * 1024 / _stepMs, 0, 1024);
            if (Over) t = 1024;
            for (int i = _len - 1; i >= 0; i--)
            {
                int sx = FMath.Lerp(_px[i] * CS, _x[i] * CS, t);
                int sy = FMath.Lerp(_py[i] * CS, _y[i] * CS, t);
                int inset = i == 0 ? 0 : 1;
                g.Round(sx + inset, OY + sy + inset, CS - inset * 2, CS - inset * 2, 5, _segCol[i]);
                if (i == 0)
                {
                    int ex = _dir == 0 ? 10 : 4, ey = _dir == 1 ? 10 : 4;
                    int ex2 = _dir == 0 || _dir == 2 ? ex : 11, ey2 = _dir == 0 || _dir == 2 ? 11 : ey;
                    g.Circle(sx + ex, OY + sy + ey, 2, Theme.White);
                    g.Circle(sx + ex2, OY + sy + ey2, 2, Theme.White);
                    g.Pixel(sx + ex, OY + sy + ey, Theme.Black);
                    g.Pixel(sx + ex2, OY + sy + ey2, Theme.Black);
                    if (Age - _eatAt < 200) g.CircleFrame(sx + 8, OY + sy + 8, 10, Theme.Yellow);
                }
            }
            DrawParticles(g);
        }
    }
}
