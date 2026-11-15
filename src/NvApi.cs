using System;
using System.Runtime.InteropServices;
using System.Text;

namespace GPUfanBox
{
    /// <summary>Zustand eines einzelnen Lüfters ("Cooler") laut Treiber.</summary>
    internal struct CoolerState
    {
        public uint Id;
        public int Rpm;
        public int Level;     // aktuelle Drehzahl in %
        public int MinLevel;  // vom Treiber erlaubtes Minimum in %
        public int MaxLevel;  // vom Treiber erlaubtes Maximum in %
    }

    internal sealed class NvApiException : Exception
    {
        public int Status { get; }

        public NvApiException(string function, int status)
            : base($"{function}: {NvApi.StatusText(status)}")
        {
            Status = status;
        }
    }

    /// <summary>
    /// Minimale Anbindung an nvapi64.dll (wird mit jedem NVIDIA-Treiber installiert).
    /// Die Lüfterfunktionen ("ClientFanCoolers") sind nicht öffentlich dokumentiert;
    /// IDs und Strukturen entsprechen LibreHardwareMonitor / NvAPIWrapper.
    /// Funktioniert ab GeForce GTX 16xx / RTX 20xx (Turing) und neuer.
    /// </summary>
    internal static class NvApi
    {
        internal const int MaxCoolers = 32;
        private const int MaxPhysicalGpus = 64;
        private const int MaxThermalSensors = 3;
        private const int ThermalTargetAll = 15;
        private const int ThermalTargetGpu = 1;

        private const uint ModeAuto = 0;
        private const uint ModeManual = 1;

        // ---------- Strukturen ----------

