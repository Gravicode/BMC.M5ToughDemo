using BMC.M5ToughDemo.Hardware;

namespace BMC.M5ToughDemo.Core
{
    /// <summary>
    /// Touch state machine built on polling (gives press / drag / release / tap / swipe).
    /// </summary>
    public static class Input
    {
        public const int SwipeNone = 0, SwipeLeft = 1, SwipeRight = 2, SwipeUp = 3, SwipeDown = 4;

        public static bool Down;      // finger currently on screen
        public static bool Pressed;   // went down this frame
        public static bool Released;  // went up this frame
        public static bool Tapped;    // released quickly without much movement
        public static int Swipe;      // swipe direction on release
        public static int X, Y;       // current (or last) position
        public static int StartX, StartY;
        public static int DX, DY;     // delta since previous frame
        public static bool Dragging;  // moved beyond tap threshold
        public static long DownTime;
        public static long LastActivity;

        private static long _lastSeen;
        private static int _px, _py;
        private static bool _suppress;

        public static void Poll(long now)
        {
            Pressed = Released = Tapped = false;
            Swipe = SwipeNone;
            DX = DY = 0;

            int x, y;
            bool touching = Board.ReadTouch(out x, out y);
            if (touching)
            {
                x = FMath.Clamp(x, 0, Gfx.W - 1);
                y = FMath.Clamp(y, 0, Gfx.H - 1);
                _lastSeen = now;
                LastActivity = now;
                if (!Down)
                {
                    Down = true;
                    Pressed = !_suppress;
                    StartX = _px = X = x;
                    StartY = _py = Y = y;
                    DownTime = now;
                    Dragging = false;
                }
                else
                {
                    // light smoothing to reduce jitter
                    X = (X + x * 3) >> 2;
                    Y = (Y + y * 3) >> 2;
                    DX = X - _px;
                    DY = Y - _py;
                    _px = X;
                    _py = Y;
                    if (FMath.Abs(X - StartX) > 12 || FMath.Abs(Y - StartY) > 12) Dragging = true;
                }
            }
            else if (Down && now - _lastSeen > 45)
            {
                // released (with small grace period against dropped samples)
                Down = false;
                if (_suppress) { _suppress = false; return; }
                Released = true;
                int mx = X - StartX, my = Y - StartY;
                long dur = now - DownTime;
                if (!Dragging && dur < 600) Tapped = true;
                else if (dur < 700)
                {
                    if (FMath.Abs(mx) > FMath.Abs(my) && FMath.Abs(mx) > 35) Swipe = mx < 0 ? SwipeLeft : SwipeRight;
                    else if (FMath.Abs(my) > 35) Swipe = my < 0 ? SwipeUp : SwipeDown;
                }
            }
        }

        /// <summary>Ignore the current touch until it is released (used on scene change).</summary>
        public static void Consume()
        {
            Pressed = Released = Tapped = false;
            Swipe = SwipeNone;
            if (Down) _suppress = true;
        }

        public static bool In(int px, int py, int x, int y, int w, int h)
        {
            return px >= x && px < x + w && py >= y && py < y + h;
        }

        /// <summary>Tap that started and ended within the rectangle.</summary>
        public static bool TapIn(int x, int y, int w, int h)
        {
            return Tapped && In(StartX, StartY, x, y, w, h);
        }

        public static bool PressIn(int x, int y, int w, int h)
        {
            return Pressed && In(X, Y, x, y, w, h);
        }

        public static bool HoldIn(int x, int y, int w, int h)
        {
            return Down && !_suppress && In(X, Y, x, y, w, h);
        }

        public static bool IsHeld { get { return Down && !_suppress; } }
    }
}
