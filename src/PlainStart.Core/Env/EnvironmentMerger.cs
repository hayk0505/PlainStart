namespace PlainStart.Core.Env;

/// <summary>
/// Combines machine and user environment variables the way Explorer does, so apps launched from a
/// long-running PlainStart see PATH changes made after it started.
/// </summary>
public static class EnvironmentMerger
{
    public static IReadOnlyDictionary<string, string> Merge(IReadOnlyDictionary<string, string> machine, IReadOnlyDictionary<string, string> user)
    {
        var result = new Dictionary<string, string>(machine, StringComparer.OrdinalIgnoreCase);
        foreach (var (name, value) in user)
        {
            if (string.Equals(name, "Path", StringComparison.OrdinalIgnoreCase))
            {
                var machinePath = result.TryGetValue(name, out var m) ? m : "";
                var key = result.Keys.FirstOrDefault(k => string.Equals(k, "Path", StringComparison.OrdinalIgnoreCase)) ?? name;
                result[key] = JoinPath(machinePath, value);
            }
            else
            {
                result[name] = value;
            }
        }

        var pathKey = result.Keys.FirstOrDefault(k => string.Equals(k, "Path", StringComparison.OrdinalIgnoreCase));
        if (pathKey is not null)
            result[pathKey] = JoinPath(result[pathKey], "");
        return result;
    }

    static string JoinPath(string a, string b) =>
        string.Join(';', $"{a};{b}".Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
}
