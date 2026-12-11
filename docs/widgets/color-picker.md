# ColorPicker

[Widget hub](README.md) · [Inherited Container API](container.md) · [Full contracts](../api/widgets.md#colorpicker) · [Colors and gradients](../api/graphics.md#color-hsv-and-hex)

`public class ColorPicker : Container` edits a [`Color`](../api/graphics.md#color-hsv-and-hex). It is built from public parts:

- a saturation/brightness `Spectrum`
- a `HueSlider` and an `AlphaSlider`
- a `Preview`
- a `HexBox`
- an optional row of `Swatches`

Every part is a normal widget that you can restyle or hide. `ColorSpectrum` and `ColorChannelSlider` also work on their own. Defaults: vertical layout, Gap=10, Padding=4, initial color RGB(53,107,161).

```csharp
var picker = new ColorPicker { Color = theme.Accent, PreviousColor = theme.Accent };
foreach (var hex in new[] { "#E53935", "#43A047", "#1E88E5" }) picker.Swatches.Add(Color.ParseHex(hex));
picker.ColorChanged += () => theme.Accent = picker.Color;
```

| Public member | Default / contract |
| --- | --- |
| Color | The chosen 8-bit color. Assigning a gray keeps the current hue |
| HsvColor | The same color as [HsvColor](../api/graphics.md#color-hsv-and-hex), with full precision and a hue that survives grays |
| ColorChanged | Raised for every change (protected `OnColorChanged(old, new)` runs when the 8-bit color changes) |
| PreviousColor | null. When set, the preview shows it beside the new color; clicking the preview restores it |
| IsAlphaEnabled | true. False hides the alpha slider, formats hex without alpha and keeps colors opaque |
| IsSpectrumVisible / IsHueSliderVisible / IsPreviewVisible / IsHexInputVisible | true |
| Swatches | Empty `ObservableCollection<Color>`; a non-empty collection shows a wrapping row of clickable swatches |
| SwatchSize / SwatchRadii | 22 / 4 |
| SwatchSelectionColor / SwatchBorderColor | RGB(52,89,160) ring on the swatch matching the color / RGBA(0,0,0,40) |
| Spectrum / HueSlider / AlphaSlider / Preview / HexBox | The parts. HexBox is a [TextBox](text-box.md) that commits on Enter or when it loses focus; invalid text reverts |

## The parts

`ColorSpectrum` shows saturation horizontally and brightness vertically for the current hue. It is drawn with two [gradients](../gradients.md). Drag anywhere, or use the arrow keys: 1% per press, 10% with Shift. The whole rectangle (plus half a thumb around it) responds, so the rounded corners never cut off the extremes. It has `Color` (HsvColor), `ColorChanged`, `ThumbSize` (16), `BorderColor` and `ThumbCenter`.

`ColorChannelSlider` edits one `ColorChannel`:

- **Hue:** 0–360.
- **Saturation, Value and Alpha:** 0–1.
- **Red, Green and Blue:** 0–255.

Its track shows that channel's gradient, over a checkerboard for alpha. Arrow keys change it by 1 (degree, percent or level), or by 10 with Shift, and Home/End jump to the ends. It has `Channel`, `Color`, `Value`, `Maximum`, `TrackHeight` (12) and `ThumbSize` (18). To build an RGB editor, add three channel sliders that share one color:

```csharp
var red = new ColorChannelSlider { Channel = ColorChannel.Red };
red.ColorChanged += () => picker.HsvColor = red.Color;
picker.ColorChanged += () => red.Color = picker.HsvColor;
```

## Accessibility

The picker is a Group. The spectrum reports its saturation and brightness as its value. The channel sliders are `Slider` nodes named "Hue" and "Alpha", which accept `SetValue` (a number, or a percentage for 0–1 channels). The hex box is named "Hex", and swatches are buttons named by their hex code.
