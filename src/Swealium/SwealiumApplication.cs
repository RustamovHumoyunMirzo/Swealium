using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Swealium.Native;
using Swealium.Animation;
namespace Swealium;

/// <summary>OS application lifecycle notifications, mostly raised on Android and iOS.</summary>
public enum ApplicationLifecycle { Terminating, LowMemory, EnteringBackground, EnteredBackground, EnteringForeground, EnteredForeground }

/// <summary>
/// Owns SDL and the event loop for all application windows. Invoke Run on the process main thread
/// (on Android: from the SDLActivity Main override, which runs on SDL's main thread).
/// </summary>
public static unsafe class SwealiumApplication
{
    private static volatile bool background;
    /// <summary>True from EnteringBackground until EnteredForeground. Rendering is suspended meanwhile.</summary>
    public static bool IsInBackground => background;
    /// <summary>
    /// Raised on the UI thread for OS lifecycle changes. Save state on EnteringBackground: mobile systems may
    /// terminate a background app without further notice. Handlers are not removed when Run returns.
    /// </summary>
    public static event Action<ApplicationLifecycle>? LifecycleChanged;
    /// <summary>True on Android and iOS, where windows are full-screen and the OS owns the application lifecycle.</summary>
    public static bool IsMobile => OperatingSystem.IsAndroid() || OperatingSystem.IsIOS();
    private static int running;
    private static bool antiAliasing = true, hardwareAcceleration = true;
    /// <summary>Default edge smoothing for new drawing contexts. May change on the UI thread between frames.</summary>
    public static bool AntiAliasing { get => Volatile.Read(ref antiAliasing); set { VerifyAccess(); Volatile.Write(ref antiAliasing, value); } }
    /// <summary>Prefer GPU-backed Skia for new windows, falling back to raster if unavailable. Set before Run.</summary>
    public static bool HardwareAcceleration
    {
        get { VerifyAccess(); return hardwareAcceleration; }
        set { VerifyAccess(); if (Volatile.Read(ref running) != 0) throw new InvalidOperationException("Set HardwareAcceleration before Run."); hardwareAcceleration = value; }
    }
    private static float frameRateLimit;
    /// <summary>
    /// The most frames per second the event loop renders, or 0 (the default) to follow the refresh rate of the
    /// display showing the windows. Limits above the refresh rate have no effect. Lower values save power in
    /// applications that do not need smooth motion. May change on the UI thread at any time.
    /// </summary>
    public static float FrameRateLimit
    {
        get => Volatile.Read(ref frameRateLimit);
        set
        {
            VerifyAccess();
            if (!float.IsFinite(value) || value < 0 || (value > 0 && value < 1))
                throw new ArgumentOutOfRangeException(nameof(value), "Use 0 to follow the display, or a limit of at least 1 frame per second.");
            Volatile.Write(ref frameRateLimit, value);
        }
    }
    private static Session? current;
    private static bool watching;
    internal static void VerifyAnimationAccess()
    {
        VerifyAccess();
        if(current is null||current.Stopping)throw new InvalidOperationException("Start automatic animations inside an active SwealiumApplication.Run session.");
    }
    internal static void RegisterAnimation(AnimationRegistration animation) { VerifyAnimationAccess();current!.Animations.Add(animation); }
    internal static void UnregisterAnimation(AnimationRegistration animation)=>current?.Animations.Remove(animation);
    /// <summary>A snapshot of application-managed windows. Access on the UI thread.</summary>
    public static IReadOnlyList<SwealiumWindow> Windows
    {
        get { VerifyAccess(); return current?.Windows.Values.ToArray() ?? []; }
    }
    /// <summary>Visible, non-minimized windows from the most recently activated (front) to the least.</summary>
    public static IReadOnlyList<SwealiumWindow> WindowsInActivationOrder
    {
        get { VerifyAccess(); return (current?.Windows.Values ?? Enumerable.Empty<SwealiumWindow>()).Where(w => !w.IsDisposed && w.IsVisible && !w.IsMinimized).OrderByDescending(w => w.ActivationOrder).ToArray(); }
    }
    /// <summary>The window with keyboard focus, or null.</summary>
    public static SwealiumWindow? ActiveWindow
    {
        get { VerifyAccess(); return current?.Windows.Values.FirstOrDefault(w => !w.IsDisposed && w.HasFocus); }
    }
    /// <summary>
    /// The front-most application window containing a screen point, skipping <paramref name="except"/>; null when
    /// none. Front-to-back order follows activation, since the operating system's true stacking order is not portable.
    /// </summary>
    public static SwealiumWindow? WindowAt(Graphics.Point screenPoint, SwealiumWindow? except = null)
    {
        foreach (var window in WindowsInActivationOrder)
            if (!ReferenceEquals(window, except) && window.ScreenBounds.Contains(screenPoint)) return window;
        return null;
    }
    public static SwealiumWindow CreateWindow(WindowOptions? options = null)
    {
        VerifyAccess();
        if (current is null) throw new InvalidOperationException("Create windows inside SwealiumApplication.Run.");
        return new(options);
    }
    public static void Exit()
    {
        VerifyAccess();
        if (current is null) return;
        foreach (var window in current.Windows.Values.ToArray())
            if (!window.IsDisposed) window.RequestClose();
    }
    /// <summary>True while <see cref="Run"/> is active (on any thread).</summary>
    public static bool IsRunning => current is { Stopping: false };
    internal static bool IsUiThread => current is not { } session || Environment.CurrentManagedThreadId == session.ThreadId;
    internal static void VerifyAccess()
    {
        if (current is { } session && Environment.CurrentManagedThreadId != session.ThreadId)
            throw new InvalidOperationException("Application window operations require the UI thread.");
    }
    internal static void Register(SwealiumWindow window)
    {
        VerifyAccess();
        if (current is not { } session) return; // External native host owns its loop and SDL lifetime.
        if (session.Stopping) throw new InvalidOperationException("The application is shutting down.");
        if (window.Owner is { } owner && !session.Windows.ContainsKey(owner.Id))
            throw new InvalidOperationException("The owner must belong to this application.");
        session.Windows.Add(window.Id, window);
    }
    internal static void Unregister(SwealiumWindow window) { current?.Windows.Remove(window.Id); RefreshNativeBlocking(); }
    /// <summary>The window, other than <paramref name="except"/>, showing an application-modal popup, or null.</summary>
    internal static SwealiumWindow? ApplicationModalHolder(SwealiumWindow except)
    {
        if (current is not { } session) return null;
        foreach (var window in session.Windows.Values)
            if (!ReferenceEquals(window, except) && !window.IsDisposed && window.Input.HasApplicationModalPopup) return window;
        return null;
    }
    /// <summary>Recomputes which windows the native message filter blocks or watches. Cheap; runs when popups open or close.</summary>
    internal static void RefreshNativeBlocking()
    {
        if (!OperatingSystem.IsWindows() || current is not { } session) return;
        var windows = session.Windows.Values.Where(w => !w.IsDisposed).ToArray();
        bool applicationModal = windows.Any(w => w.Input.HasApplicationModalPopup);
        var blocked = windows.Where(w => applicationModal || w.Input.TopModalPopup is not null).Select(w => w.Win32Handle).Where(h => h != 0).ToArray();
        var watched = windows.Where(w => w.Input.HasLightDismissPopup).Select(w => w.Win32Handle).Where(h => h != 0).ToArray();
        WindowsMessageFilter.Update(blocked, watched);
    }

