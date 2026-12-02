using System.Text.Json;
using System.Text.Json.Serialization;
using PlainStart.Core.Diagnostics;

namespace PlainStart.Core.Storage;

/// <summary>
/// Loads and saves JSON files. Saves are crash-safe (written to a temp file, flushed to disk, then
/// swapped in). Only files whose content is unreadable are set aside as *.bad; a file that is
/// merely locked for a moment is retried, never discarded.
/// </summary>
public static class JsonStore
{
    const int ReadAttempts = 5;
    static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(100);

    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static T LoadOrDefault<T>(string path, Func<T> defaults)
    {
        if (!File.Exists(path))
            return defaults();

        string text;
        try
        {
            text = ReadWithRetry(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Write(ex, $"Could not open {path}; using defaults for now");
            return defaults();
        }

        try
        {
            return JsonSerializer.Deserialize<T>(text, Options) ?? throw new JsonException("File contained null.");
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            Log.Write(ex, $"Could not read {path}; set aside as .bad, using defaults");
            try { File.Move(path, path + ".bad", overwrite: true); }
            catch (Exception moveEx) when (moveEx is IOException or UnauthorizedAccessException) { Log.Write(moveEx, $"Could not set aside {path}"); }
            return defaults();
        }
    }

    public static void Save<T>(string path, T value)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        var tmp = path + ".tmp";
        using (var stream = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            JsonSerializer.Serialize(stream, value, Options);
            stream.Flush(flushToDisk: true); // survive a crash right after saving
        }
        File.Move(tmp, path, overwrite: true);
    }

    static string ReadWithRetry(string path)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return File.ReadAllText(path);
            }
            catch (IOException) when (attempt < ReadAttempts)
            {
                Thread.Sleep(RetryDelay);
            }
        }
    }
}
