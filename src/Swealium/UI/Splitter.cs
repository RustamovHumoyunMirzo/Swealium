using System.Collections.ObjectModel;
using System.Globalization;
using Swealium.Accessibility;
using Swealium.Graphics;
using Swealium.Input;
namespace Swealium.UI;

/// <summary>The mark drawn in the middle of a <see cref="Splitter"/> divider.</summary>
public enum SplitterGripStyle
{
    /// <summary>No grip: a plain bar.</summary>
    None,
    /// <summary>Three small dots.</summary>
    Dots,
    /// <summary>A short line across the divider.</summary>
    Line,
}
/// <summary>What double-clicking a <see cref="Splitter"/> divider does.</summary>
public enum SplitterDoubleClickAction
{
    /// <summary>Nothing.</summary>
    None,
    /// <summary>Returns every pane to the size its <see cref="SplitterPane.Length"/> asks for.</summary>
    ResetSizes,
    /// <summary>Collapses or restores the collapsible pane beside the divider (the one before it first).</summary>
    ToggleCollapse,
}
/// <summary>How a <see cref="Splitter"/> divider is being drawn.</summary>
[Flags]
public enum SplitterDividerState { None = 0, Hovered = 1, Dragging = 2, Focused = 4, Disabled = 8 }

/// <summary>Raised before a divider drag starts. Set <see cref="Cancel"/> to keep the panes as they are.</summary>
public sealed class SplitterResizeStartingEvent
{
    internal SplitterResizeStartingEvent(int dividerIndex) => DividerIndex = dividerIndex;
    /// <summary>The divider being dragged: divider <c>i</c> sits between pane <c>i</c> and pane <c>i + 1</c>.</summary>
    public int DividerIndex { get; }
    public bool Cancel { get; set; }
}
/// <summary>Raised when a divider drag ends, whether it was released or canceled.</summary>
public sealed class SplitterResizeCompletedEvent
{
    internal SplitterResizeCompletedEvent(int dividerIndex, bool canceled) { DividerIndex = dividerIndex; IsCanceled = canceled; }
    public int DividerIndex { get; }
    /// <summary>True when Escape or a pointer cancel put the panes back where the drag started.</summary>
    public bool IsCanceled { get; }
}

/// <summary>
/// One pane of a <see cref="Splitter"/>: its content, its starting <see cref="Length"/>, its size limits and whether
/// the user may resize or collapse it.
/// </summary>
public sealed class SplitterPane
{
    private Widget? content;
    private GridLength length = GridLength.Fraction();
    private float minSize, maxSize = float.PositiveInfinity, collapsedSize;
    private bool resizable = true, collapsible, collapsed;
    internal Splitter? owner;
    internal readonly Container host = new()
    {
        Layout = LayoutMode.Overlay, HorizontalContentAlignment = Alignment.Stretch, VerticalContentAlignment = Alignment.Stretch, ClipToBounds = true,
    };
    // The expanded size. A collapsed pane keeps the size it returns to here.
    internal float size;
    internal bool sized;

    public SplitterPane(Widget? content = null, GridLength? length = null)
    {
        Content = content;
        if (length is { } value) this.length = value;
    }
    /// <summary>The widget shown in the pane. It is stretched to fill the pane.</summary>
    public Widget? Content
    {
        get => content;
        set
        {
            if (ReferenceEquals(content, value)) return;
            if (content is not null) host.Children.Remove(content);
            content = value;
            if (value is not null) host.Children.Add(value);
            owner?.InvalidateLayout();
        }
    }
    /// <summary>
    /// The size the pane starts at, and returns to on <see cref="Splitter.ResetSizes"/>. <see cref="GridLength.Fixed"/> is a
    /// length in logical pixels, <see cref="GridLength.Content"/> is the content's desired size, and
    /// <see cref="GridLength.Fraction"/> shares the space the other panes leave by weight. When the splitter itself is
    /// resized, only Fraction panes grow and shrink (by weight), so a fixed sidebar keeps its width. Default Fraction(1).
    /// </summary>
    public GridLength Length { get => length; set { length = value; sized = false; owner?.InvalidateLayout(); } }
    /// <summary>The smallest size dragging can give the pane. Default 0.</summary>
    public float MinSize { get => minSize; set { Validate(value, false); minSize = value; owner?.InvalidateLayout(); } }
    /// <summary>The largest size dragging can give the pane. Default unlimited.</summary>
    public float MaxSize { get => maxSize; set { Validate(value, true); maxSize = value; owner?.InvalidateLayout(); } }
    /// <summary>False locks the pane: the dividers on both of its sides cannot be dragged. Default true.</summary>
    public bool IsResizable { get => resizable; set { resizable = value; owner?.InvalidateLayout(); } }
    /// <summary>
    /// True lets the user collapse the pane: by dragging it below half its <see cref="MinSize"/> (at least
    /// <see cref="Splitter.CollapseThreshold"/>), with Enter or Home/End on a divider, or by double-clicking a divider when
    /// <see cref="Splitter.DoubleClickAction"/> is ToggleCollapse. Code can collapse any pane. Default false.
    /// </summary>
    public bool IsCollapsible { get => collapsible; set => collapsible = value; }
    /// <summary>Collapsed panes shrink to <see cref="CollapsedSize"/> and give their space to the neighboring pane.</summary>
    public bool IsCollapsed
    {
        get => collapsed;
        set { if (owner is null) { collapsed = value; host.IsVisible = !value || collapsedSize > 0; } else owner.SetCollapsed(this, value); }
    }
    internal void SetCollapsedFlag(bool value) { collapsed = value; host.IsVisible = !value || collapsedSize > 0; }
    /// <summary>The size of the pane while collapsed. 0 hides its content. Default 0.</summary>
    public float CollapsedSize { get => collapsedSize; set { Validate(value, false); collapsedSize = value; host.IsVisible = !collapsed || value > 0; owner?.InvalidateLayout(); } }
    /// <summary>The pane's current size along the splitter's axis after layout.</summary>
    public float ActualSize { get; internal set; }
    /// <summary>The pane's slot in the splitter's local coordinates after layout.</summary>
    public Rect Bounds { get; internal set; }
    /// <summary>The splitter the pane belongs to.</summary>
    public Splitter? Splitter => owner;
    private static void Validate(float value, bool infinity)
    {
        if (float.IsNaN(value) || value < 0 || (!infinity && !float.IsFinite(value))) throw new ArgumentOutOfRangeException(nameof(value));
    }
}

