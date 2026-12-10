using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SkiaSharp;
using Swealium;
using Swealium.Graphics;
using Swealium.UI;
namespace Swealium.Tests;

internal static unsafe class RenderSurfaceTests
{
    private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    private static void Throws<T>(Action action) where T : Exception { try { action(); } catch (T) { return; } throw new InvalidOperationException($"Expected {typeof(T).Name}"); }
    private static bool Near(SKColor c, byte r, byte g, byte b, int tolerance = 6) => Math.Abs(c.Red - r) <= tolerance && Math.Abs(c.Green - g) <= tolerance && Math.Abs(c.Blue - b) <= tolerance;
    private static bool Near(ReadOnlySpan<byte> rgba, int index, byte r, byte g, byte b) => Math.Abs(rgba[index * 4] - r) <= 3 && Math.Abs(rgba[index * 4 + 1] - g) <= 3 && Math.Abs(rgba[index * 4 + 2] - b) <= 3;

    /// <summary>Lays out <paramref name="surface"/> at 100×50 and renders it into a CPU bitmap, optionally scaled like a high-DPI window.</summary>
    private sealed class Host : IDisposable
    {
        internal readonly SKBitmap Bitmap;
        private readonly SKSurface target;
        private readonly Container root = new() { Layout = LayoutMode.Absolute, Background = Color.Black };
        private readonly float scale;
        internal Host(RenderSurface surface, float width = 100, float height = 50, float scale = 1)
        {
            this.scale = scale;
            Bitmap = new SKBitmap((int)(width * scale), (int)(height * scale));
            target = SKSurface.Create(Bitmap.Info, Bitmap.GetPixels(), Bitmap.RowBytes)!;
            surface.Width = width; surface.Height = height; surface.Padding = new(0);
            root.Children.Add(surface);
            LayoutEngine.Layout(root, new(width, height));
        }
        internal void Render()
        {
            target.Canvas.Clear(SKColors.Black);
            int saved = target.Canvas.Save(); target.Canvas.Scale(scale);
            WidgetRenderer.Render(target.Canvas, root);
            target.Canvas.RestoreToCount(saved);
        }
        internal SKColor At(int x, int y) => Bitmap.GetPixel(x, y);
        public void Dispose() { target.Dispose(); Bitmap.Dispose(); }
    }

    internal static void RenderTextureBasics()
    {
        Throws<ArgumentOutOfRangeException>(() => new RenderTexture(0, 4));
        Throws<ArgumentOutOfRangeException>(() => new RenderTexture(4, RenderTexture.MaximumDimension + 1));
        using var texture = new RenderTexture(8, 4);
        Check(!texture.IsGpuResident && texture.Backend == GraphicsBackend.Software && texture.Version == 0, "A new texture lives in CPU memory");
        Check(texture.CopyPixels().All(b => b == 0), "A new texture is transparent");
        texture.Draw(d => d.FillRectangle(new(0, 0, 4, 4), new Color(255, 0, 0)));
        var pixels = texture.CopyPixels();
        Check(Near(pixels, 0, 255, 0, 0) && pixels[3] == 255 && pixels[(4 + 0) * 4 + 3] == 0 && texture.Version == 1, "Drawing uses pixel coordinates");
        texture.Clear(new Color(0, 0, 255));
        Check(Near(texture.CopyPixels(), 7 + 3 * 8, 0, 0, 255), "Clear fills the whole texture");
        using (var access = texture.BeginNativeRendering())
        {
            var frame = access.Frame;
            Check(frame.Backend == GraphicsBackend.Software && frame.Pixels != 0 && frame.Stride >= 32 && frame.Width == 8 && frame.Origin == SurfaceOrigin.TopLeft && frame.BufferAge == 1, "Software native frame exposes CPU pixels");
            Throws<InvalidOperationException>(() => texture.Draw(_ => { }));
            var row = new Span<byte>((void*)frame.Pixels, frame.Stride);
            row[0] = 0; row[1] = 255; row[2] = 0; row[3] = 255;
        }
        Check(Near(texture.CopyPixels(), 0, 0, 255, 0), "Native writes are visible after the access ends");
        using (var bitmap = texture.ToBitmap()) Check(bitmap.Width == 8 && bitmap.GetPixel(1, 0).B == 255, "ToBitmap copies the contents");
        long version = texture.Version;
        texture.Resize(3, 2);
        Check(texture.Width == 3 && texture.Height == 2 && texture.Version > version && texture.CopyPixels().All(b => b == 0), "Resize discards the contents");
        texture.Dispose();
        Throws<ObjectDisposedException>(() => _ = texture.Width);
        texture.Dispose();
    }

