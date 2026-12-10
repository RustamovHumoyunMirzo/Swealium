using Swealium.Graphics;
using Swealium.Input;
namespace Swealium.UI;

/// <summary>Visual and semantic state of a <see cref="CheckBox"/>.</summary>
public enum CheckState { Unchecked, Checked, Indeterminate }

/// <summary>
/// A two- or three-state check box with an optional shaped caption. Pointer release, Space, and the
/// accessibility Invoke action all toggle through <see cref="Widget.PerformClick"/>.
/// </summary>
public class CheckBox : Widget
{
    private readonly PressTracker press;
    private string text = "";
    private TextStyle style = new();
    private CheckState checkState;
    private float indicatorSize = 18, spacing = 8;

    public CheckBox()
    {
        press = new(this);
        IsFocusable = true;
        Padding = new Thickness(4);
        Radii = new CornerRadii(4);
        FocusStroke = new(2, new Color(60, 110, 220));
        Cursor = Swealium.Input.Cursor.Pointer;
    }

    /// <summary>Caption drawn after the indicator. Empty draws the indicator alone.</summary>
    public string Text { get => text; set { ArgumentNullException.ThrowIfNull(value); text = value; InvalidateLayout(); } }
    public TextStyle Style { get => style; set { ArgumentNullException.ThrowIfNull(value); value.Validate(); style = value; InvalidateLayout(); } }
    public Color Foreground { get => Style.Foreground; set => Style = Style with { Foreground = value }; }
    public float FontSize
    {
        get => Style.FontSize;
        set { if (!float.IsFinite(value) || value <= 0) throw new ArgumentOutOfRangeException(nameof(value)); Style = Style with { FontSize = value }; }
    }

    /// <summary>Full state. Assigning a different value raises <see cref="CheckedChanged"/>.</summary>
    public CheckState CheckState
    {
        get => checkState;
        set
        {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            if (checkState == value) return;
            checkState = value;
            OnCheckedChanged();
            CheckedChanged?.Invoke();
        }
    }
    /// <summary>True only for <see cref="CheckState.Checked"/>. Assigning maps to Checked/Unchecked.</summary>
    public bool IsChecked { get => checkState == CheckState.Checked; set => CheckState = value ? CheckState.Checked : CheckState.Unchecked; }
    /// <summary>When true, user activation includes Indeterminate in the cycle. Indeterminate can always be assigned in code.</summary>
    public bool IsThreeState { get; set; }
    public bool IsPressed => press.IsPressed;
    public event Action? CheckedChanged;

    /// <summary>Square indicator edge length in logical units.</summary>
    public float IndicatorSize { get => indicatorSize; set { ValidatePositive(value); indicatorSize = value; InvalidateLayout(); } }
    /// <summary>Gap between the indicator and a non-empty caption.</summary>
    public float Spacing { get => spacing; set { ValidateNonNegative(value); spacing = value; InvalidateLayout(); } }
    public CornerRadii IndicatorRadii { get; set; } = new(4);
    public Color IndicatorBackground { get; set; } = Color.White;
    public Color BorderColor { get; set; } = new(120, 130, 145);
    public Color HoverBorderColor { get; set; } = new(52, 89, 160);
    public Color CheckedBackground { get; set; } = new(52, 89, 160);
    public Color HoverCheckedBackground { get; set; } = new(65, 111, 193);
    public Color PressedBackground { get; set; } = new(38, 67, 125);
    public Color MarkColor { get; set; } = Color.White;

    /// <summary>Indicator rectangle in local coordinates, vertically centered within ContentBounds.</summary>
    public Rect IndicatorBounds
    {
        get
        {
            Rect content = ContentBounds;
            float size = Math.Min(IndicatorSize, Math.Max(0, Math.Min(content.Width, content.Height)));
            return new(content.X, content.Y + Math.Max(0, (content.Height - size) / 2), size, size);
        }
    }

    /// <summary>
    /// Advances to the next state, as user activation does. Three-state boxes cycle
    /// Unchecked → Checked → Indeterminate → Unchecked. Two-state boxes alternate, and an
    /// Indeterminate value assigned in code (for example a partial "select all") becomes Checked.
    /// </summary>
    public void Toggle() => CheckState = checkState switch
    {
        CheckState.Unchecked => CheckState.Checked,
        CheckState.Checked => IsThreeState ? CheckState.Indeterminate : CheckState.Unchecked,
        _ => IsThreeState ? CheckState.Unchecked : CheckState.Checked
    };

    protected override void OnClick() => Toggle();
    protected virtual void OnCheckedChanged() { }

