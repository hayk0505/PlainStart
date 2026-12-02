namespace PlainStart.Core.Usage;

/// <summary>Suggested (decaying launch counts), Recently installed and "New" labels.</summary>
public static class UsageRules
{
    public const double HalfLifeDays = 14;
    public const int NewDays = 7;

    public static double CurrentScore(AppUsage u, DateTimeOffset now)
    {
        var days = Math.Max(0, (now - u.ScoreUpdatedAt).TotalDays);
        return u.Score * Math.Pow(0.5, days / HalfLifeDays);
    }

    public static void RecordLaunch(UsageData d, string key, DateTimeOffset now)
    {
        if (!d.Apps.TryGetValue(key, out var u))
        {
            u = new AppUsage { FirstSeen = now };
            d.Apps[key] = u;
        }
        u.Score = CurrentScore(u, now) + 1;
        u.ScoreUpdatedAt = now;
        u.Launched = true;
    }

    /// <summary>
    /// First run: every app gets its real install date (unknown = old). Afterwards an app not yet
    /// known gets "now", and known apps keep their date, so updates never look like new installs.
    /// </summary>
    public static void ObserveCatalog(UsageData d, IEnumerable<KeyValuePair<string, DateTimeOffset?>> appsWithRealInstallDate, DateTimeOffset now)
    {
        var firstRun = d.InitializedAt is null;
        foreach (var (key, realDate) in appsWithRealInstallDate)
        {
            if (!d.Apps.TryGetValue(key, out var u))
            {
                u = new AppUsage();
                d.Apps[key] = u;
                u.FirstSeen = firstRun ? realDate ?? DateTimeOffset.UnixEpoch : now;
            }
            else if (firstRun)
            {
                u.FirstSeen = realDate ?? DateTimeOffset.UnixEpoch;
            }
        }
        d.InitializedAt ??= now;
    }

    public static IReadOnlyList<string> Suggested(UsageData d, IReadOnlySet<string> installed, DateTimeOffset now, int max = 4) =>
        d.Apps
            .Where(kv => installed.Contains(kv.Key))
            .Select(kv => (kv.Key, score: CurrentScore(kv.Value, now)))
            .Where(x => x.score > 1e-6)
            .OrderByDescending(x => x.score)
            .ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
            .Take(max)
            .Select(x => x.Key)
            .ToList();

    public static IReadOnlyList<string> RecentlyInstalled(UsageData d, IReadOnlySet<string> installed, int max = 5) =>
        d.Apps
            .Where(kv => installed.Contains(kv.Key) && kv.Value.FirstSeen > DateTimeOffset.UnixEpoch)
            .OrderByDescending(kv => kv.Value.FirstSeen)
            .ThenBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
            .Take(max)
            .Select(kv => kv.Key)
            .ToList();

    /// <summary>
    /// Installed in the last <see cref="NewDays"/> days, after PlainStart started tracking, and not
    /// launched yet. Apps that were already there on PlainStart's first run are never "New".
    /// </summary>
    public static bool IsNew(UsageData d, string key, DateTimeOffset now) =>
        d.InitializedAt is { } since
        && d.Apps.TryGetValue(key, out var u)
        && !u.Launched
        && u.FirstSeen >= since
        && now - u.FirstSeen <= TimeSpan.FromDays(NewDays);
}
