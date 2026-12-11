using Swealium;
using Swealium.Graphics;
using Swealium.Input;
using Swealium.UI;

/// <summary>
/// Custom window chrome and docking: a borderless window with a TitleBar (and a menu bar inside it), toolbar buttons
/// with tooltips, an in-window ContentDialog and a native dialog window, and a "Properties" panel that tears off into
/// its own window when its header is dragged and docks back when dropped on the dock zone. Run with --window-demo; add
/// --smoke-test to verify and exit.
/// </summary>
internal static class WindowDemo
{
    private static readonly Color Ink = new(30, 36, 48), Accent = new(52, 89, 160);
    private static readonly TextStyle Muted = new() { Foreground = new(90, 98, 114), FontSize = 14 };

    /// <summary>A panel that lives either in the main window's dock or in its own floating window.</summary>
    internal sealed class DockablePanel
    {
        public required Container Panel;
        public required WindowDragHandle Header;
        public required Container Dock;
        public required Container DockZone;
        public SwealiumWindow? Floating;
        public bool IsDocked => Panel.Parent == Dock;
    }
    internal sealed class Parts
    {
        public required Widget Root;
        public required TitleBar TitleBar;
        public required ContentDialog Dialog;
        public required DockablePanel Properties;
        public required Text Status;
        public required Button DialogButton;
    }

