using SkiaSharp;
namespace Swealium.Graphics;

/// <summary>
/// An offscreen render target: draw into it with a <see cref="DrawingContext"/> or native code, then present it with
/// <see cref="DrawingContext.DrawRenderTexture"/> or a <see cref="UI.RenderSurface"/>.
/// It lives in GPU memory on the window that presents it (OpenGL today) and in CPU memory otherwise, moving its pixels
/// between them as needed, so it keeps working when hardware acceleration is off or a window closes.
/// While GPU-resident, use it on the UI thread only. Dispose it to free its memory promptly.
/// </summary>
public sealed class RenderTexture : IDisposable
{
    /// <summary>Largest width or height accepted, matching common GPU texture limits.</summary>
    public const int MaximumDimension = 16384;
    private int width, height;
    private SKBitmap? cpu;
    private SKSurface? cpuSurface;
    private GpuTextureResource? gpu;
    private SKImage? rasterCopy;
    private long rasterCopyVersion = -1;
    private bool disposed, busy;

    /// <param name="width">Width in pixels, 1 to <see cref="MaximumDimension"/>.</param>
    /// <param name="height">Height in pixels, 1 to <see cref="MaximumDimension"/>.</param>
    /// <param name="depthStencil">Also allocate a depth-stencil buffer for native 3D rendering into the texture's framebuffer.</param>
    public RenderTexture(int width, int height, bool depthStencil = false)
    {
        ValidateSize(width, height);
        this.width = width; this.height = height; HasDepthStencil = depthStencil;
    }
    ~RenderTexture() { if (gpu is { } resource && !resource.Device.IsDisposed) resource.Device.Release(resource); }

    public int Width { get { Verify(); return width; } }
    public int Height { get { Verify(); return height; } }
    public bool HasDepthStencil { get; }
    /// <summary>Always 32-bit RGBA with premultiplied alpha.</summary>
    public RenderPixelFormat PixelFormat => RenderPixelFormat.Rgba8888;
    /// <summary>Where the pixels live now: <see cref="GraphicsBackend.Software"/> or the GPU device's backend.</summary>
    public GraphicsBackend Backend => gpu is null ? GraphicsBackend.Software : GpuWindowSurface.Backend;
    public bool IsGpuResident => gpu is not null;
    /// <summary>Increases every time the contents change.</summary>
    public long Version { get; private set; }
    public bool IsDisposed => disposed;

    internal static void ValidateSize(int width, int height)
    {
        if (width <= 0 || height <= 0 || width > MaximumDimension || height > MaximumDimension)
            throw new ArgumentOutOfRangeException(nameof(width), $"Render texture size must be between 1 and {MaximumDimension} pixels on each side.");
    }
    private void Verify() => ObjectDisposedException.ThrowIf(disposed, this);
    private void VerifyIdle() { Verify(); if (busy) throw new InvalidOperationException("The render texture is already being drawn or accessed natively."); }

    /// <summary>Change the size. Contents are discarded and the texture becomes transparent.</summary>
    public void Resize(int width, int height)
    {
        VerifyIdle(); ValidateSize(width, height);
        if (width == this.width && height == this.height) return;
        ReleaseBacking();
        this.width = width; this.height = height; Version++;
    }

    /// <summary>Fill the whole texture, replacing its pixels (gradients allowed).</summary>
    public void Clear(Color color) => DrawCore(canvas => { canvas.Clear(SKColors.Transparent); if (color.A != 0 || color.IsGradient) GradientPaint.Clear(canvas, color, new(0, 0, width, height)); }, null);

    /// <summary>Draw into the texture. Coordinates are pixels, with (0,0) at the top-left.</summary>
    public void Draw(Action<DrawingContext> draw) { ArgumentNullException.ThrowIfNull(draw); DrawCore(null, draw); }

    private void DrawCore(Action<SKCanvas>? raw, Action<DrawingContext>? draw)
    {
        using var session = BeginDraw();
        raw?.Invoke(session.Canvas);
        draw?.Invoke(session.Context);
    }

    /// <summary>Open drawing until the session is disposed. Only one session or native access may be open at a time.</summary>
    internal DrawSession BeginDraw()
    {
        VerifyIdle();
        GpuWindowSurface.ActivationScope? scope = null;
        SKCanvas canvas;
        if (gpu is { } resource)
        {
            SwealiumApplication.VerifyAccess();
            if (GpuWindowSurface.Current != resource.Device) scope = resource.Device.Activate();
            canvas = resource.Surface.Canvas;
        }
        else { EnsureCpu(); canvas = cpuSurface!.Canvas; }
        busy = true;
        return new DrawSession(this, canvas, canvas.Save(), scope);
    }
    internal sealed class DrawSession(RenderTexture owner, SKCanvas canvas, int saved, GpuWindowSurface.ActivationScope? scope) : IDisposable
    {
        private bool ended;
        internal SKCanvas Canvas => canvas;
        internal SkiaDrawingContext Context { get; } = new(canvas);
        public void Dispose()
        {
            if (ended) return;
            ended = true;
            try
            {
                Context.End();
                canvas.RestoreToCount(saved);
                if (owner.gpu is { } r) r.Surface.Flush(); else owner.cpu?.NotifyPixelsChanged();
            }
            finally { owner.Version++; owner.busy = false; scope?.Dispose(); }
        }
    }

