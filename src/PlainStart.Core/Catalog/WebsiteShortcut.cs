namespace PlainStart.Core.Catalog;

/// <summary>
/// "Pin website…": a website is pinned as an Internet Shortcut (.url) file in PlainStart's data
/// folder. Windows then gives it the default browser's icon and opens it in that browser; PlainStart
/// itself never goes online.
/// </summary>
public static class WebsiteShortcut
{
    const int MaxNameLength = 80;
    static readonly string[] ReservedNames =
        ["CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
         "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"];

    /// <summary>An http(s) address as typed ("example.com" gets https://), or null if it isn't one.</summary>
    public static string? NormalizeUrl(string? input)
    {
        var text = input?.Trim();
        if (string.IsNullOrEmpty(text))
            return null;
        var typedScheme = text.Contains("://", StringComparison.Ordinal);
        if (!typedScheme)
            text = "https://" + text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
            || string.IsNullOrEmpty(uri.Host))
            return null;
        // Typed without a scheme, the host must look like one, so a typo ("gmail") or
        // "mailto:x@y.com" (read as a user name) doesn't become a broken tile.
        if (!typedScheme && (uri.UserInfo.Length > 0 || !LooksLikeHost(uri)))
            return null;
        // The shell reads .url files as ANSI: an international name is stored in its xn-- form.
        return new UriBuilder(uri) { Host = uri.IdnHost }.Uri.AbsoluteUri;
    }

    static bool LooksLikeHost(Uri uri) =>
        uri.Host.Contains('.') || uri.IsLoopback || !uri.IsDefaultPort
        || uri.HostNameType is UriHostNameType.IPv4 or UriHostNameType.IPv6;

    /// <summary>The address in an Internet Shortcut file, or null.</summary>
    public static string? ReadUrl(string path)
    {
        try
        {
            foreach (var line in File.ReadLines(path))
            {
                if (line.StartsWith("URL=", StringComparison.OrdinalIgnoreCase))
                    return line[4..].Trim() is { Length: > 0 } url ? url : null;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Missing or unreadable: no address to show.
        }
        return null;
    }

    /// <summary>A safe file name for the shortcut: the display name, or the site's host when blank.</summary>
    public static string FileNameFor(string? displayName, string url)
    {
        var name = displayName?.Trim();
        if (string.IsNullOrEmpty(name))
        {
            var host = Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.Host : "Website";
            name = host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? host[4..] : host;
        }
        var invalid = Path.GetInvalidFileNameChars();
        name = new string(name.Select(c => invalid.Contains(c) ? '-' : c).ToArray());
        if (name.Length > MaxNameLength)
            name = name[..MaxNameLength];
        name = name.TrimEnd('.', ' ');
        if (name.Length == 0)
            name = "Website";
        if (ReservedNames.Contains(name, StringComparer.OrdinalIgnoreCase))
            name += "-";
        return name + ".url";
    }

    /// <summary>Writes the shortcut into <paramref name="dir"/> without replacing another one; returns its path.</summary>
    public static string Create(string dir, string? displayName, string url)
    {
        Directory.CreateDirectory(dir);
        var file = FileNameFor(displayName, url);
        var stem = Path.GetFileNameWithoutExtension(file);
        var path = Path.Combine(dir, file);
        for (var i = 2; File.Exists(path); i++)
            path = Path.Combine(dir, $"{stem} ({i}).url");
        using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
        using (var writer = new StreamWriter(stream))
            writer.Write($"[InternetShortcut]\r\nURL={url}\r\n");
        return path;
    }
}
