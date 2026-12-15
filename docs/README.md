# Swealium documentation

Documentation for **0.10.0 / .NET 10**. This describes the implemented API in this repository, including its current limitations. Swealium is a retained-mode GUI foundation with GPU drawing and CPU raster fallback, SDL3 platform integration, explicit UI-thread ownership, and a small widget set.

## Start here

1. [Build and run your first application](getting-started.md).
2. [Understand the application and rendering lifecycle](architecture.md).
3. [Arrange a visual tree](layout.md).
4. [Handle pointer, keyboard, and text input](input.md).
5. [Draw and create custom widgets](custom-widgets.md).
6. [Browse every widget](widgets/README.md), including base APIs and customization hooks.

## Task guides

| Guide | Topics |
| --- | --- |
| [Windows and lifecycle](windows.md) | Independent windows, ownership, close cancellation, visibility, state, events, subclass hooks |
| [Drag and drop](drag-and-drop.md) | Drop targets, effects, starting in-app drags, payloads, files and text from other apps |
| [Android and iOS](mobile.md) | Mobile entry points, safe areas, touch, on-screen keyboard, Back button, app lifecycle |
| [Dialogs and system prompts](dialogs.md) | Nested modality, async results, native warnings, confirmation presets |
| [Native platform services](platform-services.md) | Screen pointer, displays, theme and accent, system fonts, device and power info, folders, file dialogs, notifications, tray icons, window icon |
| [Layout](layout.md) | Measure/arrange, box model, stack/overlay/absolute, alignment, growth, constraints, clipping |
| [Grid](grid.md) | Fixed/content/fraction tracks, cell placement, spans, implicit tracks, row/column limits |
| [Input](input.md) | Hit regions, routing, capture, focus, keyboard activation, Unicode |
| [Multiple pointers](multiple-pointers.md) | Mouse/touch/pen identity, per-contact capture/hover, pressure/tilt, native routing |
| [Accessibility boundary](accessibility.md) | Semantic snapshots, actions, notifications, owned adapter lifecycle; native providers remain separate |
| [Rendering settings](rendering.md) | Application/context anti-aliasing, GPU selection, diagnostics, software fallback |
| [Widget effects](effects.md) | Custom effect stacks, triggered ripples, layer/backdrop/progressive blur, shadows, color matrices and drawing scopes |
| [Animation](animation.md) | AnimatorContext, typed values, easing, repeat/reverse, playback controls and UI-thread lifecycle |
| [Gradients](gradients.md) | Seven geometries, stops, repeat/mirror/decal, existing Color properties |
| [Transforms and overscroll](transforms-and-overscroll.md) | Translate/scale/rotate, inverse input mapping, scroll chaining and containment |
| [Pointer consumption and outlines](pointers-and-outlines.md) | Ghost overlays, capture cleanup, uniform styled outlines, clipping and offset |
| [DrawingCanvas and large data](widgets/drawing-canvas.md) | Immediate-mode surface, 100K+ point batches and cached plot detail |
| [Popups](widgets/popup.md) | Floating layers next to an anchor: placement, flipping, light dismiss and focus |
| [Render surfaces and native rendering](render-surfaces.md) | RenderTexture, RenderSurface modes, pixel buffers from any thread, shared GPU textures, fallbacks and the C API |
| [Drawing](drawing.md) | Logical units, frame-scoped context, shapes, text, radii, DPI |
| [Images and vectors](images-and-vectors.md) | Raster formats, Bitmap, offscreen drawing, SVG/SVGZ, paths, scaling, ownership |
| [Cursors](cursors.md) | System types, inheritance/capture, window defaults, hidden and custom bitmap cursors |
| [Selection and custom editors](text-selection.md) | Repeated clicks, selectable read-only text, placeholder color, composition without TextBox inheritance |
| [Text and editing](text.md) | Shaping, bidi, HTML text markup, Text/TextBox, selection, clipboard, IME preedit/candidates |
| [Fonts and advanced drawing](fonts.md) | File/system fonts, Aldo demo, OpenType features, variable axes, metrics and reusable glyph segments |
| [Widget hub](widgets/README.md) | Every public widget, inherited contracts, examples, strokes, and scrollbars |
| [Data lists](widgets/list.md) | Typed collection templates, observable updates, owned scrolling and nested focus |
| [Scrolling](widgets/scroll-container.md) | Directions, viewport/extent, nested input, custom or hidden scrollbars |
| [Custom widgets](custom-widgets.md) | Intrinsic measurement, drawing, event overrides, custom containers |
| [Native interop](native-interop.md) | Portable routing IDs versus borrowed OS handles, window-system kinds, ownership |
| [Platform and deployment](platforms.md) | Native dependencies, target coverage, workloads, packaging, reproducibility |
| [Release and NuGet publishing](releasing.md) | Version/tag matching, GitHub release automation, trusted publishing, package validation and retries |
| [Troubleshooting](troubleshooting.md) | Missing fonts/libraries, geometry, input, unsupported window controls |
| [Maintaining documentation](maintenance.md) | Regenerate signatures and SVGs, validation, contribution expectations |

## API reference

The curated contract pages explain defaults, parameters, results, exceptions, threading, inheritance, and important edge cases. The generated reference enumerates the full declared API, including overloads and protected extension hooks.

- [Windowing and application contracts](api/windowing.md)
- [Dialogs and message-box contracts](api/dialogs.md)
- [Widgets and layout contracts](api/widgets.md)
- [Grid contracts](api/grid.md)
- [Graphics and value-type contracts](api/graphics.md)
- [Point-buffer and batch drawing contracts](api/point-buffers.md)
- [Bitmap/vector/path contracts](api/media.md)
- [Gradient contracts](api/gradients.md)
- [Text, editing, composition, and clipboard contracts](api/text.md)
- [Input contracts and enums](api/input.md)
- [Accessibility contracts](api/accessibility.md)
- [Complete public/protected signatures](api/reference.md)

Inherited widget members are documented once on Widget. WidgetCollection also inherits the standard Collection<Widget> operations. Record-generated equality, formatting, and positional deconstruction are included in the signature inventory.