    /// <summary>
    /// Render into the texture with native code. While the returned object is alive the frame describes the target:
    /// on OpenGL its framebuffer is bound and the viewport covers the texture; in CPU memory <see cref="NativeRenderFrame.Pixels"/> is writable.
    /// Dispose it before drawing anything else. Swealium resets its own GPU state afterwards.
    /// </summary>
    /// <exception cref="NotSupportedException">The GPU driver does not expose the functions needed for native access.</exception>
    public NativeRenderAccess BeginNativeRendering() => BeginNative(0, default, default);

    internal NativeRenderAccess BeginNative(long frameNumber, TimeSpan time, TimeSpan delta)
    {
        VerifyIdle();
        var frame = new NativeRenderFrame
        {
            StructSize = NativeRenderFrame.Size, Width = width, Height = height, PixelFormat = RenderPixelFormat.Rgba8888, AlphaMode = RenderAlphaMode.Premultiplied,
            BufferAge = Version == 0 ? 0 : 1, FrameNumber = frameNumber, TimeSeconds = time.TotalSeconds, DeltaSeconds = delta.TotalSeconds,
        };
        GpuWindowSurface.ActivationScope? scope = null;
        try
        {
            if (gpu is { } resource)
            {
                SwealiumApplication.VerifyAccess();
                if (GpuWindowSurface.Current != resource.Device) scope = resource.Device.Activate();
                var gl = resource.Device.Gl;
                if (gl is null || resource.Texture == 0) throw new NotSupportedException("This GPU driver does not allow native rendering into Swealium textures.");
                if (resource.Framebuffer == 0) (resource.Framebuffer, resource.DepthStencil) = gl.CreateFramebuffer(resource.Texture, width, height, HasDepthStencil);
                resource.Surface.Flush();
                resource.Device.Context.Flush();
                gl.BindForNative(resource.Framebuffer, width, height);
                frame.Backend = GraphicsBackend.OpenGL; frame.Origin = SurfaceOrigin.BottomLeft;
                frame.Device = resource.Device.GlContext; frame.GetProcAddress = GlInterop.GetProcAddressExport;
                frame.Texture = resource.Texture; frame.TextureTarget = GlInterop.Texture2D; frame.TextureFormat = GlInterop.Rgba8; frame.Framebuffer = resource.Framebuffer;
            }
            else
            {
                EnsureCpu();
                frame.Backend = GraphicsBackend.Software; frame.Origin = SurfaceOrigin.TopLeft;
                frame.Pixels = cpu!.GetPixels(); frame.Stride = cpu.RowBytes;
            }
        }
        catch { scope?.Dispose(); if (gpu is { } r) r.Device.Context.ResetContext(); throw; }
        busy = true;
        return new NativeRenderAccess(this, frame, scope);
    }
    internal void EndNative()
    {
        if (gpu is { } resource) resource.Device.Context.ResetContext(); else cpu?.NotifyPixelsChanged();
        Version++; busy = false;
    }

    /// <summary>Copy the pixels as tightly packed, unpremultiplied RGBA.</summary>
    public byte[] CopyPixels()
    {
        VerifyIdle();
        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        byte[] data = new byte[checked(width * height * 4)];
        unsafe { fixed (byte* pointer = data) if (!ReadPixels(info, (nint)pointer, width * 4)) throw new InvalidOperationException("Could not read render texture pixels."); }
        return data;
    }
    /// <summary>Copy the pixels into a new <see cref="Bitmap"/>.</summary>
    public Bitmap ToBitmap() => Bitmap.FromPixels(Width, Height, CopyPixels());

    private bool ReadPixels(SKImageInfo info, nint destination, int rowBytes)
    {
        if (gpu is { } resource)
        {
            SwealiumApplication.VerifyAccess();
            using var scope = GpuWindowSurface.Current != resource.Device ? resource.Device.Activate() : default(GpuWindowSurface.ActivationScope?);
            return resource.Surface.ReadPixels(info, destination, rowBytes, 0, 0);
        }
        if (cpu is null) { unsafe { new Span<byte>((void*)destination, checked(rowBytes * info.Height)).Clear(); } return true; }
        using var pixmap = cpu.PeekPixels();
        return pixmap.ReadPixels(info, destination, rowBytes, 0, 0);
    }

    /// <summary>An image of the current contents for a canvas on <paramref name="target"/> (null for CPU canvases). Owned images must be disposed.</summary>
    internal (SKImage Image, bool Owned) Snapshot(GpuWindowSurface? target)
    {
        VerifyIdle();
        if (target is not null)
        {
            try { Bind(target); } catch (Exception error) when (error is NotSupportedException or InvalidOperationException) { }
            if (gpu is { } resource && resource.Device == target) return (resource.Surface.Snapshot(), true);
        }
        if (gpu is not null)
        {
            if (rasterCopyVersion != Version || rasterCopy is null)
            {
                rasterCopy?.Dispose(); rasterCopy = null;
                using var copy = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
                if (!ReadPixels(copy.Info, copy.GetPixels(), copy.RowBytes)) throw new InvalidOperationException("Could not read render texture pixels.");
                copy.SetImmutable(); rasterCopy = SKImage.FromBitmap(copy); rasterCopyVersion = Version;
            }
            return (rasterCopy, false);
        }
        EnsureCpu();
        return (cpuSurface!.Snapshot(), true);
    }

