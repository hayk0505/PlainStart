using PlainStart.Core.Catalog;

namespace PlainStart.Tests.Catalog;

public class WebsiteShortcutTests
{
    [Theory]
    [InlineData("example.com", "https://example.com/")]
    [InlineData("  mail.google.com  ", "https://mail.google.com/")]
    [InlineData("https://example.com/a?b=1", "https://example.com/a?b=1")]
    [InlineData("http://intranet:8080", "http://intranet:8080/")]
    [InlineData("localhost:3000", "https://localhost:3000/")]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData("ftp://x.com", null)]
    [InlineData("file:///C:/x", null)]
    [InlineData("javascript:alert(1)", null)]
    [InlineData("not a url", null)]
    // Typed without a scheme, a host must look like one: a dot, localhost, an IP address or a port.
    [InlineData("gmail", null)]
    [InlineData("mailto:x@y.com", null)]
    [InlineData("localhost", "https://localhost/")]
    [InlineData("192.168.1.10", "https://192.168.1.10/")]
    [InlineData("nas:5000", "https://nas:5000/")]
    [InlineData("http://intranet/", "http://intranet/")]
    // The shell reads .url files as ANSI: international names are stored in their xn-- form.
    [InlineData("bücher.de/büro", "https://xn--bcher-kva.de/b%C3%BCro")]
    public void NormalizeUrl(string input, string? expected) => Assert.Equal(expected, WebsiteShortcut.NormalizeUrl(input));

    [Fact]
    public void ReadUrl_returns_the_address_of_a_shortcut()
    {
        var dir = Path.Combine(Path.GetTempPath(), "plainstart-tests", Guid.NewGuid().ToString("N"));
        var path = WebsiteShortcut.Create(dir, "Gmail", "https://mail.google.com/");
        Assert.Equal("https://mail.google.com/", WebsiteShortcut.ReadUrl(path));
    }

    [Fact]
    public void ReadUrl_without_an_address_or_file_is_null()
    {
        var dir = Path.Combine(Path.GetTempPath(), "plainstart-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var empty = Path.Combine(dir, "x.url");
        File.WriteAllText(empty, "[InternetShortcut]\r\n");
        Assert.Null(WebsiteShortcut.ReadUrl(empty));
        Assert.Null(WebsiteShortcut.ReadUrl(Path.Combine(dir, "missing.url")));
    }

    [Theory]
    [InlineData("Gmail", "https://mail.google.com/", "Gmail.url")]
    [InlineData("", "https://www.example.com/", "example.com.url")]
    [InlineData("  ", "https://news.ycombinator.com/", "news.ycombinator.com.url")]
    [InlineData("a/b:c?", "https://x.com/", "a-b-c-.url")]
    [InlineData("News...", "https://x.com/", "News.url")]
    [InlineData("CON", "https://x.com/", "CON-.url")]
    public void FileNameFor(string name, string url, string expected) => Assert.Equal(expected, WebsiteShortcut.FileNameFor(name, url));

    [Fact]
    public void FileNameFor_keeps_names_short()
    {
        var name = WebsiteShortcut.FileNameFor(new string('a', 300), "https://x.com/");
        Assert.True(name.Length <= 84, name);
        Assert.EndsWith(".url", name);
    }

    [Fact]
    public void Create_writes_an_internet_shortcut()
    {
        var dir = Path.Combine(Path.GetTempPath(), "plainstart-tests", Guid.NewGuid().ToString("N"), "Websites");

        var path = WebsiteShortcut.Create(dir, "Gmail", "https://mail.google.com/");

        Assert.Equal(Path.Combine(dir, "Gmail.url"), path);
        Assert.Equal("[InternetShortcut]\r\nURL=https://mail.google.com/\r\n", File.ReadAllText(path));
    }

    [Fact]
    public void Create_does_not_overwrite_a_website_with_the_same_name()
    {
        var dir = Path.Combine(Path.GetTempPath(), "plainstart-tests", Guid.NewGuid().ToString("N"));
        var first = WebsiteShortcut.Create(dir, "News", "https://a.com/");

        var second = WebsiteShortcut.Create(dir, "News", "https://b.com/");

        Assert.Equal(Path.Combine(dir, "News (2).url"), second);
        Assert.Contains("URL=https://a.com/", File.ReadAllText(first));
        Assert.Contains("URL=https://b.com/", File.ReadAllText(second));
    }
}
