using System.Reflection;
using System.Runtime.InteropServices;
using SkiaSharp;
using Swealium;
using Swealium.Graphics;
using Swealium.Input;
using Swealium.Native;
using Swealium.UI;

if(args.Contains("--canvas-benchmark")){Swealium.Tests.DrawingCanvasTests.Benchmark();return 0;}
if(args.Contains("--canvas-benchmark-gpu")){Swealium.Tests.DrawingCanvasTests.BenchmarkGpu();return 0;}
if (args.Contains("--gpu-rendering"))
{
    Swealium.Tests.RenderingOptionsTests.NativeGpu();
    Console.WriteLine("Native GPU rendering checks passed.");
    return 0;
}

if (args.Contains("--native-window-controls"))
{
    WindowControlTests.RequireNativeHandle = true;
    WindowControlTests.Controls();
    Console.WriteLine("Native window control checks passed.");
    return 0;
}
if (HeadlessTestEnvironment.RelaunchIfNeeded(args) is { } childExitCode)
    return childExitCode;
(int Passed, int Failed) result = (0, 0);
Run("headless drivers are visible to native SDL", HeadlessTestEnvironment.VerifyNativeDrivers);
Run("tree ownership, cycles, and replacement", Tree);
Run("hit testing, bubbling, capture, click, and cancellation", Pointer);
Run("focus navigation, keyboard activation, and Unicode text", Keyboard);
Run("native SDL mouse, wheel, key, and UTF-8 decoding", NativeInput);
Run("retained rendering: offsets, clipping, z order, and context lifetime", Rendering);
Run("public API contains no backend types", PublicApi);
Run("font loading, Aldo bytes, metadata, metrics, coverage and system matching",Swealium.Tests.FontTests.LoadingAndMetrics);
Run("OpenType feature ranges, clusters, direction, spacing and variable axes",Swealium.Tests.FontTests.ShapingAndVariations);
Run("font drawing, gradient glyph blobs, resource leases and text widgets",Swealium.Tests.FontTests.DrawingAndLifetime);
Run("native font-data ownership under repeated shaping, disposal and forced GC",Swealium.Tests.FontTests.NativeLifetime);
Run("ripple origin, expansion, fading, rounded clipping, gradients and group opacity",Swealium.Tests.RippleTests.Pixels);
Run("ripple overlap limits, manual triggers, lifecycle and application clock",Swealium.Tests.RippleTests.Lifecycle);
Run("animation timing, delay, repeat boundaries and reverse endpoints",Swealium.Tests.AnimationTests.Timeline);
Run("animation playback controls, cancellation and instant completion",Swealium.Tests.AnimationTests.Controls);
Run("typed animation values, easing, Bezier, steps and overshoot",Swealium.Tests.AnimationTests.ValuesAndEasing);
Run("animation callback reentrancy, validation, failure and disposal",Swealium.Tests.AnimationTests.ReentrancyAndFailure);
Run("application frame animation, async UI continuation and shutdown cleanup",Swealium.Tests.AnimationTests.ApplicationClock);
Run("widget effect lifecycle, stack order, validation and failure cleanup", Swealium.Tests.EffectTests.Lifecycle);
Run("layer blur, directional blur, alpha shadows and subtree color filters", Swealium.Tests.EffectTests.LayersAndShadows);
Run("rounded backdrop blur, background transparency and isolated opacity", Swealium.Tests.EffectTests.Backdrops);
Run("progressive blur ramps, backdrop gradients, public scopes and recordings", Swealium.Tests.EffectTests.Progressive);
Run("native window, rendering, event filtering, and exception cleanup", Window);
Run("layout spacing, auto size, and invalidation", LayoutTests.Spacing);
Run("content-sized control rows preserve full button height at fractional DPI", LayoutTests.ContentControlRows);
Run("layout alignment and positioning modes", LayoutTests.AlignmentAndModes);
Run("layout growth, constraints, and overflow", LayoutTests.GrowthAndConstraints);
Run("rounded corner hover, clicks, and parent clipping", LayoutTests.RoundedInput);
Run("z-index and asymmetric corner pixels", LayoutTests.PixelsAndZOrder);
Run("multiple windows: routing, independent lifetime, and owned cleanup", WindowTests.MultipleWindows);
Run("nested modal dialogs and focus restoration", WindowTests.Modality);
Run("async dialog completion resumes on UI thread", WindowTests.AsyncDialog);
Run("cancelable close and forced owner shutdown", WindowTests.Closing);
Run("native message-box ABI, presets, Unicode, and results", WindowTests.MessageBoxes);
Run("window controls, live getters, options, and validation", WindowControlTests.Controls);
Run("window event payloads, focus cleanup, and subclass hooks", WindowControlTests.Events);
Run("native window handle mapping for all supported systems", InteropTests.HandleMapping);
Run("explicit content/fill sizing and stack semantics", GridTests.Sizing);
Run("grid fixed/content/fraction tracks and padding/gaps", GridTests.Tracks);
Run("grid spanning and implicit tracks", GridTests.Spans);
Run("grid constrained fractions and extreme weights", GridTests.Constraints);
Run("grid dependent measurement, nesting, and invalidation", GridTests.Measurement);
Run("grid collection ownership and invalid arguments", GridTests.OwnershipAndValidation);
Run("grid cell rendering, hit testing, z order, and resize", GridTests.RenderingAndResize);
Run("wrap boundaries, orientation, gaps, and weighted allocation", TextTests.Flow);
Run("shaping, bidi, wrapping, fallback, HTML, and UTF-16 indices", TextTests.Shaping);
Run("grapheme editing, selection, undo, read-only, and IME commit", TextTests.Editing);
Run("native IME decoding, candidate ownership, clipboard, and rendering", TextTests.NativeIme);
Run("shaped text, preedit, and candidate raster rendering", TextTests.Rendering);
Run("Shift Home/End selection across lines and wrapped caret affinity", Swealium.Tests.ScrollStrokeTests.SelectionEdges);
Run("scroll extent, viewport, directions, gutters, clamping, and focus reveal", Swealium.Tests.ScrollStrokeTests.ScrollLayout);
Run("scroll wheel, nested bubbling, thumb capture, track paging, and keyboard", Swealium.Tests.ScrollStrokeTests.ScrollInput);
Run("scroll clipping, custom bars, and per-side rounded stroke pixels", Swealium.Tests.ScrollStrokeTests.Pixels);
Run("native held Shift, keypad Home/End, logical line edges, and selection pixels",Swealium.Tests.EditingStrokeRegressionTests.NativeSelection);
Run("native and nested Shift-wheel horizontal routing",Swealium.Tests.EditingStrokeRegressionTests.ShiftWheel);
Run("public focus strokes and explicit local stroke precedence",Swealium.Tests.EditingStrokeRegressionTests.FocusStrokes);
Run("solid/dashed/dotted/double/hidden stroke styles and blended corners",Swealium.Tests.EditingStrokeRegressionTests.StrokeStyles);
Run("raster format fixtures, encoders, streams, alpha, and decode limits",Swealium.Tests.MediaTests.BitmapFormats);
Run("bitmap drawing, source crops, opacity, pixel ownership, and context lifetime",Swealium.Tests.MediaTests.BitmapDrawing);
Run("SVG/SVGZ, recorded vectors, paths, resource policy, and rasterization",Swealium.Tests.MediaTests.VectorRendering);
Run("image/vector widget layout, aspect ratio, clipping, and input",Swealium.Tests.MediaTests.DisplayWidgets);
Run("system/custom cursors, inheritance, capture, snapshots, and disposal",Swealium.Tests.MediaTests.CursorRouting);
Run("native cursor caches, windows, headless fallback, and repeated session cleanup",Swealium.Tests.MediaTests.NativeCursors);
Run("anti-aliasing defaults, context overrides, text, and lifetime",Swealium.Tests.RenderingOptionsTests.AntiAliasing);
Run("software selection, GPU fallback, resize, and settings lifecycle",Swealium.Tests.RenderingOptionsTests.SoftwareAndFallback);
Run("subtree opacity, overlapping children, strokes, and image compatibility",Swealium.Tests.InteractionBoundaryTests.Opacity);
Run("base64/data URIs and bitmap resize/crop/rotate/flip/clear operations",Swealium.Tests.InteractionBoundaryTests.BitmapOperations);
Run("independent pointer capture, primary focus, aggregate hover, and cancellation",Swealium.Tests.InteractionBoundaryTests.MultiplePointers);
Run("SDL touch routing, normalized positions, pen metadata, and emulation filtering",Swealium.Tests.InteractionBoundaryTests.NativePointers);
Run("simultaneous scrollbar drags and single-owner text selection",Swealium.Tests.InteractionBoundaryTests.MultipleControlDrags);
Run("semantic tree, clipping, stable IDs, redaction, and accessibility actions",Swealium.Tests.InteractionBoundaryTests.AccessibilityTree);
Run("check box states, pointer/Space toggling, three-state cycling and validation",Swealium.Tests.ToggleTests.CheckBoxBehavior);
Run("radio groups, named scopes, arrow navigation and single Tab stop",Swealium.Tests.ToggleTests.RadioBehavior);
Run("check box and radio indicator pixels",Swealium.Tests.ToggleTests.Pixels);
Run("text box caret shape, blink, color and selection options",Swealium.Tests.TextInputTests.CaretAndSelection);
Run("text box caret and selection pixels",Swealium.Tests.TextInputTests.CaretPixels);
Run("input types filter typing, masking passwords and limiting length",Swealium.Tests.TextInputTests.InputTypes);
Run("input types and IME options map to native keyboard requests",Swealium.Tests.TextInputTests.NativeKeyboardRequests);
Run("numeric up-down buttons, keys, repeat, range, wrapping and commit",Swealium.Tests.TextInputTests.NumericUpDownBehavior);
Run("toggle switch toggling, animation, dragging and layout",Swealium.Tests.TextInputTests.ToggleSwitchBehavior);
Run("toggle switch pixels",Swealium.Tests.TextInputTests.ToggleSwitchPixels);
Run("switch and password accessibility",Swealium.Tests.TextInputTests.Accessibility);
Run("render texture basics",Swealium.Tests.RenderSurfaceTests.RenderTextureBasics);
Run("render surface texture mode and presentation",Swealium.Tests.RenderSurfaceTests.RenderTextureModeAndPresentation);
Run("render surface pixel buffers",Swealium.Tests.RenderSurfaceTests.PixelBufferModes);
Run("pixel swap chain present modes",Swealium.Tests.RenderSurfaceTests.SwapChainSemantics);
Run("render surface shared textures",Swealium.Tests.RenderSurfaceTests.SharedTextureFallback);
Run("render surface C API",Swealium.Tests.RenderSurfaceTests.NativeApi);
Run("render surface in a window",Swealium.Tests.RenderSurfaceTests.WindowIntegration);
Run("popups: placement, flipping, light dismiss, focus and rendering",Swealium.Tests.PickerTests.PopupBehavior);
Run("slider values, snapping, keyboard, dragging, ticks and value bubble",Swealium.Tests.PickerTests.SliderBehavior);
Run("combo box selection, drop-down list, keyboard, type-ahead and scrolling",Swealium.Tests.PickerTests.ComboBoxBehavior);
Run("color HSV and hex conversions",Swealium.Tests.PickerTests.ColorConversions);
Run("color picker spectrum, channels, hex entry and swatches",Swealium.Tests.PickerTests.ColorPickerBehavior);
Run("date picker calendar, navigation, views, limits and culture",Swealium.Tests.PickerTests.DatePickerBehavior);
Run("slider, combo box, date and color picker accessibility",Swealium.Tests.PickerTests.Accessibility);
Run("range slider: two thumbs, gap, keyboard, fill and accessibility",Swealium.Tests.DataViewTests.SliderRange);
Run("tree view expansion, lazy loading, selection, keyboard and scrolling",Swealium.Tests.DataViewTests.TreeViewBehavior);
Run("data grid sorting, resizing, selection, editing and scrolling",Swealium.Tests.DataViewTests.DataGridBehavior);
Run("range slider, tree view and data grid accessibility",Swealium.Tests.DataViewTests.Accessibility);
Run("tab control selection, content, keyboard, closing, adding, overflow, reordering and placement",Swealium.Tests.TabTests.TabControlBehavior);
Run("tab control indicator, animation, pill and card rendering",Swealium.Tests.TabTests.TabControlRendering);
Run("built-in scrollbars in tree view, data grid and combo box lists",Swealium.Tests.TabTests.SharedScrollBars);
Run("tab control accessibility",Swealium.Tests.TabTests.Accessibility);
Run("access-key text, key gestures and menu item types",Swealium.Tests.MenuTests.AccessTextAndItems);
Run("menu bar Alt access keys, Alt tap, F10, arrows, submenus and shortcuts",Swealium.Tests.MenuTests.MenuBarKeyboard);
Run("menu bar pointer, submenus, light dismiss and access-key underline",Swealium.Tests.MenuTests.MenuBarPointer);
Run("context menus and menu buttons",Swealium.Tests.MenuTests.ContextMenuAndButton);
Run("menu scrolling with the built-in scrollbar",Swealium.Tests.MenuTests.MenuScrolling);
Run("accordion expand modes, keyboard and focus",Swealium.Tests.MenuTests.AccordionBehavior);
Run("accordion animation and variants",Swealium.Tests.MenuTests.AccordionAnimationAndRendering);
Run("tooltip delays, placement, fade, keyboard focus, touch and suppression",Swealium.Tests.WindowingTests.ToolTipBehavior);
Run("content dialog modality, focus trap, results, stacking, dragging and animation",Swealium.Tests.WindowingTests.ContentDialogBehavior);
Run("window hit regions, title bar, managed moves, drop targets and dialog placement",Swealium.Tests.WindowingTests.WindowChromeAndMoves);
Run("splitter sizing, dragging, collapsing, deferred resize and persistence",Swealium.Tests.SplitterProgressTests.SplitterBehavior);
Run("splitter keyboard, focus ring, vertical layout and divider drawing",Swealium.Tests.SplitterProgressTests.SplitterKeyboardAndRendering);
Run("progress view values, animation, states and layout",Swealium.Tests.SplitterProgressTests.ProgressViewBehavior);
Run("progress view bar, ring, segments and indeterminate rendering",Swealium.Tests.SplitterProgressTests.ProgressViewRendering);
Run("splitter and progress view accessibility",Swealium.Tests.SplitterProgressTests.Accessibility);
Run("dock layout tree: docking, splitting, closing, showing, saving and restoring",Swealium.Tests.DockingTests.TreeOperations);
Run("dock drag and drop: zones, guides, tab strips, edges, cancel and tab menu",Swealium.Tests.DockingTests.DragAndDrop);
Run("dock floating windows: float, dock back, drop, close and show",Swealium.Tests.DockingTests.FloatingWindows);
Run("dock fixes: edge space, re-show place, active tab, focus after close, Ctrl+F4, own-strip reorder, kept wells, safe restore",Swealium.Tests.DockingTests.Fixes);
Run("text editing: word deletion, masked word deletion, grouped undo",Swealium.Tests.CoreFixTests.TextEditing);
Run("a vertical wheel over a single-line field scrolls the page",Swealium.Tests.CoreFixTests.WheelOverSingleLineField);
Run("window manager requests never throw when refused",Swealium.Tests.CoreFixTests.WindowRequests);
Run("popup modality: blocking, swallowed outside presses, window interactions, focus trap",Swealium.Tests.ModalityTests.Popups);
Run("modal popups block window close requests and other windows; OS window events dismiss",Swealium.Tests.ModalityTests.NativeBlocking);
Run("dock maximize: layout, window, gestures, strip button, double-click, restore on edits, save and restore",Swealium.Tests.ModalityTests.DockMaximize);
Run("frame pacing: display rate, limits, vsync slack and late frames",Swealium.Tests.FramePacingTests.Pacer);
Run("frame pacing in Run: several windows share the full rate, limits apply",Swealium.Tests.FramePacingTests.InsideRun);
Run("platform services before Run: device facts, fonts, appearance, validation",Swealium.Tests.PlatformTests.OutsideRun);
Run("platform services in Run: displays, screen pointer, events, window icon",Swealium.Tests.PlatformTests.InsideRun);
Run("check box and radio accessibility roles, checked/mixed states and invoke",Swealium.Tests.ToggleTests.Accessibility);
Run("layout and alignment setters reject undefined enum values",Swealium.Tests.ToggleTests.LayoutEnumValidation);
Run("in-app drag and drop: capture handoff, targets, effects, cursors, cancellation and touch",Swealium.Tests.DragDropTests.InApp);
Run("external drags: pending hover, file/text drops, rejection and validation",Swealium.Tests.DragDropTests.External);
Run("native SDL drop events: positions, files, text, empty drags and modal blocking",Swealium.Tests.DragDropTests.NativeDrops);
Run("mobile surface: safe area, Back key, orientations and lifecycle gating",Swealium.Tests.DragDropTests.Mobile);
Run("accessibility bridge attach/publish/detach, thread checks, and failure cleanup",Swealium.Tests.InteractionBoundaryTests.BridgeLifecycle);
Run("gradient kinds, spread modes, color compatibility, and bitmap/path integration",Swealium.Tests.GradientTests.Shapes);
Run("gradient glyphs, backgrounds, selections, strokes, and recorded vectors",Swealium.Tests.GradientTests.TextAndStrokes);
Run("Unicode word ranges, repeated click selection, wrapped lines, and word dragging",Swealium.Tests.TextSelectionTests.RangesAndClicks);
Run("selectable read-only HTML text, copy boundaries, alignment, and toggling",Swealium.Tests.TextSelectionTests.SelectableText);
Run("custom widget text editing, IME, accessibility, and placeholder color",Swealium.Tests.TextSelectionTests.CustomEditingAndPlaceholder);
Run("shared text selection across widgets, drag directions, ownership, and lifecycle",Swealium.Tests.SharedSelectionTests.DragAndOwnership);
Run("shared text keyboard navigation, select-all, and native clipboard",Swealium.Tests.SharedSelectionTests.KeyboardAndCopy);
Run("list typed sources, templates, refresh snapshots and failure ownership",Swealium.Tests.ListTests.Sources);
Run("observable list updates, weak listeners and thread ownership",Swealium.Tests.ListTests.ObservableSources);
Run("list layout, row reveal, directions and customizable scrollbar",Swealium.Tests.ListTests.LayoutAndCustomization);
Run("nested list focus selects scrolling owner without boundary leakage",Swealium.Tests.ListTests.NestedFocus);
Run("widget transforms: coordinates, raster pixels, hit routing, and zero scale",Swealium.Tests.TransformOverscrollTests.CoordinatesAndPixels);
Run("transformed clipping, accessibility bounds/hits, and IME anchors",Swealium.Tests.TransformOverscrollTests.ClippingAndServices);
Run("overscroll auto/chain/contain/none, residual input and inherited policy",Swealium.Tests.TransformOverscrollTests.OverscrollModes);
Run("ConsumePointer ghost targeting, bubbling, subtree policy and capture cleanup",Swealium.Tests.PointerOutlineTests.GhostPointers);
Run("outline styles, gap, radii, opacity, gradients and hit/layout independence",Swealium.Tests.PointerOutlineTests.PixelsAndStyles);
Run("outline ancestor clipping and transformed painting",Swealium.Tests.PointerOutlineTests.ParentClipAndTransforms);
Run("point buffers: validation, reuse, projection and peak-preserving reduction",Swealium.Tests.DrawingCanvasTests.Buffers);
Run("drawing canvas callbacks, batch coverage, clipping and context lifetime",Swealium.Tests.DrawingCanvasTests.PixelsAndLifetime);
Run("100K point rendering, bounded frame allocations and recorded batch ownership",Swealium.Tests.DrawingCanvasTests.LargeBatches);
Run("automatic dense-polyline detail, cache reuse, source updates and exact opt-out",Swealium.Tests.DrawingCanvasTests.AutomaticDetail);
Console.WriteLine($"{result.Passed} passed; {result.Failed} failed.");
return result.Failed == 0 ? 0 : 1;

