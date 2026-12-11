using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Swealium.Accessibility;
using Swealium.Graphics;
using Swealium.Input;
using Swealium.UI.Effects;
namespace Swealium.UI;

/// <summary>How a <see cref="ComboBox"/> item is being drawn.</summary>
[Flags]
public enum ComboBoxItemState
{
    None = 0,
    /// <summary>The pointer is over the item, or the keyboard highlight is on it.</summary>
    Highlighted = 1,
    Selected = 2,
    Disabled = 4,
    /// <summary>The item is drawn in the closed field rather than the drop-down list.</summary>
    InField = 8,
}

/// <summary>
/// A drop-down list for choosing one item. The closed field shows the selected item (or <see cref="PlaceholderText"/>);
/// clicking it, Alt+Down, F4, Enter or Space opens the list in a <see cref="Popup"/>. While closed, the arrow keys change
/// the selection directly; while open they move a highlight that Enter or a click commits and Escape discards. Typing
/// letters jumps to the next item starting with them. Items are any objects; <see cref="ItemText"/> turns them into
/// text, and <see cref="DrawItem"/> can be overridden to draw them differently.
/// </summary>
public class ComboBox : Widget
{
    private readonly Popup popup = new() { MatchAnchorSize = true };
    private readonly DropDownList list;
    private readonly DropShadow shadow = new() { Radius = new(10, 10), Offset = new(0, 4), Color = new(0, 0, 0, 70) };
    private int selectedIndex = -1, highlightedIndex = -1;
    private string placeholder = "";
    private TextStyle style = new();
    private Func<object?, string> itemText = DefaultItemText;
    private Func<object?, bool>? itemEnabled;
    private float itemHeight = 32, maxDropDownHeight = 320, chevronSize = 10, disabledOpacity = .45f;
    private readonly PressTracker press;
    private string typeAhead = "";
    private long typeAheadTime;

    public ComboBox()
    {
        press = new(this);
        IsFocusable = true;
        Padding = new Thickness(10, 6);
        Radii = new CornerRadii(4);
        MinWidth = 120;
        FocusStroke = new(2, new Color(60, 110, 220));
        Cursor = Swealium.Input.Cursor.Pointer;
        var items = new ObservableCollection<object?>();
        items.CollectionChanged += ItemsChanged;
        Items = items;
        list = new(this);
        list.Effects.Add(shadow);
        popup.Content = list;
        popup.Closed += reason => { list.ResetScrollGesture(); OnDropDownClosed(); DropDownClosed?.Invoke(); };
    }

    // Items and selection.
    /// <summary>The choices. Null items are allowed and shown as empty text.</summary>
    public ObservableCollection<object?> Items { get; }
    /// <summary>Turns an item into the text drawn for it, used for type-ahead and accessibility. Default: ToString().</summary>
    public Func<object?, string> ItemText { get => itemText; set { itemText = value ?? throw new ArgumentNullException(nameof(value)); InvalidateLayout(); } }
    /// <summary>Optional filter for items that cannot be chosen. Disabled items are drawn faded and skipped by the keyboard.</summary>
    public Func<object?, bool>? IsItemEnabled { get => itemEnabled; set { itemEnabled = value; if (selectedIndex >= 0 && !ItemEnabled(selectedIndex)) SelectedIndex = -1; } }
    /// <summary>Index of the selected item, or -1 for none. Changes raise <see cref="SelectionChanged"/>.</summary>
    public int SelectedIndex
    {
        get => selectedIndex;
        set
        {
            if (value < -1 || value >= Items.Count) throw new ArgumentOutOfRangeException(nameof(value));
            if (value == selectedIndex) return;
            int old = selectedIndex;
            selectedIndex = value;
            OnSelectionChanged(old, value);
            SelectionChanged?.Invoke();
        }
    }
    /// <summary>The selected item, or null. Assigning an item that is not in <see cref="Items"/> clears the selection.</summary>
    public object? SelectedItem { get => selectedIndex >= 0 ? Items[selectedIndex] : null; set => SelectedIndex = Items.IndexOf(value); }
    /// <summary>Text of the selected item, or an empty string.</summary>
    public string SelectedText => selectedIndex >= 0 ? itemText(Items[selectedIndex]) : "";
    public event Action? SelectionChanged;
    protected virtual void OnSelectionChanged(int oldIndex, int newIndex) { }

