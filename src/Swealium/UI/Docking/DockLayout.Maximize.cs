using Swealium.Graphics;
using Swealium.Input;
namespace Swealium.UI;

/// <summary>How much of the screen a maximized dock group takes.</summary>
public enum DockMaximizeMode
{
    /// <summary>The group fills the dock layout; everything around the layout (menus, toolbars, status bar) stays.</summary>
    Layout,
    /// <summary>The group fills the window: the widgets around the layout are hidden too. Default.</summary>
    Window,
    /// <summary>Like <see cref="Window"/>, and the window goes full screen.</summary>
    FullScreen,
}

/// <summary>What double-clicking a dock group's tab does.</summary>
public enum DockTabDoubleClickAction
{
    /// <summary>Nothing.</summary>
    None,
    /// <summary>Floats the panel in a window of its own, or docks a floating one back. Default.</summary>
    Float,
    /// <summary>Maximizes the group, or restores it.</summary>
    Maximize,
}

// Stands in for a maximized group inside the tree, so the tree keeps its shape (and its sizes) while the group is
// shown on top of everything.
internal sealed class DockMaximizedPlaceholder(DockGroup group) : Widget
{
    internal DockGroup Group { get; } = group;
    public override void Draw(DrawingContext context) { }
}

public partial class DockLayout
{
    private DockGroup? maximized;
    private DockMaximizedPlaceholder? placeholder;
    private DockMaximizeMode maximizeMode = DockMaximizeMode.Window, currentMode;
    private readonly List<Widget> hiddenForMaximize = [];
    private bool? fullscreenBefore;

