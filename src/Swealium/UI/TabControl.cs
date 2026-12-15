using System.Collections.ObjectModel;
using System.Diagnostics;
using Swealium.Accessibility;
using Swealium.Animation;
using Swealium.Graphics;
using Swealium.Input;
namespace Swealium.UI;

public enum TabStripPlacement { Top, Bottom, Left, Right }
/// <summary>How tab headers look: an underline indicator, card-style tabs joined to the content, or a pill.</summary>
public enum TabHeaderStyle { Underline, Card, Pill }
public enum TabWidthMode { SizeToContent, Equal }
public enum TabCloseButtonVisibility { Never, ActiveOrHover, Always }

/// <summary>How a <see cref="TabControl"/> tab is being drawn.</summary>
[Flags]
public enum TabItemState { None = 0, Selected = 1, Hovered = 2, Pressed = 4, Disabled = 8, Focused = 16 }

/// <summary>One tab of a <see cref="TabControl"/>: a header and the widget shown while it is selected.</summary>
public class TabItem
{
    private string header;
    private Widget? content;
    private bool enabled = true;
    private bool? closable;
    internal TabControl? owner;

    public TabItem(string header, Widget? content = null)
    {
        this.header = header ?? throw new ArgumentNullException(nameof(header));
        this.content = content;
    }
    public string Header { get => header; set { header = value ?? throw new ArgumentNullException(nameof(value)); owner?.ItemChanged(this); } }
    /// <summary>Shown in the content area while the tab is selected. Kept (with its state) while other tabs are shown.</summary>
    public Widget? Content { get => content; set { content = value; owner?.ItemChanged(this); } }
    /// <summary>Disabled tabs are faded and cannot be selected.</summary>
    public bool IsEnabled { get => enabled; set { enabled = value; owner?.ItemChanged(this); } }
    /// <summary>Shows a close button on this tab. Null follows <see cref="TabControl.CanCloseTabs"/>.</summary>
    public bool? IsClosable { get => closable; set { closable = value; owner?.ItemChanged(this); } }
    /// <summary>Any value you want to keep with the tab.</summary>
    public object? Tag { get; set; }
    /// <summary>The control the tab is in, or null.</summary>
    public TabControl? TabControl => owner;
    public override string ToString() => header;
}

/// <summary>The tabs of a <see cref="TabControl"/>. Null and tabs already in a control are rejected before insertion.</summary>
public sealed class TabItemCollection : ObservableCollection<TabItem>
{
    private readonly TabControl control;
    internal TabItemCollection(TabControl control) => this.control = control;
    private static void Validate(TabItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.owner is not null) throw new InvalidOperationException("The tab already belongs to a TabControl. Remove it first.");
    }
    protected override void InsertItem(int index, TabItem item) { Validate(item); item.owner = control; base.InsertItem(index, item); }
    protected override void SetItem(int index, TabItem item)
    {
        var old = this[index];
        if (ReferenceEquals(old, item)) return;
        Validate(item);
        old.owner = null; item.owner = control;
        base.SetItem(index, item);
    }
    protected override void RemoveItem(int index) { this[index].owner = null; base.RemoveItem(index); }
    protected override void ClearItems() { foreach (var item in this) item.owner = null; base.ClearItems(); }
}

/// <summary>Arguments for <see cref="TabControl.TabCloseRequested"/>. Set <see cref="Cancel"/> to keep the tab.</summary>
public sealed class TabCloseRequestedEventArgs(TabItem item)
{
    public TabItem Item { get; } = item;
    public bool Cancel { get; set; }
}

/// <summary>
/// Tabbed pages: a strip of tab headers on any side and the selected tab's content. Tabs can be closable, reordered by
/// dragging and added with a "+" button; an overflowing strip scrolls with arrow buttons or the wheel. Keyboard: arrows,
/// Home and End move between tabs while the strip has focus, Ctrl+Tab / Ctrl+Shift+Tab and Ctrl+Page Down / Page Up
/// switch tabs from anywhere inside, and Delete closes a closable tab.
/// </summary>
public class TabControl : Container
{
    private int selectedIndex = -1;
    private Widget? hosted;
    private TabStripPlacement placement;
    private TabHeaderStyle headerStyle;
    private TabWidthMode widthMode;
    private TabCloseButtonVisibility closeVisibility = TabCloseButtonVisibility.ActiveOrHover;
    private TextStyle style = new() { FontSize = 14 }, selectedStyle = new() { FontSize = 14, FontWeight = 600 };
    private float tabHeight = 40, tabPadding = 16, tabSpacing, minTabWidth = 48, maxTabWidth = 240, indicatorThickness = 3, closeSize = 16, disabledOpacity = .45f;
    private Thickness contentPadding = new(12);
    private TimeSpan duration = TimeSpan.FromMilliseconds(160);
    private Func<double, double> easing = Easing.CubicOut;
    private float stripOffset;
    // Pointer state.
    private Point? hover;
    /// <summary>Null also while the pointer is over the selected content: going there from the strip raises no Leave here, because the content is a child.</summary>
    private Point? HoverPoint => hosted is { IsPointerOver: true } ? null : hover;
    private PointerId? pressPointer;
    private int pressedTab = -1;
    private Part pressedPart;
    private float pressStart;
    private bool reordering;
    // Indicator animation.
    private Rect indicatorFrom;
    private long animationStart;
    private bool animating;

    private enum Part { None, Tab, Close, Add, ScrollBack, ScrollForward }

    internal Func<long> Clock { get; set; } = Stopwatch.GetTimestamp;

