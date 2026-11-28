using System.Drawing;
using BMC.M5ToughDemo.Core;

namespace BMC.M5ToughDemo.Games
{
    /// <summary>Reversi (Othello rules) vs positional CPU with animated disc flips.</summary>
    public class ReversiGame : GameBase
    {
        private const int BX = 8, BY = 32, CS = 25;
        private readonly int[] _b = new int[64];
        private readonly long[] _flipAt = new long[64];
        private int _turn;   // 1 = player (black), 2 = cpu (white)
        private long _cpuAt;
        private string _msg = "";
        private long _msgAt;
        private int _last = -1;

        private static readonly int[] W = new int[]
        {
            100,-20, 10,  5,  5, 10,-20,100,
            -20,-50, -2, -2, -2, -2,-50,-20,
             10, -2,  1,  1,  1,  1, -2, 10,
              5, -2,  1,  0,  0,  1, -2,  5,
              5, -2,  1,  0,  0,  1, -2,  5,
             10, -2,  1,  1,  1,  1, -2, 10,
            -20,-50, -2, -2, -2, -2,-50,-20,
            100,-20, 10,  5,  5, 10,-20,100,
        };
        private static readonly int[] DX = new int[] { -1, 0, 1, -1, 1, -1, 0, 1 };
        private static readonly int[] DY = new int[] { -1, -1, -1, 0, 0, 1, 1, 1 };

        public override string Title { get { return "Reversi"; } }

        protected override string Key { get { return "rev"; } }

        protected override Color Accent { get { return Theme.Green; } }

        protected override void Restart()
        {
            for (int i = 0; i < 64; i++) { _b[i] = 0; _flipAt[i] = -10000; }
            _b[27] = 2; _b[28] = 1; _b[35] = 1; _b[36] = 2;
            _turn = 1;
            _cpuAt = 0;
            _last = -1;
            Score = 2;
            InvalidateStatic();
        }

        private int Flips(int[] b, int pos, int p, bool apply)
        {
            if (b[pos] != 0) return 0;
            int x0 = pos % 8, y0 = pos / 8, total = 0;
            int o = 3 - p;
            for (int d = 0; d < 8; d++)
            {
                int x = x0 + DX[d], y = y0 + DY[d], n = 0;
                while (x >= 0 && x < 8 && y >= 0 && y < 8 && b[y * 8 + x] == o) { x += DX[d]; y += DY[d]; n++; }
                if (n > 0 && x >= 0 && x < 8 && y >= 0 && y < 8 && b[y * 8 + x] == p)
                {
                    total += n;
                    if (apply)
                    {
                        int fx = x0 + DX[d], fy = y0 + DY[d];
                        for (int k = 0; k < n; k++)
                        {
                            int fi = fy * 8 + fx;
                            b[fi] = p;
                            _flipAt[fi] = Age + k * 60;
                            fx += DX[d]; fy += DY[d];
                        }
                    }
                }
            }
            if (apply && total > 0) { b[pos] = p; _flipAt[pos] = Age - 400; _last = pos; }
            return total;
        }

        private bool HasMove(int p)
        {
            for (int i = 0; i < 64; i++) if (Flips(_b, i, p, false) > 0) return true;
            return false;
        }

        private int Count(int p)
        {
            int n = 0;
            for (int i = 0; i < 64; i++) if (_b[i] == p) n++;
            return n;
        }

        private void NextTurn()
        {
            int nt = 3 - _turn;
            if (HasMove(nt)) { _turn = nt; return; }
            if (HasMove(_turn))
            {
                _msg = nt == 1 ? "YOU PASS" : "CPU PASSES";
                _msgAt = Age;
                return;
            }
            // game over
            int me = Count(1), cpu = Count(2);
            Score = me;
            if (me > cpu) EndGame("YOU WIN!", Theme.Good, true);
            else if (me < cpu) EndGame("CPU WINS", Theme.Bad, false);
            else EndGame("DRAW", Theme.Warn, false);
        }

        public override void Update(int dt)
        {
            if (CommonUpdate()) return;
            Score = Count(1);
            if (_turn == 2)
            {
                if (_cpuAt == 0) _cpuAt = Age + 600;
                if (Age >= _cpuAt)
                {
                    _cpuAt = 0;
                    int best = -1, bs = -100000;
                    for (int i = 0; i < 64; i++)
                    {
                        int f = Flips(_b, i, 2, false);
                        if (f == 0) continue;
                        int s = W[i] * 10 + f * 3 + FMath.Rand(4);
                        if (s > bs) { bs = s; best = i; }
                    }
                    if (best >= 0) Flips(_b, best, 2, true);
                    NextTurn();
                }
                return;
            }
            if (Input.Tapped && Input.In(Input.StartX, Input.StartY, BX, BY, CS * 8, CS * 8))
            {
                int c = (Input.StartX - BX) / CS + (Input.StartY - BY) / CS * 8;
                if (c >= 0 && c < 64 && Flips(_b, c, 1, true) > 0) NextTurn();
            }
        }

        protected override string HeaderTitle { get { return "REVERSI"; } }

