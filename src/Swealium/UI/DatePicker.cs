using System.Globalization;
using Swealium.Accessibility;
using Swealium.Graphics;
using Swealium.Input;
using Swealium.UI.Effects;
namespace Swealium.UI;

/// <summary>The zoom level of a <see cref="DatePicker"/> calendar: days of a month, months of a year, or years of a decade.</summary>
public enum CalendarViewMode { Month, Year, Decade }

/// <summary>
/// A date field that opens a calendar flyout. Unlike a <see cref="TextBox"/> with a date input type, which asks the
/// platform keyboard for a date, the picker shows its own visual calendar: click a day, or use the arrow keys, Page
/// Up/Down (months), Home/End and Enter. Click the calendar title to zoom out to months and years. Names, formats and the
/// first day of the week follow <see cref="Culture"/>. <see cref="MinDate"/>, <see cref="MaxDate"/> and
/// <see cref="IsDateBlackedOut"/> limit what can be chosen.
/// </summary>
public class DatePicker : Widget
{
    private readonly Popup popup = new();
    private readonly CalendarPanel calendar;
    private readonly DropShadow shadow = new() { Radius = new(12, 12), Offset = new(0, 4), Color = new(0, 0, 0, 70) };
    private readonly PressTracker press;
    private DateOnly? selectedDate;
    private DateOnly minDate = new(1900, 1, 1), maxDate = new(2100, 12, 31), displayDate, focusDate;
    private CultureInfo? culture;
    private DayOfWeek? firstDayOfWeek;
    private string format = "d", placeholder = "Select a date", todayText = "Today";
    private TextStyle style = new();
    private float cellSize = 36, iconSize = 16, disabledOpacity = .45f;
    private CalendarViewMode mode;
    private Func<DateOnly, bool>? blackout;

    internal Func<DateOnly> Today { get; set; } = () => DateOnly.FromDateTime(DateTime.Today);

    public DatePicker()
    {
        press = new(this);
        IsFocusable = true;
        Padding = new Thickness(10, 6);
        Radii = new CornerRadii(4);
        MinWidth = 140;
        FocusStroke = new(2, new Color(60, 110, 220));
        Cursor = Swealium.Input.Cursor.Pointer;
        calendar = new(this);
        calendar.Effects.Add(shadow);
        popup.Content = calendar;
        popup.Closed += _ => { OnDropDownClosed(); DropDownClosed?.Invoke(); };
    }

    // Date and limits.
    /// <summary>The chosen date, or null. Dates outside the range or blacked out are rejected with ArgumentOutOfRangeException.</summary>
    public DateOnly? SelectedDate
    {
        get => selectedDate;
        set
        {
            if (value is { } d && !IsSelectable(d)) throw new ArgumentOutOfRangeException(nameof(value), "The date is outside MinDate–MaxDate or blacked out.");
            SetDate(value);
        }
    }
    public event Action? SelectedDateChanged;
    protected virtual void OnSelectedDateChanged(DateOnly? oldDate, DateOnly? newDate) { }
    /// <summary>Earliest selectable date. Default 1 January 1900. A selected date before it is cleared.</summary>
    public DateOnly MinDate { get => minDate; set { minDate = value; if (maxDate < value) maxDate = value; Revalidate(); } }
    /// <summary>Latest selectable date. Default 31 December 2100.</summary>
    public DateOnly MaxDate { get => maxDate; set { maxDate = value; if (minDate > value) minDate = value; Revalidate(); } }
    /// <summary>Optional rule for dates that cannot be chosen, such as weekends or holidays. They are drawn struck through.</summary>
    public Func<DateOnly, bool>? IsDateBlackedOut { get => blackout; set { blackout = value; Revalidate(); } }
    /// <summary>True when <paramref name="date"/> is inside the range and not blacked out.</summary>
    public bool IsSelectable(DateOnly date) => date >= minDate && date <= maxDate && blackout?.Invoke(date) != true;
    /// <summary>Delete or Backspace on the closed field clears the date. Default true.</summary>
    public bool AllowClear { get; set; } = true;

