using System;
using System.Device.I2c;
using System.Threading;
using BMC.M5ToughDemo.Core;
using Iot.Device.Axp192;
using nanoFramework.Hardware.Esp32;
using nanoFramework.M5Stack;

namespace BMC.M5ToughDemo.Hardware
{
    /// <summary>
    /// Health record of one data source (PMU, ENV sensor, System).
    /// </summary>
    public class SensorSource
    {
        public const int StOk = 0, StRetry = 1, StFault = 2, StSim = 3, StOff = 4;

        public readonly string Name;
        public int Status = StSim;
        public int OkCount;
        public int ErrCount;
        public int Recoveries;
        public int ConsecutiveFails;
        public long NextRetry;
        public string LastError = "-";
        public bool InjectFault;
        public bool Present = true;

        public SensorSource(string name) { Name = name; }

        public string StatusText
        {
            get
            {
                switch (Status)
                {
                    case StOk: return "LIVE";
                    case StRetry: return "RETRY";
                    case StFault: return "FAULT";
                    case StOff: return "ABSENT";
                    default: return "SIM";
                }
            }
        }
    }

    /// <summary>
    /// Background sensor acquisition with retry / back-off / simulated fallback.
    /// </summary>
    public static class SensorHub
    {
        public static bool DemoMode;

        public static readonly Metric BatV = new Metric("Battery", "V", 3.0, 4.3, 2);
        public static readonly Metric BatPct = new Metric("Battery", "%", 0, 100, 0);
        public static readonly Metric BatI = new Metric("Bat Current", "mA", -600, 600, 0);
        public static readonly Metric VbusV = new Metric("USB/VIN", "V", 0, 5.5, 2);
        public static readonly Metric VbusI = new Metric("USB Current", "mA", 0, 1000, 0);
        public static readonly Metric PmuTemp = new Metric("PMU Temp", "C", 20, 80, 1);
        public static readonly Metric Power = new Metric("Power", "mW", 0, 3000, 0);
        public static readonly Metric EnvTemp = new Metric("Ambient", "C", 0, 50, 1);
        public static readonly Metric EnvHum = new Metric("Humidity", "%", 0, 100, 0);
        public static readonly Metric Heap = new Metric("Free Heap", "KB", 0, 512, 0);
        public static readonly Metric Load = new Metric("CPU Load", "%", 0, 100, 0);

        public static readonly SensorSource SrcPmu = new SensorSource("AXP192 PMU");
        public static readonly SensorSource SrcEnv = new SensorSource("ENV SHT30 (Grove)");
        public static readonly SensorSource SrcSys = new SensorSource("ESP32 System");

        public static bool BatteryPresent;
        public static bool ExternalPower = true;
        public static bool Charging;
        public static long Samples;

        private static Thread _thread;
        private static I2cDevice _sht;
        private static int _shtMissing;
        private static readonly byte[] _shtCmd = new byte[] { 0x2C, 0x06 };
        private static readonly byte[] _shtBuf = new byte[6];
        private static double _simBat = 3.95;

        public static void Start()
        {
            if (_thread != null) return;
            SrcPmu.Present = Board.PmuOk;
            _thread = new Thread(Loop);
            _thread.Priority = ThreadPriority.BelowNormal;
            _thread.Start();
        }

        public static void Rescan()
        {
            ResetSource(SrcPmu);
            ResetSource(SrcEnv);
            ResetSource(SrcSys);
            try { if (_sht != null) _sht.Dispose(); } catch { }
            _sht = null;
            SrcEnv.Present = true;
        }

        private static void ResetSource(SensorSource s)
        {
            s.ConsecutiveFails = 0;
            s.NextRetry = 0;
            s.Status = SensorSource.StSim;
        }

