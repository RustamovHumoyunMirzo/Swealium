using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Swealium.Graphics;
using Swealium.Input;
using Swealium.Native;
using Swealium.UI;
namespace Swealium;

/// <summary>What a point in a window means to the operating system (custom title bars and resize borders).</summary>
public enum WindowHitRegion
{
    /// <summary>Use the parent widget's region (focusable widgets are Client).</summary>
    Inherit,
    /// <summary>Normal input.</summary>
    Client,
    /// <summary>A title bar: pressing drags the window, and double-clicking maximizes on most systems.</summary>
    Caption,
    ResizeTopLeft, ResizeTop, ResizeTopRight, ResizeRight, ResizeBottomRight, ResizeBottom, ResizeBottomLeft, ResizeLeft,
}

/// <summary>A managed window move (see <see cref="SwealiumWindow.BeginMove"/>), for docking and tear-off panels.</summary>
public sealed class WindowMoveEvent
{
    internal WindowMoveEvent(SwealiumWindow window) => Window = window;
    public SwealiumWindow Window { get; }
    /// <summary>The pointer in screen coordinates.</summary>
    public Point ScreenPoint { get; internal set; }
    /// <summary>The window's new position (or, after a cancelled move, its restored position).</summary>
    public WindowPosition Position { get; internal set; }
    public WindowPosition StartPosition { get; internal set; }
    /// <summary>The topmost other application window under the pointer: a drop target for docking. Null when none.</summary>
    public SwealiumWindow? TargetWindow { get; internal set; }
    /// <summary>The pointer in <see cref="TargetWindow"/>'s client coordinates.</summary>
    public Point TargetPoint { get; internal set; }
    /// <summary>True on the final event of a move ended by <see cref="SwealiumWindow.CancelMove"/>.</summary>
    public bool IsCancelled { get; internal set; }
}

public partial class SwealiumWindow
{
    private GCHandle chromeHandle;
    private bool hitTestInstalled;
    private float resizeBorder = 6;
    private MoveSession? move;
    private long activation;
    private static long activationCounter;
    private sealed record MoveSession(Point Grab, WindowPosition Start, WindowMoveEvent Last);

    /// <summary>
    /// Thickness of the resize borders of a borderless, resizable window (custom chrome). Default 6; zero turns them off.
    /// </summary>
    public float ResizeBorderThickness { get { VerifyAccess(); return resizeBorder; } set { VerifyAccess(); if (!float.IsFinite(value) || value < 0) throw new ArgumentOutOfRangeException(nameof(value)); resizeBorder = value; } }
    /// <summary>
    /// Overrides <see cref="HitTestRegion"/>: return a region for a client point, or null to use the widgets' regions.
    /// </summary>
    public Func<Point, WindowHitRegion?>? HitTestOverride { get; set; }
    /// <summary>True when the platform lets widgets mark title bars and resize borders natively (not on mobile or Wayland without support).</summary>
    public bool SupportsNativeHitTest { get { VerifyAccess(); return hitTestInstalled; } }

    /// <summary>The window's area on the screen: its position and client size.</summary>
    public Rect ScreenBounds { get { var p = Position; var s = Size; return new(p.X, p.Y, s.Width, s.Height); } }
    public Point PointToScreen(Point client) { var p = Position; return new(client.X + p.X, client.Y + p.Y); }
    public Point PointFromScreen(Point screen) { var p = Position; return new(screen.X - p.X, screen.Y - p.Y); }
    /// <summary>Increases each time the window is activated; higher is more recently in front.</summary>
    internal long ActivationOrder => activation;
    internal void MarkActivated() => activation = Interlocked.Increment(ref activationCounter);