    // Drop-down.
    /// <summary>Opens or closes the drop-down list. Opening needs the combo box to be in a window (or input tree).</summary>
    public bool IsDropDownOpen
    {
        get => popup.IsOpen;
        set { if (value) OpenDropDown(); else CloseDropDown(false); }
    }
    public event Action? DropDownOpened;
    public event Action? DropDownClosed;
    protected virtual void OnDropDownOpened() { }
    protected virtual void OnDropDownClosed() { }
    /// <summary>Item under the keyboard highlight while the list is open, or -1.</summary>
    public int HighlightedIndex => popup.IsOpen ? highlightedIndex : -1;
    /// <summary>Tallest the list grows before it scrolls. Default 320.</summary>
    public float MaxDropDownHeight { get => maxDropDownHeight; set { CheckBox.ValidatePositive(value); maxDropDownHeight = value; list.InvalidateLayout(); } }
    public float ItemHeight { get => itemHeight; set { CheckBox.ValidatePositive(value); itemHeight = value; list.InvalidateLayout(); } }
    /// <summary>Which side the list opens on when it fits. Default Bottom.</summary>
    public PopupPlacement DropDownPlacement { get => popup.Placement; set => popup.Placement = value; }
    /// <summary>Space between the field and the list. Default 4.</summary>
    public float DropDownSpacing { get => popup.Spacing; set => popup.Spacing = value; }
    /// <summary>The list's shadow. Set its Color to transparent, or remove it from DropDownEffects, to draw none.</summary>
    public DropShadow DropDownShadow => shadow;
    /// <summary>Effects applied to the drop-down list, including <see cref="DropDownShadow"/>.</summary>
    public WidgetEffectCollection DropDownEffects => list.Effects;
    public CornerRadii DropDownRadii { get => list.Radii; set => list.Radii = value; }
    public Thickness DropDownPadding { get => list.Padding; set => list.Padding = value; }

    // Text and colors.
    /// <summary>Shown in the field while nothing is selected.</summary>
    public string PlaceholderText { get => placeholder; set { ArgumentNullException.ThrowIfNull(value); placeholder = value; InvalidateLayout(); } }
    public TextStyle Style { get => style; set { ArgumentNullException.ThrowIfNull(value); value.Validate(); style = value; InvalidateLayout(); list.InvalidateLayout(); } }
    public Color Foreground { get => Style.Foreground; set => Style = Style with { Foreground = value }; }
    public float FontSize { get => Style.FontSize; set { CheckBox.ValidatePositive(value); Style = Style with { FontSize = value }; } }
    public Color PlaceholderColor { get; set; } = new(120, 126, 138);
    public Color Background { get; set; } = Color.White;
    public Color HoverBackground { get; set; } = new(245, 247, 251);
    public Color PressedBackground { get; set; } = new(232, 237, 246);
    public Color BorderColor { get; set; } = new(170, 176, 188);
    public Color HoverBorderColor { get; set; } = new(120, 130, 150);
    public float BorderThickness { get => borderThickness; set { CheckBox.ValidateNonNegative(value); borderThickness = value; } }
    private float borderThickness = 1;
    public Color ChevronColor { get; set; } = new(70, 76, 88);
    public float ChevronSize { get => chevronSize; set { CheckBox.ValidatePositive(value); chevronSize = value; InvalidateLayout(); } }
    public Color DropDownBackground { get; set; } = Color.White;
    public Color DropDownBorderColor { get; set; } = new(200, 205, 214);
    public Color ItemHoverBackground { get; set; } = new(236, 240, 248);
    public Color SelectedItemBackground { get; set; } = new(222, 231, 248);
    /// <summary>Accent bar drawn at the start of the selected item. Transparent hides it.</summary>
    public Color SelectionIndicatorColor { get; set; } = new(52, 89, 160);
    public Color? SelectedItemForeground { get; set; }
    private readonly ScrollBarController dropDownBars = new(ScrollDirection.Vertical);
    /// <summary>The drop-down list's scrollbar: the same built-in scrollbar and style type as <see cref="ScrollContainer"/>.</summary>
    public ScrollBarStyle DropDownScrollBarStyle { get => dropDownBars.VerticalStyle; set => dropDownBars.VerticalStyle = value; }
    /// <summary>Auto (default) shows the list's scrollbar only when the items overflow.</summary>
    public ScrollBarVisibility DropDownScrollBarVisibility { get => dropDownBars.VerticalVisibility; set => dropDownBars.VerticalVisibility = value; }
    /// <summary>Draw the list's scrollbar over the items instead of reserving a gutter. Default false.</summary>
    public bool OverlayDropDownScrollBar { get => dropDownBars.Overlay; set => dropDownBars.Overlay = value; }
    /// <summary>Override to draw the drop-down list's scrollbar yourself; built-in geometry and input are kept.</summary>
    protected virtual void DrawScrollBar(DrawingContext context, ScrollBarInfo bar) => ScrollBarController.DrawDefault(context, bar, dropDownBars.StyleOf(bar.Axis));
    public float DisabledOpacity { get => disabledOpacity; set { if (!float.IsFinite(value) || value < 0 || value > 1) throw new ArgumentOutOfRangeException(nameof(value)); disabledOpacity = value; } }
    public bool IsPressed => press.IsPressed;

