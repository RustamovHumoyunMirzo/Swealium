# ToolTip

[Widget hub](README.md) · [Inherited Container API](container.md) · [Full contracts](../api/widgets.md#tooltip) · [Popup](popup.md)

`public class ToolTip : Container` is the small hint that appears when the pointer rests on a widget. Set it through `Widget.ToolTip`: a string becomes a plain-text tooltip, or assign a `ToolTip` to customize it. Every widget has the property, so you never wrap widgets to add hints.

```csharp
saveButton.ToolTip = "Save the document (Ctrl+S)";

shareButton.ToolTip = new ToolTip("Send a link to this document")
{
    Placement = ToolTipPlacement.Bottom,
    ShowArrow = true,
    InitialShowDelay = TimeSpan.FromMilliseconds(300),
};

var rich = new Container { Gap = 4 };
rich.Children.Add(new Text { Content = "Rich tooltip" });
rich.Children.Add(new Image { Source = preview, Width = 160 });
thumbnail.ToolTip = new ToolTip { Content = rich, Placement = ToolTipPlacement.Right };
```

## When it opens and closes

| Trigger | Behavior |
| --- | --- |
| Mouse rests on the widget | Opens after `InitialShowDelay` (500 ms) without a button held |
| Moving from one tooltip to another | Opens after the short `BetweenShowDelay` (80 ms) if a tooltip closed in the last 600 ms, so scanning a toolbar feels instant |
| Keyboard focus (Tab) | Opens at once next to the widget when `ShowOnKeyboardFocus` is true (default) |
| Touch long-press (600 ms without moving) | Opens at the touch point; the next press closes it |
| Pointer leaves, a press, the wheel, a key | Closes. After a press or key it stays closed until the pointer moves to another widget |
| `ShowDuration` (8 s) passes | Closes; zero keeps it open until the pointer leaves |

The nearest ancestor with an enabled tooltip wins, so a tooltip on a container covers its children. The bubble is not hit-testable: the pointer passes through it. `InputManager.OpenToolTip` returns the open tooltip and `InputManager.CloseToolTip()` closes it. A modal dialog or a window move closes it too.

## Properties

| Public property | Default / contract |
| --- | --- |
| Text / Content | "" / null. Content (any widget) replaces the text. A tooltip with neither never opens |
| Placement | `Pointer` (below the mouse cursor; below the widget when opened from the keyboard), `Top`, `Bottom`, `Left` or `Right`; centered on the widget and flipped when there is no room |
| Spacing / Offset | 6 / (0,0) |
| ShowArrow / ArrowSize | false / 6, an arrow pointing at the widget or pointer |
| TextStyle | 13-unit RGB(245,247,250) |
| Background / BorderColor / BorderThickness / Radii / Padding | RGBA(40,44,54,245) / Transparent / 0 / 6 / 10,6 |
| MaxWidth | 320: text wraps at this width |
| Shadow | A `DropShadow`; set its Color to transparent for none |
| InitialShowDelay / BetweenShowDelay / ShowDuration / FadeDuration | 500 ms / 80 ms / 8 s / 120 ms (≥ 0, else ArgumentOutOfRangeException) |
| ShowOnKeyboardFocus / IsEnabled | true / true (false never opens) |
| IsOpen / PlacementTarget | Read-only |

Methods: `ShowAt(widget)` opens it now next to a widget; `Close()`. Events: `Opening(ToolTipOpeningEvent)` (set `Cancel`, or update the text just before it shows), `Opened`, `Closed`. Override `OnOpening` or `Draw` for a custom bubble.
