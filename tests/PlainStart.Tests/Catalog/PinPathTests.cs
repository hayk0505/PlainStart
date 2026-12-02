using PlainStart.Core.Catalog;

namespace PlainStart.Tests.Catalog;

public class PinPathTests
{
    [Theory]
    [InlineData("D:\"", @"D:\")]                    // "%1" with "D:\" arrives as D:" (backslash-quote escape)
    [InlineData(@"D:", @"D:\")]
    [InlineData(@"c:", @"c:\")]
    [InlineData(@"D:\", @"D:\")]
    [InlineData(@"D:\Projects\", @"D:\Projects")]
    [InlineData("\"D:\\Projects\"", @"D:\Projects")]
    [InlineData(@"  D:\Projects  ", @"D:\Projects")]
    [InlineData(@"D:\Проекты тест", @"D:\Проекты тест")]
    [InlineData(@"\\nas\share\x\", @"\\nas\share\x")]
    public void Normalize(string raw, string expected) => Assert.Equal(expected, PinPath.Normalize(raw));

    [Fact]
    public void Relative_paths_are_rejected() => Assert.Null(PinPath.Normalize(@"Projects\x"));

    [Fact]
    public void Empty_is_rejected() => Assert.Null(PinPath.Normalize("  "));
}
