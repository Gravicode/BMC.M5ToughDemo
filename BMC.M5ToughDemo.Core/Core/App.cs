using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using BMC.M5ToughDemo.Hardware;
using nanoFramework.UI;

namespace BMC.M5ToughDemo.Core
{
    /// <summary>
    /// Scene manager and main loop with crash containment:
    /// an exception inside a scene never kills the app, it is reported and the
    /// user is moved to a safe scene. Repeated crash storms trigger a soft reboot.
    /// </summary>
    public static class App
    {
        public delegate Scene SceneFactory();

        public static Gfx G;
        public static Bitmap BgBitmap;
        public static Gfx BgG;
        public static long Now;
        public static int Fps;
        public static int FrameMs;
        public static int ErrorCount;
        public static string LastError = "-";
        public static bool ShowFps;
        public static SceneFactory HomeFactory;
        public static SceneFactory GamesFactory;
        public static SceneFactory GalleryFactory;

        /// <summary>Create a scene from a factory, falling back to home.</summary>
        public static Scene Make(SceneFactory f)
        {
            try { if (f != null) return f(); } catch { }
            try { if (HomeFactory != null) return HomeFactory(); } catch { }
            return null;
        }
        public static int TargetFrameMs = 28;

        public delegate Scene BenchSceneFactory(int index);

        /// <summary>When set, scenes are cycled automatically for profiling.</summary>
        public static BenchSceneFactory BenchFactory;
        private static long _benchAt;
        private static int _benchIdx;
        private static long _pUpd, _pDraw, _pFlush, _pArea;
        private static int _pFrames, _pSecs, _pCalls, _pColors;

        private static Scene _cur;
        private static Scene _next;
        private static string _toast;
        private static long _toastUntil;
        private static Color _toastColor;
        private static readonly long[] _crashTimes = new long[6];
        private static int _crashIdx;
        private static int _sceneCrashes;

        public static Scene Current { get { return _cur; } }

        public static void Init(Gfx g)
        {
            G = g;
            try
            {
                BgBitmap = new Bitmap(Gfx.W, Gfx.H);
                BgG = new Gfx(BgBitmap, g.Font);
            }
            catch (Exception ex)
            {
                // Not enough graphics memory: scenes fall back to drawing backgrounds every frame.
                Board.Log("No bg cache: " + ex.Message);
                BgBitmap = null;
                BgG = null;
            }
        }

        public static void Go(Scene s) { if (s != null) _next = s; }

        public static void GoHome()
        {
            Scene s = null;
            try { if (HomeFactory != null) s = HomeFactory(); } catch { }
            if (s != null) Go(s);
        }

        public static void Toast(string msg, Color c)
        {
            _toast = msg;
            _toastColor = c;
            _toastUntil = Now + 2500;
        }

        public static void Toast(string msg) { Toast(msg, Theme.Accent); }

