using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using SkiaSharp;
using Swealium.Graphics;
namespace Swealium.UI;

/// <summary>Where a <see cref="RenderSurface"/>'s pixels come from.</summary>
public enum RenderSurfaceMode
{
    /// <summary>Draw into an offscreen <see cref="Graphics.RenderTexture"/> with a <see cref="DrawingContext"/> or native GPU code. GPU-backed when the window is.</summary>
    RenderTexture,
    /// <summary>Show a GPU texture owned by the application or a native library, without copying it.</summary>
    SharedTexture,
    /// <summary>Write CPU pixel buffers; Swealium uploads only what changed to a GPU texture and shows it from there.</summary>
    GpuTransfer,
    /// <summary>Write CPU pixel buffers that are shown directly. Works everywhere.</summary>
    CpuPixels,
}

/// <summary>When a <see cref="RenderSurface"/> raises <see cref="RenderSurface.Render"/>.</summary>
public enum RenderSurfaceUpdateMode
{
    /// <summary>Only after <see cref="RenderSurface.Invalidate"/>, a size or device change, or lost content. The last frame is shown in between.</summary>
    OnDemand,
    /// <summary>Every displayed frame, for animation, games and video.</summary>
    Continuous,
    /// <summary>Never; the application updates the texture, pixel buffers or shared texture itself.</summary>
    Manual,
}

/// <summary>How a <see cref="RenderSurface"/> chooses its size in pixels.</summary>
public enum RenderResolution
{
    /// <summary>One pixel per physical display pixel of the widget's content area (sharp on high-DPI screens), times <see cref="RenderSurface.RenderScale"/>.</summary>
    DevicePixels,
    /// <summary>One pixel per layout unit, times <see cref="RenderSurface.RenderScale"/>.</summary>
    LayoutUnits,
    /// <summary>Exactly <see cref="RenderSurface.PixelWidth"/> × <see cref="RenderSurface.PixelHeight"/>, scaled to fit by <see cref="RenderSurface.Stretch"/>.</summary>
    Fixed,
}

/// <summary>Whether a <see cref="RenderSurface"/> could present the way it was asked to.</summary>
public enum RenderSurfaceStatus
{
    /// <summary>Presenting in the requested mode.</summary>
    Ready,
    /// <summary>Nothing has been rendered, pushed or shared yet, or the surface has no size.</summary>
    NoContent,
    /// <summary>Presenting in a simpler mode because the window cannot do the requested one, such as on a software-rendered window. See <see cref="RenderSurface.StatusMessage"/>.</summary>
    Fallback,
    /// <summary>The requested content cannot be shown at all here. See <see cref="RenderSurface.StatusMessage"/>.</summary>
    Unsupported,
    /// <summary>The last frame failed, such as a native callback returning an error. See <see cref="RenderSurface.StatusMessage"/>.</summary>
    Error,
}

