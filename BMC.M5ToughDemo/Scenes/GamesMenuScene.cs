using System.Drawing;
using BMC.M5ToughDemo.Core;
using BMC.M5ToughDemo.Games;

namespace BMC.M5ToughDemo.Scenes
{
    /// <summary>
    /// Game launcher: 2 rows (board games / arcade games) of animated cards.
    /// </summary>
    public class GamesMenuScene : Scene
    {
        private static readonly string[] Names = new string[] { "TIC TAC", "REVERSI", "4 IN ROW", "MEMORY", "SNAKE", "BRICKS", "SKY HOP", "STAR DEF" };
        private static readonly string[] Keys = new string[] { "ttt", "rev", "c4", "mem", "snake", "brick", "sky", "star" };
        private static readonly Color[] Cols = new Color[]
        {
            Color.FromArgb(0, 200, 255), Color.FromArgb(40, 180, 90), Color.FromArgb(255, 70, 90), Color.FromArgb(180, 90, 255),
            Color.FromArgb(80, 230, 80), Color.FromArgb(255, 150, 40), Color.FromArgb(70, 170, 255), Color.FromArgb(255, 60, 200),
        };
        private int _launch = -1;
        private long _launchAt;

        public override string Title { get { return "Games"; } }

        public override Scene Parent() { return new MainMenuScene(); }

        private Scene Create(int i)
        {
            switch (i)
            {
                case 0: return new TicTacToeGame();
                case 1: return new ReversiGame();
                case 2: return new FourRowGame();
                case 3: return new MemoryGame();
                case 4: return new SnakeGame();
                case 5: return new BricksGame();
                case 6: return new SkyHopGame();
                default: return new StarDefenderGame();
            }
        }

        public override void Update(int dt)
        {
            if (_launch >= 0)
            {
                if (Age - _launchAt > 250) App.Go(Create(_launch));
                return;
            }
            if (Ui.BackTapped()) { App.GoHome(); return; }
            if (Input.Tapped)
            {
                for (int i = 0; i < 8; i++)
                {
                    int x, y;
                    CardPos(i, out x, out y);
                    if (Input.In(Input.StartX, Input.StartY, x, y, 74, 84)) { _launch = i; _launchAt = Age; }
                }
            }
        }

        private void CardPos(int i, out int x, out int y)
        {
            x = 6 + (i % 4) * 78;
            y = (i < 4 ? 44 : 144);
        }

        public override bool Layered { get { return true; } }

        private const int PopMs = 760;
        private bool _popped;
        private Color[] _hi, _lo;

        /// <summary>Icons 3..7 are animated and drawn every frame; 0..2 are static.</summary>
        private static bool Animated(int i) { return i >= 3; }

        private void EnsureColors()
        {
            if (_hi != null) return;
            _hi = new Color[8]; _lo = new Color[8];
            for (int i = 0; i < 8; i++) { _hi[i] = Theme.Dim(Cols[i], 150); _lo[i] = Theme.Dim(Cols[i], 40); }
        }

        private void DrawCard(Gfx g, int i, int oy, bool held, bool icon)
        {
            int x, y;
            CardPos(i, out x, out y);
            Color c = Cols[i];
            int lift = held ? -3 : 0;
            g.RoundA(x + 3, y + 5 + oy, 74, 84, 10, Theme.Black, 120);
            g.Mark(x, y + oy + lift, 74, 84);
            g.B.DrawRectangle(held ? Theme.White : c, 1, x, y + oy + lift, 74, 84, 10, 10, _hi[i], x, y, _lo[i], x, y + 84, Gfx.Opaque);
            g.RoundA(x + 3, y + 2 + oy + lift, 68, 24, 8, Theme.White, 28);
            if (icon) DrawGameIcon(g, i, x + 37, y + 34 + oy + lift);
            g.PTextC(Names[i], x + 37, y + 62 + oy + lift, 1, Theme.White);
            int best = Storage.GetInt("best_" + Keys[i], 0);
            g.PTextC(best > 0 ? "best " + best : "new", x + 37, y + 73 + oy + lift, 1, Theme.TextDim);
        }

        public override void DrawStatic(Gfx g)
        {
            EnsureColors();
            Ui.Backdrop(g, 0, Theme.Accent2);
            g.PText("BOARD GAMES", 8, 32, 1, Theme.Accent);
            g.PText("ARCADE", 8, 132, 1, Theme.Accent2);
            if (_popped)
                for (int i = 0; i < 8; i++) DrawCard(g, i, 0, false, !Animated(i));
            Ui.HeaderStatic(g, "GAMES", Theme.Accent2, true);
        }

        public override void Draw(Gfx g)
        {
            EnsureColors();
            if (!_popped)
            {
                // entry animation: cards drawn every frame until they settle
                for (int i = 0; i < 8; i++)
                {
                    int pop = FMath.EaseOutBack(FMath.Clamp((int)((Age - i * 50) * 1024 / 400), 0, 1024));
                    DrawCard(g, i, (1024 - pop) * 40 >> 10, false, true);
                }
                if (Age > PopMs) { _popped = true; InvalidateStatic(); }
            }
            else
            {
                for (int i = 0; i < 8; i++)
                {
                    bool held = Input.HoldIn(CardX(i), CardY(i), 74, 84) || _launch == i;
                    if (held) DrawCard(g, i, 0, true, true);
                    else if (Animated(i)) DrawGameIcon(g, i, CardX(i) + 37, CardY(i) + 34);
                }
            }
            Ui.HeaderDynamic(g, Theme.Accent2, true);
        }