/// <summary>Panes of a <see cref="Splitter"/>. Null and panes already in a splitter are rejected before insertion.</summary>
public sealed class SplitterPaneCollection : ObservableCollection<SplitterPane>
{
    private readonly Splitter splitter;
    internal SplitterPaneCollection(Splitter splitter) => this.splitter = splitter;
    /// <summary>Adds a pane showing <paramref name="content"/> and returns it.</summary>
    public SplitterPane Add(Widget? content, GridLength? length = null) { var pane = new SplitterPane(content, length); Add(pane); return pane; }
    private static void Validate(SplitterPane pane)
    {
        ArgumentNullException.ThrowIfNull(pane);
        if (pane.owner is not null) throw new InvalidOperationException("The pane already belongs to a Splitter. Remove it first.");
    }
    protected override void InsertItem(int index, SplitterPane item) { Validate(item); item.owner = splitter; base.InsertItem(index, item); }
    protected override void SetItem(int index, SplitterPane item)
    {
        if (ReferenceEquals(this[index], item)) return;
        Validate(item);
        this[index].owner = null; this[index].sized = false;
        item.owner = splitter;
        base.SetItem(index, item);
    }
    protected override void RemoveItem(int index) { this[index].owner = null; this[index].sized = false; base.RemoveItem(index); }
    protected override void ClearItems() { foreach (var pane in this) { pane.owner = null; pane.sized = false; } base.ClearItems(); }
}

/// <summary>
/// Lays out <see cref="Panes"/> side by side (or stacked, with a vertical <see cref="Orientation"/>) with a draggable divider
/// between each pair: the building block of IDE-style layouts, master-detail views and docking areas.
/// Dragging a divider resizes the two panes beside it within their <see cref="SplitterPane.MinSize"/> and
/// <see cref="SplitterPane.MaxSize"/>; collapsible panes snap shut when dragged small. Dividers can be reached with Tab
/// and moved with the arrow keys (Shift for bigger steps), Home and End, and Enter collapses or restores a pane.
/// Escape cancels a drag. Use <see cref="GetSizes"/> and <see cref="SetSizes"/> to save and restore a layout.
/// The splitter manages its own <see cref="Container.Children"/>; add content through <see cref="Panes"/>.
/// </summary>
public class Splitter : Container
{
    private Orientation orientation;
    private float dividerThickness = 6, hitExtent = 4, gripLength = 18, keyboardStep = 10, largeKeyboardStep = 50, collapseThreshold = 8;
    private readonly List<SplitterDivider> dividers = [];
    private float lastAvailable = -1;
    private SplitterDoubleClickAction doubleClick = SplitterDoubleClickAction.ResetSizes;
    private SplitterGripStyle grip = SplitterGripStyle.Dots;
    // An active drag: the divider, the sizes and collapse states when it started, and the pointer travel so far.
    private int dragIndex = -1;
    private float dragSizeA, dragSizeB, dragDelta;
    private bool dragCollapsedA, dragCollapsedB;

