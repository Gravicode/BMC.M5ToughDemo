using BMC.M5ToughDemo.Core;

namespace BMC.M5ToughDemo.Savers
{
    /// <summary>
    /// Base for screensavers. Persistent savers draw onto an off-screen canvas that is
    /// kept between frames (trails / growing art); others repaint the full frame.
    /// </summary>
    public abstract class Saver
    {
        public abstract string Name { get; }

        public abstract string Style { get; }

        public virtual bool Persistent { get { return false; } }

        public virtual void Init(Gfx c) { c.Clear(Theme.Black); }

        public abstract void Step(Gfx c, int dt, long t);

        /// <summary>Simulated music energy used by the visualizers (beat at 128 BPM).</summary>
        public static int Beat(long t)
        {
            int ph = (int)(t % 469);
            int env = 1024 - ph * 1024 / 469;
            return env * env >> 10;
        }
    }
}
