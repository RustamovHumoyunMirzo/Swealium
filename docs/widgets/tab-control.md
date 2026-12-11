# TabControl

[Widget hub](README.md) · [Inherited Container API](container.md) · [Full contracts](../api/widgets.md#tabcontrol) · [TreeView](tree-view.md)

`public class TabControl : Container` shows tabbed pages: a strip of headers on any side and the selected tab's content. Tabs can be closable, reordered by dragging and added with a "+" button. An overflowing strip scrolls with arrow buttons or the wheel. Constructor defaults: IsFocusable=true, Layout=Absolute, and no widget focus stroke (the focus ring is drawn around the selected tab).

```csharp
var tabs = new TabControl { WidthSizing = SizingMode.Fill, Weight = 1 };
tabs.Items.Add(new TabItem("General", generalPage));
tabs.Items.Add(new TabItem("Privacy", privacyPage));
tabs.SelectionChanged += () => Title = tabs.SelectedItem?.Header ?? "";
```

## Tabs

`TabItem` is a plain class (not a widget). `Header` is the caption; `Content` is the widget shown while the tab is selected. Only the selected tab's content is a child of the control. Others are kept detached with their state (text typed, scroll position) until they are shown again. `Items` is a `TabItemCollection`, which rejects null and a tab that already belongs to a control before inserting it.

| TabItem member | Contract |
| --- | --- |
| Header / Content / Tag | Non-null caption / widget or null / any value |
| IsEnabled | false fades the tab and prevents selecting it |
| IsClosable | null follows `TabControl.CanCloseTabs`; true or false overrides it |
| TabControl | The owning control, or null |

## Properties

| Public property | Default / contract |
| --- | --- |
| Items / SelectedIndex / SelectedItem | Adding tabs to an empty control selects the first enabled one. Closing or removing the selected tab selects its nearest enabled neighbor. Disabled tabs are never selected |
| TabStripPlacement | `Top`; `Bottom`, `Left` or `Right` (a vertical strip as wide as its widest header) |
| HeaderStyle | `Underline` (an indicator under the selected tab); `Card` (the selected tab joins the content's surface and border); `Pill` (a filled pill) |
| TabWidthMode | `SizeToContent`; `Equal` gives every tab the widest header's width |
| CanCloseTabs / CloseButtonVisibility | false / `ActiveOrHover` (the selected and hovered tabs show ×); `Always` or `Never` |
| CanReorderTabs | false; true lets the user drag tabs to new positions |
| IsAddTabButtonVisible | false; shows "+" after the tabs, raising `AddTabButtonClick` |
| IsAnimated / AnimationDuration / AnimationEasing | true / 160 ms / `Easing.CubicOut`; the underline and pill slide between tabs |
| TabHeight / TabPadding / TabSpacing | 40 / 16 / 0 |
| MinTabWidth / MaxTabWidth | 48 / 240; longer headers end with an ellipsis |
| IndicatorThickness / CloseButtonSize / TabRadii | 3 / 16 / 6 |
| ContentPadding | 12 around the content |
| Style / SelectedStyle | 14-unit text / the same at weight 600 |
| Foreground / HoverForeground / SelectedForeground / PillForeground | RGB(84,92,108) / RGB(30,36,48) / RGB(30,36,48) / White |
| StripBackground / StripBorderColor | Transparent / RGB(220,224,231) (the underline style's baseline) |
| TabBackground / HoverTabBackground / PressedTabBackground / SelectedTabBackground | Transparent / RGB(236,240,248) / RGB(226,232,244) / null (Card: the content background; Pill: IndicatorColor) |
| IndicatorColor / ContentBackground / ContentBorderColor | RGB(52,89,160) / Transparent / RGB(220,224,231) |
| CloseButtonColor / CloseButtonHoverBackground / ScrollButtonColor / FocusRingColor | RGB(110,118,132) / RGBA(0,0,0,24) / RGB(90,96,110) / RGB(60,110,220) |
| DisabledOpacity / TabStripOffset | 0.45 / strip scroll in units, clamped |
| TabStripBounds / ContentAreaBounds / AddTabButtonBounds / IsTabStripScrollable / IsAnimating | Read-only |

Methods: `RequestClose(item)` (raises `TabCloseRequested` and returns false when cancelled), `ScrollIntoView(item)`, `GetTabBounds(item)`, `GetCloseButtonBounds(item)`. Events: `SelectionChanged`, `TabCloseRequested` (set `Cancel` to keep the tab, for example to ask about unsaved changes), `TabClosed`, `AddTabButtonClick`, `TabReordered(item, oldIndex, newIndex)`. Override `DrawTab(context, item, bounds, state)` for icons, badges or unsaved-change dots (`TabItemState`: Selected, Hovered, Pressed, Disabled, Focused), or `OnSelectionChanged()`.

```csharp
var editor = new TabControl { CanCloseTabs = true, CanReorderTabs = true, IsAddTabButtonVisible = true };
editor.AddTabButtonClick += () => { var tab = new TabItem("Untitled", new TextBox { Multiline = true }); editor.Items.Add(tab); editor.SelectedItem = tab; };
editor.TabCloseRequested += e => e.Cancel = HasUnsavedChanges(e.Item) && !ConfirmDiscard();

var settings = new TabControl { TabStripPlacement = TabStripPlacement.Left, MinTabWidth = 140 };
var segments = new TabControl { HeaderStyle = TabHeaderStyle.Pill, TabWidthMode = TabWidthMode.Equal, TabRadii = new(16) };
```

## Interaction

- **Pointer:** a press selects a tab. × or a middle click closes a closable tab. Dragging a tab sideways reorders it when `CanReorderTabs` is on. The arrow buttons and the wheel scroll an overflowing strip, and the selected tab is always scrolled into view.
- **Keyboard on the strip:** Left/Right (Up/Down for vertical strips) move to the next enabled tab and wrap. Home/End jump to the first/last tab, and Delete closes the selected tab if it is closable.
- **Anywhere inside, including the content:** Ctrl+Tab / Ctrl+Shift+Tab and Ctrl+Page Down / Page Up switch tabs. If focus was inside the content being hidden, it moves to the control.

## Accessibility

Automatic role is `AccessibilityRole.TabList`. The value is the selected header, and `SetValue` selects an enabled tab by header, case-insensitive.

Run `dotnet run --project samples/Swealium.Sample -c Release -- --tab-demo` to try every style and placement.
