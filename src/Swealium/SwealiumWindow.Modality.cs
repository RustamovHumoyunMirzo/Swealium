using Swealium.Native;
namespace Swealium;

public partial class SwealiumWindow
{
    private nint win32Handle = -1;
    internal nint Win32Handle
    {
        get
        {
            if (win32Handle == -1) win32Handle = !OperatingSystem.IsWindows() || window == 0 ? 0 : Sdl.SDL_GetPointerProperty(Sdl.SDL_GetWindowProperties(window), "SDL.window.win32.hwnd", 0);
            return win32Handle;
        }
    }
    /// <summary>True while a modal popup in this window, or an application-modal popup in another one, blocks its native controls.</summary>
    internal bool IsNativelyBlocked => Input.TopModalPopup is not null || SwealiumApplication.ApplicationModalHolder(this) is not null;
    internal void RefreshNativeBlocking() => SwealiumApplication.RefreshNativeBlocking();

    /// <summary>
    /// An operating-system interaction with this window (title bar, window buttons, a close request, moving or resizing
    /// it). Light-dismiss popups here, and application-modal popups elsewhere, close. Returns true when the interaction
    /// must be blocked because a modal popup is still open.
    /// </summary>
    internal bool HandleWindowInteraction()
    {
        bool blocked = false;
        if (SwealiumApplication.ApplicationModalHolder(this) is { } holder) blocked |= holder.Input.DismissForWindowInteraction() | true;
        blocked |= Input.DismissForWindowInteraction();
        return blocked;
    }
    /// <summary>
    /// The user asked to close the window (close button, Alt+F4, the system menu). A modal popup takes the request:
    /// it closes (when light dismiss) and the window stays open. <see cref="RequestClose"/> from code always proceeds.
    /// </summary>
    internal void HandleNativeCloseRequest()
    {
        if (IsNativelyBlocked) { HandleWindowInteraction(); return; }
        RequestClose();
    }
}
