using System.Globalization;
using Swealium.Accessibility;
using Swealium.Graphics;
using Swealium.Input;
namespace Swealium.UI;

public enum Orientation { Horizontal, Vertical }
/// <summary>Where <see cref="Slider"/> tick marks are drawn relative to the track.</summary>
public enum SliderTickPlacement { None, Before, After, Both, Inline }
/// <summary>One of the two thumbs of a range <see cref="Slider"/>.</summary>
public enum SliderThumb { Start, End }

/// <summary>
/// Picks a number from a range by dragging a thumb along a track. Click or tap the track to jump there
/// (or to step by <see cref="LargeChange"/> when <see cref="IsMoveToPointEnabled"/> is false), use the arrow keys for
/// <see cref="SmallChange"/>, Page Up/Down for <see cref="LargeChange"/>, and Home/End for the ends. Values snap to
/// <see cref="StepFrequency"/>. A value bubble follows the thumb while dragging.
/// With <see cref="IsRangeEnabled"/>, a second thumb selects a range from <see cref="RangeStart"/> to
/// <see cref="Value"/> (also <see cref="RangeEnd"/>); presses move the nearer thumb, and the keyboard moves the
/// <see cref="ActiveThumb"/>.
/// </summary>
public class Slider : Widget
{
    private double minimum, maximum = 100, value, step = 1, smallChange = 1, largeChange = 10, tickFrequency, rangeStart, minimumRange;
    private bool rangeEnabled;
    private SliderThumb activeThumb = SliderThumb.End;
    private Orientation orientation;
    private SliderTickPlacement tickPlacement;
    private float trackThickness = 4, thumbSize = 20, thumbBorder = 2, tickLength = 5, length = 160, disabledOpacity = .45f, tickGap = 3;
    private TextStyle toolTipStyle = new() { FontSize = 12, Foreground = Color.White };
    private Func<double, string> formatter = DefaultFormat;
    private PointerId? dragPointer;
    private float grabOffset;
    private readonly Popup toolTip = new() { IsLightDismissEnabled = false, Spacing = 6 };
    private readonly ValueBubble bubble;

    public Slider()
    {
        IsFocusable = true;
        Padding = new Thickness(2);
        Radii = new CornerRadii(4);
        FocusStroke = new(2, new Color(60, 110, 220));
        Cursor = Swealium.Input.Cursor.Pointer;
        bubble = new(this);
        toolTip.Content = bubble;
    }

    // Range and value.
    /// <summary>Lowest value. Raising it above <see cref="Maximum"/> also raises Maximum. Default 0.</summary>
    public double Minimum { get => minimum; set { ValidateFinite(value); minimum = value; if (maximum < value) maximum = value; Coerce(); } }
    /// <summary>Highest value. Lowering it below <see cref="Minimum"/> also lowers Minimum. Default 100.</summary>
    public double Maximum { get => maximum; set { ValidateFinite(value); maximum = value; if (minimum > value) minimum = value; Coerce(); } }
    /// <summary>
    /// Current value, clamped to the range and snapped to <see cref="StepFrequency"/>. Changes raise <see cref="ValueChanged"/>.
    /// In range mode it is the end thumb, kept at least <see cref="MinimumRange"/> above <see cref="RangeStart"/>; assigning
    /// a value below that pushes RangeStart down (dragging and keys stop at the other thumb instead).
    /// </summary>
    public double Value { get => value; set { ValidateFinite(value); SetValue(value, push: true); } }

