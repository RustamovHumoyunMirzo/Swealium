using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Swealium.Accessibility;
using Swealium.Graphics;
using Swealium.Input;
namespace Swealium.UI;

public enum SortDirection { None, Ascending, Descending }
public enum DataGridSelectionMode { None, Single, Extended }
[Flags]
public enum DataGridGridLines { None = 0, Horizontal = 1, Vertical = 2, All = Horizontal | Vertical }
/// <summary>How a <see cref="DataGrid"/> cell is being drawn.</summary>
[Flags]
public enum DataGridCellState { None = 0, RowSelected = 1, RowHovered = 2, Current = 4, ReadOnly = 8, Alternate = 16 }

/// <summary>
/// One column of a <see cref="DataGrid"/>. <see cref="Value"/> reads the cell from an item; <see cref="SetValue"/>, when
/// provided, parses edited text and writes it back (returning false rejects the text).
/// </summary>
public class DataGridColumn
{
    private string header;
    private float width = 120, minWidth = 40, maxWidth = float.PositiveInfinity;
    private Func<object, object?> value;
    internal DataGrid? owner;

    public DataGridColumn(string header, Func<object, object?> value, Func<object, string, bool>? setValue = null)
    {
        this.header = header ?? throw new ArgumentNullException(nameof(header));
        this.value = value ?? throw new ArgumentNullException(nameof(value));
        SetValue = setValue;
    }
    public string Header { get => header; set { header = value ?? throw new ArgumentNullException(nameof(value)); owner?.Refresh(); } }
    /// <summary>Reads the cell value from an item.</summary>
    public Func<object, object?> Value { get => value; set { this.value = value ?? throw new ArgumentNullException(nameof(value)); owner?.Refresh(); } }
    /// <summary>Parses edited text into the item. Null makes the column read-only. Return false to reject the text.</summary>
    public Func<object, string, bool>? SetValue { get; set; }
    /// <summary>.NET format string for IFormattable values, such as "N2", "C" or "d". Null uses ToString().</summary>
    public string? Format { get; set; }
    /// <summary>Overrides how a value is shown. Takes precedence over <see cref="Format"/>.</summary>
    public Func<object?, string>? Formatter { get; set; }
    /// <summary>Text placed in the editor. Default: the value formatted without grouping (ToString in the grid's culture).</summary>
    public Func<object?, string>? EditText { get; set; }
    /// <summary>Orders two cell values. Default: nulls first, then strings by culture, numbers by value, IComparable, then text.</summary>
    public Comparison<object?>? SortComparison { get; set; }
    /// <summary>Width in units, kept between MinWidth and MaxWidth. Default 120.</summary>
    public float Width { get => width; set { ValidateWidth(value); width = Math.Clamp(value, minWidth, Math.Max(minWidth, maxWidth)); owner?.InvalidateLayout(); } }
    public float MinWidth { get => minWidth; set { ValidateWidth(value); minWidth = value; Width = width; } }
    public float MaxWidth { get => maxWidth; set { if (float.IsNaN(value) || value <= 0) throw new ArgumentOutOfRangeException(nameof(value)); maxWidth = value; Width = width; } }
    public bool CanResize { get; set; } = true;
    public bool CanSort { get; set; } = true;
    /// <summary>Prevents editing even when <see cref="SetValue"/> is set.</summary>
    public bool IsReadOnly { get; set; }
    public bool IsVisible { get => visible; set { visible = value; owner?.Refresh(); } }
    private bool visible = true;
    public TextAlignment Alignment { get; set; } = TextAlignment.Start;
    /// <summary>The column's current sort, set by the grid.</summary>
    public SortDirection SortDirection { get; internal set; }
    /// <summary>True when cells can be edited: SetValue is set and neither the column nor the grid is read-only.</summary>
    public bool CanEdit => SetValue is not null && !IsReadOnly && owner?.IsReadOnly != true;
    /// <summary>Any value you want to keep with the column.</summary>
    public object? Tag { get; set; }

    internal string Text(object item, CultureInfo culture)
    {
        object? v = value(item);
        if (Formatter is { } f) return f(v);
        if (v is IFormattable formattable) return formattable.ToString(Format, culture);
        return v?.ToString() ?? "";
    }
    internal string Edit(object item, CultureInfo culture)
    {
        object? v = value(item);
        if (EditText is { } f) return f(v);
        return v is IFormattable formattable ? formattable.ToString(null, culture) : v?.ToString() ?? "";
    }
    private static void ValidateWidth(float v) { if (!float.IsFinite(v) || v <= 0) throw new ArgumentOutOfRangeException(nameof(v)); }
}

/// <summary>The columns of a <see cref="DataGrid"/>. A column already in a grid is rejected before it is inserted.</summary>
public sealed class DataGridColumnCollection : ObservableCollection<DataGridColumn>
{
    private readonly DataGrid grid;
    internal DataGridColumnCollection(DataGrid grid) => this.grid = grid;
    private void Validate(DataGridColumn column)
    {
        ArgumentNullException.ThrowIfNull(column);
        if (column.owner is not null) throw new InvalidOperationException("The column already belongs to a grid. Remove it first.");
    }
    protected override void InsertItem(int index, DataGridColumn item) { Validate(item); item.owner = grid; base.InsertItem(index, item); }
    protected override void SetItem(int index, DataGridColumn item)
    {
        var old = this[index];
        if (ReferenceEquals(old, item)) return;
        Validate(item);
        old.owner = null; old.SortDirection = SortDirection.None; item.owner = grid;
        base.SetItem(index, item);
    }
    protected override void RemoveItem(int index) { var old = this[index]; old.owner = null; old.SortDirection = SortDirection.None; base.RemoveItem(index); }
    protected override void ClearItems() { foreach (var c in this) { c.owner = null; c.SortDirection = SortDirection.None; } base.ClearItems(); }
}