    public Splitter()
    {
        Layout = LayoutMode.Absolute;
        Panes = new SplitterPaneCollection(this);
        Panes.CollectionChanged += (_, _) => PanesChanged();
    }
    /// <summary>Creates a splitter with one Fraction(1) pane per widget.</summary>
    public Splitter(Orientation orientation, params Widget[] panes) : this()
    {
        Orientation = orientation;
        foreach (var widget in panes) Panes.Add(widget);
    }
    public SplitterPaneCollection Panes { get; }
    /// <summary>Horizontal places panes left to right with vertical dividers; Vertical stacks them top to bottom.</summary>
    public Orientation Orientation
    {
        get => orientation;
        set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); if (orientation == value) return; CancelResize(); orientation = value; InvalidateLayout(); }
    }
    private bool Horizontal => orientation == Orientation.Horizontal;

    // Dividers.
    /// <summary>Space each divider takes between panes. Default 6.</summary>
    public float DividerThickness { get => dividerThickness; set { CheckBox.ValidateNonNegative(value); dividerThickness = value; InvalidateLayout(); } }
    /// <summary>
    /// Extra grab area on each side of a divider, over the panes' edges, so a thin divider is still easy to hit with a
    /// mouse or finger. Default 4.
    /// </summary>
    public float DividerHitExtent { get => hitExtent; set { CheckBox.ValidateNonNegative(value); hitExtent = value; InvalidateLayout(); } }
    public Color DividerColor { get; set; } = new(228, 232, 238);
    public Color DividerHoverColor { get; set; } = new(196, 210, 236);
    public Color DividerDraggingColor { get; set; } = new(52, 89, 160);
    public Color DividerDisabledColor { get; set; } = new(238, 240, 244);
    /// <summary>Divider corner radii. Default square.</summary>
    public CornerRadii DividerRadii { get; set; }
    public SplitterGripStyle GripStyle { get => grip; set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); grip = value; } }
    public Color GripColor { get; set; } = new(128, 136, 150);
    /// <summary>Grip color while the divider is dragged. Default white.</summary>
    public Color GripDraggingColor { get; set; } = Color.White;
    /// <summary>Length of the grip along the divider. Default 18.</summary>
    public float GripLength { get => gripLength; set { CheckBox.ValidateNonNegative(value); gripLength = value; } }
    /// <summary>Color of the ring around a divider focused with the keyboard (Tab). Clicking a divider focuses it without the ring.</summary>
    public Color FocusColor { get; set; } = new(52, 89, 160);

    // Behavior.
    /// <summary>
    /// True resizes the panes while the divider moves. False draws a preview line (<see cref="PreviewColor"/>) and
    /// resizes once on release, which suits panes that are slow to lay out. Default true.
    /// </summary>
    public bool IsLiveResize { get; set; } = true;
    public Color PreviewColor { get; set; } = new(52, 89, 160, 170);
    /// <summary>What double-clicking a divider does. Default ResetSizes.</summary>
    public SplitterDoubleClickAction DoubleClickAction { get => doubleClick; set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); doubleClick = value; } }
    /// <summary>Arrow-key step in logical pixels. Default 10.</summary>
    public float KeyboardStep { get => keyboardStep; set { CheckBox.ValidatePositive(value); keyboardStep = value; } }
    /// <summary>Shift+arrow step in logical pixels. Default 50.</summary>
    public float LargeKeyboardStep { get => largeKeyboardStep; set { CheckBox.ValidatePositive(value); largeKeyboardStep = value; } }
    /// <summary>
    /// A collapsible pane dragged smaller than this, or than half its MinSize if that is larger, collapses. Default 8.
    /// </summary>
    public float CollapseThreshold { get => collapseThreshold; set { CheckBox.ValidateNonNegative(value); collapseThreshold = value; } }

    // State and events.
    /// <summary>Number of dividers: one fewer than the panes.</summary>
    public int DividerCount => Math.Max(0, Panes.Count - 1);
    /// <summary>True while a divider is being dragged.</summary>
    public bool IsResizing => dragIndex >= 0;
    /// <summary>The divider being dragged, or −1.</summary>
    public int ResizingDividerIndex => dragIndex;
    public event Action<SplitterResizeStartingEvent>? ResizeStarting;
    public event Action<SplitterResizeCompletedEvent>? ResizeCompleted;
    /// <summary>Raised when pane sizes change by dragging, the keyboard, collapsing or code (not when the splitter itself resizes).</summary>
    public event Action? SizesChanged;
    public event Action<SplitterPane>? PaneCollapsed;
    public event Action<SplitterPane>? PaneExpanded;
    protected virtual void OnResizeStarting(SplitterResizeStartingEvent e) { }
    protected virtual void OnResizeCompleted(SplitterResizeCompletedEvent e) { }
    protected virtual void OnSizesChanged() { }
    private void RaiseSizesChanged() { OnSizesChanged(); SizesChanged?.Invoke(); }

    /// <summary>The visible bar of divider <paramref name="index"/> in local coordinates after layout (without the hit extent).</summary>
    public Rect GetDividerBounds(int index)
    {
        if ((uint)index >= (uint)dividers.Count) throw new ArgumentOutOfRangeException(nameof(index));
        return dividers[index].Band;
    }
    /// <summary>True when divider <paramref name="index"/> can be dragged: both panes beside it are resizable.</summary>
    public bool CanResize(int index) => (uint)index < (uint)DividerCount && Panes[index].IsResizable && Panes[index + 1].IsResizable && IsEnabled;

    /// <summary>
    /// Each pane's expanded size, in pane order. Collapsed panes report the size they return to when expanded.
    /// Save these (with each pane's IsCollapsed) to restore a layout later with <see cref="SetSizes"/>.
    /// </summary>
    public float[] GetSizes() => Panes.Select(p => p.sized ? p.size : p.ActualSize).ToArray();
    /// <summary>
    /// Sets each pane's size. If they don't add up to the space available, Fraction panes absorb the difference by
    /// weight (then all panes proportionally), within each pane's MinSize and MaxSize.
    /// </summary>
    public void SetSizes(params float[] sizes)
    {
        ArgumentNullException.ThrowIfNull(sizes);
        if (sizes.Length != Panes.Count) throw new ArgumentException($"Expected {Panes.Count} sizes, one per pane.", nameof(sizes));
        foreach (var s in sizes) if (!float.IsFinite(s) || s < 0) throw new ArgumentOutOfRangeException(nameof(sizes));
        CancelResize();
        for (int i = 0; i < sizes.Length; i++) { Panes[i].size = sizes[i]; Panes[i].sized = true; }
        if (lastAvailable >= 0) Fit(lastAvailable);
        InvalidateLayout();
        RaiseSizesChanged();
    }
    /// <summary>Returns every pane to the size its <see cref="SplitterPane.Length"/> asks for. Collapsed panes stay collapsed.</summary>
    public void ResetSizes()
    {
        CancelResize();
        foreach (var pane in Panes) pane.sized = false;
        if (lastAvailable >= 0) UpdateSizes(lastAvailable);
        InvalidateLayout();
        RaiseSizesChanged();
    }
    /// <summary>
    /// Moves divider <paramref name="index"/> by <paramref name="delta"/> logical pixels (positive is right or down), as
    /// dragging it would: only the two panes beside it change, within their limits, and collapsible panes collapse or
    /// expand. Returns false when nothing moved.
    /// </summary>
    public bool MoveDivider(int index, float delta)
    {
        if ((uint)index >= (uint)DividerCount) throw new ArgumentOutOfRangeException(nameof(index));
        if (!float.IsFinite(delta)) throw new ArgumentOutOfRangeException(nameof(delta));
        EnsureSized();
        var a = Panes[index]; var b = Panes[index + 1];
        float before = SizeOf(a);
        bool collapsedA = a.IsCollapsed, collapsedB = b.IsCollapsed;
        Apply(index, delta, a.size, b.size, collapsedA, collapsedB);
        bool changed = SizeOf(a) != before || a.IsCollapsed != collapsedA || b.IsCollapsed != collapsedB;
        if (changed) { InvalidateLayout(); RaiseSizesChanged(); }
        return changed;
    }
    public void Collapse(SplitterPane pane) => SetCollapsed(Own(pane), true);
    public void Expand(SplitterPane pane) => SetCollapsed(Own(pane), false);
    public void ToggleCollapse(SplitterPane pane) => SetCollapsed(Own(pane), !pane.IsCollapsed);
    private SplitterPane Own(SplitterPane pane)
    {
        ArgumentNullException.ThrowIfNull(pane);
        if (!ReferenceEquals(pane.owner, this)) throw new ArgumentException("The pane does not belong to this splitter.", nameof(pane));
        return pane;
    }

    internal void SetCollapsed(SplitterPane pane, bool value)
    {
        if (pane.IsCollapsed == value) return;
        EnsureSized();
        int index = Panes.IndexOf(pane);
        var neighbor = Neighbor(index);
        if (value)
        {
            // The neighbor takes the freed space, so the rest of the layout stays put.
            float freed = pane.size - pane.CollapsedSize;
            pane.SetCollapsedFlag(true);
            if (neighbor is not null) neighbor.size += freed;
            MoveFocusOutOf(pane, index);
        }
        else
        {
            pane.SetCollapsedFlag(false);
            pane.size = Clamp(pane, pane.size);
            if (neighbor is not null)
            {
                float need = pane.size - pane.CollapsedSize;
                neighbor.size -= Math.Max(0, Math.Min(need, neighbor.size - neighbor.MinSize));
            }
        }
        if (lastAvailable >= 0) Fit(lastAvailable);
        InvalidateLayout();
        RaiseCollapse(pane);
        RaiseSizesChanged();
    }
    private void RaiseCollapse(SplitterPane pane) { if (pane.IsCollapsed) PaneCollapsed?.Invoke(pane); else PaneExpanded?.Invoke(pane); }
    private SplitterPane? Neighbor(int index)
    {
        for (int i = index + 1; i < Panes.Count; i++) if (!Panes[i].IsCollapsed) return Panes[i];
        for (int i = index - 1; i >= 0; i--) if (!Panes[i].IsCollapsed) return Panes[i];
        return null;
    }
    private void MoveFocusOutOf(SplitterPane pane, int index)
    {
        if (pane.CollapsedSize > 0) return;
        var input = RootInput;
        for (var f = input?.FocusedWidget; f is not null; f = f.Parent)
            if (ReferenceEquals(f, pane.host))
            {
                Widget? target = index < dividers.Count ? dividers[index] : index > 0 ? dividers[index - 1] : null;
                input!.Focus(target);
                return;
            }
    }
    internal InputManager? RootInput { get { Widget n = this; while (n.Parent is not null) n = n.Parent; return n.RootOwner; } }

    private void PanesChanged()
    {
        CancelResize();
        int wanted = DividerCount;
        while (dividers.Count < wanted) dividers.Add(new SplitterDivider(this, dividers.Count));
        if (dividers.Count > wanted) dividers.RemoveRange(wanted, dividers.Count - wanted);
        foreach (var pane in Panes) pane.host.IsVisible = !pane.IsCollapsed || pane.CollapsedSize > 0;
        var order = new List<Widget>();
        for (int i = 0; i < Panes.Count; i++)
        {
            if (i > 0) order.Add(dividers[i - 1]);
            order.Add(Panes[i].host);
        }
        if (!Children.SequenceEqual(order))
        {
            Children.Clear();
            foreach (var widget in order) Children.Add(widget);
        }
        InvalidateLayout();
    }

    // Sizing.
    private static float Max(SplitterPane pane) => Math.Max(pane.MinSize, pane.MaxSize);
    private static float Clamp(SplitterPane pane, float size) => Math.Clamp(size, pane.MinSize, Max(pane));
    private static float SizeOf(SplitterPane pane) => pane.IsCollapsed ? pane.CollapsedSize : pane.size;
    private float CollapseLimit(SplitterPane pane) => Math.Max(pane.MinSize / 2, collapseThreshold);
    private float MainOf(Size size) => Horizontal ? size.Width : size.Height;
    private void EnsureSized() { if (lastAvailable >= 0) UpdateSizes(lastAvailable); }

    private void UpdateSizes(float available)
    {
        if (Panes.Count == 0) return;
        bool fresh = Panes.All(p => !p.sized);
        float used = Panes.Where(p => p.sized).Sum(SizeOf);
        var fractions = new List<SplitterPane>();
        foreach (var pane in Panes)
        {
            if (pane.sized) continue;
            switch (pane.Length.Unit)
            {
                case GridUnit.Fixed: pane.size = Clamp(pane, pane.Length.Value); break;
                case GridUnit.Content: pane.size = Clamp(pane, MainOf(pane.host.DesiredSize)); break;
                default: fractions.Add(pane); continue;
            }
            pane.sized = true;
            used += SizeOf(pane);
        }
        if (fractions.Count > 0)
        {
            float weights = fractions.Sum(p => p.Length.Value);
            // A first layout shares what the fixed panes leave; a pane added later starts at an even share and Fit makes room.
            float share = fresh ? Math.Max(0, available - used - fractions.Where(p => p.IsCollapsed).Sum(p => p.CollapsedSize)) : available / Panes.Count * fractions.Count;
            foreach (var pane in fractions) { pane.size = Clamp(pane, share * pane.Length.Value / weights); pane.sized = true; }
        }
        Fit(available);
    }
    private void Fit(float available)
    {
        foreach (var pane in Panes) if (!pane.IsCollapsed) pane.size = Clamp(pane, pane.size);
        float delta = available - Panes.Sum(SizeOf);
        if (Math.Abs(delta) < .001f) return;
        delta = Distribute(delta, p => p.Length.Unit == GridUnit.Fraction ? p.Length.Value : 0);
        if (Math.Abs(delta) >= .001f) Distribute(delta, p => Math.Max(p.size, 1));
    }
    // Water-fills delta over expanded panes by weight, honoring each pane's limits. Returns what could not be placed.
    private float Distribute(float delta, Func<SplitterPane, float> weight)
    {
        for (int pass = 0; pass <= Panes.Count && Math.Abs(delta) >= .001f; pass++)
        {
            var eligible = Panes.Where(p => !p.IsCollapsed && weight(p) > 0 && (delta > 0 ? p.size < Max(p) : p.size > p.MinSize)).ToList();
            float total = eligible.Sum(weight);
            if (eligible.Count == 0 || total <= 0) break;
            float spent = 0;
            foreach (var pane in eligible)
            {
                float next = Clamp(pane, pane.size + delta * weight(pane) / total);
                spent += next - pane.size;
                pane.size = next;
            }
            delta -= spent;
        }
        return delta;
    }
    // Resolves moving divider `index` by delta from the given starting sizes and states, and applies it to the two panes.
    private void Apply(int index, float delta, float sizeA, float sizeB, bool collapsedA, bool collapsedB)
    {
        var a = Panes[index]; var b = Panes[index + 1];
        var (newA, nowCollapsedA, newB, nowCollapsedB) = Resolve(index, delta, sizeA, sizeB, collapsedA, collapsedB);
        a.size = nowCollapsedA ? sizeA : newA;
        b.size = nowCollapsedB ? sizeB : newB;
        bool changedA = a.IsCollapsed != nowCollapsedA, changedB = b.IsCollapsed != nowCollapsedB;
        a.SetCollapsedFlag(nowCollapsedA); b.SetCollapsedFlag(nowCollapsedB);
        if (changedA) { if (nowCollapsedA) MoveFocusOutOf(a, index); RaiseCollapse(a); }
        if (changedB) { if (nowCollapsedB) MoveFocusOutOf(b, index + 1); RaiseCollapse(b); }
    }
    private (float A, bool CollapsedA, float B, bool CollapsedB) Resolve(int index, float delta, float sizeA, float sizeB, bool collapsedA, bool collapsedB)
    {
        var a = Panes[index]; var b = Panes[index + 1];
        float startA = collapsedA ? a.CollapsedSize : sizeA, startB = collapsedB ? b.CollapsedSize : sizeB;
        float total = startA + startB, wantA = startA + delta, wantB = total - wantA;
        if (b.IsCollapsible && delta > 0 && wantB < CollapseLimit(b)) return (Math.Min(total - b.CollapsedSize, Max(a)), false, b.CollapsedSize, true);
        if (a.IsCollapsible && delta < 0 && wantA < CollapseLimit(a)) return (a.CollapsedSize, true, Math.Min(total - a.CollapsedSize, Max(b)), false);
        // A collapsed pane that isn't dragged open far enough stays collapsed.
        if (collapsedA && wantA < CollapseLimit(a)) return (startA, true, startB, collapsedB);
        if (collapsedB && wantB < CollapseLimit(b)) return (startA, collapsedA, startB, true);
        float low = Math.Max(a.MinSize, total - Max(b)), high = Math.Min(Max(a), total - b.MinSize);
        if (low > high) return (startA, collapsedA, startB, collapsedB);
        float next = Math.Clamp(wantA, low, high);
        return (next, false, total - next, false);
    }

    // Dragging (driven by the dividers).
    internal bool BeginResize(int index)
    {
        if (dragIndex >= 0 || !CanResize(index)) return false;
        var e = new SplitterResizeStartingEvent(index);
        OnResizeStarting(e);
        ResizeStarting?.Invoke(e);
        if (e.Cancel) return false;
        EnsureSized();
        var a = Panes[index]; var b = Panes[index + 1];
        dragIndex = index; dragDelta = 0;
        dragSizeA = a.size; dragSizeB = b.size; dragCollapsedA = a.IsCollapsed; dragCollapsedB = b.IsCollapsed;
        return true;
    }
    internal void UpdateResize(float delta)
    {
        if (dragIndex < 0) return;
        dragDelta = delta;
        if (IsLiveResize) ApplyDrag(delta);
    }
    internal void CompleteResize(bool cancel)
    {
        if (dragIndex < 0) return;
        int index = dragIndex;
        if (cancel) ApplyDrag(0);
        else if (!IsLiveResize) ApplyDrag(dragDelta);
        dragIndex = -1;
        var e = new SplitterResizeCompletedEvent(index, cancel);
        OnResizeCompleted(e);
        ResizeCompleted?.Invoke(e);
    }
    /// <summary>Ends a divider drag, putting the panes back where it started.</summary>
    public void CancelResize()
    {
        if (dragIndex < 0) return;
        foreach (var divider in dividers) divider.ReleaseDrag();
        CompleteResize(true);
    }
    private void ApplyDrag(float delta)
    {
        var a = Panes[dragIndex]; var b = Panes[dragIndex + 1];
        float before = SizeOf(a);
        bool collapsedA = a.IsCollapsed, collapsedB = b.IsCollapsed;
        if (delta == 0)
        {
            a.size = dragSizeA; b.size = dragSizeB;
            a.SetCollapsedFlag(dragCollapsedA); b.SetCollapsedFlag(dragCollapsedB);
            if (collapsedA != dragCollapsedA) RaiseCollapse(a);
            if (collapsedB != dragCollapsedB) RaiseCollapse(b);
        }
        else Apply(dragIndex, delta, dragSizeA, dragSizeB, dragCollapsedA, dragCollapsedB);
        if (SizeOf(a) != before || a.IsCollapsed != collapsedA || b.IsCollapsed != collapsedB) { InvalidateLayout(); RaiseSizesChanged(); }
    }
    internal void DoubleClick(int index)
    {
        if (!CanResize(index)) return;
        if (doubleClick == SplitterDoubleClickAction.ResetSizes) ResetSizes();
        else if (doubleClick == SplitterDoubleClickAction.ToggleCollapse) TogglePrimary(index);
    }
    // The pane Enter, Invoke and ToggleCollapse act on: the one before the divider, else the one after, if collapsible.
    internal bool TogglePrimary(int index)
    {
        var pane = Panes[index].IsCollapsible ? Panes[index] : Panes[index + 1].IsCollapsible ? Panes[index + 1] : null;
        if (pane is null) return false;
        ToggleCollapse(pane);
        return true;
    }
    internal float PrimaryShare(int index)
    {
        float a = SizeOf(Panes[index]), b = SizeOf(Panes[index + 1]);
        return a + b <= 0 ? 0 : a / (a + b);
    }
    internal void SetPrimaryShare(int index, float share)
    {
        float a = SizeOf(Panes[index]), b = SizeOf(Panes[index + 1]);
        MoveDivider(index, Math.Clamp(share, 0, 1) * (a + b) - a);
    }
    internal void HandleKey(int index, KeyEvent e)
    {
        if (!e.IsDown) return;
        if (e.Key == Input.Key.Escape && dragIndex >= 0) { CancelResize(); e.Handled = true; return; }
        if (!CanResize(index) || !IsInteractable) return;
        float step = e.Modifiers.HasFlag(KeyModifiers.Shift) ? largeKeyboardStep : keyboardStep;
        float delta = (e.Key, Horizontal) switch
        {
            (Input.Key.Left, true) or (Input.Key.Up, false) => -step,
            (Input.Key.Right, true) or (Input.Key.Down, false) => step,
            (Input.Key.Home, _) => -1e6f,
            (Input.Key.End, _) => 1e6f,
            _ => 0,
        };
        if (delta != 0) { MoveDivider(index, delta); e.Handled = true; }
        else if (e.Key == Input.Key.Enter && !e.IsRepeat) e.Handled = TogglePrimary(index);
    }

    // Layout.
    protected override Size MeasureContent(Size available)
    {
        float main = 0, cross = 0;
        foreach (var pane in Panes)
        {
            pane.host.Measure(Horizontal ? new(float.PositiveInfinity, available.Height) : new(available.Width, float.PositiveInfinity));
            Size desired = pane.host.DesiredSize;
            if (pane.IsCollapsed) main += pane.CollapsedSize;
            else main += pane.sized ? pane.size : Clamp(pane, pane.Length.Unit == GridUnit.Fixed ? pane.Length.Value : MainOf(desired));
            cross = Math.Max(cross, Horizontal ? desired.Height : desired.Width);
        }
        foreach (var divider in dividers) divider.Measure(default);
        main += dividerThickness * DividerCount;
        return Horizontal ? new(main, cross) : new(cross, main);
    }
    protected override void ArrangeContent(Rect area)
    {
        float total = Horizontal ? area.Width : area.Height;
        float available = Math.Max(0, total - dividerThickness * DividerCount);
        lastAvailable = available;
        // A live drag fixes the two panes' sum, so the rest of the layout only changes when the splitter resizes.
        UpdateSizes(available);
        float position = Horizontal ? area.X : area.Y;
        for (int i = 0; i < Panes.Count; i++)
        {
            var pane = Panes[i];
            float length = SizeOf(pane);
            Rect slot = Horizontal ? new(position, area.Y, length, area.Height) : new(area.X, position, area.Width, length);
            pane.Bounds = slot;
            pane.ActualSize = length;
            pane.host.Measure(new(slot.Width, slot.Height));
            pane.host.ArrangeSlot(slot, Alignment.Stretch, Alignment.Stretch, true, true);
            position += length;
            if (i < dividers.Count)
            {
                var divider = dividers[i];
                divider.Band = Horizontal ? new(position, area.Y, dividerThickness, area.Height) : new(area.X, position, area.Width, dividerThickness);
                Rect hit = Horizontal ? new(position - hitExtent, area.Y, dividerThickness + hitExtent * 2, area.Height)
                    : new(area.X, position - hitExtent, area.Width, dividerThickness + hitExtent * 2);
                divider.Cursor = !CanResize(i) ? null : Horizontal ? Input.Cursor.EastWestResize : Input.Cursor.NorthSouthResize;
                divider.ArrangeSlot(hit, Alignment.Stretch, Alignment.Stretch, true, true);
                position += dividerThickness;
            }
        }
    }

    // Drawing.
    internal void DrawDivider(DrawingContext context, SplitterDivider divider)
    {
        Rect band = Horizontal ? new(hitExtent, 0, dividerThickness, divider.ActualHeight) : new(0, hitExtent, divider.ActualWidth, dividerThickness);
        var state = SplitterDividerState.None;
        if (!CanResize(divider.Index) || !IsInteractable) state |= SplitterDividerState.Disabled;
        else if (divider.IsPointerOver) state |= SplitterDividerState.Hovered;
        if (dragIndex == divider.Index) state |= SplitterDividerState.Dragging;
        if (divider.IsFocused && divider.FocusVisible) state |= SplitterDividerState.Focused;
        DrawDivider(context, band, state, divider.Index);
    }
    /// <summary>
    /// Draws one divider in its own coordinates: <paramref name="band"/> is the visible bar. Override for a custom look;
    /// the default fills the bar, draws the grip, and rings it while focused.
    /// </summary>
    protected virtual void DrawDivider(DrawingContext context, Rect band, SplitterDividerState state, int index)
    {
        bool dragging = state.HasFlag(SplitterDividerState.Dragging) && IsLiveResize;
        Color fill = dragging ? DividerDraggingColor : state.HasFlag(SplitterDividerState.Disabled) ? DividerDisabledColor
            : state.HasFlag(SplitterDividerState.Hovered) || state.HasFlag(SplitterDividerState.Dragging) ? DividerHoverColor : DividerColor;
        if (band.Width > 0 && band.Height > 0) context.FillRectangle(band, fill, DividerRadii);
        if (grip != SplitterGripStyle.None && !state.HasFlag(SplitterDividerState.Disabled) && gripLength > 0)
        {
            Color color = dragging ? GripDraggingColor : GripColor;
            float cx = band.X + band.Width / 2, cy = band.Y + band.Height / 2;
            float across = Horizontal ? band.Width : band.Height;
            if (grip == SplitterGripStyle.Line)
            {
                float w = Math.Max(1, Math.Min(2, across - 2));
                Rect line = Horizontal ? new(cx - w / 2, cy - gripLength / 2, w, gripLength) : new(cx - gripLength / 2, cy - w / 2, gripLength, w);
                context.FillRectangle(line, color, w / 2);
            }
            else
            {
                float d = Math.Max(1, Math.Min(3, across - 2));
                for (int k = -1; k <= 1; k++)
                {
                    float offset = k * gripLength / 3;
                    float x = Horizontal ? cx : cx + offset, y = Horizontal ? cy + offset : cy;
                    context.FillEllipse(new(x - d / 2, y - d / 2, d, d), color);
                }
            }
        }
        if (state.HasFlag(SplitterDividerState.Focused))
            context.StrokeRectangle(new(band.X - 1, band.Y - 1, band.Width + 2, band.Height + 2), FocusColor, DividerRadii, 2);
    }
    public override void DrawOverlay(DrawingContext context)
    {
        base.DrawOverlay(context);
        if (dragIndex < 0 || IsLiveResize || dragIndex >= dividers.Count) return;
        // Where the divider would land if released now.
        var a = Panes[dragIndex];
        var (newA, collapsedA, _, _) = Resolve(dragIndex, dragDelta, dragSizeA, dragSizeB, dragCollapsedA, dragCollapsedB);
        Rect band = dividers[dragIndex].Band;
        float shift = (collapsedA ? a.CollapsedSize : newA) - SizeOf(a);
        Rect preview = Horizontal ? new(band.X + shift, band.Y, Math.Max(2, band.Width), band.Height) : new(band.X, band.Y + shift, band.Width, Math.Max(2, band.Height));
        context.FillRectangle(preview, PreviewColor, DividerRadii);
    }
}

