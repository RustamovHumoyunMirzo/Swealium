# MenuFlyout and menu items

[Widget hub](README.md) · [MenuBar](menu-bar.md) · [MenuButton](menu-button.md) · [Popup](popup.md) · [Full contracts](../api/widgets.md#menuflyout)

`public class MenuFlyout` is a menu shown in a [popup](popup.md): drop-downs of a menu bar, context menus, menu buttons and submenus all use it. It is a plain class, not a widget.

```csharp
var menu = new MenuFlyout();
menu.Items.Add(new MenuHeader("Clipboard"));
menu.Items.Add(new MenuItem("Cu&t", Cut) { IconText = "✂", Shortcut = new(Key.X, KeyModifiers.Control) });
menu.Items.Add(new MenuItem("&Copy", Copy) { Shortcut = new(Key.C, KeyModifiers.Control) });
menu.Items.Add(new MenuItem("&Paste", Paste) { IsEnabled = Clipboard.HasText });
menu.Items.AddSeparator();
var format = new MenuItem("&Format");
format.Items.Add(new ToggleMenuItem("&Bold"));
menu.Items.Add(format);
editor.ContextFlyout = menu;          // right-click, Shift+F10 or the Menu key
menu.ShowAt(button);                  // or open it yourself, below a widget
menu.ShowAt(canvas, pointerPosition); // or at a point
```

## Item types

| Type | Behavior |
| --- | --- |
| `MenuItem` | A command: `Click` event (or the constructor's action), `Text` with an optional `&` access key, `Shortcut` (`KeyGesture`, shown on the right and active while the menu bar is in the window or the menu is open), `ShortcutText` to show something else, `IconText` (an emoji or symbol) or a `DrawIcon` callback, a second `Description` line, `IsEnabled`, `IsVisible` and `Tag`. With child `Items` it opens a submenu instead |
| `ToggleMenuItem` | A check-box item: invoking flips `IsChecked` and raises `CheckedChanged` |
| `RadioMenuItem` | Checking it unchecks the other radio items with the same `GroupName` in the same menu; a checked item stays checked |
| `MenuSeparator` | A line between groups |
| `MenuHeader` | A non-interactive section title |

`MenuItemCollection` rejects null, items that already belong to a menu and cycles before inserting them, and offers `Add(text, click, shortcut)` and `AddSeparator()` shortcuts. Changing any item updates open menus. `KeyGesture(key, modifiers)` matches exact Ctrl/Alt/Shift/Super combinations (lock keys are ignored) and formats as "Ctrl+Shift+S" ("Cmd" and "Option" on macOS).

## Keyboard and pointer

Up/Down/Home/End move the highlight (skipping separators, headers and disabled items), Right opens a submenu, Left closes it, Enter or Space invokes, Escape closes one level, and a letter invokes the item with that access key (several matches cycle the highlight). Menus opened from the keyboard highlight their first item; menus opened with the pointer highlight under the pointer. A release on an item invokes it. Invoking closes the whole chain and returns focus to where it was. Menus taller than the window scroll with the built-in scrollbar (`MenuStyle.ScrollBarStyle`) and the wheel.

## Properties and events

| Member | Contract |
| --- | --- |
| Items / Style / AccessKeyCues / Placement | Items, `MenuStyle`, `Always` by default, `PopupPlacement.Bottom` (flips when there is no room) |
| Modality | `PopupModality.NonModal`. `WindowModal` blocks the window's title bar, buttons and close requests while the menu is open, as a native menu does; see [Popup modality](popup.md#modality) |
| ShowAt(anchor) / ShowAt(anchor, point) / Close() | Open beside a widget or at a point in its coordinates; false when the menu has no visible items or the anchor is not in a window |
| IsOpen / Bounds / OpenSubmenu / HighlightedItem | Read-only state |
| GetSubmenu(item) | The submenu flyout for an item, to listen to it |
| Opened / Closed / ItemInvoked(item) | ItemInvoked is raised on the top-level menu for items in any submenu |
| Widget.ContextFlyout | Opens on a secondary-button release, Shift+F10 or the Menu key (`Key.ContextMenu`); the nearest ancestor with one wins |

## Appearance

`MenuStyle` is an immutable record: change it with `with`. Submenus use their parent's style.

| MenuStyle member | Default |
| --- | --- |
| TextStyle / ShortcutStyle / DescriptionStyle / HeaderStyle | 14-unit RGB(30,36,48) / 13-unit grey / 12-unit grey / 12-unit grey at weight 600 |
| Background / BorderColor / BorderThickness / Radii / Padding | White / RGB(214,219,228) / 1 / 8 / 4 |
| ShadowColor / ShadowRadius / ShadowOffset | RGBA(0,0,0,60) / 12 / (0,4) |
| ItemHeight / DescriptionItemHeight / HeaderHeight / ItemPadding / ItemRadii | 32 / 48 / 28 / 10 / 4 |
| IconColumnWidth / IconSize | 26 (shown when any item has an icon or check) / 16 |
| MinWidth / MaxWidth / ShortcutSpacing | 180 / 420 / 32 |
| HighlightBackground / HighlightForeground / DisabledForeground | RGB(229,236,250) / null / RGB(166,172,184) |
| CheckColor / SubmenuArrowColor / SeparatorColor / SeparatorThickness / SeparatorMargin | RGB(52,89,160) / grey / RGB(226,229,236) / 1 / 4 |
| AccessKeyUnderlineThickness / SubmenuOpenDelay / ScrollBarStyle | 1 / 250 ms / 8-unit built-in scrollbar |

```csharp
var dark = new MenuStyle
{
    Background = new(32, 35, 43), BorderColor = new(60, 66, 80),
    HighlightBackground = new(64, 92, 160), HighlightForeground = Color.White,
    TextStyle = new() { FontSize = 14, Foreground = new(226, 230, 238) },
};
menuBar.MenuStyle = dark;
```

## Accessibility

Open menus appear as popups with role `AccessibilityRole.Menu`; the value is the highlighted item's text.
