using System.Drawing;
using BMC.M5ToughDemo.Core;

namespace BMC.M5ToughDemo.Games
{
    /// <summary>
    /// Common game chrome: header with score, game over panel, best score storage, particles.
    /// </summary>
    public abstract class GameBase : Scene
    {
        protected int Score;
        protected bool Over;
        protected long OverAt;
        protected bool NewBest;
        protected string OverMsg = "GAME OVER";
        protected Color OverColor = Theme.Bad;

        protected abstract string Key { get; }

        protected abstract Color Accent { get; }

        public override Scene Parent() { return App.Make(App.GamesFactory); }

        public override void Enter() { Restart(); }

        protected abstract void Restart();

        protected int Best { get { return Storage.GetInt("best_" + Key, 0); } }

        /// <summary>Handles back button and replay; returns true if caller should stop updating.</summary>
        protected bool CommonUpdate()
        {
            if (Ui.BackTapped())
            {
                Storage.Save(true);
                App.Go(App.Make(App.GamesFactory));
                return true;
            }
            if (Over)
            {
                if (Age - OverAt > 700 && Input.Tapped)
                {
                    Over = false;
                    NewBest = false;
                    Restart();
                    InvalidateStatic();
                }
                return true;
            }
            return false;
        }

        protected void EndGame(string msg, Color c, bool recordScore)
        {
            if (Over) return;
            Over = true;
            OverAt = Age;
            OverMsg = msg;
            OverColor = c;
            NewBest = recordScore && Storage.Best(Key, Score);
        }

        // ---------------------------------------------------------------- layered rendering
        public override bool Layered { get { return true; } }

        /// <summary>Title shown in the header.</summary>
        protected abstract string HeaderTitle { get; }

        /// <summary>Right side of the header (dynamic, cheap).</summary>
        protected virtual string HeaderRight { get { return "BEST " + Best; } }

        /// <summary>Static part of the playfield (background, board, labels).</summary>
        protected abstract void DrawField(Gfx g);

        /// <summary>Moving / changing parts, drawn every frame over the static layer.</summary>
        protected abstract void DrawDynamic(Gfx g);

        private bool _overBaked;
        private bool _wasAnimating;

        /// <summary>Repaint the static layer once animations have settled (so the result gets baked in).</summary>
        protected void BakeWhenSettled(bool animating)
        {
            if (animating) _wasAnimating = true;
            else if (_wasAnimating) { _wasAnimating = false; InvalidateStatic(); }
        }

        public override void DrawStatic(Gfx g)
        {
            DrawField(g);
            if (_overBaked)
            {
                DrawDynamic(g);
                g.RectA(0, Ui.HeaderH, Gfx.W, Gfx.H - Ui.HeaderH, Theme.Black, 110);
                int x = 50, y = 68, w = 220, h = 120;
                g.Round(x, y, w, h, 14, Theme.Panel);
                g.RoundFrame(x, y, w, h, 14, OverColor);
                g.PTextCShadow(OverMsg, 160, y + 14, 2, OverColor, Theme.Black);
                g.PTextC("SCORE " + Score, 160, y + 42, 2, Theme.White);
                if (!NewBest) g.PTextC("BEST " + Best, 160, y + 66, 1, Theme.TextDim);
                g.PTextC("TAP TO PLAY AGAIN", 160, y + h - 18, 1, Theme.Accent);
            }
            Ui.HeaderStatic(g, HeaderTitle, Accent, true);
        }

        public override void Draw(Gfx g)
        {
            if (Over && !_overBaked && Age - OverAt > 750)
            {
                _overBaked = true;
                InvalidateStatic();
            }
            if (!Over && _overBaked)
            {
                _overBaked = false;
                InvalidateStatic();
            }
            if (!_overBaked)
            {
                DrawDynamic(g);
                DrawOverPanel(g);
            }
            else if (NewBest && (Age / 250) % 2 == 0)
            {
                g.PTextC("NEW BEST!", 160, 68 + 66, 2, Theme.Gold);
            }
            Ui.HeaderDynamic(g, Accent, true, false);
            string r = HeaderRight;
            if (r != null) g.PTextR(r, Gfx.W - 8, 10, 1, Theme.Gold);
        }

        private void DrawOverPanel(Gfx g)
        {
            if (!Over) return;
            int t = FMath.EaseOutBack(FMath.Clamp((int)((Age - OverAt) * 1024 / 450), 0, 1024));
            int w = 220 * t >> 10, h = 120 * t >> 10;
            if (w < 10 || h < 10) return;
            g.RectA(0, Ui.HeaderH, Gfx.W, Gfx.H - Ui.HeaderH, Theme.Black, 110);
            int x = 160 - w / 2, y = 128 - h / 2;
            g.Round(x, y, w, h, 14, Theme.Panel);
            g.RoundFrame(x, y, w, h, 14, OverColor);
            if (t < 900) return;
            g.PTextCShadow(OverMsg, 160, y + 14, 2, OverColor, Theme.Black);
            g.PTextC("SCORE " + Score, 160, y + 42, 2, Theme.White);
            if (NewBest) g.PTextC("NEW BEST!", 160, y + 66, 2, Theme.Gold);
            else g.PTextC("BEST " + Best, 160, y + 66, 1, Theme.TextDim);
        }

        // ---------------------------------------------------------------- particles
        private const int MaxP = 60;
        private readonly int[] _px = new int[MaxP], _py = new int[MaxP], _vx = new int[MaxP], _vy = new int[MaxP], _life = new int[MaxP];
        private readonly Color[] _pc = new Color[MaxP];
        private int _pNext;

        /// <summary>Burst of particles at x,y (pixel units).</summary>
        protected void Burst(int x, int y, int n, Color c, int speed)
        {
            for (int i = 0; i < n; i++)
            {
                int k = _pNext;
                _pNext = (_pNext + 1) % MaxP;
                int a = FMath.Rand(1024);
                int s = FMath.Rand(speed / 3, speed);
                _px[k] = x << 8; _py[k] = y << 8;
                _vx[k] = FMath.Cos(a) * s >> 6;
                _vy[k] = FMath.Sin(a) * s >> 6;
                _life[k] = 300 + FMath.Rand(400);
                _pc[k] = c;
            }
        }

        protected void UpdateParticles(int dt)
        {
            for (int i = 0; i < MaxP; i++)
            {
                if (_life[i] <= 0) continue;
                _life[i] -= dt;
                _px[i] += _vx[i] * dt / 16;
                _py[i] += _vy[i] * dt / 16;
                _vy[i] += 6 * dt / 16;
            }
        }

        protected void DrawParticles(Gfx g)
        {
            for (int i = 0; i < MaxP; i++)
            {
                if (_life[i] <= 0) continue;
                int s = _life[i] > 300 ? 3 : 2;
                g.Rect((_px[i] >> 8) - 1, (_py[i] >> 8) - 1, s, s, _pc[i]);
            }
        }

        protected void ClearParticles()
        {
            for (int i = 0; i < MaxP; i++) _life[i] = 0;
        }
    }
}
