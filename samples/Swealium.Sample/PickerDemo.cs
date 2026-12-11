using System.Globalization;
using Swealium;
using Swealium.Graphics;
using Swealium.Input;
using Swealium.UI;

/// <summary>
/// Slider, ComboBox, ColorPicker and DatePicker, with default and customized looks.
/// Run with --picker-demo; add --smoke-test to verify and exit.
/// </summary>
internal static class PickerDemo
{
    internal static void Run(bool smokeTest)
    {
        SwealiumApplication.Run(new() { Title = "Swealium - sliders and pickers", Width = 1000, Height = 720 }, window =>
        {
            var light = new TextStyle { Foreground = Color.White, FontSize = 15 };
            var muted = new TextStyle { Foreground = new(185, 210, 235), FontSize = 14 };
            var root = new ScrollContainer { Background = new(20, 27, 40) };
            var page = new Container { Padding = new(28), Gap = 18 };
            root.Children.Add(page);
            page.Children.Add(new Text { Content = "Sliders and pickers", Style = new() { FontSize = 27, Foreground = Color.White } });
            page.Children.Add(new Text { Content = "Drop-down lists and the calendar open in popups above the page. Everything works with the keyboard: arrows, Page Up/Down, Home/End, Enter and Escape.", Style = muted });
            var columns = new Container { Layout = LayoutMode.Horizontal, Gap = 24, HeightSizing = SizingMode.Content };
            page.Children.Add(columns);
            Container Card(string title)
            {
                var card = new Container { Padding = new(20), Gap = 10, Weight = 1, Radii = new(14), Background = new(32, 43, 62) };
                card.Children.Add(new Text { Content = title, Style = new() { FontSize = 19, FontWeight = 600, Foreground = Color.White } });
                columns.Children.Add(card);
                return card;
            }

            // Sliders.
            var sliders = Card("Sliders");
            var volumeLabel = new Text { Style = muted };
            var volume = new Slider { Value = 40, WidthSizing = SizingMode.Fill };
            volume.ValueChanged += () => volumeLabel.Content = $"Volume {volume.Value:0}";
            volumeLabel.Content = $"Volume {volume.Value:0}";
            var ticks = new Slider { Maximum = 10, TickFrequency = 1, TickPlacement = SliderTickPlacement.After, SnapsToTicks = true, Value = 4, WidthSizing = SizingMode.Fill,
                TrackColor = new(70, 82, 104), TickColor = new(150, 170, 200) };
            var custom = new Slider { Minimum = 0, Maximum = 1, StepFrequency = .01, Value = .65, WidthSizing = SizingMode.Fill, TrackThickness = 8, ThumbSize = 24,
                FillColor = new(46, 160, 67), HoverFillColor = new(60, 185, 85), ThumbBorderColor = new(46, 160, 67), HoverThumbBorderColor = new(60, 185, 85),
                ThumbRadii = new CornerRadii(6), ValueFormatter = v => v.ToString("P0", CultureInfo.CurrentCulture) };
            var vertical = new Slider { Orientation = Orientation.Vertical, Height = 120, Value = 70, IsWheelEnabled = true };
            var disabledSlider = new Slider { Value = 30, IsEnabled = false, WidthSizing = SizingMode.Fill };
            var quiet = new Slider { Value = 55, IsThumbToolTipEnabled = false, WidthSizing = SizingMode.Fill };
            sliders.Children.Add(volumeLabel); sliders.Children.Add(volume);
            sliders.Children.Add(new Text { Content = "Ticks, snapping to whole numbers", Style = muted }); sliders.Children.Add(ticks);
            sliders.Children.Add(new Text { Content = "Custom track and square thumb, percent bubble", Style = muted }); sliders.Children.Add(custom);
            sliders.Children.Add(new Text { Content = "No value bubble while dragging", Style = muted }); sliders.Children.Add(quiet);
            sliders.Children.Add(new Text { Content = "Vertical (mouse wheel enabled) and disabled", Style = muted });
            var row = new Container { Layout = LayoutMode.Horizontal, Gap = 16, HeightSizing = SizingMode.Content };
            row.Children.Add(vertical); row.Children.Add(disabledSlider);
            sliders.Children.Add(row);

            // Combo boxes and the date picker.
            var choices = Card("Combo boxes and dates");
            var fruit = new ComboBox { PlaceholderText = "Pick a fruit", WidthSizing = SizingMode.Fill };
            foreach (var f in new[] { "Apple", "Apricot", "Banana", "Blueberry", "Cherry", "Grape", "Kiwi", "Lemon", "Mango", "Orange", "Peach", "Pear", "Plum", "Raspberry", "Strawberry" }) fruit.Items.Add(f);
            fruit.IsItemEnabled = item => (string?)item != "Kiwi";
            var sizes = new ComboBox { WidthSizing = SizingMode.Fill, Background = new(44, 58, 82), HoverBackground = new(52, 68, 96), PressedBackground = new(40, 52, 74),
                BorderColor = new(80, 98, 130), HoverBorderColor = new(120, 140, 175), ChevronColor = Color.White, Style = light, PlaceholderText = "Size",
                DropDownBackground = new(36, 48, 70), DropDownBorderColor = new(80, 98, 130), ItemHoverBackground = new(52, 68, 96), SelectedItemBackground = new(60, 90, 150),
                SelectionIndicatorColor = new(255, 196, 0) };
            foreach (var s in new[] { "Small", "Medium", "Large", "Extra large" }) sizes.Items.Add(s);
            sizes.SelectedIndex = 1;
            var due = new DatePicker { WidthSizing = SizingMode.Fill, MinDate = DateOnly.FromDateTime(DateTime.Today), MaxDate = DateOnly.FromDateTime(DateTime.Today).AddYears(1) };
            var weekday = new DatePicker { WidthSizing = SizingMode.Fill, PlaceholderText = "Weekdays only", DateFormat = "D", FirstDayOfWeek = DayOfWeek.Monday,
                IsDateBlackedOut = d => d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday, SelectedBackground = new(46, 160, 67), TodayBorderColor = new(46, 160, 67) };
            choices.Children.Add(new Text { Content = "Default look, type letters to jump (Kiwi is disabled)", Style = muted }); choices.Children.Add(fruit);
            choices.Children.Add(new Text { Content = "Restyled for a dark page", Style = muted }); choices.Children.Add(sizes);
            choices.Children.Add(new Text { Content = "Due date (today to a year from now)", Style = muted }); choices.Children.Add(due);
            choices.Children.Add(new Text { Content = "Long format, Monday first, weekends blacked out", Style = muted }); choices.Children.Add(weekday);

            // Color picker.
            var colors = Card("Color picker");
            var picker = new ColorPicker { Background = Color.White, Radii = new(10), Padding = new(12), PreviousColor = new Color(52, 89, 160), Color = new Color(52, 89, 160) };
            foreach (var hex in new[] { "#E53935", "#FB8C00", "#FDD835", "#43A047", "#1E88E5", "#8E24AA", "#00000080", "#FFFFFF" }) picker.Swatches.Add(Color.ParseHex(hex));
            var swatch = new Container { Height = 28, Radii = new(6), Background = picker.Color };
            picker.ColorChanged += () => swatch.Background = picker.Color;
            colors.Children.Add(picker); colors.Children.Add(swatch);

            var status = new Text { Style = muted };
            void Status() => status.Content = $"Volume {volume.Value:0} | fruit {(fruit.SelectedText is { Length: > 0 } t ? t : "-")} | size {sizes.SelectedText} | due {(due.SelectedDate?.ToString("d") ?? "-")} | color {picker.Color.ToHex(true)}";
            volume.ValueChanged += Status; fruit.SelectionChanged += Status; sizes.SelectionChanged += Status; due.SelectedDateChanged += Status; picker.ColorChanged += Status; Status();
            page.Children.Add(status);
            var close = new Button { Text = "Close demo", WidthSizing = SizingMode.Content }; close.Click += window.RequestClose; page.Children.Add(close);
            window.Content = root;

            if (smokeTest)
            {
                int frames = 0;
                window.Paint += (_, _) =>
                {
                    frames++;
                    if (frames == 1)
                    {
                        window.Input.Focus(volume); window.Input.ProcessKey(new(Key.PageUp, true));
                        window.Input.Focus(fruit); window.Input.ProcessKey(new(Key.Space, true)); window.Input.ProcessKey(new(Key.Space, false));
                    }
                    if (frames == 3)
                    {
                        if (!fruit.IsDropDownOpen || window.Input.OpenPopups.Count != 1) throw new InvalidOperationException("The combo box did not open.");
                        window.Input.ProcessKey(new(Key.M, true)); window.Input.ProcessKey(new(Key.Enter, true));
                        due.IsDropDownOpen = true;
                    }
                    if (frames == 5)
                    {
                        if (!due.IsDropDownOpen) throw new InvalidOperationException("The calendar did not open.");
                        window.Input.ProcessKey(new(Key.Right, true)); window.Input.ProcessKey(new(Key.Enter, true));
                        picker.HexBox.Text = "#FF8800"; window.Input.Focus(picker.HexBox); window.Input.ProcessKey(new(Key.Enter, true));
                    }
                    if (frames == 8)
                    {
                        var expectedDue = DateOnly.FromDateTime(DateTime.Today).AddDays(1);
                        if (volume.Value != 50 || (string?)fruit.SelectedItem != "Mango" || due.SelectedDate != expectedDue || picker.Color != new Color(255, 136, 0) || window.Input.OpenPopups.Count != 0)
                            throw new InvalidOperationException($"Picker demo interaction failed: {volume.Value} {fruit.SelectedItem} {due.SelectedDate} {picker.Color} {window.Input.OpenPopups.Count}");
                        Console.WriteLine("Picker demo verified.");
                        window.RequestClose();
                    }
                };
            }
        });
    }
}
