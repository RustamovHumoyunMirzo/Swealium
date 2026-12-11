using System.Collections.ObjectModel;
using System.Diagnostics;
using Swealium.Accessibility;
using Swealium.Animation;
using Swealium.Graphics;
using Swealium.Input;
namespace Swealium.UI;

/// <summary>How many sections of an <see cref="Accordion"/> may be expanded.</summary>
public enum AccordionExpandMode
{
    /// <summary>Any number, including none.</summary>
    Multiple,
    /// <summary>At most one; expanding a section collapses the others, and the open one can be collapsed.</summary>
    Single,
    /// <summary>Exactly one once any is open; the open section cannot be collapsed by the user.</summary>
    SingleAlwaysOpen,
}
/// <summary>The look of an <see cref="Accordion"/>.</summary>
public enum AccordionVariant
{
    /// <summary>One bordered box with dividers between sections.</summary>
    Bordered,
    /// <summary>Each section is its own card, with <see cref="Accordion.SectionSpacing"/> between them.</summary>
    Separated,
    /// <summary>No outer border or background: dividers between sections only.</summary>
    Flush,
}
/// <summary>Which side the expand chevron is drawn on.</summary>
public enum AccordionChevronPlacement { End, Start, Hidden }
/// <summary>How an accordion header is being drawn.</summary>
[Flags]
public enum AccordionHeaderState { None = 0, Hovered = 1, Pressed = 2, Expanded = 4, Focused = 8, Disabled = 16 }

/// <summary>One section of an <see cref="Accordion"/>: a header that expands to show <see cref="Content"/>.</summary>
public sealed class AccordionItem
{
    private string header;
    private string? description, iconText;
    private Widget? content;
    private bool expanded, enabled = true;
    internal Accordion? owner;
    internal float progress, from, target;
    internal long start;
    internal bool animating;
    internal readonly Container host = new() { Layout = LayoutMode.Absolute, ClipToBounds = true };

    public AccordionItem(string header, Widget? content = null, bool isExpanded = false)
    {
        this.header = header ?? throw new ArgumentNullException(nameof(header));
        this.content = content;
        if (content is not null) host.Children.Add(content);
        expanded = isExpanded;
        progress = target = isExpanded ? 1 : 0;
    }
    public string Header { get => header; set { header = value ?? throw new ArgumentNullException(nameof(value)); owner?.InvalidateLayout(); } }
    /// <summary>A second line under the header.</summary>
    public string? Description { get => description; set { description = value; owner?.InvalidateLayout(); } }
    /// <summary>A short text icon (an emoji or symbol) before the header.</summary>
    public string? IconText { get => iconText; set { iconText = value; owner?.InvalidateLayout(); } }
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
    public bool IsExpanded { get => expanded; set { if (owner is null) { expanded = value; progress = target = value ? 1 : 0; } else owner.SetExpanded(this, value, false); } }
    public bool IsEnabled { get => enabled; set { enabled = value; owner?.InvalidateLayout(); } }
    public object? Tag { get; set; }
    public Accordion? Accordion => owner;
    internal void SetExpandedCore(bool value) => expanded = value;
}

/// <summary>Sections of an <see cref="Accordion"/>. Null and items already in an accordion are rejected before insertion.</summary>
public sealed class AccordionItemCollection : ObservableCollection<AccordionItem>
{
    private readonly Accordion accordion;
    internal AccordionItemCollection(Accordion accordion) => this.accordion = accordion;
    /// <summary>Adds a section and returns it.</summary>
    public AccordionItem Add(string header, Widget? content, bool isExpanded = false) { var item = new AccordionItem(header, content, isExpanded); Add(item); return item; }
    private static void Validate(AccordionItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.owner is not null) throw new InvalidOperationException("The section already belongs to an Accordion. Remove it first.");
    }
    protected override void InsertItem(int index, AccordionItem item) { Validate(item); item.owner = accordion; base.InsertItem(index, item); }
    protected override void SetItem(int index, AccordionItem item)
    {
        var old = this[index];
        if (ReferenceEquals(old, item)) return;
        Validate(item);
        old.owner = null; item.owner = accordion;
        base.SetItem(index, item);
    }
    protected override void RemoveItem(int index) { this[index].owner = null; base.RemoveItem(index); }
    protected override void ClearItems() { foreach (var item in this) item.owner = null; base.ClearItems(); }
}

