using PlainStart.Core.Catalog;

namespace PlainStart.Tests.Catalog;

public class PathKindCacheTests
{
    [Fact]
    public void First_lookup_guesses_without_probing()
    {
        var probed = 0;
        var cache = new PathKindCache(_ => { probed++; return PathKind.Missing; });
        Assert.Equal(PathKind.Folder, cache.Get(@"Z:\Photos"));
        Assert.Equal(PathKind.File, cache.Get(@"Z:\Docs\budget.xlsx"));
        Assert.Equal(0, probed);
        Assert.True(cache.HasPending);
    }

    [Fact]
    public void Probing_in_the_background_updates_and_reports_changes()
    {
        var cache = new PathKindCache(_ => PathKind.Missing);
        cache.Get(@"Z:\Photos");
        var changed = 0;
        cache.Changed += () => changed++;
        cache.ProbePending();
        Assert.Equal(PathKind.Missing, cache.Get(@"Z:\Photos"));
        Assert.Equal(1, changed);
        Assert.False(cache.HasPending);
    }

    [Fact]
    public void Confirming_the_guess_raises_no_change()
    {
        var cache = new PathKindCache(_ => PathKind.Folder);
        cache.Get(@"D:\Projects");
        var changed = 0;
        cache.Changed += () => changed++;
        cache.ProbePending();
        Assert.Equal(0, changed);
    }

    [Fact]
    public void Invalidate_reprobes_known_paths_keeping_old_values_meanwhile()
    {
        var kind = PathKind.Folder;
        var cache = new PathKindCache(_ => kind);
        cache.Get(@"D:\Projects");
        cache.ProbePending();
        kind = PathKind.Missing; // the drive went away
        cache.InvalidateAll();
        Assert.Equal(PathKind.Folder, cache.Get(@"D:\Projects"));
        cache.ProbePending();
        Assert.Equal(PathKind.Missing, cache.Get(@"D:\Projects"));
    }

    [Fact]
    public void Paths_compare_case_insensitively()
    {
        var probed = 0;
        var cache = new PathKindCache(_ => { probed++; return PathKind.Folder; });
        cache.Get(@"D:\Projects");
        cache.Get(@"d:\projects");
        cache.ProbePending();
        Assert.Equal(1, probed);
    }

    [Fact]
    public void A_throwing_probe_counts_as_missing()
    {
        var cache = new PathKindCache(_ => throw new IOException("network"));
        cache.Get(@"\\nas\share");
        cache.ProbePending();
        Assert.Equal(PathKind.Missing, cache.Get(@"\\nas\share"));
    }
}
