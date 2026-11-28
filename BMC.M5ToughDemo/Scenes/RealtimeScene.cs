using System;
using System.Drawing;
using BMC.M5ToughDemo.Core;
using BMC.M5ToughDemo.Net;

namespace BMC.M5ToughDemo.Scenes
{
    /// <summary>
    /// Internet powered realtime information: weather, news, markets, quotes.
    /// Always shows something: live data, last cached data, or built-in demo data.
    /// </summary>
    public class RealtimeScene : Scene
    {
        private static readonly string[] Tabs = new string[] { "WEATHER", "NEWS", "MARKET", "QUOTE", "NET" };
        private static int _lastPage;
        private int _page;
        private long _pageAt;
        private bool _world;
        private int _scroll;
        private int _scrollBase;
        private int _detail = -1;
        private string _lastQuote = "";
        private long _quoteAt;

        public override string Title { get { return "Realtime"; } }

        public override Scene Parent() { return new MainMenuScene(); }

        public override void Enter()
        {
            NetService.Start();
            _page = _lastPage;
            long stale = (long)Config.InfoRefreshMinutes * 60000;
            if (NetService.WeatherFeed.Updated == 0 || App.Now - NetService.WeatherFeed.Updated > stale) NetService.RequestRefresh();
        }

        public override void Exit() { _lastPage = _page; }

        public override void Update(int dt)
        {
            if (_detail >= 0)
            {
                if (Input.Tapped) _detail = -1;
                return;
            }
            if (Ui.BackTapped()) { App.GoHome(); return; }

            if (Input.TapIn(256, 0, 30, 26))
            {
                NetService.RequestRefresh();
                App.Toast(NetService.State == NetService.StOnline ? "Refreshing data..." : "Offline - will retry when WiFi is up", Theme.Accent);
            }

            if (Input.Swipe == Input.SwipeLeft && _page < Tabs.Length - 1) SetPage(_page + 1);
            else if (Input.Swipe == Input.SwipeRight && _page > 0 && Input.StartX >= 40) SetPage(_page - 1);

            if (_page == 1)
            {
                if (Input.TapIn(200, 30, 54, 18)) { _world = false; _scroll = 0; }
                if (Input.TapIn(258, 30, 56, 18)) { _world = true; _scroll = 0; }
                NewsItem[] items = _world ? NetService.World : NetService.News;
                int maxScroll = FMath.Max(0, items.Length * 44 - 160);
                if (Input.Pressed) _scrollBase = _scroll;
                if (Input.IsHeld && Input.Dragging && FMath.Abs(Input.Y - Input.StartY) > FMath.Abs(Input.X - Input.StartX))
                    _scroll = FMath.Clamp(_scrollBase - (Input.Y - Input.StartY), 0, maxScroll);
                if (Input.Tapped && Input.StartY > 52 && Input.StartY < 212)
                {
                    int idx = (Input.StartY - 52 + _scroll) / 44;
                    if (idx >= 0 && idx < items.Length) _detail = idx;
                }
            }
            else if (_page == 3)
            {
                if (Input.TapIn(110, 182, 100, 26))
                {
                    NetService.QuoteFeed.NextTry = 0;
                    NetService.RequestRefresh();
                    App.Toast("Fetching new quote...", Theme.Accent3);
                }
            }

            if (NetService.Quote != _lastQuote)
            {
                _lastQuote = NetService.Quote;
                _quoteAt = Age;
            }
        }

        private void SetPage(int p) { _page = p; _pageAt = Age; _scroll = 0; }

