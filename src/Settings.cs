using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security;
using System.Security.Principal;
using System.Text;
using System.Windows.Forms;

namespace GPUfanBox
{
    /// <summary>
    /// Einstellungen portabel in GPUfanBox.ini neben der EXE.
    /// Ist der Ordner nicht beschreibbar, wird %APPDATA%\GPUfanBox\GPUfanBox.ini verwendet.
    /// Dateien der Vorgängerversion "GPU-Lüftersteuerung" werden einmalig übernommen und danach gelöscht.
    /// </summary>
    internal sealed class Settings
    {
        public FanMode Mode = FanMode.Curve; // Standard beim ersten Start: Lüfterkurve
        public int ManualPercent = 50;
        public List<Point> Curve = DefaultCurve();
        public int GpuIndex;
        public bool TrayHintShown;
        public ThemeMode Theme = ThemeMode.System;
        public AppLanguage Language = L.SystemDefault();

        /// <summary>true, wenn die Werte aus einer Datei der Vorgängerversion stammen.</summary>
        public bool LoadedFromLegacy { get; private set; }

        private static string AppData => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        private static string PortablePath => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "GPUfanBox.ini");
        private static string FallbackPath => Path.Combine(AppData, "GPUfanBox", "GPUfanBox.ini");

        // Vorgängerversion: 1.1.0 portabel, 1.0.0 in %APPDATA%
        private static string LegacyPortablePath => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "GpuLuefter.ini");
        private static string LegacyAppDataPath => Path.Combine(AppData, "GpuLuefter", "einstellungen.ini");

        public static List<Point> DefaultCurve() => new List<Point>
        {
            new Point(45, 30),
            new Point(55, 40),
            new Point(65, 55),
            new Point(75, 75),
            new Point(83, 100)
        };

        public static Settings Load()
        {
            var s = new Settings();
            try
            {
                string path = new[] { PortablePath, FallbackPath, LegacyPortablePath, LegacyAppDataPath }.FirstOrDefault(File.Exists);
                if (path == null) return s;
                s.LoadedFromLegacy = path == LegacyPortablePath || path == LegacyAppDataPath;
                foreach (var line in File.ReadAllLines(path, Encoding.UTF8))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                    string val = line.Substring(eq + 1).Trim();
                    switch (key)
                    {
                        case "modus":
                            if (Enum.TryParse(val, true, out FanMode m)) s.Mode = m;
                            break;
                        case "manuell":
                            if (int.TryParse(val, out int p)) s.ManualPercent = Math.Max(0, Math.Min(100, p));
                            break;
                        case "kurve":
                            var c = ParseCurve(val);
                            if (c.Count >= 2) s.Curve = c;
                            break;
                        case "gpu":
                            if (int.TryParse(val, out int g)) s.GpuIndex = Math.Max(0, g);
                            break;
                        case "tray_hinweis":
                            s.TrayHintShown = val == "1";
                            break;
                        case "design":
                            if (Enum.TryParse(val, true, out ThemeMode t)) s.Theme = t;
                            break;
                        case "sprache":
                            s.Language = val.Equals("en", StringComparison.OrdinalIgnoreCase) ? AppLanguage.English : AppLanguage.German;
                            break;
                    }
                }
            }
            catch
            {
                // defekte Datei -> Standardwerte
            }
            return s;
        }

        public void Save()
        {
            var sb = new StringBuilder();
            sb.AppendLine("; GPUfanBox " + Program.Version);
            sb.AppendLine("modus=" + Mode);
            sb.AppendLine("manuell=" + ManualPercent.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("kurve=" + string.Join(";", Curve.Select(p => p.X + ":" + p.Y)));
            sb.AppendLine("gpu=" + GpuIndex.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("tray_hinweis=" + (TrayHintShown ? "1" : "0"));
            sb.AppendLine("design=" + Theme);
            sb.AppendLine("sprache=" + (Language == AppLanguage.English ? "en" : "de"));
            string text = sb.ToString();

            bool portable;
            try
            {
                File.WriteAllText(PortablePath, text, Encoding.UTF8);
                portable = true;
            }
            catch
            {
                portable = false;
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(FallbackPath));
                    File.WriteAllText(FallbackPath, text, Encoding.UTF8);
                }
                catch
                {
                    // Einstellungen sind nicht kritisch
                    return;
                }
            }

            // veraltete Dateien aufräumen (jede für sich – ein Fehler hier ändert nichts am Speichern)
            if (portable) TryDelete(FallbackPath);
            TryDelete(LegacyPortablePath);
            TryDelete(LegacyAppDataPath);
            LoadedFromLegacy = false;
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (!File.Exists(path)) return;
                File.Delete(path);
                if (Path.GetDirectoryName(path) != AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'))
                    try { Directory.Delete(Path.GetDirectoryName(path)); } catch { } // nur wenn leer
            }
            catch
            {
                // bleibt liegen, wird beim nächsten Speichern erneut versucht
            }
        }

        private static List<Point> ParseCurve(string val)
        {
            var list = new List<Point>();
            foreach (var part in val.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var xy = part.Split(':');
                if (xy.Length == 2 && int.TryParse(xy[0], out int x) && int.TryParse(xy[1], out int y))
                    list.Add(new Point(Math.Max(CurveEditor.TempMin, Math.Min(CurveEditor.TempMax, x)), Math.Max(0, Math.Min(100, y))));
            }
            return list.OrderBy(p => p.X).ToList();
        }
    }

    /// <summary>
    /// Autostart über die Windows-Aufgabenplanung (mit höchsten Rechten),
    /// weil Programme mit Admin-Manifest aus dem Registry-"Run"-Schlüssel nicht starten.
    /// </summary>
    internal static class Autostart
    {
        private const string TaskName = "GPUfanBox";
        private const string LegacyTaskName = "GpuLuefter";

        public static bool IsEnabled() => Exists(TaskName);

        private static bool Exists(string name)
        {
            try
            {
                return RunSchtasks($"/Query /TN \"{name}\"", out _) == 0;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>Autostart-Aufgabe der Vorgängerversion durch eine für diese EXE ersetzen.</summary>
        public static void MigrateLegacy()
        {
            try
            {
                if (!Exists(LegacyTaskName)) return;
                Set(true);
                RunSchtasks($"/Delete /TN \"{LegacyTaskName}\" /F", out _);
            }
            catch
            {
                // alte Aufgabe bleibt bestehen; der Schalter im Fenster kann es später richten
            }
        }

        public static void Set(bool enabled)
        {
            string output;
            if (!enabled)
            {
                if (IsEnabled() && RunSchtasks($"/Delete /TN \"{TaskName}\" /F", out output) != 0)
                    throw new InvalidOperationException(output);
                return;
            }

            string user = WindowsIdentity.GetCurrent().Name;
            string xml =
$@"<?xml version=""1.0"" encoding=""UTF-16""?>
<Task version=""1.2"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
  <RegistrationInfo><Description>{SecurityElement.Escape(L.AutostartTaskDescription)}</Description></RegistrationInfo>
  <Triggers>
    <LogonTrigger><Enabled>true</Enabled><UserId>{SecurityElement.Escape(user)}</UserId><Delay>PT5S</Delay></LogonTrigger>
  </Triggers>
  <Principals>
    <Principal id=""Author"">
      <UserId>{SecurityElement.Escape(user)}</UserId>
      <LogonType>InteractiveToken</LogonType>
      <RunLevel>HighestAvailable</RunLevel>
    </Principal>
  </Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
    <Priority>5</Priority>
    <IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings>
  </Settings>
  <Actions Context=""Author"">
    <Exec>
      <Command>{SecurityElement.Escape(Application.ExecutablePath)}</Command>
      <Arguments>--minimized</Arguments>
    </Exec>
  </Actions>
</Task>";

            string tmp = Path.Combine(Path.GetTempPath(), "GPUfanBox_Aufgabe.xml");
            File.WriteAllText(tmp, xml, Encoding.Unicode);
            try
            {
                if (RunSchtasks($"/Create /TN \"{TaskName}\" /XML \"{tmp}\" /F", out output) != 0)
                    throw new InvalidOperationException(output);
            }
            finally
            {
                try { File.Delete(tmp); } catch { }
            }
        }

        private static int RunSchtasks(string args, out string output)
        {
            var psi = new ProcessStartInfo("schtasks.exe", args)
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using (var p = Process.Start(psi))
            {
                string o = p.StandardOutput.ReadToEnd();
                string e = p.StandardError.ReadToEnd();
                p.WaitForExit(10000);
                output = (o + " " + e).Trim();
                return p.ExitCode;
            }
        }
    }
}
