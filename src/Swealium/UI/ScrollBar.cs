using Swealium.Graphics;
namespace Swealium.UI;

[Flags]
public enum ScrollDirection { None=0, Horizontal=1, Vertical=2, Both=Horizontal|Vertical }
public enum ScrollBarVisibility { Auto, Always, Hidden }
public enum ScrollAxis { Horizontal, Vertical }

/// <summary>Immutable appearance and geometry for one scrollbar. Override DrawScrollBar for custom drawing.</summary>
public sealed record ScrollBarStyle
{
    public float Thickness { get; init; } = 12;
    public float Inset { get; init; } = 2;
    public float MinimumThumbLength { get; init; } = 24;
    public Color TrackColor { get; init; } = new(225,228,235);
    public Color ThumbColor { get; init; } = new(135,145,160);
    public Color HoverThumbColor { get; init; } = new(105,120,145);
    public Color PressedThumbColor { get; init; } = new(65,95,145);
    public CornerRadii TrackRadii { get; init; } = new(6);
    public CornerRadii ThumbRadii { get; init; } = new(6);
    internal void Validate()
    {
        if (!float.IsFinite(Thickness) || Thickness<=0 || !float.IsFinite(Inset) || Inset<0 ||
            !float.IsFinite(MinimumThumbLength) || MinimumThumbLength<0) throw new ArgumentOutOfRangeException(nameof(ScrollBarStyle));
    }
}

/// <summary>Local scrollbar geometry and state. Invisible bars have empty rectangles.</summary>
public readonly record struct ScrollBarInfo(ScrollAxis Axis, bool IsVisible, Rect Track, Rect Thumb,
    float Offset, float MaximumOffset, float ViewportLength, float ExtentLength, bool IsHovered, bool IsDragging);
public sealed record ScrollChangedEvent(Point PreviousOffset, Point Offset, Size Extent, Rect Viewport);

/// <summary>
/// The built-in scrollbar pair, shared by <see cref="ScrollContainer"/> and the widgets that scroll their own drawing
/// (ComboBox lists, TreeView, DataGrid), so every scrollbar has the same geometry, look, styles and input.
/// </summary>
internal sealed class ScrollBarController
{
    private ScrollBarStyle horizontalStyle = new(), verticalStyle = new();
    private ScrollBarVisibility horizontalVisibility, verticalVisibility;
    private readonly Dictionary<Input.PointerId, (ScrollAxis Axis, float Grab)> drags = [];
    private readonly HashSet<Input.PointerId> presses = [];
    private Point pointer = new(-1, -1);
    private Point offset;