/// <summary>The draggable, focusable bar between two splitter panes.</summary>
internal sealed class SplitterDivider : Widget
{
    private readonly Splitter owner;
    private PointerId? pointer;
    private Point start;
    internal readonly int Index;
    internal Rect Band;

    public SplitterDivider(Splitter owner, int index)
    {
        this.owner = owner;
        Index = index;
        IsFocusable = true;
        FocusStroke = default; // the splitter rings the visible bar instead
        ZIndex = 1;
        ClipToBounds = false;
        Accessibility.Name = $"Pane divider {index + 1}";
    }
    // Pressing a divider focuses it (so Escape can cancel the drag), but only keyboard focus draws the ring.
    internal bool FocusVisible;
    protected override void OnFocusChanged() => FocusVisible = IsFocused && (owner.RootInput?.LastInputWasKeyboard ?? true);
    public override void Draw(DrawingContext context) => owner.DrawDivider(context, this);
    internal void ReleaseDrag() => pointer = null;
    private float Along(Point p) => owner.Orientation == Orientation.Horizontal ? p.X : p.Y;

    protected override void OnPointerInput(PointerEvent e)
    {
        base.OnPointerInput(e);
        if (e.Kind == PointerEventKind.Down && e.Button == PointerButton.Primary && pointer is null)
        {
            if (e.ClickCount >= 2) { owner.DoubleClick(Index); e.Handled = true; return; }
            if (owner.BeginResize(Index)) { pointer = e.PointerId; start = ToWindow(e.Position); e.Handled = true; }
        }
        else if (e.Kind == PointerEventKind.Move && pointer == e.PointerId)
        {
            owner.UpdateResize(Along(ToWindow(e.Position)) - Along(start));
            e.Handled = true;
        }
        else if (e.Kind is PointerEventKind.Up or PointerEventKind.Cancel && pointer == e.PointerId)
        {
            pointer = null;
            owner.CompleteResize(e.Kind == PointerEventKind.Cancel);
            e.Handled = true;
        }
    }
    protected override void OnKeyboardInput(KeyEvent e) { if (e.IsDown) FocusVisible = true; owner.HandleKey(Index, e); }

    internal override AccessibilityRole DefaultAccessibilityRole => AccessibilityRole.Separator;
    internal override string? DefaultAccessibilityValue => Index < owner.DividerCount ? $"{Math.Round(owner.PrimaryShare(Index) * 100):0}%" : null;
    internal override AccessibilityActions DefaultAccessibilityActions => owner.CanResize(Index) ? AccessibilityActions.SetValue | AccessibilityActions.Invoke : AccessibilityActions.None;
    protected override bool OnAccessibilityAction(AccessibilityActionRequest request)
    {
        if (Index >= owner.DividerCount || !owner.CanResize(Index)) return false;
        if (request.Action == AccessibilityAction.Invoke) return owner.TogglePrimary(Index);
        if (request.Action != AccessibilityAction.SetValue || request.Value is null) return false;
        string text = request.Value.Trim().TrimEnd('%').Trim();
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out double percent) &&
            !double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out percent)) return false;
        if (!double.IsFinite(percent)) return false;
        owner.SetPrimaryShare(Index, (float)(percent / 100));
        return true;
    }
}
