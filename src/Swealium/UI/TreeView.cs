using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics;
using Swealium.Accessibility;
using Swealium.Graphics;
using Swealium.Input;
namespace Swealium.UI;

/// <summary>
/// One item of a <see cref="TreeView"/>. Nodes form the tree through <see cref="Children"/>; a node belongs to at most one
/// parent and one tree. Set <see cref="HasUnrealizedChildren"/> to show an expander before the children exist, and add
/// them in <see cref="TreeView.Expanding"/> (lazy loading).
/// </summary>
public class TreeViewNode
{
    private bool expanded, unrealized, enabled = true;
    internal TreeView? owner;

    public TreeViewNode(object? content = null)
    {
        this.content = content;
        Children = new TreeViewNodeCollection(this, null);
    }
    /// <summary>The value shown for the node. <see cref="TreeView.NodeText"/> turns it into text (default ToString()).</summary>
    public object? Content { get => content; set { content = value; owner?.Changed(); } }
    private object? content;
    /// <summary>Any value you want to keep with the node.</summary>
    public object? Tag { get; set; }
    /// <summary>Child nodes. Adding a node that already has a parent, or an ancestor of this node, throws.</summary>
    public TreeViewNodeCollection Children { get; }
    public TreeViewNode? Parent { get; internal set; }
    internal bool isRoot;
    internal bool IsAttached => Parent is not null || isRoot;
    /// <summary>The tree the node is shown in, or null.</summary>
    public TreeView? TreeView => owner;
    /// <summary>0 for root nodes.</summary>
    public int Depth { get { int d = 0; for (var p = Parent; p is not null; p = p.Parent) d++; return d; } }
    /// <summary>Show the expander even without children, so they can be loaded in <see cref="TreeView.Expanding"/>.</summary>
    public bool HasUnrealizedChildren { get => unrealized; set { unrealized = value; owner?.Changed(); } }
    public bool HasChildren => Children.Count > 0 || unrealized;
    /// <summary>Disabled nodes are drawn faded and cannot be selected or invoked; they can still be expanded.</summary>
    public bool IsEnabled { get => enabled; set { enabled = value; owner?.Changed(); } }
    /// <summary>Whether the children are shown. Expanding raises <see cref="TreeView.Expanding"/> first; collapsing raises <see cref="TreeView.Collapsed"/>.</summary>
    public bool IsExpanded
    {
        get => expanded;
        set
        {
            if (expanded == value) return;
            if (value) owner?.RaiseExpanding(this);
            expanded = value;
            owner?.Changed();
            if (!value) owner?.RaiseCollapsed(this);
        }
    }
    /// <summary>True when every ancestor is expanded.</summary>
    public bool IsVisibleInTree { get { for (var p = Parent; p is not null; p = p.Parent) if (!p.expanded) return false; return owner is not null; } }
    /// <summary>Expands this node and every ancestor.</summary>
    public void ExpandToRoot() { for (var p = Parent; p is not null; p = p.Parent) p.IsExpanded = true; }
    /// <summary>This node and all descendants, depth first.</summary>
    public IEnumerable<TreeViewNode> DescendantsAndSelf()
    {
        yield return this;
        foreach (var child in Children) foreach (var n in child.DescendantsAndSelf()) yield return n;
    }

    internal void SetOwner(TreeView? tree)
    {
        owner = tree;
        foreach (var child in Children) child.SetOwner(tree);
    }
    public override string ToString() => Content?.ToString() ?? "";
}

