# MenuBar

[Widget hub](README.md) · [Inherited Widget API](widget.md) · [Full contracts](../api/widgets.md#menubar) · [MenuFlyout](menu-flyout.md) · [MenuButton](menu-button.md)

`public class MenuBar : Widget` is the classic row of menu titles ("File", "Edit", "View") that open drop-down menus. It behaves like a desktop menu bar: Alt+F opens File, access keys are underlined, item shortcuts such as Ctrl+S work anywhere in the window, and the keyboard can drive every menu. Constructor defaults: Padding 4,2, not focusable (it takes focus only while driven from the keyboard), and pressing it does not move focus away from what you were typing in.

```csharp
var bar = new MenuBar { WidthSizing = SizingMode.Fill };
var file = bar.Add("&File");
file.Items.Add("&New", NewDocument, new KeyGesture(Key.N, KeyModifiers.Control));
file.Items.Add("&Save", Save, new KeyGesture(Key.S, KeyModifiers.Control));
file.Items.AddSeparator();
file.Items.Add("E&xit", window.RequestClose);
var view = bar.Add("&View");
view.Items.Add(new ToggleMenuItem("&Word Wrap", true));
bar.ItemInvoked += item => status.Content = item.DisplayText;
```

## Access keys

An ampersand in a title or item marks the next character as its **access key**: `"&File"` shows "File" with F underlined, `"Save &As..."` underlines A, and `"&&"` is a literal ampersand. Without a marker the first letter or digit is the access key. `MenuItem.AccessKey` overrides it with any character. `AccessText.Parse(text)` returns the display text and the key's index if you draw captions yourself.

| Keys | Effect |
| --- | --- |
| Alt+letter | Opens the title with that access key, with its first item highlighted |
| Alt (tap) or F10 | Highlights the first title without opening it; tap again, or Escape, to leave |
| Left / Right | Move between titles, or from an open menu to the neighboring menu |
| Down / Up / Enter / Space | Open the highlighted title |
| A letter with the bar or a menu active | Opens the title or invokes the item with that access key; several matches cycle |
| Escape | Closes the open menu and keeps its title highlighted; a second Escape leaves the bar and returns focus |
| Item shortcuts (`MenuItem.Shortcut`) | Invoke the item from anywhere in the window when nothing else handled the key |

Underlines follow `AccessKeyCues` (titles) and `MenuAccessKeyCues` (drop-downs): `WhenAltPressed` (the default, as on Windows) shows them while Alt is held or the bar is driven from the keyboard; `Always` and `Never` are the alternatives. `InputManager.AreAccessKeyCuesShown` tells custom widgets when to underline theirs. Set `AreAccessKeysEnabled` or `AreShortcutsEnabled` to false to turn either off.

## Properties

| Public property | Default / contract |
| --- | --- |
| Items | `MenuItemCollection` of titles. Their `Items` are the drop-down menus; a title without items is a command that invokes on click |
| Add(text) | Adds a title and returns it |
| TextStyle | 14-unit text, RGB(30,36,48) |
| Background / BorderColor / BorderThickness | RGB(246,247,250) / RGB(222,226,233) / 1 (bottom border) |
| HoverBackground / OpenBackground / HighlightBackground | RGB(232,236,244) / RGB(220,228,244) / RGB(220,228,244) |
| OpenForeground / DisabledForeground | null (TextStyle's color) / RGB(166,172,184) |
| ItemPadding / ItemSpacing / ItemRadii | 10 / 2 / 4 |
| AccessKeyCues / MenuAccessKeyCues / AccessKeyUnderlineThickness | WhenAltPressed / WhenAltPressed / 1 |
| MenuStyle | The drop-downs' `MenuStyle` (see [MenuFlyout](menu-flyout.md#appearance)) |
| AreAccessKeysEnabled / AreShortcutsEnabled | true / true |
| OpenMenu / OpenItem / HighlightedItem / IsActive | Read-only state |

Methods: `GetMenu(item)` returns the drop-down `MenuFlyout` for a title (to change its style or listen to it), `OpenMenuFor(item, fromKeyboard)`, `Deactivate()` and `GetItemBounds(item)`. Events: `ItemInvoked(item)` for any item in any of the bar's menus, `MenuOpened(title)` and `MenuClosed(title)`. Override `DrawTitle(context, item, bounds, state, showAccessKey)` to restyle titles (`MenuBarItemState`: Hovered, Highlighted, Open, Disabled) or `OnItemInvoked(item)`.

## Pointer

A press on a title opens its menu; while a menu is open, hovering another title switches to it, and pressing the open title closes it. Pressing outside closes the menu. Submenus open after `MenuStyle.SubmenuOpenDelay` of hovering (250 ms), and moving the pointer into an open submenu keeps it open.

## Accessibility

Automatic role is `AccessibilityRole.MenuBar`; the value is the open or highlighted title. Open drop-downs appear in the accessibility tree as `Menu` popups whose value is the highlighted item.

Run `dotnet run --project samples/Swealium.Sample -c Release -- --menu-demo` to try the menu bar, context menu, menu buttons and accordions.
