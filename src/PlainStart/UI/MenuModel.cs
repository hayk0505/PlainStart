using PlainStart.Core.Catalog;
using PlainStart.Core.Diagnostics;
using PlainStart.Core.Layout;
using PlainStart.Core.Search;
using PlainStart.Core.Storage;
using PlainStart.Core.Usage;
using PlainStart.Shell;

namespace PlainStart.UI;

/// <summary>The menu's data: installed apps, pinned groups, usage. All members are used on the UI thread.</summary>
public sealed class MenuModel
{
    readonly PathKindCache _paths = new(AppCatalogIndex.ProbeFileSystem);
    readonly SynchronizationContext? _ui = SynchronizationContext.Current;
    readonly AutoResetEvent _probeWake = new(false);

    HashSet<string> _installed = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>False for the help-picture tool's sample model: nothing is ever saved.</summary>
    readonly bool _persist = true;

    public MenuModel()
        : this(JsonStore.LoadOrDefault(AppPaths.LayoutFile, SeedLayout.Create),
               JsonStore.LoadOrDefault(AppPaths.UsageFile, () => new UsageData()))
    {
    }

    /// <summary>
    /// For the help-picture tool: sample layout, usage and apps. Nothing is read from or written to
    /// the data folder, so the user's own menu never ends up in a picture or gets changed.
    /// </summary>
    internal MenuModel(LayoutDocument layout, UsageData usage, AppCatalogIndex apps)
        : this(layout, usage)
    {
        _persist = false;
        Index = apps.WithProbe(_paths.Get);
        _installed = new HashSet<string>(apps.Apps.Select(a => a.Key), StringComparer.OrdinalIgnoreCase);
        HasCatalog = true;
    }

    MenuModel(LayoutDocument layout, UsageData usage)
    {
        Layout = layout;
        LayoutEditor.NormalizePages(Layout); // a hand-edited file may skip page numbers
        Usage = usage;
        Index = new AppCatalogIndex([], _paths.Get);
        // Pinned folders/files are checked on this thread, never while drawing: a disconnected
        // network drive can take many seconds to answer.
        _paths.Changed += () => _ui?.Post(_ => Changed?.Invoke(), null);
        new Thread(ProbeLoop) { IsBackground = true, Name = "PlainStart path checks" }.Start();
    }

    public AppCatalogIndex Index { get; private set; }
    public LayoutDocument Layout { get; private set; }
    public UsageData Usage { get; }
    public bool HasCatalog { get; private set; }

    /// <summary>Apps or layout changed; views should re-render.</summary>
    public event Action? Changed;

    /// <summary>Something is being launched; the menu should hide.</summary>
    public event Action? LaunchRequested;

    /// <summary>Handles builtin:* tiles (set by the app; see Task 10).</summary>
    public Func<AppEntry, bool>? LaunchBuiltin { get; set; }

    public void ReplaceCatalog(CatalogSnapshot snapshot)
    {
        Index = snapshot.Index.WithProbe(_paths.Get);
        _installed = new HashSet<string>(snapshot.Index.Apps.Select(a => a.Key), StringComparer.OrdinalIgnoreCase);
        HasCatalog = true;
        UsageRules.ObserveCatalog(Usage, snapshot.RealInstallDates, DateTimeOffset.Now);
        SaveUsage();
        Changed?.Invoke();
    }

    public void EditLayout(Action<LayoutDocument> edit)
    {
        edit(Layout);
        SaveLayout();
        Changed?.Invoke();
    }

    public AppEntry? Resolve(string key)
    {
        var entry = Index.Resolve(key);
        if (_paths.HasPending)
            _probeWake.Set();
        return entry;
    }

    /// <summary>Re-check pinned folders/files in the background (called when the menu opens).</summary>
    public void RefreshPinnedPaths()
    {
        _paths.InvalidateAll();
        _probeWake.Set();
    }

    void ProbeLoop()
    {
        while (true)
        {
            _probeWake.WaitOne(TimeSpan.FromSeconds(2));
            try
            {
                if (_paths.HasPending)
                    _paths.ProbePending();
            }
            catch (Exception ex)
            {
                Log.Write(ex, "Checking pinned paths");
            }
        }
    }

