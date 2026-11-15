using System;
using System.Linq;
using System.Reflection;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows.Forms;

[assembly: TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]
[assembly: AssemblyTitle("GPUfanBox")]
[assembly: AssemblyDescription("Lüftersteuerung für NVIDIA-GeForce-Grafikkarten / Fan control for NVIDIA GeForce graphics cards")]
[assembly: AssemblyProduct("GPUfanBox")]
[assembly: AssemblyCompany("justbox")]
[assembly: AssemblyVersion("1.2.1.0")]
[assembly: AssemblyFileVersion("1.2.1.0")]
[assembly: AssemblyInformationalVersion("1.2.1")]

namespace GPUfanBox
{
    internal static class Program
    {
        public const string Version = "1.2.1";

        private const string MutexName = "Local\\GPUfanBox_Instanz";
        private const string ShowEventName = "Local\\GPUfanBox_Anzeigen";
        // Der Installer bittet hierüber um sauberes Beenden (Lüfter zurück an den Treiber), bevor er die EXE ersetzt.
        // Das Ereignis gehört einem Prozess mit Administratorrechten; Programme ohne diese Rechte können es nicht auslösen.
        private const string QuitEventName = "Local\\GPUfanBox_Beenden";

        // Namen der Vorgängerversion "GPU-Lüftersteuerung" (bis 1.1.0). GPUfanBox belegt sie mit,
        // damit eine alte EXE nicht parallel startet, sondern nur dieses Fenster nach vorne holt.
        private const string LegacyMutexName = "Local\\GpuLuefter_Instanz";
        private const string LegacyShowEventName = "Local\\GpuLuefter_Anzeigen";

        [STAThread]
        private static void Main(string[] args)
        {
            using (var mutex = new Mutex(true, MutexName, out bool first))
            {
                if (!first)
                {
                    // läuft schon -> vorhandenes Fenster nach vorne holen
                    try { using (var ev = EventWaitHandle.OpenExisting(ShowEventName)) ev.Set(); } catch { }
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);

                var settings = Settings.Load();
                L.Current = settings.Language;
                Theme.Current = Theme.Resolve(settings.Theme);

                using (var legacyMutex = new Mutex(true, LegacyMutexName, out bool noLegacy))
                {
                    if (!noLegacy)
                    {
                        // Alte Version regelt gerade die Lüfter – nicht gegeneinander arbeiten.
                        MessageBox.Show(L.LegacyRunning, L.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }

                    // Einstellungen und Autostart der Vorgängerversion übernehmen
                    if (settings.LoadedFromLegacy) settings.Save();
                    Autostart.MigrateLegacy();

                    Run(settings, args);
                    GC.KeepAlive(legacyMutex);
                }
                GC.KeepAlive(mutex);
            }
        }

        private static void Run(Settings settings, string[] args)
        {
            bool hidden = args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));
            var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
            var legacyShowEvent = new EventWaitHandle(false, EventResetMode.AutoReset, LegacyShowEventName);
            var quitEvent = new EventWaitHandle(false, EventResetMode.ManualReset, QuitEventName);
            quitEvent.Reset(); // eine liegengebliebene Bitte (Griff noch offen) gilt nicht für diese neue Instanz
            var form = new MainForm(settings, hidden);

            Application.ThreadException += (s, e) =>
            {
                try { form.Shutdown(); } catch { }
                MessageBox.Show(L.UnexpectedError + "\n\n" + e.Exception.Message,
                    L.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                Application.Exit();
            };
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                try { form.Shutdown(); } catch { }
            };

            var waiter = new Thread(() =>
            {
                try
                {
                    var handles = new WaitHandle[] { quitEvent, showEvent, legacyShowEvent };
                    while (true)
                    {
                        if (WaitHandle.WaitAny(handles) == 0)
                        {
                            form.BeginInvoke(new Action(form.ExitApp));
                            return;
                        }
                        form.BeginInvoke(new Action(form.ShowFromTray));
                    }
                }
                catch
                {
                    // Programm wird beendet
                }
            })
            { IsBackground = true };
            waiter.Start();

            Application.Run(form);
        }
    }
}
