using System.Drawing;
using BMC.M5ToughDemo.Core;

namespace BMC.M5ToughDemo.Games
{
    /// <summary>Tic-tac-toe vs minimax CPU (alpha-beta) or 2 players.</summary>
    public class TicTacToeGame : GameBase
    {
        private const int BX = 14, BY = 34, CS = 60;
        private readonly int[] _b = new int[9];
        private readonly long[] _placed = new long[9];
        private int _turn;          // 1 = X (player), 2 = O
        private bool _vsCpu = true;
        private bool _hard = true;
        private long _cpuAt;
        private int _winA = -1, _winB = -1;
        private long _winAt;
        private int _xWins, _oWins, _draws;
        private static readonly int[] Lines = new int[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 0, 3, 6, 1, 4, 7, 2, 5, 8, 0, 4, 8, 2, 4, 6 };

        public override string Title { get { return "TicTacToe"; } }

        protected override string Key { get { return "ttt"; } }

        protected override Color Accent { get { return Theme.Accent; } }

        protected override void Restart()
        {
            for (int i = 0; i < 9; i++) { _b[i] = 0; _placed[i] = 0; }
            _turn = 1;
            _winA = _winB = -1;
            _cpuAt = 0;
            Score = _xWins;
            InvalidateStatic();
        }

        public override void Update(int dt)
        {
            if (CommonUpdate()) return;

            if (Input.TapIn(206, 150, 108, 26)) { _vsCpu = !_vsCpu; _xWins = _oWins = _draws = 0; Restart(); InvalidateStatic(); return; }
            if (Input.TapIn(206, 182, 108, 26)) { _hard = !_hard; InvalidateStatic(); return; }

            if (_turn == 2 && _vsCpu)
            {
                if (_cpuAt == 0) _cpuAt = Age + 450;
                if (Age >= _cpuAt)
                {
                    int m = CpuMove();
                    if (m >= 0) Place(m);
                    _cpuAt = 0;
                }
                return;
            }

            if (Input.Tapped && Input.In(Input.StartX, Input.StartY, BX, BY, CS * 3, CS * 3))
            {
                int c = (Input.StartX - BX) / CS + (Input.StartY - BY) / CS * 3;
                if (c >= 0 && c < 9 && _b[c] == 0) Place(c);
            }
        }

        private void Place(int c)
        {
            _b[c] = _turn;
            _placed[c] = Age;
            int w = Winner(_b);
            if (w > 0)
            {
                FindWinLine();
                _winAt = Age;
                if (w == 1) { _xWins++; Score = _xWins; EndGame(_vsCpu ? "YOU WIN!" : "X WINS!", Theme.Good, _vsCpu); }
                else { _oWins++; EndGame(_vsCpu ? "CPU WINS" : "O WINS!", Theme.Bad, false); }
                return;
            }
            if (Full(_b)) { _draws++; EndGame("DRAW", Theme.Warn, false); return; }
            _turn = 3 - _turn;
        }

        private void FindWinLine()
        {
            for (int i = 0; i < Lines.Length; i += 3)
            {
                int a = Lines[i], b = Lines[i + 1], c = Lines[i + 2];
                if (_b[a] != 0 && _b[a] == _b[b] && _b[a] == _b[c]) { _winA = a; _winB = c; return; }
            }
        }

        private static int Winner(int[] b)
        {
            for (int i = 0; i < Lines.Length; i += 3)
            {
                int a = b[Lines[i]];
                if (a != 0 && a == b[Lines[i + 1]] && a == b[Lines[i + 2]]) return a;
            }
            return 0;
        }

        private static bool Full(int[] b)
        {
            for (int i = 0; i < 9; i++) if (b[i] == 0) return false;
            return true;
        }

        private int CpuMove()
        {
            int empty = 0;
            for (int i = 0; i < 9; i++) if (_b[i] == 0) empty++;
            if (empty == 0) return -1;
            if (!_hard && FMath.Rand(100) < 40)
            {
                int k = FMath.Rand(empty);
                for (int i = 0; i < 9; i++) if (_b[i] == 0 && k-- == 0) return i;
            }
            if (empty >= 8 && _b[4] == 0) return 4;
            int best = -1, bestScore = -1000;
            for (int i = 0; i < 9; i++)
            {
                if (_b[i] != 0) continue;
                _b[i] = 2;
                int s = -Negamax(1, -1000, 1000, 1);
                _b[i] = 0;
                if (s > bestScore) { bestScore = s; best = i; }
            }
            return best;
        }

        private int Negamax(int player, int alpha, int beta, int depth)
        {
            int w = Winner(_b);
            if (w != 0) return w == player ? 10 - depth : depth - 10;
            if (Full(_b)) return 0;
            int best = -1000;
            for (int i = 0; i < 9; i++)
            {
                if (_b[i] != 0) continue;
                _b[i] = player;
                int s = -Negamax(3 - player, -beta, -alpha, depth + 1);
                _b[i] = 0;
                if (s > best) best = s;
                if (s > alpha) alpha = s;
                if (alpha >= beta) break;
            }
            return best;
        }

