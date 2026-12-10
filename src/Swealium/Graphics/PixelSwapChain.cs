using System.Runtime.InteropServices;
namespace Swealium.Graphics;

/// <summary>How finished pixel buffers reach the screen, following the Vulkan present modes.</summary>
public enum PixelPresentMode
{
    /// <summary>One buffer, shown as it is being written. Lowest memory and latency; may tear while a frame is written.</summary>
    Immediate,
    /// <summary>Two buffers, shown in order. Locking waits until the previous frame has been shown, pacing the producer to the display.</summary>
    Fifo,
    /// <summary>Three buffers. The newest finished frame replaces one waiting to be shown, so the producer never waits.</summary>
    Mailbox,
}

/// <summary>
/// Thread-safe chain of CPU pixel buffers. Producers lock a back buffer from any thread; the UI thread shows the front buffer.
/// Memory a producer may still read is only freed on the UI thread, at the start of a later frame.
/// </summary>
internal sealed unsafe class PixelSwapChain : IDisposable
{
    private sealed class Buffer
    {
        internal nint Pointer;
        internal int Width, Height, Stride;
        internal long PresentedAt;
    }
    internal readonly record struct Front(nint Pointer, int Width, int Height, int Stride, long Version, PixelRect? Dirty, RenderPixelFormat Format, RenderAlphaMode Alpha);

    private readonly object gate = new();
    private readonly List<nint> retired = [];
    private Buffer[] buffers = [];
    private int front = -1, pending = -1, locked = -1;
    private int width, height;
    private long presents, version;
    private bool fullDirty;
    private PixelRect dirty;
    private bool disposed;
    private PixelPresentMode mode = PixelPresentMode.Mailbox, requestedMode = PixelPresentMode.Mailbox;
    private RenderPixelFormat format;
    private RenderAlphaMode alpha;

    internal (int Width, int Height) Size { get { lock (gate) return (width, height); } }
    internal void Configure(int width, int height, PixelPresentMode mode, RenderPixelFormat format, RenderAlphaMode alpha)
    {
        lock (gate)
        {
            if (disposed) return;
            this.width = width; this.height = height; this.format = format; this.alpha = alpha;
            requestedMode = mode;
            ApplyMode();
            Monitor.PulseAll(gate);
        }
    }
    /// <summary>Switch buffer counts once nothing is locked, keeping the displayed buffer.</summary>
    private void ApplyMode()
    {
        if (locked >= 0 || (requestedMode == mode && buffers.Length != 0)) return;
        mode = requestedMode;
        var next = new Buffer[mode switch { PixelPresentMode.Immediate => 1, PixelPresentMode.Fifo => 2, _ => 3 }];
        for (int i = 0; i < next.Length; i++) next[i] = new Buffer();
        int shown = pending >= 0 ? pending : front;
        for (int i = 0; i < buffers.Length; i++)
        {
            if (i == shown) next[0] = buffers[i];
            else if (buffers[i].Pointer != 0) retired.Add(buffers[i].Pointer);
        }
        if (pending >= 0) { version++; fullDirty = true; }
        front = shown >= 0 ? 0 : -1; pending = -1;
        buffers = next;
    }

    internal RenderSurfaceResult TryLock(TimeSpan timeout, out NativeRenderFrame frame)
    {
        frame = default;
        long deadline = timeout == Timeout.InfiniteTimeSpan ? long.MaxValue : Environment.TickCount64 + (long)Math.Max(0, timeout.TotalMilliseconds);
        lock (gate)
        {
            int index;
            while (true)
            {
                if (disposed) return RenderSurfaceResult.InvalidState;
                if (width <= 0 || height <= 0 || buffers.Length == 0) return RenderSurfaceResult.NotReady;
                if (locked < 0 && (index = FindFree()) >= 0) break;
                long remaining = deadline - Environment.TickCount64;
                if (remaining <= 0) return RenderSurfaceResult.Timeout;
                Monitor.Wait(gate, (int)Math.Min(remaining, int.MaxValue));
            }
            var buffer = buffers[index];
            if (buffer.Pointer == 0 || buffer.Width != width || buffer.Height != height)
            {
                if (buffer.Pointer != 0) retired.Add(buffer.Pointer);
                int stride = checked(width * 4);
                nuint bytes = checked((nuint)stride * (nuint)height);
                buffer.Pointer = (nint)NativeMemory.AlignedAlloc(bytes, 64);
                if (buffer.Pointer == 0) throw new OutOfMemoryException("Could not allocate a pixel buffer.");
                NativeMemory.Clear((void*)buffer.Pointer, bytes);
                buffer.Width = width; buffer.Height = height; buffer.Stride = stride; buffer.PresentedAt = 0;
            }
            locked = index;
            frame = new NativeRenderFrame
            {
                StructSize = NativeRenderFrame.Size, Backend = GraphicsBackend.Software, Width = buffer.Width, Height = buffer.Height,
                PixelFormat = format, AlphaMode = alpha, Origin = SurfaceOrigin.TopLeft, Stride = buffer.Stride, Pixels = buffer.Pointer,
                BufferAge = buffer.PresentedAt == 0 ? 0 : checked((int)Math.Min(int.MaxValue, presents + 1 - buffer.PresentedAt)),
            };
            return RenderSurfaceResult.Ok;
        }
    }
    private int FindFree()
    {
        if (mode == PixelPresentMode.Fifo && pending >= 0) return -1; // FIFO never drops a queued frame.
        for (int i = 0; i < buffers.Length; i++)
            if (mode == PixelPresentMode.Immediate || (i != front && i != pending)) return i;
        return -1;
    }

