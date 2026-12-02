using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using PlainStart.Core.Diagnostics;
using PlainStart.Core.Input;
using PlainStart.Core.Placement;
using PlainStart.Core.Storage;
using PlainStart.Interop;
using PlainStart.Shell;

namespace PlainStart.UI;

/// <summary>
/// The menu. Created once at startup and kept hidden; opening it is just position + show + activate.
/// </summary>
public partial class MenuWindow : Window
{
    static readonly uint TaskbarCreatedMessage = Native.RegisterWindowMessageW("TaskbarCreated");

    readonly AppServices _services;
    IntPtr _hwnd;

    /// <summary>Broadcast messages other components care about: settings/display/DPI changes, Explorer restart, power, session.</summary>
    public event Action<int, IntPtr, IntPtr>? WindowMessage;

    /// <summary>Raised after the menu became visible.</summary>
    public event Action? MenuShown;

    /// <summary>Raised when the menu was hidden.</summary>
    public event Action? MenuHidden;

    /// <summary>A path sent by "Pin to PlainStart" (another PlainStart process, started by Explorer).</summary>
    public event Action<string>? PinRequested;

    /// <summary>Group columns currently drawn (new pins go to the end of the first one).</summary>
    public int GroupColumnCount => Groups.ColumnCount;

    /// <summary>Set by the app to open the settings window.</summary>
    public Action OpenSettings { get; set; } = () => { };

    /// <summary>Set by the app to open the "How to use PlainStart" page.</summary>
    public Action OpenHelp { get; set; } = () => { };

    public MenuWindow(AppServices services)
    {
        _services = services;
        InitializeComponent();
        Rail.Initialize(services.Settings.Rail, HideMenu, () => OpenSettings(), () =>
        {
            MarkHelpSeen();
            OpenHelp();
        });
        SourceInitialized += OnSourceInitialized;
        // Losing focus closes the menu, except to a dialog it opened (Pin file…, Pin website…).
        Deactivated += (_, _) =>
        {
            if (!_holdOpen)
                HideMenu();
        };
        PreviewKeyDown += OnPreviewKeyDown;
        // Alt+F4 or a WM_CLOSE on the open menu must only hide it: the menu window is the app's
        // message window, and quitting would leave the Win key with Windows' menu.
        Closing += (_, e) =>
        {
            if (_allowClose || Dispatcher.HasShutdownStarted)
                return;
            e.Cancel = true;
            HideMenu();
        };
        // Backstop: if the window is destroyed anyway, quit cleanly instead of leaving a process
        // with hooks but no window.
        Closed += (_, _) =>
        {
            if (Application.Current is { } app && !app.Dispatcher.HasShutdownStarted)
            {
                Log.Write("Menu window closed; exiting");
                app.Shutdown();
            }
        };
    }

    bool _holdOpen;

    /// <summary>Shows a dialog owned by the menu; the menu stays open behind it and gets focus back.</summary>
    public bool? RunDialog(Func<Window, bool?> show)
    {
        _holdOpen = true;
        try
        {
            return show(this);
        }
        finally
        {
            _holdOpen = false;
            if (IsVisible)
                Activate();
        }
    }

    bool IsLocked => _services.Settings.LockLayout;

    void SetLocked(bool locked)
    {
        _services.Settings.LockLayout = locked;
        _services.SaveSettings();
        Log.Write(locked ? "Menu locked" : "Menu unlocked");
        RenderContent();
    }

    /// <summary>Remembers the page shown, so the menu opens on it next time (also after a restart).</summary>
    void SavePage(int page)
    {
        if (_services.Settings.CurrentPage == page)
            return;
        _services.Settings.CurrentPage = page;
        _services.SaveSettings();
    }

    /// <summary>Forgets every loaded icon and loads them again (and re-reads the app list).</summary>
    void RefreshIcons()
    {
        _services.Icons.Clear();
        RenderContent();
        _services.Catalog?.RefreshNow();
    }

