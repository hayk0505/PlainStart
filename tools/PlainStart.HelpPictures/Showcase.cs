using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using PlainStart.Core.Layout;

namespace PlainStart.HelpPictures;

/// <summary>
/// The clean pictures for the README (docs/images): the real menu with no rings or numbers, on a
/// blue backdrop that matches the icon. The backdrop and the sample background picture are drawn
/// here, so no wallpaper or photo is used.
/// </summary>
sealed partial class Shots
{
    // The three side-by-side pictures share one size.
    const double SmallWidth = 520;
    const double SmallHeight = 400;

    void Showcase(string dir)
    {
        Directory.CreateDirectory(dir);
        Console.WriteLine($"Writing README pictures to {dir}");
        string Png(string name) => System.IO.Path.Combine(dir, name + ".png");

        // A fuller first page than the guide's, so the large picture has no empty half. (The guide's
        // menu stays open off-screen: closing a menu window ends the app.)
        ShowMenu(new LayoutDocument
        {
            Groups =
            [
                Group("work", "Work", 0, 0, 0, "Notepad", "Calculator", "Paint", "Photos", "Sticky Notes"),
                Group("tools", "Tools", 0, 0, 1, "Terminal", "Task Manager", "Control Panel", "Settings"),
                Group("media", "Media", 0, 0, 2, "Camera", "Clock", "Snipping Tool"),
                Group("web", "Web", 0, 1, 0, "Microsoft Edge", "Microsoft Store", "Weather"),
                new GroupModel { Id = "folders", Name = "Folders", Page = 0, Column = 1, Order = 1, Tiles = [@"C:\Windows", @"C:\Users\Public"] },
                Group("more", "More", 1, 0, 0, "File Explorer"),
            ],
        }, 1000, 540);

        // The whole menu, see-through as on screen.
        var menu = Picture.Of(_menu.Root).Image;
        Save(Card(menu, menu.Width + 2 * 64, menu.Height + 2 * 56), Png("hero"));

        // Searching: the rail and the app list, down to the last result (above the rail's gear).
        _menu.Apps.BeginSearch("p");
        Program.Pump(1200);
        var apps = InMenu(_menu.Apps);
        Save(Card(Picture.Of(_menu.Root, new Rect(0, 0, apps.Right, 290)).Image, SmallWidth, SmallHeight), Png("search"));
        _menu.Apps.TryClearSearch();
        Program.Pump(400);

        // Pinning: "Tools" with its + pressed and the + menu open under it, beside the tiles
        // ("Tools" and "Media" are shorter than a row, so the menu covers none of them).
        var tools = GroupPanel("Tools");
        var buttons = Find<StackPanel>(tools, p => p.Children.OfType<Button>().Any(b => b.ToolTip as string == "Add"))!;
        var add = Find<Button>(buttons, b => b.ToolTip as string == "Add")!;
        buttons.Visibility = Visibility.Visible;
        add.Background = (Brush)Application.Current.FindResource("TileHoverBrush");
        var folders = GroupPanel("Folders");
        folders.Visibility = Visibility.Hidden; // its first tile would show, cut off, at the edge
        _menu.Groups.ShowAddMenu(add, _model.Layout.Groups.Single(g => g.Id == "tools"));
        Program.Pump(800);
        var popup = Picture.Of(OpenMenu()).Image;
        var plus = InMenu(add);
        var top = InMenu(tools);
        var media = InMenu(GroupPanel("Media"));
        var area = new Rect(top.X - 16, top.Y - 16, 0, 0);
        area.Width = plus.Left - area.X + popup.Width + 16;
        area.Height = Math.Max(media.Bottom + 16, plus.Bottom + 2 + popup.Height + 16) - area.Y;
        var groups = Picture.Of(_menu.Root, area).Image;
        CloseMenus();
        buttons.Visibility = Visibility.Hidden;
        add.ClearValue(Control.BackgroundProperty);
        folders.Visibility = Visibility.Visible;
        Save(Card(Compose(area.Size, (groups, new Point(0, 0)), (popup, new Point(plus.Left - area.X, plus.Bottom - area.Y + 2))), SmallWidth, SmallHeight), Png("pin"));

        // A background picture behind the whole menu (an abstract one drawn here): the tiles side.
        _menu.Picture.Background = new ImageBrush(Art(1000, 540)) { Stretch = Stretch.UniformToFill };
        _menu.Picture.Visibility = Visibility.Visible;
        Program.Pump(400);
        var panel = InMenu(_menu.Groups);
        Save(Card(Picture.Of(_menu.Root, new Rect(panel.X, 0, panel.Width, panel.Width * (SmallHeight - 80) / (SmallWidth - 80))).Image, SmallWidth, SmallHeight), Png("background"));
    }

