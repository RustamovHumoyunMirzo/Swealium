using SkiaSharp;
using Swealium.Graphics;
using Swealium.Native;
namespace Swealium.Platform;

/// <summary>
/// Installed font families and the OS's own UI fonts. <see cref="DefaultTextStyle"/> gives text the look of native
/// dialogs and menus; <see cref="MonospaceFamily"/> suits code and logs.
/// </summary>
public static class SystemFonts
{
    private static IReadOnlyList<string>? families;
    private static (string Family, float Size, int Weight)? ui;
    private static string? monospace;
    private static readonly object gate = new();

    /// <summary>Every installed font family, sorted, without duplicates.</summary>
    public static IReadOnlyList<string> Families
    {
        get
        {
            lock (gate)
                return families ??= Array.AsReadOnly(SKFontManager.Default.FontFamilies.Where(f => !string.IsNullOrWhiteSpace(f))
                    .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToArray());
        }
    }
    /// <summary>True when <paramref name="family"/> is installed (ignoring case).</summary>
    public static bool IsInstalled(string family)
    {
        ArgumentNullException.ThrowIfNull(family);
        return Families.Contains(family, StringComparer.OrdinalIgnoreCase);
    }
    /// <summary>The OS UI font family: the Windows message font (Segoe UI), or the platform's default face elsewhere.</summary>
    public static string DefaultFamily => Ui.Family;
    /// <summary>
    /// The OS UI font size in layout units: the Windows message font (usually 12), 13 on macOS, 17 on iOS and 14
    /// elsewhere.
    /// </summary>
    public static float DefaultSize => Ui.Size;
    /// <summary>The OS UI font weight (400 unless the user changed it).</summary>
    public static int DefaultWeight => Ui.Weight;
    /// <summary>A monospaced family: Cascadia Mono or Consolas on Windows, SF Mono or Menlo on macOS, the "monospace" alias elsewhere.</summary>
    public static string MonospaceFamily
    {
        get
        {
            lock (gate)
            {
                if (monospace is not null) return monospace;
                string[] preferred = OperatingSystem.IsWindows() ? ["Cascadia Mono", "Consolas", "Courier New"]
                    : OperatingSystem.IsMacOS() || OperatingSystem.IsIOS() ? ["SF Mono", "Menlo", "Monaco", "Courier"]
                    : OperatingSystem.IsAndroid() ? ["Droid Sans Mono", "monospace"] : [];
                foreach (var name in preferred)
                    if (SKFontManager.Default.FontFamilies.Contains(name, StringComparer.OrdinalIgnoreCase)) return monospace = name;
                using var match = SKFontManager.Default.MatchFamily("monospace");
                return monospace = match?.FamilyName is { Length: > 0 } found ? found : "monospace";
            }
        }
    }
    /// <summary>A text style in the OS UI font (family, size and weight), with the given color or black.</summary>
    public static TextStyle DefaultTextStyle(Color? foreground = null) =>
        new() { FontFamily = DefaultFamily, FontSize = DefaultSize, FontWeight = DefaultWeight, Foreground = foreground ?? Color.Black };
    /// <summary>Forgets the cached values, after fonts were installed or settings changed. Runs on system theme changes.</summary>
    public static void Refresh() { lock (gate) { families = null; ui = null; monospace = null; } }

    private static (string Family, float Size, int Weight) Ui
    {
        get
        {
            lock (gate)
            {
                if (ui is { } cached) return cached;
                if (OperatingSystem.IsWindows() && Win32Platform.MessageFont() is { } message) return (ui = message).Value;
                string family = SKTypeface.Default.FamilyName is { Length: > 0 } name ? name : "sans-serif";
                float size = OperatingSystem.IsMacOS() ? 13 : OperatingSystem.IsIOS() ? 17 : 14;
                return (ui = (family, size, 400)).Value;
            }
        }
    }
}
