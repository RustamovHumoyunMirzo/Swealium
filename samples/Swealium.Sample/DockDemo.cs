using Swealium;
using Swealium.Graphics;
using Swealium.Input;
using Swealium.UI;

/// <summary>
/// An IDE-style docking workspace built from DockLayout, DockSplit, DockGroup and DockPanel: drag tabs to rearrange,
/// drop on the guides or zones, drag a tab out of the window to float it, double-click a tab to float or re-dock it,
/// right-click a tab for docking commands, and use View to reopen closed panels and Layout to save and restore.
/// Run with --dock-demo; add --smoke-test to verify and exit.
/// </summary>
internal static class DockDemo
{
    internal sealed class Parts
    {
        public required Widget Root;
        public required DockLayout Layout;
        public required DockPanel Explorer, Program, Readme, Output, Problems, Properties;
        public required DockGroup Documents;
        public required Text Status;
    }

    private static readonly TextStyle Body = new() { Foreground = new(60, 68, 82), FontSize = 13 };
    private static readonly TextStyle Code = new() { Foreground = new(40, 46, 60), FontSize = 13, FontFamily = "Consolas" };

    private static Widget Lines(TextStyle style, params string[] lines)
    {
        var column = new Container { Padding = new(14, 10), Gap = 6 };
        foreach (var line in lines) column.Children.Add(new Text { Content = line, Style = style });
        var scroll = new ScrollContainer();
        scroll.Children.Add(column);
        return scroll;
    }

