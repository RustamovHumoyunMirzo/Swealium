using Swealium;
using Swealium.Graphics;
using Swealium.Input;
using Swealium.UI;

/// <summary>
/// An IDE-style layout built from nested splitters (a collapsible explorer and properties panel, and an output panel
/// under the editor), with a gallery of progress bars and rings in the editor area. Run with --splitter-demo; add
/// --smoke-test to verify and exit.
/// </summary>
internal static class SplitterDemo
{
    internal sealed class Parts
    {
        public required Widget Root;
        public required Splitter Columns, Editor;
        public required SplitterPane Explorer, Output, Properties;
        public required ProgressView Upload, Ring, Steps;
        public required Text Status;
    }

    private static readonly Color Ink = new(30, 36, 48);
    private static readonly TextStyle Muted = new() { Foreground = new(90, 98, 114), FontSize = 13 };
    private static readonly TextStyle Heading = new() { Foreground = Ink, FontSize = 13, FontWeight = 700 };

    private static Container Panel(string title, Color background, params Widget[] content)
    {
        var panel = new Container { Background = background, Padding = new(14), Gap = 8 };
        panel.Children.Add(new Text { Content = title.ToUpperInvariant(), Style = Heading });
        foreach (var widget in content) panel.Children.Add(widget);
        return panel;
    }
    private static Text Line(string text) => new() { Content = text, Style = Muted };
    private static Button SmallButton(string text, Action action)
    {
        var button = new Button { Text = text, Padding = new(12, 7), FontSize = 13 };
        button.Click += action;
        return button;
    }

