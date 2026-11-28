using System;
using System.Text;

namespace BMC.M5ToughDemo.Net
{
    /// <summary>
    /// Minimal allocation-light JSON / XML field extraction (no reflection, tiny RAM).
    /// </summary>
    public static class JsonLite
    {
        /// <summary>Index just after "key": starting at from, or -1.</summary>
        public static int FindKey(string json, string key, int from)
        {
            if (json == null) return -1;
            string pat = "\"" + key + "\"";
            int i = json.IndexOf(pat, from);
            while (i >= 0)
            {
                int j = i + pat.Length;
                while (j < json.Length && (json[j] == ' ' || json[j] == '\t' || json[j] == '\n' || json[j] == '\r')) j++;
                if (j < json.Length && json[j] == ':')
                {
                    j++;
                    while (j < json.Length && (json[j] == ' ' || json[j] == '\t' || json[j] == '\n' || json[j] == '\r')) j++;
                    return j;
                }
                i = json.IndexOf(pat, i + 1);
            }
            return -1;
        }

        public static double GetNumber(string json, string key, int from, double def)
        {
            int i = FindKey(json, key, from);
            if (i < 0) return def;
            return ParseNumberAt(json, i, def);
        }

        public static double ParseNumberAt(string s, int i, double def)
        {
            int j = i;
            while (j < s.Length)
            {
                char c = s[j];
                if ((c >= '0' && c <= '9') || c == '-' || c == '+' || c == '.' || c == 'e' || c == 'E') j++;
                else break;
            }
            if (j == i) return def;
            try { return double.Parse(s.Substring(i, j - i)); }
            catch { return def; }
        }

        public static string GetString(string json, string key, int from)
        {
            int i = FindKey(json, key, from);
            if (i < 0 || i >= json.Length || json[i] != '"') return null;
            var sb = new StringBuilder();
            i++;
            while (i < json.Length)
            {
                char c = json[i];
                if (c == '"') break;
                if (c == '\\' && i + 1 < json.Length)
                {
                    char n = json[i + 1];
                    i += 2;
                    switch (n)
                    {
                        case 'n': sb.Append(' '); break;
                        case 't': sb.Append(' '); break;
                        case 'u':
                            if (i + 4 <= json.Length)
                            {
                                try
                                {
                                    int code = Convert.ToInt32(json.Substring(i, 4), 16);
                                    sb.Append(TextUtil.MapUnicode(code));
                                }
                                catch { }
                                i += 4;
                            }
                            break;
                        default: sb.Append(n); break;
                    }
                    continue;
                }
                sb.Append(c);
                i++;
            }
            return sb.ToString();
        }

        /// <summary>Parse numeric array value of key: [1,2,3]</summary>
        public static double[] GetNumberArray(string json, string key, int from, int max)
        {
            int i = FindKey(json, key, from);
            double[] tmp = new double[max];
            int n = 0;
            if (i < 0 || json[i] != '[') return new double[0];
            i++;
            while (i < json.Length && n < max)
            {
                char c = json[i];
                if (c == ']') break;
                if (c == ',' || c == ' ') { i++; continue; }
                int j = i;
                while (j < json.Length && json[j] != ',' && json[j] != ']') j++;
                tmp[n++] = ParseNumberAt(json, i, 0);
                i = j;
            }
            double[] r = new double[n];
            Array.Copy(tmp, r, n);
            return r;
        }

        /// <summary>Parse string array value of key: ["a","b"]</summary>
        public static string[] GetStringArray(string json, string key, int from, int max)
        {
            int i = FindKey(json, key, from);
            string[] tmp = new string[max];
            int n = 0;
            if (i < 0 || json[i] != '[') return new string[0];
            i++;
            while (i < json.Length && n < max)
            {
                char c = json[i];
                if (c == ']') break;
                if (c == '"')
                {
                    int e = json.IndexOf('"', i + 1);
                    if (e < 0) break;
                    tmp[n++] = json.Substring(i + 1, e - i - 1);
                    i = e + 1;
                    continue;
                }
                i++;
            }
            string[] r = new string[n];
            Array.Copy(tmp, r, n);
            return r;
        }
    }

