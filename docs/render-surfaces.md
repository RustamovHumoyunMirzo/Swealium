# Render surfaces, render textures and native rendering

[Documentation index](README.md) · [RenderSurface widget](widgets/render-surface.md) · [Graphics contracts](api/graphics.md#rendertexture) · [Rendering settings](rendering.md)

Swealium's widgets draw through a retained tree. Sometimes you need the opposite: a rectangle where your own code, a native library or the GPU decides every pixel. That is what [RenderSurface](widgets/render-surface.md) and `RenderTexture` are for. This guide covers how they work, how they behave on GPU and software windows, threading, and the C API.

## RenderTexture

`RenderTexture` is an offscreen render target, like Unity's RenderTexture or a framebuffer object. Draw into it with a `DrawingContext` in **pixel** coordinates, read it back, or present it with `DrawingContext.DrawRenderTexture` from any widget.

```csharp
using var minimap = new RenderTexture(256, 256);
minimap.Draw(d => world.DrawOverview(d));
// In some widget's Draw:
context.DrawRenderTexture(minimap, new Rect(8, 8, 128, 128), interpolation: BitmapInterpolation.Nearest);
```

Where it lives:

- On a hardware-accelerated window it moves into that window's GPU memory the first time the window draws it. Drawing then happens on the GPU, and native code can render into it through `BeginNativeRendering()`.
- Otherwise it lives in CPU memory.
- It moves between the two as needed and keeps its pixels. If its window closes, it is read back into CPU memory, so it stays usable. Drawing it in a second window moves it there.
- While it is GPU-resident, use it only on the UI thread. `Version` increases whenever the contents change, and `CopyPixels()` and `ToBitmap()` read it back.
- Dispose it to free the memory promptly. An undisposed GPU texture is released at the next frame of its window after it is collected, never on the finalizer thread.

## Modes

| Mode | Data flow | GPU window | Software window |
| --- | --- | --- | --- |
| RenderTexture | Draw / native code → texture → screen | GPU texture, drawn and composited on the GPU | CPU texture |
| SharedTexture | Your GPU texture → screen, no copy | Sampled directly | Falls back to RenderTexture: `Render` draws a substitute |
| GpuTransfer | CPU buffer → upload of changed areas → GPU texture → screen | Uploads only dirty rectangles, only when a new frame arrives | Falls back to CpuPixels |
| CpuPixels | CPU buffer → screen | The buffer is uploaded when drawn | Shown directly |

## Presentation

How the image reaches the screen is controlled separately from where it comes from:

- **Scaling.** `Stretch` (`Fill`, `Uniform` letterboxing, `UniformToFill` cropping, `None`), the two content alignments, and `Interpolation` (`Nearest`, `Linear`, `Cubic`) decide how the image is scaled and placed. `Background` fills the letterbox bars.
- **Resolution.** `Resolution` and `RenderScale` decide how many pixels are rendered. `DevicePixels` tracks DPI and widget transforms. `LayoutUnits` is cheaper on high-DPI screens. `Fixed` suits video, emulators and pixel art. `RenderScale` below 1 gives dynamic resolution.
- **Timing.** `UpdateMode` decides when `Render` runs: `OnDemand`, `Continuous` or `Manual`. An OnDemand surface keeps showing its last frame at no cost.
- **Buffering.** `PresentMode` decides how pixel buffers are queued, using the same three modes as Vulkan:

| PresentMode | Buffers | Producer | Display |
| --- | --- | --- | --- |
| Immediate | 1 | Never waits for the display | May show a frame half-written (tearing) |
| Fifo | 2 | Waits in `TryLockPixels` until the previous frame was shown | Shows every frame, in order |
| Mailbox | 3 | Never waits | Shows the newest finished frame; older unshown frames are dropped |

## Pixel buffers

In `CpuPixels` and `GpuTransfer` modes, lock a buffer, write it, and unlock it to present it. This works from any thread:

```csharp
// Producer thread
while (running)
{
    if (!surface.TryLockPixels(TimeSpan.FromMilliseconds(100), out var buffer)) continue; // no size yet, or busy
    using (buffer)
    {
        if (buffer.BufferAge == 0) RedrawEverything(buffer.Pixels, buffer.Stride);
        else RedrawChanges(buffer.Pixels, buffer.Stride, sinceFrames: buffer.BufferAge);
        buffer.AddDirtyRect(changedArea); // optional; without it the whole buffer counts as changed
    }
}
```

- **Layout.** Rows are `Stride` bytes apart, and the memory starts 64-byte aligned. `PixelFormat` and `AlphaMode` say how the bytes are read.
- **Lifetime.** The memory is valid only until `Unlock()` or `Dispose()`. Set `Present = false` to discard a frame.
- **Buffer age.** `BufferAge` follows EGL's `buffer_age` extension. It counts the frames since this buffer's contents were last presented; 0 means the contents are undefined. Producers that update only part of each frame use it to know how much to repair.
- **Partial uploads.** In GpuTransfer mode, `AddDirtyRect` limits the GPU upload to what changed. Changes from frames dropped by Mailbox are merged in automatically.
- **Using `Render`.** If you prefer to produce pixels on the UI thread, handle `Render`: `e.Pixels` is the locked back buffer, and it is presented after the handler returns.

The size comes from layout unless `Resolution` is `Fixed`, so no buffer exists before the first frame. `PixelSizeChanged` reports changes, and the next lock returns the new size with `BufferAge` 0.

## Native rendering into a texture

In RenderTexture mode, `e.BeginNativeRendering()` hands the texture to native code until the returned object is disposed. Do not draw with `e.Drawing` while it is open; opening `e.Drawing` afterwards starts a new drawing pass.

- **On OpenGL** the frame describes the window's GL context (`Device`), `GetProcAddress` for loading GL functions, and the texture and framebuffer. The framebuffer is already bound, the viewport covers the texture and scissoring is off; other GL state is whatever Skia left, so set what you rely on.
- **Depth and stencil.** Set `DepthStencil = true` to get a depth-stencil buffer for 3D.
- **Orientation.** GL targets have a bottom-left origin, so GL renders upright with its usual conventions.
- **State afterwards.** Swealium resets its own GPU state when you dispose the access object.
- **On software windows** the same call gives you `Pixels` and `Stride` instead, so a CPU renderer works unchanged.

```csharp
surface.Render += e =>
{
    using var access = e.BeginNativeRendering();
    NativeRenderer.Draw(access.Frame); // P/Invoke into your engine with the NativeRenderFrame struct
};
```

## Shared GPU textures

`SetSharedTexture` shows a texture owned by someone else without copying, using a backend-agnostic descriptor:

```csharp
surface.Mode = RenderSurfaceMode.SharedTexture;
surface.SetSharedTexture(GpuTextureDescriptor.OpenGL(textureId, 1280, 720), released: () => engine.DeleteTexture(textureId));
```

- **Backends.** `GpuTextureDescriptor` has factories for OpenGL, Vulkan, Metal and Direct3D 12, and its fields map directly onto Skia's backend textures. A texture is shown when its backend matches the window's. Swealium's windows currently render with OpenGL (or in software); a descriptor for another backend falls back with a `StatusMessage` saying why, instead of failing.
- **Creating GL textures.** Create the texture in the window's GL context, or in one that shares objects with it. The `Render` event's `NativeFrame` names the context and is current during the event, which makes it the simplest place to create or update the texture.
- **Producers on other contexts.** Synchronize with a fence before calling `Invalidate()`.
- **Lifetime.** Keep the texture alive until `released` runs. It runs on the UI thread at least one frame after the texture was replaced or cleared, so the GPU is finished with it.
- **Direct3D and Metal handles** are COM and Objective-C objects that Swealium retains while in use, so they must be live objects.

## Fallbacks

The surface never throws because the window lacks a GPU feature. Instead:

| Situation | What happens | Status |
| --- | --- | --- |
| SharedTexture on a software window, or a texture from another backend | `Render` is raised in RenderTexture mode (`e.Mode`) so you can draw a substitute | Fallback, with the reason |
| GpuTransfer on a software window | The pixel buffer is shown directly | Fallback |
| The GPU cannot allocate a render texture | Rendering continues in CPU memory | Fallback |
| A shared texture cannot be wrapped (bad handle or format) | Nothing is shown | Error |
| A native callback returns a negative value | The previous content stays | Error until the next good frame |
| No size yet, or nothing rendered or pushed | Background only | NoContent |

`StatusChanged` lets you surface these in your UI. `ActiveBackend` and `EffectiveMode` report what was actually used.

## C API

Native code can drive a surface without any managed glue beyond handing over two values. The header `native/include/swealium_render_surface.h` ships in the NuGet package.

```csharp
MyEngine.Attach(RenderSurface.NativeApi, surface.NativeHandle); // your own P/Invoke into the native library
```

```c
#include "swealium_render_surface.h"

static const sw_render_surface_api* api;
static sw_render_surface surface;

void attach(const void* table, intptr_t handle) { api = table; surface = handle; }

/* Producer thread, CpuPixels or GpuTransfer mode. */
void push_frame(const uint32_t* rgba, int width, int height)
{
    sw_render_frame frame;
    if (api->lock_pixels(surface, 100, &frame) != SW_RESULT_OK) return;
    for (int y = 0; y < frame.height && y < height; y++)
        memcpy((char*)frame.pixels + y * frame.stride, rgba + y * width, 4 * (size_t)(frame.width < width ? frame.width : width));
    api->unlock_pixels(surface, 1, NULL); /* NULL: everything changed */
}

/* UI thread, RenderTexture mode: render with OpenGL into the bound framebuffer. */
static int32_t render(void* user, const sw_render_frame* frame)
{
    if (frame->backend != SW_BACKEND_OPENGL) return 0; /* software window: frame->pixels instead */
    my_gl_draw(frame->width, frame->height, frame->time_seconds);
    return 0; /* negative marks the frame as failed */
}
void start_rendering(void) { api->set_render_callback(surface, render, NULL); }
```

These rules hold for every function:

- **No crashes on bad input.** Functions are thread-safe unless noted, never throw across the boundary, and return an `sw_result`. A stale or unknown handle returns `SW_RESULT_INVALID_HANDLE` instead of crashing.
- **Plain C structs.** `sw_render_frame`, `sw_gpu_texture` and `sw_rect` are plain C structs with the same layout as the C# `NativeRenderFrame`, `GpuTextureDescriptor` and `PixelRect`. The header checks the layout with static assertions, and Swealium's tests check the C# side.
- **Calling convention.** Callbacks use the C calling convention (`__cdecl` on 32-bit Windows).
- **Handle lifetime.** A surface's handle is valid until the surface is disposed.
- **Versioning.** `struct_size` and `version` fields let the table and structs grow without breaking existing callers.
- **Callback timing.** The render callback runs on the UI thread before the managed `Render` event. In pixel-buffer modes it receives the locked back buffer; in SharedTexture mode it receives the device only.

## Performance notes

- **Avoiding uploads.** Prefer RenderTexture or SharedTexture on GPU windows: the pixels never leave the GPU. CpuPixels uploads the whole buffer each time a new frame is shown; GpuTransfer uploads only the dirty area.
- **Cheaper redraws.** Use `OnDemand` where possible, `RenderScale` for heavy scenes, and `Fixed` resolution for content with a natural size.
- **Thread safety without copies.** Pixel buffers are never copied between threads. Memory a producer might still read is only freed on the UI thread, at a later frame.
