using System.Drawing;
using BMC.M5ToughDemo.Core;

namespace BMC.M5ToughDemo.Scenes
{
    /// <summary>
    /// Boot splash: particles fly in and assemble the studio logo.
    /// </summary>
    public class SplashScene : Scene
    {
        private const int N = 140;
        private readonly int[] _tx = new int[N], _ty = new int[N], _sx = new int[N], _sy = new int[N];
        private readonly Color[] _c = new Color[N];
        private int _count;

        public override string Title { get { return "Splash"; } }

        public override bool FullScreen { get { return true; } }

        public override void Enter()
        {
            // sample target points from the "GRAVICODE" pixel text
            string word = "GRAVICODE";
            int scale = 4;
            int w = PixelFont.Width(word, scale);
            int ox = 160 - w / 2, oy = 70;
            int[] px = new int[400], py = new int[400];
            int n = 0;
            for (int i = 0; i < word.Length; i++)
            {
                for (int x = 0; x < 5; x++)
                {
                    for (int y = 0; y < 7; y++)
                    {
                        if (PixelFont.IsSet(word[i], x, y) && n < 400)
                        {
                            px[n] = ox + i * 6 * scale + x * scale + scale / 2;
                            py[n] = oy + y * scale + scale / 2;
                            n++;
                        }
                    }
                }
            }
            _count = FMath.Min(N, n);
            for (int i = 0; i < _count; i++)
            {
                int k = (int)((long)i * n / _count);
                _tx[i] = px[k];
                _ty[i] = py[k];
                int a = FMath.Rand(1024);
                int r = 220 + FMath.Rand(80);
                _sx[i] = 160 + (FMath.Cos(a) * r >> 10);
                _sy[i] = 120 + (FMath.Sin(a) * r >> 10);
                _c[i] = Theme.Rainbow[(i * 256 / _count) & 255];
            }
        }

        public override void Update(int dt)
        {
            if (Age > 4200 || (Age > 600 && Input.Tapped)) App.GoHome();
        }

        public override void Draw(Gfx g)
        {
            g.VGradient(0, 0, Gfx.W, Gfx.H, Theme.Black, Theme.BgTop);
            int t = (int)FMath.Clamp((int)(Age * 1024 / 1600), 0, 1024);
            int e = FMath.EaseOut(t);

            // assembling particles
            for (int i = 0; i < _count; i++)
            {
                int delay = (i * 7) & 255;
                int ti = FMath.Clamp((int)((Age - delay) * 1024 / 1500), 0, 1024);
                int ei = FMath.EaseOut(ti);
                int x = FMath.Lerp(_sx[i], _tx[i], ei);
                int y = FMath.Lerp(_sy[i], _ty[i], ei);
                if (ti >= 1024)
                {
                    g.Rect(x - 2, y - 2, 4, 4, _c[(i + (int)(Age / 20)) % _count]);
                }
                else
                {
                    g.Rect(x - 1, y - 1, 3, 3, _c[i]);
                }
            }

            if (Age > 1700)
            {
                int a = FMath.Clamp((int)((Age - 1700) * 256 / 600), 0, 256);
                Color c = Theme.Mix(Theme.Bg, Theme.Text, a);
                g.PTextC("S T U D I O S", 160, 110, 2, Theme.Mix(Theme.Bg, Theme.Accent, a));
                g.TextC("dipimpin oleh " + Config.Lead, 160, 136, c);
                // shine line
                int sx = (int)((Age - 1700) / 3 % 500) - 90;
                g.RectA(sx, 66, 14, 36, Theme.White, 60);
            }

            if (Age > 2300)
            {
                int a = FMath.Clamp((int)((Age - 2300) * 256 / 500), 0, 256);
                g.TextC(Config.AppName + " v" + Config.AppVersion, 160, 176, Theme.Mix(Theme.Bg, Theme.TextDim, a));
                g.PTextC("nanoFramework  x  M5Stack Tough", 160, 198, 1, Theme.Mix(Theme.Bg, Theme.Accent3, a));
                // progress bar
                int p = FMath.Clamp((int)((Age - 2300) * 1024 / 1800), 0, 1024);
                Ui.Bar(g, 80, 218, 160, 6, p, Theme.Accent);
            }

            // ring pulse at the start
            if (e < 1024)
            {
                int r = 20 + (e * 180 >> 10);
                g.CircleFrame(160, 120, r, Theme.Dim(Theme.Accent, 256 - (e >> 2)));
            }
        }
    }
}
