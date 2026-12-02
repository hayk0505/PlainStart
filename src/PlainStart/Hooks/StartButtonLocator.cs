using System.Windows.Automation;
using Microsoft.Win32;
using PlainStart.Core.Diagnostics;
using PlainStart.Core.Input;

namespace PlainStart.Hooks;

/// <summary>
/// Finds the taskbar Start button(s) with UI Automation — a read-only, out-of-process query of
/// Explorer's accessibility tree — and keeps the click filter's rectangles current.
/// </summary>
internal sealed class StartButtonLocator : IDisposable
{
    static readonly TimeSpan SafetyInterval = TimeSpan.FromSeconds(10);
    static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(2);
    static readonly TimeSpan Debounce = TimeSpan.FromMilliseconds(50);

    readonly StartButtonClickFilter _filter;
    readonly AutoResetEvent _wake = new(false);
    readonly Thread _thread;
    volatile bool _disposed;
    DateTime _nextRefresh = DateTime.MinValue;
    readonly List<(AutomationElement element, StructureChangedEventHandler handler)> _structureHandlers = [];
    bool _subscribedCentered;
    volatile bool _forceResubscribe;
    volatile bool _isCentered = true;
    string _lastSummary = "";
    long _loggedStalePasses;

    public StartButtonLocator(StartButtonClickFilter filter)
    {
        _filter = filter;
        // UIA clients should not run on an STA thread that also pumps UI; use a dedicated MTA thread.
        _thread = new Thread(Loop) { IsBackground = true, Name = "PlainStart Start-button locator" };
        _thread.SetApartmentState(ApartmentState.MTA);
    }

    public void Start() => _thread.Start();

    /// <summary>Whether the taskbar is centered (its Start button then moves as buttons come and go).</summary>
    public bool IsCentered => _isCentered;

    /// <summary>A window with a taskbar button appeared or disappeared on a centered taskbar.</summary>
    public void OnTaskbarButtonsChanged()
    {
        _filter.MarkStale();
        RequestRefresh();
    }

    /// <summary>Explorer recreated the taskbar: old positions and UIA subscriptions are invalid.</summary>
    public void OnTaskbarRecreated()
    {
        _filter.MarkStale();
        _forceResubscribe = true;
        RequestRefresh();
    }

    /// <summary>Asks for a refresh soon (debounced).</summary>
    public void RequestRefresh()
    {
        // Never postpone a refresh that is already due: constant events must not starve it.
        _nextRefresh = RefreshSchedule.Request(DateTime.UtcNow, _nextRefresh, Debounce);
        _wake.Set();
    }

    void Loop()
    {
        _nextRefresh = DateTime.UtcNow;
        while (!_disposed)
        {
            var wait = _nextRefresh - DateTime.UtcNow;
            if (wait > TimeSpan.Zero)
            {
                _wake.WaitOne(wait > SafetyInterval ? SafetyInterval : wait);
                if (_disposed)
                    break;
                if (DateTime.UtcNow < _nextRefresh)
                    continue;
            }
            // Requests made while refreshing (taskbar changed mid-query) must survive.
            _nextRefresh = DateTime.MaxValue;
            var ok = Refresh();
            var planned = DateTime.UtcNow + (ok ? SafetyInterval : RetryDelay);
            if (_nextRefresh > planned)
                _nextRefresh = planned;
            LogStalePasses();
        }
        Unsubscribe();
    }

