using Swealium;
using Swealium.Graphics;
using Swealium.UI;

// Compile representative public documentation examples with every solution build.
internal static class DocumentationExamples
{
    internal static Grid GridLayout()
    {
        var grid = new Grid { Padding = new(20), RowGap = 12, ColumnGap = 16 };
        grid.Columns.Add(new(GridLength.Fixed(160)));
        grid.Columns.Add(new(GridLength.Fraction()));
        grid.Columns.Add(new(GridLength.Fraction(2)));
        grid.Rows.Add(new(GridLength.Content));
        grid.Rows.Add(new(GridLength.Fraction()));
        grid.Children.Add(new Button
        {
            Text = "Header", GridColumnSpan = 3,
            WidthSizing = SizingMode.Fill, HeightSizing = SizingMode.Content
        });
        grid.Children.Add(new Button
        {
            Text = "Main pane", GridRow = 1, GridColumn = 1, GridColumnSpan = 2,
            WidthSizing = SizingMode.Fill, HeightSizing = SizingMode.Fill
        });
        return grid;
    }
    // docs/widgets/check-box.md and radio-button.md
    internal static Container ToggleControls(Action<bool> remember, Action<string> size)
    {
        var form = new Container { Gap = 6 };
        var rememberMe = new CheckBox { Text = "Remember me", IsChecked = true };
        rememberMe.CheckedChanged += () => remember(rememberMe.IsChecked);
        form.Children.Add(rememberMe);

        var all = new CheckBox { Text = "All notifications" };
        var items = new[] { new CheckBox { Text = "Email" }, new CheckBox { Text = "Push" } };
        bool syncing = false;
        void Sync()
        {
            if (syncing) return;
            syncing = true;
            int count = items.Count(i => i.IsChecked);
            all.CheckState = count == 0 ? CheckState.Unchecked : count == items.Length ? CheckState.Checked : CheckState.Indeterminate;
            syncing = false;
        }
        all.CheckedChanged += () => { if (syncing) return; syncing = true; foreach (var i in items) i.IsChecked = all.IsChecked; syncing = false; };
        foreach (var item in items) { item.CheckedChanged += Sync; form.Children.Add(item); }
        form.Children.Add(all);

        var sizes = new Container { Gap = 6 };
        foreach (string name in new[] { "Small", "Medium", "Large" })
        {
            var option = new RadioButton { Text = name, IsChecked = name == "Medium" };
            option.CheckedChanged += () => { if (option.IsChecked) size(name); };
            sizes.Children.Add(option);
        }
        form.Children.Add(sizes);
        return form;
    }
    internal static void FirstApplication() => SwealiumApplication.Run(new WindowOptions
    {
        Title = "My application", Width = 800, Height = 500
    }, window =>
    {
        var root = new Container
        {
            Padding = new Thickness(24), Gap = 12,
            VerticalContentAlignment = Alignment.Center, HorizontalContentAlignment = Alignment.Center
        };
        var greeting = new Button { Text = "Click or use Tab and Enter", Radii = new CornerRadii(20, 4, 20, 4) };
        int count = 0;
        greeting.Click += () => greeting.Text = $"Clicked {++count} times";
        root.Children.Add(greeting);
        window.Content = root;
    });

    internal static void NativeInterop(SwealiumWindow window)
    {
        Console.WriteLine($"Portable routing ID: {window.Id}");
        if (window.TryGetNativeWindowHandle(out NativeWindowHandle handle))
        {
            Console.WriteLine($"System: {handle.Kind}; value: 0x{handle.Value:X}");
            Console.WriteLine($"Display connection: 0x{handle.Display:X}");
        }
    }

    internal sealed class StatusBadge : Widget
    {
        private Color fill = new(35, 110, 80);
        public StatusBadge() { Padding = new Thickness(12, 8); Radii = new CornerRadii(10); }
        public Color Fill { get => fill; set => fill = value; }
        protected override Size MeasureContent(Size available) => new(120, 24);
        public override void Draw(DrawingContext drawing)
        {
            drawing.FillRectangle(new Rect(0, 0, ActualWidth, ActualHeight), Fill, Radii);
            drawing.DrawText("Ready", new Point(ContentBounds.X, ContentBounds.Y + 18), Color.White, 16);
        }
    }

    internal sealed class TwoColumnPanel : Container
    {
        protected override Size MeasureContent(Size available)
        {
            float width = float.IsFinite(available.Width) ? available.Width / 2 : 200;
            float height = 0;
            foreach (var child in Children)
            {
                child.Measure(new Size(width, available.Height));
                if (child.IsVisible) height = Math.Max(height, child.DesiredSize.Height);
            }
            return new Size(width * 2, height);
        }
        protected override void ArrangeContent(Rect content)
        {
            float half = content.Width / 2;
            for (int i = 0; i < Children.Count; i++)
                Children[i].Arrange(new Rect(content.X + (i % 2) * half, content.Y, half, content.Height));
        }
    }
}
