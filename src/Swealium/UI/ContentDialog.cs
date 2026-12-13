using System.Diagnostics;
using Swealium.Accessibility;
using Swealium.Animation;
using Swealium.Graphics;
using Swealium.Input;
using Swealium.UI.Effects;
namespace Swealium.UI;

/// <summary>A button of a <see cref="ContentDialog"/>.</summary>
public enum ContentDialogButton { None, Primary, Secondary, Close }

/// <summary>A dialog button was clicked. Set Cancel to keep the dialog open (for example when validation fails).</summary>
public sealed class ContentDialogButtonClickEvent
{
    internal ContentDialogButtonClickEvent(ContentDialogButton button, DialogResult result) { Button = button; Result = result; }
    public ContentDialogButton Button { get; }
    /// <summary>The result the dialog will close with.</summary>
    public DialogResult Result { get; }
    public bool Cancel { get; set; }
}
/// <summary>The dialog is about to close. Set Cancel to keep it open.</summary>
public sealed class ContentDialogClosingEvent
{
    internal ContentDialogClosingEvent(DialogResult result) => Result = result;
    public DialogResult Result { get; }
    public bool Cancel { get; set; }
}

/// <summary>
/// A modal dialog drawn inside the window, above a dimming overlay: a title, any content, and up to three buttons
/// (primary, secondary and close). While it is open, everything under it ignores the pointer, Tab cycles only through
/// the dialog, access keys and shortcuts of the window are off, and focus returns to where it was when it closes.
/// Enter invokes the default button and Escape closes it. The title area drags the dialog around the window.
/// <see cref="ShowAsync(Widget)"/> returns the result. Dialogs stack: a dialog can open another.
/// For a separate operating-system window instead, use <see cref="SwealiumWindow.ShowDialogAsync"/>.
/// </summary>
public class ContentDialog : Container
{
    private readonly Text titleText = new() { IsVisible = false };
    private readonly Container buttonRow = new() { Layout = LayoutMode.Horizontal, Gap = 8, HorizontalContentAlignment = Alignment.End };
    private readonly DialogOverlay overlay;
    private readonly Popup popup;
    private readonly DropShadow shadow = new() { Radius = new(24, 24), Offset = new(0, 8), Color = new(0, 0, 0, 70) };
    private Widget? content;
    private ContentDialogButton defaultButton = ContentDialogButton.Primary;
    private TimeSpan duration = TimeSpan.FromMilliseconds(160);
    private TaskCompletionSource<DialogResult>? completion;
    private InputManager? input;
    private Widget? previousFocus;
    private long animationStart;
    private bool closing, dragging;
    private Point dragStart, offsetAtDragStart;

    public ContentDialog()
    {
        Padding = new(24);
        Gap = 16;
        Radii = new(10);
        Background = Color.White;
        MinWidth = 320;
        MaxWidth = 560;
        FocusStroke = default;
        Effects.Add(shadow);
        titleText.Style = new() { FontSize = 20, FontWeight = 600, Foreground = new(30, 36, 48) };
        PrimaryButton = new Button { Text = "", IsVisible = false, MinWidth = 96 };
        SecondaryButton = new Button { Text = "", IsVisible = false, MinWidth = 96 };
        CloseButton = new Button { Text = "", IsVisible = false, MinWidth = 96 };
        PrimaryButton.Click += () => OnButton(ContentDialogButton.Primary);
        SecondaryButton.Click += () => OnButton(ContentDialogButton.Secondary);
        CloseButton.Click += () => OnButton(ContentDialogButton.Close);
        buttonRow.Children.Add(PrimaryButton); buttonRow.Children.Add(SecondaryButton); buttonRow.Children.Add(CloseButton);
        Children.Add(titleText);
        Children.Add(buttonRow);
        StyleButtons();
        Accessibility.Role = AccessibilityRole.Group;
        overlay = new DialogOverlay(this);
        popup = new Popup { Content = overlay, IsLightDismissEnabled = false, FillsWindow = true, IsDialog = true };
        popup.Closed += _ => { if (completion is not null) Finish(); };
    }

