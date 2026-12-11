# WindowDragHandle

[Widget hub](README.md) · [Inherited Container API](container.md) · [Full contracts](../api/widgets.md#windowdraghandle) · [TitleBar](title-bar.md) · [Windows guide](../windows.md#custom-chrome-and-docking)

`public class WindowDragHandle : Container` is an area that drags its window: a custom title bar, the header of a floating tool window, or the tab strip of a docking panel. It is a horizontal container, so it can hold a title, icons and buttons; focusable children such as buttons and text boxes keep working because they are never part of the drag area.

```csharp
var header = new WindowDragHandle { Mode = WindowDragMode.Managed, Height = 34, WidthSizing = SizingMode.Fill };
header.Children.Add(new Text { Content = "Properties" });
header.DragStarting += e =>
{
    if (!panelIsDocked) return;        // floating: just move its window
    e.Cancel = true;                   // docked: tear the panel off instead
    var floating = main.CreateChild(new() { Borderless = true, Width = 260, Height = 300 });
    dock.Children.Remove(panel);
    floating.Content = panel;
    floating.BeginMove();              // keeps following the pointer while the button is down
};
```

| Public property | Default / contract |
| --- | --- |
| Mode | `System`: the operating system drags the window (snapping, double-click maximize), falling back to Managed where native regions are unavailable. `Managed`: Swealium moves the window with `SwealiumWindow.BeginMove` and reports each step with the window under the pointer |
| DragThreshold | 4 (≥ 0): pointer travel before a managed drag starts, so clicks still work |
| DoubleClickMaximizes | true: double-click toggles maximize on a resizable window (managed mode; system mode follows the OS) |
| IsDragEnabled | true |
| IsDragging | Read-only: a managed drag from this handle is moving the window |

`DragStarting(WindowDragStartingEvent)` runs before a managed drag with the start `Position` and `ScreenPoint`; set `Cancel` to keep the window still. To build docking, listen to the floating window's `Moving` and `MoveCompleted` events: `TargetWindow` and `TargetPoint` say which window, and where in it, the pointer is, so you can highlight drop zones and dock on release. The [windows guide](../windows.md#custom-chrome-and-docking) covers hit regions and moves in detail.