    internal static Parts Build()
    {
        var status = new Text { Content = "Drag a tab onto the guides, double-click a tab to float it, or right-click it for more.", Style = Body };
        void Say(string text) => status.Content = text;

        var explorer = new DockPanel("Explorer", Lines(Body, "📁 src", "    📄 Program.cs", "    📄 DockLayout.cs", "📁 docs", "📄 README.md"))
            { IconText = "📁", DefaultPosition = DockPosition.Left, DefaultSize = 240, CanClose = true };
        var program = new DockPanel("Program.cs", Lines(Code, "using Swealium.UI;", "", "var layout = new DockLayout();", "layout.Dock(editor);", "layout.Dock(explorer, DockPosition.Left);", "layout.Dock(output, DockPosition.Bottom);"))
            { DefaultPosition = DockPosition.Center };
        var readme = new DockPanel("README.md", Lines(Body, "# Docking", "", "Panels live in groups, groups in splits, splits in a layout.", "Every piece is a widget you can style or subclass."))
            { DefaultPosition = DockPosition.Center };
        var output = new DockPanel("Output", Lines(Code, "Build started…", "Restored 3 packages.", "Build succeeded: 0 warnings, 0 errors."))
            { DefaultPosition = DockPosition.Bottom, DefaultSize = 170 };
        var problems = new DockPanel("Problems", Lines(Body, "No problems found."))
            { DefaultPosition = DockPosition.Bottom, DefaultSize = 170 };
        var properties = new DockPanel("Properties", Lines(Body, "DropMode: GuidesAndZones", "CanFloat: true", "TearOffOnLeave: true"))
            { DefaultPosition = DockPosition.Right, DefaultSize = 250 };
        var outline = new DockPanel("Outline", Lines(Body, "class DockDemo", "    Build()", "    Run()"))
            { DefaultPosition = DockPosition.Right, DefaultSize = 250, Id = "outline" };

        // A starting arrangement built by hand: [Explorer | [Documents / Output+Problems] | Properties+Outline].
        var documents = new DockGroup(program, readme) { RemoveWhenEmpty = false, EmptyText = "No open documents" };
        var bottom = new DockGroup(output, problems);
        var center = new DockSplit(Orientation.Vertical, documents, bottom);
        center.Panes[1].Length = GridLength.Fixed(170);
        var left = new DockGroup(explorer);
        var right = new DockGroup(properties, outline);
        var columns = new DockSplit(Orientation.Horizontal, left, center, right);
        columns.Panes[0].Length = GridLength.Fixed(240);
        columns.Panes[2].Length = GridLength.Fixed(250);
        // Weight makes the layout take the height the menu bar and status bar leave.
        var layout = new DockLayout(columns) { HeightSizing = SizingMode.Automatic, Weight = 1 };
        layout.PanelClosed += p => Say($"Closed {p.Title}. Reopen it from the View menu.");
        layout.PanelFloated += p => Say($"{p.Title} is floating. Drag its title bar onto the guides to dock it again.");
        layout.PanelDocked += p => Say($"Docked {p.Title}.");
        layout.ActivePanelChanged += p => { if (p is not null) Say($"Active: {p.Title}"); };
        layout.MaximizedChanged += g => Say(g is null ? "Restored." : $"{g.SelectedPanel?.Title} maximized. Press Esc, {layout.MaximizeGesture} or the strip button to restore.");

        // Menu bar: View toggles each panel, Layout saves and restores.
        var bar = new MenuBar { WidthSizing = SizingMode.Fill };
        var view = bar.Add("&View");
        var all = new[] { explorer, program, readme, output, problems, properties, outline };
        var toggles = new List<(ToggleMenuItem Item, DockPanel Panel)>();
        bool syncing = false;
        foreach (var panel in all)
        {
            var item = new ToggleMenuItem(panel.Title, true);
            item.CheckedChanged += () => { if (syncing) return; if (item.IsChecked) layout.Show(panel); else panel.Close(); };
            view.Items.Add(item);
            toggles.Add((item, panel));
        }
        view.Items.AddSeparator();
        DockPanel? Current() => layout.ActivePanel ?? documents.SelectedPanel;
        view.Items.Add("Ma&ximize Active Panel", () => { if (Current() is { } p) layout.ToggleMaximize(p); }, layout.MaximizeGesture);
        view.Items.Add("&Full Screen Active Panel", () => { if (Current() is { } p) layout.ToggleMaximize(p, DockMaximizeMode.FullScreen); }, layout.FullScreenGesture);
        var doubleClickMaximizes = new ToggleMenuItem("&Double-click Maximizes Tabs");
        doubleClickMaximizes.CheckedChanged += () => { foreach (var g in layout.Groups) g.TabDoubleClickAction = doubleClickMaximizes.IsChecked ? DockTabDoubleClickAction.Maximize : DockTabDoubleClickAction.Float; };
        view.Items.Add(doubleClickMaximizes);
        layout.LayoutChanged += () => { syncing = true; foreach (var (item, panel) in toggles) item.IsChecked = panel.IsOpen; syncing = false; };
        string? saved = null;
        string initial = layout.SaveLayout();
        var layoutMenu = bar.Add("&Layout");
        layoutMenu.Items.Add("&Save Layout", () => { saved = layout.SaveLayout(); Say("Layout saved."); }, new KeyGesture(Key.S, KeyModifiers.Control | KeyModifiers.Shift));
        layoutMenu.Items.Add("&Restore Layout", () => { if (saved is not null) { layout.RestoreLayout(saved); Say("Layout restored."); } else Say("Save a layout first."); });
        layoutMenu.Items.Add("Re&set Layout", () => { layout.RestoreLayout(initial); Say("Layout reset."); });
        layoutMenu.Items.AddSeparator();
        var guides = new RadioMenuItem("&Guides and zones", "mode", true);
        guides.CheckedChanged += () => { if (guides.IsChecked) layout.DropMode = DockDropMode.GuidesAndZones; };
        var guidesOnly = new RadioMenuItem("Guides &only", "mode");
        guidesOnly.CheckedChanged += () => { if (guidesOnly.IsChecked) layout.DropMode = DockDropMode.Guides; };
        var zonesOnly = new RadioMenuItem("&Zones only", "mode");
        zonesOnly.CheckedChanged += () => { if (zonesOnly.IsChecked) layout.DropMode = DockDropMode.Zones; };
        layoutMenu.Items.Add(guides); layoutMenu.Items.Add(guidesOnly); layoutMenu.Items.Add(zonesOnly);

        var footer = new Container { Padding = new(12, 6), Background = new(236, 239, 244), WidthSizing = SizingMode.Fill };
        footer.Children.Add(status);
        var root = new Container { Background = new(243, 245, 249) };
        root.Children.Add(bar);
        root.Children.Add(layout);
        root.Children.Add(footer);
        return new Parts { Root = root, Layout = layout, Explorer = explorer, Program = program, Readme = readme, Output = output, Problems = problems, Properties = properties, Documents = documents, Status = status };
    }

