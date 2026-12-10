using Swealium.Input;
namespace Swealium.UI;

/// <summary>
/// Shared pressed-state bookkeeping for activatable widgets (Button, CheckBox, RadioButton).
/// Tracks every primary pointer that pressed the owner and whether it is still over the hit shape,
/// plus a pending keyboard activation. Click synthesis itself stays in InputManager.
/// </summary>
internal sealed class PressTracker(Widget owner)
{
    private readonly HashSet<PointerId> pressedPointers=[];
    private readonly HashSet<PointerId> insidePointers=[];
    private Key activationKey;

    internal bool IsPressed=>owner.IsInteractable&&(pressedPointers.Any(insidePointers.Contains)||activationKey!=Key.Unknown);

    internal void Pointer(PointerEvent e)
    {
        if(e.Kind==PointerEventKind.Enter)insidePointers.Add(e.PointerId);
        if(e.Kind==PointerEventKind.Leave)insidePointers.Remove(e.PointerId);
        if(e.Kind==PointerEventKind.Down&&e.Button==PointerButton.Primary)
        {pressedPointers.Add(e.PointerId);if(owner.ContainsPoint(e.Position))insidePointers.Add(e.PointerId);}
        if(e.Kind==PointerEventKind.Move&&pressedPointers.Contains(e.PointerId))
        {if(owner.ContainsPoint(e.Position))insidePointers.Add(e.PointerId);else insidePointers.Remove(e.PointerId);}
        if(e.Kind==PointerEventKind.Cancel||(e.Kind==PointerEventKind.Up&&e.Button==PointerButton.Primary))
        {pressedPointers.Remove(e.PointerId);if(e.DeviceKind==PointerDeviceKind.Touch)insidePointers.Remove(e.PointerId);}
    }

    /// <summary>
    /// Arms on a non-repeat key-down and completes on the matching key-up. Marks the event handled.
    /// Callers filter which keys activate. Returns true when the activation should run.
    /// </summary>
    internal bool Keyboard(KeyEvent e)
    {
        e.Handled=true;
        if(e.IsDown){if(!e.IsRepeat)activationKey=e.Key;return false;}
        if(activationKey!=e.Key)return false;
        activationKey=Key.Unknown;
        return true;
    }

    internal void CancelKeyboard()=>activationKey=Key.Unknown;
}
