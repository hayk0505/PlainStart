using PlainStart.Core.Catalog;
using PlainStart.Core.Layout;
using PlainStart.Core.Storage;
using static PlainStart.Tests.Layout.LayoutTestHelpers;

namespace PlainStart.Tests.Layout;

public class TileSizingTests
{
    static AppEntry Entry(string key, AppEntryKind kind, string? path = null) => new(key, "x", null, path, null, false, kind);

    [Theory]
    [InlineData(AppEntryKind.Folder, @"D:\Projects", TileSize.Wide)]
    [InlineData(AppEntryKind.File, @"D:\Docs\notes.txt", TileSize.Wide)]
    [InlineData(AppEntryKind.File, @"C:\Users\User\Desktop\Contoso Tool.lnk", TileSize.Small)]
    [InlineData(AppEntryKind.File, @"C:\Tools\tool.exe", TileSize.Small)]
    [InlineData(AppEntryKind.App, @"C:\P\x.lnk", TileSize.Small)]
    public void Default_size_is_wide_for_folders_and_documents_small_for_programs(AppEntryKind kind, string path, TileSize expected) =>
        Assert.Equal(expected, TileSizing.Default(Entry(path, kind, path)));

    [Fact]
    public void Chosen_size_overrides_the_default()
    {
        var doc = Doc(("g", 0, 0, @"D:\Projects,Vendor.App!App"));
        LayoutEditor.SetTileSize(doc, @"D:\Projects", TileSize.Small);
        LayoutEditor.SetTileSize(doc, "Vendor.App!App", TileSize.Wide);
        Assert.Equal(TileSize.Small, TileSizing.Effective(doc, @"D:\Projects", Entry(@"D:\Projects", AppEntryKind.Folder, @"D:\Projects")));
        Assert.Equal(TileSize.Wide, TileSizing.Effective(doc, "Vendor.App!App", Entry("Vendor.App!App", AppEntryKind.App)));
    }

    [Fact]
    public void Tile_without_a_chosen_size_uses_the_default() =>
        Assert.Equal(TileSize.Wide,
            TileSizing.Effective(Doc(("g", 0, 0, @"D:\Projects")), @"D:\Projects", Entry(@"D:\Projects", AppEntryKind.Folder, @"D:\Projects")));

    [Fact]
    public void Size_is_matched_and_replaced_ignoring_case()
    {
        var doc = Doc(("g", 0, 0, @"D:\Projects"));
        LayoutEditor.SetTileSize(doc, @"d:\projects", TileSize.Small);
        LayoutEditor.SetTileSize(doc, @"D:\PROJECTS", TileSize.Wide);
        Assert.Single(doc.TileSizes);
        Assert.Equal(TileSize.Wide, TileSizing.Chosen(doc, @"D:\Projects"));
    }

    [Fact]
    public void Size_for_a_key_that_is_not_pinned_is_ignored()
    {
        var doc = Doc(("g", 0, 0, "A"));
        LayoutEditor.SetTileSize(doc, "B", TileSize.Wide);
        Assert.Empty(doc.TileSizes);
    }

    [Fact]
    public void Moving_a_tile_keeps_its_size()
    {
        var doc = Doc(("g1", 0, 0, "A,B"), ("g2", 1, 0, "C"));
        LayoutEditor.SetTileSize(doc, "A", TileSize.Wide);
        LayoutEditor.MoveTile(doc, "g1", 0, "g2", 1);
        Assert.Equal(TileSize.Wide, TileSizing.Chosen(doc, "A"));
    }

    [Fact]
    public void Unpin_forgets_the_size()
    {
        var doc = Doc(("g", 0, 0, "A,B"));
        LayoutEditor.SetTileSize(doc, "A", TileSize.Wide);
        LayoutEditor.Unpin(doc, "a");
        Assert.Empty(doc.TileSizes);
    }

    [Fact]
    public void Deleting_a_group_forgets_the_sizes_of_its_tiles()
    {
        var doc = Doc(("g1", 0, 0, "A"), ("g2", 1, 0, "B"));
        LayoutEditor.SetTileSize(doc, "A", TileSize.Wide);
        LayoutEditor.SetTileSize(doc, "B", TileSize.Small);
        LayoutEditor.DeleteGroup(doc, "g1");
        Assert.Equal(new[] { "B" }, doc.TileSizes.Keys);
    }

    [Fact]
    public void Sizes_round_trip_through_layout_json_by_name()
    {
        var path = Path.Combine(Path.GetTempPath(), $"ps-layout-{Guid.NewGuid():N}.json");
        try
        {
            var doc = Doc(("g", 0, 0, @"D:\Projects"));
            LayoutEditor.SetTileSize(doc, @"D:\Projects", TileSize.Small);
            JsonStore.Save(path, doc);
            var json = File.ReadAllText(path);
            Assert.Contains("\"tileSizes\"", json);
            Assert.Contains(@"""D:\\Projects"": ""Small""", json); // the key keeps its spelling
            Assert.Equal(TileSize.Small, TileSizing.Chosen(JsonStore.LoadOrDefault(path, () => new LayoutDocument()), @"D:\Projects"));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Layout_saved_before_tile_sizes_loads_with_defaults()
    {
        var path = Path.Combine(Path.GetTempPath(), $"ps-layout-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, """{ "version": 1, "groups": [ { "id": "g", "name": "G", "column": 0, "order": 0, "tiles": ["A"] } ] }""");
            var loaded = JsonStore.LoadOrDefault(path, () => new LayoutDocument());
            Assert.Equal("A", Tiles(loaded, "g"));
            Assert.Empty(loaded.TileSizes);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
