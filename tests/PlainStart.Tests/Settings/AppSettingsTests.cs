using PlainStart.Core.Settings;

namespace PlainStart.Tests.Settings;

public class AppSettingsTests
{
    [Fact]
    public void Defaults()
    {
        var s = AppSettings.CreateDefault();
        Assert.True(s.OpenWithWinKey);
        Assert.True(s.OpenWithStartButton);
        Assert.Equal(5, s.TilesPerRow);
        Assert.Equal(980, s.MenuWidth);
        Assert.Equal(730, s.MenuHeight);
        Assert.Equal(new[] { "Moonlight.exe", "mstsc.exe", "msrdc.exe", "vmconnect.exe", "vmware.exe", "vmware-vmx.exe", "VirtualBoxVM.exe", "parsecd.exe" },
                     s.StandAsideProcesses);
        Assert.Equal(new[] { "Account", "Documents", "Downloads", "Music", "Pictures", "File Explorer", "Control Panel", "Settings", "How to use PlainStart", "PlainStart settings", "Power" },
                     s.Rail.Select(r => r.Label));
    }

    static List<RailItem> OlderRail(bool withSettingsItem = true)
    {
        var rail = AppSettings.CreateDefault().Rail.Where(r => r.Kind != RailKind.Help).ToList();
        if (!withSettingsItem)
            rail.RemoveAll(r => r.Kind == RailKind.PlainStartSettings);
        return rail;
    }

    [Fact]
    public void Normalize_adds_the_help_item_to_an_older_rail()
    {
        var s = new AppSettings { Rail = OlderRail() };
        s.Normalize();
        var kinds = s.Rail.Select(r => r.Kind).ToList();
        Assert.Equal(kinds.IndexOf(RailKind.PlainStartSettings) - 1, kinds.IndexOf(RailKind.Help));
        var help = s.Rail.Single(r => r.Kind == RailKind.Help);
        Assert.Equal("How to use PlainStart", help.Label);
        Assert.Equal("E897", help.Glyph);
    }

    [Fact]
    public void Normalize_adds_help_before_power_when_there_is_no_settings_item()
    {
        var s = new AppSettings { Rail = OlderRail(withSettingsItem: false) };
        s.Normalize();
        Assert.Equal(new[] { RailKind.Help, RailKind.Power }, s.Rail.TakeLast(2).Select(r => r.Kind));
    }

    [Fact]
    public void Normalize_does_not_add_help_twice()
    {
        var s = AppSettings.CreateDefault();
        s.Normalize();
        s.Normalize();
        Assert.Single(s.Rail, r => r.Kind == RailKind.Help);
    }

    [Fact]
    public void ShowPinInExplorer_defaults_on() => Assert.True(AppSettings.CreateDefault().ShowPinInExplorer);

    [Fact]
    public void Position_defaults_to_left_and_saves_as_text()
    {
        Assert.Equal(MenuPosition.Left, AppSettings.CreateDefault().Position);
        var path = Path.Combine(Path.GetTempPath(), "plainstart-tests", Guid.NewGuid().ToString("N"), "settings.json");
        PlainStart.Core.Storage.JsonStore.Save(path, new AppSettings { Position = MenuPosition.Center });
        Assert.Contains("\"position\": \"Center\"", File.ReadAllText(path));
        Assert.Equal(MenuPosition.Center, PlainStart.Core.Storage.JsonStore.LoadOrDefault(path, AppSettings.CreateDefault).Position);
    }

    [Theory]
    [InlineData(2, 4)]
    [InlineData(9, 8)]
    [InlineData(6, 6)]
    public void Normalize_clamps_tiles_per_row(int input, int expected)
    {
        var s = AppSettings.CreateDefault();
        s.TilesPerRow = input;
        s.Normalize();
        Assert.Equal(expected, s.TilesPerRow);
    }

    [Fact]
    public void Normalize_restores_missing_lists()
    {
        var s = new AppSettings { StandAsideProcesses = null!, Rail = null! };
        s.Normalize();
        Assert.NotEmpty(s.StandAsideProcesses);
        Assert.Equal(AppSettings.CreateDefault().Rail.Select(r => r.Label), s.Rail.Select(r => r.Label));
    }

    [Fact]
    public void LockLayout_defaults_off_and_saves_as_lockLayout()
    {
        Assert.False(AppSettings.CreateDefault().LockLayout);
        var path = Path.Combine(Path.GetTempPath(), "plainstart-tests", Guid.NewGuid().ToString("N"), "settings.json");
        PlainStart.Core.Storage.JsonStore.Save(path, new AppSettings { LockLayout = true });
        Assert.Contains("\"lockLayout\": true", File.ReadAllText(path));
        Assert.True(PlainStart.Core.Storage.JsonStore.LoadOrDefault(path, AppSettings.CreateDefault).LockLayout);
    }

    [Fact]
    public void HelpSeen_defaults_off_and_saves_as_helpSeen()
    {
        Assert.False(AppSettings.CreateDefault().HelpSeen);
        var path = Path.Combine(Path.GetTempPath(), "plainstart-tests", Guid.NewGuid().ToString("N"), "settings.json");
        PlainStart.Core.Storage.JsonStore.Save(path, new AppSettings { HelpSeen = true });
        Assert.Contains("\"helpSeen\": true", File.ReadAllText(path));
        Assert.True(PlainStart.Core.Storage.JsonStore.LoadOrDefault(path, AppSettings.CreateDefault).HelpSeen);
    }

    [Fact]
    public void CurrentPage_defaults_to_0_saves_as_currentPage_and_negative_is_fixed()
    {
        Assert.Equal(0, AppSettings.CreateDefault().CurrentPage);
        var path = Path.Combine(Path.GetTempPath(), "plainstart-tests", Guid.NewGuid().ToString("N"), "settings.json");
        PlainStart.Core.Storage.JsonStore.Save(path, new AppSettings { CurrentPage = 2 });
        Assert.Contains("\"currentPage\": 2", File.ReadAllText(path));
        var s = new AppSettings { CurrentPage = -3 };
        s.Normalize();
        Assert.Equal(0, s.CurrentPage);
    }

    [Fact]
    public void BackgroundImage_defaults_to_none() => Assert.Null(AppSettings.CreateDefault().BackgroundImage);

    [Fact]
    public void Normalize_keeps_a_stored_background_name()
    {
        var s = new AppSettings { BackgroundImage = "background.webp" };
        s.Normalize();
        Assert.Equal("background.webp", s.BackgroundImage);
    }

    [Theory]
    [InlineData(@"C:\pics\a.jpg")]
    [InlineData(@"..\..\background.jpg")]
    [InlineData("notes.txt")]
    [InlineData("")]
    public void Normalize_drops_a_background_value_that_is_not_a_stored_name(string value)
    {
        var s = new AppSettings { BackgroundImage = value };
        s.Normalize();
        Assert.Null(s.BackgroundImage);
    }

    [Fact]
    public void BackgroundImage_saves_as_backgroundImage()
    {
        var path = Path.Combine(Path.GetTempPath(), "plainstart-tests", Guid.NewGuid().ToString("N"), "settings.json");
        PlainStart.Core.Storage.JsonStore.Save(path, new AppSettings { BackgroundImage = "background.png" });
        Assert.Contains("\"backgroundImage\": \"background.png\"", File.ReadAllText(path));
    }
}
