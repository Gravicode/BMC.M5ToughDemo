using System.Drawing;
using BMC.M5ToughDemo.Core;
using BMC.M5ToughDemo.Savers;

namespace BMC.M5ToughDemo.Scenes
{
    /// <summary>
    /// Animation gallery: 4x3 grid of screensaver tiles with tiny animated previews.
    /// </summary>
    public class GalleryScene : Scene
    {
        private readonly string[] _names = new string[SaverScene.Count];
        private readonly string[] _styles = new string[SaverScene.Count];
        private int _launch = -1;
        private long _launchAt;
        private bool _shuffle;

        public override string Title { get { return "Gallery"; } }

        public override Scene Parent() { return new MainMenuScene(); }

        public override void Enter()
        {
            for (int i = 0; i < SaverScene.Count; i++)
            {
                Saver s = SaverScene.Create(i);
                _names[i] = s.Name;
                _styles[i] = s.Style;
            }
        }

        private void Tile(int i, out int x, out int y)
        {
            x = 4 + (i % 4) * 79;
            y = 32 + (i / 4) * 62;
        }

        public override void Update(int dt)
        {
            if (_launch >= 0)
            {
                if (Age - _launchAt > 200) App.Go(new SaverScene(_launch, false, _shuffle));
                return;
            }
            if (Ui.BackTapped()) { App.GoHome(); return; }
            RefreshPreviews();
            if (Input.TapIn(214, 0, 66, 26))
            {
                _shuffle = true;
                _launch = FMath.Rand(SaverScene.Count);
                _launchAt = Age;
                return;
            }
            if (Input.Tapped)
            {
                for (int i = 0; i < SaverScene.Count; i++)
                {
                    int x, y;
                    Tile(i, out x, out y);
                    if (Input.In(Input.StartX, Input.StartY, x, y, 75, 58)) { _launch = i; _launchAt = Age; _shuffle = false; }
                }
            }
        }

        public override bool Layered { get { return true; } }

        private static readonly Color BgA = Color.FromArgb(20, 10, 50);
        private const int PopMs = 800;
        private bool _popped;
        private int _rr;

        private void DrawTile(Gfx g, int i, int scale, bool held)
        {
            int x, y;
            Tile(i, out x, out y);
            int w = 75 * scale >> 10, h = 58 * scale >> 10;
            if (w < 8) return;
            int cx = x + 37, cy = y + 29;
            g.Round(cx - w / 2, cy - h / 2, w, h, 6, held ? Theme.White : Theme.PanelEdge);
            g.Rect(cx - w / 2 + 2, cy - h / 2 + 2, w - 4, h - 18, Theme.Black);
            if (scale > 900)
            {
                g.Clip(x + 2, y + 2, 71, 40);
                Preview(g, i, x + 2, y + 2, 71, 40);
                g.Unclip();
                g.Rect(x, y + 42, 75, 16, held ? Theme.White : Theme.Panel);
                g.PTextC(_names[i], cx, y + 47, 1, held ? Theme.Black : Theme.Text);
            }
        }

        public override void DrawStatic(Gfx g)
        {
            g.VGradient(0, 0, Gfx.W, Gfx.H, BgA, Theme.Black);
            if (_popped)
                for (int i = 0; i < SaverScene.Count; i++) DrawTile(g, i, 1024, false);
            Ui.HeaderStatic(g, "GALLERY", Theme.Accent3, true);
            g.Round(214, 4, 62, 18, 6, Theme.Accent3);
            g.PTextC("SHUFFLE", 245, 10, 1, Theme.Black);
        }

        /// <summary>Live thumbnails: two previews per frame are repainted inside the static layer.</summary>
        private void RefreshPreviews()
        {
            if (!_popped || StaticDirty) return;
            for (int k = 0; k < 2; k++)
            {
                int i = _rr;
                _rr = (_rr + 1) % SaverScene.Count;
                int x, y;
                Tile(i, out x, out y);
                Gfx pg = App.PatchStatic(x + 2, y + 2, 71, 40);
                if (pg == null) return;
                pg.Rect(x + 2, y + 2, 71, 40, Theme.Black);
                pg.Clip(x + 2, y + 2, 71, 40);
                Preview(pg, i, x + 2, y + 2, 71, 40);
                pg.Unclip();
            }
        }

        public override void Draw(Gfx g)
        {
            if (!_popped)
            {
                for (int i = 0; i < SaverScene.Count; i++)
                    DrawTile(g, i, FMath.EaseOutBack(FMath.Clamp((int)((Age - i * 35) * 1024 / 380), 0, 1024)), false);
                if (Age > PopMs) { _popped = true; InvalidateStatic(); }
            }
            else
            {
                for (int i = 0; i < SaverScene.Count; i++)
                {
                    int x, y;
                    Tile(i, out x, out y);
                    if (Input.HoldIn(x, y, 75, 58) || _launch == i) DrawTile(g, i, 1024, true);
                }
            }
            Ui.HeaderDynamic(g, Theme.Accent3, true, false);
            if (Input.HoldIn(214, 0, 66, 26))
            {
                g.Round(214, 4, 62, 18, 6, Theme.White);
                g.PTextC("SHUFFLE", 245, 10, 1, Theme.Black);
            }
        }