    internal static Parts Build(SwealiumWindow? window)
    {
        var root = new Container { Background = new(243, 245, 249) };
        var status = new Text { Content = "Drag the title bar to move the window. Drag the Properties header to tear it off.", Style = Muted };

        // Title bar with an icon, a menu bar inside it, and caption buttons.
        var titleBar = new TitleBar { Title = "Swealium Studio", IconText = "◆", WidthSizing = SizingMode.Fill, Height = 36, Background = Color.White, InactiveBackground = new(248, 249, 251) };
        var menu = new MenuBar { Background = Color.Transparent, BorderThickness = 0, Height = 30 };
        var file = menu.Add("&File");
        file.Items.Add("&New", () => status.Content = "New", new KeyGesture(Key.N, KeyModifiers.Control));
        file.Items.AddSeparator();
        file.Items.Add("E&xit", () => window?.RequestClose());
        menu.Add("&Window").Items.Add("&Reset Layout", () => status.Content = "Layout reset");
        titleBar.Children.Add(menu);
        root.Children.Add(titleBar);

        var body = new Container { Layout = LayoutMode.Horizontal, Weight = 1, Gap = 0 };
        root.Children.Add(body);
        var main = new Container { Padding = new(24), Gap = 14, Weight = 1 };
        body.Children.Add(main);
        main.Children.Add(new Text { Content = "Windows, dialogs and tooltips", Style = new() { FontSize = 27, Foreground = Ink } });
        main.Children.Add(status);

        // Toolbar with tooltips in several styles.
        var toolbar = new Container { Layout = LayoutMode.Horizontal, Gap = 8 };
        Button Tool(string text, ToolTip tip) { var b = new Button { Text = text, WidthSizing = SizingMode.Content, ToolTip = tip }; toolbar.Children.Add(b); return b; }
        Tool("Save", "Save the document (Ctrl+S)");
        Tool("Share", new ToolTip("Send a link to this document") { Placement = ToolTipPlacement.Bottom, ShowArrow = true });
        Tool("Light", new ToolTip("A light tooltip with a border") { Background = Color.White, TextStyle = new() { FontSize = 13, Foreground = Ink }, BorderColor = new(214, 219, 228), BorderThickness = 1, Placement = ToolTipPlacement.Top, ShowArrow = true });
        var rich = new Container { Gap = 4 };
        rich.Children.Add(new Text { Content = "Rich tooltip", Style = new() { FontSize = 14, FontWeight = 600, Foreground = Color.White } });
        rich.Children.Add(new Text { Content = "Tooltips can host any widget, not only text.", Style = new() { FontSize = 12, Foreground = new(200, 206, 216) } });
        Tool("Rich", new ToolTip { Content = rich, Placement = ToolTipPlacement.Right, ShowArrow = true, InitialShowDelay = TimeSpan.FromMilliseconds(200) });
        main.Children.Add(toolbar);

        // Dialogs.
        var name = new TextBox { Placeholder = "Project name", WidthSizing = SizingMode.Fill };
        var form = new Container { Gap = 8 };
        form.Children.Add(new Text { Content = "Projects are saved to your documents folder.", Style = Muted });
        form.Children.Add(name);
        var dialog = new ContentDialog { Title = "New project", Content = form, PrimaryButtonText = "Create", CloseButtonText = "Cancel" };
        dialog.ButtonClick += e => { if (e.Button == ContentDialogButton.Primary && name.Text.Trim().Length == 0) { e.Cancel = true; status.Content = "Type a name first."; } };
        var buttons = new Container { Layout = LayoutMode.Horizontal, Gap = 8 };
        var showDialog = new Button { Text = "In-window dialog", WidthSizing = SizingMode.Content, ToolTip = "A modal ContentDialog drawn inside this window" };
        showDialog.Click += async () => { var result = await dialog.ShowAsync(showDialog); status.Content = $"Dialog result: {result}" + (result == DialogResult.Ok ? $" ({name.Text})" : ""); };
        buttons.Children.Add(showDialog);
        if (window is not null)
        {
            var native = new Button { Text = "Native dialog window", WidthSizing = SizingMode.Content, ToolTip = "A separate modal window, centered on this one" };
            native.Click += async () =>
            {
                var result = await window.ShowDialogAsync(new() { Title = "Preferences", Width = 360, Height = 180, Resizable = false, Background = Color.White }, d =>
                {
                    var content = new Container { Padding = new(20), Gap = 12 };
                    content.Children.Add(new Text { Content = "This dialog is its own window.", Style = new() { FontSize = 15, Foreground = Ink } });
                    var ok = new Button { Text = "OK", WidthSizing = SizingMode.Content };
                    ok.Click += () => d.CloseDialog(DialogResult.Ok);
                    content.Children.Add(ok);
                    d.Content = content;
                });
                status.Content = $"Native dialog result: {result}";
            };
            buttons.Children.Add(native);
        }
        main.Children.Add(buttons);

        // Docking: a dock column with a drop zone, and a Properties panel with a managed drag handle.
        var dock = new Container { Width = 260, Background = new(236, 239, 245), Padding = new(8), Gap = 8 };
        var zone = new Container { Height = 0, Background = new(52, 89, 160, 40), Radii = new(8) };
        dock.Children.Add(zone);
        body.Children.Add(dock);
        var header = new WindowDragHandle { Mode = WindowDragMode.Managed, Height = 34, WidthSizing = SizingMode.Fill, Background = new(222, 228, 240), Radii = new(6), Padding = new(10, 0), VerticalContentAlignment = Alignment.Center, ToolTip = "Drag to tear off; drop on the dock to dock again" };
        header.Children.Add(new Text { Content = "⠿  Properties", Style = new() { FontSize = 14, FontWeight = 600, Foreground = Ink } });
        var panel = new Container { Gap = 8, Background = Color.White, Radii = new(8), Padding = new(0, 0, 0, 10), WidthSizing = SizingMode.Fill };
        panel.Children.Add(header);
        foreach (var (label, value) in new[] { ("Name", "Button1"), ("Width", "120"), ("Height", "36") })
        {
            var row = new Container { Layout = LayoutMode.Horizontal, Gap = 8, Padding = new(10, 0), VerticalContentAlignment = Alignment.Center };
            row.Children.Add(new Text { Content = label, Style = Muted, Width = 60 });
            row.Children.Add(new TextBox { Text = value, Weight = 1 });
            panel.Children.Add(row);
        }
        dock.Children.Add(panel);
        var properties = new DockablePanel { Panel = panel, Header = header, Dock = dock, DockZone = zone };
        if (window is not null)
        {
            header.DragStarting += e =>
            {
                if (!properties.IsDocked) return; // a floating panel's header moves its own window
                e.Cancel = true;
                Float(window, properties, ToWindowPoint(header, e.Position), status);
            };
        }
        return new Parts { Root = root, TitleBar = titleBar, Dialog = dialog, Properties = properties, Status = status, DialogButton = showDialog };
    }
    private static Point ToWindowPoint(Widget widget, Point local) => widget.ToWindow(local);