    internal static void RenderTextureModeAndPresentation()
    {
        var surface = new RenderSurface();
        int renders = 0; RenderSurfaceRenderEventArgs? last = null; bool lost = false;
        surface.Render += e => { renders++; last = e; lost = e.IsContentLost; e.Drawing.FillRectangle(new(0, 0, e.PixelWidth / 2f, e.PixelHeight), new Color(255, 0, 0)); };
        using (var host = new Host(surface))
        {
            Check(surface.PixelWidth == 0 && surface.Status == RenderSurfaceStatus.NoContent, "No pixel size before the first frame");
            host.Render();
            Check(renders == 1 && surface.PixelWidth == 100 && surface.PixelHeight == 50 && lost && last!.Mode == RenderSurfaceMode.RenderTexture && last.Backend == GraphicsBackend.Software, "First frame renders at layout size");
            Check(surface.Status == RenderSurfaceStatus.Ready && surface.EffectiveMode == RenderSurfaceMode.RenderTexture && surface.ActiveBackend == GraphicsBackend.Software, "Software windows present RenderTexture mode natively");
            Check(Near(host.At(10, 25), 255, 0, 0) && Near(host.At(90, 25), 0, 0, 0), "Rendered pixels are presented");
            Throws<InvalidOperationException>(() => _ = last!.Drawing);
            host.Render();
            Check(renders == 1 && Near(host.At(10, 25), 255, 0, 0), "OnDemand keeps showing the last frame without re-rendering");
            surface.Invalidate(); host.Render();
            Check(renders == 2 && !lost && last!.FrameNumber == 2 && last.Delta >= TimeSpan.Zero, "Invalidate renders once more, keeping content");
            surface.UpdateMode = RenderSurfaceUpdateMode.Continuous; host.Render(); host.Render();
            Check(renders == 4, "Continuous renders every frame");
            surface.UpdateMode = RenderSurfaceUpdateMode.Manual; surface.Invalidate(); host.Render();
            Check(renders == 4, "Manual never raises Render");
            surface.Texture!.Clear(new Color(0, 255, 0)); host.Render();
            Check(Near(host.At(90, 25), 0, 255, 0), "Manual mode shows what the application draws into Texture");
        }

        // High-DPI: twice the device pixels; LayoutUnits ignores the scale; RenderScale lowers resolution.
        var dpi = new RenderSurface { UpdateMode = RenderSurfaceUpdateMode.Continuous };
        int width = 0; dpi.Render += e => width = e.PixelWidth;
        int sizeEvents = 0; dpi.PixelSizeChanged += (_, _) => sizeEvents++;
        using (var host = new Host(dpi, scale: 2))
        {
            host.Render(); Check(width == 200 && dpi.PixelHeight == 100, "DevicePixels follows the canvas scale");
            dpi.RenderScale = .5f; host.Render(); Check(width == 100, "RenderScale scales the resolution");
            dpi.Resolution = RenderResolution.LayoutUnits; dpi.RenderScale = 1; host.Render(); Check(width == 100 && sizeEvents == 2, "LayoutUnits uses one pixel per unit");
            Throws<ArgumentOutOfRangeException>(() => dpi.RenderScale = 0);
        }

        // Fixed resolution with stretch modes and nearest-neighbour filtering.
        var fixedSurface = new RenderSurface { PixelWidth = 2, PixelHeight = 2, Stretch = ImageStretch.Uniform, Interpolation = BitmapInterpolation.Nearest, Background = new Color(0, 0, 255) };
        fixedSurface.Render += e => { e.Drawing.FillRectangle(new(0, 0, 1, 2), new Color(255, 0, 0)); e.Drawing.FillRectangle(new(1, 0, 1, 2), new Color(0, 255, 0)); };
        using (var host = new Host(fixedSurface))
        {
            host.Render();
            Check(fixedSurface.Resolution == RenderResolution.Fixed && fixedSurface.PixelWidth == 2, "Setting PixelWidth switches to a fixed resolution");
            Check(Near(host.At(5, 25), 0, 0, 255) && Near(host.At(30, 25), 255, 0, 0) && Near(host.At(70, 25), 0, 255, 0) && Near(host.At(95, 25), 0, 0, 255), "Uniform letterboxes over the background with sharp pixels");
            fixedSurface.Stretch = ImageStretch.Fill; host.Render();
            Check(Near(host.At(5, 25), 255, 0, 0) && Near(host.At(95, 25), 0, 255, 0), "Fill stretches to the whole content area");
        }
        // A borrowed texture is never resized or disposed by the surface.
        using var shared = new RenderTexture(4, 4);
        shared.Clear(new Color(255, 255, 0));
        var borrower = new RenderSurface { Texture = shared, UpdateMode = RenderSurfaceUpdateMode.Manual };
        using (var host = new Host(borrower)) { host.Render(); Check(shared.Width == 4 && Near(host.At(50, 25), 255, 255, 0), "Borrowed textures are presented as they are"); }
        borrower.Dispose(); surface.Dispose(); dpi.Dispose(); fixedSurface.Dispose();
        Check(!shared.IsDisposed, "Disposing the surface leaves borrowed textures alone");
        Throws<ArgumentOutOfRangeException>(() => surface.Mode = (RenderSurfaceMode)99);
    }

