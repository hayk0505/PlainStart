using PlainStart.Core.Search;

namespace PlainStart.Core.Catalog;

public abstract record AppListItem(string SortName);
public sealed record AppItem(AppEntry App) : AppListItem(App.DisplayName);
public sealed record FolderItem(string Name, IReadOnlyList<AppEntry> Apps) : AppListItem(Name);
public sealed record AppSection(string Header, IReadOnlyList<AppListItem> Items);

/// <summary>Builds the A–Z list: "#" first, then A–Z, then letters of other scripts.</summary>
public static class AlphaIndex
{
    public const string OtherHeader = "#";

    public static string HeaderFor(string name)
    {
        var trimmed = (name ?? "").Trim();
        if (trimmed.Length == 0)
            return OtherHeader;
        var folded = AppSearch.Fold(trimmed);
        var first = folded.Length > 0 ? folded[0] : '\0';
        if (first is >= 'a' and <= 'z')
            return char.ToUpperInvariant(first).ToString();
        return char.IsLetter(trimmed[0]) ? char.ToUpperInvariant(trimmed[0]).ToString() : OtherHeader;
    }

    public static IReadOnlyList<AppSection> Build(IReadOnlyList<AppEntry> apps)
    {
        var items = new List<AppListItem>();
        items.AddRange(apps.Where(a => a.Folder is null).Select(a => new AppItem(a)));
        items.AddRange(apps
            .Where(a => a.Folder is not null)
            .GroupBy(a => a.Folder!, StringComparer.OrdinalIgnoreCase)
            .Select(g => new FolderItem(g.First().Folder!, g.OrderBy(a => AppSearch.Fold(a.DisplayName), AppSearch.NameComparer).ToList())));

        return items
            .GroupBy(i => HeaderFor(i.SortName))
            .OrderBy(g => SectionRank(g.Key))
            .ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new AppSection(g.Key, g.OrderBy(i => AppSearch.Fold(i.SortName), AppSearch.NameComparer).ToList()))
            .ToList();
    }

    static int SectionRank(string header) => header switch
    {
        OtherHeader => 0,
        [>= 'A' and <= 'Z'] => 1,
        _ => 2,
    };
}
