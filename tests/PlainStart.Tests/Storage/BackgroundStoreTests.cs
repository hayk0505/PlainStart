using PlainStart.Core.Storage;

namespace PlainStart.Tests.Storage;

public class BackgroundStoreTests
{
    static string NewTempDir() => Path.Combine(Path.GetTempPath(), "plainstart-tests", Guid.NewGuid().ToString("N"));

    static string WriteSource(string name, byte[] bytes)
    {
        var dir = NewTempDir();
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    static string[] BackgroundFiles(string dataDir) =>
        Directory.GetFiles(dataDir, "background.*").Select(Path.GetFileName).OrderBy(n => n).ToArray()!;

    [Theory]
    [InlineData("a.jpg", true)]
    [InlineData("B.JPEG", true)]
    [InlineData("c.Png", true)]
    [InlineData("d.bmp", true)]
    [InlineData("e.gif", true)]
    [InlineData("f.webp", true)]
    [InlineData("g.tiff", false)]
    [InlineData("h.txt", false)]
    [InlineData("noext", false)]
    public void IsSupported(string path, bool expected) => Assert.Equal(expected, BackgroundStore.IsSupported(path));

    [Theory]
    [InlineData("background.jpg", true)]
    [InlineData("BACKGROUND.PNG", true)]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("photo.jpg", false)]
    [InlineData(@"..\background.jpg", false)]
    [InlineData(@"C:\x\background.jpg", false)]
    [InlineData("background.txt", false)]
    public void IsStoredName(string? name, bool expected) => Assert.Equal(expected, BackgroundStore.IsStoredName(name));

    [Fact]
    public void Save_copies_under_background_name_with_lower_case_extension()
    {
        var source = WriteSource("Photo.JPG", [1, 2, 3]);
        var dataDir = NewTempDir();
        Directory.CreateDirectory(dataDir);

        var name = BackgroundStore.Save(source, dataDir);

        Assert.Equal("background.jpg", name);
        Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(Path.Combine(dataDir, "background.jpg")));
        Assert.True(File.Exists(source));
    }

    [Fact]
    public void Save_creates_the_data_folder_if_missing()
    {
        var source = WriteSource("a.png", [5]);
        var dataDir = NewTempDir();

        BackgroundStore.Save(source, dataDir);

        Assert.True(File.Exists(Path.Combine(dataDir, "background.png")));
    }

    [Fact]
    public void Save_replaces_an_earlier_picture_of_another_type()
    {
        var dataDir = NewTempDir();
        BackgroundStore.Save(WriteSource("a.png", [1]), dataDir);

        BackgroundStore.Save(WriteSource("b.jpg", [2]), dataDir);

        Assert.Equal(new[] { "background.jpg" }, BackgroundFiles(dataDir));
    }

    [Fact]
    public void Save_from_the_stored_copy_itself_keeps_the_picture()
    {
        var dataDir = NewTempDir();
        BackgroundStore.Save(WriteSource("a.jpg", [7, 8]), dataDir);

        var name = BackgroundStore.Save(Path.Combine(dataDir, "background.jpg"), dataDir);

        Assert.Equal("background.jpg", name);
        Assert.Equal(new byte[] { 7, 8 }, File.ReadAllBytes(Path.Combine(dataDir, "background.jpg")));
        Assert.Equal(new[] { "background.jpg" }, BackgroundFiles(dataDir));
    }

    [Fact]
    public void Save_leaves_other_files_alone()
    {
        var dataDir = NewTempDir();
        Directory.CreateDirectory(dataDir);
        File.WriteAllText(Path.Combine(dataDir, "settings.json"), "{}");

        BackgroundStore.Save(WriteSource("a.webp", [1]), dataDir);

        Assert.Equal("{}", File.ReadAllText(Path.Combine(dataDir, "settings.json")));
    }

    [Fact]
    public void Save_rejects_an_unsupported_type()
    {
        var source = WriteSource("notes.txt", [1]);
        Assert.Throws<ArgumentException>(() => BackgroundStore.Save(source, NewTempDir()));
    }

    [Fact]
    public void Clear_removes_every_background_file_and_nothing_else()
    {
        var dataDir = NewTempDir();
        Directory.CreateDirectory(dataDir);
        File.WriteAllBytes(Path.Combine(dataDir, "background.jpg"), [1]);
        File.WriteAllBytes(Path.Combine(dataDir, "background.png"), [1]);
        File.WriteAllBytes(Path.Combine(dataDir, "background.new"), [1]);
        File.WriteAllText(Path.Combine(dataDir, "layout.json"), "{}");

        BackgroundStore.Clear(dataDir);

        Assert.Empty(BackgroundFiles(dataDir));
        Assert.True(File.Exists(Path.Combine(dataDir, "layout.json")));
    }

    [Fact]
    public void Clear_with_nothing_there_does_not_throw()
    {
        var empty = NewTempDir();
        Directory.CreateDirectory(empty);
        BackgroundStore.Clear(empty);
        BackgroundStore.Clear(NewTempDir());
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(3, 180)]
    [InlineData(6, 90)]
    [InlineData(8, 270)]
    [InlineData(0, 0)]
    [InlineData(2, 0)]
    public void ExifOrientation_degrees(int orientation, int expected) =>
        Assert.Equal(expected, ExifOrientation.Degrees(orientation));
}
