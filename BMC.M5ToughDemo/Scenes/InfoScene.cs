using System;
using System.Drawing;
using BMC.M5ToughDemo.Core;
using BMC.M5ToughDemo.Hardware;
using BMC.M5ToughDemo.Net;
using nanoFramework.Hardware.Esp32;
using nanoFramework.Runtime.Native;

namespace BMC.M5ToughDemo.Scenes
{
    /// <summary>
    /// Board specs, runtime / memory status and credits.
    /// </summary>
    public class InfoScene : Scene
    {
        private static readonly string[] Tabs = new string[] { "BOARD", "SYSTEM", "MEMORY", "ABOUT" };
        private int _page;
        private long _pageAt;
        private long _nextMem;
        private uint _intTotal, _intFree, _intLargest, _psTotal, _psFree, _psLargest, _managedFree;
        private string _ver = "?", _target = "?", _platform = "?", _oem = "?", _fp = "?";
        private long _rebootHold;
        private string _lastGc = "";

        public override string Title { get { return "Info"; } }

        public override Scene Parent() { return new MainMenuScene(); }

        public override void Enter()
        {
            try { _ver = SystemInfo.Version.ToString(); } catch { }
            try { _target = SystemInfo.TargetName; } catch { }
            try { _platform = SystemInfo.Platform; } catch { }
            try { _oem = SystemInfo.OEMString; } catch { }
            try
            {
                switch (SystemInfo.FloatingPointSupport)
                {
                    case SystemInfo.FloatingPoint.DoublePrecisionHardware: _fp = "Double HW"; break;
                    case SystemInfo.FloatingPoint.DoublePrecisionSoftware: _fp = "Double SW"; break;
                    case SystemInfo.FloatingPoint.SinglePrecisionHardware: _fp = "Single HW"; break;
                    case SystemInfo.FloatingPoint.SinglePrecisionSoftware: _fp = "Single SW"; break;
                    default: _fp = "None"; break;
                }
            }
            catch { }
            ReadMem();
        }

        private void ReadMem()
        {
            try { NativeMemory.GetMemoryInfo(NativeMemory.MemoryType.Internal, out _intTotal, out _intFree, out _intLargest); } catch { }
            try { NativeMemory.GetMemoryInfo(NativeMemory.MemoryType.SpiRam, out _psTotal, out _psFree, out _psLargest); } catch { }
            try { _managedFree = (uint)(SensorHub.Heap.Value * 1024); } catch { }
        }

        public override void Update(int dt)
        {
            if (Ui.BackTapped()) { App.GoHome(); return; }
            if (Input.Swipe == Input.SwipeLeft && _page < 3) { _page++; _pageAt = Age; }
            else if (Input.Swipe == Input.SwipeRight && _page > 0 && Input.StartX >= 40) { _page--; _pageAt = Age; }

            if (Age > _nextMem) { _nextMem = Age + 1000; ReadMem(); }

            if (_page == 1)
            {
                if (Input.IsHeld && Input.In(Input.StartX, Input.StartY, 100, 150, 200, 30))
                {
                    int pct = (Input.X - 110) * 100 / 180;
                    pct = FMath.Clamp(pct, 10, 100);
                    if (pct != Board.Brightness) Board.SetBrightness(pct);
                }
                if (Input.HoldIn(220, 184, 92, 24))
                {
                    if (_rebootHold == 0) _rebootHold = Age;
                    if (Age - _rebootHold > 1500)
                    {
                        Storage.Save(true);
                        Power.RebootDevice();
                    }
                }
                else _rebootHold = 0;
            }
            else if (_page == 2)
            {
                if (Input.TapIn(214, 186, 98, 24))
                {
                    uint before = 0, after = 0;
                    try
                    {
                        before = nanoFramework.Runtime.Native.GC.Run(false);
                        after = nanoFramework.Runtime.Native.GC.Run(true);
                    }
                    catch { }
                    _lastGc = "GC: " + (after / 1024) + " KB free";
                    App.Toast("Heap compacted, " + (after / 1024) + " KB free", Theme.Good);
                    ReadMem();
                }
            }
        }