    /// <summary>Moves the panel into a new borderless window under the pointer and keeps dragging it.</summary>
    internal static SwealiumWindow Float(SwealiumWindow main, DockablePanel p, Point grabInMain, Text status)
    {
        var bounds = p.Panel.TransformedBounds;
        p.Dock.Children.Remove(p.Panel);
        var screen = main.PointToScreen(new(bounds.X, bounds.Y));
        var floating = main.CreateChild(new() { Title = "Properties", Width = (int)bounds.Width, Height = (int)Math.Max(bounds.Height, 160), Borderless = true, Background = Color.White, Position = new((int)screen.X, (int)screen.Y), ShowInTaskbar = false });
        floating.Content = p.Panel;
        p.Floating = floating;
        status.Content = "Floating. Drop the panel on the dock to dock it again.";
        floating.Moving += e => p.DockZone.Height = IsOverDock(main, p, e) ? 60 : 0;
        floating.MoveCompleted += e =>
        {
            p.DockZone.Height = 0;
            if (!e.IsCancelled && IsOverDock(main, p, e)) DockBack(p, status);
        };
        floating.BeginMove(new(grabInMain.X - bounds.X, grabInMain.Y - bounds.Y));
        return floating;
    }
    private static bool IsOverDock(SwealiumWindow main, DockablePanel p, WindowMoveEvent e) =>
        e.TargetWindow == main && p.Dock.TransformedBounds.Contains(e.TargetPoint);
    /// <summary>Puts a floating panel back into the dock and closes its window.</summary>
    internal static void DockBack(DockablePanel p, Text status)
    {
        if (p.Floating is not { } floating) return;
        floating.Content = null;
        p.Dock.Children.Add(p.Panel);
        p.Floating = null;
        floating.RequestClose();
        status.Content = "Docked.";
    }

    internal static void Run(bool smokeTest)
    {
        SwealiumApplication.Run(new() { Title = "Swealium Studio", Width = 1000, Height = 680, Borderless = true, Background = new(243, 245, 249) }, window =>
        {
            var parts = Build(window);
            window.Content = parts.Root;
            if (!smokeTest) return;
            int frames = 0;
            Task<DialogResult>? pending = null;
            window.Paint += (_, _) =>
            {
                frames++;
                if (frames == 2)
                {
                    var bar = parts.TitleBar.TransformedBounds;
                    var region = window.HitTestRegion(new(bar.X + 240, bar.Y + bar.Height / 2));
                    if (region != (window.SupportsNativeHitTest ? WindowHitRegion.Caption : WindowHitRegion.Client)) throw new InvalidOperationException($"Title bar region: {region}");
                    parts.Dialog.IsAnimated = false;
                    pending = parts.Dialog.ShowAsync(parts.DialogButton);
                }
                if (frames == 4)
                {
                    if (!parts.Dialog.IsOpen || window.Input.Focus(parts.DialogButton)) throw new InvalidOperationException("The dialog is not modal.");
                    window.Input.ProcessKey(new(Key.Escape, true));
                    if (pending is not { IsCompleted: true } || pending.Result != DialogResult.Cancel) throw new InvalidOperationException("Escape did not close the dialog.");
                    var header = parts.Properties.Header.TransformedBounds;
                    Float(window, parts.Properties, new(header.X + 10, header.Y + 10), parts.Status);
                }
                if (frames == 6)
                {
                    if (parts.Properties.IsDocked || parts.Properties.Floating is null) throw new InvalidOperationException("Tear-off failed.");
                    DockBack(parts.Properties, parts.Status);
                }
                if (frames == 8)
                {
                    if (!parts.Properties.IsDocked || SwealiumApplication.Windows.Count != 1) throw new InvalidOperationException("Docking back failed.");
                    Console.WriteLine("Window demo verified.");
                    window.RequestClose();
                }
            };
        });
    }
}
