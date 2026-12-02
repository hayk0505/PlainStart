namespace PlainStart.Core.Layout;

/// <summary>
/// Every edit the menu can make to the pinned groups. Rules: a key appears at most once in the
/// whole layout, a group an edit leaves without tiles is removed (a group added empty stays until
/// deleted), unknown ids and indexes are ignored. Groups sit on pages numbered 0..PageCount-1 with
/// no gaps: a page whose last group goes away is removed and later pages move down one.
/// </summary>
public static class LayoutEditor
{
    public const string NewGroupName = "New group";
    static readonly StringComparer Keys = StringComparer.OrdinalIgnoreCase;

    public static bool IsPinned(LayoutDocument doc, string key) =>
        doc.Groups.Any(g => g.Tiles.Contains(key, Keys));

    public static void MoveTile(LayoutDocument doc, string fromGroupId, int fromIndex, string toGroupId, int toIndex)
    {
        var from = Find(doc, fromGroupId);
        var to = Find(doc, toGroupId);
        if (from is null || to is null || fromIndex < 0 || fromIndex >= from.Tiles.Count)
            return;
        var before = NonEmpty(doc);
        var key = from.Tiles[fromIndex];
        from.Tiles.RemoveAt(fromIndex);
        Insert(to, key, toIndex);
        RemoveEmptied(doc, before);
    }

    public static GroupModel MoveTileToNewGroup(LayoutDocument doc, string fromGroupId, int fromIndex, int drawnColumn, int columnCount, int page = 0)
    {
        var from = Find(doc, fromGroupId);
        if (from is null || fromIndex < 0 || fromIndex >= from.Tiles.Count)
            throw new ArgumentException("No such tile.");
        var before = NonEmpty(doc);
        var key = from.Tiles[fromIndex];
        from.Tiles.RemoveAt(fromIndex);
        var group = NewGroupWith(doc, drawnColumn, columnCount, key, page);
        RemoveEmptied(doc, before);
        return group;
    }

    public static void PinApp(LayoutDocument doc, string key, string toGroupId, int toIndex)
    {
        var to = Find(doc, toGroupId);
        if (to is null)
            return;
        var before = NonEmpty(doc);
        var stored = RemoveEverywhere(doc, key) ?? key;
        Insert(to, stored, toIndex);
        RemoveEmptied(doc, before);
    }

    public static GroupModel PinAppToNewGroup(LayoutDocument doc, string key, int drawnColumn, int columnCount, int page = 0)
    {
        var before = NonEmpty(doc);
        var stored = RemoveEverywhere(doc, key) ?? key;
        var group = NewGroupWith(doc, drawnColumn, columnCount, stored, page);
        RemoveEmptied(doc, before);
        return group;
    }

    public const string PinnedGroupId = "pinned";
    public const string PinnedGroupName = "Pinned";

    /// <summary>
    /// "Pin to PlainStart" from Explorer: adds the key to the "Pinned" group (created at the end
    /// of drawn column 0 of the first page the first time; kept if renamed or moved). Returns false
    /// if it is already pinned.
    /// </summary>
    public static bool PinToPinnedGroup(LayoutDocument doc, string key, int columnCount)
    {
        if (IsPinned(doc, key))
            return false;
        var group = Find(doc, PinnedGroupId);
        if (group is null)
        {
            group = NewGroupWith(doc, 0, columnCount, key, page: 0);
            group.Id = PinnedGroupId;
            group.Name = PinnedGroupName;
        }
        else
        {
            group.Tiles.Add(key);
        }
        return true;
    }

    public static void Unpin(LayoutDocument doc, string key)
    {
        var before = NonEmpty(doc);
        RemoveEverywhere(doc, key);
        ForgetSize(doc, key);
        RemoveEmptied(doc, before);
    }

    /// <summary>Remembers the size chosen for a pinned tile; ignored for keys that are not pinned.</summary>
    public static void SetTileSize(LayoutDocument doc, string key, TileSize size)
    {
        if (!IsPinned(doc, key))
            return;
        ForgetSize(doc, key);
        doc.TileSizes[key] = size;
    }

