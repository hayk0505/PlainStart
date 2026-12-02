using PlainStart.Core.Storage;

namespace PlainStart.Tests.Storage;

public class EnvPathTests
{
    [Fact]
    public void Expand_appdata() =>
        Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "x.lnk"),
                     EnvPath.Expand(@"%APPDATA%\x.lnk"));

    [Fact]
    public void Collapse_uses_longest_prefix()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        Assert.Equal(@"%LOCALAPPDATA%\a\b.lnk", EnvPath.Collapse(local + @"\a\b.lnk"));
    }

    [Fact]
    public void Collapse_allusersprofile() =>
        Assert.Equal(@"%ALLUSERSPROFILE%\Microsoft\x.lnk",
                     EnvPath.Collapse(Environment.GetEnvironmentVariable("ALLUSERSPROFILE") + @"\Microsoft\x.lnk"));

    [Fact]
    public void Collapse_leaves_unknown_paths_alone() =>
        Assert.Equal(@"D:\Tools\x.lnk", EnvPath.Collapse(@"D:\Tools\x.lnk"));

    [Theory]
    [InlineData("Microsoft.Paint_8wekyb3d8bbwe!App", false)]
    [InlineData("Microsoft.VisualStudioCode", false)]
    [InlineData("builtin:windows-start", false)]
    [InlineData(@"%APPDATA%\a.lnk", true)]
    [InlineData(@"C:\a.lnk", true)]
    public void IsPathKey(string key, bool expected) => Assert.Equal(expected, EnvPath.IsPathKey(key));
}