/// <summary>
/// A vertical stack of collapsible sections. Click a header, or focus the accordion and use Up/Down/Home/End and
/// Enter/Space, to expand or collapse. <see cref="ExpandMode"/> picks multiple, single, or single-always-open behavior.
/// Expanding and collapsing animate the height (turn off with <see cref="IsAnimated"/>).
/// </summary>
public class Accordion : Container
{
    private AccordionExpandMode mode = AccordionExpandMode.Multiple;
    private TextStyle headerStyle = new() { FontSize = 15, FontWeight = 600, Foreground = new(30, 36, 48) };
    private TextStyle descriptionStyle = new() { FontSize = 12, Foreground = new(110, 118, 132) };
    private float headerHeight = 44, descriptionHeaderHeight = 58, spacing = 8, headerPadding = 14, iconWidth = 26;
    private Thickness contentPadding = new(14, 4, 14, 14);
    private TimeSpan duration = TimeSpan.FromMilliseconds(200);
    private readonly List<(AccordionItem Item, Rect Header, Rect Content)> layout = [];
    private int focusIndex = -1, hoverIndex = -1, pressIndex = -1;

    internal Func<long> Clock { get; set; } = Stopwatch.GetTimestamp;

    public Accordion()
    {
        IsFocusable = true;
        Layout = LayoutMode.Absolute;
        FocusStroke = default; // the focus ring is drawn around the focused header
        Items = new AccordionItemCollection(this);
        Items.CollectionChanged += (_, _) => ItemsChanged();
    }
    public AccordionItemCollection Items { get; }
    public AccordionExpandMode ExpandMode
    {
        get => mode;
        set
        {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            mode = value;
            if (value != AccordionExpandMode.Multiple)
            {
                var first = Items.FirstOrDefault(i => i.IsExpanded);
                foreach (var item in Items) if (!ReferenceEquals(item, first) && item.IsExpanded) SetExpanded(item, false, false);
            }
        }
    }
    public AccordionVariant Variant { get; set; } = AccordionVariant.Bordered;
    public AccordionChevronPlacement ChevronPlacement { get; set; } = AccordionChevronPlacement.End;

    // Appearance.
    public TextStyle HeaderStyle { get => headerStyle; set { ArgumentNullException.ThrowIfNull(value); value.Validate(); headerStyle = value; InvalidateLayout(); } }
    public TextStyle DescriptionStyle { get => descriptionStyle; set { ArgumentNullException.ThrowIfNull(value); value.Validate(); descriptionStyle = value; InvalidateLayout(); } }
    public float HeaderHeight { get => headerHeight; set { CheckBox.ValidatePositive(value); headerHeight = value; InvalidateLayout(); } }
    /// <summary>Header height for sections with a Description. Default 58.</summary>
    public float DescriptionHeaderHeight { get => descriptionHeaderHeight; set { CheckBox.ValidatePositive(value); descriptionHeaderHeight = value; InvalidateLayout(); } }
    /// <summary>Horizontal padding inside headers. Default 14.</summary>
    public float HeaderPadding { get => headerPadding; set { CheckBox.ValidateNonNegative(value); headerPadding = value; InvalidateLayout(); } }
    public float IconWidth { get => iconWidth; set { CheckBox.ValidateNonNegative(value); iconWidth = value; InvalidateLayout(); } }
    /// <summary>Gap between sections in the Separated variant. Default 8.</summary>
    public float SectionSpacing { get => spacing; set { CheckBox.ValidateNonNegative(value); spacing = value; InvalidateLayout(); } }
    /// <summary>Space around each section's content. Default 14, 4, 14, 14.</summary>
    public Thickness ContentPadding { get => contentPadding; set { contentPadding = value; InvalidateLayout(); } }
    public Color HeaderBackground { get; set; } = Color.White;
    public Color HeaderHoverBackground { get; set; } = new(245, 247, 251);
    public Color HeaderPressedBackground { get; set; } = new(236, 240, 247);
    public Color ExpandedHeaderBackground { get; set; } = Color.White;
    public Color? ExpandedHeaderForeground { get; set; }
    public Color ContentBackground { get; set; } = Color.White;
    public Color DisabledForeground { get; set; } = new(166, 172, 184);
    public Color BorderColor { get; set; } = new(222, 226, 233);
    public float BorderThickness { get; set; } = 1;
    public Color DividerColor { get; set; } = new(230, 233, 239);
    public Color ChevronColor { get; set; } = new(110, 118, 132);
    public float ChevronSize { get; set; } = 9;
    public CornerRadii SectionRadii { get; set; } = new(8);
    public Color FocusColor { get; set; } = new(52, 89, 160);

