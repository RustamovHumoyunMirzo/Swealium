using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SkiaSharp;
using Swealium.Graphics;
namespace Swealium.UI;

public partial class RenderSurface
{
    // ---- Shared GPU textures -------------------------------------------------------------
    private readonly object sharedGate = new();
    private GpuTextureDescriptor? pendingShared, currentShared;
    private Action? pendingRelease, currentRelease;
    private bool sharedChanged;
    private SKImage? sharedImage;
    private GpuWindowSurface? sharedImageDevice;
    private readonly ConcurrentQueue<Action> releaseQueue = new();
    private string? nativeError;

    /// <summary>The shared texture currently requested, or null.</summary>
    public GpuTextureDescriptor? SharedTexture { get { lock (sharedGate) return sharedChanged ? pendingShared : currentShared; } }

    /// <summary>
    /// Show <paramref name="texture"/> in <see cref="RenderSurfaceMode.SharedTexture"/> mode, starting with the next frame. Safe from any thread.
    /// Swealium only samples the texture; the owner keeps it alive until <paramref name="released"/> runs (on the UI thread, at least one frame
    /// after the texture was replaced or cleared). Render into it on the window's GL context — for example during <see cref="Render"/> —
    /// or synchronize producers on other contexts with fences before calling <see cref="Invalidate"/>.
    /// </summary>
    public void SetSharedTexture(GpuTextureDescriptor texture, Action? released = null)
    {
        texture.Validate();
        if (texture.StructSize == 0) texture.StructSize = GpuTextureDescriptor.Size;
        lock (sharedGate)
        {
            if (sharedChanged && pendingRelease is { } dropped) releaseQueue.Enqueue(dropped);
            pendingShared = texture; pendingRelease = released; sharedChanged = true;
        }
        Invalidate();
    }
    /// <summary>Stop showing the shared texture. Safe from any thread.</summary>
    public void ClearSharedTexture()
    {
        lock (sharedGate)
        {
            if (sharedChanged && pendingRelease is { } dropped) releaseQueue.Enqueue(dropped);
            pendingShared = null; pendingRelease = null; sharedChanged = true;
        }
        Invalidate();
    }

    /// <summary>The image of the current shared texture, or null with <paramref name="problem"/> explaining why it cannot be shown here.</summary>
    private SKImage? SharedImage(GpuWindowSurface? device, out string? problem)
    {
        problem = null;
        lock (sharedGate)
        {
            if (sharedChanged)
            {
                DisposeSharedImage();
                if (currentRelease is { } release) releaseQueue.Enqueue(release);
                currentShared = pendingShared; currentRelease = pendingRelease;
                pendingShared = null; pendingRelease = null; sharedChanged = false;
            }
        }
        if (currentShared is not { } descriptor) return null;
        if (device is null) { problem = "Shared GPU textures need a hardware-accelerated window."; return null; }
        if (descriptor.Backend != GpuWindowSurface.Backend) { problem = $"A {descriptor.Backend} texture cannot be shown in an {GpuWindowSurface.Backend} window."; return null; }
        if (sharedImage is null || sharedImageDevice != device)
        {
            DisposeSharedImage();
            using var backend = CreateBackendTexture(descriptor);
            sharedImage = backend is null ? null : SKImage.FromTexture(device.Context, backend,
                descriptor.Origin == SurfaceOrigin.BottomLeft ? GRSurfaceOrigin.BottomLeft : GRSurfaceOrigin.TopLeft,
                descriptor.PixelFormat == RenderPixelFormat.Bgra8888 ? SKColorType.Bgra8888 : SKColorType.Rgba8888,
                descriptor.AlphaMode switch { RenderAlphaMode.Unpremultiplied => SKAlphaType.Unpremul, RenderAlphaMode.Opaque => SKAlphaType.Opaque, _ => SKAlphaType.Premul });
            sharedImageDevice = device;
            if (sharedImage is null) nativeError = "The shared texture could not be wrapped; check its handle, size and format.";
        }
        return sharedImage;
    }
    /// <summary>Translate the backend-agnostic descriptor into Skia's backend texture, or null when this platform's Skia lacks the backend.</summary>
    internal static GRBackendTexture? CreateBackendTexture(GpuTextureDescriptor d)
    {
        try { return CreateBackendTextureCore(d); }
        catch (Exception error) when (error is InvalidOperationException or NotSupportedException or EntryPointNotFoundException) { return null; }
    }
    private static GRBackendTexture? CreateBackendTextureCore(GpuTextureDescriptor d)
    {
        bool mips = d.MipMapped != 0;
        return d.Backend switch
        {
            GraphicsBackend.OpenGL => new GRBackendTexture(d.Width, d.Height, mips, new GRGlTextureInfo(d.Target == 0 ? GlInterop.Texture2D : d.Target, checked((uint)d.Handle), d.NativeFormat == 0 ? GlInterop.Rgba8 : d.NativeFormat)),
            GraphicsBackend.Vulkan => new GRBackendTexture(d.Width, d.Height, new GRVkImageInfo
            {
                Image = d.Handle, Alloc = new GRVkAlloc { Memory = d.Memory, Offset = d.MemoryOffset, Size = d.MemorySize },
                ImageLayout = d.LayoutOrState, Format = d.NativeFormat, LevelCount = (uint)Math.Max(1, d.LevelCount),
                SampleCount = (uint)Math.Max(1, d.SampleCount), CurrentQueueFamily = d.QueueFamily, ImageUsageFlags = 0x4 /* SAMPLED */,
            }),
            GraphicsBackend.Metal => new GRBackendTexture(d.Width, d.Height, mips, new GRMtlTextureInfo((nint)d.Handle)),
            GraphicsBackend.Direct3D => new GRBackendTexture(d.Width, d.Height, new GRD3DTextureResourceInfo
            {
                Resource = (nint)d.Handle, ResourceState = d.LayoutOrState, Format = d.NativeFormat,
                SampleCount = (uint)Math.Max(1, d.SampleCount), LevelCount = (uint)Math.Max(1, d.LevelCount),
            }),
            _ => null,
        };
    }
    private void DisposeSharedImage() { sharedImage?.Dispose(); sharedImage = null; sharedImageDevice = null; }
    private void DisposeShared()
    {
        lock (sharedGate)
        {
            DisposeSharedImage();
            if (currentRelease is { } a) releaseQueue.Enqueue(a);
            if (pendingRelease is { } b) releaseQueue.Enqueue(b);
            currentShared = pendingShared = null; currentRelease = pendingRelease = null; sharedChanged = false;
        }
    }
    private void RunReleaseCallbacks() { while (releaseQueue.TryDequeue(out var release)) release(); }

