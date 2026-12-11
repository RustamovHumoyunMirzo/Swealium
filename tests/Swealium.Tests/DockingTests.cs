#pragma warning disable CS8602 // the checks below establish which panels are open
using SkiaSharp;
using Swealium.Graphics;
using Swealium.Input;
using Swealium.UI;
namespace Swealium.Tests;

internal static class DockingTests
{
    private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    private static void Throws<T>(Action action) where T : Exception { try { action(); } catch (T) { return; } throw new InvalidOperationException($"Expected {typeof(T).Name}"); }
    private static bool Near(float a, float b, float tolerance = 1.01f) => Math.Abs(a - b) <= tolerance;
    private static PointerEvent Mouse(PointerEventKind kind, Point at, PointerButton button = PointerButton.Primary, int clicks = 1)
        => new(kind, at, kind is PointerEventKind.Down or PointerEventKind.Up ? button : PointerButton.None, clickCount: kind == PointerEventKind.Down ? clicks : 0);
    private sealed class Field : Widget
    {
        public Field() { IsFocusable = true; }
        public override void Draw(DrawingContext context) { }
    }
    private static (InputManager Input, Container Root, DockLayout Layout) Host(float width = 1000, float height = 700)
    {
        var layout = new DockLayout { Width = width, Height = height };
        var root = new Container { Layout = LayoutMode.Absolute };
        root.Children.Add(layout);
        LayoutEngine.Layout(root, new(width, height));
        return (new InputManager { Root = root }, root, layout);
    }
    private static Point TabCenter(DockPanel panel)
    {
        Rect tab = panel.Group!.ToWindow(panel.Group.GetTabBounds(panel.tab));
        return new(tab.X + tab.Width / 2, tab.Y + tab.Height / 2);
    }
    private static int Splits(DockLayout layout) => Walk(layout.Root).OfType<DockSplit>().Count();
    private static IEnumerable<Widget> Walk(Widget? node)
    {
        if (node is null) yield break;
        yield return node;
        if (node is DockSplit split) foreach (var pane in split.Panes) foreach (var n in Walk(pane.Content)) yield return n;
    }

