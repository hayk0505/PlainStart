using PlainStart.Core.Usage;

namespace PlainStart.Tests.Usage;

public class UsageRulesTests
{
    static readonly DateTimeOffset t0 = new(2026, 11, 25, 12, 0, 0, TimeSpan.Zero);

    static UsageData Scores(params (string key, double score)[] apps)
    {
        var d = new UsageData();
        foreach (var (key, score) in apps)
            d.Apps[key] = new AppUsage { Score = score, ScoreUpdatedAt = t0, FirstSeen = t0.AddDays(-100) };
        return d;
    }

    static UsageData FirstSeen(params (string key, DateTimeOffset firstSeen)[] apps)
    {
        var d = new UsageData { InitializedAt = t0.AddDays(-200) };
        foreach (var (key, seen) in apps)
            d.Apps[key] = new AppUsage { FirstSeen = seen };
        return d;
    }

    static HashSet<string> Set(params string[] keys) => new(keys, StringComparer.OrdinalIgnoreCase);

    static Dictionary<string, DateTimeOffset?> Map(params (string key, DateTimeOffset? date)[] apps) =>
        apps.ToDictionary(a => a.key, a => a.date);

    [Fact]
    public void Score_halves_every_14_days() =>
        Assert.Equal(2, UsageRules.CurrentScore(new AppUsage { Score = 4, ScoreUpdatedAt = t0 }, t0.AddDays(14)), 9);

    [Fact]
    public void Launch_adds_one_to_decayed_score_and_marks_launched()
    {
        var d = new UsageData();
        d.Apps["a"] = new AppUsage { Score = 2, ScoreUpdatedAt = t0, FirstSeen = t0 };
        UsageRules.RecordLaunch(d, "A", t0.AddDays(14));
        Assert.Equal(2, d.Apps["a"].Score, 9);
        Assert.True(d.Apps["a"].Launched);
    }

    [Fact]
    public void Launch_of_unknown_app_creates_entry()
    {
        var d = new UsageData();
        UsageRules.RecordLaunch(d, "new", t0);
        Assert.Equal(1, d.Apps["new"].Score, 9);
        Assert.Equal(t0, d.Apps["new"].FirstSeen);
    }

    [Fact]
    public void Suggested_top4_installed_with_score()
    {
        var d = Scores(("a", 5), ("b", 4), ("c", 3), ("d", 2), ("e", 1), ("f", 0));
        var installed = Set("a", "c", "d", "e", "f");
        Assert.Equal(new[] { "a", "c", "d", "e" }, UsageRules.Suggested(d, installed, t0));
    }

    [Fact]
    public void First_observation_uses_real_dates_unknown_is_old()
    {
        var d = new UsageData();
        UsageRules.ObserveCatalog(d, Map(("a", t0.AddDays(-2)), ("b", null)), t0);
        Assert.Equal(t0.AddDays(-2), d.Apps["a"].FirstSeen);
        Assert.Equal(DateTimeOffset.UnixEpoch, d.Apps["b"].FirstSeen);
        Assert.Equal(t0, d.InitializedAt);
    }

    [Fact]
    public void Later_observation_new_app_is_now_existing_unchanged()
    {
        var d = new UsageData();
        UsageRules.ObserveCatalog(d, Map(("a", t0.AddDays(-30))), t0);
        UsageRules.ObserveCatalog(d, Map(("a", t0.AddDays(1)), ("c", t0.AddDays(-400))), t0.AddDays(1));
        Assert.Equal(t0.AddDays(-30), d.Apps["a"].FirstSeen);
        Assert.Equal(t0.AddDays(1), d.Apps["c"].FirstSeen);
    }

    [Fact]
    public void Launched_before_catalog_seen_keeps_real_date_on_first_run()
    {
        var d = new UsageData();
        UsageRules.RecordLaunch(d, "a", t0);
        UsageRules.ObserveCatalog(d, Map(("a", t0.AddDays(-50))), t0);
        Assert.Equal(t0.AddDays(-50), d.Apps["a"].FirstSeen);
    }

    [Fact]
    public void RecentlyInstalled_newest5_excludes_unknown_and_uninstalled()
    {
        var d = FirstSeen(("a", t0.AddDays(-1)), ("b", t0.AddDays(-2)), ("c", t0.AddDays(-3)), ("d", t0.AddDays(-4)),
                          ("e", t0.AddDays(-5)), ("f", t0.AddDays(-6)), ("g", DateTimeOffset.UnixEpoch), ("h", t0.AddDays(-7)));
        var installed = Set("a", "c", "d", "e", "f", "g", "h");
        Assert.Equal(new[] { "a", "c", "d", "e", "f" }, UsageRules.RecentlyInstalled(d, installed));
    }

    [Theory]
    [InlineData(3, false, true)]
    [InlineData(3, true, false)]
    [InlineData(8, false, false)]
    public void IsNew(int daysAgo, bool launched, bool expected)
    {
        var d = new UsageData { InitializedAt = t0.AddDays(-30) };
        d.Apps["a"] = new AppUsage { FirstSeen = t0.AddDays(-daysAgo), Launched = launched };
        Assert.Equal(expected, UsageRules.IsNew(d, "a", t0));
    }

    [Fact]
    public void Apps_present_at_first_run_are_not_new()
    {
        // A freshly reinstalled PC: everything was installed yesterday, before PlainStart first ran.
        var d = new UsageData();
        UsageRules.ObserveCatalog(d, Map(("a", t0.AddDays(-1))), t0);
        Assert.False(UsageRules.IsNew(d, "a", t0.AddHours(1)));
        Assert.Equal(new[] { "a" }, UsageRules.RecentlyInstalled(d, Set("a")));
    }

    [Fact]
    public void App_installed_after_first_run_is_new()
    {
        var d = new UsageData();
        UsageRules.ObserveCatalog(d, Map(("a", t0.AddDays(-1))), t0);
        UsageRules.ObserveCatalog(d, Map(("a", t0.AddDays(-1)), ("b", null)), t0.AddDays(2));
        Assert.True(UsageRules.IsNew(d, "b", t0.AddDays(3)));
    }

    [Fact]
    public void IsNew_unknown_app_is_false() => Assert.False(UsageRules.IsNew(new UsageData(), "x", t0));
}
