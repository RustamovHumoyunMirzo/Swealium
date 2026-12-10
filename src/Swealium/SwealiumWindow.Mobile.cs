using Swealium.Graphics;
using Swealium.Input;
using Swealium.Native;
namespace Swealium;

public partial class SwealiumWindow
{
    /// <summary>
    /// Client area not covered by notches, rounded corners, status/navigation bars or the iOS home indicator,
    /// in logical window coordinates. Equals the full client area on desktop.
    /// </summary>
    public Rect SafeArea
    {
        get
        {
            VerifyAccess();
            if (!Sdl.SDL_GetWindowSafeArea(window, out var rect) || rect.Width <= 0 || rect.Height <= 0)
                return new(0, 0, ClientSize.Width, ClientSize.Height);
            return new(rect.X, rect.Y, rect.Width, rect.Height);
        }
    }
    /// <summary>Distances from each client edge to <see cref="SafeArea"/>; assign to a root Padding to keep content visible.</summary>
    public Thickness SafeAreaInsets
    {
        get
        {
            Rect safe = SafeArea;
            return new(Math.Max(0, safe.X), Math.Max(0, safe.Y),
                Math.Max(0, ClientSize.Width - safe.X - safe.Width), Math.Max(0, ClientSize.Height - safe.Y - safe.Height));
        }
    }
    /// <summary>Raised after rotation, cut-out or system-bar changes alter <see cref="SafeArea"/>.</summary>
    public event Action? SafeAreaChanged;
    protected virtual void OnSafeAreaChanged() => SafeAreaChanged?.Invoke();

    /// <summary>
    /// True while the platform on-screen keyboard is visible for this window. Focusing a widget with
    /// AcceptsTextInput (such as TextBox) shows it on touch devices; clearing focus hides it.
    /// </summary>
    public bool IsScreenKeyboardShown { get { VerifyAccess(); return Sdl.SDL_ScreenKeyboardShown(window); } }

    private void HandleBackKey(Sdl.Event e)
    {
        var key = new KeyEvent(Key.Back, e.Type == 0x300, SdlInput.KeyModifiersFrom(e.Modifiers), e.Repeat != 0);
        Input.ProcessKey(key);
        if (key.IsDown && !key.IsRepeat && !key.Handled) OnBackRequested();
    }
    /// <summary>
    /// Called for an unhandled Back key press. On Android the default requests the window to close, which
    /// ends the app when it is the last window (Closing can still cancel). Elsewhere the default does nothing.
    /// Mark Key.Back handled in a KeyboardInput handler to implement in-app back navigation instead.
    /// </summary>
    protected virtual void OnBackRequested()
    {
        if (OperatingSystem.IsAndroid()) RequestClose();
    }
}
