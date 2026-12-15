# Swealium

[![Build and smoke test](https://github.com/RustamovHumoyunMirzo/Swealium/actions/workflows/build.yml/badge.svg)](https://github.com/RustamovHumoyunMirzo/Swealium/actions/workflows/build.yml)
[![NuGet version](https://img.shields.io/nuget/v/Swealium.svg)](https://www.nuget.org/packages/Swealium)
[![License: Apache-2.0](https://img.shields.io/badge/license-Apache--2.0-blue.svg)](LICENSE)

**Swealium is a retained-mode desktop GUI framework for .NET 10.** You build a tree of widgets, and Swealium handles layout, input, focus, text, and drawing for you — on the GPU through SkiaSharp, with an automatic CPU fallback, and on top of SDL3 for windows and native input.

It is written for developers who want a small, readable UI layer they can actually understand end to end: no XAML, no designer, no hidden runtime. Your UI is plain C# objects, and every public behavior is documented and covered by tests.

```csharp
using Swealium;
using Swealium.UI;

SwealiumApplication.Run(new WindowOptions { Title = "Hello" }, window =>
{
    var root = new Container { Padding = new(24), Gap = 12 };
    var button = new Button { Text = "Click me" };
    button.Click += () => button.Text = "Hello, Swealium!";
    root.Children.Add(button);
    window.Content = root;
});
```

## Getting started

```sh
dotnet add package Swealium
```

On Windows and macOS there is nothing else to install: the managed dependencies and the native SDL3, Skia, and HarfBuzz binaries are restored with the package. Linux needs a graphical session and fontconfig; the [getting-started guide](docs/getting-started.md) walks through it and builds a first real window step by step.

## What you get

**Layout that stays out of your way.** Vertical, horizontal, overlay, and absolute stacks; a [Grid](docs/grid.md) with fixed, content, and fractional tracks; wrapping flow; weights, min/max constraints, margins, padding, and rounded corners that also shape hit testing. See [layout](docs/layout.md).

**A focused set of widgets.** [Button](docs/widgets/button.md), [CheckBox](docs/widgets/check-box.md), [RadioButton](docs/widgets/radio-button.md), [ToggleSwitch](docs/widgets/toggle-switch.md), [Slider](docs/widgets/slider.md) (single value or a two-thumb range), [ComboBox](docs/widgets/combo-box.md), [DatePicker](docs/widgets/date-picker.md) and [ColorPicker](docs/widgets/color-picker.md) (with drop-downs and flyouts on a shared [Popup](docs/widgets/popup.md) layer), [Text](docs/widgets/text.md), [TextBox](docs/widgets/text-box.md) (with input types, password masking, mobile keyboard options and a number spinner), [List](docs/widgets/list.md), [TreeView](docs/widgets/tree-view.md), [TabControl](docs/widgets/tab-control.md), [Accordion](docs/widgets/accordion.md), a resizable [Splitter](docs/widgets/splitter.md), a docking workspace ([DockLayout](docs/widgets/dock-layout.md), [DockPanel](docs/widgets/dock-panel.md), [DockGroup](docs/widgets/dock-group.md), [DockSplit](docs/widgets/dock-split.md)) with drop guides and floating windows, [ProgressView](docs/widgets/progress-view.md) bars and rings, a [MenuBar](docs/widgets/menu-bar.md) with Alt+letter access keys and shortcuts, context and drop-down [menus](docs/widgets/menu-flyout.md) and [menu buttons](docs/widgets/menu-button.md), [ToolTip](docs/widgets/tool-tip.md), an in-window [ContentDialog](docs/widgets/content-dialog.md), a custom [TitleBar](docs/widgets/title-bar.md) and [window drag handles](docs/widgets/window-drag-handle.md) for docking layouts, a [DataGrid](docs/widgets/data-grid.md) with sorting, column resizing and cell editing, [ScrollContainer](docs/widgets/scroll-container.md), [Image](docs/widgets/image.md), [VectorGraphics](docs/widgets/vector-graphics.md), an immediate-mode [DrawingCanvas](docs/widgets/drawing-canvas.md) that renders 100K+ points per frame, and a low-level [RenderSurface](docs/widgets/render-surface.md) for render textures, native GPU rendering, shared GPU textures and pixel buffers pushed from any thread, with a C API. Every one is a normal class you can subclass, restyle, or replace — the [widget hub](docs/widgets/README.md) covers them all.

**Real text.** Shaping, bidirectional text, font fallback, a small HTML subset for styled runs, selectable labels, and a full editor with undo, clipboard, and IME composition. Load your own fonts and use OpenType features and variable axes. See [text](docs/text.md) and [fonts](docs/fonts.md).

**Input done properly.** Mouse, touch, and pen as separate pointers with their own capture and hover, keyboard focus with Tab navigation, routed and bubbling events, and custom or system cursors. Drag and drop works within your app with any .NET object, and accepts files and text dragged in from other applications. See [input](docs/input.md), [multiple pointers](docs/multiple-pointers.md), and [drag and drop](docs/drag-and-drop.md).

**Polish when you want it.** [Gradients](docs/gradients.md) anywhere a color is accepted, blur and glass [effects](docs/effects.md), drop shadows, ripples, transforms, outlines, and a UI-thread [animation](docs/animation.md) clock with easing.

**Phones and tablets too.** The same widget tree runs on Android and iOS, with touch, safe-area insets, the on-screen keyboard, the Android Back button, and app lifecycle events. Ready-made sample apps show the entry points; see [mobile](docs/mobile.md).

**Desktop plumbing.** Multiple and owned windows, modal dialogs with async results, native message boxes, borrowed native handles for interop, and an [accessibility](docs/accessibility.md) snapshot/action layer ready for a platform bridge.

## See it running

The sample app contains a demo for each area. Clone the repository and run any of them:

```sh
dotnet run --project samples/Swealium.Sample                      # layout, windows, and dialogs
dotnet run --project samples/Swealium.Sample -- --toggle-demo     # check boxes and radio buttons
dotnet run --project samples/Swealium.Sample -- --input-demo      # switches, input types, number spinners
dotnet run --project samples/Swealium.Sample -- --picker-demo     # sliders, combo boxes, date and color pickers
dotnet run --project samples/Swealium.Sample -- --data-demo       # tree view, data grid and a range slider
dotnet run --project samples/Swealium.Sample -- --tab-demo        # tab controls in every style and placement
dotnet run --project samples/Swealium.Sample -- --menu-demo       # menu bar with Alt access keys, context menus, accordions
dotnet run --project samples/Swealium.Sample -- --window-demo     # custom title bar, dialogs, tooltips, tear-off docking
dotnet run --project samples/Swealium.Sample -- --splitter-demo   # resizable, collapsible panes; progress bars and rings
dotnet run --project samples/Swealium.Sample -- --dock-demo      # docking workspace with floating windows
dotnet run --project samples/Swealium.Sample -- --system-demo    # displays, theme, fonts, screen pointer, file dialogs, tray, notifications
dotnet run --project samples/Swealium.Sample -- --render-surface-demo  # render textures, native GL, pixel buffers, shared textures
dotnet run --project samples/Swealium.Sample -- --mobile-demo     # the Android/iOS demo: drag and drop, safe areas
dotnet run --project samples/Swealium.Sample -- --text-demo       # shaping and editing
```

Other flags: `--scroll-demo`, `--media-demo`, `--gradient-demo`, `--selection-demo`, `--list-demo`, `--transform-demo`, `--outline-demo`, `--canvas-demo`, `--effects-demo`, `--animation-demo`, `--ripple-demo`, and `--font-demo`.

## Documentation

The [documentation index](docs/README.md) is the place to start. It is organised as task guides (how do I lay out a form, handle a drag, load a font?) backed by contract pages that state defaults, edge cases, and exceptions precisely. The [complete API reference](docs/api/reference.md) is generated from the compiled assembly, and CI fails if it drifts. Release notes for every version are in the [changelog](CHANGELOG.md).

## Platform status

Swealium 0.10.0 targets .NET 10 on Windows, Linux, and macOS, with Android and iOS in preview. Every push runs the full headless test suite, every demo, and a package-consumer smoke test on Windows, Linux, and macOS (Intel), and builds the Android and iOS sample apps; Windows x64 has also been verified with real, visible windows.

✅ supported and exercised in CI · ⚠️ available but preview or not yet exercised · ❌ not supported

| Platform | Status | Architectures / ABIs | Minimum version | Notes |
| --- | :---: | --- | --- | --- |
| Windows | ✅ | x64 ✅ · x86 ⚠️ · ARM64 ⚠️ | Windows 10 | x64 is tested in CI and with real windows; x86 and ARM64 native binaries ship but are not run in CI |
| Linux (glibc) | ✅ | x64 ✅ · ARM64 ⚠️ · ARM32 ⚠️ · x86 ⚠️ | Distributions supported by .NET 10 | X11 and Wayland through SDL; needs a graphical session and fontconfig. CI runs headless on Ubuntu x64 |
| Linux (musl / Alpine) | ❌ | — | — | The SDL3 binding ships no musl binaries |
| macOS | ✅ | x64 ✅ · Apple silicon ⚠️ | Versions supported by .NET 10 | CI runs on Intel (`macos-15-intel`); the arm64 binaries ship but are not run in CI |
| Android | ⚠️ | arm64-v8a ✅ · x86_64 ✅ · armeabi-v7a ⚠️ · x86 ⚠️ | Android 7.0 (API 24) | Preview. CI builds the sample APK and checks its native libraries; not yet run on a device or emulator |
| iOS / iPadOS | ⚠️ | Device arm64 ⚠️ · Simulator x64 ✅ · Simulator arm64 ⚠️ | iOS 15 | Preview. CI builds the simulator app with Xcode 26; device builds need your own signing |
| Mac Catalyst, tvOS, visionOS | ❌ | — | — | No native binaries for these targets yet |
| WebAssembly / browser | ❌ | — | — | No browser host |
| NativeAOT and trimming | ❌ | — | — | Not supported release configurations yet |

| Graphics backend | Status | Platforms | Notes |
| --- | :---: | --- | --- |
| OpenGL 3.3 core (Skia GPU) | ✅ | Windows, Linux | Default when `HardwareAcceleration` is on; falls back to CPU automatically if a context cannot be created |
| OpenGL 3.2 core (Skia GPU) | ✅ | macOS | Works, but Apple has deprecated OpenGL |
| OpenGL ES 3.0 (Skia GPU) | ⚠️ | Android, iOS | Preview; rendering pauses while the app is in the background |
| CPU raster (Skia) | ✅ | All platforms | Used when acceleration is off or unavailable, and by the headless test mode |
| Direct3D, Metal, Vulkan | ❌ | — | Not implemented; GPU rendering goes through OpenGL only |

The [platform guide](docs/platforms.md) lists dependencies, deployment notes, and the honest limits of what has been verified; [mobile](docs/mobile.md) covers Android and iOS setup, and [rendering](docs/rendering.md) the GPU and fallback paths.

Version 0.10.0 renders at the display's refresh rate instead of about 60 frames per second, with an optional `SwealiumApplication.FrameRateLimit`.

Version 0.9.0 added Slider (with a two-thumb range mode), ComboBox, DatePicker and ColorPicker on a new popup layer, TreeView, DataGrid, TabControl, Accordion, Splitter, ProgressView and a docking system, a MenuBar with access keys plus context menus and menu buttons, ToolTip, ContentDialog, custom window chrome with TitleBar and managed window moves for docking, RenderSurface and RenderTexture for low-level rendering with a C API for native code, modal popups that block the window's native controls, maximizable, full-screen dock panels, and native platform services: the screen pointer, displays, system theme and fonts, file dialogs, notifications and tray icons. Version 0.5.0 added CheckBox, RadioButton and ToggleSwitch, TextBox input types with mobile keyboards and a number spinner, customizable carets and selection, drag and drop, and Android and iOS support (preview). The [changelog](CHANGELOG.md) lists every change.

## Building from source

You need the .NET 10 SDK and Python 3 (for the documentation checks).

```sh
dotnet build -c Release
dotnet run --project tests/Swealium.Tests -c Release     # rendering, input, and layout tests (headless)
dotnet run --project tools/Swealium.Docs -c Release      # regenerate docs/api/reference.md
python tools/check_docs.py                               # verify links, anchors, and diagrams
```

## Contributing

Issues and pull requests are welcome. If you change public API, regenerate the API reference and update the matching guide — [maintaining documentation](docs/maintenance.md) explains how, and [releasing](docs/releasing.md) covers versioning and NuGet publishing. New widgets need their own page under `docs/widgets/`; the docs tool refuses to run otherwise.

## License

Swealium is released under the [Apache License 2.0](LICENSE). Third-party dependencies keep their own licenses, listed in the [platform guide](docs/platforms.md#dependencies).
