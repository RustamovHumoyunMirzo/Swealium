using Swealium;
using Swealium.Graphics;
using Swealium.Input;
using Swealium.UI;

/// <summary>
/// TabControl styles and placements: closable, reorderable document tabs with a "+" button, card tabs, pill tabs and a
/// vertical strip. Run with --tab-demo; add --smoke-test to verify and exit.
/// </summary>
internal static class TabDemo
{
    internal sealed class Parts
    {
        public required Widget Root;
        public required TabControl Documents, Cards, Pills, Vertical;
    }

    internal static Parts Build(Action? close = null)
    {
        var muted = new TextStyle { Foreground = new(90, 98, 114), FontSize = 14 };
        var root = new Container { Background = new(243, 245, 249), Padding = new(24), Gap = 14 };
        root.Children.Add(new Text { Content = "Tabs", Style = new() { FontSize = 27, Foreground = new(30, 36, 48) } });
        root.Children.Add(new Text { Content = "Click or use the arrows, Ctrl+Tab and Ctrl+Page Up/Down to switch. Document tabs close with × or a middle click, drag to reorder, and scroll when they overflow.", Style = muted });

        Widget Page(string title, string body)
        {
            var page = new Container { Gap = 8 };
            page.Children.Add(new Text { Content = title, Style = new() { FontSize = 18, FontWeight = 600, Foreground = new(30, 36, 48) } });
            page.Children.Add(new Text { Content = body, Style = muted });
            page.Children.Add(new TextBox { Placeholder = $"Notes for {title}", WidthSizing = SizingMode.Fill });
            return page;
        }

        // Document tabs: underline style, closable, reorderable, with an add button.
        var documents = new TabControl { CanCloseTabs = true, CanReorderTabs = true, IsAddTabButtonVisible = true, Weight = 1, Background = Color.White, Radii = new(10), Padding = new(6, 4, 6, 6) };
        int next = 1;
        TabItem NewDocument() { var item = new TabItem($"Untitled {next}", Page($"Untitled {next}", "Each tab keeps its own content, including what you type.")); next++; return item; }
        foreach (var name in new[] { "Overview", "Report.md", "Budget.xlsx" }) documents.Items.Add(new TabItem(name, Page(name, "Tabs are reorderable: drag one sideways.")));
        documents.Items[0].IsClosable = false;
        documents.AddTabButtonClick += () => { var item = NewDocument(); documents.Items.Add(item); documents.SelectedItem = item; };

        var row = new Container { Layout = LayoutMode.Horizontal, Gap = 16, Weight = 1 };
        // Card tabs joined to the content.
        var cards = new TabControl { HeaderStyle = TabHeaderStyle.Card, Weight = 1, HeightSizing = SizingMode.Fill, ContentBackground = Color.White, TabBackground = new(232, 236, 243), TabSpacing = 4 };
        foreach (var name in new[] { "General", "Privacy", "Advanced" }) cards.Items.Add(new TabItem(name, Page(name, "Card tabs share the content's surface.")));
        cards.Items.Add(new TabItem("Labs") { IsEnabled = false });
        // Pill tabs, equal width, with a dark theme.
        var pills = new TabControl { HeaderStyle = TabHeaderStyle.Pill, TabWidthMode = TabWidthMode.Equal, Weight = 1, HeightSizing = SizingMode.Fill, Background = new(32, 43, 62), Radii = new(10), Padding = new(8),
            Foreground = new(185, 205, 230), HoverForeground = Color.White, HoverTabBackground = new(44, 58, 82), PressedTabBackground = new(52, 68, 96), IndicatorColor = new(80, 140, 255),
            TabRadii = new(16), Style = new() { FontSize = 14, Foreground = Color.White }, SelectedStyle = new() { FontSize = 14, FontWeight = 600, Foreground = Color.White } };
        foreach (var name in new[] { "Day", "Week", "Month" })
            pills.Items.Add(new TabItem(name, new Text { Content = $"{name} view", Style = new() { FontSize = 16, Foreground = new(185, 205, 230) } }));
        // A vertical strip on the left.
        var vertical = new TabControl { TabStripPlacement = TabStripPlacement.Left, Weight = 1, HeightSizing = SizingMode.Fill, Background = Color.White, Radii = new(10), Padding = new(4), MinTabWidth = 120 };
        foreach (var name in new[] { "Account", "Security", "Billing", "Devices" }) vertical.Items.Add(new TabItem(name, Page(name, "Up and Down move between vertical tabs.")));
        row.Children.Add(cards); row.Children.Add(pills); row.Children.Add(vertical);

        root.Children.Add(documents);
        root.Children.Add(row);
        if (close is not null) { var button = new Button { Text = "Close demo", WidthSizing = SizingMode.Content }; button.Click += close; root.Children.Add(button); }
        return new Parts { Root = root, Documents = documents, Cards = cards, Pills = pills, Vertical = vertical };
    }

    internal static void Run(bool smokeTest)
    {
        SwealiumApplication.Run(new() { Title = "Swealium - tabs", Width = 1100, Height = 720 }, window =>
        {
            var parts = Build(window.RequestClose);
            window.Content = parts.Root;
            if (!smokeTest) return;
            int frames = 0;
            window.Paint += (_, _) =>
            {
                frames++;
                var documents = parts.Documents;
                if (frames == 1)
                {
                    window.Input.Focus(documents);
                    window.Input.ProcessKey(new(Key.Right, true));
                    window.Input.ProcessKey(new(Key.Tab, true, KeyModifiers.Control));
                }
                if (frames == 3)
                {
                    if (documents.SelectedIndex != 2) throw new InvalidOperationException($"Keyboard switching failed: {documents.SelectedIndex}");
                    if (!documents.RequestClose(documents.Items[2]) || documents.Items.Count != 2 || documents.SelectedIndex != 1) throw new InvalidOperationException("Closing failed.");
                    window.Input.Focus(parts.Vertical);
                    window.Input.ProcessKey(new(Key.Down, true));
                }
                if (frames == 5)
                {
                    if (parts.Vertical.SelectedIndex != 1) throw new InvalidOperationException("Vertical tabs failed.");
                    Console.WriteLine("Tab demo verified.");
                    window.RequestClose();
                }
            };
        });
    }
}
