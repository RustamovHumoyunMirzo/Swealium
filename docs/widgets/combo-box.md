# ComboBox

[Widget hub](README.md) · [Inherited Widget API](widget.md) · [Full contracts](../api/widgets.md#combobox) · [Popup](popup.md) · [List](list.md)

`public class ComboBox : Widget` is a drop-down list for choosing one item. The closed field shows the selected item, or `PlaceholderText`; the list opens in a [popup](popup.md) above the page. Constructor defaults: IsFocusable=true, Padding=(10,6), Radii=4, MinWidth=120, FocusStroke=2-unit RGB(60,110,220), Cursor=Pointer.

```csharp
var fruit = new ComboBox { PlaceholderText = "Pick a fruit" };
foreach (var name in new[] { "Apple", "Banana", "Cherry" }) fruit.Items.Add(name);
fruit.SelectionChanged += () => Console.WriteLine(fruit.SelectedText);
```

| Public member | Default / contract |
| --- | --- |
| Items | Empty `ObservableCollection<object?>`. Edits keep the same item selected; removing it clears the selection |
| ItemText | `item?.ToString() ?? ""`; the text drawn, matched by type-ahead and exposed to accessibility |
| IsItemEnabled | null (all enabled). Disabled items are faded, skipped by the keyboard and cannot be clicked |
| SelectedIndex / SelectedItem / SelectedText | -1 / null / "". Out-of-range indexes throw. An item that is not in Items clears the selection |
| SelectionChanged | Raised when the selected item changes (protected `OnSelectionChanged(old, new)` runs first), not when only its index moves |
| IsDropDownOpen | Opens or closes the list. Opening needs an input tree (a window) and at least one item, and focuses the combo box |
| DropDownOpened / DropDownClosed | Events, with protected `OnDropDownOpened`/`OnDropDownClosed` |
| HighlightedIndex | Keyboard/hover highlight while open, otherwise -1 |
| PlaceholderText / PlaceholderColor | "" / RGB(120,126,138) |
| Style / Foreground / FontSize | Default TextStyle; Foreground and FontSize are aliases |
| ItemHeight / MaxDropDownHeight | 32 / 320; longer lists scroll with the wheel or a touch drag |
| DropDownPlacement / DropDownSpacing | `Bottom` (flips to the top when there is more room) / 4 |
| DropDownRadii / DropDownPadding | 6 / 4 |
| DropDownShadow / DropDownEffects | The list's DropShadow, and the list's effect collection |
| Background / HoverBackground / PressedBackground | White / RGB(245,247,251) / RGB(232,237,246) |
| BorderColor / HoverBorderColor / BorderThickness | RGB(170,176,188) / RGB(120,130,150) / 1 |
| ChevronColor / ChevronSize | RGB(70,76,88) / 10 |
| DropDownBackground / DropDownBorderColor | White / RGB(200,205,214) |
| ItemHoverBackground / SelectedItemBackground / SelectedItemForeground | RGB(236,240,248) / RGB(222,231,248) / null (the text color) |
| SelectionIndicatorColor | RGB(52,89,160); accent bar beside the selected item. Transparent hides it |
| DropDownScrollBarStyle / DropDownScrollBarVisibility / OverlayDropDownScrollBar | The list's built-in scrollbar: the same `ScrollBarStyle` record, defaults and behavior as [ScrollContainer](scroll-container.md#style-both-axes-independently) / `Auto` / false (a gutter is reserved) |
| DisabledOpacity | 0.45 |

## Interaction

- **Closed:** click, Space, Enter, F4 or Alt+Down opens the list. Up/Down/Home/End change the selection directly. Typing letters jumps to the next item that starts with them; repeating a letter cycles through its matches. While focused, the mouse wheel steps through items.
- **Open:** Up/Down, Page Up/Down and Home/End move the highlight, and typing jumps to matches. Enter, Space, F4 or Alt+Up commit the highlight; Tab commits it and moves on. Escape closes without changing anything. Clicking an item commits it.
- **Dismissing:** clicking outside, or the field again, closes the list. Focus stays on the combo box throughout.

## Custom items

Override `DrawItem` to draw icons, swatches or two lines. It draws the content of an item, both in the list and in the closed field (`ComboBoxItemState.InField`). Override `MeasureItem` to match.

```csharp
class ColorCombo : ComboBox
{
    protected override void DrawItem(DrawingContext context, object? item, int index, Rect bounds, ComboBoxItemState state)
    {
        var color = (Color)item!;
        context.FillRectangle(new(bounds.X, bounds.Y + bounds.Height / 2 - 7, 14, 14), color, new CornerRadii(3));
        base.DrawItem(context, item, index, new(bounds.X + 22, bounds.Y, bounds.Width - 22, bounds.Height), state);
    }
}
var colors = new ColorCombo { ItemText = c => ((Color)c!).ToHex() };
```

Override `DrawScrollBar(context, ScrollBarInfo)` to draw the list's scrollbar yourself; its geometry, dragging and paging stay built in.

## Accessibility

Automatic role is `AccessibilityRole.ComboBox`, the value is the selected text, and the state includes `Expandable` and, while open, `Expanded`. `Invoke` toggles the list, and `SetValue` selects an item by its text, ignoring case. The open list is a `List` node under the window.
