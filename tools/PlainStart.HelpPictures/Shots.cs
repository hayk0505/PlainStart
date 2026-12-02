using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using PlainStart.Core.Catalog;
using PlainStart.Core.Layout;
using PlainStart.Core.Settings;
using PlainStart.Core.Usage;
using PlainStart.Shell;
using PlainStart.UI;

namespace PlainStart.HelpPictures;

/// <summary>Each help picture: what is shown, and what is ringed and numbered.</summary>
sealed partial class Shots(string outDir, string showcaseDir)
{
    /// <summary>Windows' own apps only: nothing that says what the user has installed.</summary>
    static readonly string[] SampleApps =
    [
        "Notepad", "Calculator", "Paint", "Photos", "Sticky Notes", "Terminal", "Task Manager", "Control Panel",
        "Settings", "Microsoft Edge", "Microsoft Store", "Weather", "Clock", "Snipping Tool", "Camera", "File Explorer",
    ];

    static readonly HashSet<string> WindowsFolders = new(StringComparer.OrdinalIgnoreCase)
        { "Windows Tools", "Accessibility", "Accessories", "Windows Accessories", "System Tools", "Windows System" };

    static readonly Brush MenuBackdrop = Solid(0x1C, 0x1C, 0x1C);
    static readonly Brush WindowBackdrop = Solid(0x20, 0x20, 0x20);

    readonly Dictionary<string, string> _keys = new(StringComparer.OrdinalIgnoreCase);
    List<AppEntry> _apps = [];
    AppServices _services = null!;
    MenuModel _model = null!;
    MenuWindow _menu = null!;

    public void All()
    {
        BuildMenu();
        Overview();
        Search();
        TileMenu();
        GroupTitles();
        AddMenu();
        Pages();
        AreaMenu();
        Settings();
        ExplorerDiagram();
        TrayDiagram();
        Showcase(showcaseDir);
    }

    string Out(string name) => System.IO.Path.Combine(outDir, name + ".png");

    // ---- the sample menu ----

    void BuildMenu()
    {
        // Real entries for Windows' own apps, so the icons are the real ones.
        // Only Windows' own entries: at the top level or in Windows' folders. Another program's
        // shortcut with the same name (e.g. a "Settings" in some app's folder) must not be used.
        _apps = AppCatalogLoader.Load().Index.Apps
            .Where(a => a.Kind == AppEntryKind.App && SampleApps.Contains(a.DisplayName, StringComparer.OrdinalIgnoreCase)
                        && (a.Folder is null || WindowsFolders.Contains(a.Folder)))
            .GroupBy(a => a.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.OrderByDescending(a => a.IsPackaged).First())
            .ToList();
        foreach (var app in _apps)
            _keys[app.DisplayName] = app.Key;
        Console.WriteLine($"Sample apps found: {_apps.Count} of {SampleApps.Length}");

        // The user's settings object, changed in memory only (never saved) to neutral values.
        _services = new AppServices();
        var s = _services.Settings;
        s.Rail = AppSettings.CreateDefault().Rail;
        s.BackgroundImage = null;
        s.TilesPerRow = 5;
        s.CurrentPage = 0;
        s.LockLayout = false;
        s.Position = MenuPosition.Left;
        s.OpenWithWinKey = true;
        s.OpenWithStartButton = true;
        s.ShowPinInExplorer = true;
        s.HelpSeen = true; // no first-open pointer in the pictures

        ShowMenu(new LayoutDocument
        {
            Groups =
            [
                Group("work", "Work", 0, 0, 0, "Notepad", "Calculator", "Paint", "Photos", "Sticky Notes"),
                Group("tools", "Tools", 0, 0, 1, "Terminal", "Task Manager", "Control Panel", "Settings"),
                Group("web", "Web", 0, 1, 0, "Microsoft Edge", "Microsoft Store", "Weather"),
                new GroupModel { Id = "folders", Name = "Folders", Page = 0, Column = 1, Order = 1, Tiles = [@"C:\Windows", @"C:\Users\Public"] },
                Group("more", "More", 1, 0, 0, "Clock", "Snipping Tool", "Camera"),
            ],
        }, 980, 500);
    }

