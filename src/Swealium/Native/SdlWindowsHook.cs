using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
namespace Swealium.Native;

internal static unsafe partial class Sdl
{
    // bool (*SDL_WindowsMessageHook)(void *userdata, MSG *msg): returning false drops the message before
    // TranslateMessage/DispatchMessage, so Windows never acts on it.
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    [LibraryImport("SDL3")]
    internal static partial void SDL_SetWindowsMessageHook(delegate* unmanaged[Cdecl]<nint, nint, byte> callback, nint userdata);
}

/// <summary>
/// Native blocking for modal popups on Windows: drops non-client presses (title bar, window buttons, resize borders,
/// system menu) and Alt+Space for blocked windows, and reports presses on windows with light-dismiss popups so they
/// close. Other platforms fall back to closing popups on window events.
/// </summary>
internal static unsafe class WindowsMessageFilter
{
    private static volatile nint[] blocked = [], watched = [];
    private static readonly System.Collections.Concurrent.ConcurrentQueue<nint> pressed = new();
    private static bool installed;

    internal static void Install()
    {
        if (installed || !OperatingSystem.IsWindows()) return;
        try { Sdl.SDL_SetWindowsMessageHook(&Hook, 0); installed = true; }
        catch (EntryPointNotFoundException) { } // an older SDL3: modal popups then close on window events only
    }
    internal static void Uninstall()
    {
        if (!installed) return;
        Sdl.SDL_SetWindowsMessageHook(null, 0);
        installed = false;
        blocked = watched = [];
        pressed.Clear();
    }
    /// <summary>Windows whose native controls are blocked, and windows whose native presses close popups.</summary>
    internal static void Update(nint[] blockedWindows, nint[] watchedWindows) { blocked = blockedWindows; watched = watchedWindows; }
    internal static bool TryTakePress(out nint hwnd) => pressed.TryDequeue(out hwnd);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static byte Hook(nint userdata, nint message)
    {
        try
        {
            if (message == 0) return 1;
            nint hwnd = *(nint*)message;
            uint id = *(uint*)(message + IntPtr.Size);
            nuint wParam = *(nuint*)(message + 2 * IntPtr.Size);
            // WM_NC{L,R,M,X}BUTTONDOWN and DBLCLK, and WM_SYSKEYDOWN for Space (the system menu).
            bool press = id is 0xA1 or 0xA3 or 0xA4 or 0xA6 or 0xA7 or 0xA9 or 0xAB or 0xAD || (id == 0x104 && wParam == 0x20);
            if (!press) return 1;
            if (Array.IndexOf(watched, hwnd) >= 0 || Array.IndexOf(blocked, hwnd) >= 0) pressed.Enqueue(hwnd);
            return Array.IndexOf(blocked, hwnd) >= 0 ? (byte)0 : (byte)1;
        }
        catch { return 1; } // never let an exception cross into native code
    }
}