    // ---- Native render callback ----------------------------------------------------------
    private readonly object callbackGate = new();
    private nint nativeCallback, nativeCallbackUser;
    private bool NativeCallbackSet { get { lock (callbackGate) return nativeCallback != 0; } }

    /// <summary>
    /// Register a C function called on the UI thread whenever the surface renders, before <see cref="Render"/>:
    /// <c>int32_t callback(void* user_data, const sw_render_frame* frame)</c>. A negative return marks the frame as failed
    /// (<see cref="RenderSurfaceStatus.Error"/>). Pass 0 to remove it. Safe from any thread.
    /// In RenderTexture mode the frame's framebuffer (OpenGL) or pixels (software) are the target; in pixel-buffer modes the
    /// frame is the locked back buffer; in SharedTexture mode it names the device only.
    /// </summary>
    public void SetNativeRenderCallback(nint callback, nint userData)
    {
        lock (callbackGate) { nativeCallback = callback; nativeCallbackUser = callback == 0 ? 0 : userData; }
        Invalidate();
    }
    private unsafe void InvokeNativeCallback(ref NativeRenderFrame frame)
    {
        nint callback, user;
        lock (callbackGate) { callback = nativeCallback; user = nativeCallbackUser; }
        if (callback == 0) return;
        int result;
        fixed (NativeRenderFrame* pointer = &frame) result = ((delegate* unmanaged[Cdecl]<nint, NativeRenderFrame*, int>)callback)(user, pointer);
        if (result < 0) nativeError = $"The native render callback returned {result}.";
    }

    // ---- C API ---------------------------------------------------------------------------
    private static readonly ConcurrentDictionary<nint, WeakReference<RenderSurface>> handles = new();
    private static long nextHandle;
    private nint nativeHandle;
    private PixelBufferLock? nativeLock;
    private readonly object nativeLockGate = new();

