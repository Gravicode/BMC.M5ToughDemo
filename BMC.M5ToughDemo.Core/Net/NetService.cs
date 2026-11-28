using System;
using System.Device.Wifi;
using System.Diagnostics;
using System.Net;
using System.IO;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Text;
using System.Threading;
using BMC.M5ToughDemo.Hardware;
using nanoFramework.Networking;

using BMC.M5ToughDemo.Core;

namespace BMC.M5ToughDemo.Net
{
    public class NewsItem
    {
        public string Title;
        public string Summary;
        public string Time;
    }

    public class Coin
    {
        public string Symbol;
        public string Id;
        public double Usd;
        public double Idr;
        public double Change;
    }

    /// <summary>
    /// One downloadable data set with freshness / error tracking.
    /// </summary>
    public class Feed
    {
        public readonly string Name;
        public long Updated;      // tick of last success (0 = never)
        public bool Demo = true;  // currently showing built-in demo data
        public string Error = "";
        public int Fails;
        public long NextTry;

        public Feed(string name) { Name = name; }

        public string AgeText(long now)
        {
            if (Updated == 0) return Demo ? "demo data" : "-";
            long s = (now - Updated) / 1000;
            if (s < 60) return s + "s ago";
            if (s < 3600) return (s / 60) + "m ago";
            return (s / 3600) + "h ago";
        }
    }

    /// <summary>
    /// WiFi connection manager + realtime information fetcher, running on its own thread
    /// with reconnect, exponential back-off and cached / demo fallback.
    /// </summary>
    public static class NetService
    {
        public const int StOff = 0, StConnecting = 1, StOnline = 2, StError = 3;

        public static int State = StOff;
        public static string StatusText = "WiFi idle";
        public static string Ip = "-";
        public static int Rssi;
        public static int Bars;
        public static int Reconnects;
        public static bool TimeSynced;
        public static bool RefreshRequested;
        public static string Activity = "";

        // location / time zone
        public static string City = Config.DefaultCity;
        public static double Lat = Config.DefaultLat;
        public static double Lon = Config.DefaultLon;
        public static int UtcOffsetMin = Config.DefaultUtcOffsetMinutes;
        public static string TimeZone = "Asia/Jakarta";

        // weather
        public static readonly Feed WeatherFeed = new Feed("Weather");
        public static double Temp = 29.5, Feels = 33.0, Hum = 72, Wind = 6.5;
        public static int WCode = 2;
        public static int[] DayCode = new int[] { 2, 61, 3, 80 };
        public static double[] DayMax = new double[] { 31, 30, 31, 30 };
        public static double[] DayMin = new double[] { 24, 24, 23, 24 };
        public static string[] DayDate = new string[] { "", "", "", "" };

        // news
        public static readonly Feed NewsFeed = new Feed("News ID");
        public static readonly Feed WorldFeed = new Feed("World News");
        public static NewsItem[] News = DemoNews(true);
        public static NewsItem[] World = DemoNews(false);

        // quote
        public static readonly Feed QuoteFeed = new Feed("Quote");
        public static string Quote = "Kesuksesan adalah hasil dari persiapan, kerja keras, dan belajar dari kegagalan.";
        public static string QuoteBy = "Colin Powell";

        // market
        public static readonly Feed MarketFeed = new Feed("Crypto");
        public static readonly Feed FxFeed = new Feed("FX Rates");
        public static readonly Coin[] Coins = new Coin[]
        {
            NewCoin("BTC", "bitcoin", 60150, 1104000000, -0.8),
            NewCoin("ETH", "ethereum", 1668, 30600000, -1.7),
            NewCoin("SOL", "solana", 72, 1321000, 0.9),
            NewCoin("BNB", "binancecoin", 556, 10200000, 0.1),
        };
        public static readonly string[] FxCodes = new string[] { "IDR", "EUR", "SGD", "JPY", "GBP", "MYR" };
        public static readonly double[] FxRates = new double[] { 18350, 0.86, 1.29, 154.2, 0.75, 4.21 };

        private static Thread _thread;
        private static long _nextConnect;
        private static int _connectFails;
        private static readonly string[] _localQuotes = new string[]
        {
            "Jangan menunggu kesempatan, ciptakanlah.|Anonim",
            "The best way to predict the future is to create it.|Peter Drucker",
            "Sedikit demi sedikit, lama-lama menjadi bukit.|Pepatah",
            "Stay hungry, stay foolish.|Stewart Brand",
            "Kerja keras mengalahkan bakat ketika bakat tidak bekerja keras.|Tim Notke",
            "Simplicity is the soul of efficiency.|Austin Freeman",
            "Mulailah dari mana kamu berada. Gunakan apa yang kamu punya.|Arthur Ashe",
            "Code is like humor. When you have to explain it, it's bad.|Cory House",
        };

