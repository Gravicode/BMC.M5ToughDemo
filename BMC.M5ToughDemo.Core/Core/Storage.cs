using System;
using System.Collections;
using System.IO;

namespace BMC.M5ToughDemo.Core
{
    /// <summary>
    /// Tiny key=value persistence on internal flash (I:\). All failures are swallowed
    /// so missing / corrupt storage never affects the app.
    /// </summary>
    public static class Storage
    {
        private static readonly Hashtable _kv = new Hashtable();
        private static bool _loaded;
        private static bool _dirty;
        private static long _lastSave;
        public static bool Available = true;

        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            try
            {
                if (!File.Exists(Config.ScoreFile)) return;
                string txt = File.ReadAllText(Config.ScoreFile);
                string[] lines = txt.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    string l = lines[i].Trim();
                    int eq = l.IndexOf('=');
                    if (eq > 0) _kv[l.Substring(0, eq)] = l.Substring(eq + 1);
                }
            }
            catch
            {
                Available = false;
            }
        }

        public static int GetInt(string key, int def)
        {
            Load();
            object v = _kv[key];
            if (v == null) return def;
            try { return int.Parse((string)v); } catch { return def; }
        }

        public static void SetInt(string key, int value)
        {
            Load();
            _kv[key] = value.ToString();
            _dirty = true;
        }

        /// <summary>Update a high score; returns true if it is a new record.</summary>
        public static bool Best(string game, int score)
        {
            int b = GetInt("best_" + game, 0);
            if (score > b)
            {
                SetInt("best_" + game, score);
                Save(true);
                return true;
            }
            return false;
        }

        /// <summary>Persist (rate limited unless forced).</summary>
        public static void Save(bool force)
        {
            if (!_dirty || !Available) return;
            long now = Environment.TickCount64;
            if (!force && now - _lastSave < 30000) return;
            _lastSave = now;
            try
            {
                string s = "";
                foreach (DictionaryEntry e in _kv) s += (string)e.Key + "=" + (string)e.Value + "\n";
                File.WriteAllText(Config.ScoreFile, s);
                _dirty = false;
            }
            catch
            {
                Available = false;
            }
        }
    }
}
