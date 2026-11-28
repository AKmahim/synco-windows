# Synco for Windows

A system-tray app that lets Synco on your phone control this PC. It also serves the iPhone / iPad web app. It works the same as the [Mac app](https://github.com/AKmahim/synco-mac).

← [Synco overview and all downloads](https://github.com/AKmahim/synco) · [Android](https://github.com/AKmahim/synco-android) · [Mac](https://github.com/AKmahim/synco-mac) · [Windows](https://github.com/AKmahim/synco-windows)

- [Install](#install)
- [Preferences](#preferences)
- [iPhone & iPad](#iphone--ipad)
- [How Mac-style controls map to Windows](#how-mac-style-controls-map-to-windows)
- [Troubleshooting](#troubleshooting)
- [Build from source](#build-from-source)
- [Project structure](#project-structure)

## Install

**Requires** Windows 10 version 1903 or newer, or Windows 11.

1. Download from the [latest release](https://github.com/AKmahim/synco-windows/releases/latest) (all platforms: [Synco releases](https://github.com/AKmahim/synco/releases/latest)):
   - `Synco-<version>-windows-x64.exe` for most PCs (Intel / AMD)
   - `Synco-<version>-windows-arm64.exe` for Windows on ARM (Snapdragon, Surface Pro X)
2. Put the file somewhere permanent, for example `C:\Users\<you>\Apps\Synco.exe`, and run it.
   It's a single self-contained file, so there's no installer and nothing else to install.
3. **SmartScreen** warns because the app isn't code-signed: click **More info → Run anyway**.
4. **Windows Firewall** asks whether Synco may accept connections: allow **Private networks**.

Synco appears in the notification area (near the clock; it may be under the **^** arrow). Click it for Preferences. Closing Preferences keeps Synco running. Right-click the icon to quit.

To uninstall, quit Synco, turn off **Launch upon Startup** first if you enabled it, and delete the `.exe` and `%APPDATA%\Synco`.

## Preferences

| Setting | What it does |
|---|---|
| **Name & IP · Show QR Code** | QR code for the Android app (**+ → Scan QR Code**) |
| **iPhone & iPad · iPhone QR** | QR code that opens the [web app](#iphone--ipad) on an iPhone |
| Recent Device | The last phone that connected |
| Launch upon Startup | Start Synco when you sign in (adds it to `HKCU\…\Run`) |
| Require Authentication | Phones must enter the 6-digit **Connection Code** |
| New Code | Generates a new code |
| Silent Mode | Stops advertising over DNS-SD and Bluetooth. Phones that know the address can still connect. |
| Status | Wi-Fi, Bluetooth and web-app listeners, and connected devices |

Settings are stored in `%APPDATA%\Synco\settings.json`.

## iPhone & iPad

Click **iPhone QR**, scan it with the iPhone Camera, open the link in Safari, then **Share → Add to Home Screen**.

Synco registers `<PC-name>.local` with Windows' built-in multicast DNS, so the home-screen app keeps working when the PC's IP changes. If a network blocks multicast DNS, use the IP address shown under the QR code.

## How Mac-style controls map to Windows

The phone apps show **Win** and **Alt** keys when connected to a PC. Mac shortcuts sent by the panels are translated:

| On the phone | On Windows |
|---|---|
| Cmd / Option | Ctrl / Alt |
| Web: back · forward · full screen · home | Alt+← · Alt+→ · F11 · Alt+Home |
| 3-finger swipe up / down | Task View (Win+Tab) |
| 3-finger swipe left / right | Next / previous virtual desktop |
| Launchpad · Show desktop · App switcher | Start · Win+D · Alt+Tab |
| Apps panel | Taskbar-pinned apps + apps with open windows |
| Power panel | Sleep, display off, lock, sign out, restart, shut down |

Text is typed as Unicode, so any keyboard layout and emoji work. Pointer speed is scaled for high-DPI displays.

## Troubleshooting

| Problem | Fix |
|---|---|
| PC doesn't appear on the phone | Same Wi-Fi? Firewall allowed for **Private** networks? (Windows Security → Firewall → Allow an app.) Is your Wi-Fi set to **Private** rather than Public? Or connect with the QR code or by IP. |
| Can't control Task Manager or an installer | Windows blocks input to apps running as administrator. Run Synco as administrator if you need that. |
| Bluetooth shows "can't act as a peripheral" | That Bluetooth adapter doesn't support the LE peripheral role. Use Wi-Fi. |
| SmartScreen blocks the app | **More info → Run anyway** (the app isn't code-signed). |

## Build from source

**Needs** the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0). It builds on Windows, macOS or Linux.

```bash
cd windows
./build.sh                  # macOS / Linux / WSL → dist/win-x64/Synco.exe and dist/win-arm64/Synco.exe
```

```powershell
cd windows
.\build.ps1                 # Windows → dist\win-x64\Synco.exe
```

Or open the folder in Visual Studio / Rider and run **Synco.Windows**.

`Web/` is a copy of the iPhone web app from [synco-mac](https://github.com/AKmahim/synco-mac/tree/main/Web), embedded into `Synco.exe`. After changing the web app there, run `./sync-web.sh` (expects synco-mac cloned next to this repo, or pass its `Web` path).

### Testing without a PC

`Synco.DevHost` runs the cross-platform server core with a logging stand-in for Windows (no real input), so the phone apps can be tested from a Mac or Linux machine:

```bash
dotnet run --project Synco.DevHost -- --tcp 48390 --http 48391 --ws 48392 --code 424242
# Android emulator: + → 10.0.2.2:48390   ·   browser / iPhone: http://<this-machine>:48391/?code=424242
```

## Project structure

```
windows/
├── build.sh · build.ps1           Publish self-contained single-file Synco.exe
├── sync-web.sh                    Refresh Web/ from synco-mac
├── Web/                           iPhone / iPad web app (embedded into Synco.exe)
├── Synco.Core/                    Cross-platform (net8.0)
│   ├── Protocol.cs                Ports, UUIDs, JSON helpers
│   ├── SyncoHost.cs               Sessions, code check, commands, focus updates
│   ├── Transports.cs              TCP server, HTTP + WebSocket server
│   ├── IPlatform.cs               What the OS layer must provide
│   └── Settings.cs
├── Synco.Windows/                 Windows app (net8.0-windows, WinForms)
│   ├── Program.cs · App.cs        Single instance, tray icon, wiring
│   ├── Platform/                  SendInput, apps / focus / clipboard / power,
│   │                              Bluetooth LE GATT server, DNS-SD, startup
│   └── UI/                        Preferences + QR windows, themed controls
└── Synco.DevHost/                 Runs the core on any OS for testing
```
