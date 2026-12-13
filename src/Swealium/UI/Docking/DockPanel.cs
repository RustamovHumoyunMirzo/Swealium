using Swealium.Accessibility;
namespace Swealium.UI;

/// <summary>Where a panel docks: into a group as a tab (Center), or beside a group or the layout's edge.</summary>
public enum DockPosition { Center, Left, Top, Right, Bottom }

/// <summary>Raised before a <see cref="DockPanel"/> closes. Set <see cref="Cancel"/> to keep it open.</summary>
public sealed class DockPanelClosingEvent
{
    internal DockPanelClosingEvent(DockPanel panel) => Panel = panel;
    public DockPanel Panel { get; }
    public bool Cancel { get; set; }
}

/// <summary>
/// One dockable piece of content: a tool window or document. Add your widgets to it like any
/// <see cref="Container"/>; by default one content widget fills it (Layout is Overlay). A panel lives in a <see cref="DockGroup"/>, shown as a tab, inside a <see cref="DockLayout"/>;
/// users can drag its tab to another group, beside a group, to the layout's edge, or out into a floating window.
/// <see cref="Id"/> identifies it when a layout is saved and restored.
/// </summary>
public class DockPanel : Container
{
    private string title;
    private string? iconText, id;
    private bool canClose = true;
    private float defaultSize = 280;
    internal readonly TabItem tab;
    internal DockGroup? group;
    // Where the panel was last docked, so DockLayout.Show can put it back.
    internal WeakReference<DockGroup>? home;
    internal int homeIndex;
    internal WeakReference<Widget>? homeAnchor;
    internal DockPosition homeSide;
    internal float homeSize;
    internal bool homeFixed;

    public DockPanel(string title, Widget? content = null)
    {
        this.title = title ?? throw new ArgumentNullException(nameof(title));
        tab = new TabItem(title, this) { Tag = this };
        Background = Graphics.Color.White;
        // One content widget fills the panel; set Layout for anything else.
        Layout = LayoutMode.Overlay;
        HorizontalContentAlignment = Alignment.Stretch;
        VerticalContentAlignment = Alignment.Stretch;
        if (content is not null) Children.Add(content);
    }
    public DockPanel() : this("Panel") { }

    /// <summary>The tab caption, and the floating window's title while the panel is selected there.</summary>
    public string Title { get => title; set { title = value ?? throw new ArgumentNullException(nameof(value)); UpdateTab(); } }
    /// <summary>A short text icon (an emoji or symbol) before the title on the tab.</summary>
    public string? IconText { get => iconText; set { iconText = value; UpdateTab(); } }
    /// <summary>A stable name for saving and restoring layouts. Defaults to <see cref="Title"/>.</summary>
    public string Id { get => id ?? title; set => id = string.IsNullOrEmpty(value) ? throw new ArgumentException("An Id cannot be empty.", nameof(value)) : value; }
    /// <summary>Shows a close button on the tab and allows <see cref="Close"/> from the user. Default true.</summary>
    public bool CanClose { get => canClose; set { canClose = value; UpdateTab(); } }
    /// <summary>Lets the user drag the tab to dock it elsewhere. Default true.</summary>
    public bool CanMove { get; set; } = true;
    /// <summary>Lets the panel float in its own window (dragged out, double-clicked or from the tab menu). Default true.</summary>
    public bool CanFloat { get; set; } = true;
    /// <summary>Lets the panel's group be maximized while the panel is selected. Default true.</summary>
    public bool CanMaximize { get; set; } = true;
    /// <summary>True while the panel is the selected panel of a maximized group.</summary>
    public bool IsMaximized => group is { IsMaximized: true } g && g.SelectedPanel == this;
    /// <summary>Maximizes the panel's group with this panel selected. See <see cref="UI.DockLayout.Maximize(DockPanel, DockMaximizeMode?)"/>.</summary>
    public bool Maximize(DockMaximizeMode? mode = null) => DockLayout?.Maximize(this, mode) ?? false;
    /// <summary>
    /// Keeps the panel (and its state) in <see cref="DockLayout.ClosedPanels"/> when closed, so
    /// <see cref="DockLayout.Show"/> can bring it back. False forgets it. Default true.
    /// </summary>
    public bool KeepWhenClosed { get; set; } = true;
    /// <summary>Where <see cref="DockLayout.Show"/> docks the panel when it has never been docked. Default Right.</summary>
    public DockPosition DefaultPosition { get; set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); field = value; } } = DockPosition.Right;
    /// <summary>Width or height used when the panel docks to a layout edge. Default 280.</summary>
    public float DefaultSize { get => defaultSize; set { CheckBox.ValidatePositive(value); defaultSize = value; } }

    /// <summary>The group showing the panel, or null while closed.</summary>
    public DockGroup? Group => group;
    /// <summary>The layout the panel is in (a floating window's layout while floating), or null while closed.</summary>
    public DockLayout? DockLayout => group?.DockLayout;
    public bool IsOpen => group is not null;
    public bool IsFloating => DockLayout?.IsFloating ?? false;
    /// <summary>True when this is its group's visible tab.</summary>
    public bool IsSelected => group?.SelectedPanel == this;
    /// <summary>True when keyboard focus is inside the panel.</summary>
    public bool IsActive => DockLayout?.MainLayout.ActivePanel == this;

    public event Action<DockPanelClosingEvent>? Closing;
    public event Action? Closed;
    protected virtual void OnClosing(DockPanelClosingEvent e) { }
    protected virtual void OnClosed() { }
    internal bool RaiseClosing()
    {
        var e = new DockPanelClosingEvent(this);
        OnClosing(e);
        Closing?.Invoke(e);
        return !e.Cancel;
    }
    internal void RaiseClosed() { OnClosed(); Closed?.Invoke(); }

    /// <summary>Closes the panel as its tab's close button would. Returns false when Closing cancelled or it was not open.</summary>
    public bool Close() => DockLayout?.MainLayout.Close(this) ?? false;
    /// <summary>Selects the panel's tab and moves keyboard focus into it.</summary>
    public void Activate() => group?.Activate(this);
    /// <summary>Moves the panel into a floating window. Returns false when floating is not possible here.</summary>
    public bool Float() => DockLayout?.MainLayout.Float(this) ?? false;

    private void UpdateTab()
    {
        tab.Header = iconText is { Length: > 0 } ? iconText + "  " + title : title;
        tab.IsClosable = canClose;
    }
    internal override AccessibilityRole DefaultAccessibilityRole => AccessibilityRole.Group;
}
