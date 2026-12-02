namespace PlainStart.Core.Catalog;

/// <summary>Turns the path Explorer passes to "--pin" into the absolute path that gets pinned.</summary>
public static class PinPath
{
    /// <summary>
    /// Fixes the quirks of a command-line argument: Explorer's "%1" for a drive root ("D:\")
    /// arrives as <c>D:"</c> because <c>\"</c> reads as an escaped quote; a bare <c>D:</c> means the
    /// drive's current folder, not its root. Drive roots keep their backslash, other paths lose a
    /// trailing one. Returns null for empty or relative paths, which would otherwise resolve
    /// against PlainStart's own working folder.
    /// </summary>
    public static string? Normalize(string raw)
    {
        var p = (raw ?? "").Trim();
        if (p.EndsWith('"') && p.Length >= 2 && p[^2] == ':' && !p.StartsWith('"'))
            p = p[..^1] + "\\";                      // D:"  →  D:\
        p = p.Trim('"').Trim();
        if (p.Length == 0)
            return null;
        if (p.Length == 2 && p[1] == ':' && char.IsLetter(p[0]))
            p += "\\";                                // D:   →  D:\
        if (!Path.IsPathFullyQualified(p))
            return null;
        if (p.Length > 3)
            p = p.TrimEnd('\\');
        return p;
    }
}
