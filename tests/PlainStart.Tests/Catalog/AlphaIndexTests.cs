using PlainStart.Core.Catalog;

namespace PlainStart.Tests.Catalog;

public class AlphaIndexTests
{
    static AppEntry[] Apps(params (string name, string? folder)[] apps) =>
        apps.Select(a => new AppEntry(a.name, a.name, a.folder, null, null, false)).ToArray();

    [Theory]
    [InlineData("Adobe Express", "A")]
    [InlineData("7-Zip", "#")]
    [InlineData("éclair", "E")]
    [InlineData("Яндекс Музыка", "Я")]
    [InlineData("  calculator", "C")]
    [InlineData("", "#")]
    public void HeaderFor(string name, string header) => Assert.Equal(header, AlphaIndex.HeaderFor(name));

    [Fact]
    public void Sections_hash_then_latin_then_other_scripts() =>
        Assert.Equal(new[] { "#", "A", "C", "Я" },
                     AlphaIndex.Build(Apps(("Яндекс Музыка", null), ("Calculator", null), ("7-Zip", null), ("Adobe Express", null)))
                               .Select(s => s.Header));

    [Fact]
    public void Folders_are_items_sorted_with_apps()
    {
        var s = AlphaIndex.Build(Apps(("Camera", null), ("Contoso Scan", "Contoso"), ("Contoso Quick Menu", "Contoso"), ("Calculator", null)))
                          .Single(x => x.Header == "C");
        Assert.Equal(new[] { "Calculator", "Camera", "Contoso" }, s.Items.Select(i => i.SortName));
        Assert.Equal(2, ((FolderItem)s.Items[2]).Apps.Count);
    }

    [Fact]
    public void Folder_apps_are_sorted()
    {
        var folder = (FolderItem)AlphaIndex.Build(Apps(("Zed", "Tools"), ("Alpha", "Tools"))).Single().Items.Single();
        Assert.Equal(new[] { "Alpha", "Zed" }, folder.Apps.Select(a => a.DisplayName));
    }
}
