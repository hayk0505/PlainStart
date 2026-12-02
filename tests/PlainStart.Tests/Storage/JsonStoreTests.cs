using PlainStart.Core.Storage;

namespace PlainStart.Tests.Storage;

public class JsonStoreTests
{
    public sealed class Box { public int N { get; set; } }

    static string TempFile() => Path.Combine(Path.GetTempPath(), "plainstart-tests", Guid.NewGuid().ToString("N"), "data.json");

    [Fact]
    public void Missing_file_returns_defaults()
    {
        var p = TempFile();
        Assert.Equal(7, JsonStore.LoadOrDefault(p, () => new Box { N = 7 }).N);
    }

    [Fact]
    public void Save_then_load_round_trips_and_leaves_no_tmp()
    {
        var p = TempFile();
        JsonStore.Save(p, new Box { N = 3 });
        Assert.Equal(3, JsonStore.LoadOrDefault(p, () => new Box()).N);
        Assert.False(File.Exists(p + ".tmp"));
    }

    [Fact]
    public void Corrupt_file_is_renamed_to_bad_and_defaults_used()
    {
        var p = TempFile();
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllText(p, "{not json");
        Assert.Equal(1, JsonStore.LoadOrDefault(p, () => new Box { N = 1 }).N);
        Assert.True(File.Exists(p + ".bad"));
        Assert.False(File.Exists(p));
    }

    [Fact]
    public void Locked_file_is_not_set_aside_as_corrupt()
    {
        var p = TempFile();
        JsonStore.Save(p, new Box { N = 5 });
        using (new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.Equal(1, JsonStore.LoadOrDefault(p, () => new Box { N = 1 }).N);
        Assert.True(File.Exists(p));
        Assert.False(File.Exists(p + ".bad"));
    }

    [Fact]
    public void Briefly_locked_file_is_read_after_retry()
    {
        var p = TempFile();
        JsonStore.Save(p, new Box { N = 9 });
        var holder = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.None);
        _ = Task.Delay(60).ContinueWith(_ => holder.Dispose());
        Assert.Equal(9, JsonStore.LoadOrDefault(p, () => new Box { N = 1 }).N);
    }

    [Fact]
    public void Json_is_camelCase()
    {
        var p = TempFile();
        JsonStore.Save(p, new Box { N = 3 });
        Assert.Contains("\"n\": 3", File.ReadAllText(p));
    }
}
