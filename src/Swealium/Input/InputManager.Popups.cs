using Swealium.Graphics;
using Swealium.UI;
namespace Swealium.Input;

public sealed partial class InputManager
{
    private readonly List<Popup> popups = [];

    /// <summary>Open popups, bottom to top. The last one is drawn last and hit-tested first.</summary>
    public IReadOnlyList<Popup> OpenPopups => popups.AsReadOnly();

    internal void AddPopup(Popup popup) { popups.Remove(popup); popups.Add(popup); }
    internal void RemovePopup(Popup popup) => popups.Remove(popup);

    /// <summary>Close every open popup, topmost first.</summary>
    public void CloseAllPopups() => ClosePopups(_ => true, PopupCloseReason.Programmatic);
    private void ClosePopups(Func<Popup, bool> predicate, PopupCloseReason reason)
    {
        for (int i = popups.Count - 1; i >= 0; i--)
        {
            if (i >= popups.Count) continue; // a Closed handler closed others
            var popup = popups[i];
            if (predicate(popup)) popup.Close(reason);
        }
    }
    internal void LayoutPopups()
    {
        foreach (var popup in popups.ToArray()) popup.Layout();
    }
    internal bool IsAttachedTo(Widget widget) => IsAttached(widget);
    private bool IsPopupContent(Widget top)
    {
        foreach (var popup in popups) if (ReferenceEquals(popup.Content, top)) return true;
        return false;
    }
    private Popup? PopupOf(Widget? widget)
    {
        if (widget is null) return null;
        for (int i = popups.Count - 1; i >= 0; i--) if (popups[i].Contains(widget)) return popups[i];
        return null;
    }
    private Widget? HitTestPopups(Point point)
    {
        // Popups below the top modal one are blocked like the window content.
        int floor = TopModal is { } modal ? popups.IndexOf(modal) : 0;
        for (int i = popups.Count - 1; i >= floor; i--)
            if (popups[i].Content is { } content && HitTest(content, point) is { } hit) return hit;
        return null;
    }
    /// <summary>The topmost popup with a modal <see cref="Popup.Modality"/> (not in-window dialogs), or null.</summary>
    internal Popup? TopModalPopup
    {
        get { for (int i = popups.Count - 1; i >= 0; i--) if (popups[i].Modality != PopupModality.NonModal) return popups[i]; return null; }
    }
    internal bool HasApplicationModalPopup => popups.Any(p => p.Modality == PopupModality.ApplicationModal);
    internal bool HasLightDismissPopup => popups.Any(p => p.IsLightDismissEnabled);
    /// <summary>
    /// An operating-system interaction with the window (title bar, window buttons, moving, minimizing, a close request):
    /// closes the light-dismiss popups. Returns true when a modal popup is still open, so the interaction stays blocked.
    /// </summary>
    internal bool DismissForWindowInteraction()
    {
        ClosePopups(popup => popup.IsLightDismissEnabled, PopupCloseReason.WindowInteraction);
        return TopModalPopup is not null;
    }
    /// <summary>Close anchors that left the tree. Returns nothing; runs during validation.</summary>
    private void ValidatePopups()
    {
        ClosePopups(popup => popup.Anchor is not { } anchor || !IsAttached(anchor), PopupCloseReason.AnchorDetached);
    }
    /// <summary>
    /// Light dismiss for a press on <paramref name="hit"/>: closes light-dismiss popups above the popup containing it.
    /// Returns true when the press landed on the anchor of a popup it closed, so it should not reach the anchor.
    /// </summary>
    private bool DismissForPress(Widget? hit)
    {
        if (popups.Count == 0) return false;
        Popup? container = PopupOf(hit);
        int keep = container is null ? -1 : popups.IndexOf(container);
        bool onAnchor = false;
        for (int i = popups.Count - 1; i > keep; i--)
        {
            if (i >= popups.Count) continue;
            var popup = popups[i];
            if (!popup.IsLightDismissEnabled) continue;
            if (popup.IsAnchorOrInside(hit)) onAnchor = true;
            popup.Close(PopupCloseReason.PointerOutside);
        }
        return onAnchor;
    }
    private void DismissForFocus(Widget? focused)
    {
        if (popups.Count == 0) return;
        ClosePopups(popup => popup.IsLightDismissEnabled && !popup.Contains(focused) && !popup.IsAnchorOrInside(focused) && !ContainsOpenChildPopup(popup, focused), PopupCloseReason.FocusLost);
    }
    // Focus inside a popup opened from within another popup keeps the outer one open.
    private bool ContainsOpenChildPopup(Popup outer, Widget? focused)
    {
        Popup? inner = PopupOf(focused);
        while (inner is not null)
        {
            if (ReferenceEquals(inner, outer)) return true;
            inner = PopupOf(inner.Anchor);
        }
        return false;
    }
}