    /// <summary>
    /// Initialize SDL, create the first window, and run the event loop until every window closes.
    /// On iOS this enters UIKit through SDL_RunApp first, so call it from the app's Main. On Android call it
    /// from an SDLActivity subclass's Main override. See docs/mobile.md.
    /// </summary>
    public static void Run(WindowOptions? options = null, Action<SwealiumWindow>? configure = null)
    {
        Sdl.ConfigureNativeResolution();
        if (OperatingSystem.IsIOS() && !insideRunApp)
        {
            if (Volatile.Read(ref running) != 0) throw new InvalidOperationException("Only one Swealium application can run at a time.");
            pendingIos = (options, configure); pendingFailure = null;
            try { _ = Sdl.SDL_RunApp(0, 0, &IosMain, 0); }
            finally { pendingIos = default; }
            if (pendingFailure is { } failed) { pendingFailure = null; ExceptionDispatchInfo.Capture(failed).Throw(); }
            return;
        }
        RunLoop(options, configure);
    }
    private static bool insideRunApp;
    private static (WindowOptions? Options, Action<SwealiumWindow>? Configure) pendingIos;
    private static Exception? pendingFailure;
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int IosMain(int argc, nint argv)
    {
        insideRunApp = true;
        try { RunLoop(pendingIos.Options, pendingIos.Configure); return 0; }
        catch (Exception error) { pendingFailure = error; Console.Error.WriteLine(error); return 1; }
        finally { insideRunApp = false; }
    }
    /// <summary>
    /// SDL requires timely handling of background transitions (iOS forbids GPU work in the background), so a
    /// watch flips the render gate as soon as the event is pushed. It runs no user code.
    /// </summary>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static byte LifecycleWatch(nint userdata, Sdl.Event* e)
    {
        if (e->Type is 0x101 or 0x103 or 0x104) background = true;
        return 1;
    }
    internal static void ApplyMobileHints(WindowOptions options)
    {
        if (options.Orientations != DisplayOrientations.Default)
            _ = Sdl.SDL_SetHint("SDL_ORIENTATIONS", OrientationHint(options.Orientations));
    }
    internal static string OrientationHint(DisplayOrientations value)
    {
        var names = new List<string>();
        if (value.HasFlag(DisplayOrientations.LandscapeLeft)) names.Add("LandscapeLeft");
        if (value.HasFlag(DisplayOrientations.LandscapeRight)) names.Add("LandscapeRight");
        if (value.HasFlag(DisplayOrientations.Portrait)) names.Add("Portrait");
        if (value.HasFlag(DisplayOrientations.PortraitUpsideDown)) names.Add("PortraitUpsideDown");
        return string.Join(' ', names);
    }
    private static void RaiseLifecycle(uint type)
    {
        ApplicationLifecycle? change = type switch
        {
            0x101 => ApplicationLifecycle.Terminating, 0x102 => ApplicationLifecycle.LowMemory,
            0x103 => ApplicationLifecycle.EnteringBackground, 0x104 => ApplicationLifecycle.EnteredBackground,
            0x105 => ApplicationLifecycle.EnteringForeground, 0x106 => ApplicationLifecycle.EnteredForeground,
            _ => null
        };
        if (change is not { } value) return;
        if (value is ApplicationLifecycle.EnteringBackground or ApplicationLifecycle.EnteredBackground or ApplicationLifecycle.Terminating) background = true;
        if (value == ApplicationLifecycle.EnteredForeground) background = false;
        LifecycleChanged?.Invoke(value);
    }
    /// <summary>Test seam: process a lifecycle event type exactly as the loop does.</summary>
    internal static void SimulateLifecycle(uint type) => RaiseLifecycle(type);

