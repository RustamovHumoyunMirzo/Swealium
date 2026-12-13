using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Swealium.Graphics;
using Swealium.Native;
namespace Swealium.Platform;

/// <summary>
/// An entry of a <see cref="TrayIcon"/> menu: a command, a check box (<see cref="IsCheckable"/>), a submenu (when
/// <see cref="Items"/> is not empty) or a separator. Changes show in the native menu right away.
/// </summary>
public sealed class TrayMenuItem
{
    private string text;
    private bool enabled = true, isChecked;
    internal TrayIcon? owner;

    public TrayMenuItem(string text, Action? click = null)
    {
        this.text = text ?? throw new ArgumentNullException(nameof(text));
        if (click is not null) Click += click;
        Items = new ObservableCollection<TrayMenuItem>();
        Items.CollectionChanged += (_, _) => owner?.Rebuild();
    }
    private TrayMenuItem() : this("") => IsSeparator = true;
    /// <summary>A separator line.</summary>
    public static TrayMenuItem Separator() => new();
    public bool IsSeparator { get; }
    /// <summary>The label. Native menus show '&amp;' access keys on some platforms.</summary>
    public string Text { get => text; set { text = value ?? throw new ArgumentNullException(nameof(value)); owner?.Rebuild(); } }
    public bool IsEnabled { get => enabled; set { if (enabled == value) return; enabled = value; owner?.Rebuild(); } }
    /// <summary>Makes the entry a check box that toggles <see cref="IsChecked"/> when clicked. Set it before adding the item.</summary>
    public bool IsCheckable { get; init; }
    public bool IsChecked { get => isChecked; set { if (isChecked == value) return; isChecked = value; owner?.Rebuild(); } }
    /// <summary>Submenu entries.</summary>
    public ObservableCollection<TrayMenuItem> Items { get; }
    /// <summary>Raised on the UI thread when the entry is chosen.</summary>
    public event Action? Click;
    internal void RaiseClick() => Click?.Invoke();
}

/// <summary>
/// An icon in the OS notification area (Windows), menu bar (macOS) or status tray (Linux with a StatusNotifier host),
/// with a tooltip and a native menu. Create it on the UI thread while <see cref="SwealiumApplication.Run"/> is active;
/// it goes away with <see cref="Dispose"/> or when Run ends. Every event is raised on the UI thread.
/// </summary>
public sealed unsafe class TrayIcon : IDisposable
{
    // Read by native callbacks, which some Linux tray backends raise off the UI thread.
    private static readonly Dictionary<nint, (TrayIcon Tray, TrayMenuItem? Item)> callbacks = [];
    private static readonly object callbackGate = new();
    private static void Forget(Func<(TrayIcon Tray, TrayMenuItem? Item), bool> match)
    {
        lock (callbackGate) foreach (var k in callbacks.Where(c => match(c.Value)).Select(c => c.Key).ToList()) callbacks.Remove(k);
    }
    private static bool Lookup(nint key, out (TrayIcon Tray, TrayMenuItem? Item) target) { lock (callbackGate) return callbacks.TryGetValue(key, out target); }
    private static void Remember(nint key, TrayIcon tray, TrayMenuItem? item) { lock (callbackGate) callbacks[key] = (tray, item); }
    private static readonly HashSet<TrayIcon> open = [];
    private static nint nextKey = 1;
    private readonly SynchronizationContext? context;
    private readonly nint key;
    private nint tray, menu;
    private string? toolTip;
    private bool rebuilding;

    /// <summary>True on desktop platforms. Creating an icon can still fail where the desktop has no tray.</summary>
    public static bool IsSupported => OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() || OperatingSystem.IsLinux() || OperatingSystem.IsFreeBSD();

    /// <exception cref="PlatformNotSupportedException">The platform or desktop has no tray.</exception>
    public TrayIcon(string? toolTip = null, Bitmap? icon = null)
    {
        SwealiumApplication.VerifyAccess();
        if (!SwealiumApplication.IsRunning) throw new InvalidOperationException("Create tray icons while SwealiumApplication.Run is active.");
        if (!IsSupported) throw new PlatformNotSupportedException("This platform has no system tray.");
        context = SynchronizationContext.Current;
        this.toolTip = toolTip;
        key = nextKey++;
        Remember(key, this, null);
        uint props = Sdl.SDL_CreateProperties();
        nint surface = 0; GCHandle pin = default;
        try
        {
            if (icon is not null) surface = Sdl.CreateSurface(icon, out pin);
            if (surface != 0) Sdl.SDL_SetPointerProperty(props, "SDL.tray.create.icon", surface);
            if (!string.IsNullOrEmpty(toolTip)) Sdl.SDL_SetStringProperty(props, "SDL.tray.create.tooltip", toolTip);
            Sdl.SDL_SetPointerProperty(props, "SDL.tray.create.userdata", key);
            Sdl.SDL_SetPointerProperty(props, "SDL.tray.create.leftclick_callback", (nint)(delegate* unmanaged[Cdecl]<nint, nint, byte>)&LeftClick);
            tray = Sdl.SDL_CreateTrayWithProperties(props);
        }
        finally
        {
            Sdl.SDL_DestroyProperties(props);
            if (surface != 0) Sdl.SDL_DestroySurface(surface);
            if (pin.IsAllocated) pin.Free();
        }
        if (tray == 0) { Forget(c => c.Tray == this); throw new PlatformNotSupportedException("The tray icon could not be created: " + Sdl.Utf8(Sdl.SDL_GetError())); }
        open.Add(this);
        Items.CollectionChanged += ItemsChanged;
    }

