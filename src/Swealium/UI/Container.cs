using System.Collections.ObjectModel;
using Swealium.Graphics;
namespace Swealium.UI;

public class Container : Widget
{
    private LayoutMode layout = LayoutMode.Vertical;
    private float gap;
    private Alignment horizontalContentAlignment = Alignment.Stretch, verticalContentAlignment = Alignment.Start;
    public Container() => Children = new WidgetCollection(this);
    public LayoutMode Layout { get => layout; set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); layout = value; InvalidateLayout(); } }
    public float Gap
    {
        get => gap;
        set { if (!float.IsFinite(value) || value < 0) throw new ArgumentOutOfRangeException(nameof(value)); gap = value; InvalidateLayout(); }
    }
    public Alignment HorizontalContentAlignment { get => horizontalContentAlignment; set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); horizontalContentAlignment = value; InvalidateLayout(); } }
    public Alignment VerticalContentAlignment { get => verticalContentAlignment; set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); verticalContentAlignment = value; InvalidateLayout(); } }
    /// <summary>Insertion order controls flow. ZIndex controls drawing and hit-testing order.</summary>
    public WidgetCollection Children { get; }
    internal Widget[] PaintOrder => Children.OrderBy(child => child.ZIndex).ToArray();
    internal virtual Rect? ChildrenClip => null;
    internal virtual bool CanHitChildren(Point local) => true;
    public Color Background { get; set; } = Color.Transparent;
    public override void Draw(DrawingContext context) =>
        context.FillRectangle(new(0, 0, ActualWidth, ActualHeight), Background, Radii);

    protected override Size MeasureContent(Size available)
    {
        float width = 0, height = 0;
        int count = 0;
        foreach (var child in Children)
        {
            child.Measure(Layout switch
            {
                LayoutMode.Vertical => new(available.Width, child.HeightSizing == SizingMode.Fill ? available.Height : float.PositiveInfinity),
                LayoutMode.Horizontal => new(child.WidthSizing == SizingMode.Fill ? available.Width : float.PositiveInfinity, available.Height),
                _ => available
            });
            if (!child.IsVisible) continue;
            Size desired = child.DesiredSize;
            switch (Layout)
            {
                case LayoutMode.Vertical: width = Math.Max(width, desired.Width); height += desired.Height; break;
                case LayoutMode.Horizontal: width += desired.Width; height = Math.Max(height, desired.Height); break;
                case LayoutMode.Absolute:
                    width = Math.Max(width, child.X + desired.Width);
                    height = Math.Max(height, child.Y + desired.Height);
                    break;
                default: width = Math.Max(width, desired.Width); height = Math.Max(height, desired.Height); break;
            }
            count++;
        }
        if (Layout is LayoutMode.Vertical or LayoutMode.Horizontal)
        {
            bool vertical = Layout == LayoutMode.Vertical;
            float main = vertical ? available.Height : available.Width;
            var children = Children.Where(child => child.IsVisible).ToArray();
            if (float.IsFinite(main) && children.Any(child => child.Weight > 0))
            {
                float[] lengths = LayoutWeights.Allocate(children, main, Gap, vertical);
                for (int i = 0; i < children.Length; i++)
                    if (children[i].Weight > 0)
                        children[i].MeasureAllocated(vertical ? new(available.Width, lengths[i]) : new(lengths[i], available.Height), !vertical, vertical);
                width = vertical ? children.Select(child => child.DesiredSize.Width).DefaultIfEmpty().Max() : lengths.Sum();
                height = vertical ? lengths.Sum() : children.Select(child => child.DesiredSize.Height).DefaultIfEmpty().Max();
            }
        }
        if (Layout == LayoutMode.Vertical) height += Gap * Math.Max(0, count - 1);
        if (Layout == LayoutMode.Horizontal) width += Gap * Math.Max(0, count - 1);
        return new(width, height);
    }
    protected override void ArrangeContent(Rect area)
    {
        if (Layout is LayoutMode.Vertical or LayoutMode.Horizontal) _ = MeasureContent(new(area.Width, area.Height));
        foreach (var hidden in Children.Where(child => !child.IsVisible))
            hidden.ArrangeSlot(new(area.X, area.Y, 0, 0), Alignment.Start, Alignment.Start);
        var children = Children.Where(child => child.IsVisible).ToArray();
        if (Layout is LayoutMode.Overlay or LayoutMode.Absolute)
        {
            foreach (var child in children)
            {
                Rect slot = Layout == LayoutMode.Absolute
                    ? new(area.X + child.X, area.Y + child.Y, Math.Max(0, area.Width - child.X), Math.Max(0, area.Height - child.Y))
                    : area;
                child.ArrangeSlot(slot, HorizontalContentAlignment, VerticalContentAlignment);
            }
            return;
        }
        bool vertical = Layout == LayoutMode.Vertical;
        float[] lengths = LayoutWeights.Allocate(children, vertical ? area.Height : area.Width, Gap, vertical);
        float gaps = Gap * Math.Max(0, children.Length - 1);
        float remaining = (vertical ? area.Height : area.Width) - lengths.Sum() - gaps;
        float cursor = (vertical ? area.Y : area.X) + LayoutEngine.Offset(remaining, vertical ? VerticalContentAlignment : HorizontalContentAlignment);
        for (int i = 0; i < children.Length; i++)
        {
            Widget child = children[i];
            Rect slot = vertical ? new(area.X, cursor, area.Width, lengths[i]) : new(cursor, area.Y, lengths[i], area.Height);
            child.ArrangeSlot(slot, vertical ? HorizontalContentAlignment : Alignment.Start,
                vertical ? Alignment.Start : VerticalContentAlignment,
                forceWidth: !vertical && child.Grow > 0, forceHeight: vertical && child.Grow > 0);
            cursor += lengths[i] + Gap;
        }
    }
}

public sealed class WidgetCollection : Collection<Widget>
{
    private readonly Container owner;
    internal WidgetCollection(Container owner) => this.owner = owner;
    private void Validate(Widget item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.Parent is not null) throw new InvalidOperationException("Remove a widget from its parent before attaching it again.");
        if (item.RootOwner is not null) throw new InvalidOperationException("Detach a window root before reparenting it.");
        for (Widget? node = owner; node is not null; node = node.Parent)
            if (ReferenceEquals(item, node)) throw new InvalidOperationException("A visual tree cannot contain cycles.");
    }
    protected override void InsertItem(int index, Widget item)
    {
        Validate(item);
        base.InsertItem(index, item);
        item.Parent = owner;
        owner.InvalidateLayout();
    }
    protected override void SetItem(int index, Widget item)
    {
        if (ReferenceEquals(this[index], item)) return;
        Validate(item);
        var previous = this[index];
        base.SetItem(index, item);
        previous.Parent = null;
        item.Parent = owner;
        owner.InvalidateLayout();
    }
    protected override void RemoveItem(int index)
    {
        var previous = this[index];
        base.RemoveItem(index);
        previous.Parent = null;
        owner.InvalidateLayout();
    }
    protected override void ClearItems()
    {
        foreach (var child in this) child.Parent = null;
        base.ClearItems();
        owner.InvalidateLayout();
    }
}

