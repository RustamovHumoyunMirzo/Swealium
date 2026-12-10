# CheckBox

[Widget hub](README.md) · [Inherited Widget API](widget.md) · [Full contracts](../api/widgets.md#checkbox) · [RadioButton](radio-button.md)

`public class CheckBox : Widget` draws a square indicator followed by an optional shaped caption, and toggles between checked and unchecked — or through an indeterminate state as well, when you opt in. Constructor defaults: IsFocusable=true, Padding=4, Radii=4, FocusStroke=2-unit RGB(60,110,220), Cursor=Pointer.

| Public property | Default / contract |
| --- | --- |
| Text | "" (indicator only); null rejected; setter invalidates measure |
| Style | Default TextStyle (16 units, black); validated; setter invalidates measure |
| FontSize / Foreground | Aliases into Style; FontSize must be finite and positive |
| CheckState | Unchecked; `CheckState.Unchecked`, `Checked` or `Indeterminate`; undefined values rejected |
| IsChecked | false; true only for Checked. Assigning maps to Checked/Unchecked |
| IsThreeState | false; when true, user activation cycles Unchecked → Checked → Indeterminate → Unchecked |
| IsPressed | Read-only; effective input eligibility plus a hovered pointer press or a pending Space press |
| IndicatorSize | 18; finite positive; invalidates measure |
| Spacing | 8; finite non-negative gap between indicator and caption; invalidates measure |
| IndicatorRadii | 4 on every corner; normalized to the indicator size when drawn |
| IndicatorBackground | White; unchecked fill |
| BorderColor / HoverBorderColor | RGB(120,130,145) / RGB(52,89,160); unchecked border |
| CheckedBackground / HoverCheckedBackground / PressedBackground | RGB(52,89,160) / RGB(65,111,193) / RGB(38,67,125) |
| MarkColor | White; check mark and indeterminate bar |
| IndicatorBounds | Read-only local rectangle of the indicator, vertically centered in ContentBounds |

```csharp
var remember = new CheckBox { Text = "Remember me", IsChecked = true };
remember.CheckedChanged += () => settings.RememberUser = remember.IsChecked;
form.Children.Add(remember);
```

## Interaction

A primary pointer release over the widget toggles it through `PerformClick`, so `Click` fires as well as `CheckedChanged`. The pressed appearance follows the pointer while it is captured, and releasing outside the hit shape does nothing. Pressing and releasing Space toggles the focused box; Enter is deliberately not handled, so a surrounding form can use it. Repeated key-downs do not toggle again, and losing focus cancels a pending Space press. Disabled boxes (or boxes under a disabled ancestor) draw in gray and never toggle.

`CheckedChanged` fires only when the state actually changes — whether from input, `Toggle()`, or assigning `CheckState`/`IsChecked`. Assigning the current value is a no-op. Override protected `OnCheckedChanged()` to react in a subclass; it runs before the public event.

## Three states and "select all"

`Toggle()` performs exactly what user activation does. With `IsThreeState = true` the cycle includes Indeterminate. With the default two-state behavior, you can still assign `CheckState.Indeterminate` from code — the classic "some children selected" parent — and the next click turns it Checked, matching the ARIA mixed-checkbox pattern.

```csharp
var all = new CheckBox { Text = "All notifications" };
var items = new[] { new CheckBox { Text = "Email" }, new CheckBox { Text = "Push" } };
bool syncing = false;
void Sync()
{
    if (syncing) return;
    syncing = true;
    int count = items.Count(i => i.IsChecked);
    all.CheckState = count == 0 ? CheckState.Unchecked : count == items.Length ? CheckState.Checked : CheckState.Indeterminate;
    syncing = false;
}
all.CheckedChanged += () => { if (syncing) return; syncing = true; foreach (var i in items) i.IsChecked = all.IsChecked; syncing = false; };
foreach (var item in items) item.CheckedChanged += Sync;
```

## Layout and drawing

Intrinsic content size is `IndicatorSize` wide and tall when Text is empty; otherwise `IndicatorSize + Spacing + caption width` by `max(IndicatorSize, caption height)`. Padding is added around that. The caption does not wrap and is clipped to the remaining content width. If the content box is smaller than IndicatorSize, the indicator shrinks to fit.

The indicator is a 1.5-unit border around IndicatorBackground when unchecked, and a solid accent fill with a white mark when checked or indeterminate. Hover and press shift the accent. The focus ring is the ordinary widget FocusStroke around the whole control; setting Stroke suppresses it, and ResetStroke restores it. Override `Draw` for a completely custom look and keep the base input hooks if you want the built-in behavior.

## Accessibility

Automatic role is `AccessibilityRole.CheckBox`; the caption is the default name. Snapshots add `AccessibilityState.Checked` for Checked and `AccessibilityState.Mixed` for Indeterminate. The `Invoke` action toggles exactly like a click. See [accessibility](../accessibility.md).

Run `dotnet run --project samples/Swealium.Sample -c Release -- --toggle-demo` for a settings form with a "select all" parent, disabled states, and named radio groups.
