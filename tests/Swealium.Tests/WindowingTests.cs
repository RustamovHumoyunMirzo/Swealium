using System.Diagnostics;
using SkiaSharp;
using Swealium.Graphics;
using Swealium.Input;
using Swealium.UI;
namespace Swealium.Tests;

internal static class WindowingTests
{
    private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    private static void Throws<T>(Action action) where T : Exception { try { action(); } catch (T) { return; } throw new InvalidOperationException($"Expected {typeof(T).Name}"); }
    private static long Ms(double ms) => (long)(ms * Stopwatch.Frequency / 1000);
    private static PointerEvent Mouse(PointerEventKind kind, Point at, PointerButton button = PointerButton.Primary, int clicks = 1)
        => new(kind, at, kind is PointerEventKind.Down or PointerEventKind.Up ? button : PointerButton.None, clickCount: kind == PointerEventKind.Down ? clicks : 0);
    private static void Click(InputManager input, Point at)
    {
        input.ProcessPointer(Mouse(PointerEventKind.Down, at));
        input.ProcessPointer(Mouse(PointerEventKind.Up, at));
    }
    private static void Tap(InputManager input, Key key, KeyModifiers modifiers = KeyModifiers.None)
    {
        input.ProcessKey(new(key, true, modifiers));
        input.ProcessKey(new(key, false, modifiers));
    }
    private static (InputManager Input, Container Root) Host(float width, float height, params Widget[] widgets)
    {
        var root = new Container { Layout = LayoutMode.Absolute };
        foreach (var w in widgets) root.Children.Add(w);
        LayoutEngine.Layout(root, new(width, height));
        return (new InputManager { Root = root }, root);
    }
    private static Point Center(Widget w) => new(w.X + w.ActualWidth / 2, w.Y + w.ActualHeight / 2);
    private static SKBitmap Render(Container root, InputManager input, int w, int h)
    {
        var bitmap = new SKBitmap(w, h);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Black);
        WidgetRenderer.Render(canvas, root);
        WidgetRenderer.RenderPopups(canvas, input);
        return bitmap;
    }
    private sealed class Field : Widget
    {
        public Field() { IsFocusable = true; }
        public override void Draw(DrawingContext context) { }
    }

    internal static void ToolTipBehavior()
    {
        var save = new Field { X = 20, Y = 20, Width = 80, Height = 30, ToolTip = "Save (Ctrl+S)" };
        var open = new Field { X = 120, Y = 20, Width = 80, Height = 30, ToolTip = new ToolTip("Open a file") { Placement = ToolTipPlacement.Bottom, ShowArrow = true } };
        var plain = new Field { X = 220, Y = 20, Width = 80, Height = 30 };
        var (input, root) = Host(500, 300, save, open, plain);
        long now = 0;
        input.Clock = () => now;
        Check(save.ToolTip!.Text == "Save (Ctrl+S)", "A string converts to a tooltip");

        input.ProcessPointer(Mouse(PointerEventKind.Move, Center(save)));
        input.Validate();
        now += Ms(300); input.Validate();
        Check(input.OpenToolTip is null, "Not before the initial delay");
        now += Ms(250); input.Validate();
        var tip = input.OpenToolTip;
        Check(tip == save.ToolTip && tip!.PlacementTarget == save, "Opens after resting on the widget");
        Rect b = tip!.popup.Bounds;
        Check(b.Y >= Center(save).Y + 18 && Math.Abs(b.X - Center(save).X) < 1, "Pointer placement opens below the cursor");
        Check(tip.Opacity == 0, "Fades in from transparent");
        now += Ms(60); input.Validate();
        Check(tip.Opacity is > 0.3f and < 0.7f, $"Halfway through the fade ({tip.Opacity})");
        now += Ms(100); input.Validate();
        Check(tip.Opacity == 1, "Fully shown");
        using (var bitmap = Render(root, input, 500, 300))
        {
            var px = bitmap.GetPixel((int)(b.X + 4), (int)(b.Y + b.Height / 2)); // the padding, clear of the text
            Check(px.Red < 90 && px.Blue < 100, "The bubble is drawn");
        }

        // Moving to another widget shows its tooltip quickly.
        input.ProcessPointer(Mouse(PointerEventKind.Move, Center(open)));
        input.Validate();
        Check(input.OpenToolTip is null, "Leaving closes the tooltip");
        now += Ms(90); input.Validate();
        Check(input.OpenToolTip == open.ToolTip, "The between delay is short after a tooltip just closed");
        var ob = open.ToolTip!.popup.Bounds;
        Check(ob.Y >= open.Y + open.ActualHeight && Math.Abs(ob.X + ob.Width / 2 - Center(open).X) < 1, "Bottom placement centers under the widget");
        using (Render(root, input, 500, 300)) { }

        // A press closes it until the pointer leaves.
        Click(input, Center(open));
        now += Ms(2000); input.Validate();
        Check(input.OpenToolTip is null, "A press closes and suppresses the tooltip");
        input.ProcessPointer(Mouse(PointerEventKind.Move, Center(plain))); input.Validate();
        now += Ms(2000);
        input.ProcessPointer(Mouse(PointerEventKind.Move, Center(save))); input.Validate();
        now += Ms(550); input.Validate();
        Check(input.OpenToolTip == save.ToolTip, "Returning shows it again after the initial delay");
        now += Ms(8100); input.Validate();
        Check(input.OpenToolTip is null, "ShowDuration closes it");
        now += Ms(5000); input.Validate();
        Check(input.OpenToolTip is null, "It stays closed while the pointer rests");

        // Keyboard focus.
        input.ProcessPointer(Mouse(PointerEventKind.Move, new(450, 250))); input.Validate();
        input.Focus(null);
        Tap(input, Key.Tab);
        input.Validate();
        Check(input.FocusedWidget == save && input.OpenToolTip == save.ToolTip, "Tab focus shows the tooltip at once");
        Check(save.ToolTip.popup.Bounds.Y >= save.Y + save.ActualHeight, "Keyboard tooltips sit next to the widget");
        Tap(input, Key.Tab);
        input.Validate();
        Check(input.OpenToolTip == open.ToolTip, "Tab moves the tooltip to the next widget");
        Tap(input, Key.Escape); input.Validate();
        Check(input.OpenToolTip is null, "A key closes it");
        open.ToolTip.ShowOnKeyboardFocus = false;
        Tap(input, Key.Tab, KeyModifiers.Shift); Tap(input, Key.Tab); input.Validate();
        Check(input.OpenToolTip is null, "ShowOnKeyboardFocus can be turned off");

        // Opening can be cancelled or customized; disabled tooltips never open.
        int opening = 0;
        save.ToolTip.Opening += e => { opening++; e.Cancel = opening == 1; };
        input.Focus(null);
        input.ProcessPointer(Mouse(PointerEventKind.Move, Center(save))); input.Validate();
        now += Ms(600); input.Validate();
        Check(opening == 1 && input.OpenToolTip is null, "Opening can be cancelled");
        save.ToolTip.IsEnabled = false;
        input.ProcessPointer(Mouse(PointerEventKind.Move, Center(plain))); input.Validate();
        input.ProcessPointer(Mouse(PointerEventKind.Move, Center(save))); input.Validate();
        now += Ms(2000); input.Validate();
        Check(input.OpenToolTip is null, "Disabled tooltips do not open");
        Check(save.ToolTip.ShowAt(save) == false && open.ToolTip.ShowAt(open) && open.ToolTip.IsOpen, "ShowAt opens a tooltip directly");
        open.ToolTip.Close();
        Check(!new ToolTip().ShowAt(save), "An empty tooltip does not open");
        Throws<ArgumentOutOfRangeException>(() => new ToolTip().InitialShowDelay = TimeSpan.FromSeconds(-1));

        // Touch: a long press.
        save.ToolTip.IsEnabled = true;
        var touch = new PointerId(PointerDeviceKind.Touch, 1);
        input.ProcessPointer(new(PointerEventKind.Down, Center(save), PointerButton.Primary, pointerId: touch));
        now += Ms(700); input.Validate();
        Check(input.OpenToolTip == save.ToolTip, "A touch long-press shows the tooltip");
        input.ProcessPointer(new(PointerEventKind.Up, Center(save), PointerButton.Primary, pointerId: touch));
        input.ProcessPointer(new(PointerEventKind.Down, new(450, 250), PointerButton.Primary, pointerId: touch));
        Check(input.OpenToolTip is null, "The next press closes it");
    }

    internal static void ContentDialogBehavior()
    {
        var field = new Field { X = 10, Y = 10, Width = 100, Height = 30 };
        var bar = new MenuBar { X = 0, Y = 300, Width = 400, Height = 30 };
        int saves = 0;
        bar.Add("&File").Items.Add("&Save", () => saves++, new KeyGesture(Key.S, KeyModifiers.Control));
        var (input, root) = Host(600, 400, field, bar);
        input.Focus(field);
        var name = new TextBox { WidthSizing = SizingMode.Fill };
        var dialog = new ContentDialog { Title = "Rename", Content = name, PrimaryButtonText = "Rename", SecondaryButtonText = "Don't save", CloseButtonText = "Cancel", IsAnimated = false };
        var events = new List<string>();
        dialog.Opened += () => events.Add("opened");
        dialog.Closed += r => events.Add("closed " + r);
        var task = dialog.ShowAsync(field);
        Check(dialog.IsOpen && !task.IsCompleted && events.SequenceEqual(["opened"]), "ShowAsync opens the dialog");
        Throws<InvalidOperationException>(() => dialog.ShowAsync(field));
        LayoutEngine.Layout(root, new(600, 400));
        input.Validate();
        Check(input.FocusedWidget == name, "Focus moves to the first focusable widget in the content");
        Check(Math.Abs(dialog.TransformedBounds.X + dialog.ActualWidth / 2 - 300) < 1 && dialog.ActualWidth >= 320, "The dialog is centered and at least MinWidth wide");

        // Modal: input below is blocked.
        Check(!input.Focus(field) && input.FocusedWidget == name, "Widgets under a modal dialog cannot take focus");
        Click(input, Center(field));
        Check(input.FocusedWidget == name && dialog.IsOpen, "Clicks under the dialog are swallowed by the overlay");
        Tap(input, Key.S, KeyModifiers.Control);
        Check(saves == 0, "Window shortcuts are off while a dialog is open");
        var order = new List<Widget>();
        for (int i = 0; i < 4; i++) { Tap(input, Key.Tab); order.Add(input.FocusedWidget!); }
        Check(order.SequenceEqual(new Widget[] { dialog.PrimaryButton, dialog.SecondaryButton, dialog.CloseButton, name }), "Tab cycles inside the dialog");

        // Enter invokes the default button; ButtonClick can veto.
        input.Focus(name);
        dialog.ButtonClick += e => e.Cancel = e.Button == ContentDialogButton.Primary && name.Text.Length == 0;
        Tap(input, Key.Enter);
        Check(dialog.IsOpen, "A cancelled button click keeps the dialog open");
        name.Text = "Report";
        Tap(input, Key.Enter);
        Check(!dialog.IsOpen && task.IsCompletedSuccessfully && task.Result == DialogResult.Ok && dialog.Result == DialogResult.Ok, "Enter closes with the primary result");
        Check(input.FocusedWidget == field && events.SequenceEqual(["opened", "closed Ok"]), "Focus returns and Closed is raised");
        Tap(input, Key.S, KeyModifiers.Control);
        Check(saves == 1, "Shortcuts work again");

        // Escape, Closing veto, overlay dismiss, secondary and close results.
        task = dialog.ShowAsync(field);
        bool block = true;
        dialog.Closing += e => e.Cancel = block;
        Tap(input, Key.Escape);
        Check(dialog.IsOpen, "Closing can veto");
        block = false;
        Tap(input, Key.Escape);
        Check(task.Result == DialogResult.Cancel, "Escape closes with EscapeResult");
        task = dialog.ShowAsync(field);
        LayoutEngine.Layout(root, new(600, 400));
        Click(input, new(5, 395));
        Check(dialog.IsOpen, "Overlay clicks do nothing by default");
        dialog.IsOverlayDismissEnabled = true;
        Click(input, new(5, 395));
        Check(task.Result == DialogResult.Cancel, "Overlay dismiss");
        task = dialog.ShowAsync(field);
        LayoutEngine.Layout(root, new(600, 400));
        dialog.SecondaryButton.PerformClick();
        Check(task.Result == DialogResult.No, "Secondary result");
        dialog.CloseButtonText = "";
        Check(!dialog.CloseButton.IsVisible, "Empty text hides a button");

        // Stacked dialogs and dragging.
        task = dialog.ShowAsync(field);
        var confirm = new ContentDialog { Title = "Sure?", PrimaryButtonText = "Yes", IsAnimated = false };
        var inner = confirm.ShowAsync(dialog);
        LayoutEngine.Layout(root, new(600, 400));
        input.Validate();
        Check(input.FocusedWidget == confirm.PrimaryButton, "A second dialog stacks on top and takes focus");
        Check(!input.Focus(name), "The first dialog is blocked by the second");
        Tap(input, Key.Escape);
        Check(inner.Result == DialogResult.Cancel && dialog.IsOpen && input.FocusedWidget == name, "Closing the top dialog returns to the one below");
        dialog.MaxWidth = 360;
        using (Render(root, input, 600, 400)) { }
        float x0 = dialog.TransformedBounds.X;
        Point grab = new(x0 + 40, dialog.TransformedBounds.Y + 30);
        input.ProcessPointer(Mouse(PointerEventKind.Down, grab));
        input.ProcessPointer(Mouse(PointerEventKind.Move, new(grab.X + 50, grab.Y + 20)));
        input.ProcessPointer(Mouse(PointerEventKind.Up, new(grab.X + 50, grab.Y + 20)));
        using (Render(root, input, 600, 400)) { }
        Check(Math.Abs(dialog.TransformedBounds.X - x0 - 50) < 1 && dialog.DialogOffset == new Point(50, 20), "Dragging the title moves the dialog");
        dialog.Hide(DialogResult.Abort);
        Check(task.Result == DialogResult.Abort, "Hide closes with any result");
        Check(!dialog.Hide(DialogResult.Ok), "Hide on a closed dialog returns false");

        // Animation.
        long now = 0;
        dialog.IsAnimated = true; dialog.Clock = () => now;
        task = dialog.ShowAsync(field);
        input.Validate();
        Check(dialog.Parent!.Opacity == 0, "The overlay starts transparent");
        now += Ms(400); input.Validate();
        Check(dialog.Parent.Opacity == 1, "and fades in");
        using (var bitmap = Render(root, input, 600, 400))
            Check(bitmap.GetPixel(3, 3).Red < 40, "The overlay dims the window");
        dialog.Hide(DialogResult.Ok);
        Check(dialog.IsOpen && !task.IsCompleted, "Closing animates first");
        now += Ms(400); input.Validate();
        Check(!dialog.IsOpen && task.Result == DialogResult.Ok, "and then closes");
    }

    internal static void WindowChromeAndMoves()
    {
        SwealiumApplication.Run(new() { Width = 500, Height = 400, Borderless = true, Title = "Main" }, window =>
        {
            var bar = new TitleBar { WidthSizing = SizingMode.Fill, IconText = "◆" };
            var search = new TextBox { Width = 120 };
            bar.Children.Add(search);
            var handle = new WindowDragHandle { Mode = WindowDragMode.Managed, Height = 40, WidthSizing = SizingMode.Fill };
            var body = new Container { Weight = 1 };
            var root = new Container();
            root.Children.Add(bar); root.Children.Add(handle); root.Children.Add(body);
            window.Content = root;
            LayoutEngine.Layout(root, window.ClientSize);

            // Hit regions: borders resize, the title bar drags, focusable children and caption buttons are client.
            window.ResizeBorderThickness = 6;
            Check(window.HitTestRegion(new(2, 2)) == WindowHitRegion.ResizeTopLeft, "Top-left corner resizes");
            Check(window.HitTestRegion(new(250, 398)) == WindowHitRegion.ResizeBottom, "Bottom edge resizes");
            Check(window.HitTestRegion(new(498, 200)) == WindowHitRegion.ResizeRight, "Right edge resizes");
            Point barPoint = new(30, 16);
            var expected = window.SupportsNativeHitTest ? WindowHitRegion.Caption : WindowHitRegion.Client;
            Check(window.HitTestRegion(barPoint) == expected, $"The title bar drags natively where supported ({window.HitTestRegion(barPoint)})");
            Check(window.HitTestRegion(new(search.TransformedBounds.X + 5, 16)) == WindowHitRegion.Client, "Focusable children stay interactive");
            Rect close = bar.GetButtonBounds(TitleBarButtons.Close);
            Check(close.Width == 46 && window.HitTestRegion(new(close.X + 10, 16)) == WindowHitRegion.Client, "Caption buttons are client");
            Check(window.HitTestRegion(new(100, 60)) == WindowHitRegion.Client, "Managed handles are client");
            body.WindowHitRegion = WindowHitRegion.Caption;
            Check(window.HitTestRegion(new(100, 200)) == WindowHitRegion.Caption, "Any widget can be a caption");
            window.HitTestOverride = p => p.Y > 300 ? WindowHitRegion.ResizeBottomRight : null;
            Check(window.HitTestRegion(new(100, 350)) == WindowHitRegion.ResizeBottomRight && window.HitTestRegion(new(100, 200)) == WindowHitRegion.Caption, "HitTestOverride");
            window.HitTestOverride = null;
            window.ResizeBorderThickness = 0;
            Check(window.HitTestRegion(new(2, 2)) != WindowHitRegion.ResizeTopLeft, "Resize borders can be turned off");
            Throws<ArgumentOutOfRangeException>(() => window.ResizeBorderThickness = -1);

            // Caption buttons raise events and can be handled.
            var clicked = new List<TitleBarButtons>();
            bar.ButtonClick += e => { clicked.Add(e.Button); e.Handled = true; };
            window.Input.ProcessPointer(Mouse(PointerEventKind.Down, new(close.X + 10, 16)));
            window.Input.ProcessPointer(Mouse(PointerEventKind.Up, new(close.X + 10, 16)));
            bar.PerformButtonClick(TitleBarButtons.Minimize);
            Check(clicked.SequenceEqual([TitleBarButtons.Close, TitleBarButtons.Minimize]) && !window.IsCloseRequested, "Caption button events");

            // Managed moves report targets for docking.
            var other = window.CreateChild(new() { Title = "Tool", Width = 200, Height = 150, Position = new(900, 100) });
            other.Position = new(900, 100);
            window.Position = new(100, 100);
            (Point Position, bool Pressed) mouse = (new(140, 160), true);
            window.GlobalPointer = () => mouse;
            var moves = new List<WindowMoveEvent>();
            window.MoveStarted += moves.Add; window.Moving += moves.Add; window.MoveCompleted += moves.Add;
            Check(window.BeginMove(new(40, 60)) && window.IsMoving, "BeginMove starts");
            mouse = (new(240, 210), true);
            window.Render();
            Check(window.Position == new WindowPosition(200, 150), $"The window follows the pointer ({window.Position})");
            mouse = (new(950, 150), true);
            window.Render();
            Check(moves[^1].TargetWindow == other && moves[^1].TargetPoint == new Point(50, 50), "The window under the pointer is reported as a drop target");
            mouse = (new(960, 160), false);
            window.Render();
            Check(!window.IsMoving && moves[^1].TargetWindow == other && moves.Count == 5, "Releasing completes the move");
            mouse = (new(300, 300), true);
            window.BeginMove();
            mouse = (new(400, 380), true);
            window.Render();
            window.CancelMove();
            Check(!window.IsMoving && moves[^1].IsCancelled && window.Position == new WindowPosition(920, 100), $"CancelMove restores the position ({window.Position})");
            mouse = (default, false);
            Check(!window.BeginMove(), "No move without a pressed button");

            // A managed drag handle starts the move after the threshold, and can be cancelled for tear-off.
            bool cancelTearOff = true;
            int starting = 0;
            handle.DragStarting += e => { starting++; e.Cancel = cancelTearOff; };
            mouse = (new(500, 500), true);
            window.Input.ProcessPointer(Mouse(PointerEventKind.Down, new(100, 50)));
            window.Input.ProcessPointer(Mouse(PointerEventKind.Move, new(102, 51)));
            Check(starting == 0, "Below the threshold nothing happens");
            window.Input.ProcessPointer(Mouse(PointerEventKind.Move, new(110, 55)));
            Check(starting == 1 && !window.IsMoving, "DragStarting can cancel the move");
            window.Input.ProcessPointer(Mouse(PointerEventKind.Up, new(110, 55)));
            cancelTearOff = false;
            window.Input.ProcessPointer(Mouse(PointerEventKind.Down, new(100, 50)));
            window.Input.ProcessPointer(Mouse(PointerEventKind.Move, new(120, 60)));
            Check(window.IsMoving && handle.IsDragging, "Dragging a managed handle moves the window");
            mouse = (new(500, 500), false);
            window.Render();
            window.Input.ProcessPointer(Mouse(PointerEventKind.Up, new(120, 60)));
            Check(!window.IsMoving, "Released");

            // Screen helpers, activation order and WindowAt.
            Check(window.PointToScreen(new(10, 20)) == new Point(window.Position.X + 10, window.Position.Y + 20) && window.PointFromScreen(window.PointToScreen(new(3, 4))) == new Point(3, 4), "Screen conversions");
            Check(SwealiumApplication.WindowAt(new(other.Position.X + 5, other.Position.Y + 5)) == other, "WindowAt finds a window");
            Check(SwealiumApplication.WindowAt(new(other.Position.X + 5, other.Position.Y + 5), other) is null || SwealiumApplication.WindowAt(new(other.Position.X + 5, other.Position.Y + 5), other) == window, "WindowAt skips the excluded window");
            Check(SwealiumApplication.WindowsInActivationOrder.Count == 2, "Activation order lists visible windows");
            other.MarkActivated();
            Check(SwealiumApplication.WindowsInActivationOrder[0] == other, "The most recently activated window comes first");

            // Dialog windows open centered over their owner.
            var dialog = window.ShowDialog(new() { Title = "Options", Width = 200, Height = 100 });
            var o = window.ScreenBounds; var d = dialog.ScreenBounds;
            Check(Math.Abs(d.X + d.Width / 2 - (o.X + o.Width / 2)) <= 1 && Math.Abs(d.Y + d.Height / 2 - (o.Y + o.Height / 2)) <= 1, $"ShowDialog centers on the owner ({d} in {o})");
            dialog.CloseDialog(DialogResult.Ok);
            other.RequestClose();
            window.RequestClose();
        });
    }
}
