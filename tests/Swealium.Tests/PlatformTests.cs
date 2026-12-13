using Swealium.Graphics;
using Swealium.Input;
using Swealium.Platform;
namespace Swealium.Tests;

// Headless checks of the native platform services. Nothing here opens a dialog, notification or tray icon.
internal static class PlatformTests
{
    private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    private static void Throws<T>(Action action) where T : Exception { try { action(); } catch (T) { return; } throw new InvalidOperationException($"Expected {typeof(T).Name}"); }

    internal static void OutsideRun()
    {
        Check(!SwealiumApplication.IsRunning, "Not running");
        Check(Display.All.Count == 0 && Display.Primary is null && Display.FromPoint(new(0, 0)) is null, "No displays before Run");
        Throws<InvalidOperationException>(() => _ = SystemInput.PointerPosition);
        Throws<InvalidOperationException>(() => _ = new TrayIcon());
        Throws<InvalidOperationException>(() => FileDialog.OpenFileAsync());
        // Facts that need no window work anywhere.
        Check(SystemInfo.Platform.Length > 0 && SystemInfo.ProcessorCount > 0 && SystemInfo.NativeLibraryVersion.Major == 3, "Device facts");
        Check(SystemInfo.PreferredLanguages.All(l => l.Length > 0), "Languages");
        Check(Enum.IsDefined(SystemInfo.GetPowerStatus().State) && SystemInfo.GetPowerStatus().BatteryPercent is null or (>= 0 and <= 100), "Power");
        Check(Directory.Exists(SystemInfo.AppDirectory), "App directory");
        Check(SystemInfo.GetFolder(SystemFolder.Home) is null || Directory.Exists(SystemInfo.GetFolder(SystemFolder.Home)), "Home");
        Throws<ArgumentOutOfRangeException>(() => SystemInfo.GetFolder((SystemFolder)99));
        Throws<ArgumentException>(() => SystemInfo.GetAppDataDirectory("Org", "a/b"));
        Throws<ArgumentException>(() => SystemInfo.GetAppDataDirectory(" ", "App"));
        Throws<ArgumentException>(() => SystemInfo.OpenUrl("relative/path"));
        Check(Enum.IsDefined(SystemAppearance.Theme) && SystemAppearance.CaretBlinkInterval >= TimeSpan.Zero, "Appearance");
        Check(SystemFonts.Families.Count > 0 && SystemFonts.Families.SequenceEqual(SystemFonts.Families.Distinct(StringComparer.OrdinalIgnoreCase)), "Families");
        Check(SystemFonts.DefaultFamily.Length > 0 && SystemFonts.DefaultSize > 0 && SystemFonts.DefaultWeight is >= 1 and <= 1000 && SystemFonts.MonospaceFamily.Length > 0, "UI fonts");
        Check(SystemFonts.IsInstalled(SystemFonts.Families[0]) && SystemFonts.IsInstalled(SystemFonts.Families[0].ToUpperInvariant()) && !SystemFonts.IsInstalled("No Such Font 123"), "IsInstalled");
        var style = SystemFonts.DefaultTextStyle(Color.White);
        Check(style.FontFamily == SystemFonts.DefaultFamily && style.FontSize == SystemFonts.DefaultSize && style.Foreground == Color.White, "Default text style");
        SystemFonts.Refresh();
        Check(SystemFonts.Families.Count > 0, "Refresh reloads");
        // Validation.
        Check(new FileDialogFilter("Images", ".png", "*.jpg").Extensions.SequenceEqual(["png", "jpg"]), "Leading dots are dropped");
        Throws<ArgumentException>(() => new FileDialogFilter("Images", "."));
        Throws<ArgumentException>(() => new FileDialogFilter("Images", "p n g"));
        Throws<ArgumentException>(() => new FileDialogFilter("Images"));
        Throws<ArgumentException>(() => new FileDialogFilter(" ", "png"));
        Check(new FileDialogFilter("Images", "png", "tar.gz").Extensions.Count == 2 && FileDialogFilter.All.Extensions[0] == "*", "Filters");
        Throws<ArgumentNullException>(() => SystemNotifications.Show(null!, "x"));
        Throws<ArgumentOutOfRangeException>(() => SystemNotifications.Show("t", "m", (NotificationKind)7));
        Throws<ArgumentException>(() => SystemNotifications.Show("t\0", "m"));
        Check(!SystemNotifications.Show("", ""), "An empty notification is not shown");
        var item = new TrayMenuItem("Item") { IsCheckable = true };
        item.IsChecked = true; item.Text = "Renamed"; item.Items.Add(TrayMenuItem.Separator());
        Check(item.IsChecked && item.Text == "Renamed" && item.Items[0].IsSeparator, "Tray items work without a tray");
        Throws<ArgumentNullException>(() => new TrayMenuItem(null!));
    }

    internal static void InsideRun()
    {
        SwealiumApplication.Run(configure: window =>
        {
            Check(SwealiumApplication.IsRunning, "Running");
            var displays = Display.All;
            Check(displays.Count > 0 && displays[0].IsPrimary && displays.Count(d => d.IsPrimary) == 1, "The primary display comes first");
            var primary = Display.Primary!;
            Check(primary.Bounds.Width > 0 && primary.Bounds.Height > 0 && primary.ContentScale > 0 && primary.PixelWidth > 0, "Display geometry");
            Check(primary.WorkArea.Width <= primary.Bounds.Width && primary.WorkArea.Height <= primary.Bounds.Height, "Work area inside the display");
            Check(Display.FromPoint(new(primary.Bounds.X + 1, primary.Bounds.Y + 1))?.Id == primary.Id, "FromPoint");
            Check(Display.FromPoint(new(float.NaN, 0)) is null, "Non-finite points have no display");
            Check(window.Display is not null && Display.FromWindow(window)?.Id == window.Display.Id, "Window display");
            Throws<ArgumentNullException>(() => Display.FromWindow(null!));
            var p = SystemInput.PointerPosition;
            Check(float.IsFinite(p.X) && float.IsFinite(p.Y), "Pointer position");
            Check(Enum.IsDefined(typeof(PointerButtons), SystemInput.PointerButtons) || SystemInput.PointerButtons >= 0, "Buttons");
            _ = SystemInput.Modifiers; _ = SystemInput.IsCapsLockOn; _ = SystemInput.IsNumLockOn; _ = SystemInput.HasScreenKeyboard;
            Check(SystemInput.DoubleClickTime > TimeSpan.Zero, "Double-click time");
            Throws<ArgumentOutOfRangeException>(() => SystemInput.MovePointer(new(float.PositiveInfinity, 0)));
            int changed = 0;
            Display.DisplaysChanged += () => changed++;
            SystemAppearance.Changed += () => changed += 10;
            Display.RaiseChanged(); SystemAppearance.RaiseChanged();
            Check(changed == 11, "Platform events are raised");
            using var icon = new Bitmap(16, 16);
            window.SetIcon(icon);
            Throws<ArgumentNullException>(() => window.SetIcon(null!));
            Throws<ArgumentNullException>(() => FileDialog.OpenFilesAsync(new() { Filters = null! }));
            window.RequestClose();
        });
        Check(!SwealiumApplication.IsRunning, "Stopped");
    }
}
