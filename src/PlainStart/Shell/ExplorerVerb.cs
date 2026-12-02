using System.Runtime.InteropServices;
using Microsoft.Win32;
using PlainStart.Core.Diagnostics;
using PlainStart.Core.Settings;

namespace PlainStart.Shell;

/// <summary>
/// "Pin to PlainStart" in Explorer's classic right-click menu (Show more options / Shift+right-click).
/// Registry-only, per user: Explorer runs PlainStart.exe --pin "path"; no code is loaded into Explorer.
/// </summary>
internal static class ExplorerVerb
{
    public static void Register(string exePath)
    {
        try
        {
            foreach (var keyPath in InstallInfo.PinVerbKeys)
            {
                using var key = Registry.CurrentUser.CreateSubKey(keyPath);
                foreach (var (name, value) in InstallInfo.PinVerbValues(exePath))
                    key.SetValue(name, value, RegistryValueKind.String);
                using var command = key.CreateSubKey("command");
                command.SetValue("", InstallInfo.PinVerbCommand(exePath), RegistryValueKind.String);
            }
            NotifyExplorer();
        }
        catch (Exception ex)
        {
            Log.Write(ex, "Registering Pin to PlainStart");
        }
    }

    public static void Unregister()
    {
        try
        {
            foreach (var keyPath in InstallInfo.PinVerbKeys)
            {
                Registry.CurrentUser.DeleteSubKeyTree(keyPath, throwOnMissingSubKey: false);
                // CreateSubKey may have created "...\Directory\shell" etc.; remove them again if empty.
                var parent = keyPath[..keyPath.LastIndexOf('\\')];           // ...\shell
                DeleteIfEmpty(parent);
                DeleteIfEmpty(parent[..parent.LastIndexOf('\\')]);          // ...\Directory, \Drive, \*
            }
            NotifyExplorer();
        }
        catch (Exception ex)
        {
            Log.Write(ex, "Removing Pin to PlainStart");
        }
    }

    static void DeleteIfEmpty(string keyPath)
    {
        using (var key = Registry.CurrentUser.OpenSubKey(keyPath))
        {
            if (key is null || key.SubKeyCount > 0 || key.ValueCount > 0)
                return;
        }
        Registry.CurrentUser.DeleteSubKey(keyPath, throwOnMissingSubKey: false);
    }

    /// <summary>True when the verb exists and starts <paramref name="exePath"/>.</summary>
    public static bool PointsTo(string exePath)
    {
        using var command = Registry.CurrentUser.OpenSubKey(InstallInfo.PinVerbKeys[0] + @"\command");
        return command?.GetValue("") is string value
               && string.Equals(value, InstallInfo.PinVerbCommand(exePath), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Tells Explorer that file associations changed so it rereads the menu.</summary>
    static void NotifyExplorer() => SHChangeNotify(0x08000000 /* SHCNE_ASSOCCHANGED */, 0, IntPtr.Zero, IntPtr.Zero);

    [DllImport("shell32.dll")]
    static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);
}
