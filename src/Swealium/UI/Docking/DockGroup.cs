using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Swealium.Graphics;
using Swealium.Input;
namespace Swealium.UI;

/// <summary>Raised before a dock group's tab menu opens: add, remove or change items, or cancel it.</summary>
public sealed class DockTabMenuOpeningEvent
{
    internal DockTabMenuOpeningEvent(DockGroup group, DockPanel panel, MenuFlyout menu) { Group = group; Panel = panel; Menu = menu; }
    public DockGroup Group { get; }
    public DockPanel Panel { get; }
    public MenuFlyout Menu { get; }
    public bool Cancel { get; set; }
}

/// <summary>Panels of a <see cref="DockGroup"/>. Null and panels already in a group are rejected before insertion.</summary>
public sealed class DockPanelCollection : ObservableCollection<DockPanel>
{
    private readonly DockGroup group;
    internal DockPanelCollection(DockGroup group) => this.group = group;
    private static void Validate(DockPanel panel)
    {
        ArgumentNullException.ThrowIfNull(panel);
        if (panel.group is not null) throw new InvalidOperationException("The panel is already in a dock group. Remove it first, or use DockLayout.Dock to move it.");
    }
    protected override void InsertItem(int index, DockPanel item) { Validate(item); item.group = group; base.InsertItem(index, item); }
    protected override void SetItem(int index, DockPanel item)
    {
        if (ReferenceEquals(this[index], item)) return;
        Validate(item);
        this[index].group = null;
        item.group = group;
        base.SetItem(index, item);
    }
    protected override void RemoveItem(int index) { this[index].group = null; base.RemoveItem(index); }
    protected override void ClearItems() { foreach (var panel in this) panel.group = null; base.ClearItems(); }
}

/// <summary>
/// A tabbed stack of <see cref="DockPanel"/>s: the unit that docking splits and merges. It is a
/// <see cref="TabControl"/>, so every tab style, color and size applies. Beyond that, dragging a tab out of the strip
/// starts a docking drag (handled by the enclosing <see cref="DockLayout"/>), double-clicking a tab floats or re-docks
/// it, right-clicking a tab (or Shift+F10) opens a menu of docking commands, and the selection indicator turns to
/// <see cref="ActiveIndicatorColor"/> while focus is inside the group. Add panels through <see cref="Panels"/>, not Items.
/// </summary>
public class DockGroup : TabControl
{
    private bool syncing;
    private DockPanel? pressedPanel;
    private PointerId? pressPointer;
    private Point pressPoint;
    private bool dragging;

    public DockGroup()
    {
        CanCloseTabs = true;
        CanReorderTabs = true;
        ContentPadding = default;
        TabHeight = 34;
        TabPadding = 12;
        MaxTabWidth = 220;
        Style = new() { FontSize = 13, Foreground = new(84, 92, 108) };
        SelectedStyle = new() { FontSize = 13, FontWeight = 600 };
        StripBackground = new(246, 247, 250);
        ContentBorderColor = Color.Transparent;
        IndicatorThickness = 2;
        Panels = new DockPanelCollection(this);
        Panels.CollectionChanged += PanelsChanged;
        TabReordered += (_, from, to) => { if (!syncing) { syncing = true; try { Panels.Move(from, to); } finally { syncing = false; } } };
        TabCloseRequested += e =>
        {
            // Closing goes through the layout so the panel is remembered and empty groups are removed.
            if (e.Item.Tag is not DockPanel panel) return;
            e.Cancel = true;
            if (DockLayout is { } layout) layout.MainLayout.Close(panel);
            else if (panel.RaiseClosing()) { Panels.Remove(panel); panel.RaiseClosed(); }
        };
    }
    /// <summary>Creates a group showing <paramref name="panels"/>; the first one is selected.</summary>
    public DockGroup(params DockPanel[] panels) : this() { foreach (var panel in panels) Panels.Add(panel); }

