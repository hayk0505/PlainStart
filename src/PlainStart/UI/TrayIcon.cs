using System.Runtime.InteropServices;
using PlainStart.Core.Diagnostics;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace PlainStart.UI;

/// <summary>Notification-area icon: the obvious way to reach settings or quit PlainStart.</summary>
internal sealed class TrayIcon : IDisposable
{
    readonly Forms.NotifyIcon _icon;
    readonly Drawing.Icon _image;
    readonly IntPtr _hicon; // only for the drawn fallback icon

    public TrayIcon(Action openMenu, Action openSettings, Action restartHooks, Action exit)
    {
        (_image, _hicon) = LoadIcon();
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Open menu", null, (_, _) => Safe(openMenu));
        menu.Items.Add("Settings", null, (_, _) => Safe(openSettings));
        menu.Items.Add("Restart hooks", null, (_, _) => Safe(restartHooks));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Exit PlainStart", null, (_, _) => Safe(exit));

        _icon = new Forms.NotifyIcon
        {
            Icon = _image,
            Text = "PlainStart",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
                Safe(openMenu);
        };
    }

    /// <summary>A short notification from the tray icon (Windows shows it as a toast).</summary>
    public void Notify(string text)
    {
        try { _icon.ShowBalloonTip(3000, "PlainStart", text, Forms.ToolTipIcon.None); }
        catch (Exception ex) { Log.Write(ex, "Tray notification"); }
    }

    static void Safe(Action action)
    {
        try { action(); }
        catch (Exception ex) { Log.Write(ex, "Tray command"); }
    }

    /// <summary>
    /// PlainStart's own icon (PlainStart.ico, built in) at the tray's size for this screen: 16 px at
    /// 100 % scaling, 20 at 125 %, 24 at 150 %, 32 at 200 %. If it can't be read, the drawn panes.
    /// </summary>
    static (Drawing.Icon, IntPtr) LoadIcon()
    {
        try
        {
            using var stream = typeof(TrayIcon).Assembly.GetManifestResourceStream("PlainStart.ico");
            if (stream is not null)
                return (new Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize), IntPtr.Zero);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or ExternalException)
        {
            Log.Write(ex, "Loading the tray icon");
        }
        return DrawIcon();
    }

    /// <summary>Four light-blue panes: the fallback if the built-in icon can't be read.</summary>
    static (Drawing.Icon, IntPtr) DrawIcon()
    {
        using var bmp = new Drawing.Bitmap(32, 32);
        using (var g = Drawing.Graphics.FromImage(bmp))
        {
            g.SmoothingMode = Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Drawing.Color.Transparent);
            using var brush = new Drawing.SolidBrush(Drawing.Color.FromArgb(0x4C, 0xC2, 0xFF));
            foreach (var (x, y) in new[] { (3, 3), (17, 3), (3, 17), (17, 17) })
                g.FillRectangle(brush, x, y, 12, 12);
        }
        var hicon = bmp.GetHicon();
        return (Drawing.Icon.FromHandle(hicon), hicon);
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _image.Dispose();
        if (_hicon != IntPtr.Zero)
            DestroyIcon(_hicon);
    }

    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr handle);
}
