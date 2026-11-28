namespace BMC.M5ToughDemo.Hardware
{
    /// <summary>
    /// A single measured (or simulated) value with history ring buffer.
    /// </summary>
    public class Metric
    {
        public const int HistLen = 120;

        public readonly string Name;
        public readonly string Unit;
        public readonly double Min;
        public readonly double Max;
        public readonly int Decimals;

        public double Value;
        public bool Simulated = true;
        public bool HasValue;
        public readonly double[] Hist = new double[HistLen];
        public int Count;
        private int _head;

        public Metric(string name, string unit, double min, double max, int decimals)
        {
            Name = name;
            Unit = unit;
            Min = min;
            Max = max;
            Decimals = decimals;
        }

        public void Set(double v, bool simulated)
        {
            Value = v;
            Simulated = simulated;
            HasValue = true;
        }

        /// <summary>Record current value into history (called on a fixed cadence).</summary>
        public void Sample()
        {
            if (!HasValue) return;
            Hist[_head] = Value;
            _head = (_head + 1) % HistLen;
            if (Count < HistLen) Count++;
        }

        /// <summary>i = 0 oldest .. Count-1 newest</summary>
        public double At(int i)
        {
            int idx = (_head - Count + i + HistLen * 2) % HistLen;
            return Hist[idx];
        }

        /// <summary>0..1024 normalised position of value in range.</summary>
        public int Norm(double v)
        {
            double n = (v - Min) / (Max - Min);
            if (n < 0) n = 0;
            if (n > 1) n = 1;
            return (int)(n * 1024);
        }

        public string Format()
        {
            return HasValue ? Format(Value) : "--";
        }

        public string Format(double v)
        {
            if (Decimals <= 0) return ((int)(v + (v >= 0 ? 0.5 : -0.5))).ToString();
            return v.ToString(Decimals == 1 ? "F1" : "F2");
        }
    }
}
