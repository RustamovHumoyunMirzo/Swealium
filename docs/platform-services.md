# Native platform services

[Documentation home](README.md) · [Dialogs](dialogs.md) · [Windows](windows.md) · [Fonts](fonts.md)

The `Swealium.Platform` namespace reports what the OS knows about the device and the user, and shows the OS's own UI where a Swealium-drawn widget would not be native. `FileDialog` and `MessageBox` live in the `Swealium` namespace.

Read values on the UI thread. Displays, the screen pointer, tray icons and file dialogs need an active `SwealiumApplication.Run`, which `SwealiumApplication.IsRunning` reports. Before Run, `Display.All` is empty. Everything else works at any time.

## Screen pointer and keyboard state

`SystemInput` reads the desktop, not a window, so it works while the pointer is outside every window:

```csharp
Point p = SystemInput.PointerPosition;            // screen coordinates
PointerButtons held = SystemInput.PointerButtons;
Display? under = Display.FromPoint(p);
```

| Member | Meaning |
| --- | --- |
| PointerPosition / PointerButtons | Mouse position on screen, in the units of `Display.Bounds` and `SwealiumWindow.Position`, and the held buttons |
| MovePointer(point) | Moves the pointer. Returns false where the OS forbids it: Wayland, mobile, and macOS without accessibility permission |
| Modifiers / IsCapsLockOn / IsNumLockOn | Held modifiers and lock keys, as of the last processed keyboard event |
| HasScreenKeyboard | True on phones and tablets |
| DoubleClickTime | The user's setting on Windows, 500 ms elsewhere |

## Displays