        private int CardX(int i) { return 6 + (i % 4) * 78; }

        private int CardY(int i) { return i < 4 ? 44 : 144; }

        public static void DrawGameIcon(Gfx g, int i, int cx, int cy)
        {
            long t = App.Now;
            switch (i)
            {
                case 0:
                    for (int k = 1; k < 3; k++) { g.VLine(cx - 18 + k * 12, cy - 18, 36, Theme.White); g.HLine(cx - 18, cy - 18 + k * 12, 36, Theme.White); }
                    g.ThickLine(cx - 16, cy - 16, cx - 8, cy - 8, Theme.Accent, 2); g.ThickLine(cx - 8, cy - 16, cx - 16, cy - 8, Theme.Accent, 2);
                    g.CircleFrame(cx, cy, 4, Theme.Accent2); g.CircleFrame(cx, cy, 3, Theme.Accent2);
                    g.ThickLine(cx + 8, cy + 8, cx + 16, cy + 16, Theme.Accent, 2); g.ThickLine(cx + 16, cy + 8, cx + 8, cy + 16, Theme.Accent, 2);
                    break;
                case 1:
                    g.Rect(cx - 18, cy - 18, 36, 36, Theme.DarkGreen);
                    g.Ball(cx - 8, cy - 8, 7, Theme.White, Theme.Gray);
                    g.Ball(cx + 8, cy + 8, 7, Theme.White, Theme.Gray);
                    g.Ball(cx + 8, cy - 8, 7, Theme.Gray, Theme.Black);
                    g.Ball(cx - 8, cy + 8, 7, Theme.Gray, Theme.Black);
                    break;
                case 2:
                    g.Round(cx - 20, cy - 16, 40, 34, 4, Theme.Blue);
                    for (int r = 0; r < 3; r++)
                        for (int c = 0; c < 4; c++)
                        {
                            Color cc = ((r + c) % 3 == 0) ? Theme.Red : (((r * c) % 2 == 1) ? Theme.Yellow : Theme.Bg);
                            g.Circle(cx - 14 + c * 9, cy - 9 + r * 10, 3, cc);
                        }
                    break;
                case 3:
                    int flip = FMath.Abs(FMath.Sin((int)(t / 3))) * 9 >> 10;
                    g.Round(cx - 20, cy - 14, 18, 28, 3, Theme.Accent3);
                    g.Round(cx + 2 + (9 - flip), cy - 14, FMath.Max(2, flip * 2), 28, 3, Theme.White);
                    g.Circle(cx - 11, cy, 4, Theme.Gold);
                    break;
                case 4:
                    for (int k = 0; k < 6; k++)
                    {
                        int sx = cx - 18 + k * 7;
                        int sy = cy + (FMath.Sin((int)(t / 3) + k * 120) * 6 >> 10);
                        g.Round(sx, sy - 3, 8, 8, 3, k == 5 ? Theme.Yellow : Theme.Good);
                    }
                    g.Circle(cx + 20, cy - 10, 3, Theme.Red);
                    break;
                case 5:
                    for (int r = 0; r < 3; r++)
                        for (int c = 0; c < 4; c++)
                            g.Rect(cx - 19 + c * 10, cy - 18 + r * 6, 9, 5, Theme.Rainbow[(r * 60 + c * 15) & 255]);
                    int bx = cx + (FMath.Sin((int)(t / 4)) * 14 >> 10);
                    g.Circle(bx, cy + 4, 3, Theme.White);
                    g.Round(cx - 10, cy + 14, 20, 4, 2, Theme.Accent);
                    break;
                case 6:
                    g.Rect(cx + 8, cy - 20, 10, 14, Theme.Good);
                    g.Rect(cx + 8, cy + 8, 10, 14, Theme.Good);
                    int by = cy + (FMath.Sin((int)(t / 2)) * 6 >> 10);
                    g.Ball(cx - 8, by, 7, Theme.Yellow, Theme.Orange);
                    g.Circle(cx - 5, by - 2, 1, Theme.Black);
                    g.Triangle(cx - 1, by, cx + 4, by + 2, cx - 1, by + 3, Theme.Red);
                    break;
                default:
                    g.Triangle(cx, cy - 16, cx - 12, cy + 12, cx + 12, cy + 12, Theme.Accent);
                    g.Triangle(cx, cy - 4, cx - 5, cy + 12, cx + 5, cy + 12, Theme.Accent2);
                    int fl = (int)(t / 60 % 3);
                    g.Rect(cx - 3, cy + 12, 6, 3 + fl * 2, Theme.Orange);
                    g.VLine(cx, cy - 24 - (int)(t / 20 % 10), 4, Theme.Yellow);
                    break;
            }
        }
    }
}