    internal static void TreeOperations()
    {
        var (_, root, layout) = Host();
        void Relayout() => LayoutEngine.Layout(root, new(1000, 700));
        var explorer = new DockPanel("Explorer", new Field()) { DefaultPosition = DockPosition.Left, DefaultSize = 240 };
        var editor1 = new DockPanel("Main.cs", new Field()) { DefaultPosition = DockPosition.Center };
        var editor2 = new DockPanel("Util.cs", new Field()) { DefaultPosition = DockPosition.Center };
        var output = new DockPanel("Output", new Field()) { DefaultPosition = DockPosition.Bottom };
        var props = new DockPanel("Properties", new Field()) { Id = "props" };
        int changed = 0, docked = 0, closedCount = 0;
        layout.LayoutChanged += () => changed++;
        layout.PanelDocked += _ => docked++;
        layout.PanelClosed += _ => closedCount++;

        layout.Dock(editor1);
        Check(layout.Root is DockGroup g0 && g0.Panels.Single() == editor1 && editor1.DockLayout == layout && docked == 1, "First panel creates the root group");
        layout.Dock(editor2);
        var docs = editor1.Group!;
        Check(docs.Panels.Count == 2 && editor2.Group == docs && docs.SelectedPanel == editor2, "Center docks as a tab and selects it");
        layout.Dock(explorer, DockPosition.Left);
        layout.Dock(props, DockPosition.Right);
        Relayout();
        Check(layout.Root is DockSplit { Orientation: Orientation.Horizontal } top && top.Panes.Count == 3, "Edge docks share one root split");
        Check(Near(explorer.Group!.ActualWidth, 240) && Near(props.Group!.ActualWidth, 280), $"Edge sizes ({explorer.Group?.ActualWidth}, {props.Group?.ActualWidth})");
        Check(Near(docs.ActualWidth, 1000 - 240 - 280 - 8), "The documents take the rest");
        layout.Dock(output, DockPosition.Bottom, docs);
        Relayout();
        Check(output.Group!.Parent?.Parent is DockSplit { Orientation: Orientation.Vertical } && Near(output.Group.ActualHeight, (700 - 4) / 2f, 2), $"Docking beside a group splits it ({output.Group.ActualHeight})");

        layout.Width = 1200; Relayout();
        Check(Near(explorer.Group.ActualWidth, 240) && Near(props.Group.ActualWidth, 280) && Near(docs.ActualWidth, 1200 - 528), "Tool windows keep their width when the layout grows");

        layout.Dock(editor2, DockPosition.Right, docs);
        Relayout();
        Check(editor2.Group != docs && docs.Panels.Count == 1 && Splits(layout) == 3, "Splitting a group out");
        var editor2Group = editor2.Group!;

        // Closing removes empty groups and collapses one-child splits.
        bool veto = true;
        editor2.Closing += e => e.Cancel = veto;
        Check(!editor2.Close() && editor2.IsOpen, "Closing can be cancelled");
        veto = false;
        Check(editor2.Close() && !editor2.IsOpen && closedCount == 1 && layout.ClosedPanels.Contains(editor2), "Close keeps the panel");
        Check(editor2Group.Parent is null && Splits(layout) == 2, "The empty group and its split are gone");
        layout.Show(editor2);
        Relayout();
        Check(editor2.Group is { } back && back != docs && back.TransformedBounds.X > docs.TransformedBounds.X && Splits(layout) == 3 && !layout.ClosedPanels.Contains(editor2), "Show puts a panel back where it was, beside the documents");
        layout.Dock(editor2, DockPosition.Center, docs);
        Check(editor2.Group == docs && Splits(layout) == 2, "Docked into the documents");

        // Closing through the tab's close button goes through the layout.
        docs.RequestClose(editor1.tab);
        Check(!editor1.IsOpen && layout.ClosedPanels.Contains(editor1), "Tab close button closes through the layout");
        layout.Show(editor1);
        Check(editor1.Group == docs && docs.Panels.IndexOf(editor1) == 0, "Show puts the panel back in its group at its old place");

        // Save, rearrange, restore.
        Relayout();
        string json = layout.SaveLayout();
        float explorerWidth = explorer.Group.ActualWidth;
        layout.Dock(explorer, DockPosition.Center, docs);
        output.Close();
        Relayout();
        Check(explorer.Group == docs && Splits(layout) == 1, "Rearranged");
        layout.RestoreLayout(json);
        Relayout();
        Check(explorer.Group is { } eg && eg != docs && Near(eg.ActualWidth, explorerWidth) && output.IsOpen && Splits(layout) == 2, "Restore brings the arrangement back");
        Check(layout.FindPanel("props") == props && props.Group!.Panels.Count == 1, "Panels are matched by Id");
        Check(editor1.Group!.SelectedPanel is not null, "Selection is restored");
        var created = new List<string>();
        layout.RestoreLayout(json.Replace("\"props\"", "\"settings\""), id => { created.Add(id); return id == "settings" ? new DockPanel("Settings") { Id = "settings" } : null; });
        Check(created.SequenceEqual(new[] { "settings" }) && layout.FindPanel("settings")?.IsOpen == true && layout.ClosedPanels.Contains(props), $"Unknown Ids are resolved, and unused panels are closed ({string.Join(",", created)} {layout.FindPanel("settings")?.IsOpen} {layout.ClosedPanels.Contains(props)})");
        Throws<System.Text.Json.JsonException>(() => layout.RestoreLayout("[1]"));

        // Validation.
        Throws<ArgumentException>(() => layout.Dock(props, DockPosition.Right, new DockGroup()));
        Throws<ArgumentException>(() => layout.Root = new Container());
        Throws<InvalidOperationException>(() => new DockGroup().Panels.Add(explorer));
        Throws<ArgumentOutOfRangeException>(() => layout.Dock(props, (DockPosition)9));
        Check(changed > 10, "LayoutChanged is raised");
    }

