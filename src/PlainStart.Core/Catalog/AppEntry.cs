namespace PlainStart.Core.Catalog;

/// <summary>One launchable app in the menu.</summary>
/// <param name="Key">AppsFolder parsing name (AUMID or path), a collapsed shortcut path, or a builtin:* key.</param>
/// <param name="DisplayName">Name shown in the menu.</param>
/// <param name="Folder">Start Menu folder the app is listed under, or null for top level.</param>
/// <param name="ShortcutPath">Full path of the Start Menu shortcut, when there is one.</param>
/// <param name="Aumid">AppUserModelID, when known.</param>
/// <param name="IsPackaged">Store/MSIX app (cannot be run as administrator or opened in Explorer).</param>
/// <param name="Kind">An installed app, or a folder/file pinned from Explorer (shown as a wide, named tile).</param>
public sealed record AppEntry(string Key, string DisplayName, string? Folder, string? ShortcutPath, string? Aumid, bool IsPackaged,
    AppEntryKind Kind = AppEntryKind.App);

public enum AppEntryKind { App, Folder, File }

/// <summary>What a pinned path points at right now.</summary>
public enum PathKind { Missing, Folder, File }
