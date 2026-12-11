using System.Diagnostics;
using SkiaSharp;
using Swealium.Accessibility;
using Swealium.Graphics;
using Swealium.Input;
using Swealium.UI;
namespace Swealium.Tests;

internal static class SplitterProgressTests
{
    private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    private static void Throws<T>(Action action) where T : Exception { try { action(); } catch (T) { return; } throw new InvalidOperationException($"Expected {typeof(T).Name}"); }
    private static long Ms(double ms) => (long)(ms * Stopwatch.Frequency / 1000);
    private static bool Near(float a, float b, float tolerance = .51f) => Math.Abs(a - b) <= tolerance;
    private static PointerEvent Mouse(PointerEventKind kind, Point at, int clicks = 1)
        => new(kind, at, kind is PointerEventKind.Down or PointerEventKind.Up ? PointerButton.Primary : PointerButton.None, clickCount: kind == PointerEventKind.Down ? clicks : 0);
    private static void Drag(InputManager input, Point from, Point to, bool release = true)
    {
        input.ProcessPointer(Mouse(PointerEventKind.Down, from));
        input.ProcessPointer(Mouse(PointerEventKind.Move, to));
        if (release) input.ProcessPointer(Mouse(PointerEventKind.Up, to));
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
    private static SKBitmap Render(Container root, int w, int h)
    {
        var bitmap = new SKBitmap(w, h);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Black);
        WidgetRenderer.Render(canvas, root);
        return bitmap;
    }
    private static bool Is(SKColor pixel, Color color, int tolerance = 8) =>
        Math.Abs(pixel.Red - color.R) <= tolerance && Math.Abs(pixel.Green - color.G) <= tolerance && Math.Abs(pixel.Blue - color.B) <= tolerance;
    private static Point Mid(Rect r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);
    private sealed class Field : Widget
    {
        public Field() { IsFocusable = true; }
        public override void Draw(DrawingContext context) { }
    }