    /// <summary>
    /// An opaque handle identifying this surface to the C API (<c>sw_render_surface</c>). Created on first use and valid until
    /// <see cref="Dispose"/>; calls with a stale handle return <c>SW_RESULT_INVALID_HANDLE</c> instead of crashing.
    /// </summary>
    public nint NativeHandle
    {
        get
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (nativeHandle == 0)
            {
                nativeHandle = (nint)Interlocked.Increment(ref nextHandle);
                handles[nativeHandle] = new(this);
            }
            return nativeHandle;
        }
    }
    private void FreeNativeHandle()
    {
        lock (nativeLockGate) { nativeLock?.Unlock(); nativeLock = null; }
        if (nativeHandle != 0) handles.TryRemove(nativeHandle, out _);
        lock (callbackGate) { nativeCallback = nativeCallbackUser = 0; }
    }
    private static RenderSurface? Resolve(nint handle) =>
        handle != 0 && handles.TryGetValue(handle, out var reference) && reference.TryGetTarget(out var surface) && !surface.disposed ? surface : null;

    /// <summary>
    /// Address of the process-wide <c>sw_render_surface_api</c> function table. Give it, together with <see cref="NativeHandle"/>,
    /// to native code; see <c>swealium_render_surface.h</c> in the package's <c>native/include</c> folder.
    /// </summary>
    public static nint NativeApi => apiAddress.Value;
    /// <summary>Version of the C API table layout.</summary>
    public const int NativeApiVersion = 1;

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct ApiTable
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
    private static readonly unsafe Lazy<nint> apiAddress = new(() =>
    {
        var table = (ApiTable*)NativeMemory.AllocZeroed((nuint)sizeof(ApiTable)); // Lives for the process, like any C API table.
        table->StructSize = (uint)sizeof(ApiTable); table->Version = NativeApiVersion;
        table->Invalidate = &NativeInvalidate; table->GetPixelSize = &NativeGetPixelSize;
        table->LockPixels = &NativeLockPixels; table->UnlockPixels = &NativeUnlockPixels;
        table->SetSharedTexture = &NativeSetSharedTexture; table->ClearSharedTexture = &NativeClearSharedTexture;
        table->SetRenderCallback = &NativeSetRenderCallback; table->GetStatus = &NativeGetStatus; table->GetBackend = &NativeGetBackend;
        return (nint)table;
    });

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int NativeInvalidate(nint handle)
    {
        if (Resolve(handle) is not { } surface) return (int)RenderSurfaceResult.InvalidHandle;
        surface.Invalidate(); return 0;
    }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe int NativeGetPixelSize(nint handle, int* width, int* height)
    {
        if (Resolve(handle) is not { } surface) return (int)RenderSurfaceResult.InvalidHandle;
        if (width == null || height == null) return (int)RenderSurfaceResult.InvalidArgument;
        *width = surface.pixelWidth; *height = surface.pixelHeight;
        return *width == 0 ? (int)RenderSurfaceResult.NotReady : 0;
    }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe int NativeLockPixels(nint handle, uint timeoutMilliseconds, NativeRenderFrame* frame)
    {
        try
        {
            if (Resolve(handle) is not { } surface) return (int)RenderSurfaceResult.InvalidHandle;
            if (frame == null) return (int)RenderSurfaceResult.InvalidArgument;
            if (surface.mode is not (RenderSurfaceMode.CpuPixels or RenderSurfaceMode.GpuTransfer)) return (int)RenderSurfaceResult.WrongMode;
            lock (surface.nativeLockGate) if (surface.nativeLock is not null) return (int)RenderSurfaceResult.InvalidState;
            var timeout = timeoutMilliseconds == uint.MaxValue ? Timeout.InfiniteTimeSpan : TimeSpan.FromMilliseconds(timeoutMilliseconds);
            var result = surface.chain.TryLock(timeout, out var locked);
            if (result != RenderSurfaceResult.Ok) return (int)result;
            lock (surface.nativeLockGate) surface.nativeLock = new PixelBufferLock(surface.chain, locked);
            *frame = locked;
            return 0;
        }
        catch (Exception) { return (int)RenderSurfaceResult.InvalidState; }
    }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe int NativeUnlockPixels(nint handle, int present, PixelRect* dirty)
    {
        try
        {
            if (Resolve(handle) is not { } surface) return (int)RenderSurfaceResult.InvalidHandle;
            PixelBufferLock? buffer;
            lock (surface.nativeLockGate) { buffer = surface.nativeLock; surface.nativeLock = null; }
            if (buffer is null) return (int)RenderSurfaceResult.InvalidState;
            buffer.Present = present != 0;
            if (dirty != null) buffer.AddDirtyRect(*dirty); else buffer.MarkAllDirty();
            buffer.Unlock();
            return 0;
        }
        catch (Exception) { return (int)RenderSurfaceResult.InvalidState; }
    }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe int NativeSetSharedTexture(nint handle, GpuTextureDescriptor* texture, nint release, nint user)
    {
        try
        {
            if (Resolve(handle) is not { } surface) return (int)RenderSurfaceResult.InvalidHandle;
            if (texture == null) return (int)RenderSurfaceResult.InvalidArgument;
            Action? released = release == 0 ? null : () => ((delegate* unmanaged[Cdecl]<nint, void>)release)(user);
            surface.SetSharedTexture(*texture, released);
            return 0;
        }
        catch (ArgumentException) { return (int)RenderSurfaceResult.InvalidArgument; }
        catch (Exception) { return (int)RenderSurfaceResult.InvalidState; }
    }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int NativeClearSharedTexture(nint handle)
    {
        if (Resolve(handle) is not { } surface) return (int)RenderSurfaceResult.InvalidHandle;
        surface.ClearSharedTexture(); return 0;
    }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int NativeSetRenderCallback(nint handle, nint callback, nint user)
    {
        if (Resolve(handle) is not { } surface) return (int)RenderSurfaceResult.InvalidHandle;
        surface.SetNativeRenderCallback(callback, user); return 0;
    }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int NativeGetStatus(nint handle) => Resolve(handle) is { } surface ? (int)surface.Status : (int)RenderSurfaceResult.InvalidHandle;
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int NativeGetBackend(nint handle) => Resolve(handle) is { } surface ? (int)surface.activeBackend : (int)RenderSurfaceResult.InvalidHandle;
}
