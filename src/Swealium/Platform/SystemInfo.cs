using System.Runtime.InteropServices;
using Swealium.Native;
namespace Swealium.Platform;

/// <summary>The kind of device the app runs on.</summary>
public enum DeviceKind { Desktop, Phone, Tablet, Television }
/// <summary>Where the device gets its power.</summary>
public enum PowerState { Unknown, OnBattery, NoBattery, Charging, Charged }
/// <summary>Battery and power-source state. Percent and time are null when the OS does not know them.</summary>
public readonly record struct PowerStatus(PowerState State, int? BatteryPercent, TimeSpan? TimeRemaining);
/// <summary>Well-known user folders.</summary>
public enum SystemFolder { Home, Desktop, Documents, Downloads, Music, Pictures, PublicShare, SavedGames, Screenshots, Templates, Videos }

/// <summary>
/// Facts about the OS and device: platform, device kind, processors, memory, power, preferred languages, user
/// folders and the app's own directories, plus opening links in the user's default apps.
/// </summary>
public static class SystemInfo
{
    /// <summary>The platform name: Windows, macOS, Linux, iOS, Android, FreeBSD and so on.</summary>
    public static string Platform => Sdl.Utf8(Sdl.SDL_GetPlatform()) ?? RuntimeInformation.OSDescription;
    /// <summary>A human-readable OS name and version, such as "Microsoft Windows 10.0.26200".</summary>
    public static string OSDescription => RuntimeInformation.OSDescription;
    /// <summary>The OS version number.</summary>
    public static Version OSVersion => Environment.OSVersion.Version;
    /// <summary>The CPU architecture of the running process.</summary>
    public static Architecture ProcessArchitecture => RuntimeInformation.ProcessArchitecture;
    /// <summary>Desktop, phone, tablet or television.</summary>
    public static DeviceKind DeviceKind =>
        Sdl.SDL_IsTV() ? DeviceKind.Television : Sdl.SDL_IsTablet() ? DeviceKind.Tablet : Sdl.SDL_IsPhone() ? DeviceKind.Phone : DeviceKind.Desktop;
    /// <summary>The number of logical processor cores.</summary>
    public static int ProcessorCount { get { int n = Sdl.SDL_GetNumLogicalCPUCores(); return n > 0 ? n : Environment.ProcessorCount; } }
    /// <summary>Installed physical memory in bytes, or 0 when unknown.</summary>
    public static long SystemMemory => Math.Max(0, (long)Sdl.SDL_GetSystemRAM()) * 1024 * 1024;
    /// <summary>The version of the native SDL library Swealium runs on.</summary>
    public static Version NativeLibraryVersion { get { int v = Sdl.SDL_GetVersion(); return new(v / 1000000, v / 1000 % 1000, v % 1000); } }

    /// <summary>
    /// The user's preferred languages, most preferred first, as BCP 47 tags ("en-US", "uz", "pt-BR"). Empty when the
    /// OS has no language preference (a C or POSIX locale, as on many servers and CI machines).
    /// </summary>
    public static unsafe IReadOnlyList<string> PreferredLanguages
    {
        get
        {
            var locales = Sdl.SDL_GetPreferredLocales(out int count);
            if (locales == null)
            {
                // No OS list (a C/POSIX locale): fall back to .NET's UI culture, unless it is the invariant culture.
                string name = System.Globalization.CultureInfo.CurrentUICulture.Name;
                return name.Length > 0 ? [name] : [];
            }
            try
            {
                var list = new List<string>(count);
                for (int i = 0; i < count && locales[i] != null; i++)
                {
                    string? language = Sdl.Utf8(locales[i]->Language), country = Sdl.Utf8(locales[i]->Country);
                    if (string.IsNullOrEmpty(language)) continue;
                    string tag = string.IsNullOrEmpty(country) ? language : $"{language}-{country}";
                    if (!list.Contains(tag)) list.Add(tag);
                }
                return list;
            }
            finally { Sdl.SDL_free((nint)locales); }
        }
    }
    /// <summary>Raised on the UI thread when the user changes their preferred languages.</summary>
    public static event Action? LocaleChanged;
    internal static void RaiseLocaleChanged() => LocaleChanged?.Invoke();

    /// <summary>Battery and power-source state.</summary>
    public static PowerStatus GetPowerStatus()
    {
        int state = Sdl.SDL_GetPowerInfo(out int seconds, out int percent);
        var kind = state switch { 1 => PowerState.OnBattery, 2 => PowerState.NoBattery, 3 => PowerState.Charging, 4 => PowerState.Charged, _ => PowerState.Unknown };
        return new(kind, percent is >= 0 and <= 100 ? percent : null, seconds >= 0 ? TimeSpan.FromSeconds(seconds) : null);
    }
    /// <summary>The path of a user folder, or null when the platform has none (such as Screenshots on Linux).</summary>
    public static string? GetFolder(SystemFolder folder)
    {
        if (!Enum.IsDefined(folder)) throw new ArgumentOutOfRangeException(nameof(folder));
        string? path = Sdl.Utf8(Sdl.SDL_GetUserFolder((int)folder));
        return string.IsNullOrEmpty(path) ? null : Path.TrimEndingDirectorySeparator(path);
    }
    /// <summary>The directory holding the app's executable and files.</summary>
    public static string AppDirectory => Path.TrimEndingDirectorySeparator(Sdl.Utf8(Sdl.SDL_GetBasePath()) ?? AppContext.BaseDirectory);
    /// <summary>
    /// The per-user directory where this app should write its settings and data (such as %APPDATA%\Org\App or
    /// ~/.local/share/Org/App), created when missing. Names must be non-empty and free of path separators.
    /// </summary>
    public static string GetAppDataDirectory(string organization, string application)
    {
        ValidateName(organization, nameof(organization));
        ValidateName(application, nameof(application));
        nint path = Sdl.SDL_GetPrefPath(organization, application);
        if (path == 0) throw new IOException("The app data directory could not be created: " + Sdl.Utf8(Sdl.SDL_GetError()));
        try { return Path.TrimEndingDirectorySeparator(Sdl.Utf8(path)!); }
        finally { Sdl.SDL_free(path); }
    }
    private static void ValidateName(string value, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, name);
        if (value.IndexOfAny(['/', '\\', '\0']) >= 0 || value is "." or "..") throw new ArgumentException("The name cannot contain path separators.", name);
    }
    /// <summary>
    /// Opens an absolute URL (https:, mailto:, file: and so on) with the user's default app. Returns false when the
    /// OS refused it. Only pass URLs you trust or that the user chose.
    /// </summary>
    public static bool OpenUrl(string url)
    {
        ArgumentNullException.ThrowIfNull(url);
        SwealiumApplication.VerifyAccess();
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) throw new ArgumentException("The URL must be absolute.", nameof(url));
        return Sdl.SDL_OpenURL(uri.AbsoluteUri);
    }
}