    internal static void SplitterBehavior()
    {
        var left = new Field(); var mid = new Field(); var right = new Field();
        var splitter = new Splitter { Width = 600, Height = 300 };
        var lp = splitter.Panes.Add(left, GridLength.Fixed(150)); lp.MinSize = 100;
        var mp = splitter.Panes.Add(mid);
        var rp = splitter.Panes.Add(right); rp.MinSize = 80; rp.IsCollapsible = true;
        var (input, root) = Host(800, 400, splitter);
        void Relayout() => LayoutEngine.Layout(root, new(800, 400));
        Check(splitter.DividerCount == 2 && splitter.Children.Count == 5, "One divider between each pair of panes");
        Check(lp.ActualSize == 150 && Near(mp.ActualSize, 219) && Near(rp.ActualSize, 219), $"Initial sizes {lp.ActualSize} {mp.ActualSize} {rp.ActualSize}");
        Check(left.TransformedBounds.Width == 150 && Near(mid.TransformedBounds.X, 156) && Near(mid.TransformedBounds.Height, 300), "Content fills its pane");
        Check(splitter.GetDividerBounds(0) == new Rect(150, 0, 6, 300), $"Divider bounds {splitter.GetDividerBounds(0)}");

        splitter.Width = 700; Relayout();
        Check(lp.ActualSize == 150 && Near(mp.ActualSize, 269) && Near(rp.ActualSize, 269), "Only Fraction panes absorb a splitter resize");

        int started = 0, completed = 0, changed = 0, collapsed = 0, expanded = 0; bool lastCanceled = false;
        splitter.ResizeStarting += _ => started++;
        splitter.ResizeCompleted += e => { completed++; lastCanceled = e.IsCanceled; };
        splitter.SizesChanged += () => changed++;
        splitter.PaneCollapsed += _ => collapsed++;
        splitter.PaneExpanded += _ => expanded++;

        input.ProcessPointer(Mouse(PointerEventKind.Move, new(153, 150)));
        Check(input.CurrentCursor == Cursor.EastWestResize, "Resize cursor over a divider");
        input.ProcessPointer(Mouse(PointerEventKind.Move, new(159, 150)));
        Check(input.CurrentCursor == Cursor.EastWestResize, "The hit extent reaches over the pane edge");
        input.ProcessPointer(Mouse(PointerEventKind.Move, new(300, 150)));
        Check(input.CurrentCursor == Cursor.Default, "Panes keep the default cursor");

        Drag(input, new(153, 150), new(193, 150), release: false);
        Check(splitter.IsResizing && splitter.ResizingDividerIndex == 0 && started == 1, "Dragging starts a resize");
        var sizes = splitter.GetSizes();
        Check(Near(sizes[0], 190) && Near(sizes[1], 229) && Near(sizes[2], 269) && changed > 0, $"Live drag resizes the two neighbors ({string.Join(", ", sizes)})");
        input.ProcessPointer(Mouse(PointerEventKind.Up, new(193, 150)));
        Check(!splitter.IsResizing && completed == 1 && !lastCanceled, "Release completes the resize");
        Relayout();
        Check(Near(lp.ActualSize, 190) && Near(mid.TransformedBounds.X, 196), "Layout follows the drag");

        Drag(input, new(193, 150), new(-300, 150)); Relayout();
        Check(splitter.GetSizes()[0] == 100 && Near(splitter.GetSizes()[1], 319), "MinSize stops the drag");

        Drag(input, new(103, 150), new(203, 150), release: false);
        Check(Near(splitter.GetSizes()[0], 200), "Second drag moves");
        Tap(input, Key.Escape);
        Check(!splitter.IsResizing && lastCanceled && splitter.GetSizes()[0] == 100, "Escape cancels and restores");
        input.ProcessPointer(Mouse(PointerEventKind.Up, new(203, 150)));
        Check(completed == 3, "A canceled drag completes once");
        Relayout();

        // Dragging a collapsible pane below half its MinSize collapses it, and dragging it back out expands it.
        float d1 = splitter.GetDividerBounds(1).X + 3;
        Drag(input, new(d1, 150), new(d1 + 250, 150)); Relayout();
        Check(rp.IsCollapsed && collapsed == 1 && rp.ActualSize == 0 && Near(mp.ActualSize, 588), $"Drag collapses ({rp.ActualSize}, {mp.ActualSize})");
        Check(Near(splitter.GetSizes()[2], 269), "A collapsed pane remembers its size");
        Check(!right.IsInteractable, "Collapsed content leaves the layout");
        d1 = splitter.GetDividerBounds(1).X + 3;
        Check(Near(d1, 697), $"Divider sits at the edge ({d1})");
        Drag(input, new(d1, 150), new(d1 - 20, 150), release: false);
        Check(rp.IsCollapsed, "A short drag keeps it collapsed");
        input.ProcessPointer(Mouse(PointerEventKind.Move, new(d1 - 150, 150)));
        input.ProcessPointer(Mouse(PointerEventKind.Up, new(d1 - 150, 150)));
        Relayout();
        Check(!rp.IsCollapsed && expanded == 1 && Near(rp.ActualSize, 150) && Near(mp.ActualSize, 438), $"Dragging out expands ({rp.ActualSize})");

        splitter.Collapse(rp); Relayout();
        Check(rp.IsCollapsed && Near(mp.ActualSize, 588), "Collapse gives the space to the neighbor");
        splitter.Expand(rp); Relayout();
        Check(!rp.IsCollapsed && Near(rp.ActualSize, 150) && Near(mp.ActualSize, 438), "Expand restores the remembered size");
        rp.IsCollapsed = true; Relayout();
        Check(rp.IsCollapsed && collapsed == 3, "IsCollapsed collapses");
        rp.IsCollapsed = false; Relayout();

        // Double-click resets to the Length sizes.
        Point d0 = Mid(splitter.GetDividerBounds(0));
        input.ProcessPointer(Mouse(PointerEventKind.Down, d0)); input.ProcessPointer(Mouse(PointerEventKind.Up, d0));
        input.ProcessPointer(Mouse(PointerEventKind.Down, d0, 2)); input.ProcessPointer(Mouse(PointerEventKind.Up, d0));
        Relayout();
        sizes = splitter.GetSizes();
        Check(sizes[0] == 150 && Near(sizes[1], 269) && Near(sizes[2], 269), $"Double-click resets ({string.Join(", ", sizes)})");
        splitter.DoubleClickAction = SplitterDoubleClickAction.ToggleCollapse;
        d0 = Mid(splitter.GetDividerBounds(1));
        input.ProcessPointer(Mouse(PointerEventKind.Down, d0, 2)); input.ProcessPointer(Mouse(PointerEventKind.Up, d0));
        Check(rp.IsCollapsed, "ToggleCollapse double-click collapses the collapsible neighbor");
        splitter.Expand(rp);

        // Saving and restoring sizes.
        splitter.SetSizes(200, 300, 188); Relayout();
        Check(lp.ActualSize == 200 && mp.ActualSize == 300 && rp.ActualSize == 188, "SetSizes");
        Throws<ArgumentException>(() => splitter.SetSizes(1, 2));
        Throws<ArgumentOutOfRangeException>(() => splitter.SetSizes(1, -2, 3));
        Check(splitter.MoveDivider(0, 10) && splitter.GetSizes()[0] == 210, "MoveDivider");
        Throws<ArgumentOutOfRangeException>(() => splitter.MoveDivider(2, 1));
        Relayout();

        // Canceling a drag before it starts.
        Action<SplitterResizeStartingEvent> veto = e => e.Cancel = true;
        splitter.ResizeStarting += veto;
        d0 = Mid(splitter.GetDividerBounds(0));
        Drag(input, d0, new(d0.X + 40, d0.Y));
        Check(splitter.GetSizes()[0] == 210 && !splitter.IsResizing, "ResizeStarting can cancel");
        splitter.ResizeStarting -= veto;

        // Deferred resizing waits for the release.
        splitter.IsLiveResize = false;
        Drag(input, d0, new(d0.X + 40, d0.Y), release: false);
        Check(splitter.GetSizes()[0] == 210, "Deferred resize waits");
        using (var bitmap = Render(root, 800, 400))
            Check(Is(bitmap.GetPixel((int)d0.X + 40, 20), splitter.PreviewColor, 70), "The preview line is drawn where the divider will land");
        input.ProcessPointer(Mouse(PointerEventKind.Up, new(d0.X + 40, d0.Y)));
        Check(splitter.GetSizes()[0] == 250, "Release applies the deferred resize");
        splitter.IsLiveResize = true;
        Relayout();

        // Locked panes.
        lp.IsResizable = false; Relayout();
        Check(!splitter.CanResize(0) && splitter.CanResize(1), "A locked pane disables its dividers");
        d0 = Mid(splitter.GetDividerBounds(0));
        Drag(input, d0, new(d0.X + 40, d0.Y));
        Check(splitter.GetSizes()[0] == 250, "A locked divider does not move");
        input.ProcessPointer(Mouse(PointerEventKind.Move, d0));
        Check(input.CurrentCursor == Cursor.Default, "No resize cursor on a locked divider");
        lp.IsResizable = true;

        // Panes can be added and removed.
        var extra = new Field();
        splitter.Panes.Add(extra, GridLength.Fixed(100)); Relayout();
        Check(splitter.DividerCount == 3 && splitter.Children.Count == 7 && Near(splitter.Panes[3].ActualSize, 100), "Adding a pane");
        Check(Near(splitter.Panes.Sum(p => p.ActualSize) + 18, 700), "Panes still fill the splitter");
        splitter.Panes.RemoveAt(3); Relayout();
        Check(splitter.DividerCount == 2 && splitter.Children.Count == 5, "Removing a pane");
        Throws<InvalidOperationException>(() => new Splitter().Panes.Add(lp));
        Throws<ArgumentOutOfRangeException>(() => lp.MinSize = -1);
    }