    private unsafe void InstallHitTest()
    {
        if (SwealiumApplication.IsMobile) return;
        chromeHandle = GCHandle.Alloc(this, GCHandleType.Weak);
        hitTestInstalled = Sdl.SDL_SetWindowHitTest(window, &HitTestCallback, GCHandle.ToIntPtr(chromeHandle));
    }
    private void ReleaseHitTest()
    {
        if (chromeHandle.IsAllocated) chromeHandle.Free();
        hitTestInstalled = false;
    }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe int HitTestCallback(nint native, Sdl.HitPoint* area, nint data)
    {
        try
        {
            if (GCHandle.FromIntPtr(data).Target is not SwealiumWindow self || self.disposed || self.disposing) return 0;
            return ToSdl(self.ComputeHitRegion(new(area->X, area->Y)));
        }
        catch { return 0; } // never let an exception cross into native code
    }
    private static int ToSdl(WindowHitRegion region) => region switch
    {
        WindowHitRegion.Caption => 1,
        WindowHitRegion.ResizeTopLeft => 2, WindowHitRegion.ResizeTop => 3, WindowHitRegion.ResizeTopRight => 4,
        WindowHitRegion.ResizeRight => 5, WindowHitRegion.ResizeBottomRight => 6, WindowHitRegion.ResizeBottom => 7,
        WindowHitRegion.ResizeBottomLeft => 8, WindowHitRegion.ResizeLeft => 9,
        _ => 0,
    };

    /// <summary>
    /// The region at a client point: resize borders of a borderless resizable window first, then
    /// <see cref="HitTestOverride"/>, then the widgets' <see cref="Widget.WindowHitRegion"/>. Never returns Inherit.
    /// </summary>
    public WindowHitRegion HitTestRegion(Point client)
    {
        VerifyAccess();
        return ComputeHitRegion(client);
    }
    private WindowHitRegion ComputeHitRegion(Point p)
    {
        if (move is not null) return WindowHitRegion.Client;
        // While a modal popup blocks the window, its custom title bar and borders are plain client area: a press there
        // reaches the app (and closes the popup) instead of moving, resizing or closing the window.
        if (IsNativelyBlocked) return WindowHitRegion.Client;
        var size = ClientSize;
        if (resizeBorder > 0 && options.Borderless && ResizableForChrome)
        {
            bool left = p.X < resizeBorder, right = p.X >= size.Width - resizeBorder, top = p.Y < resizeBorder, bottom = p.Y >= size.Height - resizeBorder;
            if (top && left) return WindowHitRegion.ResizeTopLeft;
            if (top && right) return WindowHitRegion.ResizeTopRight;
            if (bottom && left) return WindowHitRegion.ResizeBottomLeft;
            if (bottom && right) return WindowHitRegion.ResizeBottomRight;
            if (top) return WindowHitRegion.ResizeTop;
            if (bottom) return WindowHitRegion.ResizeBottom;
            if (left) return WindowHitRegion.ResizeLeft;
            if (right) return WindowHitRegion.ResizeRight;
        }
        if (HitTestOverride?.Invoke(p) is { } custom && custom != WindowHitRegion.Inherit) return custom;
        if (Input.OpenPopups.Count > 0 && Input.TopModal is not null) return WindowHitRegion.Client;
        var hit = Input.HitTestAt(p);
        for (Widget? node = hit; node is not null; node = node.Parent)
        {
            var region = node.HitRegionAt(node.ToLocal(p));
            if (region != WindowHitRegion.Inherit) return region;
            if (node.IsFocusable) return WindowHitRegion.Client;
        }
        return WindowHitRegion.Client;
    }
    private bool ResizableForChrome
    {
        get
        {
            ulong flags = Sdl.SDL_GetWindowFlags(window);
            return (flags & 0x20UL) != 0 && (flags & 0x80UL) == 0 && (flags & 0x1UL) == 0;
        }
    }

    // Managed moves.
    /// <summary>Global pointer position (screen coordinates) and whether the primary button is down. Tests replace it.</summary>
    internal Func<(Point Position, bool Pressed)> GlobalPointer { get; set; } = () =>
    {
        uint buttons = Sdl.SDL_GetGlobalMouseState(out float x, out float y);
        return (new(x, y), (buttons & 1) != 0);
    };
    public bool IsMoving => move is not null;
    /// <summary>Raised when a managed move starts, on every step, and when the button is released (or the move is cancelled).</summary>
    public event Action<WindowMoveEvent>? MoveStarted;
    public event Action<WindowMoveEvent>? Moving;
    public event Action<WindowMoveEvent>? MoveCompleted;

