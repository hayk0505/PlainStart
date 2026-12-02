using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using PlainStart.Core.Catalog;
using PlainStart.Core.Diagnostics;
using PlainStart.Core.Layout;
using PlainStart.Shell;

namespace PlainStart.UI;

/// <summary>What the groups' menus need from the rest of the app.</summary>
/// <param name="RunDialog">Shows a dialog owned by the menu, keeping the menu open behind it.</param>
/// <param name="SavedPage">The page to show first (the one used last).</param>
/// <param name="SavePage">Remembers the page now shown.</param>
public sealed record GroupCommands(
    Func<bool> IsLocked,
    Action<bool> SetLocked,
    Action RefreshIcons,
    Action OpenSettings,
    Func<Func<Window, bool?>, bool?> RunDialog,
    Func<int> SavedPage,
    Action<int> SavePage)
{
    public static readonly GroupCommands None = new(() => false, _ => { }, () => { }, () => { }, _ => null, () => 0, _ => { });
}

/// <summary>Right side: named groups of pinned tiles, laid out in as many columns as fit.</summary>
public partial class GroupsPanel : UserControl
{
    const double HorizontalMargins = 37; // Columns margin left + right (left = the title text's distance from the top)
    const double GroupSpacing = 32;      // + title row ≈ 40 px between groups
    const double HeaderHeight = 28;      // the title row; the rename box takes exactly this space
    const string UnnamedTitle = "Click here to name group";

    MenuModel? _model;
    IconLoader? _icons;
    Func<int> _tilesPerRow = () => 5;
    GroupCommands _commands = GroupCommands.None;
    int _iconPx = 32;
    TextBox? _renameBox;
    FrameworkElement? _renameHost; // the box and its × button
    string? _renameGroupId;
    readonly List<ColumnSlot> _slots = [];
    InsertionAdorner? _marker;

    /// <summary>What was drawn where, so drops can be mapped back to the layout.</summary>
    sealed record GroupSlot(GroupModel Group, FrameworkElement Panel, WrapPanel Tiles, List<int> RealIndexes);
    sealed record ColumnSlot(StackPanel Panel, List<GroupSlot> Groups);

    enum DropKind { IntoGroup, NewGroup, BetweenGroups }
    sealed record DropTarget(DropKind Kind, int Column, GroupSlot? Group, int TileIndex, int GroupIndex, Rect Marker);

    public GroupsPanel()
    {
        InitializeComponent();
        SizeChanged += (_, _) =>
        {
            if (_model is not null && ComputeColumnCount(VisibleGroups()) != ColumnCount)
                Render();
        };
        AllowDrop = true;
        DragOver += OnDragOver;
        DragLeave += (_, _) => _marker?.Clear();
        Drop += OnDrop;
        // Right-clicks that no title or tile handled: the menu for the whole area.
        MouseRightButtonUp += OnEmptySpaceRightClick;
        PreviewMouseWheel += OnWheel;
        MakePagerRefuseDrops();
    }

    /// <summary>Number of group columns currently drawn.</summary>
    public int ColumnCount { get; private set; } = 1;

    /// <summary>The page of groups shown (0 = first).</summary>
    public int CurrentPage { get; private set; }

    /// <summary>The groups on the shown page at the last render, so the page can be followed through renumbering.</summary>
    List<GroupModel>? _shownGroups;

    int PageCount => _model is null ? 1 : LayoutEditor.PageCount(_model.Layout);

    bool Locked => _commands.IsLocked();

    public void Initialize(MenuModel model, IconLoader icons, Func<int> tilesPerRow, GroupCommands commands)
    {
        _model = model;
        _icons = icons;
        _tilesPerRow = tilesPerRow;
        _commands = commands;
        CurrentPage = Math.Max(0, commands.SavedPage());
        _iconPx = (int)Math.Round(32 * VisualTreeHelper.GetDpi(this).DpiScaleX);
    }

    public void Render()
    {
        if (_model is null)
            return;
        _renameBox = null;
        _renameHost = null;
        _renameGroupId = null;
        _slots.Clear();
        Columns.Children.Clear();

        // Stay with the groups that were shown: an earlier page going away renumbers the pages after
        // it. If they all went (the page's last group was deleted or emptied), show the page before.
        var follow = LayoutEditor.FollowPage(_model.Layout, _shownGroups ?? [], CurrentPage);
        if (follow != CurrentPage)
        {
            CurrentPage = follow;
            _commands.SavePage(CurrentPage);
        }
        _shownGroups = LayoutEditor.GroupsOnPage(_model.Layout, CurrentPage);
        var pages = PageCount;
        BuildPager(pages);

        var tilesPerRow = _tilesPerRow();
        var visible = VisibleGroups();
        ColumnCount = ComputeColumnCount(visible);
        var columns = GroupLayout.Arrange(visible, ColumnCount);
        for (var c = 0; c < columns.Count; c++)
        {
            var column = new StackPanel
            {
                Width = tilesPerRow * GroupLayout.TilePitch,
                Margin = new Thickness(0, 0, c < columns.Count - 1 ? GroupLayout.ColumnPitch(tilesPerRow) - tilesPerRow * GroupLayout.TilePitch : 0, 0),
            };
            var slot = new ColumnSlot(column, []);
            foreach (var group in columns[c])
            {
                var g = BuildGroup(group, tilesPerRow);
                column.Children.Add(g.Panel);
                slot.Groups.Add(g);
            }
            Columns.Children.Add(column);
            _slots.Add(slot);
        }
    }

