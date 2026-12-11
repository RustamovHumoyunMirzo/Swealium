# Popup

[Widget hub](README.md) · [Full contracts](../api/widgets.md#popup) · [ComboBox](combo-box.md) · [DatePicker](date-picker.md)

`public class Popup` shows a widget in a floating layer above the window content, next to an anchor widget. ComboBox lists, the DatePicker calendar and the Slider value bubble use it; you can use it for menus, flyouts and tooltips. The content is not a child of the anchor: it is laid out at its desired size within the window, drawn after everything else, and hit-tested first.

```csharp
var menu = new Container { Background = Color.White, Padding = new(6), Radii = new(8) };
menu.Effects.Add(new DropShadow());
menu.Children.Add(new Button { Text = "Rename" });
var popup = new Popup { Content = menu, Placement = PopupPlacement.Bottom };
moreButton.Click += () => { if (popup.IsOpen) popup.Close(); else popup.Open(moreButton); };
```

| Public member | Default / contract |
| --- | --- |
| Content | The widget shown. It must not have a parent or be a window root; replacing it closes the popup |
| Open(anchor) | Returns false without content, or when the anchor is not in an input tree (a window). Reopening moves it to the new anchor |
| Close() / IsOpen / Anchor | Programmatic close, state, and the current anchor |
| Placement / ActualPlacement | `Bottom`; `Top`, `Right`, `Left`. It flips to the opposite side when that has more room; ActualPlacement is the side used |
| Spacing / WindowMargin / Offset | 4 / 4 / (0,0); gap from the anchor, minimum distance from the window edges, and an extra shift |
| MatchAnchorSize | false; at least as wide (Top/Bottom) or tall (Left/Right) as the anchor |
| IsLightDismissEnabled | true |
| Bounds | Window-space rectangle from the last layout |
| Contains(widget) | True for the content and its descendants |
| Opened / Closed(PopupCloseReason) | Events, with protected `OnOpened`/`OnClosed`. Reasons: Programmatic, PointerOutside, Escape, FocusLost, AnchorDetached |

`InputManager.OpenPopups` lists the open popups (bottom to top) and `InputManager.CloseAllPopups()` closes them.

## Light dismiss

A light-dismiss popup closes when:

- a pointer is pressed outside it
- Escape is pressed and nothing else handled it
- keyboard focus moves to a widget that is neither in the popup nor the anchor
- the window loses activation

An outside press still reaches the widget under it, except a press on the anchor itself: that only closes the popup, so a toggle button does not immediately reopen it. Pressing non-focusable content in a popup keeps focus where it was, which is how a ComboBox keeps keyboard focus while you click its list. A popup opened from inside another popup keeps its parent open.

Every popup closes when its anchor is removed, hidden or disabled, or when the window content is replaced. Popups follow their anchor as it moves or scrolls.

## Accessibility

Open popup content appears in the accessibility tree as a child of the window, after the window content.
