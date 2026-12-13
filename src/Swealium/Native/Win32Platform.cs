using System.Runtime.InteropServices;
using System.Runtime.Versioning;
namespace Swealium.Native;

/// <summary>Windows settings SDL does not expose: fonts, accessibility, accent color, timings and shell notifications.</summary>
[SupportedOSPlatform("windows")]
internal static unsafe partial class Win32Platform
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct LogFont
    {
        internal int Height, Width, Escapement, Orientation, Weight;
        internal byte Italic, Underline, StrikeOut, Charset, OutPrecision, ClipPrecision, Quality, PitchAndFamily;
        internal fixed char FaceName[32];
    }
    [StructLayout(LayoutKind.Sequential)]
    internal struct NonClientMetrics
    {
        internal uint Size; internal int BorderWidth, ScrollWidth, ScrollHeight, CaptionWidth, CaptionHeight;
        internal LogFont CaptionFont; internal int SmallCaptionWidth, SmallCaptionHeight; internal LogFont SmallCaptionFont;
        internal int MenuWidth, MenuHeight; internal LogFont MenuFont, StatusFont, MessageFont; internal int PaddedBorderWidth;
    }
    [StructLayout(LayoutKind.Sequential)] private struct HighContrast { internal uint Size, Flags; internal nint DefaultScheme; }
    [StructLayout(LayoutKind.Sequential)]
    internal struct NotifyIconData
    {
        internal uint Size; internal nint Window; internal uint Id, Flags, CallbackMessage; internal nint Icon;
        internal fixed char Tip[128]; internal uint State, StateMask; internal fixed char Info[256];
        internal uint Timeout; internal fixed char InfoTitle[64]; internal uint InfoFlags; internal Guid Item; internal nint BalloonIcon;
    }

    [LibraryImport("user32.dll", SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SystemParametersInfoW(uint action, uint param, void* value, uint winIni);
    [LibraryImport("user32.dll", SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SystemParametersInfoForDpi(uint action, uint param, void* value, uint winIni, uint dpi);
    [LibraryImport("user32.dll")] internal static partial uint GetCaretBlinkTime();
    [LibraryImport("user32.dll")] internal static partial uint GetDoubleClickTime();
    [LibraryImport("user32.dll")] internal static partial int GetSystemMetrics(int index);
    [LibraryImport("user32.dll")] private static partial nint LoadIconW(nint instance, nint name);
    [LibraryImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] internal static partial bool DestroyIcon(nint icon);
    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint ExtractIconExW(string file, int index, nint* large, nint* small, uint count);
    [LibraryImport("shell32.dll")][return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool Shell_NotifyIconW(uint message, NotifyIconData* data);

    /// <summary>The message-box font (the Windows UI font) at 96 DPI: family, size in pixels and weight.</summary>
    internal static (string Family, float Size, int Weight)? MessageFont()
    {
        var metrics = new NonClientMetrics { Size = (uint)sizeof(NonClientMetrics) };
        bool ok;
        try { ok = SystemParametersInfoForDpi(0x29, metrics.Size, &metrics, 0, 96); }
        catch (EntryPointNotFoundException) { ok = SystemParametersInfoW(0x29, metrics.Size, &metrics, 0); }
        if (!ok) return null;
        var font = metrics.MessageFont;
        string family = new string(font.FaceName).TrimEnd('\0');
        if (family.Length == 0) return null;
        return (family, Math.Max(1, Math.Abs(font.Height)), font.Weight is >= 1 and <= 1000 ? font.Weight : 400);
    }
    internal static bool IsHighContrast()
    {
        var value = new HighContrast { Size = (uint)sizeof(HighContrast) };
        return SystemParametersInfoW(0x42, value.Size, &value, 0) && (value.Flags & 1) != 0;
    }
    internal static bool AreAnimationsEnabled()
    {
        int enabled = 1;
        return !SystemParametersInfoW(0x1042, 0, &enabled, 0) || enabled != 0;
    }
    /// <summary>The Windows accent color (DWM AccentColor, stored as 0xAABBGGRR), or null.</summary>
    internal static Graphics.Color? AccentColor()
    {
        try
        {
            if (Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\DWM", "AccentColor", null) is int value)
            {
                uint v = unchecked((uint)value);
                return new Graphics.Color((byte)v, (byte)(v >> 8), (byte)(v >> 16), 255);
            }
        }
        catch (Exception error) when (error is System.Security.SecurityException or IOException or UnauthorizedAccessException) { }
        return null;
    }
    /// <summary>The app's own icon (first icon of the executable), or the stock application icon. owned is true when it must be destroyed.</summary>
    internal static nint AppIcon(out bool owned)
    {
        owned = false;
        try
        {
            if (Environment.ProcessPath is { } path)
            {
                nint small = 0;
                if (ExtractIconExW(path, 0, null, &small, 1) > 0 && small != 0) { owned = true; return small; }
            }
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException) { }
        return LoadIconW(0, 32512);
    }
    internal static void Copy(string text, char* destination, int capacity)
    {
        int n = Math.Min(text.Length, capacity - 1);
        for (int i = 0; i < n; i++) destination[i] = text[i];
        destination[n] = '\0';
    }
}
