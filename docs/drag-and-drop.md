# Drag and drop

[Documentation index](README.md) · [Input](input.md) · [Input contracts](api/input.md#drag-and-drop)

Swealium has one drag-and-drop model for two kinds of drags:

- **In-app drags** that you start from a widget — reordering a list, moving cards between columns, dragging a colour swatch onto a shape. They carry any .NET object and work with the mouse, a pen, or a finger.
- **External drags** of files or text from another application, such as a file manager or a browser. Swealium receives them through SDL and delivers them through the same events.

Drop targets do not need to know which kind of drag they are handling, though they can check `DragEvent.IsExternal`.

## Accepting drops

Set `AllowDrop` on a widget and handle `DragInput`. While a drag moves, the target is the nearest `AllowDrop` widget (self or ancestor) under the pointer that can currently receive input. The target receives:

| Kind | When | What to do |
| --- | --- | --- |
| `Enter` | The drag arrives over this target | Inspect `Data`; set `Effect` to accept or `None` to refuse; start highlighting |
| `Over` | Every move while over the target, and when modifier keys change | Update `Effect` if it depends on position or keys |
| `Leave` | The drag leaves, is cancelled, or ends over a refusing target | Remove highlighting |
| `Drop` | The user releases over this target and the last `Effect` was not `None` | Perform the operation; optionally change `Effect` to what you actually did |

```csharp
var bin = new Container { AllowDrop = true, Background = idle };
bin.DragInput += e =>
{
    switch (e.Kind)
    {
        case DragEventKind.Enter or DragEventKind.Over:
            e.Effect = e.Data.TryGetValue<Document>(out _) ? DragDropEffects.Move : DragDropEffects.None;
            bin.Background = e.Effect == DragDropEffects.None ? idle : highlighted;
            break;
        case DragEventKind.Leave:
            bin.Background = idle;
            break;
        case DragEventKind.Drop:
            bin.Background = idle;
            if (e.Data.TryGetValue<Document>(out var document)) Delete(document);
            break;
    }
};
```

Events go only to the drop target; they do not bubble. `Position` is in the target's local coordinates and `WindowPosition` in window coordinates. A child that does not set `AllowDrop` is part of its target ancestor, so a whole panel can be one drop zone. Setting `AllowDrop` on the window's root widget gives you a window-wide fallback.

## Effects

The source states what it permits (`AllowedEffects`) and the target picks one: `Copy`, `Move`, `Link`, or `None`. `Effect` must be `None` or a single flag the source allows; anything else throws `ArgumentOutOfRangeException`.

Each event starts with a sensible suggestion: `Copy` while Control is held (when allowed), otherwise `Move`, then `Copy`, then `Link`. For in-app mouse drags the cursor follows the accepted effect — copy, grabbing hand for move, alias for link, and "no drop" when nothing accepts.

## Starting a drag

Begin a drag from a pointer handler once the pointer has moved a few units, so that taps and clicks still work:

```csharp
Point? pressedAt = null;
card.PointerInput += e =>
{
    if (e.Kind == PointerEventKind.Down && e.Button == PointerButton.Primary) pressedAt = e.WindowPosition;
    if (e.Kind is PointerEventKind.Up or PointerEventKind.Cancel) pressedAt = null;
    if (e.Kind != PointerEventKind.Move || pressedAt is not { } start) return;
    float dx = e.WindowPosition.X - start.X, dy = e.WindowPosition.Y - start.Y;
    if (dx * dx + dy * dy < 64) return;            // 8-unit threshold
    pressedAt = null;

    if (card.TryBeginDrag(new DragData { Value = task, Text = task.Title }, DragDropEffects.Move, e.PointerId, out var drag))
    {
        card.Opacity = .5f;
        drag.Completed += op =>
        {
            card.Opacity = 1;
            if (op.Result == DragDropEffects.Move) tasks.Remove(task);
        };
    }
};
```

When a drag starts, the pointer's capture is cancelled: the source receives a `Cancel` pointer event and no click follows. From then on that pointer drives drag events instead of ordinary pointer input. Other pointers, the keyboard, and other widgets keep working.

`Widget.TryBeginDrag` finds the input tree the widget belongs to and returns false if no drag can start — another drag is already active, the pointer is no longer pressed, or the widget is disabled or detached. `InputManager.BeginDrag(source, data, effects, pointerId)` does the same but throws, which suits code that has already checked.

## Finishing and cancelling

The drag ends when the pointer is released. `DragOperation.Completed` fires once, with `Result` set to the drop target's final `Effect`, or `None` if the drag was refused or cancelled. Read `Result` to decide whether the source should, for example, remove a moved item.

A drag is cancelled — the current target receives `Leave` and `Result` is `None` — when the user presses **Escape**, when you call `DragOperation.Cancel()`, when the pointer is cancelled (window deactivation, root replacement, `InputManager.Cancel()`), or when a touch is interrupted.

`InputManager.CurrentDrag` exposes the drag in progress, including its current `Target`, accepted `Effect`, and `Position`.

## Payloads

`DragData` is immutable:

| Property | Use |
| --- | --- |
| `Value` | Any in-process object. `TryGetValue<T>(out value)` checks its type. Never leaves the app. |
| `Text` | Plain text. Set it alongside `Value` so text-aware targets can accept the drag. |
| `Files` | File paths (or platform URIs) from external drops. Never null. |
| `SourceApplication` | The external source app, when the platform reports one. |
| `HasText`, `HasFiles`, `IsEmpty` | Convenience checks. |

## Files and text from other applications

When the user drags files or text from another application over a window, Swealium delivers `Enter`, `Over`, and `Leave` as the drag moves, then `Drop` with the content. **The content is only available at `Drop`**: operating systems do not hand it to SDL earlier, so `Data` is empty during `Enter`/`Over`. Accept optimistically and validate the files on drop:

```csharp
window.Content!.AllowDrop = true;
window.Content.DragInput += e =>
{
    if (!e.IsExternal) { e.Effect = DragDropEffects.None; return; }
    if (e.Kind == DragEventKind.Drop)
        foreach (string path in e.Data.Files.Where(p => p.EndsWith(".png", StringComparison.OrdinalIgnoreCase)))
            OpenImage(path);
};
```

External drags always offer `Copy`; the operating system decides what happens to the original. A target that refuses (sets `Effect = None`) receives `Leave` instead of `Drop`. Windows blocked by a modal dialog ignore drops. Platforms differ in how often they report positions: Windows and X11 report them continuously, while some others report only the final drop location. Code that relies only on `Drop` works everywhere.

Custom hosts that receive OS drags another way can feed them in with `InputManager.ProcessExternalDrag(kind, windowPosition, data)`.

## Try it

`dotnet run --project samples/Swealium.Sample -- --mobile-demo` opens a task board: drag cards between the columns with the mouse or a touch screen, and drop files from your desktop anywhere in the window.
