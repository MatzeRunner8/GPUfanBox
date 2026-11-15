// GPUfanBox-Setup: kleiner Installer nach dem Vorbild von SnitchBox-Setup.
// Bringt GPUfanBox.exe als Ressource mit (.NET Framework 4.8 ist in Windows 10/11 enthalten, es wird nichts geladen),
// legt das Programm nach C:\Program Files\GPUfanBox (nur für Administratoren beschreibbar), Verknüpfungen, die
// Autostart-Aufgabe und einen Eintrag in „Apps“ (Deinstallation) an.
// Aufruf: GPUfanBox-Setup.exe [/quiet [/noautostart] [/nostartmenu] [/desktop]] · GPUfanBox-Setup.exe /uninstall [/quiet]
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("GPUfanBox Setup")]
[assembly: AssemblyProduct("GPUfanBox")]
[assembly: AssemblyCompany("justbox")]

namespace GPUfanBoxSetup
{
    /// <summary>Deutsch, sonst Englisch (wie GPUfanBox selbst).</summary>
    internal static class L
    {
        public static readonly bool De = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de";
        public static string T(string de, string en) { return De ? de : en; }
        public static string F(string de, string en, params object[] args) { return string.Format(CultureInfo.CurrentCulture, T(de, en), args); }
    }

    internal sealed class Options
    {
        public bool StartMenu = true;
        public bool Desktop;
        public bool Autostart = true;
        public bool Launch = true;
    }

    internal static class Installer
    {
        public const string AppName = "GPUfanBox";
        public const string TaskName = "GPUfanBox";
        public const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\GPUfanBox";
        public const string QuitEventName = "Local\\GPUfanBox_Beenden";
        public const string ProjectUrl = "https://github.com/MatzeRunner8/GPUfanBox";

