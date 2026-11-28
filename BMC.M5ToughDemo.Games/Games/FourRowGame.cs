using System.Drawing;
using BMC.M5ToughDemo.Core;

namespace BMC.M5ToughDemo.Games
{
    /// <summary>Four-in-a-row with gravity drop animation and a tactical CPU.</summary>
    public class FourRowGame : GameBase
    {
        private const int C = 7, R = 6, CS = 28, BX = 8, BY = 42;
        private readonly int[] _b = new int[C * R];
        private int _turn;
        private long _cpuAt;
        // falling piece
        private bool _falling;
        private int _fCol, _fRow, _fPlayer;
        private int _fy, _fv; // fixed point 8 bit
        private int _bounces;
        private int _hoverCol = 3;
        private int[] _win;
        private long _winAt;
        private int _wins, _losses;

        public override string Title { get { return "FourRow"; } }

        protected override string Key { get { return "c4"; } }

        protected override Color Accent { get { return Theme.Red; } }

        protected override void Restart()
        {
            for (int i = 0; i < _b.Length; i++) _b[i] = 0;
            _turn = 1;
            _falling = false;
            _win = null;
            _cpuAt = 0;
            Score = _wins;
            InvalidateStatic();
        }

        private int DropRow(int[] b, int col)
        {
            for (int r = R - 1; r >= 0; r--) if (b[r * C + col] == 0) return r;
            return -1;
        }

        private bool CheckWin(int[] b, int p, int[] outCells)
        {
            int[] dr = new int[] { 0, 1, 1, 1 };
            int[] dc = new int[] { 1, 0, 1, -1 };
            for (int r = 0; r < R; r++)
                for (int c = 0; c < C; c++)
                    for (int d = 0; d < 4; d++)
                    {
                        int k;
                        for (k = 0; k < 4; k++)
                        {
                            int rr = r + dr[d] * k, cc = c + dc[d] * k;
                            if (rr < 0 || rr >= R || cc < 0 || cc >= C || b[rr * C + cc] != p) break;
                        }
                        if (k == 4)
                        {
                            if (outCells != null)
                                for (k = 0; k < 4; k++) outCells[k] = (r + dr[d] * k) * C + c + dc[d] * k;
                            return true;
                        }
                    }
            return false;
        }

        private int ScoreBoard(int[] b, int p)
        {
            int s = 0;
            int o = 3 - p;
            for (int r = 0; r < R; r++) if (b[r * C + 3] == p) s += 3;
            int[] dr = new int[] { 0, 1, 1, 1 };
            int[] dc = new int[] { 1, 0, 1, -1 };
            for (int r = 0; r < R; r++)
                for (int c = 0; c < C; c++)
                    for (int d = 0; d < 4; d++)
                    {
                        int er = r + dr[d] * 3, ec = c + dc[d] * 3;
                        if (er < 0 || er >= R || ec < 0 || ec >= C) continue;
                        int mine = 0, theirs = 0;
                        for (int k = 0; k < 4; k++)
                        {
                            int v = b[(r + dr[d] * k) * C + c + dc[d] * k];
                            if (v == p) mine++; else if (v == o) theirs++;
                        }
                        if (theirs == 0) s += mine == 3 ? 8 : (mine == 2 ? 2 : 0);
                        if (mine == 0) s -= theirs == 3 ? 10 : (theirs == 2 ? 2 : 0);
                    }
            return s;
        }

        private int CpuCol()
        {
            int[] b = _b;
            // win now
            for (int c = 0; c < C; c++)
            {
                int r = DropRow(b, c); if (r < 0) continue;
                b[r * C + c] = 2; bool w = CheckWin(b, 2, null); b[r * C + c] = 0;
                if (w) return c;
            }
            // block
            for (int c = 0; c < C; c++)
            {
                int r = DropRow(b, c); if (r < 0) continue;
                b[r * C + c] = 1; bool w = CheckWin(b, 1, null); b[r * C + c] = 0;
                if (w) return c;
            }
            int best = 3, bs = -100000;
            for (int c = 0; c < C; c++)
            {
                int r = DropRow(b, c); if (r < 0) continue;
                b[r * C + c] = 2;
                int s = ScoreBoard(b, 2);
                // avoid giving the opponent a win on top
                if (r > 0)
                {
                    b[(r - 1) * C + c] = 1;
                    if (CheckWin(b, 1, null)) s -= 500;
                    b[(r - 1) * C + c] = 0;
                }
                b[r * C + c] = 0;
                s += FMath.Rand(3) - (c > 3 ? c - 3 : 3 - c);
                if (s > bs) { bs = s; best = c; }
            }
            return best;
        }

        private void StartDrop(int col, int p)
        {
            int r = DropRow(_b, col);
            if (r < 0) return;
            _falling = true;
            _fCol = col; _fRow = r; _fPlayer = p;
            _fy = (BY - CS) << 8;
            _fv = 0;
            _bounces = 0;
        }

