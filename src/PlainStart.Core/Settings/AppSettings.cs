using PlainStart.Core.Storage;

namespace PlainStart.Core.Settings;

public enum RailKind { Account, KnownFolder, Open, PlainStartSettings, Power, Help }

/// <summary>Where along the bottom of the screen the menu opens.</summary>
public enum MenuPosition { Left, Center, Right }

public sealed class RailItem
{
    public RailKind Kind { get; set; }
    public string Label { get; set; } = "";
    public string? Target { get; set; }
    /// <summary>Segoe Fluent Icons code point, e.g. "E8A5".</summary>
    public string Glyph { get; set; } = "";
}

public sealed class AppSettings
{
    public const int MinTilesPerRow = 4;
    public const int MaxTilesPerRow = 8;

    public bool OpenWithWinKey { get; set; } = true;
    public bool OpenWithStartButton { get; set; } = true;
    public int TilesPerRow { get; set; } = 5;
    public MenuPosition Position { get; set; } = MenuPosition.Left;
    /// <summary>Show "Pin to PlainStart" in Explorer's classic right-click menu.</summary>
    public bool ShowPinInExplorer { get; set; } = true;
    /// <summary>The "How to use PlainStart" page has been opened (or its pointer dismissed): no more pointer on the ?.</summary>
    public bool HelpSeen { get; set; }
    /// <summary>The page of groups shown when the menu opens: the one used last (0 = first).</summary>
    public int CurrentPage { get; set; }
    /// <summary>Lock menu: no dragging, renaming, adding, pinning or unpinning inside the menu.</summary>
    public bool LockLayout { get; set; }
    /// <summary>The stored picture behind the menu (<c>background.&lt;ext&gt;</c> in the data folder), or null.</summary>
    public string? BackgroundImage { get; set; }
    public double MenuWidth { get; set; } = 980;
    public double MenuHeight { get; set; } = 730;
    public List<string> StandAsideProcesses { get; set; } = DefaultStandAside();
    public List<RailItem> Rail { get; set; } = DefaultRail();

    public static AppSettings CreateDefault() => new();

    /// <summary>Repairs values a hand-edited settings.json may have broken.</summary>
    public void Normalize()
    {
        TilesPerRow = Math.Clamp(TilesPerRow, MinTilesPerRow, MaxTilesPerRow);
        if (!Enum.IsDefined(Position))
            Position = MenuPosition.Left;
        StandAsideProcesses ??= DefaultStandAside();
        if (Rail is null || Rail.Count == 0)
            Rail = DefaultRail();
        AddHelpItem(Rail);
        if (CurrentPage < 0)
            CurrentPage = 0; // too high is fixed when drawing, once the page count is known
        // Only PlainStart's own copy is accepted, so a hand-edited path can't point elsewhere.
        if (!BackgroundStore.IsStoredName(BackgroundImage))
            BackgroundImage = null;
        if (!(MenuWidth > 0)) MenuWidth = 980;
        if (!(MenuHeight > 0)) MenuHeight = 730;
    }

    static RailItem HelpItem() => new() { Kind = RailKind.Help, Label = "How to use PlainStart", Glyph = "E897" };

    /// <summary>
    /// A rail saved before the help page existed gets its "?" too: right before PlainStart settings,
    /// else before Power, else at the end. Never twice.
    /// </summary>
    static void AddHelpItem(List<RailItem> rail)
    {
        if (rail.Any(r => r.Kind == RailKind.Help))
            return;
        var at = rail.FindIndex(r => r.Kind == RailKind.PlainStartSettings);
        if (at < 0)
            at = rail.FindIndex(r => r.Kind == RailKind.Power);
        rail.Insert(at < 0 ? rail.Count : at, HelpItem());
    }

    static List<string> DefaultStandAside() =>
        ["Moonlight.exe", "mstsc.exe", "msrdc.exe", "vmconnect.exe", "vmware.exe", "vmware-vmx.exe", "VirtualBoxVM.exe", "parsecd.exe"];

    static List<RailItem> DefaultRail() =>
    [
        new() { Kind = RailKind.Account, Label = "Account", Glyph = "E77B" },
        new() { Kind = RailKind.KnownFolder, Label = "Documents", Target = "Documents", Glyph = "E8A5" },
        new() { Kind = RailKind.KnownFolder, Label = "Downloads", Target = "Downloads", Glyph = "E896" },
        new() { Kind = RailKind.KnownFolder, Label = "Music", Target = "Music", Glyph = "E8D6" },
        new() { Kind = RailKind.KnownFolder, Label = "Pictures", Target = "Pictures", Glyph = "E91B" },
        new() { Kind = RailKind.Open, Label = "File Explorer", Target = "explorer.exe", Glyph = "EC50" },
        new() { Kind = RailKind.Open, Label = "Control Panel", Target = "control.exe", Glyph = "E9E9" },
        new() { Kind = RailKind.Open, Label = "Settings", Target = "ms-settings:", Glyph = "E713" },
        HelpItem(),
        new() { Kind = RailKind.PlainStartSettings, Label = "PlainStart settings", Glyph = "E771" },
        new() { Kind = RailKind.Power, Label = "Power", Glyph = "E7E8" },
    ];
}
