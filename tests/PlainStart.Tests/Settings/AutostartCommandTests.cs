using PlainStart.Core.Settings;

namespace PlainStart.Tests.Settings;

public class AutostartCommandTests
{
    [Fact]
    public void Quotes_path_and_starts_in_background() =>
        Assert.Equal("\"C:\\Users\\User\\AppData\\Local\\Programs\\PlainStart\\PlainStart.exe\" --background",
                     AutostartCommand.For(@"C:\Users\User\AppData\Local\Programs\PlainStart\PlainStart.exe"));

    [Theory]
    [InlineData("\"C:\\P\\PlainStart.exe\" --background", @"C:\P\PlainStart.exe", true)]
    [InlineData("\"c:\\p\\plainstart.exe\" --background", @"C:\P\PlainStart.exe", true)]
    [InlineData("\"C:\\Old\\PlainStart.exe\" --background", @"C:\P\PlainStart.exe", false)]
    public void PointsTo(string command, string exe, bool expected) => Assert.Equal(expected, AutostartCommand.PointsTo(command, exe));
}
