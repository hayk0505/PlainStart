# PlainStart

A plain, fast Start menu for Windows 11, in the classic "Windows 10 style": a rail of shortcuts, your
apps from A to Z, and pinned tiles in named groups. It is one normal program that runs as you: no
driver, no service, no admin rights, nothing loaded into Explorer, and no network access.

![PlainStart: ① the rail, ② the app list, ③ pinned groups, ④ pages](src/PlainStart/Help/overview.png)

## Features

- **Opens like Start:** the **Win** key, the taskbar **Start** button or **Ctrl+Esc**. Win shortcuts
  (Win+E, Win+R, Win+Shift+S…) keep working, and right-clicking Start still opens the Win+X menu.
- **Next to the taskbar, wherever it is:** bottom, top, left or right, on every monitor; at the left,
  center or right along it. It also follows a taskbar moved by a tool such as Windhawk.
- **Rail:** account, Documents, Downloads, Music, Pictures, File Explorer, Control Panel, Settings,
  **How to use PlainStart**, PlainStart settings and Power.
- **App list:** Suggested, Recently installed and every app from A to Z, with Start-menu folders.
  Start typing to search.
- **Pinned groups:** drag apps in, reorder tiles, small or wide (named) tiles, rename groups.
  Point at a group's title for **+** (Add group, Add page, Pin file…, Pin folder…, Pin website…,
  Pin installed application…) and **≡** (rename).
- **Pages** of groups, with dots and arrows (or the mouse wheel); drag onto them to move things
  between pages.
- **Pin to PlainStart** from File Explorer's classic menu (folders, drives and files).
- **Lock menu** against accidental changes, **Refresh icons**, a **background image** behind the
  whole menu, and a tray icon.
- **How to use PlainStart:** a one-page guide with pictures; the **?** on the rail points to it the
  first time you open the menu.

A new install starts with one group, **Essentials**, holding Calculator.

## Requirements