    // Animation.
    /// <summary>Animate expanding and collapsing. Default true.</summary>
    public bool IsAnimated { get; set; } = true;
    public TimeSpan AnimationDuration { get => duration; set { if (value < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(value)); duration = value; } }
    public Func<double, double> AnimationEasing { get; set; } = Easing.CubicOut;

    public event Action<AccordionItem>? Expanded;
    public event Action<AccordionItem>? Collapsed;
    protected virtual void OnExpanded(AccordionItem item) { }
    protected virtual void OnCollapsed(AccordionItem item) { }
    /// <summary>The section whose header has keyboard focus, or null.</summary>
    public AccordionItem? FocusedItem { get => focusIndex >= 0 && focusIndex < Items.Count ? Items[focusIndex] : null; set => focusIndex = value is null ? -1 : Items.IndexOf(value); }

    public void ExpandAll() { if (mode == AccordionExpandMode.Multiple) foreach (var item in Items) SetExpanded(item, true, false); }
    public void CollapseAll() { if (mode != AccordionExpandMode.SingleAlwaysOpen) foreach (var item in Items) SetExpanded(item, false, false); }
    /// <summary>Toggles a section as a header click would (honoring SingleAlwaysOpen and disabled sections).</summary>
    public void Toggle(AccordionItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (!item.IsEnabled) return;
        SetExpanded(item, !item.IsExpanded, true);
    }
    /// <summary>Header bounds of <paramref name="item"/> in local coordinates after layout.</summary>
    public Rect GetHeaderBounds(AccordionItem item) { foreach (var (i, h, _) in layout) if (ReferenceEquals(i, item)) return h; return default; }
    /// <summary>Content slot of <paramref name="item"/> (its current, possibly animating, height) after layout.</summary>
    public Rect GetContentBounds(AccordionItem item) { foreach (var (i, _, c) in layout) if (ReferenceEquals(i, item)) return c; return default; }

    internal void SetExpanded(AccordionItem item, bool value, bool user)
    {
        if (item.IsExpanded == value) return;
        if (!value && user && mode == AccordionExpandMode.SingleAlwaysOpen) return;
        if (value && mode != AccordionExpandMode.Multiple)
            foreach (var other in Items) if (!ReferenceEquals(other, item) && other.IsExpanded) SetExpanded(other, false, false);
        item.SetExpandedCore(value);
        float now = Progress(item);
        item.target = value ? 1 : 0;
        if (IsAnimated && duration > TimeSpan.Zero) { item.from = now; item.start = Clock(); item.animating = true; }
        else { item.progress = item.target; item.animating = false; }
        SyncChildren();
        InvalidateLayout();
        if (value) { OnExpanded(item); Expanded?.Invoke(item); } else { OnCollapsed(item); Collapsed?.Invoke(item); }
    }
    private float Progress(AccordionItem item)
    {
        if (!item.animating) return item.progress;
        double t = (Clock() - item.start) / (double)Stopwatch.Frequency / duration.TotalSeconds;
        if (t >= 1) { item.animating = false; item.progress = item.target; SyncChildren(); return item.progress; }
        item.progress = item.from + (item.target - item.from) * (float)AnimationEasing(Math.Clamp(t, 0, 1));
        return item.progress;
    }
    private void ItemsChanged()
    {
        if (mode != AccordionExpandMode.Multiple)
        {
            var first = Items.FirstOrDefault(i => i.IsExpanded);
            foreach (var item in Items) if (!ReferenceEquals(item, first) && item.IsExpanded) { item.SetExpandedCore(false); item.progress = item.target = 0; item.animating = false; }
        }
        if (focusIndex >= Items.Count) focusIndex = Items.Count - 1;
        SyncChildren();
        InvalidateLayout();
    }
    /// <summary>Hosts the content of expanded and animating sections; collapsed content leaves the tree.</summary>
    private void SyncChildren()
    {
        var wanted = Items.Where(i => i.Content is not null && (i.IsExpanded || i.animating || i.progress > 0)).Select(i => i.host).ToList();
        var input = RootInput;
        foreach (var child in Children.ToArray())
            if (!wanted.Contains(child))
            {
                bool hadFocus = false;
                for (var f = input?.FocusedWidget; f is not null; f = f.Parent) if (ReferenceEquals(f, child)) { hadFocus = true; break; }
                Children.Remove(child);
                if (hadFocus) input?.Focus(this);
            }
        foreach (var host in wanted) if (!ReferenceEquals(host.Parent, this)) Children.Add(host);
    }
    private InputManager? RootInput { get { Widget n = this; while (n.Parent is not null) n = n.Parent; return n.RootOwner; } }
    private float HeaderHeightOf(AccordionItem item) => item.Description is { Length: > 0 } ? descriptionHeaderHeight : headerHeight;
    private float SectionGap => Variant == AccordionVariant.Separated ? spacing : 0;

