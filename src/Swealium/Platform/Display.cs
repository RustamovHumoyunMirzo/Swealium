using Swealium.Graphics;
using Swealium.Native;
namespace Swealium.Platform;

/// <summary>How a display is turned.</summary>
public enum DisplayOrientation { Unknown, Landscape, LandscapeFlipped, Portrait, PortraitFlipped }

/// <summary>
/// A connected monitor or screen, as the OS reports it. <see cref="Bounds"/> and <see cref="WorkArea"/> are in screen
/// coordinates, the same units as <see cref="SwealiumWindow.Position"/> and <see cref="SystemInput.PointerPosition"/>.
/// Values are a snapshot: read <see cref="All"/> again after <see cref="DisplaysChanged"/>.
/// </summary>
/// <param name="Id">The OS display id; stable while the display stays connected.</param>
/// <param name="Name">The display's name, such as the monitor model; may be empty.</param>
/// <param name="Bounds">The whole display.</param>
/// <param name="WorkArea">The part not covered by taskbars, docks and menu bars.</param>
/// <param name="ContentScale">The scale the user chose for content (1 = 100%, 1.5 = 150%).</param>
/// <param name="RefreshRate">Refresh rate in Hz, or 0 when unknown.</param>
/// <param name="PixelWidth">Width of the current mode in physical pixels.</param>
/// <param name="PixelHeight">Height of the current mode in physical pixels.</param>
/// <param name="Orientation">How the display is turned.</param>
/// <param name="IsPrimary">True for the primary display.</param>
public sealed record Display(uint Id, string Name, Rect Bounds, Rect WorkArea, float ContentScale, float RefreshRate,
    int PixelWidth, int PixelHeight, DisplayOrientation Orientation, bool IsPrimary)
{
    /// <summary>Every connected display, the primary one first. Empty before <see cref="SwealiumApplication.Run"/> starts.</summary>
    public static unsafe IReadOnlyList<Display> All
    {
        get
        {
            SwealiumApplication.VerifyAccess();
            if (!SwealiumApplication.IsRunning) return [];
            uint* ids = Sdl.SDL_GetDisplays(out int count);
            if (ids == null) return [];
            try
            {
                uint primary = Sdl.SDL_GetPrimaryDisplay();
                var list = new List<Display>(count);
                for (int i = 0; i < count; i++) if (Create(ids[i], primary) is { } display) list.Add(display);
                return list.OrderByDescending(d => d.IsPrimary).ToArray();
            }
            finally { Sdl.SDL_free((nint)ids); }
        }
    }
    /// <summary>The primary display, or null when none is known (or the application is not running).</summary>
    public static Display? Primary
    {
        get
        {
            SwealiumApplication.VerifyAccess();
            if (!SwealiumApplication.IsRunning) return null;
            uint id = Sdl.SDL_GetPrimaryDisplay();
            return id == 0 ? null : Create(id, id);
        }
    }
    /// <summary>The display containing <paramref name="screenPoint"/>, or the nearest one.</summary>
    public static Display? FromPoint(Point screenPoint)
    {
        SwealiumApplication.VerifyAccess();
        if (!SwealiumApplication.IsRunning || !float.IsFinite(screenPoint.X) || !float.IsFinite(screenPoint.Y)) return null;
        var point = new Sdl.SdlPoint { X = (int)Math.Floor(screenPoint.X), Y = (int)Math.Floor(screenPoint.Y) };
        uint id = Sdl.SDL_GetDisplayForPoint(in point);
        return id == 0 ? Primary : Create(id, Sdl.SDL_GetPrimaryDisplay());
    }
    /// <summary>The display showing most of <paramref name="window"/>.</summary>
    public static Display? FromWindow(SwealiumWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        SwealiumApplication.VerifyAccess();
        if (window.IsDisposed) return null;
        uint id = Sdl.SDL_GetDisplayForWindow(window.NativeHandle);
        return id == 0 ? Primary : Create(id, Sdl.SDL_GetPrimaryDisplay());
    }
    /// <summary>Raised on the UI thread when a display is added, removed, moved, rotated, or changes mode or scale.</summary>
    public static event Action? DisplaysChanged;
    internal static void RaiseChanged() => DisplaysChanged?.Invoke();

    private static unsafe Display? Create(uint id, uint primary)
    {
        if (!Sdl.SDL_GetDisplayBounds(id, out var b)) return null;
        if (!Sdl.SDL_GetDisplayUsableBounds(id, out var u)) u = b;
        float scale = Sdl.SDL_GetDisplayContentScale(id);
        var mode = Sdl.SDL_GetCurrentDisplayMode(id);
        float density = mode != null && mode->PixelDensity > 0 ? mode->PixelDensity : 1;
        int width = mode != null ? (int)MathF.Round(mode->W * density) : b.W, height = mode != null ? (int)MathF.Round(mode->H * density) : b.H;
        var orientation = Sdl.SDL_GetCurrentDisplayOrientation(id) switch
        {
            1 => DisplayOrientation.Landscape, 2 => DisplayOrientation.LandscapeFlipped,
            3 => DisplayOrientation.Portrait, 4 => DisplayOrientation.PortraitFlipped, _ => DisplayOrientation.Unknown,
        };
        return new Display(id, Sdl.Utf8(Sdl.SDL_GetDisplayName(id)) ?? "", new(b.X, b.Y, b.W, b.H), new(u.X, u.Y, u.W, u.H),
            scale > 0 && float.IsFinite(scale) ? scale : 1, mode != null && float.IsFinite(mode->RefreshRate) ? mode->RefreshRate : 0,
            width, height, orientation, id == primary);
    }
}
