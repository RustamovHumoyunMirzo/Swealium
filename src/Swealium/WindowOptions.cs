using Swealium.Graphics;
namespace Swealium;

/// <summary>Screen orientations a mobile app permits. Default leaves the platform/app-manifest choice unchanged.</summary>
[Flags]
public enum DisplayOrientations
{
    Default = 0, Portrait = 1, PortraitUpsideDown = 2, LandscapeLeft = 4, LandscapeRight = 8,
    Landscape = LandscapeLeft | LandscapeRight, All = Portrait | PortraitUpsideDown | Landscape
}

/// <summary>Window dimensions are logical screen coordinates. On Android and iOS windows are full-screen and Width/Height are ignored.</summary>
public sealed record WindowOptions
{
    public string Title { get; init; } = "Swealium";
    public int Width { get; init; } = 960;
    public int Height { get; init; } = 640;
    public Color Background { get; init; } = new(24, 26, 30);
    public bool Resizable { get; init; } = true;
    public bool Borderless { get; init; }
    public bool AlwaysOnTop { get; init; }
    public bool ShowInTaskbar { get; init; } = true;
    public bool Visible { get; init; } = true;
    public bool Focusable { get; init; } = true;
    public bool HighPixelDensity { get; init; } = true;
    public WindowPosition? Position { get; init; }
    /// <summary>Where the window first appears. ShowDialog uses CenterOwner when neither this nor Position is set.</summary>
    public WindowStartupLocation StartupLocation { get; init; }
    public WindowSize MinimumSize { get; init; }
    /// <summary>Zero on an axis means no upper limit.</summary>
    public WindowSize MaximumSize { get; init; }
    public WindowState InitialState { get; init; } = WindowState.Normal;
    /// <summary>Requires an owner. Use ShowDialog for custom modal dialogs.</summary>
    public bool IsModal { get; init; }
    /// <summary>Mobile orientation lock, applied through SDL before the window is created. Ignored on desktop.</summary>
    public DisplayOrientations Orientations { get; init; }
}