    private static void RunLoop(WindowOptions? options, Action<SwealiumWindow>? configure)
    {
        if (Interlocked.Exchange(ref running, 1) != 0)
            throw new InvalidOperationException("Only one Swealium application can run at a time.");
        var previousContext = SynchronizationContext.Current;
        var session = new Session();
        Exception? failure = null;
        bool initialized = false;
        current = session;
        try
        {
            Sdl.SDL_SetMainReady();
            _ = Sdl.SDL_SetHint("SDL_IME_IMPLEMENTED_UI", "composition,candidates");
            // Deliver the Android Back button as Key.Back instead of letting the OS finish the activity.
            _ = Sdl.SDL_SetHint("SDL_ANDROID_TRAP_BACK_BUTTON", "1");
            Sdl.Check(Sdl.SDL_Init(0x20));
            initialized = true;
            background = false;
            watching = Sdl.SDL_AddEventWatch(&LifecycleWatch, 0);
            WindowsMessageFilter.Install();
            SynchronizationContext.SetSynchronizationContext(session);
            var first = new SwealiumWindow(options);
            configure?.Invoke(first);
            var pacer = new FramePacer();
            while (session.Windows.Count > 0 || session.HasPendingCallbacks)
            {
                session.Drain();
                session.CloseRequested();
                while (Sdl.SDL_PollEvent(out var e))
                {
                    if (e.Type == 0x100) Exit();
                    // OS-wide changes: preferred languages, light/dark theme, and displays added, moved or rescaled.
                    else if (e.Type == 0x107) Platform.SystemInfo.RaiseLocaleChanged();
                    else if (e.Type == 0x108) Platform.SystemAppearance.RaiseChanged();
                    else if (e.Type is >= 0x151 and <= 0x15f) Platform.Display.RaiseChanged();
                    else if (e.Type is >= 0x101 and <= 0x106) RaiseLifecycle(e.Type);
                    else if(e.Type==0x1301&&e.WindowId==0)
                    {foreach(var member in session.Windows.Values.ToArray())member.Input.CancelPointer(new(Input.PointerDeviceKind.Pen,(uint)e.Data1));}
                    else if (session.Windows.TryGetValue(e.RoutedWindowId, out var target) && !target.IsDisposed && !target.IsCloseRequested)
                        target.HandleSdlEvent(e);
                }
                // Native title-bar presses reported by the Windows message filter close popups.
                while (WindowsMessageFilter.TryTakePress(out nint hwnd))
                    foreach (var window in session.Windows.Values.ToArray())
                        if (!window.IsDisposed && window.Win32Handle == hwnd) window.HandleWindowInteraction();
                session.CloseRequested();
                long animationTime=Stopwatch.GetTimestamp();
                if(session.Windows.Count>0)
                    foreach(var animation in session.Animations.ToArray())
                        if(session.Animations.Contains(animation))animation.Tick(animationTime);
                var (pacing, displayRate) = background ? (null, 0) : PacingWindow(session);
                bool vsync = pacing is not null && pacing.IsHardwareAccelerated && FramePacer.UsesVSync(displayRate, FrameRateLimit);
                if (!background)
                {
                    // Only one swap per pass waits for the display. Two waiting swaps would halve the frame rate.
                    foreach (var window in session.Windows.Values.ToArray())
                        if (!ReferenceEquals(window, pacing) && !window.IsDisposed && !window.IsCloseRequested)
                        {
                            window.SetVSync(false);
                            window.Render();
                        }
                    // It goes last, so the other windows' frames are not held back by the wait.
                    if (pacing is { IsDisposed: false, IsCloseRequested: false })
                    {
                        pacing.SetVSync(vsync);
                        pacing.Render();
                    }
                }
                session.CloseRequested();
                if (background) Sdl.SDL_Delay(50);
                else
                {
                    long wait = pacer.Delay(Stopwatch.GetTimestamp(), FramePacer.TargetRate(displayRate, FrameRateLimit), vsync);
                    if (wait > 0) Sdl.SDL_DelayPrecise((ulong)(wait * (1e9 / Stopwatch.Frequency)));
                }
            }
        }
        catch (Exception error) { failure = error; }
        finally
        {
            session.Stopping = true;
            try { Platform.TrayIcon.DisposeAll(); Platform.SystemNotifications.Release(0); }
            catch (Exception error) { failure ??= error; }
            foreach(var animation in session.Animations.ToArray())
            {
                try{animation.Stop();}
                catch(Exception error){failure??=error;}
            }
            session.Animations.Clear();
            foreach (var window in session.Windows.Values.ToArray())
            {
                try { window.Dispose(); }
                catch (Exception error) { failure ??= error; }
            }
            SynchronizationContext.SetSynchronizationContext(previousContext);
            current = null;
            if (watching) { Sdl.SDL_RemoveEventWatch(&LifecycleWatch, 0); watching = false; }
            WindowsMessageFilter.Uninstall();
            background = false;
            try { if (initialized) {try{SdlCursorManager.Shutdown();}finally{Sdl.SDL_Quit();}} }
            finally { Volatile.Write(ref running, 0); }
        }
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    }

