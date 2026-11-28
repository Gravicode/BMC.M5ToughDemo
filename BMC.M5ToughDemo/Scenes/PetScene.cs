using System;
using System.Drawing;
using BMC.M5ToughDemo.Core;
using BMC.M5ToughDemo.Net;

namespace BMC.M5ToughDemo.Scenes
{
    /// <summary>
    /// "Mochi" - an original virtual pet. A soft 3D-shaded blob with needs
    /// (food, water, hygiene, energy, fun), emotions and touch interaction.
    /// </summary>
    public class PetScene : Scene
    {
        // needs 0..1000
        private int _food, _water, _clean, _energy, _fun;
        private bool _sleeping;
        private int _action = ActNone;
        private long _actionAt;
        private long _lastPet;
        private int _petStrokes;
        private long _nextBlink;
        private long _blinkAt = -1000;
        private string _say = "";
        private long _sayAt = -10000;
        private long _nextTalk;
        private long _lastSave;
        private int _lookX, _lookY;
        private int _hop;          // 8-bit fixed height for play jumps
        private int _hopV;
        private long _born;
        private int _roomHour = -1;

        private const int ActNone = 0, ActEat = 1, ActDrink = 2, ActBath = 3, ActPlay = 4, ActRefuse = 5;
        private const int PX = 160, PY = 132, PR = 42;
        private const int MoodEcstatic = 0, MoodHappy = 1, MoodOk = 2, MoodSad = 3, MoodStressed = 4, MoodSleepy = 5;

        private static readonly string[] MoodNames = new string[] { "SUPER HEPI", "SENANG", "BIASA", "SEDIH", "STRES", "NGANTUK" };
        private static readonly string[] Actions = new string[] { "MAKAN", "MINUM", "MANDI", "TIDUR", "MAIN" };

        // hearts / bubbles / zzz particles
        private const int MaxFx = 24;
        private readonly int[] _fxX = new int[MaxFx], _fxY = new int[MaxFx], _fxT = new int[MaxFx], _fxLife = new int[MaxFx];
        private readonly long[] _fxAt = new long[MaxFx];
        private int _fxNext;

        public override string Title { get { return "Pet"; } }

        public override Scene Parent() { return new MainMenuScene(); }

        public override void Enter()
        {
            _food = Storage.GetInt("pet_food", 700);
            _water = Storage.GetInt("pet_water", 700);
            _clean = Storage.GetInt("pet_clean", 800);
            _energy = Storage.GetInt("pet_energy", 800);
            _fun = Storage.GetInt("pet_fun", 600);
            _sleeping = Storage.GetInt("pet_sleep", 0) == 1;
            int bornMin = Storage.GetInt("pet_born", 0);
            int savedMin = Storage.GetInt("pet_time", 0);
            int nowMin = NowMinutes();
            if (bornMin == 0 && nowMin > 0) { bornMin = nowMin; Storage.SetInt("pet_born", bornMin); }
            _born = bornMin;
            if (savedMin > 0 && nowMin > savedMin)
            {
                // offline decay (capped at 8 hours)
                int el = FMath.Min(nowMin - savedMin, 480);
                Decay(el * 60000L, true);
            }
            _nextBlink = Age + 2000;
            _nextTalk = Age + 1500;
            Say(Greeting());
        }

        public override void Exit() { Save(true); }

        private static int NowMinutes()
        {
            DateTime u = DateTime.UtcNow;
            if (u.Year < 2024) return 0;
            return (int)((u.Ticks / TimeSpan.TicksPerMinute) - (new DateTime(2024, 1, 1).Ticks / TimeSpan.TicksPerMinute));
        }

        private void Save(bool force)
        {
            Storage.SetInt("pet_food", _food);
            Storage.SetInt("pet_water", _water);
            Storage.SetInt("pet_clean", _clean);
            Storage.SetInt("pet_energy", _energy);
            Storage.SetInt("pet_fun", _fun);
            Storage.SetInt("pet_sleep", _sleeping ? 1 : 0);
            int m = NowMinutes();
            if (m > 0) Storage.SetInt("pet_time", m);
            Storage.Save(force);
        }

