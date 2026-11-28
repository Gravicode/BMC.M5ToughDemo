using System;
using System.Diagnostics;
using System.Drawing;
using Iot.Device.Axp192;
using nanoFramework.Hardware.Esp32;
using nanoFramework.M5Stack;
using nanoFramework.UI;

using BMC.M5ToughDemo.Core;

namespace BMC.M5ToughDemo.Hardware
{
    /// <summary>
    /// Hardware bring-up with graceful degradation: every subsystem is initialised
    /// independently so one failure never prevents the app from starting.
    /// </summary>
    public static class Board
    {
        public static bool ScreenOk;
        public static bool TouchOk;
        public static bool PmuOk;
        public static bool RtcOk;
        public static bool PsramOk;
        public static int GraphicsHeap;
        public static Bitmap Screen;
        public static Font Font;
        public static string InitLog = "";
        public static long BootTicks;
        public static int Brightness = 80;

        private static int _touchErrors;

        public static void Init()
        {
            BootTicks = Environment.TickCount64;

            // PSRAM check decides how much graphics memory we can afford.
            uint total = 0, free = 0, largest = 0;
            try
            {
                NativeMemory.GetMemoryInfo(NativeMemory.MemoryType.SpiRam, out total, out free, out largest);
                PsramOk = total > 1024 * 1024;
            }
            catch (Exception ex) { Log("PSRAM query: " + ex.Message); }

            int alloc = PsramOk ? 2 * 1024 * 1024 : 320 * 240 * 2 * 2;
            // keep 256 KB of the largest PSRAM block for other native users (network buffers etc.)
            if (PsramOk && largest > 0 && alloc > (int)largest - 256 * 1024) alloc = (int)largest - 256 * 1024;
            if (alloc < 320 * 240 * 2 * 2) alloc = 320 * 240 * 2 * 2;

            try
            {
                Tough.InitializeScreen(alloc);
                GraphicsHeap = alloc;
                ScreenOk = true;
            }
            catch (Exception ex)
            {
                Log("Screen(" + alloc + "): " + ex.Message);
                try
                {
                    Tough.InitializeScreen(nanoFramework.M5Stack.Screen.DefaultMemoryAllocationBitmap);
                    GraphicsHeap = nanoFramework.M5Stack.Screen.DefaultMemoryAllocationBitmap;
                    ScreenOk = true;
                }
                catch (Exception ex2) { Log("Screen fallback: " + ex2.Message); }
            }

            try { Font = nanoFramework.M5Stack.Console.Font; }
            catch (Exception ex) { Log("Font: " + ex.Message); }

            // Same approach as the official Graphics samples: use the native full screen bitmap.
            try
            {
                Screen = DisplayControl.FullScreen;
            }
            catch (Exception ex)
            {
                Log("FullScreen: " + ex.Message);
            }
            if (Screen == null)
            {
                try { Screen = new Bitmap(DisplayControl.ScreenWidth, DisplayControl.ScreenHeight); }
                catch (Exception ex) { Log("Bitmap: " + ex.Message); }
            }

            try
            {
                var p = Tough.Power;
                PmuOk = p != null;
                if (PmuOk)
                {
                    try { p.AdcPinEnabled = AdcPinEnabled.All; } catch { }
                    try { p.EnableCoulombCounter(); } catch { }
                }
            }
            catch (Exception ex) { Log("PMU: " + ex.Message); }

            try
            {
                var rtc = Tough.RealTimeClock;
                RtcOk = rtc != null;
            }
            catch (Exception ex) { Log("RTC: " + ex.Message); }

            try
            {
                var tc = Tough.TouchController;
                TouchOk = tc != null;
                // The library's interrupt thread reads (and clears) the controller, so polling
                // GetNumberPoints() from here always saw 0: take the points from its event instead.
                if (TouchOk) Tough.TouchEvent += OnTouch;
            }
            catch (Exception ex) { Log("Touch: " + ex.Message); }

            SetBrightness(Brightness);
        }

        public static void Log(string msg)
        {
            Core.Log.W("[Board] " + msg);
            InitLog = InitLog.Length > 400 ? msg : InitLog + msg + "\n";
        }

        private static bool _evDown, _evSeen;
        private static int _evX, _evY;
        private static long _evTime;

        private static void OnTouch(object sender, nanoFramework.Tough.TouchEventArgs e)
        {
            _evSeen = true;
            _evTime = Environment.TickCount64;
            // the library reports a lift either as TouchGone or as a (0,0) "touch"
            if (((int)e.TouchEventCategory & (int)nanoFramework.Tough.TouchEventCategory.TouchGone) != 0 || (e.X == 0 && e.Y == 0))
            {
                _evDown = false;
                return;
            }
            _evX = e.X;
            _evY = e.Y;
            _evDown = true;
        }

        /// <summary>Read the primary touch point. Returns false when not touched or on error.</summary>
        public static bool ReadTouch(out int x, out int y)
        {
            x = 0; y = 0;
            if (!TouchOk) return false;
            if (_evSeen)
            {
                // safety: a lost "gone" event must not leave the finger stuck down forever
                if (_evDown && Environment.TickCount64 - _evTime > 1500) _evDown = false;
                x = _evX; y = _evY;
                return _evDown;
            }
            try
            {
                var tc = Tough.TouchController;
                if (tc.GetNumberPoints() == 0) return false;
                var dp = tc.GetDoublePoints();
                var p = dp.Point1;
                if (p == null) return false;
                x = p.X;
                y = p.Y;
                if (x < 0 || y < 0 || x > 400 || y > 300) return false;
                _touchErrors = 0;
                return true;
            }
            catch
            {
                // Transient I2C errors are ignored; persistent errors disable touch polling briefly.
                _touchErrors++;
                if (_touchErrors > 50)
                {
                    _touchErrors = 0;
                    Log("Touch reset after repeated errors");
                }
                return false;
            }
        }

        public static void SetBrightness(int pct)
        {
            Brightness = pct < 10 ? 10 : (pct > 100 ? 100 : pct);
            try { nanoFramework.M5Stack.Screen.BrightnessPercentage = (byte)Brightness; }
            catch (Exception ex) { Log("Brightness: " + ex.Message); }
        }

        public static long UptimeMs { get { return Environment.TickCount64 - BootTicks; } }

        public static DateTime ReadRtc(out bool ok)
        {
            ok = false;
            try
            {
                if (RtcOk)
                {
                    var d = Tough.RealTimeClock.DateTime;
                    ok = true;
                    return d;
                }
            }
            catch { }
            return DateTime.UtcNow;
        }

        public static void WriteRtc(DateTime utc)
        {
            try { if (RtcOk) Tough.RealTimeClock.DateTime = utc; }
            catch (Exception ex) { Log("RTC write: " + ex.Message); }
        }
    }
}