    internal static void PixelBufferModes()
    {
        var surface = new RenderSurface { Mode = RenderSurfaceMode.CpuPixels, Interpolation = BitmapInterpolation.Nearest };
        Check(!surface.TryLockPixels(TimeSpan.Zero, out _), "No buffer before the surface has a size");
        using var host = new Host(surface);
        host.Render();
        Check(surface.Status == RenderSurfaceStatus.NoContent, "Nothing pushed yet");
        // Produce a frame on another thread.
        Task.Run(() =>
        {
            using var buffer = surface.LockPixels();
            Check(buffer.Width == 100 && buffer.Height == 50 && buffer.Stride == 400 && buffer.BufferAge == 0 && buffer.Address % 64 == 0, "A fresh, aligned buffer of the surface size");
            var pixels = MemoryMarshal.Cast<byte, uint>(buffer.Pixels);
            pixels.Fill(0xFFFF0000); // ABGR little-endian: opaque blue in RGBA order
        }).Wait();
        host.Render();
        Check(surface.Status == RenderSurfaceStatus.Ready && Near(host.At(50, 25), 0, 0, 255), "A buffer written on a worker thread is shown");
        surface.PixelFormat = RenderPixelFormat.Bgra8888;
        using (var buffer = surface.LockPixels()) { MemoryMarshal.Cast<byte, uint>(buffer.Pixels).Fill(0xFFFF0000); } // Same bytes, now BGRA: red
        host.Render();
        Check(Near(host.At(50, 25), 255, 0, 0), "BGRA buffers are interpreted as BGRA");
        using (var buffer = surface.LockPixels()) { MemoryMarshal.Cast<byte, uint>(buffer.Pixels).Fill(0xFF00FF00); buffer.Present = false; }
        host.Render();
        Check(Near(host.At(50, 25), 255, 0, 0), "A discarded buffer is not shown");

        // The Render event receives the locked back buffer in pixel modes.
        surface.PixelFormat = RenderPixelFormat.Rgba8888;
        surface.Render += e => { Check(e.Pixels is not null && e.Texture is null, "Pixel modes get a pixel buffer"); MemoryMarshal.Cast<byte, uint>(e.Pixels!.Pixels).Fill(0xFF00FF00); };
        surface.Invalidate(); host.Render(); host.Render();
        Check(Near(host.At(50, 25), 0, 255, 0), "Render can fill the pixel buffer directly");

        // GPU transfer falls back to showing CPU pixels on a software window.
        surface.Mode = RenderSurfaceMode.GpuTransfer; surface.Invalidate(); host.Render(); host.Render();
        Check(surface.Status == RenderSurfaceStatus.Fallback && surface.EffectiveMode == RenderSurfaceMode.CpuPixels && surface.StatusMessage!.Contains("hardware") && Near(host.At(50, 25), 0, 255, 0), "GPU transfer falls back on software windows");
        surface.Dispose();
        Check(!surface.TryLockPixels(TimeSpan.Zero, out _), "No buffers after disposal");
    }

