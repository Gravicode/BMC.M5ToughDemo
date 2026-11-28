using System.Drawing;
using BMC.M5ToughDemo.Core;
using BMC.M5ToughDemo.Hardware;

namespace BMC.M5ToughDemo.Scenes
{
    /// <summary>
    /// Live sensor dashboard with gauges, trends, power and health pages.
    /// Every value shows whether it is LIVE or SIMulated.
    /// </summary>
    public class DashboardScene : Scene
    {
        private static readonly string[] Tabs = new string[] { "GAUGES", "TRENDS", "POWER", "HEALTH" };
        private int _page;
        private long _pageAt;
        private int _trend;
        private readonly double[] _disp = new double[4];
        private double _batDisp;

        private readonly Metric[] _gauges = new Metric[] { SensorHub.BatPct, SensorHub.PmuTemp, SensorHub.EnvTemp, SensorHub.EnvHum };
        private readonly string[] _gLabels = new string[] { "BATTERY", "PMU TEMP", "AMBIENT", "HUMIDITY" };
        private readonly Metric[] _trends = new Metric[] { SensorHub.BatV, SensorHub.PmuTemp, SensorHub.EnvTemp, SensorHub.EnvHum, SensorHub.Heap, SensorHub.VbusI };
        private readonly string[] _tLabels = new string[] { "BAT V", "PMU C", "AMB C", "HUM %", "HEAP", "USB mA" };

        public override string Title { get { return "Dashboard"; } }

        public override Scene Parent() { return new MainMenuScene(); }

        public override void Update(int dt)
        {
            if (Ui.BackTapped()) { App.GoHome(); return; }

            if (Input.TapIn(206, 0, 50, 26))
            {
                SensorHub.DemoMode = !SensorHub.DemoMode;
                App.Toast(SensorHub.DemoMode ? "Demo mode: simulated data" : "Auto mode: live sensors", Theme.Warn);
            }

            if (Input.Swipe == Input.SwipeLeft && _page < 3) SetPage(_page + 1);
            else if (Input.Swipe == Input.SwipeRight && _page > 0 && Input.StartX >= 40) SetPage(_page - 1);

            for (int i = 0; i < 4; i++)
            {
                double v = _gauges[i].Value;
                _disp[i] += (v - _disp[i]) * FMath.Min(dt, 60) / 300.0;
            }
            _batDisp += (SensorHub.BatPct.Value - _batDisp) * FMath.Min(dt, 60) / 400.0;

            if (_page == 1)
            {
                for (int i = 0; i < _trends.Length; i++)
                {
                    int x = 4 + i * 52;
                    if (Input.TapIn(x, 30, 50, 20)) _trend = i;
                }
            }
            else if (_page == 3)
            {
                if (Input.TapIn(8, 176, 96, 28))
                {
                    SensorHub.Rescan();
                    App.Toast("Rescanning sensors...", Theme.Accent);
                }
                if (Input.TapIn(112, 176, 96, 28))
                {
                    SensorHub.SrcPmu.InjectFault = !SensorHub.SrcPmu.InjectFault;
                    SensorHub.SrcEnv.InjectFault = SensorHub.SrcPmu.InjectFault;
                    App.Toast(SensorHub.SrcPmu.InjectFault ? "Fault injected: watch failover" : "Fault cleared: auto recovery", Theme.Bad);
                }
                if (Input.TapIn(216, 176, 96, 28)) App.ShowFps = !App.ShowFps;
            }
        }

        private void SetPage(int p)
        {
            _page = p;
            _pageAt = Age;
        }

        public override void Draw(Gfx g)
        {
            g.VGradient(0, 0, Gfx.W, Gfx.H, Theme.BgTop, Theme.BgBottom);

            int tap = -1;
            switch (_page)
            {
                case 0: DrawGauges(g); break;
                case 1: DrawTrends(g); break;
                case 2: DrawPower(g); break;
                default: DrawHealth(g); break;
            }

            tap = Ui.Tabs(g, Tabs, _page, 214, 26, Theme.Accent);
            if (tap >= 0 && tap != _page) SetPage(tap);

            Ui.Header(g, "DASHBOARD", Theme.Accent, true);
            // mode pill
            bool demo = SensorHub.DemoMode;
            g.Round(206, 5, 46, 16, 8, demo ? Theme.Warn : Theme.Good);
            g.PTextC(demo ? "DEMO" : "AUTO", 229, 10, 1, Theme.Black);
        }

