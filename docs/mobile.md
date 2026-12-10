# Android and iOS

[Documentation index](README.md) · [Platform support](platforms.md) · [Windowing contracts](api/windowing.md#mobile-lifecycle-and-safe-areas)

Swealium runs the same widget tree on phones and tablets that it runs on the desktop. SDL3 owns the native surface, touch input, the on-screen keyboard, and the OS lifecycle; Swealium layers its layout, rendering (OpenGL ES 3.0 with raster fallback), and widgets on top. Your UI code does not change — only the entry point does.

> **Status.** The Android and iOS sample apps are built in CI on every push, and CI checks that the packaged APK and app bundle contain SDL3 and the other native libraries. They have not yet been run on a device or emulator in CI, so treat mobile as preview quality: try your app on real hardware before you ship it.

## What you need

| | Android | iOS |
| --- | --- | --- |
| Workload | `dotnet workload install android` | `dotnet workload install ios` |
| Tooling | Android SDK (API 36 platform) and JDK 17 or 21 | macOS with Xcode 26 |
| Target framework | `net10.0-android` (minimum API 24) | `net10.0-ios` (minimum iOS 15) |
| Entry point | An `SDLActivity` subclass | `Main` calling `SwealiumApplication.Run` |

Reference the Swealium package (or project) as usual. Its dependencies bring in the Android binding of SDL (`Org.Libsdl.App.SDLActivity`), the per-ABI `libSDL3.so` files, the iOS `SDL3.xcframework`, and the SkiaSharp and HarfBuzz mobile assets.

## Android

Derive your launcher activity from `SDLActivity`. SDL creates the surface, then calls `Main` on its own thread; run Swealium there.

```csharp
using Android.App;
using Android.Content.PM;
using Org.Libsdl.App;

[Activity(Label = "My app", MainLauncher = true, Exported = true, LaunchMode = LaunchMode.SingleInstance,
    ConfigurationChanges = ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden | ConfigChanges.Orientation |
                           ConfigChanges.ScreenLayout | ConfigChanges.ScreenSize | ConfigChanges.SmallestScreenSize |
                           ConfigChanges.UiMode | ConfigChanges.Density)]
public sealed class MainActivity : SDLActivity
{
    protected override string[] GetLibraries() => ["SDL3"];   // .NET apps have no native "main" library
    protected override void Main() => SwealiumApplication.Run(new WindowOptions { Title = "My app" }, BuildUi);
}
```

List the configuration changes you handle, as above, so that rotating the device or showing the keyboard does not restart the activity. When the last window closes, `Run` returns, `Main` returns, and SDL finishes the activity.

## iOS

Call `Run` from `Main`. On iOS, `Run` first enters UIKit through `SDL_RunApp` and then runs the normal Swealium loop on the main thread, so nothing else should touch UIKit before it.

```csharp
public static class Program
{
    public static void Main(string[] args) =>
        SwealiumApplication.Run(new WindowOptions { Title = "My app" }, BuildUi);
}
```

Include an `Info.plist` with your supported orientations and `UILaunchScreen`; the [iOS sample](../samples/Swealium.iOS/Info.plist) has a minimal one. Swealium resolves the `SDL3` native import to `SDL3.framework` inside the app bundle automatically.

## Designing for touch

**Windows are full-screen.** `Width`, `Height`, `Position`, and desktop window controls are ignored. Use one window; owned windows and native message boxes are desktop features.

**Respect the safe area.** `SwealiumWindow.SafeArea` is the part of the client area not covered by notches, rounded corners, or system bars, and `SafeAreaInsets` gives the same information as a `Thickness`. Apply it as padding and refresh it on `SafeAreaChanged`, which fires after rotation:

```csharp
void ApplySafeArea() => root.Padding = window.SafeAreaInsets;
ApplySafeArea();
window.SafeAreaChanged += ApplySafeArea;
```

**Touch is a pointer.** Each finger is its own `PointerId` with independent capture and hover, so buttons, check boxes, scrolling, text selection, and [drag and drop](drag-and-drop.md) all work with fingers out of the box. See [multiple pointers](multiple-pointers.md).

**Size targets generously.** Aim for roughly 44 logical units or more for anything tappable. Larger `IndicatorSize` values on [CheckBox](widgets/check-box.md) and [RadioButton](widgets/radio-button.md), and extra button padding, help.

**The keyboard follows focus.** Focusing a widget that accepts text input (such as a `TextBox`) shows the on-screen keyboard, and clearing focus hides it. `window.IsScreenKeyboardShown` reports whether it is visible. Swealium tells the platform where the caret is, so the system can keep it in view. Set `TextBox.InputType` to get the right keyboard — e-mail, number pad, phone pad, date, URL or password — and `Capitalization`, `AutoCorrect`, `ShowSuggestions` and `MaxLength` to tune it; see [input types and on-screen keyboards](widgets/text-box.md#input-types-and-on-screen-keyboards). Number fields also get [spin buttons](widgets/text-box.md#number-spinner); `SpinButtonLayout.SideBySide` gives larger touch targets.

**Lock orientation when your layout needs it.** Set `WindowOptions.Orientations`, for example `DisplayOrientations.Portrait` or `DisplayOrientations.Landscape`. On iOS, `Info.plist` must also allow those orientations.

## Back button (Android)

The system Back button arrives as `Key.Back`, routed to the focused widget like any other key. If nothing marks it handled, `SwealiumWindow.OnBackRequested` runs, and on Android it calls `RequestClose` — the usual "back leaves the app" behaviour, which a `Closing` handler can still cancel. For in-app navigation, handle the key yourself:

```csharp
root.KeyboardInput += e =>
{
    if (e.Key == Key.Back && e.IsDown && navigation.CanGoBack) { navigation.GoBack(); e.Handled = true; }
};
```

On desktop, a keyboard's application Back key also produces `Key.Back`, but the default does nothing.

## Lifecycle

Mobile systems pause, background, and sometimes terminate apps without asking. `SwealiumApplication.LifecycleChanged` reports these transitions on the UI thread:

| Value | Meaning |
| --- | --- |
| `EnteringBackground` | The app is about to lose the screen. **Save user state now.** |
| `EnteredBackground` | The app is in the background and may be suspended at any moment. |
| `EnteringForeground` | The app is about to return. |
| `EnteredForeground` | The app is interactive again. |
| `LowMemory` | Free caches, bitmaps, and anything you can rebuild. |
| `Terminating` | The OS is ending the app. Do not count on getting this. |

`SwealiumApplication.IsInBackground` is true from `EnteringBackground` until `EnteredForeground`. While it is true Swealium stops drawing frames (iOS does not allow GPU work in the background) and slows its loop to save battery. Events, animation ticks, and posted callbacks are still processed whenever the OS gives the app time, so keep background work light. An SDL event watch closes the rendering gate as soon as the OS announces the transition, before your handlers run.

```csharp
SwealiumApplication.LifecycleChanged += change =>
{
    if (change == ApplicationLifecycle.EnteringBackground) draft.Save();
};
```

## Try the sample

The same demo runs everywhere: a drag-and-drop task board, toggles, a text field, safe-area padding, and a live lifecycle readout.

```sh
dotnet run --project samples/Swealium.Sample -- --mobile-demo     # phone-sized desktop window
dotnet build samples/Swealium.Android -t:Run                      # Android device or emulator
dotnet build samples/Swealium.iOS -t:Run -r iossimulator-arm64    # iOS simulator on Apple silicon
```

The mobile projects are deliberately not part of `Swealium.slnx`, so the desktop build does not need the workloads.

## Current limitations

- Only one window is supported on mobile; `CreateWindow`/`CreateChild` behaviour there is platform-defined.
- Native message boxes, window positioning, resizing limits, borderless/always-on-top, and taskbar options do not apply.
- System accessibility providers (TalkBack, VoiceOver) are not connected yet; see [accessibility](accessibility.md).
- Hardware back/forward on desktop mice is reported as `PointerButton.Back`/`Forward`, not `Key.Back`.
