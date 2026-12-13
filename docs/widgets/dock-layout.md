# DockLayout

[Widget hub](README.md) · [Inherited Container API](container.md) · [Full contracts](../api/widgets.md#docklayout) · [DockPanel](dock-panel.md) · [DockGroup](dock-group.md) · [DockSplit](dock-split.md)

`public partial class DockLayout : Container` is the root of a docking workspace, like the tool windows and document tabs of an IDE. The work is split between four widgets, each usable and replaceable on its own:

- [DockPanel](dock-panel.md) is one dockable piece of content with a title.
- [DockGroup](dock-group.md) is a tab strip holding panels. It is a [TabControl](tab-control.md).
- [DockSplit](dock-split.md) puts groups or other splits side by side or stacked. It is a [Splitter](splitter.md).
- DockLayout holds the tree (`Root`) and does the work between the pieces: drop targets, docking, floating windows, closing and re-showing panels, the active panel, and saving the arrangement.

Constructor defaults: Layout=Overlay, Width/HeightSizing=Fill, Background RGB(236,239,244).

```csharp
var layout = new DockLayout();
layout.Dock(new DockPanel("Program.cs", editor) { DefaultPosition = DockPosition.Center });
layout.Dock(new DockPanel("Explorer", tree), DockPosition.Left, size: 240);   // at the left edge
layout.Dock(output, DockPosition.Bottom, editorGroup);                        // below a group
window.Content = layout;

string saved = layout.SaveLayout();   // JSON
layout.RestoreLayout(saved);
```

You can also build the tree by hand and pass it in: `new DockLayout(new DockSplit(Orientation.Horizontal, left, center, right))`. Tool windows docked at an edge or reopened take their space from the flexible panes, so neighboring tool windows keep their width. Use `Weight = 1` with `HeightSizing = Automatic` to give the layout the space a menu bar and status bar leave in a vertical stack.

## Dragging and dropping

Dragging a tab more than `DockGroup.DragThreshold` out of its strip starts a docking drag (`DragStarting` can cancel it). While dragging:

- Four **edge guides** at the layout's edges dock the panel along that whole edge, with its `DefaultSize` (at most 40% of the layout).
- A **compass** of five guides on the group under the pointer docks into it (center) or beside it.
- Over a **tab strip**, the panel joins as a tab at the insertion mark; over its own strip, it moves there.
- Anywhere else in a group, **zones** pick the nearest edge within `ZoneFraction` of it, or the middle.
- A translucent **preview** shows where the panel will land, and a **ghost** label follows the pointer.
- Escape or a pointer cancel ends the drag with nothing moved.

`DropMode` chooses `GuidesAndZones` (default), `Guides` or `Zones`. A lone panel has no target on its own group, and `DockPanel.CanMove = false` pins a panel.

## Floating windows

Dragging a tab out of the window (`TearOffOnLeave`), releasing it outside every layout, double-clicking its tab or choosing Float in its tab menu floats the panel in a borderless child window with a [TitleBar](title-bar.md). Dragging that title bar uses managed window moves, so the guides appear in the window under the pointer and dropping docks every panel of the floating window there. Double-clicking a floating tab docks it back where it was. Closing the window closes its panels (any panel's `Closing` can veto that) and docks back the ones with `CanClose = false`. `CanFloat` is always false on Android and iOS.

## Maximizing and full screen

Any group can be maximized to fill the layout, the window, or the whole screen, and later restored to its exact place and size in the tree. While a group is maximized, it still belongs to the layout: `Groups`, `Panels`, `SaveLayout` and the tab menu all see it.

| Way | What it does |
| --- | --- |
| `MaximizeGesture` | Ctrl+Shift+F12 by default (as in JetBrains IDEs). Toggles the focused group in `MaximizeMode` |
| `FullScreenGesture` | Shift+Alt+Enter by default (as in Visual Studio). Toggles the focused group full screen |
| Escape | Restores a maximized group when nothing inside it used the key (`RestoreOnEscape`, default true) |
| Strip button | The maximize / restore button at the end of each group's tab strip (`DockGroup.ShowMaximizeButton`) |
| Tab menu | Maximize / Restore and Full Screen / Exit Full Screen, with their shortcuts |
| Double-click | `DockGroup.TabDoubleClickAction = DockTabDoubleClickAction.Maximize` |
| Code | `Maximize(panel, mode)`, `ToggleMaximize(panel, mode)`, `RestoreMaximized()`, `DockPanel.Maximize()`, `DockGroup.Maximize()` |

The gestures are handled by the group that holds focus, so they work while typing in a panel. Set either gesture to null to turn it off.

| DockMaximizeMode | Fills |
| --- | --- |
| `Layout` | The dock layout. The menu bar, toolbars and status bar around it stay |
| `Window` (default) | The window. Every visible sibling of the layout and of its ancestors is hidden, then shown again on restore |
| `FullScreen` | Like Window, and the window goes full screen. Restoring leaves full screen unless the window was already full screen |

`MaximizedGroup`, `MaximizedPanel`, `IsMaximized` and `CurrentMaximizeMode` report the state, and `MaximizedChanged` is raised on each change. `CanMaximize` (layout) and `DockPanel.CanMaximize` opt out.

Tree edits put a maximized group back first: docking beside a group, removing a group (closing its last panel), `Show` for a panel hidden behind the maximized group, and restoring a layout. Tabs can still be reordered inside a maximized group, but cannot be dragged out to dock. `SaveLayout` records the maximized panel. `RestoreLayout` maximizes it again, bringing a full-screen maximize back as Window.

## Members

| Public member | Default / contract |
| --- | --- |
| Root | A DockGroup, a DockSplit or null (empty, shows `EmptyText`) |
| MainLayout / IsFloating / FloatingWindow / FloatingLayouts | The main layout and its floating windows' layouts |
| Groups / Panels / AllPanels / ClosedPanels / ActivePanel | Tree order; AllPanels includes floating windows |
| DropMode / ZoneFraction / CanFloat / TearOffOnLeave | GuidesAndZones / 0.3 / true / true |
| GuideSize / GuideSpacing / EdgeGuideMargin / MinimumDockSize | 34 / 4 / 14 / 60 |
| GuideBackground / GuideHotBackground / GuideBorderColor / GuideGlyphColor | Guide button colors |
| PreviewColor / PreviewBorderColor | Translucent blue fill and border |
| ShowDragGhost / GhostBackground / GhostTextStyle | true / dark pill / 12 px white |
| EmptyText / FloatingWindowBackground | "Drag panels here" / RGB(246,247,250) |
| CanMaximize / MaximizeMode / RestoreOnEscape | true / Window / true |
| MaximizeGesture / FullScreenGesture | Ctrl+Shift+F12 / Shift+Alt+Enter; null turns one off |
| MaximizedGroup / MaximizedPanel / IsMaximized / CurrentMaximizeMode | Maximize state of this layout |

| Method | What it does |
| --- | --- |
| `Dock(panel, position, relativeTo, size)` | Moves a panel: Center adds it as a tab of `relativeTo` (or the active group, else the documents group, else the largest); other positions put it in a new group beside `relativeTo`, or at the layout's edge |
| `Close(panel)` / `Show(panel)` | Closes (cancellable) and keeps it in `ClosedPanels`, moving focus to the next tab; Show puts it back where it was (in its old group, or beside its old neighbor with its old size), or at its default position |
| `Float(panel, screenBounds)` / `DockBack(panel)` | Floats a panel in its own window; docks a floating panel back |
| `SaveLayout()` / `RestoreLayout(json, resolvePanel)` | JSON with split sizes, groups (including kept empty ones), selected tabs, floating windows and closed panels. Panels are matched by `Id`; `resolvePanel` creates missing ones. Malformed data throws JsonException and keeps the previous layout |
| `Maximize(panel, mode)` / `ToggleMaximize(panel, mode)` / `RestoreMaximized()` | Maximizes the panel's group (selecting the panel), toggles it, or restores it. False when not possible |
| `GetDropTarget(windowPoint, panel)` / `FindPanel(id)` | Drop target lookup and panel lookup |
| `IsDragging` / `CurrentDropTarget` | Static drag state |

Events: `LayoutChanged`, `PanelDocked`, `PanelFloated`, `PanelClosed`, `ActivePanelChanged`, `MaximizedChanged`, `DragStarting`, `GroupCreated` (style new groups without subclassing) and `FloatingWindowOpened`.

## Customizing

Override `CreateGroup`, `CreateSplit`, `CreateFloatingLayout` or `CreateFloatingWindow` to use your own subclasses or chrome, and `DrawGuide`, `DrawDropPreview`, `DrawInsertCaret` or `DrawDragGhost` for a different look. `CompassRect` and `EdgeGuideRect` give the guide positions.

The [docking demo](../../samples/Swealium.Sample/DockDemo.cs) (`--dock-demo`) is a complete IDE-style workspace with View and Layout menus.
