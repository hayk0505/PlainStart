using PlainStart.Core.Layout;
using static PlainStart.Tests.Layout.LayoutTestHelpers;

namespace PlainStart.Tests.Layout;

public class LayoutEditorTests
{
    [Fact]
    public void MoveTile_within_group_inserts_after_removal()
    {
        var d = Doc(("g", 0, 0, "a,b,c,d,e"));
        LayoutEditor.MoveTile(d, "g", 0, "g", 3);
        Assert.Equal("b,c,d,a,e", Tiles(d, "g"));
    }

    [Fact]
    public void MoveTile_between_groups()
    {
        var d = Sample();
        var music = d.Groups.Single(g => g.Id == "media").Tiles[0];
        LayoutEditor.MoveTile(d, "media", 0, "dev", 1);
        Assert.Equal(music, d.Groups.Single(g => g.Id == "dev").Tiles[1]);
        Assert.Single(d.Groups.Single(g => g.Id == "media").Tiles);
    }

    [Fact]
    public void Moving_last_tile_out_deletes_group()
    {
        var d = Sample();
        LayoutEditor.MoveTile(d, "ai", 1, "dev", 0);
        LayoutEditor.MoveTile(d, "ai", 0, "dev", 0);
        Assert.DoesNotContain(d.Groups, g => g.Id == "ai");
    }

    [Fact]
    public void PinApp_moves_key_already_pinned_elsewhere()
    {
        var d = Doc(("x", 0, 0, "a,b"), ("y", 1, 0, "c"));
        LayoutEditor.PinApp(d, "A", "y", 0);
        Assert.Equal("a,c", Tiles(d, "y"));
        Assert.Equal("b", Tiles(d, "x"));
    }

    [Fact]
    public void PinApp_index_past_end_appends()
    {
        var d = Doc(("x", 0, 0, "a"));
        LayoutEditor.PinApp(d, "z", "x", 99);
        Assert.Equal("a,z", Tiles(d, "x"));
    }

    [Fact]
    public void PinAppToNewGroup_appends_to_drawn_column()
    {
        var d = Sample();
        var g = LayoutEditor.PinAppToNewGroup(d, "k", drawnColumn: 1, columnCount: 2);
        Assert.Equal("New group", g.Name);
        Assert.Equal(1, g.Column);
        Assert.Equal("Browsers,Dev,New group", Names(GroupLayout.Arrange(d.Groups, 2))[1]);
    }

    [Fact]
    public void MoveTileToNewGroup_creates_group_with_that_tile()
    {
        var d = Sample();
        var key = d.Groups.Single(x => x.Id == "dev").Tiles[0];
        var g = LayoutEditor.MoveTileToNewGroup(d, "dev", 0, drawnColumn: 0, columnCount: 3);
        Assert.Equal(new[] { key }, g.Tiles);
        Assert.Equal(2, d.Groups.Single(x => x.Id == "dev").Tiles.Count);
    }

    [Fact]
    public void Unpin_removes_and_drops_empty_group()
    {
        var d = Doc(("x", 0, 0, "a"));
        LayoutEditor.Unpin(d, "a");
        Assert.Empty(d.Groups);
    }

    [Fact]
    public void RenameGroup_trims_and_allows_blank()
    {
        var d = Doc(("x", 0, 0, "a"));
        LayoutEditor.RenameGroup(d, "x", "  Games ");
        Assert.Equal("Games", d.Groups[0].Name);
        LayoutEditor.RenameGroup(d, "x", "  ");
        Assert.Equal("", d.Groups[0].Name);
    }

    [Fact]
    public void MenuName_of_an_unnamed_group()
    {
        Assert.Equal("Unnamed group", LayoutEditor.MenuName(new GroupModel { Name = " " }));
        Assert.Equal("Games", LayoutEditor.MenuName(new GroupModel { Name = "Games" }));
    }

    [Fact]
    public void AddGroup_creates_an_empty_New_group_right_after_the_anchor()
    {
        var d = Doc(("a", 0, 0, "x"), ("b", 0, 1, "y"), ("c", 1, 0, "z"));
        var g = LayoutEditor.AddGroup(d, "a", 2);
        Assert.Empty(g.Tiles);
        Assert.Equal("New group", g.Name);
        Assert.Equal(new[] { "a,New group,b", "c" }, Names(GroupLayout.Arrange(d.Groups, 2)));
    }

    [Fact]
    public void AddGroup_after_an_unknown_group_goes_to_the_end_of_the_first_column()
    {
        var d = Doc(("a", 0, 0, "x"), ("c", 1, 0, "z"));
        LayoutEditor.AddGroup(d, "nope", 2);
        Assert.Equal(new[] { "a,New group", "c" }, Names(GroupLayout.Arrange(d.Groups, 2)));
    }

