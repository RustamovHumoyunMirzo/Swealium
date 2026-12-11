using System.Diagnostics;
using Swealium.Graphics;
using Swealium.UI;
namespace Swealium.Input;

public sealed partial class InputManager
{
    private static readonly TimeSpan BetweenWindow = TimeSpan.FromMilliseconds(600), LongPress = TimeSpan.FromMilliseconds(600);
    private ToolTip? tipOpen;
    private Widget? tipCandidate, tipFocus;
    private long tipSince, tipOpenedAt, tipClosedAt = long.MinValue / 2, touchSince;
    private bool tipSuppressed, tipFromKeyboard, tipFromTouch, lastInputKeyboard;
    /// <summary>True when the most recent input was a key rather than a pointer: used to show focus rings only for keyboard focus.</summary>
    internal bool LastInputWasKeyboard => lastInputKeyboard;
    private Contact? touchHold;
    private Point touchStart;

    /// <summary>Time source for tooltips and dialogs; tests replace it.</summary>
    internal Func<long> Clock { get; set; } = Stopwatch.GetTimestamp;
    /// <summary>Runs on every validation (each frame and input event), for time-based widgets.</summary>
    internal event Action? Ticked;
    /// <summary>The open tooltip, or null.</summary>
    public ToolTip? OpenToolTip => tipOpen is { IsOpen: true } ? tipOpen : null;
    /// <summary>Closes the open tooltip. It reopens only after the pointer moves to another widget.</summary>
    public void CloseToolTip() => DismissToolTip(true);

    private void DismissToolTip(bool suppress)
    {
        if (suppress) tipSuppressed = true;
        if (tipOpen is null) return;
        var open = tipOpen;
        tipOpen = null;
        tipFromKeyboard = tipFromTouch = false;
        tipClosedAt = Clock();
        open.Close();
    }
    private bool Elapsed(long since, TimeSpan span) => Stopwatch.GetElapsedTime(since, Clock()) >= span;
    private static ToolTip? TipOf(Widget? widget, out Widget? owner)
    {
        for (Widget? node = widget; node is not null; node = node.Parent)
            if (node.ToolTip is { IsEnabled: true } tip) { owner = node; return tip; }
        owner = null;
        return null;
    }
    private bool ShowToolTip(ToolTip tip, Widget owner, Point? pointer)
    {
        if (tipOpen is not null && !ReferenceEquals(tipOpen, tip)) DismissToolTip(false);
        if (tip.IsOpen && !ReferenceEquals(tip.owner, owner)) tip.Close();
        if (!tip.Open(owner, pointer)) return false;
        tipOpen = tip;
        tipOpenedAt = Clock();
        return true;
    }
    private void TrackToolTipPointer(PointerEvent e, Contact state)
    {
        lastInputKeyboard = false;
        if (e.Kind is PointerEventKind.Down or PointerEventKind.Wheel) DismissToolTip(true);
        if (e.DeviceKind != PointerDeviceKind.Touch) return;
        if (e.Kind == PointerEventKind.Down) { touchHold = state; touchSince = Clock(); touchStart = e.WindowPosition; }
        else if (e.Kind is PointerEventKind.Up or PointerEventKind.Cancel || (ReferenceEquals(touchHold, state) && Distance(e.WindowPosition, touchStart) > 8)) touchHold = null;
    }
    private static float Distance(Point a, Point b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    private void UpdateToolTips()
    {
        if (tipOpen is { } open)
        {
            if (!open.IsOpen) { tipOpen = null; tipFromKeyboard = tipFromTouch = false; tipClosedAt = Clock(); }
            else
            {
                var elapsed = Stopwatch.GetElapsedTime(tipOpenedAt, Clock());
                open.Opacity = open.FadeDuration <= TimeSpan.Zero ? 1 : (float)Math.Clamp(elapsed / open.FadeDuration, 0, 1);
                if (open.ShowDuration > TimeSpan.Zero && elapsed >= open.ShowDuration) DismissToolTip(true);
            }
        }
        // Keyboard focus: a widget reached with the keyboard shows its tooltip next to it.
        if (!ReferenceEquals(FocusedWidget, tipFocus))
        {
            tipFocus = FocusedWidget;
            if (tipFromKeyboard) DismissToolTip(false);
            if (lastInputKeyboard && tipFocus?.ToolTip is { IsEnabled: true, ShowOnKeyboardFocus: true } focusTip && ShowToolTip(focusTip, tipFocus, null)) { tipFromKeyboard = true; return; }
        }
        if (drag is not null) { DismissToolTip(false); return; }
        // Touch: a long press without moving.
        if (touchHold is { } touch && Elapsed(touchSince, LongPress))
        {
            touchHold = null;
            if (TipOf(HitTest(touch.Position), out var touchOwner) is { } touchTip && ShowToolTip(touchTip, touchOwner!, touch.Position)) tipFromTouch = true;
            return;
        }
        // Mouse hover.
        pointers.TryGetValue(lastMouse, out var mouse);
        Widget? hit = mouse is { Present: true } ? mouse.Hovered.FirstOrDefault() : null;
        var tip = TipOf(hit, out var owner);
        if (!ReferenceEquals(owner, tipCandidate))
        {
            if (tipOpen is not null && !tipFromKeyboard && !tipFromTouch) DismissToolTip(false);
            tipCandidate = owner;
            tipSince = Clock();
            tipSuppressed = false;
        }
        if (tip is null || owner is null || tipSuppressed || tipOpen is not null || mouse is null || mouse.Buttons != PointerButtons.None) return;
        bool recent = Stopwatch.GetElapsedTime(tipClosedAt, Clock()) < BetweenWindow;
        if (Elapsed(tipSince, recent ? tip.BetweenShowDelay : tip.InitialShowDelay)) ShowToolTip(tip, owner, mouse.Position);
    }

    // Modal popups (in-window dialogs).
    internal Popup? TopModal
    {
        get { for (int i = popups.Count - 1; i >= 0; i--) if (popups[i].IsModal) return popups[i]; return null; }
    }
    /// <summary>True when no modal dialog is open, or the widget is inside the top one (or a popup above it).</summary>
    private bool IsReachable(Widget widget)
    {
        if (TopModal is not { } modal) return true;
        var popup = PopupOf(widget);
        return popup is not null && popups.IndexOf(popup) >= popups.IndexOf(modal);
    }
    internal Widget? HitTestAt(Point point) => HitTest(point);
    /// <summary>The window this input tree belongs to, when it is hosted by one.</summary>
    internal SwealiumWindow? Window { get; set; }
}