        public override void Draw(Gfx g)
        {
            Ui.Backdrop(g, Age, Color.FromArgb(40, 200, 140));
            switch (_page)
            {
                case 0: DrawWeather(g); break;
                case 1: DrawNews(g); break;
                case 2: DrawMarket(g); break;
                case 3: DrawQuote(g); break;
                default: DrawNet(g); break;
            }
            int t = Ui.Tabs(g, Tabs, _page, 214, 26, Color.FromArgb(40, 220, 150));
            if (t >= 0 && _detail < 0) SetPage(t);
            Ui.Header(g, "REALTIME", Color.FromArgb(40, 220, 150), true);
            // refresh button with spinner while busy
            bool busy = NetService.Activity.Length > 0;
            int cx = 270, cy = 13;
            if (busy)
            {
                int a = (int)(Age * 2);
                g.ArcDots(cx, cy, 7, a, a + 700, 6, 1, Theme.Yellow);
            }
            else
            {
                g.ArcDots(cx, cy, 7, 100, 900, 8, 1, Theme.TextDim);
                g.Triangle(cx + 5, cy - 9, cx + 9, cy - 3, cx + 2, cy - 3, Theme.TextDim);
            }

            if (_detail >= 0) DrawDetail(g);
        }

        private void FeedBadge(Gfx g, Feed f, int x, int y)
        {
            string txt;
            Color c;
            if (f.Updated == 0) { txt = "DEMO"; c = Theme.Warn; }
            else if (f.Fails > 0) { txt = "CACHED " + f.AgeText(App.Now); c = Theme.Orange; }
            else { txt = "LIVE " + f.AgeText(App.Now); c = Theme.Good; }
            Ui.Badge(g, x, y, txt, c);
        }

        // ------------------------------------------------------------------ weather
        private void DrawWeather(Gfx g)
        {
            Ui.Panel(g, 6, 30, 308, 112);
            DrawWeatherIcon(g, NetService.WCode, 62, 84, 34, Age);

            g.PText(NetService.City.ToUpper(), 122, 38, 1, Theme.TextDim);
            string temp = NetService.Temp.ToString("F1");
            g.PTextShadow(temp, 122, 52, 5, Theme.White, Theme.Black);
            int tw = PixelFont.Width(temp, 5);
            g.CircleFrame(122 + tw + 6, 55, 3, Theme.White);
            g.PText("C", 122 + tw + 12, 52, 3, Theme.White);
            g.Text(NetService.WeatherText(NetService.WCode), 122, 92, Theme.Accent);
            g.PText("Terasa " + NetService.Feels.ToString("F1") + "C", 122, 114, 1, Theme.TextDim);
            g.PText("Lembab " + ((int)NetService.Hum) + "%", 210, 114, 1, Theme.TextDim);
            g.PText("Angin " + NetService.Wind.ToString("F1") + " km/h", 122, 126, 1, Theme.TextDim);
            FeedBadge(g, NetService.WeatherFeed, 12, 128);

            // forecast cards
            string[] days = new string[] { "MIN", "SEN", "SEL", "RAB", "KAM", "JUM", "SAB" };
            DateTime now = NetService.LocalNow;
            for (int i = 0; i < 4; i++)
            {
                int x = 6 + i * 78;
                int y = 148;
                int pop = FMath.EaseOutBack(FMath.Clamp((int)((Age - _pageAt - i * 90) * 1024 / 450), 0, 1024));
                int yy = y + ((1024 - pop) * 30 >> 10);
                g.RoundA(x, yy, 74, 62, 8, Theme.Panel, 200);
                g.RoundFrame(x, yy, 74, 62, 8, i == 0 ? Color.FromArgb(40, 220, 150) : Theme.PanelEdge);
                int dow = ((int)now.DayOfWeek + i) % 7;
                g.PTextC(i == 0 ? "HARI INI" : days[dow], x + 37, yy + 5, 1, Theme.Text);
                DrawWeatherIcon(g, NetService.DayCode[i], x + 37, yy + 30, 11, Age + i * 400);
                g.PTextC(((int)NetService.DayMax[i]) + "/" + ((int)NetService.DayMin[i]), x + 37, yy + 49, 1, Theme.TextDim);
            }
        }