    /// <summary>The menu shown on right-click (and on left-click when <see cref="ShowMenuOnClick"/> is true).</summary>
    public ObservableCollection<TrayMenuItem> Items { get; } = [];
    /// <summary>Hover text.</summary>
    public string? ToolTip
    {
        get => toolTip;
        set { Verify(); toolTip = value; Sdl.SDL_SetTrayTooltip(tray, string.IsNullOrEmpty(value) ? null : value); }
    }
    /// <summary>Left-click opens the menu as well as raising <see cref="Click"/>. Default false.</summary>
    public bool ShowMenuOnClick { get; set; }
    /// <summary>Raised on a left-click on the icon (activate the app, show the main window).</summary>
    public event Action? Click;
    public bool IsDisposed => tray == 0;

    /// <summary>Replaces the icon. Small square bitmaps (16–32 pixels, or 22 on Linux) look best.</summary>
    public void SetIcon(Bitmap icon)
    {
        ArgumentNullException.ThrowIfNull(icon);
        Verify();
        nint surface = Sdl.CreateSurface(icon, out var pin);
        try { if (surface != 0) Sdl.SDL_SetTrayIcon(tray, surface); }
        finally { if (surface != 0) Sdl.SDL_DestroySurface(surface); pin.Free(); }
    }

    public void Dispose()
    {
        if (tray == 0) return;
        SwealiumApplication.VerifyAccess();
        Forget(c => c.Tray == this);
        Detach(Items);
        Sdl.SDL_DestroyTray(tray);
        tray = menu = 0;
        open.Remove(this);
    }
    internal static void DisposeAll() { foreach (var icon in open.ToList()) { try { icon.Dispose(); } catch (InvalidOperationException) { } } }

    private void Verify() { SwealiumApplication.VerifyAccess(); ObjectDisposedException.ThrowIf(tray == 0, this); }
    private void ItemsChanged(object? sender, NotifyCollectionChangedEventArgs e) => Rebuild();
    private static void Detach(IEnumerable<TrayMenuItem> items) { foreach (var item in items) { item.owner = null; Detach(item.Items); } }

    // The native menu is rebuilt from Items whenever they change; menus are small, so this stays cheap.
    internal void Rebuild()
    {
        if (tray == 0 || rebuilding) return;
        SwealiumApplication.VerifyAccess();
        rebuilding = true;
        try
        {
            Forget(c => c.Tray == this && c.Item is not null);
            if (menu == 0 && Items.Count > 0) menu = Sdl.SDL_CreateTrayMenu(tray);
            if (menu == 0) return;
            Clear(menu);
            Fill(menu, Items);
        }
        finally { rebuilding = false; }
    }
    private static void Clear(nint target)
    {
        var entries = Sdl.SDL_GetTrayEntries(target, out int count);
        if (entries == null) return;
        var copy = new nint[count];
        for (int i = 0; i < count; i++) copy[i] = entries[i];
        foreach (var entry in copy) Sdl.SDL_RemoveTrayEntry(entry);
    }
    private void Fill(nint target, IEnumerable<TrayMenuItem> items)
    {
        foreach (var item in items)
        {
            item.owner = this;
            if (item.IsSeparator) { _ = Sdl.SDL_InsertTrayEntryAt(target, -1, null, 0); continue; }
            bool submenu = item.Items.Count > 0;
            uint flags = submenu ? 0x4u : item.IsCheckable ? 0x2u : 0x1u;
            if (!item.IsEnabled) flags |= 0x80000000u;
            if (item.IsCheckable && item.IsChecked && !submenu) flags |= 0x40000000u;
            nint entry = Sdl.SDL_InsertTrayEntryAt(target, -1, item.Text, flags);
            if (entry == 0) continue;
            if (submenu) { nint child = Sdl.SDL_CreateTraySubmenu(entry); if (child != 0) Fill(child, item.Items); continue; }
            nint k = nextKey++;
            Remember(k, this, item);
            Sdl.SDL_SetTrayEntryCallback(entry, &EntryClicked, k);
        }
    }

    private void Post(Action action)
    {
        if (context is not null) context.Post(_ => { if (tray != 0) action(); }, null);
        else action();
    }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void EntryClicked(nint userdata, nint entry)
    {
        try
        {
            if (!Lookup(userdata, out var target) || target.Item is not { } item) return;
            target.Tray.Post(() =>
            {
                // SDL toggles check boxes natively; mirror that without rebuilding the menu.
                if (item.IsCheckable) { var tray = item.owner; item.owner = null; item.IsChecked = !item.IsChecked; item.owner = tray; }
                item.RaiseClick();
            });
        }
        catch { } // never let an exception cross into native code
    }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static byte LeftClick(nint userdata, nint tray)
    {
        try
        {
            if (!Lookup(userdata, out var target)) return 1;
            target.Tray.Post(() => target.Tray.Click?.Invoke());
            return target.Tray.ShowMenuOnClick ? (byte)1 : (byte)0;
        }
        catch { return 1; }
    }
}
