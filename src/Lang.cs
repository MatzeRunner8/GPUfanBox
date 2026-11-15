using System.Globalization;

namespace GPUfanBox
{
    internal enum AppLanguage { German, English }

    /// <summary>Alle sichtbaren Texte auf Deutsch und Englisch.</summary>
    internal static class L
    {
        public static AppLanguage Current = SystemDefault();

        private static bool De => Current == AppLanguage.German;

        public static AppLanguage SystemDefault() =>
            CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de" ? AppLanguage.German : AppLanguage.English;

        public static string Pct(int v) => De ? v + " %" : v + "%";
        public static string Deg(int v) => v + " °C";

        // ---------- Hauptfenster ----------
        public const string AppName = "GPUfanBox";
        public const string KofiUrl = "https://ko-fi.com/C5H12AP4UV";
        public static string SearchingGpu => De ? "NVIDIA-Grafikkarte wird gesucht …" : "Looking for NVIDIA graphics card …";
        public static string TileTemp => De ? "GPU-Temperatur" : "GPU temperature";
        public static string TileFanTarget(int v) => De ? $"Lüfter (Ziel {Pct(v)})" : $"Fan (target {Pct(v)})";
        public static string TileFanDriver => De ? "Lüfter (Treiber regelt)" : "Fan (driver controlled)";
        public static string TileRpm => De ? "Drehzahl (U/min)" : "Speed (RPM)";
        public static string TileRpmMulti(int n) => De ? $"Drehzahl U/min ({n} Lüfter)" : $"Speed RPM ({n} fans)";
        public static string ModeLabel => De ? "Modus:" : "Mode:";
        public static string ModeAuto => De ? "Automatisch" : "Automatic";
        public static string ModeManual => De ? "Manuell" : "Manual";
        public static string ModeCurve => De ? "Lüfterkurve" : "Fan curve";
        public static string ManualLabel => De ? "Manuell:" : "Manual:";
        public static string CurveHint => De
            ? "Punkte ziehen · Doppelklick: neuer Punkt · Rechtsklick: löschen\n0 % = Treiber regelt (Lüfterstopp) · schraffiert: unter Minimum"
            : "Drag points · double-click: add point · right-click: delete\n0% = driver controls (fan stop) · hatched: below minimum";
        public static string ResetCurve => De ? "Kurve zurücksetzen" : "Reset curve";
        public static string Autostart => De ? "Mit Windows starten (minimiert im Infobereich)" : "Start with Windows (minimized to tray)";
        public static string ThemeLabel => De ? "Design:" : "Theme:";
        public static string ThemeSystem => "System";
        public static string ThemeLight => De ? "Hell" : "Light";
        public static string ThemeDark => De ? "Dunkel" : "Dark";
        public static string LanguageLabel => De ? "Sprache:" : "Language:";
        public static string Exit => De ? "Beenden" : "Exit";
        public static string GpuItem(int i, string name) => $"GPU {i}: {name}";
        public static string KofiTip => De
            ? "GPUfanBox unterstützen – öffnet ko-fi.com im Browser"
            : "Support GPUfanBox – opens ko-fi.com in your browser";
        public static string KofiAccessible => De ? "Spendier mir einen Kaffee (Ko-fi)" : "Buy me a coffee (Ko-fi)";
        public static string BrowserFailed(string url) => De
            ? "Der Browser ließ sich nicht öffnen. Die Adresse lautet:\n" + url
            : "The browser could not be opened. The address is:\n" + url;

        // ---------- Statuszeile ----------
        public static string StatusEmergency(int t) => De
            ? $"⚠ Sicherheitsgrenze {Deg(t)} erreicht – Lüfter laufen mit {Pct(100)}."
            : $"⚠ Safety limit {Deg(t)} reached – fans running at {Pct(100)}.";
        public static string StatusManual(int? v, int t) => De
            ? $"Manuell: Lüfter fest auf {Pct(v ?? 0)}. Ab {Deg(t)} automatisch {Pct(100)}."
            : $"Manual: fans fixed at {Pct(v ?? 0)}. {Pct(100)} automatically from {Deg(t)}.";
        public static string StatusCurve(int v, int t) => De
            ? $"Lüfterkurve aktiv: Ziel {Pct(v)}. Ab {Deg(t)} immer {Pct(100)}."
            : $"Fan curve active: target {Pct(v)}. Always {Pct(100)} from {Deg(t)}.";
        public static string StatusCurveDriver => De
            ? "Lüfterkurve: 0 %-Bereich – der Treiber regelt (Lüfterstopp möglich)."
            : "Fan curve: 0% zone – the driver is in control (fan stop possible).";
        public static string StatusAuto => De
            ? "Der Grafiktreiber regelt die Lüfter automatisch."
            : "The graphics driver controls the fans automatically.";