    public override void Draw(DrawingContext context)
    {
        Rect box = IndicatorBounds;
        bool marked = checkState != CheckState.Unchecked;
        if (box.Width > 0)
        {
            var radii = IndicatorRadii.Normalize(new(box.Width, box.Height));
            if (!IsInteractable)
            {
                ToggleVisuals.Indicator(context, box, radii, marked ? ToggleVisuals.DisabledMarked : ToggleVisuals.DisabledBorder, marked ? ToggleVisuals.DisabledMarked : ToggleVisuals.DisabledFill);
            }
            else
            {
                Color accent = IsPressed ? PressedBackground : IsPointerOver ? HoverCheckedBackground : CheckedBackground;
                Color border = marked ? accent : IsPressed ? PressedBackground : IsPointerOver ? HoverBorderColor : BorderColor;
                ToggleVisuals.Indicator(context, box, radii, border, marked ? accent : IndicatorBackground);
            }
            if (checkState == CheckState.Checked) DrawCheckMark(context, box);
            if (checkState == CheckState.Indeterminate)
            {
                float thickness = Math.Max(1, box.Height * .14f);
                context.FillRectangle(new(box.X + box.Width * .25f, box.Y + (box.Height - thickness) / 2, box.Width * .5f, thickness), MarkColor, thickness / 2);
            }
        }
        ToggleVisuals.Caption(context, Text, Style, ContentBounds, box, Spacing);
    }

    private void DrawCheckMark(DrawingContext context, Rect box)
    {
        using var path = new VectorPath()
            .MoveTo(new(box.X + box.Width * .24f, box.Y + box.Height * .53f))
            .LineTo(new(box.X + box.Width * .42f, box.Y + box.Height * .71f))
            .LineTo(new(box.X + box.Width * .77f, box.Y + box.Height * .32f));
        context.StrokePath(path, MarkColor, Math.Max(1, box.Width * .13f), PathLineCap.Round, PathLineJoin.Round);
    }

    protected override Size MeasureContent(Size available) => ToggleVisuals.Measure(Text, Style, IndicatorSize, Spacing);

    protected override void OnPointerInput(PointerEvent e)
    {
        base.OnPointerInput(e);
        press.Pointer(e);
    }
    protected override void OnKeyboardInput(KeyEvent e)
    {
        if (e.Key != Key.Space) return;
        if (press.Keyboard(e)) PerformClick();
    }
    protected override void OnFocusChanged()
    {
        if (!IsFocused) press.CancelKeyboard();
    }

    internal static void ValidatePositive(float value)
    {
        if (!float.IsFinite(value) || value <= 0) throw new ArgumentOutOfRangeException(nameof(value));
    }
    internal static void ValidateNonNegative(float value)
    {
        if (!float.IsFinite(value) || value < 0) throw new ArgumentOutOfRangeException(nameof(value));
    }
}

/// <summary>Drawing and measuring shared by CheckBox and RadioButton.</summary>
internal static class ToggleVisuals
{
    internal static readonly Color DisabledBorder = new(175, 178, 185), DisabledFill = new(228, 230, 234), DisabledMarked = new(150, 153, 160);
    internal static readonly TextOptions CaptionOptions = new() { Wrapping = TextWrapping.None, VerticalAlignment = TextVerticalAlignment.Center };

    internal static Size Measure(string text, TextStyle style, float indicator, float spacing)
    {
        if (text.Length == 0) return new(indicator, indicator);
        Size caption = TextMetrics.Measure(text, style);
        return new(indicator + spacing + caption.Width, Math.Max(indicator, caption.Height));
    }

    internal static void Caption(DrawingContext context, string text, TextStyle style, Rect content, Rect indicator, float spacing)
    {
        if (text.Length == 0) return;
        float x = content.X + indicator.Width + spacing;
        float width = content.X + content.Width - x;
        if (width > 0) context.DrawText(text, new(x, content.Y, width, content.Height), style, CaptionOptions);
    }

    /// <summary>Fills a border-colored shape, then the inner fill inset by a 1.5-unit border.</summary>
    internal static void Indicator(DrawingContext context, Rect box, CornerRadii radii, Color border, Color fill)
    {
        context.FillRectangle(box, border, radii);
        const float thickness = 1.5f;
        if (box.Width <= thickness * 2 || box.Height <= thickness * 2 || border == fill) return;
        var inner = new Rect(box.X + thickness, box.Y + thickness, box.Width - thickness * 2, box.Height - thickness * 2);
        context.FillRectangle(inner, fill, new CornerRadii(
            Math.Max(0, radii.TopLeft - thickness), Math.Max(0, radii.TopRight - thickness),
            Math.Max(0, radii.BottomRight - thickness), Math.Max(0, radii.BottomLeft - thickness)));
    }
}
