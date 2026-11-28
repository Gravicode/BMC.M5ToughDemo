namespace BMC.M5ToughDemo.Core
{
    /// <summary>
    /// Small list of screen rectangles touched during a frame. Rectangles that overlap
    /// (or are close enough that merging costs little) are merged, so the list stays short:
    /// every restore / flush is a native call with a fixed overhead.
    /// Coordinates are half-open: [x0,x1) x [y0,y1).
    /// </summary>
    public class DirtyRects
    {
        public const int Max = 6;
        private const int Slack = 1600; // px of extra area accepted to save one rectangle

        public readonly int[] X0 = new int[Max];
        public readonly int[] Y0 = new int[Max];
        public readonly int[] X1 = new int[Max];
        public readonly int[] Y1 = new int[Max];
        public int Count;
        private int _last = -1;

        public void Clear() { Count = 0; _last = -1; }

        public int Area()
        {
            int a = 0;
            for (int i = 0; i < Count; i++) a += (X1[i] - X0[i]) * (Y1[i] - Y0[i]);
            return a;
        }

        public void AddAll(DirtyRects o)
        {
            for (int i = 0; i < o.Count; i++) Add(o.X0[i], o.Y0[i], o.X1[i], o.Y1[i]);
        }

        public void Add(int x0, int y0, int x1, int y1)
        {
            if (x0 < 0) x0 = 0;
            if (y0 < 0) y0 = 0;
            if (x1 > Gfx.W) x1 = Gfx.W;
            if (y1 > Gfx.H) y1 = Gfx.H;
            if (x1 <= x0 || y1 <= y0) return;

            // fast path: inside the rectangle touched last (very common for nearby primitives)
            int l = _last;
            if (l >= 0 && l < Count && x0 >= X0[l] && y0 >= Y0[l] && x1 <= X1[l] && y1 <= Y1[l]) return;

            // already covered?
            for (int i = 0; i < Count; i++)
                if (x0 >= X0[i] && y0 >= Y0[i] && x1 <= X1[i] && y1 <= Y1[i]) { _last = i; return; }

            int best = -1, bestCost = int.MaxValue;
            int na = (x1 - x0) * (y1 - y0);
            for (int i = 0; i < Count; i++)
            {
                int cost = MergeCost(i, x0, y0, x1, y1, na);
                if (cost < bestCost) { bestCost = cost; best = i; }
            }
            if (best >= 0 && (bestCost <= Slack || Count >= Max))
            {
                Merge(best, x0, y0, x1, y1);
                _last = Coalesce(best);
                return;
            }
            X0[Count] = x0; Y0[Count] = y0; X1[Count] = x1; Y1[Count] = y1;
            _last = Count;
            Count++;
        }

        private int MergeCost(int i, int x0, int y0, int x1, int y1, int na)
        {
            int ux0 = X0[i] < x0 ? X0[i] : x0;
            int uy0 = Y0[i] < y0 ? Y0[i] : y0;
            int ux1 = X1[i] > x1 ? X1[i] : x1;
            int uy1 = Y1[i] > y1 ? Y1[i] : y1;
            int ua = (ux1 - ux0) * (uy1 - uy0);
            int ia = (X1[i] - X0[i]) * (Y1[i] - Y0[i]);
            return ua - ia - na;
        }

        private void Merge(int i, int x0, int y0, int x1, int y1)
        {
            if (x0 < X0[i]) X0[i] = x0;
            if (y0 < Y0[i]) Y0[i] = y0;
            if (x1 > X1[i]) X1[i] = x1;
            if (y1 > Y1[i]) Y1[i] = y1;
        }

        /// <summary>After growing rect i, absorb any other rect that is now cheap to merge.</summary>
        private int Coalesce(int i)
        {
            bool again = true;
            while (again)
            {
                again = false;
                for (int j = 0; j < Count; j++)
                {
                    if (j == i) continue;
                    int na = (X1[j] - X0[j]) * (Y1[j] - Y0[j]);
                    if (MergeCost(i, X0[j], Y0[j], X1[j], Y1[j], na) <= Slack)
                    {
                        Merge(i, X0[j], Y0[j], X1[j], Y1[j]);
                        // remove j (swap with last)
                        Count--;
                        if (j != Count)
                        {
                            X0[j] = X0[Count]; Y0[j] = Y0[Count]; X1[j] = X1[Count]; Y1[j] = Y1[Count];
                            if (i == Count) i = j;
                        }
                        again = true;
                        break;
                    }
                }
            }
            return i;
        }
    }
}
