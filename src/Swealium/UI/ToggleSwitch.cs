using System.Diagnostics;
using Swealium.Animation;
using Swealium.Graphics;
using Swealium.Input;
namespace Swealium.UI;

/// <summary>Which side of the switch track a <see cref="ToggleSwitch"/> caption is drawn on.</summary>
public enum SwitchLabelPlacement { After, Before }

/// <summary>
/// An on/off switch with a sliding thumb. Click, tap, Space and the accessibility Invoke action toggle it,
/// and the thumb can be dragged. The thumb and colors animate between states unless <see cref="IsAnimated"/>
/// is false. Unlike a check box, a switch is meant to take effect immediately.
/// </summary>
public class ToggleSwitch : Widget
{
    private readonly PressTracker press;
    private string text = "", onText = "", offText = "";
    private TextStyle style = new();
    private bool isOn;
    private float trackWidth = 44, trackHeight = 24, thumbInset = 3, spacing = 10, pressedThumbGrowth = 4;
    private float? thumbSize;
    private TimeSpan duration = TimeSpan.FromMilliseconds(180);
    private Func<double, double> easing = Easing.CubicOut;

    // Animation: the thumb moves from animationFrom to the current state's end (0 or 1) over Duration.
    private float animationFrom;
    private long animationStart;
    private bool animating;

    // Dragging the thumb.
    private PointerId? dragPointer;
    private float dragStartX, dragStartPosition, dragPosition;
    private bool dragged;

    internal Func<long> Clock { get; set; } = Stopwatch.GetTimestamp;

    public ToggleSwitch()
    {
        press = new(this);
        IsFocusable = true;
        Padding = new Thickness(4);
        Radii = new CornerRadii(6);
        FocusStroke = new(2, new Color(60, 110, 220));
        Cursor = Swealium.Input.Cursor.Pointer;
    }

    /// <summary>On or off. Assigning a different value animates the thumb and raises <see cref="Toggled"/>.</summary>
    public bool IsOn
    {
        get => isOn;
        set
        {
            if (isOn == value) return;
            float from = ThumbPosition;
            isOn = value;
            StartAnimation(from);
            OnToggled();
            Toggled?.Invoke();
        }
    }
    public event Action? Toggled;
    protected virtual void OnToggled() { }
    public void Toggle() => IsOn = !IsOn;
    public bool IsPressed => press.IsPressed;
    /// <summary>True while the thumb is being dragged with a pointer.</summary>
    public bool IsDragging => dragPointer is not null && dragged;