        public override void Draw(Gfx g)
        {
            Ui.Backdrop(g, Age, Color.FromArgb(70, 140, 255));
            switch (_page)
            {
                case 0: DrawBoard(g); break;
                case 1: DrawSystem(g); break;
                case 2: DrawMemory(g); break;
                default: DrawAbout(g); break;
            }
            int t = Ui.Tabs(g, Tabs, _page, 214, 26, Color.FromArgb(90, 160, 255));
            if (t >= 0 && t != _page) { _page = t; _pageAt = Age; }
            Ui.Header(g, "INFO", Color.FromArgb(90, 160, 255), true);
        }

        private void KV(Gfx g, int x, int y, string k, string v, int idx)
        {
            int slide = FMath.EaseOut(FMath.Clamp((int)((Age - _pageAt - idx * 40) * 1024 / 350), 0, 1024));
            int ox = (1024 - slide) * 40 >> 10;
            g.PText(k, x + ox, y, 1, Theme.TextDim);
            g.PText(v, x + 92 + ox, y, 1, Theme.Text);
        }

        private void DrawBoard(Gfx g)
        {
            Ui.Panel(g, 6, 30, 308, 180);
            int y = 38, i = 0;
            KV(g, 14, y, "Board", "M5Stack Tough (IP65)", i++); y += 13;
            KV(g, 14, y, "MCU", "ESP32-D0WDQ6-V3 rev3.1", i++); y += 13;
            KV(g, 14, y, "CPU", "Xtensa LX6 dual core 240MHz", i++); y += 13;
            KV(g, 14, y, "Flash", "16 MB", i++); y += 13;
            KV(g, 14, y, "PSRAM", _psTotal > 0 ? (_psTotal / 1024 / 1024) + " MB detected" : "not detected", i++); y += 13;
            KV(g, 14, y, "Display", "2.0in IPS 320x240 ILI9342C", i++); y += 13;
            KV(g, 14, y, "Touch", "CHSC6540 capacitive" + (Board.TouchOk ? " [ok]" : " [!]"), i++); y += 13;
            KV(g, 14, y, "PMU", "AXP192" + (Board.PmuOk ? " [ok]" : " [!]"), i++); y += 13;
            KV(g, 14, y, "RTC", "PCF8563 / BM8563" + (Board.RtcOk ? " [ok]" : " [!]"), i++); y += 13;
            KV(g, 14, y, "Wireless", "WiFi 802.11 b/g/n + BLE 4.2", i++); y += 13;
            KV(g, 14, y, "Ports", "Grove A (I2C G32/G33), SD, USB-C", i++); y += 13;
            KV(g, 14, y, "Ambient", SensorHub.SrcEnv.Status == SensorSource.StOk ? "SHT30 on Grove [ok]" : "no ENV unit (simulated)", i++); y += 13;
            KV(g, 14, y, "Graphics", (Board.GraphicsHeap / 1024) + " KB heap", i++);
        }