    // Range mode.
    /// <summary>Show two thumbs that select the range <see cref="RangeStart"/>–<see cref="RangeEnd"/>. Default false.</summary>
    public bool IsRangeEnabled
    {
        get => rangeEnabled;
        set
        {
            if (rangeEnabled == value) return;
            rangeEnabled = value;
            if (!value) activeThumb = SliderThumb.End;
            Coerce();
        }
    }
    /// <summary>
    /// The start thumb's value in range mode, clamped and snapped. Assigning a value closer than <see cref="MinimumRange"/> to
    /// <see cref="RangeEnd"/> pushes the end up (as far as Maximum allows), so properties can be set in any order. Changes raise <see cref="ValueChanged"/> and <see cref="RangeStartChanged"/>. Default 0 (Minimum).
    /// </summary>
    public double RangeStart { get => rangeStart; set { ValidateFinite(value); SetStart(value, push: true); } }
    /// <summary>The end thumb's value in range mode; the same as <see cref="Value"/>.</summary>
    public double RangeEnd { get => value; set => Value = value; }
    /// <summary>Smallest allowed distance between the thumbs in range mode. Default 0 (they may meet).</summary>
    public double MinimumRange { get => minimumRange; set { if (!double.IsFinite(value) || value < 0) throw new ArgumentOutOfRangeException(nameof(value)); minimumRange = value; Coerce(); } }
    /// <summary>The thumb the keyboard moves: the last one pressed, or chosen with Tab/Shift+Tab inside the slider. End when not in range mode.</summary>
    public SliderThumb ActiveThumb
    {
        get => activeThumb;
        set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); activeThumb = rangeEnabled ? value : SliderThumb.End; }
    }
    public event Action? RangeStartChanged;
    protected virtual void OnRangeStartChanged(double oldValue, double newValue) { }
    /// <summary>Values snap to Minimum + n × StepFrequency. 0 allows any value. Default 1.</summary>
    public double StepFrequency { get => step; set { if (!double.IsFinite(value) || value < 0) throw new ArgumentOutOfRangeException(nameof(value)); step = value; Coerce(); } }
    /// <summary>Arrow-key and wheel change. Default 1.</summary>
    public double SmallChange { get => smallChange; set { ValidateStep(value); smallChange = value; } }
    /// <summary>Page Up/Down and track-click change. Default 10.</summary>
    public double LargeChange { get => largeChange; set { ValidateStep(value); largeChange = value; } }
    /// <summary>Value distance between tick marks. 0 draws none. Default 0.</summary>
    public double TickFrequency { get => tickFrequency; set { if (!double.IsFinite(value) || value < 0) throw new ArgumentOutOfRangeException(nameof(value)); tickFrequency = value; InvalidateLayout(); } }
    public SliderTickPlacement TickPlacement { get => tickPlacement; set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); tickPlacement = value; InvalidateLayout(); } }
    /// <summary>Snap to tick marks instead of <see cref="StepFrequency"/> while TickFrequency is positive. Default false.</summary>
    public bool SnapsToTicks { get; set; }
    public Orientation Orientation { get => orientation; set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); orientation = value; InvalidateLayout(); } }
    /// <summary>Put Minimum on the right (horizontal) or top (vertical). Default false.</summary>
    public bool IsDirectionReversed { get; set; }
    /// <summary>Pressing the track jumps the thumb there and starts dragging. False steps by LargeChange toward the press. Default true.</summary>
    public bool IsMoveToPointEnabled { get; set; } = true;
    /// <summary>Change the value with the mouse wheel while the pointer is over the slider. Default false, so scrolling a page is not hijacked.</summary>
    public bool IsWheelEnabled { get; set; }
    /// <summary>Raised when <see cref="Value"/> or, in range mode, <see cref="RangeStart"/> changes.</summary>
    public event Action? ValueChanged;
    public event Action? DragStarted;
    public event Action? DragCompleted;
    protected virtual void OnValueChanged(double oldValue, double newValue) { }
    public bool IsDragging => dragPointer is not null;

    // Value bubble.
    /// <summary>Show a value bubble beside the thumb while dragging. Default true.</summary>
    public bool IsThumbToolTipEnabled { get; set; } = true;
    /// <summary>Text for the bubble and the accessibility value. Default: up to two decimals in the current culture.</summary>
    public Func<double, string> ValueFormatter { get => formatter; set => formatter = value ?? throw new ArgumentNullException(nameof(value)); }
    public TextStyle ToolTipStyle { get => toolTipStyle; set { ArgumentNullException.ThrowIfNull(value); value.Validate(); toolTipStyle = value; bubble.InvalidateLayout(); } }
    public Color ToolTipBackground { get; set; } = new(38, 42, 52, 235);
    /// <summary>True while the value bubble is shown.</summary>
    public bool IsToolTipOpen => toolTip.IsOpen;

    // Geometry.
    /// <summary>Preferred length along the track when the layout does not stretch it. Default 160.</summary>
    public float PreferredLength { get => length; set { CheckBox.ValidatePositive(value); length = value; InvalidateLayout(); } }
    public float TrackThickness { get => trackThickness; set { CheckBox.ValidatePositive(value); trackThickness = value; InvalidateLayout(); } }
    /// <summary>Track corner radii. Null draws a pill.</summary>
    public CornerRadii? TrackRadii { get; set; }
    public float ThumbSize { get => thumbSize; set { CheckBox.ValidatePositive(value); thumbSize = value; InvalidateLayout(); } }
    /// <summary>Thumb corner radii. Null draws a circle.</summary>
    public CornerRadii? ThumbRadii { get; set; }
    public float ThumbBorderThickness { get => thumbBorder; set { CheckBox.ValidateNonNegative(value); thumbBorder = value; } }
    public float TickLength { get => tickLength; set { CheckBox.ValidatePositive(value); tickLength = value; InvalidateLayout(); } }

    // Colors.
    public Color TrackColor { get; set; } = new(208, 213, 222);
    /// <summary>Track part between Minimum and the thumb, or between the thumbs in range mode. Transparent hides it.</summary>
    public Color FillColor { get; set; } = new(52, 89, 160);
    public Color HoverFillColor { get; set; } = new(65, 111, 193);
    public Color ThumbColor { get; set; } = Color.White;
    public Color PressedThumbColor { get; set; } = new(226, 233, 246);
    public Color ThumbBorderColor { get; set; } = new(52, 89, 160);
    public Color HoverThumbBorderColor { get; set; } = new(65, 111, 193);
    public Color TickColor { get; set; } = new(140, 147, 160);
    public float DisabledOpacity { get => disabledOpacity; set { if (!float.IsFinite(value) || value < 0 || value > 1) throw new ArgumentOutOfRangeException(nameof(value)); disabledOpacity = value; } }

    /// <summary>Value position from 0 (Minimum) to 1 (Maximum).</summary>
    public double NormalizedValue => maximum == minimum ? 0 : (value - minimum) / (maximum - minimum);

    private bool Vertical => orientation == Orientation.Vertical;
    private float TickSpace(bool before) => tickFrequency > 0 && (tickPlacement == SliderTickPlacement.Both || tickPlacement == (before ? SliderTickPlacement.Before : SliderTickPlacement.After)) ? tickLength + tickGap : 0;
    private float Cross => Math.Max(thumbSize, trackThickness) + TickSpace(true) + TickSpace(false);

    protected override Size MeasureContent(Size available) => Vertical ? new(Cross, length) : new(length, Cross);

    /// <summary>Track rectangle in local coordinates.</summary>
    public Rect TrackBounds
    {
        get
        {
            Rect c = ContentBounds;
            float before = TickSpace(true), after = TickSpace(false);
            float band = Math.Max(thumbSize, trackThickness);
            float slack = Math.Max(0, (Vertical ? c.Width : c.Height) - before - after - band);
            float center = (Vertical ? c.X : c.Y) + before + slack / 2 + band / 2;
            return Vertical ? new(center - trackThickness / 2, c.Y, trackThickness, c.Height) : new(c.X, center - trackThickness / 2, c.Width, trackThickness);
        }
    }
    // Thumb travel along the main axis, in local coordinates.
    private (float Start, float Length) Travel
    {
        get
        {
            Rect c = ContentBounds;
            float start = (Vertical ? c.Y : c.X) + thumbSize / 2, extent = Math.Max(0, (Vertical ? c.Height : c.Width) - thumbSize);
            return (start, extent);
        }
    }
    private float PositionOf(double v)
    {
        double t = maximum == minimum ? 0 : (v - minimum) / (maximum - minimum);
        bool flip = Vertical != IsDirectionReversed; // vertical sliders grow upward
        if (flip) t = 1 - t;
        var (start, extent) = Travel;
        return start + (float)t * extent;
    }
    private double ValueAt(float position)
    {
        var (start, extent) = Travel;
        double t = extent <= 0 ? 0 : Math.Clamp((position - start) / extent, 0, 1);
        if (Vertical != IsDirectionReversed) t = 1 - t;
        return minimum + t * (maximum - minimum);
    }
    /// <summary>The (end) thumb rectangle in local coordinates.</summary>
    public Rect ThumbBounds => ThumbAt(value);
    /// <summary>The start thumb rectangle in range mode; an empty rectangle otherwise.</summary>
    public Rect StartThumbBounds => rangeEnabled ? ThumbAt(rangeStart) : default;
    private Rect ThumbAt(double v)
    {
        Rect track = TrackBounds;
        float main = PositionOf(v);
        return Vertical ? new(track.X + track.Width / 2 - thumbSize / 2, main - thumbSize / 2, thumbSize, thumbSize)
            : new(main - thumbSize / 2, track.Y + track.Height / 2 - thumbSize / 2, thumbSize, thumbSize);
    }
    private double ActiveValue => activeThumb == SliderThumb.Start && rangeEnabled ? rangeStart : value;
    private void SetActive(double v) { if (activeThumb == SliderThumb.Start && rangeEnabled) SetStart(v); else SetValue(v); }

    public override void Draw(DrawingContext context)
    {
        Rect track = TrackBounds;
        if (track.Width <= 0 || track.Height <= 0) return;
        bool enabled = IsInteractable, hover = enabled && (IsPointerOver || IsDragging);
        CornerRadii trackRadii = (TrackRadii ?? new CornerRadii(trackThickness / 2)).Normalize(new(track.Width, track.Height));
        context.FillRectangle(track, Fade(TrackColor, enabled), trackRadii);
        // The fill runs from the track's Minimum end (not the thumb's Minimum position) to the thumb center, so no
        // bare track shows between the edge and the fill.
        bool minimumAtEnd = Vertical != IsDirectionReversed;
        float thumbMain = PositionOf(value), origin = rangeEnabled ? PositionOf(rangeStart) : Vertical ? (minimumAtEnd ? track.Y + track.Height : track.Y) : (minimumAtEnd ? track.X + track.Width : track.X);
        Color fill = Fade(hover ? HoverFillColor : FillColor, enabled);
        if (fill.A > 0 && thumbMain != origin)
        {
            float a = Math.Min(thumbMain, origin), b = Math.Max(thumbMain, origin);
            Rect filled = Vertical ? new(track.X, a, track.Width, b - a) : new(a, track.Y, b - a, track.Height);
            context.FillRectangle(filled, fill, trackRadii.Normalize(new(filled.Width, filled.Height)));
        }
        DrawTicks(context, track, enabled);
        // The active thumb is drawn last so it stays on top where the thumbs overlap.
        if (rangeEnabled && activeThumb == SliderThumb.End) DrawThumb(StartThumbBounds, false);
        DrawThumb(ThumbBounds, activeThumb == SliderThumb.End);
        if (rangeEnabled && activeThumb == SliderThumb.Start) DrawThumb(StartThumbBounds, true);
        UpdateToolTip();
        void DrawThumb(Rect thumb, bool active)
        {
            CornerRadii thumbRadii = (ThumbRadii ?? new CornerRadii(thumbSize / 2)).Normalize(new(thumb.Width, thumb.Height));
            Color border = Fade(hover ? HoverThumbBorderColor : ThumbBorderColor, enabled), face = Fade(IsDragging && active ? PressedThumbColor : ThumbColor, enabled);
            if (thumbBorder > 0) ToggleVisuals.Indicator(context, thumb, thumbRadii, border, face, thumbBorder);
            else context.FillRectangle(thumb, face, thumbRadii);
        }
    }
    private void DrawTicks(DrawingContext context, Rect track, bool enabled)
    {
        if (tickFrequency <= 0 || tickPlacement == SliderTickPlacement.None || maximum <= minimum) return;
        Color color = Fade(TickColor, enabled);
        double count = Math.Floor((maximum - minimum) / tickFrequency + 1e-9);
        if (count > 2000) return; // too dense to be meaningful
        float band = Math.Max(thumbSize, trackThickness), center = Vertical ? track.X + track.Width / 2 : track.Y + track.Height / 2;
        for (int i = 0; i <= count + 1; i++)
        {
            double v = i <= count ? minimum + i * tickFrequency : maximum;
            if (i > count && Math.Abs(v - (minimum + count * tickFrequency)) < 1e-9) break;
            float main = PositionOf(v);
            if (tickPlacement == SliderTickPlacement.Inline)
            {
                float dot = Math.Max(1, trackThickness / 2);
                Rect r = Vertical ? new(center - dot / 2, main - dot / 2, dot, dot) : new(main - dot / 2, center - dot / 2, dot, dot);
                context.FillRectangle(r, color, new CornerRadii(dot / 2));
                continue;
            }
            if (tickPlacement is SliderTickPlacement.Before or SliderTickPlacement.Both) Tick(center - band / 2 - tickGap - tickLength);
            if (tickPlacement is SliderTickPlacement.After or SliderTickPlacement.Both) Tick(center + band / 2 + tickGap);
            void Tick(float cross)
            {
                Rect r = Vertical ? new(cross, main - .5f, tickLength, 1) : new(main - .5f, cross, 1, tickLength);
                context.FillRectangle(r, color);
            }
        }
    }
    private Color Fade(Color color, bool enabled) => enabled ? color : color with { A = (byte)Math.Round(color.A * disabledOpacity) };

    private void UpdateToolTip()
    {
        bool show = IsThumbToolTipEnabled && IsDragging && IsInteractable;
        if (!show) { if (toolTip.IsOpen) toolTip.Close(); return; }
        bubble.Text = formatter(ActiveValue);
        toolTip.Placement = Vertical ? PopupPlacement.Left : PopupPlacement.Top;
        if (!toolTip.IsOpen && !toolTip.Open(this)) return;
        bubble.Measure(new(float.PositiveInfinity, float.PositiveInfinity));
        Rect thumb = ToWindow(activeThumb == SliderThumb.Start && rangeEnabled ? StartThumbBounds : ThumbBounds), anchor = TransformedBounds;
        toolTip.Offset = Vertical
            ? new(0, thumb.Y + thumb.Height / 2 - anchor.Y - bubble.DesiredSize.Height / 2)
            : new(thumb.X + thumb.Width / 2 - anchor.X - bubble.DesiredSize.Width / 2, 0);
        // Sit just beside the thumb rather than beside the whole widget, on whichever side the popup opened.
        float inset = toolTip.ActualPlacement switch
        {
            PopupPlacement.Left => thumb.X - anchor.X,
            PopupPlacement.Right => thumb.X + thumb.Width - (anchor.X + anchor.Width),
            PopupPlacement.Bottom => thumb.Y + thumb.Height - (anchor.Y + anchor.Height),
            _ => thumb.Y - anchor.Y,
        };
        toolTip.Offset = Vertical ? toolTip.Offset with { X = inset } : toolTip.Offset with { Y = inset };
        toolTip.Layout();
    }

    // Value changes.
    private void SetValue(double requested, bool push = false)
    {
        double coerced = Snap(Math.Clamp(requested, minimum, maximum));
        if (push && rangeEnabled && coerced - minimumRange < rangeStart) SetStart(SnapDown(Math.Max(minimum, coerced - minimumRange)));
        double low = rangeEnabled ? Math.Min(maximum, rangeStart + minimumRange) : minimum;
        // Keep the gap; snapping down below the start moves up one interval instead.
        if (coerced < low) coerced = SnapUp(low);
        if (coerced == value) return;
        double old = value;
        value = coerced;
        OnValueChanged(old, coerced);
        ValueChanged?.Invoke();
    }
    private void SetStart(double requested, bool push = false)
    {
        double coerced = Snap(Math.Clamp(requested, minimum, maximum));
        if (push && rangeEnabled && coerced + minimumRange > value) SetValue(SnapUp(Math.Min(maximum, coerced + minimumRange)));
        if (rangeEnabled)
        {
            double high = Math.Max(minimum, value - minimumRange);
            if (coerced > high) coerced = SnapDown(high);
        }
        if (coerced == rangeStart) return;
        double old = rangeStart;
        rangeStart = coerced;
        // Outside range mode the start only follows the range limits silently.
        if (!rangeEnabled) return;
        OnRangeStartChanged(old, coerced);
        RangeStartChanged?.Invoke();
        ValueChanged?.Invoke();
    }
    private void Coerce()
    {
        // Start first so the end can respect the gap; then the start again in case the end was limited by Maximum.
        SetStart(rangeStart);
        SetValue(value);
        if (rangeEnabled) SetStart(rangeStart);
    }
    private double Interval => SnapsToTicks && tickFrequency > 0 ? tickFrequency : step;
    private double SnapUp(double v)
    {
        double interval = Interval;
        if (interval <= 0) return Math.Min(v, maximum);
        double snapped = minimum + Math.Ceiling(Math.Round((v - minimum) / interval, 9)) * interval;
        return snapped > maximum ? maximum : Math.Round(snapped, 10);
    }
    private double SnapDown(double v)
    {
        double interval = Interval;
        if (interval <= 0) return Math.Max(v, minimum);
        double snapped = minimum + Math.Floor(Math.Round((v - minimum) / interval, 9)) * interval;
        return Math.Max(minimum, Math.Round(snapped, 10));
    }
    private double Snap(double v)
    {
        double interval = SnapsToTicks && tickFrequency > 0 ? tickFrequency : step;
        if (interval <= 0) return v;
        double snapped = minimum + Math.Round((v - minimum) / interval) * interval;
        if (snapped > maximum) snapped -= interval;
        // Allow Maximum itself when the range is not a multiple of the interval.
        if (maximum - v < Math.Abs(v - snapped)) snapped = maximum;
        return Math.Clamp(Math.Round(snapped, 10), minimum, maximum);
    }
    /// <summary>Change the value by <paramref name="delta"/> after snapping, so a step always moves at least one interval.</summary>
    private void Step(double delta)
    {
        double interval = SnapsToTicks && tickFrequency > 0 ? tickFrequency : step;
        if (interval > 0 && Math.Abs(delta) < interval) delta = Math.Sign(delta) * interval;
        SetActive(ActiveValue + delta);
    }

    protected override void OnPointerInput(PointerEvent e)
    {
        base.OnPointerInput(e);
        if (e.Kind == PointerEventKind.Down && e.Button == PointerButton.Primary && dragPointer is null && IsInteractable)
        {
            float main = Vertical ? e.Position.Y : e.Position.X;
            if (rangeEnabled) activeThumb = NearestThumb(main);
            Rect thumb = activeThumb == SliderThumb.Start && rangeEnabled ? StartThumbBounds : ThumbBounds;
            bool onThumb = thumb.Contains(e.Position);
            if (onThumb) grabOffset = main - PositionOf(ActiveValue);
            else if (IsMoveToPointEnabled) { grabOffset = 0; SetActive(ValueAt(main)); }
            else
            {
                bool towardMaximum = ValueAt(main) > ActiveValue;
                Step(towardMaximum ? largeChange : -largeChange);
                e.Handled = true;
                return;
            }
            dragPointer = e.PointerId;
            e.Handled = true;
            DragStarted?.Invoke();
        }
        else if (e.Kind == PointerEventKind.Move && dragPointer == e.PointerId)
        {
            SetActive(ValueAt((Vertical ? e.Position.Y : e.Position.X) - grabOffset));
            e.Handled = true;
        }
        else if (e.Kind is PointerEventKind.Up or PointerEventKind.Cancel && dragPointer == e.PointerId)
        {
            dragPointer = null;
            e.Handled = true;
            if (toolTip.IsOpen) toolTip.Close();
            DragCompleted?.Invoke();
        }
        else if (e.Kind == PointerEventKind.Wheel && IsWheelEnabled && IsInteractable)
        {
            float delta = e.WheelDelta.Y != 0 ? e.WheelDelta.Y : e.WheelDelta.X;
            if (delta != 0) { Step(delta > 0 ? smallChange : -smallChange); e.Handled = true; }
        }
    }
    /// <summary>The thumb closer to <paramref name="main"/>. When they overlap, the one that can move toward the press.</summary>
    private SliderThumb NearestThumb(float main)
    {
        float start = PositionOf(rangeStart), end = PositionOf(value);
        float ds = Math.Abs(main - start), de = Math.Abs(main - end);
        if (Math.Abs(ds - de) < .5f)
        {
            // Overlapping thumbs: pressing toward Maximum takes the end thumb, toward Minimum the start thumb.
            double pressed = ValueAt(main);
            if (pressed > value) return SliderThumb.End;
            if (pressed < rangeStart) return SliderThumb.Start;
            return value >= maximum ? SliderThumb.Start : SliderThumb.End;
        }
        return ds < de ? SliderThumb.Start : SliderThumb.End;
    }
    protected override void OnKeyboardInput(KeyEvent e)
    {
        if (!e.IsDown || !IsInteractable) return;
        if (rangeEnabled && e.Key == Key.Tab && (e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt)) == 0)
        {
            // Tab and Shift+Tab move between the two thumbs before leaving the slider.
            bool back = e.Modifiers.HasFlag(KeyModifiers.Shift);
            if (!back && activeThumb == SliderThumb.Start) { activeThumb = SliderThumb.End; e.Handled = true; }
            else if (back && activeThumb == SliderThumb.End) { activeThumb = SliderThumb.Start; e.Handled = true; }
            return;
        }
        // Right and Up increase; reversing the direction swaps the key on the slider's own axis.
        int sign = e.Key switch
        {
            Key.Right => !Vertical && IsDirectionReversed ? -1 : 1,
            Key.Left => !Vertical && IsDirectionReversed ? 1 : -1,
            Key.Up => Vertical && IsDirectionReversed ? -1 : 1,
            Key.Down => Vertical && IsDirectionReversed ? 1 : -1,
            _ => 0
        };
        if (sign != 0) { Step(sign * smallChange); e.Handled = true; return; }
        switch (e.Key)
        {
            case Key.PageUp: Step(largeChange); e.Handled = true; break;
            case Key.PageDown: Step(-largeChange); e.Handled = true; break;
            case Key.Home: SetActive(minimum); e.Handled = true; break;
            case Key.End: SetActive(maximum); e.Handled = true; break;
        }
    }

    internal override AccessibilityRole DefaultAccessibilityRole => AccessibilityRole.Slider;
    internal override string? DefaultAccessibilityValue => rangeEnabled ? $"{formatter(rangeStart)} – {formatter(value)}" : formatter(value);
    internal override AccessibilityActions DefaultAccessibilityActions => AccessibilityActions.SetValue;
    protected override bool OnAccessibilityAction(AccessibilityActionRequest request)
    {
        if (request.Action != AccessibilityAction.SetValue || request.Value is null) return false;
        // Range mode accepts "start – end" (also "start;end", "start..end" or "start to end"); one number moves the active thumb.
        string[] parts = rangeEnabled ? request.Value.Split(["–", "—", ";", "..", " to "], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) : [request.Value];
        if (parts.Length is < 1 or > 2) return false;
        var numbers = new double[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            if (!double.TryParse(parts[i], NumberStyles.Float, CultureInfo.CurrentCulture, out numbers[i]) &&
                !double.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out numbers[i])) return false;
            if (!double.IsFinite(numbers[i])) return false;
        }
        if (numbers.Length == 2)
        {
            double low = Math.Min(numbers[0], numbers[1]), high = Math.Max(numbers[0], numbers[1]);
            // Order the updates so the gap rule never blocks the requested pair.
            if (low > value) { SetValue(high); SetStart(low); } else { SetStart(low); SetValue(high); }
        }
        else SetActive(numbers[0]);
        return true;
    }

    private static string DefaultFormat(double v) => v.ToString("0.##", CultureInfo.CurrentCulture);
    private static void ValidateFinite(double v) { if (!double.IsFinite(v)) throw new ArgumentOutOfRangeException(nameof(v)); }
    private static void ValidateStep(double v) { if (!double.IsFinite(v) || v <= 0) throw new ArgumentOutOfRangeException(nameof(v)); }

    /// <summary>The value bubble shown in a popup while dragging.</summary>
    private sealed class ValueBubble(Slider owner) : Widget
    {
        private string text = "";
        public string Text { get => text; set { if (text == value) return; text = value; InvalidateLayout(); } }
        protected override Size MeasureContent(Size available) => TextMetrics.Measure(text.Length == 0 ? " " : text, owner.toolTipStyle) is var s ? new(s.Width + 16, s.Height + 8) : default;
        public override void Draw(DrawingContext context)
        {
            var bounds = new Rect(0, 0, ActualWidth, ActualHeight);
            context.FillRectangle(bounds, owner.ToolTipBackground, new CornerRadii(Math.Min(6, ActualHeight / 2)));
            context.DrawText(text, bounds, owner.toolTipStyle, new TextOptions { Wrapping = TextWrapping.None, Alignment = TextAlignment.Center, VerticalAlignment = TextVerticalAlignment.Center });
        }
    }
}