    /// <summary>
    /// Draws one item's content (not its background) inside <paramref name="bounds"/>, both in the list and in the closed
    /// field. Override to show icons, two lines or swatches; call the base method to keep the default text.
    /// </summary>
    protected virtual void DrawItem(DrawingContext context, object? item, int index, Rect bounds, ComboBoxItemState state)
    {
        Color foreground = state.HasFlag(ComboBoxItemState.Selected) && !state.HasFlag(ComboBoxItemState.InField) && SelectedItemForeground is { } selected ? selected : style.Foreground;
        if (state.HasFlag(ComboBoxItemState.Disabled)) foreground = Fade(foreground);
        context.DrawText(itemText(item), bounds, style with { Foreground = foreground }, ToggleVisuals.CaptionOptions);
    }
    /// <summary>Preferred size of one item's content for layout. Override together with <see cref="DrawItem"/>.</summary>
    protected virtual Size MeasureItem(object? item, int index) => TextMetrics.Measure(itemText(item) is { Length: > 0 } t ? t : " ", style);

    private bool ItemEnabled(int index) => itemEnabled?.Invoke(Items[index]) ?? true;
    private Color Fade(Color color) => color with { A = (byte)Math.Round(color.A * disabledOpacity) };
    private static string DefaultItemText(object? item) => item?.ToString() ?? "";
    private void ItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        // Keep the same item selected when others are inserted or removed before it.
        int old = selectedIndex;
        if (selectedIndex >= 0)
        {
            switch (e.Action)
            {
                case NotifyCollectionChangedAction.Add when e.NewStartingIndex <= selectedIndex: selectedIndex += e.NewItems!.Count; break;
                case NotifyCollectionChangedAction.Remove when e.OldStartingIndex + e.OldItems!.Count <= selectedIndex: selectedIndex -= e.OldItems.Count; break;
                case NotifyCollectionChangedAction.Remove when e.OldStartingIndex <= selectedIndex: selectedIndex = -1; break;
                case NotifyCollectionChangedAction.Replace when e.OldStartingIndex <= selectedIndex && selectedIndex < e.OldStartingIndex + e.OldItems!.Count: selectedIndex = -1; break;
                case NotifyCollectionChangedAction.Move when e.OldStartingIndex == selectedIndex: selectedIndex = e.NewStartingIndex; break;
                case NotifyCollectionChangedAction.Move:
                    if (e.OldStartingIndex < selectedIndex && e.NewStartingIndex >= selectedIndex) selectedIndex--;
                    else if (e.OldStartingIndex > selectedIndex && e.NewStartingIndex <= selectedIndex) selectedIndex++;
                    break;
                case NotifyCollectionChangedAction.Reset: selectedIndex = -1; break;
            }
        }
        highlightedIndex = Math.Min(highlightedIndex, Items.Count - 1);
        InvalidateLayout();
        list.InvalidateLayout();
        // Only a change of the selected item counts; its index moving with insertions or removals does not.
        if (old >= 0 && selectedIndex < 0) { OnSelectionChanged(old, selectedIndex); SelectionChanged?.Invoke(); }
    }

    // Field layout and drawing.
    private float ChevronArea => chevronSize + 12;
    protected override Size MeasureContent(Size available)
    {
        float width = 0, height = 0;
        for (int i = 0; i < Items.Count; i++) { Size s = MeasureItem(Items[i], i); width = Math.Max(width, s.Width); height = Math.Max(height, s.Height); }
        Size p = TextMetrics.Measure(placeholder.Length == 0 ? " " : placeholder, style);
        return new(Math.Max(width, p.Width) + ChevronArea, Math.Max(Math.Max(height, p.Height), chevronSize + 4));
    }
    public override void Draw(DrawingContext context)
    {
        bool enabled = IsInteractable, hover = enabled && IsPointerOver;
        Rect box = new(0, 0, ActualWidth, ActualHeight);
        Color background = IsPressed || IsDropDownOpen ? PressedBackground : hover ? HoverBackground : Background;
        Color border = hover || IsDropDownOpen ? HoverBorderColor : BorderColor;
        if (!enabled) { background = Fade(background); border = Fade(border); }
        if (borderThickness > 0) ToggleVisuals.Indicator(context, box, Radii.Normalize(new(box.Width, box.Height)), border, background, borderThickness);
        else context.FillRectangle(box, background, Radii);
        Rect content = ContentBounds;
        Rect text = new(content.X, content.Y, Math.Max(0, content.Width - ChevronArea), content.Height);
        if (selectedIndex >= 0)
        {
            var state = ComboBoxItemState.InField | ComboBoxItemState.Selected;
            if (!enabled || !ItemEnabled(selectedIndex)) state |= ComboBoxItemState.Disabled;
            DrawItem(context, Items[selectedIndex], selectedIndex, text, state);
        }
        else if (placeholder.Length > 0)
            context.DrawText(placeholder, text, style with { Foreground = enabled ? PlaceholderColor : Fade(PlaceholderColor) }, ToggleVisuals.CaptionOptions);
        Color chevron = enabled ? ChevronColor : Fade(ChevronColor);
        float cx = content.X + content.Width - chevronSize / 2 - 2, cy = content.Y + content.Height / 2;
        bool up = IsDropDownOpen && popup.ActualPlacement == PopupPlacement.Top;
        DrawChevron(context, cx, cy, chevronSize, chevron, up);
    }
    internal static void DrawChevron(DrawingContext context, float cx, float cy, float size, Color color, bool up)
    {
        float half = size / 2, rise = size / 4 * (up ? -1 : 1);
        context.DrawLine(new(cx - half, cy - rise), new(cx, cy + rise), color, 1.5f);
        context.DrawLine(new(cx, cy + rise), new(cx + half, cy - rise), color, 1.5f);
    }

    // Opening, closing and committing.
    private void OpenDropDown()
    {
        if (popup.IsOpen || !IsInteractable || Items.Count == 0) return;
        if (Parent is not null || RootOwner is not null) RootInput?.Focus(this);
        highlightedIndex = selectedIndex >= 0 ? selectedIndex : NextEnabled(-1, 1);
        if (!popup.Open(this)) return;
        list.ScrollIntoView(highlightedIndex, center: true);
        OnDropDownOpened();
        DropDownOpened?.Invoke();
    }
    private void CloseDropDown(bool commit)
    {
        if (!popup.IsOpen) return;
        int chosen = highlightedIndex;
        popup.Close();
        if (commit && chosen >= 0 && chosen < Items.Count && ItemEnabled(chosen)) SelectedIndex = chosen;
    }
    private InputManager? RootInput { get { Widget node = this; while (node.Parent is not null) node = node.Parent; return node.RootOwner; } }
    internal void Commit(int index)
    {
        if (index < 0 || index >= Items.Count || !ItemEnabled(index)) return;
        highlightedIndex = index;
        CloseDropDown(true);
    }
    internal void Highlight(int index) { if (index >= -1 && index < Items.Count) highlightedIndex = index; }
    private int NextEnabled(int from, int direction)
    {
        for (int i = from + direction; i >= 0 && i < Items.Count; i += direction) if (ItemEnabled(i)) return i;
        return -1;
    }
    private int EdgeEnabled(bool last) => last ? NextEnabled(Items.Count, -1) : NextEnabled(-1, 1);

    protected override void OnClick()
    {
        if (popup.IsOpen) CloseDropDown(false); else OpenDropDown();
    }
    protected override void OnPointerInput(PointerEvent e)
    {
        base.OnPointerInput(e);
        press.Pointer(e);
        if (e.Kind == PointerEventKind.Wheel && !popup.IsOpen && IsFocused && IsInteractable && e.WheelDelta.Y != 0)
        {
            // Like native pickers, the wheel steps through choices only while the field has focus.
            int next = NextEnabled(selectedIndex, e.WheelDelta.Y > 0 ? -1 : 1);
            if (next >= 0) SelectedIndex = next;
            e.Handled = true;
        }
    }
    protected override void OnKeyboardInput(KeyEvent e)
    {
        if (!IsInteractable) return;
        if (!e.IsDown) { if (e.Key is Key.Space or Key.Enter) e.Handled = true; return; }
        bool alt = e.Modifiers.HasFlag(KeyModifiers.Alt);
        if (popup.IsOpen)
        {
            switch (e.Key)
            {
                case Key.Escape: CloseDropDown(false); break;
                case Key.Up when alt: case Key.F4: CloseDropDown(true); break;
                case Key.Enter: case Key.Space: CloseDropDown(true); break;
                case Key.Tab: CloseDropDown(true); return; // let focus move on
                case Key.Down: MoveHighlight(NextEnabled(highlightedIndex, 1)); break;
                case Key.Up: MoveHighlight(NextEnabled(highlightedIndex, -1)); break;
                case Key.Home: MoveHighlight(EdgeEnabled(false)); break;
                case Key.End: MoveHighlight(EdgeEnabled(true)); break;
                case Key.PageDown: MoveHighlight(Page(1)); break;
                case Key.PageUp: MoveHighlight(Page(-1)); break;
                default: if (!TypeAhead(e)) return; break;
            }
            e.Handled = true;
            return;
        }
        switch (e.Key)
        {
            case Key.Down when alt: case Key.F4: case Key.Enter: case Key.Space: OpenDropDown(); break;
            case Key.Down: Select(NextEnabled(selectedIndex, 1)); break;
            case Key.Up: Select(NextEnabled(selectedIndex, -1)); break;
            case Key.Home: Select(EdgeEnabled(false)); break;
            case Key.End: Select(EdgeEnabled(true)); break;
            default: if (!TypeAhead(e)) return; break;
        }
        e.Handled = true;
        void Select(int index) { if (index >= 0) SelectedIndex = index; }
    }
    private void MoveHighlight(int index)
    {
        if (index < 0) return;
        highlightedIndex = index;
        list.ScrollIntoView(index, center: false);
    }
    private int Page(int direction)
    {
        int step = Math.Max(1, (int)(list.ViewportHeight / itemHeight) - 1), target = Math.Clamp(Math.Max(highlightedIndex, 0) + direction * step, 0, Items.Count - 1);
        if (ItemEnabled(target)) return target;
        int next = NextEnabled(target, direction);
        return next >= 0 ? next : NextEnabled(target, -direction);
    }
    /// <summary>Jump to the next enabled item whose text starts with the typed letters (case-insensitive).</summary>
    private bool TypeAhead(KeyEvent e)
    {
        char? ch = e.Key switch
        {
            >= Key.A and <= Key.Z => (char)('a' + (e.Key - Key.A)),
            >= Key.D1 and <= Key.D9 => (char)('1' + (e.Key - Key.D1)),
            Key.D0 => '0',
            _ => null
        };
        if (ch is null || (e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Super)) != 0 || Items.Count == 0) return false;
        long now = Environment.TickCount64;
        typeAhead = now - typeAheadTime > 1000 ? ch.Value.ToString() : typeAhead + ch.Value;
        typeAheadTime = now;
        int current = popup.IsOpen ? highlightedIndex : selectedIndex;
        // A repeated single letter cycles through matches; a longer prefix refines the current match.
        bool cycling = typeAhead.Length > 1 && typeAhead.All(c => c == typeAhead[0]);
        string prefix = cycling ? typeAhead[..1] : typeAhead;
        int start = typeAhead.Length == 1 || cycling ? current + 1 : Math.Max(current, 0);
        for (int n = 0; n < Items.Count; n++)
        {
            int i = ((start + n) % Items.Count + Items.Count) % Items.Count;
            if (ItemEnabled(i) && itemText(Items[i]).StartsWith(prefix, StringComparison.CurrentCultureIgnoreCase))
            {
                if (popup.IsOpen) MoveHighlight(i); else SelectedIndex = i;
                break;
            }
        }
        return true;
    }
    protected override void OnFocusChanged() { if (!IsFocused) press.CancelKeyboard(); }

    internal override AccessibilityRole DefaultAccessibilityRole => AccessibilityRole.ComboBox;
    internal override string? DefaultAccessibilityValue => SelectedText;
    internal override AccessibilityState DefaultAccessibilityState => AccessibilityState.Expandable | (popup.IsOpen ? AccessibilityState.Expanded : 0);
    internal override AccessibilityActions DefaultAccessibilityActions => AccessibilityActions.Invoke | AccessibilityActions.SetValue;
    protected override bool OnAccessibilityAction(AccessibilityActionRequest request)
    {
        switch (request.Action)
        {
            case AccessibilityAction.Invoke: OnClick(); return true;
            case AccessibilityAction.SetValue when request.Value is not null:
                for (int i = 0; i < Items.Count; i++)
                    if (ItemEnabled(i) && string.Equals(itemText(Items[i]), request.Value, StringComparison.CurrentCultureIgnoreCase)) { SelectedIndex = i; return true; }
                return false;
            default: return false;
        }
    }

    /// <summary>The scrollable list shown in the popup.</summary>
    private sealed class DropDownList : Widget
    {
        private readonly ComboBox owner;
        private float scroll;
        private PointerId? gesturePointer;
        private float gestureStartY, gestureStartScroll;
        private bool gestureScrolling;
        private int hoverIndex = -1;

        public DropDownList(ComboBox owner)
        {
            this.owner = owner;
            Padding = new Thickness(4);
            Radii = new CornerRadii(6);
            Accessibility.Role = AccessibilityRole.List;
        }
        private float ContentHeight => owner.Items.Count * owner.itemHeight;
        internal float ViewportHeight => Math.Max(0, ActualHeight - Padding.Vertical);
        private float MaxScroll => Math.Max(0, ContentHeight - ViewportHeight);
        protected override Size MeasureContent(Size available)
        {
            float width = 0;
            for (int i = 0; i < owner.Items.Count; i++) width = Math.Max(width, owner.MeasureItem(owner.Items[i], i).Width);
            float height = Math.Min(ContentHeight, Math.Max(owner.itemHeight, owner.maxDropDownHeight - Padding.Vertical));
            return new(width + 24 + owner.dropDownBars.Gutters(new(float.PositiveInfinity, height), new(width + 24, ContentHeight)).Width, height);
        }
        internal void ScrollIntoView(int index, bool center)
        {
            if (index < 0) return;
            // The popup may not be laid out yet on the frame it opens; estimate the viewport from the limits.
            float viewport = ViewportHeight > 0 ? ViewportHeight : Math.Min(ContentHeight, Math.Max(owner.itemHeight, owner.maxDropDownHeight - Padding.Vertical));
            float top = index * owner.itemHeight, bottom = top + owner.itemHeight;
            if (center) scroll = top - (viewport - owner.itemHeight) / 2;
            else if (top < scroll) scroll = top;
            else if (bottom > scroll + viewport) scroll = bottom - viewport;
            scroll = Math.Clamp(scroll, 0, Math.Max(0, ContentHeight - viewport));
        }
        internal void ResetScrollGesture() { gesturePointer = null; gestureScrolling = false; hoverIndex = -1; }
        /// <summary>Lays out the shared scrollbar for the current size and scroll position; returns the item viewport.</summary>
        private Rect SyncBars()
        {
            var bars = owner.dropDownBars;
            Rect view = bars.Layout(ContentBounds, new(ContentBounds.Width, ContentHeight));
            bars.Offset = new(0, scroll);
            return view;
        }
        private int IndexAt(Point local)
        {
            Rect content = SyncBars();
            if (!content.Contains(local)) return -1;
            int index = (int)Math.Floor((local.Y - content.Y + scroll) / owner.itemHeight);
            return index >= 0 && index < owner.Items.Count ? index : -1;
        }
        public override void Draw(DrawingContext context)
        {
            scroll = Math.Clamp(scroll, 0, MaxScroll);
            Rect box = new(0, 0, ActualWidth, ActualHeight);
            ToggleVisuals.Indicator(context, box, Radii.Normalize(new(box.Width, box.Height)), owner.DropDownBorderColor, owner.DropDownBackground, 1);
            Rect content = SyncBars();
            using (context.PushClip(content))
            {
                int first = Math.Max(0, (int)(scroll / owner.itemHeight)), last = Math.Min(owner.Items.Count - 1, (int)((scroll + content.Height) / owner.itemHeight));
                for (int i = first; i <= last; i++)
                {
                    Rect row = new(content.X, content.Y + i * owner.itemHeight - scroll, content.Width, owner.itemHeight);
                    bool enabled = owner.ItemEnabled(i), selected = i == owner.selectedIndex, highlighted = enabled && i == owner.highlightedIndex;
                    if (selected) context.FillRectangle(row, owner.SelectedItemBackground, new CornerRadii(4));
                    if (highlighted && !selected) context.FillRectangle(row, owner.ItemHoverBackground, new CornerRadii(4));
                    if (selected && owner.SelectionIndicatorColor.A > 0)
                    {
                        float bar = Math.Min(16, owner.itemHeight - 12);
                        context.FillRectangle(new(row.X + 2, row.Y + (row.Height - bar) / 2, 3, bar), owner.SelectionIndicatorColor, new CornerRadii(1.5f));
                    }
                    var state = ComboBoxItemState.None;
                    if (selected) state |= ComboBoxItemState.Selected;
                    if (highlighted) state |= ComboBoxItemState.Highlighted;
                    if (!enabled) state |= ComboBoxItemState.Disabled;
                    owner.DrawItem(context, owner.Items[i], i, new(row.X + 12, row.Y, Math.Max(0, row.Width - 20), row.Height), state);
                }
            }
            owner.dropDownBars.Draw(context, owner.DrawScrollBar);
        }
        protected override void OnPointerInput(PointerEvent e)
        {
            base.OnPointerInput(e);
            SyncBars();
            if (gesturePointer != e.PointerId && owner.dropDownBars.HandlePointer(e)) { scroll = owner.dropDownBars.Offset.Y; e.Handled = true; return; }
            switch (e.Kind)
            {
                case PointerEventKind.Move:
                    if (gesturePointer == e.PointerId)
                    {
                        float dy = e.Position.Y - gestureStartY;
                        if (!gestureScrolling && Math.Abs(dy) >= 6 && MaxScroll > 0) gestureScrolling = true;
                        if (gestureScrolling) { scroll = Math.Clamp(gestureStartScroll - dy, 0, MaxScroll); e.Handled = true; return; }
                    }
                    if (e.DeviceKind != PointerDeviceKind.Touch) { hoverIndex = IndexAt(e.Position); if (hoverIndex >= 0 && owner.ItemEnabled(hoverIndex)) owner.Highlight(hoverIndex); }
                    break;
                case PointerEventKind.Down when e.Button == PointerButton.Primary:
                    gesturePointer = e.PointerId; gestureStartY = e.Position.Y; gestureStartScroll = scroll; gestureScrolling = false;
                    int pressed = IndexAt(e.Position);
                    if (pressed >= 0 && owner.ItemEnabled(pressed)) owner.Highlight(pressed);
                    e.Handled = true;
                    break;
                case PointerEventKind.Up when gesturePointer == e.PointerId:
                    bool scrolled = gestureScrolling;
                    gesturePointer = null; gestureScrolling = false;
                    e.Handled = true;
                    if (!scrolled && IndexAt(e.Position) is var index and >= 0) owner.Commit(index);
                    break;
                case PointerEventKind.Cancel when gesturePointer == e.PointerId:
                    gesturePointer = null; gestureScrolling = false;
                    break;
                case PointerEventKind.Wheel when MaxScroll > 0:
                    scroll = Math.Clamp(scroll - e.WheelDelta.Y * owner.itemHeight * 1.5f, 0, MaxScroll);
                    e.Handled = true;
                    break;
            }
        }
        internal override string? DefaultAccessibilityValue => owner.highlightedIndex >= 0 && owner.highlightedIndex < owner.Items.Count ? owner.itemText(owner.Items[owner.highlightedIndex]) : null;
    }
}