        public static void DrawWeatherIcon(Gfx g, int code, int cx, int cy, int s, long t)
        {
            bool sun = code <= 2;
            bool cloud = code >= 1;
            bool rain = (code >= 51 && code <= 67) || (code >= 80 && code <= 82) || code >= 95;
            bool storm = code >= 95;
            bool fog = code == 45 || code == 48;
            bool snow = code >= 71 && code <= 77;

            if (sun)
            {
                int sx = cloud ? cx - s / 3 : cx, sy = cloud ? cy - s / 3 : cy;
                int a = (int)(t / 12);
                for (int k = 0; k < 8; k++)
                {
                    int an = a + k * 128;
                    int r0 = s * 3 / 5, r1 = s * 3 / 5 + s / 3 + (FMath.Sin((int)(t / 3) + k * 200) * s / 12 >> 10);
                    g.ThickLine(sx + (FMath.Cos(an) * r0 >> 10), sy + (FMath.Sin(an) * r0 >> 10), sx + (FMath.Cos(an) * r1 >> 10), sy + (FMath.Sin(an) * r1 >> 10), Theme.Gold, s > 20 ? 3 : 1);
                }
                g.Ball(sx, sy, s / 2, Theme.Yellow, Theme.Orange);
            }
            if (cloud)
            {
                int drift = FMath.Sin((int)(t / 8)) * (s / 8) >> 10;
                int ccx = cx + drift, ccy = cy + (sun ? s / 6 : 0);
                Color c1 = storm ? Color.FromArgb(120, 120, 140) : (rain ? Color.FromArgb(180, 190, 210) : Theme.White);
                Color c2 = storm ? Color.FromArgb(60, 60, 80) : Color.FromArgb(150, 160, 190);
                g.Ball(ccx - s / 3, ccy + s / 8, s * 2 / 5, c1, c2);
                g.Ball(ccx + s / 3, ccy + s / 6, s / 3, c1, c2);
                g.Ball(ccx, ccy - s / 8, s / 2, c1, c2);
                g.Round(ccx - s * 2 / 3, ccy + s / 8, s * 4 / 3, s / 3, s / 6, c1);
            }
            if (rain)
            {
                for (int k = 0; k < 5; k++)
                {
                    int ph = (int)((t / 4 + k * 37) % 40);
                    int x = cx - s / 2 + k * s / 4;
                    int y = cy + s / 2 + ph * s / 60;
                    g.Line(x, y, x - 2, y + s / 6, Theme.Accent);
                }
            }
            if (storm && (t / 150) % 9 == 0)
            {
                g.Triangle(cx, cy + s / 3, cx - s / 4, cy + s, cx + s / 8, cy + s * 2 / 3, Theme.Yellow);
            }
            if (snow)
            {
                for (int k = 0; k < 5; k++)
                {
                    int ph = (int)((t / 9 + k * 31) % 40);
                    g.Circle(cx - s / 2 + k * s / 4, cy + s / 2 + ph * s / 60, 1, Theme.White);
                }
            }
            if (fog)
            {
                for (int k = 0; k < 3; k++)
                {
                    int o = FMath.Sin((int)(t / 6) + k * 300) * (s / 6) >> 10;
                    g.Round(cx - s * 2 / 3 + o, cy + s / 2 + k * s / 5, s * 4 / 3, 3, 1, Theme.TextDim);
                }
            }
        }

