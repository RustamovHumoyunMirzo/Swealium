using Swealium.Graphics;
using Swealium.UI;
namespace Swealium.Input;

public sealed partial class InputManager
{
    private DragOperation? drag;
    private Widget? externalTarget;
    private DragDropEffects externalEffect;

    /// <summary>The in-app drag in progress, or null.</summary>
    public DragOperation? CurrentDrag => drag;

    /// <summary>
    /// Start an in-app drag from <paramref name="source"/> while a primary button or contact is pressed,
    /// typically from a PointerInput Move handler once the pointer passes a small threshold.
    /// The pointer's capture is cancelled (the source receives Cancel, so no click follows), and
    /// subsequent motion of that pointer drives DragEvents instead of ordinary pointer input.
    /// Escape, pointer cancellation, or <see cref="DragOperation.Cancel"/> abort the drag.
    /// </summary>
    /// <param name="source">Widget that starts the drag; reported as DragEvent.DragSource.</param>
    /// <param name="data">Payload delivered to targets.</param>
    /// <param name="allowedEffects">Non-empty set of effects targets may choose from.</param>
    /// <param name="pointerId">Dragging pointer. Null picks the pressed pointer captured by the source.</param>
    public DragOperation BeginDrag(Widget source, DragData data, DragDropEffects allowedEffects = DragDropEffects.Copy | DragDropEffects.Move, PointerId? pointerId = null) =>
        StartDrag(source, data, allowedEffects, pointerId, out string? failure) ?? throw new InvalidOperationException(failure);

    /// <summary>Like <see cref="BeginDrag"/>, but returns false instead of throwing when no drag can start
    /// (another drag is active, the pointer is not pressed, or the source cannot receive input).</summary>
    public bool TryBeginDrag(Widget source, DragData data, DragDropEffects allowedEffects, PointerId? pointerId, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out DragOperation? operation)
    {
        operation = StartDrag(source, data, allowedEffects, pointerId, out _);
        return operation is not null;
    }

