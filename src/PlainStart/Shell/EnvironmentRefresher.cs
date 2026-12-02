using Microsoft.Win32;
using PlainStart.Core.Diagnostics;
using PlainStart.Core.Env;

namespace PlainStart.Shell;

/// <summary>
/// PlainStart runs for days; apps it launches inherit its environment. When Windows announces an
/// environment change (e.g. an installer added to PATH), reload it from the registry like Explorer does.
/// </summary>
internal static class EnvironmentRefresher
{
    public static void Refresh()
    {
        try
        {
            var machine = Read(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Session Manager\Environment");
            var user = Read(Registry.CurrentUser, "Environment");
            foreach (var (name, value) in EnvironmentMerger.Merge(machine, user))
                Environment.SetEnvironmentVariable(name, value);
            Log.Write("Environment refreshed");
        }
        catch (Exception ex)
        {
            Log.Write(ex, "Refreshing environment");
        }
    }

    static Dictionary<string, string> Read(RegistryKey hive, string path)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        using var key = hive.OpenSubKey(path);
        if (key is null)
            return result;
        foreach (var name in key.GetValueNames())
        {
            var raw = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames)?.ToString();
            if (raw is null)
                continue;
            result[name] = key.GetValueKind(name) == RegistryValueKind.ExpandString ? Environment.ExpandEnvironmentVariables(raw) : raw;
        }
        return result;
    }
}
