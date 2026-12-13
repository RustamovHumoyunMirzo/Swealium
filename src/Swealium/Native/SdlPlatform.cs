using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
namespace Swealium.Native;

// Displays, system info, power, locales, folders, theme, file dialogs and trays.
internal static unsafe partial class Sdl
{
    [StructLayout(LayoutKind.Sequential)] internal struct SdlRect { internal int X, Y, W, H; }
    [StructLayout(LayoutKind.Sequential)] internal struct SdlPoint { internal int X, Y; }
    [StructLayout(LayoutKind.Sequential)]
    internal struct DisplayMode
    {
        internal uint DisplayId, Format; internal int W, H; internal float PixelDensity, RefreshRate;
        internal int RefreshNumerator, RefreshDenominator; internal nint Internal;
    }
    [StructLayout(LayoutKind.Sequential)] internal struct SdlLocale { internal nint Language, Country; }
    [StructLayout(LayoutKind.Sequential)] internal struct DialogFilter { internal nint Name, Pattern; }

    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")]
    internal static partial uint* SDL_GetDisplays(out int count);
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")]
    internal static partial uint SDL_GetPrimaryDisplay();
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")]
    internal static partial nint SDL_GetDisplayName(uint display);
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")][return: MarshalAs(UnmanagedType.I1)]
    internal static partial bool SDL_GetDisplayBounds(uint display, out SdlRect rect);
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")][return: MarshalAs(UnmanagedType.I1)]
    internal static partial bool SDL_GetDisplayUsableBounds(uint display, out SdlRect rect);
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")]
    internal static partial float SDL_GetDisplayContentScale(uint display);
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")]
    internal static partial DisplayMode* SDL_GetCurrentDisplayMode(uint display);
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")]
    internal static partial int SDL_GetCurrentDisplayOrientation(uint display);
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")]
    internal static partial uint SDL_GetDisplayForWindow(nint window);
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")]
    internal static partial uint SDL_GetDisplayForPoint(in SdlPoint point);
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")][return: MarshalAs(UnmanagedType.I1)]
    internal static partial bool SDL_WarpMouseGlobal(float x, float y);
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")][return: MarshalAs(UnmanagedType.I1)]
    internal static partial bool SDL_HasScreenKeyboardSupport();

    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")]
    internal static partial int SDL_GetSystemTheme();
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")]
    internal static partial nint SDL_GetPlatform();
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")]
    internal static partial int SDL_GetVersion();
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")]
    internal static partial int SDL_GetNumLogicalCPUCores();
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")]
    internal static partial int SDL_GetSystemRAM();
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")][return: MarshalAs(UnmanagedType.I1)]
    internal static partial bool SDL_IsTablet();
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")][return: MarshalAs(UnmanagedType.I1)]
    internal static partial bool SDL_IsPhone();
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")][return: MarshalAs(UnmanagedType.I1)]
    internal static partial bool SDL_IsTV();
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")]
    internal static partial int SDL_GetPowerInfo(out int seconds, out int percent);
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")]
    internal static partial SdlLocale** SDL_GetPreferredLocales(out int count);
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")]
    internal static partial nint SDL_GetUserFolder(int folder);
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")]
    internal static partial nint SDL_GetBasePath();
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial nint SDL_GetPrefPath(string organization, string application);
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3", StringMarshalling = StringMarshalling.Utf8)][return: MarshalAs(UnmanagedType.I1)]
    internal static partial bool SDL_OpenURL(string url);
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")][return: MarshalAs(UnmanagedType.I1)]
    internal static partial bool SDL_SetWindowIcon(nint window, nint surface);

    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")]
    internal static partial void SDL_ShowFileDialogWithProperties(int type, delegate* unmanaged[Cdecl]<nint, nint*, int, void> callback, nint userdata, uint properties);

    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")]
    internal static partial nint SDL_CreateTrayWithProperties(uint properties);
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")]
    internal static partial void SDL_SetTrayIcon(nint tray, nint surface);
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial void SDL_SetTrayTooltip(nint tray, string? tooltip);
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")]
    internal static partial nint SDL_CreateTrayMenu(nint tray);
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")]
    internal static partial nint SDL_GetTrayMenu(nint tray);
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")]
    internal static partial nint SDL_CreateTraySubmenu(nint entry);
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")]
    internal static partial nint* SDL_GetTrayEntries(nint menu, out int count);
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")]
    internal static partial void SDL_RemoveTrayEntry(nint entry);
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial nint SDL_InsertTrayEntryAt(nint menu, int position, string? label, uint flags);
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")]
    internal static partial void SDL_SetTrayEntryCallback(nint entry, delegate* unmanaged[Cdecl]<nint, nint, void> callback, nint userdata);
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")]
    internal static partial void SDL_DestroyTray(nint tray);
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])][LibraryImport("SDL3")]
    internal static partial void SDL_SetTrayEntryChecked(nint entry, [MarshalAs(UnmanagedType.I1)] bool value);

    /// <summary>A UTF-8 string SDL owns, or null.</summary>
    internal static string? Utf8(nint value) => value == 0 ? null : Marshal.PtrToStringUTF8(value);
    /// <summary>An RGBA SDL surface copied from a bitmap; destroy it with SDL_DestroySurface. SDL copies icons it is given.</summary>
    internal static nint CreateSurface(Graphics.Bitmap bitmap, out GCHandle pin)
    {
        byte[] rgba = bitmap.CopyPixels();
        pin = GCHandle.Alloc(rgba, GCHandleType.Pinned);
        uint format = BitConverter.IsLittleEndian ? 0x16762004u : 0x16462004u; // SDL_PIXELFORMAT_ABGR8888 = bytes R,G,B,A
        return SDL_CreateSurfaceFrom(bitmap.Width, bitmap.Height, format, pin.AddrOfPinnedObject(), checked(bitmap.Width * 4));
    }
}