    /// <summary>Opens an off-screen menu with <paramref name="layout"/>, the sample apps and a little usage.</summary>
    void ShowMenu(LayoutDocument layout, double width, double height)
    {
        var usage = new UsageData();
        var now = DateTimeOffset.Now;
        foreach (var (name, launches) in new[] { ("File Explorer", 4), ("Notepad", 3), ("Microsoft Edge", 2), ("Calculator", 1) })
        {
            if (_keys.TryGetValue(name, out var key))
                for (var i = 0; i < launches; i++)
                    UsageRules.RecordLaunch(usage, key, now.AddMinutes(-5 * i - 1));
        }
        _model = new MenuModel(layout, usage, new AppCatalogIndex(_apps));

        _menu = new MenuWindow(_services) { Left = -32000, Top = 0, Width = width, Height = height, ShowActivated = false };
        _menu.InitializeContent(_model, _services.Icons);
        _menu.Show();
        Program.Pump(3000);
        _menu.RenderContent();
        Program.Pump(2000);
    }

    GroupModel Group(string id, string name, int page, int column, int order, params string[] apps) => new()
    {
        Id = id,
        Name = name,
        Page = page,
        Column = column,
        Order = order,
        Tiles = apps.Where(_keys.ContainsKey).Select(a => _keys[a]).ToList(),
    };

    Rect InMenu(FrameworkElement element) =>
        element.TransformToAncestor(_menu.Root).TransformBounds(new Rect(element.RenderSize));

    // ---- pictures of the menu ----

    /// <summary>① rail, ② app list, ③ groups, ④ pager.</summary>
    void Overview()
    {
        Picture.Of(_menu.Root, backdrop: MenuBackdrop, corner: 8)
            .Ring(_menu.Rail, 1, inflate: -1)
            .Ring(_menu.Apps, 2, inflate: -1)
            .Ring(_menu.Groups.Columns, 3, inflate: 4)
            .Ring(_menu.Groups.Pager, 4)
            .Save(Out("overview"));
    }

    /// <summary>The app list while searching; ① the search box.</summary>
    void Search()
    {
        _menu.Apps.BeginSearch("p");
        Program.Pump(1200);
        var column = InMenu(_menu.Apps);
        var crop = new Rect(column.X - 8, Math.Max(0, column.Y - 14), column.Width + 16, Math.Min(column.Height, 330));
        Picture.Of(_menu.Root, crop, MenuBackdrop, corner: 8)
            .Ring(_menu.Apps.SearchBorder, 1)
            .Save(Out("search"));
        _menu.Apps.TryClearSearch();
        Program.Pump(400);
    }