        // ------------------------------------------------------------------ gauges
        private void DrawGauges(Gfx g)
        {
            int slide = FMath.EaseOut((int)FMath.Clamp((int)((Age - _pageAt) * 1024 / 400), 0, 1024));
            for (int i = 0; i < 4; i++)
            {
                int gx = (i % 2) * 160;
                int gy = 30 + (i / 2) * 92;
                int off = (1024 - slide) * (i % 2 == 0 ? -60 : 60) >> 10;
                DrawGauge(g, gx + off, gy, i);
            }
        }

        private void DrawGauge(Gfx g, int x, int y, int i)
        {
            Metric m = _gauges[i];
            g.RoundA(x + 4, y + 2, 152, 88, 10, Theme.Panel, 200);
            g.RoundFrame(x + 4, y + 2, 152, 88, 10, Theme.PanelEdge);

            int cx = x + 50, cy = y + 48, r = 32;
            int n = 22;
            int lit = m.Norm(_disp[i]) * n >> 10;
            const int a0 = 384, sweep = 768;
            for (int k = 0; k <= n; k++)
            {
                int a = a0 + sweep * k / n;
                int px = cx + (FMath.Cos(a) * r >> 10);
                int py = cy + (FMath.Sin(a) * r >> 10);
                Color c;
                if (k <= lit)
                {
                    int t = k * 256 / n;
                    c = i == 0 ? Theme.Mix(Theme.Bad, Theme.Good, t) : Theme.Mix(Theme.Accent, Theme.Bad, t);
                    g.Circle(px, py, 3, c);
                }
                else
                {
                    g.Circle(px, py, 2, Theme.DarkGray);
                }
            }
            // glow on tip
            int ta = a0 + sweep * lit / n;
            g.CircleA(cx + (FMath.Cos(ta) * r >> 10), cy + (FMath.Sin(ta) * r >> 10), 7, Theme.White, 60);

            string val = m.Format(_disp[i]);
            g.PTextC(val, cx, cy - 8, 2, Theme.Text);
            g.PTextC(m.Unit, cx, cy + 10, 1, Theme.TextDim);

            // right side info
            g.PText(_gLabels[i], x + 92, y + 12, 1, Theme.TextDim);
            g.PText(m.Format(), x + 92, y + 26, 2, Theme.White);
            double mn = 9999, mx = -9999;
            for (int k = 0; k < m.Count; k++)
            {
                double v = m.At(k);
                if (v < mn) mn = v;
                if (v > mx) mx = v;
            }
            if (m.Count > 0)
            {
                g.PText("min " + m.Format(mn), x + 92, y + 48, 1, Theme.TextDim);
                g.PText("max " + m.Format(mx), x + 92, y + 58, 1, Theme.TextDim);
            }
            if (i == 0 && !SensorHub.BatteryPresent && !m.Simulated) Ui.Badge(g, x + 92, y + 72, "NO BAT", Theme.Accent);
            else Ui.Badge(g, x + 92, y + 72, m.Simulated ? "SIM" : "LIVE", m.Simulated ? Theme.Warn : Theme.Good);
        }

