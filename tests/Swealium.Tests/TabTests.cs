using SkiaSharp;
using Swealium.Accessibility;
using Swealium.Graphics;
using Swealium.Input;
using Swealium.UI;
namespace Swealium.Tests;

internal static class TabTests
{
    private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    private static void Throws<T>(Action action) where T : Exception { try { action(); } catch (T) { return; } throw new InvalidOperationException($"Expected {typeof(T).Name}"); }
    private static PointerEvent Mouse(PointerEventKind kind, Point at, PointerButton button = PointerButton.Primary, int clicks = 1)
        => new(kind, at, kind is PointerEventKind.Down or PointerEventKind.Up ? button : PointerButton.None, clickCount: clicks);
    private static void Click(InputManager input, Point at, PointerButton button = PointerButton.Primary)
    {
        input.ProcessPointer(Mouse(PointerEventKind.Down, at, button));
        input.ProcessPointer(Mouse(PointerEventKind.Up, at, button));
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
    private static Point Center(Rect r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);
    private static SKColor Pixel(Container root, InputManager? input, int w, int h, int x, int y)
    {
        using var bitmap = new SKBitmap(w, h);
        using (var canvas = new SKCanvas(bitmap)) { canvas.Clear(SKColors.Black); WidgetRenderer.Render(canvas, root); if (input is not null) WidgetRenderer.RenderPopups(canvas, input); }
        return bitmap.GetPixel(x, y);
    }
    private static SKColor Sk(Color c) => new(c.R, c.G, c.B, c.A);

    private sealed class Page : Widget
    {
        public Page() { IsFocusable = true; }
        public override void Draw(DrawingContext context) { }
    }

    internal static void TabControlBehavior()
    {
        var tabs = new TabControl { X = 0, Y = 0, Width = 400, Height = 240, IsAnimated = false };
        var (input, root) = Host(400, 240, tabs);
        Check(tabs.SelectedIndex == -1 && tabs.SelectedItem is null, "Empty control has no selection");
        var a = new TabItem("General", new Page()); var b = new TabItem("Advanced", new Page()); var c = new TabItem("About", new Page()) { IsEnabled = false };
        int changes = 0; tabs.SelectionChanged += () => changes++;
        tabs.Items.Add(a); tabs.Items.Add(b); tabs.Items.Add(c);
        LayoutEngine.Layout(root, new(400, 240));
        Check(tabs.SelectedItem == a && changes == 1 && a.Content!.Parent == tabs && b.Content!.Parent is null, "The first tab is selected and only its content is hosted");
        Check(a.TabControl == tabs, "Tabs know their control");
        Throws<InvalidOperationException>(() => new TabControl().Items.Add(a));
        Throws<ArgumentNullException>(() => tabs.Items.Add(null!));
        Throws<ArgumentOutOfRangeException>(() => tabs.SelectedIndex = 3);

        // Geometry: strip on top, content below inside ContentPadding.
        Rect ta = tabs.GetTabBounds(a), tb = tabs.GetTabBounds(b);
        Check(ta.Y == 0 && ta.Height == 40 && tb.X >= ta.X + ta.Width && tabs.ContentAreaBounds == new Rect(12, 52, 376, 176), $"Strip and content layout ({ta}, {tabs.ContentAreaBounds})");
        Check(a.Content!.TransformedBounds == tabs.ContentAreaBounds, "Content fills the content area");

        // Clicking selects; disabled tabs cannot be selected.
        Click(input, Center(tb));
        Check(tabs.SelectedItem == b && changes == 2 && b.Content!.Parent == tabs && a.Content!.Parent is null && input.FocusedWidget == tabs, "Click selects and swaps content");
        Click(input, Center(tabs.GetTabBounds(c)));
        Check(tabs.SelectedItem == b, "Disabled tab ignored");
        tabs.SelectedItem = c;
        Check(tabs.SelectedItem == b, "Disabled tab cannot be selected in code");

        // Keyboard: arrows skip disabled tabs and wrap; Ctrl+Tab works from inside the content.
        Tap(input, Key.Right);
        Check(tabs.SelectedItem == a, "Right skips the disabled tab and wraps");
        Tap(input, Key.End);
        Check(tabs.SelectedItem == b, "End selects the last enabled tab");
        input.Focus(b.Content!);
        Tap(input, Key.Tab, KeyModifiers.Control);
        Check(tabs.SelectedItem == a && input.FocusedWidget == tabs, "Ctrl+Tab from the content switches tabs and keeps focus in the control");
        Tap(input, Key.PageDown, KeyModifiers.Control);
        Check(tabs.SelectedItem == b, "Ctrl+Page Down switches tabs");

        // Closing: a close button, cancellation, middle click, Delete, and neighbor selection.
        tabs.CanCloseTabs = true;
        LayoutEngine.Layout(root, new(400, 240));
        TabItem? closed = null; bool veto = true;
        tabs.TabCloseRequested += e => { if (veto && e.Item == b) e.Cancel = true; };
        tabs.TabClosed += t => closed = t;
        Click(input, Center(tabs.GetCloseButtonBounds(b)));
        Check(tabs.Items.Contains(b) && closed is null, "TabCloseRequested can cancel");
        veto = false;
        Click(input, Center(tabs.GetCloseButtonBounds(b)));
        Check(!tabs.Items.Contains(b) && closed == b && b.TabControl is null && tabs.SelectedItem == a && b.Content!.Parent is null, "Close removes the tab and selects a neighbor");
        var d = new TabItem("Notes", new Page());
        tabs.Items.Add(d);
        LayoutEngine.Layout(root, new(400, 240));
        Click(input, Center(tabs.GetTabBounds(d)), PointerButton.Middle);
        Check(!tabs.Items.Contains(d) && tabs.SelectedItem == a, "Middle click closes");
        c.IsClosable = false;
        Check(tabs.GetCloseButtonBounds(c) == default, "IsClosable overrides CanCloseTabs");
        input.Focus(tabs); Tap(input, Key.Delete);
        Check(tabs.Items.Count == 1 && tabs.SelectedItem is null, "Delete closes; with only a disabled tab left nothing is selected");

        // Add button and overflow scrolling.
        int adds = 0;
        tabs.IsAddTabButtonVisible = true;
        tabs.AddTabButtonClick += () => { adds++; var t = new TabItem($"Document {adds}", new Page()); tabs.Items.Add(t); tabs.SelectedItem = t; };
        LayoutEngine.Layout(root, new(400, 240));
        for (int i = 0; i < 6; i++) { Click(input, Center(tabs.AddTabButtonBounds)); LayoutEngine.Layout(root, new(400, 240)); }
        Check(adds == 6 && tabs.Items.Count == 7 && tabs.SelectedItem!.Header == "Document 6", "The add button adds tabs");
        Check(tabs.IsTabStripScrollable && tabs.TabStripOffset > 0, $"Overflowing strip scrolls to the selected tab ({tabs.TabStripOffset})");
        var last = tabs.GetTabBounds(tabs.SelectedItem!);
        Check(last.X + last.Width <= tabs.AddTabButtonBounds.X + .5f, "The selected tab is fully visible");
        input.ProcessPointer(new(PointerEventKind.Wheel, new(100, 20), wheelDelta: new(0, 100)));
        Check(tabs.TabStripOffset == 0, "Wheel scrolls the strip");

        // Reordering by dragging.
        tabs.CanReorderTabs = true;
        tabs.SelectedIndex = 1;
        var first = tabs.Items[1]; Rect r1 = tabs.GetTabBounds(first), r2 = tabs.GetTabBounds(tabs.Items[2]);
        int moved = 0; tabs.TabReordered += (_, _, _) => moved++;
        input.ProcessPointer(Mouse(PointerEventKind.Down, Center(r1)));
        input.ProcessPointer(Mouse(PointerEventKind.Move, new(r2.X + r2.Width * .75f, r1.Y + 20)));
        input.ProcessPointer(Mouse(PointerEventKind.Up, new(r2.X + r2.Width * .75f, r1.Y + 20)));
        Check(tabs.Items.IndexOf(first) == 2 && moved == 1 && tabs.SelectedItem == first, "Dragging reorders and keeps the selection");

        // Other placements.
        tabs.TabStripPlacement = TabStripPlacement.Left;
        LayoutEngine.Layout(root, new(400, 240));
        Rect left = tabs.GetTabBounds(tabs.Items[1]);
        Check(left.X == 0 && left.Height == 40 && tabs.ContentAreaBounds.X > left.Width, $"Left strip ({left}, {tabs.ContentAreaBounds})");
        input.Focus(tabs); int before = tabs.SelectedIndex; Tap(input, Key.Down);
        Check(tabs.SelectedIndex != before, "Down moves in vertical strips");
        tabs.TabStripPlacement = TabStripPlacement.Bottom;
        LayoutEngine.Layout(root, new(400, 240));
        Check(tabs.GetTabBounds(tabs.Items[1]).Y == 200, "Bottom strip");
        Throws<ArgumentOutOfRangeException>(() => tabs.TabStripPlacement = (TabStripPlacement)9);
    }

    internal static void TabControlRendering()
    {
        var tabs = new TabControl { X = 0, Y = 0, Width = 400, Height = 200, IsAnimated = false, ContentBackground = Color.White };
        var one = new TabItem("One"); var two = new TabItem("Two");
        tabs.Items.Add(one); tabs.Items.Add(two);
        var (input, root) = Host(400, 200, tabs);
        // Underline indicator under the selected tab.
        Rect t1 = tabs.GetTabBounds(one);
        Check(Pixel(root, input, 400, 200, (int)(t1.X + t1.Width / 2), 38) == Sk(tabs.IndicatorColor), "Underline under the selected tab");
        // The indicator slides when animated.
        tabs.IsAnimated = true;
        long now = 0; tabs.Clock = () => now;
        tabs.AnimationDuration = TimeSpan.FromSeconds(1);
        tabs.SelectedItem = two;
        Check(tabs.IsAnimating, "Selection starts the slide");
        now = System.Diagnostics.Stopwatch.Frequency * 2;
        _ = Pixel(root, input, 400, 200, 0, 0);
        Check(!tabs.IsAnimating, "The slide ends");
        // Pill and card styles.
        tabs.HeaderStyle = TabHeaderStyle.Pill;
        Rect t2 = tabs.GetTabBounds(two);
        Check(Pixel(root, input, 400, 200, (int)t2.X + 8, (int)(t2.Y + t2.Height / 2)) == Sk(tabs.IndicatorColor), "Pill fill behind the selected tab");
        tabs.HeaderStyle = TabHeaderStyle.Card;
        Check(Pixel(root, input, 400, 200, (int)t2.X + 8, (int)(t2.Y + t2.Height - 2)) == SKColors.White, "The selected card joins the content");
        // The hover fill goes away when the pointer moves from the strip into the content, a child of the control.
        tabs.HeaderStyle = TabHeaderStyle.Underline;
        two.Content = new Container { WidthSizing = SizingMode.Fill, HeightSizing = SizingMode.Fill, Background = Color.White };
        _ = Pixel(root, input, 400, 200, 0, 0);
        Rect other = tabs.GetTabBounds(one);
        int hx = (int)other.X + 8, hy = (int)(other.Y + other.Height / 2);
        input.ProcessPointer(Mouse(PointerEventKind.Move, Center(other)));
        Check(Pixel(root, input, 400, 200, hx, hy) == Sk(tabs.HoverTabBackground), "The tab under the pointer is filled");
        input.ProcessPointer(Mouse(PointerEventKind.Move, new(200, 120)));
        Check(Pixel(root, input, 400, 200, hx, hy) != Sk(tabs.HoverTabBackground), "The hover fill clears over the content");
        // Text without room draws nothing instead of throwing (a widget squeezed by a resize).
        using var surface = SKSurface.Create(new SKImageInfo(8, 8));
        var context = new SkiaDrawingContext(surface.Canvas);
        context.DrawText("text", new Rect(0, 0, -12, 20));
        context.DrawText("text", new Rect(0, 0, 20, 0));
    }

    internal static void SharedScrollBars()
    {
        // TreeView uses the built-in scrollbar: styled, draggable and hideable.
        var tree = new TreeView { X = 0, Y = 0, Width = 200, Height = 150, Padding = new(0) };
        for (int i = 0; i < 30; i++) tree.RootNodes.Add(new TreeViewNode($"Item {i}"));
        var style = new ScrollBarStyle { Thickness = 10, ThumbColor = new(200, 30, 30), TrackColor = new(30, 200, 30), Inset = 0, ThumbRadii = new(0), TrackRadii = new(0) };
        tree.VerticalScrollBarStyle = style;
        var (input, root) = Host(400, 400, tree);
        var bar = tree.VerticalScrollBar;
        Check(bar.IsVisible && bar.Track == new Rect(190, 0, 10, 150) && bar.MaximumOffset == 30 * 30 - 150, $"Tree bar geometry ({bar.Track}, {bar.MaximumOffset})");
        Check(Pixel(root, null, 400, 400, 195, 5) == Sk(style.ThumbColor) && Pixel(root, null, 400, 400, 195, 145) == Sk(style.TrackColor), "Tree bar uses the style");
        input.ProcessPointer(Mouse(PointerEventKind.Down, new(195, 5)));
        input.ProcessPointer(Mouse(PointerEventKind.Move, new(195, 200)));
        input.ProcessPointer(Mouse(PointerEventKind.Up, new(195, 200)));
        Check(tree.ScrollOffset == bar.MaximumOffset && tree.SelectedNode is null, "Dragging the thumb scrolls without selecting");
        Click(input, new(195, 10));
        Check(tree.ScrollOffset == bar.MaximumOffset - 150, "A track press pages");
        tree.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
        Check(!tree.VerticalScrollBar.IsVisible, "Hidden visibility hides the bar");
        Throws<ArgumentNullException>(() => tree.VerticalScrollBarStyle = null!);

        // DataGrid: both bars, gutters reserved, header above.
        var grid = new DataGrid { X = 0, Y = 160, Width = 300, Height = 200, Padding = new(0), HorizontalScrollBarStyle = style, VerticalScrollBarStyle = style };
        grid.Columns.Add(new DataGridColumn("A", o => o) { Width = 200 }); grid.Columns.Add(new DataGridColumn("B", o => o) { Width = 200 });
        for (int i = 0; i < 40; i++) grid.Items.Add($"Row {i}");
        root.Children.Add(grid);
        LayoutEngine.Layout(root, new(400, 400));
        var v = grid.VerticalScrollBar; var h = grid.HorizontalScrollBar;
        Check(v.IsVisible && h.IsVisible && v.Track == new Rect(290, 36, 10, 154) && h.Track == new Rect(0, 190, 290, 10), $"Grid bars ({v.Track}, {h.Track})");
        var gt = grid.TransformedBounds;
        input.ProcessPointer(Mouse(PointerEventKind.Down, new(gt.X + 5, gt.Y + 195)));
        input.ProcessPointer(Mouse(PointerEventKind.Move, new(gt.X + 400, gt.Y + 195)));
        input.ProcessPointer(Mouse(PointerEventKind.Up, new(gt.X + 400, gt.Y + 195)));
        Check(grid.HorizontalOffset == h.MaximumOffset && grid.SelectedItem is null, "Dragging the horizontal thumb scrolls columns");
        grid.OverlayScrollBars = true;
        Check(grid.VerticalScrollBar.Track.X == 290 && grid.GetCellBounds("Row 0", grid.Columns[0]).Width == 200, "Overlay keeps the bars over the cells");

        // ComboBox drop-down list uses it too.
        var combo = new ComboBox { X = 0, Y = 0, Width = 160, MaxDropDownHeight = 120, DropDownScrollBarStyle = style };
        var root2 = new Container { Layout = LayoutMode.Absolute }; root2.Children.Add(combo);
        for (int i = 0; i < 20; i++) combo.Items.Add($"Choice {i}");
        LayoutEngine.Layout(root2, new(400, 400));
        var input2 = new InputManager { Root = root2 };
        combo.IsDropDownOpen = true;
        _ = Pixel(root2, input2, 400, 400, 0, 0);
        var popup = input2.OpenPopups[0];
        Rect pb = popup.Bounds;
        Check(Pixel(root2, input2, 400, 400, (int)(pb.X + pb.Width - 4 - 5), (int)(pb.Y + 8)) == Sk(style.ThumbColor), "The list's thumb uses the style");
        input2.ProcessPointer(Mouse(PointerEventKind.Down, new(pb.X + pb.Width - 9, pb.Y + 8)));
        input2.ProcessPointer(Mouse(PointerEventKind.Move, new(pb.X + pb.Width - 9, pb.Y + 400)));
        input2.ProcessPointer(Mouse(PointerEventKind.Up, new(pb.X + pb.Width - 9, pb.Y + 400)));
        Check(combo.IsDropDownOpen && combo.SelectedIndex == -1, "Dragging the list's thumb neither commits nor closes");
        Check(Pixel(root2, input2, 400, 400, (int)(pb.X + pb.Width - 9), (int)(pb.Y + pb.Height - 8)) == Sk(style.ThumbColor), "The thumb moved to the end");
        Throws<ArgumentNullException>(() => combo.DropDownScrollBarStyle = null!);
    }

    internal static void Accessibility()
    {
        SwealiumApplication.Run(new() { Width = 400, Height = 300 }, window =>
        {
            var tabs = new TabControl(); tabs.Accessibility.Name = "Settings";
            tabs.Items.Add(new TabItem("General")); tabs.Items.Add(new TabItem("Privacy"));
            window.Content = tabs;
            var node = window.Accessibility.CaptureSnapshot().Nodes.Single(n => n.Name == "Settings");
            Check(node.Role == AccessibilityRole.TabList && node.Value == "General", "Tab list role and value");
            Check(window.Accessibility.TryPerform(new(node.Id, AccessibilityAction.SetValue, "privacy")) && tabs.SelectedIndex == 1, "SetValue selects by header");
            window.Render();
            window.RequestClose();
        });
    }
}