    internal static Parts Build()
    {
        var status = new Text { Content = "Drag a divider, double-click it to reset, or Tab to one and use the arrow keys, Home, End and Enter.", Style = Muted };
        void Say(string text) => status.Content = text;

        // Progress gallery.
        var upload = new ProgressView { Label = "Uploading photos", Description = "12 of 40 files", ShowValueText = true, Value = 30, WidthSizing = SizingMode.Fill };
        var stream = new ProgressView { Label = "Streaming", Description = "The lighter fill is the downloaded buffer", Value = 35, BufferValue = 70, WidthSizing = SizingMode.Fill };
        var steps = new ProgressView { Label = "Setup", Description = "Step 3 of 5", Segments = 5, SegmentGap = 4, BarThickness = 8, Maximum = 5, Value = 3, ShowValueText = true, WidthSizing = SizingMode.Fill };
        steps.ValueTextFormatter = view => $"{view.Value:0}/{view.Maximum:0}";
        var busy = new ProgressView { Label = "Checking for updates", IsIndeterminate = true, BarThickness = 4, WidthSizing = SizingMode.Fill };
        var paused = new ProgressView { Label = "Paused", Value = 55, State = ProgressState.Paused, WidthSizing = SizingMode.Fill };
        var failed = new ProgressView { Label = "Failed", Value = 80, State = ProgressState.Error, Description = "The connection was lost", WidthSizing = SizingMode.Fill };
        var gradient = new ProgressView { Label = "Gradient", Value = 72, BarThickness = 10, IndicatorColor = Gradient.Horizontal(new Color(91, 141, 239), new Color(168, 85, 247)), ShowValueText = true, WidthSizing = SizingMode.Fill };
        var bars = new Container { Gap = 18, WidthSizing = SizingMode.Fill };
        foreach (var bar in new[] { upload, stream, steps, busy, paused, failed, gradient }) bars.Children.Add(bar);

        var ring = new ProgressView(ProgressViewMode.Ring) { Value = 30, RingDiameter = 64, RingThickness = 6, ShowValueText = true, Label = "Backup", Description = "In progress" };
        var spinner = new ProgressView(ProgressViewMode.Ring) { IsIndeterminate = true, RingDiameter = 32, RingThickness = 3, Label = "Loading…" };
        var stepRing = new ProgressView(ProgressViewMode.Ring) { Segments = 8, SegmentGap = 5, RingDiameter = 64, RingThickness = 8, Maximum = 8, Value = 5, ShowValueText = true, Label = "Daily goal" };
        stepRing.ValueTextFormatter = view => $"{view.Value:0}/8";
        var done = new ProgressView(ProgressViewMode.Ring) { Value = 100, State = ProgressState.Success, RingDiameter = 64, RingThickness = 6, ShowValueText = true, Label = "Synced",
            IndicatorColor = Gradient.Sweep(new(.5f, .5f), [new(0, new Color(16, 124, 16)), new(1, new Color(80, 200, 120))]) };
        done.ValueTextFormatter = _ => "✓";
        var rings = new WrapContainer { Gap = 28, LineGap = 20, WidthSizing = SizingMode.Fill };
        foreach (var r in new[] { ring, spinner, stepRing, done }) rings.Children.Add(r);

        var controls = new Container { Layout = LayoutMode.Horizontal, Gap = 8 };
        controls.Children.Add(SmallButton("+10%", () => { upload.Value += 10; ring.Value += 10; Say($"Upload at {upload.Value:0}%"); }));
        controls.Children.Add(SmallButton("Reset", () => { upload.Value = 0; ring.Value = 0; Say("Progress reset."); }));
        controls.Children.Add(SmallButton("Next step", () => { steps.Value = steps.Value >= 5 ? 0 : steps.Value + 1; stepRing.Value = stepRing.Value >= 8 ? 0 : stepRing.Value + 1; }));
        controls.Children.Add(SmallButton("Toggle busy", () => { busy.IsIndeterminate = !busy.IsIndeterminate; spinner.IsIndeterminate = busy.IsIndeterminate; busy.Value = 100; spinner.Value = 100; }));
        upload.Completed += () => Say("Upload complete.");

        var gallery = new Container { Padding = new(24), Gap = 24, Background = Color.White };
        gallery.Children.Add(new Text { Content = "ProgressView", Style = new() { Foreground = Ink, FontSize = 22, FontWeight = 700 } });
        gallery.Children.Add(controls);
        gallery.Children.Add(bars);
        gallery.Children.Add(rings);
        var scroll = new ScrollContainer { Background = Color.White };
        scroll.Children.Add(gallery);

        // Output panel under the editor.
        var output = Panel("Output", new(248, 249, 252), Line("Build started…"), Line("Restored 3 packages."), Line("Build succeeded: 0 warnings, 0 errors."));
        var editor = new Splitter { Orientation = Orientation.Vertical };
        editor.Panes.Add(scroll);
        var outputPane = editor.Panes.Add(output, GridLength.Fixed(150));
        outputPane.MinSize = 80; outputPane.IsCollapsible = true;

        // Explorer | editor | properties.
        var explorer = Panel("Explorer", new(244, 246, 250), Line("📁 src"), Line("    📄 Splitter.cs"), Line("    📄 ProgressView.cs"), Line("📁 docs"), Line("📄 README.md"));
        var properties = Panel("Properties", new(244, 246, 250), Line("Orientation: Horizontal"), Line("DividerThickness: 6"), Line("IsLiveResize: true"),
            Line("Collapse a side panel by dragging it small, pressing Enter on its divider, or with the buttons below."));
        var columns = new Splitter { HeightSizing = SizingMode.Fill, WidthSizing = SizingMode.Fill };
        var explorerPane = columns.Panes.Add(explorer, GridLength.Fixed(220));
        explorerPane.MinSize = 140; explorerPane.IsCollapsible = true;
        columns.Panes.Add(editor);
        var propertiesPane = columns.Panes.Add(properties, GridLength.Fixed(250));
        propertiesPane.MinSize = 160; propertiesPane.IsCollapsible = true;
        properties.Children.Add(SmallButton("Toggle explorer", () => columns.ToggleCollapse(explorerPane)));
        properties.Children.Add(SmallButton("Toggle output", () => editor.ToggleCollapse(outputPane)));
        properties.Children.Add(SmallButton("Reset layout", () => { columns.ResetSizes(); editor.ResetSizes(); }));
        columns.PaneCollapsed += pane => Say($"{(pane == explorerPane ? "Explorer" : "Properties")} collapsed. Drag its edge or press Enter on the divider to bring it back.");
        columns.ResizeCompleted += e => { if (!e.IsCanceled) Say($"Sizes: {string.Join(" | ", columns.GetSizes().Select(s => s.ToString("0")))}"); };

        var bottom = new Container { Padding = new(14, 8), Background = new(236, 239, 244), WidthSizing = SizingMode.Fill };
        bottom.Children.Add(status);
        var root = new Container { Background = new(243, 245, 249) };
        root.Children.Add(columns);
        root.Children.Add(bottom);
        return new Parts { Root = root, Columns = columns, Editor = editor, Explorer = explorerPane, Output = outputPane, Properties = propertiesPane, Upload = upload, Ring = ring, Steps = steps, Status = status };
    }