        protected override string HeaderTitle { get { return "TIC TAC TOE"; } }

        private static readonly Color BgTopC = Color.FromArgb(10, 20, 50);
        private const int MarkMs = 300;

        protected override void DrawField(Gfx g)
        {
            g.VGradient(0, 0, Gfx.W, Gfx.H, BgTopC, Theme.BgBottom);
            g.RoundA(BX - 6, BY - 6, CS * 3 + 12, CS * 3 + 12, 12, Theme.Panel, 220);
            for (int k = 1; k < 3; k++)
            {
                g.Round(BX + k * CS - 2, BY + 4, 4, CS * 3 - 8, 2, Theme.PanelEdge);
                g.Round(BX + 4, BY + k * CS - 2, CS * 3 - 8, 4, 2, Theme.PanelEdge);
            }
            // settled marks live in the static layer
            for (int i = 0; i < 9; i++)
                if (_b[i] != 0 && Age - _placed[i] >= MarkMs) DrawMark(g, i, 1024);

            Ui.Panel(g, 206, 34, 108, 110);
            g.PText("TURN", 214, 42, 1, Theme.TextDim);
            Ui.SmallButton(g, 206, 150, 108, 26, _vsCpu ? "VS CPU" : "2 PLAYERS", Theme.Accent, false);
            Ui.SmallButton(g, 206, 182, 108, 26, _hard ? "CPU: HARD" : "CPU: EASY", Theme.Warn, false);
        }

        private void DrawMark(Gfx g, int i, int t)
        {
            int cx = BX + (i % 3) * CS + CS / 2, cy = BY + (i / 3) * CS + CS / 2;
            if (_b[i] == 1)
            {
                int r = 18;
                int t1 = FMath.Clamp(t * 2, 0, 1024), t2 = FMath.Clamp(t * 2 - 1024, 0, 1024);
                g.ThickLine(cx - r, cy - r, cx - r + (2 * r * t1 >> 10), cy - r + (2 * r * t1 >> 10), Theme.Accent, 5);
                if (t2 > 0) g.ThickLine(cx + r, cy - r, cx + r - (2 * r * t2 >> 10), cy - r + (2 * r * t2 >> 10), Theme.Accent, 5);
            }
            else
            {
                g.ArcThick(cx, cy, 13, 20, 768, 768 + (1023 * t >> 10), 36 * t / 1024 + 1, Theme.Accent2);
            }
        }

        protected override void DrawDynamic(Gfx g)
        {
            // bake marks once their animation finished
            bool animating = false;
            for (int i = 0; i < 9; i++) if (_b[i] != 0 && Age - _placed[i] < MarkMs) animating = true;
            BakeWhenSettled(animating);

            if (Input.IsHeld && Input.In(Input.X, Input.Y, BX, BY, CS * 3, CS * 3) && !Over)
            {
                int c = (Input.X - BX) / CS + (Input.Y - BY) / CS * 3;
                if (c >= 0 && c < 9 && _b[c] == 0) g.RoundA(BX + (c % 3) * CS + 4, BY + (c / 3) * CS + 4, CS - 8, CS - 8, 8, Theme.White, 40);
            }
            for (int i = 0; i < 9; i++)
            {
                if (_b[i] == 0) continue;
                long age = Age - _placed[i];
                if (age < MarkMs) DrawMark(g, i, (int)(age * 1024 / MarkMs));
            }
            if (_winA >= 0)
            {
                int t = FMath.Clamp((int)((Age - _winAt) * 1024 / 350), 0, 1024);
                int x0 = BX + (_winA % 3) * CS + CS / 2, y0 = BY + (_winA / 3) * CS + CS / 2;
                int x1 = BX + (_winB % 3) * CS + CS / 2, y1 = BY + (_winB / 3) * CS + CS / 2;
                g.ThickLine(x0, y0, x0 + ((x1 - x0) * t >> 10), y0 + ((y1 - y0) * t >> 10), Theme.Gold, 6);
            }

            Color tc = _turn == 1 ? Theme.Accent : Theme.Accent2;
            g.PText(_turn == 1 ? "X" : "O", 214, 54, 3, tc);
            if (_vsCpu && _turn == 2 && !Over) g.PText(((Age / 300) % 3) == 0 ? "thinking." : (((Age / 300) % 3) == 1 ? "thinking.." : "thinking..."), 240, 62, 1, Theme.TextDim);
            g.PText("X  " + _xWins, 214, 86, 2, Theme.Accent);
            g.PText("O  " + _oWins, 214, 104, 2, Theme.Accent2);
            g.PText("DRAW " + _draws, 214, 126, 1, Theme.TextDim);
            Ui.SmallButtonHeld(g, 206, 150, 108, 26, _vsCpu ? "VS CPU" : "2 PLAYERS", Theme.Accent);
            Ui.SmallButtonHeld(g, 206, 182, 108, 26, _hard ? "CPU: HARD" : "CPU: EASY", Theme.Warn);
        }
    }
}
