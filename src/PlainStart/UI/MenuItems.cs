using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace PlainStart.UI;

/// <summary>Segoe Fluent Icons glyphs used in PlainStart's menus and buttons.</summary>
static class Glyphs
{
    public const string Add = "";
    public const string Edit = "";          // the ≡ shown on a group title
    public const string Rename = "";
    public const string Delete = "";
    public const string Group = "";
    public const string Pin = "";
    public const string Unpin = "";
    public const string AllApps = "";
    public const string Lock = "";
    public const string Unlock = "";
    public const string Refresh = "";
    public const string Settings = "";
    public const string Size = "";
    public const string Small = "";
    public const string Wide = "";
    public const string Admin = "";
    public const string FileLocation = "";
    public const string Account = "";
    public const string SignOut = "";
    public const string Sleep = "";
    public const string Power = "";
    public const string Restart = "";
    public const string Clear = "";
    public const string Folder = "";
    public const string Page = "";
    public const string ChevronLeft = "";
    public const string ChevronRight = "";
    public const string Keyboard = "";
    public const string Search = "";
    public const string FileExplorer = "";
    public const string Personalize = "";
    public const string Tray = "";
    public const string Home = "";
}

/// <summary>Context-menu items with an icon in the icon column: every PlainStart menu item has one.</summary>
static class MenuItems
{
    /// <summary>
    /// A context menu for <paramref name="target"/> in the menu window's normal text. A menu otherwise
    /// takes its font from its target: a group title's small semi-bold, or the + button's icon font.
    /// </summary>
    public static ContextMenu NewMenu(FrameworkElement target, PlacementMode placement = PlacementMode.MousePoint) => new()
    {
        PlacementTarget = target,
        Placement = placement,
        FontFamily = (FontFamily)Application.Current.FindResource("TextFont"),
        FontSize = Window.GetWindow(target)?.FontSize ?? SystemFonts.MessageFontSize,
        FontWeight = FontWeights.Normal,
    };

    public static MenuItem Item(string header, string glyph, Action action)
    {
        var mi = Sub(header, glyph);
        mi.Click += (_, _) => action();
        return mi;
    }

    /// <summary>An item without its own action, e.g. one that opens a submenu.</summary>
    public static MenuItem Sub(string header, string glyph) => new() { Header = header, Icon = Glyph(glyph) };

    /// <summary>An item whose icon is an image (an app's icon), set when it has loaded.</summary>
    public static MenuItem WithImage(string header, Image image, Action action)
    {
        var mi = new MenuItem { Header = header, Icon = image };
        mi.Click += (_, _) => action();
        return mi;
    }

    public static TextBlock Glyph(string glyph, double size = 14) => new()
    {
        Text = glyph,
        FontFamily = (FontFamily)Application.Current.FindResource("IconFont"),
        FontSize = size,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
    };
}