    /// <summary>
    /// The window whose display sets the frame rate: the visible one on the fastest display, preferring the focused
    /// window. Null with a rate of 0 when no window can be seen (minimized, hidden or fully covered).
    /// </summary>
    private static (SwealiumWindow? Window, double Rate) PacingWindow(Session session)
    {
        SwealiumWindow? best = null;
        double rate = 0;
        foreach (var window in session.Windows.Values)
        {
            if (window.IsDisposed || window.IsCloseRequested) continue;
            var flags = window.Flags;
            if ((flags & (WindowFlags.Minimized | WindowFlags.Occluded)) != 0 || !flags.HasFlag(WindowFlags.Visible)) continue;
            var mode = Sdl.SDL_GetCurrentDisplayMode(Sdl.SDL_GetDisplayForWindow(window.NativeHandle));
            double own = mode != null && float.IsFinite(mode->RefreshRate) ? mode->RefreshRate : 0;
            if (best is null || own > rate || (own == rate && window.HasFocus)) { best = window; rate = own; }
        }
        return (best, rate);
    }

    private sealed class Session : SynchronizationContext
    {
        internal readonly int ThreadId = Environment.CurrentManagedThreadId;
        internal readonly Dictionary<uint, SwealiumWindow> Windows = [];
        internal readonly HashSet<AnimationRegistration> Animations = [];
        private readonly ConcurrentQueue<(SendOrPostCallback Callback, object? State)> callbacks = new();
        internal bool Stopping;
        internal bool HasPendingCallbacks => !callbacks.IsEmpty;
        public override void Post(SendOrPostCallback callback, object? state)
        {
            ArgumentNullException.ThrowIfNull(callback);
            if (Stopping) return;
            callbacks.Enqueue((callback, state));
        }
        public override void Send(SendOrPostCallback callback, object? state)
        {
            if (Environment.CurrentManagedThreadId != ThreadId)
                throw new NotSupportedException("Use asynchronous UI dispatch instead of cross-thread Send.");
            callback(state);
        }
        public override SynchronizationContext CreateCopy() => this;
        internal void Drain()
        {
            // Bound each pass so a producer cannot starve native events and rendering.
            for (int i = 0; i < 256 && callbacks.TryDequeue(out var entry); i++) entry.Callback(entry.State);
        }
        internal void CloseRequested()
        {
            foreach (var window in Windows.Values.ToArray())
                if (!window.IsDisposed && window.IsCloseRequested) window.Dispose();
        }
    }
}