void Run(string name, Action test)
{
    try { test(); result.Passed++; Console.WriteLine($"PASS {name}"); }
    catch (Exception error)
    {
        result.Failed++; Console.Error.WriteLine($"FAIL {name}: {error}");
        // Workflow annotations are readable on the run page without signing in to view logs.
        if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true")
            Console.WriteLine($"::error title=Test failed ({Environment.OSVersion.Platform})::{name}: {error.GetType().Name}: {error.Message.Replace('\r', ' ').Replace('\n', ' ')}");
    }
}
static void Check(bool condition, string message = "Assertion failed")
{
    if (!condition) throw new InvalidOperationException(message);
}
static void Throws<T>(Action action) where T : Exception
{
    try { action(); } catch (T) { return; }
    throw new InvalidOperationException($"Expected {typeof(T).Name}");
}
static (Container Root, Container Panel, Button Button, InputManager Input) Fixture()
{
    var root = new Container { Width = 200, Height = 160, Layout = LayoutMode.Absolute };
    var panel = new Container { X = 10, Y = 20, Width = 100, Height = 100, Layout = LayoutMode.Absolute };
    var button = new Button { X = 5, Y = 6, Width = 60, Height = 40 };
    root.Children.Add(panel);
    panel.Children.Add(button);
    LayoutEngine.Layout(root, new(200, 160));
    return (root, panel, button, new InputManager { Root = root });
}
static void Tree()
{
    var (root, panel, button, input) = Fixture();
    Throws<InvalidOperationException>(() => new InputManager { Root = root });
    Throws<InvalidOperationException>(() => new Container().Children.Add(root));
    Throws<InvalidOperationException>(() => panel.Children.Add(root));
    Throws<InvalidOperationException>(() => root.Children.Add(button));
    Throws<InvalidOperationException>(() => panel.Children.Add(button));
    var replacement = new Button();
    panel.Children[0] = replacement;
    Check(button.Parent is null && replacement.Parent == panel);
    panel.Children.Clear();
    Check(replacement.Parent is null);
    root.Children.Remove(panel);
    Check(panel.Parent is null);
    input.Root = null;
    var nextOwner = new Container();
    nextOwner.Children.Add(root);
    Check(root.Parent == nextOwner);
}
static void Pointer()
{
    var (root, panel, button, input) = Fixture();
    int clicks = 0, bubbled = 0;
    button.Click += () => clicks++;
    Point local = default;
    button.PointerInput += e => { if (e.Kind == PointerEventKind.Down) local = e.Position; };
    panel.PointerInput += e => { if (e.Kind == PointerEventKind.Down) { bubbled++; Check(e.Position == new Point(10, 10)); } };
    input.ProcessPointer(new(PointerEventKind.Down, new(20, 30), PointerButton.Primary));
    Check(local == new Point(5, 4) && bubbled == 1 && button.IsPressed && input.FocusedWidget == button);
    input.ProcessPointer(new(PointerEventKind.Move, new(180, 140)));
    Check(input.CapturedWidget == button && !button.IsPointerOver && !button.IsPressed);
    input.ProcessPointer(new(PointerEventKind.Up, new(180, 140), PointerButton.Primary));
    Check(clicks == 0 && input.CapturedWidget is null);
    input.ProcessPointer(new(PointerEventKind.Down, new(20, 30), PointerButton.Primary));
    input.ProcessPointer(new(PointerEventKind.Up, new(20, 30), PointerButton.Primary));
    Check(clicks == 1 && !button.IsPressed);
    var top = new Button { X = 5, Y = 6, Width = 60, Height = 40 };
    panel.Children.Add(top);
    Check(input.HitTest(new(20, 30)) == top);
    top.IsEnabled = false;
    Check(input.HitTest(new(20, 30)) == button);
    top.IsEnabled = true;
    top.PointerInput += e => { if (e.Kind == PointerEventKind.Down) e.Handled = true; };
    input.ProcessPointer(new(PointerEventKind.Down, new(20, 30), PointerButton.Primary));
    Check(bubbled == 2, "Handled input must not bubble");
    input.Cancel();
    Check(!top.IsPressed && !top.IsFocused && !top.IsPointerOver);
    top.IsVisible = false;
    input.ProcessPointer(new(PointerEventKind.Down, new(20, 30), PointerButton.Primary));
    panel.IsEnabled = false;
    input.Validate();
    Check(input.CapturedWidget is null && input.FocusedWidget is null && !button.IsPressed);
    panel.IsEnabled = true;
    panel.Children.Remove(button);
    Check(input.HitTest(new(20, 30)) == panel);
    Check(input.HitTest(new(200, 160)) is null, "Bounds use exclusive right/bottom edges");
}
static void Keyboard()
{
    var (root, panel, button, input) = Fixture();
    var second = new Button { X = 70, Width = 20 };
    panel.Children.Add(second);
    input.ProcessKey(new(Key.Tab, true));
    Check(input.FocusedWidget == button);
    input.ProcessKey(new(Key.Tab, true));
    Check(input.FocusedWidget == second);
    input.ProcessKey(new(Key.Tab, true, KeyModifiers.Shift));
    Check(input.FocusedWidget == button);
    // Tab must skip widgets that are focusable but not currently eligible (zero-scale transform),
    // otherwise Focus() refuses them while the Tab is still consumed and navigation gets stuck.
    var collapsed = new Button { X = 40, Width = 20, Transform = new() { Scale = new(0, 1) } };
    panel.Children.Insert(1, collapsed);
    input.ProcessKey(new(Key.Tab, true));
    Check(input.FocusedWidget == second, "Tab skips focusable widgets that cannot currently receive focus");
    input.ProcessKey(new(Key.Tab, true, KeyModifiers.Shift));
    Check(input.FocusedWidget == button, "Reverse Tab skips ineligible widgets");
    panel.Children.Remove(collapsed);
    int clicks = 0;
    button.Click += () => clicks++;
    input.ProcessKey(new(Key.Space, true));
    input.ProcessKey(new(Key.Space, true, isRepeat: true));
    Check(button.IsPressed && clicks == 0);
    input.ProcessKey(new(Key.Space, false));
    Check(!button.IsPressed && clicks == 1);
    input.ProcessKey(new(Key.Enter, true));
    input.Cancel();
    input.Focus(button);
    input.ProcessKey(new(Key.Enter, false));
    Check(clicks == 1, "Focus loss cancels keyboard activation");
    string? text = null;
    button.TextInput += e => text = e.Text;
    input.ProcessText(new("ignored"));
    Check(text is null);
    button.AcceptsTextInput = true;
    input.ProcessText(new("Salom 世界 👋"));
    Check(text == "Salom 世界 👋");
    button.IsVisible = false;
    input.ProcessKey(new(Key.A, true));
    Check(input.FocusedWidget is null && !button.IsFocused);
    Check(!input.Focus(button));
    input.Root = new Container();
    Check(root.Parent is null);
}
static Sdl.Event NativeEvent(uint type, uint windowId = 1, params (int Offset, byte[] Data)[] fields)
{
    byte[] bytes = new byte[128];
    BitConverter.GetBytes(type).CopyTo(bytes, 0);
    BitConverter.GetBytes(windowId).CopyTo(bytes, 16);
    foreach (var field in fields) field.Data.CopyTo(bytes, field.Offset);
    return MemoryMarshal.Read<Sdl.Event>(bytes);
}
static void NativeInput()
{
    var (_, _, button, input) = Fixture();
    Point position = default, wheel = default;
    PointerButton pressed = PointerButton.None;
    Key key = Key.Unknown;
    KeyModifiers modifiers = KeyModifiers.None;
    bool repeat = false;
    string? text = null;
    button.PointerInput += e =>
    {
        if (e.Kind == PointerEventKind.Down) { position = e.Position; pressed = e.Button; }
        if (e.Kind == PointerEventKind.Wheel) wheel = e.WheelDelta;
    };
    button.KeyboardInput += e => { key = e.Key; modifiers = e.Modifiers; repeat = e.IsRepeat; };
    button.TextInput += e => text = e.Text;
    SdlInput.Dispatch(NativeEvent(0x401, 1, (24, [1]), (28, BitConverter.GetBytes(20f)), (32, BitConverter.GetBytes(30f))), input);
    Check(position == new Point(5, 4) && pressed == PointerButton.Primary);
    SdlInput.Dispatch(NativeEvent(0x402, 1, (24, [1]), (28, BitConverter.GetBytes(20f)), (32, BitConverter.GetBytes(30f))), input);
    SdlInput.Dispatch(NativeEvent(0x403, 1, (24, BitConverter.GetBytes(1.5f)), (28, BitConverter.GetBytes(-2f)),
        (32, BitConverter.GetBytes(1u)), (36, BitConverter.GetBytes(20f)), (40, BitConverter.GetBytes(30f))), input);
    Check(wheel == new Point(-1.5f, 2));
    SdlInput.Dispatch(NativeEvent(0x300, 1, (24, BitConverter.GetBytes(4)), (32, BitConverter.GetBytes((ushort)0xc3)), (37, [1])), input);
    Check(key == Key.A && modifiers == (KeyModifiers.Shift | KeyModifiers.Control) && repeat);
    button.AcceptsTextInput = true;
    nint utf8 = Marshal.StringToCoTaskMemUTF8("世界 👋");
    try
    {
        SdlInput.Dispatch(NativeEvent(0x303, 1, (IntPtr.Size == 8 ? 24 : 20,
            IntPtr.Size == 8 ? BitConverter.GetBytes(utf8.ToInt64()) : BitConverter.GetBytes(utf8.ToInt32()))), input);
        Check(text == "世界 👋");
    }
    finally { Marshal.FreeCoTaskMem(utf8); }
    SdlInput.Dispatch(NativeEvent(0x20d), input);
    Check(!button.IsPointerOver);
    SdlInput.Dispatch(NativeEvent(0x20f), input);
    Check(input.FocusedWidget is null);
}
static void Rendering()
{
    using var bitmap = new SKBitmap(new SKImageInfo(64, 64, SKColorType.Rgba8888, SKAlphaType.Premul));
    using var surface = SKSurface.Create(bitmap.Info, bitmap.GetPixels(), bitmap.RowBytes)!;
    surface.Canvas.Clear(SKColors.Black);
    var root = new Container { Width = 32, Height = 32, Layout = LayoutMode.Absolute };
    var panel = new Container { X = 5, Y = 6, Width = 10, Height = 10, Background = new(255, 0, 0), Layout = LayoutMode.Absolute };
    var child = new TestWidget { X = 7, Y = 0, Width = 10, Height = 10 };
    panel.Children.Add(child);
    root.Children.Add(panel);
    LayoutEngine.Layout(root, new(32, 32));
    surface.Canvas.Scale(2, 2);
    var drawing = new SkiaDrawingContext(surface.Canvas);
    Check(drawing.MeasureText("Swealium", 16).Width > 0, "A usable default font is required for text rendering");
    drawing.End();
    WidgetRenderer.Render(surface.Canvas, root);
    surface.Canvas.Flush();
    Check(bitmap.GetPixel(12, 16).Red == 255, "Parent translation and scale");
    Check(bitmap.GetPixel(26, 16).Blue == 255, "Nested child translation");
    Check(bitmap.GetPixel(32, 16) == SKColors.Black, "Child clipped to parent");
    Throws<ObjectDisposedException>(() => child.LastContext!.FillEllipse(new(0, 0, 1, 1), Color.White));
    child.IsVisible = false;
    surface.Canvas.Clear(SKColors.Black);
    WidgetRenderer.Render(surface.Canvas, root);
    Check(bitmap.GetPixel(26, 16).Red == 255, "Invisible children do not draw");
}
static void PublicApi()
{
    static void ValidateType(Type type)
    {
        if (type.IsByRef || type.IsArray || type.IsPointer) { ValidateType(type.GetElementType()!); return; }
        Check(!(type.Namespace ?? "").StartsWith("SkiaSharp", StringComparison.Ordinal) &&
              !(type.Namespace ?? "").StartsWith("Topten", StringComparison.Ordinal) &&
              !(type.Namespace ?? "").StartsWith("HarfBuzzSharp", StringComparison.Ordinal) &&
              !(type.Namespace ?? "").StartsWith("AngleSharp", StringComparison.Ordinal) &&
              !(type.Namespace ?? "").StartsWith("Svg", StringComparison.Ordinal) &&
              !(type.Namespace ?? "").StartsWith("StbImageSharp", StringComparison.Ordinal) &&
              !(type.Namespace ?? "").StartsWith("SDL", StringComparison.Ordinal) &&
              !(type.Namespace ?? "").StartsWith("Swealium.Native", StringComparison.Ordinal), $"Backend type leaked: {type}");
        foreach (var argument in type.GetGenericArguments()) ValidateType(argument);
    }
    foreach (var type in typeof(SwealiumWindow).Assembly.GetExportedTypes())
    {
        ValidateType(type);
        foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(method => method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly))
        {
            ValidateType(method.ReturnType);
            foreach (var parameter in method.GetParameters()) ValidateType(parameter.ParameterType);
        }
        foreach (var constructor in type.GetConstructors())
            foreach (var parameter in constructor.GetParameters()) ValidateType(parameter.ParameterType);
        foreach (var field in type.GetFields()) ValidateType(field.FieldType);
    }
}
static void Window()
{
    int clicks = 0, frames = 0;
    SwealiumApplication.Run(new WindowOptions { Width = 120, Height = 80 }, window =>
    {
        var button = new Button { Text = "Test" };
        button.Click += () => clicks++;
        window.Content = button;
        window.Paint += (_, size) =>
        {
            Check(size == new Size(120, 80) && button.ActualWidth == 120 && button.ActualHeight == 80);
            frames++;
            if (frames == 1)
            {
                var down = NativeEvent(0x401, window.Id, (24, [1]), (28, BitConverter.GetBytes(10f)), (32, BitConverter.GetBytes(10f)));
                var up = NativeEvent(0x402, window.Id, (24, [1]), (28, BitConverter.GetBytes(10f)), (32, BitConverter.GetBytes(10f)));
                var foreign = down; foreign.WindowId++;
                window.HandleSdlEvent(foreign);
                Check(window.Input.CapturedWidget is null);
                window.HandleSdlEvent(down);
                window.HandleSdlEvent(up);
                Check(clicks == 1);
                Throws<InvalidOperationException>(window.Render);
                Throws<InvalidOperationException>(window.Dispose);
            }
            if (frames == 3) window.RequestClose();
        };
    });
    Check(frames == 3 && clicks == 1);
    Throws<InvalidOperationException>(() => SwealiumApplication.Run(configure: w =>
        w.Paint += (_, _) => throw new InvalidOperationException("Drawing failure")));
    SwealiumApplication.Run(configure: w => w.Paint += (_, _) => w.RequestClose());
}
sealed class TestWidget : Widget
{
    internal DrawingContext? LastContext;
    public override void Draw(DrawingContext context)
    {
        LastContext = context;
        context.FillRectangle(new(0, 0, ActualWidth, ActualHeight), new Color(0, 0, 255));
    }
}

