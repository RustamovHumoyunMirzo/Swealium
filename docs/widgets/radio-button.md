# RadioButton

[Widget hub](README.md) · [Inherited Widget API](widget.md) · [Full contracts](../api/widgets.md#radiobutton) · [CheckBox](check-box.md)

`public class RadioButton : Widget` presents one option from a mutually exclusive set. Checking a radio button unchecks the rest of its group. Constructor defaults match [CheckBox](check-box.md): IsFocusable=true, Padding=4, Radii=4, FocusStroke=2-unit RGB(60,110,220), Cursor=Pointer.

| Public property | Default / contract |
| --- | --- |
| Text | "" (indicator only); null rejected; setter invalidates measure |
| Style / FontSize / Foreground | Default TextStyle (16 units, black); same validation as CheckBox |
| IsChecked | false; assigning true unchecks every other group member first, then raises this button's CheckedChanged |
| GroupName | null; empty strings normalize to null; compared ordinally |
| IsPressed | Read-only; hovered pointer press or pending Space press |
| IndicatorSize / Spacing | 18 / 8; same validation and measurement as CheckBox |
| IndicatorBackground, BorderColor, HoverBorderColor | White, RGB(120,130,145), RGB(52,89,160) |
| CheckedBackground, HoverCheckedBackground, PressedBackground, MarkColor | RGB(52,89,160), RGB(65,111,193), RGB(38,67,125), White |
| IndicatorBounds | Read-only local square containing the circular indicator |

| Method / event | Contract |
| --- | --- |
| GetGroup() | Group members in visual-tree order, including this instance |
| CheckedChanged | Raised for every actual change, including being unchecked by a peer |
| OnCheckedChanged() | Protected virtual hook; runs before CheckedChanged |

```csharp
var sizes = new Container { Gap = 6 };
foreach (string size in new[] { "Small", "Medium", "Large" })
{
    var option = new RadioButton { Text = size, IsChecked = size == "Medium" };
    option.CheckedChanged += () => { if (option.IsChecked) order.Size = size; };
    sizes.Children.Add(option);
}
```

## Groups

Without a GroupName, a radio button's group is its siblings — the radio buttons in the same parent that also have no GroupName. That covers the common case of a vertical stack of options with no setup.

With a GroupName, the group is every radio button in the same visual tree (from the topmost ancestor down) with the same name. Use this when options sit in different containers, such as a row of choices split across grid cells. Named and unnamed buttons never share a group, and different names are independent.

Groups are resolved when needed, not stored: moving a widget changes its group immediately, and changing GroupName never alters any checked state. Swealium does not repair a tree that already contains two checked members (for example after reparenting); the next check in that group resolves it. Clicking a checked radio button keeps it checked — there is no way to clear a group by clicking. Set `IsChecked = false` from code if you need "no selection".

## Keyboard

The whole group is a single Tab stop: Tab lands on the checked member, or on the first enabled member when nothing is checked. Within the group, Up/Left and Down/Right move focus to the previous/next enabled member, wrapping at the ends, and check it — the standard behavior of native radio groups. Space checks the focused button. Disabled, hidden, or zero-scale members are skipped. Arrow keys with Control, Alt, or Super are left for the application.

## Drawing and accessibility

The indicator is a circle: a 1.5-unit border around IndicatorBackground when unchecked, and a solid accent with a centered MarkColor dot (40% of the diameter) when checked. Disabled buttons draw in gray. Layout, caption clipping, focus strokes and override points behave exactly like [CheckBox](check-box.md#layout-and-drawing).

Automatic role is `AccessibilityRole.RadioButton`, named by the caption, with `AccessibilityState.Checked` when selected. The `Invoke` action selects the button and unchecks its peers.

The toggle demo (`--toggle-demo`) shows an unnamed sibling group and a named group split across two rows.