    // Formatting.
    /// <summary>Culture for month and day names, the date format and the first day of the week. Null uses the current culture.</summary>
    public CultureInfo? Culture { get => culture; set { culture = value; InvalidateLayout(); calendar.InvalidateLayout(); } }
    private CultureInfo EffectiveCulture => culture ?? CultureInfo.CurrentCulture;
    /// <summary>First column of the month grid. Null follows <see cref="Culture"/>.</summary>
    public DayOfWeek? FirstDayOfWeek { get => firstDayOfWeek; set { if (value is { } d && !Enum.IsDefined(d)) throw new ArgumentOutOfRangeException(nameof(value)); firstDayOfWeek = value; } }
    private DayOfWeek EffectiveFirstDay => firstDayOfWeek ?? EffectiveCulture.DateTimeFormat.FirstDayOfWeek;
    /// <summary>.NET date format for the field. Default "d" (the culture's short date); "D" is the long date.</summary>
    public string DateFormat { get => format; set { ArgumentException.ThrowIfNullOrEmpty(value); _ = new DateOnly(2000, 1, 1).ToString(value, CultureInfo.InvariantCulture); format = value; InvalidateLayout(); } }
    /// <summary>The field text: the formatted date, or an empty string.</summary>
    public string DisplayText => selectedDate?.ToString(format, EffectiveCulture) ?? "";
    public string PlaceholderText { get => placeholder; set { ArgumentNullException.ThrowIfNull(value); placeholder = value; InvalidateLayout(); } }
    /// <summary>Caption of the calendar's Today button.</summary>
    public string TodayText { get => todayText; set { ArgumentNullException.ThrowIfNull(value); todayText = value; } }
    public bool IsTodayButtonVisible { get; set; } = true;
    public bool IsTodayHighlighted { get; set; } = true;
    /// <summary>Show days of the previous and next month in the grid's spare cells. Default true.</summary>
    public bool ShowOutOfMonthDays { get; set; } = true;