        private static Coin NewCoin(string s, string id, double usd, double idr, double ch)
        {
            var c = new Coin();
            c.Symbol = s; c.Id = id; c.Usd = usd; c.Idr = idr; c.Change = ch;
            return c;
        }

        private static NewsItem[] DemoNews(bool local)
        {
            string[] t = local
                ? new string[]
                {
                    "Mode demo: sambungkan WiFi untuk berita terkini Indonesia",
                    "Gravicode Studios rilis TOUGH OS untuk M5Stack Tough",
                    ".NET nanoFramework menjalankan C# di mikrokontroler ESP32",
                    "Data cuaca, pasar, dan kutipan diperbarui tiap 10 menit",
                }
                : new string[]
                {
                    "Demo mode: connect WiFi for live world headlines",
                    "Embedded C# keeps growing in the IoT world",
                    "Open data APIs power this realtime dashboard",
                };
            NewsItem[] r = new NewsItem[t.Length];
            for (int i = 0; i < t.Length; i++)
            {
                r[i] = new NewsItem();
                r[i].Title = t[i];
                r[i].Summary = "Data contoh ditampilkan ketika perangkat belum terhubung ke internet. Aplikasi akan mencoba lagi secara otomatis.";
                r[i].Time = "";
            }
            return r;
        }

        public static void Start()
        {
            if (_thread != null) return;
            int qi = (int)(DateTime.UtcNow.Ticks % _localQuotes.Length);
            SetLocalQuote(qi);
            _thread = new Thread(Loop);
            _thread.Priority = ThreadPriority.BelowNormal;
            _thread.Start();
        }

        private static void SetLocalQuote(int i)
        {
            string q = _localQuotes[i % _localQuotes.Length];
            int bar = q.IndexOf('|');
            Quote = q.Substring(0, bar);
            QuoteBy = q.Substring(bar + 1);
        }

        public static void RequestRefresh() { RefreshRequested = true; }

        public static DateTime LocalNow { get { return DateTime.UtcNow.AddMinutes(UtcOffsetMin); } }

        private static void Loop()
        {
            Thread.Sleep(1500); // let the UI boot first
            long nextData = 0;
            long nextQuote = 0;
            bool geoDone = false;
            long nextGeo = 0;
            while (true)
            {
                long now = Environment.TickCount64;
                try
                {
                    if (!IsConnected())
                    {
                        if (now >= _nextConnect) Connect();
                    }
                    else
                    {
                        State = StOnline;
                        UpdateSignal();
                        if (!TimeSynced) SyncTime();
                        if (!geoDone && Config.UseIpGeolocation && now >= nextGeo)
                        {
                            geoDone = FetchGeo();
                            nextGeo = now + 60000;
                        }

                        if (RefreshRequested || now >= nextData)
                        {
                            bool force = RefreshRequested;
                            RefreshRequested = false;
                            Step(WeatherFeed, now, force);
                            Step(MarketFeed, now, force);
                            Step(FxFeed, now, force);
                            Step(NewsFeed, now, force);
                            Step(WorldFeed, now, force);
                            if (force || now >= nextQuote)
                            {
                                Step(QuoteFeed, now, true);
                                nextQuote = now + 5 * 60000;
                            }
                            nextData = now + Config.InfoRefreshMinutes * 60000;
                            // retry failed feeds sooner
                            if (WeatherFeed.Fails > 0 || MarketFeed.Fails > 0 || NewsFeed.Fails > 0) nextData = now + 60000;
                            Activity = "";
                        }
                    }
                }
                catch (Exception ex)
                {
                    StatusText = "Net error: " + ex.Message;
                    Activity = "";
                }
                Thread.Sleep(1000);
            }
        }

        public static bool IsConnected()
        {
            try
            {
                NetworkInterface[] nis = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < nis.Length; i++)
                {
                    if (nis[i].NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
                    {
                        string ip = nis[i].IPv4Address;
                        if (ip != null && ip.Length > 0 && ip != "0.0.0.0")
                        {
                            Ip = ip;
                            return true;
                        }
                    }
                }
            }
            catch { }
            return false;
        }

