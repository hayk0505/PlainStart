using PlainStart.Core.Layout;
using PlainStart.Core.Storage;
using static PlainStart.Tests.Layout.LayoutTestHelpers;

namespace PlainStart.Tests.Layout;

public class PagesTests
{
    /// <summary>Doc() with a page per group: (id, page, column, order, tiles).</summary>
    static LayoutDocument Paged(params (string id, int page, int column, int order, string tiles)[] groups)
    {
        var d = Doc(groups.Select(g => (g.id, g.column, g.order, g.tiles)).ToArray());
        for (var i = 0; i < groups.Length; i++)
            d.Groups[i].Page = groups[i].page;
        return d;
    }

    static int PageOf(LayoutDocument d, string id) => d.Groups.Single(g => g.Id == id).Page;

    [Fact]
    public void Old_layout_json_without_page_loads_as_page_1()
    {
        var path = Path.Combine(Path.GetTempPath(), "plainstart-tests", Guid.NewGuid().ToString("N"), "layout.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, """{"groups":[{"id":"a","name":"A","tiles":["x"]}]}""");
        var d = JsonStore.LoadOrDefault(path, () => new LayoutDocument());
        Assert.Equal(0, d.Groups.Single().Page);
        Assert.Equal(1, LayoutEditor.PageCount(d));
    }

    [Fact]
    public void PageCount_is_at_least_one()
    {
        Assert.Equal(1, LayoutEditor.PageCount(new LayoutDocument()));
        Assert.Equal(3, LayoutEditor.PageCount(Paged(("a", 0, 0, 0, "x"), ("b", 2, 0, 0, "y"))));
    }

    [Fact]
    public void AddPage_inserts_after_and_shifts_later_pages()
    {
        var d = Paged(("a", 0, 0, 0, "x"), ("b", 1, 0, 0, "y"));
        var g = LayoutEditor.AddPage(d, 0);
        Assert.Equal(1, g.Page);
        Assert.Empty(g.Tiles);
        Assert.Equal("New group", g.Name);
        Assert.Equal(0, PageOf(d, "a"));
        Assert.Equal(2, PageOf(d, "b"));
        Assert.Equal(3, LayoutEditor.PageCount(d));
    }

    [Fact]
    public void DeletePage_removes_its_groups_and_sizes_and_shifts_later_pages()
    {
        var d = Paged(("a", 0, 0, 0, "x"), ("b", 1, 0, 0, "y"), ("c", 1, 1, 0, "z"), ("e", 2, 0, 0, "w"));
        d.TileSizes["y"] = TileSize.Wide;
        d.TileSizes["x"] = TileSize.Wide;

        Assert.True(LayoutEditor.DeletePage(d, 1));

        Assert.Equal(new[] { "a", "e" }, d.Groups.Select(g => g.Id));
        Assert.Equal(1, PageOf(d, "e"));
        Assert.False(d.TileSizes.ContainsKey("y"));
        Assert.True(d.TileSizes.ContainsKey("x"));
    }

    [Fact]
    public void DeletePage_of_the_only_page_does_nothing()
    {
        var d = Paged(("a", 0, 0, 0, "x"));
        Assert.False(LayoutEditor.DeletePage(d, 0));
        Assert.Single(d.Groups);
    }

    [Fact]
    public void Emptying_the_last_group_of_a_page_removes_the_page()
    {
        var d = Paged(("a", 0, 0, 0, "x"), ("b", 1, 0, 0, "y"), ("c", 2, 0, 0, "z"));
        LayoutEditor.MoveTile(d, "b", 0, "a", 0);
        Assert.DoesNotContain(d.Groups, g => g.Id == "b");
        Assert.Equal(1, PageOf(d, "c"));
    }

    [Fact]
    public void Deleting_the_last_group_of_a_page_removes_the_page()
    {
        var d = Paged(("a", 0, 0, 0, "x"), ("b", 1, 0, 0, "y"), ("c", 2, 0, 0, "z"));
        LayoutEditor.DeleteGroup(d, "b");
        Assert.Equal(1, PageOf(d, "c"));
        Assert.Equal(2, LayoutEditor.PageCount(d));
    }

    [Fact]
    public void AddGroup_stays_on_the_anchor_page_and_orders_only_that_page()
    {
        var d = Paged(("a", 0, 0, 0, "x"), ("p", 1, 0, 0, "y"), ("q", 1, 0, 1, "z"));
        var g = LayoutEditor.AddGroup(d, "p", 1);
        Assert.Equal(1, g.Page);
        Assert.Equal(new[] { "p", g.Id, "q" }, LayoutEditor.GroupsOnPage(d, 1).OrderBy(x => x.Order).Select(x => x.Id));
        Assert.Equal(0, d.Groups.Single(x => x.Id == "a").Order);
    }

    [Fact]
    public void MoveGroup_to_another_page_lands_there_in_that_column()
    {
        var d = Paged(("a", 0, 0, 0, "x"), ("m", 0, 1, 0, "y"), ("p", 1, 0, 0, "z"), ("q", 1, 1, 0, "w"));
        LayoutEditor.MoveGroup(d, "m", 1, 0, 2, page: 1);
        Assert.Equal(1, PageOf(d, "m"));
        Assert.Equal(new[] { "p", "m,q" }, Names(GroupLayout.Arrange(LayoutEditor.GroupsOnPage(d, 1), 2)));
    }

    [Fact]
    public void MoveGroup_to_another_page_removes_an_emptied_page()
    {
        var d = Paged(("a", 0, 0, 0, "x"), ("m", 1, 0, 0, "y"), ("c", 2, 0, 0, "z"));
        LayoutEditor.MoveGroup(d, "m", 0, 1, 1, page: 0);
        Assert.Equal(0, PageOf(d, "m"));
        Assert.Equal(1, PageOf(d, "c"));
        Assert.Equal(2, LayoutEditor.PageCount(d));
    }

    [Fact]
    public void New_groups_from_drags_go_on_the_given_page()
    {
        var d = Paged(("a", 0, 0, 0, "x,y"), ("b", 1, 0, 0, "z"));
        var moved = LayoutEditor.MoveTileToNewGroup(d, "a", 0, 0, 1, page: 1);
        var pinned = LayoutEditor.PinAppToNewGroup(d, "new", 0, 1, page: 1);
        Assert.Equal(1, moved.Page);
        Assert.Equal(1, pinned.Page);
        Assert.Equal(new[] { "b", moved.Id, pinned.Id }, LayoutEditor.GroupsOnPage(d, 1).OrderBy(g => g.Order).Select(g => g.Id));
    }

    [Fact]
    public void First_Explorer_pin_creates_Pinned_on_page_1()
    {
        var d = Paged(("a", 0, 0, 0, "x"), ("b", 1, 0, 0, "y"));
        LayoutEditor.PinToPinnedGroup(d, @"C:\Docs", 1);
        Assert.Equal(0, PageOf(d, LayoutEditor.PinnedGroupId));
    }

    [Fact]
    public void NormalizePages_keeps_pages_apart_even_with_negative_numbers()
    {
        var d = Paged(("a", -1, 0, 0, "x"), ("b", 0, 0, 0, "y"), ("c", 4, 0, 0, "z"));
        LayoutEditor.NormalizePages(d);
        Assert.Equal(new[] { 0, 1, 2 }, d.Groups.Select(g => g.Page));
    }

    // ---- which page to show after an edit ----

    [Fact]
    public void Shown_page_follows_its_groups_when_an_earlier_page_goes()
    {
        // 3 pages; page 1 is shown; page 0's only group is dragged onto page 1.
        var d = Paged(("m", 0, 0, 0, "x"), ("p", 1, 0, 0, "y"), ("q", 2, 0, 0, "z"));
        var shown = LayoutEditor.GroupsOnPage(d, 1);
        LayoutEditor.MoveGroup(d, "m", 0, 1, 1, page: 1);
        var page = LayoutEditor.FollowPage(d, shown, 1);
        Assert.Equal(0, page);
        Assert.Contains(LayoutEditor.GroupsOnPage(d, page), g => g.Id == "m");
    }

    [Fact]
    public void Shown_page_goes_to_the_one_before_when_its_last_group_goes()
    {
        var d = Paged(("a", 0, 0, 0, "x"), ("b", 1, 0, 0, "y"), ("c", 2, 0, 0, "z"));
        var shown = LayoutEditor.GroupsOnPage(d, 1);
        LayoutEditor.DeleteGroup(d, "b");
        Assert.Equal(0, LayoutEditor.FollowPage(d, shown, 1));
    }

    [Fact]
    public void Shown_page_stays_when_its_groups_stay()
    {
        var d = Paged(("a", 0, 0, 0, "x"), ("b", 1, 0, 0, "y,w"));
        var shown = LayoutEditor.GroupsOnPage(d, 1);
        LayoutEditor.Unpin(d, "w");
        Assert.Equal(1, LayoutEditor.FollowPage(d, shown, 1));
    }

    [Fact]
    public void Shown_page_without_a_record_is_only_kept_in_range()
    {
        var d = Paged(("a", 0, 0, 0, "x"), ("b", 1, 0, 0, "y"));
        Assert.Equal(1, LayoutEditor.FollowPage(d, [], 7));
        Assert.Equal(0, LayoutEditor.FollowPage(d, [], -2));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(323, 1)]
    [InlineData(648, 2)]
    [InlineData(1000, 3)]
    public void FittingColumns(double width, int expected) => Assert.Equal(expected, GroupLayout.FittingColumns(width, 5));
}
