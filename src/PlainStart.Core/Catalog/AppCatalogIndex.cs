using PlainStart.Core.Storage;

namespace PlainStart.Core.Catalog;

/// <summary>Looks up the installed app, or the pinned folder/file, behind a tile key.</summary>
public sealed class AppCatalogIndex
{
    public const string WindowsStartKey = "builtin:windows-start";

    /// <summary>"Windows Start menu" tile: opens Windows' own Start menu. Resolvable, never listed.</summary>
    public static readonly AppEntry WindowsStart = new(WindowsStartKey, "Windows Start menu", null, null, null, false);

    readonly Dictionary<string, AppEntry> _byKey = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, AppEntry> _byShortcut = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, AppEntry> _byAumid = new(StringComparer.OrdinalIgnoreCase);
    readonly Func<string, PathKind> _probe;

    /// <param name="probe">Checks a pinned path; defaults to the file system.</param>
    public AppCatalogIndex(IReadOnlyList<AppEntry> apps, Func<string, PathKind>? probe = null)
    {
        Apps = apps;
        _probe = probe ?? ProbeFileSystem;
        foreach (var app in apps)
        {
            _byKey.TryAdd(app.Key, app);
            if (app.ShortcutPath is not null)
                _byShortcut.TryAdd(app.ShortcutPath, app);
            if (app.Aumid is not null)
                _byAumid.TryAdd(app.Aumid, app);
        }
    }

    /// <summary>The same apps, resolving pinned paths through <paramref name="probe"/> (e.g. a <see cref="PathKindCache"/>).</summary>
    public AppCatalogIndex WithProbe(Func<string, PathKind> probe) => new(Apps, probe);

    public IReadOnlyList<AppEntry> Apps { get; }

    public AppEntry? Resolve(string key)
    {
        if (string.Equals(key, WindowsStartKey, StringComparison.OrdinalIgnoreCase))
            return WindowsStart;
        if (_byKey.TryGetValue(key, out var app))
            return FromCatalog(app, key);
        if (EnvPath.IsPathKey(key))
        {
            var expanded = EnvPath.Expand(key);
            if (_byShortcut.TryGetValue(expanded, out app))
                return app;
            if (_byKey.TryGetValue(EnvPath.Collapse(expanded), out app))
                return FromCatalog(app, key);
        }
        if (_byAumid.TryGetValue(key, out app))
            return app;
        return EnvPath.IsPathKey(key) ? ResolvePinnedPath(key) : null;
    }

    static readonly HashSet<string> ProgramExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".exe", ".com", ".bat", ".cmd", ".msc", ".cpl", ".scr", ".lnk", ".url", ".appref-ms" };

    /// <summary>True for programs and shortcuts (.exe, .lnk, ...), false for folders and documents.</summary>
    public static bool IsProgramPath(string path) => ProgramExtensions.Contains(Path.GetExtension(path));

    /// <summary>
    /// Windows' own "Pin to Start" on a folder or document puts a shortcut in Start Menu\Programs, and
    /// AppsFolder then lists the folder/document itself, keyed by its path. Such entries resolve like a
    /// folder or file pinned from Explorer (named wide tile); programs stay apps.
    /// </summary>
    AppEntry? FromCatalog(AppEntry app, string key)
    {
        var path = EnvPath.Expand(app.Key);
        var isFileSystemItem = EnvPath.IsPathKey(app.Key) && Path.IsPathFullyQualified(path)
                               && !IsProgramPath(path);
        return isFileSystemItem ? ResolvePinnedPath(key) : app;
    }

    /// <summary>A folder or file pinned from Explorer; null while it does not exist (tile hidden, kept).</summary>
    AppEntry? ResolvePinnedPath(string key)
    {
        var path = EnvPath.Expand(key);
        // The menu passes a PathKindCache here, so this never blocks on a slow (network) drive.
        var kind = _probe(path);
        return kind switch
        {
            PathKind.Folder => new AppEntry(key, FolderName(path), null, path, null, false, AppEntryKind.Folder),
            PathKind.File => new AppEntry(key, FileName(path), null, path, null, false, AppEntryKind.File),
            _ => null,
        };
    }

    static string FolderName(string path)
    {
        var trimmed = path.TrimEnd('\\');
        var name = Path.GetFileName(trimmed);
        return string.IsNullOrEmpty(name) ? trimmed : name; // "D:\" → "D:"
    }

    static string FileName(string path)
    {
        var ext = Path.GetExtension(path);
        return ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase) || ext.Equals(".url", StringComparison.OrdinalIgnoreCase)
            ? Path.GetFileNameWithoutExtension(path)
            : Path.GetFileName(path);
    }

    /// <summary>Real file-system check; may block on network paths. Use from a background thread.</summary>
    public static PathKind ProbeFileSystem(string path)
    {
        try
        {
            if (!Path.IsPathRooted(path))
                return PathKind.Missing;
            if (Directory.Exists(path))
                return PathKind.Folder;
            return File.Exists(path) ? PathKind.File : PathKind.Missing;
        }
        catch (Exception)
        {
            return PathKind.Missing;
        }
    }
}
