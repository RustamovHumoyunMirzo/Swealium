using Swealium;
using Swealium.Graphics;
using Swealium.Input;
using Swealium.UI;

/// <summary>
/// A menu bar with access keys (Alt+F, Alt tap, F10), shortcuts, check and radio items, submenus, icons and descriptions;
/// a context menu; drop-down and split menu buttons; and accordions in three variants. Run with --menu-demo; add
/// --smoke-test to verify and exit.
/// </summary>
internal static class MenuDemo
{
    internal sealed class Parts
    {
        public required Widget Root;
        public required MenuBar Bar;
        public required MenuItem File;
        public required ToggleMenuItem WordWrap;
        public required Accordion Faq, Settings;
        public required Text Status;
    }

    internal static Parts Build(Action? close = null)
    {
        var ink = new Color(30, 36, 48);
        var muted = new TextStyle { Foreground = new(90, 98, 114), FontSize = 14 };
        var root = new Container { Background = new(243, 245, 249), Gap = 0 };
        var status = new Text { Content = "Press Alt to see the access keys, Alt+F to open File, or right-click the editor.", Style = muted };
        void Say(string text) => status.Content = text;

        // Menu bar.
        var bar = new MenuBar { WidthSizing = SizingMode.Fill };
        bar.ItemInvoked += item => Say($"Invoked “{item.DisplayText}”");
        var file = bar.Add("&File");
        file.Items.Add(new MenuItem("&New", null) { IconText = "📄", Shortcut = new(Key.N, KeyModifiers.Control) });
        file.Items.Add(new MenuItem("&Open...", null) { IconText = "📂", Shortcut = new(Key.O, KeyModifiers.Control) });
        var recent = new MenuItem("Open &Recent");
        foreach (var name in new[] { "&1 Report.md", "&2 Budget.xlsx", "&3 Notes.txt" }) recent.Items.Add(name);
        recent.Items.AddSeparator();
        recent.Items.Add("&Clear Recently Opened");
        file.Items.Add(recent);
        file.Items.AddSeparator();
        file.Items.Add(new MenuItem("&Save", null) { IconText = "💾", Shortcut = new(Key.S, KeyModifiers.Control) });
        file.Items.Add(new MenuItem("Save &As...", null) { Shortcut = new(Key.S, KeyModifiers.Control | KeyModifiers.Shift) });
        file.Items.AddSeparator();
        file.Items.Add("E&xit", close, new KeyGesture(Key.Q, KeyModifiers.Control));

        var edit = bar.Add("&Edit");
        edit.Items.Add("&Undo", null, new KeyGesture(Key.Z, KeyModifiers.Control));
        edit.Items.Add(new MenuItem("&Redo", null) { Shortcut = new(Key.Y, KeyModifiers.Control), IsEnabled = false });
        edit.Items.AddSeparator();
        edit.Items.Add("Cu&t", null, new KeyGesture(Key.X, KeyModifiers.Control | KeyModifiers.Shift));
        edit.Items.Add("&Copy", null, new KeyGesture(Key.C, KeyModifiers.Control | KeyModifiers.Shift));
        edit.Items.Add("&Paste", null, new KeyGesture(Key.V, KeyModifiers.Control | KeyModifiers.Shift));
        edit.Items.AddSeparator();
        edit.Items.Add(new MenuItem("&Find...", null) { Description = "Search in this document", IconText = "🔍" });

        var view = bar.Add("&View");
        view.Items.Add(new MenuHeader("Show"));
        var wrap = new ToggleMenuItem("&Word Wrap", true) { Shortcut = new(Key.W, KeyModifiers.Alt | KeyModifiers.Shift) };
        view.Items.Add(wrap);
        view.Items.Add(new ToggleMenuItem("&Status Bar", true));
        view.Items.Add(new ToggleMenuItem("&Line Numbers"));
        view.Items.Add(new MenuHeader("Zoom"));
        foreach (var (text, on) in new[] { ("&75%", false), ("&100%", true), ("12&5%", false) }) view.Items.Add(new RadioMenuItem(text, "zoom", on));
        view.Items.AddSeparator();
        var theme = new MenuItem("&Theme");
        foreach (var (text, on) in new[] { ("&Light", true), ("&Dark", false), ("&System", false) }) theme.Items.Add(new RadioMenuItem(text, "theme", on));
        view.Items.Add(theme);
        bar.Add("&Help").Items.Add("&About Swealium", () => Say("Swealium menus: access keys, shortcuts, submenus and more."));
        root.Children.Add(bar);

        var body = new Container { Padding = new(24), Gap = 14, Weight = 1 };
        root.Children.Add(body);
        body.Children.Add(new Text { Content = "Menus and accordions", Style = new() { FontSize = 27, Foreground = ink } });
        body.Children.Add(status);

        // Editor with a context menu, and menu buttons.
        var row = new Container { Layout = LayoutMode.Horizontal, Gap = 14, Weight = 1 };
        body.Children.Add(row);
        var left = new Container { Gap = 10, Weight = 1 };
        row.Children.Add(left);
        var editor = new TextBox { Text = "Right-click here, or press Shift+F10 or the Menu key.", WidthSizing = SizingMode.Fill, Height = 120 };
        // Window modal, like a native context menu: while it is open the title bar, window buttons and close requests
        // are blocked, and pressing them (or anywhere outside) only closes the menu.
        var context = new MenuFlyout { Modality = PopupModality.WindowModal };
        context.Items.Add(new MenuHeader("Clipboard"));
        context.Items.Add(new MenuItem("Cu&t", null) { IconText = "✂", Shortcut = new(Key.X, KeyModifiers.Control) });
        context.Items.Add(new MenuItem("&Copy", null) { IconText = "⧉", Shortcut = new(Key.C, KeyModifiers.Control) });
        context.Items.Add(new MenuItem("&Paste", null) { IconText = "📋", Shortcut = new(Key.V, KeyModifiers.Control) });
        context.Items.AddSeparator();
        var format = new MenuItem("&Format");
        format.Items.Add(new ToggleMenuItem("&Bold"));
        format.Items.Add(new ToggleMenuItem("&Italic"));
        format.Items.Add(new ToggleMenuItem("&Underline"));
        context.Items.Add(format);
        context.Items.Add("Select &All");
        context.ItemInvoked += item => Say($"Context menu: “{item.DisplayText}”");
        editor.ContextFlyout = context;
        left.Children.Add(editor);

        var buttons = new Container { Layout = LayoutMode.Horizontal, Gap = 10 };
        var export = new MenuButton { Text = "Export", WidthSizing = SizingMode.Content };
        foreach (var kind in new[] { "&PDF", "P&NG image", "&Markdown" }) export.Items.Add(kind);
        export.Flyout.ItemInvoked += item => Say($"Export as {item.DisplayText}");
        var save = new MenuButton { Text = "Save", IsSplit = true, WidthSizing = SizingMode.Content };
        save.Click += () => Say("Saved.");
        save.Items.Add("Save &As...");
        save.Items.Add("Save a &Copy...");
        save.Items.Add(new ToggleMenuItem("&Auto-save", true));
        save.Flyout.ItemInvoked += item => Say($"Save menu: “{item.DisplayText}”");
        var dark = new MenuButton { Text = "Dark menu", WidthSizing = SizingMode.Content, Background = new(40, 44, 54), HoverBackground = new(56, 62, 76) };
        dark.Flyout.Style = new MenuStyle
        {
            Background = new(32, 35, 43), BorderColor = new(60, 66, 80), HighlightBackground = new(64, 92, 160), HighlightForeground = Color.White,
            TextStyle = new() { FontSize = 14, Foreground = new(226, 230, 238) }, ShortcutStyle = new() { FontSize = 13, Foreground = new(150, 158, 172) },
            HeaderStyle = new() { FontSize = 12, FontWeight = 600, Foreground = new(150, 158, 172) }, SeparatorColor = new(60, 66, 80),
            CheckColor = new(140, 180, 255), SubmenuArrowColor = new(150, 158, 172), Radii = new(10), ItemRadii = new(6),
        };
        dark.Items.Add(new MenuHeader("Layout"));
        foreach (var (text, on) in new[] { ("&Grid", true), ("&List", false) }) dark.Items.Add(new RadioMenuItem(text, "layout", on));
        dark.Items.AddSeparator();
        var sort = new MenuItem("&Sort by");
        foreach (var (text, on) in new[] { ("&Name", true), ("&Date", false), ("&Size", false) }) sort.Items.Add(new RadioMenuItem(text, "sort", on));
        dark.Items.Add(sort);
        dark.Items.Add("&Refresh", null, new KeyGesture(Key.F5));
        buttons.Children.Add(export); buttons.Children.Add(save); buttons.Children.Add(dark);
        left.Children.Add(buttons);

        // Accordions.
        Widget Paragraph(string text) => new Text { Content = text, Style = muted, Options = new() { Wrapping = TextWrapping.Word }, WidthSizing = SizingMode.Fill };
        var faq = new Accordion { ExpandMode = AccordionExpandMode.Single, WidthSizing = SizingMode.Fill };
        faq.Items.Add("What is an access key?", Paragraph("The underlined letter in a menu title. Hold Alt and press it to open the menu, for example Alt+F for File."), true);
        faq.Items.Add("How do I open a context menu?", Paragraph("Right-click, press Shift+F10, or press the Menu key on your keyboard."));
        faq.Items.Add("Can I restyle menus?", Paragraph("Yes. Every color, font and size lives in MenuStyle, and title drawing can be overridden."));
        left.Children.Add(new Text { Content = "Single (bordered)", Style = muted with { FontWeight = 600 } });
        left.Children.Add(faq);

        var right = new Container { Gap = 10, Width = 360 };
        row.Children.Add(right);
        var settings = new Accordion { Variant = AccordionVariant.Separated, WidthSizing = SizingMode.Fill };
        var account = new Container { Gap = 8 };
        account.Children.Add(new TextBox { Placeholder = "Display name", WidthSizing = SizingMode.Fill });
        account.Children.Add(new TextBox { Placeholder = "Email", InputType = InputType.EmailString, WidthSizing = SizingMode.Fill });
        settings.Items.Add(new AccordionItem("Account", account, true) { IconText = "👤", Description = "Name and email" });
        var notifications = new Container { Gap = 8 };
        notifications.Children.Add(new CheckBox { Text = "Email me about replies", IsChecked = true });
        notifications.Children.Add(new CheckBox { Text = "Weekly summary" });
        settings.Items.Add(new AccordionItem("Notifications", notifications) { IconText = "🔔", Description = "What we send you" });
        settings.Items.Add(new AccordionItem("Billing", Paragraph("Billing is managed by your organization.")) { IconText = "💳", IsEnabled = false, Description = "Managed by your admin" });
        right.Children.Add(new Text { Content = "Multiple (separated cards)", Style = muted with { FontWeight = 600 } });
        right.Children.Add(settings);
        var flush = new Accordion { Variant = AccordionVariant.Flush, ChevronPlacement = AccordionChevronPlacement.Start, WidthSizing = SizingMode.Fill, HeaderHeight = 36, HeaderBackground = Color.Transparent, ExpandedHeaderBackground = Color.Transparent, HeaderHoverBackground = new(232, 236, 244) };
        flush.Items.Add("Shipping", Paragraph("Ships in 2–3 business days."));
        flush.Items.Add("Returns", Paragraph("Free returns within 30 days."));
        right.Children.Add(new Text { Content = "Flush, chevron at start", Style = muted with { FontWeight = 600 } });
        right.Children.Add(flush);

        if (close is not null) { var button = new Button { Text = "Close demo", WidthSizing = SizingMode.Content }; button.Click += close; body.Children.Add(button); }
        return new Parts { Root = root, Bar = bar, File = file, WordWrap = wrap, Faq = faq, Settings = settings, Status = status };
    }

