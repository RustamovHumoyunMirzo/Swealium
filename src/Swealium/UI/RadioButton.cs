using Swealium.Graphics;
using Swealium.Input;
namespace Swealium.UI;

/// <summary>
/// A mutually exclusive option. Checking one radio button unchecks the others in its group.
/// Without a <see cref="GroupName"/>, the group is the sibling radio buttons (same parent) that also have no group name.
/// With a group name, the group is every radio button in the same visual tree that shares that name (ordinal comparison).
/// </summary>
public class RadioButton : Widget
{
    private readonly PressTracker press;
    private string text = "";
    private TextStyle style = new();
    private bool isChecked;
    private string? groupName;
    private float indicatorSize = 18, spacing = 8;

    public RadioButton()
    {
        press = new(this);
        IsFocusable = true;
        Padding = new Thickness(4);
        Radii = new CornerRadii(4);
        FocusStroke = new(2, new Color(60, 110, 220));
        Cursor = Swealium.Input.Cursor.Pointer;
    }

    public string Text { get => text; set { ArgumentNullException.ThrowIfNull(value); text = value; InvalidateLayout(); } }
    public TextStyle Style { get => style; set { ArgumentNullException.ThrowIfNull(value); value.Validate(); style = value; InvalidateLayout(); } }
    public Color Foreground { get => Style.Foreground; set => Style = Style with { Foreground = value }; }
    public float FontSize
    {
        get => Style.FontSize;
        set { if (!float.IsFinite(value) || value <= 0) throw new ArgumentOutOfRangeException(nameof(value)); Style = Style with { FontSize = value }; }
    }
    /// <summary>Null or empty uses the sibling group. Changing the name does not change any checked state.</summary>
    public string? GroupName { get => groupName; set => groupName = string.IsNullOrEmpty(value) ? null : value; }

    /// <summary>Setting true unchecks every other member of the group. Each actual change raises <see cref="CheckedChanged"/>.</summary>
    public bool IsChecked
    {
        get => isChecked;
        set
        {
            if (isChecked == value) return;
            isChecked = value;
            if (value)
                foreach (var peer in GetGroup())
                    if (!ReferenceEquals(peer, this)) peer.IsChecked = false;
            OnCheckedChanged();
            CheckedChanged?.Invoke();
        }
    }
    public bool IsPressed => press.IsPressed;
    public event Action? CheckedChanged;

    /// <summary>Circular indicator diameter in logical units.</summary>
    public float IndicatorSize { get => indicatorSize; set { CheckBox.ValidatePositive(value); indicatorSize = value; InvalidateLayout(); } }
    public float Spacing { get => spacing; set { CheckBox.ValidateNonNegative(value); spacing = value; InvalidateLayout(); } }
    public Color IndicatorBackground { get; set; } = Color.White;
    public Color BorderColor { get; set; } = new(120, 130, 145);
    public Color HoverBorderColor { get; set; } = new(52, 89, 160);
    public Color CheckedBackground { get; set; } = new(52, 89, 160);
    public Color HoverCheckedBackground { get; set; } = new(65, 111, 193);
    public Color PressedBackground { get; set; } = new(38, 67, 125);
    public Color MarkColor { get; set; } = Color.White;

    public Rect IndicatorBounds
    {
        get
        {
            Rect content = ContentBounds;
            float size = Math.Min(IndicatorSize, Math.Max(0, Math.Min(content.Width, content.Height)));
            return new(content.X, content.Y + Math.Max(0, (content.Height - size) / 2), size, size);
        }
    }

    /// <summary>Members of this radio button's group in visual-tree order, including this instance.</summary>
    public IReadOnlyList<RadioButton> GetGroup()
    {
        if (groupName is null)
            return Parent is null ? [this] : Parent.Children.OfType<RadioButton>().Where(r => r.groupName is null).ToArray();
        Widget root = this;
        while (root.Parent is not null) root = root.Parent;
        var result = new List<RadioButton>();
        Collect(root);
        return result;
        void Collect(Widget widget)
        {
            if (widget is RadioButton radio && string.Equals(radio.groupName, groupName, StringComparison.Ordinal)) result.Add(radio);
            if (widget is Container container) foreach (var child in container.Children) Collect(child);
        }
    }

    protected override void OnClick() => IsChecked = true;
    protected virtual void OnCheckedChanged() { }

    public override void Draw(DrawingContext context)
    {
        Rect circle = IndicatorBounds;
        if (circle.Width > 0)
        {
            Color border, fill;
            if (!IsInteractable) { border = isChecked ? ToggleVisuals.DisabledMarked : ToggleVisuals.DisabledBorder; fill = isChecked ? ToggleVisuals.DisabledMarked : ToggleVisuals.DisabledFill; }
            else
            {
                Color accent = IsPressed ? PressedBackground : IsPointerOver ? HoverCheckedBackground : CheckedBackground;
                border = isChecked ? accent : IsPressed ? PressedBackground : IsPointerOver ? HoverBorderColor : BorderColor;
                fill = isChecked ? accent : IndicatorBackground;
            }
            context.FillEllipse(circle, border);
            const float thickness = 1.5f;
            if (fill != border && circle.Width > thickness * 2)
                context.FillEllipse(new(circle.X + thickness, circle.Y + thickness, circle.Width - thickness * 2, circle.Height - thickness * 2), fill);
            if (isChecked)
            {
                float dot = circle.Width * .4f;
                context.FillEllipse(new(circle.X + (circle.Width - dot) / 2, circle.Y + (circle.Height - dot) / 2, dot, dot), MarkColor);
            }
        }
        ToggleVisuals.Caption(context, Text, Style, ContentBounds, circle, Spacing);
    }

    protected override Size MeasureContent(Size available) => ToggleVisuals.Measure(Text, Style, IndicatorSize, Spacing);

    /// <summary>True when Tab navigation should stop here: the checked member, or the first eligible member of an unchecked group.</summary>
    internal bool IsTabStop
    {
        get
        {
            if (isChecked) return true;
            var group = GetGroup();
            if (group.Any(r => r.isChecked && r.IsInteractable && r.IsFocusable)) return false;
            return ReferenceEquals(group.FirstOrDefault(r => r.IsInteractable && r.IsFocusable), this);
        }
    }

    protected override void OnPointerInput(PointerEvent e)
    {
        base.OnPointerInput(e);
        press.Pointer(e);
    }
    protected override void OnKeyboardInput(KeyEvent e)
    {
        if (e.Key == Key.Space) { if (press.Keyboard(e)) PerformClick(); return; }
        if (!e.IsDown || e.Key is not (Key.Up or Key.Down or Key.Left or Key.Right)) return;
        if ((e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Super)) != 0) return;
        e.Handled = true;
        var candidates = GetGroup().Where(r => ReferenceEquals(r, this) || (r.IsInteractable && r.IsFocusable)).ToList();
        if (candidates.Count < 2) return;
        int step = e.Key is Key.Up or Key.Left ? -1 : 1;
        var next = candidates[(candidates.IndexOf(this) + step + candidates.Count) % candidates.Count];
        Widget root = this;
        while (root.Parent is not null) root = root.Parent;
        if (root.RootOwner is { } input && !input.Focus(next)) return;
        next.PerformClick();
    }
    protected override void OnFocusChanged()
    {
        if (!IsFocused) press.CancelKeyboard();
    }
}