        /// <summary>Very small, cheap animated preview per saver.</summary>
        private void Preview(Gfx g, int i, int x, int y, int w, int h)
        {
            long t = Age;
            switch (i)
            {
                case 0:
                    for (int k = 0; k < 10; k++)
                    {
                        int bh = 4 + (FMath.Abs(FMath.Sin((int)(t / 3) + k * 70)) * (h - 8) >> 10);
                        g.AnchoredVGradient(x + 3 + k * 7, y + h - bh, 6, bh, Theme.Red, y, Theme.Green, y + h);
                    }
                    break;
                case 1:
                    for (int k = 1; k < 18; k++)
                        g.Line(x + (k - 1) * 4, y + h / 2 + (FMath.Sin((k - 1) * 90 + (int)t) * 14 >> 10), x + k * 4, y + h / 2 + (FMath.Sin(k * 90 + (int)t) * 14 >> 10), Theme.Good);
                    break;
                case 2:
                    for (int k = 0; k < 4; k++)
                    {
                        int r = (int)((t / 10 + k * 12) % 48);
                        g.CircleFrame(x + w / 2, y + h / 2, r, Theme.Rainbow[(k * 60 + (int)(t / 10)) & 255]);
                    }
                    break;
                case 3:
                    for (int k = 0; k < 14; k++)
                    {
                        int z = (int)((t / 4 + k * 73) % 100) + 1;
                        int sx = x + w / 2 + ((k * 37 % 60) - 30) * 30 / (101 - z);
                        int sy = y + h / 2 + ((k * 53 % 40) - 20) * 30 / (101 - z);
                        g.Pixel(sx, sy, Theme.White);
                    }
                    break;
                case 4:
                    int a = (int)(t / 4);
                    g.Line(x + 10 + (FMath.Sin(a) * 8 >> 10), y + 6, x + 60, y + 14 + (FMath.Cos(a) * 8 >> 10), Theme.Accent);
                    g.Line(x + 60, y + 14 + (FMath.Cos(a) * 8 >> 10), x + 40, y + 34, Theme.Accent);
                    g.Line(x + 40, y + 34, x + 10 + (FMath.Sin(a) * 8 >> 10), y + 6, Theme.Accent);
                    break;
                case 5:
                    int ps = 4 + (int)(t / 40 % 12);
                    g.Rect(x + w / 2 - ps, y + h / 2 - ps, ps - 1, ps - 1, Theme.Red); g.Rect(x + w / 2 + 1, y + h / 2 - ps, ps - 1, ps - 1, Theme.Green);
                    g.Rect(x + w / 2 - ps, y + h / 2 + 1, ps - 1, ps - 1, Theme.Blue); g.Rect(x + w / 2 + 1, y + h / 2 + 1, ps - 1, ps - 1, Theme.Yellow);
                    break;
                case 6:
                    g.Line(x + 4, y + h - 4, x + w / 2, y + 4 + (FMath.Sin((int)(t / 3)) * 10 >> 10), Theme.Accent2);
                    g.Line(x + w / 2, y + 4 + (FMath.Sin((int)(t / 3)) * 10 >> 10), x + w - 4, y + h - 8, Theme.Accent2);
                    break;
                case 7:
                    g.ThickLine(x + 8, y + 30, x + 40, y + 30, Theme.Blue, 5);
                    g.ThickLine(x + 40, y + 30, x + 40, y + 8, Theme.Red, 5);
                    g.Ball(x + 40, y + 30, 4, Theme.White, Theme.Blue);
                    break;
                case 8:
                    int off = (int)(t / 12 % 60);
                    g.PText("GRAVICODE", x + 60 - off * 2, y + 16, 1, Theme.Hsv((int)(t / 10), 200, 255));
                    break;
                case 9:
                    for (int yy = 0; yy < 4; yy++)
                        for (int xx = 0; xx < 7; xx++)
                            g.Rect(x + xx * 10, y + yy * 10, 10, 10, Theme.Plasma[(FMath.Sin(xx * 60 + (int)(t / 4)) + FMath.Sin(yy * 80 + (int)(t / 6)) >> 4 & 255)]);
                    break;
                case 10:
                    for (int k = 0; k < 7; k++)
                    {
                        int yy = (int)((t / 6 + k * 23) % 50) - 5;
                        g.VLine(x + 4 + k * 10, y + yy, 8, Color.FromArgb(0, 220, 80));
                    }
                    break;
                default:
                    for (int k = 0; k < 9; k++)
                    {
                        int fh = 10 + (FMath.Abs(FMath.Sin((int)(t / 2) + k * 110)) * 20 >> 10);
                        g.AnchoredVGradient(x + k * 8, y + h - fh, 8, fh, Theme.Yellow, y + h - 30, Theme.Red, y + h);
                    }
                    break;
            }
        }
    }
}
