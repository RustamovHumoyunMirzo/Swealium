# MenuButton

[Widget hub](README.md) · [Inherited Button API](button.md) · [Full contracts](../api/widgets.md#menubutton) · [MenuFlyout](menu-flyout.md)

`public class MenuButton : Button` opens a [MenuFlyout](menu-flyout.md) below itself. As a **drop-down button** a click opens the menu; as a **split button** (`IsSplit = true`) the main part raises `Click` and the arrow part opens the menu. Down, or Alt+Up, opens the menu from the keyboard with the first item highlighted.

```csharp
var export = new MenuButton { Text = "Export" };
export.Items.Add("&PDF", ExportPdf);
export.Items.Add("P&NG image", ExportPng);

var save = new MenuButton { Text = "Save", IsSplit = true };
save.Click += Save;                    // the main part
save.Items.Add("Save &As...", SaveAs); // the arrow part's menu
```

| Public property | Default / contract |
| --- | --- |
| Flyout / Items | The menu (replaceable, non-null) / its items |
| IsSplit | false |
| ArrowWidth / IsChevronVisible | 30 (finite, > 0) / true |
| DividerColor | RGBA(255,255,255,90), the line between the parts of a split button |
| IsMenuOpen / ArrowBounds | Read-only |

`OpenMenu()` opens the menu. Every Button property (colors, text style, padding, radii) applies; style the menu with `Flyout.Style`. Accessibility: role Button with the Expandable state, plus Expanded while the menu is open.
