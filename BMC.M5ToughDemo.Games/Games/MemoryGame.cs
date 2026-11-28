using System.Drawing;
using BMC.M5ToughDemo.Core;

namespace BMC.M5ToughDemo.Games
{
    /// <summary>Memory match with 3D-ish card flips.</summary>
    public class MemoryGame : GameBase
    {
        private const int N = 16, CW = 44, CH = 42, BX = 10, BY = 34, GAP = 4;
        private readonly int[] _sym = new int[N];
        private readonly bool[] _up = new bool[N];
        private readonly bool[] _done = new bool[N];
        private readonly long[] _flipAt = new long[N];
        private int _first, _second;
        private long _hideAt;
        private int _moves, _pairs;
        private long _startAt;
        private long _endTime;

        private static readonly Color[] SymCol = new Color[]
        {
            Theme.Red, Theme.Gold, Theme.Good, Theme.Accent, Theme.Accent2, Theme.Orange, Theme.Accent3, Theme.White
        };

        public override string Title { get { return "Memory"; } }

        protected override string Key { get { return "mem"; } }

        protected override Color Accent { get { return Theme.Accent3; } }

        protected override void Restart()
        {
            for (int i = 0; i < N; i++) { _sym[i] = i / 2; _up[i] = false; _done[i] = false; _flipAt[i] = -1000; }
            for (int i = N - 1; i > 0; i--)
            {
                int j = FMath.Rand(i + 1);
                int t = _sym[i]; _sym[i] = _sym[j]; _sym[j] = t;
            }
            _first = _second = -1;
            _moves = _pairs = 0;
            _startAt = Age;
            _endTime = 0;
            Score = 0;
            ClearParticles();
            InvalidateStatic();
        }

        private void CardRect(int i, out int x, out int y)
        {
            x = BX + (i % 4) * (CW + GAP);
            y = BY + (i / 4) * (CH + GAP);
        }

        public override void Update(int dt)
        {
            UpdateParticles(dt);
            if (CommonUpdate()) return;

            if (_second >= 0 && Age >= _hideAt)
            {
                if (_sym[_first] == _sym[_second])
                {
                    _done[_first] = _done[_second] = true;
                    InvalidateStatic();
                    _pairs++;
                    int x, y;
                    CardRect(_first, out x, out y); Burst(x + CW / 2, y + CH / 2, 12, SymCol[_sym[_first]], 40);
                    CardRect(_second, out x, out y); Burst(x + CW / 2, y + CH / 2, 12, SymCol[_sym[_first]], 40);
                    if (_pairs == N / 2)
                    {
                        _endTime = Age - _startAt;
                        int secs = (int)(_endTime / 1000);
                        Score = FMath.Max(10, 1000 - (_moves - 8) * 25 - secs * 4);
                        EndGame("CLEARED!", Theme.Good, true);
                    }
                }
                else
                {
                    _up[_first] = _up[_second] = false;
                    _flipAt[_first] = _flipAt[_second] = Age;
                }
                _first = _second = -1;
            }

            if (Input.Tapped && _second < 0)
            {
                for (int i = 0; i < N; i++)
                {
                    int x, y;
                    CardRect(i, out x, out y);
                    if (!Input.In(Input.StartX, Input.StartY, x, y, CW, CH)) continue;
                    if (_up[i] || _done[i]) break;
                    _up[i] = true;
                    _flipAt[i] = Age;
                    if (_first < 0) _first = i;
                    else
                    {
                        _second = i;
                        _moves++;
                        _hideAt = Age + (_sym[_first] == _sym[i] ? 350 : 850);
                    }
                    break;
                }
            }
        }

        private void DrawSymbol(Gfx g, int s, int cx, int cy, int sc)
        {
            Color c = SymCol[s];
            int r = 12 * sc >> 10;
            if (r < 2) return;
            switch (s)
            {
                case 0: // heart
                    g.Circle(cx - r / 2, cy - r / 4, r / 2 + 1, c);
                    g.Circle(cx + r / 2, cy - r / 4, r / 2 + 1, c);
                    g.Triangle(cx - r - 1, cy - r / 6, cx + r + 1, cy - r / 6, cx, cy + r, c);
                    break;
                case 1: // star
                    for (int k = 0; k < 5; k++)
                    {
                        int a = 768 + k * 205;
                        g.Triangle(cx, cy, cx + (FMath.Cos(a) * r >> 10), cy + (FMath.Sin(a) * r >> 10), cx + (FMath.Cos(a + 410) * r / 3 >> 10), cy + (FMath.Sin(a + 410) * r / 3 >> 10), c);
                        g.Triangle(cx, cy, cx + (FMath.Cos(a) * r >> 10), cy + (FMath.Sin(a) * r >> 10), cx + (FMath.Cos(a - 410) * r / 3 >> 10), cy + (FMath.Sin(a - 410) * r / 3 >> 10), c);
                    }
                    break;
                case 2: g.Triangle(cx, cy - r, cx - r, cy + r, cx + r, cy + r, c); break;
                case 3: g.Round(cx - r, cy - r, r * 2, r * 2, 3, c); break;
                case 4: g.Ball(cx, cy, r, Theme.White, c); break;
                case 5: // diamond
                    g.Triangle(cx, cy - r, cx - r, cy, cx + r, cy, c);
                    g.Triangle(cx, cy + r, cx - r, cy, cx + r, cy, c);
                    break;
                case 6: // ring
                    g.Circle(cx, cy, r, c); g.Circle(cx, cy, r / 2, Theme.White);
                    break;
                default: // cross
                    g.Rect(cx - r, cy - r / 3, r * 2, r * 2 / 3, c);
                    g.Rect(cx - r / 3, cy - r, r * 2 / 3, r * 2, c);
                    break;
            }
        }

