using System.Diagnostics;
using System.Runtime.InteropServices;
using PlainStart.Core.Catalog;
using PlainStart.Core.Diagnostics;
using PlainStart.Core.Storage;
using PlainStart.Interop;

namespace PlainStart.Shell;

/// <summary>
/// Starts apps through the shell, the same way Explorer would. Never throws. The public methods
/// queue the work on a dedicated thread so a slow launch (e.g. an unreachable network shortcut)
/// can never freeze the menu or delay the Win key.
/// </summary>
public static class Launcher
{
    static readonly Lazy<StaWorker> Queue = new(() => new StaWorker("PlainStart launcher"));

    public static void Launch(AppEntry app) => Enqueue(() => LaunchNow(app));
    public static void RunAsAdmin(AppEntry app) => Enqueue(() => RunAsAdminNow(app));
    public static void OpenFileLocation(AppEntry app) => Enqueue(() => OpenFileLocationNow(app));

    /// <summary>Opens a URI, shell: location or program name (ms-settings:, shell:Downloads, control.exe ...).</summary>
    public static void OpenUri(string uriOrPath) => Enqueue(() => Execute(uriOrPath, verb: null, what: uriOrPath));

    static void Enqueue(Func<bool> work) => Queue.Value.Run(work);

    /// <summary>
    /// Synchronous launch (diagnostics). Order per spec 7.4: the AppsFolder item, then the
    /// Start Menu shortcut, then the file behind a "{KnownFolderId}" path.
    /// </summary>
    public static bool LaunchNow(AppEntry app)
    {
        if (IsBuiltin(app))
            return false;
        if (Execute(LaunchTarget(app), verb: null, what: app.Key))
            return true;
        if (app.ShortcutPath is { } shortcut && !string.Equals(shortcut, LaunchTarget(app), StringComparison.OrdinalIgnoreCase)
            && File.Exists(shortcut) && Execute(shortcut, verb: null, what: app.Key))
            return true;
        return Interop.ShellApi.ResolveKnownFolderPath(app.Key) is { } file && File.Exists(file)
            && Execute(file, verb: null, what: app.Key);
    }

    static bool RunAsAdminNow(AppEntry app)
    {
        if (IsBuiltin(app) || app.IsPackaged)
            return false;
        var target = app.ShortcutPath
                     ?? (Interop.ShellApi.ResolveKnownFolderPath(app.Key) is { } file && File.Exists(file) ? file : null)
                     ?? LaunchTarget(app);
        return Execute(target, verb: "runas", what: app.Key);
    }

    static bool OpenFileLocationNow(AppEntry app)
    {
        if (app.ShortcutPath is null)
            return false;
        try
        {
            using var _ = Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{app.ShortcutPath}\"") { UseShellExecute = false });
            return true;
        }
        catch (Exception ex)
        {
            Log.Write(ex, $"Open file location of {app.Key}");
            return false;
        }
    }

    public static string LaunchTarget(AppEntry app) =>
        EnvPath.IsPathKey(app.Key)
            ? EnvPath.Expand(app.ShortcutPath ?? app.Key)
            : @"shell:AppsFolder\" + app.Key;

    static bool IsBuiltin(AppEntry app) => app.Key.StartsWith("builtin:", StringComparison.OrdinalIgnoreCase);

    static bool Execute(string file, string? verb, string what)
    {
        try
        {
            var info = new Native.SHELLEXECUTEINFO
            {
                cbSize = Marshal.SizeOf<Native.SHELLEXECUTEINFO>(),
                fMask = Native.SEE_MASK_FLAG_NO_UI | Native.SEE_MASK_NOASYNC,
                lpVerb = verb,
                lpFile = file,
                nShow = Native.SW_SHOWNORMAL,
            };
            if (Native.ShellExecuteExW(ref info))
                return true;
            var error = Marshal.GetLastWin32Error();
            // 1223 = the user cancelled the UAC prompt; not worth a log line.
            if (error != 1223)
                Log.Write($"Launch failed for {what} ({file}): Win32 error {error}");
            return false;
        }
        catch (Exception ex)
        {
            Log.Write(ex, $"Launch failed for {what}");
            return false;
        }
    }
}