    /// <summary>Connects the app column and tile groups to the data.</summary>
    public void InitializeContent(MenuModel model, IconLoader icons)
    {
        Apps.Initialize(model, icons, () => IsLocked, () => Groups.CurrentPage);
        Groups.Initialize(model, icons, () => _services.Settings.TilesPerRow,
            new GroupCommands(() => IsLocked, SetLocked, RefreshIcons, () => OpenSettings(), RunDialog,
                SavedPage: () => _services.Settings.CurrentPage, SavePage: SavePage));
        model.Changed += RenderContent;
        model.LaunchRequested += HideMenu;
        EscapeHandledByContent = () => Groups.TryCancelRename() || Apps.TryClearSearch();
        PreviewTextInput += OnPreviewTextInput;
        // Clicking anywhere outside the group-name box, or closing the menu, ends rename mode.
        PreviewMouseDown += (_, e) =>
        {
            if (Groups.IsRenaming && !Groups.IsInRenameBox(e.OriginalSource as DependencyObject))
                Groups.EndRename(commit: true);
        };
        MenuHidden += () => Groups.EndRename(commit: true);
        RenderContent();
        ApplyBackground();
        // Laid out by then, so the pointer can find the ? button.
        MenuShown += () => Dispatcher.BeginInvoke(ShowHelpPointer, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    // ---- first open: point at the ? (How to use PlainStart) ----

    /// <summary>
    /// Until the help page has been opened once (or the pointer dismissed): a pulsing ring around the
    /// ? on the rail and a bubble beside it. Clicking the bubble opens the help page; × dismisses it.
    /// </summary>
    void ShowHelpPointer()
    {
        Hints.Children.Clear();
        if (_services.Settings.HelpSeen || Rail.HelpButton is not { IsVisible: true } button)
            return;
        Root.UpdateLayout();
        var bounds = button.TransformToAncestor(Root).TransformBounds(new Rect(button.RenderSize));
        var accent = (Brush)FindResource("AccentBrush");
        var dark = new SolidColorBrush(Color.FromRgb(0x10, 0x10, 0x10));

        var ring = new Border
        {
            Width = bounds.Width + 8,
            Height = bounds.Height + 8,
            CornerRadius = new CornerRadius(8),
            BorderBrush = accent,
            BorderThickness = new Thickness(2),
            IsHitTestVisible = false,
        };
        Canvas.SetLeft(ring, bounds.Left - 4);
        Canvas.SetTop(ring, bounds.Top - 4);
        ring.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(1, 0.25, TimeSpan.FromMilliseconds(900))
        {
            AutoReverse = true,
            RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever,
        });

        var close = new System.Windows.Controls.Button
        {
            Style = (Style)FindResource("FlatButton"),
            Content = MenuItems.Glyph(Glyphs.Clear, 9),
            Foreground = dark,
            Width = 20,
            Height = 20,
            Margin = new Thickness(8, 0, 0, 0),
            ToolTip = "Don't show this again",
            Focusable = false,
        };
        close.Click += (_, e) =>
        {
            e.Handled = true;
            MarkHelpSeen();
        };
        var text = new System.Windows.Controls.TextBlock
        {
            Text = "New here? See how to use PlainStart",
            Foreground = dark,
            FontWeight = FontWeights.SemiBold,
            FontSize = 13,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var bubble = new Border
        {
            Background = accent,
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 7, 6, 7),
            Cursor = Cursors.Hand,
            Child = new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Children = { text, close } },
        };
        bubble.MouseLeftButtonUp += (_, _) =>
        {
            MarkHelpSeen();
            HideMenu();
            OpenHelp();
        };
        bubble.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var bubbleTop = bounds.Top + bounds.Height / 2 - bubble.DesiredSize.Height / 2;
        Canvas.SetLeft(bubble, bounds.Right + 16);
        Canvas.SetTop(bubble, bubbleTop);

        // A small arrow from the bubble towards the button.
        var arrow = new System.Windows.Shapes.Polygon
        {
            Fill = accent,
            Points = [new Point(0, 6), new Point(7, 0), new Point(7, 12)],
            IsHitTestVisible = false,
        };
        Canvas.SetLeft(arrow, bounds.Right + 9);
        Canvas.SetTop(arrow, bounds.Top + bounds.Height / 2 - 6);

        Hints.Children.Add(ring);
        Hints.Children.Add(arrow);
        Hints.Children.Add(bubble);
    }