        private static void Loop()
        {
            long lastSample = 0, lastEnv = 0, lastSys = 0;
            while (true)
            {
                long now = Environment.TickCount64;
                try
                {
                    Acquire(SrcPmu, now, 0);
                    if (now - lastEnv >= 2000) { lastEnv = now; Acquire(SrcEnv, now, 1); }
                    // GC.Run is a full collection: keep it rare
                    if (now - lastSys >= 10000) { lastSys = now; Acquire(SrcSys, now, 2); }

                    if (now - lastSample >= 1000)
                    {
                        lastSample = now;
                        BatV.Sample(); BatPct.Sample(); BatI.Sample(); VbusV.Sample(); VbusI.Sample();
                        PmuTemp.Sample(); Power.Sample(); EnvTemp.Sample(); EnvHum.Sample(); Heap.Sample(); Load.Sample();
                        Samples++;
                    }
                }
                catch (Exception)
                {
                    // never let the acquisition thread die
                }
                Thread.Sleep(500);
            }
        }

        /// <summary>Read a source with fault handling; falls back to simulation.</summary>
        private static void Acquire(SensorSource s, long now, int which)
        {
            if (DemoMode)
            {
                s.Status = SensorSource.StSim;
                Simulate(which, now);
                return;
            }

            if (s.Status == SensorSource.StFault && now < s.NextRetry)
            {
                Simulate(which, now);
                return;
            }

            try
            {
                if (s.InjectFault) throw new Exception("Injected fault");
                if (which == 0) ReadPmu();
                else if (which == 1) ReadEnv();
                else ReadSys();

                if (s.Status == SensorSource.StFault || s.Status == SensorSource.StRetry) s.Recoveries++;
                s.Status = SensorSource.StOk;
                s.OkCount++;
                s.ConsecutiveFails = 0;
            }
            catch (Exception ex)
            {
                s.ErrCount++;
                s.ConsecutiveFails++;
                s.LastError = ex.Message;
                if (s.ConsecutiveFails >= 3)
                {
                    s.Status = SensorSource.StFault;
                    // exponential back-off: 2s, 4s, 8s ... max 30s
                    int backoff = 2000 << FMath.Min(s.ConsecutiveFails - 3, 4);
                    if (backoff > 30000) backoff = 30000;
                    s.NextRetry = now + backoff;
                }
                else
                {
                    s.Status = SensorSource.StRetry;
                }
                Simulate(which, now);
            }
        }

        private static void ReadPmu()
        {
            if (!Board.PmuOk) throw new Exception("PMU not initialised");
            Axp192 p = Tough.Power;
            bool bat = p.IsBatteryConnected();
            BatteryPresent = bat;
            double vbus = p.GetUsbVoltageInput().Volts;
            double vin = p.GetInputVoltage().Volts;
            double vext = vbus > vin ? vbus : vin;
            double ext = vbus > vin ? p.GetUsbCurrentInput().Milliamperes : p.GetInputCurrent().Milliamperes;
            VbusV.Set(vext, false);
            VbusI.Set(ext, false);
            ExternalPower = vext > 4.0;
            PmuTemp.Set(p.GetInternalTemperature().DegreesCelsius, false);

            if (bat)
            {
                double v = p.GetBatteryVoltage().Volts;
                double ic = p.GetBatteryChargeCurrent().Milliamperes;
                double id = p.GetBatteryDischargeCurrent().Milliamperes;
                BatV.Set(v, false);
                BatI.Set(ic - id, false);
                Charging = ic > 5;
                BatPct.Set(VoltToPct(v), false);
                Power.Set(p.GetBatteryInstantaneousPower().Milliwatts, false);
            }
            else
            {
                Charging = false;
                BatV.Set(0, false);
                BatI.Set(0, false);
                BatPct.Set(ExternalPower ? 100 : 0, false);
                Power.Set(vext * ext, false);
            }
        }