    internal static void Run(bool smokeTest)
    {
        SwealiumApplication.Run(new() { Title = "Swealium - splitters and progress", Width = 1200, Height = 780 }, window =>
        {
            var parts = Build();
            window.Content = parts.Root;
            if (!smokeTest) return;
            int frames = 0;
            float before = 0;
            window.Paint += (_, _) =>
            {
                frames++;
                var input = window.Input;
                var columns = parts.Columns;
                if (frames == 2)
                {
                    if (parts.Explorer.ActualSize != 220 || parts.Properties.ActualSize != 250) throw new InvalidOperationException("Fixed panes did not get their sizes.");
                    if (parts.Output.ActualSize != 150) throw new InvalidOperationException("The output panel did not get its size.");
                    // Drag the explorer's divider 60 pixels right with the mouse.
                    Rect band = columns.ToWindow(columns.GetDividerBounds(0));
                    Point grab = new(band.X + band.Width / 2, band.Y + 200);
                    before = parts.Explorer.ActualSize;
                    input.ProcessPointer(new(PointerEventKind.Down, grab, PointerButton.Primary, clickCount: 1));
                    input.ProcessPointer(new(PointerEventKind.Move, new(grab.X + 60, grab.Y), PointerButton.None));
                    input.ProcessPointer(new(PointerEventKind.Up, new(grab.X + 60, grab.Y), PointerButton.Primary));
                }
                if (frames == 4)
                {
                    if (parts.Explorer.ActualSize != before + 60) throw new InvalidOperationException($"Dragging moved the divider to {parts.Explorer.ActualSize}.");
                    // Keyboard: the focused divider collapses the explorer with Home.
                    input.Focus(null);
                    input.ProcessKey(new(Key.Tab, true)); input.ProcessKey(new(Key.Tab, false));
                    for (int i = 0; i < 50 && input.FocusedWidget is { } f && f.Parent != columns; i++) { input.ProcessKey(new(Key.Tab, true)); input.ProcessKey(new(Key.Tab, false)); }
                    input.ProcessKey(new(Key.Home, true)); input.ProcessKey(new(Key.Home, false));
                    parts.Editor.Collapse(parts.Output);
                    for (int i = 0; i < 8; i++) parts.Upload.Value += 10;
                }
                if (frames == 6)
                {
                    if (!parts.Explorer.IsCollapsed || parts.Explorer.ActualSize != 0) throw new InvalidOperationException("Home on the divider did not collapse the explorer.");
                    if (!parts.Output.IsCollapsed) throw new InvalidOperationException("The output panel did not collapse.");
                    if (parts.Upload.Value != 100) throw new InvalidOperationException("The upload did not complete.");
                    columns.Expand(parts.Explorer);
                    parts.Editor.Expand(parts.Output);
                }
                if (frames == 30)
                {
                    if (parts.Explorer.ActualSize != before + 60 || parts.Output.ActualSize != 150) throw new InvalidOperationException("Panes did not return to their remembered sizes.");
                    Console.WriteLine("Splitter demo verified.");
                    window.RequestClose();
                }
            };
        });
    }
}
