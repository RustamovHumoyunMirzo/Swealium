using Android.App;
using Android.Content.PM;
using Org.Libsdl.App;

namespace Swealium.AndroidSample;

/// <summary>
/// SDLActivity (from the ppy.SDL3-CS Android binding) owns the Android surface, input, and SDL's main thread.
/// Swealium runs inside Main, which SDL calls on that thread once the surface exists.
/// </summary>
[Activity(Label = "Swealium", MainLauncher = true, Exported = true, LaunchMode = LaunchMode.SingleInstance,
    Theme = "@android:style/Theme.Black.NoTitleBar",
    ConfigurationChanges = ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden | ConfigChanges.Navigation |
                           ConfigChanges.Orientation | ConfigChanges.ScreenLayout | ConfigChanges.ScreenSize |
                           ConfigChanges.SmallestScreenSize | ConfigChanges.Touchscreen | ConfigChanges.UiMode | ConfigChanges.Density)]
public sealed class MainActivity : SDLActivity
{
    // .NET apps have no native "main" library; only SDL itself needs loading.
    protected override string[] GetLibraries() => ["SDL3"];

    protected override void Main() => Swealium.MobileSample.MobileDemo.Run();
}
