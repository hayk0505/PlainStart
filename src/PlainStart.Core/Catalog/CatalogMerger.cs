using PlainStart.Core.Storage;

namespace PlainStart.Core.Catalog;

/// <summary>A child of shell:AppsFolder.</summary>
/// <param name="TargetPath">File path behind a "{KnownFolderId}\file.exe" parsing name, when it could be resolved.</param>
public sealed record ShellAppItem(string ParsingName, string DisplayName, string? TargetPath = null);

/// <summary>A .lnk/.url file found under one of the Start Menu "Programs" folders.</summary>
/// <param name="RelativeFolder">Folder relative to the Programs root ("" for top level, e.g. @"Contoso\Utilities").</param>
public sealed record ShortcutInfo(string Path, string RelativeFolder, string DisplayName, string? Aumid, string? TargetPath);

/// <summary>
/// Joins the AppsFolder (what is installed) with the Start Menu shortcuts (how it is organised
/// into folders) into the menu's app list.
/// </summary>
public static class CatalogMerger
{
    static readonly HashSet<string> DocumentExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".txt", ".pdf", ".htm", ".html", ".chm", ".rtf", ".md", ".url", ".doc", ".docx" };

    static readonly StringComparer Cmp = StringComparer.OrdinalIgnoreCase;

    public static IReadOnlyList<AppEntry> Merge(IReadOnlyList<ShellAppItem> appsFolder, IReadOnlyList<ShortcutInfo> shortcuts)
    {
        var items = appsFolder
            .Where(i => !IsExcludedItem(i))
            .DistinctBy(i => i.ParsingName, Cmp)
            .ToList();
        var candidates = shortcuts.Where(s => !IsExcludedShortcut(s)).ToList();

        var matchedShortcut = new Dictionary<ShellAppItem, ShortcutInfo>();
        var unmatched = new List<ShortcutInfo>(candidates);

        // Strongest evidence first so a weak name match never steals a shortcut.
        MatchPass(unmatched, items, matchedShortcut, (s, i) => s.Aumid is not null && Cmp.Equals(s.Aumid, i.ParsingName));
        MatchPass(unmatched, items, matchedShortcut, (s, i) => s.TargetPath is not null
            && (Cmp.Equals(s.TargetPath, i.ParsingName) || (i.TargetPath is not null && Cmp.Equals(s.TargetPath, i.TargetPath))));
        MatchPass(unmatched, items, matchedShortcut, (s, i) => Cmp.Equals(s.DisplayName, i.DisplayName));

        var entries = new List<AppEntry>();
        foreach (var item in items)
        {
            var packaged = IsPackagedName(item.ParsingName);
            matchedShortcut.TryGetValue(item, out var sc);
            var aumid = sc?.Aumid ?? (EnvPath.IsPathKey(item.ParsingName) ? null : item.ParsingName);
            entries.Add(new AppEntry(item.ParsingName, item.DisplayName, TopFolder(sc?.RelativeFolder), sc?.Path, aumid, packaged));
        }
        foreach (var sc in unmatched)
            entries.Add(new AppEntry(EnvPath.Collapse(sc.Path), sc.DisplayName, TopFolder(sc.RelativeFolder), sc.Path, sc.Aumid, false));

        var folderSizes = entries
            .Where(e => e.Folder is not null)
            .GroupBy(e => e.Folder!, Cmp)
            .ToDictionary(g => g.Key, g => g.Count(), Cmp);

        return entries
            .Select(e => e.Folder is not null && folderSizes[e.Folder] < 2 ? e with { Folder = null } : e)
            .DistinctBy(e => e.Key, Cmp)
            .ToList();
    }

    static void MatchPass(List<ShortcutInfo> unmatched, List<ShellAppItem> items,
                          Dictionary<ShellAppItem, ShortcutInfo> matched, Func<ShortcutInfo, ShellAppItem, bool> isMatch)
    {
        foreach (var sc in unmatched.ToList())
        {
            // Prefer an item that has no shortcut yet; otherwise the shortcut is a duplicate and is absorbed.
            var item = items.FirstOrDefault(it => !matched.ContainsKey(it) && isMatch(sc, it))
                       ?? items.FirstOrDefault(it => isMatch(sc, it));
            if (item is null)
                continue;
            matched.TryAdd(item, sc);
            unmatched.Remove(sc);
        }
    }

    public static bool IsPackagedName(string parsingName) => parsingName.Contains('!') && !parsingName.Contains('\\');

    static bool IsExcludedItem(ShellAppItem i) =>
        i.ParsingName.StartsWith("http:", StringComparison.OrdinalIgnoreCase)
        || i.ParsingName.StartsWith("https:", StringComparison.OrdinalIgnoreCase)
        || DocumentExtensions.Contains(Path.GetExtension(i.ParsingName))
        || i.DisplayName.Contains("uninstall", StringComparison.OrdinalIgnoreCase);

    static bool IsExcludedShortcut(ShortcutInfo s) =>
        s.Path.EndsWith(".url", StringComparison.OrdinalIgnoreCase)
        || s.DisplayName.Contains("uninstall", StringComparison.OrdinalIgnoreCase)
        || (s.TargetPath is not null && DocumentExtensions.Contains(Path.GetExtension(s.TargetPath)));

    static string? TopFolder(string? relativeFolder)
    {
        if (string.IsNullOrWhiteSpace(relativeFolder))
            return null;
        return relativeFolder.Split('\\', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
    }
}
