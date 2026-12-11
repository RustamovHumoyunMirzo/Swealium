using System.Globalization;
using Swealium;
using Swealium.Graphics;
using Swealium.Input;
using Swealium.UI;

/// <summary>
/// TreeView, DataGrid and a range Slider working together as a small product catalog.
/// Run with --data-demo; add --smoke-test to verify and exit.
/// </summary>
internal static class DataViewDemo
{
    internal sealed class Product(string name, string category, decimal price, int stock, DateOnly added)
    {
        public string Name { get; set; } = name;
        public string Category { get; } = category;
        public decimal Price { get; set; } = price;
        public int Stock { get; set; } = stock;
        public DateOnly Added { get; } = added;
    }

    internal sealed class Parts
    {
        public required Widget Root;
        public required TreeView Tree;
        public required DataGrid Grid;
        public required Slider Price;
        public required Text Status;
        public required List<Product> Catalog;
    }

    internal static Parts Build(Action? close = null)
    {
        var muted = new TextStyle { Foreground = new(185, 210, 235), FontSize = 14 };
        var root = new Container { Background = new(20, 27, 40), Padding = new(24), Gap = 14 };
        root.Children.Add(new Text { Content = "Catalog", Style = new() { FontSize = 27, Foreground = Color.White } });
        root.Children.Add(new Text { Content = "Pick a category in the tree and a price range with the two-thumb slider. Click a header to sort, drag its edge to resize, double-click or press F2 to edit a name, price or stock.", Style = muted });

        // Data.
        string[][] groups =
        [
            ["Computers", "Laptops", "Desktops", "Tablets"],
            ["Audio", "Headphones", "Speakers"],
            ["Home", "Kitchen", "Lighting", "Furniture"],
        ];
        var random = new Random(7);
        var catalog = new List<Product>();
        string[] adjectives = ["Swift", "Nova", "Aero", "Pulse", "Terra", "Lumen", "Echo", "Orbit", "Prime", "Zen"];
        foreach (var group in groups)
            foreach (var leaf in group.Skip(1))
                for (int i = 0; i < 9; i++)
                    catalog.Add(new Product($"{adjectives[random.Next(adjectives.Length)]} {leaf.TrimEnd('s')} {random.Next(100, 999)}", leaf,
                        Math.Round((decimal)(random.NextDouble() * 1900 + 20), 2), random.Next(0, 250), new DateOnly(2026, 1, 1).AddDays(random.Next(0, 330))));

        // Tree.
        var tree = new TreeView { Width = 230, HeightSizing = SizingMode.Fill, ShowLines = true, Background = new(32, 43, 62), Foreground = Color.White,
            ItemHoverBackground = new(44, 58, 82), SelectedBackground = new(52, 76, 122), InactiveSelectedBackground = new(44, 60, 92), SelectionIndicatorColor = new(255, 196, 0),
            ChevronColor = new(185, 210, 235), LineColor = new(70, 86, 112), FocusedRowBorderColor = new(120, 160, 230, 160) };
        var all = new TreeViewNode("All products") { IsExpanded = true };
        foreach (var group in groups)
        {
            var node = new TreeViewNode(group[0]) { IsExpanded = group[0] != "Home" };
            foreach (var leaf in group.Skip(1)) node.Children.Add(new TreeViewNode(leaf));
            all.Children.Add(node);
        }
        // Loaded on first expansion, like a folder on a network drive.
        var archive = new TreeViewNode("Archive") { HasUnrealizedChildren = true };
        all.Children.Add(archive);
        tree.Expanding += node =>
        {
            if (node != archive || archive.Children.Count > 0) return;
            foreach (var year in new[] { "2024", "2025" }) archive.Children.Add(new TreeViewNode(year));
            archive.HasUnrealizedChildren = false;
        };
        tree.RootNodes.Add(all);
        tree.NodeText = n => n.Content is string s ? (catalog.Count(p => p.Category == s) is > 0 and var count ? $"{s}  ({count})" : s) : "";

        // Grid.
        var invariant = CultureInfo.GetCultureInfo("en-US");
        var grid = new DataGrid { Weight = 1, HeightSizing = SizingMode.Fill, Culture = invariant, GridLines = DataGridGridLines.All };
        grid.Columns.Add(new DataGridColumn("Name", p => ((Product)p).Name, (p, t) => { t = t.Trim(); if (t.Length == 0) return false; ((Product)p).Name = t; return true; }) { Width = 210, MinWidth = 80 });
        grid.Columns.Add(new DataGridColumn("Category", p => ((Product)p).Category) { Width = 120 });
        grid.Columns.Add(new DataGridColumn("Price", p => ((Product)p).Price, (p, t) =>
        {
            if (!decimal.TryParse(t.Replace("$", ""), NumberStyles.Number, invariant, out var v) || v < 0) return false;
            ((Product)p).Price = v; return true;
        }) { Width = 110, Format = "C2", Alignment = TextAlignment.End });
        grid.Columns.Add(new DataGridColumn("Stock", p => ((Product)p).Stock, (p, t) =>
        {
            if (!int.TryParse(t, NumberStyles.Integer, invariant, out int v) || v < 0) return false;
            ((Product)p).Stock = v; return true;
        }) { Width = 90, Alignment = TextAlignment.End });
        grid.Columns.Add(new DataGridColumn("Added", p => ((Product)p).Added) { Width = 120, Format = "MMM d, yyyy" });
        grid.CellEditEnding += e => { if (e.Column.Header == "Price" && e.Text.Contains('-')) { e.Cancel = true; e.Error = "Prices cannot be negative."; } };

        // Range slider filter.
        var price = new Slider { Maximum = 2000, StepFrequency = 10, IsRangeEnabled = true, RangeStart = 100, Value = 1500, MinimumRange = 50, Weight = 1,
            TrackColor = new(70, 82, 104), ValueFormatter = v => v.ToString("C0", invariant), TickFrequency = 500, TickPlacement = SliderTickPlacement.After, TickColor = new(120, 140, 170) };
        var priceLabel = new Text { Style = muted };
        var status = new Text { Style = muted };

        bool applying = false;
        void Apply()
        {
            // Replacing the items prunes the selection, which raises SelectionChanged and would re-enter here.
            if (applying) return;
            applying = true;
            try { Filter(); } finally { applying = false; }
        }
        void Filter()
        {
            string? category = tree.SelectedNode?.Content as string;
            var leaves = tree.SelectedNode is null || tree.SelectedNode == all ? null
                : tree.SelectedNode.DescendantsAndSelf().Select(n => n.Content as string).ToHashSet();
            var keep = catalog.Where(p => (leaves is null || leaves.Contains(p.Category)) && p.Price >= (decimal)price.RangeStart && p.Price <= (decimal)price.Value).ToList();
            var current = grid.Items.Cast<Product>().ToList();
            if (!current.SequenceEqual(keep)) { grid.Items.Clear(); foreach (var p in keep) grid.Items.Add(p); }
            priceLabel.Content = $"Price {price.RangeStart.ToString("C0", invariant)} – {price.Value.ToString("C0", invariant)}";
            status.Content = $"{keep.Count} of {catalog.Count} products in {category ?? "All products"} · {grid.SelectedItems.Count} selected (Ctrl/Shift-click for more, Ctrl+C copies)"
                + (grid.EditError is { } error && grid.IsEditing ? $" · {error}" : "");
        }
        tree.SelectionChanged += Apply; price.ValueChanged += Apply; grid.SelectionChanged += Apply;
        grid.CellEditEnded += (_, _) => Apply();

        var filters = new Container { Layout = LayoutMode.Horizontal, Gap = 16, HeightSizing = SizingMode.Content };
        priceLabel.Width = 190;
        filters.Children.Add(priceLabel); filters.Children.Add(price);
        root.Children.Add(filters);
        var body = new Container { Layout = LayoutMode.Horizontal, Gap = 16, Weight = 1 };
        body.Children.Add(tree); body.Children.Add(grid);
        root.Children.Add(body);
        var footer = new Container { Layout = LayoutMode.Horizontal, Gap = 16, HeightSizing = SizingMode.Content };
        status.Weight = 1;
        footer.Children.Add(status);
        if (close is not null) { var button = new Button { Text = "Close demo", WidthSizing = SizingMode.Content }; button.Click += close; footer.Children.Add(button); }
        root.Children.Add(footer);
        tree.SelectedNode = all;
        Apply();
        return new Parts { Root = root, Tree = tree, Grid = grid, Price = price, Status = status, Catalog = catalog };
    }

