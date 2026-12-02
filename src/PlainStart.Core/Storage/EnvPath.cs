namespace PlainStart.Core.Storage;

/// <summary>
/// App keys are either AppsFolder parsing names (AUMIDs) or shortcut paths stored with
/// environment variables unexpanded, e.g. <c>%APPDATA%\...\File Explorer.lnk</c>.
/// </summary>
public static class EnvPath
{
    static readonly string[] CollapsibleVariables = ["LOCALAPPDATA", "APPDATA", "ALLUSERSPROFILE", "PROGRAMDATA", "USERPROFILE"];

    public static bool IsPathKey(string key) =>
        key.Contains('\\') || key.StartsWith('%') || (key.Length > 1 && key[1] == ':');

    public static string Expand(string key) => Environment.ExpandEnvironmentVariables(key);

    public static string Collapse(string path)
    {
        var candidates = CollapsibleVariables
            .Select(name => (name, value: Environment.GetEnvironmentVariable(name)?.TrimEnd('\\')))
            .Where(c => !string.IsNullOrEmpty(c.value))
            .OrderByDescending(c => c.value!.Length);

        foreach (var (name, value) in candidates)
        {
            if (path.Length > value!.Length
                && path.StartsWith(value, StringComparison.OrdinalIgnoreCase)
                && path[value.Length] == '\\')
                return "%" + name + "%" + path[value.Length..];
        }
        return path;
    }
}