    // Calendar state.
    /// <summary>Opens or closes the calendar flyout.</summary>
    public bool IsDropDownOpen { get => popup.IsOpen; set { if (value) OpenCalendar(); else CloseCalendar(); } }
    public event Action? DropDownOpened;
    public event Action? DropDownClosed;
    protected virtual void OnDropDownOpened() { }
    protected virtual void OnDropDownClosed() { }
    /// <summary>The month (or year or decade) the calendar shows.</summary>
    public DateOnly DisplayDate { get => displayDate; set { displayDate = Clamp(value); focusDate = displayDate; } }
    /// <summary>The keyboard-focused date in the calendar.</summary>
    public DateOnly FocusedDate => focusDate;
    public CalendarViewMode CalendarMode { get => mode; set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); mode = value; } }
    /// <summary>Which side the calendar opens on when it fits. Default Bottom.</summary>
    public PopupPlacement DropDownPlacement { get => popup.Placement; set => popup.Placement = value; }
    public DropShadow DropDownShadow => shadow;
    public WidgetEffectCollection DropDownEffects => calendar.Effects;

    // Appearance.
    public TextStyle Style { get => style; set { ArgumentNullException.ThrowIfNull(value); value.Validate(); style = value; InvalidateLayout(); calendar.InvalidateLayout(); } }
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
    public Color IconColor { get; set; } = new(70, 76, 88);
    public float IconSize { get => iconSize; set { CheckBox.ValidatePositive(value); iconSize = value; InvalidateLayout(); } }
    /// <summary>Width and height of one day cell. Default 36.</summary>
    public float CellSize { get => cellSize; set { CheckBox.ValidatePositive(value); cellSize = value; calendar.InvalidateLayout(); } }
    public Color CalendarBackground { get; set; } = Color.White;
    public Color CalendarBorderColor { get; set; } = new(200, 205, 214);
    public CornerRadii CalendarRadii { get => calendar.Radii; set => calendar.Radii = value; }
    public Color HeaderForeground { get; set; } = new(30, 34, 42);
    public Color WeekdayForeground { get; set; } = new(110, 117, 130);
    public Color OutOfMonthForeground { get; set; } = new(160, 166, 178);
    public Color UnavailableForeground { get; set; } = new(190, 194, 202);
    public Color CellHoverBackground { get; set; } = new(236, 240, 248);
    public Color SelectedBackground { get; set; } = new(52, 89, 160);
    public Color SelectedForeground { get; set; } = Color.White;
    public Color TodayBorderColor { get; set; } = new(52, 89, 160);
    /// <summary>Ring drawn around the keyboard-focused cell.</summary>
    public Color FocusedCellBorderColor { get; set; } = new(60, 110, 220, 160);
    public float DisabledOpacity { get => disabledOpacity; set { if (!float.IsFinite(value) || value < 0 || value > 1) throw new ArgumentOutOfRangeException(nameof(value)); disabledOpacity = value; } }
    public bool IsPressed => press.IsPressed;

    private Color Fade(Color color) => color with { A = (byte)Math.Round(color.A * disabledOpacity) };
    private DateOnly Clamp(DateOnly d) => d < minDate ? minDate : d > maxDate ? maxDate : d;
    private void SetDate(DateOnly? value)
    {
        if (value == selectedDate) return;
        var old = selectedDate;
        selectedDate = value;
        OnSelectedDateChanged(old, value);
        SelectedDateChanged?.Invoke();
    }
    private void Revalidate() { if (selectedDate is { } d && !IsSelectable(d)) SetDate(null); }

    // Field.
    protected override Size MeasureContent(Size available)
    {
        string sample = new DateOnly(2000, 12, 28).ToString(format, EffectiveCulture);
        Size a = TextMetrics.Measure(sample, style), b = TextMetrics.Measure(placeholder.Length == 0 ? " " : placeholder, style);
        Size c = selectedDate is null ? default : TextMetrics.Measure(DisplayText, style);
        return new(Math.Max(a.Width, Math.Max(b.Width, c.Width)) + iconSize + 12, Math.Max(Math.Max(a.Height, b.Height), iconSize + 2));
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
        Rect text = new(content.X, content.Y, Math.Max(0, content.Width - iconSize - 12), content.Height);
        if (selectedDate is not null) context.DrawText(DisplayText, text, enabled ? style : style with { Foreground = Fade(style.Foreground) }, ToggleVisuals.CaptionOptions);
        else if (placeholder.Length > 0) context.DrawText(placeholder, text, style with { Foreground = enabled ? PlaceholderColor : Fade(PlaceholderColor) }, ToggleVisuals.CaptionOptions);
        DrawCalendarIcon(context, new(content.X + content.Width - iconSize, content.Y + (content.Height - iconSize) / 2, iconSize, iconSize), enabled ? IconColor : Fade(IconColor));
    }
    private static void DrawCalendarIcon(DrawingContext context, Rect r, Color color)
    {
        float t = Math.Max(1, r.Width / 12);
        context.StrokeRectangle(new(r.X + t / 2, r.Y + r.Height * .15f, r.Width - t, r.Height * .85f - t / 2), color, new CornerRadii(r.Width * .15f), t);
        context.FillRectangle(new(r.X, r.Y + r.Height * .15f, r.Width, r.Height * .22f), color, new CornerRadii(r.Width * .15f, r.Width * .15f, 0, 0));
        context.FillRectangle(new(r.X + r.Width * .25f, r.Y, t * 1.5f, r.Height * .3f), color);
        context.FillRectangle(new(r.X + r.Width * .75f - t * 1.5f, r.Y, t * 1.5f, r.Height * .3f), color);
        float dot = r.Width * .14f;
        for (int row = 0; row < 2; row++)
            for (int col = 0; col < 3; col++)
                context.FillRectangle(new(r.X + r.Width * (.22f + col * .22f), r.Y + r.Height * (.52f + row * .2f), dot, dot), color);
    }

    // Opening and choosing.
    private void OpenCalendar()
    {
        if (popup.IsOpen || !IsInteractable) return;
        RootInput?.Focus(this);
        DateOnly today = Today();
        focusDate = Clamp(selectedDate ?? today);
        displayDate = focusDate;
        mode = CalendarViewMode.Month;
        if (!popup.Open(this)) return;
        OnDropDownOpened();
        DropDownOpened?.Invoke();
    }
    private void CloseCalendar() { if (popup.IsOpen) popup.Close(); }
    private InputManager? RootInput { get { Widget node = this; while (node.Parent is not null) node = node.Parent; return node.RootOwner; } }
    internal void Choose(DateOnly date)
    {
        if (!IsSelectable(date)) return;
        focusDate = displayDate = date;
        SetDate(date);
        CloseCalendar();
    }
    internal void Drill(DateOnly date)
    {
        // Clicking a month or year zooms in one level.
        focusDate = displayDate = Clamp(date);
        mode = mode == CalendarViewMode.Decade ? CalendarViewMode.Year : CalendarViewMode.Month;
    }
    internal void ZoomOut() { if (mode != CalendarViewMode.Decade) mode++; }
    internal void Navigate(int direction)
    {
        DateOnly next = mode switch
        {
            CalendarViewMode.Month => AddMonths(displayDate, direction),
            CalendarViewMode.Year => AddYears(displayDate, direction),
            _ => AddYears(displayDate, direction * 10),
        };
        if (!CanShow(next)) return;
        displayDate = next;
        focusDate = Clamp(mode == CalendarViewMode.Month ? new DateOnly(next.Year, next.Month, Math.Min(focusDate.Day, DateTime.DaysInMonth(next.Year, next.Month))) : next);
    }
    /// <summary>True when the period that contains <paramref name="date"/> in the current view overlaps the range.</summary>
    internal bool CanShow(DateOnly date) => mode switch
    {
        CalendarViewMode.Month => new DateOnly(date.Year, date.Month, 1) <= maxDate && new DateOnly(date.Year, date.Month, DateTime.DaysInMonth(date.Year, date.Month)) >= minDate,
        CalendarViewMode.Year => date.Year >= minDate.Year && date.Year <= maxDate.Year,
        _ => date.Year / 10 >= minDate.Year / 10 && date.Year / 10 <= maxDate.Year / 10,
    };
    private static DateOnly AddMonths(DateOnly d, int months)
    {
        int total = d.Year * 12 + d.Month - 1 + months, year = Math.Clamp(total / 12, 1, 9999), month = year == total / 12 ? total % 12 + 1 : (total < 12 ? 1 : 12);
        return new(year, month, Math.Min(d.Day, DateTime.DaysInMonth(year, month)));
    }
    private static DateOnly AddYears(DateOnly d, int years)
    {
        int year = Math.Clamp(d.Year + years, 1, 9999);
        return new(year, d.Month, Math.Min(d.Day, DateTime.DaysInMonth(year, d.Month)));
    }
    private void MoveFocus(DateOnly target)
    {
        target = Clamp(target);
        focusDate = target;
        if (mode == CalendarViewMode.Month && (target.Year != displayDate.Year || target.Month != displayDate.Month)) displayDate = target;
        else if (mode == CalendarViewMode.Year && target.Year != displayDate.Year) displayDate = target;
        else if (mode == CalendarViewMode.Decade && target.Year / 10 != displayDate.Year / 10) displayDate = target;
    }
    private static DateOnly SafeAddDays(DateOnly d, int days)
    {
        int n = d.DayNumber + days;
        return DateOnly.FromDayNumber(Math.Clamp(n, DateOnly.MinValue.DayNumber, DateOnly.MaxValue.DayNumber));
    }

    protected override void OnClick() { if (popup.IsOpen) CloseCalendar(); else OpenCalendar(); }
    protected override void OnPointerInput(PointerEvent e) { base.OnPointerInput(e); press.Pointer(e); }
    protected override void OnKeyboardInput(KeyEvent e)
    {
        if (!IsInteractable) return;
        if (!e.IsDown) { if (e.Key is Key.Space or Key.Enter) e.Handled = true; return; }
        bool alt = e.Modifiers.HasFlag(KeyModifiers.Alt), control = e.Modifiers.HasFlag(KeyModifiers.Control);
        if (!popup.IsOpen)
        {
            switch (e.Key)
            {
                case Key.Down when alt: case Key.F4: case Key.Enter: case Key.Space: OpenCalendar(); break;
                case Key.Delete or Key.Backspace when AllowClear: SetDate(null); break;
                default: return;
            }
            e.Handled = true;
            return;
        }
        int step = mode == CalendarViewMode.Month ? 7 : 4;
        switch (e.Key)
        {
            case Key.Escape: case Key.F4: CloseCalendar(); break;
            case Key.Up when alt: CloseCalendar(); break;
            case Key.Tab: CloseCalendar(); return;
            case Key.Up when control: ZoomOut(); break;
            case Key.Left: MoveFocus(Shift(-1)); break;
            case Key.Right: MoveFocus(Shift(1)); break;
            case Key.Up: MoveFocus(Shift(-step)); break;
            case Key.Down: MoveFocus(Shift(step)); break;
            case Key.PageUp: Navigate(-1); break;
            case Key.PageDown: Navigate(1); break;
            case Key.Home: MoveFocus(mode == CalendarViewMode.Month ? new(focusDate.Year, focusDate.Month, 1) : mode == CalendarViewMode.Year ? new(focusDate.Year, 1, 1) : new(Math.Max(1, focusDate.Year / 10 * 10), 1, 1)); break;
            case Key.End: MoveFocus(mode == CalendarViewMode.Month ? new(focusDate.Year, focusDate.Month, DateTime.DaysInMonth(focusDate.Year, focusDate.Month)) : mode == CalendarViewMode.Year ? new(focusDate.Year, 12, 31) : new(Math.Min(9999, focusDate.Year / 10 * 10 + 9), 12, 31)); break;
            case Key.Enter: case Key.Space:
                if (mode == CalendarViewMode.Month) Choose(focusDate); else Drill(focusDate);
                break;
            default: return;
        }
        e.Handled = true;
        DateOnly Shift(int n) => mode switch
        {
            CalendarViewMode.Month => SafeAddDays(focusDate, n),
            CalendarViewMode.Year => AddMonths(focusDate, n),
            _ => AddYears(focusDate, n),
        };
    }
    protected override void OnFocusChanged() { if (!IsFocused) press.CancelKeyboard(); }

    internal override AccessibilityRole DefaultAccessibilityRole => AccessibilityRole.ComboBox;
    internal override string? DefaultAccessibilityValue => DisplayText;
    internal override AccessibilityState DefaultAccessibilityState => AccessibilityState.Expandable | (popup.IsOpen ? AccessibilityState.Expanded : 0);
    internal override AccessibilityActions DefaultAccessibilityActions => AccessibilityActions.Invoke | AccessibilityActions.SetValue;
    protected override bool OnAccessibilityAction(AccessibilityActionRequest request)
    {
        switch (request.Action)
        {
            case AccessibilityAction.Invoke: OnClick(); return true;
            case AccessibilityAction.SetValue when request.Value is not null:
                if (request.Value.Trim().Length == 0 && AllowClear) { SetDate(null); return true; }
                if ((DateOnly.TryParse(request.Value, EffectiveCulture, DateTimeStyles.None, out var d) || DateOnly.TryParse(request.Value, CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) && IsSelectable(d))
                { SetDate(d); return true; }
                return false;
            default: return false;
        }
    }

    /// <summary>The calendar shown in the flyout.</summary>
    private sealed class CalendarPanel : Widget
    {
        private readonly DatePicker owner;
        private Point? hover;
        private const float HeaderHeight = 40, WeekdayHeight = 26, FooterHeight = 40, Pad = 8;

        public CalendarPanel(DatePicker owner)
        {
            this.owner = owner;
            Radii = new CornerRadii(8);
            Accessibility.Role = AccessibilityRole.Group;
            Accessibility.Name = "Calendar";
        }
        private float Cell => owner.cellSize;
        private float GridTop => Pad + HeaderHeight + (owner.mode == CalendarViewMode.Month ? WeekdayHeight : 0);
        private float GridWidth => Cell * 7;
        private float GridHeight => Cell * 6;
        protected override Size MeasureContent(Size available) =>
            new(GridWidth + Pad * 2, Pad + HeaderHeight + WeekdayHeight + GridHeight + (owner.IsTodayButtonVisible ? FooterHeight : 0) + Pad);
        private Rect PrevButton => new(Pad, Pad + 4, 32, 32);
        private Rect NextButton => new(Pad + GridWidth - 32, Pad + 4, 32, 32);
        private Rect Title => new(Pad + 36, Pad + 4, GridWidth - 72, 32);
        private Rect TodayButton => new(Pad, GridTopFull + GridHeight + 6, GridWidth, FooterHeight - 8);
        private float GridTopFull => Pad + HeaderHeight + WeekdayHeight; // footer position does not move between views

        private DateOnly FirstCell
        {
            get
            {
                var first = new DateOnly(owner.displayDate.Year, owner.displayDate.Month, 1);
                int offset = ((int)first.DayOfWeek - (int)owner.EffectiveFirstDay + 7) % 7;
                if (offset == 0) offset = 7; // always show part of the previous month on the first row
                return DateOnly.FromDayNumber(Math.Max(DateOnly.MinValue.DayNumber, first.DayNumber - offset));
            }
        }
        // Month view: 7×6 days. Year and decade views: 4×3 tiles spread over the same area.
        private (int Columns, int Rows) Grid => owner.mode == CalendarViewMode.Month ? (7, 6) : (4, 3);
        private Rect CellRect(int index)
        {
            var (cols, rows) = Grid;
            float h = owner.mode == CalendarViewMode.Month ? Cell : (GridHeight + WeekdayHeight) / rows, w = GridWidth / cols;
            return new(Pad + index % cols * w, GridTop + index / cols * h, w, h);
        }
        private DateOnly DateAt(int index) => owner.mode switch
        {
            CalendarViewMode.Month => DateOnly.FromDayNumber(Math.Min(DateOnly.MaxValue.DayNumber, FirstCell.DayNumber + index)),
            CalendarViewMode.Year => new(owner.displayDate.Year, index + 1, 1),
            _ => new(Math.Clamp(owner.displayDate.Year / 10 * 10 - 1 + index, 1, 9999), 1, 1),
        };
        private int CellCount => owner.mode == CalendarViewMode.Month ? 42 : 12;
        private int IndexAt(Point p)
        {
            for (int i = 0; i < CellCount; i++) if (CellRect(i).Contains(p)) return i;
            return -1;
        }
        // Whether any day of the cell's period can be chosen.
        private bool Available(DateOnly d) => owner.mode switch
        {
            CalendarViewMode.Month => owner.IsSelectable(d),
            CalendarViewMode.Year => owner.CanShowMonth(d),
            _ => d.Year >= owner.minDate.Year && d.Year <= owner.maxDate.Year,
        };
        private bool Same(DateOnly a, DateOnly b) => owner.mode switch
        {
            CalendarViewMode.Month => a == b,
            CalendarViewMode.Year => a.Year == b.Year && a.Month == b.Month,
            _ => a.Year == b.Year,
        };

        public override void Draw(DrawingContext context)
        {
            var dtf = owner.EffectiveCulture.DateTimeFormat;
            Rect box = new(0, 0, ActualWidth, ActualHeight);
            ToggleVisuals.Indicator(context, box, Radii.Normalize(new(box.Width, box.Height)), owner.CalendarBorderColor, owner.CalendarBackground, 1);
            var text = owner.style;
            var center = new TextOptions { Wrapping = TextWrapping.None, Alignment = TextAlignment.Center, VerticalAlignment = TextVerticalAlignment.Center };

            // Header: previous, title (zooms out), next.
            string title = owner.mode switch
            {
                CalendarViewMode.Month => owner.displayDate.ToString(dtf.YearMonthPattern, owner.EffectiveCulture),
                CalendarViewMode.Year => owner.displayDate.Year.ToString(owner.EffectiveCulture),
                _ => $"{owner.displayDate.Year / 10 * 10}–{owner.displayDate.Year / 10 * 10 + 9}",
            };
            if (Hovered(Title) && owner.mode != CalendarViewMode.Decade) context.FillRectangle(Title, owner.CellHoverBackground, new CornerRadii(4));
            context.DrawText(title, Title, text with { Foreground = owner.HeaderForeground, FontWeight = 600 }, center);
            DrawArrow(PrevButton, -1);
            DrawArrow(NextButton, 1);

            if (owner.mode == CalendarViewMode.Month)
            {
                var names = dtf.ShortestDayNames;
                for (int c = 0; c < 7; c++)
                {
                    string name = names[((int)owner.EffectiveFirstDay + c) % 7];
                    context.DrawText(name, new(Pad + c * Cell, Pad + HeaderHeight, Cell, WeekdayHeight), text with { Foreground = owner.WeekdayForeground, FontSize = text.FontSize * .8f }, center);
                }
            }
            DateOnly today = owner.Today();
            for (int i = 0; i < CellCount; i++)
            {
                DateOnly d = DateAt(i);
                bool outside = owner.mode switch
                {
                    CalendarViewMode.Month => d.Month != owner.displayDate.Month || d.Year != owner.displayDate.Year,
                    CalendarViewMode.Decade => i == 0 || i == 11,
                    _ => false,
                };
                if (outside && owner.mode == CalendarViewMode.Month && !owner.ShowOutOfMonthDays) continue;
                Rect r = CellRect(i);
                Rect inner = owner.mode == CalendarViewMode.Month ? new(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4) : new(r.X + 4, r.Y + 6, r.Width - 8, r.Height - 12);
                CornerRadii radii = owner.mode == CalendarViewMode.Month ? new(inner.Height / 2) : new(6);
                bool available = Available(d);
                bool selected = owner.selectedDate is { } s && Same(s, d);
                bool focused = Same(owner.focusDate, d);
                if (selected) context.FillRectangle(inner, owner.SelectedBackground, radii);
                else if (available && Hovered(r)) context.FillRectangle(inner, owner.CellHoverBackground, radii);
                if (owner.IsTodayHighlighted && Same(today, d) && !selected) context.StrokeRectangle(inner, owner.TodayBorderColor, radii, 1.5f);
                if (focused && owner.IsFocused) context.StrokeRectangle(new(inner.X - 1, inner.Y - 1, inner.Width + 2, inner.Height + 2), owner.FocusedCellBorderColor, radii, 1.5f);
                string label = owner.mode switch
                {
                    CalendarViewMode.Month => d.Day.ToString(owner.EffectiveCulture),
                    CalendarViewMode.Year => dtf.GetAbbreviatedMonthName(d.Month),
                    _ => d.Year.ToString(owner.EffectiveCulture),
                };
                Color fg = selected ? owner.SelectedForeground : !available ? owner.UnavailableForeground : outside ? owner.OutOfMonthForeground : text.Foreground;
                context.DrawText(label, inner, text with { Foreground = fg, StrikeThrough = !available && owner.mode == CalendarViewMode.Month && !outside }, center);
            }
            if (owner.IsTodayButtonVisible)
            {
                Rect b = TodayButton;
                bool can = owner.IsSelectable(today);
                if (can && Hovered(b)) context.FillRectangle(b, owner.CellHoverBackground, new CornerRadii(4));
                context.DrawText(owner.todayText, b, text with { Foreground = can ? owner.SelectedBackground : owner.UnavailableForeground, FontWeight = 600 }, center);
            }

            void DrawArrow(Rect r, int direction)
            {
                DateOnly target = owner.mode switch { CalendarViewMode.Month => AddMonths(owner.displayDate, direction), CalendarViewMode.Year => AddYears(owner.displayDate, direction), _ => AddYears(owner.displayDate, direction * 10) };
                bool can = owner.CanShow(target) && target != owner.displayDate;
                if (can && Hovered(r)) context.FillRectangle(r, owner.CellHoverBackground, new CornerRadii(4));
                Color c = can ? owner.HeaderForeground : owner.UnavailableForeground;
                float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2, s = 4;
                context.DrawLine(new(cx + s * direction * -.5f, cy - s), new(cx + s * direction * .5f, cy), c, 1.5f);
                context.DrawLine(new(cx + s * direction * .5f, cy), new(cx + s * direction * -.5f, cy + s), c, 1.5f);
            }
        }
        private bool Hovered(Rect r) => hover is { } p && r.Contains(p);

        protected override void OnPointerInput(PointerEvent e)
        {
            base.OnPointerInput(e);
            if (e.Kind == PointerEventKind.Move && e.DeviceKind != PointerDeviceKind.Touch) hover = e.Position;
            else if (e.Kind == PointerEventKind.Leave) hover = null;
            else if (e.Kind == PointerEventKind.Down && e.Button == PointerButton.Primary) e.Handled = true;
            else if (e.Kind == PointerEventKind.Up && e.Button == PointerButton.Primary)
            {
                e.Handled = true;
                Point p = e.Position;
                if (PrevButton.Contains(p)) owner.Navigate(-1);
                else if (NextButton.Contains(p)) owner.Navigate(1);
                else if (Title.Contains(p)) owner.ZoomOut();
                else if (owner.IsTodayButtonVisible && TodayButton.Contains(p)) { DateOnly today = owner.Today(); if (owner.IsSelectable(today)) owner.Choose(today); }
                else if (IndexAt(p) is var i and >= 0)
                {
                    DateOnly d = DateAt(i);
                    if (!Available(d)) return;
                    if (owner.mode == CalendarViewMode.Month) owner.Choose(d); else owner.Drill(d);
                }
            }
        }
    }
    internal bool CanShowMonth(DateOnly d) => new DateOnly(d.Year, d.Month, 1) <= maxDate && new DateOnly(d.Year, d.Month, DateTime.DaysInMonth(d.Year, d.Month)) >= minDate;
}