    /// <summary>The help page was opened, or the pointer dismissed: never point again.</summary>
    void MarkHelpSeen()
    {
        Hints.Children.Clear();
        if (_services.Settings.HelpSeen)
            return;
        _services.Settings.HelpSeen = true;
        _services.SaveSettings();
    }

    public void RenderContent()
    {
        Apps.Render();
        Groups.Render();
    }

    /// <summary>Shows the user's picture behind the whole menu, or the frosted glass when there is none.</summary>
    public void ApplyBackground()
    {
        var name = _services.Settings.BackgroundImage;
        var image = name is null ? null : MenuBackground.Load(Path.Combine(AppPaths.DataDir, name));
        if (image is null)
        {
            Picture.Background = null;
            Picture.Visibility = Visibility.Collapsed;
            return;
        }
        var brush = new ImageBrush(image) { Stretch = Stretch.UniformToFill, AlignmentX = AlignmentX.Center, AlignmentY = AlignmentY.Center };
        // The picture is usually shrunk a lot (screen-wide decode into the menu); the default linear
        // scaling makes detailed photos look grainy.
        RenderOptions.SetBitmapScalingMode(brush, BitmapScalingMode.HighQuality);
        brush.Freeze();
        Picture.Background = brush;
        Picture.Visibility = Visibility.Visible;
    }