        public override void Update(int dt)
        {
            if (CommonUpdate()) return;

            if (_falling)
            {
                int target = (BY + _fRow * CS) << 8;
                _fv += 90 * dt;
                _fy += _fv * dt / 16;
                if (_fy >= target)
                {
                    _fy = target;
                    if (_bounces < 2 && _fv > 3000) { _fv = -_fv / 3; _bounces++; }
                    else
                    {
                        _falling = false;
                        _b[_fRow * C + _fCol] = _fPlayer;
                        InvalidateStatic();
                        int[] cells = new int[4];
                        if (CheckWin(_b, _fPlayer, cells))
                        {
                            _win = cells; _winAt = Age;
                            if (_fPlayer == 1) { _wins++; Score = _wins; EndGame("YOU WIN!", Theme.Good, true); }
                            else { _losses++; EndGame("CPU WINS", Theme.Bad, false); }
                            return;
                        }
                        bool full = true;
                        for (int c = 0; c < C; c++) if (DropRow(_b, c) >= 0) full = false;
                        if (full) { EndGame("DRAW", Theme.Warn, false); return; }
                        _turn = 3 - _turn;
                    }
                }
                return;
            }

            if (_turn == 2)
            {
                if (_cpuAt == 0) _cpuAt = Age + 500;
                if (Age >= _cpuAt) { _cpuAt = 0; StartDrop(CpuCol(), 2); }
                return;
            }

            if (Input.IsHeld && Input.X < BX + C * CS) _hoverCol = FMath.Clamp((Input.X - BX) / CS, 0, C - 1);
            if (Input.Released && Input.X < BX + C * CS + 4 && Input.Y > 30)
            {
                int col = FMath.Clamp((Input.X - BX) / CS, 0, C - 1);
                if (DropRow(_b, col) >= 0) StartDrop(col, 1);
            }
        }

        private static readonly Color P1a = Color.FromArgb(255, 120, 120), P1b = Color.FromArgb(170, 0, 20);
        private static readonly Color P2a = Color.FromArgb(255, 250, 150), P2b = Color.FromArgb(220, 150, 0);
        private static readonly Color BgC = Color.FromArgb(30, 10, 40);
        private static readonly Color FaceEdge = Color.FromArgb(90, 140, 255), FaceA = Color.FromArgb(50, 110, 240), FaceB = Color.FromArgb(20, 50, 170);
        private static readonly Color HoleC = Color.FromArgb(12, 8, 30);

        protected override string HeaderTitle { get { return "4 IN A ROW"; } }

        private void Disc(Gfx g, int cx, int cy, int p)
        {
            if (p == 1) g.Ball(cx, cy, 11, P1a, P1b);
            else g.Ball(cx, cy, 11, P2a, P2b);
        }

        protected override void DrawField(Gfx g)
        {
            g.VGradient(0, 0, Gfx.W, Gfx.H, BgC, Theme.BgBottom);
            g.Mark(BX - 4, BY - 2, C * CS + 8, R * CS + 8);
            g.B.DrawRectangle(FaceEdge, 1, BX - 4, BY - 2, C * CS + 8, R * CS + 8, 8, 8, FaceA, BX, BY, FaceB, BX, BY + R * CS, Gfx.Opaque);
            for (int r = 0; r < R; r++)
                for (int c = 0; c < C; c++)
                {
                    int cx = BX + c * CS + CS / 2, cy = BY + r * CS + CS / 2;
                    int v = _b[r * C + c];
                    if (v == 0) g.Circle(cx, cy, 11, HoleC);
                    else Disc(g, cx, cy, v);
                }
            Ui.Panel(g, 216, 40, 98, 168);
            Disc(g, 236, 64, 1); g.PText("YOU", 254, 56, 1, Theme.TextDim);
            Disc(g, 236, 100, 2); g.PText("CPU", 254, 92, 1, Theme.TextDim);
            g.PTextC("Drag & release", 265, 160, 1, Theme.TextFaint);
            g.PTextC("to drop disc", 265, 170, 1, Theme.TextFaint);
        }

        protected override void DrawDynamic(Gfx g)
        {
            if (_turn == 1 && !_falling && !Over)
            {
                int hx = BX + _hoverCol * CS + CS / 2;
                int bob = FMath.Sin((int)(Age / 2)) * 3 >> 10;
                Disc(g, hx, BY - 14 + bob, 1);
            }
            if (_falling) Disc(g, BX + _fCol * CS + CS / 2, (_fy >> 8) + CS / 2, _fPlayer);
            if (_win != null)
            {
                int pulse = 13 + (FMath.Sin((int)(Age / 2)) * 2 >> 10);
                for (int k = 0; k < 4; k++)
                {
                    int i = _win[k];
                    g.CircleFrame(BX + (i % C) * CS + CS / 2, BY + (i / C) * CS + CS / 2, pulse, Theme.White);
                }
            }
            g.PText(_wins.ToString(), 254, 66, 2, Theme.White);
            g.PText(_losses.ToString(), 254, 102, 2, Theme.White);
            g.PTextC(_turn == 1 ? "YOUR TURN" : "CPU...", 265, 134, 1, _turn == 1 ? Theme.Good : Theme.Warn);
        }
    }
}
