# RenderSurface

[Widget hub](README.md) · [Inherited Widget API](widget.md) · [Full contracts](../api/widgets.md#rendersurface) · [Render surfaces guide](../render-surfaces.md) · [DrawingCanvas](drawing-canvas.md)

`public partial class RenderSurface : Widget, IDisposable` is a low-level rendering surface: a rectangle whose pixels you produce yourself and Swealium presents like an image. Use it for game views, video, camera previews, 3D viewports, emulators, plots rendered by native libraries, or anything that draws faster with its own renderer than through widgets. For ordinary custom drawing, [DrawingCanvas](drawing-canvas.md) is simpler.

There are four ways to produce pixels, chosen with `Mode`:

| Mode | You provide | Best for |
| --- | --- | --- |
| `RenderTexture` (default) | Drawing into an offscreen [RenderTexture](../render-surfaces.md#rendertexture) with a `DrawingContext` or native GPU code | Custom 2D scenes, native OpenGL rendering |
| `SharedTexture` | A GPU texture you own, described by a `GpuTextureDescriptor` | Zero-copy output from engines, decoders and other GPU libraries |
| `GpuTransfer` | CPU pixel buffers written from any thread, plus the areas that changed | Software renderers and video frames shown through the GPU, partial updates |
| `CpuPixels` | CPU pixel buffers written from any thread | The simplest pixel pushing, on any window |

Every mode works on software-rendered windows too (hardware acceleration off or unavailable). When a mode needs a GPU the window does not have, the surface falls back instead of failing. See [Fallbacks](../render-surfaces.md#fallbacks).

```csharp
var view = new RenderSurface { UpdateMode = RenderSurfaceUpdateMode.Continuous, Height = 240 };
view.Render += e =>
{
    // Pixel coordinates: e.PixelWidth × e.PixelHeight, sharp on high-DPI screens.
    float t = (float)e.Time.TotalSeconds;
    e.Drawing.FillRectangle(new(0, 0, e.PixelWidth, e.PixelHeight), new Color(16, 24, 40));
    e.Drawing.FillEllipse(new(e.PixelWidth / 2f + MathF.Cos(t) * 80 - 20, e.PixelHeight / 2f - 20, 40, 40), new Color(80, 160, 255));
};
root.Children.Add(view);
// Later, when the view is removed: view.Dispose();
```

Pushing pixels from a worker thread:

```csharp
var video = new RenderSurface { Mode = RenderSurfaceMode.CpuPixels, PixelFormat = RenderPixelFormat.Bgra8888, PixelWidth = 1920, PixelHeight = 1080, Stretch = ImageStretch.Uniform };
// On the decoder thread:
if (video.TryLockPixels(TimeSpan.FromMilliseconds(100), out var frame))
    using (frame) decoder.CopyFrameTo(frame.Pixels, frame.Stride);
```

| Public property | Default / contract |
| --- | --- |
| Mode | `RenderTexture`. Changing it re-renders |
| UpdateMode | `OnDemand`: renders after `Invalidate()`, a size or device change, or lost content. `Continuous`: every frame. `Manual`: never; you update the content yourself |
| Resolution | `DevicePixels`: physical pixels of the content area (follows DPI and transforms). `LayoutUnits`: one pixel per layout unit. `Fixed`: `PixelWidth` × `PixelHeight` |
| RenderScale | 1; 0.05–4. Multiplies automatic resolutions; below 1 renders fewer pixels and upscales (dynamic resolution) |
| PixelWidth / PixelHeight | Current size in pixels (0 before the first frame). Setting either switches `Resolution` to `Fixed`; 1–16384 |
| Stretch | `Fill`. `None`, `Uniform` (letterbox) or `UniformToFill` (crop), placed by `HorizontalContentAlignment` / `VerticalContentAlignment` (Center) |
| Interpolation | `Linear`. `Nearest` keeps pixel art and 1:1 inspection sharp; `Cubic` for smooth upscaling |
| Background | Transparent. Drawn behind the image (letterbox bars) and alone while there is no content |
| PreferredSize | 320 × 180, requested from layout when Width/Height are not set |
| PresentMode | `Mailbox` (pixel-buffer modes). `Immediate`: one buffer; `Fifo`: two, the producer waits for each frame to be shown; `Mailbox`: three, the newest frame wins |
| PixelFormat / AlphaMode | `Rgba8888` / `Premultiplied` (pixel-buffer modes). `Bgra8888`, `Unpremultiplied` and `Opaque` are also accepted |
| Texture | The RenderTexture-mode target. Owned and sized automatically by default; assign your own to share or keep it (borrowed, never resized or disposed) |
| DepthStencil | false. Give the owned texture a depth-stencil buffer for native 3D rendering |
| Status / StatusMessage | `NoContent` until something is shown, then `Ready`, `Fallback`, `Unsupported` or `Error`, with a plain explanation when not Ready. `StatusChanged` reports changes |
| EffectiveMode / ActiveBackend | The mode and graphics backend the last frame actually used |
| FrameNumber | Number of renders so far |
| SharedTexture | The shared texture requested with `SetSharedTexture`, or null |
| NativeHandle / NativeApi | Opaque handle and C function table for native code; see [C API](../render-surfaces.md#c-api) |

The `Render` event receives `RenderSurfaceRenderEventArgs`: `Mode`, `Backend`, `PixelWidth`, `PixelHeight`, `PixelScale`, `FrameNumber`, `Time`, `Delta`, `IsContentLost` (redraw everything), and depending on the mode `Drawing` and `BeginNativeRendering()` (RenderTexture), `Pixels` (pixel-buffer modes) or `NativeFrame` (device information). `RequestNextFrame()` keeps an OnDemand surface animating. The arguments are only valid during the event.

Methods: `Invalidate()` (any thread), `TryLockPixels` / `LockPixels` (any thread), `SetSharedTexture` / `ClearSharedTexture` (any thread), `SetNativeRenderCallback` (any thread), `Dispose()`.

The accessibility role is Image; give the surface a `Accessibility.Name` describing what it shows.

Run `dotnet run --project samples/Swealium.Sample -- --render-surface-demo` to see all four modes side by side, including raw OpenGL and a zero-copy shared texture on GPU windows.