    public DockPanelCollection Panels { get; }
    /// <summary>The visible panel, or null when the group is empty.</summary>
    public DockPanel? SelectedPanel
    {
        get => SelectedItem?.Tag as DockPanel;
        set
        {
            if (value is null) { SelectedIndex = -1; return; }
            if (value.group != this) throw new ArgumentException("The panel is not in this group.", nameof(value));
            SelectedItem = value.tab;
        }
    }
    /// <summary>The layout the group belongs to (the nearest DockLayout ancestor), or null.</summary>
    public DockLayout? DockLayout { get { for (var n = Parent; n is not null; n = n.Parent) if (n is DockLayout layout) return layout; return null; } }
    /// <summary>True while keyboard focus is inside the group.</summary>
    public bool IsActive
    {
        get
        {
            Widget n = this; while (n.Parent is not null) n = n.Parent;
            for (var f = n.RootOwner?.FocusedWidget; f is not null; f = f.Parent) if (ReferenceEquals(f, this)) return true;
            return false;
        }
    }
    /// <summary>Indicator color while focus is inside the group. Default RGB(52,89,160).</summary>
    public Color ActiveIndicatorColor { get; set; } = new(52, 89, 160);
    /// <summary>Indicator color while focus is elsewhere. Default RGB(168,176,190).</summary>
    public Color InactiveIndicatorColor { get; set; } = new(168, 176, 190);
    /// <summary>How far a tab must be dragged out of the strip before docking takes over. Default 10.</summary>
    public float DragThreshold { get => dragThreshold; set { CheckBox.ValidateNonNegative(value); dragThreshold = value; } }
    private float dragThreshold = 10;
    /// <summary>Removes the group from its layout when its last panel leaves. False keeps it as an empty drop area (such as a document well). Default true.</summary>
    public bool RemoveWhenEmpty { get; set; } = true;
    /// <summary>What double-clicking a tab does: float (or dock back) the panel, maximize (or restore) the group, or nothing. Default Float.</summary>
    public DockTabDoubleClickAction TabDoubleClickAction { get; set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); field = value; } } = DockTabDoubleClickAction.Float;
    /// <summary>Shows a maximize / restore button at the end of the tab strip. Default true.</summary>
    public bool ShowMaximizeButton { get; set { field = value; InvalidateLayout(); } } = true;
    /// <summary>True while this group is maximized in its layout.</summary>
    public bool IsMaximized => DockLayout is { } layout && layout.MaximizedGroup == this;
    /// <summary>Maximizes the group (selected panel) in the layout's <see cref="UI.DockLayout.MaximizeMode"/>, or in <paramref name="mode"/>.</summary>
    public bool Maximize(DockMaximizeMode? mode = null) => SelectedPanel is { } panel && DockLayout is { } layout && layout.Maximize(panel, mode);
    /// <summary>Restores the group when it is maximized.</summary>
    public bool RestoreMaximized() => IsMaximized && DockLayout!.RestoreMaximized();
    private bool MaximizeAvailable => ShowMaximizeButton && DockLayout is { } layout && layout.MainLayout.CanMaximize && (IsMaximized || SelectedPanel is { CanMaximize: true });
    protected override float TrailingStripLength => MaximizeAvailable ? TabHeight : 0;
    private bool maximizeHover, maximizePressed;
    /// <summary>Right-click, Shift+F10 or the Menu key on a tab opens the docking menu. Default true.</summary>
    public bool IsTabMenuEnabled { get; set; } = true;
    /// <summary>Text drawn in an empty group. Default "Drop panels here".</summary>
    public string EmptyText { get; set { field = value ?? throw new ArgumentNullException(nameof(value)); } } = "Drop panels here";
    public event Action<DockTabMenuOpeningEvent>? TabMenuOpening;
    /// <summary>True while one of this group's tabs is being dragged to dock.</summary>
    public bool IsDraggingTab => dragging;

    /// <summary>Selects <paramref name="panel"/> and focuses the first focusable widget inside it (or the group).</summary>
    public void Activate(DockPanel panel)
    {
        SelectedPanel = panel;
        Widget n = this; while (n.Parent is not null) n = n.Parent;
        if (n.RootOwner is not { } input) return;
        if (input.FocusedWidget is { } focused && IsInside(focused, panel)) return;
        input.Focus(FirstFocusable(panel) ?? this);
    }
    private static bool IsInside(Widget widget, Widget ancestor) { for (Widget? n = widget; n is not null; n = n.Parent) if (ReferenceEquals(n, ancestor)) return true; return false; }
    private static Widget? FirstFocusable(Widget widget)
    {
        if (widget.IsFocusable && widget.IsInteractable) return widget;
        if (widget is Container c) foreach (var child in c.Children) if (FirstFocusable(child) is { } found) return found;
        return null;
    }
    /// <summary>The panel whose tab is at <paramref name="local"/> (group coordinates), or null.</summary>
    public DockPanel? PanelAt(Point local)
    {
        foreach (var panel in Panels) if (GetTabBounds(panel.tab).Contains(local)) return panel;
        return null;
    }

    private void PanelsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (syncing) return;
        syncing = true;
        try
        {
            var selected = SelectedPanel;
            switch (e.Action)
            {
                case NotifyCollectionChangedAction.Add:
                    for (int i = 0; i < e.NewItems!.Count; i++) Items.Insert(e.NewStartingIndex + i, ((DockPanel)e.NewItems[i]!).tab);
                    break;
                case NotifyCollectionChangedAction.Remove:
                    for (int i = 0; i < e.OldItems!.Count; i++) Items.RemoveAt(e.OldStartingIndex);
                    break;
                case NotifyCollectionChangedAction.Move:
                    Items.Move(e.OldStartingIndex, e.NewStartingIndex);
                    break;
                default:
                    Items.Clear();
                    foreach (var panel in Panels) Items.Add(panel.tab);
                    break;
            }
            if (selected is not null && selected.group == this) SelectedItem = selected.tab;
        }
        finally { syncing = false; }
        if (Panels.Count == 0 && RemoveWhenEmpty) DockLayout?.RemoveEmptyGroup(this);
    }

    public override void Draw(DrawingContext context)
    {
        IndicatorColor = IsActive ? ActiveIndicatorColor : InactiveIndicatorColor;
        base.Draw(context);
        if (MaximizeAvailable) DrawMaximizeButton(context);
        if (Panels.Count == 0 && EmptyText.Length > 0)
        {
            var style = new TextStyle { FontSize = 13, Foreground = new(140, 148, 160) };
            context.DrawText(EmptyText, new(0, 0, ActualWidth, ActualHeight), style, new TextOptions { Wrapping = TextWrapping.None, Alignment = TextAlignment.Center, VerticalAlignment = TextVerticalAlignment.Center });
        }
    }

    protected override void OnPointerInput(PointerEvent e)
    {
        if (dragging && pressPointer == e.PointerId)
        {
            // Pointer capture keeps the drag here even when the pointer leaves the group or the window.
            var layout = DockLayout;
            if (e.Kind == PointerEventKind.Move) layout?.UpdateTabDrag(ToWindow(e.Position));
            else if (e.Kind == PointerEventKind.Up) { EndDrag(); layout?.CompleteTabDrag(); }
            else if (e.Kind == PointerEventKind.Cancel) { EndDrag(); layout?.CancelTabDrag(); }
            e.Handled = true;
            return;
        }
        if (ReferenceEquals(e.Source, this) && MaximizeAvailable)
        {
            // The maximize / restore button at the end of the strip.
            bool over = TrailingStripBounds.Contains(e.Position);
            if (e.Kind is PointerEventKind.Move or PointerEventKind.Enter or PointerEventKind.Leave) maximizeHover = over && e.Kind != PointerEventKind.Leave;
            if (e.Kind == PointerEventKind.Down && e.Button == PointerButton.Primary && over) { maximizePressed = true; e.Handled = true; return; }
            if (e.Kind == PointerEventKind.Up && maximizePressed)
            {
                maximizePressed = false; e.Handled = true;
                if (over && SelectedPanel is { } selected) DockLayout?.ToggleMaximize(selected);
                return;
            }
            if (e.Kind == PointerEventKind.Cancel) maximizePressed = false;
        }
        if (ReferenceEquals(e.Source, this))
        {
            if (e.Kind == PointerEventKind.Down && e.Button == PointerButton.Primary && PanelAt(e.Position) is { } panel)
            {
                if (e.ClickCount == 2 && TabDoubleClickAction != DockTabDoubleClickAction.None && DockLayout is { } layout)
                {
                    CancelPointerPress();
                    e.Handled = true;
                    if (TabDoubleClickAction == DockTabDoubleClickAction.Maximize) layout.ToggleMaximize(panel);
                    else if (panel.IsFloating) layout.MainLayout.DockBack(panel);
                    else if (panel.CanFloat) layout.MainLayout.Float(panel);
                    return;
                }
                pressedPanel = panel; pressPointer = e.PointerId; pressPoint = e.Position;
            }
            else if (e.Kind == PointerEventKind.Move && pressPointer == e.PointerId && pressedPanel is { } candidate)
            {
                Rect strip = TabStripBounds;
                Rect zone = new(strip.X - dragThreshold, strip.Y - dragThreshold, strip.Width + dragThreshold * 2, strip.Height + dragThreshold * 2);
                if (!zone.Contains(e.Position) && candidate.CanMove && DockLayout is { IsMaximized: false } layout && layout.BeginTabDrag(candidate, this, ToWindow(e.Position)))
                {
                    CancelPointerPress();
                    dragging = true;
                    e.Handled = true;
                    return;
                }
            }
            else if (e.Kind is PointerEventKind.Up or PointerEventKind.Cancel && pressPointer == e.PointerId) { pressedPanel = null; pressPointer = null; }
            if (e.Kind == PointerEventKind.Up && e.Button == PointerButton.Secondary && IsTabMenuEnabled && PanelAt(e.Position) is { } menuPanel)
            {
                e.Handled = ShowTabMenu(menuPanel, e.Position);
                return;
            }
        }
        base.OnPointerInput(e);
    }
    private void EndDrag() { dragging = false; pressedPanel = null; pressPointer = null; }
    /// <summary>Ends a tab drag without docking (Escape does this too).</summary>
    public void CancelTabDrag()
    {
        if (!dragging) return;
        EndDrag();
        DockLayout?.CancelTabDrag();
    }

    protected override void OnKeyboardInput(KeyEvent e)
    {
        if (e.IsDown && e.Key == Key.Escape && dragging) { CancelTabDrag(); e.Handled = true; return; }
        // Maximize / full-screen shortcuts, and Escape to restore. Keys bubble here from the panel content.
        if (e.IsDown && DockLayout is { } owner && owner.HandleMaximizeKey(this, e)) { e.Handled = true; return; }
        // Ctrl+F4 closes the current panel, as in tabbed editors.
        if (e.IsDown && !e.IsRepeat && e.Key == Key.F4 && e.Modifiers == KeyModifiers.Control && SelectedPanel is { CanClose: true } current)
        {
            if (DockLayout is { } layout) layout.MainLayout.Close(current);
            e.Handled = true;
            return;
        }
        if (e.IsDown && IsTabMenuEnabled && SelectedPanel is { } panel &&
            (e.Key == Key.ContextMenu || (e.Key == Key.F10 && e.Modifiers.HasFlag(KeyModifiers.Shift))))
        {
            Rect tab = GetTabBounds(panel.tab);
            e.Handled = ShowTabMenu(panel, new(tab.X + 8, tab.Y + tab.Height));
            return;
        }
        base.OnKeyboardInput(e);
    }

    /// <summary>Glyph color of the maximize / restore button. Default RGB(90,96,110).</summary>
    public Color MaximizeButtonColor { get; set; } = new(90, 96, 110);
    /// <summary>Background of the maximize / restore button under the pointer. Default RGB(226,230,237).</summary>
    public Color MaximizeButtonHoverBackground { get; set; } = new(226, 230, 237);
    private void DrawMaximizeButton(DrawingContext context)
    {
        Rect b = TrailingStripBounds;
        if (b.Width <= 0 || b.Height <= 0) return;
        float s = Math.Min(b.Width, b.Height);
        Rect cell = new(b.X + (b.Width - s) / 2, b.Y + (b.Height - s) / 2, s, s);
        if (maximizeHover || maximizePressed) context.FillRectangle(Inset(cell, 5), MaximizeButtonHoverBackground, 4);
        float g = 9, x = MathF.Round(cell.X + (s - g) / 2) + .5f, y = MathF.Round(cell.Y + (s - g) / 2) + .5f;
        if (IsMaximized)
        {
            // Restore: two overlapping squares.
            context.StrokeRectangle(new(x + 2, y, g - 2, g - 2), MaximizeButtonColor, 1);
            context.FillRectangle(new(x - .5f, y + 1.5f, g - 1, g - 1), StripBackground);
            context.StrokeRectangle(new(x, y + 2, g - 2, g - 2), MaximizeButtonColor, 1);
        }
        else context.StrokeRectangle(new(x, y, g, g), MaximizeButtonColor, 1);
    }
    private static Rect Inset(Rect r, float by) => new(r.X + by, r.Y + by, Math.Max(0, r.Width - 2 * by), Math.Max(0, r.Height - 2 * by));

    /// <summary>Opens the docking menu for <paramref name="panel"/> at <paramref name="local"/>. Override <see cref="BuildTabMenu"/> to change it.</summary>
    public bool ShowTabMenu(DockPanel panel, Point local)
    {
        ArgumentNullException.ThrowIfNull(panel);
        var menu = new MenuFlyout();
        BuildTabMenu(menu, panel);
        var e = new DockTabMenuOpeningEvent(this, panel, menu);
        TabMenuOpening?.Invoke(e);
        if (e.Cancel || menu.Items.Count == 0) return false;
        return menu.ShowAt(this, local);
    }
    /// <summary>Fills the tab menu: Float or Dock, Split, Maximize or Restore, Full Screen, Close, Close Others and Close All.</summary>
    protected virtual void BuildTabMenu(MenuFlyout menu, DockPanel panel)
    {
        var layout = DockLayout?.MainLayout;
        if (layout is null) return;
        if (panel.IsFloating) menu.Items.Add(new MenuItem("&Dock", () => layout.DockBack(panel)));
        else if (panel.CanFloat && layout.CanFloat) menu.Items.Add(new MenuItem("&Float", () => layout.Float(panel)));
        if (Panels.Count > 1 && panel.CanMove)
        {
            var split = new MenuItem("&Split");
            split.Items.Add(new MenuItem("&Right", () => panel.DockLayout?.Dock(panel, DockPosition.Right, this)));
            split.Items.Add(new MenuItem("&Down", () => panel.DockLayout?.Dock(panel, DockPosition.Bottom, this)));
            split.Items.Add(new MenuItem("&Left", () => panel.DockLayout?.Dock(panel, DockPosition.Left, this)));
            split.Items.Add(new MenuItem("&Up", () => panel.DockLayout?.Dock(panel, DockPosition.Top, this)));
            menu.Items.Add(split);
        }
        if (DockLayout is { } own && layout.CanMaximize && (IsMaximized || panel.CanMaximize))
        {
            if (menu.Items.Count > 0) menu.Items.AddSeparator();
            bool full = IsMaximized && own.CurrentMaximizeMode == DockMaximizeMode.FullScreen;
            menu.Items.Add(new MenuItem(IsMaximized && !full ? "&Restore" : "Ma&ximize", () => own.ToggleMaximize(panel, IsMaximized && !full ? null : layout.MaximizeMode)) { Shortcut = layout.MaximizeGesture });
            menu.Items.Add(new MenuItem(full ? "Exit F&ull Screen" : "F&ull Screen", () => own.ToggleMaximize(panel, DockMaximizeMode.FullScreen)) { Shortcut = layout.FullScreenGesture });
        }
        if (menu.Items.Count > 0) menu.Items.AddSeparator();
        menu.Items.Add(new MenuItem("&Close", () => layout.Close(panel)) { IsEnabled = panel.CanClose });
        menu.Items.Add(new MenuItem("Close &Others", () => { foreach (var other in Panels.Where(p => p != panel && p.CanClose).ToList()) layout.Close(other); }) { IsEnabled = Panels.Any(p => p != panel && p.CanClose) });
        menu.Items.Add(new MenuItem("Close &All", () => { foreach (var other in Panels.Where(p => p.CanClose).ToList()) layout.Close(other); }) { IsEnabled = Panels.Any(p => p.CanClose) });
    }
}