        private static readonly Color BgC = Color.FromArgb(10, 30, 20);
        private static readonly Color WoodC = Color.FromArgb(60, 40, 20);
        private static readonly Color FeltA = Color.FromArgb(20, 130, 60);
        private static readonly Color FeltB = Color.FromArgb(8, 80, 36);
        private static readonly Color GridC = Color.FromArgb(5, 60, 25);
        private static readonly Color ShadowC = Color.FromArgb(5, 40, 15);
        private static readonly Color BlackHi = Color.FromArgb(90, 90, 100);
        private static readonly Color WhiteLo = Color.FromArgb(170, 170, 180);
        private const int FlipMs = 300;
        private int _bakedTurn = -1;
        private readonly int[] _baked = new int[64];

        private bool Animating(int i)
        {
            int t = (int)(Age - _flipAt[i]);
            return t < FlipMs;
        }

        protected override void DrawField(Gfx g)
        {
            g.VGradient(0, 0, Gfx.W, Gfx.H, BgC, Theme.BgBottom);
            g.Round(BX - 4, BY - 4, CS * 8 + 8, CS * 8 + 8, 6, WoodC);
            g.VGradient(BX, BY, CS * 8, CS * 8, FeltA, FeltB);
            for (int k = 1; k < 8; k++)
            {
                g.VLine(BX + k * CS, BY, CS * 8, GridC);
                g.HLine(BX, BY + k * CS, CS * 8, GridC);
            }
            _bakedTurn = _turn;
            for (int i = 0; i < 64; i++)
            {
                _baked[i] = Animating(i) ? -1 : _b[i];
                int cx = BX + (i % 8) * CS + CS / 2, cy = BY + (i / 8) * CS + CS / 2;
                if (_b[i] == 0)
                {
                    if (_turn == 1 && !Over && Flips(_b, i, 1, false) > 0) g.CircleA(cx, cy, 5, Theme.White, 60);
                    continue;
                }
                if (!Animating(i)) DrawDisc(g, i, 10, _b[i] == 1);
            }

            Ui.Panel(g, 216, 34, 98, 176);
            g.Ball(236, 56, 10, BlackHi, Theme.Black);
            g.PText("YOU", 252, 48, 1, Theme.TextDim);
            g.Ball(236, 92, 10, Theme.White, WhiteLo);
            g.PText("CPU", 252, 84, 1, Theme.TextDim);
            g.PTextC("Tap glowing", 265, 184, 1, Theme.TextFaint);
            g.PTextC("dots to play", 265, 194, 1, Theme.TextFaint);
        }

        private void DrawDisc(Gfx g, int i, int rx, bool black)
        {
            int cx = BX + (i % 8) * CS + CS / 2, cy = BY + (i / 8) * CS + CS / 2;
            g.Ellipse(cx + 1, cy + 2, rx, 10, ShadowC);
            if (black) { g.Mark(cx - rx, cy - 10, rx * 2 + 1, 21); g.B.DrawEllipse(Theme.Black, 1, cx, cy, rx, 10, BlackHi, cx - 6, cy - 6, Theme.Black, cx + 6, cy + 6, Gfx.Opaque); }
            else { g.Mark(cx - rx, cy - 10, rx * 2 + 1, 21); g.B.DrawEllipse(Theme.Gray, 1, cx, cy, rx, 10, Theme.White, cx - 6, cy - 6, WhiteLo, cx + 6, cy + 6, Gfx.Opaque); }
            if (i == _last) g.Circle(cx, cy, 2, Theme.Red);
        }

        protected override void DrawDynamic(Gfx g)
        {
            bool anim = false, changed = false;
            for (int i = 0; i < 64; i++)
            {
                if (_b[i] == 0) continue;
                if (!Animating(i))
                {
                    if (_baked[i] != _b[i])
                    {
                        changed = true;
                        int px = BX + (i % 8) * CS + CS / 2, py = BY + (i / 8) * CS + CS / 2;
                        g.AnchoredVGradient(px - 11, py - 11, 23, 24, FeltA, BY, FeltB, BY + CS * 8);
                        DrawDisc(g, i, 10, _b[i] == 1);
                    }
                    continue;
                }
                anim = true;
                int t = (int)(Age - _flipAt[i]);
                int cx = BX + (i % 8) * CS + CS / 2, cy = BY + (i / 8) * CS + CS / 2;
                int rx = 10;
                bool black = _b[i] == 1;
                if (t >= 0)
                {
                    int ph = t * 512 / FlipMs; // 0..512 => half turn
                    int c = FMath.Cos(ph);
                    rx = FMath.Max(1, FMath.Abs(c) * 10 >> 10);
                    if (ph < 256) black = !black; // first half shows old colour
                }
                else black = !black;
                // cover the baked disc underneath with felt while it turns
                g.AnchoredVGradient(cx - 11, cy - 11, 23, 24, FeltA, BY, FeltB, BY + CS * 8);
                DrawDisc(g, i, rx, black);
            }
            BakeWhenSettled(anim);
            if (!anim && (changed || _bakedTurn != _turn)) InvalidateStatic();

            g.PText(Count(1).ToString(), 252, 58, 2, Theme.White);
            g.PText(Count(2).ToString(), 252, 94, 2, Theme.White);
            int me = Count(1), all = me + Count(2);
            Ui.Bar(g, 224, 118, 82, 8, all > 0 ? me * 1024 / all : 512, Theme.Good);
            g.PTextC(_turn == 1 ? "YOUR TURN" : "CPU...", 265, 140, 1, _turn == 1 ? Theme.Good : Theme.Warn);
            if (_msg.Length > 0 && Age - _msgAt < 1800) g.PTextC(_msg, 265, 160, 1, Theme.Gold);
        }
    }
}
