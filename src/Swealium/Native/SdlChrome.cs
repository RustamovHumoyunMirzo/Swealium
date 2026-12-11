using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
namespace Swealium.Native;
internal static unsafe partial class Sdl
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct HitPoint { internal int X, Y; }
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    [LibraryImport("SDL3")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static partial bool SDL_SetWindowHitTest(nint window, delegate* unmanaged[Cdecl]<nint, HitPoint*, nint, int> callback, nint data);
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    [LibraryImport("SDL3")]
    internal static partial uint SDL_GetGlobalMouseState(out float x, out float y);
}