        private string Greeting()
        {
            int h = NetService.LocalNow.Hour;
            if (_sleeping) return "Zzz...";
            if (h < 11) return "Selamat pagi!";
            if (h < 15) return "Selamat siang!";
            if (h < 18) return "Selamat sore!";
            return "Selamat malam!";
        }

        private void Say(string s)
        {
            _say = s;
            _sayAt = Age;
        }

        // ------------------------------------------------------------------ simulation
        private void Decay(long ms, bool offline)
        {
            // rates per minute (x1000 scale): fairly quick so changes are visible in a demo
            int min100 = (int)(ms * 100 / 60000); // minutes * 100
            if (min100 <= 0) return;
            _food = Clamp(_food - 25 * min100 / 100);
            _water = Clamp(_water - 35 * min100 / 100);
            _clean = Clamp(_clean - 12 * min100 / 100);
            if (_sleeping)
            {
                _energy = Clamp(_energy + 90 * min100 / 100);
                if (_energy >= 1000 && !offline) { _sleeping = false; Say("Hoaam... segar!"); }
            }
            else _energy = Clamp(_energy - 15 * min100 / 100);
            _fun = Clamp(_fun - (_sleeping ? 5 : 20) * min100 / 100);
        }

        private static int Clamp(int v) { return v < 0 ? 0 : (v > 1000 ? 1000 : v); }

        private int Mood()
        {
            if (_sleeping) return MoodSleepy;
            int low = 0;
            if (_food < 200) low++;
            if (_water < 200) low++;
            if (_clean < 200) low++;
            if (_fun < 200) low++;
            if (low >= 2 || _food < 80 || _water < 80) return MoodStressed;
            if (_energy < 180) return MoodSleepy;
            int avg = (_food + _water + _clean + _energy + _fun) / 5;
            if (Age - _lastPet < 2500 && avg > 400) return MoodEcstatic;
            if (avg > 720) return MoodHappy;
            if (avg > 450 && low == 0) return MoodOk;
            return MoodSad;
        }

        public override void Update(int dt)
        {
            if (Ui.BackTapped()) { App.GoHome(); return; }

            Decay(dt, false);

            // action bar
            if (Input.Tapped && Input.StartY >= 200 && _action == ActNone)
            {
                int idx = Input.StartX / 64;
                DoAction(idx);
            }

            if (_action != ActNone)
            {
                long t = Age - _actionAt;
                int dur = _action == ActEat ? 2000 : (_action == ActDrink ? 1800 : (_action == ActBath ? 2600 : (_action == ActPlay ? 2400 : 1200)));
                if (_action == ActBath && (t / 120) % 2 == 0) Fx(PX + FMath.Rand(-50, 50), PY + FMath.Rand(-40, 30), 1);
                if (_action == ActEat && t > 700 && (t / 200) % 2 == 0 && FMath.Rand(3) == 0) Fx(PX + FMath.Rand(-10, 10), PY + 16, 3);
                if (t > dur) FinishAction();
            }

            // play hop physics
            if (_action == ActPlay)
            {
                _hopV -= 9 * dt;
                _hop += _hopV * dt / 64;
                if (_hop < 0) { _hop = 0; _hopV = 2600; }
            }
            else _hop = 0;

            // petting: rubbing the pet
            if (!_sleeping && Input.IsHeld && InPet(Input.X, Input.Y) && _action == ActNone)
            {
                if (Input.Dragging && (FMath.Abs(Input.DX) + FMath.Abs(Input.DY)) > 2)
                {
                    _petStrokes++;
                    _lastPet = Age;
                    _fun = Clamp(_fun + 2);
                    if (_petStrokes % 12 == 0) Fx(PX + FMath.Rand(-30, 30), PY - 40, 0);
                    if (_petStrokes % 60 == 0) Say(FMath.Rand(2) == 0 ? "Hihihi geli!" : "Enaknya dielus~");
                }
            }
            else if (Input.Tapped && InPet(Input.StartX, Input.StartY))
            {
                if (_sleeping) { Say("Zzz... (jangan ganggu)"); }
                else
                {
                    _lastPet = Age;
                    _fun = Clamp(_fun + 15);
                    Fx(PX, PY - 50, 0);
                    _hop = 1; _hopV = 1800;
                    Say(TapLine());
                }
            }
            if (_hop > 0 && _action != ActPlay)
            {
                _hopV -= 9 * dt;
                _hop += _hopV * dt / 64;
                if (_hop <= 0) _hop = 0;
            }

            // eyes follow the finger
            int tx = 0, ty = 0;
            if (Input.IsHeld) { tx = FMath.Clamp((Input.X - PX) / 12, -5, 5); ty = FMath.Clamp((Input.Y - PY) / 14, -4, 4); }
            else { tx = FMath.Sin((int)(Age / 9)) * 3 >> 10; ty = FMath.Sin((int)(Age / 13)) * 1 >> 10; }
            _lookX += (tx - _lookX) / 2;
            _lookY += (ty - _lookY) / 2;

            // blinking
            if (Age >= _nextBlink) { _blinkAt = Age; _nextBlink = Age + 2500 + FMath.Rand(3000); }

            // ambient chatter
            if (Age >= _nextTalk)
            {
                _nextTalk = Age + 9000 + FMath.Rand(6000);
                string s = NeedLine();
                if (s != null) Say(s);
            }

            // fx
            for (int i = 0; i < MaxFx; i++) if (_fxLife[i] > 0) _fxLife[i] -= dt;

            if (Age - _lastSave > 30000) { _lastSave = Age; Save(false); }
        }

