using System.Runtime.InteropServices;
namespace Swealium.Graphics;

/// <summary>A graphics API. Values match <c>SW_BACKEND_*</c> in <c>swealium_render_surface.h</c>.</summary>
public enum GraphicsBackend
{
    /// <summary>CPU rasterization; no GPU device. Used when hardware acceleration is off or unavailable.</summary>
    Software = 0,
    OpenGL = 1,
    Vulkan = 2,
    Metal = 3,
    Direct3D = 4,
}

/// <summary>Byte order of a 32-bit pixel. Values match <c>SW_PIXEL_*</c>.</summary>
public enum RenderPixelFormat { Rgba8888 = 0, Bgra8888 = 1 }

/// <summary>How the alpha channel of a pixel is interpreted. Values match <c>SW_ALPHA_*</c>.</summary>
public enum RenderAlphaMode
{
    /// <summary>Color channels are already multiplied by alpha (the GPU-native form).</summary>
    Premultiplied = 0,
    /// <summary>Color channels are independent of alpha, as most image files store them.</summary>
    Unpremultiplied = 1,
    /// <summary>Alpha is ignored and every pixel is fully opaque.</summary>
    Opaque = 2,
}

/// <summary>Which row of a texture is shown at the top. OpenGL renders bottom-up; most other APIs top-down.</summary>
public enum SurfaceOrigin { TopLeft = 0, BottomLeft = 1 }

/// <summary>Result codes of the native API. Values match <c>SW_RESULT_*</c>; negative values are failures.</summary>
public enum RenderSurfaceResult
{
    Ok = 0,
    /// <summary>The call did nothing because there is nothing to do yet, such as a surface with no pixel size.</summary>
    NotReady = 1,
    InvalidHandle = -1,
    InvalidArgument = -2,
    /// <summary>The surface's mode does not support the call, such as locking pixels in RenderTexture mode.</summary>
    WrongMode = -3,
    /// <summary>No buffer became free before the timeout.</summary>
    Timeout = -4,
    /// <summary>The current graphics backend cannot perform the call.</summary>
    NotSupported = -5,
    /// <summary>The call is in the wrong state, such as unlocking a buffer that is not locked.</summary>
    InvalidState = -6,
}

/// <summary>A rectangle in whole pixels. C-compatible (<c>sw_rect</c>).</summary>
[StructLayout(LayoutKind.Sequential)]
public struct PixelRect : IEquatable<PixelRect>
{
    public int X, Y, Width, Height;
    public PixelRect(int x, int y, int width, int height) { X = x; Y = y; Width = width; Height = height; }
    public readonly bool IsEmpty => Width <= 0 || Height <= 0;
    public readonly PixelRect Union(PixelRect other)
    {
        if (IsEmpty) return other; if (other.IsEmpty) return this;
        int left = Math.Min(X, other.X), top = Math.Min(Y, other.Y);
        int right = Math.Max(X + Width, other.X + other.Width), bottom = Math.Max(Y + Height, other.Y + other.Height);
        return new(left, top, right - left, bottom - top);
    }
    public readonly PixelRect Intersect(int width, int height)
    {
        int left = Math.Clamp(X, 0, width), top = Math.Clamp(Y, 0, height);
        int right = Math.Clamp(X + Math.Max(0, Width), 0, width), bottom = Math.Clamp(Y + Math.Max(0, Height), 0, height);
        return new(left, top, right - left, bottom - top);
    }
    public readonly bool Equals(PixelRect other) => X == other.X && Y == other.Y && Width == other.Width && Height == other.Height;
    public override readonly bool Equals(object? obj) => obj is PixelRect other && Equals(other);
    public override readonly int GetHashCode() => HashCode.Combine(X, Y, Width, Height);
    public static bool operator ==(PixelRect left, PixelRect right) => left.Equals(right);
    public static bool operator !=(PixelRect left, PixelRect right) => !left.Equals(right);
    public override readonly string ToString() => $"{X},{Y} {Width}x{Height}";
}

/// <summary>
/// Everything native code needs to render one frame: the target's size and format, CPU pixels when it lives in memory,
/// and the GPU device, texture and framebuffer when it lives on the GPU. C-compatible (<c>sw_render_frame</c>).
/// Pointers are valid only for the duration of the callback or lock that produced the frame.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct NativeRenderFrame
{
    /// <summary>Size of this struct in bytes, for forward compatibility.</summary>
    public uint StructSize;
    public GraphicsBackend Backend;
    public int Width, Height;
    public RenderPixelFormat PixelFormat;
    public RenderAlphaMode AlphaMode;
    public SurfaceOrigin Origin;
    /// <summary>Bytes per row of <see cref="Pixels"/>; 0 when the target has no CPU memory.</summary>
    public int Stride;
    /// <summary>Writable CPU pixels, or null when the target lives on the GPU.</summary>
    public nint Pixels;
    /// <summary>OpenGL: the window's GL context (an <c>SDL_GLContext</c>). Null for software targets.</summary>
    public nint Device;
    /// <summary>OpenGL: address of <c>SDL_GL_GetProcAddress</c>, for loading GL functions. Null otherwise.</summary>
    public nint GetProcAddress;
    /// <summary>OpenGL: texture name of the color target. 0 when there is none.</summary>
    public ulong Texture;
    /// <summary>OpenGL: texture target, such as <c>GL_TEXTURE_2D</c>.</summary>
    public uint TextureTarget;
    /// <summary>OpenGL: sized internal format, such as <c>GL_RGBA8</c>.</summary>
    public uint TextureFormat;
    /// <summary>OpenGL: framebuffer object with the texture (and depth-stencil, if requested) attached, already bound.</summary>
    public uint Framebuffer;
    /// <summary>Frames since this buffer's contents were last presented; 0 means undefined contents that must be fully redrawn.</summary>
    public int BufferAge;
    public long FrameNumber;
    public double TimeSeconds;
    public double DeltaSeconds;
    public static unsafe uint Size => (uint)sizeof(NativeRenderFrame);
}