        public static void Run(Scene first)
        {
            _next = first;
            long last = Environment.TickCount64;
            long fpsT = last;
            int frames = 0;

            while (true)
            {
                long now = Environment.TickCount64;
                int dt = (int)(now - last);
                if (dt > 100) dt = 100;
                if (dt < 1) dt = 1;
                last = now;
                Now = now;

                if (_next != null) SwitchScene();

                Input.Poll(now);

                try
                {
                    if (_cur != null)
                    {
                        long t0 = Environment.TickCount64;
                        Gfx.Calls = 0; Theme.ColorOps = 0;
                        _cur.Age += dt;
                        _cur.Update(dt);
                        long t1 = Environment.TickCount64;
                        if (_next == null)
                        {
                            if (_cur.Layered && BgBitmap != null) DrawLayered();
                            else DrawClassic();
                            long t2 = Environment.TickCount64;
                            _pUpd += t1 - t0; _pDraw += _drawMs; _pFlush += t2 - t1 - _drawMs; _pFrames++;
                            _pCalls += Gfx.Calls; _pColors += Theme.ColorOps; _pArea += _flushArea; _pRestore += _restoreMs; _restoreMs = 0;
                        }
                    }
                    _sceneCrashes = 0;
                }
                catch (OutOfMemoryException)
                {
                    HandleCrash("Out of memory", true);
                }
                catch (Exception ex)
                {
                    HandleCrash(ex.GetType().Name + ": " + ex.Message, false);
                }

                frames++;
                if (now - fpsT >= 1000)
                {
                    Fps = frames;
                    frames = 0;
                    fpsT = now;
                    if (++_pSecs >= 3 && _pFrames > 0 && _cur != null)
                    {
                        Log.W("[Perf] " + _cur.Title + " fps=" + Fps + " upd=" + (_pUpd / _pFrames) + " draw=" + (_pDraw / _pFrames) + " flush=" + (_pFlush / _pFrames) + " ms calls=" + (_pCalls / _pFrames) + " colors=" + (_pColors / _pFrames) + " flushpx=" + (_pArea / _pFrames) + " restore=" + (_pRestore / _pFrames));
                        _pCalls = 0; _pColors = 0; _pArea = 0; _pRestore = 0;
                        _pSecs = 0; _pUpd = _pDraw = _pFlush = 0; _pFrames = 0;
                    }
                    if (BenchFactory != null && now - _benchAt > 7000)
                    {
                        _benchAt = now;
                        Scene b = BenchFactory(_benchIdx++);
                        if (b != null) Go(b);
                    }
                }

                int spent = (int)(Environment.TickCount64 - now);
                FrameMs = spent;
                int wait = TargetFrameMs - spent;
                Thread.Sleep(wait > 1 ? wait : 1);
            }
        }

        // ------------------------------------------------------------------ renderers
        private static readonly DirtyRects _prev = new DirtyRects();
        private static readonly DirtyRects _now = new DirtyRects();
        private static readonly DirtyRects _flush = new DirtyRects();
        private static Scene _layerOwner;
        private static int _drawMs, _flushArea, _restoreMs;
        private static long _pRestore;
        private const int FullArea = Gfx.W * Gfx.H;

        /// <summary>
        /// Lets the current layered scene modify a part of its cached static layer in place
        /// (much cheaper than InvalidateStatic). Returns null when that is not possible;
        /// the caller should then call InvalidateStatic().
        /// Call it from Update(): the patched area is copied to the screen in the same frame.
        /// </summary>
        public static Gfx PatchStatic(int x, int y, int w, int h)
        {
            if (BgG == null || _cur == null || _layerOwner != _cur || _cur.StaticDirty) return null;
            _prev.Add(x, y, x + w, y + h); // restored and flushed next frame
            BgG.Dirty = null;
            BgG.Unclip();
            return BgG;
        }

        /// <summary>The cached background currently belongs to another user (e.g. a screensaver).</summary>
        public static void ReleaseLayer() { _layerOwner = null; }

        private static void DrawClassic()
        {
            long t = Environment.TickCount64;
            _layerOwner = null;
            G.Dirty = null;
            _cur.Draw(G);
            DrawOverlay(G);
            _drawMs = (int)(Environment.TickCount64 - t);
            G.Flush();
            _flushArea = FullArea;
        }