/// <summary>One frame of a <see cref="RenderSurface"/>. Valid only during <see cref="RenderSurface.Render"/>.</summary>
public sealed class RenderSurfaceRenderEventArgs
{
    private readonly RenderSurface owner;
    private RenderTexture.DrawSession? session;
    private bool ended;
    internal RenderSurfaceRenderEventArgs(RenderSurface owner) => this.owner = owner;
    /// <summary>The mode this frame actually renders in; differs from <see cref="RenderSurface.Mode"/> during a fallback.</summary>
    public RenderSurfaceMode Mode { get; internal init; }
    public GraphicsBackend Backend { get; internal init; }
    public int PixelWidth { get; internal init; }
    public int PixelHeight { get; internal init; }
    /// <summary>Pixels per layout unit horizontally.</summary>
    public float PixelScale { get; internal init; }
    public long FrameNumber { get; internal init; }
    /// <summary>Time since the surface first rendered.</summary>
    public TimeSpan Time { get; internal init; }
    /// <summary>Time since the previous render.</summary>
    public TimeSpan Delta { get; internal init; }
    /// <summary>True when the previous contents are gone (first frame, resize, device change) and everything must be redrawn.</summary>
    public bool IsContentLost { get; internal init; }
    /// <summary>The render target in <see cref="RenderSurfaceMode.RenderTexture"/> mode, otherwise null.</summary>
    public RenderTexture? Texture { get; internal init; }
    /// <summary>The locked back buffer in the pixel-buffer modes, otherwise null. It is presented after the handler returns.</summary>
    public PixelBufferLock? Pixels { get; internal init; }
    /// <summary>
    /// The device description for native code. In <see cref="RenderSurfaceMode.SharedTexture"/> mode it names the GL context
    /// to create shared textures in (no target is attached). Use <see cref="BeginNativeRendering"/> to render into the texture.
    /// </summary>
    public NativeRenderFrame NativeFrame { get; internal init; }
    /// <summary>
    /// Draw into the texture in pixel coordinates (RenderTexture mode). Opening it after native rendering starts a new drawing pass.
    /// </summary>
    /// <exception cref="InvalidOperationException">The mode has no texture, or the event has finished.</exception>
    public DrawingContext Drawing
    {
        get
        {
            Verify();
            if (Texture is null) throw new InvalidOperationException("Drawing is only available in RenderTexture mode; use Pixels or NativeFrame.");
            session ??= Texture.BeginDraw();
            return session.Context;
        }
    }
    /// <summary>Render into the texture with native code; see <see cref="RenderTexture.BeginNativeRendering"/>. Dispose before drawing again.</summary>
    public NativeRenderAccess BeginNativeRendering()
    {
        Verify();
        if (Texture is null) throw new InvalidOperationException("Native rendering into a texture is only available in RenderTexture mode.");
        EndDrawing();
        return Texture.BeginNative(FrameNumber, Time, Delta);
    }
    /// <summary>Request another render without waiting for <see cref="RenderSurface.Invalidate"/>; useful for OnDemand animation.</summary>
    public void RequestNextFrame() => owner.Invalidate();
    internal void EndDrawing() { session?.Dispose(); session = null; }
    internal void End() { EndDrawing(); ended = true; }
    private void Verify() { if (ended) throw new InvalidOperationException("Render event arguments are only valid during the event."); }
}

/// <summary>
/// A low-level rendering surface. Render with a <see cref="DrawingContext"/>, native GPU code, CPU pixel buffers written from any thread,
/// or an external GPU texture, and present the result scaled, aligned and filtered like an image.
/// Works on GPU and software windows alike, falling back gracefully when a mode needs a GPU the window does not have.
/// Native code can drive it through the C API in <c>swealium_render_surface.h</c> (see <see cref="NativeApi"/>).
/// Dispose it when it is no longer shown to free its textures and buffers.
/// </summary>
public partial class RenderSurface : Widget, IDisposable
{
    private RenderSurfaceMode mode = RenderSurfaceMode.RenderTexture;
    private RenderSurfaceUpdateMode updateMode = RenderSurfaceUpdateMode.OnDemand;
    private RenderResolution resolution = RenderResolution.DevicePixels;
    private PixelPresentMode presentMode = PixelPresentMode.Mailbox;
    private RenderPixelFormat pixelFormat = RenderPixelFormat.Rgba8888;
    private RenderAlphaMode alphaMode = RenderAlphaMode.Premultiplied;
    private ImageStretch stretch = ImageStretch.Fill;
    private Alignment horizontal = Alignment.Center, vertical = Alignment.Center;
    private BitmapInterpolation interpolation = BitmapInterpolation.Linear;
    private Size preferredSize = new(320, 180);
    private float renderScale = 1;
    private int fixedWidth = 256, fixedHeight = 256;
    private volatile int pixelWidth, pixelHeight;
    private RenderTexture? texture, ownedTexture, transfer;
    private readonly PixelSwapChain chain = new();
    private int invalidated = 1;
    private bool rendering, disposed, contentLost = true;
    private GpuWindowSurface? lastDevice;
    private GraphicsBackend activeBackend = GraphicsBackend.Software;
    private RenderSurfaceMode effectiveMode;
    private long frameNumber, lastFrameTimestamp, firstFrameTimestamp;
    private SKImage? pixelImage;
    private (nint Pointer, long Version) pixelImageKey;
    private long uploadedVersion = -1;