/// <summary>
/// Describes a GPU texture owned by someone else, so Swealium can sample it without copying.
/// Backend-agnostic and C-compatible (<c>sw_gpu_texture</c>); fill the fields for one backend, or use the factory methods.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct GpuTextureDescriptor
{
    public uint StructSize;
    public GraphicsBackend Backend;
    public int Width, Height;
    /// <summary>How the texture's pixels map to Swealium colors.</summary>
    public RenderPixelFormat PixelFormat;
    public RenderAlphaMode AlphaMode;
    public SurfaceOrigin Origin;
    /// <summary>Nonzero when the texture has a full mip chain.</summary>
    public int MipMapped;
    /// <summary>OpenGL texture name, <c>VkImage</c>, <c>id&lt;MTLTexture&gt;</c> or <c>ID3D12Resource*</c>. Metal and Direct3D handles must be live objects; Swealium retains them while in use.</summary>
    public ulong Handle;
    /// <summary>OpenGL texture target (<c>GL_TEXTURE_2D</c> when 0).</summary>
    public uint Target;
    /// <summary>OpenGL sized internal format, <c>VkFormat</c> or <c>DXGI_FORMAT</c>. Ignored by Metal.</summary>
    public uint NativeFormat;
    /// <summary>Vulkan <c>VkImageLayout</c> or Direct3D 12 <c>D3D12_RESOURCE_STATES</c> at the time Swealium samples it.</summary>
    public uint LayoutOrState;
    /// <summary>Vulkan queue family that owns the image (<c>VK_QUEUE_FAMILY_IGNORED</c> for exclusive use).</summary>
    public uint QueueFamily;
    /// <summary>Vulkan <c>VkDeviceMemory</c> bound to the image, its offset and size.</summary>
    public ulong Memory, MemoryOffset, MemorySize;
    public int LevelCount, SampleCount;

    private static GpuTextureDescriptor Create(GraphicsBackend backend, ulong handle, int width, int height, SurfaceOrigin origin) => new()
    {
        StructSize = Size, Backend = backend, Handle = handle, Width = width, Height = height, Origin = origin, LevelCount = 1, SampleCount = 1,
    };
    /// <summary>An OpenGL texture created in the window's GL context or a context sharing objects with it.</summary>
    public static GpuTextureDescriptor OpenGL(uint texture, int width, int height, uint target = 0x0DE1, uint internalFormat = 0x8058, SurfaceOrigin origin = SurfaceOrigin.BottomLeft)
    { var d = Create(GraphicsBackend.OpenGL, texture, width, height, origin); d.Target = target; d.NativeFormat = internalFormat; return d; }
    /// <summary>A Vulkan image in a layout Swealium may sample (normally <c>VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL</c> = 5).</summary>
    public static GpuTextureDescriptor Vulkan(ulong image, int width, int height, uint vkFormat, uint imageLayout = 5, ulong memory = 0, ulong memoryOffset = 0, ulong memorySize = 0, uint queueFamily = 0xFFFFFFFF)
    {
        var d = Create(GraphicsBackend.Vulkan, image, width, height, SurfaceOrigin.TopLeft);
        d.NativeFormat = vkFormat; d.LayoutOrState = imageLayout; d.Memory = memory; d.MemoryOffset = memoryOffset; d.MemorySize = memorySize; d.QueueFamily = queueFamily; return d;
    }
    /// <summary>A Metal texture (<c>id&lt;MTLTexture&gt;</c>).</summary>
    public static GpuTextureDescriptor Metal(nint texture, int width, int height) => Create(GraphicsBackend.Metal, (ulong)texture, width, height, SurfaceOrigin.TopLeft);
    /// <summary>A Direct3D 12 resource in a state Swealium may sample (normally <c>D3D12_RESOURCE_STATE_PIXEL_SHADER_RESOURCE</c> = 0x80).</summary>
    public static GpuTextureDescriptor Direct3D(nint resource, int width, int height, uint dxgiFormat = 28, uint resourceState = 0x80)
    { var d = Create(GraphicsBackend.Direct3D, (ulong)resource, width, height, SurfaceOrigin.TopLeft); d.NativeFormat = dxgiFormat; d.LayoutOrState = resourceState; return d; }

    public static unsafe uint Size => (uint)sizeof(GpuTextureDescriptor);

    internal readonly void Validate()
    {
        if (StructSize != 0 && StructSize < Size) throw new ArgumentException("The descriptor's StructSize is smaller than this version of Swealium expects.");
        if (!Enum.IsDefined(Backend) || Backend == GraphicsBackend.Software) throw new ArgumentException("A shared texture needs a GPU backend.");
        if (Width <= 0 || Height <= 0 || Width > RenderTexture.MaximumDimension || Height > RenderTexture.MaximumDimension) throw new ArgumentException("Shared texture size is out of range.");
        if (Handle == 0) throw new ArgumentException("The shared texture handle is null.");
        if (!Enum.IsDefined(PixelFormat) || !Enum.IsDefined(AlphaMode) || !Enum.IsDefined(Origin)) throw new ArgumentException("Shared texture format, alpha mode or origin is undefined.");
    }
}