/// <summary>The rows of a <see cref="DataGrid"/>: any non-null objects.</summary>
public sealed class DataGridItemCollection : ObservableCollection<object>
{
    internal DataGridItemCollection() { }
    protected override void InsertItem(int index, object item) { ArgumentNullException.ThrowIfNull(item); base.InsertItem(index, item); }
    protected override void SetItem(int index, object item) { ArgumentNullException.ThrowIfNull(item); base.SetItem(index, item); }
}

/// <summary>Arguments for <see cref="DataGrid.CellEditEnding"/>. Set <see cref="Cancel"/> to keep the editor open (for validation).</summary>
public sealed class DataGridCellEditEndingEventArgs(object item, DataGridColumn column, string text)
{
    public object Item { get; } = item;
    public DataGridColumn Column { get; } = column;
    /// <summary>The edited text.</summary>
    public string Text { get; } = text;
    /// <summary>Keep editing instead of committing.</summary>
    public bool Cancel { get; set; }
    /// <summary>Optional message for <see cref="DataGrid.EditError"/> when cancelling.</summary>
    public string? Error { get; set; }
}

/// <summary>
/// Multi-column tabular data. Columns read values from items through delegates, so any object works. Click a header to
/// sort (ascending, descending, unsorted), drag a header edge to resize (double-click it to fit the content), and
/// double-click a cell or press F2 to edit it in place; Enter commits and moves down, Tab commits and moves right, Escape
/// cancels. Rows can be selected singly or with Ctrl/Shift. The header stays fixed while the body scrolls in both
/// directions, and only visible cells are drawn, so large lists stay fast.
/// </summary>
public class DataGrid : Container
{
    private readonly List<int> view = [];
    private bool viewValid;
    private readonly List<object> selected = [];
    private object? currentItem, anchorItem;
    private int currentColumn = -1;
    private DataGridColumn? sortColumn;
    private DataGridSelectionMode selectionMode = DataGridSelectionMode.Extended;
    private TextStyle style = new() { FontSize = 14 }, headerStyle = new() { FontSize = 14, FontWeight = 600 };
    private float rowHeight = 32, headerHeight = 36, disabledOpacity = .45f, scrollX, scrollY;
    private CultureInfo? culture;
    private bool editing;
    private object? editItem;
    private DataGridColumn? editColumn;
    // Pointer state.
    private PointerId? resizePointer, headerPointer, gesturePointer;
    private readonly ScrollBarController bars = new(ScrollDirection.Both);
    private DataGridColumn? resizeColumn, pressedHeader;
    private float resizeStartX, resizeStartWidth, gestureStartX, gestureStartY, gestureScrollX, gestureScrollY;
    private bool gestureScrolling;
    private Point? hover;
    private long lastClickTime, lastEdgeClickTime;
    private (object? Item, int Column) lastClick;
    private DataGridColumn? lastEdgeColumn;

    public DataGrid()
    {
        IsFocusable = true;
        Layout = LayoutMode.Absolute;
        Radii = new CornerRadii(6);
        FocusStroke = new(2, new Color(60, 110, 220));
        Background = Color.White;
        Columns = new DataGridColumnCollection(this);
        Columns.CollectionChanged += ColumnsChanged;
        Items = new DataGridItemCollection();
        Items.CollectionChanged += ItemsChanged;
        Editor = new TextBox { IsVisible = false, Padding = new(9, 2), Radii = new(0), MinWidth = 0 };
        Editor.Editor.VerticalAlignment = TextVerticalAlignment.Center;
        Editor.Submitted += () => { if (editing && CommitEdit()) MoveCurrent(1, 0, false, false); };
        Editor.FocusChanged += () => { if (editing && !Editor.IsFocused && !CommitEdit()) CancelEdit(); };
        Children.Add(Editor);
    }

    // Data.
    /// <summary>The columns, in display order. A column can belong to one grid at a time.</summary>
    public DataGridColumnCollection Columns { get; }
    /// <summary>The rows. Items are any non-null objects; the columns read them.</summary>
    public DataGridItemCollection Items { get; }
    /// <summary>Items in display (sorted) order.</summary>
    public IReadOnlyList<object> VisibleItems { get { EnsureView(); return view.Select(i => Items[i]).ToArray(); } }
    /// <summary>Culture for formatting values and default sorting of strings. Null uses the current culture.</summary>
    public CultureInfo? Culture { get => culture; set { culture = value; Refresh(); } }
    private CultureInfo EffectiveCulture => culture ?? CultureInfo.CurrentCulture;

    // Sorting.
    public DataGridColumn? SortColumn => sortColumn;
    public SortDirection SortDirection => sortColumn?.SortDirection ?? SortDirection.None;
    /// <summary>Clicking a sorted column's header a third time removes the sort. Default true.</summary>
    public bool CanClearSort { get; set; } = true;
    public bool CanUserSortColumns { get; set; } = true;
    public bool CanUserResizeColumns { get; set; } = true;
    public event Action? Sorted;
    /// <summary>Sorts by <paramref name="column"/> (stable). <see cref="SortDirection.None"/> restores the item order.</summary>
    public void Sort(DataGridColumn? column, SortDirection direction)
    {
        if (!Enum.IsDefined(direction)) throw new ArgumentOutOfRangeException(nameof(direction));
        if (column is not null && !Columns.Contains(column)) throw new ArgumentException("The column is not in this grid.", nameof(column));
        if (editing) CommitOrCancel();
        if (sortColumn is not null) sortColumn.SortDirection = SortDirection.None;
        sortColumn = direction == SortDirection.None ? null : column;
        if (sortColumn is not null) sortColumn.SortDirection = direction;
        viewValid = false;
        Sorted?.Invoke();
    }

