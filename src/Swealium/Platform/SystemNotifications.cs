using System.Diagnostics;
using Swealium.Native;
namespace Swealium.Platform;

/// <summary>The kind of an OS notification, which picks its icon and urgency.</summary>
public enum NotificationKind { Information, Warning, Error }

/// <summary>
/// Desktop notifications (toasts) from the OS. Each platform shows them its own way:
/// <list type="bullet">
/// <item>Windows: a toast from the notification area, through a short-lived tray icon of the app's window.</item>
/// <item>macOS: Notification Center, through osascript.</item>
/// <item>Linux: the desktop's notification server, through notify-send (libnotify).</item>
/// </list>
/// Not supported on Android and iOS. Show returns false when the notification could not be handed to the OS.
/// </summary>
public static class SystemNotifications
{
    private static readonly List<(nint Window, uint Id, nint Icon, bool OwnsIcon)> shown = [];
    private static uint nextId = 0x5E00;

    /// <summary>True on desktop platforms.</summary>
    public static bool IsSupported => OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() || OperatingSystem.IsLinux() || OperatingSystem.IsFreeBSD();

    /// <summary>Shows a notification with <paramref name="title"/> and <paramref name="message"/>. Call on the UI thread.</summary>
    public static bool Show(string title, string message, NotificationKind kind = NotificationKind.Information)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(message);
        if (!Enum.IsDefined(kind)) throw new ArgumentOutOfRangeException(nameof(kind));
        if (title.Contains('\0') || message.Contains('\0')) throw new ArgumentException("Notification text cannot contain null characters.");
        SwealiumApplication.VerifyAccess();
        if (title.Length == 0 && message.Length == 0) return false;
        try
        {
            if (OperatingSystem.IsWindows()) return ShowWindows(title, message, kind);
            if (OperatingSystem.IsMacOS())
                return Start("osascript", "-e", "on run argv", "-e", "display notification (item 1 of argv) with title (item 2 of argv)", "-e", "end run", "--", message, title);
            if (OperatingSystem.IsLinux() || OperatingSystem.IsFreeBSD())
                return Start("notify-send", "-a", AppName, "-u", kind == NotificationKind.Error ? "critical" : "normal",
                    "-i", kind switch { NotificationKind.Warning => "dialog-warning", NotificationKind.Error => "dialog-error", _ => "dialog-information" }, "--", title, message);
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException or DllNotFoundException or EntryPointNotFoundException) { }
        return false;
    }
    private static string AppName => Path.GetFileNameWithoutExtension(Environment.ProcessPath) is { Length: > 0 } name ? name : "Swealium";
    private static bool Start(string file, params string[] arguments)
    {
        var info = new ProcessStartInfo(file) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
        foreach (var argument in arguments) info.ArgumentList.Add(argument);
        using var process = Process.Start(info);
        return process is not null;
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static unsafe bool ShowWindows(string title, string message, NotificationKind kind)
    {
        // A balloon needs a notification-area icon owned by a window; Windows 10 and later show it as a toast.
        var window = SwealiumApplication.Windows.FirstOrDefault(w => !w.IsDisposed && w.Win32Handle != 0);
        if (window is null) return false;
        nint icon = Win32Platform.AppIcon(out bool owned);
        var data = new Win32Platform.NotifyIconData
        {
            Size = (uint)sizeof(Win32Platform.NotifyIconData), Window = window.Win32Handle, Id = nextId++, Flags = 0x2 | 0x4 | 0x10, Icon = icon,
            InfoFlags = kind switch { NotificationKind.Warning => 2u, NotificationKind.Error => 3u, _ => 1u },
        };
        Win32Platform.Copy(AppName, data.Tip, 128);
        Win32Platform.Copy(message.Length > 0 ? message : " ", data.Info, 256);
        Win32Platform.Copy(title, data.InfoTitle, 64);
        if (!Win32Platform.Shell_NotifyIconW(0, &data)) { if (owned) Win32Platform.DestroyIcon(icon); return false; }
        shown.Add((data.Window, data.Id, icon, owned));
        // The toast stays in the notification center; the helper icon leaves the tray after a few seconds.
        var context = SynchronizationContext.Current;
        uint id = data.Id; nint hwnd = data.Window;
        _ = Task.Delay(TimeSpan.FromSeconds(8)).ContinueWith(_ =>
        {
            if (context is not null) context.Post(_ => Remove(e => e.Id == id && e.Window == hwnd), null); else Remove(e => e.Id == id && e.Window == hwnd);
        }, TaskScheduler.Default);
        return true;
    }
    /// <summary>Removes helper icons; runs when a window closes and when Run ends, so no stale icon stays in the tray.</summary>
    internal static void Release(nint window) => Remove(e => window == 0 || e.Window == window);
    private static unsafe void Remove(Predicate<(nint Window, uint Id, nint Icon, bool OwnsIcon)> match)
    {
        if (!OperatingSystem.IsWindows()) return;
        foreach (var entry in shown.Where(e => match(e)).ToList())
        {
            var data = new Win32Platform.NotifyIconData { Size = (uint)sizeof(Win32Platform.NotifyIconData), Window = entry.Window, Id = entry.Id };
            Win32Platform.Shell_NotifyIconW(2, &data);
            if (entry.OwnsIcon) Win32Platform.DestroyIcon(entry.Icon);
            shown.Remove(entry);
        }
    }
}