    /// <summary>
    /// Starts moving the window with the pointer while the primary button stays down, like dragging a title bar, but
    /// driven by Swealium so every step reports the window under the pointer (<see cref="WindowMoveEvent.TargetWindow"/>)
    /// for docking. <paramref name="grabPoint"/> is the client point that stays under the pointer; null uses where the
    /// pointer is now. Call it right after creating a window to tear a panel off into it. Returns false when the button
    /// is not down. Window managers that forbid moving windows programmatically (Wayland) ignore the moves.
    /// </summary>
    public bool BeginMove(Point? grabPoint = null)
    {
        VerifyAccess();
        if (move is not null) return true;
        var (pointer, pressed) = GlobalPointer();
        if (!pressed || SwealiumApplication.IsMobile) return false;
        var start = Position;
        Point grab = grabPoint ?? new(pointer.X - start.X, pointer.Y - start.Y);
        var e = new WindowMoveEvent(this) { ScreenPoint = pointer, StartPosition = start, Position = start };
        move = new MoveSession(grab, start, e);
        Input.CloseToolTip();
        MoveStarted?.Invoke(e);
        UpdateMove();
        return true;
    }
    /// <summary>Ends a managed move and puts the window back where it started.</summary>
    public void CancelMove()
    {
        VerifyAccess();
        if (move is not { } session) return;
        move = null;
        Position = session.Start;
        var e = Next(session, session.Last.ScreenPoint, session.Start);
        e.IsCancelled = true;
        MoveCompleted?.Invoke(e);
    }
    /// <summary>Advances a managed move; runs each frame.</summary>
    internal void UpdateMove()
    {
        if (move is not { } session || disposed) return;
        var (pointer, pressed) = GlobalPointer();
        var target = new WindowPosition((int)MathF.Round(pointer.X - session.Grab.X), (int)MathF.Round(pointer.Y - session.Grab.Y));
        if (target != session.Last.Position) Position = target;
        var e = Next(session, pointer, target);
        move = session with { Last = e };
        if (pressed) { Moving?.Invoke(e); return; }
        move = null;
        MoveCompleted?.Invoke(e);
    }
    private WindowMoveEvent Next(MoveSession session, Point pointer, WindowPosition position)
    {
        var e = new WindowMoveEvent(this) { ScreenPoint = pointer, StartPosition = session.Start, Position = position };
        if (SwealiumApplication.WindowAt(pointer, this) is { } other) { e.TargetWindow = other; e.TargetPoint = other.PointFromScreen(pointer); }
        return e;
    }

    /// <summary>Maximizes a normal window or restores a maximized one (title-bar double-click).</summary>
    public void ToggleMaximize()
    {
        VerifyAccess();
        if (IsMaximized) Restore(); else Maximize();
    }
    private void ApplyStartupLocation()
    {
        switch (options.StartupLocation)
        {
            case WindowStartupLocation.CenterScreen: Center(); break;
            case WindowStartupLocation.CenterOwner when Owner is { } owner:
            {
                var o = owner.ScreenBounds;
                var s = Size;
                Position = new((int)(o.X + (o.Width - s.Width) / 2), (int)(o.Y + (o.Height - s.Height) / 2));
                break;
            }
            case WindowStartupLocation.CenterOwner: Center(); break;
        }
    }
}

/// <summary>Where a new window first appears.</summary>
public enum WindowStartupLocation
{
    /// <summary><see cref="WindowOptions.Position"/>, or where the operating system puts it.</summary>
    Default,
    CenterScreen,
    /// <summary>Centered over the owner window (dialogs); the screen center without an owner.</summary>
    CenterOwner,
}