    // Selection and current cell.
    public DataGridSelectionMode SelectionMode
    {
        get => selectionMode;
        set
        {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            selectionMode = value;
            if (value == DataGridSelectionMode.None && selected.Count > 0) { selected.Clear(); RaiseSelection(); }
            else if (value == DataGridSelectionMode.Single && selected.Count > 1) { selected.RemoveRange(0, selected.Count - 1); RaiseSelection(); }
        }
    }
    /// <summary>The selected item (the last one selected in Extended mode), or null. Assigning selects only it and makes it current.</summary>
    public object? SelectedItem
    {
        get => selected.Count > 0 ? selected[^1] : null;
        set
        {
            if (value is null) { if (selected.Count > 0) { selected.Clear(); RaiseSelection(); } return; }
            if (!Items.Contains(value)) throw new ArgumentException("The item is not in Items.", nameof(value));
            if (selectionMode == DataGridSelectionMode.None) return;
            SelectOnly(value); currentItem = anchorItem = value; if (currentColumn < 0) currentColumn = FirstVisibleColumn(); ScrollIntoView(value);
        }
    }
    public IReadOnlyList<object> SelectedItems => selected.AsReadOnly();
    public event Action? SelectionChanged;
    protected virtual void OnSelectionChanged() { }
    public void SelectAll() { if (selectionMode != DataGridSelectionMode.Extended) return; EnsureView(); selected.Clear(); selected.AddRange(view.Select(i => Items[i])); RaiseSelection(); }
    /// <summary>The item of the current (keyboard) cell, or null.</summary>
    public object? CurrentItem => currentItem;
    /// <summary>The column of the current cell, or null.</summary>
    public DataGridColumn? CurrentColumn => currentColumn >= 0 && currentColumn < Columns.Count ? Columns[currentColumn] : null;
    /// <summary>Makes a cell current, selects its row and scrolls it into view.</summary>
    public void SetCurrentCell(object item, DataGridColumn column)
    {
        if (!Items.Contains(item)) throw new ArgumentException("The item is not in Items.", nameof(item));
        int c = Columns.IndexOf(column);
        if (c < 0) throw new ArgumentException("The column is not in this grid.", nameof(column));
        if (editing) CommitOrCancel();
        currentItem = item; currentColumn = c;
        if (selectionMode != DataGridSelectionMode.None) { anchorItem = item; SelectOnly(item); }
        ScrollIntoView(item, column);
    }

    // Editing.
    /// <summary>Disables editing for every column. Default false.</summary>
    public bool IsReadOnly { get => readOnly; set { readOnly = value; if (value && editing) CancelEdit(); } }
    private bool readOnly;
    public bool IsEditing => editing;
    /// <summary>The in-place text editor. Restyle it freely; the grid positions, shows and focuses it.</summary>
    public TextBox Editor { get; }
    /// <summary>Message from the last rejected edit, or null.</summary>
    public string? EditError { get; private set; }
    public event Action<DataGridCellEditEndingEventArgs>? CellEditEnding;
    /// <summary>Raised after an edit is written to the item.</summary>
    public event Action<object, DataGridColumn>? CellEditEnded;
    /// <summary>Starts editing the current cell. Returns false when there is none or it is read-only.</summary>
    public bool BeginEdit()
    {
        if (editing) return true;
        if (currentItem is null || CurrentColumn is not { CanEdit: true, IsVisible: true } column || !IsInteractable) return false;
        editing = true; editItem = currentItem; editColumn = column; EditError = null;
        ScrollIntoView(currentItem, column);
        Editor.Text = column.Edit(currentItem, EffectiveCulture);
        Editor.Style = style;
        Editor.Stroke = new(1.5f, EditorBorderColor);
        Editor.IsVisible = true;
        PositionEditor();
        RootInput?.Focus(Editor);
        Editor.SelectAll();
        return true;
    }
    /// <summary>Writes the editor text through the column's SetValue. Returns false (and keeps editing) when rejected.</summary>
    public bool CommitEdit()
    {
        if (!editing || editItem is null || editColumn is null) return !editing;
        var args = new DataGridCellEditEndingEventArgs(editItem, editColumn, Editor.Text);
        CellEditEnding?.Invoke(args);
        bool accepted = !args.Cancel && editColumn.SetValue?.Invoke(editItem, Editor.Text) == true;
        if (!accepted)
        {
            EditError = args.Error ?? $"'{Editor.Text}' is not a valid {editColumn.Header}.";
            Editor.Stroke = new(1.5f, InvalidEditBorderColor);
            return false;
        }
        var item = editItem; var column = editColumn;
        EndEdit();
        viewValid = false; // the edited value may change the sort order
        CellEditEnded?.Invoke(item, column);
        return true;
    }
    /// <summary>Closes the editor without changing the item.</summary>
    public void CancelEdit() { if (editing) EndEdit(); }
    private void EndEdit()
    {
        editing = false; editItem = null; editColumn = null;
        Editor.IsVisible = false;
        if (Editor.IsFocused || RootInput?.FocusedWidget is null) RootInput?.Focus(this);
    }
    private void CommitOrCancel() { if (!CommitEdit()) CancelEdit(); }
    private InputManager? RootInput { get { Widget n = this; while (n.Parent is not null) n = n.Parent; return n.RootOwner; } }