    /// <summary>The mode <see cref="Maximize(DockPanel, DockMaximizeMode?)"/> uses when none is given. Default Window.</summary>
    public DockMaximizeMode MaximizeMode { get => maximizeMode; set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); maximizeMode = value; } }
    /// <summary>Lets panels be maximized. Default true.</summary>
    public bool CanMaximize { get; set; } = true;
    /// <summary>
    /// Toggles maximizing the focused group in <see cref="MaximizeMode"/>; null turns it off. Default Ctrl+Shift+F12,
    /// as "maximize editor" in JetBrains IDEs. Handled by the group holding focus.
    /// </summary>
    public KeyGesture? MaximizeGesture { get; set; } = new(Key.F12, KeyModifiers.Control | KeyModifiers.Shift);
    /// <summary>Toggles the focused group full screen; null turns it off. Default Shift+Alt+Enter, as in Visual Studio.</summary>
    public KeyGesture? FullScreenGesture { get; set; } = new(Key.Enter, KeyModifiers.Shift | KeyModifiers.Alt);
    /// <summary>Escape, when nothing inside the group used it, restores a maximized group. Default true.</summary>
    public bool RestoreOnEscape { get; set; } = true;
    /// <summary>The group shown maximized in this layout, or null.</summary>
    public DockGroup? MaximizedGroup => maximized;
    /// <summary>The selected panel of the maximized group, or null.</summary>
    public DockPanel? MaximizedPanel => maximized?.SelectedPanel;
    /// <summary>True while a group of this layout is maximized.</summary>
    public bool IsMaximized => maximized is not null;
    /// <summary>The mode of the current maximize; meaningful while <see cref="IsMaximized"/>.</summary>
    public DockMaximizeMode CurrentMaximizeMode => currentMode;
    /// <summary>Raised after a group of this layout is maximized or restored. The argument is the maximized group, or null.</summary>
    public event Action<DockGroup?>? MaximizedChanged;

    /// <summary>
    /// Maximizes the group holding <paramref name="panel"/> (and selects the panel) in <see cref="MaximizeMode"/>, or in
    /// <paramref name="mode"/>. Another maximized group of the same layout is restored first. Returns false when the
    /// panel is not docked, or it or its layout cannot be maximized.
    /// </summary>
    public bool Maximize(DockPanel panel, DockMaximizeMode? mode = null)
    {
        ArgumentNullException.ThrowIfNull(panel);
        if (mode is { } m && !Enum.IsDefined(m)) throw new ArgumentOutOfRangeException(nameof(mode));
        if (panel.group is not { } group || group.DockLayout is not { } layout || layout.MainLayout != MainLayout) return false;
        return layout.MaximizeGroup(group, panel, mode ?? MainLayout.maximizeMode);
    }
    private bool MaximizeGroup(DockGroup group, DockPanel panel, DockMaximizeMode mode)
    {
        if (!MainLayout.CanMaximize || !panel.CanMaximize) return false;
        group.SelectedPanel = panel;
        if (maximized == group && currentMode == mode) return true;
        if (maximized is not null) Unmaximize(false);
        if (!Walk(root).Contains(group)) return false;
        var input = HostInput;
        bool hadFocus = input?.FocusedWidget is { } focused && IsWithin(focused, group);
        placeholder = new DockMaximizedPlaceholder(group);
        ReplaceNode(group, placeholder);
        if (root is not null) root.IsVisible = false;
        maximized = group;
        currentMode = mode;
        Children.Add(group);
        // A floating window's layout already fills its window; hiding around it would hide its title bar.
        if (mode != DockMaximizeMode.Layout && !IsFloating) HideSurroundings();
        if (mode == DockMaximizeMode.FullScreen && HostWindow is { } window)
        {
            fullscreenBefore = window.IsFullscreen;
            try { window.IsFullscreen = true; } catch (InvalidOperationException) { }
        }
        if (hadFocus || input?.FocusedWidget is null || !IsWithin(input.FocusedWidget, group)) group.Activate(panel);
        MaximizedChanged?.Invoke(group);
        return true;
    }
    /// <summary>Restores the maximized group to its place in the layout. Returns false when none is maximized.</summary>
    public bool RestoreMaximized() => Unmaximize(true);
    /// <summary>Maximizes the group holding <paramref name="panel"/>, or restores it when it already is maximized.</summary>
    public bool ToggleMaximize(DockPanel panel, DockMaximizeMode? mode = null)
    {
        ArgumentNullException.ThrowIfNull(panel);
        if (panel.group is { } group && group.DockLayout is { } layout && layout.maximized == group && (mode is null || mode == layout.currentMode)) return layout.RestoreMaximized();
        return Maximize(panel, mode);
    }

    private bool Unmaximize(bool raise)
    {
        if (maximized is not { } group || placeholder is null) return false;
        var input = HostInput;
        bool hadFocus = input?.FocusedWidget is { } focused && IsWithin(focused, group);
        var mode = currentMode;
        Children.Remove(group);
        if (root is not null) root.IsVisible = true;
        var stand = placeholder;
        maximized = null; placeholder = null;
        ReplaceNode(stand, group);
        foreach (var widget in hiddenForMaximize) widget.IsVisible = true;
        hiddenForMaximize.Clear();
        if (mode == DockMaximizeMode.FullScreen && fullscreenBefore == false && HostWindow is { IsDisposed: false } window)
        {
            try { window.IsFullscreen = false; } catch (InvalidOperationException) { }
        }
        fullscreenBefore = null;
        if (hadFocus && group.SelectedPanel is { } selected) group.Activate(selected);
        if (raise) MaximizedChanged?.Invoke(null);
        return true;
    }
    // Window mode: hides every visible sibling of the layout and of each of its ancestors, so the layout fills the window.
    private void HideSurroundings()
    {
        for (Widget node = this; node.Parent is Container parent; node = parent)
            foreach (var sibling in parent.Children)
                if (!ReferenceEquals(sibling, node) && sibling.IsVisible) { sibling.IsVisible = false; hiddenForMaximize.Add(sibling); }
    }
    // Tree edits need the real tree: a maximized group goes back to its place first.
    private void EnsureRestored() { if (maximized is not null) Unmaximize(true); }

    internal bool HandleMaximizeKey(DockGroup group, KeyEvent e)
    {
        var main = MainLayout;
        if (group.SelectedPanel is not { } panel) return false;
        if (main.FullScreenGesture is { } full && full.Matches(e)) { if (!e.IsRepeat) ToggleMaximize(panel, DockMaximizeMode.FullScreen); return true; }
        if (main.MaximizeGesture is { } max && max.Matches(e))
        {
            if (!e.IsRepeat)
            {
                if (maximized == group) RestoreMaximized(); else Maximize(panel);
            }
            return true;
        }
        if (e.IsDown && e.Key == Key.Escape && e.Modifiers == KeyModifiers.None && main.RestoreOnEscape && maximized == group) { RestoreMaximized(); return true; }
        return false;
    }
}
