using Swealium.Graphics;
using Swealium.Native;
namespace Swealium.Platform;

/// <summary>The OS light or dark preference.</summary>
public enum SystemTheme { Unknown, Light, Dark }

/// <summary>
/// The user's appearance and accessibility settings: light or dark theme, accent color, high contrast, reduced
/// motion and caret blink rate. Use them to match the OS look; Swealium's own widgets do not change by themselves.
/// </summary>
public static class SystemAppearance
{
    /// <summary>Light or dark, as the OS reports it; Unknown where the OS has no preference.</summary>
    public static SystemTheme Theme
    {
        get
        {
            var theme = Sdl.SDL_GetSystemTheme() switch { 1 => SystemTheme.Light, 2 => SystemTheme.Dark, _ => SystemTheme.Unknown };
            if (theme == SystemTheme.Unknown && OperatingSystem.IsWindows())
            {
                // Before Run starts SDL cannot answer; Windows keeps the app theme in the registry.
                try
                {
                    if (Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", null) is int light)
                        theme = light == 0 ? SystemTheme.Dark : SystemTheme.Light;
                }
                catch (Exception error) when (error is System.Security.SecurityException or IOException or UnauthorizedAccessException) { }
            }
            return theme;
        }
    }
    /// <summary>True when the OS prefers dark content.</summary>
    public static bool IsDark => Theme == SystemTheme.Dark;
    /// <summary>The user's accent color on Windows; null on other platforms.</summary>
    public static Color? AccentColor => OperatingSystem.IsWindows() ? Win32Platform.AccentColor() : null;
    /// <summary>True while a high-contrast theme is on (Windows); false elsewhere.</summary>
    public static bool IsHighContrast => OperatingSystem.IsWindows() && Win32Platform.IsHighContrast();
    /// <summary>
    /// False when the user asked the OS to reduce motion (Windows "Animation effects" off). Skip or shorten
    /// decorative animations then. True on platforms that do not report it.
    /// </summary>
    public static bool AreAnimationsEnabled => !OperatingSystem.IsWindows() || Win32Platform.AreAnimationsEnabled();
    /// <summary>
    /// A full caret blink cycle (on and off), matching <see cref="Input.TextEditor.CaretBlinkInterval"/>: twice the
    /// Windows blink time, Zero when the user turned blinking off, and 1 second elsewhere.
    /// </summary>
    public static TimeSpan CaretBlinkInterval
    {
        get
        {
            if (!OperatingSystem.IsWindows()) return TimeSpan.FromSeconds(1);
            uint time = Win32Platform.GetCaretBlinkTime();
            return time is 0 or uint.MaxValue ? TimeSpan.Zero : TimeSpan.FromMilliseconds(time * 2.0);
        }
    }
    /// <summary>Raised on the UI thread when the OS theme or accent color changes. Read the properties again then.</summary>
    public static event Action? Changed;
    internal static void RaiseChanged() { SystemFonts.Refresh(); Changed?.Invoke(); }
}