    /// <summary>The title. Empty hides it.</summary>
    public string Title { get => titleText.Content; set { titleText.Content = value ?? throw new ArgumentNullException(nameof(value)); titleText.IsVisible = value.Length > 0; Accessibility.Name = value.Length > 0 ? value : null; } }
    public TextStyle TitleStyle { get => titleText.Style; set => titleText.Style = value; }
    /// <summary>The body: any widget, such as text, a form or a scroll container.</summary>
    public Widget? Content
    {
        get => content;
        set
        {
            if (ReferenceEquals(content, value)) return;
            if (content is not null) Children.Remove(content);
            content = value;
            if (value is not null) Children.Insert(1, value);
        }
    }
    /// <summary>The buttons, for full styling. Their Text properties below also show or hide them.</summary>
    public Button PrimaryButton { get; }
    public Button SecondaryButton { get; }
    public Button CloseButton { get; }
    /// <summary>Text of the primary button; empty hides it.</summary>
    public string PrimaryButtonText { get => PrimaryButton.Text; set => SetText(PrimaryButton, value); }
    public string SecondaryButtonText { get => SecondaryButton.Text; set => SetText(SecondaryButton, value); }
    public string CloseButtonText { get => CloseButton.Text; set => SetText(CloseButton, value); }
    private static void SetText(Button button, string value) { button.Text = value ?? throw new ArgumentNullException(nameof(value)); button.IsVisible = value.Length > 0; }
    public DialogResult PrimaryButtonResult { get; set; } = DialogResult.Ok;
    public DialogResult SecondaryButtonResult { get; set; } = DialogResult.No;
    public DialogResult CloseButtonResult { get; set; } = DialogResult.Cancel;
    /// <summary>The button Enter invokes, drawn with the accent style. Default Primary. Changing it restyles the buttons.</summary>
    public ContentDialogButton DefaultButton
    {
        get => defaultButton;
        set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); defaultButton = value; StyleButtons(); }
    }
    /// <summary>Escape closes the dialog with <see cref="EscapeResult"/>. Default true.</summary>
    public bool CloseOnEscape { get; set; } = true;
    public DialogResult EscapeResult { get; set; } = DialogResult.Cancel;
    /// <summary>A press on the overlay outside the dialog closes it with EscapeResult. Default false.</summary>
    public bool IsOverlayDismissEnabled { get; set; }
    /// <summary>The overlay that dims the window. Default RGBA(10,14,22,110); transparent for none.</summary>
    public Color OverlayColor { get; set; } = new(10, 14, 22, 110);
    /// <summary>Drag the title area to move the dialog within the window. Default true.</summary>
    public bool IsDraggable { get; set; } = true;
    /// <summary>Where the dialog is, relative to the window center (after dragging). Reset to zero on open.</summary>
    public Point DialogOffset { get; set; }
    public Color BorderColor { get; set; } = new(220, 224, 231);
    public float BorderThickness { get; set; } = 1;
    public DropShadow Shadow => shadow;
    /// <summary>Space kept between the dialog and the window edges. Default 16.</summary>
    public float WindowMargin { get; set; } = 16;
    /// <summary>Fade and rise in and out. Default true.</summary>
    public bool IsAnimated { get; set; } = true;
    public TimeSpan AnimationDuration { get => duration; set { if (value < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(value)); duration = value; } }
    public Func<double, double> AnimationEasing { get; set; } = Easing.CubicOut;
    internal Func<long> Clock { get; set; } = Stopwatch.GetTimestamp;

    public bool IsOpen => popup.IsOpen;
    /// <summary>The result of the last close, or None.</summary>
    public DialogResult Result { get; private set; }
    public event Action? Opened;
    public event Action<ContentDialogButtonClickEvent>? ButtonClick;
    public event Action<ContentDialogClosingEvent>? Closing;
    public event Action<DialogResult>? Closed;
    protected virtual void OnOpened() { }
    protected virtual void OnClosing(ContentDialogClosingEvent e) { }

    /// <summary>Shows the dialog over the window containing <paramref name="within"/> and completes with the result.</summary>
    public Task<DialogResult> ShowAsync(Widget within)
    {
        ArgumentNullException.ThrowIfNull(within);
        if (IsOpen) throw new InvalidOperationException("The dialog is already open.");
        Widget top = within; while (top.Parent is not null) top = top.Parent;
        input = top.RootOwner ?? throw new InvalidOperationException("The widget is not in a window.");
        foreach (var open in input.OpenPopups.ToArray()) if (open.IsLightDismissEnabled) open.Close();
        input.CloseToolTip();
        previousFocus = input.FocusedWidget;
        Result = DialogResult.None;
        IsFocusable = false;
        DialogOffset = default;
        closing = dragging = false;
        animationStart = Clock();
        overlay.Opacity = Animated ? 0 : 1;
        if (!popup.Open(top)) throw new InvalidOperationException("The dialog could not open.");
        completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        input.Ticked += Tick;
        input.Focus(InitialFocus());
        OnOpened();
        Opened?.Invoke();
        return completion.Task;
    }
    /// <summary>Shows the dialog over <paramref name="window"/>, which must have Content.</summary>
    public Task<DialogResult> ShowAsync(SwealiumWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        return ShowAsync(window.Content ?? throw new InvalidOperationException("The window has no content."));
    }
    /// <summary>Closes the dialog with <paramref name="result"/>. False when it is not open or Closing cancelled it.</summary>
    public bool Hide(DialogResult result)
    {
        if (!IsOpen || closing) return false;
        if (!Enum.IsDefined(result)) throw new ArgumentOutOfRangeException(nameof(result));
        var e = new ContentDialogClosingEvent(result);
        OnClosing(e);
        Closing?.Invoke(e);
        if (e.Cancel) return false;
        Result = result;
        closing = true;
        animationStart = Clock();
        if (!Animated) popup.Close();
        return true;
    }
    private bool Animated => IsAnimated && duration > TimeSpan.Zero;
    private void Finish()
    {
        var done = completion!;
        completion = null;
        if (input is { } owner)
        {
            owner.Ticked -= Tick;
            if (previousFocus is not null && owner.IsAttachedTo(previousFocus)) owner.Focus(previousFocus);
            else if (owner.FocusedWidget is { } f && overlay.IsAncestorOf(f)) owner.Focus(null);
        }
        previousFocus = null;
        closing = false;
        if (Result == DialogResult.None) Result = EscapeResult;
        Closed?.Invoke(Result);
        done.TrySetResult(Result);
    }
    private void Tick()
    {
        if (!IsOpen) return;
        double t = Animated ? Math.Clamp(Stopwatch.GetElapsedTime(animationStart, Clock()) / duration, 0, 1) : 1;
        float p = (float)AnimationEasing(t);
        overlay.Opacity = closing ? 1 - p : p;
        overlay.Rise = Animated ? (closing ? p : 1 - p) * 12 : 0;
        overlay.InvalidateLayout();
        if (closing && t >= 1) popup.Close();
    }
    private Widget InitialFocus()
    {
        if (content is not null && FirstFocusable(content) is { } inside) return inside;
        foreach (var b in new[] { ButtonFor(defaultButton), CloseButton, PrimaryButton, SecondaryButton })
            if (b is { IsVisible: true, IsEnabled: true }) return b;
        IsFocusable = true; // nothing inside can take focus: the dialog itself keeps it for Enter and Escape
        return this;
    }
    private static Widget? FirstFocusable(Widget widget)
    {
        if (!widget.IsVisible || !widget.IsEnabled) return null;
        if (widget.IsFocusable) return widget;
        if (widget is Container c) foreach (var child in c.Children) if (FirstFocusable(child) is { } f) return f;
        return null;
    }
    private Button? ButtonFor(ContentDialogButton b) => b switch
    {
        ContentDialogButton.Primary => PrimaryButton, ContentDialogButton.Secondary => SecondaryButton, ContentDialogButton.Close => CloseButton, _ => null,
    };
    private DialogResult ResultFor(ContentDialogButton b) => b switch
    {
        ContentDialogButton.Primary => PrimaryButtonResult, ContentDialogButton.Secondary => SecondaryButtonResult, _ => CloseButtonResult,
    };
    private void OnButton(ContentDialogButton button)
    {
        var e = new ContentDialogButtonClickEvent(button, ResultFor(button));
        ButtonClick?.Invoke(e);
        if (!e.Cancel) Hide(e.Result);
    }
    private void StyleButtons()
    {
        foreach (var (b, kind) in new[] { (PrimaryButton, ContentDialogButton.Primary), (SecondaryButton, ContentDialogButton.Secondary), (CloseButton, ContentDialogButton.Close) })
        {
            bool accent = kind == defaultButton;
            b.Background = accent ? new(52, 89, 160) : new(232, 235, 241);
            b.HoverBackground = accent ? new(65, 111, 193) : new(220, 224, 232);
            b.PressedBackground = accent ? new(38, 67, 125) : new(206, 211, 221);
            b.Foreground = accent ? Color.White : new(30, 36, 48);
            b.FocusStroke = new(2, accent ? new Color(30, 36, 48) : new Color(52, 89, 160));
            b.Padding = new(16, 9);
        }
    }

    public override void Draw(DrawingContext context)
    {
        Rect box = new(0, 0, ActualWidth, ActualHeight);
        context.FillRectangle(box, Background, Radii);
        if (BorderThickness > 0) context.StrokeRectangle(box, BorderColor, Radii, BorderThickness);
    }
    protected override void OnKeyboardInput(KeyEvent e)
    {
        if (!e.IsDown || e.Handled) return;
        if (e.Key == Key.Escape && CloseOnEscape) { Hide(EscapeResult); e.Handled = true; }
        else if (e.Key == Key.Enter && e.Modifiers == KeyModifiers.None && ButtonFor(defaultButton) is { IsVisible: true, IsEnabled: true } b && e.Source is not Button)
        { b.PerformClick(); e.Handled = true; }
    }
    private float TitleBandBottom => Padding.Top + (titleText.IsVisible ? titleText.ActualHeight + Gap / 2 : 0);
    protected override void OnPointerInput(PointerEvent e)
    {
        base.OnPointerInput(e);
        bool own = ReferenceEquals(e.Source, this) || ReferenceEquals(e.Source, titleText);
        switch (e.Kind)
        {
            case PointerEventKind.Down when own && e.Button == PointerButton.Primary && IsDraggable && e.Position.Y <= TitleBandBottom:
                dragging = true; dragStart = e.WindowPosition; offsetAtDragStart = DialogOffset; e.Handled = true; break;
            case PointerEventKind.Move when dragging:
                DialogOffset = new(offsetAtDragStart.X + e.WindowPosition.X - dragStart.X, offsetAtDragStart.Y + e.WindowPosition.Y - dragStart.Y);
                overlay.InvalidateLayout(); e.Handled = true; break;
            case PointerEventKind.Up or PointerEventKind.Cancel when dragging: dragging = false; e.Handled = true; break;
        }
    }
    internal void Dismiss() { if (IsOverlayDismissEnabled) Hide(EscapeResult); }

    /// <summary>The full-window layer behind the dialog: dims and swallows input to the content below.</summary>
    private sealed class DialogOverlay : Container
    {
        private readonly ContentDialog dialog;
        internal float Rise;
        public DialogOverlay(ContentDialog dialog) { this.dialog = dialog; Layout = LayoutMode.Absolute; Children.Add(dialog); }
        public override void Draw(DrawingContext context) => context.FillRectangle(new(0, 0, ActualWidth, ActualHeight), dialog.OverlayColor);
        protected override Size MeasureContent(Size available)
        {
            float m = dialog.WindowMargin;
            dialog.Measure(new(Math.Max(0, available.Width - 2 * m), Math.Max(0, available.Height - 2 * m)));
            return available;
        }
        protected override void ArrangeContent(Rect bounds)
        {
            float m = dialog.WindowMargin;
            Size d = dialog.DesiredSize;
            float w = Math.Min(d.Width, Math.Max(0, bounds.Width - 2 * m)), h = Math.Min(d.Height, Math.Max(0, bounds.Height - 2 * m));
            float x = Math.Clamp((bounds.Width - w) / 2 + dialog.DialogOffset.X, m, Math.Max(m, bounds.Width - m - w));
            float y = Math.Clamp((bounds.Height - h) / 2 + dialog.DialogOffset.Y, m, Math.Max(m, bounds.Height - m - h)) + Rise;
            dialog.ArrangeSlot(new(x, y, w, h), Alignment.Stretch, Alignment.Stretch, true, true);
        }
        protected override void OnPointerInput(PointerEvent e)
        {
            base.OnPointerInput(e);
            if (!ReferenceEquals(e.Source, this)) return;
            e.Handled = true;
            if (e.Kind == PointerEventKind.Down && e.Button == PointerButton.Primary) dialog.Dismiss();
        }
        internal bool IsAncestorOf(Widget widget) { for (Widget? n = widget; n is not null; n = n.Parent) if (ReferenceEquals(n, this)) return true; return false; }
    }
}