        // ------------------------------------------------------------------ trends
        private void DrawTrends(Gfx g)
        {
            for (int i = 0; i < _trends.Length; i++)
            {
                Ui.SmallButton(g, 4 + i * 52, 31, 50, 18, _tLabels[i], Theme.Accent, i == _trend);
            }

            Metric m = _trends[_trend];
            int cx = 34, cy = 58, cw = 280, ch = 120;
            g.RoundA(cx - 30, cy - 4, cw + 34, ch + 30, 8, Theme.Panel, 190);

            double mn = 1e9, mx = -1e9, sum = 0;
            int cnt = m.Count;
            for (int k = 0; k < cnt; k++)
            {
                double v = m.At(k);
                if (v < mn) mn = v;
                if (v > mx) mx = v;
                sum += v;
            }
            if (cnt == 0) { mn = m.Min; mx = m.Max; }
            double pad = (mx - mn) * 0.15 + 0.05;
            double lo = mn - pad, hi = mx + pad;

            // grid
            for (int k = 0; k <= 4; k++)
            {
                int y = cy + ch * k / 4;
                g.HLine(cx, y, cw, Theme.DarkGray);
                double v = hi - (hi - lo) * k / 4;
                g.PTextR(m.Format(v), cx - 3, y - 3, 1, Theme.TextFaint);
            }

            if (cnt > 1)
            {
                int px = 0, py = 0;
                Color line = m.Simulated ? Theme.Warn : Theme.Accent;
                Color fill = Theme.Dim(line, 70);
                for (int k = 0; k < cnt; k++)
                {
                    double v = m.At(k);
                    int x = cx + (Metric.HistLen - cnt + k) * cw / Metric.HistLen;
                    int y = cy + ch - (int)((v - lo) / (hi - lo) * ch);
                    y = FMath.Clamp(y, cy, cy + ch);
                    g.Rect(x, y, 3, cy + ch - y, fill);
                    if (k > 0) { g.Line(px, py, x, y, line); g.Line(px, py - 1, x, y - 1, line); }
                    px = x; py = y;
                }
                // live point
                int pulse = 3 + ((int)(Age / 120) % 3);
                g.CircleFrame(px, py, pulse + 2, Theme.White);
                g.Circle(px, py, 3, line);
            }
            else
            {
                g.TextC("Collecting samples...", 160, cy + 50, Theme.TextDim);
            }

            double avg = cnt > 0 ? sum / cnt : 0;
            int sy = cy + ch + 8;
            g.PText("NOW " + m.Format() + m.Unit, 10, sy, 1, Theme.Text);
            g.PText("MIN " + (cnt > 0 ? m.Format(mn) : "-"), 100, sy, 1, Theme.TextDim);
            g.PText("MAX " + (cnt > 0 ? m.Format(mx) : "-"), 160, sy, 1, Theme.TextDim);
            g.PText("AVG " + (cnt > 0 ? m.Format(avg) : "-"), 220, sy, 1, Theme.TextDim);
            Ui.Badge(g, 284, 34 + 22, m.Simulated ? "SIM" : "LIVE", m.Simulated ? Theme.Warn : Theme.Good);
        }

        // ------------------------------------------------------------------ power
        private void DrawPower(Gfx g)
        {
            int bx = 18, by = 46, bw = 76, bh = 150;
            g.Round(bx + bw / 2 - 14, by - 8, 28, 10, 3, Theme.TextDim);
            g.Round(bx, by, bw, bh, 12, Theme.TextDim);
            g.Round(bx + 4, by + 4, bw - 8, bh - 8, 9, Theme.Black);
            int pct = FMath.Clamp((int)_batDisp, 0, 100);
            int fh = (bh - 14) * pct / 100;
            Color c = pct > 50 ? Theme.Good : (pct > 20 ? Theme.Warn : Theme.Bad);
            if (fh > 4)
            {
                g.B.DrawRectangle(c, 1, bx + 7, by + bh - 7 - fh, bw - 14, fh, 6, 6, Theme.Mix(c, Theme.White, 80), bx + 7, 0, Theme.Dim(c, 140), bx + bw - 7, 0, Gfx.Opaque);
                // liquid wave on top
                int wy = by + bh - 7 - fh;
                for (int k = 0; k < bw - 16; k += 4)
                {
                    int o = FMath.Sin((int)(Age / 2) + k * 30) * 2 >> 10;
                    g.Rect(bx + 8 + k, wy + o - 1, 4, 3, Theme.Mix(c, Theme.White, 120));
                }
            }
            // bubbles when charging
            if (SensorHub.Charging || !SensorHub.BatteryPresent)
            {
                for (int k = 0; k < 5; k++)
                {
                    int t = (int)((Age / 8 + k * 53) % 120);
                    int yb = by + bh - 10 - t;
                    if (yb > by + bh - 7 - fh)
                        g.CircleFrame(bx + 16 + (k * 13) % (bw - 30), yb, 2 + k % 2, Theme.White);
                }
                // bolt
                int cx = bx + bw / 2, cy = by + bh / 2;
                Color bolt = Theme.Yellow;
                g.Triangle(cx + 6, cy - 26, cx - 12, cy + 4, cx + 2, cy + 2, bolt);
                g.Triangle(cx - 6, cy + 26, cx + 12, cy - 4, cx - 2, cy - 2, bolt);
            }
            g.PTextCShadow(SensorHub.BatteryPresent ? pct + "%" : "EXT", bx + bw / 2, by + bh + 4, 2, Theme.Text, Theme.Black);

            // info rows
            int x = 110, y = 34;
            Row(g, x, y, "Battery", SensorHub.BatV, Theme.Good); y += 30;
            Row(g, x, y, "Bat current", SensorHub.BatI, SensorHub.BatI.Value >= 0 ? Theme.Good : Theme.Orange); y += 30;
            Row(g, x, y, "USB / VIN", SensorHub.VbusV, Theme.Accent); y += 30;
            Row(g, x, y, "Input current", SensorHub.VbusI, Theme.Accent); y += 30;
            Row(g, x, y, "Power", SensorHub.Power, Theme.Accent2); y += 30;

            string src = SensorHub.ExternalPower ? (SensorHub.Charging ? "USB - CHARGING" : "EXTERNAL POWER") : "ON BATTERY";
            if (!SensorHub.BatteryPresent) src = "EXTERNAL (NO BATTERY)";
            g.PText(src, x, y + 2, 1, SensorHub.ExternalPower ? Theme.Good : Theme.Warn);
        }

