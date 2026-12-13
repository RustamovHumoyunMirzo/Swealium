# DockGroup

[Widget hub](README.md) · [Inherited TabControl API](tab-control.md) · [Full contracts](../api/widgets.md#dockgroup) · [DockLayout](dock-layout.md)

`public class DockGroup : TabControl` holds [DockPanel](dock-panel.md)s as tabs in a [DockLayout](dock-layout.md). Add panels through `Panels`; the tab items follow. Defaults: closable and reorderable tabs, TabHeight 34, TabPadding 12, MaxTabWidth 220, ContentPadding 0, strip background RGB(246,247,250).

```csharp
var documents = new DockGroup(programPanel, readmePanel) { RemoveWhenEmpty = false, EmptyText = "No open documents" };
documents.TabMenuOpening += e => e.Menu.Items.Add("Copy Path", () => CopyPath(e.Panel));
```

Tabs reorder inside the strip and start a docking drag when pulled out of it. Double-clicking a tab floats it, or docks a floating one back (`TabDoubleClickAction`). The button at the end of the strip maximizes the group, and restores it (see [Maximizing](dock-layout.md#maximizing-and-full-screen)). Middle-click or Ctrl+F4 closes a panel, and Ctrl+Tab cycles tabs. Clicking a tab makes its panel the layout's active panel. Right-clicking a tab, or ContextMenu / Shift+F10, opens the tab menu: Dock or Float, Split Right/Down/Left/Up, Maximize or Restore, Full Screen, Close, Close Others and Close All.

| Public member | Default / contract |
| --- | --- |
| Panels / SelectedPanel | DockPanelCollection rejects null and panels already in a group |
| DockLayout / IsActive / IsDraggingTab | Nearest layout; IsActive while focus is inside |
| ActiveIndicatorColor / InactiveIndicatorColor | RGB(52,89,160) / RGB(168,176,190): the selected tab's indicator |
| DragThreshold | 10: distance outside the strip before a drag docks |
| RemoveWhenEmpty / EmptyText | true / "Drop panels here". Keep a documents area with RemoveWhenEmpty=false |
| TabDoubleClickAction / IsTabMenuEnabled | `DockTabDoubleClickAction.Float` (or `Maximize`, `None`) / true |
| ShowMaximizeButton / MaximizeButtonColor / MaximizeButtonHoverBackground | true / RGB(90,96,110) / RGB(226,230,237) |
| IsMaximized / Maximize(mode) / RestoreMaximized() | Maximize state and commands for this group |
| Activate(panel) / PanelAt(point) / ShowTabMenu(panel, point) / CancelTabDrag() | |
| TabMenuOpening | Add, remove or cancel menu items. Override `BuildTabMenu` for a different menu |
