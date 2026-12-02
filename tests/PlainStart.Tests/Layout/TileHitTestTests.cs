using PlainStart.Core.Layout;
using PlainStart.Core.Placement;

namespace PlainStart.Tests.Layout;

public class TileHitTestTests
{
    /// <summary>n square tiles, 5 per row, 52 px pitch, 48 px size — the plain app-tile grid.</summary>
    static List<RectD> Grid(int n) =>
        Enumerable.Range(0, n).Select(i => new RectD(i % 5 * 52, i / 5 * 52, 48, 48)).ToList();

    [Theory]
    [InlineData(10, 10, 0)]   // left half of tile 0
    [InlineData(30, 10, 1)]   // right half of tile 0
    [InlineData(240, 10, 5)]  // right half of the last tile in row 0
    [InlineData(10, 60, 5)]   // first tile of row 1
    [InlineData(200, 60, 7)]  // past the end of the short last row
    public void Uniform_grid_matches_slot_math(double x, double y, int expected) =>
        Assert.Equal(expected, TileHitTest.InsertionIndex(Grid(7), x, y));

    [Theory]
    [InlineData(30, 0)]
    [InlineData(70, 1)]   // right half of the 100-wide tile
    [InlineData(120, 1)]
    [InlineData(200, 3)]
    public void Wide_tile_counts_as_one_item(double x, int expected)
    {
        var row = new List<RectD> { new(0, 0, 100, 48), new(104, 0, 48, 48), new(156, 0, 48, 48) };
        Assert.Equal(expected, TileHitTest.InsertionIndex(row, x, 20));
    }

    [Fact]
    public void Below_last_row_appends() => Assert.Equal(7, TileHitTest.InsertionIndex(Grid(7), 10, 500));

    [Fact]
    public void Above_first_row_uses_first_row() => Assert.Equal(0, TileHitTest.InsertionIndex(Grid(7), 10, -6));

    [Fact]
    public void Empty_group_gives_zero() => Assert.Equal(0, TileHitTest.InsertionIndex([], 10, 10));
}