/// <summary>
/// The <see cref="TreeViewNode.Children"/> or <see cref="TreeView.RootNodes"/> of a tree. Nodes are checked before they are
/// inserted: null, a node that already has a parent (or is a root), and a node that would contain itself are rejected.
/// </summary>
public sealed class TreeViewNodeCollection : ObservableCollection<TreeViewNode>
{
    private readonly TreeViewNode? parent;
    private readonly TreeView? tree;
    internal TreeViewNodeCollection(TreeViewNode? parent, TreeView? tree) { this.parent = parent; this.tree = tree; }
    private TreeView? Owner => parent is not null ? parent.owner : tree;
    private void Validate(TreeViewNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (node.IsAttached) throw new InvalidOperationException("The node already belongs to another parent or tree. Remove it first.");
        for (var p = parent; p is not null; p = p.Parent) if (ReferenceEquals(p, node)) throw new InvalidOperationException("A node cannot contain itself.");
    }
    private void Attach(TreeViewNode node) { node.Parent = parent; node.isRoot = parent is null; node.SetOwner(Owner); }
    private static void Detach(TreeViewNode node) { node.Parent = null; node.isRoot = false; node.SetOwner(null); }
    protected override void InsertItem(int index, TreeViewNode item) { Validate(item); Attach(item); base.InsertItem(index, item); Owner?.Changed(); }
    protected override void SetItem(int index, TreeViewNode item)
    {
        var old = this[index];
        if (ReferenceEquals(old, item)) return;
        Validate(item);
        Detach(old); Attach(item);
        base.SetItem(index, item);
        Owner?.Changed();
    }
    protected override void RemoveItem(int index) { var old = this[index]; var owner = Owner; Detach(old); base.RemoveItem(index); owner?.Changed(); }
    protected override void ClearItems() { var owner = Owner; foreach (var n in this) Detach(n); base.ClearItems(); owner?.Changed(); }
}

public enum TreeViewSelectionMode { None, Single, Multiple }

/// <summary>How a <see cref="TreeView"/> row is being drawn.</summary>
[Flags]
public enum TreeViewNodeState { None = 0, Hovered = 1, Selected = 2, Focused = 4, Disabled = 8, Expanded = 16 }

/// <summary>
/// Hierarchical navigation: expandable nodes with indentation, chevrons and optional guide lines. Only visible rows are
/// drawn, so large trees stay fast; children can be loaded lazily. Keyboard: Up/Down move, Right expands or enters the
/// first child, Left collapses or goes to the parent, Home/End/Page Up/Page Down jump, Enter invokes and toggles,
/// typing jumps to a matching row. Multiple selection uses Ctrl and Shift like a file explorer.
/// </summary>
public class TreeView : Widget
{
    private readonly List<TreeViewNode> rows = [];
    private bool rowsValid;
    private readonly List<TreeViewNode> selected = [];
    private TreeViewNode? focusedNode, anchorNode;
    private TreeViewSelectionMode selectionMode = TreeViewSelectionMode.Single;
    private TextStyle style = new() { FontSize = 15 };
    private Func<TreeViewNode, string> nodeText = n => n.Content?.ToString() ?? "";
    private float rowHeight = 30, indent = 20, chevronSize = 8, disabledOpacity = .45f;
    private float scroll;
    private PointerId? gesturePointer;
    private float gestureStartY, gestureStartScroll;
    private readonly ScrollBarController bars = new(ScrollDirection.Vertical);
    private bool gestureScrolling;
    private Point? hover;
    private string typeAhead = "";
    private long typeAheadTime, lastClickTime;
    private TreeViewNode? lastClickNode;

    public TreeView()
    {
        IsFocusable = true;
        Padding = new Thickness(4);
        Radii = new CornerRadii(6);
        FocusStroke = new(2, new Color(60, 110, 220));
        RootNodes = new TreeViewNodeCollection(null, this);
    }

    // Content.
    /// <summary>Top-level nodes.</summary>
    public TreeViewNodeCollection RootNodes { get; }
    /// <summary>Text drawn for a node and used by type-ahead and accessibility. Default: Content?.ToString().</summary>
    public Func<TreeViewNode, string> NodeText { get => nodeText; set { nodeText = value ?? throw new ArgumentNullException(nameof(value)); InvalidateLayout(); } }
    /// <summary>Visible rows in display order (expanded nodes' children included).</summary>
    public IReadOnlyList<TreeViewNode> VisibleNodes { get { EnsureRows(); return rows.AsReadOnly(); } }

