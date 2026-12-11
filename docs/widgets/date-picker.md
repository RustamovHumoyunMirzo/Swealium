# DatePicker

[Widget hub](README.md) · [Inherited Widget API](widget.md) · [Full contracts](../api/widgets.md#datepicker) · [Popup](popup.md) · [TextBox](text-box.md)

`public class DatePicker : Widget` is a date field that opens a visual calendar in a [popup](popup.md). A [TextBox](text-box.md) with `InputType.Date` instead asks the platform keyboard for a typed date; the date picker draws its own month grid, so it looks and works the same everywhere. Constructor defaults: IsFocusable=true, Padding=(10,6), Radii=4, MinWidth=140, FocusStroke=2-unit RGB(60,110,220), Cursor=Pointer.

```csharp
var due = new DatePicker { MinDate = DateOnly.FromDateTime(DateTime.Today), PlaceholderText = "Due date" };
due.SelectedDateChanged += () => task.Due = due.SelectedDate;
```

| Public member | Default / contract |
| --- | --- |
| SelectedDate | null. A date outside the range or blacked out throws ArgumentOutOfRangeException. Changes raise `SelectedDateChanged` (protected `OnSelectedDateChanged(old, new)` runs first) |
| MinDate / MaxDate | 1 January 1900 / 31 December 2100. Moving one past the other moves both; a selected date outside new limits is cleared |
| IsDateBlackedOut | null; `Func<DateOnly,bool>` for dates that cannot be chosen (drawn struck through) |
| IsSelectable(date) | True inside the range and not blacked out |
| AllowClear | true; Delete or Backspace on the closed field clears the date |
| Culture | null = current culture; month and day names, the date format and the first day of the week |
| FirstDayOfWeek | null = from the culture |
| DateFormat | "d" (short date); any .NET date format such as "D" or "yyyy-MM-dd" |
| DisplayText | Read-only formatted date, or "" |
| PlaceholderText / TodayText | "Select a date" / "Today" |
| IsTodayButtonVisible / IsTodayHighlighted / ShowOutOfMonthDays | true / true / true |
| IsDropDownOpen | Opens or closes the calendar; opening focuses the picker and shows the selected date (or today) |
| DropDownOpened / DropDownClosed | Events, with protected `OnDropDownOpened`/`OnDropDownClosed` |
| DisplayDate / FocusedDate / CalendarMode | The shown month, the keyboard-focused date, and the view: `Month`, `Year` or `Decade` |
| DropDownPlacement / DropDownShadow / DropDownEffects | `Bottom` / the calendar's DropShadow / its effects |
| Style / Foreground / FontSize | Default TextStyle |
| Background / HoverBackground / PressedBackground / BorderColor / HoverBorderColor / BorderThickness | Same as [ComboBox](combo-box.md) |
| IconColor / IconSize | RGB(70,76,88) / 16; the calendar glyph in the field |
| CellSize | 36; one day cell |
| CalendarBackground / CalendarBorderColor / CalendarRadii | White / RGB(200,205,214) / 8 |
| HeaderForeground / WeekdayForeground / OutOfMonthForeground / UnavailableForeground | RGB(30,34,42) / RGB(110,117,130) / RGB(160,166,178) / RGB(190,194,202) |
| CellHoverBackground / SelectedBackground / SelectedForeground | RGB(236,240,248) / RGB(52,89,160) / White |
| TodayBorderColor / FocusedCellBorderColor / DisabledOpacity | RGB(52,89,160) / RGBA(60,110,220,160) / 0.45 |

## Interaction

- **Opening:** click the field, or press Space, Enter, F4 or Alt+Down.
- **Choosing:** click a day, or move with the arrow keys (a day, or a week up and down) and press Enter. Page Up/Down change the month, and Home/End go to the month's first and last day. **Today** picks today's date.
- **Zooming out:** click the title, or press Ctrl+Up, to switch to months and then to years. Clicking a year or month zooms back in.
- **Closing:** Escape, F4, Alt+Up, Tab or a click outside closes without choosing.

Navigation stops at the months that contain MinDate and MaxDate.

```csharp
var meeting = new DatePicker
{
    DateFormat = "D", FirstDayOfWeek = DayOfWeek.Monday,
    IsDateBlackedOut = d => d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday,
    SelectedBackground = new(46, 160, 67), TodayBorderColor = new(46, 160, 67),
};
```

## Accessibility

Automatic role is `AccessibilityRole.ComboBox`, the value is the formatted date, and the state includes `Expandable` and, while open, `Expanded`. `Invoke` toggles the calendar, and `SetValue` parses a date in the picker's culture or the invariant culture (an empty string clears it when AllowClear is true).