    public RenderSurface() { IsHitTestVisible = true; }

    /// <summary>Where the pixels come from. Changing it re-renders.</summary>
    public RenderSurfaceMode Mode { get => mode; set { Defined(value); if (mode == value) return; mode = value; contentLost = true; Invalidate(); } }
    public RenderSurfaceUpdateMode UpdateMode { get => updateMode; set { Defined(value); updateMode = value; Invalidate(); } }
    /// <summary>Buffering for the pixel-buffer modes. Default <see cref="PixelPresentMode.Mailbox"/>.</summary>
    public PixelPresentMode PresentMode { get => presentMode; set { Defined(value); presentMode = value; ConfigureChain(); } }
    public RenderResolution Resolution { get => resolution; set { Defined(value); resolution = value; InvalidateLayout(); Invalidate(); } }
    /// <summary>Byte order of pixel buffers (pixel-buffer modes). BGRA suits many video decoders and Windows APIs.</summary>
    public RenderPixelFormat PixelFormat { get => pixelFormat; set { Defined(value); pixelFormat = value; ConfigureChain(); } }
    /// <summary>Alpha interpretation of pixel buffers (pixel-buffer modes).</summary>
    public RenderAlphaMode AlphaMode { get => alphaMode; set { Defined(value); alphaMode = value; ConfigureChain(); } }
    /// <summary>How the rendered image fills the content area. Default <see cref="ImageStretch.Fill"/>.</summary>
    public ImageStretch Stretch { get => stretch; set { Defined(value); stretch = value; } }
    public Alignment HorizontalContentAlignment { get => horizontal; set { Defined(value); horizontal = value; } }
    public Alignment VerticalContentAlignment { get => vertical; set { Defined(value); vertical = value; } }
    /// <summary>Filtering when the image is scaled. Use Nearest for pixel art or exact 1:1 inspection.</summary>
    public BitmapInterpolation Interpolation { get => interpolation; set { Defined(value); interpolation = value; } }
    /// <summary>Shown behind the image, and alone while there is no content.</summary>
    public Color Background { get; set; } = Color.Transparent;
    /// <summary>Size requested from layout when Width/Height are not set.</summary>
    public Size PreferredSize { get => preferredSize; set { LayoutEngine.ValidateSize(value, false); preferredSize = value; InvalidateLayout(); } }
    /// <summary>Multiplier for automatic resolutions, 0.05–4. Below 1 renders fewer pixels and upscales (dynamic resolution).</summary>
    public float RenderScale
    {
        get => renderScale;
        set { if (!float.IsFinite(value) || value < .05f || value > 4) throw new ArgumentOutOfRangeException(nameof(value)); renderScale = value; Invalidate(); }
    }
    /// <summary>Current width in pixels (0 before the first layout). Setting it switches <see cref="Resolution"/> to Fixed.</summary>
    public int PixelWidth { get => pixelWidth; set { RenderTexture.ValidateSize(value, 1); fixedWidth = value; resolution = RenderResolution.Fixed; Invalidate(); } }
    /// <summary>Current height in pixels (0 before the first layout). Setting it switches <see cref="Resolution"/> to Fixed.</summary>
    public int PixelHeight { get => pixelHeight; set { RenderTexture.ValidateSize(1, value); fixedHeight = value; resolution = RenderResolution.Fixed; Invalidate(); } }
    /// <summary>
    /// The RenderTexture-mode target. By default the surface owns one and sizes it to <see cref="PixelWidth"/> × <see cref="PixelHeight"/>.
    /// Assign your own to share it between surfaces; the surface then borrows it, never resizes or disposes it.
    /// </summary>
    public RenderTexture? Texture
    {
        get => texture ?? ownedTexture;
        set { ObjectDisposedException.ThrowIf(value?.IsDisposed == true, value!); texture = value; contentLost = true; Invalidate(); }
    }
    /// <summary>Give the owned texture a depth-stencil buffer for native 3D rendering.</summary>
    public bool DepthStencil { get; set { if (field == value) return; field = value; ownedTexture?.Dispose(); ownedTexture = null; contentLost = true; Invalidate(); } }
    public RenderSurfaceStatus Status { get; private set; } = RenderSurfaceStatus.NoContent;
    /// <summary>Why the status is not Ready, in plain words; null when Ready.</summary>
    public string? StatusMessage { get; private set; }
    /// <summary>The graphics backend of the window this surface last rendered in.</summary>
    public GraphicsBackend ActiveBackend => activeBackend;
    /// <summary>The mode the last frame actually used; differs from <see cref="Mode"/> during a fallback.</summary>
    public RenderSurfaceMode EffectiveMode => effectiveMode;
    /// <summary>Number of frames rendered so far.</summary>
    public long FrameNumber => frameNumber;
    public bool IsDisposed => disposed;