    internal static void DragAndDrop()
    {
        var (input, root, layout) = Host();
        void Relayout() => LayoutEngine.Layout(root, new(1000, 700));
        var a = new DockPanel("Alpha", new Field()); var b = new DockPanel("Beta", new Field()); var tool = new DockPanel("Tool", new Field());
        layout.Dock(a); layout.Dock(b); layout.Dock(tool, DockPosition.Left);
        Relayout();
        var docs = a.Group!;
        Rect gb = docs.TransformedBounds;

        // Drag Alpha's tab into the right zone of its own group: it splits out.
        Point start = TabCenter(a);
        input.ProcessPointer(Mouse(PointerEventKind.Down, start));
        input.ProcessPointer(Mouse(PointerEventKind.Move, new(start.X + 3, start.Y)));
        Check(!DockLayout.IsDragging, "Small moves in the strip stay a tab press");
        Point right = new(gb.X + gb.Width - 20, gb.Y + gb.Height / 2 + 60);
        input.ProcessPointer(Mouse(PointerEventKind.Move, right));
        Check(DockLayout.IsDragging && docs.IsDraggingTab, "Leaving the strip starts a docking drag");
        Check(DockLayout.CurrentDropTarget is { Position: DockPosition.Right, IsEdge: false } t1 && t1.Group == docs, $"Right zone ({DockLayout.CurrentDropTarget})");
        using (var bitmap = new SKBitmap(1000, 700))
        {
            using var canvas = new SKCanvas(bitmap);
            canvas.Clear(SKColors.Black);
            WidgetRenderer.Render(canvas, root);
            var center = bitmap.GetPixel((int)(gb.X + gb.Width / 2), (int)(gb.Y + gb.Height / 2));
            Check(center.Red > 200 && center.Green > 200, "The compass is drawn on the group");
        }
        input.ProcessPointer(Mouse(PointerEventKind.Up, right));
        Relayout();
        Check(!DockLayout.IsDragging && a.Group != docs && a.Group!.TransformedBounds.X > docs.TransformedBounds.X, "Dropping splits the group");

        // Drag Alpha (now alone) onto Beta's tab strip, before Beta: it rejoins as the first tab.
        var alone = a.Group;
        start = TabCenter(a);
        Point betaTab = TabCenter(b);
        input.ProcessPointer(Mouse(PointerEventKind.Down, start));
        input.ProcessPointer(Mouse(PointerEventKind.Move, new(start.X, start.Y + 120)));
        input.ProcessPointer(Mouse(PointerEventKind.Move, new(betaTab.X - 20, betaTab.Y)));
        Check(DockLayout.CurrentDropTarget is { Position: DockPosition.Center, TabIndex: 0 } t2 && t2.Group == docs, $"Tab strip target ({DockLayout.CurrentDropTarget})");
        input.ProcessPointer(Mouse(PointerEventKind.Up, new(betaTab.X - 20, betaTab.Y)));
        Relayout();
        Check(a.Group == docs && docs.Panels.IndexOf(a) == 0 && alone!.Parent is null, "Dropped as the first tab; the empty group is gone");

        // A lone panel over its own group has no target.
        start = TabCenter(tool);
        Rect toolBounds = tool.Group!.TransformedBounds;
        input.ProcessPointer(Mouse(PointerEventKind.Down, start));
        input.ProcessPointer(Mouse(PointerEventKind.Move, new(toolBounds.X + toolBounds.Width / 2, toolBounds.Y + 300)));
        Check(DockLayout.IsDragging && DockLayout.CurrentDropTarget is null, "No target on its own lone group");
        // Escape cancels.
        input.ProcessKey(new(Key.Escape, true)); input.ProcessKey(new(Key.Escape, false));
        Check(!DockLayout.IsDragging, "Escape cancels the drag");
        input.ProcessPointer(Mouse(PointerEventKind.Up, new(500, 300)));
        Check(tool.Group!.Panels.Single() == tool, "Nothing moved");

        // Edge guide: dock Beta at the bottom of the whole layout.
        Relayout();
        Rect all = layout.TransformedBounds;
        Point bottomGuide = new(all.X + all.Width / 2, all.Y + all.Height - layout.EdgeGuideMargin - layout.GuideSize / 2);
        start = TabCenter(b);
        input.ProcessPointer(Mouse(PointerEventKind.Down, start));
        input.ProcessPointer(Mouse(PointerEventKind.Move, bottomGuide));
        Check(DockLayout.CurrentDropTarget is { IsEdge: true, Position: DockPosition.Bottom, Group: null }, $"Edge guide ({DockLayout.CurrentDropTarget})");
        input.ProcessPointer(Mouse(PointerEventKind.Up, bottomGuide));
        Relayout();
        Check(layout.Root is DockSplit { Orientation: Orientation.Vertical } v && v.Panes[^1].Content == b.Group && v.Panes[^1].Length.Unit == GridUnit.Fixed, "Docked along the bottom edge");

        // Guides only: away from a guide there is no target.
        layout.DropMode = DockDropMode.Guides;
        gb = a.Group!.TransformedBounds;
        start = TabCenter(tool);
        Point nearEdge = new(gb.X + gb.Width - 10, gb.Y + gb.Height / 2 + 50);
        input.ProcessPointer(Mouse(PointerEventKind.Down, start));
        input.ProcessPointer(Mouse(PointerEventKind.Move, nearEdge));
        Check(DockLayout.CurrentDropTarget is null, "Guides mode has no zones");
        Point compassTop = new(gb.X + gb.Width / 2, gb.Y + gb.Height / 2 - layout.GuideSize - layout.GuideSpacing);
        input.ProcessPointer(Mouse(PointerEventKind.Move, compassTop));
        Check(DockLayout.CurrentDropTarget is { Position: DockPosition.Top, IsEdge: false } t3 && t3.Group == a.Group, $"Compass top ({DockLayout.CurrentDropTarget})");
        input.ProcessPointer(Mouse(PointerEventKind.Cancel, compassTop));
        Check(!DockLayout.IsDragging, "Pointer cancel ends the drag");
        layout.DropMode = DockDropMode.GuidesAndZones;

        // DragStarting can veto; panels can refuse to move.
        Action<DockDragStartingEvent> refuse = e => e.Cancel = true;
        layout.DragStarting += refuse;
        Relayout();
        start = TabCenter(a);
        input.ProcessPointer(Mouse(PointerEventKind.Down, start));
        input.ProcessPointer(Mouse(PointerEventKind.Move, new(start.X, start.Y + 200)));
        Check(!DockLayout.IsDragging, "DragStarting cancels");
        input.ProcessPointer(Mouse(PointerEventKind.Up, new(start.X, start.Y + 200)));
        layout.DragStarting -= refuse;
        a.CanMove = false;
        input.ProcessPointer(Mouse(PointerEventKind.Down, start));
        input.ProcessPointer(Mouse(PointerEventKind.Move, new(start.X, start.Y + 200)));
        Check(!DockLayout.IsDragging, "CanMove=false pins the panel");
        input.ProcessPointer(Mouse(PointerEventKind.Up, new(start.X, start.Y + 200)));
        a.CanMove = true;

        // The tab menu.
        MenuFlyout? menu = null;
        a.Group!.TabMenuOpening += e => menu = e.Menu;
        start = TabCenter(a);
        input.ProcessPointer(Mouse(PointerEventKind.Down, start, PointerButton.Secondary));
        input.ProcessPointer(Mouse(PointerEventKind.Up, start, PointerButton.Secondary));
        var texts = menu?.Items.OfType<MenuItem>().Select(i => i.Text.Replace("&", "")).ToArray() ?? [];
        Check(texts.Contains("Float") && texts.Contains("Close") && texts.Contains("Close Others"), $"Tab menu ({string.Join(", ", texts)})");

        // Active panel tracking.
        DockPanel? active = null;
        layout.ActivePanelChanged += p => active = p;
        b.Activate();
        using (var bitmap = new SKBitmap(10, 10)) { using var canvas = new SKCanvas(bitmap); WidgetRenderer.Render(canvas, root); }
        Check(layout.ActivePanel == b && active == b && b.IsActive && b.Group!.IsActive, "The focused panel is active");
    }

