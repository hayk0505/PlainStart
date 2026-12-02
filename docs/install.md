# Install PlainStart

[PlainStart](../README.md) · **Install** · [How to use](guide.md) · [Uninstall](#uninstall) · [Build](develop.md)

## 1. Download

Download **PlainStart-Setup.exe** from the
**[latest release](https://github.com/hayk0505/PlainStart/releases/latest)**, under **Assets**.
It is one self-contained file of about 80 MB with .NET included, so there is nothing else to
install. PlainStart needs Windows 11 (x64).

## 2. Run the setup

Double-click **PlainStart-Setup.exe** in File Explorer and press **OK**. PlainStart:

- installs for your user account only, with no admin rights, into `%LOCALAPPDATA%\Programs\PlainStart`;
- starts now and every time you sign in;
- appears in **Settings → Apps → Installed apps**, where you can uninstall it.

## 3. Open it

Press the **Win** key. The first time, a pointer shows the **?** on the left of the menu: click it
for the guide with pictures. The same guide is on the [How to use](guide.md) page.

![The PlainStart menu](images/hero.png)

## If Windows warns you

PlainStart isn't code-signed, so Windows may step in when you run the setup:

- **SmartScreen** ("Windows protected your PC"): click **More info**, then **Run anyway**.
- **Smart App Control:** if it is **On**, Windows blocks PlainStart completely. Turn it off in
  **Windows Security → App & browser control → Smart App Control**, then run the setup again.
  Windows may need a reset to turn Smart App Control back on later.

Start the setup from File Explorer or the Run box, not from a terminal inside a packaged (Store)
app. Windows gives such apps a private copy of the registry and AppData, so the autostart,
"Pin to PlainStart" and Installed apps entries would never reach Windows.

## Check the download (optional)

The release notes list the file's SHA-256. In PowerShell, in the folder you downloaded it to:

```powershell
Get-FileHash .\PlainStart-Setup.exe
```

The hash it prints must match the one in the release notes.

## Update

Download the newer setup and run it. It replaces the program and keeps your layout and settings.

## Install without dialogs

```powershell
.\PlainStart-Setup.exe --quiet
```

## Take your layout to another PC

Copy `settings.json` and `layout.json` from `%LOCALAPPDATA%\PlainStart` into the same folder as
`PlainStart-Setup.exe`. On a PC without PlainStart data, the setup copies them in. A background
image isn't carried over; choose it again in PlainStart settings.

## Start over with the default layout

Exit PlainStart (right-click its tray icon → **Exit PlainStart**), delete `layout.json` from
`%LOCALAPPDATA%\PlainStart`, and start PlainStart again. A new layout has one group,
**Essentials**, holding Calculator.

## Uninstall

Go to **Settings → Apps → Installed apps → PlainStart → Uninstall**. From a copy of this
repository you can also run:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\uninstall.ps1
```

Add `-DryRun` first to see what it would remove. Uninstalling needs no admin rights and removes
exactly:

| What | Where |
|---|---|
| The running PlainStart | asked to quit, stopped after 3 s |
| Autostart | `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` value `PlainStart` |
| Startup toggle Windows may add | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run` value `PlainStart` |
| Tray icon entries Windows creates | `HKCU\Control Panel\NotifyIconSettings\<id>` whose `ExecutablePath` is a `PlainStart.exe` |
| Program-name caches | values naming `PlainStart.exe` under `HKCU\Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\MuiCache` and `HKCU\Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Compatibility Assistant\Store` |
| Installed apps entry | `HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\PlainStart` |
| "Pin to PlainStart" menu entry | `HKCU\Software\Classes\Directory\shell\PlainStart.Pin`, `HKCU\Software\Classes\Drive\shell\PlainStart.Pin`, `HKCU\Software\Classes\*\shell\PlainStart.Pin` (and their `shell` parent keys if left empty) |
| Program | `%LOCALAPPDATA%\Programs\PlainStart` |
| Settings, layout, usage, log, background image, pinned websites | `%LOCALAPPDATA%\PlainStart` |

PlainStart creates nothing else. After uninstalling, the Win key and the Start button go straight
back to Windows' own Start menu.
