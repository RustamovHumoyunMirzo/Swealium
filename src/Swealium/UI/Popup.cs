using Swealium.Graphics;
using Swealium.Input;
namespace Swealium.UI;

/// <summary>Preferred side of the anchor a <see cref="Popup"/> opens on. It flips to the opposite side when that has more room.</summary>
public enum PopupPlacement { Bottom, Top, Right, Left }

/// <summary>Why a <see cref="Popup"/> closed.</summary>
public enum PopupCloseReason
{
    /// <summary><see cref="Popup.Close()"/> was called, or the content was replaced.</summary>
    Programmatic,
    /// <summary>A pointer was pressed outside the popup (light dismiss).</summary>
    PointerOutside,
    /// <summary>Escape was pressed and nothing else handled it.</summary>
    Escape,
    /// <summary>Keyboard focus moved outside the popup and its anchor.</summary>
    FocusLost,
    /// <summary>The anchor was removed from the window, hidden or disabled, or the window content changed.</summary>
    AnchorDetached,
    /// <summary>
    /// The user interacted with the window at the operating-system level: its title bar, window buttons, system menu,
    /// resize borders or close request, or the window was moved, minimized, maximized, restored or made full screen.
    /// </summary>
    WindowInteraction,
}

/// <summary>
/// How much of the application an open <see cref="Popup"/> blocks, after Qt's window modality. A modal popup traps
/// pointer input, focus and Tab inside itself and blocks the window's native controls: the title bar, window buttons,
/// resize borders, the system menu and close requests. When it is light dismiss, such a blocked interaction closes it
/// (<see cref="PopupCloseReason.WindowInteraction"/>, or <see cref="PopupCloseReason.PointerOutside"/> for a press on the
/// content below), and the interaction itself is swallowed.
/// </summary>
public enum PopupModality
{
    /// <summary>
    /// Nothing is blocked. A press outside closes a light-dismiss popup and still reaches the widget under it; moving,
    /// minimizing or maximizing the window and pressing its title bar close light-dismiss popups. Default.
    /// </summary>
    NonModal,
    /// <summary>Blocks the rest of the popup's window, including its native title bar, window buttons, borders and close requests.</summary>
    WindowModal,
    /// <summary>Like <see cref="WindowModal"/>, and blocks every other window of the application too.</summary>
    ApplicationModal,
}

/// <summary>
/// A floating layer drawn above the window content and positioned next to an anchor widget, like a drop-down list
/// or a calendar flyout. The content is not a child of the anchor: it is laid out at its desired size (limited by
/// the window), receives pointer input before the content below it, and is exposed to accessibility as a child of
/// the window. Light-dismiss popups close when a pointer is pressed outside them, Escape is pressed, or focus moves
/// elsewhere; the outside press still reaches the widget below, except a press on the anchor itself, which only
/// closes the popup.
/// </summary>
public class Popup
{
    private Widget? content, anchor;
    private InputManager? owner;
    private PopupPlacement placement = PopupPlacement.Bottom;
    private float spacing = 4, margin = 4;
    private Point offset;

