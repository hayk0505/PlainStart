using PlainStart.Core.Diagnostics;

namespace PlainStart.Tests.Diagnostics;

public class ResilientTests
{
    [Fact]
    public void Item_that_throws_is_skipped_and_reported()
    {
        var errors = new List<string>();
        var result = Resilient.Select(new[] { "a", "bad", "c" },
            s => s == "bad" ? throw new UnauthorizedAccessException("denied") : s.ToUpperInvariant(),
            (item, ex) => errors.Add($"{item}:{ex.GetType().Name}"));
        Assert.Equal(new[] { "A", "C" }, result);
        Assert.Equal(new[] { "bad:UnauthorizedAccessException" }, errors);
    }

    [Fact]
    public void Null_results_are_dropped() =>
        Assert.Equal(new[] { "x" }, Resilient.Select(new[] { "x", "" }, s => s.Length == 0 ? null : s, (_, _) => { }));
}