        private bool InPet(int x, int y)
        {
            int dx = x - PX, dy = y - PY;
            return dx * dx + dy * dy < (PR + 8) * (PR + 8);
        }

        private string TapLine()
        {
            switch (Mood())
            {
                case MoodStressed: return "Aku lagi stres...";
                case MoodSad: return "Temani aku dong...";
                case MoodSleepy: return "Ngantuk banget...";
                default:
                    string[] l = new string[] { "Hai! Aku Mochi!", "Yay!", "Main yuk!", "Kamu baik deh", "Hehe :)" };
                    return l[FMath.Rand(l.Length)];
            }
        }

        private string NeedLine()
        {
            if (_sleeping) return "Zzz...";
            if (_water < 250) return "Haus... mau minum";
            if (_food < 250) return "Lapar... kruuuk";
            if (_clean < 250) return "Badanku kotor, mandi yuk";
            if (_energy < 200) return "Hoaam... ngantuk";
            if (_fun < 250) return "Bosan... ajak main dong";
            if (FMath.Rand(3) == 0)
            {
                string[] l = new string[] { "La la la~", "Hari yang indah!", "Aku sayang kamu", "Gravicode keren!" };
                return l[FMath.Rand(l.Length)];
            }
            return null;
        }

        private void DoAction(int idx)
        {
            if (idx == 3)
            {
                _sleeping = !_sleeping;
                if (_sleeping && _energy > 900) { _sleeping = false; Refuse("Belum ngantuk!"); return; }
                Say(_sleeping ? "Selamat tidur..." : "Pagi! Aku bangun");
                return;
            }
            if (_sleeping) { Say("Zzz... (lagi tidur)"); return; }
            switch (idx)
            {
                case 0:
                    if (_food > 920) { Refuse("Kenyang ah!"); return; }
                    Start(ActEat); Say("Nyam nyam!"); break;
                case 1:
                    if (_water > 920) { Refuse("Udah nggak haus"); return; }
                    Start(ActDrink); Say("Gluk gluk..."); break;
                case 2:
                    Start(ActBath); Say("Byur! Segarnya~"); break;
                case 4:
                    if (_energy < 150) { Refuse("Capek... tidur dulu"); return; }
                    Start(ActPlay); _hop = 1; _hopV = 2600; Say("Wiii! Seru!"); break;
            }
        }

        private void Refuse(string s)
        {
            Start(ActRefuse);
            Say(s);
        }

        private void Start(int a)
        {
            _action = a;
            _actionAt = Age;
        }