        private void Row(Gfx g, int x, int y, string label, Metric m, Color c)
        {
            g.PText(label, x, y, 1, Theme.TextDim);
            string v = m.Format() + " " + m.Unit;
            g.PTextR(v, 312, y - 1, 1, Theme.Text);
            if (m.Simulated) g.PText("sim", x + 80, y, 1, Theme.Warn);
            Ui.Bar(g, x, y + 11, 202, 6, m.Norm(m.Value), c);
        }

        // ------------------------------------------------------------------ health
        private void DrawHealth(Gfx g)
        {
            SensorSource[] srcs = new SensorSource[] { SensorHub.SrcPmu, SensorHub.SrcEnv, SensorHub.SrcSys };
            int y = 32;
            for (int i = 0; i < srcs.Length; i++)
            {
                SensorSource s = srcs[i];
                Color c;
                switch (s.Status)
                {
                    case SensorSource.StOk: c = Theme.Good; break;
                    case SensorSource.StRetry: c = Theme.Warn; break;
                    case SensorSource.StFault: c = Theme.Bad; break;
                    default: c = Theme.Accent3; break;
                }
                g.RoundA(6, y, 308, 44, 8, Theme.Panel, 200);
                // status lamp with blink on fault
                bool blink = s.Status != SensorSource.StFault || (Age / 300) % 2 == 0;
                g.CircleA(22, y + 15, 9, c, 70);
                if (blink) g.Circle(22, y + 15, 5, c);
                g.PText(s.Name, 36, y + 6, 1, Theme.Text);
                Ui.Badge(g, 250, y + 4, s.Status == SensorSource.StFault ? "FALLBACK" : s.StatusText, c);
                g.PText("ok " + s.OkCount + "  err " + s.ErrCount + "  recovered " + s.Recoveries, 36, y + 18, 1, Theme.TextDim);
                string le = s.LastError;
                if (le.Length > 44) le = le.Substring(0, 44);
                g.PText(le, 36, y + 30, 1, s.ErrCount > 0 ? Theme.Orange : Theme.TextFaint);
                y += 47;
            }

            Ui.SmallButton(g, 8, 176, 96, 28, "RESCAN", Theme.Accent, false);
            Ui.SmallButton(g, 112, 176, 96, 28, SensorHub.SrcPmu.InjectFault ? "CLEAR FAULT" : "INJECT FAULT", Theme.Bad, SensorHub.SrcPmu.InjectFault);
            Ui.SmallButton(g, 216, 176, 96, 28, "FPS " + App.Fps, Theme.Good, App.ShowFps);
            g.PText("app errors " + App.ErrorCount, 8, 207 - 1, 1, Theme.TextFaint);
        }
    }
}
