using System.Windows;
using System.Windows.Threading;
using PlainStart.Core.Diagnostics;
using PlainStart.Core.Input;
using PlainStart.Core.Storage;
using PlainStart.Interop;
using PlainStart.UI;

namespace PlainStart;

/// <summary>
/// Command line: (none) start and open the menu, or toggle the running instance;
/// <c>--background</c> start hidden (autostart); <c>--toggle</c>; <c>--quit</c>;
/// diagnostics <c>--dump-catalog &lt;file&gt;</c> and <c>--launch &lt;key&gt;</c>.
/// </summary>
public partial class App : Application
{
    AppServices? _services;
    MenuWindow? _menu;
    TrayIcon? _tray;
    SettingsWindow? _settingsWindow;
    HelpWindow? _helpWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Log.Initialize(AppPaths.LogFile);
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) => Log.Write(args.ExceptionObject as Exception ?? new Exception("Unknown"), "Unhandled");
        TaskScheduler.UnobservedTaskException += (_, args) => { Log.Write(args.Exception, "Unobserved task"); args.SetObserved(); };

        if (Diagnostics.TryRun(e.Args))
        {
            Shutdown();
            return;
        }

        // Built-in setup: PlainStart-Setup.exe (or --install) installs itself; --uninstall removes it.
        var quiet = e.Args.Any(a => string.Equals(a, "--quiet", StringComparison.OrdinalIgnoreCase));
        if (e.Args.Any(a => string.Equals(a, "--uninstall", StringComparison.OrdinalIgnoreCase)))
        {
            Shutdown(Shell.Installer.Uninstall(quiet));
            return;
        }
        if (e.Args.Any(a => string.Equals(a, "--install", StringComparison.OrdinalIgnoreCase))
            || Core.Settings.InstallInfo.IsSetupExe(Environment.ProcessPath))
        {
            Shutdown(Shell.Installer.Install(quiet));
            return;
        }

        // "Pin to PlainStart" from Explorer: hand the path to the running PlainStart, or start and pin it.
        string? pinPath = null;
        var pinAt = Array.FindIndex(e.Args, a => string.Equals(a, "--pin", StringComparison.OrdinalIgnoreCase));
        if (pinAt >= 0 && pinAt + 1 < e.Args.Length)
        {
            pinPath = Core.Catalog.PinPath.Normalize(e.Args[pinAt + 1]);
            if (pinPath is null)
            {
                Log.Write($"Ignored --pin {e.Args[pinAt + 1]} (not an absolute path)");
                Shutdown();
                return;
            }
            if (!SingleInstance.TryAcquire())
            {
                if (!SingleInstance.SendPin(pinPath))
                    Log.Write($"Could not hand {pinPath} to the running PlainStart");
                Shutdown();
                return;
            }
        }

        var command = e.Args.FirstOrDefault()?.ToLowerInvariant();
        if (command == "--quit")
        {
            AllowSetForegroundWindow(-1);
            SingleInstance.Signal("quit");
            Shutdown();
            return;
        }

        if (pinPath is null && !SingleInstance.TryAcquire())
        {
            AllowSetForegroundWindow(-1); // ASFW_ANY: let the running instance take focus
            SingleInstance.Signal("toggle");
            Shutdown();
            return;
        }

        // Explorer and setup start us in some folder (a USB stick, the folder being pinned...);
        // holding it as the working folder would block deleting or ejecting it.
        Environment.CurrentDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Log.Write($"PlainStart starting ({string.Join(' ', e.Args)})");
        _services = new AppServices();
        SyncExplorerVerb(_services.Settings);
        _menu = new MenuWindow(_services);
        _menu.CreateHidden();
        _menu.WindowMessage += _services.OnWindowMessage;
        var menu = _menu;
        var model = _services.Model;
        menu.InitializeContent(model, _services.Icons);
        menu.MenuShown += () =>
        {
            _services.Catalog?.RefreshIfOlderThan(TimeSpan.FromMinutes(5));
            model.RefreshPinnedPaths();
        };
        _services.StartCatalog(snapshot => menu.Dispatcher.BeginInvoke(() => model.ReplaceCatalog(snapshot)));
        _services.StartInput(request => menu.Dispatcher.BeginInvoke(() => menu.Toggle(request)));

        // "Windows Start menu" tile: let one Win tap through to Windows, after the menu has hidden.
        model.LaunchBuiltin = app =>
        {
            if (!string.Equals(app.Key, Core.Catalog.AppCatalogIndex.WindowsStartKey, StringComparison.OrdinalIgnoreCase))
                return false;
            menu.Dispatcher.BeginInvoke(Hooks.KeyInjector.SendWinTap, DispatcherPriority.Background);
            return true;
        };

        menu.OpenSettings = ShowSettings;
        menu.OpenHelp = ShowHelp;
        menu.PinRequested += PinAndNotify;
        _tray = new TrayIcon(
            openMenu: () => menu.ShowMenu(new ToggleRequest(ToggleSource.Tray, null)),
            openSettings: ShowSettings,
            restartHooks: _services.RestartHooks,
            exit: Quit);

        if (pinPath is not null)
        {
            var first = pinPath;
            Dispatcher.BeginInvoke(() => PinAndNotify(first), DispatcherPriority.ApplicationIdle);
        }
        else if (command != "--background")
            Dispatcher.BeginInvoke(() => _menu.ShowMenu(new ToggleRequest(ToggleSource.Command, null)), DispatcherPriority.ApplicationIdle);
    }

    void PinAndNotify(string path)
    {
        if (_services is null || _menu is null)
            return;
        try
        {
            var (added, name) = _services.Model.PinPath(path, Math.Max(1, _menu.GroupColumnCount));
            _tray?.Notify(added ? $"Pinned {name}" : $"{name} is already pinned");
        }
        catch (Exception ex)
        {
            Log.Write(ex, $"Pinning {path}");
        }
    }

    /// <summary>The one way PlainStart exits on purpose.</summary>
    public static void Quit()
    {
        if (Current is App app)
        {
            app._menu?.PrepareToQuit();
            app.Shutdown();
        }
    }

    /// <summary>The installed copy keeps "Pin to PlainStart" pointing at itself; dev builds leave it alone.</summary>
    static void SyncExplorerVerb(Core.Settings.AppSettings settings)
    {
        var self = Environment.ProcessPath;
        if (self is null || !self.StartsWith(Shell.Installer.InstallDir, StringComparison.OrdinalIgnoreCase))
            return;
        if (!settings.ShowPinInExplorer)
            Shell.ExplorerVerb.Unregister();
        else if (!Shell.ExplorerVerb.PointsTo(self))
            Shell.ExplorerVerb.Register(self);
    }

    void ShowSettings()
    {
        if (_services is null || _menu is null)
            return;
        if (_settingsWindow is { IsLoaded: true })
        {
            _settingsWindow.Activate();
            return;
        }
        var menu = _menu;
        _settingsWindow = new SettingsWindow(_services, menu.RenderContent, menu.ApplyBackground);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    /// <summary>The "How to use PlainStart" page; one window, brought forward if it is already open.</summary>
    void ShowHelp()
    {
        if (_helpWindow is { IsLoaded: true })
        {
            _helpWindow.Activate();
            return;
        }
        _helpWindow = new HelpWindow();
        _helpWindow.Closed += (_, _) => _helpWindow = null;
        _helpWindow.Show();
        _helpWindow.Activate();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        if (_services is not null)
            Log.Write("PlainStart exiting");
        _services?.Dispose();
        base.OnExit(e);
    }

    void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Write(e.Exception, "UI thread");
        e.Handled = true;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool AllowSetForegroundWindow(int dwProcessId);
}