    /// <summary>Returns false when no Start button was found (Explorer starting up), so we retry sooner.</summary>
    bool Refresh()
    {
        var generation = _filter.BeginRefresh();
        var timer = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            // Find the taskbar windows with plain Win32 (instant) and ask UI Automation only about
            // them. Asking the UIA root for "all top-level windows of class X" queries every app's
            // window and can stall for tens of seconds behind one busy window, e.g. Windows' own
            // Start menu while it is open.
            var rects = new List<ScreenRect>();
            var taskbarElements = new List<AutomationElement>();
            foreach (var hwnd in TaskbarWindows())
            {
                AutomationElement taskbar;
                try { taskbar = AutomationElement.FromHandle(hwnd); }
                catch (ElementNotAvailableException) { continue; }
                taskbarElements.Add(taskbar);
                var button = taskbar.FindFirst(TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.AutomationIdProperty, "StartButton"));
                if (button is null)
                    continue;
                var r = button.Current.BoundingRectangle;
                if (r.IsEmpty || r.Width < 1 || r.Height < 1)
                    continue;
                rects.Add(new ScreenRect((int)Math.Round(r.Left), (int)Math.Round(r.Top), (int)Math.Round(r.Right), (int)Math.Round(r.Bottom)));
            }

            _filter.SetButtons(rects, generation);
            if (_filter.IsStale)
                RequestRefresh(); // the taskbar changed while we were looking
            var summary = string.Join("; ", rects.Select(r => $"{r.Left},{r.Top}-{r.Right},{r.Bottom}"));
            if (summary != _lastSummary)
            {
                Log.Write($"Start buttons: {rects.Count} [{summary}]");
                _lastSummary = summary;
            }

            UpdateSubscriptions(taskbarElements);
            if (timer.ElapsedMilliseconds > 500)
                Log.Write($"Finding the Start button took {timer.ElapsedMilliseconds} ms");
            return rects.Count > 0;
        }
        catch (Exception ex)
        {
            // Explorer restarting, UIA timeouts, ...: let clicks go to Windows until we know again.
            _filter.SetButtons([]);
            Log.Write(ex, "Finding the Start button");
            Unsubscribe();
            return false;
        }
    }

    /// <summary>On a centered taskbar the Start button moves as taskbar buttons come and go.</summary>
    void UpdateSubscriptions(List<AutomationElement> taskbars)
    {
        var centered = IsTaskbarCentered();
        _isCentered = centered;
        if (_forceResubscribe)
        {
            _forceResubscribe = false;
            Unsubscribe();
        }
        else if (centered == _subscribedCentered && (!centered || _structureHandlers.Count == taskbars.Count))
        {
            return;
        }
        Unsubscribe();
        _subscribedCentered = centered;
        if (!centered)
            return;
        foreach (var taskbar in taskbars)
        {
            StructureChangedEventHandler handler = (_, _) =>
            {
                RequestRefresh();
            };
            Automation.AddStructureChangedEventHandler(taskbar, TreeScope.Subtree, handler);
            _structureHandlers.Add((taskbar, handler));
        }
    }

    void Unsubscribe()
    {
        foreach (var (element, handler) in _structureHandlers)
        {
            try { Automation.RemoveStructureChangedEventHandler(element, handler); }
            catch (Exception ex) { Log.Write(ex, "Removing UIA handler"); }
        }
        _structureHandlers.Clear();
        _subscribedCentered = false;
    }

    void LogStalePasses()
    {
        var n = _filter.StalePasses;
        if (n == _loggedStalePasses)
            return;
        Log.Write($"Start clicks given to Windows while the button position was being refreshed: {n - _loggedStalePasses} (total {n})");
        _loggedStalePasses = n;
    }

    /// <summary>The primary taskbar and any secondary-monitor taskbars.</summary>
    static List<IntPtr> TaskbarWindows()
    {
        var result = new List<IntPtr>();
        var primary = FindWindowW("Shell_TrayWnd", null);
        if (primary != IntPtr.Zero)
            result.Add(primary);
        var secondary = IntPtr.Zero;
        while ((secondary = FindWindowExW(IntPtr.Zero, secondary, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
            result.Add(secondary);
        return result;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    static extern IntPtr FindWindowW(string? className, string? windowName);

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    static extern IntPtr FindWindowExW(IntPtr parent, IntPtr childAfter, string? className, string? windowName);

    static bool IsTaskbarCentered()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced");
        return key?.GetValue("TaskbarAl") is not int value || value != 0;
    }

    public void Dispose()
    {
        _disposed = true;
        _wake.Set();
    }
}
