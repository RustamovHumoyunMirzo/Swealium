using Swealium.Graphics;
using Swealium.Input;
namespace Swealium.UI;

/// <summary>How a <see cref="WindowDragHandle"/> moves its window.</summary>
public enum WindowDragMode
{
    /// <summary>
    /// The operating system drags the window (a native title-bar region), with its snapping and double-click maximize.
    /// Falls back to Managed where the platform offers no native regions.
    /// </summary>
    System,
    /// <summary>
    /// Swealium moves the window with <see cref="SwealiumWindow.BeginMove"/> and reports every step, including the window
    /// under the pointer, so docking layouts can show drop targets and dock on release.
    /// </summary>
    Managed,
}

/// <summary>Raised when the pointer has moved far enough on a <see cref="WindowDragHandle"/> to start a drag.</summary>
public sealed class WindowDragStartingEvent
{
    internal WindowDragStartingEvent(Point position, Point? screen) { Position = position; ScreenPoint = screen; }
    /// <summary>Where the drag started, in the handle's coordinates.</summary>
    public Point Position { get; }
    /// <summary>The pointer in screen coordinates, when the handle is in a window.</summary>
    public Point? ScreenPoint { get; }
    /// <summary>
    /// Set to keep the window still, for example to tear a docked panel off into a new window instead
    /// (create it, then call its BeginMove while the button is still down).
    /// </summary>
    public bool Cancel { get; set; }
}

/// <summary>
/// An area that drags its window: a custom title bar, the header of a floating tool window or a docking panel's tab
/// strip. Child widgets work normally, because focusable widgets (buttons, text boxes) are never part of the drag area.
/// Combine with <see cref="WindowOptions.Borderless"/> for fully custom chrome; borderless resizable windows get
/// resize borders of <see cref="SwealiumWindow.ResizeBorderThickness"/> automatically. See also <see cref="TitleBar"/>.
/// </summary>
public class WindowDragHandle : Container
{
    private float threshold = 4;
    private Point pressAt;
    private bool pressed, dragging;

    public WindowDragHandle() { Layout = LayoutMode.Horizontal; Cursor = Input.Cursor.Default; }
    public WindowDragMode Mode { get; set; } = WindowDragMode.System;
    /// <summary>Distance the pointer must move before a managed drag starts. Default 4.</summary>
    public float DragThreshold { get => threshold; set { CheckBox.ValidateNonNegative(value); threshold = value; } }
    /// <summary>Double-clicking maximizes or restores a resizable window. Default true.</summary>
    public bool DoubleClickMaximizes { get; set; } = true;
    /// <summary>Turns the handle off without removing it. Default true.</summary>
    public bool IsDragEnabled { get; set; } = true;
    /// <summary>True while a managed drag that started here is moving the window.</summary>
    public bool IsDragging => dragging && Window()?.IsMoving == true;
    public event Action<WindowDragStartingEvent>? DragStarting;
    protected virtual void OnDragStarting(WindowDragStartingEvent e) { }

    private protected SwealiumWindow? Window()
    {
        Widget top = this; while (top.Parent is not null) top = top.Parent;
        return top.RootOwner?.Window;
    }
    private bool Native => Mode == WindowDragMode.System && Window()?.SupportsNativeHitTest == true;
    internal override WindowHitRegion HitRegionAt(Point local) =>
        WindowHitRegion != WindowHitRegion.Inherit ? WindowHitRegion : IsDragEnabled && Native ? WindowHitRegion.Caption : WindowHitRegion.Client;

    protected override void OnPointerInput(PointerEvent e)
    {
        base.OnPointerInput(e);
        if (!IsDragEnabled || !ReferenceEquals(e.Source, this)) return;
        switch (e.Kind)
        {
            case PointerEventKind.Down when e.Button == PointerButton.Primary:
                if (e.ClickCount >= 2 && DoubleClickMaximizes && Window() is { Resizable: true } window) { window.ToggleMaximize(); pressed = false; e.Handled = true; return; }
                pressed = true; dragging = false; pressAt = e.Position; e.Handled = true;
                break;
            case PointerEventKind.Move when pressed && !dragging:
            {
                float dx = e.Position.X - pressAt.X, dy = e.Position.Y - pressAt.Y;
                if (dx * dx + dy * dy < threshold * threshold) break;
                var host = Window();
                Point client = ToWindow(pressAt);
                var start = new WindowDragStartingEvent(pressAt, host?.PointToScreen(ToWindow(e.Position)));
                OnDragStarting(start);
                DragStarting?.Invoke(start);
                dragging = true;
                if (!start.Cancel && host is not null) host.BeginMove(client);
                e.Handled = true;
                break;
            }
            case PointerEventKind.Up or PointerEventKind.Cancel:
                pressed = dragging = false;
                break;
        }
    }
}

/// <summary>Caption buttons of a <see cref="TitleBar"/>.</summary>
[Flags]
public enum TitleBarButtons { None = 0, Minimize = 1, Maximize = 2, Close = 4, All = Minimize | Maximize | Close }

