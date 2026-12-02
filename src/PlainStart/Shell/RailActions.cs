using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using PlainStart.Core.Diagnostics;
using PlainStart.Core.Settings;
using PlainStart.Interop;
using PlainStart.UI;

namespace PlainStart.Shell;

/// <summary>What each icon on the left rail does.</summary>
internal static class RailActions
{
    static readonly Dictionary<string, string> KnownFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Documents"] = "shell:Personal",
        ["Downloads"] = "shell:Downloads",
        ["Music"] = "shell:My Music",
        ["Pictures"] = "shell:My Pictures",
    };

    /// <param name="hideMenu">Called before anything that leaves the menu.</param>
    public static void Run(RailItem item, FrameworkElement anchor, Action hideMenu, Action openSettings, Action openHelp)
    {
        switch (item.Kind)
        {
            case RailKind.Help:
                hideMenu();
                openHelp();
                break;
            case RailKind.KnownFolder:
                hideMenu();
                Launcher.OpenUri(item.Target is not null && KnownFolders.TryGetValue(item.Target, out var shell) ? shell : "shell:" + item.Target);
                break;
            case RailKind.Open when item.Target is not null:
                hideMenu();
                Launcher.OpenUri(item.Target);
                break;
            case RailKind.PlainStartSettings:
                hideMenu();
                openSettings();
                break;
            case RailKind.Account:
                ShowMenu(anchor, hideMenu,
                    ("Account settings", Glyphs.Account, () => Launcher.OpenUri("ms-settings:accounts")),
                    ("Lock", Glyphs.Lock, () => Native.LockWorkStation()),
                    ("Sign out", Glyphs.SignOut, () => Native.ExitWindowsEx(Native.EWX_LOGOFF, 0)));
                break;
            case RailKind.Power:
                ShowMenu(anchor, hideMenu,
                    ("Sleep", Glyphs.Sleep, () => Native.SetSuspendState(false, false, false)),
                    ("Shut down", Glyphs.Power, () => RunShutdown("/s /t 0")),
                    ("Restart", Glyphs.Restart, () => RunShutdown("/r /t 0")));
                break;
        }
    }

    static void ShowMenu(FrameworkElement anchor, Action hideMenu, params (string label, string glyph, Action action)[] items)
    {
        var menu = MenuItems.NewMenu(anchor, System.Windows.Controls.Primitives.PlacementMode.Right);
        foreach (var (label, glyph, action) in items)
        {
            var mi = MenuItems.Sub(label, glyph);
            mi.Click += (_, _) =>
            {
                hideMenu();
                try { action(); }
                catch (Exception ex) { Log.Write(ex, label); }
            };
            menu.Items.Add(mi);
        }
        menu.IsOpen = true;
    }

    static void RunShutdown(string args)
    {
        var exe = Path.Combine(Environment.SystemDirectory, "shutdown.exe");
        Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true });
    }
}