        private static void Connect()
        {
            State = StConnecting;
            StatusText = "Connecting " + Config.WifiSsid + "...";
            Activity = "WiFi";
            bool ok = false;
            try
            {
                var cts = new CancellationTokenSource(Config.WifiConnectTimeoutMs);
                ok = WifiNetworkHelper.ConnectDhcp(Config.WifiSsid, Config.WifiPassword, WifiReconnectionKind.Automatic, false, 0, cts.Token);
                if (!ok)
                {
                    var hex = WifiNetworkHelper.HelperException;
                    StatusText = "WiFi failed: " + (hex != null ? hex.Message : WifiNetworkHelper.Status.ToString());
                }
            }
            catch (Exception ex)
            {
                StatusText = "WiFi error: " + ex.Message;
            }
            Activity = "";

            if (ok || IsConnected())
            {
                State = StOnline;
                _connectFails = 0;
                Reconnects++;
                StatusText = "Online " + Config.WifiSsid;
            }
            else
            {
                State = StError;
                _connectFails++;
                int backoff = 5000 << FMathMin(_connectFails - 1, 4); // 5s .. 80s
                _nextConnect = Environment.TickCount64 + backoff;
            }
        }

        private static int FMathMin(int a, int b) { return a < b ? a : b; }

        private static void UpdateSignal()
        {
            try
            {
                var ad = WifiNetworkHelper.WifiAdapter;
                if (ad == null) return;
                var rep = ad.NetworkReport;
                if (rep == null || rep.AvailableNetworks == null) return;
                var nets = rep.AvailableNetworks;
                for (int i = 0; i < nets.Length; i++)
                {
                    if (nets[i].Ssid == Config.WifiSsid)
                    {
                        Rssi = (int)nets[i].NetworkRssiInDecibelMilliwatts;
                        Bars = nets[i].SignalBars;
                        return;
                    }
                }
            }
            catch { }
            if (Bars == 0) Bars = 3;
        }

        private static void SyncTime()
        {
            try
            {
                Activity = "Time";
                Sntp.Server1 = "pool.ntp.org";
                Sntp.Server2 = "time.google.com";
                Sntp.Start();
                Sntp.UpdateNow();
                for (int i = 0; i < 20 && DateTime.UtcNow.Year < 2024; i++) Thread.Sleep(250);
                if (DateTime.UtcNow.Year >= 2024)
                {
                    TimeSynced = true;
                    Board.WriteRtc(DateTime.UtcNow);
                }
            }
            catch (Exception ex) { StatusText = "SNTP: " + ex.Message; }
        }

        // ------------------------------------------------------------------ HTTP
        private static string HttpGet(string url, int maxBytes)
        {
            if (url.StartsWith("http://")) return RawHttpGet(url, maxBytes);
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.UserAgent = "Mozilla/5.0 (compatible; ToughOS/1.0; nanoFramework)";
            req.Accept = "*/*";
            req.KeepAlive = false;
            req.Timeout = 20000;
            req.ReadWriteTimeout = 20000;
            req.SslVerification = SslVerification.NoVerification;
            req.SslProtocols = SslProtocols.Tls12;
            using (var resp = (HttpWebResponse)req.GetResponse())
            {
                int code = (int)resp.StatusCode;
                if (code < 200 || code >= 300) throw new Exception("HTTP " + code);
                using (Stream st = resp.GetResponseStream())
                {
                    byte[] buf = new byte[maxBytes];
                    int total = 0;
                    long deadline = Environment.TickCount64 + 20000;
                    while (total < maxBytes && Environment.TickCount64 < deadline)
                    {
                        // small reads: large requests make the native socket layer allocate big internal-RAM buffers
                        int n = st.Read(buf, total, FMath.Min(1024, maxBytes - total));
                        if (n <= 0) break;
                        total += n;
                    }
                    // avoid cutting a UTF-8 multi-byte sequence
                    while (total > 0 && (buf[total - 1] & 0xC0) == 0x80) total--;
                    if (total > 0 && buf[total - 1] >= 0xC0) total--;
                    return new string(Encoding.UTF8.GetChars(buf, 0, total));
                }
            }
        }

