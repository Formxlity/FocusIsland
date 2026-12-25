<div align="center">

# FocusIsland

**A tiny, expandable status bar for Windows.**

Skip a track, check your GPU temperature or start a focus session without switching windows.

**[Download FocusIsland.exe](https://github.com/Formxlity/FocusIsland/releases/latest/download/FocusIsland.exe)** · [Release notes](https://github.com/Formxlity/FocusIsland/releases/latest) · [简体中文](README.zh-CN.md)

Windows 10/11 x64 · .NET Framework 4.8 · Portable · No account required

<img src="docs/small.png" alt="Compact view with time, processor usage and battery" width="244">

<br>

<img src="docs/open.png" alt="Expanded FocusIsland with playback controls, system metrics and focus timer" width="396">

</div>

## Try it in 30 seconds

1. Download the EXE and run it. Look at the top center of your primary display.
2. Hover to expand. Start a **25-minute focus session**, then move your pointer away to keep the countdown in sight.
3. Click the top row to pin or collapse. Drag it sideways to reposition it. Double-click to recenter.
4. Right-click for settings, notification previews and **Quit FocusIsland**. Click the tray icon to hide or restore the island.

The first release is unsigned. You can verify the file against the SHA-256 in the release notes or build it yourself. Preferences last for the current session. The app does not install a service or add itself to startup.

## What works out of the box?

| Feature | What to expect |
| --- | --- |
| Focus timer | Start, pause or resume a 25-minute session. Reset it from the context menu. |
| Power | Battery level and brief alerts when you plug in or unplug your laptop. |
| CPU and RAM | Live usage from Windows. |
| Media | Artwork, track details and playback controls for players that publish a [Windows media session](https://learn.microsoft.com/en-us/uwp/api/windows.media.control.globalsystemmediatransportcontrolssessionmanager). You can hide track details. |
| NVIDIA GPU | Load and temperature for the first supported GPU through the driver's NVML library. Turn off **Show NVIDIA metrics** to avoid polling a discrete GPU on battery. |

### Optional integrations

- **Audio spectrum** is off by default. Enable it in the right-click menu to visualize 12 frequency bands from the default Windows output, including calls and system sounds. [WASAPI loopback](https://learn.microsoft.com/en-us/windows/win32/coreaudio/loopback-recording) runs locally without using the microphone or saving audio. Requires floating-point output. Toggle it again after changing audio devices.
- **CPU temperature** requires a compatible package sensor exposed via WMI by LibreHardwareMonitor or OpenHardwareMonitor.
- **FPS** uses a live, single-game [PresentMon CSV](https://github.com/GameTechDev/PresentMon/blob/main/README-ConsoleApplication.md). Choose the file in the context menu. The estimate uses recent `MsBetweenPresents` or `FrameTime` samples. Stale readings disappear after five seconds. Exclusive fullscreen games may cover the widget.
- **Bailong** appears only when a desktop shortcut named `Bailong.lnk` or `白龙桌宠.lnk` exists. This opens the existing companion. No pet is bundled.

Unavailable readings appear as a dash. Hiding the island pauses hardware polling, turns off the spectrum and suppresses alerts. A running timer keeps counting.

## Add your own status

Choose **Open cards folder** and copy [card.json](examples/card.json) into it. Edit the file to try a new label and value. Another app can update the file too.

```json
{"label":"CNC","value":"Running"}
```

The island displays the newest valid card among up to 16 JSON files in the adjacent `cards` directory. Keep the file under 4 KB and the combined line within 60 characters. Cards are text only. Remove the file to restore the usual display.

## Codex completion alert

With FocusIsland running and visible, try this command from its folder.

```powershell
.\FocusIsland.exe --codex-done
```

To receive alerts automatically, replace the example path in [hooks.example.json](examples/hooks.example.json) with your absolute executable path. Merge the `Stop` entry into your existing configuration and review it in a client that supports [Codex hooks](https://learn.chatgpt.com/docs/hooks). The app never edits your configuration. The signal marks the end of a turn and does not indicate whether the work succeeded. No conversation text is needed.

## Build and test

Use 64-bit PowerShell on Windows with .NET Framework 4.8 and Windows Runtime metadata installed. No package restore is needed.

```powershell
.\build.ps1
.\build.ps1 -Test
```

The executable is written to `bin/FocusIsland.exe`. Tests use synthetic spectrum samples and a local CSV fixture. They also check a transparent window, tray lifecycle, live system readings and the notification signal. Media playback, sensor availability and real games depend on the machine.

[Report a bug](https://github.com/Formxlity/FocusIsland/issues/new) with your Windows version, display scaling and steps to reproduce it. Please leave private information out of screenshots.
