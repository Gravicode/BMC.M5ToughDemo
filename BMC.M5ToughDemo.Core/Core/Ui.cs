using System.Drawing;
using BMC.M5ToughDemo.Hardware;
using BMC.M5ToughDemo.Net;

namespace BMC.M5ToughDemo.Core
{
    /// <summary>
    /// Reusable widgets: header bar, buttons, tabs, badges, status icons.
    /// </summary>
    public static class Ui
    {
        public const int HeaderH = 26;

        /// <summary>True while App paints a scene's static layer: no hover/held states get baked in.</summary>
        public static bool Baking;

        private static bool Held(int x, int y, int w, int h) { return !Baking && Input.HoldIn(x, y, w, h); }

        public static void Header(Gfx g, string title, Color accent, bool back)
        {
            HeaderStatic(g, title, accent, back);
            HeaderDynamic(g, accent, back);
        }

        /// <summary>Header background, back button and title (static layer).</summary>
        public static void HeaderStatic(Gfx g, string title, Color accent, bool back)
        {
            g.VGradient(0, 0, Gfx.W, HeaderH, Theme.BgTop, Theme.Bg);
            g.HGradient(0, HeaderH - 2, Gfx.W, 2, accent, Theme.Accent2);
            int x = 8;
            if (back)
            {
                BackButton(g, accent, false);
                x = 36;
            }
            if (title != null) g.PTextShadow(title, x, 7, 2, Theme.Text, Theme.Black);
        }

        /// <summary>Back button highlight and status icons (dynamic layer).</summary>
        public static void HeaderDynamic(Gfx g, Color accent, bool back, bool status = true)
        {
            if (back && Held(0, 0, 56, HeaderH + 6)) BackButton(g, accent, true);
            if (status) StatusIcons(g, Gfx.W - 4, 4);
        }

        private static void BackButton(Gfx g, Color accent, bool held)
        {
            g.Round(4, 3, 26, 20, 6, held ? accent : Theme.PanelHi);
            Color ac = held ? Theme.Black : Theme.Text;
            g.Line(19, 7, 12, 13, ac); g.Line(19, 8, 13, 13, ac);
            g.Line(12, 13, 19, 19, ac); g.Line(13, 13, 19, 18, ac);
        }

        /// <summary>Draws the pressed state of a button only while it is held (dynamic layer).</summary>
        public static void ButtonHeld(Gfx g, int x, int y, int w, int h, string label, Color c)
        {
            if (Held(x, y, w, h)) Button(g, x, y, w, h, label, c);
        }

        public static void SmallButtonHeld(Gfx g, int x, int y, int w, int h, string label, Color c)
        {
            if (Held(x, y, w, h)) SmallButton(g, x, y, w, h, label, c, false);
        }

        public static bool BackTapped()
        {
            return Input.TapIn(0, 0, 60, HeaderH + 8) || Input.Swipe == Input.SwipeRight && Input.StartX < 40;
        }

        /// <summary>Clock + wifi + battery, right aligned at rx.</summary>
        private static string _clk = "--:--";
        private static int _clkMin = -1;

        public static void StatusIcons(Gfx g, int rx, int y)
        {
            g.BeginArea(rx - 100, y, 100, 18);
            // battery
            int bx = rx - 24;
            int pct = (int)SensorHub.BatPct.Value;
            Color bc = pct > 50 ? Theme.Good : (pct > 20 ? Theme.Warn : Theme.Bad);
            if (!SensorHub.BatteryPresent) bc = Theme.Accent;
            g.Frame(bx, y + 3, 20, 11, Theme.TextDim);
            g.Rect(bx + 20, y + 6, 2, 5, Theme.TextDim);
            int fw = SensorHub.BatteryPresent ? FMath.Clamp(pct * 16 / 100, 1, 16) : 16;
            g.Rect(bx + 2, y + 5, fw, 7, bc);
            if (SensorHub.Charging || (!SensorHub.BatteryPresent && SensorHub.ExternalPower))
            {
                g.Line(bx + 11, y + 4, bx + 8, y + 9, Theme.Black);
                g.Line(bx + 8, y + 9, bx + 12, y + 8, Theme.Black);
                g.Line(bx + 12, y + 8, bx + 9, y + 13, Theme.Black);
            }

            // wifi bars
            int wx = bx - 18;
            int bars = NetService.State == NetService.StOnline ? FMath.Clamp(NetService.Bars, 1, 4) : 0;
            for (int i = 0; i < 4; i++)
            {
                int h = 3 + i * 3;
                Color c = i < bars ? Theme.Accent : Theme.TextFaint;
                if (NetService.State == NetService.StConnecting && ((App.Now / 300) % 4) == i) c = Theme.Warn;
                g.Rect(wx + i * 4, y + 14 - h, 3, h, c);
            }

            // clock
            // string building costs ~1 ms on the device: rebuild the clock once per minute
            var t = NetService.LocalNow;
            int m = t.Hour * 60 + t.Minute;
            if (m != _clkMin) { _clkMin = m; _clk = TextUtil.Pad2(t.Hour) + ":" + TextUtil.Pad2(t.Minute); }
            g.PTextR(_clk, wx - 6, y + 4, 1, Theme.Text);
            g.EndArea();
        }

