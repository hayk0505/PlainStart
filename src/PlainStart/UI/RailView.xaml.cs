using System.Globalization;
using System.Security.Principal;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using PlainStart.Core.Diagnostics;
using PlainStart.Core.Settings;
using PlainStart.Shell;

namespace PlainStart.UI;

/// <summary>The narrow icon column on the left: account, folders, settings, power.</summary>
public partial class RailView : UserControl
{
    public RailView() => InitializeComponent();

    public void Initialize(IReadOnlyList<RailItem> items, Action hideMenu, Action openSettings, Action openHelp)
    {
        TopItems.Children.Clear();
        BottomItems.Children.Clear();
        foreach (var item in items)
        {
            var button = new Button
            {
                Style = (Style)FindResource("RailButton"),
                ToolTip = item.Label,
                Content = item.Kind == RailKind.Account ? AccountContent(item) : Glyph(item.Glyph),
            };
            button.Click += (_, _) => RailActions.Run(item, button, hideMenu, openSettings, openHelp);
            (item.Kind == RailKind.Power ? BottomItems : TopItems).Children.Add(button);
            if (item.Kind == RailKind.Help)
                HelpButton = button;
        }
    }

    /// <summary>The "How to use PlainStart" (?) button, for the first-open pointer.</summary>
    internal Button? HelpButton { get; private set; }

    FrameworkElement Glyph(string hex) => new TextBlock
    {
        Style = (Style)FindResource("RailGlyph"),
        Text = int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var code) ? char.ConvertFromUtf32(code) : "?",
    };

    /// <summary>False in the help-picture tool, so the user's photo never ends up in a picture.</summary>
    internal static bool ShowAccountPicture { get; set; } = true;

    FrameworkElement AccountContent(RailItem item)
    {
        var picture = ShowAccountPicture ? LoadAccountPicture() : null;
        if (picture is null)
            return Glyph(item.Glyph);
        return new Ellipse28(picture);
    }

    /// <summary>The account picture Windows stores per user, if one was set.</summary>
    static ImageSource? LoadAccountPicture()
    {
        try
        {
            var sid = WindowsIdentity.GetCurrent().User?.Value;
            if (sid is null)
                return null;
            using var key = Registry.LocalMachine.OpenSubKey($@"SOFTWARE\Microsoft\Windows\CurrentVersion\AccountPicture\Users\{sid}");
            var path = key?.GetValue("Image96") as string ?? key?.GetValue("Image64") as string;
            if (path is null || !File.Exists(path))
                return null;
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(path);
            bmp.DecodePixelWidth = 64;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch (Exception ex)
        {
            Log.Write(ex, "Account picture");
            return null;
        }
    }

    sealed class Ellipse28 : System.Windows.Shapes.Shape
    {
        readonly EllipseGeometry _geometry = new(new Point(14, 14), 14, 14);

        public Ellipse28(ImageSource picture)
        {
            Width = 28;
            Height = 28;
            Fill = new ImageBrush(picture) { Stretch = Stretch.UniformToFill };
        }

        protected override Geometry DefiningGeometry => _geometry;
    }
}
