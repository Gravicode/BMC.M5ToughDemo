using System.Drawing;

namespace BMC.M5ToughDemo.Core
{
    /// <summary>
    /// Shared color palette (neon / dark glass theme).
    /// </summary>
    public static class Theme
    {
        public static readonly Color Black = Color.FromArgb(0, 0, 0);
        public static readonly Color White = Color.FromArgb(255, 255, 255);
        public static readonly Color Bg = Color.FromArgb(8, 10, 24);
        public static readonly Color BgTop = Color.FromArgb(24, 18, 60);
        public static readonly Color BgBottom = Color.FromArgb(4, 6, 16);
        public static readonly Color Panel = Color.FromArgb(22, 28, 56);
        public static readonly Color PanelHi = Color.FromArgb(40, 50, 96);
        public static readonly Color PanelEdge = Color.FromArgb(70, 90, 160);
        public static readonly Color Accent = Color.FromArgb(0, 229, 255);   // cyan
        public static readonly Color Accent2 = Color.FromArgb(255, 64, 200); // magenta
        public static readonly Color Accent3 = Color.FromArgb(140, 90, 255); // violet
        public static readonly Color Good = Color.FromArgb(60, 230, 120);
        public static readonly Color Warn = Color.FromArgb(255, 190, 40);
        public static readonly Color Bad = Color.FromArgb(255, 70, 70);
        public static readonly Color Text = Color.FromArgb(235, 240, 255);
        public static readonly Color TextDim = Color.FromArgb(140, 150, 190);
        public static readonly Color TextFaint = Color.FromArgb(80, 90, 130);
        public static readonly Color Gold = Color.FromArgb(255, 215, 0);
        public static readonly Color Orange = Color.FromArgb(255, 130, 30);
        public static readonly Color Blue = Color.FromArgb(40, 120, 255);
        public static readonly Color Green = Color.FromArgb(40, 200, 80);
        public static readonly Color Red = Color.FromArgb(230, 40, 50);
        public static readonly Color Yellow = Color.FromArgb(255, 230, 40);
        public static readonly Color DarkGreen = Color.FromArgb(10, 90, 40);
        public static readonly Color Gray = Color.FromArgb(120, 120, 130);
        public static readonly Color DarkGray = Color.FromArgb(50, 50, 60);

        /// <summary>256 entry rainbow palette.</summary>
        public static readonly Color[] Rainbow = new Color[256];

        /// <summary>256 entry fire palette (black-red-yellow-white).</summary>
        public static readonly Color[] Fire = new Color[256];

        /// <summary>256 entry cool plasma palette.</summary>
        public static readonly Color[] Plasma = new Color[256];

        static Theme()
        {
            for (int i = 0; i < 256; i++)
            {
                Rainbow[i] = Hsv(i * 360 / 256, 255, 255);

                int r = FMath.Min(255, i * 3);
                int g = FMath.Clamp((i - 85) * 3, 0, 255);
                int b = FMath.Clamp((i - 170) * 3, 0, 255);
                Fire[i] = Color.FromArgb(r, g, b);

                int pr = 128 + FMath.Sin(i * 4) * 127 / 1024;
                int pg = 128 + FMath.Sin(i * 4 + 340) * 127 / 1024;
                int pb = 128 + FMath.Sin(i * 4 + 680) * 127 / 1024;
                Plasma[i] = Color.FromArgb(pr, pg, pb);
            }
        }

        /// <summary>HSV to Color. h 0..359, s/v 0..255.</summary>
        public static int ColorOps;

        public static Color Hsv(int h, int s, int v)
        {
            ColorOps++;
            h = ((h % 360) + 360) % 360;
            int region = h / 60;
            int rem = (h - region * 60) * 255 / 60;
            int p = (v * (255 - s)) >> 8;
            int q = (v * (255 - ((s * rem) >> 8))) >> 8;
            int t = (v * (255 - ((s * (255 - rem)) >> 8))) >> 8;
            switch (region)
            {
                case 0: return Color.FromArgb(v, t, p);
                case 1: return Color.FromArgb(q, v, p);
                case 2: return Color.FromArgb(p, v, t);
                case 3: return Color.FromArgb(p, q, v);
                case 4: return Color.FromArgb(t, p, v);
                default: return Color.FromArgb(v, p, q);
            }
        }

        /// <summary>Mix two colors, t 0..256.</summary>
        public static Color Mix(Color a, Color b, int t)
        {
            ColorOps++;
            int it = 256 - t;
            return Color.FromArgb((a.R * it + b.R * t) >> 8, (a.G * it + b.G * t) >> 8, (a.B * it + b.B * t) >> 8);
        }

        /// <summary>Scale brightness, f 0..256.</summary>
        public static Color Dim(Color c, int f)
        {
            ColorOps++;
            return Color.FromArgb((c.R * f) >> 8, (c.G * f) >> 8, (c.B * f) >> 8);
        }
    }
}