    internal static void Fixes()
    {
        var (input, root, layout) = Host();
        void Relayout() => LayoutEngine.Layout(root, new(1000, 700));
        var doc1 = new DockPanel("One", new Field()) { DefaultPosition = DockPosition.Center };
        var doc2 = new DockPanel("Two", new Field()) { DefaultPosition = DockPosition.Center };
        var doc3 = new DockPanel("Three", new Field()) { DefaultPosition = DockPosition.Center };
        var explorer = new DockPanel("Explorer", new Field()) { DefaultPosition = DockPosition.Left, DefaultSize = 240 };
        var outline = new DockPanel("Outline", new Field()) { DefaultPosition = DockPosition.Left, DefaultSize = 200 };
        layout.Dock(doc1); layout.Dock(doc2); layout.Dock(doc3);
        layout.Dock(explorer, DockPosition.Left);
        Relayout();
        var docs = doc1.Group!;
        docs.RemoveWhenEmpty = false;
        docs.EmptyText = "No documents";

        // A second panel docked at the same edge takes its space from the documents, not from the explorer.
        layout.Dock(outline, DockPosition.Left);
        Relayout();
        Check(Near(explorer.Group!.ActualWidth, 240) && Near(outline.Group!.ActualWidth, 200), $"Edge docks keep tool widths ({explorer.Group.ActualWidth}, {outline.Group.ActualWidth})");

        // A closed tool window that was alone in its group comes back beside its old neighbor with its old size.
        float outlineX = outline.Group.TransformedBounds.X;
        Check(outline.Close() && Splits(layout) == 1, "Closed");
        Relayout();
        layout.Show(outline);
        Relayout();
        Check(Near(outline.Group!.ActualWidth, 200) && Near(outline.Group.TransformedBounds.X, outlineX), $"Show restores place and size ({outline.Group.TransformedBounds.X}, {outline.Group.ActualWidth})");

        // Clicking a tab makes its panel active.
        Point tab = TabCenter(doc1);
        input.ProcessPointer(Mouse(PointerEventKind.Down, tab));
        input.ProcessPointer(Mouse(PointerEventKind.Up, tab));
        using (var bitmap = new SKBitmap(10, 10)) { using var canvas = new SKCanvas(bitmap); WidgetRenderer.Render(canvas, root); }
        Check(layout.ActivePanel == doc1, $"Clicked tab is active ({layout.ActivePanel?.Title})");

        // Closing the focused panel moves focus to the next tab; Ctrl+F4 closes the current panel.
        doc1.Activate();
        Check(doc1.Close() && docs.SelectedPanel is { } next && input.FocusedWidget is { } focused && next.Children.Contains(focused), "Focus follows to the next tab");
        layout.Show(doc1);
        docs.SelectedPanel = doc2;
        input.Focus(docs);
        input.ProcessKey(new(Key.F4, true, KeyModifiers.Control)); input.ProcessKey(new(Key.F4, false, KeyModifiers.Control));
        Check(!doc2.IsOpen, "Ctrl+F4 closes the current panel");
        layout.Show(doc2);

        // Dragging a tab out of its own strip and back in reorders it.
        Relayout();
        Point first = TabCenter(docs.Panels[0]);
        Rect lastTab = docs.ToWindow(docs.GetTabBounds(docs.Panels[^1].tab));
        var moving = docs.Panels[0];
        input.ProcessPointer(Mouse(PointerEventKind.Down, first));
        input.ProcessPointer(Mouse(PointerEventKind.Move, new(first.X, first.Y + 150)));
        Point end = new(lastTab.X + lastTab.Width - 4, lastTab.Y + lastTab.Height / 2);
        input.ProcessPointer(Mouse(PointerEventKind.Move, end));
        Check(DockLayout.CurrentDropTarget is { Position: DockPosition.Center } t && t.Group == docs && t.TabIndex == docs.Panels.Count, $"Own strip target ({DockLayout.CurrentDropTarget})");
        input.ProcessPointer(Mouse(PointerEventKind.Up, end));
        Check(docs.Panels[^1] == moving && moving.Group == docs, "Reordered within its group");

        // A kept document well survives closing every document and a save/restore round trip.
        foreach (var d in docs.Panels.ToList()) d.Close();
        Check(docs.Parent is not null && docs.Panels.Count == 0, "The empty well stays");
        string json = layout.SaveLayout();
        layout.RestoreLayout(json);
        Check(layout.Groups.Any(g => !g.RemoveWhenEmpty && g.Panels.Count == 0 && g.EmptyText == "No documents"), "Restore keeps the empty well");
        layout.Show(doc1);
        Check(doc1.Group is { RemoveWhenEmpty: false }, "Documents return to the well");

        // Malformed data partway through leaves the layout as it was.
        Relayout();
        string before = layout.SaveLayout();
        Throws<System.Text.Json.JsonException>(() => layout.RestoreLayout("{\"root\":{\"type\":\"split\",\"children\":[{\"node\":{\"type\":\"group\",\"panels\":[\"Explorer\"]}},{\"node\":{\"type\":\"group\",\"panels\":[5]}}]}}"));
        Relayout();
        Check(layout.SaveLayout() == before && explorer.IsOpen && doc1.IsOpen, "Failed restore keeps the previous layout");
    }

