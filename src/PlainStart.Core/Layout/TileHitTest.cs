using PlainStart.Core.Placement;

namespace PlainStart.Core.Layout;

/// <summary>
/// Where a dragged tile lands, worked out from the tiles' real positions, so wide (named) tiles
/// and normal tiles mix correctly.
/// </summary>
public static class TileHitTest
{
    /// <param name="tiles">Tile bounds in display order (rows top to bottom, left to right).</param>
    /// <returns>The index (0..Count) at which the dropped tile is inserted.</returns>
    public static int InsertionIndex(IReadOnlyList<RectD> tiles, double x, double y)
    {
        if (tiles.Count == 0)
            return 0;
        if (y >= tiles.Max(t => t.Y + t.Height))
            return tiles.Count;

        // The pointer's row: the first row whose bottom is below the pointer (rows above count as the first).
        var rowTop = tiles.Select(t => t.Y).Distinct().OrderBy(t => t)
            .First(top => y < tiles.Where(t => t.Y == top).Max(t => t.Y + t.Height));

        var lastInRow = -1;
        for (var i = 0; i < tiles.Count; i++)
        {
            var t = tiles[i];
            if (t.Y != rowTop)
                continue;
            if (x < t.X + t.Width / 2)
                return i;
            lastInRow = i;
        }
        return lastInRow + 1;
    }
}