    internal static void SplitterKeyboardAndRendering()
    {
        var before = new Field(); var top = new Field(); var bottom = new Field();
        var splitter = new Splitter(Orientation.Vertical, top, bottom) { X = 0, Y = 20, Width = 300, Height = 406 };
        var tp = splitter.Panes[0]; var bp = splitter.Panes[1];
        tp.MinSize = 50; bp.IsCollapsible = true;
        before.Width = 10; before.Height = 10; before.X = 400;
        var (input, root) = Host(500, 500, before, splitter);
        void Relayout() => LayoutEngine.Layout(root, new(500, 500));
        Check(tp.ActualSize == 200 && bp.ActualSize == 200, "Vertical panes share the height");
        Check(splitter.GetDividerBounds(0) == new Rect(0, 200, 300, 6), $"Vertical divider ({splitter.GetDividerBounds(0)})");
        Check(Near(bottom.TransformedBounds.Y, 226), "Stacked top to bottom");

        input.Focus(top);
        Tap(input, Key.Tab);
        var divider = input.FocusedWidget;
        Check(divider is not null && ReferenceEquals(divider, splitter.Children[1]), "Tab reaches the divider after the first pane");
        Tap(input, Key.Down); Check(splitter.GetSizes()[0] == 210, "Down moves by KeyboardStep");
        Tap(input, Key.Right); Check(splitter.GetSizes()[0] == 210, "Off-axis arrows do nothing");
        Tap(input, Key.Up, KeyModifiers.Shift); Check(splitter.GetSizes()[0] == 160, "Shift+Up moves by LargeKeyboardStep");
        Tap(input, Key.Home); Check(splitter.GetSizes()[0] == 50, "Home goes to the minimum");
        Tap(input, Key.End); Check(bp.IsCollapsed && splitter.GetSizes()[0] == 400, "End collapses a collapsible far pane");
        Tap(input, Key.Enter); Check(!bp.IsCollapsed, "Enter restores");
        Tap(input, Key.Enter); Check(bp.IsCollapsed, "Enter collapses");
        Tap(input, Key.Enter);
        Relayout();

        // Keyboard focus draws a ring; a pointer press focuses without one.
        using (var bitmap = Render(root, 500, 500))
        {
            Rect band = splitter.GetDividerBounds(0);
            Check(Is(bitmap.GetPixel(150, (int)band.Y + 20 - 1), splitter.FocusColor, 40), "Keyboard focus ring");
        }
        input.Focus(top);
        float startTop = splitter.GetSizes()[0];
        Point mid = Mid(splitter.GetDividerBounds(0)); mid = new(mid.X + 60, mid.Y + 20);
        input.ProcessPointer(Mouse(PointerEventKind.Down, mid));
        Check(ReferenceEquals(input.FocusedWidget, divider), "Pressing focuses the divider");
        using (var bitmap = Render(root, 500, 500))
        {
            Rect band = splitter.GetDividerBounds(0);
            Check(Is(bitmap.GetPixel(150, (int)band.Y + 20 - 1), Color.Black, 10), "No ring for pointer focus");
            Check(Is(bitmap.GetPixel(20, (int)(band.Y + 20 + band.Height / 2)), splitter.DividerDraggingColor), "Dragging color while pressed");
        }
        input.ProcessPointer(Mouse(PointerEventKind.Move, new(mid.X, mid.Y + 30)));
        input.ProcessPointer(Mouse(PointerEventKind.Up, new(mid.X, mid.Y + 30)));
        Check(Near(splitter.GetSizes()[0], startTop + 30), $"Vertical drag ({splitter.GetSizes()[0]}, {startTop})");
        Relayout();
        using (var bitmap = Render(root, 500, 500))
        {
            Rect band = splitter.GetDividerBounds(0);
            Check(Is(bitmap.GetPixel(20, (int)(band.Y + 20 + band.Height / 2)), splitter.DividerHoverColor), "Hover color under the pointer");
            Check(Is(bitmap.GetPixel(150, (int)(band.Y + 20 + band.Height / 2)), splitter.GripColor, 40), "Grip dots in the middle");
        }
        input.ProcessPointer(Mouse(PointerEventKind.Move, new(450, 450)));
        splitter.GripStyle = SplitterGripStyle.None;
        using (var bitmap = Render(root, 500, 500))
        {
            Rect band = splitter.GetDividerBounds(0);
            Check(Is(bitmap.GetPixel(150, (int)(band.Y + 20 + band.Height / 2)), splitter.DividerColor), "Plain divider color");
        }

        // Collapsing the pane that holds focus moves focus to the divider.
        tp.IsCollapsible = true;
        input.Focus(top);
        splitter.Collapse(tp);
        Check(ReferenceEquals(input.FocusedWidget, divider), "Focus leaves a collapsed pane");
        splitter.Expand(tp);
        Throws<ArgumentException>(() => new Splitter().Collapse(tp));
    }