    // Layout.
    protected override Size MeasureContent(Size available)
    {
        float width = 0, height = 0;
        float inner = float.IsFinite(available.Width) ? Math.Max(0, available.Width - contentPadding.Horizontal) : float.PositiveInfinity;
        for (int i = 0; i < Items.Count; i++)
        {
            var item = Items[i];
            float header = HeaderHeightOf(item);
            float titleWidth = TextMetrics.Measure(item.Header.Length > 0 ? item.Header : " ", headerStyle).Width + headerPadding * 2 + 24 + (item.IconText is { Length: > 0 } ? iconWidth : 0);
            width = Math.Max(width, titleWidth);
            height += header + (i > 0 ? SectionGap : 0);
            if (item.Content is { } content && ReferenceEquals(item.host.Parent, this))
            {
                content.Measure(new(inner, float.PositiveInfinity));
                width = Math.Max(width, content.DesiredSize.Width + contentPadding.Horizontal);
                height += (content.DesiredSize.Height + contentPadding.Vertical) * Progress(item);
            }
        }
        return new(width, height);
    }
    protected override void ArrangeContent(Rect bounds)
    {
        layout.Clear();
        float y = bounds.Y;
        for (int i = 0; i < Items.Count; i++)
        {
            var item = Items[i];
            if (i > 0) y += SectionGap;
            Rect header = new(bounds.X, y, bounds.Width, HeaderHeightOf(item));
            y += header.Height;
            float full = 0;
            if (item.Content is { } content && ReferenceEquals(item.host.Parent, this))
            {
                float innerWidth = Math.Max(0, bounds.Width - contentPadding.Horizontal);
                content.Measure(new(innerWidth, float.PositiveInfinity));
                full = content.DesiredSize.Height + contentPadding.Vertical;
                float h = full * Progress(item);
                Rect slot = new(bounds.X, y, bounds.Width, h);
                item.host.ArrangeSlot(slot, Alignment.Stretch, Alignment.Stretch, true, true);
                content.ArrangeSlot(new(contentPadding.Left, contentPadding.Top, innerWidth, content.DesiredSize.Height), Alignment.Stretch, Alignment.Stretch, true, true);
                layout.Add((item, header, slot));
                y += h;
            }
            else layout.Add((item, header, new(bounds.X, y, bounds.Width, 0)));
        }
    }
    private int HeaderAt(Point p) { for (int i = 0; i < layout.Count; i++) if (layout[i].Header.Contains(p)) return i; return -1; }