        // ------------------------------------------------------------------ news
        private void DrawNews(Gfx g)
        {
            g.PText(_world ? "WORLD - BBC" : "INDONESIA - ANTARA", 8, 36, 1, Theme.Text);
            Ui.SmallButton(g, 200, 30, 54, 18, "ID", Theme.Accent, !_world);
            Ui.SmallButton(g, 258, 30, 56, 18, "WORLD", Theme.Accent, _world);
            Feed f = _world ? NetService.WorldFeed : NetService.NewsFeed;

            NewsItem[] items = _world ? NetService.World : NetService.News;
            g.Clip(0, 52, Gfx.W, 160);
            for (int i = 0; i < items.Length; i++)
            {
                int y = 54 + i * 44 - _scroll;
                if (y < 10 || y > 212) continue;
                int slide = FMath.EaseOut(FMath.Clamp((int)((Age - _pageAt - i * 60) * 1024 / 400), 0, 1024));
                int x = 6 + ((1024 - slide) * 320 >> 10);
                bool held = Input.HoldIn(6, y, 308, 40) && !Input.Dragging;
                g.RoundA(x, y, 308, 40, 7, held ? Theme.PanelHi : Theme.Panel, 210);
                g.Rect(x, y + 6, 3, 28, Theme.Rainbow[(i * 40) & 255]);
                g.Clip(x + 8, FMath.Max(52, y), 300, 40);
                g.TextBox(items[i].Title, x + 10, y + 3, 296, 2, Theme.Text);
                g.Clip(0, 52, Gfx.W, 160);
            }
            g.Unclip();
            FeedBadge(g, f, 8, 201);
        }

        private void DrawDetail(Gfx g)
        {
            NewsItem[] items = _world ? NetService.World : NetService.News;
            if (_detail >= items.Length) { _detail = -1; return; }
            NewsItem n = items[_detail];
            g.RectA(0, 0, Gfx.W, Gfx.H, Theme.Black, 170);
            g.Round(10, 16, 300, 208, 12, Theme.Panel);
            g.RoundFrame(10, 16, 300, 208, 12, Theme.Accent);
            int h = g.TextBox(n.Title, 20, 24, 280, 3, Theme.White);
            g.HLine(20, 28 + h, 280, Theme.PanelEdge);
            g.PText(n.Time, 20, 34 + h, 1, Theme.Accent);
            g.TextBox(n.Summary, 20, 46 + h, 280, FMath.Max(1, (170 - h) / g.FontH - 1), Theme.TextDim);
            g.PTextC("tap untuk menutup", 160, 210, 1, Theme.TextFaint);
        }

        // ------------------------------------------------------------------ market
        private void DrawMarket(Gfx g)
        {
            Ui.Panel(g, 6, 30, 308, 104);
            g.PText("CRYPTO  (USD / IDR, 24h)", 14, 36, 1, Theme.TextDim);
            for (int i = 0; i < NetService.Coins.Length; i++)
            {
                Coin c = NetService.Coins[i];
                int y = 50 + i * 20;
                Color cc = Theme.Rainbow[(i * 50 + 20) & 255];
                g.Circle(22, y + 6, 7, cc);
                g.PTextC(c.Symbol.Substring(0, 1), 22, y + 3, 1, Theme.Black);
                g.PText(c.Symbol, 34, y + 3, 1, Theme.Text);
                g.PText("$" + TextUtil.FormatThousands(c.Usd, c.Usd < 100 ? 2 : 0), 70, y + 3, 1, Theme.White);
                g.PText("Rp" + TextUtil.FormatThousands(c.Idr, 0), 152, y + 3, 1, Theme.TextDim);
                bool up = c.Change >= 0;
                Color ch = up ? Theme.Good : Theme.Bad;
                int ax = 258, ay = y + 6;
                if (up) g.Triangle(ax - 4, ay + 3, ax + 4, ay + 3, ax, ay - 4, ch);
                else g.Triangle(ax - 4, ay - 3, ax + 4, ay - 3, ax, ay + 4, ch);
                g.PTextR((up ? "+" : "") + c.Change.ToString("F2") + "%", 310, y + 3, 1, ch);
            }

            Ui.Panel(g, 6, 138, 308, 72);
            g.PText("KURS (vs USD)", 14, 144, 1, Theme.TextDim);
            double idr = NetService.FxRates[0];
            for (int i = 0; i < NetService.FxCodes.Length; i++)
            {
                int col = i % 3, row = i / 3;
                int x = 14 + col * 100, y = 158 + row * 24;
                g.PText(NetService.FxCodes[i], x, y, 1, Theme.Accent);
                string v;
                if (i == 0) v = TextUtil.FormatThousands(idr, 0);
                else
                {
                    double r = NetService.FxRates[i];
                    v = r > 0 ? "Rp" + TextUtil.FormatThousands(idr / r, 0) : "-";
                }
                g.PText(v, x, y + 10, 1, Theme.White);
            }
            FeedBadge(g, NetService.MarketFeed, 200, 36);
        }