        public static void Panel(Gfx g, int x, int y, int w, int h)
        {
            g.RoundA(x, y, w, h, 8, Theme.Panel, 210);
            g.RoundFrame(x, y, w, h, 8, Theme.PanelEdge);
        }

        public static void Button(Gfx g, int x, int y, int w, int h, string label, Color c)
        {
            bool held = Held(x, y, w, h);
            if (held)
            {
                g.Round(x, y, w, h, 7, c);
                g.TextC(label, x + w / 2, y + (h - g.FontH) / 2, Theme.Black);
            }
            else
            {
                g.RoundA(x, y, w, h, 7, Theme.PanelHi, 220);
                g.RoundFrame(x, y, w, h, 7, c);
                g.TextC(label, x + w / 2, y + (h - g.FontH) / 2, Theme.Text);
            }
        }

        /// <summary>Small pixel-font button.</summary>
        public static void SmallButton(Gfx g, int x, int y, int w, int h, string label, Color c, bool active)
        {
            bool held = Held(x, y, w, h);
            if (held || active) g.Round(x, y, w, h, 5, c);
            else
            {
                g.RoundA(x, y, w, h, 5, Theme.PanelHi, 200);
                g.RoundFrame(x, y, w, h, 5, c);
            }
            g.PTextC(label, x + w / 2, y + (h - 7) / 2, 1, held || active ? Theme.Black : Theme.Text);
        }

        public static bool Tap(int x, int y, int w, int h) { return Input.TapIn(x, y, w, h); }

        /// <summary>Bottom tab strip. Returns tapped tab or -1.</summary>
        public static int Tabs(Gfx g, string[] labels, int sel, int y, int h, Color accent)
        {
            int n = labels.Length;
            int w = Gfx.W / n;
            g.Rect(0, y, Gfx.W, h, Theme.BgBottom);
            g.HLine(0, y, Gfx.W, Theme.PanelEdge);
            int hit = -1;
            for (int i = 0; i < n; i++)
            {
                int x = i * w;
                bool s = i == sel;
                if (s)
                {
                    g.VGradient(x + 2, y + 2, w - 4, h - 3, Theme.PanelHi, Theme.Panel);
                    g.Rect(x + 8, y + h - 3, w - 16, 3, accent);
                }
                g.PTextC(labels[i], x + w / 2, y + (h - 7) / 2, 1, s ? accent : Theme.TextDim);
                if (!Baking && Input.TapIn(x, y - 4, w, h + 4)) hit = i;
            }
            return hit;
        }

        /// <summary>Hit test for a tab strip drawn in the static layer.</summary>
        public static int TabHit(int n, int y, int h)
        {
            int w = Gfx.W / n;
            for (int i = 0; i < n; i++)
                if (Input.TapIn(i * w, y - 4, w, h + 4)) return i;
            return -1;
        }

        public static void Badge(Gfx g, int x, int y, string text, Color c)
        {
            int w = PixelFont.Width(text, 1) + 6;
            g.Round(x, y, w, 11, 3, c);
            g.PText(text, x + 3, y + 2, 1, Theme.Black);
        }

        /// <summary>Animated soft background (reused by many scenes).</summary>
        public static void Backdrop(Gfx g, long t, Color tint)
        {
            g.VGradient(0, 0, Gfx.W, Gfx.H, Theme.BgTop, Theme.BgBottom);
            // drifting glow orbs
            for (int i = 0; i < 3; i++)
            {
                int x = 160 + (FMath.Sin((int)(t / (23 + i * 7)) + i * 300) * (110 + i * 10) >> 10);
                int y = 130 + (FMath.Cos((int)(t / (31 + i * 5)) + i * 200) * 70 >> 10);
                g.CircleA(x, y, 46 - i * 8, i == 1 ? Theme.Accent2 : tint, 28);
            }
        }

        /// <summary>Progress / level bar.</summary>
        public static void Bar(Gfx g, int x, int y, int w, int h, int v1024, Color c)
        {
            g.Round(x, y, w, h, h / 2, Theme.DarkGray);
            int fw = (w * FMath.Clamp(v1024, 0, 1024)) >> 10;
            if (fw > 2) g.Round(x, y, fw, h, h / 2, c);
        }
    }
}