    internal static void ProgressViewBehavior()
    {
        var bar = new ProgressView { IsAnimated = false };
        int changed = 0, completed = 0;
        bar.ValueChanged += () => changed++;
        bar.Completed += () => completed++;
        bar.Value = 42;
        Check(bar.Value == 42 && Math.Abs(bar.Fraction - .42) < 1e-9 && bar.DisplayedFraction == .42f && changed == 1, "Value and fraction");
        bar.Value = 150; Check(bar.Value == 100 && completed == 1, "Values clamp, and reaching the maximum completes");
        bar.Value = 100; Check(completed == 1 && changed == 2, "Same value raises nothing");
        bar.Value = -5; Check(bar.Value == 0, "Clamped at the minimum");
        bar.Value = 80; bar.Maximum = 50; Check(bar.Value == 50, "Lowering Maximum pulls the value down");
        bar.Minimum = 60; Check(bar.Maximum == 60 && bar.Value == 60 && bar.Fraction == 0, "Minimum above Maximum moves Maximum");
        bar.Minimum = 0; bar.Maximum = 200; bar.Value = 50; Check(bar.Fraction == .25, "Custom range");
        bar.BufferValue = 500; Check(bar.BufferValue == 200, "Buffer clamps");
        bar.BufferValue = null;
        Throws<ArgumentOutOfRangeException>(() => bar.Value = double.NaN);
        Throws<ArgumentOutOfRangeException>(() => bar.Segments = -1);
        Throws<ArgumentOutOfRangeException>(() => bar.Mode = (ProgressViewMode)7);

        // Animated value changes.
        long now = 0;
        var smooth = new ProgressView { Clock = () => now };
        smooth.Value = 100;
        Check(smooth.DisplayedFraction == 0, "The animation starts where the bar was");
        now += Ms(125);
        float halfway = smooth.DisplayedFraction;
        Check(halfway > .5f && halfway < 1, $"Midway ({halfway})");
        now += Ms(200);
        Check(smooth.DisplayedFraction == 1, "The animation ends at the value");
        smooth.Value = 0; now += Ms(10); smooth.Value = 50;
        Check(smooth.DisplayedFraction > .8f, "A new value animates from where the bar is drawn");

        // Indeterminate and states.
        smooth.IsIndeterminate = true;
        Check(smooth.IsIndeterminateAnimating, "Indeterminate animates");
        smooth.State = ProgressState.Paused; Check(!smooth.IsIndeterminateAnimating && smooth.ActiveIndicatorColor == smooth.PausedColor, "Paused stops the animation");
        smooth.State = ProgressState.Error; Check(smooth.ActiveIndicatorColor == smooth.ErrorColor, "Error color");
        smooth.State = ProgressState.Normal; smooth.IsIndeterminate = false;

        // Layout with texts.
        var labeled = new ProgressView { Label = "Uploading", Description = "12 MB of 40 MB", ShowValueText = true };
        var plain = new ProgressView();
        var ring = new ProgressView(ProgressViewMode.Ring) { Label = "Syncing" };
        var (_, _) = Host(600, 400, labeled, plain, ring);
        Check(plain.DesiredSize == new Size(200, 6), $"Plain bar size ({plain.DesiredSize})");
        Check(labeled.DesiredSize.Height > 30 && labeled.TrackBounds.Y > 10, "Label and description rows");
        Check(ring.DesiredSize.Width > 60 && ring.DesiredSize.Height == 40 && ring.TrackBounds.Width == 40, "Ring with a label beside it");
    }