    static void ForgetSize(LayoutDocument doc, string key)
    {
        foreach (var stored in doc.TileSizes.Keys.Where(k => Keys.Equals(k, key)).ToList())
            doc.TileSizes.Remove(stored);
    }

    public static void RenameGroup(LayoutDocument doc, string groupId, string name)
    {
        // A blank name is allowed: the menu then shows "Click here to name group".
        if (Find(doc, groupId) is { } g)
            g.Name = name?.Trim() ?? "";
    }

    /// <summary>What menus call a group: its name, or "Unnamed group" when it has none.</summary>
    public static string MenuName(GroupModel group) =>
        string.IsNullOrWhiteSpace(group.Name) ? "Unnamed group" : group.Name;

    /// <summary>
    /// The + menu's "Add group": an empty "New group" right after <paramref name="afterGroupId"/> in
    /// its drawn column and on its page (end of the first column of the first page if that group is
    /// unknown). It stays until deleted.
    /// </summary>
    public static GroupModel AddGroup(LayoutDocument doc, string afterGroupId, int columnCount)
    {
        var n = Math.Max(1, columnCount);
        var anchor = Find(doc, afterGroupId);
        var page = anchor?.Page ?? 0;
        var target = anchor is null ? 0 : GroupLayout.DrawnColumn(anchor, n);
        var sequence = GroupLayout.Arrange(GroupsOnPage(doc, page), n)[target].ToList();
        var group = new GroupModel
        {
            Id = NewId(),
            Name = NewGroupName,
            Column = target,
            Page = page,
        };
        sequence.Insert(anchor is null ? sequence.Count : sequence.IndexOf(anchor) + 1, group);
        for (var i = 0; i < sequence.Count; i++)
            sequence[i].Order = i;
        doc.Groups.Add(group);
        return group;
    }

    public static void DeleteGroup(LayoutDocument doc, string groupId)
    {
        foreach (var key in Find(doc, groupId)?.Tiles ?? [])
            ForgetSize(doc, key);
        doc.Groups.RemoveAll(g => g.Id == groupId);
        NormalizePages(doc);
    }

    /// <summary>Moves a group to <paramref name="page"/>, into a drawn column at an index among that page's groups.</summary>
    public static void MoveGroup(LayoutDocument doc, string groupId, int drawnColumn, int indexInDrawnColumn, int columnCount, int page = 0)
    {
        var moved = Find(doc, groupId);
        if (moved is null)
            return;
        var n = Math.Max(1, columnCount);
        var target = Math.Clamp(drawnColumn, 0, n - 1);
        var sequence = GroupLayout.Arrange(GroupsOnPage(doc, page).Where(g => g != moved).ToList(), n)[target].ToList();
        sequence.Insert(Math.Clamp(indexInDrawnColumn, 0, sequence.Count), moved);
        moved.Column = target;
        moved.Page = page;
        for (var i = 0; i < sequence.Count; i++)
            sequence[i].Order = i;
        NormalizePages(doc);
    }

    // ---- pages ----

    /// <summary>How many pages there are: the highest page number + 1, and always at least one.</summary>
    public static int PageCount(LayoutDocument doc) =>
        doc.Groups.Count == 0 ? 1 : Math.Max(1, doc.Groups.Max(g => g.Page) + 1);

    public static List<GroupModel> GroupsOnPage(LayoutDocument doc, int page) =>
        doc.Groups.Where(g => g.Page == page).ToList();

    /// <summary>
    /// The + menu's "Add page": a new page right after <paramref name="afterPage"/> (later pages move
    /// up one) holding one empty "New group", which is returned.
    /// </summary>
    public static GroupModel AddPage(LayoutDocument doc, int afterPage)
    {
        var page = Math.Clamp(afterPage, 0, PageCount(doc) - 1) + 1;
        foreach (var g in doc.Groups.Where(g => g.Page >= page))
            g.Page++;
        var group = new GroupModel { Id = NewId(), Name = NewGroupName, Page = page };
        doc.Groups.Add(group);
        return group;
    }

