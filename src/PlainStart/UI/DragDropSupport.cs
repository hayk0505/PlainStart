using System.Windows;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace PlainStart.UI;

/// <summary>Data formats carried by PlainStart drags.</summary>
internal static class DragFormats
{
    /// <summary>"groupId|tileIndex"</summary>
    public const string Tile = "PlainStart.Tile";
    /// <summary>groupId</summary>
    public const string Group = "PlainStart.Group";
    /// <summary>app key</summary>
    public const string App = "PlainStart.App";
}

/// <summary>Starts a drag once the mouse moves past the system drag threshold; a plain click still clicks.</summary>
internal static class DragStart
{
    public static void Attach(FrameworkElement source, Func<DataObject?> makeData)
    {
        Point? start = null;
        source.PreviewMouseLeftButtonDown += (_, e) =>
        {
            start = e.GetPosition(source);
            // Buttons capture the mouse themselves; other sources (group headers) must, or they stop
            // getting mouse moves as soon as the pointer leaves them.
            if (source is not System.Windows.Controls.Primitives.ButtonBase)
                source.CaptureMouse();
        };
        source.PreviewMouseLeftButtonUp += (_, _) =>
        {
            start = null;
            if (source.IsMouseCaptured && source is not System.Windows.Controls.Primitives.ButtonBase)
                source.ReleaseMouseCapture();
        };
        source.PreviewMouseMove += (_, e) =>
        {
            if (start is not { } origin || e.LeftButton != MouseButtonState.Pressed)
                return;
            var delta = e.GetPosition(source) - origin;
            if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance
                && Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance)
                return;
            start = null;
            if (source.IsMouseCaptured && source is not System.Windows.Controls.Primitives.ButtonBase)
                source.ReleaseMouseCapture();
            if (makeData() is { } data)
                DragDrop.DoDragDrop(source, data, DragDropEffects.Move);
        };
    }
}

/// <summary>Shows where a drop will land: a bar between tiles/groups, or a dashed box for a new group.</summary>
internal sealed class InsertionAdorner : Adorner
{
    readonly Brush _brush;
    Rect? _marker;
    bool _dashed;

    public InsertionAdorner(UIElement adorned, Brush brush) : base(adorned)
    {
        _brush = brush;
        IsHitTestVisible = false;
    }

    public void Show(Rect marker, bool dashed)
    {
        _marker = marker;
        _dashed = dashed;
        InvalidateVisual();
    }

    public void Clear()
    {
        _marker = null;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (_marker is not { } r)
            return;
        if (_dashed)
            dc.DrawRoundedRectangle(null, new Pen(_brush, 1.5) { DashStyle = DashStyles.Dash }, r, 4, 4);
        else
            dc.DrawRoundedRectangle(_brush, null, r, 1, 1);
    }
}
