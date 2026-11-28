using System;
using System.Collections;
using System.Drawing;
using nanoFramework.UI;

namespace BMC.M5ToughDemo.Core
{
    /// <summary>
    /// Pixel-font text cache.
    ///
    /// Every native call on nanoFramework has a fixed cost of a few hundred microseconds, so drawing
    /// glyphs run-by-run (hundreds of calls per string) is far too slow. Instead each (string, colour)
    /// pair is rendered once at 1x into a slot of a colour-keyed "strip" bitmap and then blitted with
    /// a single DrawImage/StretchImage call per frame.
    ///
    /// All bitmaps are allocated once and reused forever: creating and disposing many small native
    /// bitmaps at runtime was found to crash the firmware (LoadProhibited panic during GC).
    /// </summary>
    public static class TextCache
    {
        public const int SlotChars = 53;              // 53 * 6 = 318 px
        private const int Slots = 64;
        private const int SlotW = 320;
        private const int MaxAtlases = 6;
        private const int AtlasCols = 48;

        // Transparent key colour (an unlikely RGB565 value)
        public static readonly Color Key = Color.FromArgb(255, 8, 4, 8);

        private class Entry
        {
            public string Text;
            public int Argb;
            public int Slot;
            public int W;
            public long Used;
            public Entry Next;
        }

        private class Atlas
        {
            public int Argb;
            public Color Col;
            public Bitmap Bmp;
            public bool[] Ready = new bool[95];
            public long Used;
        }

        private static Bitmap _strip;
        private static readonly Entry[] _bySlot = new Entry[Slots];
        private static readonly Hashtable _map = new Hashtable();
        private static readonly Atlas[] _atlases = new Atlas[MaxAtlases];
        private static long _tick;
        private static int _nextFree;
        public static bool Broken;
        public static int Misses;

        private static bool Init()
        {
            if (_strip != null) return true;
            if (Broken) return false;
            try
            {
                _strip = new Bitmap(SlotW, Slots * 7);
                _strip.FillRectangle(0, 0, SlotW, Slots * 7, Key, 256);
                _strip.MakeTransparent(Key);
                for (int i = 0; i < MaxAtlases; i++)
                {
                    var a = new Atlas();
                    a.Bmp = new Bitmap(AtlasCols * 6, 14);
                    _atlases[i] = a;
                }
                return true;
            }
            catch (Exception ex)
            {
                Log.W("TextCache init: " + ex.Message);
                Broken = true;
                _strip = null;
                return false;
            }
        }

        /// <summary>
        /// Returns the strip bitmap and the source row / width of the cached text (1x, 7 px high),
        /// or null when the text cannot be cached (then draw it directly).
        /// </summary>
        public static Bitmap Get(string s, Color c, out int sy, out int w)
        {
            sy = 0; w = 0;
            if (s == null || s.Length == 0 || s.Length > SlotChars || !Init()) return null;
            _tick++;
            int argb = c.ToArgb();
            for (Entry e = (Entry)_map[s]; e != null; e = e.Next)
            {
                if (e.Argb == argb)
                {
                    e.Used = _tick;
                    sy = e.Slot * 7;
                    w = e.W;
                    return _strip;
                }
            }

            try
            {
                int slot = TakeSlot();
                Entry head = (Entry)_map[s]; // read after reclaiming: the chain may have changed
                Atlas a = GetAtlas(argb, c);
                int y = slot * 7;
                _strip.FillRectangle(0, y, SlotW, 7, Key, 256);
                int len = s.Length;
                for (int i = 0; i < len; i++)
                {
                    int idx = s[i] - 32;
                    if (idx == 0) continue;               // space
                    if (idx < 0 || idx >= 95) idx = '?' - 32;
                    EnsureGlyph(a, idx);
                    _strip.DrawImage(i * 6, y, a.Bmp, (idx % AtlasCols) * 6, (idx / AtlasCols) * 7, 5, 7, 256);
                }
                var ne = new Entry();
                ne.Text = s;
                ne.Argb = argb;
                ne.Slot = slot;
                ne.W = len * 6 - 1;
                ne.Used = _tick;
                ne.Next = head;
                _map[s] = ne;
                _bySlot[slot] = ne;
                Misses++;
                sy = y;
                w = ne.W;
                return _strip;
            }
            catch (Exception ex)
            {
                Log.W("TextCache: " + ex.Message);
                return null;
            }
        }

        /// <summary>Free slot, or the least recently used one (its entry is unlinked).</summary>
        private static int TakeSlot()
        {
            if (_nextFree < Slots) return _nextFree++;
            int lru = 0;
            for (int i = 1; i < Slots; i++)
                if (_bySlot[i].Used < _bySlot[lru].Used) lru = i;
            Unlink(_bySlot[lru]);
            _bySlot[lru] = null;
            return lru;
        }

        private static void Unlink(Entry victim)
        {
            Entry e = (Entry)_map[victim.Text], prev = null;
            while (e != null && e != victim) { prev = e; e = e.Next; }
            if (e == null) return;
            if (prev == null)
            {
                if (e.Next == null) _map.Remove(victim.Text);
                else _map[victim.Text] = e.Next;
            }
            else prev.Next = e.Next;
        }

        private static Atlas GetAtlas(int argb, Color c)
        {
            int lru = 0;
            for (int i = 0; i < MaxAtlases; i++)
            {
                Atlas a = _atlases[i];
                if (a.Used > 0 && a.Argb == argb) { a.Used = _tick; return a; }
                if (a.Used < _atlases[lru].Used) lru = i;
            }
            // reuse the least recently used atlas bitmap for the new colour
            Atlas na = _atlases[lru];
            na.Argb = argb;
            na.Col = c;
            for (int i = 0; i < 95; i++) na.Ready[i] = false;
            na.Used = _tick;
            return na;
        }

        private static void EnsureGlyph(Atlas a, int idx)
        {
            if (a.Ready[idx]) return;
            int ox = (idx % AtlasCols) * 6, oy = (idx / AtlasCols) * 7;
            a.Bmp.FillRectangle(ox, oy, 6, 7, Key, 256);
            int[] runs = PixelFont.GetRuns((char)(idx + 32));
            for (int k = 0; k < runs.Length; k++)
            {
                int r = runs[k];
                a.Bmp.FillRectangle(ox + ((r >> 4) & 15), oy + (r >> 8), r & 15, 1, a.Col, 256);
            }
            a.Ready[idx] = true;
        }

        /// <summary>Forget all cached strings (bitmaps are kept for reuse).</summary>
        public static void Clear()
        {
            _map.Clear();
            for (int i = 0; i < Slots; i++) _bySlot[i] = null;
            _nextFree = 0;
            for (int i = 0; i < MaxAtlases; i++) if (_atlases[i] != null) _atlases[i].Used = 0;
        }
    }
}
