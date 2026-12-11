using Swealium.Accessibility;
using Swealium.Graphics;
using Swealium.Input;
using Swealium.UI.Effects;
namespace Swealium.UI;

/// <summary>Where a tooltip opens.</summary>
public enum ToolTipPlacement
{
    /// <summary>Below the mouse pointer; next to the widget (below) when opened from keyboard focus.</summary>
    Pointer,
    Top,
    Bottom,
    Left,
    Right,
}

/// <summary>
/// A small floating hint for a widget, set through <see cref="Widget.ToolTip"/>. Assign a string for plain text
/// (<c>button.ToolTip = "Save (Ctrl+S)";</c>) or a <see cref="ToolTip"/> to customize it. It opens after the pointer
/// rests on the widget for <see cref="InitialShowDelay"/>, quickly when moving from one tooltip to the next, on
/// keyboard focus, and on a touch long-press. It closes when the pointer leaves, on a press, a key, the wheel, or after
/// <see cref="ShowDuration"/>. Text wraps at MaxWidth (320 by default). Set <see cref="Content"/> to show any widget instead of text, and IsEnabled to false
/// to turn the tooltip off.
/// </summary>
public class ToolTip : Container
{
    private string text;
    private Widget? content;
    private TextStyle textStyle = new() { FontSize = 13, Foreground = new(245, 247, 250) };
    private float arrowSize = 6;
    private TimeSpan initialDelay = TimeSpan.FromMilliseconds(500), betweenDelay = TimeSpan.FromMilliseconds(80), duration = TimeSpan.FromSeconds(8), fade = TimeSpan.FromMilliseconds(120);
    private readonly DropShadow shadow = new() { Radius = new(8, 8), Offset = new(0, 2), Color = new(0, 0, 0, 60) };
    internal readonly Popup popup;
    internal Widget? owner;

    public ToolTip() : this("") { }
    public ToolTip(string text)
    {
        this.text = text ?? throw new ArgumentNullException(nameof(text));
        Layout = LayoutMode.Absolute;
        Padding = new(10, 6);
        Radii = new(6);
        Background = new(40, 44, 54, 245);
        MaxWidth = 320; // text wraps at this width
        IsHitTestVisible = false; // the pointer passes through to what is underneath
        ClipToBounds = false;     // the arrow is drawn outside the bubble
        Effects.Add(shadow);
        Accessibility.Role = AccessibilityRole.Text;
        popup = new Popup { Content = this, IsLightDismissEnabled = false, Spacing = 6 };
    }
    /// <summary>A string converts to a plain-text tooltip.</summary>
    public static implicit operator ToolTip(string text) => new(text);

    /// <summary>The hint text, wrapped at <see cref="Widget.MaxWidth"/>. Ignored when <see cref="Content"/> is set.</summary>
    public string Text { get => text; set { text = value ?? throw new ArgumentNullException(nameof(value)); InvalidateLayout(); } }
    /// <summary>A widget to show instead of the text, such as an image with a caption.</summary>
    public Widget? Content
    {
        get => content;
        set
        {
            if (ReferenceEquals(content, value)) return;
            if (content is not null) Children.Remove(content);
            content = value;
            if (value is not null) Children.Add(value);
            InvalidateLayout();
        }
    }
    public TextStyle TextStyle { get => textStyle; set { ArgumentNullException.ThrowIfNull(value); value.Validate(); textStyle = value; InvalidateLayout(); } }
    public Color BorderColor { get; set; } = Color.Transparent;
    public float BorderThickness { get; set; }
    /// <summary>The bubble's shadow. Set its Color to transparent to draw none.</summary>
    public DropShadow Shadow => shadow;
    public ToolTipPlacement Placement { get; set; } = ToolTipPlacement.Pointer;
    /// <summary>Distance between the bubble and its target. Default 6.</summary>
    public float Spacing { get => popup.Spacing; set => popup.Spacing = value; }
    /// <summary>Extra offset after placement.</summary>
    public Point Offset { get => popup.Offset; set => popup.Offset = value; }
    /// <summary>Draw a small arrow pointing at the target. Default false.</summary>
    public bool ShowArrow { get; set; }
    public float ArrowSize { get => arrowSize; set { CheckBox.ValidatePositive(value); arrowSize = value; } }
    /// <summary>Hover time before the tooltip opens. Default 500 ms.</summary>
    public TimeSpan InitialShowDelay { get => initialDelay; set => initialDelay = NonNegative(value); }
    /// <summary>Hover time when another tooltip closed moments ago, so moving across a toolbar feels instant. Default 80 ms.</summary>
    public TimeSpan BetweenShowDelay { get => betweenDelay; set => betweenDelay = NonNegative(value); }
    /// <summary>How long the tooltip stays open. Zero keeps it open until the pointer leaves. Default 8 s.</summary>
    public TimeSpan ShowDuration { get => duration; set => duration = NonNegative(value); }
    /// <summary>Fade-in time; zero shows it at once. Default 120 ms.</summary>
    public TimeSpan FadeDuration { get => fade; set => fade = NonNegative(value); }
    /// <summary>Open when the widget gets keyboard focus (Tab). Default true.</summary>
    public bool ShowOnKeyboardFocus { get; set; } = true;
    public bool IsOpen => popup.IsOpen;
    /// <summary>The widget whose tooltip this is while open.</summary>
    public Widget? PlacementTarget => owner;
    /// <summary>Raised before opening; set Cancel to keep it closed, or change the text for the moment.</summary>
    public event Action<ToolTipOpeningEvent>? Opening;
    public event Action? Opened;
    public event Action? Closed;
    protected virtual void OnOpening(ToolTipOpeningEvent e) { }

