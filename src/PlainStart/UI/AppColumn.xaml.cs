using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PlainStart.Core.Catalog;
using PlainStart.Core.Layout;
using PlainStart.Shell;

namespace PlainStart.UI;

/// <summary>Middle column: Suggested, Recently installed, A–Z with folders, or search results.</summary>
public partial class AppColumn : UserControl
{
    readonly ObservableCollection<RowModel> _rows = [];
    MenuModel? _model;
    IconLoader? _icons;
    int _iconPx = 24;

    public AppColumn()
    {
        InitializeComponent();
        List.ItemsSource = _rows;
        List.PreviewMouseWheel += OnMouseWheel;
    }

    /// <summary>
    /// Scroll a fixed distance per wheel notch (about three rows), independent of the theme's
    /// ScrollViewer behaviour, which scrolled far too little in pixel mode.
    /// </summary>
    void OnMouseWheel(object sender, MouseWheelEventArgs e)
    {
        var viewer = FindScrollViewer(List);
        if (viewer is null)
            return;
        viewer.ScrollToVerticalOffset(viewer.VerticalOffset - e.Delta * 0.9);
        e.Handled = true;
    }

    static ScrollViewer? FindScrollViewer(DependencyObject root)
    {
        if (root is ScrollViewer sv)
            return sv;
        for (var i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
        {
            if (FindScrollViewer(System.Windows.Media.VisualTreeHelper.GetChild(root, i)) is { } found)
                return found;
        }
        return null;
    }

    public bool IsSearching => SearchBorder.Visibility == Visibility.Visible;

    Func<bool> _isLocked = () => false;
    Func<int> _currentPage = () => 0;

    public void Initialize(MenuModel model, IconLoader icons, Func<bool> isLocked, Func<int> currentPage)
    {
        _model = model;
        _icons = icons;
        _isLocked = isLocked;
        _currentPage = currentPage;
        _iconPx = (int)Math.Round(24 * VisualTreeHelperDpi());
    }

    /// <summary>Rebuilds the normal (non-search) view.</summary>
    public void Render()
    {
        if (_model is null || IsSearching)
            return;
        _rows.Clear();
        var suggested = _model.Suggested();
        if (suggested.Count > 0)
        {
            _rows.Add(new HeaderRow("Suggested", isLetter: false));
            foreach (var app in suggested)
                _rows.Add(MakeRow(app, indented: false));
        }
        var recent = _model.RecentlyInstalled();
        if (recent.Count > 0)
        {
            _rows.Add(new HeaderRow("Recently installed", isLetter: false));
            foreach (var app in recent)
                _rows.Add(MakeRow(app, indented: false));
        }
        foreach (var section in _model.Sections())
        {
            _rows.Add(new HeaderRow(section.Header, isLetter: true));
            foreach (var item in section.Items)
            {
                _rows.Add(item switch
                {
                    AppItem a => MakeRow(a.App, indented: false),
                    FolderItem f => new FolderRow(f),
                    _ => throw new InvalidOperationException(),
                });
            }
        }
        if (List.Items.Count > 0)
            List.ScrollIntoView(List.Items[0]);
    }

    /// <summary>Called when the menu opens: leave search, show fresh Suggested/Recent.</summary>
    public void Reset()
    {
        EndSearch();
        Render();
    }

    /// <summary>Starts or continues a search with typed text.</summary>
    public void BeginSearch(string text)
    {
        if (!IsSearching)
        {
            SearchBorder.Visibility = Visibility.Visible;
            SearchBox.Text = "";
        }
        SearchBox.Focus();
        SearchBox.SelectedText = text;
        SearchBox.CaretIndex = SearchBox.Text.Length;
    }

    /// <summary>Esc: clear the search if there is one (returns true), otherwise let the menu close.</summary>
    public bool TryClearSearch()
    {
        if (!IsSearching)
            return false;
        EndSearch();
        Render();
        return true;
    }

    void EndSearch()
    {
        SearchBox.TextChanged -= OnSearchChanged;
        SearchBox.Text = "";
        SearchBox.TextChanged += OnSearchChanged;
        SearchBorder.Visibility = Visibility.Collapsed;
    }

    void OnSearchChanged(object sender, TextChangedEventArgs e)
    {
        if (_model is null)
            return;
        if (SearchBox.Text.Length == 0)
        {
            EndSearch();
            Render();
            Window.GetWindow(this)?.Focus();
            return;
        }
        _rows.Clear();
        foreach (var app in _model.Search(SearchBox.Text))
            _rows.Add(MakeRow(app, indented: false));
        List.SelectedIndex = _rows.Count > 0 ? 0 : -1;
        if (_rows.Count == 0)
            _rows.Add(new HeaderRow("No results", isLetter: false));
    }

    void OnSearchKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Down:
                MoveSelection(+1);
                e.Handled = true;
                break;
            case Key.Up:
                MoveSelection(-1);
                e.Handled = true;
                break;
            case Key.Enter:
                if (List.SelectedItem is AppRow row)
                    _model?.Launch(row.App);
                e.Handled = true;
                break;
        }
    }

    void MoveSelection(int delta)
    {
        if (_rows.Count == 0 || _rows[0] is not AppRow)
            return;
        var i = Math.Clamp(List.SelectedIndex + delta, 0, _rows.Count - 1);
        List.SelectedIndex = i;
        List.ScrollIntoView(List.SelectedItem);
    }

    AppRow MakeRow(AppEntry app, bool indented)
    {
        var row = new AppRow(app, _model?.IsNew(app) == true, indented);
        _icons?.GetAsync(app, _iconPx).ContinueWith(t =>
        {
            if (t.IsCompletedSuccessfully && t.Result is { } img)
                Dispatcher.BeginInvoke(() => row.Icon = img);
        }, TaskScheduler.Default);
        return row;
    }

    void OnAppClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is AppRow row)
            _model?.Launch(row.App);
    }

    Point? _dragStart;

    void OnRowMouseDown(object sender, MouseButtonEventArgs e) => _dragStart = e.GetPosition(this);

    /// <summary>Dragging an app onto the tile groups pins it there.</summary>
    void OnRowMouseMove(object sender, MouseEventArgs e)
    {
        if (_dragStart is not { } origin || e.LeftButton != MouseButtonState.Pressed
            || (sender as FrameworkElement)?.DataContext is not AppRow row || _isLocked())
            return;
        var delta = e.GetPosition(this) - origin;
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;
        _dragStart = null;
        DragDrop.DoDragDrop((DependencyObject)sender, new DataObject(DragFormats.App, row.App.Key), DragDropEffects.Move);
    }

    void OnFolderClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not FolderRow folder)
            return;
        var index = _rows.IndexOf(folder);
        if (index < 0)
            return;
        if (folder.IsExpanded)
        {
            for (var i = 0; i < folder.Folder.Apps.Count && index + 1 < _rows.Count; i++)
                _rows.RemoveAt(index + 1);
        }
        else
        {
            var at = index + 1;
            foreach (var app in folder.Folder.Apps)
                _rows.Insert(at++, MakeRow(app, indented: true));
        }
        folder.IsExpanded = !folder.IsExpanded;
    }

    void OnAppRightClick(object sender, MouseButtonEventArgs e)
    {
        if (_model is null || (sender as FrameworkElement)?.DataContext is not AppRow row)
            return;
        e.Handled = true;
        var app = row.App;
        var menu = MenuItems.NewMenu((FrameworkElement)sender);

        if (!_isLocked())
        {
            var pinTo = MenuItems.Sub("Pin to group", Glyphs.Pin);
            var pages = LayoutEditor.PageCount(_model.Layout);
            for (var p = 0; p < pages; p++)
            {
                // With several pages, one submenu per page; with one, the groups directly.
                var target = pinTo;
                if (pages > 1)
                {
                    target = MenuItems.Sub($"Page {p + 1}", Glyphs.Page);
                    pinTo.Items.Add(target);
                }
                foreach (var group in LayoutEditor.GroupsOnPage(_model.Layout, p).OrderBy(g => g.Column).ThenBy(g => g.Order))
                {
                    var g = group;
                    target.Items.Add(Item(LayoutEditor.MenuName(g), Glyphs.Group, () => _model.EditLayout(d => LayoutEditor.PinApp(d, app.Key, g.Id, int.MaxValue))));
                }
            }
            pinTo.Items.Add(new Separator());
            pinTo.Items.Add(Item("New group", Glyphs.Add, () => _model.EditLayout(d => LayoutEditor.PinAppToNewGroup(d, app.Key, 0, 1, _currentPage()))));
            menu.Items.Add(pinTo);

            if (LayoutEditor.IsPinned(_model.Layout, app.Key))
                menu.Items.Add(Item("Unpin", Glyphs.Unpin, () => _model.EditLayout(d => LayoutEditor.Unpin(d, app.Key))));
            menu.Items.Add(new Separator());
        }
        if (!app.IsPackaged)
            menu.Items.Add(Item("Run as administrator", Glyphs.Admin, () => Launcher.RunAsAdmin(app), hide: true));
        if (app.ShortcutPath is not null)
            menu.Items.Add(Item("Open file location", Glyphs.FileLocation, () => Launcher.OpenFileLocation(app), hide: true));
        menu.Items.Add(Item("Uninstall", Glyphs.Delete, () => Launcher.OpenUri("ms-settings:appsfeatures"), hide: true));
        menu.IsOpen = true;
    }

    MenuItem Item(string header, string glyph, Action action, bool hide = false) =>
        MenuItems.Item(header, glyph, () =>
        {
            if (hide)
                Hide();
            action();
        });

    void Hide() => (Window.GetWindow(this) as MenuWindow)?.HideMenu();

    double VisualTreeHelperDpi() => System.Windows.Media.VisualTreeHelper.GetDpi(this).DpiScaleX;
}
