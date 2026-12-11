using Swealium.Accessibility;
using Swealium.Graphics;
using Swealium.Input;
namespace Swealium.UI;

/// <summary>
/// A button that opens a <see cref="MenuFlyout"/>. In split mode (<see cref="IsSplit"/>) the main part raises
/// <see cref="Widget.Click"/> and only the arrow part opens the menu. Alt+Down or Down opens the menu from the keyboard.
/// </summary>
public class MenuButton : Button
{
    private MenuFlyout flyout = new();
    private bool split, arrowPress;
    private float arrowWidth = 30;

    public MenuButton()
    {
        Accessibility.Role = AccessibilityRole.Button;
        flyout.Placement = PopupPlacement.Bottom;
    }
    /// <summary>The menu. Its items are the button's items.</summary>
    public MenuFlyout Flyout { get => flyout; set { ArgumentNullException.ThrowIfNull(value); if (flyout.IsOpen) flyout.Close(); flyout = value; } }
    public MenuItemCollection Items => flyout.Items;
    /// <summary>Split into a command part and an arrow part that opens the menu. Default false.</summary>
    public bool IsSplit { get => split; set { split = value; InvalidateLayout(); } }
    /// <summary>Width of the arrow part. Default 30.</summary>
    public float ArrowWidth { get => arrowWidth; set { CheckBox.ValidatePositive(value); arrowWidth = value; InvalidateLayout(); } }
    /// <summary>Whether to draw the drop-down chevron. Default true.</summary>
    public bool IsChevronVisible { get; set; } = true;
    public Color DividerColor { get; set; } = new(255, 255, 255, 90);
    public bool IsMenuOpen => flyout.IsOpen;
    /// <summary>Bounds of the arrow part (the chevron area) in local coordinates.</summary>
    public Rect ArrowBounds => new(ActualWidth - (split || IsChevronVisible ? arrowWidth : 0), 0, split || IsChevronVisible ? arrowWidth : 0, ActualHeight);
    /// <summary>Opens the menu below the button.</summary>
    public bool OpenMenu() => flyout.Show(this, false) || false;

    protected override Size MeasureContent(Size available)
    {
        Size size = base.MeasureContent(available);
        return (split || IsChevronVisible) ? new(size.Width + arrowWidth - (split ? 0 : 8), size.Height) : size;
    }
    public override void Draw(DrawingContext context)
    {
        Color background = !IsInteractable ? new(65, 65, 70) : IsPressed && !arrowPress ? PressedBackground : IsPointerOver || flyout.IsOpen ? HoverBackground : Background;
        context.FillRectangle(new(0, 0, ActualWidth, ActualHeight), background, Radii);
        Rect arrow = ArrowBounds;
        if (split && (arrowPress || flyout.IsOpen)) context.FillRectangle(arrow, PressedBackground, new CornerRadii(0, Radii.TopRight, Radii.BottomRight, 0));
        Rect text = ContentBounds;
        if (split || IsChevronVisible) text = new(text.X, text.Y, Math.Max(0, arrow.X - text.X - (split ? Padding.Right : 0) + (split ? 0 : 8)), text.Height);
        context.DrawText(Text, text, Style, new TextOptions { Wrapping = TextWrapping.None, Alignment = TextAlignment.Center, VerticalAlignment = TextVerticalAlignment.Center });
        if (split) context.FillRectangle(new(arrow.X, 6, 1, Math.Max(0, ActualHeight - 12)), DividerColor);
        if (split || IsChevronVisible) ComboBox.DrawChevron(context, arrow.X + arrow.Width / 2, ActualHeight / 2, 8, Style.Foreground, flyout.IsOpen);
    }
    protected override void OnClick()
    {
        if (!split) OpenMenu();
    }
    protected override void OnPointerInput(PointerEvent e)
    {
        if (split && e.Button == PointerButton.Primary)
        {
            if (e.Kind == PointerEventKind.Down && ArrowBounds.Contains(e.Position)) { arrowPress = true; e.Handled = true; OpenMenu(); return; }
            if (e.Kind == PointerEventKind.Up && arrowPress) { arrowPress = false; e.Handled = true; return; }
        }
        if (e.Kind == PointerEventKind.Cancel) arrowPress = false;
        base.OnPointerInput(e);
    }
    protected override void OnKeyboardInput(KeyEvent e)
    {
        if (e.IsDown && (e.Key == Key.Down || (e.Key == Key.Up && e.Modifiers.HasFlag(KeyModifiers.Alt))))
        {
            e.Handled = flyout.Show(this, true);
            return;
        }
        base.OnKeyboardInput(e);
    }
    internal override AccessibilityState DefaultAccessibilityState => base.DefaultAccessibilityState | AccessibilityState.Expandable | (flyout.IsOpen ? AccessibilityState.Expanded : 0);
}
