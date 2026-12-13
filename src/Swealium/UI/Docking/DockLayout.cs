using Swealium.Graphics;
namespace Swealium.UI;

/// <summary>How a <see cref="DockLayout"/> picks a drop position while a panel is dragged.</summary>
public enum DockDropMode
{
    /// <summary>Only the guide buttons: a five-way compass on the group under the pointer and four buttons at the layout's edges.</summary>
    Guides,
    /// <summary>Only zones: the edge of a group nearest the pointer, or its middle to add a tab.</summary>
    Zones,
    /// <summary>The guide buttons where the pointer is on one, and zones everywhere else. Default.</summary>
    GuidesAndZones,
}

/// <summary>Raised before a panel's tab drag starts. Set <see cref="Cancel"/> to leave the panel where it is.</summary>
public sealed class DockDragStartingEvent
{
    internal DockDragStartingEvent(DockPanel panel) => Panel = panel;
    public DockPanel Panel { get; }
    public bool Cancel { get; set; }
}

/// <summary>
/// Where a dragged panel would land: in <see cref="Group"/> as a tab (Center, at <see cref="TabIndex"/>, or at the end
/// when it is −1), beside Group, or at the layout's edge when <see cref="IsEdge"/> is true (Group is then null).
/// <see cref="Preview"/> is the highlighted area in window coordinates.
/// </summary>
public readonly record struct DockDropTarget(DockLayout Layout, DockGroup? Group, DockPosition Position, int TabIndex, Rect Preview, bool IsEdge);

/// <summary>
/// The root of a docking composition. Its <see cref="Root"/> is a tree of <see cref="DockSplit"/>s and
/// <see cref="DockGroup"/>s, and the groups hold <see cref="DockPanel"/>s as tabs. The layout does the work between the
/// pieces: dragging a tab out of its strip shows drop guides and a preview, and dropping docks the panel into a group,
/// beside one, or at an edge; dropping outside, or dragging out of the window, floats it in a window of its own,
/// whose title bar drags it back onto a layout. It also closes and re-shows panels (remembering where they were),
/// tracks the active panel, and saves and restores the whole arrangement as JSON.
/// </summary>
public partial class DockLayout : Container
{
    private Widget? root;
    internal DockLayout? owner;
    private SwealiumWindow? window;
    private TitleBar? floatingBar;
    internal bool closingWindow;
    private readonly List<DockLayout> floating = [];
    private readonly List<DockPanel> closed = [];
    private DockPanel? activePanel;
    private DockDropMode dropMode = DockDropMode.GuidesAndZones;
    private float guideSize = 34, guideSpacing = 4, edgeGuideMargin = 14, zoneFraction = .3f, minimumDockSize = 60;

    public DockLayout()
    {
        Layout = LayoutMode.Overlay;
        HorizontalContentAlignment = Alignment.Stretch;
        VerticalContentAlignment = Alignment.Stretch;
        WidthSizing = SizingMode.Fill;
        HeightSizing = SizingMode.Fill;
        Background = new(236, 239, 244);
    }
    public DockLayout(Widget root) : this() => Root = root;

    /// <summary>
    /// The top of the layout tree: a <see cref="DockGroup"/>, a <see cref="DockSplit"/>, or null when empty. The layout
    /// replaces it as panels are docked and closed.
    /// </summary>
    public Widget? Root
    {
        get => root;
        set
        {
            if (value is not null and not DockGroup and not DockSplit) throw new ArgumentException("The root must be a DockGroup or a DockSplit.", nameof(value));
            if (ReferenceEquals(root, value)) return;
            EnsureRestored();
            SetRoot(value);
            RaiseLayoutChanged();
        }
    }
    private void SetRoot(Widget? value)
    {
        if (root is not null && ReferenceEquals(root.Parent, this)) Children.Remove(root);
        root = value;
        if (value is not null) Children.Add(value);
    }

