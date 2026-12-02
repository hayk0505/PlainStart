using PlainStart.Core.Catalog;

namespace PlainStart.Tests.Catalog;

public class CatalogMergerTests
{
    static ShortcutInfo Sc(string path, string folder, string name, string? aumid = null, string? target = null) =>
        new(path, folder, name, aumid, target);

    [Fact]
    public void Packaged_item_without_shortcut_is_top_level()
    {
        var r = CatalogMerger.Merge(new[] { new ShellAppItem("Microsoft.Paint_8wekyb3d8bbwe!App", "Paint") }, []);
        Assert.Equal(new AppEntry("Microsoft.Paint_8wekyb3d8bbwe!App", "Paint", null, null, "Microsoft.Paint_8wekyb3d8bbwe!App", true), r.Single());
    }

    [Fact]
    public void Shortcut_matched_by_aumid_keeps_item_key_and_folder()
    {
        var r = CatalogMerger.Merge(
            new[] { new ShellAppItem("Microsoft.VisualStudioCode", "Visual Studio Code") },
            new[]
            {
                Sc(@"C:\P\Visual Studio Code\Visual Studio Code.lnk", "Visual Studio Code", "Visual Studio Code", aumid: "Microsoft.VisualStudioCode"),
                Sc(@"C:\P\Visual Studio Code\Other.lnk", "Visual Studio Code", "Other", target: @"C:\o.exe"),
            });
        var e = r.Single(x => x.Key == "Microsoft.VisualStudioCode");
        Assert.Equal("Visual Studio Code", e.Folder);
        Assert.Equal(@"C:\P\Visual Studio Code\Visual Studio Code.lnk", e.ShortcutPath);
        Assert.False(e.IsPackaged);
    }

    [Fact]
    public void Shortcut_matched_by_target_path() =>
        Assert.Single(CatalogMerger.Merge(new[] { new ShellAppItem(@"C:\Tools\x.exe", "X") },
                                          new[] { Sc(@"C:\P\X.lnk", "", "X tool", target: @"c:\tools\X.exe") }));

    [Fact]
    public void Shortcut_matched_by_resolved_known_folder_path()
    {
        var r = CatalogMerger.Merge(
            new[] { new ShellAppItem(@"{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\magnify.exe", "Magnifier", @"C:\Windows\System32\magnify.exe") },
            new[] { Sc(@"C:\P\Accessibility\Magnify.lnk", "Accessibility", "Magnify", target: @"C:\WINDOWS\system32\Magnify.exe") });
        var e = Assert.Single(r);
        Assert.Equal(@"{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\magnify.exe", e.Key);
        Assert.Equal(@"C:\P\Accessibility\Magnify.lnk", e.ShortcutPath);
    }

    [Fact]
    public void Shortcut_matched_by_display_name() =>
        Assert.Equal(@"C:\P\Moonlight.lnk",
                     CatalogMerger.Merge(
                         new[] { new ShellAppItem(@"{6D809377-6AF0-444B-8957-A3773F02200E}\Moonlight Game Streaming\Moonlight.exe", "Moonlight") },
                         new[] { Sc(@"C:\P\Moonlight.lnk", "", "Moonlight", target: @"C:\Program Files\Moonlight Game Streaming\Moonlight.exe") })
                         .Single().ShortcutPath);

    [Fact]
    public void Unmatched_shortcut_keyed_by_collapsed_path()
    {
        var p = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData) + @"\Microsoft\Windows\Start Menu\Programs\This PC.lnk";
        Assert.Equal(@"%APPDATA%\Microsoft\Windows\Start Menu\Programs\This PC.lnk",
                     CatalogMerger.Merge([], new[] { Sc(p, "", "This PC") }).Single().Key);
    }

    [Fact]
    public void Single_app_folder_is_flattened() =>
        Assert.Null(CatalogMerger.Merge([], new[] { Sc(@"C:\P\Solo\Solo.lnk", "Solo", "Solo", target: @"C:\s.exe") }).Single().Folder);

    [Fact]
    public void Nested_folder_uses_top_level_name() =>
        Assert.All(CatalogMerger.Merge([], new[]
                   {
                       Sc(@"C:\P\Contoso\U\a.lnk", @"Contoso\U", "A", target: @"C:\a.exe"),
                       Sc(@"C:\P\Contoso\b.lnk", "Contoso", "B", target: @"C:\b.exe"),
                   }),
                   e => Assert.Equal("Contoso", e.Folder));

    [Theory]
    [InlineData("Uninstall Foo", @"C:\unins000.exe")]
    [InlineData("Readme", @"C:\readme.txt")]
    [InlineData("Manual", @"C:\m.pdf")]
    [InlineData("Website", @"C:\w.url")]
    public void Non_apps_excluded(string name, string target) =>
        Assert.Empty(CatalogMerger.Merge([], new[] { Sc($@"C:\P\{name}.lnk", "", name, target: target) }));

    [Fact]
    public void Url_shortcut_files_excluded() =>
        Assert.Empty(CatalogMerger.Merge([], new[] { Sc(@"C:\P\Site.url", "", "Site") }));

    [Fact]
    public void Web_items_in_apps_folder_excluded() =>
        Assert.Empty(CatalogMerger.Merge(new[] { new ShellAppItem("https://example.com/", "Example") }, []));

    [Fact]
    public void Uninstall_items_in_apps_folder_excluded() =>
        Assert.Empty(CatalogMerger.Merge(new[] { new ShellAppItem(@"C:\x\unins000.exe", "Uninstall X") }, []));

    [Fact]
    public void Duplicate_shortcuts_to_same_item_merge() =>
        Assert.Single(CatalogMerger.Merge(new[] { new ShellAppItem("A!App", "A") },
                                          new[] { Sc(@"C:\P1\A.lnk", "", "A", aumid: "A!App"), Sc(@"C:\P2\A.lnk", "", "A", aumid: "a!app") }));

    [Fact]
    public void Duplicate_apps_folder_items_merge() =>
        Assert.Single(CatalogMerger.Merge(new[] { new ShellAppItem("A!App", "A"), new ShellAppItem("a!app", "A") }, []));
}