    static void Save(FrameworkElement card, string path)
    {
        using var host = Host(card);
        Picture.Of(card, corner: 16, pad: 0).Save(path);
    }

    /// <summary>
    /// <paramref name="content"/> (a capture at twice the size) centred on the backdrop, shrunk to
    /// fit if needed. Under it lies the matching part of the backdrop, so the see-through menu shows
    /// it the way the frosted glass shows the desktop; a soft shadow lifts it off.
    /// </summary>
    static FrameworkElement Card(BitmapSource content, double width, double height, double margin = 40)
    {
        var scale = Math.Min(1, Math.Min((width - 2 * margin) / content.Width, (height - 2 * margin) / content.Height));
        var w = Math.Round(content.Width * scale);
        var h = Math.Round(content.Height * scale);
        var x = Math.Round((width - w) / 2);
        var y = Math.Round((height - h) / 2);
        var backdrop = Backdrop(width, height);
        var under = new CroppedBitmap(backdrop, new Int32Rect((int)(x * 2), (int)(y * 2), (int)(w * 2), (int)(h * 2)));

        var image = new Image { Source = content, Width = w, Height = h, Stretch = Stretch.Fill, Clip = new RectangleGeometry(new Rect(0, 0, w, h), 8, 8) };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        var window = new Border
        {
            Width = w, Height = h, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(x, y, 0, 0), CornerRadius = new CornerRadius(8),
            Background = new ImageBrush(under), Child = image,
            Effect = new DropShadowEffect { BlurRadius = 40, ShadowDepth = 12, Direction = 270, Opacity = 0.45, Color = Colors.Black },
        };
        var outline = new Border
        {
            Width = w, Height = h, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(x, y, 0, 0), CornerRadius = new CornerRadius(8),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x38, 0xFF, 0xFF, 0xFF)), BorderThickness = new Thickness(1),
        };
        return new Grid { Width = width, Height = height, Background = new ImageBrush(backdrop), Children = { window, outline } };
    }

    /// <summary>Captures laid over each other (e.g. a menu and a popup) as one see-through capture.</summary>
    static BitmapSource Compose(Size size, params (BitmapSource Image, Point At)[] layers)
    {
        var canvas = new Canvas { Width = size.Width, Height = size.Height };
        foreach (var (image, at) in layers)
        {
            var element = new Image { Source = image, Width = image.Width, Height = image.Height };
            Canvas.SetLeft(element, at.X);
            Canvas.SetTop(element, at.Y);
            canvas.Children.Add(element);
        }
        using var host = Host(canvas);
        return Picture.Of(canvas).Image;
    }

    /// <summary>Deep blue to the icon's blue, with a light glow at the top right.</summary>
    static BitmapSource Backdrop(double width, double height) => Draw(width, height, (dc, rect) =>
    {
        dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0x06, 0x14, 0x46), Color.FromRgb(0x0A, 0x46, 0xE0), new Point(0, 0), new Point(1, 1)), null, rect);
        Glow(dc, rect, 0.88, 0.08, 0.65, Color.FromArgb(0xB0, 0x4C, 0xC2, 0xFF));
        Glow(dc, rect, 0.05, 0.95, 0.55, Color.FromArgb(0x90, 0x3B, 0x2B, 0xD9));
    });

    /// <summary>The sample background picture: warm glows on a dark sky.</summary>
    static BitmapSource Art(double width, double height) => Draw(width, height, (dc, rect) =>
    {
        dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0x3A, 0x16, 0x6E), Color.FromRgb(0x08, 0x4A, 0x78), 90), null, rect);
        Glow(dc, rect, 0.80, 0.22, 0.50, Color.FromArgb(0xFF, 0xFF, 0x7A, 0x45));
        Glow(dc, rect, 0.52, 0.88, 0.42, Color.FromArgb(0xE8, 0xE0, 0x45, 0x7B));
        Glow(dc, rect, 0.12, 0.18, 0.38, Color.FromArgb(0xC8, 0x22, 0xD3, 0xEE));
    });

    static void Glow(DrawingContext dc, Rect rect, double x, double y, double radius, Color color)
    {
        var center = new Point(rect.Width * x, rect.Height * y);
        var r = radius * Math.Max(rect.Width, rect.Height);
        var brush = new RadialGradientBrush(color, Color.FromArgb(0, color.R, color.G, color.B))
        {
            MappingMode = BrushMappingMode.Absolute, Center = center, GradientOrigin = center, RadiusX = r, RadiusY = r,
        };
        dc.DrawRectangle(brush, null, rect);
    }

    static BitmapSource Draw(double width, double height, Action<DrawingContext, Rect> draw)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
            draw(dc, new Rect(0, 0, width, height));
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(width * 2), (int)Math.Ceiling(height * 2), 192, 192, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }
}
