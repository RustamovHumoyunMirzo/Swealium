using Swealium.Graphics;
using Swealium.UI;
namespace Swealium.Input;

/// <summary>Operations a drag source permits and a drop target accepts.</summary>
[Flags]
public enum DragDropEffects { None = 0, Copy = 1, Move = 2, Link = 4, All = Copy | Move | Link }

/// <summary>Phase of a drag as seen by a drop target.</summary>
public enum DragEventKind { Enter, Over, Leave, Drop }

/// <summary>
/// Immutable payload of a drag. In-app drags may carry any <see cref="Value"/>; drags from other
/// applications carry <see cref="Text"/> and/or <see cref="Files"/>, available only when they are dropped.
/// </summary>
public sealed class DragData
{
    private IReadOnlyList<string> files = [];
    public string? Text { get; init; }
    /// <summary>Absolute file paths (or platform URIs) in drop order. Never null.</summary>
    public IReadOnlyList<string> Files
    {
        get => files;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            var copy = value.ToArray();
            if (copy.Any(path => path is null)) throw new ArgumentException("File paths cannot be null.", nameof(value));
            files = Array.AsReadOnly(copy);
        }
    }
    /// <summary>Arbitrary in-process object. Never crosses an application boundary.</summary>
    public object? Value { get; init; }
    /// <summary>Platform-reported source application of an external drop, when available.</summary>
    public string? SourceApplication { get; init; }
    public bool HasText => Text is not null;
    public bool HasFiles => files.Count > 0;
    public bool IsEmpty => Text is null && files.Count == 0 && Value is null;
    public bool TryGetValue<T>(out T value)
    {
        if (Value is T typed) { value = typed; return true; }
        value = default!;
        return false;
    }
    internal static readonly DragData Pending = new();
}

/// <summary>
/// Delivered to the nearest widget with <see cref="Widget.AllowDrop"/> under the drag position
/// (no bubbling). Enter/Over/Drop handlers choose the accepted operation through <see cref="Effect"/>.
/// </summary>
public sealed class DragEvent : InputEvent
{
    private DragDropEffects effect;
    internal DragEvent(DragEventKind kind, Point windowPosition, DragData data, DragDropEffects allowed, DragDropEffects effect,
        KeyModifiers modifiers, PointerId? pointerId, Widget? dragSource)
    {
        Kind = kind; WindowPosition = windowPosition; Position = windowPosition; Data = data;
        AllowedEffects = allowed; this.effect = effect; Modifiers = modifiers; PointerId = pointerId; DragSource = dragSource;
    }
    public DragEventKind Kind { get; }
    public Point WindowPosition { get; }
    /// <summary>Position in the receiving widget's local coordinates.</summary>
    public Point Position { get; internal set; }
    /// <summary>For external drags, Enter/Over carry an empty payload; the content arrives with Drop.</summary>
    public DragData Data { get; }
    public DragDropEffects AllowedEffects { get; }
    /// <summary>
    /// The operation this target accepts: None, or exactly one flag contained in <see cref="AllowedEffects"/>.
    /// Pre-set to the preferred allowed effect (Copy while Control is held, otherwise Move, Copy, then Link).
    /// Ignored for Leave.
    /// </summary>
    public DragDropEffects Effect
    {
        get => effect;
        set
        {
            if (value != DragDropEffects.None && (!Enum.IsDefined(value) || value == DragDropEffects.All || (value & AllowedEffects) != value))
                throw new ArgumentOutOfRangeException(nameof(value), "Choose None or a single effect the drag source allows.");
            effect = value;
        }
    }
    public KeyModifiers Modifiers { get; }
    /// <summary>The dragging pointer for in-app drags; null for drags from other applications.</summary>
    public PointerId? PointerId { get; }
    /// <summary>The widget that started an in-app drag; null for external drags.</summary>
    public Widget? DragSource { get; }
    public bool IsExternal => DragSource is null;
}

/// <summary>An in-app drag started with <see cref="InputManager.BeginDrag"/>. Observe <see cref="Completed"/> for the outcome.</summary>
public sealed class DragOperation
{
    private readonly InputManager owner;
    internal DragOperation(InputManager owner, Widget source, DragData data, DragDropEffects allowed, PointerId pointer, Point position)
    {
        this.owner = owner; Source = source; Data = data; AllowedEffects = allowed; PointerId = pointer; Position = position;
    }
    public Widget Source { get; }
    public DragData Data { get; }
    public DragDropEffects AllowedEffects { get; }
    public PointerId PointerId { get; }
    /// <summary>Latest drag position in window coordinates.</summary>
    public Point Position { get; internal set; }
    /// <summary>Drop target currently under the pointer, or null.</summary>
    public Widget? Target { get; internal set; }
    /// <summary>Effect the current target accepts; None when there is no accepting target.</summary>
    public DragDropEffects Effect { get; internal set; }
    public bool IsCompleted { get; private set; }
    /// <summary>Final effect: what the drop target performed, or None after cancellation or rejection.</summary>
    public DragDropEffects Result { get; private set; }
    /// <summary>Raised once on the UI thread after the drop, rejection, or cancellation.</summary>
    public event Action<DragOperation>? Completed;
    /// <summary>Cancel the drag. The current target receives Leave; Result is None. No-op once completed.</summary>
    public void Cancel() => owner.CancelDrag(this);
    internal void Complete(DragDropEffects result)
    {
        IsCompleted = true; Result = result; Effect = result; Target = null;
        Completed?.Invoke(this);
    }
}