    // Selection.
    public TreeViewSelectionMode SelectionMode
    {
        get => selectionMode;
        set
        {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            selectionMode = value;
            if (value == TreeViewSelectionMode.None && selected.Count > 0) { selected.Clear(); RaiseSelection(); }
            else if (value == TreeViewSelectionMode.Single && selected.Count > 1) { selected.RemoveRange(1, selected.Count - 1); RaiseSelection(); }
        }
    }
    /// <summary>The selected node (the most recently selected one in Multiple mode), or null. Assigning selects only that node and reveals it.</summary>
    public TreeViewNode? SelectedNode
    {
        get => selected.Count > 0 ? selected[^1] : null;
        set
        {
            if (value is not null && !ReferenceEquals(value.owner, this)) throw new ArgumentException("The node is not in this tree.", nameof(value));
            if (value is null) { if (selected.Count > 0) { selected.Clear(); RaiseSelection(); } return; }
            if (selectionMode == TreeViewSelectionMode.None) return;
            SelectOnly(value);
            focusedNode = anchorNode = value;
            ScrollIntoView(value);
        }
    }
    public IReadOnlyList<TreeViewNode> SelectedNodes => selected.AsReadOnly();
    public event Action? SelectionChanged;
    protected virtual void OnSelectionChanged() { }
    /// <summary>The keyboard focus row, or null.</summary>
    public TreeViewNode? FocusedNode { get => focusedNode; set { if (value is not null && !ReferenceEquals(value.owner, this)) throw new ArgumentException("The node is not in this tree.", nameof(value)); focusedNode = value; if (value is not null) ScrollIntoView(value); } }

    // Events.
    /// <summary>Raised before a node expands; add children here to load them lazily.</summary>
    public event Action<TreeViewNode>? Expanding;
    public event Action<TreeViewNode>? Collapsed;
    /// <summary>Raised when a row is clicked, tapped or activated with Enter.</summary>
    public event Action<TreeViewNode>? ItemInvoked;
    /// <summary>Toggle a node's expansion when its row is clicked (not just its chevron). Default false: double-click or the chevron toggles.</summary>
    public bool ExpandOnItemClick { get; set; }

