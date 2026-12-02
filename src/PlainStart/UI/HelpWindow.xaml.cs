using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PlainStart.UI;

/// <summary>
/// "How to use PlainStart": one scrollable page, a section per topic, with pictures whose numbered
/// callouts (①②③) the text refers to. Keep it in step with docs/guide.md (same topics and words);
/// after a change to the look, redraw the pictures (scripts\make-help-pictures.ps1). In the text,
/// **double asterisks** mark the names of keys and commands.
/// </summary>
public partial class HelpWindow : Window
{
    /// <summary>A picture (in Help\, without ".png"; null for none) and the lines under it.</summary>
    sealed record Block(string? Picture, params string[] Lines);

    sealed record Topic(string Glyph, string Title, params Block[] Blocks);

    static readonly Topic[] Topics =
    [
        new(Glyphs.Home, "The menu at a glance",
            new Block("overview",
                "① The rail: your folders, Windows Settings, **?** for this page, the brush for PlainStart settings, and Power at the bottom.",
                "② The app list: Suggested, Recently installed, then every app from A to Z.",
                "③ Your pinned groups. ④ The pager, shown once you have more than one page.")),
        new(Glyphs.Keyboard, "Open and close",
            new Block(null,
                "Press **Win**, click the taskbar **Start** button, or press **Ctrl+Esc**. Do it again, press **Esc**, or click anywhere else to close it.",
                "Win shortcuts such as **Win+E** and **Win+R** keep working, and right-clicking Start still opens Windows' own Win+X menu.",
                "While Remote Desktop, a virtual machine or Moonlight is in front, the Win key goes to it instead.")),
        new(Glyphs.Search, "Find apps",
            new Block("search",
                "Just start typing: ① the search box opens with what you type. **↑** and **↓** choose, **Enter** opens, **Esc** clears the search.",
                "Right-click an app for **Pin to group**, **Run as administrator**, **Open file location** and **Uninstall**.")),
        new(Glyphs.Pin, "Pin and arrange",
            new Block("tile-menu",
                "Drag an app from the list onto a group to pin it there. Drag tiles to reorder them or to move them to another group; drop one in empty space to start a new group.",
                "Right-click a tile: ① **Unpin** it, or ② change its **Size**: **Small** (just the icon) or **Wide** (with its name).")),
        new(Glyphs.Group, "Groups",
            new Block("groups",
                "Point at a group's name and two buttons appear at its right: ① **+** adds things, ② **≡** renames the group.",
                "③ While you rename it, the name is a box: type and press **Enter**; **×** clears it. Clicking the name renames too; right-click it to delete the group, or drag it to move the whole group."),
            new Block("add-menu",
                "The **+** menu: ① **Group → Add group** puts an empty group under this one, ② **Add page** starts a new page, and ③ the **Pin** items add a file, a folder, a website (it opens in your browser) or any installed app to this group.")),
        new(Glyphs.Page, "Pages",
            new Block("pages",
                "① With two or more pages, dots and arrows appear under the groups. Click them, or use the mouse wheel.",
                "② To move a tile or group to another page, drag it onto a dot or an arrow, wait a moment, and drop it there.",
                "Right-click empty space to **Delete this page**. The menu opens on the page you used last.")),
        new(Glyphs.Lock, "Lock, refresh and settings",
            new Block("area-menu",
                "Right-click empty space between the groups. ① **Lock menu** stops accidental dragging, renaming and unpinning until you choose **Unlock menu**.",
                "② **Refresh icons** loads every icon again; ③ **Configure PlainStart** opens the settings.")),
        new(Glyphs.FileExplorer, "Pin from File Explorer",
            new Block("explorer",
                "Right-click a folder, drive or file and choose ① **Show more options** (or Shift+right-click), then ② **Pin to PlainStart**. It lands in the **Pinned** group.")),
        new(Glyphs.Personalize, "Make it yours",
            new Block("settings",
                "The brush icon on the rail opens PlainStart settings: ① where along the taskbar the menu opens (it always opens next to the taskbar, on whichever screen edge that is), ② how many tiles a group row holds, ③ a **background image** behind the whole menu.",
                "Drag the menu's free edges to resize it; it remembers the size.")),
        new(Glyphs.Tray, "Tray icon",
            new Block("tray",
                "① PlainStart's icon sits near the clock (② it may be hidden under **^**). Click it to open the menu; ③ right-click it for **Open menu**, **Settings**, **Restart hooks** and **Exit PlainStart**.")),
    ];

    public HelpWindow()
    {
        InitializeComponent();
        foreach (var topic in Topics)
            Sections.Children.Add(Section(topic));
    }

    FrameworkElement Section(Topic topic)
    {
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 26) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var icon = MenuItems.Glyph(topic.Glyph, 20);
        icon.Foreground = (Brush)FindResource("AccentBrush");
        icon.HorizontalAlignment = HorizontalAlignment.Left;
        icon.VerticalAlignment = VerticalAlignment.Top;
        icon.Margin = new Thickness(0, 1, 0, 0);
        grid.Children.Add(icon);

        var text = new StackPanel();
        Grid.SetColumn(text, 1);
        text.Children.Add(new TextBlock { Text = topic.Title, FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 2) });
        foreach (var block in topic.Blocks)
        {
            if (block.Picture is { } name && Picture(name) is { } picture)
                text.Children.Add(picture);
            foreach (var line in block.Lines)
                text.Children.Add(Paragraph(line));
        }
        grid.Children.Add(text);
        return grid;
    }

    /// <summary>
    /// A built-in picture at its natural size (drawn at twice the size, for sharp high-DPI screens),
    /// or smaller to fit the column. A missing picture leaves just the text.
    /// </summary>
    static Image? Picture(string name)
    {
        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = new Uri($"pack://application:,,,/PlainStart;component/Help/{name}.png", UriKind.Absolute);
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            bitmap.Freeze();
            var image = new Image
            {
                Source = bitmap,
                Stretch = Stretch.Uniform,
                MaxWidth = bitmap.PixelWidth / 2.0,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(-14, 4, 0, 2), // the pictures carry a transparent margin for their badges
            };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            return image;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or UriFormatException)
        {
            return null;
        }
    }

    /// <summary>A wrapped line where **marked** words are semi-bold and ①②③ match the pictures' badges.</summary>
    TextBlock Paragraph(string line)
    {
        var block = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0), LineHeight = 20 };
        var body = new SolidColorBrush(Color.FromArgb(0xD9, 0xFF, 0xFF, 0xFF)); // text at 85 %
        var accent = (Brush)FindResource("AccentBrush");
        var parts = line.Split("**");
        for (var i = 0; i < parts.Length; i++)
        {
            var bold = i % 2 == 1;
            var run = new System.Text.StringBuilder();
            void Flush()
            {
                if (run.Length == 0)
                    return;
                block.Inlines.Add(new Run(run.ToString()) { FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, Foreground = body });
                run.Clear();
            }
            foreach (var c in parts[i])
            {
                if (c is >= '①' and <= '⑳')
                {
                    Flush();
                    block.Inlines.Add(new Run(c.ToString()) { Foreground = accent, FontWeight = FontWeights.Bold, FontSize = 16 });
                }
                else
                {
                    run.Append(c);
                }
            }
            Flush();
        }
        return block;
    }
}