        private void FinishAction()
        {
            switch (_action)
            {
                case ActEat: _food = Clamp(_food + 320); _fun = Clamp(_fun + 30); Fx(PX, PY - 50, 0); break;
                case ActDrink: _water = Clamp(_water + 380); Fx(PX, PY - 50, 0); break;
                case ActBath: _clean = 1000; _fun = Clamp(_fun + 40); _energy = Clamp(_energy - 30); break;
                case ActPlay: _fun = Clamp(_fun + 280); _energy = Clamp(_energy - 120); _food = Clamp(_food - 60); _water = Clamp(_water - 80); Fx(PX, PY - 50, 0); Fx(PX + 20, PY - 40, 0); break;
            }
            _action = ActNone;
            _hop = 0;
            Save(false);
        }

        /// <summary>type 0 heart, 1 bubble, 2 zzz, 3 crumb</summary>
        private void Fx(int x, int y, int type)
        {
            int k = _fxNext;
            _fxNext = (_fxNext + 1) % MaxFx;
            _fxX[k] = x; _fxY[k] = y; _fxT[k] = type;
            _fxLife[k] = type == 3 ? 500 : 1400;
            _fxAt[k] = Age;
        }

        // ------------------------------------------------------------------ drawing
        private void DrawRoom(Gfx g)
        {
            int h = NetService.LocalNow.Hour;
            bool night = h < 6 || h >= 18;
            g.VGradient(0, 26, Gfx.W, 150, Color.FromArgb(255, 220, 200), Color.FromArgb(250, 190, 170));
            // wallpaper dots
            for (int y = 36; y < 170; y += 22)
                for (int x = 10 + ((y / 22) % 2) * 11; x < 320; x += 22)
                    g.Circle(x, y, 2, Color.FromArgb(255, 205, 185));
            // window
            Color sky0 = night ? Color.FromArgb(10, 10, 50) : Color.FromArgb(120, 200, 255);
            Color sky1 = night ? Color.FromArgb(40, 30, 90) : Color.FromArgb(200, 240, 255);
            g.Round(226, 36, 80, 64, 6, Color.FromArgb(150, 100, 70));
            g.VGradient(232, 42, 68, 52, sky0, sky1);
            if (night) { g.Circle(282, 56, 7, Theme.Yellow); g.Circle(285, 54, 6, sky0); g.Pixel(245, 52, Theme.White); g.Pixel(260, 70, Theme.White); g.Pixel(250, 80, Theme.White); }
            else { g.Circle(250, 58, 8, Theme.Yellow); g.Ellipse(280, 76, 12, 5, Theme.White); }
            g.Rect(265, 42, 3, 52, Color.FromArgb(150, 100, 70));
            g.Rect(232, 66, 68, 3, Color.FromArgb(150, 100, 70));
            // floor
            g.VGradient(0, 168, Gfx.W, 32, Color.FromArgb(200, 140, 90), Color.FromArgb(150, 95, 60));
            for (int x = 0; x < 320; x += 40) g.VLine(x, 168, 32, Color.FromArgb(170, 110, 70));
            // rug
            g.Ellipse(PX, 178, 90, 12, Color.FromArgb(120, 190, 220));
            g.Ellipse(PX, 178, 76, 9, Color.FromArgb(160, 220, 240));
            // plant
            g.Round(18, 136, 26, 32, 4, Color.FromArgb(200, 90, 60));
            g.Ellipse(24, 124, 8, 16, Theme.Green);
            g.Ellipse(38, 122, 8, 18, Color.FromArgb(60, 170, 80));
            g.Ellipse(31, 116, 7, 18, Color.FromArgb(80, 200, 100));
        }

