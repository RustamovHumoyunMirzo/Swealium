# DataGrid

[Widget hub](README.md) · [Inherited Container API](container.md) · [Full contracts](../api/widgets.md#datagrid) · [TreeView](tree-view.md) · [TextBox](text-box.md)

`public class DataGrid : Container` shows tabular data in columns, with sorting, column resizing, row selection and in-place cell editing. Columns read values from items through delegates, so any object works without reflection. The header stays put while the body scrolls in both directions. Only visible cells are drawn. Constructor defaults: IsFocusable=true, Layout=Absolute, Radii=6, Background=White, FocusStroke=2-unit RGB(60,110,220). Its only child is the cell `Editor`.

```csharp
var grid = new DataGrid { WidthSizing = SizingMode.Fill, Weight = 1 };
grid.Columns.Add(new DataGridColumn("Name", p => ((Person)p).Name,
    (p, text) => { if (text.Length == 0) return false; ((Person)p).Name = text; return true; }) { Width = 200 });
grid.Columns.Add(new DataGridColumn("Age", p => ((Person)p).Age, (p, text) =>
{
    if (!int.TryParse(text, out int age) || age < 0) return false; // keeps the editor open
    ((Person)p).Age = age;
    return true;
}) { Alignment = TextAlignment.End });
grid.Columns.Add(new DataGridColumn("Salary", p => ((Person)p).Salary) { Format = "C0" }); // no setter: read-only
foreach (var person in people) grid.Items.Add(person);
```

## Columns

| DataGridColumn member | Default / contract |
| --- | --- |
| Header / Value | Required; the caption and the cell value reader |
| SetValue | Optional `Func<object, string, bool>`: parses edited text into the item and returns false to reject it. Null makes the column read-only |
| Format / Formatter | .NET format for `IFormattable` values ("N2", "C", "d") / a custom display function that wins over Format |
| EditText | Text placed in the editor; default is the value's plain `ToString` in the grid culture |
| SortComparison | Default: nulls first, strings by culture ignoring case, numbers by value, then `IComparable`, then text |
| Width / MinWidth / MaxWidth | 120 / 40 / ∞; Width is kept between the limits |
| CanResize / CanSort / IsReadOnly / IsVisible | true / true / false / true |
| Alignment | `TextAlignment.Start` for header and cells |
| SortDirection / CanEdit | Read-only |

A column belongs to one grid at a time; `Columns` rejects a column that is already in a grid before inserting it. `Items` accepts any non-null objects.

## Grid properties

| Public property | Default / contract |
| --- | --- |
| Columns / Items / VisibleItems | Columns in display order / the source rows / rows in sorted order (Items itself is never reordered) |
| Culture | null = current culture; used for formatting and string sorting |
| SortColumn / SortDirection / CanClearSort | Read-only / read-only / true: a third header click returns to the item order |
| CanUserSortColumns / CanUserResizeColumns | true / true |
| SelectionMode | `Extended` (Ctrl/Shift, Ctrl+A); `Single` or `None` |
| SelectedItem / SelectedItems / CurrentItem / CurrentColumn | Assigning SelectedItem selects only it and makes it current |
| IsReadOnly / IsEditing / Editor / EditError | false / read-only / the in-place `TextBox` (restyle freely) / message from the last rejected edit |
| RowHeight / HeaderHeight | 32 / 36 |
| Style / HeaderStyle | 14-unit text / 14-unit semibold |
| GridLines / GridLineColor | `Horizontal` (`None`, `Vertical`, `All`) / RGB(226,229,235) |
| HeaderBackground / HeaderHoverBackground / HeaderSeparatorColor / SortIndicatorColor | RGB(245,247,250) / RGB(234,238,245) / RGB(210,214,222) / RGB(52,89,160) |
| RowBackground / AlternatingRowBackground / RowHoverBackground | Transparent / RGB(250,251,253) (null disables striping) / RGB(240,244,250) |
| SelectedRowBackground / InactiveSelectedRowBackground / SelectedForeground | RGB(222,231,248) / RGB(232,235,241) while unfocused / null |
| CurrentCellBorderColor / BorderColor | RGB(60,110,220) / RGB(200,205,214) |
| EditorBorderColor / InvalidEditBorderColor | RGB(60,110,220) / RGB(205,50,50) for rejected text |
| EmptyText / EmptyTextColor | "No items" / RGB(130,136,148) |
| HorizontalScrollBarStyle / VerticalScrollBarStyle | The built-in scrollbars: the same `ScrollBarStyle` records, defaults and behavior as [ScrollContainer](scroll-container.md#style-both-axes-independently) |
| HorizontalScrollBarVisibility / VerticalScrollBarVisibility / OverlayScrollBars | `Auto` / `Auto` / false: gutters are reserved below and beside the cells |
| HorizontalScrollBar / VerticalScrollBar | Read-only `ScrollBarInfo` geometry and state |
| HorizontalOffset / VerticalOffset / DisabledOpacity | Scroll offsets in units, clamped / 0.45 |

Methods: `Sort(column, direction)`, `SetCurrentCell(item, column)`, `BeginEdit()`, `CommitEdit()`, `CancelEdit()`, `SelectAll()`, `CopySelection()`, `ScrollIntoView(item, column?)`, `AutoSizeColumn(column)`, `GetCellBounds(item, column)` and `GetHeaderBounds(column)`. Events: `SelectionChanged`, `Sorted`, `CellEditEnding` (set `Cancel` and optionally `Error` to keep the editor open) and `CellEditEnded`. Override `DrawScrollBar(context, bar)` for custom scrollbars, `DrawCell(context, item, column, bounds, state)` for icons, colors or progress bars, `DrawHeader(context, column, bounds)` for custom captions, or `OnSelectionChanged()`.

```csharp
grid.CellEditEnding += e =>
{
    if (e.Column.Header == "Name" && grid.Items.Cast<Person>().Any(p => p.Name == e.Text && p != e.Item))
    { e.Cancel = true; e.Error = "Names must be unique."; }
};
```

## Interaction

- **Sorting:** click a header to sort ascending, again for descending, a third time to clear. The sort is stable and is reapplied after an edit.
- **Resizing:** drag a header's right edge (the cursor changes) to resize, limited by MinWidth and MaxWidth. Double-click the edge to fit the header and content.
- **Selection:** a click selects a row and sets the current cell. Ctrl toggles rows, Shift selects a range in display order, and touch selects on release so a drag can scroll.
- **Keyboard:** arrows move the current cell (Shift extends the selection), Page Up/Down page, Home/End go to the first/last column, Ctrl+Home/End to the first/last row, Tab/Shift+Tab walk cells and leave the grid at its ends, Enter moves down, Ctrl+A selects all and Ctrl+C copies the selected rows as tab-separated text with a header line.
- **Editing:** double-click a cell or press F2. Enter commits and moves down, Tab commits and moves to the next cell, Escape cancels, and clicking elsewhere commits. Rejected text keeps the editor open with a red border.

## Accessibility

Automatic role is `AccessibilityRole.Table`; the value is "Header: text" for the current cell.

Run `dotnet run --project samples/Swealium.Sample -c Release -- --data-demo` to try it.
