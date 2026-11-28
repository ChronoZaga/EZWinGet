# EZWinGet

A simple, lightweight Windows tray app that makes upgrading your software with **WinGet** (Windows Package Manager) easy.

EZWinGet sits quietly in the system tray. It checks for upgrades, shows you what's available, and installs everything with one click.

**So simple a user can use it.**

---

## Features

- **Check for Upgrades Now**: shows available upgrades in a clean, readable window
- **Install Upgrades**: one-click install of every available upgrade
- **Block/UnBlock Upgrade** *(optional)*: stop specific apps from being upgraded, using `winget pin`
- **Open WinGet Console** *(optional)*: opens an elevated PowerShell window ready for WinGet commands
- **Automatic checks**:
  - At launch
  - When you unlock your PC *(optional)*
  - On a timer *(optional)*
- **Dark and light mode**: every window and the tray menu follow your Windows setting
- **Starts with Windows**: registers itself automatically, no setup needed
- **One copy at a time**: a second launch tells you it's already running
- **Configurable** through a simple `EZWinGet.ini` file

## Requirements

- Windows 10 or 11, **64-bit**
- [WinGet](#installing-winget) installed
- .NET Framework 4.8 (built into Windows 10 and 11)

## Installation

1. Download `EZWinGet.exe` from the [Releases](https://github.com/ChronoZaga/EZWinGet/releases) page.
2. Put it in a folder where it will stay, for example `C:\Tools\EZWinGet`.
3. Run `EZWinGet.exe`.

On first run, EZWinGet creates `EZWinGet.ini` next to the EXE, adds itself to startup, and checks for upgrades.

> [!TIP]
> Moving EZWinGet to a new folder? Exit the running copy from the tray menu first, then run the EXE from its new location. Startup is updated to point at the last copy you ran.

## Using EZWinGet

Right-click the **EZ!** tray icon:

| Menu item | What it does |
|---|---|
| **Check for Upgrades Now** | Lists available upgrades. Click **Install Upgrades** in the window to install them. |
| **Install Upgrades** | Installs every available upgrade in an elevated PowerShell window. |
| **Block/UnBlock Upgrade** | Opens a list of installed and blocked apps, plus a box to type an **exact App ID**. Click **Block** or **Unblock**, approve the UAC prompt, and the result is shown in the box. |
| **Open WinGet Console** | Opens an elevated PowerShell window for running WinGet commands yourself. |
| **Exit** | Closes EZWinGet. |

> [!NOTE]
> Installing, blocking, unblocking and the console all need administrator rights, so Windows asks for UAC approval each time.

## Configuration

EZWinGet reads `EZWinGet.ini` from the same folder as the EXE. If the file is missing, it creates one with these defaults:

```ini
[Settings]
UpdateIntervalHours=0
ShowExitOption=true
ShowWinGetConsoleOption=true
CheckUpdatesOnUnlock=true
ShowBlockUnblockOption=true
```

| Setting | Description | Default |
|---|---|---|
| `UpdateIntervalHours` | Hours between automatic checks. `0` turns the timer off. Maximum `596`. | `0` |
| `ShowExitOption` | Show **Exit** in the tray menu | `true` |
| `ShowWinGetConsoleOption` | Show **Open WinGet Console** in the tray menu | `true` |
| `CheckUpdatesOnUnlock` | Check for upgrades when you unlock your PC | `true` |
| `ShowBlockUnblockOption` | Show **Block/UnBlock Upgrade** in the tray menu | `true` |

`true`/`false`, `1`/`0` and `yes`/`no` all work. Restart EZWinGet after editing the file.

### Turning off start with Windows

EZWinGet registers itself for the current user only, under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`. To stop it starting automatically, turn it off in **Task Manager → Startup apps**.

## Building from source

No Visual Studio or SDK needed. EZWinGet builds with the C# compiler that ships with Windows.

1. Put these files in one folder:
   - `EZWinGet.cs`
   - `EZWinGet.ico`
   - `EZWinGet-Build.bat`
2. Double-click `EZWinGet-Build.bat`.

The BAT:

- builds a 64-bit `EZWinGet.exe`, with `EZWinGet.ico` as its icon
- stamps the version number into the EXE
- creates a default `EZWinGet.ini` if there isn't one

To change the version number, edit this line at the top of the BAT:

```bat
set "VERSION=2.0"
```

> [!IMPORTANT]
> Exit EZWinGet before rebuilding. A running copy locks `EZWinGet.exe`, and the build fails.

---

## Installing WinGet

WinGet comes with current versions of Windows 10 and 11. If it's missing, install it from Microsoft in PowerShell:

```powershell
Invoke-WebRequest -Uri https://aka.ms/getwinget -OutFile winget.msixbundle
Add-AppxPackage winget.msixbundle
Remove-Item winget.msixbundle
```

> [!NOTE]
> On stripped-down Windows installs this can fail because of missing dependencies (VCLibs and UI.Xaml). See [Microsoft's WinGet documentation](https://learn.microsoft.com/windows/package-manager/winget/) for the full steps.

## If WinGet downloads slowly

Switching WinGet's downloader to WinINet often helps.

1. Run:
   ```powershell
   winget settings
   ```
2. In the `settings.json` file that opens, add the `network` entry **inside** the outer `{ }`, with a comma after the entry before it:
   ```json
   {
       "$schema": "https://aka.ms/winget-settings.schema.json",
       "network": {
           "downloader": "wininet"
       }
   }
   ```
3. Save the file.

Valid `downloader` values are `default`, `wininet` and `do` (Delivery Optimization). See [WinGet settings](https://learn.microsoft.com/windows/package-manager/winget/settings).

## License

[MIT](LICENSE)