/// <summary>A caption button press; set Handled to replace the default window action.</summary>
public sealed class TitleBarButtonClickEvent
{
    internal TitleBarButtonClickEvent(TitleBarButtons button) => Button = button;
    public TitleBarButtons Button { get; }
    public bool Handled { get; set; }
}

/// <summary>
/// A complete custom title bar for borderless windows: icon, title, any child widgets (such as a MenuBar or a search
/// box) and minimize, maximize/restore and close buttons, with the rest of the bar dragging the window.
/// </summary>
public class TitleBar : WindowDragHandle
{
    private string? title;
    private TextStyle titleStyle = new() { FontSize = 13, Foreground = new(30, 36, 48) };
    private float buttonWidth = 46, titleSpacing = 12;
    private TitleBarButtons buttons = TitleBarButtons.All, hover, press;

    public TitleBar()
    {
        Height = 32;
        Background = new(243, 245, 249);
        Padding = new(10, 0, 0, 0);
        VerticalContentAlignment = Alignment.Center;
        Gap = 4;
    }
    /// <summary>The caption. Null shows the window's title.</summary>
    public string? Title { get => title; set { title = value; InvalidateLayout(); } }
    /// <summary>A short text icon (an emoji or symbol) before the title.</summary>
    public string? IconText { get; set { field = value; InvalidateLayout(); } }
    public TextStyle TitleStyle { get => titleStyle; set { ArgumentNullException.ThrowIfNull(value); value.Validate(); titleStyle = value; InvalidateLayout(); } }
    /// <summary>Start (the default) or Center; a centered title stays centered on the whole bar.</summary>
    public TextAlignment TitleAlignment { get; set; } = TextAlignment.Start;
    public TitleBarButtons Buttons { get => buttons; set { buttons = value & TitleBarButtons.All; InvalidateLayout(); } }
    public float ButtonWidth { get => buttonWidth; set { CheckBox.ValidatePositive(value); buttonWidth = value; InvalidateLayout(); } }
    /// <summary>Gap after the title, before child widgets. Default 12.</summary>
    public float TitleSpacing { get => titleSpacing; set { CheckBox.ValidateNonNegative(value); titleSpacing = value; InvalidateLayout(); } }
    /// <summary>Background while the window is not focused. Null keeps Background.</summary>
    public Color? InactiveBackground { get; set; }
    public Color InactiveForeground { get; set; } = new(140, 146, 158);
    public Color GlyphColor { get; set; } = new(50, 56, 68);
    public Color ButtonHoverBackground { get; set; } = new(0, 0, 0, 20);
    public Color ButtonPressedBackground { get; set; } = new(0, 0, 0, 36);
    public Color CloseHoverBackground { get; set; } = new(196, 43, 28);
    public Color ClosePressedBackground { get; set; } = new(160, 36, 24);
    public Color CloseHoverGlyphColor { get; set; } = Color.White;
    public event Action<TitleBarButtonClickEvent>? ButtonClick;
    protected virtual void OnButtonClick(TitleBarButtonClickEvent e) { }

    private IEnumerable<TitleBarButtons> Order => new[] { TitleBarButtons.Minimize, TitleBarButtons.Maximize, TitleBarButtons.Close }.Where(b => buttons.HasFlag(b));
    private float ButtonsWidth => Order.Count() * buttonWidth;
    /// <summary>Bounds of a caption button in local coordinates (empty when hidden).</summary>
    public Rect GetButtonBounds(TitleBarButtons button)
    {
        float x = ActualWidth - ButtonsWidth;
        foreach (var b in Order) { if (b == button) return new(x, 0, buttonWidth, ActualHeight); x += buttonWidth; }
        return default;
    }
    private TitleBarButtons ButtonAt(Point p) { foreach (var b in Order) if (GetButtonBounds(b).Contains(p)) return b; return TitleBarButtons.None; }
    private string DisplayTitle => title ?? Window()?.Title ?? "";
    private float TitleWidth
    {
        get
        {
            float w = IconText is { Length: > 0 } icon ? TextMetrics.Measure(icon, titleStyle).Width + 8 : 0;
            if (DisplayTitle.Length > 0) w += TextMetrics.Measure(DisplayTitle, titleStyle).Width;
            return w > 0 ? w + titleSpacing : 0;
        }
    }
    protected override Size MeasureContent(Size available)
    {
        float reserved = TitleWidth + ButtonsWidth;
        Size inner = base.MeasureContent(new(Math.Max(0, available.Width - reserved), available.Height));
        return new(inner.Width + reserved, Math.Max(inner.Height, TextMetrics.Measure("Ag", titleStyle).Height));
    }
    protected override void ArrangeContent(Rect area)
    {
        float start = TitleAlignment == TextAlignment.Center ? 0 : TitleWidth;
        base.ArrangeContent(new(area.X + start, area.Y, Math.Max(0, area.Width - start - ButtonsWidth), area.Height));
    }
    internal override WindowHitRegion HitRegionAt(Point local) => ButtonAt(local) != TitleBarButtons.None ? WindowHitRegion.Client : base.HitRegionAt(local);