    /// <summary>Caption beside the switch. Empty draws the switch alone.</summary>
    public string Text { get => text; set { ArgumentNullException.ThrowIfNull(value); text = value; InvalidateLayout(); } }
    /// <summary>Optional state text after the caption while on, such as "On". Empty shows nothing.</summary>
    public string OnText { get => onText; set { ArgumentNullException.ThrowIfNull(value); onText = value; InvalidateLayout(); } }
    /// <summary>Optional state text after the caption while off, such as "Off".</summary>
    public string OffText { get => offText; set { ArgumentNullException.ThrowIfNull(value); offText = value; InvalidateLayout(); } }
    public TextStyle Style { get => style; set { ArgumentNullException.ThrowIfNull(value); value.Validate(); style = value; InvalidateLayout(); } }
    public Color Foreground { get => Style.Foreground; set => Style = Style with { Foreground = value }; }
    public float FontSize { get => Style.FontSize; set { CheckBox.ValidatePositive(value); Style = Style with { FontSize = value }; } }
    public SwitchLabelPlacement LabelPlacement { get => placement; set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); placement = value; } }
    private SwitchLabelPlacement placement;
    /// <summary>Gap between the track and the caption.</summary>
    public float Spacing { get => spacing; set { CheckBox.ValidateNonNegative(value); spacing = value; InvalidateLayout(); } }

    // Geometry.
    public float TrackWidth { get => trackWidth; set { CheckBox.ValidatePositive(value); trackWidth = value; InvalidateLayout(); } }
    public float TrackHeight { get => trackHeight; set { CheckBox.ValidatePositive(value); trackHeight = value; InvalidateLayout(); } }
    /// <summary>Track corner radii. Null draws a pill (half the track height).</summary>
    public CornerRadii? TrackRadii { get; set; }
    /// <summary>Thumb diameter. Null fits the track: TrackHeight − 2 × ThumbInset.</summary>
    public float? ThumbSize { get => thumbSize; set { if (value is { } size) CheckBox.ValidatePositive(size); thumbSize = value; } }
    /// <summary>Gap between the thumb and the track edge.</summary>
    public float ThumbInset { get => thumbInset; set { CheckBox.ValidateNonNegative(value); thumbInset = value; } }
    /// <summary>Extra width the thumb stretches by while pressed. 0 disables the effect. Default 4.</summary>
    public float PressedThumbGrowth { get => pressedThumbGrowth; set { CheckBox.ValidateNonNegative(value); pressedThumbGrowth = value; } }
    /// <summary>Thumb corner radii. Null draws a circle (or a capsule while stretched).</summary>
    public CornerRadii? ThumbRadii { get; set; }
    /// <summary>Track border thickness. 0 draws no border. Default 1.5.</summary>
    public float BorderThickness { get => borderThickness; set { CheckBox.ValidateNonNegative(value); borderThickness = value; } }
    private float borderThickness = 1.5f;

    // Colors.
    public Color OffTrackColor { get; set; } = new(255, 255, 255);
    public Color OnTrackColor { get; set; } = new(52, 89, 160);
    public Color HoverOffTrackColor { get; set; } = new(240, 243, 248);
    public Color HoverOnTrackColor { get; set; } = new(65, 111, 193);
    public Color OffBorderColor { get; set; } = new(120, 130, 145);
    public Color OnBorderColor { get; set; } = new(52, 89, 160);
    public Color OffThumbColor { get; set; } = new(95, 104, 118);
    public Color OnThumbColor { get; set; } = Color.White;
    /// <summary>Opacity multiplier applied to the switch while disabled. Default 0.45.</summary>
    public float DisabledOpacity { get => disabledOpacity; set { if (!float.IsFinite(value) || value < 0 || value > 1) throw new ArgumentOutOfRangeException(nameof(value)); disabledOpacity = value; } }
    private float disabledOpacity = .45f;

    // Animation.
    /// <summary>Animate the thumb and colors when the state changes. False snaps immediately. Default true.</summary>
    public bool IsAnimated { get; set; } = true;
    /// <summary>Animation length. Zero snaps. Default 180 ms.</summary>
    public TimeSpan AnimationDuration { get => duration; set { if (value < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(value)); duration = value; } }
    /// <summary>Easing curve from <see cref="Easing"/> or any function mapping 0..1 to 0..1. Default CubicOut.</summary>
    public Func<double, double> AnimationEasing { get => easing; set => easing = value ?? throw new ArgumentNullException(nameof(value)); }
    /// <summary>True while the thumb is still moving toward its resting position.</summary>
    public bool IsAnimating => animating && RawProgress < 1;

    /// <summary>Thumb position from 0 (off) to 1 (on), including animation and dragging.</summary>
    public float ThumbPosition
    {
        get
        {
            if (IsDragging) return dragPosition;
            float target = isOn ? 1 : 0;
            if (!animating) return target;
            double progress = RawProgress;
            if (progress >= 1) { animating = false; return target; }
            double eased = Math.Clamp(easing(progress), -0.5, 1.5);
            return (float)(animationFrom + (target - animationFrom) * eased);
        }
    }
    private double RawProgress => duration <= TimeSpan.Zero ? 1 : (Clock() - animationStart) / (double)Stopwatch.Frequency / duration.TotalSeconds;
    private void StartAnimation(float from)
    {
        float target = isOn ? 1 : 0;
        if (!IsAnimated || duration <= TimeSpan.Zero || from == target) { animating = false; return; }
        animationFrom = from; animationStart = Clock(); animating = true;
    }

    /// <summary>Track rectangle in local coordinates.</summary>
    public Rect TrackBounds
    {
        get
        {
            Rect content = ContentBounds;
            float width = Math.Min(trackWidth, Math.Max(0, content.Width)), height = Math.Min(trackHeight, Math.Max(0, content.Height));
            float x = placement == SwitchLabelPlacement.Before ? content.X + content.Width - width : content.X;
            return new(x, content.Y + Math.Max(0, (content.Height - height) / 2), width, height);
        }
    }
    /// <summary>Thumb rectangle in local coordinates at the current <see cref="ThumbPosition"/>.</summary>
    public Rect ThumbBounds
    {
        get
        {
            Rect track = TrackBounds;
            float size = Math.Max(0, Math.Min(thumbSize ?? trackHeight - 2 * thumbInset, Math.Min(track.Height, track.Width)));
            float grow = IsPressed || IsDragging ? Math.Min(pressedThumbGrowth, Math.Max(0, track.Width - 2 * thumbInset - size)) : 0;
            float width = size + grow;
            float travel = Math.Max(0, track.Width - 2 * thumbInset - width);
            float position = Math.Clamp(ThumbPosition, -0.25f, 1.25f);
            return new(track.X + thumbInset + travel * position, track.Y + (track.Height - size) / 2, width, size);
        }
    }
    private string StateText => isOn ? onText : offText;
    private string Caption => StateText.Length == 0 ? text : text.Length == 0 ? StateText : text + "  " + StateText;

    protected override Size MeasureContent(Size available)
    {
        string caption = Caption;
        if (caption.Length == 0) return new(trackWidth, trackHeight);
        // Reserve room for the longer state text so the layout does not jump when toggled.
        string widest = text.Length == 0 ? (onText.Length >= offText.Length ? onText : offText) : text + "  " + (onText.Length >= offText.Length ? onText : offText);
        Size measured = TextMetrics.Measure(widest.TrimEnd(), Style);
        return new(trackWidth + spacing + measured.Width, Math.Max(trackHeight, measured.Height));
    }

    public override void Draw(DrawingContext context)
    {
        Rect track = TrackBounds;
        if (track.Width > 0 && track.Height > 0)
        {
            float t = Math.Clamp(ThumbPosition, 0, 1);
            bool hover = IsPointerOver && IsInteractable;
            Color offTrack = hover ? HoverOffTrackColor : OffTrackColor, onTrack = hover ? HoverOnTrackColor : OnTrackColor;
            Color fill = AnimationValues.Color(offTrack, onTrack, t);
            Color border = AnimationValues.Color(OffBorderColor, OnBorderColor, t);
            Color thumb = AnimationValues.Color(OffThumbColor, OnThumbColor, t);
            if (!IsInteractable) { fill = Fade(fill); border = Fade(border); thumb = Fade(thumb); }
            CornerRadii radii = (TrackRadii ?? new CornerRadii(track.Height / 2)).Normalize(new(track.Width, track.Height));
            if (borderThickness > 0) ToggleVisualsFill(context, track, radii, border, fill, borderThickness);
            else context.FillRectangle(track, fill, radii);
            Rect knob = ThumbBounds;
            if (knob.Width > 0 && knob.Height > 0)
                context.FillRectangle(knob, thumb, (ThumbRadii ?? new CornerRadii(knob.Height / 2)).Normalize(new(knob.Width, knob.Height)));
        }
        string caption = Caption;
        if (caption.Length > 0)
        {
            Rect content = ContentBounds;
            float x = placement == SwitchLabelPlacement.Before ? content.X : track.X + track.Width + spacing;
            float width = placement == SwitchLabelPlacement.Before ? track.X - spacing - content.X : content.X + content.Width - x;
            TextStyle captionStyle = IsInteractable ? Style : Style with { Foreground = Fade(Style.Foreground) };
            if (width > 0) context.DrawText(caption, new(x, content.Y, width, content.Height), captionStyle, ToggleVisuals.CaptionOptions);
        }
    }
    private Color Fade(Color color) => color with { A = (byte)Math.Round(color.A * disabledOpacity) };
    private static void ToggleVisualsFill(DrawingContext context, Rect box, CornerRadii radii, Color border, Color fill, float thickness)
    {
        context.FillRectangle(box, border, radii);
        if (box.Width <= thickness * 2 || box.Height <= thickness * 2 || border == fill) return;
        var inner = new Rect(box.X + thickness, box.Y + thickness, box.Width - thickness * 2, box.Height - thickness * 2);
        context.FillRectangle(inner, fill, new CornerRadii(Math.Max(0, radii.TopLeft - thickness), Math.Max(0, radii.TopRight - thickness),
            Math.Max(0, radii.BottomRight - thickness), Math.Max(0, radii.BottomLeft - thickness)));
    }

    protected override void OnClick() { if (!dragged) Toggle(); }

    protected override void OnPointerInput(PointerEvent e)
    {
        base.OnPointerInput(e);
        press.Pointer(e);
        if (e.Kind == PointerEventKind.Down && e.Button == PointerButton.Primary && dragPointer is null)
        {
            dragPointer = e.PointerId; dragStartX = e.Position.X; dragStartPosition = dragPosition = ThumbPosition; dragged = false;
        }
        else if (e.Kind == PointerEventKind.Move && dragPointer == e.PointerId)
        {
            Rect track = TrackBounds, knob = ThumbBounds;
            float travel = Math.Max(1, track.Width - 2 * thumbInset - knob.Width);
            float dx = e.Position.X - dragStartX;
            if (!dragged && Math.Abs(dx) >= 4) dragged = true;
            if (dragged) { dragPosition = Math.Clamp(dragStartPosition + dx / travel, 0, 1); e.Handled = true; }
        }
        else if (e.Kind is PointerEventKind.Up or PointerEventKind.Cancel && dragPointer == e.PointerId)
        {
            bool wasDragged = dragged;
            float released = dragPosition;
            dragPointer = null;
            if (wasDragged)
            {
                e.Handled = true; // no click: the drag decides the state
                if (e.Kind == PointerEventKind.Up) SetFromDrag(released >= .5f, released);
                else StartAnimation(released);
            }
            dragged = false;
        }
    }
    private void SetFromDrag(bool on, float from)
    {
        if (isOn == on) { StartAnimation(from); return; }
        isOn = on; StartAnimation(from); OnToggled(); Toggled?.Invoke();
    }
    protected override void OnKeyboardInput(KeyEvent e)
    {
        if (e.Key is not (Key.Space or Key.Enter)) return;
        if (press.Keyboard(e)) PerformClick();
    }
    protected override void OnFocusChanged()
    {
        if (!IsFocused) press.CancelKeyboard();
    }
}
