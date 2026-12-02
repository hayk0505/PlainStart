namespace PlainStart.Core.Layout;

/// <summary>
/// Decides how many group columns fit and which groups go in each. A group stored in column
/// <c>c</c> is drawn in column <c>c % n</c>; inside a drawn column groups sort by (Order, Column).
/// This gives the classic "Windows 10 style" Start menu layout.
/// </summary>
public static class GroupLayout
{
    public const double TileSize = 48;
    public const double TilePitch = 52;
    public const double ColumnGutter = 68;

    /// <summary>Width of one group column plus the gutter after it (324 for 5 tiles).</summary>
    public static double ColumnPitch(int tilesPerRow) => tilesPerRow * TilePitch + 64;

    /// <summary>Width of the tile area of one group column (256 for 5 tiles).</summary>
    public static double ColumnWidth(int tilesPerRow) => tilesPerRow * TilePitch - (TilePitch - TileSize);

    /// <summary>How many group columns fit in <paramref name="availableWidth"/> (at least one).</summary>
    public static int FittingColumns(double availableWidth, int tilesPerRow) =>
        Math.Max(1, (int)Math.Floor(availableWidth / ColumnPitch(tilesPerRow)));

    public static int VisibleColumnCount(IReadOnlyList<GroupModel> groups, double availableWidth, int tilesPerRow)
    {
        var stored = groups.Count == 0 ? 1 : groups.Max(g => g.Column) + 1;
        var fitting = (int)Math.Floor(availableWidth / ColumnPitch(tilesPerRow));
        return Math.Max(1, Math.Min(stored, fitting));
    }

    public static IReadOnlyList<IReadOnlyList<GroupModel>> Arrange(IReadOnlyList<GroupModel> groups, int columnCount)
    {
        var n = Math.Max(1, columnCount);
        return Enumerable.Range(0, n)
            .Select(col => (IReadOnlyList<GroupModel>)groups
                .Where(g => DrawnColumn(g, n) == col)
                .OrderBy(g => g.Order)
                .ThenBy(g => g.Column)
                .ToList())
            .ToList();
    }

    public static int DrawnColumn(GroupModel g, int columnCount) => Math.Max(0, g.Column) % Math.Max(1, columnCount);
}