        private void DrawPet(Gfx g, int mood)
        {
            long t = Age;
            bool shake = mood == MoodStressed && (t / 1500) % 3 == 0;
            int sx = shake ? (FMath.Sin((int)(t * 4)) * 3 >> 10) : 0;
            if (_action == ActRefuse) sx = FMath.Sin((int)(t * 3)) * 5 >> 10;
            int breath = FMath.Sin((int)(t / (_sleeping ? 5 : 3))) * (_sleeping ? 3 : 2) >> 10;
            int hop = _hop >> 8;
            // squash on landing / stretch in air
            int squash = 0;
            if (_action == ActPlay || hop > 0) squash = hop > 4 ? -4 : (hop == 0 ? 5 : 0);
            int rx = PR + breath + squash;
            int ry = PR - breath - squash;
            int cx = PX + sx;
            int cy = PY + (PR - ry) - hop;

            // shadow shrinks while in the air
            int shw = FMath.Max(16, 40 - hop / 2);
            g.B.DrawEllipse(Color.FromArgb(120, 80, 70), 0, PX, 174, shw, 6, Color.FromArgb(90, 60, 60), 0, 0, Color.FromArgb(90, 60, 60), 0, 0, 120);

            Color light = Color.FromArgb(255, 235, 200), dark = Color.FromArgb(240, 130, 70);
            if (_clean < 300) { light = Theme.Mix(light, Color.FromArgb(170, 150, 120), 110); dark = Theme.Mix(dark, Color.FromArgb(120, 90, 60), 110); }
            if (mood == MoodStressed) { dark = Theme.Mix(dark, Color.FromArgb(150, 120, 200), 70); }

            // feet
            g.Ball(cx - 20, cy + ry - 4, 11, light, dark);
            g.Ball(cx + 20, cy + ry - 4, 11, light, dark);
            // ears / antenna
            int wob = FMath.Sin((int)(t / 2)) * 4 >> 10;
            g.ThickLine(cx - 14, cy - ry + 8, cx - 22 + wob, cy - ry - 12, dark, 3);
            g.ThickLine(cx + 14, cy - ry + 8, cx + 22 - wob, cy - ry - 12, dark, 3);
            g.Ball(cx - 22 + wob, cy - ry - 14, 6, Color.FromArgb(255, 190, 220), Theme.Accent2);
            g.Ball(cx + 22 - wob, cy - ry - 14, 6, Color.FromArgb(255, 190, 220), Theme.Accent2);
            // body with 3D gradient
            g.B.DrawEllipse(dark, 1, cx, cy, rx, ry, light, cx - rx / 2, cy - ry, dark, cx + rx / 2, cy + ry, Gfx.Opaque);
            // belly
            g.B.DrawEllipse(light, 0, cx, cy + ry / 3, rx * 3 / 5, ry / 2, Color.FromArgb(255, 245, 225), cx, cy, light, cx, cy + ry, 200);
            // specular highlight
            g.CircleA(cx - rx / 3, cy - ry / 2, 10, Theme.White, 140);
            g.CircleA(cx - rx / 3 - 3, cy - ry / 2 - 3, 4, Theme.White, 220);
            // dirt spots
            if (_clean < 450)
            {
                g.CircleA(cx + 18, cy - 10, 5, Color.FromArgb(110, 80, 50), 160);
                g.CircleA(cx - 24, cy + 14, 4, Color.FromArgb(110, 80, 50), 160);
                if (_clean < 250) g.CircleA(cx + 6, cy + 24, 6, Color.FromArgb(110, 80, 50), 160);
            }

            // ---- face
            int ex = 15, ey = cy - 6;
            bool blink = Age - _blinkAt < 140;
            bool closed = _sleeping || blink || _action == ActBath;
            bool happyEyes = mood == MoodEcstatic || _action == ActEat && (Age - _actionAt) > 600 || _action == ActPlay;
            for (int s = -1; s <= 1; s += 2)
            {
                int x = cx + s * ex;
                if (closed)
                {
                    g.ArcThick(x, ey - 2, 4, 6, 64, 448, 8, Theme.Black); // closed (smile-shaped) eye
                }
                else if (happyEyes)
                {
                    g.ArcThick(x, ey + 3, 4, 6, 576, 960, 8, Theme.Black); // ^ ^
                }
                else
                {
                    int eh = mood == MoodSleepy ? 5 : 9;
                    g.Ellipse(x, ey, 7, eh, Theme.White);
                    int px = x + _lookX, py = ey + _lookY + (mood == MoodSad ? 2 : 0);
                    g.Circle(px, py, mood == MoodStressed ? 3 : 5, Color.FromArgb(40, 30, 60));
                    g.Circle(px + 2, py - 2, 2, Theme.White);
                    if (mood == MoodSleepy) g.Rect(x - 8, ey - 6, 16, 4, dark); // heavy lids
                    if (mood == MoodSad || mood == MoodStressed)
                        g.ThickLine(x - 6 * s, ey - 13, x + 5 * s, ey - 10 + (mood == MoodStressed ? 3 : 0), Color.FromArgb(120, 60, 40), 2);
                }
            }
            // cheeks
            g.CircleA(cx - 27, cy + 6, 7, Theme.Accent2, mood <= MoodHappy ? 130 : 60);
            g.CircleA(cx + 27, cy + 6, 7, Theme.Accent2, mood <= MoodHappy ? 130 : 60);

            // mouth
            int my = cy + 12;
            if (_action == ActEat && (Age - _actionAt) > 600)
            {
                bool open = ((Age - _actionAt) / 160) % 2 == 0;
                if (open) g.Ellipse(cx, my + 2, 6, 5, Color.FromArgb(120, 30, 40));
                else g.HLine(cx - 5, my + 2, 10, Color.FromArgb(120, 30, 40));
            }
            else if (_action == ActDrink) g.Circle(cx, my + 2, 3, Color.FromArgb(120, 30, 40));
            else if (_sleeping) g.Ellipse(cx, my + 2, 3, 2, Color.FromArgb(120, 30, 40));
            else
            {
                switch (mood)
                {
                    case MoodEcstatic:
                    case MoodHappy:
                        g.Clip(cx - 10, my, 21, 9); // lower half of an ellipse -> open smile
                        g.Ellipse(cx, my, 9, 7, Color.FromArgb(150, 40, 50));
                        g.Ellipse(cx, my + 5, 5, 3, Color.FromArgb(255, 120, 140));
                        g.Unclip();
                        break;
                    case MoodOk:
                        g.ArcThick(cx, my - 3, 5, 6, 64, 448, 8, Color.FromArgb(120, 30, 40));
                        break;
                    case MoodSad:
                        g.ArcThick(cx, my + 7, 5, 6, 576, 960, 8, Color.FromArgb(120, 30, 40));
                        break;
                    case MoodStressed:
                        for (int k = 0; k < 4; k++) g.Line(cx - 8 + k * 4, my + 2 + (k % 2) * 3, cx - 4 + k * 4, my + 2 + ((k + 1) % 2) * 3, Color.FromArgb(120, 30, 40));
                        break;
                    default:
                        g.Ellipse(cx, my + 2, 4, 3, Color.FromArgb(120, 30, 40));
                        break;
                }
            }

            // mood extras
            if (mood == MoodSad && (t / 2000) % 2 == 0)
            {
                int ty = (int)(t / 20 % 30);
                g.Ball(cx - ex - 4, ey + 8 + ty, 3, Theme.White, Theme.Accent);
            }
            if (mood == MoodStressed)
            {
                g.Ball(cx + rx - 4, cy - ry + 14, 4, Theme.White, Theme.Accent);
                g.Triangle(cx + rx - 8, cy - ry + 12, cx + rx, cy - ry + 12, cx + rx - 4, cy - ry + 4, Theme.Accent);
            }
            if (_clean < 250 && !_sleeping)
            {
                for (int k = 0; k < 2; k++)
                {
                    int a = (int)(t / 2) + k * 512;
                    g.Circle(cx + (FMath.Cos(a) * (rx + 12) >> 10), cy - 20 + (FMath.Sin(a * 2) * 10 >> 10), 2, Theme.Black);
                }
            }
            if (_sleeping && (t / 700) % 2 == 0 && FMath.Rand(20) == 0) Fx(cx + 30, cy - ry, 2);
        }