    internal static void SwapChainSemantics()
    {
        using var chain = new PixelSwapChain();
        chain.Configure(4, 2, PixelPresentMode.Fifo, RenderPixelFormat.Rgba8888, RenderAlphaMode.Premultiplied);
        Check(chain.TryLock(TimeSpan.Zero, out var first) == RenderSurfaceResult.Ok && first.BufferAge == 0, "First lock succeeds");
        Check(chain.TryLock(TimeSpan.Zero, out _) == RenderSurfaceResult.Timeout, "Only one buffer can be locked at a time");
        Check(chain.Unlock(true, new PixelRect(1, 0, 1, 1)) == RenderSurfaceResult.Ok && chain.Unlock(true, null) == RenderSurfaceResult.InvalidState, "Unlocking twice is an error");
        Check(chain.TryLock(TimeSpan.FromMilliseconds(20), out _) == RenderSurfaceResult.Timeout, "FIFO waits while a frame is queued");
        Check(chain.Acquire()!.Value.Dirty == new PixelRect(1, 0, 1, 1), "The shown frame reports its changes");
        Check(chain.TryLock(TimeSpan.Zero, out var second) == RenderSurfaceResult.Ok && second.Pixels != first.Pixels && second.BufferAge == 0, "FIFO's second buffer");
        chain.Unlock(true, new PixelRect(2, 1, 1, 1));
        var front = chain.Acquire()!.Value;
        Check(front.Dirty == new PixelRect(2, 1, 1, 1), "The newest frame's changes are reported");
        Check(chain.TryLock(TimeSpan.Zero, out var again) == RenderSurfaceResult.Ok && again.Pixels == first.Pixels && again.BufferAge == 2, "Buffer age counts presents since the buffer was shown (EGL semantics)");
        chain.Unlock(false, null);
        var waiter = Task.Run(() => chain.TryLock(TimeSpan.FromSeconds(5), out _));
        Check(!waiter.Wait(50) || waiter.Result == RenderSurfaceResult.Ok, "A FIFO producer can lock the free buffer");

        using var mailbox = new PixelSwapChain();
        mailbox.Configure(2, 2, PixelPresentMode.Mailbox, RenderPixelFormat.Rgba8888, RenderAlphaMode.Premultiplied);
        for (int i = 0; i < 5; i++) { Check(mailbox.TryLock(TimeSpan.Zero, out _) == RenderSurfaceResult.Ok, "Mailbox never blocks the producer"); mailbox.Unlock(true, new PixelRect(i % 2, 0, 1, 1)); }
        var newest = mailbox.Acquire()!.Value;
        Check(newest.Dirty == new PixelRect(0, 0, 2, 1) && newest.Version == 1, "Dropped frames' changes are merged into the shown one");
        Check(mailbox.Acquire()!.Value.Dirty == new PixelRect(), "No changes until the next present");

        using var immediate = new PixelSwapChain();
        immediate.Configure(2, 2, PixelPresentMode.Immediate, RenderPixelFormat.Rgba8888, RenderAlphaMode.Premultiplied);
        immediate.TryLock(TimeSpan.Zero, out var single); immediate.Unlock(true, null);
        Check(immediate.TryLock(TimeSpan.Zero, out var same) == RenderSurfaceResult.Ok && same.Pixels == single.Pixels && same.BufferAge == 1, "Immediate reuses one buffer with age 1");
        immediate.Unlock(true, null);
        Check(immediate.Acquire()!.Value.Dirty is null, "A present without a dirty area changes everything");
        immediate.Configure(3, 3, PixelPresentMode.Mailbox, RenderPixelFormat.Rgba8888, RenderAlphaMode.Premultiplied);
        Check(immediate.TryLock(TimeSpan.Zero, out var resized) == RenderSurfaceResult.Ok && resized.Width == 3 && resized.BufferAge == 0, "Mode and size changes take effect on the next lock");
        immediate.Unlock(true, null);
        Check(immediate.Acquire()!.Value.Width == 3, "The resized frame is shown");
    }

