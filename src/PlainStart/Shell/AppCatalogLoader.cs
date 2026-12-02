using PlainStart.Core.Catalog;
using PlainStart.Core.Diagnostics;

namespace PlainStart.Shell;

/// <summary>The app list plus the real install date of each app (used only on first run).</summary>
public sealed record CatalogSnapshot(AppCatalogIndex Index, IReadOnlyDictionary<string, DateTimeOffset?> RealInstallDates, DateTimeOffset LoadedAt);

public static class AppCatalogLoader
{
    /// <summary>Builds the catalog. Must run on an STA thread (use <see cref="StaWorker"/>).</summary>
    public static CatalogSnapshot Load()
    {
        var started = DateTimeOffset.Now;
        // If the AppsFolder cannot be read at all, the Start Menu shortcuts still fill the menu.
        IReadOnlyList<ShellAppItem> items;
        try { items = ShellAppsFolder.Enumerate(); }
        catch (Exception ex)
        {
            Log.Write(ex, "Reading shell:AppsFolder");
            items = [];
        }
        var shortcuts = ShortcutScanner.Scan(ShortcutScanner.ProgramsRoots());
        var apps = CatalogMerger.Merge(items, shortcuts);
        var packageDates = PackageDates.ByFamilyName();

        var dates = new Dictionary<string, DateTimeOffset?>(StringComparer.OrdinalIgnoreCase);
        foreach (var app in apps)
            dates[app.Key] = RealInstallDate(app, packageDates);

        Log.Write($"Catalog: {items.Count} AppsFolder items, {shortcuts.Count} shortcuts, {apps.Count} apps in {(DateTimeOffset.Now - started).TotalMilliseconds:F0} ms");
        return new CatalogSnapshot(new AppCatalogIndex(apps), dates, DateTimeOffset.Now);
    }

    static DateTimeOffset? RealInstallDate(AppEntry app, IReadOnlyDictionary<string, DateTimeOffset> packageDates)
    {
        if (app.IsPackaged)
        {
            var family = app.Key.Split('!')[0];
            return packageDates.TryGetValue(family, out var d) ? d : null;
        }
        try
        {
            if (app.ShortcutPath is not null && File.Exists(app.ShortcutPath))
                return new DateTimeOffset(File.GetCreationTimeUtc(app.ShortcutPath), TimeSpan.Zero);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Write(ex, $"Install date of {app.Key}");
        }
        return null;
    }
}