        private void DrawProps(Gfx g)
        {
            long t = Age - _actionAt;
            if (_action == ActEat)
            {
                // onigiri flies to the mouth then shrinks as it is eaten
                int p = FMath.EaseOut(FMath.Clamp((int)(t * 1024 / 600), 0, 1024));
                int x = FMath.Lerp(280, PX, p), y = FMath.Lerp(180, PY + 18, p) - (FMath.Sin(p / 2) * 50 >> 10);
                int bites = t > 600 ? (int)((t - 600) / 450) : 0;
                int s = FMath.Max(0, 12 - bites * 3);
                if (s > 0)
                {
                    g.Triangle(x, y - s, x - s, y + s * 3 / 4, x + s, y + s * 3 / 4, Theme.White);
                    g.Rect(x - s / 2, y + s / 4, s, s / 2, Color.FromArgb(30, 60, 40));
                }
            }
            else if (_action == ActDrink)
            {
                int x = PX + 26, y = PY + 6;
                int lvl = FMath.Clamp(22 - (int)(t * 22 / 1800), 0, 22);
                g.Rect(x - 1, y - 1, 16, 26, Color.FromArgb(200, 230, 255));
                g.Rect(x, y, 14, 24, Color.FromArgb(230, 245, 255));
                g.Rect(x, y + 24 - lvl, 14, lvl, Theme.Accent);
                g.ThickLine(x + 4, y - 10, x - 8, y + 6, Theme.Red, 2); // straw
            }
            else if (_action == ActBath)
            {
                // shower head + drops
                g.Round(PX - 20, 34, 40, 8, 3, Theme.Gray);
                g.Rect(PX - 2, 26, 4, 10, Theme.Gray);
                for (int k = 0; k < 10; k++)
                {
                    int ph = (int)((t / 3 + k * 23) % 90);
                    int x = PX - 18 + k * 4;
                    g.VLine(x, 44 + ph, 5, Theme.Accent);
                }
            }
            else if (_action == ActPlay)
            {
                int bx = PX + 70 + (FMath.Sin((int)(t / 3)) * 20 >> 10);
                int by = 170 - FMath.Abs(FMath.Sin((int)(t / 2)) * 50 >> 10);
                g.Ball(bx, by, 9, Color.FromArgb(255, 120, 120), Theme.Red);
                g.HLine(bx - 9, by, 18, Theme.White);
            }
        }

