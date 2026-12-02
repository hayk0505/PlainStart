using PlainStart.Core.Catalog;

namespace PlainStart.Core.Layout;

/// <summary>How big a tile is drawn: the size chosen for it, else a default by what it opens.</summary>
public static class TileSizing
{
    /// <summary>Folders and documents are wide with their name (their icons look alike); apps and programs are small.</summary>
    public static TileSize Default(AppEntry app) => app.Kind switch
    {
        AppEntryKind.Folder => TileSize.Wide,
        AppEntryKind.File when !AppCatalogIndex.IsProgramPath(app.ShortcutPath ?? app.Key) => TileSize.Wide,
        _ => TileSize.Small,
    };

    public static TileSize? Chosen(LayoutDocument doc, string key)
    {
        foreach (var (stored, size) in doc.TileSizes)
            if (string.Equals(stored, key, StringComparison.OrdinalIgnoreCase))
                return size;
        return null;
    }

    public static TileSize Effective(LayoutDocument doc, string key, AppEntry app) => Chosen(doc, key) ?? Default(app);
}
