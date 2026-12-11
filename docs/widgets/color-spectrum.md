# ColorSpectrum

[Widget hub](README.md) · [ColorPicker](color-picker.md) · [Full contracts](../api/widgets.md#colorpicker)

`public class ColorSpectrum : Widget` is the color picker's two-dimensional area: saturation runs left to right and brightness (HSV value) bottom to top, for the hue of `Color`. It is drawn with two [gradients](../gradients.md) and can be used on its own. Defaults: IsFocusable=true, Radii=6, ClipToBounds=false (the thumb may overhang), Cursor=Crosshair, MinHeight=40, intrinsic size 160×120, accessible name "Saturation and brightness".

```csharp
var area = new ColorSpectrum { Height = 160, Color = new HsvColor(200, 0.6f, 0.8f) };
area.ColorChanged += () => preview.Background = area.Color.ToColor();
```

| Public member | Default / contract |
| --- | --- |
| Color | HsvColor(0, 1, 1). Changes raise `ColorChanged`; only saturation and value are edited, hue and alpha are kept |
| ThumbSize | 16; finite and positive |
| BorderColor | RGBA(0,0,0,40) |
| ThumbCenter / IsDragging | Read-only |

Drag or click anywhere in the rectangle, or within half a thumb of it, so the rounded corners never cut off the extremes. Arrow keys move by 1%, or 10% with Shift. The accessibility value reads "Saturation N%, brightness N%". See [ColorPicker](color-picker.md#the-parts) for how the parts fit together.