        /// <summary>
        /// Minimal HTTP/1.0 GET over a plain socket. HTTP/1.0 rules out chunked transfer encoding
        /// and the headers are skipped without being parsed: some servers send very long header
        /// lines that the built-in HttpWebResponse parser does not survive on this device.
        /// </summary>
        private static string RawHttpGet(string url, int maxBytes)
        {
            string rest = url.Substring(7);
            int slash = rest.IndexOf('/');
            string hostPort = slash < 0 ? rest : rest.Substring(0, slash);
            string path = slash < 0 ? "/" : rest.Substring(slash);
            string host = hostPort;
            int port = 80;
            int colon = hostPort.IndexOf(':');
            if (colon > 0) { host = hostPort.Substring(0, colon); port = int.Parse(hostPort.Substring(colon + 1)); }

            IPAddress ip = Dns.GetHostEntry(host).AddressList[0];
            byte[] buf = new byte[maxBytes + 4096];
            int total = 0;
            using (var s = new System.Net.Sockets.Socket(System.Net.Sockets.AddressFamily.InterNetwork,
                System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Tcp))
            {
                s.ReceiveTimeout = 15000;
                s.SendTimeout = 10000;
                s.Connect(new IPEndPoint(ip, port));
                byte[] req = Encoding.UTF8.GetBytes("GET " + path + " HTTP/1.0\r\nHost: " + host +
                    "\r\nUser-Agent: Mozilla/5.0 (compatible; ToughOS/1.0; nanoFramework)\r\nAccept: */*\r\nAccept-Encoding: identity\r\nConnection: close\r\n\r\n");
                s.Send(req);
                long deadline = Environment.TickCount64 + 20000;
                while (total < buf.Length && Environment.TickCount64 < deadline)
                {
                    int n = s.Receive(buf, total, FMath.Min(1024, buf.Length - total), System.Net.Sockets.SocketFlags.None);
                    if (n <= 0) break;
                    total += n;
                }
            }

            // status line + end of headers
            int hdrEnd = -1;
            for (int i = 0; i + 3 < total; i++)
                if (buf[i] == 13 && buf[i + 1] == 10 && buf[i + 2] == 13 && buf[i + 3] == 10) { hdrEnd = i + 4; break; }
            if (hdrEnd < 0) throw new Exception("bad response");
            int sp = 0;
            while (sp < hdrEnd && buf[sp] != ' ') sp++;
            int code = (sp + 3 < hdrEnd) ? (buf[sp + 1] - '0') * 100 + (buf[sp + 2] - '0') * 10 + (buf[sp + 3] - '0') : 0;
            if (code < 200 || code >= 300) throw new Exception("HTTP " + code);

            int len = FMath.Min(total - hdrEnd, maxBytes);
            while (len > 0 && (buf[hdrEnd + len - 1] & 0xC0) == 0x80) len--;
            if (len > 0 && buf[hdrEnd + len - 1] >= 0xC0) len--;
            return new string(Encoding.UTF8.GetChars(buf, hdrEnd, len));
        }

        private static void Step(Feed f, long now, bool force)
        {
            if (!force && f.Fails > 0 && now < f.NextTry) return;
            Activity = f.Name;
            Log.W("[Net] fetch " + f.Name);
            try
            {
                if (f == WeatherFeed) FetchWeather();
                else if (f == MarketFeed) FetchCrypto();
                else if (f == FxFeed) FetchFx();
                // Large HTTPS responses exhaust the TLS buffers on the device (and could even reset it),
                // so news comes over plain HTTP: Antara via the rss2json converter, CNN World directly.
                else if (f == NewsFeed) News = FetchRssJson("http://api.rss2json.com/v1/api.json?rss_url=https://www.antaranews.com/rss/terkini.xml", 10);
                else if (f == WorldFeed) World = FetchRss("http://rss.cnn.com/rss/edition_world.rss", 10);
                else if (f == QuoteFeed) FetchQuote();
                f.Updated = Environment.TickCount64;
                f.Demo = false;
                f.Fails = 0;
                f.Error = "";
                Log.W("[Net] " + f.Name + " OK");
            }
            catch (Exception ex)
            {
                f.Fails++;
                f.Error = ex.Message.Length > 0 ? ex.Message : ex.GetType().Name;
                Log.W("[Net] " + f.Name + " FAIL " + f.Error);
                f.NextTry = now + (30000 << FMathMin(f.Fails - 1, 3));
                if (f == QuoteFeed && f.Demo) SetLocalQuote((int)(now / 1000));
            }
        }