    internal static void Run(bool smokeTest)
    {
        SwealiumApplication.Run(new() { Title = "Swealium - tree view and data grid", Width = 1100, Height = 720 }, window =>
        {
            var parts = Build(window.RequestClose);
            window.Content = parts.Root;
            if (!smokeTest) return;
            int frames = 0;
            window.Paint += (_, _) =>
            {
                frames++;
                var (tree, grid, price) = (parts.Tree, parts.Grid, parts.Price);
                if (frames == 1)
                {
                    // Narrow the tree to Audio > Headphones with the keyboard, then tighten the price range.
                    window.Input.Focus(tree);
                    foreach (var key in new[] { Key.Down, Key.Down, Key.Down, Key.Down, Key.Down, Key.Right })
                    { window.Input.ProcessKey(new(key, true)); window.Input.ProcessKey(new(key, false)); }
                    price.RangeStart = 0; price.Value = 2000;
                }
                if (frames == 3)
                {
                    if ((string?)tree.SelectedNode?.Content != "Headphones") throw new InvalidOperationException($"Tree navigation failed: {tree.SelectedNode?.Content}");
                    if (grid.Items.Count != 9) throw new InvalidOperationException($"Filtering failed: {grid.Items.Count}");
                    grid.Sort(grid.Columns[2], SortDirection.Descending);
                    var first = (Product)grid.VisibleItems[0];
                    if (grid.VisibleItems.Cast<Product>().Any(p => p.Price > first.Price)) throw new InvalidOperationException("Sorting failed.");
                    grid.SetCurrentCell(first, grid.Columns[3]);
                    window.Input.Focus(grid);
                    window.Input.ProcessKey(new(Key.F2, true));
                    if (!grid.IsEditing) throw new InvalidOperationException("Editing did not start.");
                    grid.Editor.Text = "1234";
                    window.Input.ProcessKey(new(Key.Enter, true));
                }
                if (frames == 5)
                {
                    var edited = parts.Catalog.Where(p => p.Category == "Headphones").OrderByDescending(p => p.Price).First();
                    if (edited.Stock != 1234 || grid.IsEditing) throw new InvalidOperationException($"Editing failed: {edited.Stock}");
                    Console.WriteLine("Data view demo verified.");
                    window.RequestClose();
                }
            };
        });
    }
}