        // ------------------------------------------------------------------ quote
        private void DrawQuote(Gfx g)
        {
            Ui.Panel(g, 10, 32, 300, 144);
            // big quote marks
            g.PText("\"", 18, 36, 5, Theme.Accent3);
            string q = NetService.Quote;
            int shown = FMath.Clamp((int)((Age - _quoteAt) / 25), 0, q.Length);
            string part = q.Substring(0, shown);
            int h = g.TextBox(part, 30, 54, 270, 6, Theme.White);
            if (shown < q.Length && (Age / 250) % 2 == 0) g.Rect(30, 54 + h, 8, 2, Theme.Accent);
            if (shown >= q.Length) g.TextR("- " + NetService.QuoteBy, 300, 150, Theme.Accent3);
            Ui.Button(g, 110, 182, 100, 26, "NEW QUOTE", Theme.Accent3);
            FeedBadge(g, NetService.QuoteFeed, 14, 186);
        }

        // ------------------------------------------------------------------ network
        private void DrawNet(Gfx g)
        {
            Ui.Panel(g, 6, 30, 308, 70);
            Color sc = NetService.State == NetService.StOnline ? Theme.Good : (NetService.State == NetService.StConnecting ? Theme.Warn : Theme.Bad);
            // signal rings animation
            for (int k = 0; k < 3; k++)
            {
                int r = (int)((Age / 20 + k * 12) % 36);
                g.CircleFrame(36, 64, r, Theme.Dim(sc, 256 - r * 7));
            }
            g.Circle(36, 64, 6, sc);
            g.PText("SSID " + Config.WifiSsid, 70, 38, 1, Theme.Text);
            g.PText("IP   " + NetService.Ip, 70, 50, 1, Theme.Text);
            g.PText("RSSI " + (NetService.Rssi != 0 ? NetService.Rssi + " dBm" : "-") + "  reconnects " + NetService.Reconnects, 70, 62, 1, Theme.TextDim);
            g.PText("TIME " + (NetService.TimeSynced ? "SNTP synced" : "RTC") + "  " + NetService.TimeZone, 70, 74, 1, Theme.TextDim);
            string st = NetService.StatusText;
            if (st.Length > 48) st = st.Substring(0, 48);
            g.PText(st, 70, 86, 1, sc);

            Feed[] feeds = new Feed[] { NetService.WeatherFeed, NetService.NewsFeed, NetService.WorldFeed, NetService.MarketFeed, NetService.FxFeed, NetService.QuoteFeed };
            for (int i = 0; i < feeds.Length; i++)
            {
                Feed f = feeds[i];
                int y = 106 + i * 17;
                g.RoundA(6, y, 308, 15, 4, Theme.Panel, 180);
                Color c = f.Updated == 0 ? Theme.Warn : (f.Fails > 0 ? Theme.Orange : Theme.Good);
                g.Circle(15, y + 7, 3, c);
                g.PText(f.Name, 24, y + 4, 1, Theme.Text);
                g.PText(f.AgeText(App.Now), 110, y + 4, 1, Theme.TextDim);
                string e = f.Error;
                if (e.Length > 22) e = e.Substring(0, 22);
                g.PText(f.Fails > 0 ? ("x" + f.Fails + " " + e) : "ok", 180, y + 4, 1, f.Fails > 0 ? Theme.Orange : Theme.TextFaint);
            }
        }
    }
}
