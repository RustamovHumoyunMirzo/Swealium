# Widget and layout API contracts

[Documentation index](../README.md) · [Complete signatures](reference.md) · [Layout guide](../layout.md)

Namespace: Swealium.UI. All tree/property/input operations should occur on the UI thread. Most widget setters do not perform thread checks.

The [widget reference hub](../widgets/README.md) provides a dedicated page for every public widget, including [ScrollContainer](../widgets/scroll-container.md).

## Widget

Abstract retained visual. The protected default constructor creates no native resources. Derived types implement Draw(DrawingContext).

Every widget also exposes `WidgetEffectCollection Effects { get; }`, initially empty. See [effect lifecycle, stack order and built-ins](../effects.md) for all contracts.

### Requested layout inputs

| Property | Default | Validation/meaning |
| --- | --- | --- |
| X, Y | 0 | Finite offsets used in Absolute containers only |
| Width, Height | NaN | Auto/content size; otherwise finite nonnegative request |
| WidthSizing, HeightSizing | SizingMode.Automatic | Content keeps intrinsic size; Fill occupies allocated slot; either clears numeric axis request |
| MinWidth, MinHeight | 0 | Finite nonnegative lower bound |
| MaxWidth, MaxHeight | positive infinity | Nonnegative bound; infinity allowed; min wins if contradictory |
| Margin | zero Thickness | Outer spacing, included in DesiredSize |
| Padding | zero Thickness | Inner spacing, added around MeasureContent |
| HorizontalAlignment, VerticalAlignment | null | Inherit parent container defaults; explicit Alignment overrides |
| Grow | 0 | Finite nonnegative spare-space weight on stack main axis |
| ZIndex | 0 | Signed sibling rendering/hit priority; does not change flow/traversal |
| Radii | zero CornerRadii | Rounded drawing clip/default hit region |
| Stroke | zero-width default Stroke | Independent left/top/right/bottom inside widths/colors; decorative, no layout inset |
| FocusStroke | empty in Widget; initialized by Button, CheckBox, RadioButton, ToggleSwitch and TextBox | Automatic focused Stroke, only when no explicit Stroke assignment exists |
| ClipToBounds | true | Clip widget subtree drawing/input to its rounded boundary |
| GridRow, GridColumn | 0 | Nonnegative zero-based cell in a parent Grid |
| GridRowSpan, GridColumnSpan | 1 | Positive cell span in a parent Grid |

Layout-affecting setters invalidate ancestor layout. ZIndex/Radii/ClipToBounds affect traversal/geometry immediately rather than desired size.

Setting a numeric Width/Height (including NaN) returns that axis to SizingMode.Automatic. Setting Content/Fill clears the axis request to NaN. Named sizing changes and grid placement/span changes invalidate ancestor layout. Placement is ignored by non-Grid containers. Indices/spans reject negative/zero values as appropriate and int.MaxValue.

### Eligibility and observed state

