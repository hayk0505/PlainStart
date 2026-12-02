namespace PlainStart.Core.Storage;

/// <summary>Per-user locations PlainStart writes to. Nothing else is created on disk.</summary>
public static class AppPaths
{
    public static string DataDir { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PlainStart");

    public static string SettingsFile => Path.Combine(DataDir, "settings.json");
    public static string LayoutFile => Path.Combine(DataDir, "layout.json");
    public static string UsageFile => Path.Combine(DataDir, "usage.json");
    public static string LogFile => Path.Combine(DataDir, "plainstart.log");
    /// <summary>Internet Shortcuts made by "Pin website…".</summary>
    public static string WebsitesDir => Path.Combine(DataDir, "Websites");
}