        protected override string HeaderTitle { get { return "MEMORY"; } }

        private static readonly Color BgC = Color.FromArgb(30, 15, 60);
        private static readonly Color FaceLo = Color.FromArgb(200, 200, 220);
        private static readonly Color BackHi = Color.FromArgb(120, 70, 220);
        private static readonly Color BackLo = Color.FromArgb(50, 20, 110);
        private static readonly Color QCol = Color.FromArgb(200, 170, 255);
        private const int FlipMs = 260;

        private bool Flipping(int i) { long a = Age - _flipAt[i]; return a >= 0 && a < FlipMs; }

        private void DrawCard(Gfx g, int i)
        {
            int x, y;
            CardRect(i, out x, out y);
            int t = FMath.Clamp((int)((Age - _flipAt[i]) * 1024 / FlipMs), 0, 1024);
            // width follows |cos| of a half turn; face switches at the middle
            int ph = t * 512 >> 10;
            int w = FMath.Max(2, FMath.Abs(FMath.Cos(ph)) * CW >> 10);
            bool showFace = _up[i] || _done[i];
            if (t < 512) showFace = !showFace;
            int cx = x + CW / 2;
            int lift = (t > 0 && t < 1024) ? (FMath.Sin(ph) * 4 >> 10) : 0;
            g.RoundA(cx - w / 2 + 2, y + 3, w, CH, 6, Theme.Black, 110);
            g.Mark(cx - w / 2, y - lift, w, CH);
            if (showFace)
            {
                g.B.DrawRectangle(_done[i] ? Theme.Gold : Theme.White, 1, cx - w / 2, y - lift, w, CH, 6, 6, Theme.White, x, y, FaceLo, x, y + CH, Gfx.Opaque);
                DrawSymbol(g, _sym[i], cx, y + CH / 2 - lift, w * 1024 / CW);
            }
            else
            {
                g.B.DrawRectangle(Theme.Accent3, 1, cx - w / 2, y - lift, w, CH, 6, 6, BackHi, x, y, BackLo, x, y + CH, Gfx.Opaque);
                if (w > 20) g.PTextC("?", cx, y + CH / 2 - 7 - lift, 2, QCol);
            }
        }

        protected override void DrawField(Gfx g)
        {
            g.VGradient(0, 0, Gfx.W, Gfx.H, BgC, Theme.BgBottom);
            for (int i = 0; i < N; i++) if (!Flipping(i)) DrawCard(g, i);
            Ui.Panel(g, 206, 34, 108, 176);
            g.PText("TIME", 214, 42, 1, Theme.TextDim);
            g.PText("MOVES", 214, 80, 1, Theme.TextDim);
            g.PText("PAIRS", 214, 118, 1, Theme.TextDim);
            g.PText("Find all pairs!", 214, 180, 1, Theme.TextFaint);
        }

        protected override void DrawDynamic(Gfx g)
        {
            bool anim = false;
            for (int i = 0; i < N; i++)
            {
                if (!Flipping(i)) continue;
                anim = true;
                int x, y;
                CardRect(i, out x, out y);
                // erase the baked card with the exact background band, then draw the turning card
                g.AnchoredVGradient(x, y - 4, CW + 3, CH + 8, BgC, 0, Theme.BgBottom, Gfx.H);
                DrawCard(g, i);
            }
            BakeWhenSettled(anim);
            DrawParticles(g);

            long el = _endTime > 0 ? _endTime : (Age - _startAt);
            g.PText((el / 60000) + ":" + Net.TextUtil.Pad2((int)(el / 1000 % 60)), 214, 54, 2, Theme.White);
            g.PText(_moves.ToString(), 214, 92, 2, Theme.White);
            g.PText(_pairs + "/8", 214, 130, 2, Theme.Good);
            Ui.Bar(g, 214, 156, 92, 8, _pairs * 1024 / 8, Theme.Accent3);
        }
    }
}