    [Fact]
    public void An_empty_group_survives_edits_to_other_groups()
    {
        var d = Doc(("a", 0, 0, "x,y"), ("b", 1, 0, "z"));
        var g = LayoutEditor.AddGroup(d, "a", 2);
        LayoutEditor.MoveTile(d, "a", 0, "b", 0);
        LayoutEditor.PinApp(d, "new", "b", 0);
        LayoutEditor.PinAppToNewGroup(d, "other", 1, 2);
        LayoutEditor.Unpin(d, "y"); // empties "a", which goes
        Assert.Contains(d.Groups, x => x.Id == g.Id);
        Assert.DoesNotContain(d.Groups, x => x.Id == "a");
    }

    [Fact]
    public void Pinning_into_an_empty_group_fills_it()
    {
        var d = Doc(("a", 0, 0, "x"));
        var g = LayoutEditor.AddGroup(d, "a", 1);
        LayoutEditor.PinApp(d, "x", g.Id, 0);
        Assert.Equal("x", Tiles(d, g.Id));
        Assert.DoesNotContain(d.Groups, x => x.Id == "a");
    }

    [Fact]
    public void DeleteGroup_removes_an_empty_group()
    {
        var d = Doc(("a", 0, 0, "x"));
        var g = LayoutEditor.AddGroup(d, "a", 1);
        LayoutEditor.DeleteGroup(d, g.Id);
        Assert.Equal(new[] { "a" }, d.Groups.Select(x => x.Id));
    }

    [Fact]
    public void DeleteGroup_removes_it()
    {
        var d = Sample();
        LayoutEditor.DeleteGroup(d, "misc");
        Assert.DoesNotContain(d.Groups, g => g.Id == "misc");
        Assert.Equal(6, d.Groups.Count);
    }

    [Fact]
    public void MoveGroup_into_drawn_column_at_index()
    {
        var d = Sample();
        LayoutEditor.MoveGroup(d, "ai", drawnColumn: 1, indexInDrawnColumn: 0, columnCount: 2);
        Assert.Equal("AI,Browsers,Dev", Names(GroupLayout.Arrange(d.Groups, 2))[1]);
        Assert.Equal(1, d.Groups.Single(g => g.Id == "ai").Column);
    }

    [Fact]
    public void IsPinned_is_case_insensitive() =>
        Assert.True(LayoutEditor.IsPinned(Sample(), "microsoft.paint_8wekyb3d8bbwe!app"));

    [Fact]
    public void First_pin_creates_Pinned_group_at_end_of_column_0()
    {
        var d = Sample();
        Assert.True(LayoutEditor.PinToPinnedGroup(d, @"D:\Projects", columnCount: 3));
        var g = d.Groups.Single(x => x.Id == LayoutEditor.PinnedGroupId);
        Assert.Equal("Pinned", g.Name);
        Assert.Equal(new[] { @"D:\Projects" }, g.Tiles);
        Assert.Equal("Pinned", GroupLayout.Arrange(d.Groups, 3)[0][^1].Name);
    }

    [Fact]
    public void Second_pin_appends_to_Pinned()
    {
        var d = Sample();
        LayoutEditor.PinToPinnedGroup(d, @"D:\A", 3);
        LayoutEditor.PinToPinnedGroup(d, @"D:\B", 3);
        Assert.Equal(@"D:\A,D:\B", Tiles(d, LayoutEditor.PinnedGroupId));
    }

    [Fact]
    public void Pinning_twice_is_ignored()
    {
        var d = Sample();
        LayoutEditor.PinToPinnedGroup(d, @"D:\A", 3);
        Assert.False(LayoutEditor.PinToPinnedGroup(d, @"d:\a", 3));
        Assert.Single(d.Groups.Single(x => x.Id == LayoutEditor.PinnedGroupId).Tiles);
    }

    [Fact]
    public void Already_pinned_app_is_not_pinned_again() =>
        Assert.False(LayoutEditor.PinToPinnedGroup(Sample(), "Microsoft.Paint_8wekyb3d8bbwe!App", 3));

    [Fact]
    public void Renamed_Pinned_group_is_reused()
    {
        var d = Sample();
        LayoutEditor.PinToPinnedGroup(d, @"D:\A", 3);
        LayoutEditor.RenameGroup(d, LayoutEditor.PinnedGroupId, "Folders");
        LayoutEditor.PinToPinnedGroup(d, @"D:\B", 3);
        var g = d.Groups.Single(x => x.Id == LayoutEditor.PinnedGroupId);
        Assert.Equal(("Folders", 2), (g.Name, g.Tiles.Count));
    }

    [Fact]
    public void Unknown_ids_are_ignored()
    {
        var d = Doc(("x", 0, 0, "a"));
        LayoutEditor.MoveTile(d, "nope", 0, "x", 0);
        LayoutEditor.RenameGroup(d, "nope", "N");
        LayoutEditor.DeleteGroup(d, "nope");
        LayoutEditor.MoveTile(d, "x", 5, "x", 0);
        Assert.Equal("a", Tiles(d, "x"));
    }
}