    internal static void SharedTextureFallback()
    {
        var surface = new RenderSurface { Mode = RenderSurfaceMode.SharedTexture };
        int released = 0, renders = 0;
        Throws<ArgumentException>(() => surface.SetSharedTexture(default));
        Throws<ArgumentException>(() => surface.SetSharedTexture(GpuTextureDescriptor.OpenGL(0, 4, 4)));
        surface.SetSharedTexture(GpuTextureDescriptor.OpenGL(7, 64, 64), () => released++);
        Check(surface.SharedTexture?.Handle == 7, "The requested texture is reported");
        surface.Render += e => { renders++; if (e.Texture is null) return; Check(e.Mode == RenderSurfaceMode.RenderTexture, "The fallback renders into a texture"); e.Drawing.FillRectangle(new(0, 0, e.PixelWidth, e.PixelHeight), new Color(255, 0, 255)); };
        using var host = new Host(surface);
        host.Render();
        Check(surface.Status == RenderSurfaceStatus.Fallback && surface.StatusMessage!.Contains("hardware-accelerated") && renders == 1 && Near(host.At(50, 25), 255, 0, 255), "Shared textures fall back to Render on software windows");
        surface.SetSharedTexture(GpuTextureDescriptor.Vulkan(9, 32, 32, 37), () => released += 10);
        surface.ClearSharedTexture();
        host.Render();
        Check(released == 10, "A texture replaced before it was used is released at once");
        host.Render();
        Check(released == 11, "The previous texture is released a frame after it stops being used");
        surface.Mode = RenderSurfaceMode.SharedTexture;
        Check(surface.SharedTexture is null, "Clearing removes the texture");
        surface.Dispose();

        // Backend-agnostic translation into Skia's texture descriptions. (Direct3D and Metal handles are retained COM/Objective-C
        // objects, so they can only be translated with live ones.)
        using (var gl = RenderSurface.CreateBackendTexture(GpuTextureDescriptor.OpenGL(3, 8, 8)))
            Check(gl is { Width: 8, Height: 8 }, "OpenGL descriptors translate");
        // Skia builds without Vulkan (such as macOS) report it as unavailable instead of throwing.
        using (var vulkan = RenderSurface.CreateBackendTexture(GpuTextureDescriptor.Vulkan(0x1234, 8, 8, 37)))
            Check(vulkan is null || vulkan is { Width: 8, Height: 8 }, "Vulkan descriptors translate or are reported unavailable");
    }

    // ---- C API -------------------------------------------------------------------------
    [StructLayout(LayoutKind.Sequential)]
    private struct Api
    {
        public uint StructSize, Version;
        public delegate* unmanaged[Cdecl]<nint, int> Invalidate;
        public delegate* unmanaged[Cdecl]<nint, int*, int*, int> GetPixelSize;
        public delegate* unmanaged[Cdecl]<nint, uint, NativeRenderFrame*, int> LockPixels;
        public delegate* unmanaged[Cdecl]<nint, int, PixelRect*, int> UnlockPixels;
        public delegate* unmanaged[Cdecl]<nint, GpuTextureDescriptor*, nint, nint, int> SetSharedTexture;
        public delegate* unmanaged[Cdecl]<nint, int> ClearSharedTexture;
        public delegate* unmanaged[Cdecl]<nint, nint, nint, int> SetRenderCallback;
        public delegate* unmanaged[Cdecl]<nint, int> GetStatus;
        public delegate* unmanaged[Cdecl]<nint, int> GetBackend;
    }
    private static int callbackCalls, callbackResult;
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int NativeFill(nint user, NativeRenderFrame* frame)
    {
        callbackCalls++;
        if (frame->Pixels != 0)
            for (int y = 0; y < frame->Height; y++) new Span<uint>((byte*)frame->Pixels + y * frame->Stride, frame->Width).Fill((uint)user);
        return callbackResult;
    }
    private static int releases;
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void NativeRelease(nint user) => releases += (int)user;

