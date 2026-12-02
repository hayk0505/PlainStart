using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PlainStart.HelpPictures;

/// <summary>Where a ring's number goes.</summary>
enum BadgeAt { TopLeft, Left, Below }

/// <summary>
/// One help picture: a capture of a real element (or part of it) with rings, numbered badges and
/// arrows drawn on top, saved as a PNG at twice the size. Highlight positions come from the real
/// elements' bounds, so they follow layout changes.
/// </summary>
sealed class Picture
{
    const double Scale = 2;          // pictures are drawn at 192 DPI
    const double DefaultPad = 28;    // transparent margin, so badges beside or near an edge stay whole
    const double BadgeRadius = 11;
    static readonly Brush Accent = Frozen(new SolidColorBrush(Color.FromRgb(0x4C, 0xC2, 0xFF)));
    static readonly Brush BadgeText = Frozen(new SolidColorBrush(Color.FromRgb(0x10, 0x10, 0x10)));
    static readonly Pen RingPen = Frozen(new Pen(Accent, 2.5));
    static readonly Typeface BadgeFont = new(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

    readonly BitmapSource _image;
    readonly Rect _area;             // the captured part, in the root's coordinates
    readonly Visual _root;
    readonly Brush? _backdrop;
    readonly double _corner;
    readonly double _pad;
    readonly List<Action<DrawingContext>> _marks = [];

    Picture(BitmapSource image, Rect area, Visual root, Brush? backdrop, double corner, double pad)
    {
        _pad = pad;
        _image = image;
        _area = area;
        _root = root;
        _backdrop = backdrop;
        _corner = corner;
    }

    /// <summary>Captures <paramref name="root"/> (or the <paramref name="crop"/> part of it, in its coordinates).</summary>
    public static Picture Of(FrameworkElement root, Rect? crop = null, Brush? backdrop = null, double corner = 0, double pad = DefaultPad)
    {
        root.UpdateLayout();
        // Rendering an element draws it at its offset inside its parent (its margin, alignment),
        // so the bitmap covers that offset too and the crop is shifted by it.
        var offset = VisualTreeHelper.GetOffset(root);
        var full = new RenderTargetBitmap((int)Math.Ceiling((offset.X + root.ActualWidth) * Scale), (int)Math.Ceiling((offset.Y + root.ActualHeight) * Scale),
            96 * Scale, 96 * Scale, PixelFormats.Pbgra32);
        full.Render(root);
        full.Freeze();
        var area = crop ?? new Rect(0, 0, root.ActualWidth, root.ActualHeight);
        area.Intersect(new Rect(0, 0, root.ActualWidth, root.ActualHeight));
        var left = (int)Math.Floor((area.X + offset.X) * Scale);
        var top = (int)Math.Floor((area.Y + offset.Y) * Scale);
        var pixels = new Int32Rect(left, top,
            Math.Min(full.PixelWidth - left, (int)Math.Ceiling(area.Width * Scale)),
            Math.Min(full.PixelHeight - top, (int)Math.Ceiling(area.Height * Scale)));
        var cropped = new CroppedBitmap(full, pixels);
        cropped.Freeze();
        return new Picture(cropped, area, root, backdrop, corner, pad);
    }

    /// <summary>The capture itself (see-through where the element is), at twice the size, without marks.</summary>
    public BitmapSource Image => _image;

    /// <summary>Where <paramref name="element"/> is in the finished picture.</summary>
    public Rect BoundsOf(FrameworkElement element)
    {
        var bounds = element.TransformToAncestor(_root).TransformBounds(new Rect(element.RenderSize));
        bounds.Offset(_pad - _area.X, _pad - _area.Y);
        return bounds;
    }

    /// <summary>A ring around the element, with a numbered badge (by default on its top-left corner).</summary>
    public Picture Ring(FrameworkElement element, int? badge = null, double inflate = 3, BadgeAt at = BadgeAt.TopLeft) =>
        Ring(BoundsOf(element), badge, inflate, at);

    /// <summary>One ring around several elements (e.g. a run of menu items).</summary>
    public Picture Ring(IEnumerable<FrameworkElement> elements, int? badge = null, double inflate = 3, BadgeAt at = BadgeAt.TopLeft) =>
        Ring(elements.Select(BoundsOf).Aggregate(Rect.Union), badge, inflate, at);

    public Picture Ring(Rect bounds, int? badge = null, double inflate = 3, BadgeAt at = BadgeAt.TopLeft)
    {
        bounds.Inflate(inflate, inflate);
        _marks.Add(dc => dc.DrawRoundedRectangle(null, RingPen, bounds, 6, 6));
        if (badge is { } n)
        {
            Badge(at switch
            {
                // Beside it: for stacked menu items, whose corners touch.
                BadgeAt.Left => new Point(bounds.Left - BadgeRadius - 3, bounds.Top + bounds.Height / 2),
                // Under it: for small things side by side.
                BadgeAt.Below => new Point(bounds.Left + bounds.Width / 2, bounds.Bottom + BadgeRadius + 3),
                _ => new Point(bounds.Left, bounds.Top),
            }, n);
        }
        return this;
    }

    public Picture Badge(Point center, int number)
    {
        _marks.Add(dc =>
        {
            dc.DrawEllipse(Accent, null, center, BadgeRadius, BadgeRadius);
            var text = new FormattedText(number.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight, BadgeFont, 13, BadgeText, Scale);
            dc.DrawText(text, new Point(center.X - text.Width / 2, center.Y - text.Height / 2));
        });
        return this;
    }

    /// <summary>An arrow from one point to another (picture coordinates), with a head at the end.</summary>
    public Picture Arrow(Point from, Point to)
    {
        _marks.Add(dc =>
        {
            var pen = new Pen(Accent, 2.5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            var direction = to - from;
            direction.Normalize();
            var normal = new Vector(-direction.Y, direction.X);
            var tip = to;
            var back = tip - direction * 11;
            dc.DrawLine(pen, from, back);
            var head = new StreamGeometry();
            using (var g = head.Open())
            {
                g.BeginFigure(tip, true, true);
                g.LineTo(back + normal * 6, true, false);
                g.LineTo(back - normal * 6, true, false);
            }
            head.Freeze();
            dc.DrawGeometry(Accent, null, head);
        });
        return this;
    }

    public void Save(string path)
    {
        var size = new Size(_area.Width + 2 * _pad, _area.Height + 2 * _pad);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            var rect = new Rect(_pad, _pad, _area.Width, _area.Height);
            var clip = new RectangleGeometry(rect, _corner, _corner);
            dc.PushClip(clip);
            if (_backdrop is not null)
                dc.DrawRectangle(_backdrop, null, rect);
            dc.DrawImage(_image, rect);
            dc.Pop();
            foreach (var mark in _marks)
                mark(dc);
        }
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(size.Width * Scale), (int)Math.Ceiling(size.Height * Scale),
            96 * Scale, 96 * Scale, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
        Console.WriteLine($"  {Path.GetFileName(path)}  {bitmap.PixelWidth}x{bitmap.PixelHeight}");
    }

    static T Frozen<T>(T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }
}
