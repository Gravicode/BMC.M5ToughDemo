namespace BMC.M5ToughDemo
{
    /// <summary>
    /// Application wide configuration. Edit WiFi credentials / location here.
    /// </summary>
    public static class Config
    {
        public const string AppName = "TOUGH OS";
        public const string AppVersion = "1.0.0";
        public const string Studio = "Gravicode Studios";
        public const string Lead = "Kang Fadhil";

        // ---- WiFi ----
        // credentials live in Secrets.cs (git-ignored); copy Secrets.example.cs to create it
        public const string WifiSsid = Secrets.WifiSsid;
        public const string WifiPassword = Secrets.WifiPassword;
        public const int WifiConnectTimeoutMs = 25000;

        // ---- Location fallback (used when IP geolocation is unavailable) ----
        public const bool UseIpGeolocation = true;
        public const string DefaultCity = "Jakarta";
        public const double DefaultLat = -6.2;
        public const double DefaultLon = 106.85;
        public const int DefaultUtcOffsetMinutes = 7 * 60; // WIB

        // ---- Realtime info refresh ----
        public const int InfoRefreshMinutes = 10;

        // ---- Idle screensaver on main menu (ms) ----
        public const int IdleSaverMs = 90000;

        // ---- Diagnostics: cycle through all scenes and log frame timings ----
        public const bool Benchmark = false;

        // ---- Storage ----
        public const string ScoreFile = "I:\\gravi_scores.txt";
    }
}
