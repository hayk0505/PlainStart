namespace PlainStart.Core.Settings;

/// <summary>The command line stored in HKCU\...\Run\PlainStart.</summary>
public static class AutostartCommand
{
    public const string ValueName = "PlainStart";
    public const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static string For(string exePath) => $"\"{exePath}\" --background";

    /// <summary>True when an existing Run value starts this exe (case-insensitive).</summary>
    public static bool PointsTo(string command, string exePath) =>
        command.Trim().StartsWith($"\"{exePath}\"", StringComparison.OrdinalIgnoreCase);
}
