using Swealium.Graphics;
using Swealium.Input;
using Swealium.Native;
namespace Swealium.Platform;

/// <summary>
/// Input state of the whole desktop, independent of any window: where the mouse is on screen, which buttons and
/// modifiers are held, and the lock keys. Call on the UI thread while <see cref="SwealiumApplication.Run"/> is active.
/// </summary>
public static class SystemInput
{
    /// <summary>The mouse position in screen coordinates (the units of <see cref="Display.Bounds"/>), even outside every window.</summary>
    public static Point PointerPosition { get { Verify(); _ = Sdl.SDL_GetGlobalMouseState(out float x, out float y); return new(x, y); } }
    /// <summary>The mouse buttons held right now, even outside every window.</summary>
    public static PointerButtons PointerButtons
    {
        get { Verify(); return (PointerButtons)(Sdl.SDL_GetGlobalMouseState(out _, out _) & 0x1f); }
    }
    /// <summary>
    /// Moves the mouse pointer to <paramref name="screenPoint"/>. Returns false where the OS does not allow it (Wayland,
    /// mobile, and macOS without accessibility permission).
    /// </summary>
    public static bool MovePointer(Point screenPoint)
    {
        Verify();
        if (!float.IsFinite(screenPoint.X) || !float.IsFinite(screenPoint.Y)) throw new ArgumentOutOfRangeException(nameof(screenPoint));
        return Sdl.SDL_WarpMouseGlobal(screenPoint.X, screenPoint.Y);
    }
    /// <summary>The modifier keys held and the lock keys that are on, as of the last processed keyboard event.</summary>
    public static KeyModifiers Modifiers
    {
        get
        {
            Verify();
            ushort m = Sdl.SDL_GetModState();
            var result = KeyModifiers.None;
            if ((m & 0x0003) != 0) result |= KeyModifiers.Shift;
            if ((m & 0x00c0) != 0) result |= KeyModifiers.Control;
            if ((m & 0x0300) != 0) result |= KeyModifiers.Alt;
            if ((m & 0x0c00) != 0) result |= KeyModifiers.Super;
            if ((m & 0x2000) != 0) result |= KeyModifiers.CapsLock;
            if ((m & 0x1000) != 0) result |= KeyModifiers.NumLock;
            return result;
        }
    }
    /// <summary>True while Caps Lock is on.</summary>
    public static bool IsCapsLockOn { get { Verify(); return (Sdl.SDL_GetModState() & 0x2000) != 0; } }
    /// <summary>True while Num Lock is on.</summary>
    public static bool IsNumLockOn { get { Verify(); return (Sdl.SDL_GetModState() & 0x1000) != 0; } }
    /// <summary>True when the platform has an on-screen keyboard (phones and tablets).</summary>
    public static bool HasScreenKeyboard { get { Verify(); return Sdl.SDL_HasScreenKeyboardSupport(); } }
    /// <summary>The longest gap between the clicks of a double-click: the user's setting on Windows, 500 ms elsewhere.</summary>
    public static TimeSpan DoubleClickTime =>
        OperatingSystem.IsWindows() ? TimeSpan.FromMilliseconds(Win32Platform.GetDoubleClickTime()) : TimeSpan.FromMilliseconds(500);

    private static void Verify()
    {
        SwealiumApplication.VerifyAccess();
        if (!SwealiumApplication.IsRunning) throw new InvalidOperationException("System input state is available while SwealiumApplication.Run is active.");
    }
}