        private void DrawSystem(Gfx g)
        {
            Ui.Panel(g, 6, 30, 308, 112);
            int y = 38, i = 0;
            KV(g, 14, y, "nanoCLR", _ver, i++); y += 13;
            KV(g, 14, y, "Target", _target, i++); y += 13;
            KV(g, 14, y, "Platform", _platform, i++); y += 13;
            KV(g, 14, y, "OEM", _oem.Length > 30 ? _oem.Substring(0, 30) : _oem, i++); y += 13;
            KV(g, 14, y, "Float", _fp, i++); y += 13;
            long up = Board.UptimeMs / 1000;
            KV(g, 14, y, "Uptime", (up / 3600) + "h " + (up / 60 % 60) + "m " + (up % 60) + "s", i++); y += 13;
            KV(g, 14, y, "Frame", App.Fps + " fps  " + App.FrameMs + " ms  err " + App.ErrorCount, i++); y += 13;
            KV(g, 14, y, "Network", NetService.State == NetService.StOnline ? NetService.Ip : "offline", i++);

            // brightness slider
            g.PText("BRIGHTNESS", 14, 158, 1, Theme.TextDim);
            int x0 = 110, w = 180;
            g.Round(x0, 156, w, 10, 5, Theme.DarkGray);
            int fw = w * Board.Brightness / 100;
            g.HGradient(x0, 156, fw, 10, Theme.Accent3, Theme.Yellow);
            g.Ball(x0 + fw, 161, 8, Theme.White, Theme.TextDim);
            g.PTextR(Board.Brightness + "%", 312, 172, 1, Theme.Text);

            // reboot hold button
            int p = _rebootHold > 0 ? FMath.Clamp((int)((Age - _rebootHold) * 1024 / 1500), 0, 1024) : 0;
            g.RoundA(220, 184, 92, 24, 6, Theme.Panel, 220);
            if (p > 0) g.Round(220, 184, 92 * p >> 10, 24, 6, Theme.Bad);
            g.RoundFrame(220, 184, 92, 24, 6, Theme.Bad);
            g.PTextC("HOLD REBOOT", 266, 193, 1, Theme.Text);
            g.PText(Storage.Available ? "Storage I:\\ ok" : "Storage unavailable", 14, 192, 1, Theme.TextFaint);
        }

        private void MemBlock(Gfx g, int x, int y, string name, uint total, uint free, uint largest, Color c)
        {
            Ui.Panel(g, x, y, 150, 86);
            g.PText(name, x + 8, y + 6, 1, Theme.TextDim);
            int cx = x + 36, cy = y + 50, r = 24;
            int used1024 = total > 0 ? (int)((long)(total - free) * 1024 / total) : 0;
            g.ArcThick(cx, cy, r - 6, r, 0, 1023, 48, Theme.DarkGray);
            if (used1024 > 0) g.ArcThick(cx, cy, r - 6, r, 768, 768 + used1024, FMath.Max(2, used1024 * 48 >> 10), c);
            g.PTextC((used1024 * 100 >> 10) + "%", cx, cy - 3, 1, Theme.Text);
            g.PText("total", x + 70, y + 24, 1, Theme.TextFaint);
            g.PText((total / 1024) + "K", x + 70, y + 33, 1, Theme.Text);
            g.PText("free", x + 70, y + 46, 1, Theme.TextFaint);
            g.PText((free / 1024) + "K", x + 70, y + 55, 1, Theme.Good);
            g.PText("block " + (largest / 1024) + "K", x + 70, y + 70, 1, Theme.TextDim);
        }

        private void DrawMemory(Gfx g)
        {
            MemBlock(g, 6, 30, "INTERNAL RAM", _intTotal, _intFree, _intLargest, Theme.Accent);
            MemBlock(g, 164, 30, "PSRAM", _psTotal, _psFree, _psLargest, Theme.Accent2);

            Ui.Panel(g, 6, 120, 308, 62);
            g.PText("MANAGED HEAP (nanoCLR)", 14, 126, 1, Theme.TextDim);
            g.PTextShadow((_managedFree / 1024) + " KB", 14, 140, 3, Theme.White, Theme.Black);
            g.PText("free", 14 + PixelFont.Width((_managedFree / 1024) + " KB", 3) + 6, 154, 1, Theme.TextDim);
            // heap history sparkline
            Metric m = SensorHub.Heap;
            int sx = 160, sy = 134, sw = 148, sh = 40;
            double mx = 1;
            for (int k = 0; k < m.Count; k++) if (m.At(k) > mx) mx = m.At(k);
            for (int k = 0; k < m.Count; k++)
            {
                int h = (int)(m.At(k) / mx * sh);
                g.Rect(sx + k * sw / Metric.HistLen, sy + sh - h, 1, h, Theme.Dim(Theme.Good, 200));
            }
            g.PText(_lastGc, 14, 192, 1, Theme.Good);
            Ui.SmallButton(g, 214, 186, 98, 24, "RUN GC", Theme.Good, false);
        }

