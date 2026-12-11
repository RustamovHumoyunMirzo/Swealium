using System.Globalization;
using SkiaSharp;
using Swealium.Accessibility;
using Swealium.Graphics;
using Swealium.Input;
using Swealium.UI;
namespace Swealium.Tests;

internal static class DataViewTests
{
    private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    private static void Throws<T>(Action action) where T : Exception { try { action(); } catch (T) { return; } throw new InvalidOperationException($"Expected {typeof(T).Name}"); }
    private static PointerEvent Mouse(PointerEventKind kind, Point at, KeyModifiers? modifiers = null, int clicks = 0)
        => new(kind, at, kind is PointerEventKind.Down or PointerEventKind.Up ? PointerButton.Primary : PointerButton.None, modifiers: modifiers, clickCount: clicks);
    private static void Click(InputManager input, Point at, KeyModifiers? modifiers = null, int clicks = 1)
    {
        input.ProcessPointer(Mouse(PointerEventKind.Down, at, modifiers, clicks));
        input.ProcessPointer(Mouse(PointerEventKind.Up, at, modifiers, clicks));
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
    private static SKColor Pixel(Container root, int w, int h, int x, int y)
    {
        using var bitmap = new SKBitmap(w, h);
        using (var canvas = new SKCanvas(bitmap)) { canvas.Clear(SKColors.Black); WidgetRenderer.Render(canvas, root); }
        return bitmap.GetPixel(x, y);
    }

    internal static void SliderRange()
    {
        var slider = new Slider { X = 10, Y = 40, Width = 220, Height = 24, IsRangeEnabled = true, RangeStart = 20, Value = 80, MinimumRange = 10 };
        var (input, root) = Host(240, 100, slider);
        Check(slider.RangeStart == 20 && slider.RangeEnd == 80 && slider.Value == 80, "Range values are kept");
        int changes = 0, startChanges = 0;
        slider.ValueChanged += () => changes++; slider.RangeStartChanged += () => startChanges++;

        // Assigning one end past the other pushes it, keeping MinimumRange, as far as the limits allow.
        slider.RangeStart = 95;
        Check(slider.RangeStart == 90 && slider.Value == 100 && startChanges == 1 && changes == 2, $"Start pushes the end ({slider.RangeStart}–{slider.Value})");
        slider.Value = 5;
        Check(slider.RangeStart == 0 && slider.Value == 10, $"End pushes the start ({slider.RangeStart}–{slider.Value})");
        slider.Value = 80; slider.RangeStart = 20;
        Check(slider.RangeStart == 20 && slider.Value == 80, "Back to 20–80");

        // A press moves the nearer thumb; dragging keeps moving it.
        Rect sb = slider.StartThumbBounds, at = slider.TransformedBounds;
        Point start = new(at.X + sb.X + sb.Width / 2, at.Y + sb.Y + sb.Height / 2);
        input.ProcessPointer(Mouse(PointerEventKind.Down, start));
        Check(slider.ActiveThumb == SliderThumb.Start && slider.IsDragging, "Pressing the start thumb activates it");
        input.ProcessPointer(Mouse(PointerEventKind.Move, new(start.X - 200, start.Y)));
        Check(slider.RangeStart == 0 && slider.Value == 80, "Dragging the start thumb moves only it");
        _ = Pixel(root, 240, 100, 0, 0); // a frame opens the bubble
        Check(slider.IsToolTipOpen && input.OpenPopups[0].Bounds.X < slider.TransformedBounds.X + 30, "The bubble follows the dragged start thumb");
        input.ProcessPointer(Mouse(PointerEventKind.Move, new(start.X + 400, start.Y)));
        Check(slider.RangeStart == 70, $"The start thumb stops at the end thumb minus the gap ({slider.RangeStart})");
        input.ProcessPointer(Mouse(PointerEventKind.Up, new(start.X + 400, start.Y)));
        Check(!slider.IsToolTipOpen, "Release closes the bubble");

        // Clicking the track near the end moves the end thumb.
        slider.RangeStart = 20;
        var origin = slider.TransformedBounds;
        Click(input, new(origin.X + slider.TrackBounds.X + slider.TrackBounds.Width * .95f, origin.Y + 12));
        Check(slider.ActiveThumb == SliderThumb.End && slider.Value >= 94 && slider.RangeStart == 20, $"Track press moves the nearer thumb ({slider.RangeStart}–{slider.Value})");

        // Keyboard: Shift+Tab selects the start thumb, Tab goes back to the end, arrows move the active one.
        input.Focus(slider);
        Tap(input, Key.Tab, KeyModifiers.Shift);
        Check(slider.ActiveThumb == SliderThumb.Start && input.FocusedWidget == slider, "Shift+Tab selects the start thumb inside the slider");
        Tap(input, Key.Right);
        Check(slider.RangeStart == 21, "Arrows move the active thumb");
        Tap(input, Key.Home);
        Check(slider.RangeStart == 0, "Home moves the active thumb to Minimum");
        Tap(input, Key.Tab);
        Check(slider.ActiveThumb == SliderThumb.End && input.FocusedWidget == slider, "Tab returns to the end thumb");

        // The fill sits between the thumbs.
        slider.RangeStart = 40; slider.Value = 60; slider.ActiveThumb = SliderThumb.End;
        LayoutEngine.Layout(root, new(240, 100));
        var o = slider.TransformedBounds; Rect t = slider.TrackBounds;
        int cy = (int)(o.Y + t.Y + t.Height / 2);
        var fill = slider.FillColor;
        SKColor Mid(double v) => Pixel(root, 240, 100, (int)(o.X + t.X + t.Width * v), cy);
        var hf = slider.HoverFillColor; var mid = Mid(.5);
        Check(mid == new SKColor(fill.R, fill.G, fill.B, fill.A) || mid == new SKColor(hf.R, hf.G, hf.B, hf.A), $"Between the thumbs is filled ({mid})");
        var bare = slider.TrackColor;
        Check(Mid(.12) == new SKColor(bare.R, bare.G, bare.B), "Before the start thumb is bare track");
        Check(Mid(.9) == new SKColor(bare.R, bare.G, bare.B), "After the end thumb is bare track");

        // Turning range mode off returns to one thumb from Minimum.
        slider.IsRangeEnabled = false;
        Check(slider.ActiveThumb == SliderThumb.End && slider.StartThumbBounds == default, "Single-thumb mode again");
        slider.Value = 5;
        Check(slider.Value == 5, "Without range mode the start does not limit the value");
        Throws<ArgumentOutOfRangeException>(() => slider.MinimumRange = -1);
    }

    private sealed record Folder(string Name);

    internal static void TreeViewBehavior()
    {
        var tree = new TreeView { X = 0, Y = 0, Width = 240, Height = 180, Padding = new(0) };
        var docs = new TreeViewNode("Documents");
        var work = new TreeViewNode("Work");
        work.Children.Add(new TreeViewNode("Report.docx"));
        work.Children.Add(new TreeViewNode("Budget.xlsx"));
        docs.Children.Add(work);
        docs.Children.Add(new TreeViewNode("Notes.txt"));
        var lazy = new TreeViewNode("Network") { HasUnrealizedChildren = true };
        var music = new TreeViewNode("Music");
        tree.RootNodes.Add(docs); tree.RootNodes.Add(lazy); tree.RootNodes.Add(music);
        var (input, root) = Host(240, 180, tree);

        Check(tree.VisibleNodes.Count == 3 && work.Depth == 1 && work.Children[0].Depth == 2 && ReferenceEquals(work.Parent, docs), "Collapsed roots are the only rows");
        Check(ReferenceEquals(docs.TreeView, tree) && ReferenceEquals(work.Children[0].TreeView, tree), "Nodes know their tree");
        Throws<InvalidOperationException>(() => music.Children.Add(work));
        Throws<InvalidOperationException>(() => work.Children.Add(docs));

        // Chevron click expands; row click selects and invokes.
        int invoked = 0; TreeViewNode? last = null;
        tree.ItemInvoked += n => { invoked++; last = n; };
        Click(input, new(10, 15));
        Check(docs.IsExpanded && tree.VisibleNodes.Count == 5 && invoked == 0, "The chevron toggles without invoking");
        Click(input, new(120, 45));
        Check(ReferenceEquals(tree.SelectedNode, work) && invoked == 1 && ReferenceEquals(last, work) && !work.IsExpanded, "A row click selects and invokes");
        Click(input, new(120, 45), clicks: 2);
        Check(work.IsExpanded && tree.VisibleNodes.Count == 7, "Double-click toggles");

        // Lazy loading through Expanding.
        tree.Expanding += n => { if (n == lazy && n.Children.Count == 0) { n.Children.Add(new TreeViewNode("Server")); n.HasUnrealizedChildren = false; } };
        lazy.IsExpanded = true;
        Check(lazy.Children.Count == 1 && tree.VisibleNodes.Contains(lazy.Children[0]), "Expanding loads children");

        // Keyboard navigation.
        input.Focus(tree);
        tree.SelectedNode = work;
        Tap(input, Key.Down);
        Check(ReferenceEquals(tree.SelectedNode, work.Children[0]), "Down moves into the expanded branch");
        Tap(input, Key.Left);
        Check(ReferenceEquals(tree.SelectedNode, work), "Left on a leaf goes to the parent");
        Tap(input, Key.Left);
        Check(!work.IsExpanded && ReferenceEquals(tree.SelectedNode, work), "Left collapses an expanded node");
        Tap(input, Key.Right);
        Check(work.IsExpanded, "Right expands");
        Tap(input, Key.Right);
        Check(ReferenceEquals(tree.SelectedNode, work.Children[0]), "Right on an expanded node enters the first child");
        Tap(input, Key.End);
        Check(ReferenceEquals(tree.SelectedNode, music), "End selects the last row");
        Tap(input, Key.Home);
        Check(ReferenceEquals(tree.SelectedNode, docs), "Home selects the first row");
        Tap(input, Key.N);
        Check(ReferenceEquals(tree.SelectedNode, docs.Children[1]), "Type-ahead finds the next match");
        Tap(input, Key.Enter);
        Check(ReferenceEquals(last, docs.Children[1]), "Enter invokes");

        // Collapsing an ancestor moves focus to it.
        tree.SelectedNode = work.Children[1];
        docs.IsExpanded = false;
        Check(ReferenceEquals(tree.FocusedNode, docs) && tree.VisibleNodes.Count == 4, "Focus moves to the collapsed node");
        // SelectedNode reveals collapsed nodes.
        tree.SelectedNode = work.Children[1];
        Check(docs.IsExpanded && work.IsExpanded && tree.VisibleNodes.Contains(work.Children[1]), "Selecting a hidden node reveals it");

        // Multiple selection with Ctrl and Shift.
        tree.SelectionMode = TreeViewSelectionMode.Multiple;
        int selectionEvents = 0; tree.SelectionChanged += () => selectionEvents++;
        tree.SelectedNode = docs;
        Click(input, new(150, 15 + 30 * 3), KeyModifiers.Shift); // Budget (row 3)
        Check(tree.SelectedNodes.Count == 4 && ReferenceEquals(tree.SelectedNode, work.Children[1]), $"Shift selects a range ({tree.SelectedNodes.Count})");
        Click(input, new(150, 15 + 30 * 1), KeyModifiers.Control); // Work
        Check(tree.SelectedNodes.Count == 3 && !tree.SelectedNodes.Contains(work), "Ctrl toggles one row");
        tree.SelectionMode = TreeViewSelectionMode.Single;
        Check(tree.SelectedNodes.Count == 1, "Single mode keeps one");

        // Removing nodes prunes the selection.
        tree.SelectedNode = work.Children[0];
        work.Children.RemoveAt(0);
        Check(tree.SelectedNode is null && tree.SelectedNodes.Count == 0, "Removed nodes leave the selection");
        docs.Children.Clear();
        Check(work.Parent is null && work.TreeView is null, "Clear detaches children");
        music.Children.Add(work);
        Check(ReferenceEquals(work.TreeView, tree), "Detached nodes can be reused");

        // Scrolling: a long tree scrolls with the wheel and keeps the focused row visible.
        for (int i = 0; i < 40; i++) music.Children.Add(new TreeViewNode($"Track {i:00}"));
        music.IsExpanded = true;
        LayoutEngine.Layout(root, new(240, 180));
        input.ProcessPointer(new(PointerEventKind.Wheel, new(100, 90), wheelDelta: new(0, -2)));
        Check(tree.ScrollOffset > 0, "Wheel scrolls");
        tree.SelectedNode = music.Children[^1];
        Check(tree.ScrollOffset >= tree.VisibleNodes.Count * tree.RowHeight - 180 - .5f, "Selecting the last row scrolls to it");

        // Pixels: the selected row is tinted.
        tree.ScrollOffset = 0; tree.SelectedNode = docs;
        var sel = tree.SelectedBackground; var inactive = tree.InactiveSelectedBackground!.Value;
        var px = Pixel(root, 240, 180, 200, 15);
        Check(px == new SKColor(sel.R, sel.G, sel.B) || px == new SKColor(inactive.R, inactive.G, inactive.B), $"Selected row is tinted ({px})");

    }

    private sealed class Person(string name, int age, decimal salary)
    {
        public string Name { get; set; } = name;
        public int Age { get; set; } = age;
        public decimal Salary { get; set; } = salary;
    }

    internal static void DataGridBehavior()
    {
        var grid = new DataGrid { X = 0, Y = 0, Width = 400, Height = 200, Padding = new(0), Culture = CultureInfo.InvariantCulture };
        var name = new DataGridColumn("Name", p => ((Person)p).Name, (p, t) => { if (t.Length == 0) return false; ((Person)p).Name = t; return true; }) { Width = 150 };
        var age = new DataGridColumn("Age", p => ((Person)p).Age, (p, t) => { if (!int.TryParse(t, out int v) || v < 0) return false; ((Person)p).Age = v; return true; }) { Width = 100, Alignment = TextAlignment.End };
        var salary = new DataGridColumn("Salary", p => ((Person)p).Salary) { Width = 120, Format = "N0" };
        grid.Columns.Add(name); grid.Columns.Add(age); grid.Columns.Add(salary);
        var ann = new Person("Ann", 34, 52000); var bob = new Person("bob", 28, 61000); var cid = new Person("Cid", 45, 48000); var dee = new Person("Dee", 28, 70000);
        foreach (var p in new[] { ann, bob, cid, dee }) grid.Items.Add(p);
        var (input, root) = Host(400, 200, grid);
        Throws<InvalidOperationException>(() => new DataGrid().Columns.Add(name));
        Check(grid.GetHeaderBounds(age) == new Rect(150, 0, 100, 36), $"Header bounds ({grid.GetHeaderBounds(age)})");
        Check(grid.GetCellBounds(cid, salary) == new Rect(250, 36 + 64, 120, 32), $"Cell bounds ({grid.GetCellBounds(cid, salary)})");

        // Header clicks cycle ascending, descending, unsorted; strings sort case-insensitively; ties stay stable.
        Click(input, Center(grid.GetHeaderBounds(name)));
        Check(grid.SortColumn == name && name.SortDirection == SortDirection.Ascending && grid.VisibleItems.SequenceEqual(new object[] { ann, bob, cid, dee }), "Ascending by name");
        Click(input, Center(grid.GetHeaderBounds(name)));
        Check(grid.VisibleItems.SequenceEqual(new object[] { dee, cid, bob, ann }), "Descending by name");
        Click(input, Center(grid.GetHeaderBounds(name)));
        Check(grid.SortColumn is null && name.SortDirection == SortDirection.None, "Third click clears the sort");
        Click(input, Center(grid.GetHeaderBounds(age)));
        Check(grid.VisibleItems.SequenceEqual(new object[] { bob, dee, ann, cid }), "Numbers sort by value, ties keep item order");
        Check(grid.Items[0] == ann, "Sorting does not reorder Items");
        salary.CanSort = false;
        Click(input, Center(grid.GetHeaderBounds(salary)));
        Check(grid.SortColumn == age, "CanSort=false ignores header clicks");

        // Resizing by dragging a header edge, limited by MinWidth; double-click fits the content.
        name.MinWidth = 60;
        Point edge = new(150, 18);
        input.ProcessPointer(Mouse(PointerEventKind.Down, edge, clicks: 1));
        input.ProcessPointer(Mouse(PointerEventKind.Move, new(190, 18)));
        input.ProcessPointer(Mouse(PointerEventKind.Up, new(190, 18)));
        Check(name.Width == 190 && grid.SortColumn == age, $"Dragging the edge resizes without sorting ({name.Width})");
        input.ProcessPointer(Mouse(PointerEventKind.Down, new(190, 18), clicks: 1));
        input.ProcessPointer(Mouse(PointerEventKind.Move, new(0, 18)));
        input.ProcessPointer(Mouse(PointerEventKind.Up, new(0, 18)));
        Check(name.Width == 60, "MinWidth limits resizing");
        Click(input, new(60, 18), clicks: 2);
        Check(name.Width > 60 && name.Width < 150, $"Double-clicking the edge fits the content ({name.Width})");
        name.Width = 150;
        Throws<ArgumentOutOfRangeException>(() => name.Width = 0);

        // Selection and current cell (view order is by age: bob, dee, ann, cid).
        LayoutEngine.Layout(root, new(400, 200));
        Click(input, Center(grid.GetCellBounds(dee, name)));
        Check(grid.SelectedItem == dee && grid.CurrentItem == dee && grid.CurrentColumn == name && input.FocusedWidget == grid, "Click selects the row and sets the current cell");
        Click(input, Center(grid.GetCellBounds(cid, age)), KeyModifiers.Shift);
        Check(grid.SelectedItems.Count == 3 && grid.SelectedItem == cid, "Shift selects a range in view order");
        Click(input, Center(grid.GetCellBounds(ann, age)), KeyModifiers.Control);
        Check(grid.SelectedItems.Count == 2 && !grid.SelectedItems.Contains(ann), "Ctrl toggles a row");
        Tap(input, Key.A, KeyModifiers.Control);
        Check(grid.SelectedItems.Count == 4, "Ctrl+A selects all");
        grid.SetCurrentCell(bob, name);
        Tap(input, Key.Down); Tap(input, Key.Right);
        Check(grid.CurrentItem == dee && grid.CurrentColumn == age && grid.SelectedItems.Count == 1, "Arrows move the current cell");
        Tap(input, Key.End);
        Check(grid.CurrentColumn == salary, "End goes to the last column");
        Tap(input, Key.Tab);
        Check(grid.CurrentItem == ann && grid.CurrentColumn == name, "Tab wraps to the next row");
        Tap(input, Key.Tab, KeyModifiers.Shift);
        Check(grid.CurrentItem == dee && grid.CurrentColumn == salary, "Shift+Tab wraps back");

        // Editing: F2, Enter commits and moves down; invalid text keeps the editor open.
        grid.SetCurrentCell(dee, age);
        Tap(input, Key.F2);
        Check(grid.IsEditing && grid.Editor.IsVisible && input.FocusedWidget == grid.Editor && grid.Editor.Text == "28", "F2 opens the editor with the value");
        Check(grid.Editor.TransformedBounds == grid.GetCellBounds(dee, age), $"The editor covers the cell ({grid.Editor.TransformedBounds})");
        grid.Editor.Text = "x";
        Tap(input, Key.Enter);
        Check(grid.IsEditing && grid.EditError is not null && grid.Editor.Stroke.Top.Color == grid.InvalidEditBorderColor && dee.Age == 28, "Invalid text is rejected");
        grid.Editor.Text = "29";
        int ended = 0; grid.CellEditEnded += (_, _) => ended++;
        Tap(input, Key.Enter);
        Check(!grid.IsEditing && dee.Age == 29 && ended == 1 && input.FocusedWidget == grid, "Enter commits");
        Check(grid.VisibleItems.SequenceEqual(new object[] { bob, dee, ann, cid }), "The sort is reapplied after an edit");
        Check(grid.CurrentItem == ann, "Enter moves to the next row");
        // Escape cancels; read-only columns do not edit.
        grid.SetCurrentCell(ann, name);
        Tap(input, Key.F2); grid.Editor.Text = "Changed"; Tap(input, Key.Escape);
        Check(!grid.IsEditing && ann.Name == "Ann", "Escape cancels");
        grid.SetCurrentCell(ann, salary);
        Check(!grid.BeginEdit(), "Columns without SetValue are read-only");
        // CellEditEnding can cancel; Tab commits and moves to the next editable cell's position.
        grid.CellEditEnding += e => { if (e.Text == "Nobody") { e.Cancel = true; e.Error = "Reserved"; } };
        grid.SetCurrentCell(ann, name);
        Tap(input, Key.F2); grid.Editor.Text = "Nobody"; Tap(input, Key.Tab);
        Check(grid.IsEditing && grid.EditError == "Reserved", "CellEditEnding cancels");
        grid.Editor.Text = "Anna"; Tap(input, Key.Tab);
        Check(!grid.IsEditing && ann.Name == "Anna" && grid.CurrentColumn == age, "Tab commits and moves right");
        // Double-click edits; clicking elsewhere commits.
        Click(input, Center(grid.GetCellBounds(cid, name)), clicks: 2);
        Check(grid.IsEditing && grid.CurrentItem == cid, "Double-click edits");
        grid.Editor.Text = "Cyd";
        Click(input, Center(grid.GetCellBounds(bob, name)));
        Check(!grid.IsEditing && cid.Name == "Cyd" && grid.SelectedItem == bob, "Clicking another cell commits");
        grid.IsReadOnly = true;
        Check(!grid.BeginEdit() && !name.CanEdit, "IsReadOnly blocks editing");
        grid.IsReadOnly = false;

        // Items changes keep selection consistent.
        grid.SelectedItem = bob;
        grid.Items.Remove(bob);
        Check(grid.SelectedItem is null && grid.CurrentItem is null && grid.VisibleItems.Count == 3, "Removed items leave the selection");
        Throws<ArgumentNullException>(() => grid.Items.Add(null!));

        // Scrolling: many rows and wide columns scroll, and the header stays put.
        for (int i = 0; i < 50; i++) grid.Items.Add(new Person($"P{i:00}", 20 + i, 1000 * i));
        salary.Width = 300;
        LayoutEngine.Layout(root, new(400, 200));
        input.ProcessPointer(new(PointerEventKind.Wheel, new(200, 120), wheelDelta: new(0, -3)));
        Check(grid.VerticalOffset > 0, "Wheel scrolls rows");
        input.ProcessPointer(new(PointerEventKind.Wheel, new(200, 120), wheelDelta: new(0, -3), modifiers: KeyModifiers.Shift));
        Check(grid.HorizontalOffset > 0, "Shift+wheel scrolls columns");
        Check(grid.GetHeaderBounds(name).Y == 0, "The header does not scroll vertically");
        grid.SetCurrentCell(grid.Items[^1], salary);
        Rect last = grid.GetCellBounds(grid.Items[^1], salary);
        Check(last.Y + last.Height <= 200.5f && last.Y >= 36, $"SetCurrentCell scrolls into view ({last})");

        // Pixels: header and the selected row.
        grid.VerticalOffset = 0; grid.HorizontalOffset = 0; grid.SelectedItem = grid.VisibleItems[0]; input.Focus(grid);
        var hb = grid.HeaderBackground; var sb = grid.SelectedRowBackground;
        Check(Pixel(root, 400, 200, 120, 4) == new SKColor(hb.R, hb.G, hb.B), "Header background");
        Check(Pixel(root, 400, 200, 140, 36 + 4) == new SKColor(sb.R, sb.G, sb.B), "Selected row background");

        // An empty grid.
        grid.Items.Clear();
        Check(grid.VisibleItems.Count == 0 && grid.SelectedItems.Count == 0, "Clear empties the grid");
    }

    internal static void Accessibility()
    {
        SwealiumApplication.Run(new() { Width = 500, Height = 500 }, window =>
        {
            var root = new Container();
            var slider = new Slider { IsRangeEnabled = true, RangeStart = 40, Value = 60, MinimumRange = 10 }; slider.Accessibility.Name = "Price";
            var tree = new TreeView(); tree.Accessibility.Name = "Files";
            var folder = new TreeViewNode("Music"); folder.Children.Add(new TreeViewNode("Track 05"));
            tree.RootNodes.Add(folder);
            var grid = new DataGrid { Culture = CultureInfo.InvariantCulture }; grid.Accessibility.Name = "People";
            var col = new DataGridColumn("Name", o => o); grid.Columns.Add(col); grid.Items.Add("Ann");
            root.Children.Add(slider); root.Children.Add(tree); root.Children.Add(grid);
            window.Content = root;
            var nodes = window.Accessibility.CaptureSnapshot().Nodes;
            var s = nodes.Single(n => n.Name == "Price"); var t = nodes.Single(n => n.Name == "Files"); var g = nodes.Single(n => n.Name == "People");
            Check(s.Role == AccessibilityRole.Slider && s.Value == "40 – 60", $"Range accessibility value ({s.Value})");
            Check(window.Accessibility.TryPerform(new(s.Id, AccessibilityAction.SetValue, "10 to 90")) && slider.RangeStart == 10 && slider.Value == 90, "SetValue accepts a range");
            Check(window.Accessibility.TryPerform(new(s.Id, AccessibilityAction.SetValue, "95;99")) && slider.RangeStart == 89 && slider.Value == 99, $"SetValue above the end keeps the gap ({slider.RangeStart}–{slider.Value})");
            Check(t.Role == AccessibilityRole.Tree && window.Accessibility.TryPerform(new(t.Id, AccessibilityAction.SetValue, "track 05")) && tree.SelectedNode == folder.Children[0] && folder.IsExpanded, "Tree SetValue selects and reveals by text");
            grid.SetCurrentCell("Ann", col);
            nodes = window.Accessibility.CaptureSnapshot().Nodes;
            Check(g.Role == AccessibilityRole.Table && nodes.Single(n => n.Name == "People").Value == "Name: Ann", "Table role and current cell value");
            window.Render();
            window.RequestClose();
        });
    }
}