    public static class TextUtil
    {
        /// <summary>Map common unicode punctuation to ASCII so the bitmap fonts can render it.</summary>
        public static string MapUnicode(int code)
        {
            switch (code)
            {
                case 0x2018: case 0x2019: case 0x201B: case 0x2032: return "'";
                case 0x201C: case 0x201D: case 0x201F: case 0x2033: return "\"";
                case 0x2013: case 0x2014: case 0x2015: return "-";
                case 0x2026: return "...";
                case 0x00A0: return " ";
                case 0x00B0: return " ";
                case 0x00E9: case 0x00E8: case 0x00EA: return "e";
                case 0x00E1: case 0x00E0: case 0x00E2: case 0x00E4: return "a";
                case 0x00F3: case 0x00F6: case 0x00F4: return "o";
                case 0x00FA: case 0x00FC: return "u";
                case 0x00ED: return "i";
                case 0x00E7: return "c";
                case 0x00F1: return "n";
            }
            if (code >= 32 && code < 127) return ((char)code).ToString();
            return "";
        }

        /// <summary>Remove tags, decode entities, force printable ASCII.</summary>
        public static string Clean(string s)
        {
            if (s == null) return "";
            var sb = new StringBuilder();
            int i = 0;
            int len = s.Length;
            bool lastSpace = false;
            while (i < len)
            {
                char c = s[i];
                if (c == '<')
                {
                    int e = s.IndexOf('>', i);
                    if (e < 0) break;
                    i = e + 1;
                    if (!lastSpace) { sb.Append(' '); lastSpace = true; }
                    continue;
                }
                if (c == '&')
                {
                    int e = s.IndexOf(';', i);
                    if (e > i && e - i < 10)
                    {
                        string ent = s.Substring(i + 1, e - i - 1);
                        string rep = Entity(ent);
                        sb.Append(rep);
                        lastSpace = rep == " ";
                        i = e + 1;
                        continue;
                    }
                }
                if (c == '\n' || c == '\r' || c == '\t') c = ' ';
                if (c == ' ')
                {
                    if (!lastSpace) sb.Append(' ');
                    lastSpace = true;
                    i++;
                    continue;
                }
                lastSpace = false;
                if (c < 127) sb.Append(c);
                else sb.Append(MapUnicode(c));
                i++;
            }
            return sb.ToString().Trim();
        }

        private static string Entity(string e)
        {
            if (e == "amp") return "&";
            if (e == "lt") return "<";
            if (e == "gt") return ">";
            if (e == "quot") return "\"";
            if (e == "apos" || e == "#039" || e == "#39" || e == "rsquo" || e == "lsquo") return "'";
            if (e == "nbsp") return " ";
            if (e == "ldquo" || e == "rdquo") return "\"";
            if (e == "mdash" || e == "ndash") return "-";
            if (e == "hellip") return "...";
            if (e.Length > 1 && e[0] == '#')
            {
                try { return MapUnicode(int.Parse(e.Substring(1))); } catch { }
            }
            return "";
        }

        /// <summary>Extract inner text of the first tag after from. Handles CDATA.</summary>
        public static string TagText(string xml, string tag, int from, int limit, out int endPos)
        {
            endPos = -1;
            string open = "<" + tag + ">";
            string close = "</" + tag + ">";
            int a = xml.IndexOf(open, from);
            if (a < 0 || (limit > 0 && a > limit)) return null;
            a += open.Length;
            int b = xml.IndexOf(close, a);
            if (b < 0) return null;
            endPos = b + close.Length;
            string inner = xml.Substring(a, b - a).Trim();
            if (inner.IndexOf("<![CDATA[") == 0)
            {
                inner = inner.Substring(9);
                int c = inner.LastIndexOf("]]>");
                if (c >= 0) inner = inner.Substring(0, c);
            }
            return Clean(inner);
        }

        public static string FormatThousands(double v, int decimals)
        {
            bool neg = v < 0;
            if (neg) v = -v;
            long whole = (long)v;
            double frac = v - whole;
            string ws = whole.ToString();
            var sb = new StringBuilder();
            int lead = ws.Length % 3;
            for (int i = 0; i < ws.Length; i++)
            {
                if (i > 0 && (i - lead) % 3 == 0) sb.Append(',');
                sb.Append(ws[i]);
            }
            string r = sb.ToString();
            if (decimals > 0)
            {
                string f = frac.ToString(decimals == 1 ? "F1" : "F2");
                int dot = f.IndexOf('.');
                if (dot >= 0) r += f.Substring(dot);
            }
            return (neg ? "-" : "") + r;
        }

        public static string Pad2(int v) { return v < 10 ? "0" + v : v.ToString(); }
    }
}
