using System;
using System.Diagnostics;
using System.Threading;
using BMC.M5ToughDemo.Core;
using BMC.M5ToughDemo.Hardware;
using BMC.M5ToughDemo.Net;
using BMC.M5ToughDemo.Scenes;

namespace BMC.M5ToughDemo
{
    /// <summary>
    /// TOUGH OS - by Gravicode Studios (lead: Kang Fadhil)
    /// Dashboard, realtime info, games, virtual pet, animation gallery and board info
    /// for the M5Stack Tough running .NET nanoFramework.
    /// </summary>
    public class Program
    {
        public static void Main()
        {
            Log.W(Config.AppName + " " + Config.AppVersion + " starting");
            try
            {
                FMath.Seed((uint)(DateTime.UtcNow.Ticks ^ Environment.TickCount64));
            }
            catch { }

            Board.Init();
            if (Board.Screen == null)
            {
                // Without a display there is nothing useful to show; keep the CLR alive for diagnostics.
                Log.W("No display available: " + Board.InitLog);
                Thread.Sleep(Timeout.Infinite);
            }

            var g = new Gfx(Board.Screen, Board.Font);
            App.Init(g);
            App.HomeFactory = CreateHome;
            App.GamesFactory = CreateGames;
            App.GalleryFactory = CreateGallery;
            if (Config.Benchmark) { try { GfxBench.Run(g, App.BgBitmap); } catch (Exception ex) { Log.W("bench: " + ex.Message); } App.BenchFactory = BenchScene; }

            Log.W("PSRAM=" + Board.PsramOk + " gfxheap=" + Board.GraphicsHeap + " bgcache=" + (App.BgBitmap != null) +
                            " touch=" + Board.TouchOk + " pmu=" + Board.PmuOk + " rtc=" + Board.RtcOk);

            if (!BenchNoBg) try { SensorHub.Start(); } catch (Exception ex) { Board.Log("SensorHub: " + ex.Message); }
            if (!BenchNoBg) try { NetService.Start(); } catch (Exception ex) { Board.Log("NetService: " + ex.Message); }

            while (true)
            {
                try
                {
                    App.Run(new SplashScene());
                }
                catch (Exception ex)
                {
                    // Last line of defence: the main loop itself should never throw, but if it does restart it.
                    Log.W("Main loop fault: " + ex.Message);
                    Thread.Sleep(500);
                }
            }
        }

        private const bool BenchNoBg = false;

        private static Scene CreateHome() { return new MainMenuScene(); }

        private static Scene CreateGames() { return new GamesMenuScene(); }

        private static Scene CreateGallery() { return new GalleryScene(); }

        private static Scene BenchScene(int i)
        {
            switch (i % 22)
            {
                case 0: return new MainMenuScene();
                case 1: return new DashboardScene();
                case 2: return new RealtimeScene();
                case 3: return new GamesMenuScene();
                case 4: return new PetScene();
                case 5: return new GalleryScene();
                case 6: return new InfoScene();
                case 7: return new Games.TicTacToeGame();
                case 8: return new Games.ReversiGame();
                case 9: return new Games.FourRowGame();
                case 10: return new Games.MemoryGame();
                case 11: return new Games.SnakeGame();
                case 12: return new Games.BricksGame();
                case 13: return new Games.SkyHopGame();
                case 14: return new Games.StarDefenderGame();
                default: return new Savers.SaverScene((i - 15) * 2 % 12, false);
            }
        }
    }
}