    internal static void FloatingWindows()
    {
        SwealiumApplication.Run(new() { Width = 900, Height = 600 }, window =>
        {
            var layout = new DockLayout();
            var main = new DockPanel("Main", new Field());
            var tool = new DockPanel("Tool", new Field());
            layout.Dock(main);
            layout.Dock(tool, DockPosition.Right);
            window.Content = layout;
            int frames = 0;
            SwealiumWindow? floating = null;
            DockPanel? pinned = null;
            window.Paint += (_, _) =>
            {
                frames++;
                try
                {
                    if (frames == 2)
                    {
                        Check(tool.Float(), "Float");
                        Check(tool.IsFloating && layout.FloatingLayouts.Count == 1 && tool.DockLayout!.FloatingWindow is { } w && w.Owner == window, "Floating window");
                        floating = tool.DockLayout!.FloatingWindow;
                        Check(!layout.Panels.Contains(tool) && layout.AllPanels.Contains(tool), "Floating panels are not in the main layout's tree");
                        string json = layout.SaveLayout();
                        Check(json.Contains("\"floating\"") && json.Contains("\"Tool\""), "Saved with the floating window");
                    }
                    if (frames == 4)
                    {
                        layout.DockBack(tool);
                        Check(!tool.IsFloating && tool.DockLayout == layout && layout.FloatingLayouts.Count == 0, "DockBack returns it to its group");
                        tool.Float();
                        floating = tool.DockLayout!.FloatingWindow;
                    }
                    if (frames == 6)
                    {
                        // Dropping the floating window onto the main group's left zone (as a managed move would).
                        var gb = main.Group!.TransformedBounds;
                        var target = layout.GetDropTarget(new(gb.X + 12, gb.Y + gb.Height / 2));
                        Check(target is { Position: DockPosition.Left }, $"Target for the floating window ({target})");
                        layout.DockFloating(tool.DockLayout!, target!.Value);
                        Check(tool.DockLayout == layout && layout.FloatingLayouts.Count == 0, "Docked from a floating window");
                        Check(tool.Group != main.Group, "As its own group");
                        tool.Float();
                        floating = tool.DockLayout!.FloatingWindow;
                    }
                    if (frames == 8)
                    {
                        floating!.RequestClose();
                        pinned = new DockPanel("Pinned", new Field()) { CanClose = false };
                        layout.Dock(pinned, DockPosition.Bottom);
                        Check(pinned.Float(), "Float the pinned panel");
                        pinned.DockLayout!.FloatingWindow!.RequestClose();
                    }
                    if (frames == 12)
                    {
                        Check(floating!.IsDisposed && !tool.IsOpen && layout.ClosedPanels.Contains(tool), "Closing a floating window closes its panels");
                        layout.Show(tool);
                        Check(tool.IsOpen && !tool.IsFloating, "Show docks it again");
                        Check(pinned!.IsOpen && !pinned.IsFloating && layout.FloatingLayouts.Count == 0, "A panel that cannot close docks back when its window closes");
                        window.RequestClose();
                    }
                }
                catch { window.RequestClose(); throw; }
            };
        });
    }
}