    private DragOperation? StartDrag(Widget source, DragData data, DragDropEffects allowedEffects, PointerId? pointerId, out string? failure)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(data);
        if (allowedEffects == DragDropEffects.None || (allowedEffects & ~DragDropEffects.All) != 0) throw new ArgumentOutOfRangeException(nameof(allowedEffects));
        failure = null;
        if (drag is not null) { failure = "A drag is already in progress."; return null; }
        if (CanProcessInput?.Invoke() == false || !IsAttached(source)) { failure = "The drag source must be attached to this input tree and able to receive input."; return null; }
        Contact? state = pointerId is { } id
            ? pointers.GetValueOrDefault(id)
            : pointers.Values.FirstOrDefault(p => ReferenceEquals(p.Captured, source) && p.Buttons.HasFlag(PointerButtons.Primary))
              ?? pointers.Values.FirstOrDefault(p => p.Primary && p.Buttons.HasFlag(PointerButtons.Primary));
        if (state is null || !state.Buttons.HasFlag(PointerButtons.Primary)) { failure = "Start a drag while the primary button or contact is pressed."; return null; }
        ChangeCapture(state, null, true);
        var operation = new DragOperation(this, source, data, allowedEffects, state.Id, state.Position);
        drag = operation;
        UpdateDragTarget(operation, state.Position, Modifiers);
        return operation;
    }

    /// <summary>
    /// Feed a drag that originates outside this application (the window host calls this for OS file/text drops).
    /// Enter/Over update the target under <paramref name="windowPosition"/>; Leave clears it; Drop delivers
    /// <paramref name="data"/> to an accepting target. Allowed effects are Copy.
    /// </summary>
    public void ProcessExternalDrag(DragEventKind kind, Point windowPosition, DragData? data = null)
    {
        if (!Enum.IsDefined(kind)) throw new ArgumentOutOfRangeException(nameof(kind));
        if (!float.IsFinite(windowPosition.X) || !float.IsFinite(windowPosition.Y)) throw new ArgumentOutOfRangeException(nameof(windowPosition));
        if (kind == DragEventKind.Drop) ArgumentNullException.ThrowIfNull(data);
        if (CanProcessInput?.Invoke() == false) { ClearExternal(); return; }
        Validate();
        switch (kind)
        {
            case DragEventKind.Enter:
            case DragEventKind.Over:
                UpdateExternalTarget(windowPosition);
                break;
            case DragEventKind.Leave:
                ClearExternal();
                break;
            case DragEventKind.Drop:
                UpdateExternalTarget(windowPosition);
                if (externalTarget is { } target && externalEffect != DragDropEffects.None && IsAttached(target))
                {
                    var e = new DragEvent(DragEventKind.Drop, windowPosition, data!, DragDropEffects.Copy, externalEffect, Modifiers, null, null);
                    externalTarget = null; externalEffect = DragDropEffects.None;
                    DeliverDrag(target, e);
                }
                else ClearExternal();
                break;
        }
    }

    private void UpdateExternalTarget(Point position)
    {
        Widget? target = DropTarget(HitTest(position));
        if (!ReferenceEquals(target, externalTarget))
        {
            ClearExternal();
            externalTarget = target;
            if (target is not null) externalEffect = Notify(target, DragEventKind.Enter, position, DragData.Pending, DragDropEffects.Copy, null, null);
        }
        if (externalTarget is { } current) externalEffect = Notify(current, DragEventKind.Over, position, DragData.Pending, DragDropEffects.Copy, null, null);
    }
    private void ClearExternal()
    {
        var previous = externalTarget;
        externalTarget = null; externalEffect = DragDropEffects.None;
        if (previous is not null && IsAttached(previous))
            DeliverDrag(previous, new(DragEventKind.Leave, default, DragData.Pending, DragDropEffects.Copy, DragDropEffects.None, Modifiers, null, null));
    }

    private void UpdateDragTarget(DragOperation operation, Point position, KeyModifiers modifiers)
    {
        operation.Position = position;
        Widget? target = DropTarget(HitTest(position));
        if (!ReferenceEquals(target, operation.Target))
        {
            if (operation.Target is { } old && IsAttached(old)) DeliverDrag(old, DragNotification(operation, DragEventKind.Leave, position, modifiers, DragDropEffects.None));
            operation.Target = target; operation.Effect = DragDropEffects.None;
            if (target is not null) operation.Effect = Notify(target, DragEventKind.Enter, position, operation.Data, operation.AllowedEffects, operation.PointerId, operation.Source, modifiers);
            if (!ReferenceEquals(operation.Target, target) || drag != operation) return; // a handler cancelled or retargeted
        }
        if (target is not null) operation.Effect = Notify(target, DragEventKind.Over, position, operation.Data, operation.AllowedEffects, operation.PointerId, operation.Source, modifiers);
    }
    private DragDropEffects Notify(Widget target, DragEventKind kind, Point position, DragData data, DragDropEffects allowed, PointerId? pointer, Widget? source, KeyModifiers? modifiers = null)
    {
        var mods = modifiers ?? Modifiers;
        var e = new DragEvent(kind, position, data, allowed, Preferred(allowed, mods), mods, pointer, source);
        DeliverDrag(target, e);
        return e.Effect;
    }
    private static DragEvent DragNotification(DragOperation operation, DragEventKind kind, Point position, KeyModifiers modifiers, DragDropEffects effect) =>
        new(kind, position, operation.Data, operation.AllowedEffects, effect, modifiers, operation.PointerId, operation.Source);
    private static void DeliverDrag(Widget target, DragEvent e)
    {
        e.Source = target; e.CurrentTarget = target;
        e.Position = target.IsInteractable ? target.ToLocal(e.WindowPosition) : default;
        target.RaiseDrag(e);
    }
    private Widget? DropTarget(Widget? hit)
    {
        for (; hit is not null; hit = hit.Parent)
            if (hit.AllowDrop && hit.IsInteractable) return hit;
        return null;
    }
    /// <summary>Control requests Copy; otherwise prefer Move, then Copy, then Link.</summary>
    internal static DragDropEffects Preferred(DragDropEffects allowed, KeyModifiers modifiers)
    {
        if (modifiers.HasFlag(KeyModifiers.Control) && allowed.HasFlag(DragDropEffects.Copy)) return DragDropEffects.Copy;
        if (allowed.HasFlag(DragDropEffects.Move)) return DragDropEffects.Move;
        if (allowed.HasFlag(DragDropEffects.Copy)) return DragDropEffects.Copy;
        return allowed.HasFlag(DragDropEffects.Link) ? DragDropEffects.Link : DragDropEffects.None;
    }

    /// <summary>Handles every event of the dragging pointer. Returns true when consumed.</summary>
    private bool ProcessDragPointer(Contact state, PointerEvent e)
    {
        if (drag is not { } operation || operation.PointerId != state.Id) return false;
        switch (e.Kind)
        {
            case PointerEventKind.Move:
                state.Position = e.WindowPosition;
                UpdateHover(state, HitTest(e.WindowPosition));
                UpdateDragTarget(operation, e.WindowPosition, e.Modifiers);
                break;
            case PointerEventKind.Up when e.Button == PointerButton.Primary:
                state.Position = e.WindowPosition;
                state.Buttons &= ~PointerButtons.Primary;
                FinishDrag(operation, e.WindowPosition, e.Modifiers);
                if (e.DeviceKind == PointerDeviceKind.Touch) { UpdateHover(state, null); pointers.Remove(state.Id); }
                else UpdateHover(state, HitTest(e.WindowPosition));
                break;
            case PointerEventKind.Up:
                state.Buttons &= ~ButtonFlag(e.Button);
                break;
            case PointerEventKind.Leave:
                state.Present = false;
                UpdateHover(state, null);
                if (operation.Target is { } old && IsAttached(old)) DeliverDrag(old, DragNotification(operation, DragEventKind.Leave, e.WindowPosition, e.Modifiers, DragDropEffects.None));
                operation.Target = null; operation.Effect = DragDropEffects.None;
                break;
        }
        return true;
    }
    private void FinishDrag(DragOperation operation, Point position, KeyModifiers modifiers)
    {
        UpdateDragTarget(operation, position, modifiers);
        if (drag != operation) return;
        var result = DragDropEffects.None;
        if (operation.Target is { } target && IsAttached(target))
        {
            if (operation.Effect != DragDropEffects.None)
            {
                var e = DragNotification(operation, DragEventKind.Drop, position, modifiers, operation.Effect);
                DeliverDrag(target, e);
                result = e.Effect;
            }
            else DeliverDrag(target, DragNotification(operation, DragEventKind.Leave, position, modifiers, DragDropEffects.None));
        }
        drag = null;
        operation.Complete(result);
    }
    internal void CancelDrag(DragOperation operation)
    {
        if (drag != operation) return;
        drag = null;
        if (operation.Target is { } target && IsAttached(target))
            DeliverDrag(target, DragNotification(operation, DragEventKind.Leave, operation.Position, Modifiers, DragDropEffects.None));
        operation.Complete(DragDropEffects.None);
    }
    private void ValidateDrag()
    {
        if (drag is { Target: { } target } operation && (!IsAttached(target) || !target.AllowDrop)) { operation.Target = null; operation.Effect = DragDropEffects.None; }
        if (externalTarget is { } external && (!IsAttached(external) || !external.AllowDrop)) { externalTarget = null; externalEffect = DragDropEffects.None; }
    }
    private Cursor? DragCursor() => drag is { } operation && operation.PointerId.Device == PointerDeviceKind.Mouse
        ? operation.Effect switch
        {
            DragDropEffects.Copy => Cursor.Copy,
            DragDropEffects.Move => Cursor.Grabbing,
            DragDropEffects.Link => Cursor.Alias,
            _ => Cursor.NoDrop
        }
        : null;
}
