using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Swealium.Native;
namespace Swealium;

/// <summary>
/// A file-type choice in a file dialog, such as ("Images", "png", "jpg"). "*" matches every file. A leading "." or
/// "*." is dropped, so ".png" and "*.png" mean "png"; otherwise letters, digits, '-', '_' and '.' are allowed.
/// </summary>
public sealed record FileDialogFilter
{
    public FileDialogFilter(string name, params string[] extensions)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(extensions);
        if (extensions.Length == 0) throw new ArgumentException("Give at least one extension, or \"*\".", nameof(extensions));
        var normalized = new string[extensions.Length];
        for (int i = 0; i < extensions.Length; i++)
        {
            string extension = extensions[i] ?? "";
            if (extension.StartsWith("*.", StringComparison.Ordinal)) extension = extension[2..];
            else if (extension.StartsWith('.')) extension = extension[1..];
            normalized[i] = extension;
            if (string.IsNullOrEmpty(extension) || (extension != "*" && !extension.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.')))
                throw new ArgumentException($"\"{extension}\" is not a valid extension: use letters, digits, '-', '_' and '.', without a leading dot, or \"*\".", nameof(extensions));
        }
        Name = name; Extensions = Array.AsReadOnly(normalized);
    }
    public string Name { get; }
    public IReadOnlyList<string> Extensions { get; }
    /// <summary>Every file.</summary>
    public static FileDialogFilter All { get; } = new("All files", "*");
}

/// <summary>Options for <see cref="FileDialog"/>. Every value is optional.</summary>
public sealed record FileDialogOptions
{
    /// <summary>The dialog's title.</summary>
    public string? Title { get; init; }
    /// <summary>The folder (or, for saving, the file path) the dialog starts at.</summary>
    public string? InitialLocation { get; init; }
    /// <summary>The file-type choices, the first one selected. Empty shows every file. Ignored for folders.</summary>
    public IReadOnlyList<FileDialogFilter> Filters { get; init; } = [];
    /// <summary>Text of the accept button, such as "Import".</summary>
    public string? AcceptLabel { get; init; }
    /// <summary>Text of the cancel button.</summary>
    public string? CancelLabel { get; init; }
}

/// <summary>
/// The OS's own open, save and folder dialogs. They run asynchronously: the window keeps rendering, and the task
/// completes on the UI thread with the chosen path, or null (an empty list) when the user cancelled. Pass an owner
/// window to make the dialog modal to it. Call on the UI thread while <see cref="SwealiumApplication.Run"/> is active.
/// On Linux the dialogs need an XDG desktop portal or zenity.
/// </summary>
public static class FileDialog
{
    /// <summary>Asks for one existing file.</summary>
    public static Task<string?> OpenFileAsync(FileDialogOptions? options = null, SwealiumWindow? owner = null) => First(Show(0, options, owner, false));
    /// <summary>Asks for one or more existing files.</summary>
    public static Task<IReadOnlyList<string>> OpenFilesAsync(FileDialogOptions? options = null, SwealiumWindow? owner = null) => Show(0, options, owner, true);
    /// <summary>Asks for a path to save to. The OS asks before overwriting; the file is not created.</summary>
    public static Task<string?> SaveFileAsync(FileDialogOptions? options = null, SwealiumWindow? owner = null) => First(Show(1, options, owner, false));
    /// <summary>Asks for a folder.</summary>
    public static Task<string?> OpenFolderAsync(FileDialogOptions? options = null, SwealiumWindow? owner = null) =>
        First(Show(2, (options ?? new()) with { Filters = [] }, owner, false));
    // Misuse throws right away (Show runs synchronously); only the user's answer is awaited.
    private static async Task<string?> First(Task<IReadOnlyList<string>> paths) => (await paths.ConfigureAwait(true)).FirstOrDefault();

    private sealed class Request
    {
        internal readonly TaskCompletionSource<IReadOnlyList<string>> Completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal readonly List<nint> Native = [];
        internal uint Properties;
        internal nint Filters;
        internal SynchronizationContext? Context;
        internal void Release()
        {
            foreach (var p in Native) Marshal.FreeCoTaskMem(p);
            Native.Clear();
            if (Filters != 0) { Marshal.FreeHGlobal(Filters); Filters = 0; }
            if (Properties != 0) { Sdl.SDL_DestroyProperties(Properties); Properties = 0; }
        }
        internal nint Utf8(string value) { nint p = Marshal.StringToCoTaskMemUTF8(value); Native.Add(p); return p; }
    }