    public TabControl()
    {
        IsFocusable = true;
        Layout = LayoutMode.Absolute;
        FocusStroke = default; // the focus ring is drawn around the selected tab instead
        Items = new TabItemCollection(this);
        Items.CollectionChanged += (_, _) => ItemsChanged();
    }

    // Tabs and selection.
    public TabItemCollection Items { get; }
    /// <summary>−1 when there are no tabs. The first enabled tab is selected when tabs are added to an empty control.</summary>
    public int SelectedIndex
    {
        get => selectedIndex;
        set
        {
            if (value < -1 || value >= Items.Count) throw new ArgumentOutOfRangeException(nameof(value));
            if (value >= 0 && !Items[value].IsEnabled) return;
            Select(value);
        }
    }
    /// <summary>The selected tab, or null. Assigning a tab from another control throws.</summary>
    public TabItem? SelectedItem
    {
        get => selectedIndex >= 0 ? Items[selectedIndex] : null;
        set
        {
            if (value is null) { SelectedIndex = -1; return; }
            int index = Items.IndexOf(value);
            if (index < 0) throw new ArgumentException("The tab is not in Items.", nameof(value));
            SelectedIndex = index;
        }
    }
    public event Action? SelectionChanged;
    protected virtual void OnSelectionChanged() { }
    /// <summary>Raised before a tab closes from its close button, a middle click or Delete. Set Cancel to keep it.</summary>
    public event Action<TabCloseRequestedEventArgs>? TabCloseRequested;
    /// <summary>Raised after a tab was closed by the user.</summary>
    public event Action<TabItem>? TabClosed;
    /// <summary>Raised when the "+" button is clicked. Add a tab here (and select it).</summary>
    public event Action? AddTabButtonClick;
    /// <summary>Raised after the user drags a tab to a new position (old index, new index).</summary>
    public event Action<TabItem, int, int>? TabReordered;