        public static readonly string InstallDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "GPUfanBox");
        public static string AppExe { get { return Path.Combine(InstallDir, "GPUfanBox.exe"); } }
        public static string SettingsFile { get { return Path.Combine(InstallDir, "GPUfanBox.ini"); } }
        public static string SetupCopy { get { return Path.Combine(InstallDir, "GPUfanBox-Setup.exe"); } }
        public static string StartMenuLink { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "GPUfanBox.lnk"); } }
        public static string DesktopLink { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), "GPUfanBox.lnk"); } }
        public static string Self { get { return Assembly.GetExecutingAssembly().Location; } }
        static string System32(string exe) { return Path.Combine(Environment.SystemDirectory, exe); }

        static bool IsSystem { get { using (var id = WindowsIdentity.GetCurrent()) return id.IsSystem; } }

        // ------------------------------------------------------------------ Prüfungen

        public static string ArchitectureProblem()
        {
            var arch = Environment.GetEnvironmentVariable("PROCESSOR_ARCHITEW6432") ?? Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE") ?? "";
            return arch.Equals("AMD64", StringComparison.OrdinalIgnoreCase) ? null
                : L.F("GPUfanBox läuft nur auf Windows x64 (dieser PC: {0}).", "GPUfanBox runs on Windows x64 only (this PC: {0}).", arch);
        }

        /// <summary>nvapi64.dll gehört zu jedem NVIDIA-Treiber; ohne sie kann GPUfanBox nichts regeln.</summary>
        public static bool NvidiaDriverPresent() { return File.Exists(System32("nvapi64.dll")); }

        public static string InstalledVersion()
        {
            try { return File.Exists(AppExe) ? FileVersionInfo.GetVersionInfo(AppExe).ProductVersion : null; }
            catch { return null; }
        }

        /// <summary>Laufende GPUfanBox-Prozesse; installed = true: nur die aus dem Programmordner, false: nur andere (etwa eine portable Kopie).</summary>
        static List<Process> Running(bool installed)
        {
            var list = new List<Process>();
            foreach (var p in Process.GetProcessesByName("GPUfanBox"))
            {
                string path = null;
                try { path = p.MainModule.FileName; } catch { }
                if (path != null && SamePath(path, AppExe) == installed) list.Add(p);
                else p.Dispose();
            }
            return list;
        }

        public static bool InstalledAppRunning() { var r = Running(true); r.ForEach(p => p.Dispose()); return r.Count > 0; }

        /// <summary>Pfad einer GPUfanBox, die außerhalb des Programmordners läuft (portable Kopie), sonst null.</summary>
        public static string OtherCopyRunning()
        {
            var r = Running(false);
            string path = null;
            foreach (var p in r) { try { path = path ?? p.MainModule.FileName; } catch { } p.Dispose(); }
            return path;
        }

        // ------------------------------------------------------------------ Installieren

        public static void Install(Options o, Action<string, int> progress)
        {
            var wasRunning = StopApp(progress);

            progress(L.T("Kopiere GPUfanBox …", "Copying GPUfanBox …"), -1);
            Directory.CreateDirectory(InstallDir); // erbt die Rechte von C:\Program Files: nur Administratoren dürfen schreiben
            ReplaceFile(AppExe, s => CopyResource("GPUfanBox.exe", s));
            if (!SamePath(Self, SetupCopy)) ReplaceFile(SetupCopy, s => { using (var f = File.OpenRead(Self)) f.CopyTo(s); });

            progress(L.T("Lege Verknüpfungen an …", "Creating shortcuts …"), -1);
            SetShortcut(StartMenuLink, o.StartMenu);
            SetShortcut(DesktopLink, o.Desktop);

            progress(L.T("Richte den Autostart ein …", "Setting up autostart …"), -1);
            if (o.Autostart) CreateTask(); else DeleteOwnTask();
            Register();

            string other = OtherCopyRunning();
            if ((o.Launch || wasRunning) && !IsSystem && other == null)
            {
                progress(L.T("Starte GPUfanBox …", "Starting GPUfanBox …"), -1);
                // Nach einem Update unauffällig im Infobereich weiter, sonst mit Fenster.
                Process.Start(new ProcessStartInfo(AppExe, wasRunning && !o.Launch ? "--minimized" : "") { UseShellExecute = false, WorkingDirectory = InstallDir });
            }
            var done = L.T("Fertig. GPUfanBox ist installiert.", "Done. GPUfanBox is installed.");
            if (other != null && (o.Launch || wasRunning))
                done += "\n" + L.F("Nicht gestartet: Eine andere GPUfanBox läuft noch ({0}). Beende sie über ihr Tray-Symbol und starte dann die installierte.",
                                   "Not started: another GPUfanBox is still running ({0}). Exit it via its tray icon, then start the installed one.", other);
            progress(done, 100);
        }

        /// <summary>
        /// Beendet die installierte GPUfanBox sauber (sie gibt die Lüfter an den Treiber zurück). Hart beendet wird sie nie:
        /// dann bliebe die zuletzt gesetzte Drehzahl stehen. true, wenn sie lief.
        /// </summary>
        static bool StopApp(Action<string, int> progress)
        {
            var running = Running(true);
            if (running.Count == 0) return false;
            progress(L.T("Beende das laufende GPUfanBox …", "Stopping the running GPUfanBox …"), -1);
            try
            {
                EventWaitHandle quit;
                if (EventWaitHandle.TryOpenExisting(QuitEventName, out quit))
                    using (quit) quit.Set(); // Griff sofort schließen, sonst gälte die Bitte auch für die neu gestartete Instanz
                foreach (var p in running)
                    if (!p.WaitForExit(15000))
                        throw new InvalidOperationException(L.T(
                            "GPUfanBox lässt sich nicht automatisch beenden (ältere Version?). Bitte über das Tray-Symbol beenden (Rechtsklick → Beenden) und erneut versuchen.",
                            "GPUfanBox cannot be stopped automatically (older version?). Please exit it via the tray icon (right-click → Exit) and try again."));
            }
            finally { running.ForEach(p => p.Dispose()); }
            Thread.Sleep(300);
            return true;
        }

        static void CopyResource(string name, Stream target)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                if (s == null) throw new FileNotFoundException(L.T("Im Installer fehlt: ", "Missing from the installer: ") + name);
                s.CopyTo(target);
            }
        }

        /// <summary>Schreibt eine Datei neu. Ist die alte in Benutzung, wird sie umbenannt und beim nächsten Neustart gelöscht.</summary>
        static void ReplaceFile(string target, Action<Stream> write)
        {
            var fresh = target + ".neu";
            DeleteIfExists(fresh);
            using (var f = new FileStream(fresh, FileMode.CreateNew, FileAccess.Write)) write(f);
            if (File.Exists(target))
            {
                try { File.Delete(target); }
                catch (Exception)
                {
                    var old = target + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".alt";
                    File.Move(target, old);
                    DeleteLater(old);
                }
            }
            File.Move(fresh, target);
        }

        static void DeleteIfExists(string path) { if (File.Exists(path)) File.Delete(path); }

        public static void SetShortcut(string link, bool wanted)
        {
            if (!wanted) { try { DeleteIfExists(link); } catch { } return; }
            var type = Type.GetTypeFromProgID("WScript.Shell");
            var shell = Activator.CreateInstance(type);
            try
            {
                var lnk = type.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { link });
                var t = lnk.GetType();
                t.InvokeMember("TargetPath", BindingFlags.SetProperty, null, lnk, new object[] { AppExe });
                t.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, lnk, new object[] { InstallDir });
                t.InvokeMember("IconLocation", BindingFlags.SetProperty, null, lnk, new object[] { AppExe + ",0" });
                t.InvokeMember("Description", BindingFlags.SetProperty, null, lnk, new object[] { L.T("Lüftersteuerung für NVIDIA-GeForce-Grafikkarten", "Fan control for NVIDIA GeForce graphics cards") });
                t.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
                Marshal.FinalReleaseComObject(lnk);
            }
            finally { Marshal.FinalReleaseComObject(shell); }
        }

        /// <summary>Dieselbe Aufgabe, die GPUfanBox mit „Mit Windows starten“ anlegt: startet minimiert und ohne UAC-Rückfrage
        /// mit Administratorrechten. Läuft der Installer als SYSTEM (Softwareverteilung), gilt sie für jedes Administratorkonto.</summary>
        static void CreateTask()
        {
            string trigger, principal;
            if (IsSystem)
            {
                trigger = "";
                principal = "<GroupId>S-1-5-32-544</GroupId>";
            }
            else
            {
                string user;
                using (var id = WindowsIdentity.GetCurrent()) user = SecurityElement.Escape(id.Name);
                trigger = "<UserId>" + user + "</UserId>";
                principal = "<UserId>" + user + "</UserId><LogonType>InteractiveToken</LogonType>";
            }
            var xml = "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                      "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                      "  <RegistrationInfo><Description>" + SecurityElement.Escape(L.T("Startet GPUfanBox bei der Anmeldung.", "Starts GPUfanBox at sign-in.")) + "</Description></RegistrationInfo>\r\n" +
                      "  <Triggers><LogonTrigger><Enabled>true</Enabled>" + trigger + "<Delay>PT5S</Delay></LogonTrigger></Triggers>\r\n" +
                      "  <Principals><Principal id=\"Author\">" + principal + "<RunLevel>HighestAvailable</RunLevel></Principal></Principals>\r\n" +
                      "  <Settings>\r\n" +
                      "    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n" +
                      "    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n" +
                      "    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n" +
                      "    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>\r\n" +
                      "    <Priority>5</Priority>\r\n" +
                      "    <IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings>\r\n" +
                      "  </Settings>\r\n" +
                      "  <Actions Context=\"Author\"><Exec><Command>" + SecurityElement.Escape(AppExe) + "</Command><Arguments>--minimized</Arguments></Exec></Actions>\r\n" +
                      "</Task>\r\n";
            // Im Programmordner (nur Administratoren), nicht in %TEMP%: dort ließe sich die Datei vor dem Einlesen austauschen.
            var file = Path.Combine(InstallDir, "autostart-task.xml");
            try
            {
                File.WriteAllText(file, xml, Encoding.Unicode);
                if (Schtasks("/Create /F /TN \"" + TaskName + "\" /XML \"" + file + "\"") != 0)
                    throw new InvalidOperationException(L.T("Die Autostart-Aufgabe ließ sich nicht anlegen.", "The autostart task could not be created."));
            }
            finally { try { File.Delete(file); } catch { } }
        }

        /// <summary>Löscht die Autostart-Aufgabe nur, wenn sie auf die installierte EXE zeigt –
        /// die einer portablen Kopie (gleicher Aufgabenname) bleibt unangetastet.</summary>
        static void DeleteOwnTask()
        {
            var command = TaskCommand();
            if (command != null && SamePath(command, AppExe)) Schtasks("/Delete /F /TN \"" + TaskName + "\"");
        }

        /// <summary>Programmpfad, den die Autostart-Aufgabe startet, oder null (keine Aufgabe).</summary>
        static string TaskCommand()
        {
            string xml;
            if (Schtasks("/Query /TN \"" + TaskName + "\" /XML", out xml) != 0) return null;
            var start = xml.IndexOf("<Command>", StringComparison.Ordinal);
            var end = xml.IndexOf("</Command>", StringComparison.Ordinal);
            if (start < 0 || end < start) return null;
            return SecurityElementUnescape(xml.Substring(start + 9, end - start - 9)).Trim().Trim('"');
        }

        static string SecurityElementUnescape(string s)
        {
            return s.Replace("&lt;", "<").Replace("&gt;", ">").Replace("&quot;", "\"").Replace("&apos;", "'").Replace("&amp;", "&");
        }

        static int Schtasks(string arguments) { string unused; return Schtasks(arguments, out unused); }

        static int Schtasks(string arguments, out string output)
        {
            using (var p = Process.Start(new ProcessStartInfo(System32("schtasks.exe"), arguments)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
            }))
            {
                var err = p.StandardError.ReadToEndAsync();
                output = p.StandardOutput.ReadToEnd();
                err.Wait();
                p.WaitForExit(30000);
                return p.ExitCode;
            }
        }

        static void Register()
        {
            var info = FileVersionInfo.GetVersionInfo(AppExe);
            long size = new FileInfo(AppExe).Length + (File.Exists(SetupCopy) ? new FileInfo(SetupCopy).Length : 0);
            using (var k = Registry.LocalMachine.CreateSubKey(UninstallKey))
            {
                k.SetValue("DisplayName", AppName);
                k.SetValue("DisplayVersion", info.ProductVersion ?? "");
                k.SetValue("Publisher", info.CompanyName ?? "");
                k.SetValue("DisplayIcon", AppExe + ",0");
                k.SetValue("InstallLocation", InstallDir);
                k.SetValue("UninstallString", "\"" + SetupCopy + "\" /uninstall");
                k.SetValue("QuietUninstallString", "\"" + SetupCopy + "\" /uninstall /quiet");
                k.SetValue("URLInfoAbout", ProjectUrl);
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                k.SetValue("EstimatedSize", (int)(size / 1024), RegistryValueKind.DWord);
            }
        }

        // ------------------------------------------------------------------ Deinstallieren

        public static void Uninstall(bool removeSettings, Action<string, int> progress)
        {
            StopApp(progress);
            progress(L.T("Entferne GPUfanBox …", "Removing GPUfanBox …"), -1);
            DeleteOwnTask();
            SetShortcut(StartMenuLink, false);
            SetShortcut(DesktopLink, false);
            try { Registry.LocalMachine.DeleteSubKeyTree(UninstallKey, false); } catch { }
            DeleteNowOrLater(AppExe);
            if (removeSettings) DeleteNowOrLater(SettingsFile);
            foreach (var leftover in Directory.Exists(InstallDir) ? Directory.GetFiles(InstallDir, "*.alt") : new string[0]) DeleteNowOrLater(leftover);
            if (SamePath(Self, SetupCopy))
            {
                // Läuft gerade selbst aus dem Programmordner: kurz nach dem Beenden löschen lassen.
                var cmd = string.Format("/c \"\"{0}\" -n 3 127.0.0.1 >nul & del /f /q \"{1}\" & rmdir \"{2}\"\"", System32("PING.EXE"), SetupCopy, InstallDir);
                Process.Start(new ProcessStartInfo(System32("cmd.exe"), cmd) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Environment.SystemDirectory });
                DeleteLater(SetupCopy);
            }
            else
            {
                DeleteNowOrLater(SetupCopy);
                try { if (Directory.Exists(InstallDir) && !Directory.EnumerateFileSystemEntries(InstallDir).Any()) Directory.Delete(InstallDir); } catch { }
            }
            DeleteDirLater(InstallDir); // falls noch etwas übrig ist: beim Neustart, sobald der Ordner leer ist
            progress(L.T("GPUfanBox wurde entfernt.", "GPUfanBox has been removed."), 100);
        }

        static void DeleteNowOrLater(string path)
        {
            try { DeleteIfExists(path); }
            catch { DeleteLater(path); }
        }

        static void DeleteDirLater(string path)
        {
            try { if (Directory.Exists(path) && !Directory.EnumerateFileSystemEntries(path).Any()) { Directory.Delete(path); return; } }
            catch { }
            if (Directory.Exists(path)) DeleteLater(path);
        }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool MoveFileEx(string existing, string replacement, int flags);

        /// <summary>Beim nächsten Windows-Start löschen (MOVEFILE_DELAY_UNTIL_REBOOT).</summary>
        static void DeleteLater(string path) { MoveFileEx(path, null, 4); }

        public static bool SamePath(string a, string b)
        {
            try { return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }
    }

    internal sealed class SetupForm : Form
    {
        readonly CheckBox _startMenu, _desktop, _autostart, _launch;
        readonly Label _info, _status;
        readonly ProgressBar _progress;
        readonly Button _install, _cancel, _uninstall;
        bool _busy, _done;

        // Inhaltsbreite bei 100 %; alles andere richtet sich nach dem Inhalt (Texte brechen um, das Fenster wächst mit).
        const int ContentWidth = 500;

        public SetupForm()
        {
            SuspendLayout();
            // Schrift fest in Punkt; skaliert wird nach DPI (Manifest: dpiAware).
            Font = new Font("Segoe UI", 9F);
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = L.T("GPUfanBox installieren", "Install GPUfanBox");
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            var root = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, Padding = new Padding(18, 16, 18, 14) };

            // Kopf: Symbol links, Titel und Beschreibung rechts
            var header = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Margin = new Padding(0, 0, 0, 12) };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var picture = new PictureBox { Size = new Size(48, 48), SizeMode = PictureBoxSizeMode.Zoom, Margin = new Padding(0, 2, 14, 0) };
            try
            {
                float dpi;
                using (var g = Graphics.FromHwnd(IntPtr.Zero)) dpi = g.DpiX;
                picture.Image = GPUfanBox.Icons.RenderAppIcon((int)Math.Round(48 * dpi / 96f));
            }
            catch { }
            var titles = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Margin = Padding.Empty };
            titles.Controls.Add(new Label { AutoSize = true, Text = "GPUfanBox " + Info.Version, Font = new Font("Segoe UI", 14F, FontStyle.Bold), Margin = new Padding(0, 0, 0, 4) });
            titles.Controls.Add(new Label
            {
                AutoSize = true, MaximumSize = new Size(ContentWidth - 62, 0), Margin = Padding.Empty,
                Text = L.T("Lüftersteuerung für NVIDIA-GeForce-Grafikkarten: Lüfterkurve, feste Drehzahl oder Treiber-Automatik, direkt aus dem Infobereich.",
                           "Fan control for NVIDIA GeForce graphics cards: fan curve, fixed speed or driver automatic, right from the notification area."),
            });
            header.Controls.Add(picture, 0, 0);
            header.Controls.Add(titles, 1, 0);

            var installed = Installer.InstalledVersion();
            _info = new Label { AutoSize = true, MaximumSize = new Size(ContentWidth, 0), Margin = new Padding(0, 0, 0, 12) };
            _info.Text = L.T("Zielordner: ", "Folder: ") + Installer.InstallDir
                + (installed != null ? "\n" + L.F("Installiert: {0} – wird aktualisiert", "Installed: {0} – will be updated", installed) : "")
                + (Installer.NvidiaDriverPresent() ? "" : "\n" + L.T("Hinweis: Kein NVIDIA-Treiber gefunden (nvapi64.dll fehlt). GPUfanBox braucht eine NVIDIA-GeForce-Karte ab GTX 16xx / RTX 20xx.",
                                                                          "Note: no NVIDIA driver found (nvapi64.dll is missing). GPUfanBox needs an NVIDIA GeForce card, GTX 16xx / RTX 20xx or newer."));

            var checks = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Margin = new Padding(2, 0, 0, 10) };
            _startMenu = Check(checks, L.T("Verknüpfung im Startmenü", "Start menu shortcut"), true);
            _desktop = Check(checks, L.T("Verknüpfung auf dem Desktop", "Desktop shortcut"), installed != null && File.Exists(Installer.DesktopLink));
            _autostart = Check(checks, L.T("Mit Windows starten (minimiert im Infobereich, ohne UAC-Rückfrage)", "Start with Windows (minimized to tray, without UAC prompt)"), true);
            _launch = Check(checks, L.T("GPUfanBox nach der Installation starten", "Start GPUfanBox after installation"), true);

            // Fortschritt und Status mit fester Höhe, damit das Fenster nicht springt, wenn sie erscheinen.
            var progressArea = new Panel { Size = new Size(ContentWidth, 18), Margin = new Padding(0, 0, 0, 4) };
            _progress = new ProgressBar { Dock = DockStyle.Top, Height = 16, Visible = false };
            progressArea.Controls.Add(_progress);
            _status = new Label { AutoSize = true, MinimumSize = new Size(ContentWidth, 40), MaximumSize = new Size(ContentWidth, 0), Margin = new Padding(0, 0, 0, 8) };

            // Knöpfe: Deinstallieren links, Installieren/Abbrechen rechts
            var buttons = new TableLayoutPanel { ColumnCount = 4, RowCount = 1, Size = new Size(ContentWidth, 34), Margin = Padding.Empty };
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _uninstall = MakeButton(L.T("Deinstallieren", "Uninstall"), 0);
            _uninstall.Visible = installed != null;
            _install = MakeButton(installed != null ? L.T("Aktualisieren", "Update") : L.T("Installieren", "Install"), 8);
            _cancel = MakeButton(L.T("Abbrechen", "Cancel"), 8);
            _cancel.DialogResult = DialogResult.Cancel;
            buttons.Controls.Add(_uninstall, 0, 0);
            buttons.Controls.Add(_install, 2, 0);
            buttons.Controls.Add(_cancel, 3, 0);
            _install.Click += OnInstall;
            _uninstall.Click += OnUninstall;
            _cancel.Click += (s, e) => Close();
            AcceptButton = _install;
            CancelButton = _cancel;

            root.Controls.AddRange(new Control[] { header, _info, checks, progressArea, _status, buttons });
            Controls.Add(root);
            ResumeLayout(false);
            PerformLayout();
        }

        static CheckBox Check(Control parent, string text, bool value)
        {
            var box = new CheckBox { AutoSize = true, Text = text, Checked = value, Margin = new Padding(0, 3, 0, 3) };
            parent.Controls.Add(box);
            return box;
        }

        static Button MakeButton(string text, int left)
        {
            return new Button { Text = text, AutoSize = true, MinimumSize = new Size(96, 30), Padding = new Padding(8, 0, 8, 0), Margin = new Padding(left, 0, 0, 0) };
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            // Nach der UAC-Rückfrage (Wechsel vom sicheren Desktop) kommt das erste Zeichnen nicht immer vollständig an.
            Invalidate(true);
            Update();
            var timer = new System.Windows.Forms.Timer { Interval = 400 };
            var ticks = 0;
            timer.Tick += (s, a) =>
            {
                Invalidate(true);
                if (++ticks >= 4) { timer.Stop(); timer.Dispose(); }
            };
            timer.Start();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_busy) e.Cancel = true; // nicht mitten in der Installation abbrechen
            base.OnFormClosing(e);
        }

        void Progress(string text, int percent)
        {
            if (InvokeRequired) { BeginInvoke(new Action<string, int>(Progress), text, percent); return; }
            _status.Text = text;
            _progress.Visible = true;
            if (percent < 0) _progress.Style = ProgressBarStyle.Marquee;
            else { _progress.Style = ProgressBarStyle.Continuous; _progress.Value = Math.Max(0, Math.Min(100, percent)); }
        }

        void SetBusy(bool busy)
        {
            _busy = busy;
            foreach (Control c in new Control[] { _startMenu, _desktop, _autostart, _launch, _install, _uninstall, _cancel }) c.Enabled = !busy;
            UseWaitCursor = busy;
        }

        async void OnInstall(object sender, EventArgs e)
        {
            if (_done) { Close(); return; }
            if (Installer.InstalledAppRunning() && MessageBox.Show(this,
                    L.T("GPUfanBox läuft gerade. Es wird für die Installation beendet (die Lüfter regelt kurz der Treiber) und danach wieder gestartet.\n\nFortfahren?",
                        "GPUfanBox is running. It will be stopped for the installation (the driver controls the fans meanwhile) and started again afterwards.\n\nContinue?"),
                    Text, MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK) return;
            var o = new Options { StartMenu = _startMenu.Checked, Desktop = _desktop.Checked, Autostart = _autostart.Checked, Launch = _launch.Checked };
            SetBusy(true);
            try
            {
                await Task.Run(() => Installer.Install(o, Progress));
                _done = true;
                _install.Text = L.T("Schließen", "Close");
                _uninstall.Visible = false;
            }
            catch (Exception ex)
            {
                Progress(L.T("Abgebrochen.", "Cancelled."), 0);
                MessageBox.Show(this, ex.Message, Installer.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                SetBusy(false);
                if (_done) { _cancel.Visible = false; _startMenu.Enabled = _desktop.Enabled = _autostart.Enabled = _launch.Enabled = false; }
            }
        }

        void OnUninstall(object sender, EventArgs e)
        {
            if (Program.Uninstall(this)) Close();
        }
    }

    internal static class Program
    {
        static string _logFile;

        [STAThread]
        static int Main(string[] args)
        {
            var flags = new HashSet<string>(args.Select(a => a.Trim().TrimStart('/', '-').ToLowerInvariant()));
            var quiet = flags.Contains("quiet") || flags.Contains("silent") || flags.Contains("q");
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            var problem = Installer.ArchitectureProblem();
            if (problem != null)
            {
                if (!quiet) MessageBox.Show(problem, Installer.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 2;
            }
            if (flags.Contains("uninstall"))
                return quiet ? Quiet(() => Installer.Uninstall(false, Log)) : (Uninstall(null) ? 0 : 1);
            if (quiet)
                return Quiet(() => Installer.Install(new Options
                {
                    Launch = false,
                    Autostart = !flags.Contains("noautostart"),
                    StartMenu = !flags.Contains("nostartmenu"),
                    Desktop = flags.Contains("desktop")
                }, Log));
            Application.Run(new SetupForm());
            return 0;
        }

        /// <summary>Ohne Fenster (Softwareverteilung): Standardauswahl, Protokoll in %TEMP%\GPUfanBox-Setup.log, Rückgabe 0 = Erfolg.</summary>
        static int Quiet(Action run)
        {
            _logFile = Path.Combine(Path.GetTempPath(), "GPUfanBox-Setup.log");
            Log("GPUfanBox-Setup " + Info.Version + " " + string.Join(" ", Environment.GetCommandLineArgs().Skip(1)), -1);
            try { run(); return 0; }
            catch (Exception e) { Log(L.T("FEHLER: ", "ERROR: ") + e, -1); return 1; }
        }

        static void Log(string text, int percent)
        {
            if (_logFile == null) return;
            try { File.AppendAllText(_logFile, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + text + Environment.NewLine); } catch { }
        }

        /// <summary>Deinstallation mit Rückfragen; true, wenn entfernt.</summary>
        public static bool Uninstall(IWin32Window owner)
        {
            if (MessageBox.Show(owner,
                    L.T("GPUfanBox wirklich entfernen? Die Lüfter regelt danach wieder der Grafiktreiber.", "Really remove GPUfanBox? The graphics driver will control the fans again."),
                    Installer.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return false;
            var removeSettings = File.Exists(Installer.SettingsFile) && MessageBox.Show(owner,
                    L.F("Auch die Einstellungen löschen ({0})?\n\nNein behält sie für eine spätere Installation.",
                        "Also delete the settings ({0})?\n\nNo keeps them for a later installation.", Installer.SettingsFile),
                    Installer.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
            try
            {
                Cursor.Current = Cursors.WaitCursor;
                Installer.Uninstall(removeSettings, (t, p) => { });
                MessageBox.Show(owner, L.T("GPUfanBox wurde entfernt.", "GPUfanBox has been removed."), Installer.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return true;
            }
            catch (Exception e)
            {
                MessageBox.Show(owner, e.Message, Installer.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
            finally { Cursor.Current = Cursors.Default; }
        }
    }
}