    /// <summary>"Delete this page": its groups (and their tiles' sizes) go; later pages move down one. Never the only page.</summary>
    public static bool DeletePage(LayoutDocument doc, int page)
    {
        if (PageCount(doc) <= 1 || page < 0 || page >= PageCount(doc))
            return false;
        foreach (var g in GroupsOnPage(doc, page))
        foreach (var key in g.Tiles)
            ForgetSize(doc, key);
        doc.Groups.RemoveAll(g => g.Page == page);
        NormalizePages(doc);
        return true;
    }

    /// <summary>
    /// The page to show after an edit: the page the groups shown before are on now (an earlier page
    /// may have gone, renumbering the rest); if they all went, the page before; always 0..PageCount-1.
    /// </summary>
    public static int FollowPage(LayoutDocument doc, IReadOnlyCollection<GroupModel> shownBefore, int pageBefore)
    {
        var page = pageBefore;
        if (shownBefore.Count > 0)
            page = shownBefore.FirstOrDefault(g => doc.Groups.Contains(g))?.Page ?? pageBefore - 1;
        return Math.Clamp(page, 0, PageCount(doc) - 1);
    }

    /// <summary>Renumbers pages 0..k-1 in order, closing gaps (an emptied page, a hand-edited file).</summary>
    public static void NormalizePages(LayoutDocument doc)
    {
        var renumbered = doc.Groups.Select(g => g.Page).Distinct().Order()
            .Select((page, index) => (page, index)).ToDictionary(x => x.page, x => x.index);
        foreach (var g in doc.Groups)
            g.Page = renumbered[g.Page];
    }

    // ---- helpers ----

    static string NewId() => "g" + Guid.NewGuid().ToString("N")[..8];

    static GroupModel? Find(LayoutDocument doc, string id) => doc.Groups.FirstOrDefault(g => g.Id == id);

    static void Insert(GroupModel group, string key, int index) =>
        group.Tiles.Insert(Math.Clamp(index, 0, group.Tiles.Count), key);

    /// <summary>Removes the key from every group; returns the stored spelling if it was pinned.</summary>
    static string? RemoveEverywhere(LayoutDocument doc, string key)
    {
        string? stored = null;
        foreach (var g in doc.Groups)
        {
            var i = g.Tiles.FindIndex(t => Keys.Equals(t, key));
            while (i >= 0)
            {
                stored ??= g.Tiles[i];
                g.Tiles.RemoveAt(i);
                i = g.Tiles.FindIndex(t => Keys.Equals(t, key));
            }
        }
        return stored;
    }

    static GroupModel NewGroupWith(LayoutDocument doc, int drawnColumn, int columnCount, string key, int page)
    {
        var n = Math.Max(1, columnCount);
        var target = Math.Clamp(drawnColumn, 0, n - 1);
        var inColumn = GroupsOnPage(doc, page).Where(g => GroupLayout.DrawnColumn(g, n) == target).ToList();
        var group = new GroupModel
        {
            Id = NewId(),
            Name = NewGroupName,
            Column = target,
            Order = inColumn.Count == 0 ? 0 : inColumn.Max(g => g.Order) + 1,
            Page = page,
            Tiles = [key],
        };
        doc.Groups.Add(group);
        return group;
    }

    static List<GroupModel> NonEmpty(LayoutDocument doc) => doc.Groups.Where(g => g.Tiles.Count > 0).ToList();

    /// <summary>Removes the groups this edit emptied (groups that were already empty stay), then any page left without groups.</summary>
    static void RemoveEmptied(LayoutDocument doc, List<GroupModel> before)
    {
        if (doc.Groups.RemoveAll(g => g.Tiles.Count == 0 && before.Contains(g)) > 0)
            NormalizePages(doc);
    }
}