    // Behavior.
    public TabStripPlacement TabStripPlacement { get => placement; set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); placement = value; InvalidateLayout(); } }
    public TabHeaderStyle HeaderStyle { get => headerStyle; set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); headerStyle = value; } }
    /// <summary>SizeToContent (default) fits each header; Equal gives every tab the widest header's width.</summary>
    public TabWidthMode TabWidthMode { get => widthMode; set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); widthMode = value; InvalidateLayout(); } }
    /// <summary>Default close button for tabs whose <see cref="TabItem.IsClosable"/> is null. Default false.</summary>
    public bool CanCloseTabs { get => canClose; set { canClose = value; InvalidateLayout(); } }
    private bool canClose;
    public TabCloseButtonVisibility CloseButtonVisibility { get => closeVisibility; set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); closeVisibility = value; InvalidateLayout(); } }
    /// <summary>Let the user drag tabs to reorder them. Default false.</summary>
    public bool CanReorderTabs { get; set; }
    /// <summary>Show a "+" button after the tabs that raises <see cref="AddTabButtonClick"/>. Default false.</summary>
    public bool IsAddTabButtonVisible { get => addVisible; set { addVisible = value; InvalidateLayout(); } }
    private bool addVisible;
    /// <summary>Slide the selection indicator between tabs (Underline and Pill styles). Default true.</summary>
    public bool IsAnimated { get; set; } = true;
    public TimeSpan AnimationDuration { get => duration; set { if (value < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(value)); duration = value; } }
    public Func<double, double> AnimationEasing { get => easing; set => easing = value ?? throw new ArgumentNullException(nameof(value)); }

    // Geometry.
    /// <summary>Tab height (and row height of vertical strips). Default 40.</summary>
    public float TabHeight { get => tabHeight; set { CheckBox.ValidatePositive(value); tabHeight = value; InvalidateLayout(); } }
    /// <summary>Space before and after each header's text. Default 16.</summary>
    public float TabPadding { get => tabPadding; set { CheckBox.ValidateNonNegative(value); tabPadding = value; InvalidateLayout(); } }
    public float TabSpacing { get => tabSpacing; set { CheckBox.ValidateNonNegative(value); tabSpacing = value; InvalidateLayout(); } }
    public float MinTabWidth { get => minTabWidth; set { CheckBox.ValidateNonNegative(value); minTabWidth = value; InvalidateLayout(); } }
    /// <summary>Longer headers are cut with an ellipsis. Default 240.</summary>
    public float MaxTabWidth { get => maxTabWidth; set { CheckBox.ValidatePositive(value); maxTabWidth = value; InvalidateLayout(); } }
    public float IndicatorThickness { get => indicatorThickness; set { CheckBox.ValidatePositive(value); indicatorThickness = value; } }
    public float CloseButtonSize { get => closeSize; set { CheckBox.ValidatePositive(value); closeSize = value; InvalidateLayout(); } }
    public Thickness ContentPadding { get => contentPadding; set { contentPadding = value; InvalidateLayout(); } }
    /// <summary>Tab corner radii (Card and Pill styles). Default 6.</summary>
    public CornerRadii TabRadii { get; set; } = new(6);

    // Appearance.
    public TextStyle Style { get => style; set { ArgumentNullException.ThrowIfNull(value); value.Validate(); style = value; InvalidateLayout(); } }
    /// <summary>Header text of the selected tab. Default: Style at weight 600.</summary>
    public TextStyle SelectedStyle { get => selectedStyle; set { ArgumentNullException.ThrowIfNull(value); value.Validate(); selectedStyle = value; InvalidateLayout(); } }
    public Color StripBackground { get; set; } = Color.Transparent;
    public Color StripBorderColor { get; set; } = new(220, 224, 231);
    public Color TabBackground { get; set; } = Color.Transparent;
    public Color HoverTabBackground { get; set; } = new(236, 240, 248);
    public Color PressedTabBackground { get; set; } = new(226, 232, 244);
    /// <summary>Selected tab fill for Card (default: the content background) and Pill styles.</summary>
    public Color? SelectedTabBackground { get; set; }
    public Color Foreground { get; set; } = new(84, 92, 108);
    public Color HoverForeground { get; set; } = new(30, 36, 48);
    public Color SelectedForeground { get; set; } = new(30, 36, 48);
    /// <summary>The underline (Underline style) and selected pill (Pill style) color.</summary>
    public Color IndicatorColor { get; set; } = new(52, 89, 160);
    public Color ContentBackground { get; set; } = Color.Transparent;
    public Color ContentBorderColor { get; set; } = new(220, 224, 231);
    public Color CloseButtonColor { get; set; } = new(110, 118, 132);
    public Color CloseButtonHoverBackground { get; set; } = new(0, 0, 0, 24);
    public Color ScrollButtonColor { get; set; } = new(90, 96, 110);
    public Color FocusRingColor { get; set; } = new(60, 110, 220);
    public float DisabledOpacity { get => disabledOpacity; set { if (!float.IsFinite(value) || value < 0 || value > 1) throw new ArgumentOutOfRangeException(nameof(value)); disabledOpacity = value; } }

    /// <summary>Draws a tab's header content (text and close button excluded) inside <paramref name="bounds"/>. Override for icons or badges.</summary>
    protected virtual void DrawTab(DrawingContext context, TabItem item, Rect bounds, TabItemState state)
    {
        bool selected = state.HasFlag(TabItemState.Selected);
        Color fg = headerStyle == TabHeaderStyle.Pill && selected ? PillForeground : selected ? SelectedForeground : state.HasFlag(TabItemState.Hovered) ? HoverForeground : Foreground;
        if (state.HasFlag(TabItemState.Disabled)) fg = Fade(fg);
        var options = new TextOptions { Wrapping = TextWrapping.None, VerticalAlignment = TextVerticalAlignment.Center, Alignment = TextAlignment.Center, MaxLines = 1, Ellipsis = true };
        context.DrawText(item.Header, bounds, (selected ? selectedStyle : style) with { Foreground = fg }, options);
    }
    /// <summary>Text color on the selected pill. Default White.</summary>
    public Color PillForeground { get; set; } = Color.White;

    // Public queries.
    /// <summary>Local rectangle of the tab strip.</summary>
    public Rect TabStripBounds => Strip;
    /// <summary>Local rectangle of the selected content (inside ContentPadding).</summary>
    public Rect ContentAreaBounds => Inset(ContentArea, contentPadding);
    /// <summary>Local rectangle of a tab header (scrolled), or an empty rectangle.</summary>
    public Rect GetTabBounds(TabItem item) { int i = Items.IndexOf(item); return i < 0 ? default : TabRect(i); }
    /// <summary>Local rectangle of a tab's close button, or an empty rectangle when it has none.</summary>
    public Rect GetCloseButtonBounds(TabItem item) { int i = Items.IndexOf(item); return i < 0 || !HasClose(i) ? default : CloseRect(TabRect(i)); }
    /// <summary>Local rectangle of the "+" button, or an empty rectangle.</summary>
    public Rect AddTabButtonBounds => addVisible ? AddRect : default;
    /// <summary>True while the tab strip is wider than its space and scrolls.</summary>
    public bool IsTabStripScrollable => Overflow;
    public float TabStripOffset { get => stripOffset; set { if (!float.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value)); stripOffset = Math.Clamp(value, 0, MaxStripOffset); } }
    /// <summary>Closes a tab as if the user clicked its close button (raising TabCloseRequested). Returns false when cancelled.</summary>
    public bool RequestClose(TabItem item)
    {
        if (!Items.Contains(item)) throw new ArgumentException("The tab is not in Items.", nameof(item));
        var args = new TabCloseRequestedEventArgs(item);
        TabCloseRequested?.Invoke(args);
        if (args.Cancel) return false;
        Items.Remove(item);
        TabClosed?.Invoke(item);
        return true;
    }
    /// <summary>Scrolls the strip so the tab is visible.</summary>
    public void ScrollIntoView(TabItem item)
    {
        int i = Items.IndexOf(item);
        if (i < 0) return;
        Rect area = TabArea;
        float start = Main(TabRect(i)) + stripOffset - Main(area), length = Extent(i), page = Horizontal ? area.Width : area.Height;
        if (page <= 0) return;
        if (start < stripOffset) stripOffset = start;
        else if (start + length > stripOffset + page) stripOffset = start + length - page;
        stripOffset = Math.Clamp(stripOffset, 0, MaxStripOffset);
    }

    // Internals.
    private bool Horizontal => placement is TabStripPlacement.Top or TabStripPlacement.Bottom;
    private Color Fade(Color c) => c with { A = (byte)Math.Round(c.A * disabledOpacity) };
    internal void ItemChanged(TabItem item)
    {
        if (!item.IsEnabled && ReferenceEquals(item, SelectedItem)) SelectNearest(selectedIndex);
        UpdateContent();
        InvalidateLayout();
    }
    private TabItem? lastSelected;
    private void ItemsChanged()
    {
        // Keep the selected tab; when it was removed, select its neighbor.
        int index = lastSelected is null ? -1 : Items.IndexOf(lastSelected);
        if (index >= 0) selectedIndex = index;
        else if (lastSelected is not null) { selectedIndex = -1; SelectNearest(Math.Min(PreviousIndex, Items.Count - 1), raise: true, force: true); }
        else if (Items.Count > 0) SelectNearest(0, raise: true, force: true);
        else selectedIndex = -1;
        PreviousIndex = selectedIndex;
        lastSelected = SelectedItem;
        UpdateContent();
        InvalidateLayout();
    }
    private int PreviousIndex;
    private void SelectNearest(int from, bool raise = true, bool force = false)
    {
        for (int d = 0; d < Items.Count; d++)
            foreach (int i in new[] { from + d, from - d })
                if (i >= 0 && i < Items.Count && Items[i].IsEnabled) { Select(i, raise, force); return; }
        Select(-1, raise, force);
    }
    private void Select(int index, bool raise = true, bool force = false)
    {
        if (index == selectedIndex && !force && ReferenceEquals(lastSelected, SelectedItem)) return;
        Rect from = selectedIndex >= 0 && selectedIndex < Items.Count && ActualWidth > 0 ? IndicatorRect(selectedIndex) : default;
        bool changed = !ReferenceEquals(lastSelected, index >= 0 ? Items[index] : null);
        selectedIndex = index;
        lastSelected = SelectedItem;
        PreviousIndex = index;
        if (IsAnimated && duration > TimeSpan.Zero && from.Width > 0 && index >= 0) { indicatorFrom = from; animationStart = Clock(); animating = true; }
        else animating = false;
        if (SelectedItem is { } item) ScrollIntoView(item);
        UpdateContent();
        if (changed && raise) { OnSelectionChanged(); SelectionChanged?.Invoke(); }
    }
    private void UpdateContent()
    {
        var desired = SelectedItem?.Content;
        if (ReferenceEquals(hosted, desired) && (desired is null || ReferenceEquals(desired.Parent, this))) return;
        var input = RootInput;
        bool hadFocus = false;
        if (hosted is not null && ReferenceEquals(hosted.Parent, this))
        {
            for (var f = input?.FocusedWidget; f is not null; f = f.Parent) if (ReferenceEquals(f, hosted)) { hadFocus = true; break; }
            Children.Remove(hosted);
        }
        hosted = desired;
        if (desired is not null) Children.Add(desired);
        if (hadFocus) input?.Focus(this);
        InvalidateLayout();
    }
    private InputManager? RootInput { get { Widget n = this; while (n.Parent is not null) n = n.Parent; return n.RootOwner; } }
    private bool HasClose(int i) => (Items[i].IsClosable ?? canClose) && closeVisibility != TabCloseButtonVisibility.Never;
    private float HeaderWidth(int i)
    {
        var item = Items[i];
        float text = Math.Max(TextMetrics.Measure(item.Header.Length > 0 ? item.Header : " ", style).Width, TextMetrics.Measure(item.Header.Length > 0 ? item.Header : " ", selectedStyle).Width);
        return Math.Clamp(text + tabPadding * 2 + (HasClose(i) ? closeSize + 6 : 0), minTabWidth, Math.Max(minTabWidth, maxTabWidth));
    }
    private float EqualWidth { get { float w = 0; for (int i = 0; i < Items.Count; i++) w = Math.Max(w, HeaderWidth(i)); return w; } }
    /// <summary>Length of tab i along the strip.</summary>
    private float Extent(int i) => Horizontal ? (widthMode == TabWidthMode.Equal ? EqualWidth : HeaderWidth(i)) : tabHeight;
    private float StripThickness => Horizontal ? tabHeight : Math.Clamp(Math.Max(EqualWidth, addVisible ? tabHeight : 0), minTabWidth, Math.Max(minTabWidth, maxTabWidth));
    private float TotalExtent { get { float t = 0; for (int i = 0; i < Items.Count; i++) t += Extent(i) + (i > 0 ? tabSpacing : 0); return t; } }
    private Rect Strip
    {
        get
        {
            Rect c = ContentBounds; float t = Math.Min(StripThickness, Horizontal ? c.Height : c.Width);
            return placement switch
            {
                TabStripPlacement.Top => new(c.X, c.Y, c.Width, t),
                TabStripPlacement.Bottom => new(c.X, c.Y + c.Height - t, c.Width, t),
                TabStripPlacement.Left => new(c.X, c.Y, t, c.Height),
                _ => new(c.X + c.Width - t, c.Y, t, c.Height),
            };
        }
    }
    private Rect ContentArea
    {
        get
        {
            Rect c = ContentBounds, s = Strip;
            return placement switch
            {
                TabStripPlacement.Top => new(c.X, s.Y + s.Height, c.Width, Math.Max(0, c.Height - s.Height)),
                TabStripPlacement.Bottom => new(c.X, c.Y, c.Width, Math.Max(0, c.Height - s.Height)),
                TabStripPlacement.Left => new(s.X + s.Width, c.Y, Math.Max(0, c.Width - s.Width), c.Height),
                _ => new(c.X, c.Y, Math.Max(0, c.Width - s.Width), c.Height),
            };
        }
    }
    private const float ScrollButton = 28;
    private float AddLength => addVisible ? tabHeight : 0;
    /// <summary>
    /// Space reserved at the end of the tab strip, after the scroll and add buttons, for a subclass's own buttons (a
    /// docking group's maximize button). Draw and handle them in <see cref="TrailingStripBounds"/>. Default 0.
    /// </summary>
    protected virtual float TrailingStripLength => 0;
    private float Trailing => Math.Max(0, TrailingStripLength);
    /// <summary>The reserved area at the end of the tab strip (local coordinates); empty when none is reserved.</summary>
    protected Rect TrailingStripBounds
    {
        get
        {
            Rect s = Strip; float t = Trailing;
            return Horizontal ? new(s.X + s.Width - t, s.Y, t, s.Height) : new(s.X, s.Y + s.Height - t, s.Width, t);
        }
    }
    private bool Overflow { get { Rect s = Strip; return TotalExtent > (Horizontal ? s.Width : s.Height) - AddLength - Trailing + .01f; } }
    private Rect TabArea
    {
        get
        {
            Rect s = Strip;
            float before = Overflow ? ScrollButton : 0, after = (Overflow ? ScrollButton : 0) + AddLength + Trailing;
            return Horizontal ? new(s.X + before, s.Y, Math.Max(0, s.Width - before - after), s.Height) : new(s.X, s.Y + before, s.Width, Math.Max(0, s.Height - before - after));
        }
    }
    private float MaxStripOffset { get { Rect a = TabArea; return Math.Max(0, TotalExtent - (Horizontal ? a.Width : a.Height)); } }
    private float Main(Rect r) => Horizontal ? r.X : r.Y;
    private Rect TabRect(int index)
    {
        Rect a = TabArea;
        float main = (Horizontal ? a.X : a.Y) - stripOffset;
        for (int i = 0; i < index; i++) main += Extent(i) + tabSpacing;
        float length = Extent(index);
        return Horizontal ? new(main, a.Y, length, a.Height) : new(a.X, main, a.Width, length);
    }
    private Rect CloseRect(Rect tab) => new(tab.X + tab.Width - tabPadding / 2 - closeSize - 2, tab.Y + (tab.Height - closeSize) / 2, closeSize, closeSize);
    private Rect AddRect
    {
        get
        {
            Rect s = Strip, a = TabArea;
            float start = Overflow ? (Horizontal ? s.X + s.Width - Trailing - AddLength : s.Y + s.Height - Trailing - AddLength) : Main(a) + Math.Min(TotalExtent, Horizontal ? a.Width : a.Height);
            return Horizontal ? new(start, s.Y, AddLength, s.Height) : new(s.X, start, s.Width, AddLength);
        }
    }
    private Rect BackButton { get { Rect s = Strip; return Horizontal ? new(s.X, s.Y, ScrollButton, s.Height) : new(s.X, s.Y, s.Width, ScrollButton); } }
    private Rect ForwardButton { get { Rect a = TabArea; return Horizontal ? new(a.X + a.Width, a.Y, ScrollButton, a.Height) : new(a.X, a.Y + a.Height, a.Width, ScrollButton); } }
    /// <summary>The underline or pill for tab i.</summary>
    private Rect IndicatorRect(int i)
    {
        Rect tab = TabRect(i);
        if (headerStyle == TabHeaderStyle.Pill) return new(tab.X + 4, tab.Y + 5, Math.Max(0, tab.Width - 8), Math.Max(0, tab.Height - 10));
        float t = indicatorThickness;
        return placement switch
        {
            TabStripPlacement.Top => new(tab.X + tabPadding / 2, tab.Y + tab.Height - t, Math.Max(0, tab.Width - tabPadding), t),
            TabStripPlacement.Bottom => new(tab.X + tabPadding / 2, tab.Y, Math.Max(0, tab.Width - tabPadding), t),
            TabStripPlacement.Left => new(tab.X + tab.Width - t, tab.Y + 6, t, Math.Max(0, tab.Height - 12)),
            _ => new(tab.X, tab.Y + 6, t, Math.Max(0, tab.Height - 12)),
        };
    }
    private Rect AnimatedIndicator(int i)
    {
        Rect target = IndicatorRect(i);
        if (!animating) return target;
        double t = duration <= TimeSpan.Zero ? 1 : (Clock() - animationStart) / (double)Stopwatch.Frequency / duration.TotalSeconds;
        if (t >= 1) { animating = false; return target; }
        float e = (float)Math.Clamp(easing(t), -.5, 1.5);
        return new(Lerp(indicatorFrom.X, target.X), Lerp(indicatorFrom.Y, target.Y), Lerp(indicatorFrom.Width, target.Width), Lerp(indicatorFrom.Height, target.Height));
        float Lerp(float a, float b) => a + (b - a) * e;
    }
    /// <summary>True while the selection indicator is sliding.</summary>
    public bool IsAnimating => animating;
    private (Part Part, int Index) HitPart(Point p)
    {
        if (!Strip.Contains(p)) return (Part.None, -1);
        if (Overflow && BackButton.Contains(p)) return (Part.ScrollBack, -1);
        if (Overflow && ForwardButton.Contains(p)) return (Part.ScrollForward, -1);
        if (addVisible && AddRect.Contains(p)) return (Part.Add, -1);
        if (!TabArea.Contains(p)) return (Part.None, -1);
        for (int i = 0; i < Items.Count; i++)
        {
            Rect tab = TabRect(i);
            if (!tab.Contains(p)) continue;
            return (HasClose(i) && CloseVisible(i) && CloseRect(tab).Contains(p) ? Part.Close : Part.Tab, i);
        }
        return (Part.None, -1);
    }
    private bool CloseVisible(int i) => closeVisibility == TabCloseButtonVisibility.Always || i == selectedIndex || (HoverPoint is { } h && TabRect(i).Contains(h));

    // Layout.
    protected override Size MeasureContent(Size available)
    {
        float strip = StripThickness;
        Size inner = Horizontal ? new(available.Width, Math.Max(0, available.Height - strip)) : new(Math.Max(0, available.Width - strip), available.Height);
        Size content = default;
        if (hosted is not null)
        {
            hosted.Measure(new(Math.Max(0, inner.Width - contentPadding.Horizontal), Math.Max(0, inner.Height - contentPadding.Vertical)));
            content = new(hosted.DesiredSize.Width + contentPadding.Horizontal, hosted.DesiredSize.Height + contentPadding.Vertical);
        }
        float tabs = TotalExtent + AddLength + Trailing;
        return Horizontal ? new(Math.Max(Math.Min(tabs, 600), content.Width), strip + content.Height) : new(strip + content.Width, Math.Max(Math.Min(tabs, 600), content.Height));
    }
    protected override void ArrangeContent(Rect contentBounds)
    {
        stripOffset = Math.Clamp(stripOffset, 0, MaxStripOffset);
        hosted?.ArrangeSlot(Inset(ContentArea, contentPadding), Alignment.Stretch, Alignment.Stretch, true, true);
    }
    internal override Rect? ChildrenClip => ContentArea;

    // Drawing.
    public override void Draw(DrawingContext context)
    {
        base.Draw(context);
        bool enabled = IsInteractable;
        Rect strip = Strip, area = ContentArea;
        Color contentBack = enabled ? ContentBackground : Fade(ContentBackground);
        if (headerStyle == TabHeaderStyle.Card)
        {
            context.FillRectangle(area, contentBack);
            context.StrokeRectangle(new(area.X + .5f, area.Y + .5f, area.Width - 1, area.Height - 1), ContentBorderColor, new CornerRadii(0), 1);
        }
        else if (contentBack.A > 0) context.FillRectangle(area, contentBack);
        if (StripBackground.A > 0) context.FillRectangle(strip, StripBackground);
        if (headerStyle == TabHeaderStyle.Underline) context.FillRectangle(InnerEdge(strip, 1), StripBorderColor);

        Rect tabArea = TabArea;
        using (context.PushClip(tabArea))
        {
            if (selectedIndex >= 0 && headerStyle == TabHeaderStyle.Pill)
                context.FillRectangle(AnimatedIndicator(selectedIndex), Fade2(SelectedTabBackground ?? IndicatorColor, enabled), TabRadii);
            for (int i = 0; i < Items.Count; i++)
            {
                Rect tab = TabRect(i);
                if (Main(tab) + (Horizontal ? tab.Width : tab.Height) < Main(tabArea) || Main(tab) > Main(tabArea) + (Horizontal ? tabArea.Width : tabArea.Height)) continue;
                var item = Items[i];
                bool selected = i == selectedIndex, itemEnabled = enabled && item.IsEnabled;
                bool hovered = itemEnabled && HoverPoint is { } h && tab.Contains(h), pressed = itemEnabled && pressedTab == i && pressedPart == Part.Tab;
                if (headerStyle == TabHeaderStyle.Card && selected) DrawCard(context, tab, enabled ? SelectedTabBackground ?? (ContentBackground.A > 0 ? ContentBackground : Color.White) : Fade(Color.White));
                else if (!(headerStyle == TabHeaderStyle.Pill && selected))
                {
                    Color back = pressed ? PressedTabBackground : hovered ? HoverTabBackground : TabBackground;
                    if (back.A > 0) context.FillRectangle(Shrink(tab), back, headerStyle == TabHeaderStyle.Underline ? new CornerRadii(4) : TabRadii);
                }
                var state = TabItemState.None;
                if (selected) state |= TabItemState.Selected;
                if (hovered) state |= TabItemState.Hovered;
                if (pressed) state |= TabItemState.Pressed;
                if (!itemEnabled) state |= TabItemState.Disabled;
                if (selected && IsFocused) state |= TabItemState.Focused;
                bool close = HasClose(i) && CloseVisible(i);
                float closeRoom = HasClose(i) ? closeSize + 6 : 0;
                Rect text = new(tab.X + tabPadding, tab.Y, Math.Max(0, tab.Width - tabPadding * 2 - closeRoom), tab.Height);
                if (!Horizontal) text = new(tab.X + tabPadding / 2, tab.Y, Math.Max(0, tab.Width - tabPadding - closeRoom), tab.Height);
                DrawTab(context, item, text, state);
                if (close) DrawClose(context, CloseRect(tab), itemEnabled, headerStyle == TabHeaderStyle.Pill && selected);
                if (selected && IsFocused) context.StrokeRectangle(Shrink(tab), FocusRingColor, TabRadii, 2);
            }
            if (selectedIndex >= 0 && headerStyle == TabHeaderStyle.Underline)
                context.FillRectangle(AnimatedIndicator(selectedIndex), Fade2(IndicatorColor, enabled), new CornerRadii(indicatorThickness / 2));
        }
        if (Overflow)
        {
            DrawArrow(context, BackButton, false, stripOffset > 0 && enabled);
            DrawArrow(context, ForwardButton, true, stripOffset < MaxStripOffset - .5f && enabled);
        }
        if (addVisible)
        {
            Rect add = AddRect;
            if (enabled && HoverPoint is { } h && add.Contains(h)) context.FillRectangle(Shrink(add), HoverTabBackground, TabRadii);
            float cx = add.X + add.Width / 2, cy = add.Y + add.Height / 2, s = 6;
            Color c = enabled ? Foreground : Fade(Foreground);
            context.DrawLine(new(cx - s, cy), new(cx + s, cy), c, 1.5f);
            context.DrawLine(new(cx, cy - s), new(cx, cy + s), c, 1.5f);
        }
    }
    private Color Fade2(Color c, bool enabled) => enabled ? c : Fade(c);
    private static Rect Inset(Rect r, Thickness t) => new(r.X + t.Left, r.Y + t.Top, Math.Max(0, r.Width - t.Horizontal), Math.Max(0, r.Height - t.Vertical));
    private static Rect Shrink(Rect r) => new(r.X + 2, r.Y + 3, Math.Max(0, r.Width - 4), Math.Max(0, r.Height - 6));
    private Rect InnerEdge(Rect strip, float t) => placement switch
    {
        TabStripPlacement.Top => new(strip.X, strip.Y + strip.Height - t, strip.Width, t),
        TabStripPlacement.Bottom => new(strip.X, strip.Y, strip.Width, t),
        TabStripPlacement.Left => new(strip.X + strip.Width - t, strip.Y, t, strip.Height),
        _ => new(strip.X, strip.Y, t, strip.Height),
    };
    private void DrawCard(DrawingContext context, Rect tab, Color fill)
    {
        // The selected card covers the content border along the inner edge so the tab and content read as one surface.
        var r = TabRadii;
        (Rect body, CornerRadii radii) = placement switch
        {
            TabStripPlacement.Top => (new Rect(tab.X, tab.Y + 2, tab.Width, tab.Height - 1), new CornerRadii(r.TopLeft, r.TopRight, 0, 0)),
            TabStripPlacement.Bottom => (new Rect(tab.X, tab.Y - 1, tab.Width, tab.Height - 1), new CornerRadii(0, 0, r.BottomRight, r.BottomLeft)),
            TabStripPlacement.Left => (new Rect(tab.X + 2, tab.Y, tab.Width - 1, tab.Height), new CornerRadii(r.TopLeft, 0, 0, r.BottomLeft)),
            _ => (new Rect(tab.X - 1, tab.Y, tab.Width - 1, tab.Height), new CornerRadii(0, r.TopRight, r.BottomRight, 0)),
        };
        ToggleVisuals.Indicator(context, body, radii, ContentBorderColor, fill, 1);
        context.FillRectangle(InnerEdgeOf(body, 2), fill);
    }
    private Rect InnerEdgeOf(Rect r, float t) => placement switch
    {
        TabStripPlacement.Top => new(r.X + 1, r.Y + r.Height - t + 1, r.Width - 2, t),
        TabStripPlacement.Bottom => new(r.X + 1, r.Y - 1, r.Width - 2, t),
        TabStripPlacement.Left => new(r.X + r.Width - t + 1, r.Y + 1, t, r.Height - 2),
        _ => new(r.X - 1, r.Y + 1, t, r.Height - 2),
    };
    private void DrawClose(DrawingContext context, Rect r, bool enabled, bool onPill)
    {
        if (enabled && HoverPoint is { } h && r.Contains(h)) context.FillRectangle(r, CloseButtonHoverBackground, new CornerRadii(r.Width / 2));
        Color c = onPill ? PillForeground : CloseButtonColor;
        if (!enabled) c = Fade(c);
        float s = r.Width * .22f, cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
        context.DrawLine(new(cx - s, cy - s), new(cx + s, cy + s), c, 1.5f);
        context.DrawLine(new(cx + s, cy - s), new(cx - s, cy + s), c, 1.5f);
    }
    private void DrawArrow(DrawingContext context, Rect r, bool forward, bool active)
    {
        Color c = active ? ScrollButtonColor : Fade(ScrollButtonColor);
        float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2, s = 4;
        if (Horizontal)
        {
            float d = forward ? s : -s;
            context.DrawLine(new(cx - d / 2, cy - s), new(cx + d / 2, cy), c, 1.5f);
            context.DrawLine(new(cx + d / 2, cy), new(cx - d / 2, cy + s), c, 1.5f);
        }
        else ComboBox.DrawChevron(context, cx, cy, 8, c, !forward);
    }

    // Input.
    protected override void OnPointerInput(PointerEvent e)
    {
        base.OnPointerInput(e);
        if (!ReferenceEquals(e.Source, this) && e.Kind != PointerEventKind.Wheel) return;
        Point p = e.Position;
        switch (e.Kind)
        {
            case PointerEventKind.Move:
                hover = e.DeviceKind == PointerDeviceKind.Touch ? null : p;
                if (pressPointer == e.PointerId && pressedPart == Part.Tab && CanReorderTabs && pressedTab >= 0)
                {
                    float main = Horizontal ? p.X : p.Y;
                    if (!reordering && Math.Abs(main - pressStart) >= 6) reordering = true;
                    if (reordering) Reorder(main);
                    e.Handled = true;
                }
                break;
            case PointerEventKind.Leave: hover = null; break;
            case PointerEventKind.Down when IsInteractable && e.Button is PointerButton.Primary or PointerButton.Middle:
            {
                var (part, index) = HitPart(p);
                if (part == Part.None) return;
                pressPointer = e.PointerId; pressedPart = part; pressedTab = index; reordering = false; pressStart = Horizontal ? p.X : p.Y;
                if (e.Button == PointerButton.Primary)
                {
                    if (part == Part.Tab && Items[index].IsEnabled) Select(index);
                    else if (part == Part.ScrollBack) TabStripOffset = stripOffset - Math.Max(60, (Horizontal ? TabArea.Width : TabArea.Height) * .6f);
                    else if (part == Part.ScrollForward) TabStripOffset = stripOffset + Math.Max(60, (Horizontal ? TabArea.Width : TabArea.Height) * .6f);
                }
                e.Handled = true;
                break;
            }
            case PointerEventKind.Up when pressPointer == e.PointerId:
            {
                var (part, index) = HitPart(p);
                bool same = part == pressedPart && index == pressedTab && !reordering;
                pressPointer = null; reordering = false;
                e.Handled = true;
                int tab = pressedTab; var pressed = pressedPart;
                pressedTab = -1; pressedPart = Part.None;
                if (!same || !IsInteractable) return;
                if (e.Button == PointerButton.Middle) { if (pressed is Part.Tab or Part.Close && HasClose(tab)) RequestClose(Items[tab]); return; }
                if (pressed == Part.Close) RequestClose(Items[tab]);
                else if (pressed == Part.Add) AddTabButtonClick?.Invoke();
                break;
            }
            case PointerEventKind.Cancel when pressPointer == e.PointerId: pressPointer = null; pressedTab = -1; pressedPart = Part.None; reordering = false; break;
            case PointerEventKind.Wheel when Strip.Contains(p) && Overflow:
            {
                float delta = e.WheelDelta.Y != 0 ? e.WheelDelta.Y : e.WheelDelta.X;
                TabStripOffset = stripOffset - delta * 40; e.Handled = true;
                break;
            }
        }
    }
    /// <summary>Forgets the press in progress, so a subclass can take the drag over (docking tears a tab out this way).</summary>
    internal void CancelPointerPress() { pressPointer = null; pressedTab = -1; pressedPart = Part.None; reordering = false; }
    /// <summary>True while a tab press is reordering tabs.</summary>
    internal bool IsReordering => reordering;
    private void Reorder(float main)
    {
        int from = pressedTab;
        // Swap with a neighbor once the pointer passes that neighbor's center.
        if (from + 1 < Items.Count) { Rect next = TabRect(from + 1); if (main > Main(next) + (Horizontal ? next.Width : next.Height) / 2) Move(from, from + 1); }
        if (pressedTab == from && from > 0) { Rect prev = TabRect(from - 1); if (main < Main(prev) + (Horizontal ? prev.Width : prev.Height) / 2) Move(from, from - 1); }
        void Move(int a, int b)
        {
            var item = Items[a];
            Items.Move(a, b);
            pressedTab = b;
            animating = false;
            TabReordered?.Invoke(item, a, b);
        }
    }

    protected override void OnKeyboardInput(KeyEvent e)
    {
        if (!e.IsDown || !IsInteractable || Items.Count == 0) return;
        bool control = (e.Modifiers & (KeyModifiers.Control | KeyModifiers.Super)) != 0, shift = e.Modifiers.HasFlag(KeyModifiers.Shift);
        // Tab switching shortcuts work from anywhere inside the control, as in browsers and IDEs.
        if (control && e.Key == Key.Tab) { Cycle(shift ? -1 : 1, true); e.Handled = true; return; }
        if (control && e.Key is Key.PageDown or Key.PageUp) { Cycle(e.Key == Key.PageDown ? 1 : -1, true); e.Handled = true; return; }
        if (!ReferenceEquals(e.Source, this)) return;
        switch (e.Key)
        {
            case Key.Right when Horizontal: case Key.Down when !Horizontal: Cycle(1, true); break;
            case Key.Left when Horizontal: case Key.Up when !Horizontal: Cycle(-1, true); break;
            case Key.Home: Cycle(int.MinValue, false); break;
            case Key.End: Cycle(int.MaxValue, false); break;
            case Key.Delete when SelectedItem is { } item && HasClose(selectedIndex): RequestClose(item); break;
            default: return;
        }
        e.Handled = true;
    }
    /// <summary>Moves the selection by <paramref name="step"/> enabled tabs (int.Min/MaxValue jump to the ends).</summary>
    private void Cycle(int step, bool wrap)
    {
        int count = Items.Count;
        if (step == int.MinValue) { for (int i = 0; i < count; i++) if (Items[i].IsEnabled) { Select(i); return; } return; }
        if (step == int.MaxValue) { for (int i = count - 1; i >= 0; i--) if (Items[i].IsEnabled) { Select(i); return; } return; }
        int index = Math.Max(selectedIndex, 0), dir = Math.Sign(step);
        for (int n = 1; n <= count; n++)
        {
            int i = index + dir * n;
            if (wrap) i = ((i % count) + count) % count; else if (i < 0 || i >= count) return;
            if (Items[i].IsEnabled) { Select(i); return; }
        }
    }

    internal override AccessibilityRole DefaultAccessibilityRole => AccessibilityRole.TabList;
    internal override string? DefaultAccessibilityValue => SelectedItem?.Header;
    internal override AccessibilityActions DefaultAccessibilityActions => AccessibilityActions.SetValue;
    protected override bool OnAccessibilityAction(AccessibilityActionRequest request)
    {
        if (request.Action != AccessibilityAction.SetValue || request.Value is null) return false;
        for (int i = 0; i < Items.Count; i++)
            if (Items[i].IsEnabled && string.Equals(Items[i].Header, request.Value, StringComparison.CurrentCultureIgnoreCase)) { Select(i); return true; }
        return false;
    }
}
