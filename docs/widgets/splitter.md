# Splitter

[Widget hub](README.md) · [Inherited Container API](container.md) · [Full contracts](../api/widgets.md#splitter) · [Grid](grid.md)

`public class Splitter : Container` lays out panes side by side, or stacked when vertical, with a draggable divider between each pair. Use it for IDE-style layouts, master-detail views, resizable sidebars and docking areas. Constructor defaults: Layout=Absolute, Orientation=Horizontal. The splitter manages its own `Children`, so add content through `Panes`.

```csharp
var columns = new Splitter { WidthSizing = SizingMode.Fill, HeightSizing = SizingMode.Fill };
var explorer = columns.Panes.Add(explorerPanel, GridLength.Fixed(220));
explorer.MinSize = 140; explorer.IsCollapsible = true;
columns.Panes.Add(editor);                                   // Fraction(1): takes the rest
var output = new Splitter(Orientation.Vertical, editorArea, outputPanel);
output.Panes[1].Length = GridLength.Fixed(150);              // splitters nest
columns.PaneCollapsed += pane => Log("Collapsed");
```

## Panes

`SplitterPane` is a plain class. Its members:

- `Content` is any widget, stretched to fill the pane.
- `Length` (a [`GridLength`](grid.md)) sets the starting size and the size `ResetSizes` returns to:
  - `Fixed(px)` is a set length.
  - `Content` uses the content's desired size.
  - `Fraction(weight)` shares the space the other panes leave.
- `MinSize` and `MaxSize` limit dragging.
- `IsResizable = false` locks the pane, so the dividers on both of its sides stop moving.
- `IsCollapsible`, `IsCollapsed` and `CollapsedSize` control collapsing.
- `ActualSize` and `Bounds` are available after layout.

When the splitter itself resizes, only Fraction panes grow or shrink, by weight, so a fixed sidebar keeps its width. If no Fraction pane can absorb the change, all panes scale proportionally. `Panes` is a `SplitterPaneCollection`, which rejects null and panes that already belong to a splitter.

## Properties

| Public property | Default / contract |
| --- | --- |
| Orientation | `Horizontal` (panes left to right, vertical dividers) or `Vertical` (stacked) |
| DividerThickness / DividerHitExtent | 6 / 4. The hit extent adds a grab area on each side, over the panes' edges |
| DividerColor / DividerHoverColor / DividerDraggingColor / DividerDisabledColor / DividerRadii | RGB(228,232,238) / RGB(196,210,236) / RGB(52,89,160) / RGB(238,240,244) / square |
| GripStyle / GripColor / GripDraggingColor / GripLength | `Dots` (or `Line`, `None`) / RGB(128,136,150) / White / 18 |
| FocusColor | RGB(52,89,160): the ring around a divider focused with Tab |
| IsLiveResize / PreviewColor | true. False draws a preview line while dragging and resizes once on release |
| DoubleClickAction | `ResetSizes` (or `ToggleCollapse`, `None`) |
| KeyboardStep / LargeKeyboardStep | 10 / 50 logical pixels |
| CollapseThreshold | 8: a collapsible pane dragged below this, or below half its MinSize if that is larger, collapses |
| DividerCount / IsResizing / ResizingDividerIndex | Read-only state |

Methods:

| Method | What it does |
| --- | --- |
| `GetSizes()` / `SetSizes(params float[])` | Save and restore a layout. A collapsed pane reports the size it returns to |
| `ResetSizes()` | Returns every pane to the size its `Length` asks for |
| `MoveDivider(index, delta)` | Moves a divider as a drag would |
| `Collapse(pane)` / `Expand(pane)` / `ToggleCollapse(pane)` | Collapses or restores a pane. The neighbor takes or gives back the space |
| `CanResize(index)` | Whether a divider can move |
| `GetDividerBounds(index)` | The divider's visible bar |
| `CancelResize()` | Ends a drag in progress |

Events:

- `ResizeStarting` (`SplitterResizeStartingEvent` with `DividerIndex` and `Cancel`)
- `ResizeCompleted` (`SplitterResizeCompletedEvent` with `IsCanceled`)
- `SizesChanged`
- `PaneCollapsed` and `PaneExpanded`

Override `DrawDivider(context, band, state, index)` for a custom look (`SplitterDividerState`: Hovered, Dragging, Focused, Disabled).

## Interaction

**Pointer:**

- Dragging a divider resizes only the two panes beside it, within their limits.
- A collapsible pane snaps shut when dragged small, and opens again when dragged back out.
- Escape cancels a drag and puts the panes back.
- Dividers show a resize cursor.

**Keyboard:** dividers are Tab stops between the panes. On a focused divider:

- The arrow keys along the splitter's axis move it by KeyboardStep, or LargeKeyboardStep with Shift.
- Home and End move it to the limits, collapsing a collapsible pane.
- Enter collapses or restores the collapsible pane beside it (the one before it first).

Pressing a divider focuses it without drawing the focus ring. If a collapsed pane held keyboard focus, focus moves to its divider.

## Accessibility

Each divider has the `Separator` role and is named "Pane divider N". Its value is the first pane's share of the two panes beside it, such as "35%". `SetValue` accepts a percentage, and `Invoke` collapses or restores a pane.

Run `dotnet run --project samples/Swealium.Sample -c Release -- --splitter-demo` for an IDE-style layout with nested, collapsible splitters.
