using System.Runtime.InteropServices;
using Swealium.Native;
namespace Swealium.Graphics;

/// <summary>The few OpenGL entry points Swealium needs to own textures and framebuffers that native code can render into.</summary>
internal sealed unsafe class GlInterop
{
    internal const uint Texture2D = 0x0DE1, Rgba8 = 0x8058, Rgba = 0x1908, UnsignedByte = 0x1401;
    internal const uint Framebuffer = 0x8D40, Renderbuffer = 0x8D41, ColorAttachment0 = 0x8CE0, DepthStencilAttachment = 0x821A;
    internal const uint Depth24Stencil8 = 0x88F0, FramebufferComplete = 0x8CD5;
    private const uint TextureMinFilter = 0x2801, TextureMagFilter = 0x2800, Linear = 0x2601, TextureWrapS = 0x2802, TextureWrapT = 0x2803, ClampToEdge = 0x812F;

    private readonly delegate* unmanaged<int, uint*, void> genTextures, deleteTextures, genFramebuffers, deleteFramebuffers, genRenderbuffers, deleteRenderbuffers;
    private readonly delegate* unmanaged<uint, uint, void> bindTexture, bindFramebuffer, bindRenderbuffer;
    private readonly delegate* unmanaged<uint, uint, int, void> texParameteri;
    private readonly delegate* unmanaged<uint, int, int, int, int, int, uint, uint, void*, void> texImage2D;
    private readonly delegate* unmanaged<uint, uint, uint, uint, int, void> framebufferTexture2D;
    private readonly delegate* unmanaged<uint, uint, int, int, void> renderbufferStorage;
    private readonly delegate* unmanaged<uint, uint, uint, uint, void> framebufferRenderbuffer;
    private readonly delegate* unmanaged<uint, uint> checkFramebufferStatus;
    private readonly delegate* unmanaged<int, int, int, int, void> viewport;
    private readonly delegate* unmanaged<void> finish;
    private readonly delegate* unmanaged<uint, void> disable;

    internal GlInterop()
    {
        static nint Load(string name)
        {
            nint address = Sdl.SDL_GL_GetProcAddress(name);
            if (address == 0) address = Sdl.SDL_GL_GetProcAddress(name + "EXT");
            return address != 0 ? address : throw new NotSupportedException($"OpenGL function {name} is unavailable.");
        }
        genTextures = (delegate* unmanaged<int, uint*, void>)Load("glGenTextures");
        deleteTextures = (delegate* unmanaged<int, uint*, void>)Load("glDeleteTextures");
        genFramebuffers = (delegate* unmanaged<int, uint*, void>)Load("glGenFramebuffers");
        deleteFramebuffers = (delegate* unmanaged<int, uint*, void>)Load("glDeleteFramebuffers");
        genRenderbuffers = (delegate* unmanaged<int, uint*, void>)Load("glGenRenderbuffers");
        deleteRenderbuffers = (delegate* unmanaged<int, uint*, void>)Load("glDeleteRenderbuffers");
        bindTexture = (delegate* unmanaged<uint, uint, void>)Load("glBindTexture");
        bindFramebuffer = (delegate* unmanaged<uint, uint, void>)Load("glBindFramebuffer");
        bindRenderbuffer = (delegate* unmanaged<uint, uint, void>)Load("glBindRenderbuffer");
        texParameteri = (delegate* unmanaged<uint, uint, int, void>)Load("glTexParameteri");
        texImage2D = (delegate* unmanaged<uint, int, int, int, int, int, uint, uint, void*, void>)Load("glTexImage2D");
        framebufferTexture2D = (delegate* unmanaged<uint, uint, uint, uint, int, void>)Load("glFramebufferTexture2D");
        renderbufferStorage = (delegate* unmanaged<uint, uint, int, int, void>)Load("glRenderbufferStorage");
        framebufferRenderbuffer = (delegate* unmanaged<uint, uint, uint, uint, void>)Load("glFramebufferRenderbuffer");
        checkFramebufferStatus = (delegate* unmanaged<uint, uint>)Load("glCheckFramebufferStatus");
        viewport = (delegate* unmanaged<int, int, int, int, void>)Load("glViewport");
        finish = (delegate* unmanaged<void>)Load("glFinish");
        disable = (delegate* unmanaged<uint, void>)Load("glDisable");
    }

    /// <summary>Address of SDL_GL_GetProcAddress, handed to native renderers so they load GL from the same driver.</summary>
    internal static nint GetProcAddressExport { get; } = ResolveGetProcAddress();
    private static nint ResolveGetProcAddress()
    {
        foreach (string name in new[] { "SDL3", "libSDL3.so.0", "libSDL3.0.dylib", "SDL3.framework/SDL3" })
            if (NativeLibrary.TryLoad(name, typeof(Sdl).Assembly, null, out nint library) && NativeLibrary.TryGetExport(library, "SDL_GL_GetProcAddress", out nint export))
                return export;
        return 0;
    }

    internal uint CreateTexture(int width, int height)
    {
        uint texture; genTextures(1, &texture);
        if (texture == 0) throw new InvalidOperationException("OpenGL could not create a texture.");
        bindTexture(Texture2D, texture);
        texParameteri(Texture2D, TextureMinFilter, (int)Linear); texParameteri(Texture2D, TextureMagFilter, (int)Linear);
        texParameteri(Texture2D, TextureWrapS, (int)ClampToEdge); texParameteri(Texture2D, TextureWrapT, (int)ClampToEdge);
        texImage2D(Texture2D, 0, (int)Rgba8, width, height, 0, Rgba, UnsignedByte, null);
        bindTexture(Texture2D, 0);
        return texture;
    }
    /// <summary>A framebuffer with the texture attached, plus an optional packed depth-stencil buffer for 3D rendering.</summary>
    internal (uint Framebuffer, uint DepthStencil) CreateFramebuffer(uint texture, int width, int height, bool depthStencil)
    {
        uint fbo, rbo = 0; genFramebuffers(1, &fbo);
        bindFramebuffer(Framebuffer, fbo);
        framebufferTexture2D(Framebuffer, ColorAttachment0, Texture2D, texture, 0);
        if (depthStencil)
        {
            genRenderbuffers(1, &rbo); bindRenderbuffer(Renderbuffer, rbo);
            renderbufferStorage(Renderbuffer, Depth24Stencil8, width, height);
            framebufferRenderbuffer(Framebuffer, DepthStencilAttachment, Renderbuffer, rbo);
            bindRenderbuffer(Renderbuffer, 0);
        }
        uint status = checkFramebufferStatus(Framebuffer);
        bindFramebuffer(Framebuffer, 0);
        if (status != FramebufferComplete) { Delete(0, fbo, rbo); throw new NotSupportedException($"OpenGL framebuffer is incomplete (0x{status:X4})."); }
        return (fbo, rbo);
    }
    /// <summary>Bind the target for native code with a full viewport and no scissor; other GL state is whatever Skia left.</summary>
    internal void BindForNative(uint framebuffer, int width, int height) { bindFramebuffer(Framebuffer, framebuffer); viewport(0, 0, width, height); disable(0x0C11); }
    internal void Finish() => finish();
    internal void Delete(uint texture, uint framebuffer, uint depthStencil)
    {
        if (framebuffer != 0) deleteFramebuffers(1, &framebuffer);
        if (depthStencil != 0) deleteRenderbuffers(1, &depthStencil);
        if (texture != 0) deleteTextures(1, &texture);
    }
}
