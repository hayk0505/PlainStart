using System.Diagnostics;
using System.Windows;
using Microsoft.Win32;
using PlainStart.Core.Diagnostics;
using PlainStart.Core.Settings;
using PlainStart.Core.Storage;

namespace PlainStart.Shell;

/// <summary>
/// Built-in per-user install and uninstall, so one self-contained PlainStart-Setup.exe is all a
/// fresh Windows needs. No admin rights, no service, no scheduled task.
/// </summary>
internal static class Installer
{
    public static string InstallDir { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "PlainStart");

    public static string InstalledExe => Path.Combine(InstallDir, "PlainStart.exe");

    const string Title = "PlainStart setup";

    /// <summary>Copies this exe into place, sets autostart and the Installed-apps entry, starts it.</summary>
    public static int Install(bool quiet)
    {
        var source = Environment.ProcessPath ?? throw new InvalidOperationException("Unknown program path.");
        if (!quiet && MessageBox.Show(
                "Install PlainStart for this Windows user?\n\n" +
                $"• Program: {InstallDir}\n" +
                "• Starts when you sign in (you can turn this off in PlainStart settings)\n" +
                "• Listed in Settings → Apps → Installed apps, where you can uninstall it\n\n" +
                "No administrator rights, drivers or services are used. If PlainStart is already installed, " +
                "it is updated and your layout and settings are kept.",
                Title, MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK)
            return 1;

        try
        {
            StopRunningCopies();
            if (!string.Equals(Path.GetFullPath(source), Path.GetFullPath(InstalledExe), StringComparison.OrdinalIgnoreCase))
            {
                // Remove files of an older (multi-file) install, then copy the single exe.
                if (Directory.Exists(InstallDir))
                {
                    foreach (var file in Directory.GetFiles(InstallDir))
                        File.Delete(file);
                }
                Directory.CreateDirectory(InstallDir);
                File.Copy(source, InstalledExe, overwrite: true);
            }

            ImportSettingsNextTo(source);
            Autostart.Enable(InstalledExe);
            ExplorerVerb.Register(InstalledExe);
            WriteUninstallEntry();
            Log.Write($"Installed from {source}");
            Process.Start(new ProcessStartInfo(InstalledExe)
            {
                UseShellExecute = false,
                WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            })?.Dispose();

            if (!quiet)
                MessageBox.Show("PlainStart is installed and running.\n\nPress the Win key or click the Start button.",
                    Title, MessageBoxButton.OK, MessageBoxImage.Information);
            return 0;
        }
        catch (Exception ex)
        {
            Log.Write(ex, "Install");
            if (!quiet)
                MessageBox.Show($"PlainStart could not be installed:\n\n{ex.Message}", Title, MessageBoxButton.OK, MessageBoxImage.Error);
            return 2;
        }
    }

    /// <summary>Removes everything PlainStart, or Windows on its behalf, stored for this user.</summary>
    public static int Uninstall(bool quiet)
    {
        if (!quiet && MessageBox.Show(
                "Remove PlainStart, its settings and its layout?\n\nThe Win key and the Start button will open Windows' own Start menu again.",
                "Uninstall PlainStart", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK)
            return 1;

        // The data folder (and its log) is about to go; log to %TEMP% instead.
        Log.Initialize(Path.Combine(Path.GetTempPath(), "plainstart-uninstall.log"));
        try
        {
            StopRunningCopies();
            using (var hkcu = Registry.CurrentUser)
            {
                DeleteValue(hkcu, AutostartCommand.RunKey, AutostartCommand.ValueName);
                DeleteValue(hkcu, @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run", AutostartCommand.ValueName);
                DeleteTrayEntries(hkcu);
                DeleteValuesNamingPlainStart(hkcu, @"Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\MuiCache");
                DeleteValuesNamingPlainStart(hkcu, @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Compatibility Assistant\Store");
                hkcu.DeleteSubKeyTree(InstallInfo.UninstallKey, throwOnMissingSubKey: false);

            }
            ExplorerVerb.Unregister();
            if (Directory.Exists(AppPaths.DataDir))
                Directory.Delete(AppPaths.DataDir, recursive: true);
            RemoveInstallFolder();

            if (!quiet)
                MessageBox.Show("PlainStart was removed.", "Uninstall PlainStart", MessageBoxButton.OK, MessageBoxImage.Information);
            return 0;
        }
        catch (Exception ex)
        {
            Log.Write(ex, "Uninstall");
            if (!quiet)
                MessageBox.Show($"PlainStart could not be fully removed:\n\n{ex.Message}", "Uninstall PlainStart",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            return 2;
        }
    }

    /// <summary>
    /// On a PC with no PlainStart data yet (e.g. after reinstalling Windows), settings.json and
    /// layout.json kept next to PlainStart-Setup.exe are copied in. Existing data is never overwritten.
    /// </summary>
    static void ImportSettingsNextTo(string setupPath)
    {
        var folder = Path.GetDirectoryName(setupPath);
        if (folder is null || File.Exists(AppPaths.SettingsFile) || File.Exists(AppPaths.LayoutFile))
            return;
        foreach (var name in new[] { "settings.json", "layout.json" })
        {
            var from = Path.Combine(folder, name);
            if (!File.Exists(from))
                continue;
            Directory.CreateDirectory(AppPaths.DataDir);
            File.Copy(from, Path.Combine(AppPaths.DataDir, name), overwrite: false);
            Log.Write($"Imported {name} from {folder}");
        }
    }

    static void WriteUninstallEntry()
    {
        var sizeKb = (int)Math.Min(int.MaxValue, new FileInfo(InstalledExe).Length / 1024);
        var version = typeof(Installer).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";
        using var key = Registry.CurrentUser.CreateSubKey(InstallInfo.UninstallKey);
        foreach (var (name, value) in InstallInfo.UninstallValues(InstalledExe, version, sizeKb))
            key.SetValue(name, value, value is int ? RegistryValueKind.DWord : RegistryValueKind.String);
    }

    /// <summary>Asks the running PlainStart to quit; stops it after 3 seconds if it has not.</summary>
    static void StopRunningCopies()
    {
        var self = Environment.ProcessId;
        bool Others(out Process[] list)
        {
            list = Process.GetProcessesByName("PlainStart").Where(p => p.Id != self).ToArray();
            return list.Length > 0;
        }
        if (!Others(out _))
            return;
        PlainStart.SingleInstance.Signal("quit");
        var deadline = DateTime.UtcNow.AddSeconds(3);
        while (Others(out _) && DateTime.UtcNow < deadline)
            Thread.Sleep(100);
        if (Others(out var remaining))
        {
            foreach (var p in remaining)
            {
                try { p.Kill(); p.WaitForExit(2000); }
                catch (Exception ex) { Log.Write(ex, "Stopping PlainStart"); }
            }
        }
    }

    /// <summary>The running exe cannot delete itself; when uninstalling from the install folder, delete it just after exit.</summary>
    static void RemoveInstallFolder()
    {
        if (!Directory.Exists(InstallDir))
            return;
        var self = Environment.ProcessPath ?? "";
        if (!self.StartsWith(InstallDir, StringComparison.OrdinalIgnoreCase))
        {
            Directory.Delete(InstallDir, recursive: true);
            return;
        }
        var cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");
        Process.Start(new ProcessStartInfo(cmd, $"/c ping 127.0.0.1 -n 3 >nul & rd /s /q \"{InstallDir}\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            WorkingDirectory = Path.GetTempPath(),
        })?.Dispose();
    }

    static void DeleteValue(RegistryKey root, string subKey, string name)
    {
        using var key = root.OpenSubKey(subKey, writable: true);
        key?.DeleteValue(name, throwOnMissingValue: false);
    }

    static void DeleteTrayEntries(RegistryKey root)
    {
        using var tray = root.OpenSubKey(@"Control Panel\NotifyIconSettings", writable: true);
        if (tray is null)
            return;
        foreach (var id in tray.GetSubKeyNames())
        {
            string? path;
            using (var sub = tray.OpenSubKey(id))
                path = sub?.GetValue("ExecutablePath") as string;
            if (path is not null && InstallInfo.NamesPlainStartExe(path))
                tray.DeleteSubKeyTree(id, throwOnMissingSubKey: false);
        }
    }

    static void DeleteValuesNamingPlainStart(RegistryKey root, string subKey)
    {
        using var key = root.OpenSubKey(subKey, writable: true);
        if (key is null)
            return;
        foreach (var name in key.GetValueNames().Where(InstallInfo.NamesPlainStartExe))
            key.DeleteValue(name, throwOnMissingValue: false);
    }
}