    /// <summary>Move the pixels to <paramref name="target"/>'s GPU memory, keeping the contents. The target must be current.</summary>
    internal void Bind(GpuWindowSurface target)
    {
        if (gpu?.Device == target || target.IsDisposed) return;
        if (gpu is not null) MoveToCpu();
        using var scope = GpuWindowSurface.Current != target ? target.Activate() : default(GpuWindowSurface.ActivationScope?);
        var context = target.Context;
        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        uint texture = 0; SKSurface? surface = null;
        if (target.Gl is { } gl)
        {
            // Own the GL texture so native code can render into it; a bottom-left origin keeps GL rendering upright.
            texture = gl.CreateTexture(width, height);
            context.ResetContext();
            using var backend = new GRBackendTexture(width, height, false, new GRGlTextureInfo(GlInterop.Texture2D, texture, GlInterop.Rgba8));
            surface = SKSurface.Create(context, backend, GRSurfaceOrigin.BottomLeft, SKColorType.Rgba8888);
            if (surface is null) { gl.Delete(texture, 0, 0); texture = 0; }
        }
        surface ??= SKSurface.Create(context, true, info, 0, GRSurfaceOrigin.BottomLeft, null, false)
            ?? throw new NotSupportedException("The GPU could not allocate a render texture.");
        surface.Canvas.Clear(SKColors.Transparent);
        if (cpu is not null)
        {
            using var image = cpuSurface!.Snapshot();
            using var paint = new SKPaint { BlendMode = SKBlendMode.Src };
            surface.Canvas.DrawImage(image, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest), paint);
        }
        surface.Flush();
        ReleaseCpu();
        gpu = new GpuTextureResource(target, surface, texture, 0, 0, this);
        target.Track(gpu);
    }

    private void MoveToCpu()
    {
        var resource = gpu!;
        SwealiumApplication.VerifyAccess();
        using var scope = GpuWindowSurface.Current != resource.Device ? resource.Device.Activate() : default(GpuWindowSurface.ActivationScope?);
        DeviceLost(resource);
        resource.Device.Free(resource);
    }
    /// <summary>Called with <paramref name="resource"/>'s context current, just before its device frees it.</summary>
    internal void DeviceLost(GpuTextureResource resource, bool readBack = true)
    {
        if (gpu != resource) return;
        gpu = null;
        if (!readBack) { Version++; return; }
        EnsureCpu();
        if (!resource.Surface.ReadPixels(cpu!.Info, cpu.GetPixels(), cpu.RowBytes, 0, 0)) cpuSurface!.Canvas.Clear(SKColors.Transparent);
        cpu.NotifyPixelsChanged();
    }

    private void EnsureCpu()
    {
        if (cpu is not null) return;
        cpu = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        if (cpu.GetPixels() == 0) { cpu.Dispose(); cpu = null; throw new InvalidOperationException("Could not allocate render texture pixels."); }
        cpuSurface = SKSurface.Create(cpu.Info, cpu.GetPixels(), cpu.RowBytes);
        if (cpuSurface is null) { ReleaseCpu(); throw new InvalidOperationException("Could not create a render texture surface."); }
        cpuSurface.Canvas.Clear(SKColors.Transparent);
    }
    private void ReleaseCpu() { cpuSurface?.Dispose(); cpuSurface = null; cpu?.Dispose(); cpu = null; }
    private void ReleaseBacking()
    {
        ReleaseCpu();
        rasterCopy?.Dispose(); rasterCopy = null;
        if (gpu is { } resource)
        {
            gpu = null;
            if (resource.Device.IsDisposed) return;
            if (SwealiumApplication.IsUiThread) { using var scope = resource.Device.Activate(); resource.Device.Free(resource); }
            else resource.Device.Release(resource);
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        if (busy) throw new InvalidOperationException("Finish drawing or native rendering before disposing the render texture.");
        ReleaseBacking(); disposed = true;
        GC.SuppressFinalize(this);
    }
}

/// <summary>Native access to a <see cref="RenderTexture"/>, open until disposed. See <see cref="RenderTexture.BeginNativeRendering"/>.</summary>
public sealed class NativeRenderAccess : IDisposable
{
    private readonly RenderTexture texture;
    private readonly GpuWindowSurface.ActivationScope? scope;
    private bool disposed;
    internal NativeRenderAccess(RenderTexture texture, NativeRenderFrame frame, GpuWindowSurface.ActivationScope? scope)
    { this.texture = texture; Frame = frame; this.scope = scope; }
    /// <summary>The target description to hand to native code. Valid until this object is disposed.</summary>
    public NativeRenderFrame Frame { get; }
    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        try { texture.EndNative(); } finally { scope?.Dispose(); }
    }
}