    internal static void Run(bool smokeTest)
    {
        SwealiumApplication.Run(new() { Title = "Swealium - docking", Width = 1200, Height = 780 }, window =>
        {
            var parts = Build();
            window.Content = parts.Root;
            if (!smokeTest) return;
            int frames = 0;
            string? json = null;
            window.Paint += (_, _) =>
            {
                frames++;
                var input = window.Input;
                var layout = parts.Layout;
                if (frames == 2)
                {
                    if (parts.Explorer.Group!.ActualWidth != 240) throw new InvalidOperationException("The explorer did not get its width.");
                    json = layout.SaveLayout();
                    // Drag Program.cs's tab into the right zone of the documents group.
                    var group = parts.Documents;
                    Rect tab = group.ToWindow(group.GetTabBounds(group.Items[group.Panels.IndexOf(parts.Program)]));
                    Rect bounds = group.TransformedBounds;
                    Point start = new(tab.X + tab.Width / 2, tab.Y + tab.Height / 2), drop = new(bounds.X + bounds.Width - 20, bounds.Y + bounds.Height / 2);
                    input.ProcessPointer(new(PointerEventKind.Down, start, PointerButton.Primary, clickCount: 1));
                    input.ProcessPointer(new(PointerEventKind.Move, drop));
                    if (DockLayout.CurrentDropTarget is not { Position: DockPosition.Right }) throw new InvalidOperationException("No drop target in the right zone.");
                    input.ProcessPointer(new(PointerEventKind.Up, drop, PointerButton.Primary));
                    if (parts.Program.Group == parts.Documents) throw new InvalidOperationException("Dropping did not split the documents.");
                }
                if (frames == 4)
                {
                    if (!parts.Properties.Float()) throw new InvalidOperationException("Properties did not float.");
                    parts.Output.Close();
                }
                if (frames == 6)
                {
                    if (!parts.Properties.IsFloating || layout.FloatingLayouts.Count != 1) throw new InvalidOperationException("No floating window.");
                    if (parts.Output.IsOpen || !layout.ClosedPanels.Contains(parts.Output)) throw new InvalidOperationException("Output did not close.");
                    layout.RestoreLayout(json!);
                }
                if (frames == 10)
                {
                    if (parts.Properties.IsFloating || !parts.Output.IsOpen || parts.Program.Group != parts.Readme.Group) throw new InvalidOperationException("Restore did not bring the layout back.");
                    // Maximize the documents in the window, then restore with Escape.
                    parts.Program.Activate();
                    input.ProcessKey(new(Key.F12, true, KeyModifiers.Control | KeyModifiers.Shift));
                    if (layout.MaximizedGroup is null || layout.MaximizedGroup != parts.Program.Group) throw new InvalidOperationException("The maximize shortcut did not maximize the documents.");
                }
                if (frames == 12)
                {
                    var bounds = parts.Program.Group!.TransformedBounds;
                    if (bounds.X != 0 || bounds.Y != 0 || bounds.Width != window.ClientSize.Width) throw new InvalidOperationException($"The maximized group does not fill the window ({bounds}).");
                    input.ProcessKey(new(Key.Escape, true));
                    if (layout.IsMaximized) throw new InvalidOperationException("Escape did not restore.");
                }
                if (frames == 14)
                {
                    if (parts.Explorer.Group!.ActualWidth != 240) throw new InvalidOperationException("Restoring changed the layout.");
                    Console.WriteLine("Dock demo verified.");
                    window.RequestClose();
                }
            };
        });
    }
}