    private static unsafe Task<IReadOnlyList<string>> Show(int type, FileDialogOptions? options, SwealiumWindow? owner, bool many)
    {
        options ??= new();
        SwealiumApplication.VerifyAccess();
        if (!SwealiumApplication.IsRunning) throw new InvalidOperationException("File dialogs need an active SwealiumApplication.Run session.");
        if (owner is { IsDisposed: true }) throw new ObjectDisposedException(nameof(SwealiumWindow));
        ArgumentNullException.ThrowIfNull(options.Filters);
        var request = new Request { Context = SynchronizationContext.Current };
        try
        {
            request.Properties = Sdl.SDL_CreateProperties();
            if (request.Properties == 0) throw new InvalidOperationException("SDL3: " + Sdl.Utf8(Sdl.SDL_GetError()));
            uint props = request.Properties;
            if (owner is not null) Sdl.SDL_SetPointerProperty(props, "SDL.filedialog.window", owner.NativeHandle);
            if (!string.IsNullOrEmpty(options.InitialLocation)) Sdl.SDL_SetStringProperty(props, "SDL.filedialog.location", options.InitialLocation);
            if (!string.IsNullOrEmpty(options.Title)) Sdl.SDL_SetStringProperty(props, "SDL.filedialog.title", options.Title);
            if (!string.IsNullOrEmpty(options.AcceptLabel)) Sdl.SDL_SetStringProperty(props, "SDL.filedialog.accept", options.AcceptLabel);
            if (!string.IsNullOrEmpty(options.CancelLabel)) Sdl.SDL_SetStringProperty(props, "SDL.filedialog.cancel", options.CancelLabel);
            if (many) Sdl.SDL_SetBooleanProperty(props, "SDL.filedialog.many", true);
            var filters = options.Filters.Where(f => f is not null).ToArray();
            if (filters.Length > 0 && type != 2)
            {
                // SDL reads the filter array until the callback runs, so it lives in unmanaged memory until then.
                request.Filters = Marshal.AllocHGlobal(sizeof(Sdl.DialogFilter) * filters.Length);
                var array = (Sdl.DialogFilter*)request.Filters;
                for (int i = 0; i < filters.Length; i++)
                    array[i] = new Sdl.DialogFilter { Name = request.Utf8(filters[i].Name), Pattern = request.Utf8(string.Join(';', filters[i].Extensions)) };
                Sdl.SDL_SetPointerProperty(props, "SDL.filedialog.filters", request.Filters);
                Sdl.SDL_SetNumberProperty(props, "SDL.filedialog.nfilters", filters.Length);
            }
            var handle = GCHandle.Alloc(request);
            Sdl.SDL_ShowFileDialogWithProperties(type, &Completed, GCHandle.ToIntPtr(handle), props);
        }
        catch { request.Release(); throw; }
        return request.Completion.Task;
    }

    // SDL may call this on another thread, or from inside the event pump.
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void Completed(nint userdata, nint* files, int filter)
    {
        var handle = GCHandle.FromIntPtr(userdata);
        var request = (Request)handle.Target!;
        handle.Free();
        try
        {
            if (files == null)
            {
                var error = new InvalidOperationException("The file dialog failed: " + Sdl.Utf8(Sdl.SDL_GetError()));
                Post(request, () => request.Completion.TrySetException(error));
                return;
            }
            var list = new List<string>();
            for (int i = 0; files[i] != 0; i++) if (Sdl.Utf8(files[i]) is { Length: > 0 } path) list.Add(path);
            IReadOnlyList<string> result = list.AsReadOnly();
            Post(request, () => request.Completion.TrySetResult(result));
        }
        catch (Exception error) { request.Completion.TrySetException(error); }
    }
    private static void Post(Request request, Action complete)
    {
        // Free native memory on the UI thread too: SDL is done with it once the callback returns.
        if (request.Context is { } context) context.Post(_ => { request.Release(); complete(); }, null);
        else { complete(); }
    }
}
