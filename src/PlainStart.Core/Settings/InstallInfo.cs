using System.Text.RegularExpressions;

namespace PlainStart.Core.Settings;

/// <summary>What the built-in installer writes, and how PlainStart's own files are recognised.</summary>
public static partial class InstallInfo
{
    /// <summary>Per-user "Installed apps" entry (no admin rights needed).</summary>
    public const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\PlainStart";

    /// <summary>A copy named PlainStart-Setup*.exe installs itself when started.</summary>
    public static bool IsSetupExe(string? path) =>
        Path.GetFileName(path ?? "").StartsWith("PlainStart-Setup", StringComparison.OrdinalIgnoreCase);

    public static IReadOnlyDictionary<string, object> UninstallValues(string exePath, string version, int sizeKb) =>
        new Dictionary<string, object>
        {
            ["DisplayName"] = "PlainStart",
            ["DisplayVersion"] = version,
            ["Publisher"] = "PlainStart (personal build)",
            ["DisplayIcon"] = exePath,
            ["InstallLocation"] = Path.GetDirectoryName(exePath)!,
            ["UninstallString"] = $"\"{exePath}\" --uninstall",
            ["QuietUninstallString"] = $"\"{exePath}\" --uninstall --quiet",
            ["NoModify"] = 1,
            ["NoRepair"] = 1,
            ["EstimatedSize"] = sizeKb,
        };

    /// <summary>
    /// "Pin to PlainStart" in Explorer's classic right-click menu (Show more options), for folders
    /// and files. A per-user registry verb: Explorer just runs PlainStart.exe; nothing loads into Explorer.
    /// </summary>
    public static IReadOnlyList<string> PinVerbKeys { get; } =
    [
        @"Software\Classes\Directory\shell\PlainStart.Pin",
        @"Software\Classes\Drive\shell\PlainStart.Pin",
        @"Software\Classes\*\shell\PlainStart.Pin",
    ];

    public static IReadOnlyDictionary<string, string> PinVerbValues(string exePath) =>
        new Dictionary<string, string>
        {
            ["MUIVerb"] = "Pin to PlainStart",
            ["Icon"] = exePath,
            ["MultiSelectModel"] = "Document", // one PlainStart --pin per selected item
            ["NeverDefault"] = "",             // never the double-click action of a file type
        };

    public static string PinVerbCommand(string exePath) => $"\"{exePath}\" --pin \"%1\"";

    /// <summary>True for a path or cache value naming PlainStart.exe or PlainStart-Setup*.exe.</summary>
    public static bool NamesPlainStartExe(string value) => PlainStartExe().IsMatch(value);

    [GeneratedRegex(@"(^|\\)PlainStart(-Setup[^\\]*)?\.exe(\.|""|$)", RegexOptions.IgnoreCase)]
    private static partial Regex PlainStartExe();
}
