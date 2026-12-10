using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
namespace Swealium.Native;

internal static unsafe partial class Sdl
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct IntRect { public int X, Y, Width, Height; }

    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    [LibraryImport("SDL3")]
    internal static partial int SDL_RunApp(int argc, nint argv, delegate* unmanaged[Cdecl]<int, nint, int> mainFunction, nint reserved);
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    [LibraryImport("SDL3")] [return: MarshalAs(UnmanagedType.I1)]
    internal static partial bool SDL_AddEventWatch(delegate* unmanaged[Cdecl]<nint, Event*, byte> filter, nint userdata);
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    [LibraryImport("SDL3")]
    internal static partial void SDL_RemoveEventWatch(delegate* unmanaged[Cdecl]<nint, Event*, byte> filter, nint userdata);
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    [LibraryImport("SDL3")] [return: MarshalAs(UnmanagedType.I1)]
    internal static partial bool SDL_GetWindowSafeArea(nint window, out IntRect rect);
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    [LibraryImport("SDL3")] [return: MarshalAs(UnmanagedType.I1)]
    internal static partial bool SDL_ScreenKeyboardShown(nint window);

    /// <summary>
    /// On iOS SDL ships as SDL3.framework inside the app bundle; resolve the bare "SDL3" import name to it.
    /// Other platforms keep the default probing (libSDL3.so on Android, SDL3.dll/.dylib on desktop).
    /// </summary>
    internal static void ConfigureNativeResolution()
    {
        if (!OperatingSystem.IsIOS() && !OperatingSystem.IsTvOS() && !OperatingSystem.IsMacCatalyst()) return;
        if (Interlocked.Exchange(ref resolverInstalled, 1) != 0) return;
        NativeLibrary.SetDllImportResolver(typeof(Sdl).Assembly, static (name, assembly, path) =>
        {
            if (name != "SDL3") return 0;
            foreach (string candidate in new[] { "@rpath/SDL3.framework/SDL3", "SDL3.framework/SDL3", "__Internal" })
                if (NativeLibrary.TryLoad(candidate, assembly, path, out nint handle)) return handle;
            return 0;
        });
    }
    private static int resolverInstalled;
}