        private void DrawAbout(Gfx g)
        {
            // rotating cube
            int cx = 70, cy = 100;
            int ay = (int)(Age / 6), ax = (int)(Age / 9);
            int[] px = new int[8], py = new int[8];
            for (int i = 0; i < 8; i++)
            {
                int x = (i & 1) != 0 ? 30 : -30;
                int y = (i & 2) != 0 ? 30 : -30;
                int z = (i & 4) != 0 ? 30 : -30;
                int x1 = (x * FMath.Cos(ay) - z * FMath.Sin(ay)) >> 10;
                int z1 = (x * FMath.Sin(ay) + z * FMath.Cos(ay)) >> 10;
                int y1 = (y * FMath.Cos(ax) - z1 * FMath.Sin(ax)) >> 10;
                int z2 = (y * FMath.Sin(ax) + z1 * FMath.Cos(ax)) >> 10;
                int d = 160 + z2;
                px[i] = cx + x1 * 150 / d;
                py[i] = cy + y1 * 150 / d;
            }
            int[] edges = new int[] { 0, 1, 1, 3, 3, 2, 2, 0, 4, 5, 5, 7, 7, 6, 6, 4, 0, 4, 1, 5, 2, 6, 3, 7 };
            for (int e = 0; e < edges.Length; e += 2)
            {
                Color c = Theme.Rainbow[(e * 10 + (int)(Age / 10)) & 255];
                g.ThickLine(px[edges[e]], py[edges[e]], px[edges[e + 1]], py[edges[e + 1]], c, 2);
            }
            for (int i = 0; i < 8; i++) g.Circle(px[i], py[i], 3, Theme.White);
            // orbit particles
            for (int k = 0; k < 12; k++)
            {
                int a = (int)(Age / 4) + k * 85;
                int r = 50 + (k % 3) * 6;
                g.Circle(cx + (FMath.Cos(a) * r >> 10), cy + (FMath.Sin(a) * r / 3 >> 10) + 4, 1 + k % 2, Theme.Accent);
            }

            int x0 = 140;
            g.PText("DIBUAT OLEH", x0, 40, 1, Theme.TextDim);
            int hue = (int)(Age / 12);
            string studio = "GRAVICODE";
            for (int i = 0; i < studio.Length; i++)
            {
                int wy = FMath.Sin((int)(Age / 2) + i * 80) * 3 >> 10;
                g.PTextShadow(studio[i].ToString(), x0 + i * 18, 54 + wy, 3, Theme.Hsv(hue + i * 25, 200, 255), Theme.Black);
            }
            g.PText("S T U D I O S", x0 + 2, 82, 2, Theme.White);
            g.HGradient(x0, 102, 170, 2, Theme.Accent, Theme.Accent2);
            g.PText("DIPIMPIN OLEH", x0, 112, 1, Theme.TextDim);
            g.PTextShadow(Config.Lead.ToUpper(), x0, 124, 2, Theme.Gold, Theme.Black);

            Ui.Panel(g, 6, 160, 308, 50);
            g.PText(Config.AppName + " v" + Config.AppVersion + "  -  C# on .NET nanoFramework", 14, 167, 1, Theme.Text);
            g.PText("Dashboard | Realtime | Games | Pet | Gallery", 14, 180, 1, Theme.TextDim);
            g.PText("(c) 2026 " + Config.Studio + ". All rights reserved.", 14, 193, 1, Theme.TextFaint);
        }
    }
}
