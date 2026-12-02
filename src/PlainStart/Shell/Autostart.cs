using Microsoft.Win32;
using PlainStart.Core.Diagnostics;
using PlainStart.Core.Settings;

namespace PlainStart.Shell;

/// <summary>Start with Windows via the per-user Run key. No admin rights, no scheduled task, no service.</summary>
public static class Autostart
{
    public static string? CurrentCommand()
    {
        using var key = Registry.CurrentUser.OpenSubKey(AutostartCommand.RunKey);
        return key?.GetValue(AutostartCommand.ValueName) as string;
    }

    public static bool IsEnabled() => CurrentCommand() is not null;

    public static void Enable(string exePath)
    {
        using var key = Registry.CurrentUser.CreateSubKey(AutostartCommand.RunKey);
        key.SetValue(AutostartCommand.ValueName, AutostartCommand.For(exePath), RegistryValueKind.String);
        Log.Write($"Autostart enabled: {AutostartCommand.For(exePath)}");
    }

    public static void Disable()
    {
        using var key = Registry.CurrentUser.OpenSubKey(AutostartCommand.RunKey, writable: true);
        key?.DeleteValue(AutostartCommand.ValueName, throwOnMissingValue: false);
        Log.Write("Autostart disabled");
    }
}
