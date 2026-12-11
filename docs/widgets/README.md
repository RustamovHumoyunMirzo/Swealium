# Widget reference hub

[Documentation index](../README.md) · [All public API signatures](../api/reference.md) · [Layout](../layout.md)

Every exported widget is documented here, including the abstract base. Each page describes its own surface, defaults, inherited behavior, input, customization, and examples. All widgets live in `Swealium.UI`; drawing values live in `Swealium.Graphics`. Mutate the visual tree on the UI thread.

| Widget | Base | Purpose |
| --- | --- | --- |
| [Widget](widget.md) | — | Measurement, arrangement, drawing, strokes, rounded clipping, focus and routed input |
| [Container](container.md) | Widget | Owned children; vertical/horizontal stack, overlay, absolute placement |
| [Grid](grid.md) | Container | Fixed/content/fraction tracks, explicit cells and spanning |
| [WrapContainer](wrap-container.md) | Container | Horizontal rows or vertical columns with finite boundary wrapping |
| [List](list.md) | ScrollContainer | Collection-driven item templates with their own scrollbars and nested focus ownership |
| [ScrollContainer](scroll-container.md) | Container | Clipped scrolling, directional policy, styled or custom scrollbars |
| [Button](button.md) | Widget | Pointer/keyboard activation and shaped caption |
| [CheckBox](check-box.md) | Widget | Two- or three-state toggle with caption, Space activation and checked/mixed semantics |
| [RadioButton](radio-button.md) | Widget | Mutually exclusive options grouped by parent or name, arrow-key navigation, one Tab stop per group |
| [ToggleSwitch](toggle-switch.md) | Widget | Animated on/off switch with a draggable thumb, customizable track and thumb, and switch semantics |
| [Slider](slider.md) | Widget | Value or two-thumb range with steps, ticks, vertical/reversed layouts and a value bubble |
| [ComboBox](combo-box.md) | Widget | Drop-down list in a popup with keyboard navigation, type-ahead, disabled items and custom item drawing |
| [DatePicker](date-picker.md) | Widget | Date field with a calendar flyout: month/year/decade views, limits, blackout dates and culture-aware names |
| [ColorPicker](color-picker.md) | Container | Saturation/brightness spectrum, hue and alpha sliders, hex entry, preview and swatches |
| [ColorSpectrum](color-spectrum.md) | Widget | The color picker's saturation/brightness area, usable on its own |
| [ColorChannelSlider](color-channel-slider.md) | Widget | One-channel color slider (hue, saturation, value, alpha, red, green or blue) with a gradient track |
| [TreeView](tree-view.md) | Widget | Hierarchical parent-child navigation with expand/collapse, lazy loading, multiple selection and type-ahead |
| [DataGrid](data-grid.md) | Container | Multi-column tabular data with sorting, column resizing, row selection and in-place cell editing |
| [TabControl](tab-control.md) | Container | Tabbed pages on any side: underline, card or pill headers; closable, reorderable and addable tabs; overflow scrolling |
| [ToolTip](tool-tip.md) | Container | Hover, keyboard-focus and long-press hints with delays, placements, arrows, rich content and fading; set through `Widget.ToolTip` |
| [ContentDialog](content-dialog.md) | Container | In-window modal dialog with overlay, focus trap, default/cancel buttons, validation, stacking, dragging and animation |
| [WindowDragHandle](window-drag-handle.md) | Container | Area that drags its window natively or with managed moves that report drop targets for docking and tear-off |
| [TitleBar](title-bar.md) | WindowDragHandle | Custom title bar for borderless windows with icon, title, child widgets and caption buttons |
| [Splitter](splitter.md) | Container | Resizable panes with draggable, keyboard-accessible dividers; fixed, content or weighted sizes; limits, collapsing and saved layouts |
| [DockLayout](dock-layout.md) | Container | Root of a docking workspace: drop guides and zones, tab-strip drops, edge docking, floating windows, closed panels and JSON save/restore |
| [DockPanel](dock-panel.md) | Container | One dockable tool window or document with a title, icon, id and close, move and float rules |
| [DockGroup](dock-group.md) | TabControl | Tabs of dock panels with drag-out docking, double-click to float and a tab context menu |
| [DockSplit](dock-split.md) | Splitter | Slim splitter that arranges dock groups; created and simplified by the layout |
| [Accordion](accordion.md) | Container | Collapsible sections in multiple, single or single-always-open modes; bordered, separated or flush; animated |
| [MenuBar](menu-bar.md) | Widget | Desktop menu bar with Alt+letter access keys, underlined mnemonics, Alt/F10 keyboard mode and window-wide shortcuts |
| [MenuFlyout](menu-flyout.md) | Class | Drop-down, context and sub menus: commands, check and radio items, headers, separators, icons, descriptions and shortcuts |
| [MenuButton](menu-button.md) | Button | Drop-down and split buttons that open a menu |
| [ProgressView](progress-view.md) | Widget | Bar or ring progress: determinate with smooth animation or indeterminate, buffer, segments, labels, value text and paused/error/success states |
| [Text](text.md) | Widget | Shaped paragraphs, bidi, wrapping, styled HTML text |
| [TextBox](text-box.md) | Widget | Plain-text editing, selection, clipboard, history, preedit and candidates; input types, password masking, mobile keyboard options and a number spinner |
| [DrawingCanvas](drawing-canvas.md) | Widget | Immediate-mode drawing callbacks, reusable large batches and automatic dense-plot detail |
| [RenderSurface](render-surface.md) | Widget | Low-level surface: render textures, native GPU rendering, shared GPU textures, CPU pixel buffers from any thread, C API |
| [Image](image.md) | Widget | Raster bitmaps, cropping, interpolation, aspect-preserving scaling |
| [VectorGraphics](vector-graphics.md) | Widget | Static SVG/SVGZ and recorded vector display |

[Popup](popup.md) floats a widget above the window next to an anchor, with light dismiss; ComboBox, DatePicker and the Slider value bubble use it. WidgetCollection, GridTrack/Collection, ScrollBarStyle/Info, and layout enums are supporting APIs rather than widgets. Their contracts are linked from the relevant pages. The API generator verifies that every exported Widget subclass has a page here, preventing undocumented widget additions.

Choose a Container for one-dimensional stacks; WrapContainer when items should flow across a boundary; Grid for explicit aligned rows/columns; ScrollContainer when content should extend beyond a finite viewport. ScrollContainer uses inherited Container.Layout to arrange its content; nest a Grid or WrapContainer inside it for those layout algorithms.

All widgets inherit `Stroke`, `Radii`, margin/padding, visibility, enablement, and sizing. Decorative strokes draw inside the rounded outer boundary after descendants and overlays. They do not change measurement or consume padding. See [Widget strokes](widget.md#per-side-strokes).
