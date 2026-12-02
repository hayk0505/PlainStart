using PlainStart.Core.Settings;

namespace PlainStart.Tests.Settings;

public class InstallInfoTests
{
    const string Exe = @"C:\Users\User\AppData\Local\Programs\PlainStart\PlainStart.exe";

    [Theory]
    [InlineData(@"D:\Backup\PlainStart-Setup.exe", true)]
    [InlineData(@"D:\Backup\plainstart-setup (1).exe", true)]
    [InlineData(Exe, false)]
    [InlineData(null, false)]
    public void Setup_exe_is_recognised_by_name(string? path, bool expected) => Assert.Equal(expected, InstallInfo.IsSetupExe(path));

    [Fact]
    public void Uninstall_entry_points_back_at_the_installed_exe()
    {
        var v = InstallInfo.UninstallValues(Exe, "1.0.0", 45_000);
        Assert.Equal("PlainStart", v["DisplayName"]);
        Assert.Equal("1.0.0", v["DisplayVersion"]);
        Assert.Equal(Exe, v["DisplayIcon"]);
        Assert.Equal(@"C:\Users\User\AppData\Local\Programs\PlainStart", v["InstallLocation"]);
        Assert.Equal("\"" + Exe + "\" --uninstall", v["UninstallString"]);
        Assert.Equal("\"" + Exe + "\" --uninstall --quiet", v["QuietUninstallString"]);
        Assert.Equal(1, v["NoModify"]);
        Assert.Equal(1, v["NoRepair"]);
        Assert.Equal(45_000, v["EstimatedSize"]);
    }

    [Fact]
    public void Pin_verb_keys_cover_folders_and_files() =>
        Assert.Equal(new[] { @"Software\Classes\Directory\shell\PlainStart.Pin", @"Software\Classes\Drive\shell\PlainStart.Pin",
                             @"Software\Classes\*\shell\PlainStart.Pin" },
                     InstallInfo.PinVerbKeys);

    [Fact]
    public void Pin_verb_values()
    {
        var v = InstallInfo.PinVerbValues(@"C:\P\PlainStart.exe");
        Assert.Equal("Pin to PlainStart", v["MUIVerb"]);
        Assert.Equal(@"C:\P\PlainStart.exe", v["Icon"]);
        Assert.Equal("Document", v["MultiSelectModel"]);
        Assert.Equal("", v["NeverDefault"]); // never becomes the double-click action of a file type
        Assert.Equal(4, v.Count);
    }

    [Fact]
    public void Command_quotes_the_path() =>
        Assert.Equal("\"C:\\P\\PlainStart.exe\" --pin \"%1\"", InstallInfo.PinVerbCommand(@"C:\P\PlainStart.exe"));

    [Theory]
    [InlineData(@"C:\x\PlainStart.exe", true)]
    [InlineData(@"D:\Backup\PlainStart-Setup.exe", true)]
    [InlineData(@"C:\x\PlainStart.exe.FriendlyAppName", true)]
    [InlineData(@"C:\x\NotPlainStart.exe", false)]
    [InlineData(@"C:\x\PlainStartHelper.dll", false)]
    public void Names_a_PlainStart_program(string value, bool expected) => Assert.Equal(expected, InstallInfo.NamesPlainStartExe(value));
}