        private static void DrawLayered()
        {
            long t = Environment.TickCount64;
            bool full = false;
            if (_cur.StaticDirty || _layerOwner != _cur)
            {
                _cur.StaticDirty = false;
                _layerOwner = _cur;
                BgG.Dirty = null;
                BgG.Unclip();
                Ui.Baking = true;
                try { _cur.DrawStatic(BgG); }
                finally { Ui.Baking = false; }
                BgG.Unclip();
                G.Dirty = null;
                G.Image(BgBitmap, 0, 0);
                full = true;
            }
            else if (_prev.Area() > FullArea * 3 / 4)
            {
                G.Dirty = null;
                G.Image(BgBitmap, 0, 0);
            }
            else
            {
                // erase what the previous frame drew
                G.Dirty = null;
                for (int i = 0; i < _prev.Count; i++)
                    G.Restore(BgBitmap, _prev.X0[i], _prev.Y0[i], _prev.X1[i] - _prev.X0[i], _prev.Y1[i] - _prev.Y0[i]);
            }

            _restoreMs = (int)(Environment.TickCount64 - t);
            _now.Clear();
            G.Dirty = _now;
            _cur.Draw(G);
            DrawOverlay(G);
            G.Unclip();
            G.Dirty = null;
            _drawMs = (int)(Environment.TickCount64 - t);

            if (!full)
            {
                _flush.Clear();
                _flush.AddAll(_prev);
                _flush.AddAll(_now);
                if (_flush.Area() > FullArea * 3 / 4) full = true;
            }
            if (full)
            {
                G.Flush();
                _flushArea = FullArea;
            }
            else
            {
                for (int i = 0; i < _flush.Count; i++)
                    G.Flush(_flush.X0[i], _flush.Y0[i], _flush.X1[i] - _flush.X0[i], _flush.Y1[i] - _flush.Y0[i]);
                _flushArea = _flush.Area();
            }

            _prev.Clear();
            _prev.AddAll(_now);
        }

        private static void SwitchScene()
        {
            Scene old = _cur;
            Scene nxt = _next;
            _next = null;
            try { if (old != null) old.Exit(); } catch (Exception ex) { Log.W("Exit: " + ex.Message); }
            _cur = nxt;
            _cur.Age = 0;
            _cur.StaticDirty = true;
            _prev.Clear();
            Input.Consume();
            try
            {
                _cur.Enter();
            }
            catch (Exception ex)
            {
                HandleCrash("Enter " + _cur.Title + ": " + ex.Message, false);
            }
        }

        private static void HandleCrash(string msg, bool oom)
        {
            ErrorCount++;
            LastError = msg;
            Log.W("[CRASH] " + msg);

            if (oom)
            {
                try { nanoFramework.Runtime.Native.GC.Run(true); } catch { }
            }

            long now = Environment.TickCount64;
            _crashTimes[_crashIdx] = now;
            _crashIdx = (_crashIdx + 1) % _crashTimes.Length;

            // crash storm: all recorded crashes in the last 15 seconds -> reboot
            bool storm = true;
            for (int i = 0; i < _crashTimes.Length; i++)
            {
                if (_crashTimes[i] == 0 || now - _crashTimes[i] > 15000) { storm = false; break; }
            }
            if (storm)
            {
                try
                {
                    G.Clear(Theme.Bad);
                    G.PTextC("RECOVERY REBOOT", 160, 100, 2, Theme.White);
                    G.TextC(msg, 160, 130, Theme.White);
                    G.Flush();
                    Thread.Sleep(1500);
                }
                catch { }
                nanoFramework.Runtime.Native.Power.RebootDevice();
                return;
            }

            _sceneCrashes++;
            Toast("Recovered: " + msg, Theme.Bad);
            Scene back = null;
            try { if (_cur != null) back = _cur.Parent(); } catch { }
            if (_sceneCrashes >= 2 || back == null)
            {
                GoHome();
            }
            else
            {
                Go(back);
            }
        }

        private static void DrawOverlay(Gfx g)
        {
            if (_toast != null && Now < _toastUntil)
            {
                int w = FMath.Min(g.TextW(_toast) + 20, 310);
                int x = 160 - w / 2;
                int y = 200;
                g.RoundA(x, y, w, 26, 8, Theme.Black, 200);
                g.RoundFrame(x, y, w, 26, 8, _toastColor);
                g.Clip(x + 4, y, w - 8, 26);
                g.TextC(_toast, 160, y + 5, _toastColor);
                g.Unclip();
            }
            else
            {
                _toast = null;
            }

            if (ShowFps)
            {
                g.RectA(270, 228, 50, 12, Theme.Black, 160);
                g.PText(Fps + "fps", 274, 230, 1, Theme.Good);
            }
        }
    }
}