    private static TimeSpan NonNegative(TimeSpan value) => value < TimeSpan.Zero ? throw new ArgumentOutOfRangeException(nameof(value)) : value;

    /// <summary>Opens the tooltip for <paramref name="target"/> now, next to it. False when it cannot open.</summary>
    public bool ShowAt(Widget target) => Open(target, null);
    /// <summary>Closes the tooltip.</summary>
    public void Close()
    {
        if (!popup.IsOpen) return;
        popup.Close();
        owner = null;
        Closed?.Invoke();
    }
    internal bool Open(Widget target, Point? pointer)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (!IsEnabled || (content is null && text.Length == 0)) return false;
        var e = new ToolTipOpeningEvent(target);
        OnOpening(e);
        Opening?.Invoke(e);
        if (e.Cancel) return false;
        if (pointer is { } p && Placement == ToolTipPlacement.Pointer)
        {
            // Below the cursor's hot spot, clear of a typical 16–20 unit arrow cursor.
            popup.AnchorRect = new Rect(p.X, p.Y, 1, 18);
            popup.Placement = PopupPlacement.Bottom;
        }
        else
        {
            popup.AnchorRect = null;
            popup.Placement = Placement switch
            {
                ToolTipPlacement.Top => PopupPlacement.Top,
                ToolTipPlacement.Left => PopupPlacement.Left,
                ToolTipPlacement.Right => PopupPlacement.Right,
                _ => PopupPlacement.Bottom,
            };
        }
        popup.CenterOnAnchor = popup.AnchorRect is null;
        owner = target;
        if (!popup.Open(target)) { owner = null; return false; }
        Opacity = fade > TimeSpan.Zero ? 0 : 1;
        Opened?.Invoke();
        return true;
    }

    protected override Size MeasureContent(Size available)
    {
        float inner = float.IsFinite(available.Width) ? Math.Max(1, available.Width) : 300;
        if (content is not null) { content.Measure(new(inner, available.Height)); return content.DesiredSize; }
        using var layout = new TextLayout(text.Length > 0 ? text : " ", textStyle, new TextOptions { Wrapping = TextWrapping.Word }, inner);
        return new(Math.Min(inner, layout.Size.Width + 0.5f), layout.Size.Height);
    }
    protected override void ArrangeContent(Rect bounds) => content?.ArrangeSlot(bounds, Alignment.Stretch, Alignment.Stretch, true, true);
    public override void Draw(DrawingContext context)
    {
        Rect box = new(0, 0, ActualWidth, ActualHeight);
        if (ShowArrow && owner is not null) DrawArrow(context, box);
        context.FillRectangle(box, Background, Radii);
        if (BorderThickness > 0) context.StrokeRectangle(box, BorderColor, Radii, BorderThickness);
        if (content is null) context.DrawText(text, ContentBounds, textStyle, new TextOptions { Wrapping = TextWrapping.Word });
    }
    private void DrawArrow(DrawingContext context, Rect box)
    {
        Rect target = popup.AnchorRect ?? owner!.TransformedBounds;
        Rect self = popup.Bounds;
        float s = arrowSize, r = Math.Max(Radii.TopLeft, Radii.BottomRight) + s;
        using var path = new VectorPath();
        switch (popup.ActualPlacement)
        {
            case PopupPlacement.Bottom:
            case PopupPlacement.Top:
            {
                float x = Math.Clamp(target.X + target.Width / 2 - self.X, r, Math.Max(r, box.Width - r));
                float edge = popup.ActualPlacement == PopupPlacement.Bottom ? 0 : box.Height, tip = popup.ActualPlacement == PopupPlacement.Bottom ? -s : box.Height + s;
                path.MoveTo(new(x - s, edge)).LineTo(new(x, tip)).LineTo(new(x + s, edge)).Close();
                break;
            }
            default:
            {
                float y = Math.Clamp(target.Y + target.Height / 2 - self.Y, r, Math.Max(r, box.Height - r));
                float edge = popup.ActualPlacement == PopupPlacement.Right ? 0 : box.Width, tip = popup.ActualPlacement == PopupPlacement.Right ? -s : box.Width + s;
                path.MoveTo(new(edge, y - s)).LineTo(new(tip, y)).LineTo(new(edge, y + s)).Close();
                break;
            }
        }
        context.FillPath(path, Background);
    }
}

/// <summary>Raised before a tooltip opens.</summary>
public sealed class ToolTipOpeningEvent(Widget target)
{
    /// <summary>The widget the tooltip is for.</summary>
    public Widget Target { get; } = target;
    public bool Cancel { get; set; }
}
