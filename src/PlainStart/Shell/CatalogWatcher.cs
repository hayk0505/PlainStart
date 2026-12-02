using PlainStart.Core.Diagnostics;

namespace PlainStart.Shell;

/// <summary>
/// Reloads the app catalog in the background: at startup, when Start Menu shortcuts change, and
/// when the menu opens and the last load is older than a few minutes (Store installs don't touch
/// the shortcut folders).
/// </summary>
public sealed class CatalogWatcher : IDisposable
{
    static readonly TimeSpan DebounceDelay = TimeSpan.FromSeconds(2);

    readonly StaWorker _sta;
    readonly Action<CatalogSnapshot> _onLoaded;
    readonly List<FileSystemWatcher> _watchers = [];
    readonly Timer _debounce;
    readonly object _gate = new();
    bool _loading;
    bool _again;

    /// <param name="onLoaded">Called on a background thread with each new snapshot.</param>
    public CatalogWatcher(StaWorker sta, Action<CatalogSnapshot> onLoaded)
    {
        _sta = sta;
        _onLoaded = onLoaded;
        _debounce = new Timer(_ => RefreshNow());
        foreach (var root in ShortcutScanner.ProgramsRoots())
        {
            try
            {
                var w = new FileSystemWatcher(root)
                {
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite,
                };
                w.Created += OnChanged;
                w.Deleted += OnChanged;
                w.Renamed += OnChanged;
                w.Changed += OnChanged;
                w.EnableRaisingEvents = true;
                _watchers.Add(w);
            }
            catch (Exception ex)
            {
                Log.Write(ex, $"Watching {root}");
            }
        }
    }

    public DateTimeOffset? LastLoaded { get; private set; }

    public void RefreshIfOlderThan(TimeSpan age)
    {
        if (LastLoaded is null || DateTimeOffset.Now - LastLoaded > age)
            RefreshNow();
    }

    public void RefreshNow()
    {
        lock (_gate)
        {
            if (_loading)
            {
                _again = true;
                return;
            }
            _loading = true;
        }

        _sta.Run(AppCatalogLoader.Load).ContinueWith(t =>
        {
            if (t.IsCompletedSuccessfully)
            {
                LastLoaded = t.Result.LoadedAt;
                try { _onLoaded(t.Result); }
                catch (Exception ex) { Log.Write(ex, "Applying catalog"); }
            }
            else if (t.Exception is not null)
            {
                Log.Write(t.Exception.GetBaseException(), "Loading catalog");
            }

            bool again;
            lock (_gate)
            {
                _loading = false;
                again = _again;
                _again = false;
            }
            if (again)
                RefreshNow();
        }, TaskScheduler.Default);
    }

    void OnChanged(object sender, FileSystemEventArgs e) => _debounce.Change(DebounceDelay, Timeout.InfiniteTimeSpan);

    public void Dispose()
    {
        foreach (var w in _watchers)
            w.Dispose();
        _debounce.Dispose();
    }
}
