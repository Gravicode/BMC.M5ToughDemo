using System;

namespace BMC.M5ToughDemo.Core
{
    /// <summary>
    /// Fast integer math helpers. Angles are 0..1023 for a full turn,
    /// trig results are fixed point with 1024 == 1.0.
    /// </summary>
    public static class FMath
    {
        public const int One = 1024;
        public const int Full = 1024;
        private static readonly int[] _sin = new int[1024];
        private static uint _seed = 0x9E3779B9;

        static FMath()
        {
            for (int i = 0; i < 1024; i++)
            {
                _sin[i] = (int)(Math.Sin(i * Math.PI * 2.0 / 1024.0) * 1024.0);
            }
        }

        public static void Seed(uint s) { _seed = s == 0 ? 0x1234567u : s; }

        public static int Sin(int a) { return _sin[a & 1023]; }

        public static int Cos(int a) { return _sin[(a + 256) & 1023]; }

        public static uint NextU()
        {
            uint x = _seed;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _seed = x;
            return x;
        }

        /// <summary>Random 0..n-1</summary>
        public static int Rand(int n)
        {
            if (n <= 1) return 0;
            return (int)(NextU() % (uint)n);
        }

        /// <summary>Random a..b inclusive</summary>
        public static int Rand(int a, int b)
        {
            if (b <= a) return a;
            return a + Rand(b - a + 1);
        }

        public static int Abs(int v) { return v < 0 ? -v : v; }

        public static int Min(int a, int b) { return a < b ? a : b; }

        public static int Max(int a, int b) { return a > b ? a : b; }

        public static int Clamp(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }

        public static double Clamp(double v, double lo, double hi) { return v < lo ? lo : (v > hi ? hi : v); }

        /// <summary>Linear interpolation, t in 0..1024</summary>
        public static int Lerp(int a, int b, int t) { return a + (((b - a) * t) >> 10); }

        /// <summary>Ease out cubic, t in 0..1024 -> 0..1024</summary>
        public static int EaseOut(int t)
        {
            t = Clamp(t, 0, 1024);
            int inv = 1024 - t;
            return 1024 - (int)(((long)inv * inv * inv) >> 20);
        }

        /// <summary>Ease out back (overshoot), t in 0..1024 -> ~0..1100</summary>
        public static int EaseOutBack(int t)
        {
            t = Clamp(t, 0, 1024);
            double x = t / 1024.0 - 1.0;
            const double c1 = 1.70158;
            const double c3 = c1 + 1.0;
            return (int)((1.0 + c3 * x * x * x + c1 * x * x) * 1024.0);
        }

        public static int ISqrt(int v)
        {
            if (v <= 0) return 0;
            int r = v;
            int x = (r + 1) >> 1;
            while (x < r)
            {
                r = x;
                x = (x + v / x) >> 1;
            }
            return r;
        }

        /// <summary>Approximate atan2 returning angle in 0..1023</summary>
        public static int Atan2(int y, int x)
        {
            if (x == 0 && y == 0) return 0;
            double a = Math.Atan2(y, x);
            int r = (int)(a * 1024.0 / (Math.PI * 2.0));
            return r & 1023;
        }

        /// <summary>Smooth value noise-ish 1D generator using sine sums. t in ms.</summary>
        public static int Wave(long t, int p1, int p2, int p3)
        {
            return (Sin((int)(t / p1)) + Sin((int)(t / p2)) / 2 + Sin((int)(t / p3)) / 4);
        }
    }
}
