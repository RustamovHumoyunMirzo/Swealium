# ToggleSwitch

[Widget hub](README.md) · [Inherited Widget API](widget.md) · [Full contracts](../api/widgets.md#toggleswitch) · [CheckBox](check-box.md)

`public class ToggleSwitch : Widget` is an on/off switch: a pill-shaped track with a sliding thumb and an optional caption. Use it for settings that take effect immediately, such as "Wi-Fi" or "Dark mode"; use a [CheckBox](check-box.md) when the choice is applied later by a Save or OK button. Constructor defaults: IsFocusable=true, Padding=4, Radii=6, FocusStroke=2-unit RGB(60,110,220), Cursor=Pointer.

```csharp
var wifi = new ToggleSwitch { Text = "Wi-Fi", IsOn = true };
wifi.Toggled += () => network.SetWifi(wifi.IsOn);
settings.Children.Add(wifi);
```

| Public property | Default / contract |
| --- | --- |
| IsOn | false. Assigning a different value animates the thumb and raises `Toggled` (protected `OnToggled()` runs first) |
| Text | "" (switch only); caption beside the track; null rejected |
| OnText / OffText | "" / ""; optional state text after the caption, such as "On"/"Off". Measuring reserves the wider one so layout does not shift |
| Style / FontSize / Foreground | Default TextStyle; FontSize/Foreground are aliases into Style |
| LabelPlacement | `After` (track then caption) or `Before` (caption, then the track at the right edge) |
| Spacing | 10; gap between track and caption |
| TrackWidth / TrackHeight | 44 / 24; finite and positive |
| TrackRadii | null = pill (half the track height) |
| ThumbSize | null = TrackHeight − 2 × ThumbInset |
| ThumbInset | 3; gap between thumb and track edge |
| ThumbRadii | null = circle (capsule while stretched) |
| PressedThumbGrowth | 4; the thumb widens by this much while pressed or dragged. 0 disables |
| BorderThickness | 1.5; 0 draws no border |
| OffTrackColor / OnTrackColor | White / RGB(52,89,160) |
| HoverOffTrackColor / HoverOnTrackColor | RGB(240,243,248) / RGB(65,111,193) |
| OffBorderColor / OnBorderColor | RGB(120,130,145) / RGB(52,89,160) |
| OffThumbColor / OnThumbColor | RGB(95,104,118) / White |
| DisabledOpacity | 0.45; multiplies the alpha of every color while disabled |
| IsAnimated | true; false snaps between states |
| AnimationDuration | 180 ms; zero snaps |
| AnimationEasing | `Easing.CubicOut`; any `Func<double,double>` from [Easing](../animation.md) or your own |
| ThumbPosition | Read-only 0 (off) to 1 (on), including animation and dragging |
| IsAnimating / IsDragging / IsPressed | Read-only interaction state |
| TrackBounds / ThumbBounds | Read-only local rectangles |

`Toggle()` flips the state exactly like user activation.

## Interaction

Click or tap anywhere on the control to toggle it. The thumb can also be dragged: once the pointer moves 4 units horizontally the thumb follows it, and on release the switch turns on if the thumb is past the middle and off otherwise. A drag that ends on the same side springs back without toggling, and a drag never also counts as a click. Space and Enter toggle the focused switch (on key-up, ignoring auto-repeat). Disabled switches fade by `DisabledOpacity` and ignore input.

## Animation

When `IsOn` changes — from input or code — the thumb slides and the track, border and thumb colors blend between their off and on values over `AnimationDuration` using `AnimationEasing`. Changing the state again mid-flight continues from wherever the thumb is. Set `IsAnimated = false` (for example to honour a "reduce motion" preference) and the switch changes instantly.

```csharp
var compact = new ToggleSwitch
{
    Text = "Reduce motion",
    TrackWidth = 36, TrackHeight = 20, ThumbInset = 2,
    OnTrackColor = new(46, 160, 67), OnBorderColor = new(46, 160, 67),
    AnimationDuration = TimeSpan.FromMilliseconds(120), AnimationEasing = Easing.QuadraticOut,
};
compact.Toggled += () => compact.IsAnimated = !compact.IsOn;
```

## Layout and drawing

Intrinsic content size is the track alone when there is no caption, otherwise `TrackWidth + Spacing + caption width` by `max(TrackHeight, caption height)`, plus Padding. The track is vertically centered. Override `Draw` for a different look; the input behavior stays in the base hooks.

## Accessibility

Automatic role is `AccessibilityRole.Switch`, the caption is the default name, `AccessibilityState.Checked` is set while on, and `Invoke` toggles it. See [accessibility](../accessibility.md).

Run `dotnet run --project samples/Swealium.Sample -c Release -- --input-demo` to try switches, input types, and the number spinner.