    public override void Draw(DrawingContext context)
    {
        var window = Window();
        bool active = window?.HasFocus ?? true;
        context.FillRectangle(new(0, 0, ActualWidth, ActualHeight), !active && InactiveBackground is { } ib ? ib : Background, Radii);
        Color fg = active ? titleStyle.Foreground : InactiveForeground;
        float x = Padding.Left;
        var options = new TextOptions { Wrapping = TextWrapping.None, VerticalAlignment = TextVerticalAlignment.Center, Ellipsis = true, MaxLines = 1 };
        float textWidth = TitleWidth - titleSpacing;
        if (TitleAlignment == TextAlignment.Center) x = Math.Max(Padding.Left, (ActualWidth - textWidth) / 2);
        if (IconText is { Length: > 0 } icon)
        {
            float w = TextMetrics.Measure(icon, titleStyle).Width;
            context.DrawText(icon, new(x, 0, w + 1, ActualHeight), titleStyle with { Foreground = fg }, options);
            x += w + 8;
        }
        float limit = ActualWidth - ButtonsWidth - x;
        if (DisplayTitle.Length > 0 && limit > 0) context.DrawText(DisplayTitle, new(x, 0, limit, ActualHeight), titleStyle with { Foreground = fg }, options);
        foreach (var b in Order) DrawButton(context, b, GetButtonBounds(b), b == hover, b == press, window?.IsMaximized == true, active);
    }
    /// <summary>Draws a caption button. Override for other glyphs or shapes (round macOS-style buttons, for example).</summary>
    protected virtual void DrawButton(DrawingContext context, TitleBarButtons button, Rect bounds, bool hovered, bool pressed, bool maximized, bool active)
    {
        bool close = button == TitleBarButtons.Close;
        if (pressed || hovered) context.FillRectangle(bounds, close ? (pressed ? ClosePressedBackground : CloseHoverBackground) : pressed ? ButtonPressedBackground : ButtonHoverBackground);
        Color glyph = close && (hovered || pressed) ? CloseHoverGlyphColor : active ? GlyphColor : InactiveForeground;
        float cx = MathF.Round(bounds.X + bounds.Width / 2) + .5f, cy = MathF.Round(bounds.Y + bounds.Height / 2) + .5f, s = 5;
        switch (button)
        {
            case TitleBarButtons.Minimize: context.DrawLine(new(cx - s, cy), new(cx + s, cy), glyph, 1); break;
            case TitleBarButtons.Maximize when maximized:
                context.StrokeRectangle(new(cx - s, cy - s + 2, 2 * s - 2, 2 * s - 2), glyph, new CornerRadii(1), 1);
                context.DrawLine(new(cx - s + 2, cy - s), new(cx + s, cy - s), glyph, 1);
                context.DrawLine(new(cx + s, cy - s), new(cx + s, cy + s - 2), glyph, 1);
                break;
            case TitleBarButtons.Maximize: context.StrokeRectangle(new(cx - s, cy - s, 2 * s, 2 * s), glyph, new CornerRadii(1), 1); break;
            case TitleBarButtons.Close:
                context.DrawLine(new(cx - s, cy - s), new(cx + s, cy + s), glyph, 1);
                context.DrawLine(new(cx + s, cy - s), new(cx - s, cy + s), glyph, 1);
                break;
        }
    }
    protected override void OnPointerInput(PointerEvent e)
    {
        var at = ReferenceEquals(e.Source, this) ? ButtonAt(e.Position) : TitleBarButtons.None;
        switch (e.Kind)
        {
            case PointerEventKind.Move or PointerEventKind.Enter: hover = at; break;
            case PointerEventKind.Leave: hover = TitleBarButtons.None; break;
            case PointerEventKind.Down when e.Button == PointerButton.Primary && at != TitleBarButtons.None:
                press = at; e.Handled = true; return;
            case PointerEventKind.Up when press != TitleBarButtons.None:
            {
                var b = press; press = TitleBarButtons.None; e.Handled = true;
                if (b == at) Invoke(b);
                return;
            }
            case PointerEventKind.Cancel: press = TitleBarButtons.None; break;
        }
        if (press == TitleBarButtons.None) base.OnPointerInput(e);
    }
    /// <summary>Runs a caption button's action as if it were clicked.</summary>
    public void PerformButtonClick(TitleBarButtons button)
    {
        if (button is not (TitleBarButtons.Minimize or TitleBarButtons.Maximize or TitleBarButtons.Close)) throw new ArgumentOutOfRangeException(nameof(button));
        Invoke(button);
    }
    private void Invoke(TitleBarButtons button)
    {
        var e = new TitleBarButtonClickEvent(button);
        OnButtonClick(e);
        ButtonClick?.Invoke(e);
        if (e.Handled || Window() is not { } window) return;
        switch (button)
        {
            case TitleBarButtons.Minimize: window.Minimize(); break;
            case TitleBarButtons.Maximize: window.ToggleMaximize(); break;
            case TitleBarButtons.Close: window.RequestClose(); break;
        }
    }
}