    // Appearance.
    public TextStyle Style { get => style; set { ArgumentNullException.ThrowIfNull(value); value.Validate(); style = value; InvalidateLayout(); } }
    public TextStyle HeaderStyle { get => headerStyle; set { ArgumentNullException.ThrowIfNull(value); value.Validate(); headerStyle = value; InvalidateLayout(); } }
    public float RowHeight { get => rowHeight; set { CheckBox.ValidatePositive(value); rowHeight = value; InvalidateLayout(); } }
    public float HeaderHeight { get => headerHeight; set { CheckBox.ValidatePositive(value); headerHeight = value; InvalidateLayout(); } }
    public DataGridGridLines GridLines { get; set; } = DataGridGridLines.Horizontal;
    public Color GridLineColor { get; set; } = new(226, 229, 235);
    public Color HeaderBackground { get; set; } = new(245, 247, 250);
    public Color HeaderHoverBackground { get; set; } = new(234, 238, 245);
    public Color HeaderSeparatorColor { get; set; } = new(210, 214, 222);
    public Color SortIndicatorColor { get; set; } = new(52, 89, 160);
    public Color RowBackground { get; set; } = Color.Transparent;
    /// <summary>Background of every other row. Null disables striping.</summary>
    public Color? AlternatingRowBackground { get; set; } = new(250, 251, 253);
    public Color RowHoverBackground { get; set; } = new(240, 244, 250);
    public Color SelectedRowBackground { get; set; } = new(222, 231, 248);
    public Color? InactiveSelectedRowBackground { get; set; } = new(232, 235, 241);
    public Color? SelectedForeground { get; set; }
    public Color CurrentCellBorderColor { get; set; } = new(60, 110, 220);
    public Color BorderColor { get; set; } = new(200, 205, 214);
    public Color EditorBorderColor { get; set; } = new(60, 110, 220);
    public Color InvalidEditBorderColor { get; set; } = new(205, 50, 50);
    /// <summary>Styles of the built-in scrollbars, the same type <see cref="ScrollContainer"/> uses.</summary>
    public ScrollBarStyle HorizontalScrollBarStyle { get => bars.HorizontalStyle; set => bars.HorizontalStyle = value; }
    public ScrollBarStyle VerticalScrollBarStyle { get => bars.VerticalStyle; set => bars.VerticalStyle = value; }
    /// <summary>Auto (default) shows a scrollbar only when the rows or columns overflow; Always or Hidden.</summary>
    public ScrollBarVisibility HorizontalScrollBarVisibility { get => bars.HorizontalVisibility; set => bars.HorizontalVisibility = value; }
    public ScrollBarVisibility VerticalScrollBarVisibility { get => bars.VerticalVisibility; set => bars.VerticalVisibility = value; }
    /// <summary>Draw the scrollbars over the cells instead of reserving gutters. Default false.</summary>
    public bool OverlayScrollBars { get => bars.Overlay; set => bars.Overlay = value; }
    /// <summary>Current scrollbar geometry and state in local coordinates.</summary>
    public ScrollBarInfo HorizontalScrollBar { get { _ = Body; return bars.Info(ScrollAxis.Horizontal); } }
    public ScrollBarInfo VerticalScrollBar { get { _ = Body; return bars.Info(ScrollAxis.Vertical); } }
    /// <summary>Override to draw the scrollbars yourself; the built-in geometry and input are kept.</summary>
    protected virtual void DrawScrollBar(DrawingContext context, ScrollBarInfo bar) => ScrollBarController.DrawDefault(context, bar, bars.StyleOf(bar.Axis));
    /// <summary>Shown when there are no items. Empty shows nothing.</summary>
    public string EmptyText { get; set; } = "No items";
    public Color EmptyTextColor { get; set; } = new(130, 136, 148);
    public float DisabledOpacity { get => disabledOpacity; set { if (!float.IsFinite(value) || value < 0 || value > 1) throw new ArgumentOutOfRangeException(nameof(value)); disabledOpacity = value; } }
    public float HorizontalOffset { get => scrollX; set { if (!float.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value)); scrollX = Math.Clamp(value, 0, MaxScrollX); } }
    public float VerticalOffset { get => scrollY; set { if (!float.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value)); scrollY = Math.Clamp(value, 0, MaxScrollY); } }

    /// <summary>Draws one cell's content inside <paramref name="bounds"/> (already inset). Override for icons, progress bars or colors.</summary>
    protected virtual void DrawCell(DrawingContext context, object item, DataGridColumn column, Rect bounds, DataGridCellState state)
    {
        Color fg = state.HasFlag(DataGridCellState.RowSelected) && SelectedForeground is { } s ? s : style.Foreground;
        if (!IsInteractable) fg = Fade(fg);
        context.DrawText(column.Text(item, EffectiveCulture), bounds, style with { Foreground = fg }, Options(column.Alignment));
    }
    /// <summary>Draws a header's caption inside <paramref name="bounds"/> (the sort arrow is drawn separately).</summary>
    protected virtual void DrawHeader(DrawingContext context, DataGridColumn column, Rect bounds)
        => context.DrawText(column.Header, bounds, IsInteractable ? headerStyle : headerStyle with { Foreground = Fade(headerStyle.Foreground) }, Options(column.Alignment));
    private static TextOptions Options(TextAlignment alignment) => new() { Wrapping = TextWrapping.None, VerticalAlignment = TextVerticalAlignment.Center, Alignment = alignment };

    /// <summary>Scrolls so the item's row (and the column, when given) is visible.</summary>
    public void ScrollIntoView(object item, DataGridColumn? column = null)
    {
        EnsureView();
        int row = ViewIndexOf(item);
        Rect body = Body;
        float viewH = body.Height > 0 ? body.Height : rowHeight * 8, viewW = body.Width > 0 ? body.Width : 400;
        if (row >= 0)
        {
            float top = row * rowHeight;
            if (top < scrollY) scrollY = top; else if (top + rowHeight > scrollY + viewH) scrollY = top + rowHeight - viewH;
        }
        if (column is not null && column.IsVisible)
        {
            float left = ColumnLeft(column), right = left + column.Width;
            if (left < scrollX) scrollX = left; else if (right > scrollX + viewW) scrollX = Math.Min(left, right - viewW);
        }
        scrollY = Math.Clamp(scrollY, 0, Math.Max(0, view.Count * rowHeight - viewH));
        scrollX = Math.Clamp(scrollX, 0, Math.Max(0, TotalWidth - viewW));
        if (editing) PositionEditor();
    }
    /// <summary>Sets the column's width to fit its header and the widest of its (first 2,000) cells.</summary>
    public void AutoSizeColumn(DataGridColumn column)
    {
        if (!Columns.Contains(column)) throw new ArgumentException("The column is not in this grid.", nameof(column));
        float width = TextMetrics.Measure(column.Header.Length > 0 ? column.Header : " ", headerStyle).Width + 30;
        foreach (var item in Items.Take(2000)) width = Math.Max(width, TextMetrics.Measure(column.Text(item, EffectiveCulture) is { Length: > 0 } t ? t : " ", style).Width + 20);
        column.Width = width;
    }

    // Structure.
    internal void Refresh() { viewValid = false; InvalidateLayout(); }
    private Color Fade(Color c) => c with { A = (byte)Math.Round(c.A * disabledOpacity) };
    private void ColumnsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (sortColumn is not null && !Columns.Contains(sortColumn)) { sortColumn.SortDirection = SortDirection.None; sortColumn = null; }
        if (editing && (editColumn is null || !Columns.Contains(editColumn))) CancelEdit();
        currentColumn = Math.Min(currentColumn, Columns.Count - 1);
        Refresh();
    }
    private void ItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        viewValid = false;
        if (editing && (editItem is null || !Items.Contains(editItem))) CancelEdit();
        if (currentItem is not null && !Items.Contains(currentItem)) currentItem = null;
        if (anchorItem is not null && !Items.Contains(anchorItem)) anchorItem = null;
        int before = selected.Count;
        selected.RemoveAll(i => !Items.Contains(i));
        if (selected.Count != before) RaiseSelection();
        InvalidateLayout();
    }
    private void EnsureView()
    {
        if (viewValid) return;
        view.Clear();
        for (int i = 0; i < Items.Count; i++) view.Add(i);
        if (sortColumn is { } column && Columns.Contains(column))
        {
            var comparison = column.SortComparison ?? DefaultCompare;
            var keys = Items.Select(item => column.Value(item)).ToArray();
            int sign = column.SortDirection == SortDirection.Descending ? -1 : 1;
            // List.Sort is unstable; break ties by original index.
            view.Sort((a, b) => { int c = comparison(keys[a], keys[b]) * sign; return c != 0 ? c : a.CompareTo(b); });
        }
        viewValid = true;
    }
    private int DefaultCompare(object? a, object? b)
    {
        if (a is null || b is null) return a is null ? (b is null ? 0 : -1) : 1;
        if (a is string sa && b is string sb) return EffectiveCulture.CompareInfo.Compare(sa, sb, CompareOptions.IgnoreCase);
        if (IsNumber(a) && IsNumber(b)) return Convert.ToDouble(a, CultureInfo.InvariantCulture).CompareTo(Convert.ToDouble(b, CultureInfo.InvariantCulture));
        if (a.GetType() == b.GetType() && a is IComparable ca) return ca.CompareTo(b);
        return EffectiveCulture.CompareInfo.Compare(a.ToString(), b.ToString(), CompareOptions.IgnoreCase);
        static bool IsNumber(object o) => o is sbyte or byte or short or ushort or int or uint or long or ulong or float or double or decimal;
    }
    private int ViewIndexOf(object? item)
    {
        if (item is null) return -1;
        EnsureView();
        for (int i = 0; i < view.Count; i++) if (Equals(Items[view[i]], item)) return i;
        return -1;
    }
    private void SelectOnly(object item)
    {
        if (selected.Count == 1 && Equals(selected[0], item)) return;
        selected.Clear(); selected.Add(item); RaiseSelection();
    }
    private void RaiseSelection() { OnSelectionChanged(); SelectionChanged?.Invoke(); }

    // Geometry.
    private IEnumerable<DataGridColumn> VisibleColumns => Columns.Where(c => c.IsVisible);
    private int FirstVisibleColumn() { for (int i = 0; i < Columns.Count; i++) if (Columns[i].IsVisible) return i; return -1; }
    private float TotalWidth => VisibleColumns.Sum(c => c.Width);
    private float ColumnLeft(DataGridColumn column) { float x = 0; foreach (var c in VisibleColumns) { if (ReferenceEquals(c, column)) return x; x += c.Width; } return x; }
    private Rect Content => ContentBounds;
    private Rect Header => new(Content.X, Content.Y, Content.Width, headerHeight);
    private Rect BodyArea => new(Content.X, Content.Y + headerHeight, Content.Width, Math.Max(0, Content.Height - headerHeight));
    /// <summary>The cell viewport: the area below the header minus the scrollbar gutters.</summary>
    private Rect Body
    {
        get
        {
            EnsureView();
            Rect v = bars.Layout(BodyArea, new(TotalWidth, view.Count * rowHeight));
            bars.Offset = new(scrollX, scrollY);
            return v;
        }
    }
    private float MaxScrollX => Math.Max(0, TotalWidth - Body.Width);
    private float MaxScrollY { get { EnsureView(); return Math.Max(0, view.Count * rowHeight - Body.Height); } }
    /// <summary>Local rectangle of a cell, or an empty rectangle when the item or column is not shown.</summary>
    public Rect GetCellBounds(object item, DataGridColumn column)
    {
        int row = ViewIndexOf(item);
        if (row < 0 || !column.IsVisible || !Columns.Contains(column)) return default;
        Rect body = Body;
        return new(body.X + ColumnLeft(column) - scrollX, body.Y + row * rowHeight - scrollY, column.Width, rowHeight);
    }
    /// <summary>Local rectangle of a column header, or an empty rectangle.</summary>
    public Rect GetHeaderBounds(DataGridColumn column) => column.IsVisible && Columns.Contains(column) ? new(Header.X + ColumnLeft(column) - scrollX, Header.Y, column.Width, headerHeight) : default;
    private DataGridColumn? ColumnAt(float x)
    {
        float left = Content.X - scrollX;
        foreach (var c in VisibleColumns) { if (x >= left && x < left + c.Width) return c; left += c.Width; }
        return null;
    }
    private DataGridColumn? ResizeEdgeAt(Point p)
    {
        if (!CanUserResizeColumns || !Header.Contains(p)) return null;
        float right = Content.X - scrollX;
        foreach (var c in VisibleColumns) { right += c.Width; if (Math.Abs(p.X - right) <= 4 && c.CanResize) return c; }
        return null;
    }
    internal override Rect? ChildrenClip => Body;
    private void PositionEditor()
    {
        if (!editing || editItem is null || editColumn is null) return;
        Rect cell = GetCellBounds(editItem, editColumn);
        if (cell.Width <= 0) { Editor.Arrange(new(-10000, -10000, 0, 0)); return; }
        Editor.Measure(new(cell.Width, cell.Height));
        Editor.Arrange(cell);
    }

    // Layout and drawing.
    protected override Size MeasureContent(Size available)
    {
        EnsureView();
        Editor.Measure(new(Math.Max(0, available.Width), rowHeight));
        return new(Math.Max(200, TotalWidth), headerHeight + rowHeight * Math.Clamp(view.Count, 3, 10));
    }
    protected override void ArrangeContent(Rect contentBounds) => PositionEditor();

    public override void Draw(DrawingContext context)
    {
        EnsureView();
        scrollX = Math.Clamp(scrollX, 0, MaxScrollX); scrollY = Math.Clamp(scrollY, 0, MaxScrollY);
        bool enabled = IsInteractable;
        Rect box = new(0, 0, ActualWidth, ActualHeight);
        context.FillRectangle(box, enabled ? Background : Fade(Background), Radii);
        Rect header = Header, body = Body;
        var columns = VisibleColumns.ToArray();
        // Body.
        using (context.PushClip(body))
        {
            int first = Math.Max(0, (int)(scrollY / rowHeight)), last = Math.Min(view.Count - 1, (int)((scrollY + body.Height) / rowHeight));
            for (int r = first; r <= last; r++)
            {
                object item = Items[view[r]];
                Rect row = new(body.X, body.Y + r * rowHeight - scrollY, body.Width, rowHeight);
                bool isSelected = selected.Contains(item), isHovered = enabled && hover is { } h && body.Contains(h) && row.Contains(h);
                Color back = isSelected ? (IsFocusWithin || InactiveSelectedRowBackground is null ? SelectedRowBackground : InactiveSelectedRowBackground.Value)
                    : isHovered ? RowHoverBackground : r % 2 == 1 && AlternatingRowBackground is { } alt ? alt : RowBackground;
                if (back.A > 0) context.FillRectangle(row, back);
                float x = body.X - scrollX;
                foreach (var column in columns)
                {
                    Rect cell = new(x, row.Y, column.Width, rowHeight);
                    x += column.Width;
                    if (cell.X + cell.Width < body.X || cell.X > body.X + body.Width) continue;
                    if (editing && Equals(item, editItem) && ReferenceEquals(column, editColumn)) continue;
                    var state = DataGridCellState.None;
                    if (isSelected) state |= DataGridCellState.RowSelected;
                    if (isHovered) state |= DataGridCellState.RowHovered;
                    if (r % 2 == 1) state |= DataGridCellState.Alternate;
                    if (!column.CanEdit) state |= DataGridCellState.ReadOnly;
                    bool current = Equals(item, currentItem) && CurrentColumn == column;
                    if (current) state |= DataGridCellState.Current;
                    using (context.PushClip(cell)) DrawCell(context, item, column, new(cell.X + 10, cell.Y, Math.Max(0, cell.Width - 20), cell.Height), state);
                    if (current && IsFocused) context.StrokeRectangle(new(cell.X + 1, cell.Y + 1, cell.Width - 2, cell.Height - 2), CurrentCellBorderColor, new CornerRadii(0), 1.5f);
                }
                if (GridLines.HasFlag(DataGridGridLines.Horizontal)) context.FillRectangle(new(body.X, row.Y + rowHeight - 1, Math.Min(body.Width, TotalWidth - scrollX), 1), GridLineColor);
            }
            if (GridLines.HasFlag(DataGridGridLines.Vertical))
            {
                float x = body.X - scrollX, height = Math.Min(body.Height, view.Count * rowHeight - scrollY);
                foreach (var column in columns) { x += column.Width; context.FillRectangle(new(x - 1, body.Y, 1, height), GridLineColor); }
            }
            if (view.Count == 0 && EmptyText.Length > 0)
                context.DrawText(EmptyText, body, style with { Foreground = EmptyTextColor }, new TextOptions { Wrapping = TextWrapping.None, Alignment = TextAlignment.Center, VerticalAlignment = TextVerticalAlignment.Center });
        }
        // Header.
        using (context.PushClip(header))
        {
            context.FillRectangle(header, HeaderBackground, new CornerRadii(Radii.TopLeft, Radii.TopRight, 0, 0));
            float x = header.X - scrollX;
            foreach (var column in columns)
            {
                Rect cell = new(x, header.Y, column.Width, headerHeight);
                x += column.Width;
                if (cell.X + cell.Width < header.X || cell.X > header.X + header.Width) continue;
                if (enabled && hover is { } h && cell.Contains(h) && column.CanSort && CanUserSortColumns && ResizeEdgeAt(h) is null) context.FillRectangle(cell, HeaderHoverBackground);
                float arrow = column.SortDirection == SortDirection.None ? 0 : 14;
                using (context.PushClip(cell)) DrawHeader(context, column, new(cell.X + 10, cell.Y, Math.Max(0, cell.Width - 20 - arrow), cell.Height));
                if (arrow > 0)
                {
                    float cx = cell.X + cell.Width - 14, cy = cell.Y + cell.Height / 2;
                    ComboBox.DrawChevron(context, cx, cy, 8, enabled ? SortIndicatorColor : Fade(SortIndicatorColor), column.SortDirection == SortDirection.Ascending);
                }
                context.FillRectangle(new(cell.X + cell.Width - 1, cell.Y + 8, 1, cell.Height - 16), HeaderSeparatorColor);
            }
            context.FillRectangle(new(header.X, header.Y + headerHeight - 1, header.Width, 1), HeaderSeparatorColor);
        }
        _ = Body;
        bars.Draw(context, DrawScrollBar);
        context.StrokeRectangle(new(.5f, .5f, box.Width - 1, box.Height - 1), BorderColor, Radii, 1);
        if (editing) PositionEditor();
    }
    private bool IsFocusWithin => IsFocused || Editor.IsFocused;

    // Pointer input.
    protected override void OnPointerInput(PointerEvent e)
    {
        base.OnPointerInput(e);
        if (ReferenceEquals(e.Source, Editor)) return;
        Point p = e.Position;
        _ = Body;
        if (gesturePointer != e.PointerId && resizePointer != e.PointerId && headerPointer != e.PointerId && (e.Kind != PointerEventKind.Down || IsInteractable) && bars.HandlePointer(e))
        {
            scrollX = bars.Offset.X; scrollY = bars.Offset.Y;
            if (editing) PositionEditor();
            e.Handled = true; return;
        }
        switch (e.Kind)
        {
            case PointerEventKind.Move: PointerMove(e, p); break;
            case PointerEventKind.Leave: hover = null; if (resizePointer is null) Cursor = null; break;
            case PointerEventKind.Down when e.Button == PointerButton.Primary && IsInteractable: PointerDown(e, p); break;
            case PointerEventKind.Up: PointerUp(e, p); break;
            case PointerEventKind.Cancel: resizePointer = headerPointer = gesturePointer = null; gestureScrolling = false; break;
            case PointerEventKind.Wheel:
            {
                bool horizontal = e.WheelDelta.X != 0 || e.Modifiers.HasFlag(KeyModifiers.Shift);
                float delta = e.WheelDelta.X != 0 ? e.WheelDelta.X : e.WheelDelta.Y;
                if (horizontal && MaxScrollX > 0) { scrollX = Math.Clamp(scrollX - delta * 40, 0, MaxScrollX); e.Handled = true; }
                else if (!horizontal && MaxScrollY > 0) { scrollY = Math.Clamp(scrollY - delta * rowHeight * 3, 0, MaxScrollY); e.Handled = true; }
                if (editing) PositionEditor();
                break;
            }
        }
    }
    private void PointerMove(PointerEvent e, Point p)
    {
        if (resizePointer == e.PointerId && resizeColumn is not null)
        {
            resizeColumn.Width = Math.Max(1, resizeStartWidth + p.X - resizeStartX);
            if (editing) PositionEditor();
            e.Handled = true; return;
        }
        if (gesturePointer == e.PointerId)
        {
            float dx = p.X - gestureStartX, dy = p.Y - gestureStartY;
            if (!gestureScrolling && e.DeviceKind != PointerDeviceKind.Mouse && Math.Max(Math.Abs(dx), Math.Abs(dy)) >= 6) gestureScrolling = true;
            if (gestureScrolling) { scrollX = Math.Clamp(gestureScrollX - dx, 0, MaxScrollX); scrollY = Math.Clamp(gestureScrollY - dy, 0, MaxScrollY); if (editing) PositionEditor(); e.Handled = true; return; }
        }
        hover = e.DeviceKind == PointerDeviceKind.Touch ? null : p;
        Cursor = ResizeEdgeAt(p) is not null ? Swealium.Input.Cursor.EastWestResize : null;
    }
    private void PointerDown(PointerEvent e, Point p)
    {
        e.Handled = true;
        if (ResizeEdgeAt(p) is { } edge)
        {
            long now = Stopwatch.GetTimestamp();
            bool twice = e.ClickCount >= 2 || (e.ClickCount == 0 && ReferenceEquals(lastEdgeColumn, edge) && lastEdgeClickTime != 0 && Stopwatch.GetElapsedTime(lastEdgeClickTime, now).TotalMilliseconds <= 500);
            lastEdgeColumn = twice ? null : edge; lastEdgeClickTime = twice ? 0 : now;
            if (twice) { AutoSizeColumn(edge); return; }
            resizePointer = e.PointerId; resizeColumn = edge; resizeStartX = p.X; resizeStartWidth = edge.Width; return;
        }
        if (Header.Contains(p)) { headerPointer = e.PointerId; pressedHeader = ColumnAt(p.X); return; }
        if (editing) CommitOrCancel();
        gesturePointer = e.PointerId; gestureStartX = p.X; gestureStartY = p.Y; gestureScrollX = scrollX; gestureScrollY = scrollY; gestureScrolling = false;
        // Mouse presses select immediately; touch waits for the release so a scroll does not select.
        if (e.DeviceKind == PointerDeviceKind.Mouse) ClickCell(e, p);
    }
    private void PointerUp(PointerEvent e, Point p)
    {
        if (resizePointer == e.PointerId) { resizePointer = null; resizeColumn = null; e.Handled = true; return; }
        if (headerPointer == e.PointerId)
        {
            headerPointer = null; e.Handled = true;
            if (pressedHeader is { CanSort: true } column && CanUserSortColumns && ReferenceEquals(ColumnAt(p.X), column) && Header.Contains(p))
                Sort(column, column.SortDirection switch { SortDirection.None => SortDirection.Ascending, SortDirection.Ascending => SortDirection.Descending, _ => CanClearSort ? SortDirection.None : SortDirection.Ascending });
            pressedHeader = null; return;
        }
        if (gesturePointer == e.PointerId)
        {
            bool scrolled = gestureScrolling;
            gesturePointer = null; gestureScrolling = false; e.Handled = true;
            if (!scrolled && e.DeviceKind != PointerDeviceKind.Mouse) ClickCell(e, p);
        }
    }
    private void ClickCell(PointerEvent e, Point p)
    {
        Rect body = Body;
        if (!body.Contains(p)) return;
        EnsureView();
        int row = (int)Math.Floor((p.Y - body.Y + scrollY) / rowHeight);
        if (row < 0 || row >= view.Count) return;
        var column = ColumnAt(p.X);
        object item = Items[view[row]];
        int columnIndex = column is null ? currentColumn : Columns.IndexOf(column);
        long now = Stopwatch.GetTimestamp();
        bool twice = e.ClickCount >= 2 || (e.ClickCount == 0 && Equals(lastClick.Item, item) && lastClick.Column == columnIndex && lastClickTime != 0 && Stopwatch.GetElapsedTime(lastClickTime, now).TotalMilliseconds <= 500);
        lastClick = twice ? (null, -1) : (item, columnIndex); lastClickTime = twice ? 0 : now;
        currentItem = item; currentColumn = columnIndex;
        RootInput?.Focus(this);
        if (selectionMode != DataGridSelectionMode.None)
        {
            bool control = (e.Modifiers & (KeyModifiers.Control | KeyModifiers.Super)) != 0, shift = e.Modifiers.HasFlag(KeyModifiers.Shift);
            if (selectionMode == DataGridSelectionMode.Extended && shift && anchorItem is not null) SelectRange(anchorItem, item, control);
            else if (selectionMode == DataGridSelectionMode.Extended && control) { if (!selected.Remove(item)) selected.Add(item); anchorItem = item; RaiseSelection(); }
            else { anchorItem = item; SelectOnly(item); }
        }
        if (twice) BeginEdit();
    }
    private void SelectRange(object from, object to, bool keep)
    {
        int a = ViewIndexOf(from), b = ViewIndexOf(to);
        if (a < 0 || b < 0) { SelectOnly(to); return; }
        if (!keep) selected.Clear();
        for (int i = Math.Min(a, b); i <= Math.Max(a, b); i++) { var it = Items[view[i]]; if (!selected.Contains(it)) selected.Add(it); }
        selected.Remove(to); selected.Add(to);
        RaiseSelection();
    }

    // Keyboard input.
    protected override void OnKeyboardInput(KeyEvent e)
    {
        if (!e.IsDown || !IsInteractable) return;
        if (editing)
        {
            // The editor handles text keys; the grid handles leaving it.
            switch (e.Key)
            {
                case Key.Escape: CancelEdit(); e.Handled = true; break;
                case Key.Tab: if (CommitEdit()) MoveCurrent(0, e.Modifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1, false, true); e.Handled = true; break;
            }
            return;
        }
        if (ReferenceEquals(e.Source, Editor)) return;
        bool control = (e.Modifiers & (KeyModifiers.Control | KeyModifiers.Super)) != 0, shift = e.Modifiers.HasFlag(KeyModifiers.Shift);
        EnsureView();
        int page = Math.Max(1, (int)(Body.Height / rowHeight) - 1);
        switch (e.Key)
        {
            case Key.Down: MoveCurrent(1, 0, shift, false); break;
            case Key.Up: MoveCurrent(-1, 0, shift, false); break;
            case Key.Right: MoveCurrent(0, 1, shift, false); break;
            case Key.Left: MoveCurrent(0, -1, shift, false); break;
            case Key.PageDown: MoveCurrent(page, 0, shift, false); break;
            case Key.PageUp: MoveCurrent(-page, 0, shift, false); break;
            case Key.Home when control: MoveCurrent(-view.Count, 0, shift, false); break;
            case Key.End when control: MoveCurrent(view.Count, 0, shift, false); break;
            case Key.Home: MoveCurrent(0, -Columns.Count, false, false); break;
            case Key.End: MoveCurrent(0, Columns.Count, false, false); break;
            case Key.Tab:
                // Tab walks cells and leaves the grid at the ends.
                if (!MoveCurrent(0, shift ? -1 : 1, false, true)) return;
                break;
            case Key.F2: if (!BeginEdit()) return; break;
            case Key.Enter: MoveCurrent(shift ? -1 : 1, 0, false, false); break;
            case Key.Space when control && selectionMode == DataGridSelectionMode.Extended && currentItem is not null:
                if (!selected.Remove(currentItem)) selected.Add(currentItem); RaiseSelection(); break;
            case Key.A when control: SelectAll(); break;
            case Key.C when control: CopySelection(); break;
            default: return;
        }
        e.Handled = true;
    }
    /// <summary>Moves the current cell. With <paramref name="wrap"/>, columns wrap to the next or previous row and false is returned at the grid's ends.</summary>
    private bool MoveCurrent(int rows, int columns, bool extend, bool wrap)
    {
        EnsureView();
        if (view.Count == 0) return false;
        int row = Math.Max(0, ViewIndexOf(currentItem));
        int[] visible = Enumerable.Range(0, Columns.Count).Where(i => Columns[i].IsVisible).ToArray();
        if (visible.Length == 0) return false;
        int col = Math.Max(0, Array.IndexOf(visible, currentColumn));
        if (currentItem is null) { row = 0; col = 0; rows = 0; columns = 0; }
        col += columns;
        if (wrap)
        {
            if (col >= visible.Length) { if (row + 1 >= view.Count) return false; row++; col = 0; }
            else if (col < 0) { if (row == 0) return false; row--; col = visible.Length - 1; }
        }
        row = Math.Clamp(row + rows, 0, view.Count - 1);
        col = Math.Clamp(col, 0, visible.Length - 1);
        object item = Items[view[row]];
        currentItem = item; currentColumn = visible[col];
        if (selectionMode != DataGridSelectionMode.None)
        {
            if (extend && selectionMode == DataGridSelectionMode.Extended && anchorItem is not null) SelectRange(anchorItem, item, false);
            else { anchorItem = item; SelectOnly(item); }
        }
        ScrollIntoView(item, Columns[currentColumn]);
        return true;
    }
    /// <summary>Copies the selected rows (in display order) as tab-separated text, with a header line.</summary>
    public void CopySelection()
    {
        EnsureView();
        var columns = VisibleColumns.ToArray();
        if (selected.Count == 0 || columns.Length == 0) return;
        var text = new StringBuilder();
        text.AppendLine(string.Join('\t', columns.Select(c => c.Header)));
        foreach (int i in view) if (selected.Contains(Items[i])) text.AppendLine(string.Join('\t', columns.Select(c => c.Text(Items[i], EffectiveCulture).Replace('\t', ' ').Replace('\n', ' '))));
        Clipboard.SetText(text.ToString().TrimEnd('\r', '\n'));
    }

    internal override AccessibilityRole DefaultAccessibilityRole => AccessibilityRole.Table;
    internal override string? DefaultAccessibilityValue => currentItem is not null && CurrentColumn is { } c ? $"{c.Header}: {c.Text(currentItem, EffectiveCulture)}" : null;
}