        // ---------- Infobereich ----------
        public static string TrayTip(string temp, string fan, FanMode mode)
        {
            string m = mode == FanMode.Auto ? "Auto" : mode == FanMode.Manual ? (De ? "Manuell" : "Manual") : (De ? "Kurve" : "Curve");
            return De ? $"GPU {temp} · Lüfter {fan} · {m}" : $"GPU {temp} · Fan {fan} · {m}";
        }
        public static string TrayOpen => De ? "Fenster öffnen" : "Open window";
        public static string TrayAuto => De ? "Automatisch (Treiber)" : "Automatic (driver)";
        public static string TrayExit => De ? "Beenden (Lüfter → Automatik)" : "Exit (fans → automatic)";
        public static string BalloonTitle => De ? "GPUfanBox läuft weiter" : "GPUfanBox keeps running";
        public static string BalloonText => De
            ? "Die Regelung bleibt im Infobereich aktiv. Zum Beenden: Rechtsklick auf das Symbol → Beenden."
            : "Fan control stays active in the notification area. To quit: right-click the icon → Exit.";

        // ---------- Kurveneditor ----------
        public static string CurvePointDriver(int t) => De ? $"{Deg(t)} → Treiber (Stopp)" : $"{Deg(t)} → driver (stop)";
        public static string CurvePoint(int t, int v) => $"{Deg(t)} → {Pct(v)}";
        public static string CurveEmergency => De ? "Notfall 100 %" : "Emergency 100%";

        // ---------- Meldungen ----------
        public static string AutostartError => De ? "Autostart konnte nicht geändert werden:" : "Could not change autostart:";
        public static string AutostartTaskDescription => De
            ? "Startet GPUfanBox bei der Anmeldung."
            : "Starts GPUfanBox at sign-in.";
        public static string LegacyRunning => De
            ? "Die alte Version (GPU-Lüftersteuerung) läuft noch.\n\nBitte beende sie über ihr Symbol im Infobereich (Rechtsklick → Beenden) und starte GPUfanBox danach erneut. Einstellungen und Autostart werden dann übernommen."
            : "The old version (GPU-Lüftersteuerung) is still running.\n\nPlease exit it via its notification area icon (right-click → Exit) and start GPUfanBox again. Settings and autostart will then be taken over.";
        public static string UnexpectedError => De
            ? "Unerwarteter Fehler – die Lüfter wurden an die Treiber-Automatik zurückgegeben."
            : "Unexpected error – the fans have been returned to automatic driver control.";
        public static string SetFailed => De ? "Lüfter setzen fehlgeschlagen – " : "Setting fan speed failed – ";
        public static string NoGpu => De ? "Keine NVIDIA-Grafikkarte gefunden." : "No NVIDIA graphics card found.";
        public static string NvapiMissing => De
            ? "nvapi64.dll wurde nicht gefunden – ist ein NVIDIA-Treiber installiert?"
            : "nvapi64.dll not found – is an NVIDIA driver installed?";
        public static string NvapiLoadFailed => De ? "NVAPI konnte nicht geladen werden." : "Could not load NVAPI.";
        public static string NvapiNoEnum => De ? "NVAPI: GPU-Aufzählung nicht verfügbar." : "NVAPI: GPU enumeration not available.";
        public static string NoTempSupport => De ? "Temperaturabfrage wird nicht unterstützt." : "Temperature reading is not supported.";
        public static string NoTempSensor => De ? "Kein Temperatursensor gefunden." : "No temperature sensor found.";
        public static string NoFans => De ? "Die Grafikkarte meldet keine steuerbaren Lüfter." : "The graphics card reports no controllable fans.";
        public static string NoFanControl => De
            ? "Dieser Treiber bietet keine Lüftersteuerung (benötigt GTX 16xx / RTX 20xx oder neuer)."
            : "This driver offers no fan control (requires GTX 16xx / RTX 20xx or newer).";

        public static string NvStatus(int status)
        {
            string text;
            switch (status)
            {
                case -1: text = De ? "allgemeiner Fehler" : "general error"; break;
                case -3: text = De ? "nicht implementiert" : "not implemented"; break;
                case -4: text = De ? "NVAPI nicht initialisiert" : "NVAPI not initialized"; break;
                case -5: text = De ? "ungültiges Argument" : "invalid argument"; break;
                case -6: text = De ? "kein NVIDIA-Gerät gefunden" : "no NVIDIA device found"; break;
                case -8: text = De ? "ungültiges GPU-Handle" : "invalid GPU handle"; break;
                case -9: text = De ? "inkompatible Struktur-Version" : "incompatible structure version"; break;
                case -10: text = De ? "GPU-Handle nicht mehr gültig (Treiber-Reset)" : "GPU handle invalidated (driver reset)"; break;
                case -104: text = De ? "von dieser Karte nicht unterstützt" : "not supported by this card"; break;
                case -137: text = De ? "Administratorrechte erforderlich" : "administrator rights required"; break;
                default: text = De ? "Fehler" : "error"; break;
            }
            return $"{text} (Code {status})";
        }
    }
}