    /// <summary>Esc while renaming cancels the rename instead of closing the menu.</summary>
    public bool TryCancelRename()
    {
        if (_renameBox is null)
            return false;
        EndRename(commit: false);
        return true;
    }

    public bool IsRenaming => _renameBox is not null;

    /// <summary>True when <paramref name="element"/> is the rename box, its × button, or inside them.</summary>
    public bool IsInRenameBox(DependencyObject? element)
    {
        for (var e = element; e is not null; e = e is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(e) : LogicalTreeHelper.GetParent(e))
        {
            if (ReferenceEquals(e, _renameHost))
                return true;
        }
        return false;
    }

    /// <summary>Leaves rename mode: saves the typed name (blank is allowed) or restores the old one.</summary>
    public void EndRename(bool commit)
    {
        if (_renameBox is not { } box || _renameGroupId is not { } id || _model is null)
            return;
        _renameBox = null;
        _renameHost = null;
        _renameGroupId = null;
        if (commit)
            _model.EditLayout(d => LayoutEditor.RenameGroup(d, id, box.Text)); // re-renders
        else
            Render();
    }

    /// <summary>
    /// Groups with at least one installed tile, and groups added empty (Add group). A group whose
    /// tiles are all uninstalled apps stays in the layout but is hidden.
    /// </summary>
    List<GroupModel> VisibleGroups() =>
        _model is null ? [] : LayoutEditor.GroupsOnPage(_model.Layout, CurrentPage)
            .Where(g => g.Tiles.Count == 0 || g.Tiles.Any(t => _model.Resolve(t) is not null)).ToList();

    // ---- pages ----

    long _lastWheelTick;

    /// <summary>Shows another page (clamped), remembering it for the next time the menu opens.</summary>
    void ShowPage(int page)
    {
        page = Math.Clamp(page, 0, PageCount - 1);
        if (page == CurrentPage)
            return;
        if (_renameBox is not null)
            EndRename(commit: true);
        CurrentPage = page;
        _shownGroups = null; // chosen on purpose: nothing to follow
        _commands.SavePage(page);
        Render();
        Scroller.ScrollToTop();
    }

    /// <summary>The wheel flips pages when the page doesn't need scrolling; otherwise it scrolls.</summary>
    void OnWheel(object sender, MouseWheelEventArgs e)
    {
        if (PageCount < 2 || Scroller.ScrollableHeight > 0 || e.Delta == 0 || IsRenaming)
            return;
        e.Handled = true;
        // One page per burst: a touchpad swipe (with its inertia) or a fast spin sends many wheel
        // events close together; only the first after a 300 ms pause flips.
        var now = Environment.TickCount64;
        var startsBurst = now - _lastWheelTick > 300;
        _lastWheelTick = now;
        if (startsBurst)
            ShowPage(CurrentPage + (e.Delta < 0 ? 1 : -1));
    }

    /// <summary>A tile, group or A–Z app being dragged (not files or text from another program).</summary>
    static bool IsOwnDrag(DragEventArgs e) =>
        e.Data.GetDataPresent(DragFormats.Tile) || e.Data.GetDataPresent(DragFormats.Group) || e.Data.GetDataPresent(DragFormats.App);

    /// <summary>The pager's gaps and disabled arrows accept no drop (the spec: dropping on the pager does nothing).</summary>
    void MakePagerRefuseDrops()
    {
        Pager.Background = Brushes.Transparent;
        Pager.DragOver += (_, e) =>
        {
            if (e.Handled)
                return;
            _marker?.Clear();
            e.Effects = DragDropEffects.None;
            e.Handled = true;
        };
        Pager.Drop += (_, e) => e.Handled = true;
    }

    /// <summary>‹ • ● ›: the current page's dot is larger and brighter. Hidden with a single page.</summary>
    void BuildPager(int pages)
    {
        Pager.Children.Clear();
        Pager.Visibility = pages > 1 ? Visibility.Visible : Visibility.Collapsed;
        if (pages < 2)
            return;

        Pager.Children.Add(PagerArrow(Glyphs.ChevronLeft, "Previous page", CurrentPage - 1, CurrentPage > 0));
        for (var p = 0; p < pages; p++)
        {
            var page = p;
            var current = p == CurrentPage;
            var size = current ? 8.0 : 6.0;
            var dot = new Button
            {
                Style = (Style)FindResource("FlatButton"),
                Width = 18,
                Height = 18,
                ToolTip = $"Page {p + 1}",
                Focusable = false,
                Content = new Ellipse
                {
                    Width = size,
                    Height = size,
                    Fill = new SolidColorBrush(current ? Colors.White : Color.FromArgb(0x80, 0xFF, 0xFF, 0xFF)),
                    IsHitTestVisible = false, // so crossing the dot doesn't restart the drag-hover wait
                },
            };
            dot.Click += (_, _) => ShowPage(page);
            FlipOnDragHover(dot, () => page);
            Pager.Children.Add(dot);
        }
        Pager.Children.Add(PagerArrow(Glyphs.ChevronRight, "Next page", CurrentPage + 1, CurrentPage < pages - 1));
    }

