namespace PlainStart.Core.Diagnostics;

/// <summary>Tiny append-only log. Never throws.</summary>
public static class Log
{
    const long MaxBytes = 1024 * 1024;
    static readonly object Gate = new();
    static string? _file;

    public static void Initialize(string logFile) => _file = logFile;

    public static void Write(string message)
    {
        var file = _file;
        if (file is null) return;
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                if (File.Exists(file) && new FileInfo(file).Length > MaxBytes)
                    File.WriteAllText(file, "");
                File.AppendAllText(file, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}  {message}{Environment.NewLine}");
            }
        }
        catch
        {
            // Logging must never take the app down.
        }
    }

    public static void Write(Exception ex, string context) => Write($"{context}: {ex.GetType().Name}: {ex.Message}");
}
