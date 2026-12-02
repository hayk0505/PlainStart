namespace PlainStart.Core.Placement;

/// <summary>Which screen edge a monitor's taskbar is on, and the area free of it.</summary>
public static class TaskbarEdges
{
    /// <summary>How close (px or DIPs) the Start button must be to a screen edge to count as on it.</summary>
    const double Touch = 4;

    /// <summary>
    /// The Start button's position on screen comes first: a tool that moves the taskbar (e.g. to the
    /// top) can leave Windows reporting it at the bottom, but the button is where the taskbar really
    /// is. The button sits against the taskbar's screen edge; in a corner it touches two, and the
    /// taskbar window (or else the free area Windows keeps) decides, else top/bottom. Without a usable
    /// button: a wide taskbar window is at the top or bottom, a tall one at a side; without that, the
    /// side the free area is inset from; bottom if none.
    /// </summary>
    public static TaskbarEdge Detect(RectD monitor, RectD workArea, RectD? startButton, RectD? taskbar)
    {
        var reported = FromWindowOrArea(monitor, workArea, taskbar);
        if (startButton is not { Width: > 0, Height: > 0 } b)
            return reported;
        var touching = new List<TaskbarEdge>();
        if (b.Y - monitor.Y <= Touch) touching.Add(TaskbarEdge.Top);
        if (monitor.Y + monitor.Height - (b.Y + b.Height) <= Touch) touching.Add(TaskbarEdge.Bottom);
        if (b.X - monitor.X <= Touch) touching.Add(TaskbarEdge.Left);
        if (monitor.X + monitor.Width - (b.X + b.Width) <= Touch) touching.Add(TaskbarEdge.Right);
        return touching.Count switch
        {
            0 => reported,
            1 => touching[0],
            _ when touching.Contains(reported) => reported,
            _ => touching.FirstOrDefault(e => e is TaskbarEdge.Top or TaskbarEdge.Bottom, touching[0]),
        };
    }

    /// <summary>
    /// The work area, cut back so the menu stays clear of the taskbar where it really is: past the
    /// Start button's inner edge on the taskbar's side (a moved taskbar isn't in the work area).
    /// </summary>
    public static RectD FreeArea(RectD workArea, TaskbarEdge edge, RectD? startButton)
    {
        if (startButton is not { } b)
            return workArea;
        double left = workArea.X, top = workArea.Y, right = workArea.X + workArea.Width, bottom = workArea.Y + workArea.Height;
        switch (edge)
        {
            case TaskbarEdge.Top: top = Math.Max(top, b.Y + b.Height); break;
            case TaskbarEdge.Left: left = Math.Max(left, b.X + b.Width); break;
            case TaskbarEdge.Right: right = Math.Min(right, b.X); break;
            default: bottom = Math.Min(bottom, b.Y); break;
        }
        return new RectD(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
    }

    static TaskbarEdge FromWindowOrArea(RectD monitor, RectD workArea, RectD? taskbar)
    {
        if (taskbar is { Width: > 0, Height: > 0 } t)
        {
            if (t.Width >= t.Height)
                return t.Y + t.Height / 2 < monitor.Y + monitor.Height / 2 ? TaskbarEdge.Top : TaskbarEdge.Bottom;
            return t.X + t.Width / 2 < monitor.X + monitor.Width / 2 ? TaskbarEdge.Left : TaskbarEdge.Right;
        }
        var insets = new[]
        {
            (Edge: TaskbarEdge.Bottom, Size: monitor.Y + monitor.Height - (workArea.Y + workArea.Height)),
            (Edge: TaskbarEdge.Top, Size: workArea.Y - monitor.Y),
            (Edge: TaskbarEdge.Left, Size: workArea.X - monitor.X),
            (Edge: TaskbarEdge.Right, Size: monitor.X + monitor.Width - (workArea.X + workArea.Width)),
        };
        var largest = insets.OrderByDescending(s => s.Size).First();
        return largest.Size > 0 ? largest.Edge : TaskbarEdge.Bottom;
    }
}