    internal static void Run(bool smokeTest)
    {
        SwealiumApplication.Run(new() { Title = "Swealium - menus and accordions", Width = 1100, Height = 760 }, window =>
        {
            var parts = Build(window.RequestClose);
            window.Content = parts.Root;
            if (!smokeTest) return;
            int frames = 0;
            window.Paint += (_, _) =>
            {
                frames++;
                var input = window.Input;
                if (frames == 1)
                {
                    input.ProcessKey(new(Key.LeftAlt, true, KeyModifiers.Alt));
                    input.ProcessKey(new(Key.F, true, KeyModifiers.Alt));
                    input.ProcessKey(new(Key.F, false, KeyModifiers.Alt));
                    input.ProcessKey(new(Key.LeftAlt, false));
                }
                if (frames == 3)
                {
                    if (parts.Bar.OpenItem != parts.File) throw new InvalidOperationException("Alt+F did not open File.");
                    input.ProcessKey(new(Key.Escape, true));
                    input.ProcessKey(new(Key.Escape, true));
                    if (parts.Bar.IsActive || parts.Bar.OpenMenu is not null) throw new InvalidOperationException("Escape did not leave the menu bar.");
                    input.ProcessKey(new(Key.W, true, KeyModifiers.Alt | KeyModifiers.Shift));
                    if (parts.WordWrap.IsChecked) throw new InvalidOperationException("The Word Wrap shortcut failed.");
                    parts.Faq.Toggle(parts.Faq.Items[1]);
                }
                if (frames == 30)
                {
                    if (!parts.Faq.Items[1].IsExpanded || parts.Faq.Items[0].IsExpanded) throw new InvalidOperationException("Single-mode accordion failed.");
                    Console.WriteLine("Menu demo verified.");
                    window.RequestClose();
                }
            };
        });
    }
}