    Button PagerArrow(string glyph, string tip, int page, bool enabled)
    {
        var arrow = new Button
        {
            Style = (Style)FindResource("FlatButton"),
            Width = 22,
            Height = 22,
            ToolTip = tip,
            Focusable = false,
            IsEnabled = enabled,
            Opacity = enabled ? 0.8 : 0.3,
            Content = MenuItems.Glyph(glyph, 10),
        };
        ((UIElement)arrow.Content).IsHitTestVisible = false;
        arrow.Click += (_, _) => ShowPage(page);
        if (enabled)
            FlipOnDragHover(arrow, () => page);
        return arrow;
    }

    /// <summary>
    /// While a tile or group is dragged, resting on a dot or arrow for half a second shows that page,
    /// so it can be dropped there. Dropping on the pager itself does nothing.
    /// </summary>
    void FlipOnDragHover(FrameworkElement target, Func<int> page)
    {
        target.AllowDrop = true;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            ShowPage(page());
        };
        target.DragEnter += (_, e) =>
        {
            if (!Locked && IsOwnDrag(e))
                timer.Start();
        };
        target.DragLeave += (_, _) => timer.Stop();
        target.DragOver += (_, e) =>
        {
            _marker?.Clear();
            e.Effects = !Locked && IsOwnDrag(e) ? DragDropEffects.Move : DragDropEffects.None;
            e.Handled = true;
        };
        target.Drop += (_, e) =>
        {
            timer.Stop();
            e.Handled = true;
        };
        // The pager is rebuilt when the page changes; a timer left running would flip again.
        target.Unloaded += (_, _) => timer.Stop();
    }

    int ComputeColumnCount(IReadOnlyList<GroupModel> visible)
    {
        // The last column needs no gutter after it.
        var available = ActualWidth - HorizontalMargins + GroupLayout.ColumnGutter;
        return GroupLayout.VisibleColumnCount(visible, available, _tilesPerRow());
    }

    GroupSlot BuildGroup(GroupModel group, int tilesPerRow)
    {
        var locked = Locked;
        var panel = new StackPanel { Margin = new Thickness(0, 0, 0, GroupSpacing) };
        panel.Children.Add(BuildHeader(group, locked));

        var tiles = new WrapPanel { Width = tilesPerRow * GroupLayout.TilePitch };
        var realIndexes = new List<int>();
        for (var i = 0; i < group.Tiles.Count; i++)
        {
            var app = _model!.Resolve(group.Tiles[i]);
            if (app is null)
                continue;
            var index = i;
            var tile = BuildTile(group, group.Tiles[i], app);
            DragStart.Attach(tile, () => Locked ? null : new DataObject(DragFormats.Tile, group.Id + "|" + index));
            tiles.Children.Add(tile);
            realIndexes.Add(i);
        }
        panel.Children.Add(tiles);
        // Outside the tiles panel, so drop positions still come from the real tiles only.
        if (group.Tiles.Count == 0 && !locked)
            panel.Children.Add(EmptyGroupHint(tilesPerRow));
        return new GroupSlot(group, panel, tiles, realIndexes);
    }

    /// <summary>
    /// The title row: the name (or "Click here to name group"), and + / ≡ at its right while the
    /// pointer is over it. Locked, it is only the name.
    /// </summary>
    Grid BuildHeader(GroupModel group, bool locked)
    {
        var row = new Grid { Height = HeaderHeight, Margin = new Thickness(0, 0, 0, 4), Background = Brushes.Transparent };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var unnamed = string.IsNullOrWhiteSpace(group.Name);
        var title = new TextBlock
        {
            Text = unnamed ? UnnamedTitle : group.Name,
            Style = (Style)FindResource("GroupHeader"),
            Margin = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        if (unnamed)
            title.Foreground = (Brush)FindResource("SecondaryTextBrush");
        row.Children.Add(title);
        if (locked)
        {
            title.Cursor = Cursors.Arrow;
            return row; // right-clicks fall through to the area's menu (Unlock menu)
        }

        title.ToolTip = "Click to rename";
        title.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            BeginRename(group.Id);
        };
        title.MouseRightButtonUp += (_, e) =>
        {
            e.Handled = true;
            var menu = MenuItems.NewMenu(title);
            menu.Items.Add(Item("Rename", Glyphs.Rename, () => BeginRename(group.Id)));
            menu.Items.Add(Item("Delete group", Glyphs.Delete, () => _model!.EditLayout(d => LayoutEditor.DeleteGroup(d, group.Id))));
            menu.IsOpen = true;
        };
        DragStart.Attach(title, () => Locked ? null : new DataObject(DragFormats.Group, group.Id));

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 0), Visibility = Visibility.Hidden };
        Grid.SetColumn(buttons, 1);
        var add = new Button { Style = (Style)FindResource("HeaderIconButton"), Content = Glyphs.Add, ToolTip = "Add" };
        add.Click += (_, _) => ShowAddMenu(add, group);
        var edit = new Button { Style = (Style)FindResource("HeaderIconButton"), Content = Glyphs.Edit, ToolTip = "Rename group" };
        edit.Click += (_, _) => BeginRename(group.Id);
        buttons.Children.Add(add);
        buttons.Children.Add(edit);
        row.Children.Add(buttons);
        row.MouseEnter += (_, _) => buttons.Visibility = Visibility.Visible;
        row.MouseLeave += (_, _) => buttons.Visibility = Visibility.Hidden;
        return row;
    }

    /// <summary>A dashed, tile-high box under an empty group's title, showing where apps can be dropped.</summary>
    FrameworkElement EmptyGroupHint(int tilesPerRow)
    {
        var hint = new Grid
        {
            Width = GroupLayout.ColumnWidth(tilesPerRow),
            Height = GroupLayout.TileSize,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        hint.Children.Add(new Rectangle
        {
            Stroke = new SolidColorBrush(Color.FromArgb(0x4D, 0xFF, 0xFF, 0xFF)),
            StrokeDashArray = [4, 3],
            RadiusX = 4,
            RadiusY = 4,
        });
        hint.Children.Add(new TextBlock
        {
            Text = "Drag apps here",
            FontSize = 12,
            Foreground = (Brush)FindResource("SecondaryTextBrush"),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return hint;
    }

    // ---- drag and drop ----

    void OnDragOver(object sender, DragEventArgs e)
    {
        var target = Locked ? null : HitTest(e);
        e.Effects = target is null ? DragDropEffects.None : DragDropEffects.Move;
        e.Handled = true;
        if (target is null)
        {
            _marker?.Clear();
            return;
        }
        if (_marker is null && AdornerLayer.GetAdornerLayer(Columns) is { } layer)
        {
            _marker = new InsertionAdorner(Columns, (Brush)FindResource("AccentBrush"));
            layer.Add(_marker);
        }
        _marker?.Show(target.Marker, dashed: target.Kind == DropKind.NewGroup);
    }

    void OnDrop(object sender, DragEventArgs e)
    {
        _marker?.Clear();
        var target = Locked ? null : HitTest(e);
        if (_model is null || target is null)
            return;
        e.Handled = true;
        // A drop right of the last column starts a new one (NewColumnTarget).
        var columns = Math.Max(ColumnCount, target.Column + 1);
        var page = CurrentPage;

        if (e.Data.GetData(DragFormats.Group) is string groupId)
        {
            _model.EditLayout(d => LayoutEditor.MoveGroup(d, groupId, target.Column, target.GroupIndex, columns, page));
        }
        else if (e.Data.GetData(DragFormats.Tile) is string tileRef && tileRef.Split('|') is [var fromGroup, var fromText]
                 && int.TryParse(fromText, out var fromIndex))
        {
            if (target.Kind == DropKind.NewGroup)
                _model.EditLayout(d => LayoutEditor.MoveTileToNewGroup(d, fromGroup, fromIndex, target.Column, columns, page));
            else if (target.Group is { } g)
            {
                // MoveTile inserts after removal; dropping later in the same group shifts by one.
                var to = g.Group.Id == fromGroup && target.TileIndex > fromIndex ? target.TileIndex - 1 : target.TileIndex;
                _model.EditLayout(d => LayoutEditor.MoveTile(d, fromGroup, fromIndex, g.Group.Id, to));
            }
        }
        else if (e.Data.GetData(DragFormats.App) is string key)
        {
            if (target.Kind == DropKind.NewGroup)
                _model.EditLayout(d => LayoutEditor.PinAppToNewGroup(d, key, target.Column, columns, page));
            else if (target.Group is { } g)
                _model.EditLayout(d => LayoutEditor.PinApp(d, key, g.Group.Id, target.TileIndex));
        }
    }

    DropTarget? HitTest(DragEventArgs e)
    {
        var isGroup = e.Data.GetDataPresent(DragFormats.Group);
        if (!isGroup && !e.Data.GetDataPresent(DragFormats.Tile) && !e.Data.GetDataPresent(DragFormats.App))
            return null;
        return HitTestAt(e.GetPosition(Columns), isGroup ? e.Data.GetData(DragFormats.Group) as string : null);
    }

    /// <summary>Where a drop at <paramref name="p"/> (in the columns' coordinates) goes; <paramref name="draggedGroupId"/> is set when a group is dragged.</summary>
    DropTarget? HitTestAt(Point p, string? draggedGroupId)
    {
        if (_slots.Count == 0)
            return null;
        var isGroup = draggedGroupId is not null;
        if (NewColumnTarget(p, draggedGroupId) is { } newColumn)
            return newColumn;

        var c = 0;
        for (var i = 0; i < _slots.Count; i++)
        {
            var left = _slots[i].Panel.TranslatePoint(new Point(0, 0), Columns).X;
            if (p.X >= left - GroupLayout.ColumnGutter / 2)
                c = i;
        }
        var column = _slots[c];
        var columnLeft = column.Panel.TranslatePoint(new Point(0, 0), Columns).X;
        var width = column.Panel.ActualWidth;

        if (isGroup)
            return GroupDropTarget(draggedGroupId!, c, column, columnLeft, width, p);

        foreach (var g in column.Groups)
        {
            var top = g.Panel.TranslatePoint(new Point(0, 0), Columns).Y;
            if (p.Y < top - 4 || p.Y > top + g.Panel.ActualHeight)
                continue;
            return TileDropTarget(p, c, g);
        }

        var last = column.Groups.LastOrDefault();
        var bottom = last is null ? 0 : last.Panel.TranslatePoint(new Point(0, 0), Columns).Y + last.Panel.ActualHeight;
        return new DropTarget(DropKind.NewGroup, c, null, 0, 0, new Rect(columnLeft, bottom, width, 70));
    }

    /// <summary>
    /// Right of the last drawn column, when another column fits: a drop there starts a new column
    /// (a new page would otherwise stay one column wide). Not for a group that is alone in the last
    /// column, which would only leave an empty column behind.
    /// </summary>
    DropTarget? NewColumnTarget(Point p, string? draggedGroupId)
    {
        var available = ActualWidth - HorizontalMargins + GroupLayout.ColumnGutter;
        if (ColumnCount >= GroupLayout.FittingColumns(available, _tilesPerRow()))
            return null;
        var last = _slots[^1];
        if (draggedGroupId is not null && last.Groups.Count == 1 && last.Groups[0].Group.Id == draggedGroupId)
            return null;
        var left = last.Panel.TranslatePoint(new Point(0, 0), Columns).X + GroupLayout.ColumnPitch(_tilesPerRow());
        if (p.X < left - GroupLayout.ColumnGutter / 2)
            return null;
        var width = last.Panel.ActualWidth;
        return draggedGroupId is not null
            ? new DropTarget(DropKind.BetweenGroups, ColumnCount, null, 0, 0, new Rect(left, 0, width, 3))
            : new DropTarget(DropKind.NewGroup, ColumnCount, null, 0, 0, new Rect(left, 0, width, 70));
    }

    DropTarget GroupDropTarget(string id, int c, ColumnSlot column, double columnLeft, double width, Point p)
    {
        var index = 0;
        var markerY = 0.0;
        foreach (var g in column.Groups)
        {
            var top = g.Panel.TranslatePoint(new Point(0, 0), Columns).Y;
            if (p.Y <= top + g.Panel.ActualHeight / 2)
            {
                markerY = top - 6;
                break;
            }
            index++;
            markerY = top + g.Panel.ActualHeight - GroupSpacing / 2;
        }
        // MoveGroup inserts into the column without the moved group.
        var current = column.Groups.FindIndex(g => g.Group.Id == id);
        if (current >= 0 && index > current)
            index--;
        return new DropTarget(DropKind.BetweenGroups, c, null, 0, index, new Rect(columnLeft, Math.Max(0, markerY), width, 3));
    }

    /// <summary>Drop position from the tiles' real bounds, so wide (named) tiles count as one item.</summary>
    DropTarget TileDropTarget(Point pointer, int c, GroupSlot g)
    {
        var q = Columns.TranslatePoint(pointer, g.Tiles);
        var bounds = new List<Core.Placement.RectD>();
        foreach (FrameworkElement child in g.Tiles.Children)
        {
            var p = child.TranslatePoint(new Point(0, 0), g.Tiles);
            bounds.Add(new Core.Placement.RectD(p.X, p.Y, child.ActualWidth, child.ActualHeight));
        }
        var slot = TileHitTest.InsertionIndex(bounds, q.X, q.Y);
        var tileIndex = slot < g.RealIndexes.Count ? g.RealIndexes[slot] : g.Group.Tiles.Count;

        var origin = g.Tiles.TranslatePoint(new Point(0, 0), Columns);
        double markerX, markerY;
        if (slot < bounds.Count)
        {
            markerX = bounds[slot].X - 3;
            markerY = bounds[slot].Y;
        }
        else if (bounds.Count > 0)
        {
            var last = bounds[^1];
            markerX = last.X + last.Width + 1;
            markerY = last.Y;
        }
        else
        {
            markerX = -3;
            markerY = 0;
        }
        return new DropTarget(DropKind.IntoGroup, c, g, tileIndex, 0,
            new Rect(origin.X + markerX, origin.Y + markerY, 2, GroupLayout.TileSize));
    }

    Button BuildTile(GroupModel group, string tileKey, AppEntry app)
    {
        var tile = new Button { Style = (Style)FindResource("TileButton"), ToolTip = app.DisplayName, Tag = (group.Id, app.Key) };
        var isBuiltin = app.Key.StartsWith("builtin:", StringComparison.OrdinalIgnoreCase);
        // A website from "Pin website…": its address, not the .url file, is what's worth showing.
        var website = PinnedWebsiteUrl(app);
        if (app.Kind is AppEntryKind.Folder or AppEntryKind.File)
            tile.ToolTip = website ?? app.ShortcutPath ?? app.DisplayName;
        var size = TileSizing.Effective(_model!.Layout, tileKey, app);
        if (size == TileSize.Wide)
        {
            // Two tile slots: icon and name (the default for folders and documents, whose icons look alike).
            tile.Width = 2 * GroupLayout.TileSize + (GroupLayout.TilePitch - GroupLayout.TileSize);
            var icon = isBuiltin ? WindowsLogo() : TileIcon(app, 24, Math.Max(16, _iconPx * 24 / 32));
            icon.Margin = new Thickness(8, 0, 6, 0);
            var label = new TextBlock
            {
                Text = app.DisplayName,
                FontSize = 12,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = (Brush)FindResource("TextBrush"),
                Margin = new Thickness(0, 0, 6, 0),
            };
            var panel = new DockPanel { Width = tile.Width, LastChildFill = true };
            DockPanel.SetDock(icon, Dock.Left);
            panel.Children.Add(icon);
            panel.Children.Add(label);
            tile.Content = panel;
        }
        else
        {
            tile.Content = isBuiltin ? WindowsLogo() : TileIcon(app, 32, _iconPx);
        }

        tile.Click += (_, _) => _model?.Launch(app);
        tile.PreviewMouseRightButtonUp += (_, e) =>
        {
            var menu = MenuItems.NewMenu(tile);
            if (!Locked)
            {
                menu.Items.Add(Item("Unpin", Glyphs.Unpin, () => _model!.EditLayout(d => LayoutEditor.Unpin(d, tileKey))));
                var sizeMenu = MenuItems.Sub("Size", Glyphs.Size);
                foreach (var (header, glyph, choice) in new[] { ("Small", Glyphs.Small, TileSize.Small), ("Wide (with name)", Glyphs.Wide, TileSize.Wide) })
                {
                    var item = Item(header, glyph, () => _model!.EditLayout(d => LayoutEditor.SetTileSize(d, tileKey, choice)));
                    item.IsChecked = size == choice;
                    sizeMenu.Items.Add(item);
                }
                menu.Items.Add(sizeMenu);
            }
            if (!app.IsPackaged && app.Kind != AppEntryKind.Folder && !isBuiltin && website is null)
                menu.Items.Add(Item("Run as administrator", Glyphs.Admin, () => Launcher.RunAsAdmin(app), hide: true));
            var isDriveRoot = app.Kind == AppEntryKind.Folder && app.ShortcutPath is { Length: <= 3 };
            if (app.ShortcutPath is not null && !isDriveRoot && website is null)
                menu.Items.Add(Item("Open file location", Glyphs.FileLocation, () => Launcher.OpenFileLocation(app), hide: true));
            if (menu.Items.Count == 0)
                return; // locked, nothing to offer: the area's menu (Unlock menu) opens instead
            e.Handled = true;
            menu.IsOpen = true;
        };
        return tile;
    }

    /// <summary>
    /// The address of a website pinned with "Pin website…" (a .url in PlainStart's own Websites
    /// folder, which is local, so reading it can't stall on a network drive); otherwise null.
    /// </summary>
    static string? PinnedWebsiteUrl(AppEntry app)
    {
        if (app.Kind != AppEntryKind.File || app.ShortcutPath is not { } path
            || !path.EndsWith(".url", StringComparison.OrdinalIgnoreCase)
            || !string.Equals(System.IO.Path.GetDirectoryName(path), Core.Storage.AppPaths.WebsitesDir, StringComparison.OrdinalIgnoreCase))
            return null;
        return WebsiteShortcut.ReadUrl(path) ?? path;
    }

    /// <summary>An icon image that fills in when the icon has loaded.</summary>
    Image TileIcon(AppEntry app, double sizeDip, int sizePx)
    {
        var image = new Image { Width = sizeDip, Height = sizeDip };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        _icons?.GetAsync(app, sizePx).ContinueWith(t =>
        {
            if (t.IsCompletedSuccessfully && t.Result is { } img)
                Dispatcher.BeginInvoke(() => image.Source = img);
        }, TaskScheduler.Default);
        return image;
    }

    /// <summary>The four-pane Windows logo, drawn rather than taken from a font.</summary>
    FrameworkElement WindowsLogo()
    {
        var grid = new UniformGrid { Rows = 2, Columns = 2, Width = 22, Height = 22 };
        for (var i = 0; i < 4; i++)
            grid.Children.Add(new System.Windows.Shapes.Rectangle { Fill = (Brush)FindResource("AccentBrush"), Margin = new Thickness(1) });
        return grid;
    }

    /// <summary>
    /// Turns a group's title row into a light edit box with a × that clears it. Only one group is
    /// edited at a time. The box takes exactly the title row's space, so the tiles below don't move.
    /// </summary>
    internal void BeginRename(string groupId)
    {
        if (Locked)
            return;
        // Finish any other rename first; that re-renders, so look the group up afterwards.
        if (_renameBox is not null)
            EndRename(commit: true);

        var slot = _slots.SelectMany(c => c.Groups).FirstOrDefault(g => g.Group.Id == groupId);
        if (slot is null || slot.Panel is not StackPanel panel || panel.Children.Count == 0 || panel.Children[0] is not Grid row)
            return;

        var box = new TextBox
        {
            Text = slot.Group.Name,
            Style = (Style)FindResource("RenameBox"),
            FontFamily = (FontFamily)FindResource("TextFont"),
            FontSize = 13,
            MinHeight = 0,
            Height = HeaderHeight,
        };
        var clear = new Button { Style = (Style)FindResource("RenameClearButton"), Content = Glyphs.Clear, ToolTip = "Clear" };
        clear.Click += (_, _) =>
        {
            box.Clear();
            box.Focus();
        };
        var host = new Grid();
        Grid.SetColumnSpan(host, 2);
        host.Children.Add(box);
        host.Children.Add(clear);
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                EndRename(commit: true);
            }
        };
        // Focus leaving the box (Tab, another window, the menu closing) ends edit mode.
        box.LostKeyboardFocus += (_, _) => Dispatcher.BeginInvoke(() =>
        {
            if (_renameBox == box)
                EndRename(commit: true);
        });

        row.Children.Clear(); // the title and the hover buttons; ending the rename re-renders
        row.Children.Add(host);
        _renameBox = box;
        _renameHost = host;
        _renameGroupId = groupId;
        box.Focus();
        box.SelectAll();
    }

    // ---- the + menu ----

    internal void ShowAddMenu(FrameworkElement anchor, GroupModel group)
    {
        if (_model is null || Locked)
            return;
        var menu = MenuItems.NewMenu(anchor, PlacementMode.Bottom);
        var groupMenu = MenuItems.Sub("Group", Glyphs.Group);
        groupMenu.Items.Add(Item("Add group", Glyphs.Add, () => AddGroupAfter(group.Id)));
        menu.Items.Add(groupMenu);
        menu.Items.Add(Item("Add page", Glyphs.Page, AddPageAfterCurrent));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item("Pin file…", Glyphs.Pin, () => PinFiles(group.Id)));
        menu.Items.Add(Item("Pin folder…", Glyphs.Pin, () => PinFolders(group.Id)));
        menu.Items.Add(Item("Pin website…", Glyphs.Pin, () => PinWebsite(group.Id)));
        menu.Items.Add(InstalledAppsMenu(group.Id));
        menu.IsOpen = true;
    }

    /// <summary>Adds an empty "New group" after this one and opens its name for editing.</summary>
    void AddGroupAfter(string groupId)
    {
        string? id = null;
        _model!.EditLayout(d => id = LayoutEditor.AddGroup(d, groupId, ColumnCount).Id); // re-renders
        if (id is not null)
            Dispatcher.BeginInvoke(() => BeginRename(id), DispatcherPriority.Input);
    }

    /// <summary>A new page after this one, with an empty "New group" whose name opens for editing.</summary>
    void AddPageAfterCurrent()
    {
        GroupModel? group = null;
        _model!.EditLayout(d => group = LayoutEditor.AddPage(d, CurrentPage)); // re-renders
        if (group is null)
            return;
        ShowPage(group.Page);
        var id = group.Id;
        Dispatcher.BeginInvoke(() => BeginRename(id), DispatcherPriority.Input);
    }

    /// <summary>"Delete this page": asks first when it holds any tiles; then the page before it shows.</summary>
    void DeleteCurrentPage()
    {
        var page = CurrentPage;
        var groups = LayoutEditor.GroupsOnPage(_model!.Layout, page);
        var tiles = groups.Sum(g => g.Tiles.Count);
        if (tiles > 0)
        {
            var text = $"Delete page {page + 1} and its {groups.Count} group{(groups.Count == 1 ? "" : "s")} ({tiles} tile{(tiles == 1 ? "" : "s")})?";
            var answer = _commands.RunDialog(owner =>
                MessageBox.Show(owner, text, "PlainStart", MessageBoxButton.OKCancel, MessageBoxImage.Question) == MessageBoxResult.OK);
            if (answer != true)
                return;
        }
        // The page before it, or the new first page when the first one goes.
        CurrentPage = Math.Max(0, page - 1);
        _shownGroups = null; // chosen on purpose: nothing to follow
        _commands.SavePage(CurrentPage);
        _model.EditLayout(d => LayoutEditor.DeletePage(d, page)); // re-renders
        Scroller.ScrollToTop();
    }

    void PinFiles(string groupId)
    {
        // DereferenceLinks off: a chosen shortcut is pinned as itself (its name and icon).
        var dialog = new Microsoft.Win32.OpenFileDialog { Title = "Pin file", Multiselect = true, DereferenceLinks = false, Filter = "All files (*.*)|*.*" };
        if (_commands.RunDialog(owner => dialog.ShowDialog(owner)) == true)
            _model!.PinPaths(dialog.FileNames, groupId);
    }

    void PinFolders(string groupId)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "Pin folder", Multiselect = true };
        if (_commands.RunDialog(owner => dialog.ShowDialog(owner)) == true)
            _model!.PinPaths(dialog.FolderNames, groupId);
    }

    void PinWebsite(string groupId)
    {
        var dialog = new PinWebsiteWindow();
        if (_commands.RunDialog(owner =>
            {
                dialog.Owner = owner;
                return dialog.ShowDialog();
            }) != true || dialog.Url is not { } url)
            return;
        try
        {
            _model!.PinWebsite(url, dialog.WebsiteName, groupId);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Write(ex, "Pinning website");
            _commands.RunDialog(owner =>
            {
                MessageBox.Show(owner, $"Couldn't pin the website: {ex.Message}", "PlainStart", MessageBoxButton.OK, MessageBoxImage.Warning);
                return null;
            });
        }
    }

    /// <summary>Every app in the A–Z list, by letter (and folder), each with its own icon.</summary>
    /// <summary>
    /// Every app in one A–Z list, in the A–Z column's order: apps with their own icons, Start-menu
    /// folders as yellow-folder submenus. Filled when first opened, so the icons load only then.
    /// </summary>
    MenuItem InstalledAppsMenu(string groupId)
    {
        var root = MenuItems.Sub("Pin installed application…", Glyphs.AllApps);
        var sections = _model!.Sections();
        if (sections.Count == 0)
        {
            root.IsEnabled = false;
            return root;
        }
        var iconPx = (int)Math.Round(16 * VisualTreeHelper.GetDpi(this).DpiScaleX);
        root.Items.Add(new MenuItem { Header = "…", IsEnabled = false }); // shows the › until filled
        var filled = false;
        root.SubmenuOpened += (_, e) =>
        {
            if (filled || !ReferenceEquals(e.OriginalSource, root))
                return;
            filled = true;
            root.Items.Clear();
            foreach (var item in sections.SelectMany(s => s.Items))
            {
                if (item is AppItem a)
                    root.Items.Add(AppMenuItem(a.App, groupId, iconPx));
                else if (item is FolderItem f)
                {
                    var folder = new MenuItem { Header = f.Name, Icon = FolderIcon(iconPx) };
                    foreach (var app in f.Apps)
                        folder.Items.Add(AppMenuItem(app, groupId, iconPx));
                    root.Items.Add(folder);
                }
            }
        };
        return root;
    }

    /// <summary>Windows' own folder icon (that of PlainStart's plain data folder; loaded once, then cached).</summary>
    Image FolderIcon(int iconPx) =>
        TileIcon(new AppEntry("plainstart:folder-icon", "", null, Core.Storage.AppPaths.DataDir, null, false, AppEntryKind.Folder), 16, iconPx);

    MenuItem AppMenuItem(AppEntry app, string groupId, int iconPx) =>
        MenuItems.WithImage(app.DisplayName, TileIcon(app, 16, iconPx),
            () => _model!.EditLayout(d => LayoutEditor.PinApp(d, app.Key, groupId, int.MaxValue)));

    // ---- the area's menu ----

    /// <summary>Right-click on empty space (or, when locked, anywhere without its own menu).</summary>
    void OnEmptySpaceRightClick(object sender, MouseButtonEventArgs e)
    {
        // A text box (the rename box) keeps its own Cut/Copy/Paste menu, and the rename keeps going.
        if (e.Handled || _model is null || IsInRenameBox(e.OriginalSource as DependencyObject) || e.OriginalSource is TextBoxBase)
            return;
        e.Handled = true;
        ShowAreaMenu(PlacementMode.MousePoint);
    }

    /// <summary>The area's menu: Delete this page, Lock / Unlock menu, Refresh icons, Configure PlainStart.</summary>
    internal void ShowAreaMenu(PlacementMode placement)
    {
        var locked = Locked;
        var menu = MenuItems.NewMenu(this, placement);
        if (!locked && PageCount > 1)
        {
            menu.Items.Add(Item($"Delete this page (page {CurrentPage + 1})", Glyphs.Delete, DeleteCurrentPage));
            menu.Items.Add(new Separator());
        }
        menu.Items.Add(Item(locked ? "Unlock menu" : "Lock menu", locked ? Glyphs.Unlock : Glyphs.Lock, () => _commands.SetLocked(!locked)));
        menu.Items.Add(Item("Refresh icons", Glyphs.Refresh, _commands.RefreshIcons));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item("Configure PlainStart", Glyphs.Settings, _commands.OpenSettings, hide: true));
        menu.IsOpen = true;
    }

    MenuItem Item(string header, string glyph, Action action, bool hide = false) =>
        MenuItems.Item(header, glyph, () =>
        {
            if (hide)
                (Window.GetWindow(this) as MenuWindow)?.HideMenu();
            action();
        });
}
