# GPUfanBox

[English](README.md) · **Deutsch**

Kleine Lüftersteuerung für NVIDIA-GeForce-Grafikkarten unter Windows – Lüfterkurve, feste Drehzahl oder Treiber-Automatik, direkt aus dem Infobereich.
Eine Datei mit rund 140 KB, ohne Installation (.NET Framework 4.8 ist in Windows 10/11 enthalten).

<p align="center">
  <img src="docs/screenshot-light.png" alt="GPUfanBox im hellen Design: Kacheln für Temperatur, Lüfter und Drehzahl, Moduswahl, Lüfterkurven-Editor" width="48%">
  <img src="docs/screenshot-dark.png" alt="GPUfanBox im dunklen Design (Englisch) mit derselben Lüfterkurve" width="48%">
</p>

**Download:** unter [Releases](../../releases) – `GPUfanBox-Setup.exe` (Installer) oder `GPUfanBox.exe` (eine Datei, portabel).
Beide brauchen Administratorrechte (der NVIDIA-Treiber erlaubt das Setzen der Lüfter nur Administratoren) und sind nicht signiert
(Windows SmartScreen: „Weitere Informationen“ → „Trotzdem ausführen“).

<a href="https://ko-fi.com/C5H12AP4UV"><img src="src/kofi.png" alt="Spendier mir einen Kaffee (Ko-fi)" width="200"></a>

## Voraussetzungen

- Windows 10 oder 11, x64
- NVIDIA GeForce GTX 16xx / RTX 20xx oder neuer mit aktuellem Treiber (getestet mit RTX 3060)

## Installer oder portabel

- **GPUfanBox-Setup.exe** installiert nach `C:\Program Files\GPUfanBox`, wahlweise mit Verknüpfung im Startmenü/auf dem Desktop und
  Autostart, und legt einen Eintrag unter „Apps“ zum Deinstallieren an. Erneut ausgeführt, aktualisiert er die Installation; eine
  laufende GPUfanBox wird dafür sauber beendet (Lüfter zurück an den Treiber) und danach wieder gestartet.
  Ohne Fenster: `GPUfanBox-Setup.exe /quiet [/noautostart] [/nostartmenu] [/desktop]` · `GPUfanBox-Setup.exe /uninstall /quiet`
  (Protokoll in `%TEMP%\GPUfanBox-Setup.log`).
- **GPUfanBox.exe** läuft aus jedem Ordner; die Einstellungen liegen in `GPUfanBox.ini` daneben.

## Modi

- **Automatisch (Treiber)** – Standardverhalten der Karte, inkl. Lüfterstopp.
- **Manuell** – feste Drehzahl (es gilt das Treiber-Minimum, bei der RTX 3060: 30 %).
- **Lüfterkurve** (Standard) – Punkte ziehen, Doppelklick fügt einen hinzu, Rechtsklick löscht. Ein Punkt auf 0 % heißt: dort regelt der Treiber (Lüfterstopp möglich).
  Hochregeln sofort, Herunterregeln mit 3 °C Hysterese und max. 2 %/s.

## Sicherheit

- Ab **85 °C** laufen die Lüfter in Manuell/Kurve immer mit 100 %.
- Beim Beenden, Abmelden/Herunterfahren oder bei einem Programmfehler werden die Lüfter an den Treiber zurückgegeben.
- Kann die Karte 3 s lang nicht ausgelesen werden, übernimmt ebenfalls der Treiber.
- Es läuft immer nur eine Instanz.

## Bedienung

- Fenster schließen (X) oder minimieren → läuft im Infobereich weiter (Symbol zeigt die Temperatur).
- Beenden: Button „Beenden“ oder Rechtsklick auf das Tray-Symbol.
- „Mit Windows starten“ legt die Aufgabe `GPUfanBox` in der Aufgabenplanung an (startet minimiert, ohne UAC-Abfrage).
- **Design:** System (folgt der Windows-Einstellung „App-Modus“, wechselt live mit), Hell oder Dunkel.
- **Sprache:** Deutsch oder English – wird sofort umgeschaltet. Ohne Einstellung gilt die Windows-Sprache.
- **Buy me a coffee:** öffnet ko-fi.com im Standardbrowser – über die Desktop-Shell mit normalen Rechten, obwohl GPUfanBox als Administrator läuft.
- Einstellungen: `GPUfanBox.ini` neben der EXE (portabel). Ist der Ordner nicht beschreibbar, landen sie in `%APPDATA%\GPUfanBox\GPUfanBox.ini`.

## Umstieg von der „GPU-Lüftersteuerung“ (1.0/1.1)

Alte Version über ihr Tray-Symbol beenden, `GPUfanBox.exe` in denselben Ordner legen und einmal starten. GPUfanBox übernimmt
`GpuLuefter.ini` (bzw. `%APPDATA%\GpuLuefter\einstellungen.ini`), ersetzt die Autostart-Aufgabe `GpuLuefter` durch `GPUfanBox` und
entfernt die alten Dateien; `GpuLuefter.exe` kann danach gelöscht werden. Läuft die alte Version noch, startet GPUfanBox nicht,
sondern weist darauf hin.

## Versionen

- **1.2.2** – Standardmodus beim ersten Start ist jetzt „Lüfterkurve“ (vorher „Automatisch“); bestehende Einstellungen bleiben, wie sie sind.
- **1.2.1** – Installer `GPUfanBox-Setup.exe`; GPUfanBox lässt sich vom Installer für Update und Deinstallation sauber beenden.
- **1.2.0** – neuer Name GPUfanBox (vorher „GPU-Lüftersteuerung“), Knopf „Buy me a coffee“ (Ko-fi).
- **1.1.0** – Design System/Hell/Dunkel (inkl. dunkler Titelleiste und Tray-Menü), Sprache Deutsch/Englisch, neue Bedienelemente, Einstellungen portabel neben der EXE.
- **1.0.0** – erste Version.

## Selbst bauen

`powershell -ExecutionPolicy Bypass -File build.ps1` – braucht den C#-Compiler aus Visual Studio bzw. den „Build Tools for Visual Studio“.
Das Skript zeichnet das Programmsymbol, baut `GPUfanBox.exe` gegen .NET Framework 4.8 und danach den Installer
`GPUfanBox-Setup.exe` (Quelltext in `installer/`), der das Programm als Ressource mitbringt.

## Lizenz

[MIT](LICENSE)
