using PlainStart.Core.Catalog;

namespace PlainStart.Tests.Catalog;

public class AppCatalogIndexTests
{
    static AppCatalogIndex Index(params AppEntry[] apps) => new(apps);

    [Fact]
    public void Resolve_by_key_case_insensitive() =>
        Assert.NotNull(Index(new AppEntry("A!App", "A", null, null, "A!App", true)).Resolve("a!app"));

    [Fact]
    public void Resolve_by_expanded_shortcut_path()
    {
        var p = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData) + @"\x.lnk";
        Assert.NotNull(Index(new AppEntry("K", "X", null, p, null, false)).Resolve(@"%APPDATA%\x.lnk"));
    }

    [Fact]
    public void Resolve_by_aumid() =>
        Assert.NotNull(Index(new AppEntry(@"C:\P\x.lnk", "X", null, @"C:\P\x.lnk", "Vendor.X", false)).Resolve("vendor.x"));

    [Fact]
    public void Resolve_builtin_windows_start() => Assert.Same(AppCatalogIndex.WindowsStart, Index().Resolve("builtin:windows-start"));

    [Fact]
    public void Builtin_is_not_listed() => Assert.Empty(Index().Apps);

    [Fact]
    public void Resolve_missing_returns_null() => Assert.Null(Index().Resolve("Gone.App_123!App"));

    // ---- pinned folders and files ----

    static AppCatalogIndex WithProbe(Func<string, PathKind> probe, params AppEntry[] apps) => new(apps, probe);

    [Fact]
    public void Existing_folder_resolves_as_named_folder()
    {
        var e = WithProbe(_ => PathKind.Folder).Resolve(@"D:\Projects");
        Assert.NotNull(e);
        Assert.Equal(AppEntryKind.Folder, e!.Kind);
        Assert.Equal("Projects", e.DisplayName);
        Assert.Equal(@"D:\Projects", e.ShortcutPath);
    }

    [Fact]
    public void Existing_file_resolves_with_file_name()
    {
        var e = WithProbe(_ => PathKind.File).Resolve(@"D:\Docs\budget.xlsx");
        Assert.Equal((AppEntryKind.File, "budget.xlsx"), (e!.Kind, e.DisplayName));
    }

    [Fact]
    public void Shortcut_file_name_drops_lnk() =>
        Assert.Equal("Tools", WithProbe(_ => PathKind.File).Resolve(@"C:\Users\User\Desktop\Tools.lnk")!.DisplayName);

    [Fact]
    public void Drive_root_resolves_with_drive_name() =>
        Assert.Equal("D:", WithProbe(_ => PathKind.Folder).Resolve(@"D:\")!.DisplayName);

    [Fact]
    public void Missing_path_resolves_to_null() => Assert.Null(WithProbe(_ => PathKind.Missing).Resolve(@"D:\Gone"));

    [Fact]
    public void Catalog_entry_wins_over_probe()
    {
        var probed = false;
        var index = WithProbe(_ => { probed = true; return PathKind.File; },
            new AppEntry(@"C:\P\x.lnk", "X app", null, @"C:\P\x.lnk", null, false));
        Assert.Equal("X app", index.Resolve(@"C:\P\x.lnk")!.DisplayName);
        Assert.False(probed);
    }

    [Fact]
    public void Collapsed_key_is_expanded_before_probing()
    {
        string? seen = null;
        WithProbe(p => { seen = p; return PathKind.Folder; }).Resolve(@"%USERPROFILE%\Docs");
        Assert.Equal(Environment.GetEnvironmentVariable("USERPROFILE") + @"\Docs", seen);
    }

    [Fact]
    public void Unc_paths_go_through_the_probe()
    {
        var e = WithProbe(_ => PathKind.Folder).Resolve(@"\\server\share\x");
        Assert.Equal((AppEntryKind.Folder, "x"), (e!.Kind, e.DisplayName));
        Assert.Null(WithProbe(_ => PathKind.Missing).Resolve(@"\\server\share\x"));
    }

    [Fact]
    public void WithProbe_keeps_apps_and_uses_the_new_probe()
    {
        var index = Index(new AppEntry("A!App", "A", null, null, "A!App", true)).WithProbe(_ => PathKind.Folder);
        Assert.NotNull(index.Resolve("a!app"));
        Assert.Equal(AppEntryKind.Folder, index.Resolve(@"D:\X")!.Kind);
    }

    // Windows' own "Pin to Start" on a folder adds Start Menu\Programs\Projects.lnk, and AppsFolder then
    // lists the folder itself, keyed by its path. Pinned from Explorer it must still be a folder tile.
    const string StartMenu = @"C:\Users\User\AppData\Roaming\Microsoft\Windows\Start Menu\Programs";

    [Fact]
    public void Catalog_entry_for_a_folder_resolves_as_named_folder()
    {
        var index = WithProbe(_ => PathKind.Folder,
            new AppEntry(@"D:\Projects", "Projects", null, StartMenu + @"\Projects.lnk", null, false));
        var e = index.Resolve(@"D:\Projects");
        Assert.Equal((AppEntryKind.Folder, "Projects", @"D:\Projects"), (e!.Kind, e.DisplayName, e.ShortcutPath));
    }

    [Fact]
    public void Catalog_entry_for_a_document_resolves_as_named_file()
    {
        var index = WithProbe(_ => PathKind.File,
            new AppEntry(@"D:\Docs\notes.txt", "notes", null, StartMenu + @"\notes.lnk", null, false));
        var e = index.Resolve(@"D:\Docs\notes.txt");
        Assert.Equal((AppEntryKind.File, "notes.txt"), (e!.Kind, e.DisplayName));
    }

    [Fact]
    public void Catalog_entry_for_a_program_path_stays_an_app()
    {
        var probed = false;
        var index = WithProbe(_ => { probed = true; return PathKind.File; },
            new AppEntry(@"C:\Tools\tool.exe", "Tool", null, StartMenu + @"\Tool.lnk", null, false));
        var e = index.Resolve(@"C:\Tools\tool.exe");
        Assert.Equal((AppEntryKind.App, "Tool"), (e!.Kind, e.DisplayName));
        Assert.False(probed);
    }

    [Fact]
    public void Catalog_entry_for_a_missing_folder_is_hidden_like_a_pinned_path() =>
        Assert.Null(WithProbe(_ => PathKind.Missing,
            new AppEntry(@"E:\Gone", "Gone", null, StartMenu + @"\Gone.lnk", null, false)).Resolve(@"E:\Gone"));

    [Fact]
    public void Non_path_keys_are_not_probed()
    {
        var probed = false;
        Assert.Null(WithProbe(_ => { probed = true; return PathKind.Folder; }).Resolve("Gone.App_123!App"));
        Assert.False(probed);
    }
}
