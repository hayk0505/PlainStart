using PlainStart.Core.Layout;
using static PlainStart.Tests.Layout.LayoutTestHelpers;

namespace PlainStart.Tests.Layout;

public class GroupLayoutTests
{
    [Fact]
    public void Three_columns_match_wide_screenshot() =>
        Assert.Equal(new[] { "System,Communication,Media,Misc", "Browsers,Dev", "AI" },
                     Names(GroupLayout.Arrange(Sample().Groups, 3)));

    [Fact]
    public void Two_columns_match_narrow_screenshot() =>
        Assert.Equal(new[] { "System,AI,Communication,Media,Misc", "Browsers,Dev" },
                     Names(GroupLayout.Arrange(Sample().Groups, 2)));

    [Fact]
    public void One_column_orders_by_order_then_column() =>
        Assert.Equal(new[] { "System,Browsers,AI,Communication,Dev,Media,Misc" },
                     Names(GroupLayout.Arrange(Sample().Groups, 1)));

    [Fact]
    public void Column_pitch_for_five_tiles_is_324() => Assert.Equal(324, GroupLayout.ColumnPitch(5));

    [Theory]
    [InlineData(1320, 3)]
    [InlineData(660, 2)]
    [InlineData(400, 1)]
    [InlineData(100, 1)]
    public void Visible_columns_never_exceed_stored_columns(double width, int expected) =>
        Assert.Equal(expected, GroupLayout.VisibleColumnCount(Sample().Groups, width, 5));

    [Fact]
    public void Visible_columns_with_no_groups_is_one() =>
        Assert.Equal(1, GroupLayout.VisibleColumnCount([], 2000, 5));
}
