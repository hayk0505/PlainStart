namespace PlainStart.Core.Storage;

/// <summary>
/// The menu's background picture. PlainStart keeps its own copy, <c>background.&lt;ext&gt;</c> in the
/// data folder, so the user can move or delete the original.
/// </summary>
public static class BackgroundStore
{
    const string BaseName = "background";
    const string PendingName = "background.new";
    static readonly string[] Extensions = [".jpg", ".jpeg", ".png", ".bmp", ".gif", ".webp"];

    public const string DialogFilter = "Pictures (*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.webp)|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.webp";

    public static bool IsSupported(string path) =>
        Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    /// <summary>True only for a bare <c>background.&lt;supported ext&gt;</c> name (no folder part).</summary>
    public static bool IsStoredName(string? name) =>
        !string.IsNullOrEmpty(name)
        && Path.GetFileName(name) == name
        && string.Equals(Path.GetFileNameWithoutExtension(name), BaseName, StringComparison.OrdinalIgnoreCase)
        && IsSupported(name);

    /// <summary>Copies the picture into <paramref name="dataDir"/>, replacing any earlier one; returns the stored name.</summary>
    public static string Save(string sourcePath, string dataDir)
    {
        if (!IsSupported(sourcePath))
            throw new ArgumentException($"Not a supported picture type: '{Path.GetExtension(sourcePath)}'", nameof(sourcePath));

        Directory.CreateDirectory(dataDir);
        var name = BaseName + Path.GetExtension(sourcePath).ToLowerInvariant();
        // Copy first, so a source that is itself an earlier copy survives the clean-up below.
        var pending = Path.Combine(dataDir, PendingName);
        File.Copy(sourcePath, pending, overwrite: true);
        foreach (var old in Existing(dataDir))
        {
            if (!string.Equals(old, pending, StringComparison.OrdinalIgnoreCase))
                File.Delete(old);
        }
        File.Move(pending, Path.Combine(dataDir, name), overwrite: true);
        return name;
    }

    /// <summary>Deletes every stored picture (and any half-finished copy).</summary>
    public static void Clear(string dataDir)
    {
        foreach (var file in Existing(dataDir))
            File.Delete(file);
    }

    static string[] Existing(string dataDir) =>
        Directory.Exists(dataDir) ? Directory.GetFiles(dataDir, BaseName + ".*") : [];
}