        private static bool FetchGeo()
        {
            try
            {
                Activity = "Location";
                string s = HttpGet("http://ip-api.com/json/?fields=status,city,lat,lon,offset,timezone", 2048);
                if (JsonLite.GetString(s, "status", 0) != "success") return false;
                string city = JsonLite.GetString(s, "city", 0);
                if (city != null && city.Length > 0) City = TextUtil.Clean(city);
                Lat = JsonLite.GetNumber(s, "lat", 0, Lat);
                Lon = JsonLite.GetNumber(s, "lon", 0, Lon);
                UtcOffsetMin = (int)(JsonLite.GetNumber(s, "offset", 0, UtcOffsetMin * 60) / 60);
                string tz = JsonLite.GetString(s, "timezone", 0);
                if (tz != null) TimeZone = tz;
                return true;
            }
            catch { return false; }
        }

        private static void FetchWeather()
        {
            string url = "https://api.open-meteo.com/v1/forecast?latitude=" + Lat.ToString("F3") + "&longitude=" + Lon.ToString("F3") +
                         "&current=temperature_2m,relative_humidity_2m,apparent_temperature,weather_code,wind_speed_10m" +
                         "&daily=weather_code,temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=4";
            string s = HttpGet(url, 4096);
            int cur = JsonLite.FindKey(s, "current", JsonLite.FindKey(s, "current_units", 0) + 1);
            if (cur < 0) throw new Exception("bad weather json");
            Temp = JsonLite.GetNumber(s, "temperature_2m", cur, Temp);
            Hum = JsonLite.GetNumber(s, "relative_humidity_2m", cur, Hum);
            Feels = JsonLite.GetNumber(s, "apparent_temperature", cur, Feels);
            WCode = (int)JsonLite.GetNumber(s, "weather_code", cur, WCode);
            Wind = JsonLite.GetNumber(s, "wind_speed_10m", cur, Wind);
            int daily = JsonLite.FindKey(s, "daily", JsonLite.FindKey(s, "daily_units", 0) + 1);
            if (daily > 0)
            {
                double[] codes = JsonLite.GetNumberArray(s, "weather_code", daily, 4);
                double[] mx = JsonLite.GetNumberArray(s, "temperature_2m_max", daily, 4);
                double[] mn = JsonLite.GetNumberArray(s, "temperature_2m_min", daily, 4);
                string[] dates = JsonLite.GetStringArray(s, "time", daily, 4);
                for (int i = 0; i < 4; i++)
                {
                    if (i < codes.Length) DayCode[i] = (int)codes[i];
                    if (i < mx.Length) DayMax[i] = mx[i];
                    if (i < mn.Length) DayMin[i] = mn[i];
                    if (i < dates.Length) DayDate[i] = dates[i];
                }
            }
        }

        private static void FetchCrypto()
        {
            string s = HttpGet("https://api.coingecko.com/api/v3/simple/price?ids=bitcoin,ethereum,solana,binancecoin&vs_currencies=usd,idr&include_24hr_change=true", 2048);
            int found = 0;
            for (int i = 0; i < Coins.Length; i++)
            {
                int p = JsonLite.FindKey(s, Coins[i].Id, 0);
                if (p < 0) continue;
                Coins[i].Usd = JsonLite.GetNumber(s, "usd", p, Coins[i].Usd);
                Coins[i].Idr = JsonLite.GetNumber(s, "idr", p, Coins[i].Idr);
                Coins[i].Change = JsonLite.GetNumber(s, "usd_24h_change", p, Coins[i].Change);
                found++;
            }
            if (found == 0) throw new Exception("no prices");
        }

        private static void FetchFx()
        {
            string s = HttpGet("https://open.er-api.com/v6/latest/USD", 6144);
            int r = JsonLite.FindKey(s, "rates", 0);
            if (r < 0) throw new Exception("no rates");
            for (int i = 0; i < FxCodes.Length; i++) FxRates[i] = JsonLite.GetNumber(s, FxCodes[i], r, FxRates[i]);
        }

        private static void FetchQuote()
        {
            string s = HttpGet("https://dummyjson.com/quotes/random", 2048);
            string q = JsonLite.GetString(s, "quote", 0);
            string a = JsonLite.GetString(s, "author", 0);
            if (q == null || q.Length < 3) throw new Exception("no quote");
            Quote = TextUtil.Clean(q);
            QuoteBy = a != null ? TextUtil.Clean(a) : "";
        }

