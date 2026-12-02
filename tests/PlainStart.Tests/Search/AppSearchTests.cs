using PlainStart.Core.Search;

namespace PlainStart.Tests.Search;

public class AppSearchTests
{
    static string[] Rank(string[] names, string query, Func<string, double>? score = null) =>
        AppSearch.Rank(names, query, n => n, score ?? (_ => 0)).ToArray();

    [Fact]
    public void Prefix_then_word_then_substring() =>
        Assert.Equal(new[] { "Command Prompt", "Copilot", "Visual Studio Code", "Decoder" },
                     Rank(new[] { "Command Prompt", "Copilot", "Visual Studio Code", "Decoder", "Microsoft Edge" }, "co"));

    [Fact]
    public void Score_breaks_ties() =>
        Assert.Equal(new[] { "Copilot", "Command Prompt" },
                     Rank(new[] { "Command Prompt", "Copilot" }, "co", score: n => n == "Copilot" ? 5 : 0));

    [Fact]
    public void Case_and_diacritics_insensitive()
    {
        Assert.Equal(new[] { "Éclair" }, Rank(new[] { "Éclair", "Notepad" }, "ECL"));
        Assert.Equal(new[] { "Яндекс Музыка" }, Rank(new[] { "Яндекс Музыка" }, "ян"));
    }

    [Fact]
    public void Word_match_after_punctuation() =>
        Assert.Equal(new[] { "Paint (Preview)" }, Rank(new[] { "Paint (Preview)", "Notepad" }, "prev"));

    [Fact]
    public void Query_is_trimmed() => Assert.Equal(new[] { "Notepad" }, Rank(new[] { "Notepad" }, "  note "));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_query_returns_nothing(string q) => Assert.Empty(Rank(new[] { "Notepad" }, q));
}
