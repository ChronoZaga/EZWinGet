# EZWinGet

A simple Windows tray app that keeps your software up to date with **WinGet**.

It checks for upgrades, shows you what's available, and installs everything with one click.

**So simple any User can use it.**

---

## Features

- Check for upgrades and install them all with one click
- Automatic checks at launch, when you unlock your PC, or on a timer
- Block specific apps from being upgraded, picked from a list of your installed apps
- Starts with Windows
- Sets WinGet to use the WinINet downloader, which is faster and more secure
- Follows your Windows dark or light mode
- Settings in a simple `EZWinGet.ini` file

## Requirements

- Windows 10 or 11, 64-bit
- [WinGet](#installing-winget)

## Installation

1. Download `EZWinGet.exe` from [Releases](https://github.com/ChronoZaga/EZWinGet/releases).
2. Put it in a folder where it will stay, like `C:\Tools\EZWinGet`.
3. Run it.

## Using EZWinGet

Left-click the **EZ!** tray icon to check for upgrades. Right-click it for the menu:

| Menu item | What it does |
|---|---|
| **Check for Upgrades Now** | Shows available upgrades |
| **Install Upgrades** | Installs all available upgrades |
| **Block/UnBlock Upgrade** | Opens a list of installed apps to block or allow upgrades ([see below](#blocking-upgrades)) |
| **Run at Startup** / **Remove from Startup** | Turns starting with Windows on or off *(hidden by default)* |
| **Open WinGet Console** | Opens a PowerShell window for WinGet commands |
| **Exit** | Closes EZWinGet |

Installing, applying blocks and the console ask for admin approval.

If any blocked apps have upgrades available, the install window lists them first so you know what's being skipped.

Some apps, like Spotify, can't be upgraded with admin rights. When the admin install window closes, EZWinGet checks again. If anything is still listed, it opens a second window that retries those upgrades without admin rights.

## Blocking upgrades

**Block/UnBlock Upgrade** lists your installed apps.

- A blue checkmark means the app gets upgrades. A red X means its upgrades are blocked.
- Click an app to switch between the two. A blue bar marks changes not yet applied.
- Click **Apply** to save all changes at once, with one admin prompt.
- Type in the search box (or press **Ctrl+F**) to find an app.
- Apps that WinGet can't upgrade are listed at the bottom, dimmed. They can't be blocked.

Blocks are WinGet pins. To see them from the command line, run `winget pin list`.

## Settings

`EZWinGet.ini` is created next to the EXE on first run. Restart EZWinGet after editing it.

```ini
[Settings]
UpdateIntervalHours=0
ShowExitOption=true
ShowWinGetConsoleOption=true
CheckUpdatesOnUnlock=true
ShowBlockUnblockOption=true
ShowAutostartChange=false
EnableAutostartOnLaunch=true
```

| Setting | What it does |
|---|---|
| `UpdateIntervalHours` | Hours between automatic checks (`0` = off, max `596`) |
| `ShowExitOption` | Show **Exit** in the menu |
| `ShowWinGetConsoleOption` | Show **Open WinGet Console** in the menu |
| `CheckUpdatesOnUnlock` | Check when you unlock your PC |
| `ShowBlockUnblockOption` | Show **Block/UnBlock Upgrade** in the menu |
| `ShowAutostartChange` | Show **Run at Startup** / **Remove from Startup** in the menu |
| `EnableAutostartOnLaunch` | Add EZWinGet to startup each time it's launched |

## Building from source

No Visual Studio needed. Put `EZWinGet.cs`, `EZWinGet.ico` and `EZWinGet-Build.bat` in one folder and double-click the BAT.

## Installing WinGet

WinGet comes with Windows 10 and 11. If it's missing, run this in PowerShell:

```powershell
Invoke-WebRequest -Uri https://aka.ms/getwinget -OutFile winget.msixbundle
Add-AppxPackage winget.msixbundle
Remove-Item winget.msixbundle
```

## License

[MIT](LICENSE)