    /// <summary>The main layout: this one, or the layout that owns this floating window's layout.</summary>
    public DockLayout MainLayout => owner ?? this;
    /// <summary>True for the layout inside a floating window.</summary>
    public bool IsFloating => owner is not null;
    /// <summary>The floating window this layout fills, or null.</summary>
    public SwealiumWindow? FloatingWindow => window;
    /// <summary>The layouts of the main layout's open floating windows.</summary>
    public IReadOnlyList<DockLayout> FloatingLayouts => MainLayout.floating;
    /// <summary>Every group in this layout, in tree order.</summary>
    public IEnumerable<DockGroup> Groups => Walk(root).OfType<DockGroup>();
    /// <summary>Every panel docked in this layout (not its floating windows).</summary>
    public IReadOnlyList<DockPanel> Panels => Groups.SelectMany(g => g.Panels).ToList();
    /// <summary>Every open panel: the main layout's and its floating windows'.</summary>
    public IReadOnlyList<DockPanel> AllPanels => Family.SelectMany(l => l.Panels).ToList();
    /// <summary>Panels closed with <see cref="DockPanel.KeepWhenClosed"/>, ready for <see cref="Show"/>.</summary>
    public IReadOnlyList<DockPanel> ClosedPanels => MainLayout.closed;
    /// <summary>The panel holding keyboard focus, or the last one that did.</summary>
    public DockPanel? ActivePanel => MainLayout.activePanel;
    /// <summary>Finds an open or closed panel by <see cref="DockPanel.Id"/>.</summary>
    public DockPanel? FindPanel(string id) => AllPanels.Concat(ClosedPanels).FirstOrDefault(p => p.Id == id);
    private IEnumerable<DockLayout> Family { get { var main = MainLayout; yield return main; foreach (var f in main.floating) yield return f; } }
    private static IEnumerable<Widget> Walk(Widget? node)
    {
        if (node is null) yield break;
        // A maximized group counts as being where its placeholder is.
        yield return node is DockMaximizedPlaceholder stand ? stand.Group : node;
        if (node is DockSplit split)
            foreach (var pane in split.Panes)
                if (pane.Content is { } child) foreach (var n in Walk(child)) yield return n;
    }

