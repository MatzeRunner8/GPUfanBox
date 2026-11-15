using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace GPUfanBox
{
    internal enum FanMode { Auto, Manual, Curve }

    /// <summary>Regel-Logik: liest Sensoren, berechnet den Zielwert und setzt ihn über NVAPI.</summary>
    internal sealed class FanController
    {
        /// <summary>Ab dieser Temperatur laufen die Lüfter in Manuell/Kurve immer mit 100 %.</summary>
        public const int EmergencyTemp = 85;

        private const int Hysteresis = 3;        // °C: erst runterregeln, wenn die Temperatur so weit gefallen ist
        private const int StepDownPerTick = 2;   // %/s: sanftes Herunterfahren
        private const int ReapplyTicks = 5;      // s: Wert regelmäßig erneut setzen (z. B. nach Standby)
        private const int FailuresUntilAuto = 3;

        private IntPtr[] _gpus;
        private FanMode? _lastMode;
        private int _curveLevel = -1;
        private int _ticksSinceApply;
        private bool _needApply = true;
        private int _failures;

        public string[] GpuNames { get; private set; } = new string[0];
        public int GpuIndex { get; private set; }
        public int? Temperature { get; private set; }
        public CoolerState[] Coolers { get; private set; } = new CoolerState[0];
        /// <summary>Zuletzt gesetzter Wert in %; <c>null</c> = Treiber-Automatik.</summary>
        public int? Target { get; private set; }
        public bool Emergency { get; private set; }
        public string Error { get; private set; }

        public int MinLevel => Coolers.Length > 0 ? Clamp(Coolers.Max(c => c.MinLevel), 0, 100) : 30;
        public int MaxLevel => Coolers.Length > 0 ? Clamp(Coolers.Min(c => c.MaxLevel), MinLevel, 100) : 100;

        private IntPtr Gpu => _gpus != null && GpuIndex < _gpus.Length ? _gpus[GpuIndex] : IntPtr.Zero;

        public void ForceReapply() => _needApply = true;

        public void Tick(Settings s)
        {
            Error = null;
            if (!Read(s.GpuIndex))
            {
                _failures++;
                if (_failures >= FailuresUntilAuto && Target.HasValue) RestoreAuto();
                Emergency = false;
                return;
            }
            _failures = 0;

            if (_lastMode != s.Mode)
            {
                _lastMode = s.Mode;
                _curveLevel = -1;
                _needApply = true;
            }

            int? want;
            switch (s.Mode)
            {
                case FanMode.Manual:
                    want = s.ManualPercent;
                    break;
                case FanMode.Curve:
                    int level = CurveLevel(s.Curve, Temperature.Value);
                    want = level <= 0 ? (int?)null : level; // 0 % in der Kurve = Treiber regelt (Lüfterstopp möglich)
                    break;
                default:
                    want = null;
                    break;
            }

            Emergency = s.Mode != FanMode.Auto && Temperature.Value >= EmergencyTemp;
            if (Emergency) want = 100;
            if (want.HasValue) want = Clamp(want.Value, MinLevel, MaxLevel);

            _ticksSinceApply++;
            bool due = want != Target || _needApply || (want.HasValue && _ticksSinceApply >= ReapplyTicks);
            if (!due) return;

            try
            {
                NvApi.SetFanLevel(Gpu, want);
                Target = want;
                _needApply = false;
                _ticksSinceApply = 0;
            }
            catch (Exception ex)
            {
                Error = L.SetFailed + ex.Message;
                if (NvApi.IsHandleError(ex)) Invalidate();
            }
        }

        /// <summary>Gibt die Lüfter an die Treiber-Automatik zurück (beim Beenden immer aufrufen).</summary>
        public void RestoreAuto()
        {
            if (Gpu == IntPtr.Zero) return;
            try
            {
                NvApi.SetFanLevel(Gpu, null);
                Target = null;
            }
            catch
            {
                // nichts mehr zu tun – beim nächsten Treiberstart/Neustart ist ohnehin wieder Automatik aktiv
            }
        }

        private bool Read(int requestedIndex)
        {
            try
            {
                if (_gpus == null)
                {
                    NvApi.Initialize();
                    _gpus = NvApi.EnumGpus();
                    if (_gpus.Length == 0) throw new InvalidOperationException(L.NoGpu);
                    GpuNames = _gpus.Select(NvApi.GetName).ToArray();
                    _needApply = true;
                }

                int idx = Clamp(requestedIndex, 0, _gpus.Length - 1);
                if (idx != GpuIndex)
                {
                    RestoreAuto(); // bisherige Karte wieder dem Treiber überlassen
                    GpuIndex = idx;
                    Target = null;
                    _needApply = true;
                }

                Temperature = NvApi.GetTemperature(Gpu);
                Coolers = NvApi.GetCoolers(Gpu);
                return true;
            }
            catch (Exception ex)
            {
                Error = ex.Message;
                Temperature = null;
                Coolers = new CoolerState[0];
                if (NvApi.IsHandleError(ex)) Invalidate();
                return false;
            }
        }

        private void Invalidate()
        {
            _gpus = null;
            NvApi.Reset();
            _needApply = true;
        }

        private int CurveLevel(IList<Point> curve, int temp)
        {
            int up = Interpolate(curve, temp);
            if (_curveLevel < 0 || up >= _curveLevel)
            {
                _curveLevel = up; // hochregeln sofort
            }
            else
            {
                int down = Interpolate(curve, temp + Hysteresis);
                if (down < _curveLevel) _curveLevel = Math.Max(down, _curveLevel - StepDownPerTick);
            }
            return _curveLevel;
        }

        public static int Interpolate(IList<Point> pts, double temp)
        {
            if (pts == null || pts.Count == 0) return 100;
            if (temp <= pts[0].X) return pts[0].Y;
            for (int i = 1; i < pts.Count; i++)
            {
                if (temp <= pts[i].X)
                {
                    var a = pts[i - 1];
                    var b = pts[i];
                    double f = b.X == a.X ? 1 : (temp - a.X) / (b.X - a.X);
                    return (int)Math.Round(a.Y + f * (b.Y - a.Y));
                }
            }
            return pts[pts.Count - 1].Y;
        }

        private static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;
    }
}
