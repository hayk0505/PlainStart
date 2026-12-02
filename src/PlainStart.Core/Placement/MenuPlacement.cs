using PlainStart.Core.Settings;

namespace PlainStart.Core.Placement;

/// <summary>A rectangle in device-independent units (DIPs).</summary>
public readonly record struct RectD(double X, double Y, double Width, double Height);

/// <summary>Window edges the user may drag to resize the menu.</summary>
[Flags]
public enum ResizeEdges { None = 0, Top = 1, Left = 2, Right = 4, Bottom = 8 }

/// <summary>The screen edge the taskbar is on.</summary>
public enum TaskbarEdge { Bottom, Top, Left, Right }

/// <summary>
/// Where the menu opens: next to the taskbar, on whichever screen edge it is, floating
/// <see cref="Gap"/> away from it and from the screen edges, like Windows 11's own Start menu.
/// Along the taskbar it sits at the start, middle or end (<see cref="MenuPosition"/> Left / Center /
/// Right; on a taskbar at the side that is top / middle / bottom).
/// </summary>
public static class MenuPlacement
{
    public const double MinWidth = 640;
    public const double MinHeight = 400;
    /// <summary>Space between the menu and the taskbar / screen edges, in DIPs.</summary>
    public const double Gap = 12;

    public static RectD BottomLeft(RectD workArea, double savedWidth, double savedHeight) =>
        Place(workArea, savedWidth, savedHeight, MenuPosition.Left);

    public static RectD Place(RectD workArea, double savedWidth, double savedHeight, MenuPosition position,
        TaskbarEdge edge = TaskbarEdge.Bottom)
    {
        var w = Fit(savedWidth, MinWidth, workArea.Width - 2 * Gap);
        var h = Fit(savedHeight, MinHeight, workArea.Height - 2 * Gap);
        if (edge is TaskbarEdge.Left or TaskbarEdge.Right)
        {
            var x = edge == TaskbarEdge.Left ? workArea.X + Gap : workArea.X + workArea.Width - w - Gap;
            return new RectD(x, Along(workArea.Y, workArea.Height, h, position), w, h);
        }
        var y = edge == TaskbarEdge.Top ? workArea.Y + Gap : workArea.Y + workArea.Height - h - Gap;
        return new RectD(Along(workArea.X, workArea.Width, w, position), y, w, h);
    }

    /// <summary>Start, middle or end of the free area along the taskbar.</summary>
    static double Along(double start, double length, double size, MenuPosition position) => position switch
    {
        MenuPosition.Center => start + (length - size) / 2,
        MenuPosition.Right => start + length - size - Gap,
        _ => start + Gap,
    };

    /// <summary>
    /// The edge facing away from the taskbar, plus the sides along it that are not against a screen
    /// edge (a menu at the start keeps that side fixed, one at the end keeps the other, a centered one
    /// keeps neither).
    /// </summary>
    public static ResizeEdges ResizableEdges(MenuPosition position, TaskbarEdge edge = TaskbarEdge.Bottom)
    {
        var horizontal = edge is TaskbarEdge.Bottom or TaskbarEdge.Top;
        var (startSide, endSide) = horizontal ? (ResizeEdges.Left, ResizeEdges.Right) : (ResizeEdges.Top, ResizeEdges.Bottom);
        var sides = position switch
        {
            MenuPosition.Center => startSide | endSide,
            MenuPosition.Right => startSide,
            _ => endSide,
        };
        var away = edge switch
        {
            TaskbarEdge.Top => ResizeEdges.Bottom,
            TaskbarEdge.Left => ResizeEdges.Right,
            TaskbarEdge.Right => ResizeEdges.Left,
            _ => ResizeEdges.Top,
        };
        return away | sides;
    }

    /// <summary>The direction the menu is pushed while it slides in: towards the taskbar.</summary>
    public static (int Dx, int Dy) SlideFrom(TaskbarEdge edge) => edge switch
    {
        TaskbarEdge.Top => (0, -1),
        TaskbarEdge.Left => (-1, 0),
        TaskbarEdge.Right => (1, 0),
        _ => (0, 1),
    };

    static double Fit(double saved, double min, double available)
    {
        var size = saved > 0 && double.IsFinite(saved) ? Math.Max(saved, min) : min;
        return Math.Min(size, available);
    }
}
