# Windows, controls, and events

[Documentation index](README.md) · [Contracts](api/windowing.md) · [Signatures](api/reference.md#swealium-swealiumwindow)

![Independent windows and an owned hierarchy, with child-first destruction](images/window-ownership.svg)

## Independent and owned windows

Inside Run, create an independent window with SwealiumApplication.CreateWindow(options). Constructing a SwealiumWindow subclass inside the session also registers it. Closing the original window does not end the app while another independent window remains.

Create an owned child with owner.CreateChild(options), or pass owner to the window constructor. This creates a separate OS-owned window, not an embedded widget. Native ownership is set during creation. Owner is immutable; close and recreate to use another owner.

```csharp
var editor = SwealiumApplication.CreateWindow(new()
{
    Title = "Editor", Width = 900, Height = 600
});
var tools = editor.CreateChild(new()
{
    Title = "Tools", Width = 320, Height = 400, ShowInTaskbar = false
});
```

An owner cannot be disposed while it or a descendant is rendering. Use RequestClose from drawing callbacks. Destroying an owner forcibly destroys descendants first; their close vetoes do not keep native children alive after their owner.

## Requested versus observed geometry

Position and Size get current native integer geometry. Setters request OS changes; compositor policies may deny/adjust/delay them. ClientSize is the cached logical viewport used by layout. PixelSize is physical drawable size. Do not confuse PixelDensity with widget scale coordinates or persist physical dimensions as logical sizes.

MinimumSize/MaximumSize use logical integers; zero means no constraint on that axis. A nonzero maximum below the minimum is rejected. To change both sides of an existing constraint range, loosen the blocking bound first.

```csharp
editor.MinimumSize = new(400, 300);
editor.MaximumSize = new(1600, 1200);
editor.Size = new(1024, 720);
editor.Center();
```

Center requests primary-display centering, not owner-relative centering. Wayland and other managers can restrict absolute positioning.

## Icon and display

`SetIcon(bitmap)` sets the window's icon, and `Display` reports the monitor showing most of the window. See [Native platform services](platform-services.md) for displays, the screen pointer and work areas.

## State and behavior

Use Show/Hide or IsVisible to map/unmap a window. Hiding is not closing: a hidden window keeps Run alive. Activate shows the window and requests OS activation; a manager may reject focus stealing. Activating a blocked modal owner is rejected.

Minimize, Maximize, Restore, State, and IsFullscreen submit native state requests. Restore also leaves fullscreen. State reads native flags with priority Minimized, Fullscreen, Maximized, Normal.

Resizable, Borderless, AlwaysOnTop, Focusable, MouseGrabbed, KeyboardGrabbed, and Opacity have native setters. Unsupported features throw InvalidOperationException with SDL's error. Do not use input grabbing as a substitute for framework pointer capture. ShowInTaskbar and HighPixelDensity are read-only after creation in this API; set them in WindowOptions.

Flags is an observed snapshot of Swealium enum values, not an SDL bitmask to feed into native APIs. HasFocus/HasMouseFocus track focus events. IsVisible/IsMinimized/IsMaximized/IsOccluded and the control getters query native flags.

## Window events and subclassing

```csharp
editor.FocusChanged += focused => Console.WriteLine($"Focused: {focused}");
editor.Resized += logical => Console.WriteLine($"Logical client: {logical}");
editor.PixelSizeChanged += pixels => Console.WriteLine($"Pixels: {pixels}");
editor.Closing += e =>
{
    if (MessageBox.Confirm("Close", "Close this editor?", editor) != DialogResult.Yes)
        e.Cancel = true;
};
```

Focus loss, hiding, and minimize notifications cancel framework interaction before window event callbacks. Repeated identical focus, mouse-focus, visibility, and state transitions are suppressed. Move/resize events carry the native notification payload; a live getter can already reflect a newer requested geometry if multiple changes were queued.

Subclass hooks include parameterless OnFocusChanged/OnMouseFocusChanged and typed hooks for geometry/state/display notifications. Call base to preserve event subscribers. OnPaint is behind the visual tree; overriding it does not replace widget rendering.

```csharp
public sealed class EditorWindow : SwealiumWindow
{
    public EditorWindow() : base(new WindowOptions { Title = "Editor" }) { }
    protected override void OnFocusChanged()
    {
        base.OnFocusChanged();
        Console.WriteLine($"Editor active: {HasFocus}");
    }
}
```

Do not invoke virtual hooks as synthetic native-state setters. Their base implementations raise events; they do not change OS state. Use the control API.

## Closing and session shutdown

RequestClose raises Closing unless already closing/requested. Cancel=true leaves the window alive. Closed occurs once after native teardown and unregistering. Dispose bypasses cancellation and is idempotent.

Exit and SDL's global quit event request close on the current snapshot of all windows; close handlers may veto. Closing the last registered window ends the session after pending UI callbacks are processed. Applications should avoid creating replacement windows from shutdown handlers unless that is intentional.

See [dialogs](dialogs.md) for owner blocking and task completion, and [native interop](native-interop.md) for IDs/handles.


## Custom chrome and docking

A borderless window (`WindowOptions.Borderless = true`) draws its own title bar. Mark areas with `Widget.WindowHitRegion`, or use the ready-made [TitleBar](widgets/title-bar.md) and [WindowDragHandle](widgets/window-drag-handle.md) widgets:

| Region | Meaning to the OS |
| --- | --- |
| Inherit (default) | The parent's region. Focusable widgets (buttons, text boxes) are always Client, so controls inside a title bar keep working |
| Client | Normal input |
| Caption | Pressing drags the window natively, with the platform's snapping and double-click maximize |
| ResizeTop, ResizeBottomRight, ... | Pressing resizes from that edge or corner |

Borderless resizable windows get resize borders `ResizeBorderThickness` (6) wide on every edge, turned off while maximized. `HitTestOverride` can decide any point, and `HitTestRegion(point)` reports what a point resolves to. `SupportsNativeHitTest` is false where the platform has no native regions (mobile); `WindowDragHandle` then falls back to managed moves.

**Managed moves for docking.** `BeginMove(grabPoint)` makes Swealium move the window with the pointer while the primary button stays down, polling the global pointer each frame. Each step raises `Moving` with `TargetWindow`, the front-most other application window under the pointer, and `TargetPoint` in its client coordinates, so a docking layout can highlight drop zones; `MoveCompleted` fires on release, where you dock or leave the window floating. `CancelMove()` puts the window back. To tear a panel off, create the new window while the button is still down, move the panel into it, and call its `BeginMove`:

```csharp
header.DragStarting += e =>
{
    e.Cancel = true; // do not move the main window
    dock.Children.Remove(panel);
    var floating = main.CreateChild(new() { Borderless = true, Width = 260, Height = 300, ShowInTaskbar = false });
    floating.Content = panel;
    floating.Moving += m => dropZone.IsVisible = m.TargetWindow == main && dock.TransformedBounds.Contains(m.TargetPoint);
    floating.MoveCompleted += m =>
    {
        dropZone.IsVisible = false;
        if (m.TargetWindow != main || !dock.TransformedBounds.Contains(m.TargetPoint)) return;
        floating.Content = null;
        dock.Children.Add(panel);
        floating.RequestClose();
    };
    floating.BeginMove();
};
```

`SwealiumApplication.WindowAt(screenPoint, except)` finds the window under any screen point, `WindowsInActivationOrder` lists windows front to back by activation (the OS's true stacking order is not portable), and `ActiveWindow` is the focused one. `ScreenBounds`, `PointToScreen` and `PointFromScreen` convert between client and screen coordinates. Wayland does not let applications position windows, so managed moves do nothing there; native Caption regions still work.

Inside a window, a [Splitter](widgets/splitter.md) gives docked panels resizable, collapsible edges, and `GetSizes`/`SetSizes` save the layout. For a complete docking workspace, [DockLayout](widgets/dock-layout.md) builds on these moves: its floating windows use a managed `TitleBar`, so dragging one shows drop guides in the window under the pointer.

`WindowOptions.StartupLocation` places a new window at the screen center or centered over its owner; dialogs opened with `ShowDialog` center over their owner by default. Run `dotnet run --project samples/Swealium.Sample -c Release -- --window-demo` for a borderless window with a title bar, menus in it, and a panel that tears off and docks back.