    /// <summary>Typing anywhere in the menu starts a search.</summary>
    void OnPreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (Keyboard.FocusedElement is System.Windows.Controls.TextBox || string.IsNullOrEmpty(e.Text) || char.IsControl(e.Text[0]))
            return;
        Apps.BeginSearch(e.Text);
        e.Handled = true;
    }

    bool _allowClose;

    /// <summary>Called by every deliberate exit path (tray Exit, settings Exit, --quit).</summary>
    public void PrepareToQuit() => _allowClose = true;

    public IntPtr Handle => _hwnd;
    public bool IsMenuVisible => IsVisible && _animation != AnimationKind.Closing;

    /// <summary>Creates the native window without showing it, so it can receive messages.</summary>
    public void CreateHidden() => _hwnd = new WindowInteropHelper(this).EnsureHandle();

    public void Toggle(ToggleRequest request)
    {
        if (IsMenuVisible)
            HideMenu();
        else
            ShowMenu(request);
    }

    public void ShowMenu(ToggleRequest request)
    {
        // Pressed again while fading out: turn around and fade back in from where it is.
        if (_animation == AnimationKind.Closing)
        {
            StartAnimation(AnimationKind.Opening, MenuAnimation.OpenElapsedFor(_opacity));
            Activate();
            FocusHelper.ForceForeground(_hwnd);
            MenuShown?.Invoke();
            return;
        }

        _area = MonitorInfo.For(request, _hwnd, _services.Clicks.Buttons);
        var animate = AnimationsEnabled;
        SetAlpha(animate ? 0 : 1);
        PlaceWindow(_area.Value, animate ? MenuAnimation.SlideDistance : 0);
        Apps.Reset();
        Show();
        Activate();
        FocusHelper.ForceForeground(_hwnd);
        if (animate)
            StartAnimation(AnimationKind.Opening, TimeSpan.Zero);
        MenuShown?.Invoke();
    }

    MonitorArea? _area;
    int _targetX, _targetY;
    (int Dx, int Dy) _slide = (0, 1);

    /// <summary>
    /// Next to the taskbar, on whichever screen edge it is, at the start, middle or end along it as
    /// chosen in settings.
    /// </summary>
    void PlaceWindow(MonitorArea area, double offsetDips = 0)
    {
        var s = _services.Settings;
        var rect = MenuPlacement.Place(area.FreeAreaDips, s.MenuWidth, s.MenuHeight, s.Position, area.Edge);
        _targetX = (int)Math.Round(rect.X * area.Scale);
        _targetY = (int)Math.Round(rect.Y * area.Scale);
        _slide = MenuPlacement.SlideFrom(area.Edge);
        var offset = (int)Math.Round(offsetDips * area.Scale);
        Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST,
            _targetX + _slide.Dx * offset, _targetY + _slide.Dy * offset,
            (int)Math.Round(rect.Width * area.Scale), (int)Math.Round(rect.Height * area.Scale),
            Native.SWP_NOACTIVATE);
    }

    public void HideMenu()
    {
        // While a dialog it opened is up (Pin website…), the menu stays: hiding it would leave the
        // dialog alone on screen, and closing the dialog would hand focus to the hidden menu.
        if (!IsVisible || _animation == AnimationKind.Closing || _holdOpen)
            return;
        if (AnimationsEnabled)
        {
            // Continue from the current opacity if it was still fading in.
            var p = Math.Sqrt(Math.Clamp(1 - _opacity, 0, 1));
            StartAnimation(AnimationKind.Closing, TimeSpan.FromTicks((long)(MenuAnimation.CloseDuration.Ticks * p)));
        }
        else
        {
            StopAnimation();
            Hide();
        }
        MenuHidden?.Invoke();
    }

    // ---- open/close animation ----

    enum AnimationKind { None, Opening, Closing }

    AnimationKind _animation;
    readonly System.Diagnostics.Stopwatch _clock = new();
    TimeSpan _clockOffset;
    double _opacity = 1;

    /// <summary>Follows Windows' own switch: Settings → Accessibility → Visual effects → Animation effects.</summary>
    static bool AnimationsEnabled => SystemParameters.ClientAreaAnimation;

    void StartAnimation(AnimationKind kind, TimeSpan from)
    {
        if (_animation == AnimationKind.None)
            CompositionTarget.Rendering += OnAnimationFrame;
        _animation = kind;
        _clockOffset = from;
        _clock.Restart();
        OnAnimationFrame(this, EventArgs.Empty);
    }

    void StopAnimation()
    {
        if (_animation != AnimationKind.None)
            CompositionTarget.Rendering -= OnAnimationFrame;
        _animation = AnimationKind.None;
    }

    void OnAnimationFrame(object? sender, EventArgs e)
    {
        var elapsed = _clock.Elapsed + _clockOffset;
        var kind = _animation;
        var frame = kind == AnimationKind.Opening ? MenuAnimation.Open(elapsed) : MenuAnimation.Close(elapsed);
        SetAlpha(frame.Opacity);
        var scale = _area?.Scale ?? 1;
        var offset = (int)Math.Round(frame.Offset * scale);
        Native.SetWindowPos(_hwnd, IntPtr.Zero, _targetX + _slide.Dx * offset, _targetY + _slide.Dy * offset, 0, 0,
            Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
        if (!frame.Done)
            return;
        StopAnimation();
        if (kind == AnimationKind.Closing)
        {
            Hide();
            SetAlpha(1);
        }
    }

    /// <summary>Whole-window opacity, including the acrylic backdrop (layered window alpha).</summary>
    void SetAlpha(double opacity)
    {
        _opacity = Math.Clamp(opacity, 0, 1);
        Native.SetLayeredWindowAttributes(_hwnd, 0, (byte)Math.Round(_opacity * 255), Native.LWA_ALPHA);
    }

    void OnSourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        var source = HwndSource.FromHwnd(_hwnd)!;
        source.CompositionTarget.BackgroundColor = Colors.Transparent;
        WindowEffects.MakeToolWindow(_hwnd);
        WindowEffects.MakeLayered(_hwnd);
        if (!WindowEffects.ApplyBackdrop(_hwnd))
        {
            Log.Write("Acrylic backdrop unavailable; using a solid background");
            Root.Background = (Brush)FindResource("MenuSolidBrush");
        }
        Native.WTSRegisterSessionNotification(_hwnd, 0 /* NOTIFY_FOR_THIS_SESSION */);
        source.AddHook(WndProc);
    }

    void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && !EscapeHandledByContent())
        {
            HideMenu();
            e.Handled = true;
        }
    }

    /// <summary>Lets the menu content (search box) consume Esc first. Replaced in Task 8.</summary>
    public Func<bool> EscapeHandledByContent { get; set; } = () => false;

    IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Native.WM_NCHITTEST)
        {
            var hit = HitTestResizeEdges(lParam);
            if (hit != Native.HTCLIENT)
            {
                handled = true;
                return new IntPtr(hit);
            }
        }
        else if (msg == Native.WM_EXITSIZEMOVE)
        {
            _services.Settings.MenuWidth = ActualWidth;
            _services.Settings.MenuHeight = ActualHeight;
            _services.SaveSettings();
            // Snap back to the chosen position, e.g. re-center a centered menu after a side was dragged.
            if (_area is { } area)
                PlaceWindow(area);
        }
        else if (msg == Native.WM_COPYDATA)
        {
            var cds = System.Runtime.InteropServices.Marshal.PtrToStructure<Native.COPYDATASTRUCT>(lParam);
            if ((int)cds.dwData == SingleInstance.PinCopyDataTag && cds.lpData != IntPtr.Zero && cds.cbData >= 2)
            {
                var path = System.Runtime.InteropServices.Marshal.PtrToStringUni(cds.lpData, cds.cbData / 2 - 1);
                // Answer the sender right away; pin once this message has been handled.
                Dispatcher.BeginInvoke(() => PinRequested?.Invoke(path));
                handled = true;
                return new IntPtr(1);
            }
        }
        else if ((uint)msg == SingleInstance.ToggleMessage)
        {
            Toggle(new ToggleRequest(ToggleSource.Command, null));
            handled = true;
        }
        else if ((uint)msg == SingleInstance.QuitMessage)
        {
            App.Quit();
            handled = true;
        }
        else if (msg is Native.WM_SETTINGCHANGE or Native.WM_DISPLAYCHANGE or Native.WM_DPICHANGED
                 or Native.WM_POWERBROADCAST or Native.WM_WTSSESSION_CHANGE
                 || (uint)msg == TaskbarCreatedMessage)
        {
            try { WindowMessage?.Invoke(msg, wParam, lParam); }
            catch (Exception ex) { Log.Write(ex, $"Handling window message 0x{msg:X}"); }
        }
        return IntPtr.Zero;
    }

    /// <summary>
    /// Only the free edges resize: the edge facing the taskbar stays on it, and a side against the
    /// screen edge stays put (see <see cref="MenuPlacement.ResizableEdges"/>).
    /// </summary>
    int HitTestResizeEdges(IntPtr lParam)
    {
        if (!GetWindowRect(_hwnd, out var r))
            return Native.HTCLIENT;
        var x = unchecked((short)(long)lParam);
        var y = unchecked((short)((long)lParam >> 16));
        var edge = (int)Math.Ceiling(6 * VisualTreeHelper.GetDpi(this).DpiScaleX);
        var allowed = MenuPlacement.ResizableEdges(_services.Settings.Position, _area?.Edge ?? TaskbarEdge.Bottom);
        var top = allowed.HasFlag(ResizeEdges.Top) && y < r.Top + edge;
        var bottom = allowed.HasFlag(ResizeEdges.Bottom) && y >= r.Bottom - edge;
        var left = allowed.HasFlag(ResizeEdges.Left) && x < r.Left + edge;
        var right = allowed.HasFlag(ResizeEdges.Right) && x >= r.Right - edge;
        return (top, bottom, left, right) switch
        {
            (true, _, true, _) => Native.HTTOPLEFT,
            (true, _, _, true) => Native.HTTOPRIGHT,
            (true, _, _, _) => Native.HTTOP,
            (_, true, true, _) => Native.HTBOTTOMLEFT,
            (_, true, _, true) => Native.HTBOTTOMRIGHT,
            (_, true, _, _) => Native.HTBOTTOM,
            (_, _, true, _) => Native.HTLEFT,
            (_, _, _, true) => Native.HTRIGHT,
            _ => Native.HTCLIENT,
        };
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool GetWindowRect(IntPtr hWnd, out Native.RECT lpRect);
}