        private void DrawFx(Gfx g)
        {
            for (int i = 0; i < MaxFx; i++)
            {
                if (_fxLife[i] <= 0) continue;
                int age = (int)(Age - _fxAt[i]);
                int x = _fxX[i] + (FMath.Sin(age / 2 + i * 100) * 6 >> 10);
                int y = _fxY[i] - age / 25;
                switch (_fxT[i])
                {
                    case 0: // heart
                        int s = 5;
                        g.Circle(x - 3, y, s - 1, Theme.Accent2);
                        g.Circle(x + 3, y, s - 1, Theme.Accent2);
                        g.Triangle(x - 7, y + 1, x + 7, y + 1, x, y + 9, Theme.Accent2);
                        break;
                    case 1: // bubble
                        int r = 3 + (i % 4);
                        g.CircleFrame(x, y, r, Theme.White);
                        g.Pixel(x - r / 2, y - r / 2, Theme.White);
                        break;
                    case 2: // zzz
                        g.PText("z", x + age / 40, y, 1 + (age / 500), Color.FromArgb(120, 140, 255));
                        break;
                    default: // crumb
                        g.Rect(_fxX[i] + (i % 5) - 2, _fxY[i] + age / 12, 2, 2, Theme.White);
                        break;
                }
            }
        }

        private void DrawNeeds(Gfx g)
        {
            int[] v = new int[] { _food, _water, _clean, _energy, _fun };
            string[] n = new string[] { "MAKAN", "MINUM", "BERSIH", "ENERGI", "HAPPY" };
            Color[] c = new Color[] { Theme.Orange, Theme.Accent, Color.FromArgb(120, 200, 255), Theme.Yellow, Theme.Accent2 };
            g.RoundA(4, 30, 74, 78, 8, Theme.Black, 90);
            for (int i = 0; i < 5; i++)
            {
                int y = 34 + i * 15;
                Color cc = v[i] < 250 ? ((Age / 300) % 2 == 0 ? Theme.Bad : c[i]) : c[i];
                g.PText(n[i], 8, y, 1, Theme.White);
                Ui.Bar(g, 8, y + 8, 66, 4, v[i] * 1024 / 1000, cc);
            }
        }