    // Behavior and look.
    /// <summary>How drop positions are picked. Default GuidesAndZones.</summary>
    public DockDropMode DropMode { get => dropMode; set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); dropMode = value; } }
    /// <summary>Lets panels float in their own windows. Always off on Android and iOS. Default true.</summary>
    public bool CanFloat { get => field && !SwealiumApplication.IsMobile; set; } = true;
    /// <summary>Floats a dragged tab as soon as it leaves the window, and keeps the new window under the pointer. Default true.</summary>
    public bool TearOffOnLeave { get; set; } = true;
    /// <summary>Size of a guide button. Default 34.</summary>
    public float GuideSize { get => guideSize; set { CheckBox.ValidatePositive(value); guideSize = value; } }
    public float GuideSpacing { get => guideSpacing; set { CheckBox.ValidateNonNegative(value); guideSpacing = value; } }
    /// <summary>Distance of the edge guides from the layout's edges. Default 14.</summary>
    public float EdgeGuideMargin { get => edgeGuideMargin; set { CheckBox.ValidateNonNegative(value); edgeGuideMargin = value; } }
    /// <summary>Share of a group's width or height, from each edge, that counts as that edge's zone. Default 0.3.</summary>
    public float ZoneFraction { get => zoneFraction; set { if (!float.IsFinite(value) || value <= 0 || value > .5f) throw new ArgumentOutOfRangeException(nameof(value)); zoneFraction = value; } }
    /// <summary>The smallest size a docking operation gives a new pane. Default 60.</summary>
    public float MinimumDockSize { get => minimumDockSize; set { CheckBox.ValidatePositive(value); minimumDockSize = value; } }
    public Color GuideBackground { get; set; } = new(255, 255, 255, 235);
    public Color GuideHotBackground { get; set; } = new(214, 226, 248);
    public Color GuideBorderColor { get; set; } = new(150, 162, 182);
    public Color GuideGlyphColor { get; set; } = new(52, 89, 160);
    public Color PreviewColor { get; set; } = new(52, 89, 160, 56);
    public Color PreviewBorderColor { get; set; } = new(52, 89, 160, 210);
    /// <summary>Draws the dragged panel's title next to the pointer. Default true.</summary>
    public bool ShowDragGhost { get; set; } = true;
    public Color GhostBackground { get; set; } = new(30, 36, 48, 225);
    public TextStyle GhostTextStyle { get; set { ArgumentNullException.ThrowIfNull(value); value.Validate(); field = value; } } = new() { FontSize = 12, Foreground = Color.White };
    /// <summary>Text drawn while the layout is empty. Default "Drag panels here".</summary>
    public string EmptyText { get; set { field = value ?? throw new ArgumentNullException(nameof(value)); } } = "Drag panels here";
    public Color FloatingWindowBackground { get; set; } = new(246, 247, 250);

    // Events (raised on the main layout).
    /// <summary>Raised after any change to the arrangement: docking, floating, closing, showing or restoring.</summary>
    public event Action? LayoutChanged;
    public event Action<DockPanel>? PanelDocked;
    public event Action<DockPanel>? PanelFloated;
    public event Action<DockPanel>? PanelClosed;
    public event Action<DockPanel?>? ActivePanelChanged;
    public event Action<DockDragStartingEvent>? DragStarting;
    /// <summary>Raised for every group the layout creates, to style it without subclassing.</summary>
    public event Action<DockGroup>? GroupCreated;
    /// <summary>Raised when a floating window opens.</summary>
    public event Action<SwealiumWindow>? FloatingWindowOpened;
    private void RaiseLayoutChanged() => MainLayout.LayoutChanged?.Invoke();

    /// <summary>Creates the group for a newly docked or floated panel. Override for a custom group class or look.</summary>
    protected virtual DockGroup CreateGroup() => new();
    /// <summary>Creates a split when docking beside a group needs one.</summary>
    protected virtual DockSplit CreateSplit(Orientation orientation) => new() { Orientation = orientation };
    private DockGroup NewGroup() { var main = MainLayout; var group = main.CreateGroup(); main.GroupCreated?.Invoke(group); return group; }
    private DockSplit NewSplit(Orientation orientation) => MainLayout.CreateSplit(orientation);

    // Operations.
    /// <summary>
    /// Docks <paramref name="panel"/>, moving it from wherever it is. Center adds it as a tab of
    /// <paramref name="relativeTo"/> (or of the active group, else the group holding Center panels, else the largest); the other positions put it in a new group beside
    /// <paramref name="relativeTo"/>, or at the layout's edge when that is null. <paramref name="size"/> is the new
    /// group's width or height; null takes half of the neighbor beside a group, or the panel's DefaultSize at an edge.
    /// </summary>
    public void Dock(DockPanel panel, DockPosition position = DockPosition.Center, DockGroup? relativeTo = null, float? size = null)
        => DockAt(panel, position, relativeTo, size, -1);

    internal void DockAt(DockPanel panel, DockPosition position, DockGroup? relativeTo, float? size, int index)
    {
        ArgumentNullException.ThrowIfNull(panel);
        if (!Enum.IsDefined(position)) throw new ArgumentOutOfRangeException(nameof(position));
        if (relativeTo is not null && relativeTo.DockLayout != this) throw new ArgumentException("The group is not in this layout.", nameof(relativeTo));
        if (size is { } s && (!float.IsFinite(s) || s <= 0)) throw new ArgumentOutOfRangeException(nameof(size));
        var from = panel.group;
        if (from is not null && from == relativeTo)
        {
            if (position == DockPosition.Center)
            {
                int current = from.Panels.IndexOf(panel);
                if (index >= 0 && index != current) from.Panels.Move(current, Math.Clamp(index > current ? index - 1 : index, 0, from.Panels.Count - 1));
                from.SelectedPanel = panel;
                return;
            }
            if (from.Panels.Count == 1) return; // a group cannot be split beside itself
        }
        Detach(panel);
        MainLayout.closed.Remove(panel);
        if (position == DockPosition.Center)
        {
            var target = relativeTo ?? DefaultGroup();
            if (target is null) { target = NewGroup(); InsertNode(target, DockPosition.Right, null, null, false); }
            target.Panels.Insert(index < 0 || index > target.Panels.Count ? target.Panels.Count : index, panel);
            target.SelectedPanel = panel;
        }
        else
        {
            var group = NewGroup();
            group.Panels.Add(panel);
            InsertNode(group, position, relativeTo, relativeTo is null ? size ?? panel.DefaultSize : size, relativeTo is null);
        }
        MainLayout.PanelDocked?.Invoke(panel);
        RaiseLayoutChanged();
    }
    private DockGroup? DefaultGroup()
    {
        // The active group, else the one holding documents (Center panels), else the largest.
        if (MainLayout.activePanel?.group is { } active && active.DockLayout == this) return active;
        return Groups.OrderByDescending(g => g.Panels.Count(p => p.DefaultPosition == DockPosition.Center))
            .ThenByDescending(g => !g.RemoveWhenEmpty).ThenByDescending(g => g.ActualWidth * g.ActualHeight).FirstOrDefault();
    }

    /// <summary>Closes a panel (raising its Closing, which can cancel). Kept panels go to <see cref="ClosedPanels"/>.</summary>
    public bool Close(DockPanel panel)
    {
        ArgumentNullException.ThrowIfNull(panel);
        if (panel.group is null || !panel.RaiseClosing()) return false;
        var main = MainLayout;
        var group = panel.group;
        var input = panel.DockLayout?.HostInput;
        bool hadFocus = input?.FocusedWidget is { } focused && (IsWithin(focused, panel) || ReferenceEquals(focused, group));
        Detach(panel);
        // Focus moves to the tab that took the closed one's place, as in a tabbed editor.
        if (hadFocus && group is { Parent: not null, SelectedPanel: { } next }) group.Activate(next);
        if (panel.KeepWhenClosed && !main.closed.Contains(panel)) main.closed.Add(panel);
        if (main.activePanel == panel) { main.activePanel = null; main.ActivePanelChanged?.Invoke(null); }
        panel.RaiseClosed();
        main.PanelClosed?.Invoke(panel);
        RaiseLayoutChanged();
        return true;
    }
    /// <summary>
    /// Opens a closed (or never docked) panel where it was last docked, or at its <see cref="DockPanel.DefaultPosition"/>,
    /// and activates it. An open panel is just activated.
    /// </summary>
    public void Show(DockPanel panel)
    {
        ArgumentNullException.ThrowIfNull(panel);
        var main = MainLayout;
        // Showing a panel hidden behind a maximized group restores that group.
        if (panel.group?.DockLayout is { maximized: { } shown } holder && shown != panel.group) holder.EnsureRestored();
        if (panel.group is null)
        {
            main.closed.Remove(panel);
            if (!main.TryDockHome(panel)) main.Dock(panel, panel.DefaultPosition, null, panel.DefaultPosition == DockPosition.Center ? null : panel.DefaultSize);
        }
        panel.Activate();
    }
    // Puts a panel back where it was docked: into its old group, or, when that group went away with it, into a new
    // group beside the old neighbor with the old size.
    private bool TryDockHome(DockPanel panel)
    {
        if (panel.home is not null && panel.home.TryGetTarget(out var home) && home.DockLayout is { IsFloating: false } homeLayout && homeLayout.MainLayout == this)
        {
            homeLayout.DockAt(panel, DockPosition.Center, home, null, Math.Min(panel.homeIndex, home.Panels.Count));
            return true;
        }
        if (panel.homeAnchor is not null && panel.homeAnchor.TryGetTarget(out var anchor) && Walk(root).Contains(anchor))
        {
            Detach(panel);
            closed.Remove(panel);
            var group = NewGroup();
            group.Panels.Add(panel);
            InsertNode(group, panel.homeSide, anchor, panel.homeSize > 0 ? panel.homeSize : null, panel.homeFixed);
            PanelDocked?.Invoke(panel);
            RaiseLayoutChanged();
            return true;
        }
        return false;
    }
    /// <summary>Docks a floating panel back where it was before it floated, or at its default position.</summary>
    public void DockBack(DockPanel panel)
    {
        ArgumentNullException.ThrowIfNull(panel);
        var main = MainLayout;
        if (!main.TryDockHome(panel))
        {
            var position = panel.DefaultPosition;
            main.Dock(panel, position, null, position == DockPosition.Center ? null : panel.DefaultSize);
        }
        panel.Activate();
    }

    // Removes a panel from its group, remembering where it was. Empty groups (and floating windows) go away.
    private static void Detach(DockPanel panel)
    {
        if (panel.group is not { } group) return;
        int index = group.Panels.IndexOf(panel);
        if (group.DockLayout is { IsFloating: false } layout)
        {
            panel.home = new(group); panel.homeIndex = index;
            // A panel alone in its group takes the group with it, so also remember the neighbor and the size.
            if (group.Panels.Count == 1 && layout.FindPane(group) is var (split, pane))
            {
                int i = split.Panes.IndexOf(pane);
                bool horizontal = split.Orientation == Orientation.Horizontal;
                var neighbor = split.Panes[i > 0 ? i - 1 : Math.Min(i + 1, split.Panes.Count - 1)].Content;
                if (neighbor is not null && !ReferenceEquals(neighbor, group))
                {
                    panel.homeAnchor = new(neighbor);
                    panel.homeSide = i > 0 ? (horizontal ? DockPosition.Right : DockPosition.Bottom) : (horizontal ? DockPosition.Left : DockPosition.Top);
                    panel.homeSize = split.GetSizes()[i];
                    panel.homeFixed = pane.Length.Unit == GridUnit.Fixed;
                }
            }
            else panel.homeAnchor = null;
        }
        group.Panels.Remove(panel);
    }
    private static bool IsWithin(Widget widget, Widget ancestor) { for (Widget? n = widget; n is not null; n = n.Parent) if (ReferenceEquals(n, ancestor)) return true; return false; }
    internal void RemoveEmptyGroup(DockGroup group)
    {
        if (maximized == group) EnsureRestored();
        RemoveNode(group);
        if (IsFloating && root is null) CloseFloatingWindow();
        RaiseLayoutChanged();
    }

    // Tree editing.
    private (DockSplit Split, SplitterPane Pane)? FindPane(Widget node)
    {
        foreach (var split in Walk(root).OfType<DockSplit>())
            foreach (var pane in split.Panes)
                if (ReferenceEquals(pane.Content, node)) return (split, pane);
        return null;
    }
    private void ReplaceNode(Widget old, Widget replacement)
    {
        if (old is DockGroup && ReferenceEquals(old, maximized)) EnsureRestored();
        if (ReferenceEquals(old, root)) { SetRoot(replacement); return; }
        if (FindPane(old) is { } found) found.Pane.Content = replacement;
    }
    private void RemoveNode(Widget node)
    {
        EnsureRestored();
        if (ReferenceEquals(node, root)) { SetRoot(null); return; }
        if (FindPane(node) is not var (split, pane)) return;
        pane.Content = null;
        split.Panes.Remove(pane);
        if (split.Panes.Count == 1)
        {
            // A split with one child is pointless: the child takes the split's place.
            var only = split.Panes[0].Content;
            split.Panes[0].Content = null;
            split.Panes.Clear();
            if (only is not null) ReplaceNode(split, only); else RemoveNode(split);
        }
        else if (split.Panes.Count == 0) RemoveNode(split);
    }
    /// <summary>Puts a node beside <paramref name="anchor"/> (null: at the layout's edge).</summary>
    internal void InsertNode(Widget node, DockPosition side, Widget? anchor, float? size, bool fixedSize)
    {
        EnsureRestored();
        if (side == DockPosition.Center) side = DockPosition.Right;
        var orientation = side is DockPosition.Left or DockPosition.Right ? Orientation.Horizontal : Orientation.Vertical;
        bool before = side is DockPosition.Left or DockPosition.Top;
        bool edge = anchor is null;
        anchor ??= root;
        if (anchor is null) { SetRoot(node); return; }
        DockSplit? split = null; int at = 0, donor = 0;
        if (edge && root is DockSplit rootSplit && rootSplit.Orientation == orientation && rootSplit.Panes.Count > 0)
        {
            split = rootSplit; at = before ? 0 : rootSplit.Panes.Count; donor = before ? 0 : rootSplit.Panes.Count - 1;
        }
        else if (!edge && FindPane(anchor) is var (parent, pane) && parent.Orientation == orientation)
        {
            int i = parent.Panes.IndexOf(pane);
            split = parent; at = before ? i : i + 1; donor = i;
        }
        var newPane = new SplitterPane(node);
        if (split is not null)
        {
            var sizes = split.GetSizes().ToList();
            // A fixed-size tool window takes its space from the flexible (Fraction) panes, not from the tool window
            // beside it; splitting a group in half takes it from that group.
            if (fixedSize && sizes.Sum() > 0)
            {
                var host = split;
                donor = Enumerable.Range(0, sizes.Count).OrderByDescending(k => host.Panes[k].Length.Unit != GridUnit.Fixed).ThenByDescending(k => sizes[k]).First();
            }
            split.Panes.Insert(at, newPane);
            if (sizes.Sum() <= 0) { if (fixedSize && size is { } s) newPane.Length = GridLength.Fixed(s); return; }
            float want = Share(size, sizes[donor]);
            sizes[donor] -= want;
            sizes.Insert(at, want);
            if (at <= donor) donor++;
            ApplySizes(split, sizes, at, fixedSize);
            return;
        }
        // Wrap the anchor in a new split of the right orientation.
        float total = orientation == Orientation.Horizontal ? anchor.ActualWidth : anchor.ActualHeight;
        var wrapper = NewSplit(orientation);
        ReplaceNode(anchor, wrapper);
        var anchorPane = new SplitterPane(anchor);
        wrapper.Panes.Add(before ? newPane : anchorPane);
        wrapper.Panes.Add(before ? anchorPane : newPane);
        if (total <= 0) { if (fixedSize && size is { } s) newPane.Length = GridLength.Fixed(s); return; }
        float share = Share(size, total);
        var list = before ? new List<float> { share, total - share } : [total - share, share];
        ApplySizes(wrapper, list, before ? 0 : 1, fixedSize);
    }
    private float Share(float? size, float available)
    {
        float max = Math.Max(minimumDockSize, available - minimumDockSize);
        return Math.Clamp(size ?? available / 2, Math.Min(minimumDockSize, max), max);
    }
    // Fraction panes get weights matching their sizes, so a window resize scales them proportionally;
    // edge-docked panes are Fixed, so tool windows keep their width.
    private static void ApplySizes(DockSplit split, List<float> sizes, int newIndex, bool fixedSize)
    {
        for (int k = 0; k < split.Panes.Count; k++)
        {
            var pane = split.Panes[k];
            bool isFixed = k == newIndex ? fixedSize : pane.Length.Unit == GridUnit.Fixed;
            pane.Length = isFixed ? GridLength.Fixed(Math.Max(0, sizes[k])) : GridLength.Fraction(Math.Max(1, sizes[k]));
        }
        split.SetSizes(sizes.Select(v => Math.Max(0, v)).ToArray());
    }

    // Layout and drawing.
    /// <summary>
    /// The layout fills the space it is given, so it asks for only a small minimum: its splits report their last
    /// arranged size, and asking for that would crowd out siblings (a status bar below it) after a resize.
    /// </summary>
    protected override Size MeasureContent(Size available)
    {
        base.MeasureContent(available);
        return new(Math.Min(available.Width, 120), Math.Min(available.Height, 80));
    }
    internal SwealiumWindow? HostWindow { get { Widget n = this; while (n.Parent is not null) n = n.Parent; return n.RootOwner?.Window; } }
    internal Input.InputManager? HostInput { get { Widget n = this; while (n.Parent is not null) n = n.Parent; return n.RootOwner; } }
    public override void Draw(DrawingContext context)
    {
        base.Draw(context);
        TrackActivePanel();
        if (floatingBar is not null) floatingBar.Title = Groups.FirstOrDefault()?.SelectedPanel?.Title ?? "";
        if (root is null && EmptyText.Length > 0)
            context.DrawText(EmptyText, new(0, 0, ActualWidth, ActualHeight), new TextStyle { FontSize = 13, Foreground = new(140, 148, 160) },
                new TextOptions { Wrapping = TextWrapping.None, Alignment = TextAlignment.Center, VerticalAlignment = TextVerticalAlignment.Center });
    }
    private void TrackActivePanel()
    {
        var main = MainLayout;
        for (var f = HostInput?.FocusedWidget; f is not null; f = f.Parent)
        {
            // Focus inside a panel, or on a group's tab strip (a clicked tab), makes that panel active.
            var panel = f as DockPanel ?? (f as DockGroup)?.SelectedPanel;
            if (panel is not null && panel.DockLayout?.MainLayout == main)
            {
                if (main.activePanel != panel) { main.activePanel = panel; main.ActivePanelChanged?.Invoke(panel); }
                return;
            }
        }
    }
}