    // Drawing.
    public override void Draw(DrawingContext context)
    {
        base.Draw(context);
        if (Items.Any(i => i.animating)) { foreach (var item in Items) Progress(item); InvalidateLayout(); }
        if (layout.Count != Items.Count) return;
        Rect all = new(0, 0, ActualWidth, ActualHeight);
        bool enabled = IsInteractable;
        if (Variant == AccordionVariant.Bordered)
            context.FillRectangle(all, ContentBackground, SectionRadii);
        for (int i = 0; i < layout.Count; i++)
        {
            var (item, header, content) = layout[i];
            Rect section = new(header.X, header.Y, header.Width, header.Height + content.Height);
            if (Variant == AccordionVariant.Separated)
            {
                context.FillRectangle(section, ContentBackground, SectionRadii);
                if (BorderThickness > 0) context.StrokeRectangle(section, BorderColor, SectionRadii, BorderThickness);
            }
            else if (i > 0) context.FillRectangle(new(header.X, header.Y, header.Width, 1), DividerColor);
            var state = AccordionHeaderState.None;
            if (!item.IsEnabled || !enabled) state |= AccordionHeaderState.Disabled;
            if (i == hoverIndex) state |= AccordionHeaderState.Hovered;
            if (i == pressIndex && i == hoverIndex) state |= AccordionHeaderState.Pressed;
            if (item.IsExpanded) state |= AccordionHeaderState.Expanded;
            if (IsFocused && i == focusIndex) state |= AccordionHeaderState.Focused;
            DrawHeader(context, item, header, state, Progress(item));
        }
        if (Variant == AccordionVariant.Bordered && BorderThickness > 0) context.StrokeRectangle(all, BorderColor, SectionRadii, BorderThickness);
        if (Variant == AccordionVariant.Flush && layout.Count > 0 && BorderThickness > 0)
        {
            var last = layout[^1];
            context.FillRectangle(new(0, last.Content.Y + last.Content.Height - 1, ActualWidth, 1), DividerColor);
        }
    }
    /// <summary>
    /// Draws one header. <paramref name="progress"/> runs from 0 (collapsed) to 1 (expanded) during the animation, for
    /// rotating the chevron. Override to restyle.
    /// </summary>
    protected virtual void DrawHeader(DrawingContext context, AccordionItem item, Rect bounds, AccordionHeaderState state, float progress)
    {
        bool disabled = state.HasFlag(AccordionHeaderState.Disabled);
        Color bg = disabled ? HeaderBackground : state.HasFlag(AccordionHeaderState.Pressed) ? HeaderPressedBackground : state.HasFlag(AccordionHeaderState.Hovered) ? HeaderHoverBackground : state.HasFlag(AccordionHeaderState.Expanded) ? ExpandedHeaderBackground : HeaderBackground;
        bool first = layout.Count > 0 && ReferenceEquals(layout[0].Item, item), separated = Variant == AccordionVariant.Separated;
        var r = SectionRadii;
        CornerRadii radii = Variant == AccordionVariant.Flush ? new CornerRadii(0)
            : separated ? (progress > 0 ? new CornerRadii(r.TopLeft, r.TopRight, 0, 0) : r)
            : first ? new CornerRadii(r.TopLeft, r.TopRight, 0, 0) : new CornerRadii(0);
        bool lastCollapsed = !separated && Variant != AccordionVariant.Flush && layout.Count > 0 && ReferenceEquals(layout[^1].Item, item) && progress <= 0;
        if (lastCollapsed) radii = first ? r : new CornerRadii(0, 0, r.BottomRight, r.BottomLeft);
        if (Variant != AccordionVariant.Flush || bg != HeaderBackground) context.FillRectangle(Inset(bounds, Variant == AccordionVariant.Flush ? 0 : BorderThickness), bg, radii);
        Color fg = disabled ? DisabledForeground : state.HasFlag(AccordionHeaderState.Expanded) && ExpandedHeaderForeground is { } e ? e : headerStyle.Foreground;
        float x = bounds.X + headerPadding, right = bounds.X + bounds.Width - headerPadding;
        if (ChevronPlacement == AccordionChevronPlacement.Start) { DrawChevron(context, x + ChevronSize / 2 + 2, bounds.Y + bounds.Height / 2, progress, disabled); x += ChevronSize + 14; }
        else if (ChevronPlacement == AccordionChevronPlacement.End) { DrawChevron(context, right - ChevronSize / 2 - 2, bounds.Y + bounds.Height / 2, progress, disabled); right -= ChevronSize + 14; }
        if (item.IconText is { Length: > 0 } icon)
        {
            context.DrawText(icon, new(x, bounds.Y, iconWidth, bounds.Height), headerStyle with { Foreground = fg }, new TextOptions { Wrapping = TextWrapping.None, VerticalAlignment = TextVerticalAlignment.Center });
            x += iconWidth;
        }
        var options = new TextOptions { Wrapping = TextWrapping.None, VerticalAlignment = TextVerticalAlignment.Center, Ellipsis = true, MaxLines = 1 };
        if (item.Description is { Length: > 0 } description)
        {
            float half = bounds.Height / 2;
            context.DrawText(item.Header, new(x, bounds.Y + 4, Math.Max(0, right - x), half - 2), headerStyle with { Foreground = fg }, options with { VerticalAlignment = TextVerticalAlignment.Bottom });
            context.DrawText(description, new(x, bounds.Y + half + 1, Math.Max(0, right - x), half - 5), descriptionStyle with { Foreground = disabled ? DisabledForeground : descriptionStyle.Foreground }, options with { VerticalAlignment = TextVerticalAlignment.Top });
        }
        else context.DrawText(item.Header, new(x, bounds.Y, Math.Max(0, right - x), bounds.Height), headerStyle with { Foreground = fg }, options);
        if (state.HasFlag(AccordionHeaderState.Focused)) context.StrokeRectangle(Inset(bounds, 2), FocusColor, radii, 2);
    }
    /// <summary>Draws the chevron, rotating from pointing down (collapsed) to up (expanded).</summary>
    protected virtual void DrawChevron(DrawingContext context, float cx, float cy, float progress, bool disabled)
    {
        float s = ChevronSize / 2, a = MathF.PI * progress;
        Color color = disabled ? DisabledForeground : ChevronColor;
        Point P(float x, float y) => new(cx + x * MathF.Cos(a) - y * MathF.Sin(a), cy + x * MathF.Sin(a) + y * MathF.Cos(a));
        context.DrawLine(P(-s, -s / 2), P(0, s / 2), color, 1.6f);
        context.DrawLine(P(0, s / 2), P(s, -s / 2), color, 1.6f);
    }
    private static Rect Inset(Rect r, float d) => new(r.X + d, r.Y + d, Math.Max(0, r.Width - 2 * d), Math.Max(0, r.Height - 2 * d));