| Property | Default/access | Meaning |
| --- | --- | --- |
| IsVisible | true, settable | false collapses layout and suppresses drawing/input |
| IsEnabled | true, settable | false suppresses subtree input/programmatic clicks but preserves rendering/space |
| IsHitTestVisible | true, settable | false excludes pointer testing for the entire subtree |
| AllowDrop | false, settable | true makes this widget a drop target; see [drag and drop](../api/input.md#drag-and-drop) |
| IsFocusable | false, settable | Eligible for focus when attached and effectively enabled/visible |
| AcceptsTextInput | false, settable | Opt into native committed-text service while focused |
| IsFocused | false, read-only | InputManager-owned widget focus |
| IsPointerOver | false, read-only | Current hover-path membership |
| Parent | null, read-only | Collection-owned parent; not user-reparentable via assignment |

Bounds is the arranged parent-relative rectangle. Before first arrangement it falls back to requested X/Y and finite explicit sizes, with auto dimensions as zero. ActualWidth/ActualHeight come from Bounds. DesiredSize includes margin; ContentBounds is local, padding-inset, and nonnegative in extent. IsLayoutValid requires at least one arrangement and no pending invalidation.

### Layout and hit testing methods

| Method | Result/contract |
| --- | --- |
| InvalidateLayout() | Mark this visual and parent chain dirty |
| Measure(Size available) | Update DesiredSize; accepts nonnegative finite/infinite constraints, rejects NaN/negative |
| Arrange(Rect slot) | Assign bounds in a finite nonnegative outer slot; call Measure first for auto sizing |
| ContainsPoint(Point local) | Virtual analytic rounded-rectangle test using actual size/Radii |
| Draw(DrawingContext context) | Abstract; draw local coordinates with actual dimensions |

MeasureContent(Size available) is protected virtual, returns content size excluding margin/padding, default zero. It must return finite nonnegative dimensions. ArrangeContent(Rect contentBounds) is protected virtual and defaults to no action. A derived Container can use these to measure/arrange Children.

Measure caches the last result for identical constraints until InvalidateLayout. Intrinsic property changes in custom widgets must invalidate measurement; callbacks are not guaranteed on every pass.

Arrange consumes Margin, resolves alignment, applies constraints, sets actual geometry, and invokes ArrangeContent. Root viewport allocation and Grow can force a dimension beyond a requested size. Invalid sizes throw ArgumentOutOfRangeException. Per-axis max constraints are treated as at least the corresponding minimum.

Content suppresses automatic stretching. Fill measures to finite available size and fills its arranged slot; under infinite measurement it falls back to intrinsic size. In stacks, a main-axis Fill slot uses the entire padded parent extent, not a share of spare space. Explicit root/Grow allocation can override Content. See [SizingMode](#sizingmode).

### Activation, events, and hooks

PerformClick checks effective visibility/enabled ancestry, calls OnClick, then raises Click. It does not require attachment, focus, or a pointer gesture. It is not equivalent to ProcessPointer.

| Event | Type | Hook before public event |
| --- | --- | --- |
| Click | Action | protected virtual OnClick() |
| PointerInput | Action<PointerEvent> | protected virtual OnPointerInput(PointerEvent) |
| KeyboardInput | Action<KeyEvent> | protected virtual OnKeyboardInput(KeyEvent) |
| TextInput | Action<TextInputEvent> | protected virtual OnTextInput(TextInputEvent) |
| CompositionInput | Action<TextCompositionEvent> | protected virtual OnCompositionInput(TextCompositionEvent) |
| CandidatesInput | Action<TextCandidatesEvent> | protected virtual OnCandidatesInput(TextCandidatesEvent) |
| FocusChanged | Action | protected virtual OnFocusChanged() |

Public virtual OnMouseDown(float x, float y), OnMouseUp, and OnMouseMove are legacy local-coordinate hooks. Base OnPointerInput invokes them for Down/Up/Move; use typed pointer events when button/wheel identity matters. Other base hooks do nothing. Public input events still occur after the virtual hook; Handled controls subsequent bubbling.

DrawOverlay(DrawingContext) is public virtual and initially empty. The renderer invokes it with a separate frame-scoped context after children. Widget.Stroke draws last automatically, following normalized Radii and inside the outer bounds. It changes neither layout nor hit geometry; add Padding for interior clearance. See [stroke construction and rendering](../widgets/widget.md#per-side-strokes).

Stroke returns the effective border: explicit local value first, otherwise FocusStroke when focused, otherwise protected virtual GetDefaultStroke(). Any explicit assignment (including default/Hidden) sets IsStrokeSet=true and suppresses automatic state styling. ResetStroke() restores automatic behavior. Button, CheckBox, RadioButton and TextBox have no separate Draw-time focus border. StrokeSide includes StrokeStyle (Solid/Dashed/Dotted/Double/Hidden) and rounded corners blend adjacent colors.

## Container

Concrete Widget and the built-in traversed composite type.

| Member | Default / contract |
| --- | --- |
| Container() | Creates an empty owned WidgetCollection |
| Children | Read-only collection reference; collection contents are mutable |
| Layout | Vertical |
| Gap | 0; finite nonnegative separation of visible margin boxes in stacks |
| HorizontalContentAlignment | Stretch |
| VerticalContentAlignment | Start |
| Background | Color.Transparent |
| Draw(context) | Fills actual rounded bounds with Background |

MeasureContent/ArrangeContent implement stack, overlay, and absolute behavior and can be overridden. Children flow in insertion order, paint ascending ZIndex, and hit-test reverse paint order. Hidden children collapse with no extra gap.

Vertical/Horizontal stack measurement is unbounded on the main axis. Grow expands measured bases into spare main-axis space, redistributing after maximums. Main-axis content alignment moves the group; cross-axis defaults/child overrides place individual children. Overlay/Absolute ignore Gap and Grow.

`Weight` aliases Grow. `WeightBasis.Content` (default) grows measured bases; Zero starts weighted children from minimum+margin for proportional cells independent of content. Finite allocations remeasure weighted children to update cross-axis sizes. Infinite allocation retains intrinsic measurement. See [wrapping and weights](../layout.md#proportional-weight).

## WrapContainer

Subclassable Container. Direction defaults Horizontal (also Vertical); LineGap defaults null, inheriting Gap. Direction enum validation and finite nonnegative LineGap validation throw ArgumentOutOfRangeException on invalid assignment. A finite primary boundary starts a new row/column before an item would overflow; one oversized item is allowed per line. Unbounded primary measurement produces one line. Layout is overridden by this flow algorithm; the inherited Layout property is ignored. Alignment, padding, margins, clipping, and Children remain inherited.

LineCount and read-only snapshot Lines describe the last arrangement; before arrangement they are empty. Rectangles are local line extents. Weights distribute remaining primary space per line after boundary grouping; Zero uses minimum sizes to group. Hidden children take no gap/line. See the [layout guide](../layout.md#wrapping-at-a-boundary) for examples and overflow behavior.

## WidgetCollection

Sealed Collection<Widget> subclass, owned by one Container. Users obtain it through Children; its constructor is internal.

Inherited public surface includes Count, indexed get/set, Add, Insert, Remove, RemoveAt, Clear, Contains, IndexOf, CopyTo, and enumeration. Standard index/array argument rules come from Collection<Widget>. Add/Insert/replacement reject null, already-parented items, live input-tree roots, and cycles. Remove first before reparenting.

Replacing an item with itself is a no-op. Removing/replacing/clearing updates Parent and invalidates the owning container. Removing a widget does not dispose it or native resources; Widget is not IDisposable. The protected collection override signatures appear in the generated inventory because they implement this ownership behavior; the collection itself is sealed.

## Button

Concrete subclassable Widget with intrinsic single-line text measurement and activation behavior.

`Style` is a TextStyle defaulting to a 16-unit white caption. FontSize/Foreground update its corresponding fields; all style changes invalidate measurement. See [font contracts](../fonts.md).

| Property | Default |
| --- | --- |
| Text | "Button"; non-null; changing invalidates measure |
| FontSize | 16; finite positive; changing invalidates measure |
| Background | Color(52, 89, 160) |
| HoverBackground | Color(65, 111, 193) |
| PressedBackground | Color(38, 67, 125) |
| Foreground | Color.White |
| IsPressed | Read-only; effective eligibility plus hovered pointer press or active keyboard press |

Constructor also sets IsFocusable=true, Padding=(16,12), and Radii=6. Width/Height remain auto. MeasureContent uses text advance width and at least 20 logical units of text height, excluding padding.

Draw selects normal/hover/pressed fill; disabled ancestry uses Color(65,65,70). Focus appearance is the inherited FocusStroke (2-unit white) drawn by the ordinary stroke renderer; there is no separate Draw-time focus outline. Text is shaped without wrapping and centered horizontally and vertically within ContentBounds. Foreground is not automatically changed for disabled state.

Primary pointer Down/Up/Cancel updates internal pressed state; InputManager supplies capture and click synthesis. Enter/Space activation occurs on matching release after a non-repeat press. It marks those keyboard events handled. Losing focus clears keyboard activation. Protected MeasureContent, OnPointerInput, OnKeyboardInput, and OnFocusChanged are override points; call base to preserve built-in behavior.

## CheckBox

Concrete subclassable Widget: a square indicator plus an optional unwrapped caption. Guide and examples: [CheckBox widget page](../widgets/check-box.md).

| Member | Contract |
| --- | --- |
| CheckState | CheckState, default Unchecked; undefined values throw ArgumentOutOfRangeException; actual changes call OnCheckedChanged then CheckedChanged |
| IsChecked | bool view of CheckState == Checked; assigning maps to Checked/Unchecked |
| IsThreeState | bool, default false; includes Indeterminate in the user activation cycle |
| Toggle() | Unchecked→Checked; Checked→Indeterminate (three-state) or Unchecked; Indeterminate→Unchecked (three-state) or Checked |
| Text / Style / FontSize / Foreground | "" / default TextStyle; null and invalid values rejected; invalidate measure |
| IndicatorSize / Spacing | 18 / 8; positive / non-negative finite; invalidate measure |
| IndicatorRadii | CornerRadii(4) |
| IndicatorBackground, BorderColor, HoverBorderColor | White, Color(120,130,145), Color(52,89,160) |
| CheckedBackground, HoverCheckedBackground, PressedBackground, MarkColor | Color(52,89,160), Color(65,111,193), Color(38,67,125), White |
| IsPressed, IndicatorBounds | Read-only pressed state and local indicator rectangle |
| CheckedChanged | Action; raised only on actual state changes |

Constructor sets IsFocusable=true, Padding=4, Radii=4, FocusStroke=Stroke(2, Color(60,110,220)) and Cursor=Pointer. OnClick calls Toggle, so pointer release, PerformClick and accessibility Invoke share one path. Space arms on a non-repeat press and toggles on the matching release; Enter is not handled. Focus loss clears a pending Space press. Disabled ancestry draws gray and blocks activation through PerformClick's eligibility check. Protected MeasureContent, OnPointerInput, OnKeyboardInput, OnFocusChanged and OnCheckedChanged are override points.

CheckState values: Unchecked=0, Checked=1, Indeterminate=2.

## RadioButton

Concrete subclassable Widget for mutually exclusive options. Guide and examples: [RadioButton widget page](../widgets/radio-button.md). It shares CheckBox's Text, Style, FontSize, Foreground, IndicatorSize, Spacing, color properties, IsPressed, IndicatorBounds and constructor defaults.

| Member | Contract |
| --- | --- |
| IsChecked | bool, default false. Assigning true unchecks other group members (each raising its own CheckedChanged), then raises this one's. Assigning the current value is a no-op |
| GroupName | string?, default null; empty normalizes to null. Null groups unnamed radio siblings in the same Parent; a name groups every same-named radio in the visual tree (ordinal) |
| GetGroup() | IReadOnlyList&lt;RadioButton&gt; in depth-first tree order, including this instance; a parentless unnamed button is its own group |
| CheckedChanged / OnCheckedChanged() | Raised/called on each actual change |

OnClick sets IsChecked=true; clicking a checked member keeps it checked. Space checks the focused button. Up/Left and Down/Right (without Control, Alt or Super) move focus to the previous/next interactable focusable group member, wrapping, and check it; these key-downs are marked handled. InputManager Tab navigation treats each group as one stop: the checked member, or the first eligible member when none is checked. Group membership is evaluated on demand and is not persisted.

## ToggleSwitch

Concrete subclassable Widget: an on/off switch. Guide, defaults and examples: [ToggleSwitch widget page](../widgets/toggle-switch.md).

| Member | Contract |
| --- | --- |
| IsOn / Toggled / OnToggled() | bool, default false. A changed value starts the animation, calls OnToggled, then raises Toggled. Assigning the current value is a no-op |
| Toggle() | Flips IsOn; OnClick calls it unless the press became a drag |
| IsAnimated / AnimationDuration / AnimationEasing | true / 180 ms (non-negative; zero snaps) / Easing.CubicOut (non-null) |
| ThumbPosition | 0..1; follows the drag while dragging, otherwise interpolates from the position at the last change toward the current state |
| TrackWidth, TrackHeight | Finite positive; ThumbSize null or finite positive; ThumbInset, Spacing, BorderThickness, PressedThumbGrowth finite non-negative; DisabledOpacity 0..1 |
| LabelPlacement | SwitchLabelPlacement After=0 or Before=1; undefined values rejected |
| Text / OnText / OffText | Non-null strings; the caption is Text followed by the current state text |

A primary pointer press records a drag origin. Moving 4 units horizontally starts a drag (Move events are then handled); releasing sets IsOn from whether the thumb is past 0.5, raising Toggled only on a change, and marks the release handled so no click follows. Cancel restores the state with an animation. Space and Enter toggle through PressTracker on key-up. Accessibility role Switch, Checked state while on, Invoke action.

## Alignment and LayoutMode

Alignment values: Start, Center, End, Stretch. Stretch fills an automatic dimension; explicit dimensions stay requested unless Grow/root allocation forces them.

LayoutMode values: Vertical, Horizontal, Overlay, Absolute. [Layout guide](../layout.md) explains measurement/slots and provides diagrams.

## LayoutEngine

Static Layout(Widget root, Size viewport) validates a non-null unparented root and finite nonnegative viewport, then runs measurement and viewport arrangement. It reuses a valid layout when viewport is unchanged. Zero viewport dimensions are valid; child overflow/constraints may still exist but clipping can exclude them.

A window calls this automatically. Standalone trees must provide a viewport. Mutation of custom measurement data requires InvalidateLayout. Custom layout code may call Measure/Arrange directly but is responsible for ordering, hidden children, and consistent slots.

## SizingMode

Automatic, Content, Fill. These are per-axis Widget sizing policies, not track lengths or positional alignment. Content measures intrinsic dimensions; Fill occupies available/allocated dimensions within limits; Automatic preserves numeric/NaN-plus-alignment behavior. The last Width/WidthSizing or Height/HeightSizing assignment wins.

## Grid types

Grid, GridLength, GridUnit, GridTrack, and GridTrackCollection are documented in the [Grid API reference](grid.md).


## Opacity and semantics

`Opacity` defaults to 1 and accepts finite values from 0 to 1. It composites the widget, descendants, overlays, and stroke as one group; nested opacity multiplies. Zero opacity suppresses painting but preserves layout, hit testing, and accessibility. Image and VectorGraphics inherit this property.

`Accessibility` exposes mutable semantic metadata. Override protected `OnAccessibilityAction(AccessibilityActionRequest)` for custom actions. See [accessibility contracts](accessibility.md).

Widget.TextEditor is a get-only nullable attachment, set by the TextEditor constructor. Default TextInputArea uses that controller when enabled. Dispatch invokes protected hooks, unhandled controller input, then public events. See [TextEditor contracts](text.md#texteditor-composition-controller).

## Widget render transforms

Widget.Transform is a Swealium.Graphics.Transform value, default Identity. Its setter validates finite components and does not invalidate layout. Scale/rotation/translation affect the whole painted subtree, overlays, strokes, clips, and inverse pointer coordinates. TransformedBounds is the window-space axis-aligned enclosure. ToWindow(Point) maps local coordinates, ToWindow(Rect) maps four rectangle corners, and ToLocal(Point) inversely maps window coordinates (InvalidOperationException if noninvertible). Singular scale suppresses rendering/input. See [transform contracts](../transforms-and-overscroll.md#translate-scale-and-rotate).

## Scroll overscroll policy

ScrollContainer.Overscroll is OverscrollBehavior, default Auto, validating enum assignments. Values: Auto, Chain, Contain, None. All subclasses, including List, inherit it. Chain passes normalized unused wheel delta onward even after partial movement; Contain blocks chaining but raises boundary feedback; None blocks chaining and suppresses feedback without disabling ordinary scrolling. Auto preserves existing focus/pointer routing. BoundaryReached is Action&lt;ScrollBoundaryEvent&gt;; the immutable record exposes UnconsumedDelta and Offset. Programmatic/keyboard/bar scrolling remains bounded. See [overscroll details](../transforms-and-overscroll.md#overscroll-behavior).

Widget.ConsumePointer (bool get/set, true) aliases IsHitTestVisible. Widget.Outline (Swealium.Graphics.Outline get/set, default off) renders an automatic uniform external decoration. Neither changes layout. See [pointer and outline contracts](../pointers-and-outlines.md).

## RenderSurface

Concrete subclassable Widget and IDisposable: a low-level rendering surface. Guide and examples: [RenderSurface widget page](../widgets/render-surface.md) and [Render surfaces guide](../render-surfaces.md).

| Member | Contract |
| --- | --- |
| Mode | RenderSurfaceMode RenderTexture=0, SharedTexture=1, GpuTransfer=2, CpuPixels=3; undefined values rejected. Changing it marks the content lost and invalidates |
| UpdateMode | RenderSurfaceUpdateMode OnDemand=0 (default), Continuous=1, Manual=2 |
| Resolution / RenderScale | RenderResolution DevicePixels=0 (default), LayoutUnits=1, Fixed=2 / finite 0.05–4, default 1. Automatic sizes are ceil(content size × canvas scale × RenderScale), clamped to 16384 |
| PixelWidth / PixelHeight | Getter: current pixel size, 0 before the first frame (readable from any thread). Setter: 1–16384, switches Resolution to Fixed |
| PresentMode / PixelFormat / AlphaMode | PixelPresentMode Immediate, Fifo, Mailbox (default) / RenderPixelFormat Rgba8888 (default), Bgra8888 / RenderAlphaMode Premultiplied (default), Unpremultiplied, Opaque. Apply to pixel-buffer modes; a mode change takes effect when no buffer is locked |
| Stretch / alignments / Interpolation / Background | ImageStretch Fill (default) / Center, Center / Linear / Transparent. Background is drawn behind the image with the widget's Radii |
| Texture | Owned automatically sized RenderTexture by default; an assigned texture is borrowed (never resized or disposed). Assigning a disposed texture throws ObjectDisposedException |
| DepthStencil | false; recreates the owned texture when changed |
| Status / StatusMessage / StatusChanged | RenderSurfaceStatus Ready, NoContent, Fallback, Unsupported, Error; message null when Ready. Raised on the UI thread during drawing |
| EffectiveMode / ActiveBackend / FrameNumber / IsDisposed | Read-only results of the last frame |
| Render / OnRender(e) / PixelSizeChanged | UI thread, during drawing. OnRender raises Render; override to render in a subclass |
| Invalidate() | Any thread; requests one render (OnDemand) |
| TryLockPixels(TimeSpan, out PixelBufferLock?) / LockPixels() | Any thread; false (or TimeoutException after one second) when the mode is not a pixel-buffer mode, there is no size yet, the surface is disposed, or no buffer frees up in time. One lock at a time |
| SetSharedTexture(GpuTextureDescriptor, Action?) / ClearSharedTexture() / SharedTexture | Any thread; invalid descriptors throw ArgumentException. Applied at the next frame. The release action runs on the UI thread once the texture is no longer sampled (at least one frame after replacement), immediately at the next frame for a texture replaced before use |
| SetNativeRenderCallback(nint, nint) | Any thread; C function `int32_t (*)(void*, const sw_render_frame*)`, 0 removes it. Runs on the UI thread before Render; negative results set Status Error |
| NativeHandle / NativeApi / NativeApiVersion | Opaque handle (valid until Dispose; stale handles are rejected), address of the process-wide `sw_render_surface_api` table, layout version 1 |
| Dispose() | Frees owned textures, buffers and the handle, runs pending release actions. Not allowed during the surface's own drawing. Drawing a disposed surface draws only its Background |

Rendering flow per frame:

1. Compute the pixel size and run release callbacks.
2. If due, raise Render: the native callback first, then the managed event.
3. Present the texture, shared texture or newest pixel buffer through ImageLayout.Fit with the content bounds as clip.

Exceptions from Render handlers propagate like other widget drawing exceptions. Accessibility role Image.

## Slider

Concrete subclassable Widget: a range value. Guide, defaults and examples: [Slider widget page](../widgets/slider.md).

| Member | Contract |
| --- | --- |
| Minimum / Maximum / Value | Finite doubles; NaN/infinity throw ArgumentOutOfRangeException. Value is clamped and snapped; range changes re-coerce it and may raise ValueChanged |
| StepFrequency / TickFrequency | Finite, ≥ 0; 0 disables snapping / ticks |
| SmallChange / LargeChange | Finite, > 0 |
| Orientation / TickPlacement | Undefined enum values throw ArgumentOutOfRangeException |
| PreferredLength / TrackThickness / ThumbSize / TickLength | Finite, > 0. ThumbBorderThickness ≥ 0. DisabledOpacity 0–1 |
| ValueFormatter / ToolTipStyle | Non-null |
| ValueChanged / DragStarted / DragCompleted | UI-thread events; OnValueChanged(old, new) runs before ValueChanged |
| TrackBounds / ThumbBounds | Local rectangles; NormalizedValue is 0 when Minimum == Maximum |
| IsRangeEnabled / RangeStart / RangeEnd / MinimumRange | Range mode with two thumbs. RangeStart is finite (NaN/infinity throw); MinimumRange is finite and ≥ 0. Assigning RangeStart or Value pushes the other thumb to keep MinimumRange; drags and keys stop at the other thumb |
| ActiveThumb / StartThumbBounds | SliderThumb Start or End (undefined values throw; End outside range mode) / empty rectangle outside range mode |
| RangeStartChanged | Raised with ValueChanged when RangeStart changes in range mode; OnRangeStartChanged(old, new) runs first |

Accessibility role Slider; SetValue parses current- then invariant-culture numbers. In range mode the value is "start – end" and SetValue accepts a pair.

## ComboBox

Concrete subclassable Widget: single selection from a drop-down list. Guide: [ComboBox widget page](../widgets/combo-box.md).

| Member | Contract |
| --- | --- |
| Items | ObservableCollection<object?>; the selection follows its item through Add/Remove/Move/Replace/Reset |
| SelectedIndex | −1 to Items.Count − 1; other values throw ArgumentOutOfRangeException |
| SelectedItem / SelectedText | Assigning an item not in Items selects −1 |
| ItemText / IsItemEnabled | Non-null formatter / optional filter. A filter that disables the selected item clears the selection |
| IsDropDownOpen | Opening is ignored when disabled, empty or not in an input tree |
| ItemHeight / MaxDropDownHeight / ChevronSize | Finite, > 0. BorderThickness ≥ 0. DisabledOpacity 0–1 |
| DropDownScrollBarStyle / DropDownScrollBarVisibility / OverlayDropDownScrollBar / DrawScrollBar | The built-in ScrollContainer scrollbar for the list; null styles throw ArgumentNullException, undefined visibility values throw |
| DrawItem(context, item, index, bounds, state) / MeasureItem(item, index) | Protected virtual item rendering and sizing; ComboBoxItemState flags Highlighted, Selected, Disabled, InField |
| SelectionChanged / DropDownOpened / DropDownClosed | UI-thread events with matching protected virtual hooks |

Accessibility role ComboBox, states Expandable/Expanded, actions Invoke and SetValue (case-insensitive item text).

## DatePicker

Concrete subclassable Widget: a date field with a calendar popup. Guide: [DatePicker widget page](../widgets/date-picker.md).

| Member | Contract |
| --- | --- |
| SelectedDate | DateOnly?; unselectable dates throw ArgumentOutOfRangeException |
| MinDate / MaxDate / IsDateBlackedOut | Changing them clears a selected date that is no longer selectable |
| Culture / FirstDayOfWeek / DateFormat | null = current culture / from culture / non-empty .NET format (invalid formats throw FormatException) |
| CalendarMode | CalendarViewMode Month, Year, Decade; undefined values throw |
| DisplayDate | Clamped to MinDate–MaxDate; also sets FocusedDate |
| CellSize / IconSize | Finite, > 0. BorderThickness ≥ 0. DisabledOpacity 0–1 |
| SelectedDateChanged / DropDownOpened / DropDownClosed | UI-thread events with matching protected virtual hooks |

The month grid is Gregorian and always shows six weeks. Accessibility role ComboBox with the formatted date as its value; SetValue parses culture or invariant dates.

## ColorPicker

Concrete subclassable Container: color editing from public parts. Guide: [ColorPicker widget page](../widgets/color-picker.md).

| Member | Contract |
| --- | --- |
| Color / HsvColor | Kept in sync. Setting a gray Color keeps the current hue. With IsAlphaEnabled false, alpha is forced to 1 |
| ColorChanged / OnColorChanged(old, new) | ColorChanged fires for any HSV change; the hook only when the 8-bit color changes |
| Swatches | ObservableCollection<Color>; changes rebuild the swatch row |
| Spectrum / HueSlider / AlphaSlider / Preview / HexBox | Parts owned by the picker; restyle them but do not remove them from their parents |
| ColorSpectrum | Widget: Color (HsvColor), ColorChanged, ThumbSize > 0, BorderColor, ThumbCenter, IsDragging |
| ColorChannelSlider | Widget: Channel (ColorChannel Hue, Saturation, Value, Alpha, Red, Green, Blue), Color, Value (clamped to 0–Maximum; NaN throws), Maximum, TrackHeight, ThumbSize |

## TreeView

Concrete subclassable Widget: hierarchical navigation. Guide: [TreeView widget page](../widgets/tree-view.md).

| Member | Contract |
| --- | --- |
| RootNodes / TreeViewNode.Children | TreeViewNodeCollection: null throws ArgumentNullException; a node that already has a parent or is a root, or one that would contain itself, throws InvalidOperationException before insertion. Removing detaches the node's subtree |
| TreeViewNode.IsExpanded | Expanding raises Expanding before the children show; collapsing raises Collapsed and moves focus out of the hidden branch |
| SelectedNode / FocusedNode | Nodes from another tree throw ArgumentException. Removed nodes leave the selection (raising SelectionChanged) |
| SelectionMode | TreeViewSelectionMode None, Single, Multiple; undefined values throw. Narrowing it trims the selection |
| NodeText | Non-null |
| VerticalScrollBarStyle / VerticalScrollBarVisibility / OverlayScrollBars / VerticalScrollBar / DrawScrollBar | The built-in ScrollContainer scrollbar; null styles throw ArgumentNullException |
| RowHeight / ChevronSize | Finite, > 0. Indent ≥ 0. DisabledOpacity 0–1. ScrollOffset finite (clamped) |
| DrawNode(context, node, bounds, state) | Protected virtual row content; TreeViewNodeState flags Hovered, Selected, Focused, Disabled, Expanded |
| SelectionChanged / Expanding / Collapsed / ItemInvoked | UI-thread events; OnSelectionChanged runs before SelectionChanged |

Accessibility role Tree; the value is the focused node's text; SetValue selects by text and Invoke toggles and invokes.

## DataGrid

Concrete subclassable Container: multi-column tabular data. Guide: [DataGrid widget page](../widgets/data-grid.md).

| Member | Contract |
| --- | --- |
| Columns | DataGridColumnCollection: null throws; a column already in a grid throws InvalidOperationException before insertion |
| Items | DataGridItemCollection of non-null objects (null throws ArgumentNullException). Removing items prunes the selection, the current cell and an active edit |
| DataGridColumn | Header and Value non-null. Width/MinWidth finite and > 0, MaxWidth > 0; Width is clamped to the limits. CanEdit = SetValue set and neither column nor grid read-only |
| Sort(column, direction) | Stable; column must be in Columns (ArgumentException) and direction defined. Items is never reordered |
| SelectedItem / SetCurrentCell / ScrollIntoView | Items or columns not in the grid throw ArgumentException |
| SelectionMode | DataGridSelectionMode None, Single, Extended; undefined values throw |
| BeginEdit / CommitEdit / CancelEdit | BeginEdit returns false without an editable current cell. CommitEdit returns false and keeps editing when CellEditEnding cancels or SetValue returns false |
| Horizontal/VerticalScrollBarStyle, …Visibility, OverlayScrollBars, Horizontal/VerticalScrollBar, DrawScrollBar | The built-in ScrollContainer scrollbars around the cell area; null styles throw ArgumentNullException |
| RowHeight / HeaderHeight | Finite, > 0. DisabledOpacity 0–1. Offsets finite (clamped) |
| DrawCell / DrawHeader | Protected virtual; DataGridCellState flags RowSelected, RowHovered, Current, ReadOnly, Alternate |
| SelectionChanged / Sorted / CellEditEnding / CellEditEnded | UI-thread events |

Accessibility role Table; the value is "Header: text" for the current cell.

## TabControl

Concrete subclassable Container: tabbed pages. Guide: [TabControl widget page](../widgets/tab-control.md).

| Member | Contract |
| --- | --- |
| Items | TabItemCollection: null throws ArgumentNullException; a tab already in a control throws InvalidOperationException before insertion |
| SelectedIndex / SelectedItem | −1 to Items.Count − 1 (other values throw ArgumentOutOfRangeException); a tab not in Items throws ArgumentException. Assigning a disabled tab is ignored |
| TabItem.Header / Content | Header non-null. Content is hosted only while selected; it must not have another parent |
| TabStripPlacement / HeaderStyle / TabWidthMode / CloseButtonVisibility | Undefined enum values throw ArgumentOutOfRangeException |
| TabHeight / MaxTabWidth / IndicatorThickness / CloseButtonSize | Finite, > 0. TabPadding, TabSpacing, MinTabWidth ≥ 0. DisabledOpacity 0–1. AnimationDuration ≥ 0 |
| RequestClose(item) | ArgumentException for tabs not in Items; raises TabCloseRequested, then removes the tab and raises TabClosed unless cancelled |
| DrawTab(context, item, bounds, state) | Protected virtual header content; TabItemState flags Selected, Hovered, Pressed, Disabled, Focused |
| SelectionChanged / TabCloseRequested / TabClosed / AddTabButtonClick / TabReordered | UI-thread events; OnSelectionChanged runs before SelectionChanged |

Accessibility role TabList; the value is the selected header; SetValue selects by header.

## MenuBar

Concrete subclassable Widget: a desktop menu bar. Guide: [MenuBar widget page](../widgets/menu-bar.md).

| Member | Contract |
| --- | --- |
| Items | MenuItemCollection of titles: null throws ArgumentNullException; an item already in a menu, or one that would contain itself, throws InvalidOperationException before insertion |
| TextStyle / MenuStyle | Non-null and validated |
| ItemPadding / ItemSpacing | Finite, ≥ 0 |
| GetMenu(item) | ArgumentNullException for null; ArgumentException for items that are not titles of this bar |
| Access keys | Alt+letter or digit opens the matching title; an Alt tap or F10 activates the bar; Escape steps back; `AreAccessKeysEnabled` turns them off |
| Shortcuts | `MenuItem.Shortcut` of enabled, visible items without submenus invoke them when no widget handled the key; `AreShortcutsEnabled` turns them off |
| DrawTitle(context, item, bounds, state, showAccessKey) | Protected virtual; MenuBarItemState flags Hovered, Highlighted, Open, Disabled |
| ItemInvoked / MenuOpened / MenuClosed | UI-thread events; OnItemInvoked runs before ItemInvoked |

Accessibility role MenuBar; the value is the open or highlighted title.

## MenuFlyout

Plain class (not a Widget): a menu in a popup. Guide: [MenuFlyout page](../widgets/menu-flyout.md).

| Member | Contract |
| --- | --- |
| Items | MenuItemCollection (see MenuBar.Items) of MenuItem, ToggleMenuItem, RadioMenuItem, MenuSeparator and MenuHeader |
| Style | MenuStyle: non-null text styles and scrollbar style; sizes finite and > 0 (ItemHeight, DescriptionItemHeight, HeaderHeight, IconSize, MinWidth, MaxWidth, AccessKeyUnderlineThickness) or ≥ 0 (the rest); SubmenuOpenDelay ≥ 0; else ArgumentOutOfRangeException |
| ShowAt(anchor) / ShowAt(anchor, point) | ArgumentNullException for null; false when there are no visible items or the anchor is not in an input tree |
| MenuItem.Text / MenuHeader.Text / RadioMenuItem.GroupName | Non-null |
| MenuItem.PerformClick() | Does nothing for disabled items and items with submenus |
| KeyGesture.Matches(e) | Key down with exactly the gesture's Ctrl/Alt/Shift/Super modifiers |
| AccessText.Parse(text, useFirstLetter) | ArgumentNullException for null; "&&" is a literal ampersand |
| Widget.ContextFlyout | Secondary-button release, Shift+F10 or Key.ContextMenu opens the nearest ancestor's menu |

Open menus have accessibility role Menu. `Popup.AnchorRect` places any popup next to a window-space rectangle instead of the anchor's bounds.

## MenuButton

Concrete subclassable Button that opens a MenuFlyout. Guide: [MenuButton widget page](../widgets/menu-button.md).

| Member | Contract |
| --- | --- |
| Flyout | Non-null; replacing it closes the old menu |
| IsSplit | false: a click opens the menu. true: the main part raises Click, the arrow part opens the menu |
| ArrowWidth | Finite, > 0 |

Down or Alt+Up opens the menu with the first item highlighted. Accessibility role Button with Expandable, and Expanded while open.

## Accordion

Concrete subclassable Container: collapsible sections. Guide: [Accordion widget page](../widgets/accordion.md).

| Member | Contract |
| --- | --- |
| Items | AccordionItemCollection: null throws ArgumentNullException; a section already in an accordion throws InvalidOperationException before insertion |
| AccordionItem.Header / Content | Header non-null. Content is hosted only while expanded or animating; it must not have another parent |
| ExpandMode | Multiple, Single, SingleAlwaysOpen; undefined values throw ArgumentOutOfRangeException |
| HeaderHeight / DescriptionHeaderHeight | Finite, > 0. HeaderPadding, IconWidth, SectionSpacing ≥ 0. AnimationDuration ≥ 0 |
| Toggle(item) | ArgumentNullException for null; ignored for disabled sections; SingleAlwaysOpen keeps the open section |
| DrawHeader(context, item, bounds, state, progress) / DrawChevron | Protected virtual; AccordionHeaderState flags Hovered, Pressed, Expanded, Focused, Disabled |
| Expanded / Collapsed | UI-thread events after the state changes; OnExpanded / OnCollapsed run first |

Accessibility role Group; the value is the focused header with Expandable/Expanded; Invoke toggles it and SetValue focuses a header by name.

## ToolTip

Concrete subclassable Container shown through Widget.ToolTip. Guide: [ToolTip widget page](../widgets/tool-tip.md).

| Member | Contract |
| --- | --- |
| Widget.ToolTip | ToolTip or null; a string converts implicitly. The nearest ancestor with an enabled tooltip is used |
| Text | Non-null. Content, when set, replaces it and must not have another parent |
| InitialShowDelay / BetweenShowDelay / ShowDuration / FadeDuration | ≥ 0, else ArgumentOutOfRangeException. ShowDuration zero never times out |
| ArrowSize | Finite, > 0 |
| Placement | ToolTipPlacement Pointer, Top, Bottom, Left, Right |
| ShowAt(target) | ArgumentNullException for null; false when disabled, empty, cancelled by Opening, or the target is not in an input tree |
| Opening / Opened / Closed | Opening(ToolTipOpeningEvent) can cancel |

The bubble is not hit-testable. InputManager.OpenToolTip and CloseToolTip() expose the shared controller; a press, wheel or key closes the tooltip, and it does not reopen until the pointer moves to another widget.

## ContentDialog

Concrete subclassable Container: an in-window modal dialog. Guide: [ContentDialog widget page](../widgets/content-dialog.md).

| Member | Contract |
| --- | --- |
| ShowAsync(widget) / ShowAsync(window) | ArgumentNullException for null; InvalidOperationException when already open, when the widget is not in an input tree, or the window has no Content. Completes with the result after the close animation |
| Hide(result) | Undefined results throw ArgumentOutOfRangeException; false when not open, already closing, or Closing cancelled |
| Title / button texts | Non-null; empty hides the title or button |
| DefaultButton | Undefined values throw ArgumentOutOfRangeException; setting it restyles the buttons |
| AnimationDuration | ≥ 0 |
| ButtonClick / Closing / Closed / Opened | ButtonClick and Closing can cancel; Closed and the task receive the result |

While open: Focus() refuses widgets below the top modal dialog, Tab collects only its focusable widgets, menu access keys and shortcuts are limited to it, and window hit testing reports Client.

## WindowDragHandle

Concrete subclassable Container that drags its window. Guide: [WindowDragHandle widget page](../widgets/window-drag-handle.md).

| Member | Contract |
| --- | --- |
| Mode | WindowDragMode System (native Caption region where supported, else managed) or Managed (SwealiumWindow.BeginMove) |
| DragThreshold | Finite, ≥ 0 |
| DragStarting | WindowDragStartingEvent with Position, ScreenPoint and Cancel |
| Widget.WindowHitRegion | WindowHitRegion; an explicit value on the handle overrides its mode |

## TitleBar

Concrete subclassable WindowDragHandle: a custom title bar. Guide: [TitleBar widget page](../widgets/title-bar.md).

| Member | Contract |
| --- | --- |
| Buttons | TitleBarButtons flags; other bits are ignored |
| ButtonWidth | Finite, > 0. TitleSpacing ≥ 0 |
| PerformButtonClick(button) | Minimize, Maximize or Close, else ArgumentOutOfRangeException |
| ButtonClick | TitleBarButtonClickEvent; Handled skips the window action |
| DrawButton(...) | Protected virtual caption button drawing |

Caption buttons are Client regions; the rest of the bar follows Mode.

## Splitter

Concrete subclassable Container: resizable panes. Guide: [Splitter widget page](../widgets/splitter.md).

| Member | Contract |
| --- | --- |
| Panes | SplitterPaneCollection: null throws ArgumentNullException; a pane already in a splitter throws InvalidOperationException before insertion. Children are managed by the splitter |
| SplitterPane.Length / MinSize / MaxSize / CollapsedSize | Length is a GridLength. Sizes are ≥ 0 (MaxSize may be infinite), else ArgumentOutOfRangeException. Content must not have another parent |
| Orientation / GripStyle / DoubleClickAction | Undefined values throw ArgumentOutOfRangeException |
| DividerThickness / DividerHitExtent / GripLength / CollapseThreshold | Finite, ≥ 0. KeyboardStep and LargeKeyboardStep > 0 |
| SetSizes(sizes) | One finite, non-negative size per pane, else ArgumentException / ArgumentOutOfRangeException. Fraction panes, then all panes, absorb any difference from the space available |
| MoveDivider(index, delta) | Index below DividerCount and finite delta, else ArgumentOutOfRangeException. Returns false when nothing moved |
| Collapse / Expand / ToggleCollapse(pane) | ArgumentNullException for null; ArgumentException for a pane of another splitter |
| ResizeStarting / ResizeCompleted / SizesChanged / PaneCollapsed / PaneExpanded | UI-thread events. ResizeStarting can cancel; SizesChanged is not raised when the splitter itself resizes |
| DrawDivider(context, band, state, index) | Protected virtual; SplitterDividerState flags Hovered, Dragging, Focused, Disabled |

Dividers are focusable children between the panes, with the Separator role, a percentage value, SetValue and Invoke.

## DockLayout

Concrete subclassable Container: the root of a docking workspace. Guide: [DockLayout widget page](../widgets/dock-layout.md).

| Member | Contract |
| --- | --- |
| Root | A DockGroup, a DockSplit or null, else ArgumentException |
| Dock(panel, position, relativeTo, size) | Null panel throws ArgumentNullException; an undefined position or a non-finite or non-positive size ArgumentOutOfRangeException; a group of another layout ArgumentException |
| Close(panel) | False when the panel is not open or its Closing cancels |
| Float(panel, screenBounds) | False when floating is off (always on Android and iOS), the panel cannot float, or the layout is not in a window |
| RestoreLayout(json, resolvePanel) | Malformed JSON, a non-object or a malformed node throws JsonException, and the previous layout is kept. Unknown Ids are skipped; unused open panels are closed |
| DropMode | Undefined values throw ArgumentOutOfRangeException. ZoneFraction is in (0, 0.5]. Guide sizes and MinimumDockSize > 0, spacing and margin ≥ 0 |
| Maximize(panel, mode) / ToggleMaximize / RestoreMaximized | Null panel throws ArgumentNullException, an undefined mode ArgumentOutOfRangeException; false when the panel is not docked in this layout's family or maximizing is off. MaximizeMode rejects undefined values |
| Events | UI-thread, raised on the main layout. DragStarting can cancel |
| CreateGroup / CreateSplit / CreateFloatingLayout / CreateFloatingWindow / DrawGuide / DrawDropPreview / DrawInsertCaret / DrawDragGhost | Protected virtual |

The Group accessibility role.

## DockPanel

Concrete subclassable Container: one dockable panel. Guide: [DockPanel widget page](../widgets/dock-panel.md).

| Member | Contract |
| --- | --- |
| Title | Non-null. Id defaults to Title and cannot be empty |
| DefaultPosition / DefaultSize | Undefined positions throw ArgumentOutOfRangeException; size finite and > 0 |
| Closing / Closed | UI-thread events; Closing can cancel |

Accessibility role Group, named by Title.

## DockGroup

Concrete subclassable TabControl: the tabs of dock panels. Guide: [DockGroup widget page](../widgets/dock-group.md).

| Member | Contract |
| --- | --- |
| Panels | DockPanelCollection: null throws ArgumentNullException; a panel in another group throws InvalidOperationException |
| DragThreshold | Finite, ≥ 0. EmptyText non-null |
| TabMenuOpening / BuildTabMenu | Cancelable event; protected virtual menu builder |
| TabDoubleClickAction | Undefined values throw ArgumentOutOfRangeException |
| TrailingStripLength / TrailingStripBounds | Protected (on TabControl): space a subclass reserves at the end of the strip, used by the maximize button |

## DockSplit

Concrete subclassable Splitter with docking defaults. Guide: [DockSplit widget page](../widgets/dock-split.md). Same contracts as Splitter.

## ProgressView

Concrete subclassable Widget: bar or ring progress. Guide: [ProgressView widget page](../widgets/progress-view.md).

| Member | Contract |
| --- | --- |
| Value / Minimum / Maximum / BufferValue | Finite, else ArgumentOutOfRangeException. Value and BufferValue are clamped to the range; a limit set past the other moves it along |
| Mode / State / Orientation | Undefined values throw ArgumentOutOfRangeException |
| Segments | 0 to 1000 |
| BarThickness / RingDiameter / RingThickness | Finite, > 0. PreferredLength, SegmentGap and Spacing ≥ 0. RingStartAngle finite |
| ValueAnimationDuration / IndeterminateDuration | ≥ 0 / > 0 |
| Label / Description / ValueTextFormatter / text styles | Non-null |
| ValueChanged / Completed | UI-thread events; Completed fires when Value reaches Maximum from below |

Not focusable or hit-testable. Accessibility role ProgressBar; Label is the default name; the value is the formatted value or "Busy", with any non-Normal State appended.

## Popup

Plain class (not a Widget) that floats content above an input tree. Guide: [Popup](../widgets/popup.md).

| Member | Contract |
| --- | --- |
| Content | Widget with no parent and not a window root, else InvalidOperationException. Replacing it closes the popup |
| Open(Widget) | ArgumentNullException for null; false when there is no content or the anchor is not in an input tree |
| Close() / IsOpen / Anchor / Bounds / ActualPlacement | Close is idempotent |
| Placement | PopupPlacement Bottom, Top, Right, Left; undefined values throw |
| Spacing / WindowMargin | Finite, ≥ 0. Offset must be finite |
| MatchAnchorSize / IsLightDismissEnabled | false / true |
| Modality / IsModal | PopupModality NonModal, WindowModal, ApplicationModal; undefined values throw ArgumentOutOfRangeException |
| Opened / Closed(PopupCloseReason) | PopupCloseReason Programmatic, PointerOutside, Escape, FocusLost, AnchorDetached, WindowInteraction |

`InputManager.OpenPopups` (bottom to top) and `InputManager.CloseAllPopups()`. While open, the content counts as attached to the input tree, so it can take focus and pointer capture. Popups lay out before hit testing and rendering, and are drawn after the window content.