- Windows 11, x64.
- To build it yourself: the [.NET 10 SDK](https://dotnet.microsoft.com/download) (`winget install Microsoft.DotNet.SDK.10`).

## Install

**[Download PlainStart-Setup.exe](https://github.com/hayk0505/PlainStart/releases/latest)** from the
latest release. It is one self-contained file (about 80 MB, .NET included): double-click it in File
Explorer and press OK. PlainStart is installed for your user account, starts when you sign in, and
appears in **Settings → Apps → Installed apps** (uninstall it there). Running a newer setup later
updates PlainStart and keeps your layout and settings.

- **Windows may warn you,** because PlainStart isn't code-signed. SmartScreen ("Windows protected
  your PC"): click **More info → Run anyway**. Smart App Control: see below.
- **Or build the setup yourself** from this repository (it lands in `dist\PlainStart-Setup.exe`):
  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\build-setup.ps1
  ```
- `PlainStart-Setup.exe --quiet` installs without dialogs.
- **Keep your layout on another PC:** copy `settings.json` and `layout.json` from
  `%LOCALAPPDATA%\PlainStart` into the same folder as `PlainStart-Setup.exe`; on a PC without
  PlainStart data, setup copies them in. A background image isn't carried over; choose it again.
- **Start the setup from File Explorer** (or the Run box), not from a terminal inside a packaged
  (Store) app: Windows gives such apps a private copy of the registry and AppData, so the autostart,
  "Pin to PlainStart" and Installed apps entries would never reach Windows.
- **Smart App Control:** PlainStart isn't code-signed. If Smart App Control is **On**, Windows blocks
  it; turn Smart App Control off (Windows Security → App & browser control → Smart App Control) and
  run the setup again. Windows may need a reset to turn it back on later.

## Using it

Open the menu and click **?** on the rail for the full guide with pictures. In short:

- **Type** to search; **↑/↓** choose, **Enter** opens, **Esc** clears.
- **Drag** an app from the list onto a group to pin it; drag tiles to reorder or move them; drop in
  empty space for a new group; drag a group's title to move the group.
- **Right-click** a tile for Unpin and Size; an app in the list for Pin to group, Run as
  administrator, Open file location and Uninstall; empty space for Delete this page, Lock menu,
  Refresh icons and Configure PlainStart.
- **Resize** the menu from its free edges; it remembers the size.
- **PlainStart settings** (the brush on the rail): start with Windows, Win key and Start button,
  "Pin to PlainStart" in Explorer, where along the taskbar the menu opens, tiles per group row,
  background image.
- **Tray icon:** click to open the menu; right-click for Open menu, Settings, Restart hooks and Exit.
- **The Windows Start menu** tile (Windows logo) opens Windows' own Start menu.
- To start over with the default layout: exit PlainStart, delete `layout.json` from
  `%LOCALAPPDATA%\PlainStart`, and start it again.

## Privacy and how it works

- **Offline:** PlainStart never connects to the network. A pinned website is an Internet Shortcut
  file that opens in your browser.
- **Your data stays in** `%LOCALAPPDATA%\PlainStart` (settings, layout, usage counts for Suggested,
  a log under 1 MB, your background picture and pinned websites).
- **No admin rights, nothing injected:** the Win key and Start-button clicks are caught with
  Windows' standard low-level keyboard and mouse hooks, which run inside PlainStart's own process;
  the Start button is found with UI Automation (read-only). Apps come from `shell:AppsFolder` and
  the Start Menu folders.

## Build from source

```powershell
dotnet build
```
```powershell
dotnet test
```
```powershell
dotnet run --project src\PlainStart
```

To install a build from source (into `%LOCALAPPDATA%\Programs\PlainStart`, starting at sign-in; add
`-NoAutostart` to skip that):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\install.ps1
```

The pictures in the help page (`src\PlainStart\Help\*.png`) are drawn from PlainStart's own controls
with sample apps by `tools\PlainStart.HelpPictures`. After changing how the menu looks, redraw them
(a few menus flash on screen while it runs; it never reads or changes your own layout):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\make-help-pictures.ps1
```

Switches for `PlainStart.exe`:

| Switch | What it does |
|---|---|
| *(none)* | Start (and open the menu), or toggle the menu if PlainStart is already running |
| `--background` | Start without opening the menu (used at sign-in) |
| `--toggle` | Open/close the running PlainStart's menu |
| `--quit` | Ask the running PlainStart to exit |
| `--pin <path>` | Pin a folder or file (what "Pin to PlainStart" in Explorer runs) |
| `--uninstall [--quiet]` | Remove PlainStart (the same as Installed apps → Uninstall) |
| `--dump-catalog <file>` | Write every app found, and how the pinned tiles resolve, to a text file |
| `--launch <key>` | Launch one app by its key (AUMID or shortcut path) |

## Uninstall

**Settings → Apps → Installed apps → PlainStart → Uninstall**, or from a source folder:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\uninstall.ps1
```

Add `-DryRun` first to see what it would remove. It needs no admin rights and removes exactly:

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

PlainStart creates nothing else. After uninstalling, the Win key and Start button go straight back
to Windows' own Start menu.

## Known limitations

- **Admin windows:** while an elevated window (Task Manager, an admin terminal) has focus, Windows
  doesn't pass its input to PlainStart, so Win opens Windows' own menu.
- **Start button look:** the button keeps Windows' look; it doesn't appear pressed while PlainStart
  is open, and its icon can't be changed without patching Explorer.
- **Auto-hide taskbar:** the menu uses the area Windows keeps free, so it can overlap a taskbar that
  slides in.
- **Remote sessions and VMs:** while Moonlight, Remote Desktop, Parsec, Hyper-V, VMware or
  VirtualBox is in front, PlainStart stands aside so the Win key goes to that app (clicking this
  PC's own Start button still opens PlainStart). The list is `standAsideProcesses` in
  `%LOCALAPPDATA%\PlainStart\settings.json`.
- **Hooks:** Windows can silently drop a low-level hook if a program stalls. PlainStart re-installs
  its hooks every 15 seconds and after unlock/resume; tray → **Restart hooks** does it at once.
- **Start clicks right after a taskbar change:** on a centered taskbar the Start button moves when a
  window opens or closes; for the ~0.1–0.3 s until PlainStart has re-read its position, a click on it
  goes to Windows.

## Project layout

```
src/PlainStart.Core/      logic that is unit-tested: layout, pages, placement, Win-key rules, search, usage, catalog
src/PlainStart/           the Windows app: hooks, shell catalog, icons, menu window, tray, settings, help page
src/PlainStart/Help/      the help page's pictures (generated)
tests/PlainStart.Tests/   xUnit tests for PlainStart.Core
tools/PlainStart.HelpPictures/  draws the help pictures from the real controls
scripts/                  build-setup, install, uninstall, make-help-pictures
docs/icon/                the app icon's 1024 px master
```

## License

[MIT](LICENSE).
