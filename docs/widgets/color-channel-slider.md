# ColorChannelSlider

[Widget hub](README.md) · [ColorPicker](color-picker.md) · [Full contracts](../api/widgets.md#colorpicker)

`public class ColorChannelSlider : Widget` edits one channel of a color. Its track shows that channel's gradient, drawn over a checkerboard for alpha. The color picker uses it for hue and alpha; add more to build RGB or HSV editors. Defaults: IsFocusable=true, Radii=6, ClipToBounds=false, Cursor=Pointer, intrinsic size 160×18.

```csharp
var green = new ColorChannelSlider { Channel = ColorChannel.Green, Color = new Color(10, 20, 30).ToHsv() };
green.ColorChanged += () => swatch.Background = green.Color.ToColor();
```

| Public member | Default / contract |
| --- | --- |
| Channel | `Hue` (0–360), `Saturation`/`Value`/`Alpha` (0–1), `Red`/`Green`/`Blue` (0–255); undefined values throw |
| Color | The whole HsvColor; only Channel is edited. Changes raise `ColorChanged` |
| Value / Maximum | The channel in its own units, clamped to 0–Maximum; NaN throws |
| TrackHeight / ThumbSize | 12 / 18; finite and positive |
| ThumbCenter / IsDragging | Read-only |

Click or drag along the track. Arrow keys change it by 1 (degree, percent or level), or by 10 with Shift, and Home/End jump to the ends. The accessibility role is Slider: its value is a percentage for 0–1 channels and a whole number otherwise, and it accepts `SetValue`. Give each slider a name, such as "Red", with `Accessibility.Name`.