    internal static void ProgressViewRendering()
    {
        long now = 0;
        var bar = new ProgressView { X = 10, Y = 10, Width = 200, BarThickness = 10, IsAnimated = false, Value = 42, Clock = () => now };
        var ring = new ProgressView(ProgressViewMode.Ring) { X = 300, Y = 10, RingThickness = 6, IsAnimated = false, Value = 25, Clock = () => now };
        var segmented = new ProgressView { X = 10, Y = 60, Width = 200, BarThickness = 10, Segments = 4, SegmentGap = 6, Value = 60, IsAnimated = false };
        var vertical = new ProgressView { X = 400, Y = 10, Height = 100, Orientation = Orientation.Vertical, BarThickness = 10, Value = 30, IsAnimated = false };
        var (_, root) = Host(500, 200, bar, ring, segmented, vertical);
        SKColor At(int x, int y) { using var b = Render(root, 500, 200); return b.GetPixel(x, y); }

        Check(Is(At(50, 15), bar.IndicatorColor), "Filled part of the bar");
        Check(Is(At(170, 15), bar.TrackColor), "Empty part of the bar");
        bar.BufferValue = 70;
        Check(Is(At(140, 15), bar.BufferColor) && Is(At(170, 15), bar.TrackColor), "Buffer fill");
        bar.BufferValue = null;
        bar.IsDirectionReversed = true;
        Check(Is(At(50, 15), bar.TrackColor) && Is(At(170, 15), bar.IndicatorColor), "Reversed bar fills from the right");
        bar.IsDirectionReversed = false;
        bar.State = ProgressState.Error;
        Check(Is(At(50, 15), bar.ErrorColor), "Error state color");
        bar.State = ProgressState.Normal;
        bar.IndicatorColor = Gradient.Horizontal(new Color(255, 0, 0), new Color(0, 0, 255));
        var left = At(14, 15);
        Check(left.Red > 200 && left.Blue < 60, "Gradient indicator");
        bar.IndicatorColor = new(52, 89, 160);

        // Indeterminate: the sweep moves over time.
        bar.IsIndeterminate = true;
        Check(Is(At(30, 15), bar.IndicatorColor) && Is(At(190, 15), bar.IndicatorColor), "Without animation, indeterminate shows a full track");
        bar.IsAnimated = true;
        now = Ms(1600 * .4);
        bool early = Is(At(30, 15), bar.IndicatorColor);
        now = Ms(1600 * .75);
        bool late = Is(At(30, 15), bar.IndicatorColor), lateEnd = Is(At(200, 15), bar.IndicatorColor);
        Check(early && !late && lateEnd, $"Indeterminate sweep ({early}, {late}, {lateEnd})");
        bar.State = ProgressState.Paused;
        Check(Is(At(30, 15), bar.PausedColor) && Is(At(190, 15), bar.PausedColor), "Paused indeterminate fills the track");
        bar.State = ProgressState.Normal; bar.IsIndeterminate = false; bar.IsAnimated = false;

        // Ring: 25% fills the top-right quadrant clockwise from the top.
        Point center = new(320, 30); const float r = 17;
        int Px(double degrees) => (int)Math.Round(center.X + r * Math.Cos(degrees * Math.PI / 180));
        int Py(double degrees) => (int)Math.Round(center.Y + r * Math.Sin(degrees * Math.PI / 180));
        Check(Is(At(Px(-45), Py(-45)), ring.IndicatorColor), "Ring indicator in the first quadrant");
        Check(Is(At(Px(-135), Py(-135)), ring.TrackColor), "Ring track elsewhere");
        Check(Is(At(320, 30), Color.Black), "Ring is hollow");
        ring.IsDirectionReversed = true;
        Check(Is(At(Px(-135), Py(-135)), ring.IndicatorColor) && Is(At(Px(-45), Py(-45)), ring.TrackColor), "Counterclockwise ring");
        ring.IsDirectionReversed = false;
        ring.ShowValueText = true; ring.ValueTextStyle = ring.ValueTextStyle with { Foreground = new(255, 255, 255), FontSize = 12 };
        using (var b = Render(root, 500, 200))
        {
            bool text = false;
            for (int x = 310; x < 330; x++) for (int y = 24; y < 36; y++) if (b.GetPixel(x, y).Red > 150) text = true;
            Check(text, "Value text in the ring");
        }
        ring.IsIndeterminate = true; ring.IsAnimated = true;
        now = 0;
        var first = Enumerable.Range(0, 8).Select(i => Is(At(Px(-90 + i * 45), Py(-90 + i * 45)), ring.IndicatorColor)).ToArray();
        now = Ms(700);
        var second = Enumerable.Range(0, 8).Select(i => Is(At(Px(-90 + i * 45), Py(-90 + i * 45)), ring.IndicatorColor)).ToArray();
        Check(first.Any(v => v) && first.Any(v => !v) && !first.SequenceEqual(second), "Indeterminate ring turns");

        // Segments: 60% of four segments fills two and part of the third, with gaps between.
        Check(Is(At(30, 65), segmented.IndicatorColor) && Is(At(120, 65), segmented.IndicatorColor) && Is(At(150, 65), segmented.TrackColor), "Segments fill");
        Check(Is(At(110, 65), Color.Black), "Gap between segments");

        // Vertical bars fill from the bottom.
        int vx = (int)(400 + vertical.TrackBounds.X + 5);
        Check(Is(At(vx, 100), vertical.IndicatorColor) && Is(At(vx, 20), vertical.TrackColor), "Vertical bar");
    }

