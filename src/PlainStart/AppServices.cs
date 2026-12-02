using PlainStart.Core.Diagnostics;
using PlainStart.Core.Input;
using PlainStart.Core.Settings;
using PlainStart.Core.Storage;
using PlainStart.Hooks;
using PlainStart.Interop;
using PlainStart.Shell;
using PlainStart.UI;

namespace PlainStart;

/// <summary>Everything the app's parts share. Created once at startup.</summary>
public sealed class AppServices : IDisposable
{
    static readonly uint TaskbarCreatedMessage = Native.RegisterWindowMessageW("TaskbarCreated");

    HookThread? _hooks;
    StartButtonLocator? _locator;
    WinEventThread? _winEvents;

    public AppServices()
    {
        Settings = JsonStore.LoadOrDefault(AppPaths.SettingsFile, AppSettings.CreateDefault);
        Settings.Normalize();
        Sta = new StaWorker();
        Icons = new IconLoader(Sta);
        Model = new MenuModel();
    }

    public AppSettings Settings { get; }
    public StaWorker Sta { get; }
    public IconLoader Icons { get; }
    public MenuModel Model { get; }
    public CatalogWatcher? Catalog { get; private set; }

    /// <summary>Loads the app list now and whenever it changes; <paramref name="onLoaded"/> runs on a background thread.</summary>
    internal void StartCatalog(Action<CatalogSnapshot> onLoaded)
    {
        Catalog = new CatalogWatcher(Sta, onLoaded);
        Catalog.RefreshNow();
    }
    public WinKeyStateMachine Keys { get; } = new();
    public StartButtonClickFilter Clicks { get; } = new();

    public void SaveSettings()
    {
        try { JsonStore.Save(AppPaths.SettingsFile, Settings); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Write(ex, "Saving settings"); }
    }

    /// <summary>Starts the Win-key/Start-button hooks; <paramref name="onToggle"/> is called on the hook thread.</summary>
    internal void StartInput(Action<ToggleRequest> onToggle)
    {
        ApplyInputFlags();
        // Standing aside (Moonlight, Remote Desktop, VMs in front) only affects the Win key: a click
        // on this PC's own taskbar Start button is always meant for this PC.
        var foreground = new ForegroundTracker(() => Settings.StandAsideProcesses, standAside => Keys.StandAside = standAside);
        _hooks = new HookThread(Keys, Clicks, onToggle);
        _hooks.Start();
        var locator = new StartButtonLocator(Clicks);
        _locator = locator;
        locator.Start();
        var taskbarWatcher = new TaskbarChangeWatcher(() => locator.IsCentered, locator.OnTaskbarButtonsChanged);
        _winEvents = new WinEventThread(
            install: () => { foreground.Install(); taskbarWatcher.Install(); },
            uninstall: () => { foreground.Uninstall(); taskbarWatcher.Uninstall(); });
        _winEvents.Start();
    }

    /// <summary>Applies the Win-key / Start-button options and re-installs hooks to match.</summary>
    public void ApplyInputSettings()
    {
        ApplyInputFlags();
        RestartHooks();
    }

    public void RestartHooks()
    {
        _hooks?.Reinstall();
        _locator?.RequestRefresh();
    }

    void ApplyInputFlags()
    {
        Keys.Enabled = Settings.OpenWithWinKey;
        Clicks.Enabled = Settings.OpenWithStartButton;
    }

    /// <summary>Broadcast messages relayed by the menu window.</summary>
    internal void OnWindowMessage(int msg, IntPtr wParam, IntPtr lParam)
    {
        if ((uint)msg == TaskbarCreatedMessage)
        {
            Log.Write("Explorer restarted the taskbar");
            _locator?.OnTaskbarRecreated();
        }
        else if (msg is Native.WM_DISPLAYCHANGE or Native.WM_SETTINGCHANGE or Native.WM_DPICHANGED)
        {
            if (msg == Native.WM_SETTINGCHANGE && lParam != IntPtr.Zero
                && System.Runtime.InteropServices.Marshal.PtrToStringUni(lParam) == "Environment")
                EnvironmentRefresher.Refresh();
            _locator?.RequestRefresh();
        }
        else if ((msg == Native.WM_WTSSESSION_CHANGE && (int)wParam == Native.WTS_SESSION_UNLOCK)
                 || (msg == Native.WM_POWERBROADCAST && (int)wParam == Native.PBT_APMRESUMEAUTOMATIC))
        {
            Log.Write("Session unlocked or resumed; re-installing hooks");
            RestartHooks();
        }
    }

    public void Dispose()
    {
        _hooks?.Dispose();
        _winEvents?.Dispose();
        _locator?.Dispose();
        Catalog?.Dispose();
        Sta.Dispose();
    }
}
