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
| Modality / IsModal | `PopupModality.NonModal`; `WindowModal`, `ApplicationModal`. See [Modality](#modality). IsModal is true for a modal popup or an in-window dialog |
| Bounds | Window-space rectangle from the last layout |
| Contains(widget) | True for the content and its descendants |
| Opened / Closed(PopupCloseReason) | Events, with protected `OnOpened`/`OnClosed`. Reasons: Programmatic, PointerOutside, Escape, FocusLost, AnchorDetached, WindowInteraction |

`InputManager.OpenPopups` lists the open popups (bottom to top) and `InputManager.CloseAllPopups()` closes them.

## Light dismiss

A light-dismiss popup closes when:

- a pointer is pressed outside it
- Escape is pressed and nothing else handled it
- keyboard focus moves to a widget that is neither in the popup nor the anchor
- the window loses activation

An outside press still reaches the widget under it, except a press on the anchor itself: that only closes the popup, so a toggle button does not immediately reopen it. Pressing non-focusable content in a popup keeps focus where it was, which is how a ComboBox keeps keyboard focus while you click its list. A popup opened from inside another popup keeps its parent open.

Every popup closes when its anchor is removed, hidden or disabled, or when the window content is replaced. Popups follow their anchor as it moves or scrolls.

Operating-system interactions with the window also close light-dismiss popups, with `PopupCloseReason.WindowInteraction`. These are: moving, minimizing, maximizing, restoring or going full screen, and pressing the title bar, a window button, a resize border or the system menu (Alt+Space). Native menus behave the same way.

## Modality

`Modality` sets how much an open popup blocks. The names follow Qt's window modality.

| PopupModality | Blocks |
| --- | --- |
| `NonModal` (default) | Nothing. An outside press closes a light-dismiss popup and still reaches the widget under it |
| `WindowModal` | The rest of the popup's window, including its native controls: title bar, minimize/maximize/close buttons, resize borders, system menu and close requests (Alt+F4) |
| `ApplicationModal` | Like WindowModal, and every other window of the application too: their content, native controls and close requests |

While a modal popup is open:

- Pointer input, focus, Tab and access keys stay inside it, as in a ContentDialog.
- The content below is not hit-tested. An outside press is swallowed: it closes a light-dismiss popup and reaches nothing else.
- A blocked native interaction does not happen. Pressing the title bar, a window button or a border, or asking to close the window, only closes a light-dismiss popup (`WindowInteraction`). A popup with `IsLightDismissEnabled = false` keeps the window fully blocked until it is closed from code.

```csharp
// A context menu that behaves like a native one: the window's close button only closes the menu.
var menu = new MenuFlyout { Modality = PopupModality.WindowModal };
```

How the blocking is done on each platform:

- **Windows:** the native title bar, window buttons, resize borders and system menu are blocked at the OS message level. The non-client presses are dropped before Windows acts on them.
- **Custom chrome on every platform** (a borderless window with a [TitleBar](title-bar.md)): the hit test reports client area while a modal popup is open, so caption drags, resize borders and title-bar buttons are blocked.
- **Close requests on every platform:** they are cancelled while a modal popup is open.
- **Native decorations on macOS and Linux:** the window manager handles title-bar drags and buttons, so these cannot be blocked. When one happens, the window event that follows (move, minimize, maximize, full screen) closes the popup.

`RequestClose()` from code is never blocked.

## Accessibility

Open popup content appears in the accessibility tree as a child of the window, after the window content.