    internal static void Accessibility()
    {
        SwealiumApplication.Run(new() { Width = 400, Height = 400 }, window =>
        {
            var root = new Container();
            var splitter = new Splitter(Orientation.Horizontal, new Field(), new Field()) { Width = 306, Height = 100 };
            var progress = new ProgressView { Label = "Download", Value = 42 };
            var busy = new ProgressView(ProgressViewMode.Ring) { IsIndeterminate = true };
            busy.Accessibility.Name = "Loading";
            root.Children.Add(splitter); root.Children.Add(progress); root.Children.Add(busy);
            window.Content = root;
            LayoutEngine.Layout(root, new(400, 400));
            var nodes = window.Accessibility.CaptureSnapshot().Nodes;
            var divider = nodes.Single(n => n.Role == AccessibilityRole.Separator);
            Check(divider.Name == "Pane divider 1" && divider.Value == "50%" && divider.Actions.HasFlag(AccessibilityActions.SetValue), $"Divider node ({divider.Name}, {divider.Value})");
            Check(window.Accessibility.TryPerform(new(divider.Id, AccessibilityAction.SetValue, "25")) && splitter.GetSizes()[0] == 75, "SetValue moves the divider");
            var p = nodes.Single(n => n.Name == "Download");
            Check(p.Role == AccessibilityRole.ProgressBar && p.Value == "42%", $"Progress node ({p.Value})");
            var b = nodes.Single(n => n.Name == "Loading");
            Check(b.Role == AccessibilityRole.ProgressBar && b.Value == "Busy", "Indeterminate progress reads Busy");
            progress.State = ProgressState.Error;
            Check(window.Accessibility.CaptureSnapshot().Nodes.Single(n => n.Name == "Download").Value == "42% (Error)", "State in the value");
            window.RequestClose();
        });
    }
}