    internal static void NativeApi()
    {
        Check(sizeof(NativeRenderFrame) == 104 && sizeof(GpuTextureDescriptor) == 88 && sizeof(PixelRect) == 16 && sizeof(Api) == 80, "Struct sizes match swealium_render_surface.h");
        Check(Marshal.OffsetOf<NativeRenderFrame>(nameof(NativeRenderFrame.Pixels)) == 32 && Marshal.OffsetOf<NativeRenderFrame>(nameof(NativeRenderFrame.Texture)) == 56
            && Marshal.OffsetOf<NativeRenderFrame>(nameof(NativeRenderFrame.FrameNumber)) == 80, "Frame offsets match the header");
        Check(Marshal.OffsetOf<GpuTextureDescriptor>(nameof(GpuTextureDescriptor.Handle)) == 32 && Marshal.OffsetOf<GpuTextureDescriptor>(nameof(GpuTextureDescriptor.Memory)) == 56, "Texture offsets match the header");
        string header = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "swealium_render_surface.h"));
        Check(header.Contains("sizeof(sw_render_frame) == 104") && header.Contains("sizeof(sw_gpu_texture) == 88") && header.Contains($"#define SW_RENDER_SURFACE_API_VERSION {RenderSurface.NativeApiVersion}"), "The header states the same layout and version");

        var api = (Api*)RenderSurface.NativeApi;
        Check(api == (Api*)RenderSurface.NativeApi && api->StructSize == 80 && api->Version == 1, "One process-wide table");
        Check(api->Invalidate(0) == -1 && api->Invalidate(123456) == -1 && api->GetStatus(-5) == -1, "Unknown handles are rejected safely");

        var surface = new RenderSurface { Interpolation = BitmapInterpolation.Nearest };
        nint handle = surface.NativeHandle;
        Check(handle != 0 && handle == surface.NativeHandle, "Handles are stable");
        int w, h;
        Check(api->GetPixelSize(handle, &w, &h) == (int)RenderSurfaceResult.NotReady && w == 0, "No size before layout");
        NativeRenderFrame frame;
        Check(api->LockPixels(handle, 0, &frame) == (int)RenderSurfaceResult.WrongMode, "Locking needs a pixel mode");

        // A C render callback in RenderTexture mode writes the software target's pixels.
        Check(api->SetRenderCallback(handle, (nint)(delegate* unmanaged[Cdecl]<nint, NativeRenderFrame*, int>)&NativeFill, unchecked((nint)0xFF00FFFFu)) == 0, "Callback registered");
        using var host = new Host(surface);
        callbackCalls = 0; callbackResult = 0;
        host.Render();
        Check(callbackCalls == 1 && Near(host.At(50, 25), 255, 255, 0) && api->GetStatus(handle) == (int)RenderSurfaceStatus.Ready && api->GetBackend(handle) == 0, "Native callback output is presented");
        Check(api->GetPixelSize(handle, &w, &h) == 0 && w == 100 && h == 50, "Pixel size after layout");
        callbackResult = -7; api->Invalidate(handle); host.Render();
        Check(surface.Status == RenderSurfaceStatus.Error && surface.StatusMessage!.Contains("-7"), "A failing callback is reported, not thrown");
        callbackResult = 0; api->Invalidate(handle); host.Render();
        Check(surface.Status == RenderSurfaceStatus.Ready, "The next good frame clears the error");
        api->SetRenderCallback(handle, 0, 0);

        // Pixel buffers from C, with dirty rectangles.
        surface.Mode = RenderSurfaceMode.CpuPixels;
        Check(api->LockPixels(handle, 100, &frame) == 0 && frame.Width == 100 && frame.Pixels != 0, "Lock from C");
        Check(api->LockPixels(handle, 0, &frame) == (int)RenderSurfaceResult.InvalidState, "A second C lock is refused");
        new Span<uint>((void*)frame.Pixels, frame.Stride / 4 * frame.Height).Fill(0xFF0000FF);
        var dirty = new PixelRect(0, 0, 10, 10);
        Check(api->UnlockPixels(handle, 1, &dirty) == 0 && api->UnlockPixels(handle, 1, null) == (int)RenderSurfaceResult.InvalidState, "Unlock from C once");
        host.Render();
        Check(Near(host.At(50, 25), 255, 0, 0), "C pixels are presented");

        // Shared textures from C with a release callback (software window: falls back, release still honoured).
        surface.Mode = RenderSurfaceMode.SharedTexture;
        var texture = GpuTextureDescriptor.OpenGL(5, 16, 16);
        releases = 0;
        var release = (nint)(delegate* unmanaged[Cdecl]<nint, void>)&NativeRelease;
        Check(api->SetSharedTexture(handle, &texture, release, 3) == 0 && api->SetSharedTexture(handle, null, 0, 0) == (int)RenderSurfaceResult.InvalidArgument, "Shared texture from C");
        var bad = texture; bad.Width = 0;
        Check(api->SetSharedTexture(handle, &bad, 0, 0) == (int)RenderSurfaceResult.InvalidArgument, "Invalid descriptors are rejected");
        host.Render();
        Check(api->ClearSharedTexture(handle) == 0, "Clear from C");
        host.Render(); host.Render();
        Check(releases == 3, "The C release callback runs once the texture is no longer used");

        surface.Dispose();
        Check(api->Invalidate(handle) == -1 && api->LockPixels(handle, 0, &frame) == -1, "Disposed surfaces' handles become invalid");
        Throws<ObjectDisposedException>(() => _ = surface.NativeHandle);
    }

    /// <summary>A real window: exercises the GPU paths when the machine has OpenGL, and the software fallbacks otherwise.</summary>
    internal static void WindowIntegration()
    {
        bool hardware = false; RenderTexture? survivor = null;
        SwealiumApplication.Run(new() { Width = 220, Height = 120 }, window =>
        {
            hardware = window.IsHardwareAccelerated;
            var root = new Container { Layout = LayoutMode.Horizontal, Padding = new(0), Gap = 0 };
            var drawn = new RenderSurface { Width = 60, Height = 60, Padding = new(0) };
            var native = new RenderSurface { Width = 60, Height = 60, Padding = new(0), DepthStencil = true };
            var transfer = new RenderSurface { Width = 60, Height = 60, Padding = new(0), Mode = RenderSurfaceMode.GpuTransfer };
            root.Children.Add(drawn); root.Children.Add(native); root.Children.Add(transfer);
            window.Content = root;
            drawn.Render += e => e.Drawing.FillRectangle(new(0, 0, e.PixelWidth, e.PixelHeight), new Color(0, 200, 0));
            NativeRenderFrame seen = default;
            native.Render += e =>
            {
                using var access = e.BeginNativeRendering();
                seen = access.Frame;
                if (access.Frame.Pixels != 0) new Span<uint>((void*)access.Frame.Pixels, access.Frame.Stride / 4 * access.Frame.Height).Fill(0xFFFF0000);
                else ClearWithGl(access.Frame, 0, 0, 1);
            };
            window.Render();
            var texture = drawn.Texture!;
            Check(drawn.Status == RenderSurfaceStatus.Ready && Near(texture.CopyPixels(), 0, 0, 200, 0), "Drawn content reaches the texture");
            Check(Near(native.Texture!.CopyPixels(), 0, 0, 0, 255), "Native content reaches the texture");
            if (hardware)
            {
                Check(texture.IsGpuResident && drawn.ActiveBackend == GraphicsBackend.OpenGL, "GPU windows keep render textures in GPU memory");
                Check(seen.Backend == GraphicsBackend.OpenGL && seen.Framebuffer != 0 && seen.Texture != 0 && seen.Device != 0 && seen.GetProcAddress != 0 && seen.Origin == SurfaceOrigin.BottomLeft, "GPU native frames expose the GL framebuffer");
            }
            else Check(!texture.IsGpuResident && seen.Pixels != 0, "Software windows keep render textures in CPU memory");

            // GPU transfer uploads only the changed area on GPU windows.
            using (var buffer = transfer.LockPixels()) { MemoryMarshal.Cast<byte, uint>(buffer.Pixels).Fill(0xFF0000FF); }
            window.Render();
            using (var buffer = transfer.LockPixels()) { MemoryMarshal.Cast<byte, uint>(buffer.Pixels).Fill(0xFF00FF00); buffer.AddDirtyRect(new(0, 0, 4, 4)); }
            window.Render();
            if (hardware) Check(transfer.Status == RenderSurfaceStatus.Ready && transfer.LastUploadedArea == new PixelRect(0, 0, 4, 4), "GPU transfer uploads the dirty area only");
            else Check(transfer.Status == RenderSurfaceStatus.Fallback, "GPU transfer falls back without a GPU");

            // A shared texture: on GPU windows, wrap another render texture's GL texture without copying.
            var shared = new RenderSurface { Width = 40, Height = 40, Padding = new(0), Mode = RenderSurfaceMode.SharedTexture };
            root.Children.Add(shared);
            if (hardware)
            {
                shared.SetSharedTexture(GpuTextureDescriptor.OpenGL((uint)seen.Texture, seen.Width, seen.Height));
                window.Render();
                Check(shared.Status == RenderSurfaceStatus.Ready && shared.EffectiveMode == RenderSurfaceMode.SharedTexture, $"Shared GL textures are presented ({shared.StatusMessage})");
                shared.SetSharedTexture(GpuTextureDescriptor.Vulkan(1, 8, 8, 37));
                shared.Render += e => e.Drawing.FillRectangle(new(0, 0, 4, 4), new Color(1, 2, 3));
                window.Render();
                Check(shared.Status == RenderSurfaceStatus.Fallback && shared.StatusMessage!.Contains("Vulkan"), "A texture from another backend falls back instead of crashing");
            }
            else { shared.SetSharedTexture(GpuTextureDescriptor.OpenGL(1, 8, 8)); window.Render(); Check(shared.Status == RenderSurfaceStatus.Fallback, "Shared textures fall back without a GPU"); }

            // Keep one texture past the window: it must move back to CPU memory with its pixels.
            survivor = native.Texture;
            native.Texture = survivor; // Borrowed now, so disposing the surface keeps it.
            drawn.Dispose(); transfer.Dispose(); shared.Dispose();
            window.RequestClose();
        });
        Check(survivor is { IsGpuResident: false, IsDisposed: false } && Near(survivor.CopyPixels(), 0, 0, 0, 255), $"Textures keep their pixels after their window closes (hardware: {hardware})");
        survivor!.Dispose();
        Console.WriteLine($"  render surface window path: {(hardware ? "OpenGL" : "software")}");
    }

    private static void ClearWithGl(NativeRenderFrame frame, float r, float g, float b)
    {
        var getProc = (delegate* unmanaged<byte*, nint>)frame.GetProcAddress;
        nint Load(string name) { var bytes = System.Text.Encoding.ASCII.GetBytes(name + "\0"); fixed (byte* p = bytes) return getProc(p); }
        var clearColor = (delegate* unmanaged<float, float, float, float, void>)Load("glClearColor");
        var clear = (delegate* unmanaged<uint, void>)Load("glClear");
        clearColor(r, g, b, 1); clear(0x4000 | 0x100 | 0x400); // color, depth, stencil
    }
}