    /// <summary>Raised on the UI thread when the surface needs new content; see <see cref="UpdateMode"/>.</summary>
    public event Action<RenderSurfaceRenderEventArgs>? Render;
    /// <summary>Raised on the UI thread when <see cref="Status"/> or <see cref="StatusMessage"/> changes.</summary>
    public event Action<RenderSurfaceStatus>? StatusChanged;
    /// <summary>Raised on the UI thread when the pixel size changes, before the next render.</summary>
    public event Action<int, int>? PixelSizeChanged;
    protected virtual void OnRender(RenderSurfaceRenderEventArgs e) => Render?.Invoke(e);

    /// <summary>Request a render on the next frame. Safe from any thread.</summary>
    public void Invalidate() => Interlocked.Exchange(ref invalidated, 1);

    private static void Defined<T>(T value) where T : struct, Enum { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); }
    private void ConfigureChain() => chain.Configure(pixelWidth, pixelHeight, presentMode, pixelFormat, alphaMode);
    private bool HasRenderers => Render is not null || NativeCallbackSet;

    /// <summary>
    /// Lock the next back buffer for writing (pixel-buffer modes). Safe from any thread; only one buffer can be locked at a time.
    /// Returns false when the timeout passes, the surface has no size yet, or the mode is not a pixel-buffer mode.
    /// </summary>
    public bool TryLockPixels(TimeSpan timeout, [NotNullWhen(true)] out PixelBufferLock? buffer)
    {
        buffer = null;
        if (disposed || mode is not (RenderSurfaceMode.CpuPixels or RenderSurfaceMode.GpuTransfer)) return false;
        if (chain.TryLock(timeout, out var frame) != RenderSurfaceResult.Ok) return false;
        buffer = new PixelBufferLock(chain, frame);
        return true;
    }
    /// <summary>Lock the next back buffer, waiting up to one second. Safe from any thread.</summary>
    /// <exception cref="TimeoutException">No buffer became free, or the surface has no size yet.</exception>
    public PixelBufferLock LockPixels() => TryLockPixels(TimeSpan.FromSeconds(1), out var buffer) ? buffer : throw new TimeoutException("No pixel buffer is available. Check Mode and that the surface has been laid out.");

    protected override Size MeasureContent(Size available) => PreferredSize;

    public override void Draw(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (rendering) throw new InvalidOperationException("RenderSurface drawing cannot be reentered.");
        var bounds = ContentBounds;
        if (Background.A != 0 || Background.IsGradient) context.FillRectangle(new(0, 0, ActualWidth, ActualHeight), Background, Radii);
        RunReleaseCallbacks();
        if (disposed || context is not SkiaDrawingContext skia) return;
        rendering = true;
        try { DrawFrame(skia, bounds); }
        finally { rendering = false; }
    }

    private void DrawFrame(SkiaDrawingContext skia, Rect bounds)
    {
        var device = skia.Device;
        activeBackend = device is null ? GraphicsBackend.Software : GpuWindowSurface.Backend;
        if (device != lastDevice) { lastDevice = device; contentLost = true; Interlocked.Exchange(ref invalidated, 1); }

        // Pixel size from the content area and the canvas transform, so DPI scaling and widget transforms stay sharp.
        var matrix = skia.Canvas.TotalMatrix;
        float scaleX = resolution == RenderResolution.LayoutUnits ? 1 : MathF.Sqrt(matrix.ScaleX * matrix.ScaleX + matrix.SkewY * matrix.SkewY);
        float scaleY = resolution == RenderResolution.LayoutUnits ? 1 : MathF.Sqrt(matrix.SkewX * matrix.SkewX + matrix.ScaleY * matrix.ScaleY);
        int width, height;
        if (resolution == RenderResolution.Fixed) { width = fixedWidth; height = fixedHeight; }
        else
        {
            width = Pixels(bounds.Width * scaleX * renderScale); height = Pixels(bounds.Height * scaleY * renderScale);
            if (width == 0 || height == 0) width = height = 0;
        }
        if (width != pixelWidth || height != pixelHeight)
        {
            pixelWidth = width; pixelHeight = height; contentLost = true;
            ConfigureChain();
            Interlocked.Exchange(ref invalidated, 1);
            PixelSizeChanged?.Invoke(width, height);
        }
        else ConfigureChain();
        if (width == 0 || height == 0 || bounds.Width <= 0 || bounds.Height <= 0) { SetStatus(RenderSurfaceStatus.NoContent, null); return; }

        long now = Stopwatch.GetTimestamp();
        if (firstFrameTimestamp == 0) firstFrameTimestamp = lastFrameTimestamp = now;
        bool due = updateMode != RenderSurfaceUpdateMode.Manual && (updateMode == RenderSurfaceUpdateMode.Continuous || Interlocked.Exchange(ref invalidated, 0) == 1);
        if (updateMode == RenderSurfaceUpdateMode.Continuous) Interlocked.Exchange(ref invalidated, 0);

        SKImage? image = null; bool owned = false;
        var status = (RenderSurfaceStatus.Ready, (string?)null);
        var requested = mode;
        if (requested == RenderSurfaceMode.SharedTexture)
        {
            var shared = SharedImage(device, out var problem);
            if (problem is null)
            {
                effectiveMode = RenderSurfaceMode.SharedTexture;
                if (due) Raise(device, width, height, now, null, null);
                image = shared; status = shared is null ? (RenderSurfaceStatus.NoContent, null) : status;
            }
            else { requested = RenderSurfaceMode.RenderTexture; status = (RenderSurfaceStatus.Fallback, problem + " Render draws a fallback image instead."); }
        }
        if (requested == RenderSurfaceMode.RenderTexture)
        {
            effectiveMode = RenderSurfaceMode.RenderTexture;
            var target = TargetTexture(width, height);
            if (device is not null)
            {
                try { target.Bind(device); }
                catch (Exception error) when (error is NotSupportedException or InvalidOperationException)
                { status = (RenderSurfaceStatus.Fallback, $"The GPU could not allocate the render texture ({error.Message}); rendering in CPU memory."); }
            }
            if (due) Raise(device, width, height, now, target, null);
            if (target.Version == 0 && !HasRenderers && status.Item1 == RenderSurfaceStatus.Ready) status = (RenderSurfaceStatus.NoContent, null);
            (image, owned) = target.Snapshot(device);
        }
        else if (requested is RenderSurfaceMode.CpuPixels or RenderSurfaceMode.GpuTransfer)
        {
            effectiveMode = requested;
            if (requested == RenderSurfaceMode.GpuTransfer && device is null)
            {
                effectiveMode = RenderSurfaceMode.CpuPixels;
                status = (RenderSurfaceStatus.Fallback, "GPU transfer needs a hardware-accelerated window; showing the pixel buffer directly.");
            }
            if (due && HasRenderers)
            {
                if (chain.TryLock(TimeSpan.Zero, out var frame) == RenderSurfaceResult.Ok)
                {
                    var buffer = new PixelBufferLock(chain, frame);
                    try { Raise(device, width, height, now, null, buffer); }
                    finally { buffer.Unlock(); }
                }
                else Invalidate(); // A producer holds the buffer; try again next frame.
            }
            (image, owned) = PixelImage(device, effectiveMode == RenderSurfaceMode.GpuTransfer);
            if (image is null && status.Item1 == RenderSurfaceStatus.Ready) status = (RenderSurfaceStatus.NoContent, null);
        }
        if (nativeError is { } failure) status = (RenderSurfaceStatus.Error, failure);
        SetStatus(status.Item1, status.Item2);
        if (image is null) return;
        try
        {
            var intrinsic = new Size(image.Width / Math.Max(scaleX * (resolution == RenderResolution.Fixed ? 1 : renderScale), 1e-3f), image.Height / Math.Max(scaleY * (resolution == RenderResolution.Fixed ? 1 : renderScale), 1e-3f));
            var destination = ImageLayout.Fit(intrinsic, bounds, stretch, horizontal, vertical);
            skia.DrawImage(image, new(0, 0, image.Width, image.Height), destination, 1, interpolation, bounds);
        }
        finally { if (owned) image.Dispose(); }
    }
    private static int Pixels(float value) => float.IsFinite(value) ? (int)Math.Clamp(MathF.Ceiling(value - .001f), 0, RenderTexture.MaximumDimension) : 0;

    private RenderTexture TargetTexture(int width, int height)
    {
        if (texture is { IsDisposed: false } borrowed) return borrowed;
        if (ownedTexture is null || ownedTexture.IsDisposed) { ownedTexture = new RenderTexture(width, height, DepthStencil); contentLost = true; }
        else if (ownedTexture.Width != width || ownedTexture.Height != height) { ownedTexture.Resize(width, height); contentLost = true; }
        return ownedTexture;
    }

    private void Raise(GpuWindowSurface? device, int width, int height, long now, RenderTexture? target, PixelBufferLock? pixels)
    {
        var time = Stopwatch.GetElapsedTime(firstFrameTimestamp, now);
        var delta = Stopwatch.GetElapsedTime(lastFrameTimestamp, now);
        lastFrameTimestamp = now; frameNumber++;
        var native = pixels?.Frame ?? DeviceFrame(device, width, height);
        native.FrameNumber = frameNumber; native.TimeSeconds = time.TotalSeconds; native.DeltaSeconds = delta.TotalSeconds;
        var args = new RenderSurfaceRenderEventArgs(this)
        {
            Mode = effectiveMode, Backend = activeBackend, PixelWidth = width, PixelHeight = height,
            PixelScale = ActualWidth > 0 ? width / Math.Max(ContentBounds.Width, 1e-3f) : 1,
            FrameNumber = frameNumber, Time = time, Delta = delta, IsContentLost = contentLost,
            Texture = target, Pixels = pixels, NativeFrame = native,
        };
        contentLost = false;
        nativeError = null;
        bool rawGpu = target is null && pixels is null && device is not null;
        if (rawGpu) device!.Context.Flush();
        try
        {
            if (target is not null && NativeCallbackSet)
            {
                using var access = target.BeginNative(frameNumber, time, delta);
                var frame = access.Frame;
                InvokeNativeCallback(ref frame);
            }
            else if (NativeCallbackSet) { var frame = native; InvokeNativeCallback(ref frame); }
            OnRender(args);
        }
        finally { args.End(); if (rawGpu) device!.Context.ResetContext(); }
    }
    private static NativeRenderFrame DeviceFrame(GpuWindowSurface? device, int width, int height) => new()
    {
        StructSize = NativeRenderFrame.Size, Backend = device is null ? GraphicsBackend.Software : GpuWindowSurface.Backend, Width = width, Height = height,
        Device = device?.GlContext ?? 0, GetProcAddress = device is null ? 0 : GlInterop.GetProcAddressExport,
        Origin = device is null ? SurfaceOrigin.TopLeft : SurfaceOrigin.BottomLeft,
    };

    private (SKImage? Image, bool Owned) PixelImage(GpuWindowSurface? device, bool transferToGpu)
    {
        if (chain.Acquire() is not { } front) return (null, false);
        var info = new SKImageInfo(front.Width, front.Height, front.Format == RenderPixelFormat.Bgra8888 ? SKColorType.Bgra8888 : SKColorType.Rgba8888,
            front.Alpha switch { RenderAlphaMode.Unpremultiplied => SKAlphaType.Unpremul, RenderAlphaMode.Opaque => SKAlphaType.Opaque, _ => SKAlphaType.Premul });
        if (pixelImage is null || pixelImageKey != (front.Pointer, front.Version) || pixelImage.Width != front.Width || pixelImage.Height != front.Height || pixelImage.ColorType != info.ColorType || pixelImage.AlphaType != info.AlphaType)
        {
            pixelImage?.Dispose();
            pixelImage = SKImage.FromPixels(info, front.Pointer, front.Stride);
            pixelImageKey = (front.Pointer, front.Version);
        }
        if (pixelImage is null) return (null, false);
        if (!transferToGpu || device is null) return (pixelImage, false);

        // Upload into a GPU texture only when a new frame arrived, and only the area that changed.
        bool sized = transfer is { IsDisposed: false } && transfer.Width == front.Width && transfer.Height == front.Height;
        if (!sized) { transfer?.Dispose(); transfer = new RenderTexture(front.Width, front.Height); uploadedVersion = -1; }
        transfer!.Bind(device);
        if (uploadedVersion != front.Version)
        {
            var area = uploadedVersion < 0 || front.Dirty is null ? new PixelRect(0, 0, front.Width, front.Height) : front.Dirty.Value;
            if (uploadedVersion >= 0 && front.Version != uploadedVersion + 1) area = new PixelRect(0, 0, front.Width, front.Height);
            if (!area.IsEmpty)
            {
                using var session = transfer.BeginDraw();
                session.Canvas.ClipRect(SKRect.Create(area.X, area.Y, area.Width, area.Height));
                using var paint = new SKPaint { BlendMode = SKBlendMode.Src };
                session.Canvas.DrawImage(pixelImage, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest), paint);
            }
            uploadedVersion = front.Version;
            LastUploadedArea = area;
        }
        return transfer.Snapshot(device);
    }
    /// <summary>The area uploaded by the last GPU transfer, for diagnostics and tests.</summary>
    internal PixelRect LastUploadedArea { get; private set; }

    private void SetStatus(RenderSurfaceStatus status, string? message)
    {
        if (Status == status && StatusMessage == message) return;
        Status = status; StatusMessage = message;
        StatusChanged?.Invoke(status);
    }

    public void Dispose()
    {
        if (disposed) return;
        if (rendering) throw new InvalidOperationException("A RenderSurface cannot be disposed while it renders.");
        disposed = true;
        ownedTexture?.Dispose(); ownedTexture = null;
        transfer?.Dispose(); transfer = null;
        pixelImage?.Dispose(); pixelImage = null;
        chain.Dispose();
        DisposeShared();
        RunReleaseCallbacks();
        FreeNativeHandle();
        GC.SuppressFinalize(this);
    }
}
