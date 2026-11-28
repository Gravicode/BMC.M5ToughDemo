using System.Drawing;
using BMC.M5ToughDemo.Core;

namespace BMC.M5ToughDemo.Savers
{
    /// <summary>
    /// Full screen host for a screensaver with auto-hiding HUD (prev / exit / next / shuffle).
    /// </summary>
    public class SaverScene : Scene
    {
        public const int Count = 12;
        private int _idx;
        private Saver _saver;
        private Gfx _canvas;
        private readonly bool _fromIdle;
        private bool _shuffle;
        private long _hudUntil;
        private long _switchAt;
        private long _t;
        private int _dt = 28;

        public SaverScene(int index, bool fromIdle)
        {
            _idx = index;
            _fromIdle = fromIdle;
            _shuffle = fromIdle;
        }

        public SaverScene(int index, bool fromIdle, bool shuffle) : this(index, fromIdle)
        {
            _shuffle = shuffle;
        }

        public override string Title { get { return "Saver"; } }

        public override bool FullScreen { get { return true; } }

        public override Scene Parent() { return App.Make(App.GalleryFactory); }

        public static Saver Create(int i)
        {
            switch (i)
            {
                case 0: return new SpectrumSaver();
                case 1: return new ScopeSaver();
                case 2: return new VortexSaver();
                case 3: return new StarfieldSaver();
                case 4: return new MystifySaver();
                case 5: return new FlyingPanesSaver();
                case 6: return new BezierSaver();
                case 7: return new PipesSaver();
                case 8: return new MarqueeSaver();
                case 9: return new PlasmaSaver();
                case 10: return new MatrixSaver();
                default: return new FireSaver();
            }
        }

        public override void Enter()
        {
            Load(_idx);
            _hudUntil = _fromIdle ? 0 : Age + 2500;
        }

        private void Load(int i)
        {
            _idx = ((i % Count) + Count) % Count;
            _saver = Create(_idx);
            _canvas = (_saver.Persistent && App.BgG != null) ? App.BgG : App.G;
            _saver.Init(_canvas);
            _switchAt = Age + 20000;
            _t = 0;
        }

        public override void Update(int dt)
        {
            _t += dt;
            _dt = dt;
            if (_fromIdle && (Input.Pressed || Input.Tapped))
            {
                App.GoHome();
                return;
            }
            if (Input.Tapped)
            {
                bool hud = Age < _hudUntil;
                if (hud && Input.StartY > 196)
                {
                    int b = Input.StartX / 80;
                    if (b == 0) Load(_idx - 1);
                    else if (b == 1) { App.Go(App.Make(App.GalleryFactory)); return; }
                    else if (b == 2) Load(_idx + 1);
                    else { _shuffle = !_shuffle; _switchAt = Age + 20000; }
                }
                _hudUntil = Age + 3000;
            }
            if (Input.Swipe == Input.SwipeLeft) Load(_idx + 1);
            if (Input.Swipe == Input.SwipeRight) Load(_idx - 1);
            if (_shuffle && Age > _switchAt) Load(_idx + 1 + FMath.Rand(Count - 1));
        }

        public override void Draw(Gfx g)
        {
            _saver.Step(_canvas, _dt, _t);
            if (_canvas != g) g.Image(App.BgBitmap, 0, 0);

            if (Age < _hudUntil)
            {
                g.RectA(0, 0, 320, 24, Theme.Black, 170);
                g.PText(_saver.Name, 8, 8, 2, Theme.White);
                g.PTextR(_saver.Style + "  " + (_idx + 1) + "/" + Count, 312, 9, 1, Theme.Accent);
                g.RectA(0, 196, 320, 44, Theme.Black, 170);
                string[] l = new string[] { "< PREV", "EXIT", "NEXT >", _shuffle ? "SHUFFLE:ON" : "SHUFFLE" };
                for (int i = 0; i < 4; i++)
                {
                    bool held = Input.HoldIn(i * 80, 196, 80, 44);
                    if (held || (i == 3 && _shuffle)) g.Round(i * 80 + 4, 202, 72, 32, 6, i == 1 ? Theme.Bad : Theme.Accent3);
                    else g.RoundFrame(i * 80 + 4, 202, 72, 32, 6, Theme.TextDim);
                    g.PTextC(l[i], i * 80 + 40, 215, 1, Theme.White);
                }
            }
        }
    }
}
