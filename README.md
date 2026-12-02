# GPUfanBox

**English** · [Deutsch](README.de.md)

A small fan control for NVIDIA GeForce graphics cards on Windows – fan curve, fixed speed or driver automatic, right from the notification area.
One file of about 140 KB, no installation, nothing to download besides the program (.NET Framework 4.8 is part of Windows 10/11).

<p align="center">
  <img src="docs/screenshot-light.png" alt="GPUfanBox in light mode (German): temperature, fan level and speed tiles, mode switch, fan curve editor" width="48%">
  <img src="docs/screenshot-dark.png" alt="GPUfanBox in dark mode (English) with the same fan curve" width="48%">
</p>

**Download:** see [Releases](../../releases) – `GPUfanBox-Setup.exe` (installer) or `GPUfanBox.exe` (single file, portable).
Both need administrator rights (the NVIDIA driver only lets administrators set the fan speed) and are not signed
(Windows SmartScreen: “More info” → “Run anyway”).

<a href="https://ko-fi.com/C5H12AP4UV"><img src="src/kofi.png" alt="Buy me a coffee (Ko-fi)" width="200"></a>

## Requirements

- Windows 10 or 11, x64
- NVIDIA GeForce GTX 16xx / RTX 20xx or newer with a current driver (tested with an RTX 3060)

## Features

- **Automatic (driver)** – the card's default behaviour, including fan stop
- **Manual** – fixed speed (the driver minimum applies, e.g. 30 % on an RTX 3060)
- **Fan curve** (default) – drag points, double-click adds one, right-click deletes. A point at 0 % means the driver takes over there (fan stop possible).
  Speeds up immediately, slows down with 3 °C hysteresis and at most 2 % per second.
- Tray icon showing the GPU temperature; closing or minimizing the window keeps the control running
- Starts at sign-in via Task Scheduler (no UAC prompt), minimized to the notification area
- Light, dark or Windows theme (follows the Windows app mode live), German or English user interface
- Portable: settings are stored in `GPUfanBox.ini` next to the program

## Installer or portable

- **GPUfanBox-Setup.exe** installs to `C:\Program Files\GPUfanBox`, optionally with Start menu / desktop shortcut and autostart,
  and adds an entry to “Apps” for uninstalling. Running it again updates an existing installation; a running GPUfanBox is
  stopped cleanly (fans back to the driver) and started again.
  Unattended: `GPUfanBox-Setup.exe /quiet [/noautostart] [/nostartmenu] [/desktop]` · `GPUfanBox-Setup.exe /uninstall /quiet`
  (log in `%TEMP%\GPUfanBox-Setup.log`).
- **GPUfanBox.exe** runs from any folder; settings are stored in `GPUfanBox.ini` next to it.

## Safety

- From **85 °C** the fans always run at 100 % in Manual and Fan curve mode.
- On exit, sign-out/shutdown or a program error the fans are handed back to the driver.
- If the card cannot be read for 3 seconds, the driver takes over as well.
- Only one instance runs at a time.

## How it works

GPUfanBox talks to the NVIDIA driver through NVAPI (`nvapi64.dll`, part of every NVIDIA driver):
temperature via the thermal sensors, fan state and control via the `ClientFanCoolers` functions.
The “Buy me a coffee” button opens the browser through the Windows desktop shell, so the browser does not inherit the administrator rights.

## Versions

- **1.2.2** – the default mode on first start is now Fan curve (formerly Automatic); existing settings stay as they are
- **1.2.1** – installer `GPUfanBox-Setup.exe`; GPUfanBox can be stopped cleanly by the installer for updates and uninstalling
- **1.2.0** – new name GPUfanBox (formerly “GPU-Lüftersteuerung”), “Buy me a coffee” button
- **1.1.0** – light/dark/system theme including dark title bar and tray menu, German/English, new controls, portable settings
- **1.0.0** – first version

## Building

`powershell -ExecutionPolicy Bypass -File build.ps1` – needs the C# compiler from Visual Studio or the
“Build Tools for Visual Studio”. The script draws the program icon, builds `GPUfanBox.exe` against .NET Framework 4.8
and then the installer `GPUfanBox-Setup.exe` (source in `installer/`), which carries the program as a resource.

## License

[MIT](LICENSE)
