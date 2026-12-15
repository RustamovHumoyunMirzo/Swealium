# Changelog

All notable changes to Swealium are recorded here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project uses [Semantic Versioning](https://semver.org/). While the version is below 1.0, minor releases may include breaking API changes; they are listed under **Changed** or **Removed**.

## [0.10.0] - Unreleased

### Added

- `SwealiumApplication.FrameRateLimit`: an optional cap on rendered frames per second. 0, the default, follows the display.

### Changed

- The application loop renders at the refresh rate of the display showing the windows, instead of sleeping a fixed 16 ms (about 60 frames per second at best). GPU windows wait for vsync; software-rendered windows use a precise timer. With several windows, one swap per frame waits for the display, so they share its full rate. Continuously repainting applications use more CPU and GPU on fast displays: set `FrameRateLimit` to 60 for the previous rate.

### Fixed

- On Windows, menus and other light-dismiss popups closed when the pointer merely moved over a custom title bar, so a menu in the title bar closed on the way to its items. Pressing the title bar still closes them.
- `TabControl` and `DockGroup`: a tab kept its hover look after the pointer moved from the tab strip into the content.
- `DrawingContext.DrawText` with bounds of zero or negative size draws nothing instead of throwing `ArgumentOutOfRangeException`, which closed applications when a panel was resized very small.

## [0.9.0] - 2026-12-13

0.8.0 was not published; its changes are part of this release.

### Added

- **RenderSurface** widget, a low-level rendering surface with four ways to produce pixels:
  - **RenderTexture**: draw with a `DrawingContext`, or render natively into the texture's OpenGL framebuffer (optional depth-stencil buffer).
  - **SharedTexture**: show a GPU texture you own without copying, with a release callback once Swealium stops sampling it.
  - **GpuTransfer**: CPU pixel buffers uploaded to the GPU only where they changed (dirty rectangles).
  - **CpuPixels**: CPU pixel buffers shown directly.

  Presentation is configurable: stretch, alignment and filtering; device-pixel, layout-unit or fixed resolution with a render scale; on-demand, continuous or manual updates. Pixel buffers can be written from any thread with Immediate, FIFO or Mailbox present modes and EGL-style buffer age, in RGBA or BGRA with any alpha mode.
- **RenderTexture**: an offscreen render target that lives in GPU memory on accelerated windows and CPU memory otherwise, moving between them and between windows with its pixels intact, including when its window closes. `DrawingContext.DrawRenderTexture` presents it from any widget.
- **Backend-agnostic GPU descriptions**: `GraphicsBackend`, `GpuTextureDescriptor` (OpenGL, Vulkan, Metal and Direct3D 12 factories) and `NativeRenderFrame`, which describes the GL context, `GetProcAddress`, texture and framebuffer, or the CPU pixels, of each frame.
- **C API** for native code: a function table (`RenderSurface.NativeApi`) and opaque surface handles. Native code can invalidate a surface, lock and unlock pixel buffers with dirty rectangles, set shared textures, register render callbacks and query status. The header `native/include/swealium_render_surface.h` ships in the package. Stale handles are rejected instead of crashing, and the struct layouts are checked by static assertions and tests.
- Fallbacks instead of failures on software-rendered windows or mismatched backends, reported through `Status`, `StatusMessage` and `StatusChanged`.
- `--render-surface-demo` sample, smoke-tested in CI. CI also compiles the C header as C11 and C++11.
- [Render surfaces guide](docs/render-surfaces.md) and [RenderSurface](docs/widgets/render-surface.md) widget page.
- **Slider**: horizontal or vertical, optionally reversed. It supports steps, small and large changes, tick marks (beside the track or inline) with optional snapping, move-to-point or paging track presses, an opt-in mouse wheel, and a value bubble while dragging (`IsThumbToolTipEnabled = false` turns it off). The fill starts at the track's edge. Track, fill, thumb and ticks are all styleable.
  - **Range mode** (`IsRangeEnabled`): two thumbs select `RangeStart`–`RangeEnd` with an optional `MinimumRange` gap. Presses move the nearer thumb, Tab/Shift+Tab switch thumbs, and accessibility reports and accepts "start – end".
- **ComboBox**: a drop-down list for any items, with an item formatter, disabled items and placeholder text.
  - **Keyboard:** WinUI-style, with type-ahead letter search.
  - **Pointer:** hover highlight; long lists scroll with the wheel or a touch drag.
  - **Customization:** colors, sizes, shadow and placement, and a `DrawItem` override for custom item visuals.
- **ColorPicker**, built from public, reusable parts:
  - a saturation/brightness `ColorSpectrum`
  - hue and alpha `ColorChannelSlider`s (which also edit saturation, value, red, green or blue)
  - a preview that can show and restore the previous color
  - hex entry and optional swatches
- **DatePicker**: a date field with a visual calendar flyout, unlike the keyboard-driven date input type of `TextBox`.
  - Month, year and decade views, full keyboard navigation and a Today button.
  - Min/max dates and blackout dates.
  - The culture's names, date format and first day of the week.
- **TreeView**: hierarchical navigation over `TreeViewNode`s.
  - Expand and collapse with the chevron, a double-click or the arrow keys. Children can be loaded lazily through `HasUnrealizedChildren` and the `Expanding` event.
  - Single or multiple selection (Ctrl/Shift), `ItemInvoked`, type-ahead, optional guide lines, and smooth scrolling of large trees (only visible rows are drawn).
  - Node collections reject cycles and nodes that already have a parent before inserting them.
  - Every color and size is customizable, with a `DrawNode` override for custom rows.
- **DataGrid**: multi-column tabular data for any objects, with columns defined by delegates.
  - Click a header to sort (stable, three-state), drag a header edge to resize, or double-click it to fit.
  - Single or extended row selection, a keyboard-driven current cell, and Ctrl+C copying as tab-separated text.
  - In-place editing with F2 or a double-click. Enter, Tab and Escape commit or cancel. Validation goes through the column's `SetValue` and the `CellEditEnding` event, and rejected text keeps the editor open with a red border.
  - Fixed header, two-way scrolling, gridlines, alternating rows, and `DrawCell`/`DrawHeader` overrides.
- **TabControl**: tabbed pages with the strip on any side and underline, card or pill headers.
  - Optional close buttons (cancellable `TabCloseRequested`, middle click, Delete), drag reordering and a "+" button.
  - Overflow scrolling with arrow buttons and the wheel, and an animated selection indicator that can be turned off.
  - Keyboard: arrows, Home/End, Ctrl+Tab and Ctrl+Page Up/Down. Unselected pages keep their state while hidden.
  - Every size and color is customizable, with a `DrawTab` override.
- **Menus**: `MenuBar`, `MenuFlyout` (drop-down, context and sub menus) and `MenuButton` (drop-down and split).
  - Item types: commands, `ToggleMenuItem`, `RadioMenuItem` groups, submenus, `MenuSeparator` and `MenuHeader`, with icons, descriptions, disabled and hidden items.
  - Access keys like desktop menus: "&File" underlines F and Alt+F opens it. Tapping Alt or pressing F10 activates the bar, the arrows move between titles and menus, letters pick items, and Escape steps back. Underlines show while Alt is held, or always.
  - `KeyGesture` shortcuts (Ctrl+S) shown in menus and working anywhere in the window.
  - `Widget.ContextFlyout` opens on right-click, Shift+F10 or the new `Key.ContextMenu`.
  - Every color, font and size lives in the `MenuStyle` record, and tall menus scroll with the built-in scrollbar.
- **ToolTip**: set `Widget.ToolTip` to a string or a customized `ToolTip`.
  - Opens after a hover delay, quickly when moving between tooltips, on keyboard focus and on a touch long-press. Closes on leave, a press, a key, the wheel or a timeout.
  - Pointer, top, bottom, left or right placement with flipping, an optional arrow, rich widget content, a fade-in, and every color, delay and size customizable.
- **ContentDialog**: an in-window modal dialog with a dimming overlay, title, any content and primary, secondary and close buttons.
  - Blocks the window's input, traps Tab, turns off access keys and shortcuts, and restores focus. Enter and Escape invoke the default and cancel results.
  - Validation through cancellable `ButtonClick` and `Closing`, stacked dialogs, dragging by the title, and a fade-and-rise animation. `ShowAsync` returns the `DialogResult`.
- **Custom window chrome**: `Widget.WindowHitRegion` marks caption and resize areas for the operating system, borderless resizable windows get resize borders, and `HitTestOverride` decides any point.
  - `WindowDragHandle` drags its window natively or with managed moves, and `TitleBar` is a complete title bar with icon, title, child widgets and minimize, maximize and close buttons.
- **Docking support**: `SwealiumWindow.BeginMove` moves a window with the pointer and reports the window under it on every step (`Moving`, `MoveCompleted`, `TargetWindow`, `TargetPoint`), for drop zones and tear-off panels. `CancelMove`, `ScreenBounds`, `PointToScreen`/`PointFromScreen`, `ToggleMaximize`, `SwealiumApplication.WindowAt`, `WindowsInActivationOrder` and `ActiveWindow`.
- `WindowOptions.StartupLocation` (center on screen or owner); `ShowDialog` windows center over their owner by default.
- A single-line `TextBox` without a `Submitted` handler now passes Enter to its parents, so it can trigger a dialog's default button.
- **Splitter**: panes side by side or stacked, with a draggable divider between each pair.
  - Pane sizes start from a `GridLength` (fixed, content or weighted), and only weighted panes absorb a window resize. `MinSize`, `MaxSize` and locked panes limit dragging.
  - Collapsible panes snap shut when dragged small and remember their size. `Collapse`, `Expand`, `ResetSizes`, and `GetSizes`/`SetSizes` to save a layout.
  - Live or deferred (preview line) resizing, a wide grab area, Escape to cancel, and double-click to reset or collapse.
  - Dividers are Tab stops: the arrow keys move them, Home and End go to the limits, and Enter collapses. Colors, grip and a `DrawDivider` override are customizable.
- **Docking**: `DockLayout`, `DockPanel`, `DockGroup` and `DockSplit` compose an IDE-style workspace from separate, replaceable widgets.
  - Drag a tab out of its strip to dock it: edge guides, a five-way compass on the group under the pointer, zones, tab-strip insertion, a live preview and a drag ghost. Escape cancels.
  - Floating windows: tear a tab out of the window, double-click it, or use its tab menu. Dragging a floating window's title bar shows the guides in the window underneath and docks it there.
  - Close and re-show panels where they were (beside the old neighbor, with the old size, even when their group went away), Ctrl+F4 and middle-click to close, track the active panel, and save and restore the whole arrangement (sizes, tabs, floating windows, closed panels) as JSON.
  - Tab context menu (Float, Split, Maximize, Full Screen, Close Others, Close All), every color and size customizable, and overridable factories and drawing.
  - **Maximize and full screen**: any group can fill the layout, the window (hiding the menus and bars around the layout) or the whole screen, then go back to its exact place and size. You can trigger it with Ctrl+Shift+F12 (`MaximizeGesture`), Shift+Alt+Enter (`FullScreenGesture`), Escape to restore, a maximize button at the end of each tab strip, the tab menu, a double-click (`DockGroup.TabDoubleClickAction`) or code (`Maximize`, `ToggleMaximize`, `RestoreMaximized`). Use `DockMaximizeMode` to choose the mode and `MaximizedChanged` to follow it. `CanMaximize` turns it off for a layout or a panel. Saved layouts remember the maximized panel.
- **ProgressView**: progress as a `Bar` or a `Ring`.
  - Determinate values animate smoothly. Indeterminate mode loops a sweeping bar or a turning arc.
  - Buffer value, stepped segments, label, description and value text, and paused, error and success states.
  - Vertical and reversed bars, counterclockwise rings, rounded caps, and gradient colors.
- **Accordion**: collapsible sections in multiple, single or single-always-open modes, bordered, separated or flush, with animated height, a rotating chevron, icons and descriptions, and keyboard navigation.
- `Popup.AnchorRect` places a popup next to a rectangle (such as the pointer) instead of the anchor's bounds.
- **One scrollbar everywhere**: ComboBox lists, TreeView and DataGrid use the built-in `ScrollContainer` scrollbar, with the same `ScrollBarStyle`, visibility and overlay options, `DrawScrollBar` override, thumb dragging and track paging.
- **Popup**: a floating layer next to an anchor widget, drawn above the window and hit-tested first.
  - Placement flips to the side with more room, and the popup stays inside the window.
  - Light dismiss on an outside press, Escape or focus loss. A press on the anchor only closes it.
  - Open popups appear in the accessibility tree. `InputManager.OpenPopups` and `CloseAllPopups()` manage them.
  - **Modality** (`Popup.Modality`, `MenuFlyout.Modality`), named after Qt's window modality. `PopupModality.WindowModal` blocks the rest of the window: its content, and its native title bar, window buttons, resize borders, system menu and close requests. `ApplicationModal` blocks every window of the app. Blocked interactions are swallowed and close a light-dismiss popup.
    - On Windows the native controls are blocked at the OS message level.
    - On every platform, custom title bars and close requests are blocked.
  - Moving, minimizing, maximizing or full-screening the window, or pressing its title bar, closes light-dismiss popups (`PopupCloseReason.WindowInteraction`), as native menus do.
- **Native platform services** (`Swealium.Platform`; [guide](docs/platform-services.md)):
  - `SystemInput`: the mouse position and buttons on screen, even outside every window, plus `MovePointer`, modifiers, Caps/Num Lock and the double-click time.
  - `Display`: every monitor's bounds, work area, content scale, refresh rate, pixel size and orientation. Use `FromPoint`, `FromWindow`, `SwealiumWindow.Display` and the `DisplaysChanged` event.
  - `SystemAppearance`: light or dark theme, accent color, high contrast, reduced motion (animations off), the caret blink rate, and a `Changed` event.
  - `SystemFonts`: installed families, the OS UI font (family, size, weight), a monospace family, and `DefaultTextStyle`.
  - `SystemInfo`: platform, OS, architecture, device kind, processor count, memory, battery and power state, preferred languages (with `LocaleChanged`), user folders, the app and app-data directories, and `OpenUrl`.
  - Native file dialogs: `FileDialog.OpenFileAsync`, `OpenFilesAsync`, `SaveFileAsync` and `OpenFolderAsync`, with filters, title, labels and an owner window.
  - `SystemNotifications.Show`: desktop notifications on Windows, macOS and Linux.
  - `TrayIcon`: a notification-area or menu-bar icon with a tooltip, click event and native menu (check boxes, submenus, separators).
  - `SwealiumWindow.SetIcon` and `SwealiumApplication.IsRunning`.
  - The `--system-demo` sample, smoke-tested in CI.
- **Colors**: `HsvColor`, `Color.FromHsv`, `Color.ToHsv`, `Color.ToHex` and `Color.TryParseHex`/`ParseHex` (#RGB, #RGBA, #RRGGBB, #RRGGBBAA).
- **Accessibility**: `Slider`, `ComboBox`, `List`, `ListItem`, `Tree`, `Table`, `TabList`, `MenuBar`, `Menu`, `MenuItem`, `ProgressBar` and `Separator` roles, and `Expandable`, `Expanded` and `Selected` states. Sliders, combo boxes and date pickers expose their values and accept `SetValue`.
- `--picker-demo`, `--data-demo`, `--tab-demo`, `--menu-demo`, `--window-demo` and `--splitter-demo` samples, smoke-tested in CI.

### Changed

- Text editing: Ctrl+Backspace and Ctrl+Delete delete a word, and undo groups consecutive typing per word and runs of Backspace or Delete instead of undoing one character at a time.

### Fixed

- Maximizing, minimizing, restoring, raising, flashing, centering or moving a window no longer throws when the window manager refuses or does not support the request (as on Wayland and headless sessions). Double-clicking a `TitleBar` there no longer crashes.
- A vertical mouse wheel over a single-line `TextBox` whose text overflows now scrolls the page instead of scrolling the field sideways and swallowing the wheel.

## [0.5.0] - 2026-12-10

### Added

- **ToggleSwitch** widget: an animated on/off switch with a draggable thumb, Space/Enter activation, optional "On"/"Off" state text and caption on either side. Track and thumb sizes, shapes and every color are customizable; the animation's duration and easing can be changed, or it can be turned off with `IsAnimated = false`. It reports the new `AccessibilityRole.Switch`.
- **CheckBox** widget with two- or three-state behavior (indeterminate "select all" pattern) and **RadioButton** widget with parent or named groups, arrow-key navigation and a single Tab stop per group. New accessibility roles `CheckBox` and `RadioButton` and states `Checked` and `Mixed`.
- **TextBox input types** through `InputType`: `TextString`, `EmailString`, `PasswordString`, `Number`, `NumberSigned`, `NumberDecimal`, `NumberPassword`, `Phone`, `Date`, `Time`, `DateTime` and `TextUri`. They select the matching on-screen keyboard on Android and iOS, filter typed and pasted characters, and mask passwords. Password fields also disable copy and cut, and hide their value from accessibility snapshots (new `AccessibilityState.Protected`). `IsPasswordRevealed` and `PasswordChar` control masking.
- **On-screen keyboard (IME) options** on TextBox: `Capitalization`, `AutoCorrect`, `ShowSuggestions` and `MaxLength`, sent to the platform keyboard when a field gains focus and re-sent when they change.
- **Number spinner** (`TextBox.NumericUpDown`) for `Number`, `NumberSigned` and `NumberDecimal` fields:
  - Spin buttons that repeat while held; Up/Down and PageUp/PageDown also step.
  - `Minimum`, `Maximum`, `Increment`, `LargeIncrement`, `DecimalPlaces` and wrapping.
  - Clamping on Enter or focus loss.
  - Stacked or side-by-side button layouts, with full color customization.
  - Can be turned off with `IsEnabled = false`.

  `TextBox.Value`, `StepUp()` and `StepDown()` work with the number directly.
- **Caret and selection styling**:
  - Caret: `CaretColor`, `CaretWidth`, `CaretStyle` (bar, block, underline), `CaretBlinkInterval` (zero for a steady caret) and `IsCaretVisible`.
  - Selection: `SelectedTextColor` and `InactiveSelectionColor`.
- **Drag and drop**:
  - Widgets opt in with `AllowDrop` and receive Enter/Over/Leave/Drop through `DragInput`.
  - In-app drags start with `Widget.TryBeginDrag` or `InputManager.BeginDrag`, carry any .NET object and negotiate Copy/Move/Link effects, with matching cursors. Escape cancels.
  - Files and text dragged from other applications arrive through the same events.
- **Android and iOS support (preview)**:
  - `SwealiumApplication.Run` hosts inside an `SDLActivity` on Android and through `SDL_RunApp` on iOS.
  - Lifecycle events (`LifecycleChanged`, `IsInBackground`); rendering pauses in the background.
  - Safe-area insets (`SafeArea`, `SafeAreaInsets`, `SafeAreaChanged`), on-screen keyboard state, orientation locking (`WindowOptions.Orientations`), and the Android Back button as `Key.Back` with `OnBackRequested`.
  - Android and iOS sample apps, built in CI.
- Samples: `--toggle-demo`, `--input-demo` and `--mobile-demo`, each smoke-tested in CI.
- Guides for [drag and drop](docs/drag-and-drop.md), [Android and iOS](docs/mobile.md) and the [ToggleSwitch](docs/widgets/toggle-switch.md), [CheckBox](docs/widgets/check-box.md) and [RadioButton](docs/widgets/radio-button.md) widgets; the [TextBox](docs/widgets/text-box.md) page covers input types, keyboards, the spinner and caret styling.
- README platform and graphics-backend support tables.

### Changed

- Layout, alignment and other enum-typed setters now reject undefined values with `ArgumentOutOfRangeException`.
- Button press handling is shared with the new toggle widgets, so the pressed appearance behaves the same across all of them.
- Continuous integration:
  - macOS runs on `macos-15-intel`, because the `macos-latest` pool could wait indefinitely.
  - Actions run on Node 24.
  - Superseded runs are cancelled.
  - Android and iOS sample apps are built and their native libraries checked.
  - The iOS job picks the .NET iOS workload that matches an installed Xcode.
  - Test failures appear as run annotations.
- The README was rewritten with a feature tour and platform status.

### Fixed

- Tab focus navigation no longer gets stuck on disabled or otherwise non-interactable widgets.
- Numbers rounded to a fixed number of decimals now round the way they are written (1.005 → 1.01).

## [0.1.0] - 2026-11-16

First public release on NuGet.

### Added

- Retained-mode widget tree on SDL3 and SkiaSharp for .NET 10, with GPU (OpenGL) rendering and automatic CPU fallback, multiple and owned windows, modal dialogs, native message boxes and native handle interop.
- Layout: vertical, horizontal, overlay and absolute containers, `Grid` with fixed, content and fractional tracks and spans, `WrapContainer`, weights, min/max constraints, margins, padding and rounded corners.
- Widgets: `Button`, `Text` (shaped, bidirectional, HTML subset, selectable), `TextBox` (editing, undo, clipboard, IME composition and candidates), `List`, `ScrollContainer` with styled scrollbars and overscroll policies, `Image`, `VectorGraphics` (SVG) and the immediate-mode `DrawingCanvas`.
- Input: separate mouse, touch and pen pointers with capture and hover, keyboard focus and Tab navigation, routed and bubbling events, system and custom cursors.
- Drawing: gradients anywhere a color is accepted, styled strokes, transforms, outlines, opacity, drop shadows, backdrop and layer blur, ripples and extensible widget effects.
- Text: font loading with OpenType features and variable axes, fallback, and shared selection across text widgets.
- `AnimatorContext` animations with easing, and an accessibility snapshot and action layer for platform bridges.
- NuGet package with symbols and Source Link, published through NuGet Trusted Publishing.

### Fixed

- Native font-data ownership and cross-platform loading of font collection faces.

[0.10.0]: https://github.com/RustamovHumoyunMirzo/Swealium/compare/v0.9.0...v0.10.0
[0.9.0]: https://github.com/RustamovHumoyunMirzo/Swealium/compare/v0.5.0...v0.9.0
[0.5.0]: https://github.com/RustamovHumoyunMirzo/Swealium/compare/v0.1.0...v0.5.0
[0.1.0]: https://github.com/RustamovHumoyunMirzo/Swealium/releases/tag/v0.1.0