    /// <summary>A tile's right-click menu; ① Unpin, ② Size.</summary>
    void TileMenu()
    {
        var tile = Tile("Notepad") ?? Find<Button>(_menu.Groups, b => b.Style == (Style)Application.Current.FindResource("TileButton"))
            ?? throw new InvalidOperationException("No tile to right-click.");
        tile.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Right) { RoutedEvent = UIElement.PreviewMouseRightButtonUpEvent });
        Program.Pump(800);
        var popup = OpenMenu();
        Picture.Of(popup)
            .Ring(Item(popup, "Unpin"), 1, -1, BadgeAt.Left)
            .Ring(Item(popup, "Size"), 2, -1, BadgeAt.Left)
            .Save(Out("tile-menu"));
        CloseMenus();
    }

    /// <summary>"Work" with ① + and ② ≡ showing; "Tools" being renamed, ③ the box and its ×.</summary>
    void GroupTitles()
    {
        var work = GroupPanel("Work");
        var buttons = Find<StackPanel>(work, p => p.Children.OfType<Button>().Any(b => b.ToolTip as string == "Add"))!;
        buttons.Visibility = Visibility.Visible;
        _menu.Groups.BeginRename("tools");
        Program.Pump(600);
        var tools = GroupPanel(null, "tools");
        var box = Find<TextBox>(_menu.Groups, _ => true)!;
        box.Select(box.Text.Length, 0);
        Program.Pump(200);

        var crop = Rect.Union(InMenu(work), InMenu(tools));
        crop.Inflate(14, 12);
        Picture.Of(_menu.Root, crop, MenuBackdrop, corner: 8)
            .Ring(Find<Button>(buttons, b => b.ToolTip as string == "Add")!, 1)
            .Ring(Find<Button>(buttons, b => b.ToolTip as string == "Rename group")!, 2)
            .Ring((FrameworkElement)box.Parent, 3, inflate: 2)
            .Save(Out("groups"));
        _menu.Groups.EndRename(commit: false);
        Program.Pump(400);
    }

    /// <summary>The + menu; ① Group (Add group), ② Add page, ③ the Pin items.</summary>
    void AddMenu()
    {
        var work = GroupPanel("Work");
        var add = Find<Button>(work, b => b.ToolTip as string == "Add")!;
        _menu.Groups.ShowAddMenu(add, _model.Layout.Groups.Single(g => g.Id == "work"));
        Program.Pump(800);
        var popup = OpenMenu();
        Picture.Of(popup)
            .Ring(Item(popup, "Group"), 1, -1, BadgeAt.Left)
            .Ring(Item(popup, "Add page"), 2, -1, BadgeAt.Left)
            .Ring(new[] { "Pin file…", "Pin folder…", "Pin website…", "Pin installed application…" }.Select(h => (FrameworkElement)Item(popup, h)), 3, -1, BadgeAt.Left)
            .Save(Out("add-menu"));
        CloseMenus();
    }

    /// <summary>The groups and ① the pager; ② drag a tile onto a dot.</summary>
    void Pages()
    {
        var groups = InMenu(_menu.Groups);
        var picture = Picture.Of(_menu.Root, groups, MenuBackdrop, corner: 8).Ring(_menu.Groups.Pager, 1);
        var dots = _menu.Groups.Pager.Children.OfType<Button>().Where(b => (b.ToolTip as string)?.StartsWith("Page ", StringComparison.Ordinal) == true).ToList();
        if ((Tile("Terminal") ?? Tile("Calculator")) is { } tile && dots.Count > 1)
        {
            var from = Center(picture.BoundsOf(tile));
            var dot = picture.BoundsOf(dots[1]);
            picture.Arrow(from, new Point(dot.X + dot.Width / 2, dot.Top - 6)).Badge(new Point(from.X - 20, from.Y - 20), 2);
        }
        picture.Save(Out("pages"));
    }

    /// <summary>The right-click menu; ① Lock menu, ② Refresh icons, ③ Configure PlainStart.</summary>
    void AreaMenu()
    {
        _menu.Groups.ShowAreaMenu(PlacementMode.Bottom);
        Program.Pump(800);
        var popup = OpenMenu();
        Picture.Of(popup)
            .Ring(Item(popup, "Lock menu"), 1, -1, BadgeAt.Left)
            .Ring(Item(popup, "Refresh icons"), 2, -1, BadgeAt.Left)
            .Ring(Item(popup, "Configure PlainStart"), 3, -1, BadgeAt.Left)
            .Save(Out("area-menu"));
        CloseMenus();
    }

    /// <summary>PlainStart settings; ① where the menu opens, ② tiles per row, ③ background image.</summary>
    void Settings()
    {
        var window = new SettingsWindow(_services, () => { }, () => { })
        {
            Left = -32000, Top = 0, ShowActivated = false, ShowInTaskbar = false, Background = WindowBackdrop,
        };
        window.Show();
        window.StartWithWindows.IsChecked = true; // shown as most people have it; not saved
        Program.Pump(800);
        var content = (FrameworkElement)window.Content;
        var origin = content.TransformToAncestor(window).Transform(new Point(0, 0));
        var crop = new Rect(0, 0, content.ActualWidth + 2 * origin.X, content.ActualHeight + origin.Y + 22);
        Picture.Of(window, crop, corner: 8)
            .Ring((FrameworkElement)window.PositionLeft.Parent, 1, 3, BadgeAt.Left)
            .Ring((FrameworkElement)window.TilesPerRow.Parent, 2, 3, BadgeAt.Left)
            .Ring((FrameworkElement)window.ChooseBackground.Parent, 3, 3, BadgeAt.Left)
            .Save(Out("settings"));
        window.Close();
    }

    // ---- drawn diagrams (Explorer's menu and the taskbar can't be captured here) ----

    /// <summary>Explorer: ① Show more options, then ② Pin to PlainStart.</summary>
    void ExplorerDiagram()
    {
        var showMore = Row(0xE712, "Show more options");
        var modern = MockMenu(8, 230,
            IconStrip(0xE8C6, 0xE8C8, 0xE8AC, 0xE72D, 0xE74D),
            Line(),
            Row(0xE8E5, "Open"),
            Row(0xE8A7, "Open in new window"),
            Row(0xE718, "Pin to Quick access"),
            Row(0xE8C8, "Copy as path"),
            Row(0xE946, "Properties"),
            Line(),
            showMore);
        var pinToPlainStart = Row(null, "Pin to PlainStart", icon: PlainStartIcon(14));
        var classic = MockMenu(4, 230,
            Row(null, "Open"),
            Row(null, "Open in new window"),
            Row(null, "Pin to Quick access"),
            pinToPlainStart,
            Row(null, "Give access to", submenu: true),
            Row(null, "Copy as path"),
            Row(null, "Send to", submenu: true),
            Line(),
            Row(null, "Cut"),
            Row(null, "Copy"),
            Line(),
            Row(null, "Create shortcut"),
            Row(null, "Delete"),
            Row(null, "Rename"),
            Line(),
            Row(null, "Properties"));
        modern.VerticalAlignment = VerticalAlignment.Top;
        classic.VerticalAlignment = VerticalAlignment.Top;
        classic.Margin = new Thickness(80, 60, 0, 0);
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6), Children = { modern, classic } };

        using var host = Host(panel);
        var picture = Picture.Of(panel).Ring(showMore, 1, inflate: 1).Ring(pinToPlainStart, 2, inflate: 1);
        var from = picture.BoundsOf(showMore);
        var to = picture.BoundsOf(classic);
        picture.Arrow(new Point(from.Right + 6, from.Top + from.Height / 2), new Point(to.Left - 6, to.Top + 24));
        picture.Save(Out("explorer"));
    }

    /// <summary>The taskbar corner: ① PlainStart's icon, ② the ^ it may hide under, ③ its right-click menu.</summary>
    void TrayDiagram()
    {
        var chevron = TrayButton(Glyph(0xE70E, 12));
        var plainStart = TrayButton(PlainStartIcon(16));
        var taskbar = new Border
        {
            Background = Solid(0x1C, 0x1C, 0x1C),
            BorderBrush = Solid(0x33, 0x33, 0x33),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Height = 48,
            Padding = new Thickness(8, 0, 12, 0),
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children =
                {
                    chevron, plainStart, TrayButton(Glyph(0xE701, 15)), TrayButton(Glyph(0xE767, 15)),
                    new StackPanel
                    {
                        Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
                        Children =
                        {
                            new TextBlock { Text = "12:30", Foreground = Brushes.White, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Right },
                            new TextBlock { Text = "02/12/2026", Foreground = Brushes.White, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Right },
                        },
                    },
                },
            },
        };
        // The tray menu is a Windows (light) menu.
        var trayMenu = new Border
        {
            Background = Solid(0xF9, 0xF9, 0xF9),
            BorderBrush = Solid(0xC8, 0xC8, 0xC8),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(2, 3, 2, 3),
            Width = 170,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(44, 0, 0, 10),
            Child = new StackPanel
            {
                Children =
                {
                    LightRow("Open menu"), LightRow("Settings"), LightRow("Restart hooks"),
                    new Border { Height = 1, Background = Solid(0xD8, 0xD8, 0xD8), Margin = new Thickness(4, 3, 4, 3) },
                    LightRow("Exit PlainStart"),
                },
            },
        };
        var panel = new StackPanel { Margin = new Thickness(6), Children = { trayMenu, taskbar } };

        using var host = Host(panel);
        Picture.Of(panel)
            .Ring(plainStart, 1, 1, BadgeAt.Below)
            .Ring(chevron, 2, 1, BadgeAt.Below)
            .Ring(trayMenu, 3, inflate: 2)
            .Save(Out("tray"));
    }

    // ---- helpers ----

    Button? Tile(string name) => Find<Button>(_menu.Groups, b => b.ToolTip as string == name);

    /// <summary>The panel of the group titled <paramref name="title"/> (or with id <paramref name="id"/>).</summary>
    FrameworkElement GroupPanel(string? title, string? id = null)
    {
        if (id is not null)
        {
            // While renamed, the title is a text box: find the group by its tiles' panel order instead.
            var name = _model.Layout.Groups.Single(g => g.Id == id).Name;
            var box = Find<TextBox>(_menu.Groups, t => t.Text == name);
            if (box is not null)
                return Ancestor<StackPanel>(box, p => p.Parent is StackPanel { Orientation: Orientation.Vertical } column && column.Parent is StackPanel { Orientation: Orientation.Horizontal })!;
        }
        var heading = Find<TextBlock>(_menu.Groups, t => t.Text == title)!;
        return Ancestor<StackPanel>(heading, p => p.Parent is StackPanel { Orientation: Orientation.Vertical } column && column.Parent is StackPanel { Orientation: Orientation.Horizontal })!;
    }

    static FrameworkElement OpenMenu() =>
        PresentationSource.CurrentSources.OfType<PresentationSource>()
            .Select(s => s.RootVisual).OfType<FrameworkElement>()
            .LastOrDefault(r => r.GetType().Name == "PopupRoot" && Tree(r).OfType<ContextMenu>().Any(m => m.IsOpen))
        ?? throw new InvalidOperationException("No open menu to capture.");

    static void CloseMenus()
    {
        foreach (var root in PresentationSource.CurrentSources.OfType<PresentationSource>().Select(s => s.RootVisual).OfType<DependencyObject>().ToList())
            foreach (var menu in Tree(root).OfType<ContextMenu>().ToList())
                menu.IsOpen = false;
        Program.Pump(300);
    }

    static MenuItem Item(DependencyObject menu, string header) =>
        Find<MenuItem>(menu, m => m.Header as string == header) ?? throw new InvalidOperationException($"No menu item \"{header}\".");

    static IEnumerable<DependencyObject> Tree(DependencyObject root)
    {
        yield return root;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var d in Tree(VisualTreeHelper.GetChild(root, i)))
                yield return d;
    }

    static T? Find<T>(DependencyObject root, Func<T, bool> match) where T : DependencyObject =>
        Tree(root).OfType<T>().FirstOrDefault(match);

    static T? Ancestor<T>(DependencyObject start, Func<T, bool> match) where T : DependencyObject
    {
        for (var d = VisualTreeHelper.GetParent(start); d is not null; d = VisualTreeHelper.GetParent(d))
            if (d is T t && match(t))
                return t;
        return null;
    }

    static Point Center(Rect r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);

    static SolidColorBrush Solid(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    /// <summary>Puts a drawn diagram in an off-screen window so it gets laid out; closed when disposed.</summary>
    static IDisposable Host(FrameworkElement content)
    {
        // A fixed, roomy window: sizing to content cut the diagrams short.
        content.HorizontalAlignment = HorizontalAlignment.Left;
        content.VerticalAlignment = VerticalAlignment.Top;
        var window = new Window
        {
            Left = -32000, Top = 0, Width = 1400, Height = 1000, WindowStyle = WindowStyle.None,
            ShowActivated = false, ShowInTaskbar = false, Background = Brushes.Transparent, Content = content,
            FontFamily = (FontFamily)Application.Current.FindResource("TextFont"),
        };
        window.Show();
        Program.Pump(500);
        return new Closer(window);
    }

    sealed class Closer(Window window) : IDisposable
    {
        public void Dispose() => window.Close();
    }

    static TextBlock Glyph(int code, double size) => new()
    {
        Text = char.ConvertFromUtf32(code),
        FontFamily = (FontFamily)Application.Current.FindResource("IconFont"),
        FontSize = size,
        Foreground = Brushes.White,
        VerticalAlignment = VerticalAlignment.Center,
        HorizontalAlignment = HorizontalAlignment.Center,
    };

    /// <summary>PlainStart's own icon, as in the tray and on "Pin to PlainStart".</summary>
    static FrameworkElement PlainStartIcon(double size)
    {
        // The real icon built into PlainStart.exe (PlainStart.ico), in the frame closest to the
        // drawn size (pictures are drawn at twice the size); the four panes if it can't be read.
        if (AppIcon(size * 2) is { } icon)
        {
            var image = new Image { Source = icon, Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            return image;
        }
        var grid = new UniformGrid { Rows = 2, Columns = 2, Width = size, Height = size };
        for (var i = 0; i < 4; i++)
            grid.Children.Add(new Rectangle { Fill = Solid(0x4C, 0xC2, 0xFF), Margin = new Thickness(size / 14) });
        return grid;
    }

    static ImageSource? AppIcon(double pixels)
    {
        using var stream = typeof(AppServices).Assembly.GetManifestResourceStream("PlainStart.ico");
        if (stream is null)
            return null;
        var frames = new System.Windows.Media.Imaging.IconBitmapDecoder(stream,
            System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad).Frames;
        return frames.Where(f => f.PixelWidth >= pixels).OrderBy(f => f.PixelWidth).FirstOrDefault()
               ?? frames.OrderByDescending(f => f.PixelWidth).FirstOrDefault();
    }

    static Border MockMenu(double corner, double width, params FrameworkElement[] rows)
    {
        var stack = new StackPanel();
        foreach (var row in rows)
            stack.Children.Add(row);
        return new Border
        {
            Background = Solid(0x2C, 0x2C, 0x2C),
            BorderBrush = Solid(0x45, 0x45, 0x45),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(corner),
            Padding = new Thickness(4),
            Width = width,
            Child = stack,
        };
    }

    static FrameworkElement Row(int? glyph, string text, bool submenu = false, FrameworkElement? icon = null)
    {
        var grid = new Grid { Height = 30 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
        var mark = icon ?? (glyph is { } g ? Glyph(g, 14) : null);
        if (mark is not null)
            grid.Children.Add(mark);
        var label = new TextBlock { Text = text, Foreground = Brushes.White, FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(label, 1);
        grid.Children.Add(label);
        if (submenu)
        {
            var arrow = Glyph(0xE76C, 9);
            Grid.SetColumn(arrow, 2);
            grid.Children.Add(arrow);
        }
        return grid;
    }

    static FrameworkElement IconStrip(params int[] glyphs)
    {
        var strip = new StackPanel { Orientation = Orientation.Horizontal, Height = 36, Margin = new Thickness(4, 0, 0, 0) };
        foreach (var g in glyphs)
            strip.Children.Add(new Border { Width = 38, Child = Glyph(g, 15) });
        return strip;
    }

    static FrameworkElement Line() => new Border { Height = 1, Background = Solid(0x45, 0x45, 0x45), Margin = new Thickness(4, 4, 4, 4) };

    static FrameworkElement TrayButton(FrameworkElement content) => new Border
    {
        Width = 34, Height = 40, VerticalAlignment = VerticalAlignment.Center, Child = content,
    };

    static FrameworkElement LightRow(string text) => new TextBlock
    {
        Text = text, Foreground = Solid(0x1B, 0x1B, 0x1B), FontSize = 12.5, Padding = new Thickness(26, 4, 12, 4),
    };
}