        [StructLayout(LayoutKind.Sequential, Pack = 8)]
        private struct ThermalSensor
        {
            public int Controller;
            public int DefaultMinTemp;
            public int DefaultMaxTemp;
            public int CurrentTemp;
            public int Target;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 8)]
        private struct ThermalSettings
        {
            public uint Version;
            public uint Count;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = MaxThermalSensors)]
            public ThermalSensor[] Sensors;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 8)]
        private struct FanCoolersStatusItem
        {
            public uint CoolerId;
            public uint CurrentRpm;
            public uint CurrentMinLevel;
            public uint CurrentMaxLevel;
            public uint CurrentLevel;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)]
            public uint[] Reserved;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 8)]
        private struct FanCoolersStatus
        {
            public uint Version;
            public uint Count;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)]
            public uint[] Reserved;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = MaxCoolers)]
            public FanCoolersStatusItem[] Items;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 8)]
        private struct FanCoolersControlItem
        {
            public uint CoolerId;
            public uint Level;
            public uint ControlMode;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)]
            public uint[] Reserved;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 8)]
        private struct FanCoolersControl
        {
            public uint Version;
            public uint Reserved1;
            public uint Count;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)]
            public uint[] Reserved2;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = MaxCoolers)]
            public FanCoolersControlItem[] Items;
        }

        private static uint MakeVersion<T>(int ver) => (uint)Marshal.SizeOf(typeof(T)) | (uint)(ver << 16);

        private static readonly uint ThermalSettingsVersion = MakeVersion<ThermalSettings>(2);
        private static readonly uint FanCoolersStatusVersion = MakeVersion<FanCoolersStatus>(1);
        private static readonly uint FanCoolersControlVersion = MakeVersion<FanCoolersControl>(1);

        // ---------- Funktionszeiger ----------

        [DllImport("nvapi64.dll", EntryPoint = "nvapi_QueryInterface", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr QueryInterface(uint id);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int InitializeFn();

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int EnumPhysicalGpusFn([Out] IntPtr[] handles, out int count);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
        private delegate int GetFullNameFn(IntPtr gpu, StringBuilder name);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int GetThermalSettingsFn(IntPtr gpu, int sensorIndex, ref ThermalSettings settings);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int FanCoolersGetStatusFn(IntPtr gpu, ref FanCoolersStatus status);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int FanCoolersControlFn(IntPtr gpu, ref FanCoolersControl control);

        private static bool _initialized;
        private static EnumPhysicalGpusFn _enumGpus;
        private static GetFullNameFn _getFullName;
        private static GetThermalSettingsFn _getThermal;
        private static FanCoolersGetStatusFn _getStatus;
        private static FanCoolersControlFn _getControl;
        private static FanCoolersControlFn _setControl;

        private static T Fn<T>(uint id) where T : class
        {
            IntPtr p = QueryInterface(id);
            return p == IntPtr.Zero ? null : (T)(object)Marshal.GetDelegateForFunctionPointer(p, typeof(T));
        }

        public static void Initialize()
        {
            if (_initialized) return;

            InitializeFn init;
            try
            {
                init = Fn<InitializeFn>(0x0150E828);
            }
            catch (DllNotFoundException)
            {
                throw new InvalidOperationException(L.NvapiMissing);
            }
            if (init == null) throw new InvalidOperationException(L.NvapiLoadFailed);
            Check("NvAPI_Initialize", init());

            _enumGpus = Fn<EnumPhysicalGpusFn>(0xE5AC921F);
            _getFullName = Fn<GetFullNameFn>(0xCEEE8E9F);
            _getThermal = Fn<GetThermalSettingsFn>(0xE3640A56);
            _getStatus = Fn<FanCoolersGetStatusFn>(0x35AED5E8);
            _getControl = Fn<FanCoolersControlFn>(0x814B209F);
            _setControl = Fn<FanCoolersControlFn>(0xA58971A5);

            if (_enumGpus == null) throw new InvalidOperationException(L.NvapiNoEnum);
            _initialized = true;
        }

        /// <summary>Nach einem Treiber-Reset sind alte Handles ungültig – dann neu initialisieren.</summary>
        public static void Reset() => _initialized = false;

        public static bool SupportsFanControl => _getStatus != null && _getControl != null && _setControl != null;

        // ---------- Abfragen ----------

        public static IntPtr[] EnumGpus()
        {
            var handles = new IntPtr[MaxPhysicalGpus];
            Check("NvAPI_EnumPhysicalGPUs", _enumGpus(handles, out int count));
            var result = new IntPtr[count];
            Array.Copy(handles, result, count);
            return result;
        }

        public static string GetName(IntPtr gpu)
        {
            if (_getFullName == null) return "NVIDIA GPU";
            var sb = new StringBuilder(64);
            return _getFullName(gpu, sb) == 0 ? sb.ToString() : "NVIDIA GPU";
        }

        /// <summary>GPU-Kerntemperatur in °C.</summary>
        public static int GetTemperature(IntPtr gpu)
        {
            if (_getThermal == null) throw new InvalidOperationException(L.NoTempSupport);
            var s = new ThermalSettings
            {
                Version = ThermalSettingsVersion,
                Sensors = new ThermalSensor[MaxThermalSensors]
            };
            Check("NvAPI_GPU_GetThermalSettings", _getThermal(gpu, ThermalTargetAll, ref s));
            if (s.Count == 0) throw new InvalidOperationException(L.NoTempSensor);

            for (int i = 0; i < s.Count && i < MaxThermalSensors; i++)
                if (s.Sensors[i].Target == ThermalTargetGpu)
                    return s.Sensors[i].CurrentTemp;
            return s.Sensors[0].CurrentTemp;
        }

        public static CoolerState[] GetCoolers(IntPtr gpu)
        {
            RequireFanControl();
            var s = NewStatus();
            Check("NvAPI_GPU_ClientFanCoolersGetStatus", _getStatus(gpu, ref s));

            int n = (int)Math.Min(s.Count, MaxCoolers);
            var result = new CoolerState[n];
            for (int i = 0; i < n; i++)
            {
                var it = s.Items[i];
                result[i] = new CoolerState
                {
                    Id = it.CoolerId,
                    Rpm = (int)it.CurrentRpm,
                    Level = (int)it.CurrentLevel,
                    MinLevel = (int)it.CurrentMinLevel,
                    MaxLevel = (int)it.CurrentMaxLevel
                };
            }
            return result;
        }

        // ---------- Steuerung ----------

        /// <summary>Setzt alle Lüfter auf <paramref name="percent"/> %. <c>null</c> = zurück an die Treiber-Automatik.</summary>
        public static void SetFanLevel(IntPtr gpu, int? percent)
        {
            RequireFanControl();

            var c = NewControl();
            int st = _getControl(gpu, ref c);
            if (st != 0 || c.Count == 0 || c.Count > MaxCoolers)
            {
                // Fallback: Lüfterliste aus dem Status übernehmen
                var coolers = GetCoolers(gpu);
                c = NewControl();
                c.Count = (uint)coolers.Length;
                for (int i = 0; i < coolers.Length; i++) c.Items[i].CoolerId = coolers[i].Id;
            }
            if (c.Count == 0) throw new InvalidOperationException(L.NoFans);

            for (int i = 0; i < c.Count; i++)
            {
                if (percent.HasValue)
                {
                    c.Items[i].ControlMode = ModeManual;
                    c.Items[i].Level = (uint)Math.Max(0, Math.Min(100, percent.Value));
                }
                else
                {
                    c.Items[i].ControlMode = ModeAuto;
                }
            }
            c.Version = FanCoolersControlVersion;
            Check("NvAPI_GPU_ClientFanCoolersSetControl", _setControl(gpu, ref c));
        }

        // ---------- Hilfen ----------

        private static FanCoolersStatus NewStatus()
        {
            var s = new FanCoolersStatus
            {
                Version = FanCoolersStatusVersion,
                Reserved = new uint[8],
                Items = new FanCoolersStatusItem[MaxCoolers]
            };
            for (int i = 0; i < MaxCoolers; i++) s.Items[i].Reserved = new uint[8];
            return s;
        }

        private static FanCoolersControl NewControl()
        {
            var c = new FanCoolersControl
            {
                Version = FanCoolersControlVersion,
                Reserved2 = new uint[8],
                Items = new FanCoolersControlItem[MaxCoolers]
            };
            for (int i = 0; i < MaxCoolers; i++) c.Items[i].Reserved = new uint[8];
            return c;
        }

        private static void RequireFanControl()
        {
            if (!SupportsFanControl)
                throw new InvalidOperationException(L.NoFanControl);
        }

        private static void Check(string function, int status)
        {
            if (status != 0) throw new NvApiException(function, status);
        }

        public static bool IsHandleError(Exception ex) =>
            ex is NvApiException n && (n.Status == -8 || n.Status == -10 || n.Status == -4 || n.Status == -6);

        public static string StatusText(int status) => L.NvStatus(status);
    }
}