    /// <summary>"Pin to PlainStart" from Explorer. Returns whether it was added and the name to show.</summary>
    public (bool Added, string Name) PinPath(string path, int columnCount)
    {
        if (Core.Catalog.PinPath.Normalize(path) is not { } full)
        {
            Log.Write($"Not pinned (not an absolute path): {path}");
            return (false, path);
        }
        var key = EnvPath.Collapse(full);
        var added = LayoutEditor.PinToPinnedGroup(Layout, key, columnCount);
        if (added)
        {
            SaveLayout();
            Changed?.Invoke();
        }
        var name = Index.Resolve(key)?.DisplayName ?? full;
        Log.Write(added ? $"Pinned {full}" : $"Already pinned: {full}");
        return (added, name);
    }

    /// <summary>The + menu's Pin file… / Pin folder…: adds the paths to the end of the group.</summary>
    public void PinPaths(IEnumerable<string> paths, string groupId)
    {
        var keys = new List<string>();
        foreach (var path in paths)
        {
            if (Core.Catalog.PinPath.Normalize(path) is { } full)
                keys.Add(EnvPath.Collapse(full));
            else
                Log.Write($"Not pinned (not an absolute path): {path}");
        }
        if (keys.Count == 0)
            return;
        EditLayout(d =>
        {
            foreach (var key in keys)
                LayoutEditor.PinApp(d, key, groupId, int.MaxValue);
        });
        Log.Write($"Pinned {keys.Count} item(s) to group {groupId}");
    }

    /// <summary>
    /// The + menu's Pin website…: writes an Internet Shortcut into the data folder and pins it as a
    /// wide tile with its name (all website icons look alike). IO errors reach the caller.
    /// </summary>
    public void PinWebsite(string url, string? name, string groupId)
    {
        var path = WebsiteShortcut.Create(AppPaths.WebsitesDir, name, url);
        var key = EnvPath.Collapse(path);
        EditLayout(d =>
        {
            LayoutEditor.PinApp(d, key, groupId, int.MaxValue);
            LayoutEditor.SetTileSize(d, key, TileSize.Wide);
        });
        Log.Write($"Pinned website {url} as {path}");
    }

    public void Launch(AppEntry app)
    {
        LaunchRequested?.Invoke();
        if (app.Key.StartsWith("builtin:", StringComparison.OrdinalIgnoreCase))
        {
            LaunchBuiltin?.Invoke(app);
            return;
        }
        UsageRules.RecordLaunch(Usage, app.Key, DateTimeOffset.Now);
        SaveUsage();
        Launcher.Launch(app);
    }

    public IReadOnlyList<AppEntry> Suggested() =>
        UsageRules.Suggested(Usage, _installed, DateTimeOffset.Now).Select(Index.Resolve).OfType<AppEntry>().ToList();

    public IReadOnlyList<AppEntry> RecentlyInstalled() =>
        UsageRules.RecentlyInstalled(Usage, _installed).Select(Index.Resolve).OfType<AppEntry>().ToList();

    public IReadOnlyList<AppSection> Sections() => AlphaIndex.Build(Index.Apps);

    public IReadOnlyList<AppEntry> Search(string query)
    {
        var now = DateTimeOffset.Now;
        return AppSearch.Rank(Index.Apps, query, a => a.DisplayName,
                a => Usage.Apps.TryGetValue(a.Key, out var u) ? UsageRules.CurrentScore(u, now) : 0)
            .Take(30)
            .ToList();
    }

    public bool IsNew(AppEntry app) => UsageRules.IsNew(Usage, app.Key, DateTimeOffset.Now);

    public void SaveLayout()
    {
        if (!_persist)
            return;
        try { JsonStore.Save(AppPaths.LayoutFile, Layout); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Write(ex, "Saving layout"); }
    }

    void SaveUsage()
    {
        if (!_persist)
            return;
        try { JsonStore.Save(AppPaths.UsageFile, Usage); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Write(ex, "Saving usage"); }
    }
}
