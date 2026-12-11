# ProgressView

[Widget hub](README.md) · [Inherited Widget API](widget.md) · [Full contracts](../api/widgets.md#progressview) · [Slider](slider.md)

`public class ProgressView : Widget` shows how far an operation has gone. It has two modes:

- `Bar` (the default) is a straight track.
- `Ring` is a circle that fills clockwise from the top.

Determinate progress fills to `Value` and animates smoothly between values. Set `IsIndeterminate` for work of unknown length; it then shows a looping activity animation. The view is not focusable or hit-testable.

```csharp
var upload = new ProgressView { Label = "Uploading photos", Description = "12 of 40 files", ShowValueText = true, WidthSizing = SizingMode.Fill };
upload.Value = 30;
upload.Completed += () => status.Content = "Done";

var spinner = new ProgressView(ProgressViewMode.Ring) { IsIndeterminate = true, RingDiameter = 32, Label = "Loading…" };
var steps = new ProgressView { Segments = 5, Maximum = 5, Value = 3 };
var stream = new ProgressView { Value = 35, BufferValue = 70 };
```

## Properties

| Public property | Default / contract |
| --- | --- |
| Mode | `Bar` or `Ring` |
| Value / Minimum / Maximum | 0 / 0 / 100. Value is kept in range. Moving one limit past the other moves the other along |
| Fraction / DisplayedFraction | Progress from 0 to 1, without and with the running animation |
| BufferValue | null. A lighter fill ahead of the value, such as a video's downloaded buffer |
| IsIndeterminate | false. True shows the looping animation and hides the value text |
| State | `Normal`, `Paused`, `Error` or `Success`. Each has its own indicator color. Paused and Error stop an indeterminate animation and show a full track |
| Label / Description | Empty. A bar shows the label above it and the description below it; a ring shows both beside it. The label is also the default accessible name |
| ShowValueText / ValueTextFormatter | false / a whole percentage such as "42%". A bar shows the value at the end of the label row, or after the bar when there is no label. A ring shows it in its middle |
| LabelStyle / ValueTextStyle / DescriptionStyle / Spacing | 14-unit weight 600 / 13-unit grey / 12-unit grey / 6 |
| Orientation / IsDirectionReversed | Horizontal / false. A vertical bar fills from the bottom. Reversed fills a bar from the other end and turns a ring counterclockwise |
| BarThickness / PreferredLength / TrackRadii | 6 / 200 (the length when the size is not set) / null (a pill) |
| RingDiameter / RingThickness / RingStartAngle / RoundCaps | 40 / 4 / −90 (the top) / true |
| Segments / SegmentGap | 0 (continuous) / 3. Splits the track into equal steps, for step and battery indicators |
| TrackColor / IndicatorColor / BufferColor | RGB(226,230,237) / RGB(52,89,160) / RGB(160,180,218). Every color accepts a gradient, such as `Gradient.Horizontal(a, b)` or `Gradient.Sweep(...)` for a ring |
| PausedColor / ErrorColor / SuccessColor / ActiveIndicatorColor | Amber / red / green / the color for the current State |
| DisabledOpacity | 0.45 |
| IsAnimated / ValueAnimationDuration / AnimationEasing | true / 250 ms / `Easing.CubicOut`. With IsAnimated false, values jump, and an indeterminate view shows a still, full track (for reduced motion) |
| IndeterminateDuration / IsIndeterminateAnimating | 1.6 s per loop / whether the loop is running |
| TrackBounds | The track (a ring's square) in local coordinates |

Events:

- `ValueChanged`
- `Completed`, raised when Value reaches Maximum

`OnValueChanged` and `OnCompleted` run first.

## Accessibility

The automatic role is `ProgressBar`, and `Label` is the default name. The value is the formatted value text, or "Busy" while indeterminate. A State other than Normal is appended, as in "42% (Error)".

Run `dotnet run --project samples/Swealium.Sample -c Release -- --splitter-demo` to see bars and rings in every style.
