namespace PlainStart.Core.Layout;

/// <summary>The pinned tile groups, as stored in layout.json.</summary>
public sealed class LayoutDocument
{
    public int Version { get; set; } = 1;
    public List<GroupModel> Groups { get; set; } = [];
    /// <summary>Sizes chosen per tile key (right-click → Size); other tiles use <see cref="TileSizing.Default"/>.</summary>
    public Dictionary<string, TileSize> TileSizes { get; set; } = [];
}

/// <summary>Small: the icon in one tile slot. Wide: icon and name across two slots.</summary>
public enum TileSize { Small, Wide }

public sealed class GroupModel
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>Stored column; drawn in column <c>Column % visibleColumns</c>.</summary>
    public int Column { get; set; }
    /// <summary>Position inside a drawn column; ties broken by <see cref="Column"/>.</summary>
    public int Order { get; set; }
    /// <summary>The page the group is on, from 0. Missing in files from before pages, so those load as page 1.</summary>
    public int Page { get; set; }
    /// <summary>App keys: AUMIDs, shortcut paths with %VARS%, or builtin:* keys.</summary>
    public List<string> Tiles { get; set; } = [];
}