    // Input.
    protected override void OnPointerInput(PointerEvent e)
    {
        base.OnPointerInput(e);
        if (!ReferenceEquals(e.Source, this)) { if (e.Kind == PointerEventKind.Move) hoverIndex = -1; return; }
        int index = HeaderAt(e.Position);
        switch (e.Kind)
        {
            case PointerEventKind.Move: case PointerEventKind.Enter: hoverIndex = index; break;
            case PointerEventKind.Leave: hoverIndex = -1; break;
            case PointerEventKind.Down when e.Button == PointerButton.Primary && index >= 0: pressIndex = index; e.Handled = true; break;
            case PointerEventKind.Up when e.Button == PointerButton.Primary:
                if (index >= 0 && index == pressIndex && Items[index].IsEnabled) { focusIndex = index; Toggle(Items[index]); }
                pressIndex = -1; e.Handled = true;
                break;
            case PointerEventKind.Cancel: pressIndex = -1; break;
        }
    }
    protected override void OnKeyboardInput(KeyEvent e)
    {
        if (!e.IsDown || !ReferenceEquals(e.Source, this) || Items.Count == 0) return;
        switch (e.Key)
        {
            case Key.Down: focusIndex = Next(focusIndex, 1); break;
            case Key.Up: focusIndex = focusIndex < 0 ? Next(-1, -1) : Next(focusIndex, -1); break;
            case Key.Home: focusIndex = Next(-1, 1); break;
            case Key.End: focusIndex = Next(Items.Count, -1); break;
            case Key.Enter: case Key.Space:
                if (FocusedItem is { } item) Toggle(item); else focusIndex = Next(-1, 1);
                break;
            default: return;
        }
        e.Handled = true;
    }
    protected override void OnFocusChanged() { if (IsFocused && focusIndex < 0) focusIndex = Next(-1, 1); }
    private int Next(int from, int step)
    {
        for (int i = from + step; i >= 0 && i < Items.Count; i += step) if (Items[i].IsEnabled) return i;
        return from >= 0 && from < Items.Count ? from : -1;
    }

    // Accessibility: the focused section's header is the value; Invoke toggles it, SetValue focuses a header by name.
    internal override string? DefaultAccessibilityValue => FocusedItem?.Header;
    internal override AccessibilityState DefaultAccessibilityState =>
        FocusedItem is { } item ? AccessibilityState.Expandable | (item.IsExpanded ? AccessibilityState.Expanded : 0) : AccessibilityState.None;
    internal override AccessibilityActions DefaultAccessibilityActions => AccessibilityActions.Invoke | AccessibilityActions.SetValue;
    protected override bool OnAccessibilityAction(AccessibilityActionRequest request)
    {
        if (request.Action == AccessibilityAction.Invoke && FocusedItem is { } item) { Toggle(item); return true; }
        if (request.Action == AccessibilityAction.SetValue && request.Value is string name)
        {
            int index = Items.ToList().FindIndex(i => string.Equals(i.Header, name, StringComparison.CurrentCultureIgnoreCase));
            if (index < 0) return false;
            focusIndex = index;
            return true;
        }
        return false;
    }
}
