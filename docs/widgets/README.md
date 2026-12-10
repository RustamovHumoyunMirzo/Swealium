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
| [Text](text.md) | Widget | Shaped paragraphs, bidi, wrapping, styled HTML text |
| [TextBox](text-box.md) | Widget | Plain-text editing, selection, clipboard, history, preedit and candidates; input types, password masking, mobile keyboard options and a number spinner |
| [DrawingCanvas](drawing-canvas.md) | Widget | Immediate-mode drawing callbacks, reusable large batches and automatic dense-plot detail |
| [RenderSurface](render-surface.md) | Widget | Low-level surface: render textures, native GPU rendering, shared GPU textures, CPU pixel buffers from any thread, C API |
| [Image](image.md) | Widget | Raster bitmaps, cropping, interpolation, aspect-preserving scaling |
| [VectorGraphics](vector-graphics.md) | Widget | Static SVG/SVGZ and recorded vector display |

WidgetCollection, GridTrack/Collection, ScrollBarStyle/Info, and layout enums are supporting APIs rather than widgets. Their contracts are linked from the relevant pages. The API generator verifies that every exported Widget subclass has a page here, preventing undocumented widget additions.

Choose a Container for one-dimensional stacks; WrapContainer when items should flow across a boundary; Grid for explicit aligned rows/columns; ScrollContainer when content should extend beyond a finite viewport. ScrollContainer uses inherited Container.Layout to arrange its content; nest a Grid or WrapContainer inside it for those layout algorithms.

All widgets inherit `Stroke`, `Radii`, margin/padding, visibility, enablement, and sizing. Decorative strokes draw inside the rounded outer boundary after descendants and overlays. They do not change measurement or consume padding. See [Widget strokes](widget.md#per-side-strokes).