    internal RenderSurfaceResult Unlock(bool present, PixelRect? changed)
    {
        lock (gate)
        {
            if (locked < 0) return RenderSurfaceResult.InvalidState;
            int index = locked; locked = -1;
            if (disposed) { FreeUnused(); return RenderSurfaceResult.Ok; }
            try {
            if (present)
            {
                var buffer = buffers[index];
                buffer.PresentedAt = ++presents;
                pending = index; // In Mailbox mode a frame still waiting is dropped and its buffer becomes free.
                if (changed is not { } area) fullDirty = true;
                else { var clipped = area.Intersect(buffer.Width, buffer.Height); dirty = dirty.Union(clipped); }
            }
            } finally { ApplyMode(); }
            Monitor.PulseAll(gate);
            return RenderSurfaceResult.Ok;
        }
    }

    /// <summary>UI thread: frees retired memory, promotes the newest finished frame, and describes what to show.</summary>
    internal Front? Acquire()
    {
        lock (gate)
        {
            foreach (nint pointer in retired) NativeMemory.AlignedFree((void*)pointer);
            retired.Clear();
            PixelRect? changed = null;
            if (pending >= 0)
            {
                front = pending; pending = -1; version++;
                changed = fullDirty ? null : dirty;
                fullDirty = false; dirty = default;
                Monitor.PulseAll(gate);
            }
            else if (front >= 0) changed = new PixelRect();
            if (front < 0) return null;
            var buffer = buffers[front];
            if (buffer.Pointer == 0) return null;
            return new Front(buffer.Pointer, buffer.Width, buffer.Height, buffer.Stride, version, changed, format, alpha);
        }
    }

    private void FreeUnused()
    {
        foreach (var buffer in buffers)
            if (buffer.Pointer != 0) { NativeMemory.AlignedFree((void*)buffer.Pointer); buffer.Pointer = 0; }
        foreach (nint pointer in retired) NativeMemory.AlignedFree((void*)pointer);
        retired.Clear();
    }

    /// <summary>UI thread. Memory a producer still holds is freed when it unlocks.</summary>
    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            if (locked < 0) FreeUnused();
            front = pending = -1;
            Monitor.PulseAll(gate);
        }
    }
}

/// <summary>
/// A locked CPU pixel buffer. Write the pixels, optionally mark what changed, then <see cref="Unlock"/> (or dispose) to present it.
/// Valid from any thread until unlocked; never keep <see cref="Address"/> afterwards.
/// </summary>
public sealed class PixelBufferLock : IDisposable
{
    private readonly PixelSwapChain chain;
    private readonly NativeRenderFrame frame;
    private PixelRect? dirty;
    private bool fullDirty, released;
    internal PixelBufferLock(PixelSwapChain chain, NativeRenderFrame frame) { this.chain = chain; this.frame = frame; }
    public int Width => frame.Width;
    public int Height => frame.Height;
    /// <summary>Bytes per row. Rows are contiguous and 64-byte aligned at the start.</summary>
    public int Stride => frame.Stride;
    public RenderPixelFormat PixelFormat => frame.PixelFormat;
    public RenderAlphaMode AlphaMode => frame.AlphaMode;
    /// <summary>Frames since these contents were last presented; 0 means the contents are undefined and must be fully redrawn.</summary>
    public int BufferAge => frame.BufferAge;
    /// <summary>Start of the pixel memory.</summary>
    public nint Address { get { Verify(); return frame.Pixels; } }
    /// <summary>The pixel memory, <see cref="Stride"/> × <see cref="Height"/> bytes.</summary>
    public unsafe Span<byte> Pixels { get { Verify(); return new((void*)frame.Pixels, checked(frame.Stride * frame.Height)); } }
    /// <summary>The native description of this buffer, for passing to C code.</summary>
    public NativeRenderFrame Frame => frame;
    /// <summary>Whether unlocking shows the buffer. Set to false to discard this frame.</summary>
    public bool Present { get; set; } = true;
    /// <summary>Mark an area as changed so GPU transfer uploads only what changed. Without any marks the whole buffer counts as changed.</summary>
    public void AddDirtyRect(PixelRect area) { Verify(); if (!area.IsEmpty) dirty = dirty is { } current ? current.Union(area) : area; }
    /// <summary>Mark the whole buffer as changed.</summary>
    public void MarkAllDirty() { Verify(); fullDirty = true; }
    internal bool IsReleased => released;
    private void Verify() => ObjectDisposedException.ThrowIf(released, this);
    /// <summary>Release the buffer, presenting it when <see cref="Present"/> is true.</summary>
    public void Unlock()
    {
        if (released) return;
        released = true;
        chain.Unlock(Present, fullDirty ? null : dirty);
    }
    public void Dispose() => Unlock();
}
