# How to use PlainStart

[PlainStart](../README.md) · [Install](install.md) · **How to use** · [Uninstall](install.md#uninstall) · [Build](develop.md)

The same guide is in the menu: click **?** on the rail. The numbers in each picture match the text
under it.

- [The menu at a glance](#the-menu-at-a-glance)
- [Open and close](#open-and-close)
- [Find apps](#find-apps)
- [Pin and arrange](#pin-and-arrange)
- [Groups](#groups)
- [Pages](#pages)
- [Lock, refresh and settings](#lock-refresh-and-settings)
- [Pin from File Explorer](#pin-from-file-explorer)
- [Make it yours](#make-it-yours)
- [Tray icon](#tray-icon)
- [Privacy and how it works](#privacy-and-how-it-works)
- [Known limitations](#known-limitations)

## The menu at a glance

<img src="../src/PlainStart/Help/overview.png" width="1036" alt="The menu: 1 the rail, 2 the app list, 3 pinned groups, 4 the pager">

① The rail: your folders, Windows Settings, **?** for this guide, the brush for PlainStart
settings, and Power at the bottom.

② The app list: Suggested, Recently installed, then every app from A to Z.

③ Your pinned groups. ④ The pager, shown once you have more than one page.

## Open and close

Press **Win**, click the taskbar **Start** button, or press **Ctrl+Esc**. Do it again, press
**Esc**, or click anywhere else to close it.

Win shortcuts such as **Win+E** and **Win+R** keep working, and right-clicking Start still opens
Windows' own Win+X menu.

While Remote Desktop, a virtual machine or Moonlight is in front, the Win key goes to it instead.

## Find apps

<img src="../src/PlainStart/Help/search.png" width="332" alt="Searching: 1 the search box">

Just start typing: ① the search box opens with what you type. **↑** and **↓** choose, **Enter**
opens, **Esc** clears the search.

Right-click an app for **Pin to group**, **Run as administrator**, **Open file location** and
**Uninstall**.

## Pin and arrange

<img src="../src/PlainStart/Help/tile-menu.png" width="196" alt="A tile's menu: 1 Unpin, 2 Size">

Drag an app from the list onto a group to pin it there. Drag tiles to reorder them or to move them
to another group; drop one in empty space to start a new group.

Right-click a tile: ① **Unpin** it, or ② change its **Size**: **Small** (just the icon) or
**Wide** (with its name).

## Groups

<img src="../src/PlainStart/Help/groups.png" width="344" alt="Group titles: 1 the + button, 2 the rename button, 3 the rename box">

Point at a group's name and two buttons appear at its right: ① **+** adds things, ② **≡** renames
the group.

③ While you rename it, the name is a box: type and press **Enter**; **×** clears it. Clicking the
name renames too; right-click it to delete the group, or drag it to move the whole group.

<img src="../src/PlainStart/Help/add-menu.png" width="275" alt="The + menu: 1 Group, 2 Add page, 3 the Pin items">

The **+** menu: ① **Group → Add group** puts an empty group under this one, ② **Add page** starts
a new page, and ③ the **Pin** items add a file, a folder, a website (it opens in your browser) or
any installed app to this group.

## Pages

<img src="../src/PlainStart/Help/pages.png" width="726" alt="Pages: 1 the pager, 2 dragging a tile onto a dot">

① With two or more pages, dots and arrows appear under the groups. Click them, or use the mouse
wheel.

② To move a tile or group to another page, drag it onto a dot or an arrow, wait a moment, and drop
it there.

Right-click empty space to **Delete this page**. The menu opens on the page you used last.

## Lock, refresh and settings

<img src="../src/PlainStart/Help/area-menu.png" width="257" alt="The right-click menu: 1 Lock menu, 2 Refresh icons, 3 Configure PlainStart">

Right-click empty space between the groups. ① **Lock menu** stops accidental dragging, renaming
and unpinning until you choose **Unlock menu**.

② **Refresh icons** loads every icon again; ③ **Configure PlainStart** opens the settings.

## Pin from File Explorer

<img src="../src/PlainStart/Help/explorer.png" width="596" alt="File Explorer: 1 Show more options, 2 Pin to PlainStart">

Right-click a folder, drive or file and choose ① **Show more options** (or Shift+right-click),
then ② **Pin to PlainStart**. It lands in the **Pinned** group.

## Make it yours

<img src="../src/PlainStart/Help/settings.png" width="500" alt="PlainStart settings: 1 where the menu opens, 2 tiles per row, 3 background image">

The brush icon on the rail opens PlainStart settings: ① where along the taskbar the menu opens (it
always opens next to the taskbar, on whichever screen edge that is), ② how many tiles a group row
holds, ③ a **background image** behind the whole menu.

Drag the menu's free edges to resize it; it remembers the size.

## Tray icon

<img src="../src/PlainStart/Help/tray.png" width="282" alt="The tray: 1 PlainStart's icon, 2 the ^ it may hide under, 3 its menu">

① PlainStart's icon sits near the clock (② it may be hidden under **^**). Click it to open the
menu; ③ right-click it for **Open menu**, **Settings**, **Restart hooks** and **Exit PlainStart**.

## Privacy and how it works

- **Offline:** PlainStart never connects to the network. A pinned website is an Internet Shortcut
  file that opens in your browser.
- **Your data stays in** `%LOCALAPPDATA%\PlainStart`: settings, layout, usage counts for
  Suggested, a log under 1 MB, your background picture and pinned websites.
- **No admin rights, nothing injected:** the Win key and Start-button clicks are caught with
  Windows' standard low-level keyboard and mouse hooks, which run inside PlainStart's own process.
  The Start button is found with UI Automation (read-only). Apps come from `shell:AppsFolder` and
  the Start Menu folders.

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
  its hooks every 15 seconds and after unlock or resume; tray → **Restart hooks** does it at once.
- **Start clicks right after a taskbar change:** on a centered taskbar the Start button moves when a
  window opens or closes; for the ~0.1–0.3 s until PlainStart has re-read its position, a click on
  it goes to Windows.
