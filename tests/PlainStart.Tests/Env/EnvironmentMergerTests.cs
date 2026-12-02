using PlainStart.Core.Env;

namespace PlainStart.Tests.Env;

public class EnvironmentMergerTests
{
    [Fact]
    public void User_overrides_machine_and_path_concatenates()
    {
        var r = EnvironmentMerger.Merge(
            new Dictionary<string, string> { ["Path"] = @"C:\Windows", ["TEMP"] = @"C:\T" },
            new Dictionary<string, string> { ["PATH"] = @"C:\Users\User\bin", ["TEMP"] = @"C:\U" });
        Assert.Equal(@"C:\Windows;C:\Users\User\bin", r["Path"]);
        Assert.Equal(@"C:\U", r["TEMP"]);
    }

    [Fact]
    public void Empty_path_parts_are_skipped() =>
        Assert.Equal(@"C:\W",
                     EnvironmentMerger.Merge(new Dictionary<string, string> { ["Path"] = @"C:\W;" },
                                             new Dictionary<string, string> { ["Path"] = "" })["Path"]);

    [Fact]
    public void Keys_are_case_insensitive() =>
        Assert.Equal("2", EnvironmentMerger.Merge(new Dictionary<string, string> { ["Foo"] = "1" },
                                                  new Dictionary<string, string> { ["FOO"] = "2" })["foo"]);
}