`Display` is a snapshot record. It has Id, Name, Bounds, WorkArea (without taskbars, docks and menu bars), ContentScale (the user's scale, 1.5 = 150%), RefreshRate, PixelWidth and PixelHeight, Orientation, and IsPrimary.

| Member | Returns |
| --- | --- |
| `Display.All` | Every display, the primary one first |
| `Display.Primary` | The primary display |
| `Display.FromPoint(screenPoint)` | The display containing a point, or the nearest one |
| `Display.FromWindow(window)` / `window.Display` | The display showing most of a window |
| `Display.DisplaysChanged` | Raised when a display is added, removed, moved or rotated, or changes mode or scale |

```csharp
// Center a new window on the display under the pointer.
var area = Display.FromPoint(SystemInput.PointerPosition)!.WorkArea;
window.Position = new(area.X + (area.Width - window.Size.Width) / 2, area.Y + (area.Height - window.Size.Height) / 2);
```

## Theme, accent and accessibility settings

| SystemAppearance member | Meaning |
| --- | --- |
| Theme / IsDark | `Light`, `Dark` or `Unknown`, from the OS on every desktop and mobile platform |
| AccentColor | The Windows accent color; null elsewhere |
| IsHighContrast | A Windows high-contrast theme is on |
| AreAnimationsEnabled | False when the user turned off animation effects (Windows). Shorten or skip decorative animations then |
| CaretBlinkInterval | A full caret blink cycle, in the units of `TextEditor.CaretBlinkInterval`. Zero means do not blink |
| Changed | Raised when the OS theme or accent color changes |

Swealium's widgets keep their own colors. Use these values to choose your palette:

```csharp
void Apply() => root.Background = SystemAppearance.IsDark ? new Color(32, 32, 36) : Color.White;
SystemAppearance.Changed += Apply;
```

## System fonts

| SystemFonts member | Meaning |
| --- | --- |
| Families / IsInstalled(family) | Installed families: sorted, with no duplicates, and the lookup ignores case |
| DefaultFamily / DefaultSize / DefaultWeight | The OS UI font. On Windows this is the message font (Segoe UI, 12). Other platforms use the platform's default face at 13 (macOS), 17 (iOS) or 14 |
| MonospaceFamily | Cascadia Mono or Consolas (Windows), SF Mono or Menlo (macOS), or the fontconfig `monospace` alias |
| DefaultTextStyle(color) | A `TextStyle` in the UI font |
| Refresh() | Forgets cached values after fonts are installed. Runs automatically when the system theme changes |

To load a specific face, use `Font.Match`; see [Fonts](fonts.md).

## Device, power, languages and folders

| SystemInfo member | Meaning |
| --- | --- |
| Platform / OSDescription / OSVersion / ProcessArchitecture | Such as "Windows", "Microsoft Windows 10.0.26200", 10.0.26200, X64 |
| DeviceKind | Desktop, Phone, Tablet or Television |
| ProcessorCount / SystemMemory | Logical cores, and installed RAM in bytes |
| NativeLibraryVersion | The SDL version underneath |
| PreferredLanguages / LocaleChanged | BCP 47 tags, most preferred first ("en-US", "uz"). Empty under a C or POSIX locale (common on servers and CI) |
| GetPowerStatus() | State (OnBattery, Charging, Charged, NoBattery, Unknown), battery percent and time left |
| GetFolder(SystemFolder) | Home, Desktop, Documents, Downloads, Music, Pictures, PublicShare, SavedGames, Screenshots, Templates or Videos, or null when the platform has none |
| AppDirectory | Where the executable and its files are |
| GetAppDataDirectory(org, app) | The per-user settings directory, created when missing (%APPDATA%\Org\App, ~/Library/Application Support/Org/App, ~/.local/share/Org/App) |
| OpenUrl(url) | Opens an absolute URL (https:, mailto:, file:) with the default app; false when the OS refused |

## Native file dialogs

The OS's open, save and folder dialogs run asynchronously, and the window keeps rendering. Each task completes on the UI thread with the path, or with null or an empty list when the user cancels. If an owner window is given, the dialog is modal to it.

```csharp
string? path = await FileDialog.OpenFileAsync(new FileDialogOptions
{
    Title = "Open an image",
    Filters = [new("Images", "png", "jpg", "svg"), FileDialogFilter.All],
}, window);
IReadOnlyList<string> many = await FileDialog.OpenFilesAsync(owner: window);
string? target = await FileDialog.SaveFileAsync(new() { Filters = [new("Text", "txt")], AcceptLabel = "Export" }, window);
string? folder = await FileDialog.OpenFolderAsync(new() { InitialLocation = SystemInfo.GetFolder(SystemFolder.Documents) }, window);
```

Filter extensions may be written as `png`, `.png` or `*.png`; `"*"` matches every file. Misuse throws right away: an invalid filter, no running app, or a disposed owner. An OS failure faults the task. On Linux the dialogs need an XDG desktop portal or zenity.

## Message boxes

`MessageBox` shows the OS's blocking message box with standard buttons; see [Dialogs](dialogs.md).

## Notifications

```csharp
SystemNotifications.Show("Export finished", "report.pdf is ready.", NotificationKind.Information);
```

`Show` returns false when the notification could not be handed to the OS.

| Platform | How it is shown |
| --- | --- |
| Windows | A toast, through a notification-area icon of the app's first window that goes away after a few seconds. Needs an open window |
| macOS | Notification Center, through `osascript` |
| Linux | The desktop's notification server, through `notify-send` (libnotify). `Error` is sent as critical |
| Android, iOS | Not supported (`IsSupported` is false) |

## Tray icons

`TrayIcon` puts an icon with a tooltip and a native menu in the Windows notification area, the macOS menu bar, or a Linux status tray. Linux needs a StatusNotifier host. Changes to `Items`, `Text`, `IsEnabled` and `IsChecked` show right away. Every event runs on the UI thread.

```csharp
var tray = new TrayIcon("My app", iconBitmap);
var mute = new TrayMenuItem("Mute") { IsCheckable = true };
mute.Click += () => audio.Muted = mute.IsChecked;
var recent = new TrayMenuItem("Recent");
recent.Items.Add(new TrayMenuItem("notes.txt", () => Open("notes.txt")));
tray.Items.Add(new TrayMenuItem("Show", () => { window.Restore(); window.Activate(); }));
tray.Items.Add(mute);
tray.Items.Add(recent);
tray.Items.Add(TrayMenuItem.Separator());
tray.Items.Add(new TrayMenuItem("Quit", SwealiumApplication.Exit));
tray.Click += () => window.Activate();   // left-click; set ShowMenuOnClick to open the menu too
```

The constructor throws `PlatformNotSupportedException` where the desktop has no tray. `SetIcon` replaces the icon. Icons are disposed when Run ends.

## Window icon

`window.SetIcon(bitmap)` sets the title-bar, taskbar and switcher icon. macOS, Wayland and mobile ignore it, because the app bundle or desktop file supplies the icon there.

The `--system-demo` sample shows all of the above.