    /// <summary>The widget shown in the popup. It must not have a parent. Replacing it while open closes the popup.</summary>
    public Widget? Content
    {
        get => content;
        set
        {
            if (ReferenceEquals(content, value)) return;
            if (value is not null && (value.Parent is not null || value.RootOwner is not null)) throw new InvalidOperationException("Popup content must not have a parent or be a window root.");
            if (IsOpen) Close(PopupCloseReason.Programmatic);
            content = value;
        }
    }
    public PopupPlacement Placement { get => placement; set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); placement = value; } }
    /// <summary>Gap between the anchor and the popup. Default 4.</summary>
    public float Spacing { get => spacing; set { CheckBox.ValidateNonNegative(value); spacing = value; } }
    /// <summary>Minimum distance kept from the window edges. Default 4.</summary>
    public float WindowMargin { get => margin; set { CheckBox.ValidateNonNegative(value); margin = value; } }
    /// <summary>Extra displacement applied after placement.</summary>
    public Point Offset { get => offset; set { if (!float.IsFinite(value.X) || !float.IsFinite(value.Y)) throw new ArgumentOutOfRangeException(nameof(value)); offset = value; } }
    /// <summary>Make the popup at least as wide (Top/Bottom) or tall (Left/Right) as the anchor. Default false.</summary>
    public bool MatchAnchorSize { get; set; }
    /// <summary>
    /// Window-space rectangle to place the popup next to instead of the anchor's bounds, such as a pointer position
    /// (a zero-size rectangle) for context menus or a row for submenus. Null uses the anchor. Default null.
    /// </summary>
    public Rect? AnchorRect { get; set; }
    /// <summary>Close on an outside press, Escape or focus loss. Default true.</summary>
    public bool IsLightDismissEnabled { get; set; } = true;
    /// <summary>Center on the anchor across the placement axis (tooltips) instead of aligning to its start edge.</summary>
    internal bool CenterOnAnchor { get; set; }
    /// <summary>Cover the whole window (modal dialog overlays).</summary>
    internal bool FillsWindow { get; set; }
    /// <summary>An in-window dialog (ContentDialog): blocks the content below without blocking the window's own controls.</summary>
    internal bool IsDialog { get; set; }
    /// <summary>
    /// What the popup blocks while open: nothing (default), its window, or the whole application, including the native
    /// title bar, window buttons, resize borders, system menu and close requests. See <see cref="PopupModality"/>.
    /// </summary>
    public PopupModality Modality
    {
        get => modality;
        set
        {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            modality = value;
            owner?.Window?.RefreshNativeBlocking();
        }
    }
    private PopupModality modality;
    /// <summary>True when the popup blocks input below it: a modal <see cref="Modality"/> or an in-window dialog.</summary>
    public bool IsModal => modality != PopupModality.NonModal || IsDialog;

    public bool IsOpen => owner is not null;
    /// <summary>The widget the popup is attached to while open.</summary>
    public Widget? Anchor => anchor;
    /// <summary>The side actually used by the last layout, after flipping.</summary>
    public PopupPlacement ActualPlacement { get; private set; }
    /// <summary>Window-space rectangle of the content after the last layout.</summary>
    public Rect Bounds { get; private set; }

    public event Action? Opened;
    public event Action<PopupCloseReason>? Closed;
    protected virtual void OnOpened() { }
    protected virtual void OnClosed(PopupCloseReason reason) { }

    /// <summary>
    /// Opens the popup next to <paramref name="anchorWidget"/>. Returns false when there is no content or the anchor
    /// is not attached to an input tree (such as a window). Opening an open popup moves it to the new anchor.
    /// </summary>
    public bool Open(Widget anchorWidget)
    {
        ArgumentNullException.ThrowIfNull(anchorWidget);
        if (content is null) return false;
        Widget top = anchorWidget;
        while (top.Parent is not null) top = top.Parent;
        InputManager? input = top.RootOwner;
        if (input is null || !input.IsAttachedTo(anchorWidget)) return false;
        if (IsOpen) { if (ReferenceEquals(owner, input) && ReferenceEquals(anchor, anchorWidget)) return true; Close(PopupCloseReason.Programmatic); }
        if (content.RootOwner is not null || content.Parent is not null) throw new InvalidOperationException("Popup content must not have a parent or be a window root.");
        anchor = anchorWidget;
        owner = input;
        content.RootOwner = input;
        input.AddPopup(this);
        input.Window?.RefreshNativeBlocking();
        Layout();
        OnOpened();
        Opened?.Invoke();
        return true;
    }
    public void Close() => Close(PopupCloseReason.Programmatic);
    internal void Close(PopupCloseReason reason)
    {
        if (owner is not { } input) return;
        input.RemovePopup(this);
        owner = null;
        input.Window?.RefreshNativeBlocking();
        anchor = null;
        if (content is not null) content.RootOwner = null;
        OnClosed(reason);
        Closed?.Invoke(reason);
    }

    /// <summary>Measures and places the content in window coordinates. Runs before input and rendering.</summary>
    internal void Layout()
    {
        if (content is null || anchor is null || owner?.Root is not { } root) return;
        Size window = root.LayoutViewport ?? new(root.ActualWidth, root.ActualHeight);
        if (FillsWindow)
        {
            Bounds = new(0, 0, window.Width, window.Height);
            ActualPlacement = placement;
            content.Measure(new(window.Width, window.Height));
            content.ArrangeSlot(Bounds, Alignment.Stretch, Alignment.Stretch, true, true);
            return;
        }
        Rect a = AnchorRect ?? anchor.TransformedBounds;
        float availableWidth = Math.Max(0, window.Width - 2 * margin), availableHeight = Math.Max(0, window.Height - 2 * margin);
        bool vertical = placement is PopupPlacement.Bottom or PopupPlacement.Top;
        float below = window.Height - margin - (a.Y + a.Height + spacing), above = a.Y - spacing - margin;
        float right = window.Width - margin - (a.X + a.Width + spacing), left = a.X - spacing - margin;
        content.Measure(new(availableWidth, availableHeight));
        Size desired = content.DesiredSize;
        float width = Math.Min(desired.Width, availableWidth), height = Math.Min(desired.Height, availableHeight);
        if (MatchAnchorSize) { if (vertical) width = Math.Min(Math.Max(width, a.Width), availableWidth); else height = Math.Min(Math.Max(height, a.Height), availableHeight); }
        PopupPlacement side = placement;
        if (side == PopupPlacement.Bottom && height > below && above > below) side = PopupPlacement.Top;
        else if (side == PopupPlacement.Top && height > above && below > above) side = PopupPlacement.Bottom;
        else if (side == PopupPlacement.Right && width > right && left > right) side = PopupPlacement.Left;
        else if (side == PopupPlacement.Left && width > left && right > left) side = PopupPlacement.Right;
        if (vertical) height = Math.Min(height, Math.Max(0, side == PopupPlacement.Bottom ? below : above));
        else width = Math.Min(width, Math.Max(0, side == PopupPlacement.Right ? right : left));
        float x = side switch { PopupPlacement.Right => a.X + a.Width + spacing, PopupPlacement.Left => a.X - spacing - width, _ => CenterOnAnchor ? a.X + (a.Width - width) / 2 : a.X };
        float y = side switch { PopupPlacement.Bottom => a.Y + a.Height + spacing, PopupPlacement.Top => a.Y - spacing - height, _ => CenterOnAnchor ? a.Y + (a.Height - height) / 2 : a.Y };
        x = Math.Clamp(x + offset.X, margin, Math.Max(margin, window.Width - margin - width));
        y = Math.Clamp(y + offset.Y, margin, Math.Max(margin, window.Height - margin - height));
        ActualPlacement = side;
        Bounds = new(x, y, width, height);
        content.ArrangeSlot(Bounds, Alignment.Stretch, Alignment.Stretch, true, true);
    }

    /// <summary>True when <paramref name="widget"/> is the content or one of its descendants.</summary>
    public bool Contains(Widget? widget)
    {
        for (Widget? node = widget; node is not null; node = node.Parent) if (ReferenceEquals(node, content)) return true;
        return false;
    }
    internal bool IsAnchorOrInside(Widget? widget)
    {
        for (Widget? node = widget; node is not null; node = node.Parent) if (ReferenceEquals(node, anchor)) return true;
        return false;
    }
}
