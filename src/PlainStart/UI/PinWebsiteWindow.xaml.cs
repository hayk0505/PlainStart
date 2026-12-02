using System.Windows;
using PlainStart.Core.Catalog;

namespace PlainStart.UI;

/// <summary>The + menu's "Pin website…": an address and an optional name.</summary>
public partial class PinWebsiteWindow : Window
{
    public PinWebsiteWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => Address.Focus();
        Address.TextChanged += (_, _) => AddressError.Visibility = Visibility.Collapsed;
        PinButton.Click += (_, _) =>
        {
            if (WebsiteShortcut.NormalizeUrl(Address.Text) is not { } url)
            {
                AddressError.Visibility = Visibility.Visible;
                Address.Focus();
                Address.SelectAll();
                return;
            }
            Url = url;
            WebsiteName = NameBox.Text;
            DialogResult = true;
        };
    }

    /// <summary>The normalized http(s) address once Pin was pressed.</summary>
    public string? Url { get; private set; }

    /// <summary>The name typed (may be blank: the site's address is used then).</summary>
    public string? WebsiteName { get; private set; }
}