    public ScrollBarController(ScrollDirection direction) => Direction = direction;
    public ScrollDirection Direction { get; }
    public Action? Changed { get; set; }
    public ScrollBarStyle HorizontalStyle { get => horizontalStyle; set { ArgumentNullException.ThrowIfNull(value); value.Validate(); horizontalStyle = value; Changed?.Invoke(); } }
    public ScrollBarStyle VerticalStyle { get => verticalStyle; set { ArgumentNullException.ThrowIfNull(value); value.Validate(); verticalStyle = value; Changed?.Invoke(); } }
    public ScrollBarVisibility HorizontalVisibility { get => horizontalVisibility; set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); horizontalVisibility = value; Changed?.Invoke(); } }
    public ScrollBarVisibility VerticalVisibility { get => verticalVisibility; set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); verticalVisibility = value; Changed?.Invoke(); } }
    public bool Overlay { get => overlay; set { overlay = value; Changed?.Invoke(); } }
    private bool overlay;
    public Rect Area { get; private set; }
    public Rect Viewport { get; private set; }
    public Size Extent { get; private set; }
    public bool HorizontalShown { get; private set; }
    public bool VerticalShown { get; private set; }
    public Point Offset { get => offset; set => offset = Clamp(value); }
    public Point MaximumOffset => new(Math.Max(0, Extent.Width - Viewport.Width), Math.Max(0, Extent.Height - Viewport.Height));
    public bool IsDragging => drags.Count > 0;
    private bool Enabled(ScrollDirection axis) => (Direction & axis) != 0;
    private Point Clamp(Point value) { var max = MaximumOffset; return new(Math.Clamp(value.X, 0, max.X), Math.Clamp(value.Y, 0, max.Y)); }

    /// <summary>Gutter space the bars reserve when the content overflows <paramref name="available"/> (for measuring).</summary>
    public Size Gutters(Size available, Size extent)
    {
        var (h, v) = Resolve(new(0, 0, available.Width, available.Height), extent);
        return new(!overlay && v ? verticalStyle.Thickness : 0, !overlay && h ? horizontalStyle.Thickness : 0);
    }
    /// <summary>Places the bars in <paramref name="area"/> for content of size <paramref name="extent"/>; returns the viewport.</summary>
    public Rect Layout(Rect area, Size extent)
    {
        var (h, v) = Resolve(area, extent);
        HorizontalShown = h; VerticalShown = v; Area = area;
        Viewport = ViewportFor(area, h, v);
        Extent = new(Enabled(ScrollDirection.Horizontal) ? Math.Max(extent.Width, Viewport.Width) : Viewport.Width,
            Enabled(ScrollDirection.Vertical) ? Math.Max(extent.Height, Viewport.Height) : Viewport.Height);
        offset = Clamp(offset);
        return Viewport;
    }
    private Rect ViewportFor(Rect area, bool h, bool v) => new(area.X, area.Y,
        Math.Max(0, area.Width - (!overlay && v ? verticalStyle.Thickness : 0)), Math.Max(0, area.Height - (!overlay && h ? horizontalStyle.Thickness : 0)));
    private (bool H, bool V) Resolve(Rect area, Size extent)
    {
        bool h = Enabled(ScrollDirection.Horizontal) && horizontalVisibility == ScrollBarVisibility.Always;
        bool v = Enabled(ScrollDirection.Vertical) && verticalVisibility == ScrollBarVisibility.Always;
        for (int pass = 0; pass < 4; pass++)
        {
            Rect view = ViewportFor(area, h, v);
            bool nextH = h || (Enabled(ScrollDirection.Horizontal) && horizontalVisibility == ScrollBarVisibility.Auto && extent.Width > view.Width + .01f);
            bool nextV = v || (Enabled(ScrollDirection.Vertical) && verticalVisibility == ScrollBarVisibility.Auto && extent.Height > view.Height + .01f);
            if (nextH == h && nextV == v) break;
            h = nextH; v = nextV;
        }
        return (h, v);
    }

    public ScrollBarInfo Info(ScrollAxis axis)
    {
        bool vertical = axis == ScrollAxis.Vertical;
        return Compute(axis, Area, vertical ? verticalStyle : horizontalStyle, vertical ? VerticalShown : HorizontalShown,
            vertical ? HorizontalShown : VerticalShown, vertical ? horizontalStyle.Thickness : verticalStyle.Thickness,
            vertical ? offset.Y : offset.X, vertical ? MaximumOffset.Y : MaximumOffset.X, vertical ? Viewport.Height : Viewport.Width,
            vertical ? Extent.Height : Extent.Width, pointer, drags.Values.Any(d => d.Axis == axis));
    }
    /// <summary>The scrollbar geometry used everywhere: a track along the area's far edge, inset by the style, and a proportional thumb.</summary>
    internal static ScrollBarInfo Compute(ScrollAxis axis, Rect area, ScrollBarStyle style, bool shown, bool otherShown, float otherThickness,
        float value, float maximum, float page, float total, Point pointer, bool dragging)
    {
        bool vertical = axis == ScrollAxis.Vertical;
        if (!shown) return new(axis, false, default, default, value, maximum, page, total, false, dragging);
        float thickness = Math.Min(style.Thickness, vertical ? area.Width : area.Height);
        Rect track = vertical
            ? new(area.X + area.Width - thickness, area.Y, thickness, Math.Max(0, area.Height - (otherShown ? Math.Min(otherThickness, area.Height) : 0)))
            : new(area.X, area.Y + area.Height - thickness, Math.Max(0, area.Width - (otherShown ? Math.Min(otherThickness, area.Width) : 0)), thickness);
        float inset = Math.Min(style.Inset, Math.Min(track.Width, track.Height) / 2);
        track = new(track.X + inset, track.Y + inset, Math.Max(0, track.Width - inset * 2), Math.Max(0, track.Height - inset * 2));
        float length = vertical ? track.Height : track.Width;
        float thumbLength = Math.Clamp(total <= 0 ? length : length * (page / total), Math.Min(length, style.MinimumThumbLength), length);
        float position = maximum <= 0 ? 0 : (length - thumbLength) * (value / maximum);
        Rect thumb = vertical ? new(track.X, track.Y + position, track.Width, thumbLength) : new(track.X + position, track.Y, thumbLength, track.Height);
        return new(axis, true, track, thumb, value, maximum, page, total, track.Contains(pointer), dragging);
    }
    /// <summary>The default scrollbar look.</summary>
    internal static void DrawDefault(Graphics.DrawingContext context, ScrollBarInfo bar, ScrollBarStyle style)
    {
        context.FillRectangle(bar.Track, style.TrackColor, style.TrackRadii);
        context.FillRectangle(bar.Thumb, bar.IsDragging ? style.PressedThumbColor : bar.IsHovered ? style.HoverThumbColor : style.ThumbColor, style.ThumbRadii);
    }
    public ScrollBarStyle StyleOf(ScrollAxis axis) => axis == ScrollAxis.Vertical ? verticalStyle : horizontalStyle;
    public void Draw(Graphics.DrawingContext context, Action<Graphics.DrawingContext, ScrollBarInfo> draw)
    {
        if (HorizontalShown) draw(context, Info(ScrollAxis.Horizontal));
        if (VerticalShown) draw(context, Info(ScrollAxis.Vertical));
    }
    public ScrollAxis? BarAt(Point point)
    {
        var v = Info(ScrollAxis.Vertical); if (v.IsVisible && v.Track.Contains(point)) return ScrollAxis.Vertical;
        var h = Info(ScrollAxis.Horizontal); if (h.IsVisible && h.Track.Contains(point)) return ScrollAxis.Horizontal;
        return null;
    }
    /// <summary>Thumb dragging, paging on track presses and hover, the same as ScrollContainer. Returns true when the event was used.</summary>
    public bool HandlePointer(Input.PointerEvent e)
    {
        pointer = e.Kind == Input.PointerEventKind.Leave ? new(-1, -1) : e.Position;
        switch (e.Kind)
        {
            case Input.PointerEventKind.Cancel: drags.Remove(e.PointerId); return presses.Remove(e.PointerId);
            case Input.PointerEventKind.Up when presses.Remove(e.PointerId): drags.Remove(e.PointerId); return true;
            case Input.PointerEventKind.Down when e.Button == Input.PointerButton.Primary && BarAt(e.Position) is { } axis:
            {
                var bar = Info(axis); bool vertical = axis == ScrollAxis.Vertical;
                presses.Add(e.PointerId);
                if (bar.Thumb.Contains(e.Position)) { if (!drags.Values.Any(d => d.Axis == axis)) drags[e.PointerId] = (axis, vertical ? e.Position.Y - bar.Thumb.Y : e.Position.X - bar.Thumb.X); }
                else
                {
                    float coordinate = vertical ? e.Position.Y : e.Position.X, origin = vertical ? bar.Thumb.Y : bar.Thumb.X;
                    float delta = (coordinate < origin ? -1 : 1) * bar.ViewportLength;
                    Offset = vertical ? offset with { Y = offset.Y + delta } : offset with { X = offset.X + delta };
                }
                return true;
            }
            case Input.PointerEventKind.Move when drags.TryGetValue(e.PointerId, out var drag):
            {
                var bar = Info(drag.Axis); bool vertical = drag.Axis == ScrollAxis.Vertical;
                float travel = vertical ? bar.Track.Height - bar.Thumb.Height : bar.Track.Width - bar.Thumb.Width;
                float position = (vertical ? e.Position.Y - bar.Track.Y : e.Position.X - bar.Track.X) - drag.Grab;
                float value = travel <= 0 ? 0 : Math.Clamp(position / travel, 0, 1) * bar.MaximumOffset;
                Offset = vertical ? offset with { Y = value } : offset with { X = value };
                return true;
            }
            case Input.PointerEventKind.Move when presses.Contains(e.PointerId): return true;
        }
        return false;
    }
}