        private static NewsItem[] FetchRss(string url, int max)
        {
            string xml = HttpGet(url, 9000);
            NewsItem[] tmp = new NewsItem[max];
            int n = 0;
            int pos = 0;
            while (n < max)
            {
                int item = xml.IndexOf("<item", pos);
                if (item < 0) break;
                int itemEnd = xml.IndexOf("</item>", item);
                if (itemEnd < 0) break;
                int e;
                string title = TextUtil.TagText(xml, "title", item, itemEnd, out e);
                if (title != null && title.Length > 0)
                {
                    var ni = new NewsItem();
                    ni.Title = title;
                    string desc = TextUtil.TagText(xml, "description", item, itemEnd, out e);
                    ni.Summary = desc ?? "";
                    string date = TextUtil.TagText(xml, "pubDate", item, itemEnd, out e);
                    ni.Time = ShortDate(date);
                    tmp[n++] = ni;
                }
                pos = itemEnd + 7;
            }
            if (n == 0) throw new Exception("no items");
            NewsItem[] r = new NewsItem[n];
            Array.Copy(tmp, r, n);
            return r;
        }

        private static NewsItem[] FetchRssJson(string url, int max)
        {
            string json = HttpGet(url, 9000);
            int pos = json.IndexOf("\"items\"");
            if (pos < 0) throw new Exception("no items");
            NewsItem[] tmp = new NewsItem[max];
            int n = 0;
            while (n < max)
            {
                int t = JsonLite.FindKey(json, "title", pos);
                if (t < 0) break;
                int next = JsonLite.FindKey(json, "title", t + 1);
                string title = JsonLite.GetString(json, "title", pos);
                if (title == null) break;
                var ni = new NewsItem();
                ni.Title = TextUtil.Clean(title);
                string date = JsonLite.GetString(json, "pubDate", t);
                ni.Time = ShortDate(date);
                int d = JsonLite.FindKey(json, "description", t);
                string desc = (d >= 0 && (next < 0 || d < next)) ? JsonLite.GetString(json, "description", t) : null;
                ni.Summary = desc != null ? TextUtil.Clean(desc) : "";
                if (ni.Title.Length > 0) tmp[n++] = ni;
                if (next < 0) break;
                pos = next - 8;
            }
            if (n == 0) throw new Exception("no items");
            NewsItem[] r = new NewsItem[n];
            Array.Copy(tmp, r, n);
            return r;
        }

        private static readonly string[] Months = new string[] { "Jan", "Feb", "Mar", "Apr", "Mei", "Jun", "Jul", "Agu", "Sep", "Okt", "Nov", "Des" };

        private static string ShortDate(string rfc)
        {
            // "2026-11-27 23:35:43" (rss2json, UTC) -> local "28 Nov 06:35"
            if (rfc != null && rfc.Length >= 16 && rfc[4] == '-' && rfc[10] == ' ')
            {
                try
                {
                    var dt = new DateTime(int.Parse(rfc.Substring(0, 4)), int.Parse(rfc.Substring(5, 2)), int.Parse(rfc.Substring(8, 2)),
                                          int.Parse(rfc.Substring(11, 2)), int.Parse(rfc.Substring(14, 2)), 0);
                    dt = dt.AddMinutes(UtcOffsetMin);
                    return dt.Day + " " + Months[dt.Month - 1] + " " + TextUtil.Pad2(dt.Hour) + ":" + TextUtil.Pad2(dt.Minute);
                }
                catch { }
            }
            return ShortRfc(rfc);
        }

        private static string ShortRfc(string rfc)
        {
            // "Sat, 28 Nov 2026 08:40:31 +0700" -> "28 Nov 08:40"
            if (rfc == null) return "";
            try
            {
                string[] p = rfc.Split(' ');
                if (p.Length >= 5) return p[1] + " " + p[2] + " " + p[4].Substring(0, 5);
            }
            catch { }
            return rfc;
        }

        public static string WeatherText(int code)
        {
            if (code == 0) return "Cerah";
            if (code <= 2) return "Cerah Berawan";
            if (code == 3) return "Berawan";
            if (code == 45 || code == 48) return "Berkabut";
            if (code >= 51 && code <= 57) return "Gerimis";
            if (code >= 61 && code <= 67) return "Hujan";
            if (code >= 71 && code <= 77) return "Salju";
            if (code >= 80 && code <= 82) return "Hujan Lokal";
            if (code >= 95) return "Badai Petir";
            return "Berawan";
        }
    }
}
