# Slider

[Widget hub](README.md) · [Inherited Widget API](widget.md) · [Full contracts](../api/widgets.md#slider) · [ToggleSwitch](toggle-switch.md)

`public class Slider : Widget` picks a number from a range by dragging a thumb along a track. Constructor defaults: IsFocusable=true, Padding=2, Radii=4, FocusStroke=2-unit RGB(60,110,220), Cursor=Pointer.

```csharp
var volume = new Slider { Minimum = 0, Maximum = 100, Value = 40, WidthSizing = SizingMode.Fill };
volume.ValueChanged += () => player.Volume = volume.Value / 100;
```

| Public property | Default / contract |
| --- | --- |
| Minimum / Maximum | 0 / 100; finite. Moving one past the other moves both. The value is re-coerced |
| Value | 0; clamped to the range and snapped. Changes raise `ValueChanged` (protected `OnValueChanged(old, new)` runs first) |
| StepFrequency | 1; values snap to Minimum + n × StepFrequency. 0 allows any value. Maximum is always reachable |
| SmallChange / LargeChange | 1 / 10; arrow keys and wheel / Page Up/Down and track presses. A step always moves at least one interval |
| TickFrequency / TickPlacement | 0 (none) / `None`; `Before`, `After`, `Both` draw tick lines beside the track, `Inline` draws dots on it |
| SnapsToTicks | false; when true and TickFrequency is positive, values snap to ticks instead of StepFrequency |
| Orientation | `Horizontal`; `Vertical` grows upward |
| IsDirectionReversed | false; Minimum on the right (horizontal) or top (vertical) |
| IsMoveToPointEnabled | true; a track press jumps there and starts dragging. False steps by LargeChange toward the press |
| IsWheelEnabled | false, so scrolling a page is not hijacked |
| IsThumbToolTipEnabled | true; a value bubble follows the thumb while dragging, drawn in a [popup](popup.md) so it is never clipped. Set false to show no bubble (it closes immediately if already showing) |
| ValueFormatter | Up to two decimals in the current culture; used by the bubble and as the accessibility value |
| ToolTipStyle / ToolTipBackground | 12-unit white text / RGBA(38,42,52,235) |
| PreferredLength | 160; length along the track when the layout does not stretch it |
| TrackThickness / TrackRadii | 4 / null = pill |
| ThumbSize / ThumbRadii / ThumbBorderThickness | 20 / null = circle / 2 |
| TickLength | 5 |
| TrackColor / FillColor / HoverFillColor | RGB(208,213,222) / RGB(52,89,160) / RGB(65,111,193). The fill runs from the track's Minimum edge to the thumb center; Transparent hides it |
| ThumbColor / PressedThumbColor | White / RGB(226,233,246) |
| ThumbBorderColor / HoverThumbBorderColor | RGB(52,89,160) / RGB(65,111,193) |
| TickColor / DisabledOpacity | RGB(140,147,160) / 0.45 |
| NormalizedValue / IsDragging / IsToolTipOpen | Read-only |
| TrackBounds / ThumbBounds | Read-only local rectangles |

Events: `ValueChanged`, `DragStarted`, `DragCompleted`.

## Interaction

Press the thumb and drag; the grab point is kept, so the thumb does not jump. Press the track to jump there and keep dragging (or step by LargeChange when `IsMoveToPointEnabled` is false). Right/Up increase and Left/Down decrease by SmallChange. Reversing the direction swaps the keys on the slider's own axis. Page Up/Down change by LargeChange and Home/End jump to the ends. Disabled sliders fade by `DisabledOpacity` and ignore input.

```csharp
var opacity = new Slider
{
    Maximum = 1, StepFrequency = 0.01, Value = 0.65,
    TrackThickness = 8, ThumbSize = 24, ThumbRadii = new CornerRadii(6),
    FillColor = new(46, 160, 67), ThumbBorderColor = new(46, 160, 67),
    ValueFormatter = v => v.ToString("P0"),
};
var rating = new Slider { Maximum = 10, TickFrequency = 1, TickPlacement = SliderTickPlacement.After, SnapsToTicks = true };
var quiet = new Slider { IsThumbToolTipEnabled = false }; // no value bubble while dragging
```

## Accessibility

Automatic role is `AccessibilityRole.Slider`, the value is `ValueFormatter(Value)`, and `SetValue` accepts a number in the current or invariant culture. Give it a name with `Accessibility.Name`; see [accessibility](../accessibility.md).

Run `dotnet run --project samples/Swealium.Sample -c Release -- --picker-demo` to try sliders, combo boxes, the date picker and the color picker.