        private void DrawActionBar(Gfx g)
        {
            g.VGradient(0, 200, Gfx.W, 40, Color.FromArgb(70, 40, 90), Color.FromArgb(30, 15, 40));
            for (int i = 0; i < 5; i++)
            {
                int x = i * 64;
                bool held = Input.HoldIn(x, 200, 64, 40);
                bool active = (i == 3 && _sleeping);
                if (held || active) g.Round(x + 4, 203, 56, 34, 8, active ? Color.FromArgb(90, 90, 200) : Theme.Accent2);
                int cx = x + 32, cy = 216;
                switch (i)
                {
                    case 0: g.Triangle(cx, cy - 8, cx - 8, cy + 5, cx + 8, cy + 5, Theme.White); g.Rect(cx - 4, cy + 1, 8, 4, Color.FromArgb(30, 60, 40)); break;
                    case 1: g.Rect(cx - 5, cy - 8, 10, 14, Theme.Accent); g.Rect(cx - 5, cy - 8, 10, 4, Color.FromArgb(220, 245, 255)); break;
                    case 2:
                        g.CircleFrame(cx - 4, cy, 5, Theme.White); g.CircleFrame(cx + 4, cy - 4, 4, Theme.White); g.CircleFrame(cx + 3, cy + 5, 3, Theme.White);
                        break;
                    case 3: g.Circle(cx, cy - 1, 7, Theme.Yellow); g.Circle(cx + 3, cy - 3, 6, held || active ? Color.FromArgb(90, 90, 200) : Color.FromArgb(55, 30, 70)); break;
                    default: g.Ball(cx, cy - 1, 7, Color.FromArgb(255, 120, 120), Theme.Red); g.HLine(cx - 7, cy - 1, 14, Theme.White); break;
                }
                g.PTextC(Actions[i], cx, 228, 1, Theme.White);
            }
        }

        public override void Draw(Gfx g)
        {
            int mood = Mood();
            if (App.BgG != null)
            {
                int hour = NetService.LocalNow.Hour;
                if (hour != _roomHour) { DrawRoom(App.BgG); _roomHour = hour; }
                g.Image(App.BgBitmap, 0, 0);
            }
            else DrawRoom(g);
            DrawPet(g, mood);
            DrawProps(g);
            if (_sleeping)
            {
                g.RectA(0, 26, Gfx.W, 174, Color.FromArgb(10, 10, 50), 150);
            }
            DrawFx(g);
            DrawNeeds(g);

            // mood chip
            Color mc = mood <= MoodHappy ? Theme.Good : (mood == MoodOk ? Theme.Accent : (mood == MoodSleepy ? Color.FromArgb(120, 140, 255) : Theme.Bad));
            int mw = PixelFont.Width(MoodNames[mood], 1) + 10;
            g.Round(Gfx.W - mw - 6, 32, mw, 13, 6, mc);
            g.PText(MoodNames[mood], Gfx.W - mw - 1, 35, 1, Theme.Black);
            if (_born > 0)
            {
                int now = NowMinutes();
                int days = now > 0 ? (int)((now - _born) / 1440) : 0;
                g.PTextR("umur " + days + " hari", Gfx.W - 8, 50, 1, Color.FromArgb(120, 80, 70));
            }

            // speech bubble
            if (Age - _sayAt < 3200 && _say.Length > 0)
            {
                int tw = FMath.Min(g.TextW(_say) + 16, 220);
                int bx = FMath.Clamp(PX + 20, 4, Gfx.W - tw - 4), by = 60;
                int pop = FMath.EaseOutBack(FMath.Clamp((int)((Age - _sayAt) * 1024 / 250), 0, 1024));
                if (pop > 100)
                {
                    int w = tw * pop >> 10;
                    g.Round(bx, by, w, 22, 10, Theme.White);
                    g.Triangle(bx + 10, by + 20, bx + 22, by + 20, bx + 6, by + 30, Theme.White);
                    if (pop > 900)
                    {
                        g.Clip(bx + 4, by, w - 8, 22);
                        g.Text(_say, bx + 8, by + 3, Color.FromArgb(60, 30, 60));
                        g.Unclip();
                    }
                }
            }

            DrawActionBar(g);
            Ui.Header(g, "MOCHI", Color.FromArgb(255, 150, 60), true);
        }
    }
}