        private static void ReadEnv()
        {
            if (_shtMissing >= 3) { SrcEnv.Present = false; return; }   // nothing plugged in: stop probing
            if (_sht == null)
            {
                // Grove port (G32 SDA / G33 SCL) on its own I2C2 bus. Tough.GetGrove() remaps I2C1,
                // which is the internal bus of the touch controller, PMU and RTC: touch stopped working.
                Configuration.SetPinFunction(32, DeviceFunction.I2C2_DATA);
                Configuration.SetPinFunction(33, DeviceFunction.I2C2_CLOCK);
                _sht = new I2cDevice(new I2cConnectionSettings(2, 0x44, I2cBusSpeed.StandardMode));
            }
            var r = _sht.Write(_shtCmd);
            if (r.Status != I2cTransferStatus.FullTransfer)
            {
                SrcEnv.Present = false;
                _shtMissing++;
                return;
            }
            _shtMissing = 0;
            Thread.Sleep(20);
            r = _sht.Read(_shtBuf);
            if (r.Status != I2cTransferStatus.FullTransfer) throw new Exception("SHT30 read failed");
            if (Crc8(_shtBuf, 0) != _shtBuf[2] || Crc8(_shtBuf, 3) != _shtBuf[5]) throw new Exception("SHT30 CRC error");
            int rawT = (_shtBuf[0] << 8) | _shtBuf[1];
            int rawH = (_shtBuf[3] << 8) | _shtBuf[4];
            SrcEnv.Present = true;
            EnvTemp.Set(-45.0 + 175.0 * rawT / 65535.0, false);
            EnvHum.Set(100.0 * rawH / 65535.0, false);
        }

        private static byte Crc8(byte[] d, int off)
        {
            byte crc = 0xFF;
            for (int i = 0; i < 2; i++)
            {
                crc ^= d[off + i];
                for (int b = 0; b < 8; b++) crc = (byte)((crc & 0x80) != 0 ? (crc << 1) ^ 0x31 : crc << 1);
            }
            return crc;
        }

        private static void ReadSys()
        {
            uint free = nanoFramework.Runtime.Native.GC.Run(false);
            Heap.Set(free / 1024.0, false);
            int load = App.FrameMs * 100 / FMath.Max(1, App.TargetFrameMs);
            Load.Set(FMath.Clamp(load, 1, 100), false);
        }

        private static void Simulate(int which, long now)
        {
            int t = (int)(now / 8);
            if (which == 0)
            {
                _simBat -= 0.0004;
                if (_simBat < 3.45) _simBat = 4.15;
                double noise = FMath.Wave(now, 37, 13, 5) / 40000.0;
                double v = _simBat + noise;
                BatV.Set(v, true);
                BatPct.Set(VoltToPct(v), true);
                BatI.Set(-180 + FMath.Wave(now, 29, 11, 3) / 12.0, true);
                VbusV.Set(5.02 + FMath.Sin(t) / 20000.0, true);
                VbusI.Set(320 + FMath.Wave(now, 21, 9, 4) / 10.0, true);
                PmuTemp.Set(41.5 + FMath.Wave(now, 160, 61, 17) / 300.0, true);
                Power.Set(5.0 * VbusI.Value, true);
                BatteryPresent = true;
                ExternalPower = true;
                Charging = false;
            }
            else if (which == 1)
            {
                EnvTemp.Set(28.0 + FMath.Wave(now, 220, 90, 33) / 250.0, true);
                EnvHum.Set(62.0 + FMath.Wave(now, 180, 70, 25) / 80.0, true);
            }
            else
            {
                Heap.Set(180 + FMath.Wave(now, 90, 30, 11) / 30.0, true);
                Load.Set(45 + FMath.Wave(now, 40, 17, 7) / 60.0, true);
            }
        }

        public static double VoltToPct(double v)
        {
            // Li-ion approximate discharge curve
            if (v >= 4.15) return 100;
            if (v <= 3.3) return 0;
            if (v > 3.9) return 75 + (v - 3.9) / 0.25 * 25;
            if (v > 3.7) return 35 + (v - 3.7) / 0.2 * 40;
            if (v > 3.5) return 10 + (v - 3.5) / 0.2 * 25;
            return (v - 3.3) / 0.2 * 10;
        }
    }
}
