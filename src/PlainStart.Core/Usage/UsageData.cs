namespace PlainStart.Core.Usage;

/// <summary>usage.json: launch scores for Suggested, and when each app was first seen.</summary>
public sealed class UsageData
{
    Dictionary<string, AppUsage> _apps = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>When the catalog was first observed; null until the first run completes.</summary>
    public DateTimeOffset? InitializedAt { get; set; }

    public Dictionary<string, AppUsage> Apps
    {
        get => _apps;
        // JSON deserialization hands us a case-sensitive dictionary; keys are case-insensitive.
        set => _apps = new Dictionary<string, AppUsage>(value ?? [], StringComparer.OrdinalIgnoreCase);
    }
}

public sealed class AppUsage
{
    public double Score { get; set; }
    public DateTimeOffset ScoreUpdatedAt { get; set; }
    public DateTimeOffset FirstSeen { get; set; }
    public bool Launched { get; set; }
}