    // Appearance.
    public TextStyle Style { get => style; set { ArgumentNullException.ThrowIfNull(value); value.Validate(); style = value; InvalidateLayout(); } }
    public Color Foreground { get => Style.Foreground; set => Style = Style with { Foreground = value }; }
    public float FontSize { get => Style.FontSize; set { CheckBox.ValidatePositive(value); Style = Style with { FontSize = value }; } }
    public float RowHeight { get => rowHeight; set { CheckBox.ValidatePositive(value); rowHeight = value; InvalidateLayout(); } }
    /// <summary>Horizontal offset per level. Default 20.</summary>
    public float Indent { get => indent; set { CheckBox.ValidateNonNegative(value); indent = value; } }
    public float ChevronSize { get => chevronSize; set { CheckBox.ValidatePositive(value); chevronSize = value; } }
    /// <summary>Draw guide lines connecting children to their parent. Default false.</summary>
    public bool ShowLines { get; set; }
    public Color LineColor { get; set; } = new(200, 205, 214);
    public Color Background { get; set; } = Color.White;
    public Color ItemHoverBackground { get; set; } = new(236, 240, 248);
    public Color SelectedBackground { get; set; } = new(222, 231, 248);
    /// <summary>Selection color while the tree does not have focus. Null uses SelectedBackground.</summary>
    public Color? InactiveSelectedBackground { get; set; } = new(232, 235, 241);
    public Color? SelectedForeground { get; set; }
    /// <summary>Accent bar at the start of selected rows. Transparent hides it.</summary>
    public Color SelectionIndicatorColor { get; set; } = new(52, 89, 160);
    public Color FocusedRowBorderColor { get; set; } = new(60, 110, 220, 150);
    public Color ChevronColor { get; set; } = new(90, 96, 110);
    /// <summary>The built-in scrollbar's style, the same type <see cref="ScrollContainer"/> uses.</summary>
    public ScrollBarStyle VerticalScrollBarStyle { get => bars.VerticalStyle; set => bars.VerticalStyle = value; }
    /// <summary>Auto (default) shows the scrollbar only when the rows overflow; Always or Hidden.</summary>
    public ScrollBarVisibility VerticalScrollBarVisibility { get => bars.VerticalVisibility; set => bars.VerticalVisibility = value; }
    /// <summary>Draw the scrollbar over the rows instead of reserving a gutter. Default false.</summary>
    public bool OverlayScrollBars { get => bars.Overlay; set => bars.Overlay = value; }
    /// <summary>Current scrollbar geometry and state in local coordinates.</summary>
    public ScrollBarInfo VerticalScrollBar { get { _ = Viewport; return bars.Info(ScrollAxis.Vertical); } }
    /// <summary>Override to draw the scrollbar yourself; the built-in geometry and input are kept.</summary>
    protected virtual void DrawScrollBar(DrawingContext context, ScrollBarInfo bar) => ScrollBarController.DrawDefault(context, bar, bars.StyleOf(bar.Axis));
    public float DisabledOpacity { get => disabledOpacity; set { if (!float.IsFinite(value) || value < 0 || value > 1) throw new ArgumentOutOfRangeException(nameof(value)); disabledOpacity = value; } }
    /// <summary>Vertical scroll offset in units.</summary>
    public float ScrollOffset { get => scroll; set { if (!float.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value)); scroll = Math.Clamp(value, 0, MaxScroll); } }

    /// <summary>
    /// Draws one row's content (after the chevron) inside <paramref name="bounds"/>. Override for icons, badges or two lines;
    /// call the base method to keep the default text.
    /// </summary>
    protected virtual void DrawNode(DrawingContext context, TreeViewNode node, Rect bounds, TreeViewNodeState state)
    {
        Color fg = state.HasFlag(TreeViewNodeState.Selected) && SelectedForeground is { } s ? s : style.Foreground;
        if (state.HasFlag(TreeViewNodeState.Disabled)) fg = Fade(fg);
        context.DrawText(nodeText(node), bounds, style with { Foreground = fg }, ToggleVisuals.CaptionOptions);
    }

    // Public operations.
    public void ExpandAll() { foreach (var root in RootNodes.ToArray()) foreach (var n in root.DescendantsAndSelf().ToArray()) if (n.HasChildren) n.IsExpanded = true; }
    public void CollapseAll() { foreach (var root in RootNodes.ToArray()) foreach (var n in root.DescendantsAndSelf().ToArray()) n.IsExpanded = false; }
    /// <summary>Expands the node's ancestors and scrolls its row into view.</summary>
    public void ScrollIntoView(TreeViewNode node)
    {
        if (!ReferenceEquals(node.owner, this)) return;
        node.ExpandToRoot();
        EnsureRows();
        int index = rows.IndexOf(node);
        if (index < 0) return;
        float viewport = Viewport.Height > 0 ? Viewport.Height : rowHeight * 8;
        float top = index * rowHeight;
        if (top < scroll) scroll = top;
        else if (top + rowHeight > scroll + viewport) scroll = top + rowHeight - viewport;
        scroll = Math.Clamp(scroll, 0, Math.Max(0, rows.Count * rowHeight - viewport));
    }

    // Internals.
    private Color Fade(Color c) => c with { A = (byte)Math.Round(c.A * disabledOpacity) };
    internal void Changed() { rowsValid = false; PruneSelection(); }
    internal void RaiseExpanding(TreeViewNode node) => Expanding?.Invoke(node);
    internal void RaiseCollapsed(TreeViewNode node)
    {
        // Focus and selection inside a collapsed branch move to the collapsed node.
        if (focusedNode is not null && IsDescendant(focusedNode, node)) focusedNode = node;
        Collapsed?.Invoke(node);
    }
    private static bool IsDescendant(TreeViewNode node, TreeViewNode ancestor) { for (var p = node.Parent; p is not null; p = p.Parent) if (ReferenceEquals(p, ancestor)) return true; return false; }
    private void PruneSelection()
    {
        int before = selected.Count;
        selected.RemoveAll(n => !ReferenceEquals(n.owner, this));
        if (focusedNode is not null && !ReferenceEquals(focusedNode.owner, this)) focusedNode = null;
        if (anchorNode is not null && !ReferenceEquals(anchorNode.owner, this)) anchorNode = null;
        if (selected.Count != before) RaiseSelection();
    }
    private void EnsureRows()
    {
        if (rowsValid) return;
        rows.Clear();
        foreach (var root in RootNodes) Add(root);
        rowsValid = true;
        void Add(TreeViewNode n) { rows.Add(n); if (n.IsExpanded) foreach (var c in n.Children) Add(c); }
    }
    private Rect Viewport
    {
        get
        {
            EnsureRows();
            Rect v = bars.Layout(ContentBounds, new(ContentBounds.Width, rows.Count * rowHeight));
            bars.Offset = new(0, scroll);
            return v;
        }
    }
    private float ContentHeight { get { EnsureRows(); return rows.Count * rowHeight; } }
    private float MaxScroll => Math.Max(0, ContentHeight - Viewport.Height);
    private int IndexAt(Point p)
    {
        Rect v = Viewport;
        if (!v.Contains(p)) return -1;
        int i = (int)Math.Floor((p.Y - v.Y + scroll) / rowHeight);
        EnsureRows();
        return i >= 0 && i < rows.Count ? i : -1;
    }
    private const float Inset = 6; // room for the selection indicator
    private Rect ChevronArea(TreeViewNode node, Rect row) { float x = row.X + Inset + node.Depth * indent; return new(x, row.Y, Math.Max(chevronSize + 12, 20), row.Height); }
    private void SelectOnly(TreeViewNode node)
    {
        if (selected.Count == 1 && ReferenceEquals(selected[0], node)) return;
        selected.Clear(); selected.Add(node); RaiseSelection();
    }
    private void RaiseSelection() { OnSelectionChanged(); SelectionChanged?.Invoke(); }

    protected override Size MeasureContent(Size available)
    {
        EnsureRows();
        float width = 0;
        foreach (var n in rows.Take(500)) width = Math.Max(width, Inset + n.Depth * indent + 24 + TextMetrics.Measure(nodeText(n) is { Length: > 0 } t ? t : " ", style).Width);
        float height = Math.Min(Math.Max(rowHeight, rows.Count * rowHeight), rowHeight * 10);
        return new(Math.Max(160, width + 8) + bars.Gutters(new(float.PositiveInfinity, height), new(width, rows.Count * rowHeight)).Width, height);
    }

    public override void Draw(DrawingContext context)
    {
        EnsureRows();
        scroll = Math.Clamp(scroll, 0, MaxScroll);
        bool enabled = IsInteractable;
        context.FillRectangle(new(0, 0, ActualWidth, ActualHeight), enabled ? Background : Fade(Background), Radii);
        Rect v = Viewport;
        if (v.Width <= 0 || v.Height <= 0) return;
        var clip = context.PushClip(v);
        int first = Math.Max(0, (int)(scroll / rowHeight)), last = Math.Min(rows.Count - 1, (int)((scroll + v.Height) / rowHeight));
        for (int i = first; i <= last; i++)
        {
            var node = rows[i];
            Rect row = new(v.X, v.Y + i * rowHeight - scroll, v.Width, rowHeight);
            bool isSelected = selected.Contains(node), isHovered = hover is { } h && row.Contains(h) && node.IsEnabled && enabled, isFocused = ReferenceEquals(node, focusedNode) && IsFocused;
            Color? back = isSelected ? (IsFocused || InactiveSelectedBackground is null ? SelectedBackground : InactiveSelectedBackground) : isHovered ? ItemHoverBackground : (Color?)null;
            if (back is { } b) context.FillRectangle(row, b, new CornerRadii(4));
            if (isSelected && SelectionIndicatorColor.A > 0)
            {
                float bar = Math.Min(16, rowHeight - 12);
                context.FillRectangle(new(row.X + 1, row.Y + (row.Height - bar) / 2, 3, bar), SelectionIndicatorColor, new CornerRadii(1.5f));
            }
            if (isFocused) context.StrokeRectangle(new(row.X + .5f, row.Y + .5f, row.Width - 1, row.Height - 1), FocusedRowBorderColor, new CornerRadii(4), 1);
            int depth = node.Depth;
            if (ShowLines) DrawGuides(context, node, row, depth);
            Rect chevron = ChevronArea(node, row);
            if (node.HasChildren)
            {
                float cx = chevron.X + chevron.Width / 2 - 2, cy = row.Y + row.Height / 2, s = chevronSize / 2;
                Color c = enabled ? ChevronColor : Fade(ChevronColor);
                if (node.IsExpanded) ComboBox.DrawChevron(context, cx, cy, chevronSize, c, false);
                else { context.DrawLine(new(cx - s / 2, cy - s), new(cx + s / 2, cy), c, 1.5f); context.DrawLine(new(cx + s / 2, cy), new(cx - s / 2, cy + s), c, 1.5f); }
            }
            var state = TreeViewNodeState.None;
            if (isSelected) state |= TreeViewNodeState.Selected;
            if (isHovered) state |= TreeViewNodeState.Hovered;
            if (isFocused) state |= TreeViewNodeState.Focused;
            if (!node.IsEnabled || !enabled) state |= TreeViewNodeState.Disabled;
            if (node.IsExpanded) state |= TreeViewNodeState.Expanded;
            float textX = chevron.X + chevron.Width;
            DrawNode(context, node, new(textX, row.Y, Math.Max(0, row.X + row.Width - textX - 8), row.Height), state);
        }
        clip.Dispose();
        _ = Viewport;
        bars.Draw(context, DrawScrollBar);
    }
    private void DrawGuides(DrawingContext context, TreeViewNode node, Rect row, int depth)
    {
        // A vertical line for every ancestor level that has more siblings below, plus an elbow into this row.
        float half = row.Height / 2;
        var chain = new List<TreeViewNode>();
        for (var n = node; n is not null; n = n.Parent) chain.Add(n);
        for (int level = 1; level <= depth; level++)
        {
            var atLevel = chain[depth - level]; // ancestor (or node) at this depth
            float x = row.X + Inset + (level - 1) * indent + Math.Max(chevronSize + 12, 20) / 2 - 2;
            bool isNodeLevel = level == depth;
            var siblings = atLevel.Parent?.Children;
            bool hasMoreBelow = siblings is not null && siblings.IndexOf(atLevel) < siblings.Count - 1;
            if (isNodeLevel)
            {
                context.FillRectangle(new(x, row.Y, 1, hasMoreBelow ? row.Height : half), LineColor);
                context.FillRectangle(new(x, row.Y + half, indent * .6f, 1), LineColor);
            }
            else if (hasMoreBelow) context.FillRectangle(new(x, row.Y, 1, row.Height), LineColor);
        }
    }

    // Input.
    private void Toggle(TreeViewNode node) { if (node.HasChildren) node.IsExpanded = !node.IsExpanded; }
    private void Invoke(TreeViewNode node) { if (node.IsEnabled) ItemInvoked?.Invoke(node); }
    private void ClickSelect(TreeViewNode node, KeyModifiers modifiers)
    {
        focusedNode = node;
        if (!node.IsEnabled || selectionMode == TreeViewSelectionMode.None) return;
        bool control = (modifiers & (KeyModifiers.Control | KeyModifiers.Super)) != 0, shift = modifiers.HasFlag(KeyModifiers.Shift);
        if (selectionMode == TreeViewSelectionMode.Multiple && shift && anchorNode is not null) { SelectRange(anchorNode, node, control); return; }
        if (selectionMode == TreeViewSelectionMode.Multiple && control)
        {
            if (!selected.Remove(node)) selected.Add(node);
            anchorNode = node; RaiseSelection(); return;
        }
        anchorNode = node;
        SelectOnly(node);
    }
    private void SelectRange(TreeViewNode from, TreeViewNode to, bool keep)
    {
        EnsureRows();
        int a = rows.IndexOf(from), b = rows.IndexOf(to);
        if (a < 0 || b < 0) { SelectOnly(to); return; }
        if (!keep) selected.Clear();
        for (int i = Math.Min(a, b); i <= Math.Max(a, b); i++) if (rows[i].IsEnabled && !selected.Contains(rows[i])) selected.Add(rows[i]);
        // Keep the clicked node last so SelectedNode reports it.
        selected.Remove(to); if (to.IsEnabled) selected.Add(to);
        RaiseSelection();
    }

    protected override void OnPointerInput(PointerEvent e)
    {
        base.OnPointerInput(e);
        _ = Viewport;
        if (gesturePointer != e.PointerId && (e.Kind != PointerEventKind.Down || IsInteractable) && bars.HandlePointer(e)) { scroll = bars.Offset.Y; e.Handled = true; return; }
        switch (e.Kind)
        {
            case PointerEventKind.Move:
                if (gesturePointer == e.PointerId)
                {
                    float dy = e.Position.Y - gestureStartY;
                    if (!gestureScrolling && Math.Abs(dy) >= 6 && MaxScroll > 0 && e.DeviceKind != PointerDeviceKind.Mouse) gestureScrolling = true;
                    if (gestureScrolling) { scroll = Math.Clamp(gestureStartScroll - dy, 0, MaxScroll); e.Handled = true; return; }
                }
                hover = e.DeviceKind == PointerDeviceKind.Touch ? null : e.Position;
                break;
            case PointerEventKind.Leave: hover = null; break;
            case PointerEventKind.Down when e.Button == PointerButton.Primary && IsInteractable:
                gesturePointer = e.PointerId; gestureStartY = e.Position.Y; gestureStartScroll = scroll; gestureScrolling = false;
                e.Handled = true;
                break;
            case PointerEventKind.Up when gesturePointer == e.PointerId:
            {
                bool scrolled = gestureScrolling;
                gesturePointer = null; gestureScrolling = false; e.Handled = true;
                if (scrolled || !IsInteractable) return;
                int index = IndexAt(e.Position);
                if (index < 0) return;
                var node = rows[index];
                Rect row = new(Viewport.X, Viewport.Y + index * rowHeight - scroll, Viewport.Width, rowHeight);
                if (node.HasChildren && ChevronArea(node, row).Contains(e.Position)) { focusedNode = node; Toggle(node); return; }
                bool doubleClick = IsDoubleClick(e, node);
                ClickSelect(node, e.Modifiers);
                if (doubleClick) Toggle(node);
                else { if (ExpandOnItemClick) Toggle(node); Invoke(node); }
                break;
            }
            case PointerEventKind.Cancel when gesturePointer == e.PointerId: gesturePointer = null; gestureScrolling = false; break;
            case PointerEventKind.Wheel when MaxScroll > 0:
                scroll = Math.Clamp(scroll - e.WheelDelta.Y * rowHeight * 3, 0, MaxScroll); e.Handled = true; break;
        }
    }
    private bool IsDoubleClick(PointerEvent e, TreeViewNode node)
    {
        long now = Stopwatch.GetTimestamp();
        bool result = e.ClickCount >= 2 || (e.ClickCount == 0 && ReferenceEquals(lastClickNode, node) && lastClickTime != 0 && Stopwatch.GetElapsedTime(lastClickTime, now).TotalMilliseconds <= 500);
        lastClickNode = result ? null : node; lastClickTime = result ? 0 : now;
        return result;
    }

    protected override void OnKeyboardInput(KeyEvent e)
    {
        if (!e.IsDown || !IsInteractable) return;
        EnsureRows();
        if (rows.Count == 0) return;
        int current = focusedNode is null ? -1 : rows.IndexOf(focusedNode);
        bool shift = e.Modifiers.HasFlag(KeyModifiers.Shift), control = (e.Modifiers & (KeyModifiers.Control | KeyModifiers.Super)) != 0;
        int page = Math.Max(1, (int)(Viewport.Height / rowHeight) - 1);
        switch (e.Key)
        {
            case Key.Down: Move(current < 0 ? 0 : current + 1); break;
            case Key.Up: Move(current < 0 ? 0 : current - 1); break;
            case Key.Home: Move(0); break;
            case Key.End: Move(rows.Count - 1); break;
            case Key.PageDown: Move(Math.Max(current, 0) + page); break;
            case Key.PageUp: Move(Math.Max(current, 0) - page); break;
            case Key.Right when current >= 0:
                if (focusedNode!.HasChildren && !focusedNode.IsExpanded) focusedNode.IsExpanded = true;
                else if (focusedNode.IsExpanded && focusedNode.Children.Count > 0) Move(current + 1);
                break;
            case Key.Left when current >= 0:
                if (focusedNode!.IsExpanded) focusedNode.IsExpanded = false;
                else if (focusedNode.Parent is { } parent) Move(rows.IndexOf(parent));
                break;
            case Key.Enter when current >= 0: Toggle(focusedNode!); Invoke(focusedNode!); break;
            case Key.Space when current >= 0:
                if (selectionMode == TreeViewSelectionMode.Multiple && control) { if (focusedNode!.IsEnabled && !selected.Remove(focusedNode)) selected.Add(focusedNode); RaiseSelection(); }
                else ClickSelect(focusedNode!, KeyModifiers.None);
                break;
            case Key.A when control && selectionMode == TreeViewSelectionMode.Multiple:
                selected.Clear(); selected.AddRange(rows.Where(r => r.IsEnabled)); RaiseSelection(); break;
            default:
                if (!TypeAhead(e, current)) return;
                break;
        }
        e.Handled = true;

        void Move(int index)
        {
            index = Math.Clamp(index, 0, rows.Count - 1);
            var node = rows[index];
            focusedNode = node;
            ScrollIntoView(node);
            // Ctrl moves focus only; Shift extends; otherwise selection follows focus, as in file explorers.
            if (selectionMode == TreeViewSelectionMode.Multiple && control && !shift) return;
            if (selectionMode == TreeViewSelectionMode.Multiple && shift && anchorNode is not null) { SelectRange(anchorNode, node, false); return; }
            if (node.IsEnabled && selectionMode != TreeViewSelectionMode.None) { anchorNode = node; SelectOnly(node); }
        }
    }
    private bool TypeAhead(KeyEvent e, int current)
    {
        char? ch = e.Key switch { >= Key.A and <= Key.Z => (char)('a' + (e.Key - Key.A)), >= Key.D1 and <= Key.D9 => (char)('1' + (e.Key - Key.D1)), Key.D0 => '0', _ => null };
        if (ch is null || (e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Super)) != 0) return false;
        long now = Environment.TickCount64;
        typeAhead = now - typeAheadTime > 1000 ? ch.Value.ToString() : typeAhead + ch.Value;
        typeAheadTime = now;
        bool cycling = typeAhead.Length > 1 && typeAhead.All(c => c == typeAhead[0]);
        string prefix = cycling ? typeAhead[..1] : typeAhead;
        int start = typeAhead.Length == 1 || cycling ? current + 1 : Math.Max(current, 0);
        for (int n = 0; n < rows.Count; n++)
        {
            int i = ((start + n) % rows.Count + rows.Count) % rows.Count;
            if (nodeText(rows[i]).StartsWith(prefix, StringComparison.CurrentCultureIgnoreCase))
            {
                focusedNode = rows[i]; ScrollIntoView(rows[i]);
                if (rows[i].IsEnabled && selectionMode != TreeViewSelectionMode.None) { anchorNode = rows[i]; SelectOnly(rows[i]); }
                break;
            }
        }
        return true;
    }

    internal override AccessibilityRole DefaultAccessibilityRole => AccessibilityRole.Tree;
    internal override string? DefaultAccessibilityValue => (focusedNode ?? SelectedNode) is { } n ? nodeText(n) : null;
    internal override AccessibilityActions DefaultAccessibilityActions => AccessibilityActions.SetValue | AccessibilityActions.Invoke;
    protected override bool OnAccessibilityAction(AccessibilityActionRequest request)
    {
        switch (request.Action)
        {
            case AccessibilityAction.SetValue when request.Value is not null:
                // Selects the first node (searching collapsed branches too) whose text matches, revealing it.
                var match = RootNodes.SelectMany(r => r.DescendantsAndSelf()).FirstOrDefault(n => n.IsEnabled && string.Equals(nodeText(n), request.Value, StringComparison.CurrentCultureIgnoreCase));
                if (match is null || selectionMode == TreeViewSelectionMode.None) return false;
                SelectedNode = match; return true;
            case AccessibilityAction.Invoke when (focusedNode ?? SelectedNode) is { } node:
                Toggle(node); Invoke(node); return true;
            default: return false;
        }
    }
}
