using System.Globalization;
using SkiaSharp;
using Swealium;
using Swealium.Accessibility;
using Swealium.Graphics;
using Swealium.Input;
using Swealium.UI;
namespace Swealium.Tests;

internal static class PickerTests
{
    private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    private static void Throws<T>(Action action) where T : Exception { try { action(); } catch (T) { return; } throw new InvalidOperationException($"Expected {typeof(T).Name}"); }
    private static PointerEvent Mouse(PointerEventKind kind, Point at) => new(kind, at, kind is PointerEventKind.Down or PointerEventKind.Up ? PointerButton.Primary : PointerButton.None);
    private static void Click(InputManager input, Point at) { input.ProcessPointer(Mouse(PointerEventKind.Down, at)); input.ProcessPointer(Mouse(PointerEventKind.Up, at)); }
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
    private static Point Center(Widget w) => Center(w.TransformedBounds);

    private sealed class Box : Widget
    {
        public Color Fill = new(200, 0, 0);
        public int Clicks;
        public override void Draw(DrawingContext context) => context.FillRectangle(new(0, 0, ActualWidth, ActualHeight), Fill);
        protected override void OnClick() => Clicks++;
    }

    internal static void PopupBehavior()
    {
        var anchor = new Box { X = 20, Y = 20, Width = 80, Height = 30, IsFocusable = true };
        var other = new Box { X = 200, Y = 200, Width = 60, Height = 60, IsFocusable = true };
        var (input, root) = Host(300, 300, anchor, other);
        var content = new Box { Width = 120, Height = 50, Fill = new(0, 0, 200) };
        var popup = new Popup { Content = content };
        Check(!popup.Open(new Box()), "Detached anchors cannot open popups");
        PopupCloseReason? reason = null; int opened = 0;
        popup.Opened += () => opened++; popup.Closed += r => reason = r;
        Check(popup.Open(anchor) && popup.IsOpen && opened == 1 && input.OpenPopups.Count == 1, "Opens on an attached anchor");
        Check(popup.Bounds == new Rect(20, 54, 120, 50) && popup.ActualPlacement == PopupPlacement.Bottom, $"Placed below the anchor ({popup.Bounds})");
        Check(ReferenceEquals(input.HitTest(new(130, 70)), content), "Popup content is hit before the content below");
        Throws<InvalidOperationException>(() => root.Children.Add(content));

        // Light dismiss: an outside press closes it and still reaches the widget below.
        Click(input, Center(other));
        Check(!popup.IsOpen && reason == PopupCloseReason.PointerOutside && other.Clicks == 1, "Outside press closes and passes through");
        // A press on the anchor only closes.
        popup.Open(anchor); Click(input, Center(anchor));
        Check(!popup.IsOpen && anchor.Clicks == 0, "Pressing the anchor closes without clicking it");
        // Escape and focus loss.
        popup.Open(anchor); Tap(input, Key.Escape);
        Check(!popup.IsOpen && reason == PopupCloseReason.Escape, "Escape closes");
        input.Focus(anchor); popup.Open(anchor); input.Focus(other);
        Check(!popup.IsOpen && reason == PopupCloseReason.FocusLost, "Focus leaving closes");
        // Presses inside do not close, and do not take focus from the anchor.
        input.Focus(anchor); popup.Open(anchor); Click(input, Center(popup.Bounds));
        Check(popup.IsOpen && content.Clicks == 1 && input.FocusedWidget == anchor, "Inside presses keep it open and keep focus");
        // Non light-dismiss popups ignore all of that.
        popup.IsLightDismissEnabled = false; Click(input, Center(other)); Tap(input, Key.Escape);
        Check(popup.IsOpen, "Without light dismiss it stays open");
        root.Children.Remove(anchor); input.Validate();
        Check(!popup.IsOpen && reason == PopupCloseReason.AnchorDetached && content.RootOwner is null, "Detaching the anchor closes it");
        root.Children.Add(anchor); LayoutEngine.Layout(root, new(300, 300));
        popup.IsLightDismissEnabled = true;

        // Placement flips when the preferred side has no room, and stays inside the window.
        anchor.Y = 240; LayoutEngine.Layout(root, new(300, 300));
        popup.Open(anchor);
        Check(popup.ActualPlacement == PopupPlacement.Top && popup.Bounds.Y + popup.Bounds.Height <= 240, "Flips above when there is no room below");
        popup.Close(); anchor.Y = 20; anchor.X = 250; LayoutEngine.Layout(root, new(300, 300));
        popup.Placement = PopupPlacement.Right; popup.Open(anchor);
        Check(popup.ActualPlacement == PopupPlacement.Left && popup.Bounds.X >= 4, "Flips left and stays in the window");
        popup.Close(); popup.Placement = PopupPlacement.Bottom; popup.MatchAnchorSize = true; anchor.X = 20; anchor.Width = 200; LayoutEngine.Layout(root, new(300, 300));
        popup.Open(anchor); Check(popup.Bounds.Width == 200, "MatchAnchorSize widens to the anchor");
        Throws<InvalidOperationException>(() => popup.Content = root.Children[1]);
        popup.Content = new Box(); Check(!popup.IsOpen && reason == PopupCloseReason.Programmatic, "Replacing content closes");

        // Rendering draws popups above the content.
        popup.Content = content; popup.MatchAnchorSize = false; popup.Open(anchor);
        using var bitmap = new SKBitmap(300, 300); using var surface = SKSurface.Create(bitmap.Info, bitmap.GetPixels(), bitmap.RowBytes)!;
        WidgetRenderer.Render(surface.Canvas, root); WidgetRenderer.RenderPopups(surface.Canvas, input);
        var pixel = bitmap.GetPixel(40, 70);
        Check(pixel.Blue > 150 && pixel.Red < 50, $"Popup pixels drawn on top ({pixel})");
        input.Root = null; Check(!popup.IsOpen, "Replacing the root closes popups");
    }

    internal static void SliderBehavior()
    {
        var slider = new Slider { X = 10, Y = 40, Width = 210 };
        Check(slider.Minimum == 0 && slider.Maximum == 100 && slider.Value == 0 && slider.StepFrequency == 1 && slider.IsFocusable, "Slider defaults");
        Throws<ArgumentOutOfRangeException>(() => slider.Value = double.NaN); Throws<ArgumentOutOfRangeException>(() => slider.SmallChange = 0);
        Throws<ArgumentOutOfRangeException>(() => slider.Orientation = (Orientation)4); Throws<ArgumentOutOfRangeException>(() => slider.TickPlacement = (SliderTickPlacement)9);
        int changes = 0; slider.ValueChanged += () => changes++;
        slider.Value = 42.4; Check(slider.Value == 42 && changes == 1, "Values snap to StepFrequency");
        slider.Value = 500; Check(slider.Value == 100, "Values clamp to Maximum");
        slider.Maximum = 50; Check(slider.Value == 50, "Lowering Maximum coerces the value");
        slider.Minimum = 60; Check(slider.Maximum == 60 && slider.Value == 60, "Raising Minimum above Maximum moves both");
        slider.Minimum = 0; slider.Maximum = 10; slider.StepFrequency = 3; slider.Value = 9.8;
        Check(slider.Value == 10, "Maximum is reachable when the range is not a multiple of the step");
        slider.StepFrequency = 0; slider.Value = 3.3; Check(slider.Value == 3.3, "StepFrequency 0 allows any value");
        slider.Maximum = 100; slider.StepFrequency = 1; slider.Value = 0;

        var (input, _) = Host(300, 100, slider); input.Focus(slider);
        Tap(input, Key.Right); Check(slider.Value == 1, "Right increases by SmallChange");
        Tap(input, Key.PageUp); Check(slider.Value == 11, "Page Up increases by LargeChange");
        Tap(input, Key.End); Check(slider.Value == 100, "End jumps to Maximum");
        Tap(input, Key.Home); Check(slider.Value == 0, "Home jumps to Minimum");
        Tap(input, Key.Left); Check(slider.Value == 0, "Values stay in range");

        // Pointer: clicking the track jumps there and drags; the bubble shows while dragging.
        Rect track = slider.ToWindow(slider.TrackBounds);
        float start = track.X + slider.ThumbSize / 2, travel = track.Width - slider.ThumbSize;
        Point at75 = new(start + travel * .75f, track.Y + 2);
        input.ProcessPointer(Mouse(PointerEventKind.Down, at75));
        Check(slider.Value == 75 && slider.IsDragging, $"Pressing the track jumps to the point ({slider.Value})");
        // A frame draws the slider, which opens the value bubble.
        using (var bitmap = new SKBitmap(300, 100)) using (var surface = SKSurface.Create(bitmap.Info, bitmap.GetPixels(), bitmap.RowBytes)!)
            WidgetRenderer.Render(surface.Canvas, input.Root!);
        Check(slider.IsToolTipOpen && input.OpenPopups.Count == 1, "The value bubble opens while dragging");
        Rect bubble = input.OpenPopups[0].Bounds, thumb = slider.ToWindow(slider.ThumbBounds);
        Check(Math.Abs(bubble.X + bubble.Width / 2 - (thumb.X + thumb.Width / 2)) < 1 && bubble.Y + bubble.Height <= thumb.Y, $"The bubble centers above the thumb ({bubble} / {thumb})");
        input.ProcessPointer(Mouse(PointerEventKind.Move, new(start + travel * .25f, track.Y + 60)));
        Check(slider.Value == 25, "Dragging follows the pointer along the track");
        input.ProcessPointer(Mouse(PointerEventKind.Up, new(start + travel * .25f, track.Y)));
        Check(!slider.IsDragging && !slider.IsToolTipOpen, "Release ends the drag and hides the bubble");
        slider.IsThumbToolTipEnabled = false;
        input.ProcessPointer(Mouse(PointerEventKind.Down, at75));
        using (var bitmap = new SKBitmap(300, 100)) using (var surface = SKSurface.Create(bitmap.Info, bitmap.GetPixels(), bitmap.RowBytes)!)
            WidgetRenderer.Render(surface.Canvas, input.Root!);
        Check(slider.IsDragging && !slider.IsToolTipOpen && input.OpenPopups.Count == 0, "IsThumbToolTipEnabled=false shows no bubble while dragging");
        input.ProcessPointer(Mouse(PointerEventKind.Up, at75));
        slider.IsThumbToolTipEnabled = true; slider.Value = 25;

        slider.IsMoveToPointEnabled = false; Click(input, at75);
        Check(slider.Value == 35 && !slider.IsDragging, "Without move-to-point a track press steps by LargeChange");
        slider.IsMoveToPointEnabled = true;

        slider.IsDirectionReversed = true; Check(Math.Abs(slider.ThumbBounds.X + slider.ThumbBounds.Width / 2 - slider.TrackBounds.X - slider.ThumbSize / 2 - travel * .65f) < .5f, "Reversed sliders put Minimum on the right");
        Tap(input, Key.Right); Check(slider.Value == 34, "Reversed: Right decreases");
        slider.IsDirectionReversed = false;
        slider.TickFrequency = 20; slider.SnapsToTicks = true; slider.Value = 47; Check(slider.Value == 40, "SnapsToTicks snaps to tick marks");
        Tap(input, Key.Right); Check(slider.Value == 60, "Steps move at least one tick");
        slider.TickPlacement = SliderTickPlacement.Both; slider.InvalidateLayout();
        Check(slider.DesiredSize.Height > 0, "Ticks reserve space");

        var vertical = new Slider { X = 260, Y = 0, Orientation = Orientation.Vertical, Height = 80 };
        var (vinput, _) = Host(300, 100, vertical); vinput.Focus(vertical);
        Tap(vinput, Key.Up); Check(vertical.Value == 1, "Up increases a vertical slider");
        Rect vt = vertical.ToWindow(vertical.TrackBounds);
        Click(vinput, new(vt.X + 1, vt.Y + vertical.ThumbSize / 2 + 1));
        Check(vertical.Value > 95, $"The top of a vertical slider is Maximum ({vertical.Value})");
        vertical.IsWheelEnabled = true; vinput.ProcessPointer(new(PointerEventKind.Wheel, Center(vertical), wheelDelta: new(0, -1)));
        Check(vertical.Value < 99, "The wheel steps when enabled");

        // Pixels: the filled part uses FillColor.
        var pixels = new Slider { Width = 100, Height = 24, Padding = new(0), Value = 50, FillColor = new(0, 160, 0), TrackColor = new(200, 0, 0), ThumbBorderThickness = 0, ThumbColor = Color.White };
        var row = new Container { Layout = LayoutMode.Absolute, Background = Color.Black }; row.Children.Add(pixels);
        using var bmp = new SKBitmap(100, 24); using var surf = SKSurface.Create(bmp.Info, bmp.GetPixels(), bmp.RowBytes)!;
        LayoutEngine.Layout(row, new(100, 24)); WidgetRenderer.Render(surf.Canvas, row);
        Check(bmp.GetPixel(20, 12).Green > 120 && bmp.GetPixel(85, 12).Red > 150 && bmp.GetPixel(50, 12).Red > 240 && bmp.GetPixel(50, 12).Green > 240, "Fill, track and thumb pixels");
        // The fill reaches the track's start edge: no bare track between the edge and the fill, even at Minimum.
        pixels.Value = 10; surf.Canvas.Clear(SKColors.Black); WidgetRenderer.Render(surf.Canvas, row);
        Check(bmp.GetPixel(1, 12).Green > 120 && bmp.GetPixel(1, 12).Red < 60, $"Fill starts at the track edge ({bmp.GetPixel(1, 12)})");
        pixels.IsDirectionReversed = true; surf.Canvas.Clear(SKColors.Black); WidgetRenderer.Render(surf.Canvas, row);
        Check(bmp.GetPixel(98, 12).Green > 120 && bmp.GetPixel(98, 12).Red < 60 && bmp.GetPixel(30, 12).Red > 150, "Reversed fill starts at the right edge");
    }

    internal static void ComboBoxBehavior()
    {
        var combo = new ComboBox { X = 10, Y = 10, Width = 160, PlaceholderText = "Fruit" };
        foreach (var item in new[] { "Apple", "Banana", "Cherry", "Date", "Elderberry", "Fig" }) combo.Items.Add(item);
        var other = new Box { X = 250, Y = 250, Width = 40, Height = 40 };
        var (input, root) = Host(300, 300, combo, other);
        Check(combo.SelectedIndex == -1 && combo.SelectedItem is null && combo.SelectedText == "", "Nothing selected by default");
        Throws<ArgumentOutOfRangeException>(() => combo.SelectedIndex = 6);
        int changes = 0; combo.SelectionChanged += () => changes++;
        combo.SelectedItem = "Cherry"; Check(combo.SelectedIndex == 2 && changes == 1, "SelectedItem selects by value");
        combo.Items.Insert(0, "Apricot"); Check(combo.SelectedIndex == 3 && (string)combo.SelectedItem! == "Cherry" && changes == 1, "Inserting before keeps the same item selected");
        combo.Items.RemoveAt(0); combo.Items.Remove("Cherry"); Check(combo.SelectedIndex == -1 && changes == 2, "Removing the selected item clears the selection");

        // Closed keyboard: arrows select directly; letters jump.
        input.Focus(combo);
        Tap(input, Key.Down); Check(combo.SelectedIndex == 0, "Down selects the first item");
        Tap(input, Key.End); Check((string)combo.SelectedItem! == "Fig", "End selects the last item");
        Tap(input, Key.D); Check((string)combo.SelectedItem! == "Date", "Typing a letter jumps to a match");
        combo.IsItemEnabled = item => (string?)item != "Elderberry";
        Tap(input, Key.Down); Check((string)combo.SelectedItem! == "Fig", "Disabled items are skipped");

        // Opening by click; items are hit-tested in the popup.
        Click(input, Center(combo));
        Check(combo.IsDropDownOpen && combo.HighlightedIndex == combo.SelectedIndex, "Clicking opens with the selection highlighted");
        Rect list = input.OpenPopups[0].Bounds;
        Check(list.Width >= combo.ActualWidth && list.Y >= combo.TransformedBounds.Y + combo.ActualHeight, "The list opens below, at least as wide as the field");
        Point Item(int index) => new(list.X + 30, list.Y + combo.DropDownPadding.Top + index * combo.ItemHeight + combo.ItemHeight / 2);
        input.ProcessPointer(Mouse(PointerEventKind.Move, Item(1)));
        Check(combo.HighlightedIndex == 1, "Hover highlights an item");
        Click(input, Item(1));
        Check(!combo.IsDropDownOpen && (string)combo.SelectedItem! == "Banana" && input.FocusedWidget == combo, "Clicking an item commits and closes, keeping focus");
        Click(input, Item(3)); // the list is closed: this lands on the root
        Check((string)combo.SelectedItem! == "Banana", "Closed lists do not take clicks");
        Click(input, Center(combo)); Click(input, Item(3));
        Check((string)combo.SelectedItem! == "Elderberry" == false && combo.IsDropDownOpen, "Disabled items cannot be clicked");

        // Open keyboard: arrows move the highlight; Escape discards and Enter commits.
        Tap(input, Key.Down); Check(combo.HighlightedIndex == 2 && (string)combo.SelectedItem! == "Banana", "Arrows move the highlight only");
        Tap(input, Key.Escape); Check(!combo.IsDropDownOpen && (string)combo.SelectedItem! == "Banana", "Escape discards");
        Tap(input, Key.Down, KeyModifiers.Alt); Check(combo.IsDropDownOpen, "Alt+Down opens");
        Tap(input, Key.Down); Tap(input, Key.Enter); Check(!combo.IsDropDownOpen && combo.SelectedIndex == 2, "Enter commits the highlight");
        Tap(input, Key.F4); Click(input, Center(combo)); Check(!combo.IsDropDownOpen, "Pressing the field while open closes it");
        Tap(input, Key.Space); Click(input, Center(other)); Check(!combo.IsDropDownOpen && combo.SelectedIndex == 2, "Clicking elsewhere closes without changing");

        // Scrolling long lists.
        for (int i = 0; i < 40; i++) combo.Items.Add($"Item {i}");
        combo.MaxDropDownHeight = 200; combo.SelectedIndex = 30;
        combo.IsDropDownOpen = true; list = input.OpenPopups[0].Bounds;
        Check(list.Height <= 200, "MaxDropDownHeight limits the list");
        Point visible = Item(0); // after centering, the first visible row is not item 0
        Click(input, visible);
        Check(combo.SelectedIndex > 20 && combo.SelectedIndex < 30, $"Opening scrolls the selection into view ({combo.SelectedIndex})");

        combo.IsEnabled = false; Click(input, Center(combo)); Check(!combo.IsDropDownOpen, "Disabled combo boxes do not open");
        root.Children.Clear();
    }

    internal static void ColorConversions()
    {
        Check(Color.FromHsv(0, 1, 1) == new Color(255, 0, 0) && Color.FromHsv(120, 1, 1) == new Color(0, 255, 0) && Color.FromHsv(240, 1, .5f) == new Color(0, 0, 128), "HSV to RGB");
        var hsv = new Color(255, 128, 0).ToHsv();
        Check(Math.Abs(hsv.Hue - 30.1f) < .2f && hsv.Saturation == 1 && hsv.Value == 1, $"RGB to HSV ({hsv})");
        Check(new Color(90, 90, 90).ToHsv(200).Hue == 200 && new Color(90, 90, 90).ToHsv().Saturation == 0, "Grays keep a fallback hue");
        Check(new HsvColor(-30, 2, -1, .5f) is { Hue: 330, Saturation: 1, Value: 0, Alpha: .5f }, "HsvColor normalizes and clamps");
        Throws<ArgumentOutOfRangeException>(() => _ = new HsvColor(float.NaN, 0, 0));
        foreach (var c in new[] { new Color(12, 200, 99), new Color(0, 0, 0), new Color(255, 255, 255, 7), new Color(1, 2, 254, 128) })
            Check(c.ToHsv().ToColor() == c, $"Round trip {c}");
        Check(new Color(255, 136, 0).ToHex() == "#FF8800" && new Color(255, 136, 0, 128).ToHex(true) == "#FF880080", "Hex formatting");
        Check(Color.TryParseHex("#f80", out var a) && a == new Color(255, 136, 0) && Color.TryParseHex(" ff880080 ", out var b) && b == new Color(255, 136, 0, 128)
            && Color.TryParseHex("#F808", out var d) && d.A == 136, "Hex parsing: short, long, alpha, whitespace, no hash");
        Check(!Color.TryParseHex("#12345", out _) && !Color.TryParseHex("#GG0000", out _) && !Color.TryParseHex(null, out _), "Invalid hex is rejected");
        Throws<FormatException>(() => Color.ParseHex("nope"));
        Color implicitColor = new HsvColor(60, 1, 1); Check(implicitColor == new Color(255, 255, 0), "HsvColor converts implicitly");
    }

    internal static void ColorPickerBehavior()
    {
        var picker = new ColorPicker { X = 0, Y = 0, Width = 260 };
        var (input, _) = Host(300, 420, picker);
        int changes = 0; picker.ColorChanged += () => changes++;
        picker.Color = new Color(255, 0, 0);
        Check(changes == 1 && picker.HexBox.Text == "#FF0000FF" && picker.HueSlider.Value == 0 && picker.Spectrum.Color.Saturation == 1, "Assigning syncs every part");
        // Dragging the spectrum to the bottom-left corner makes black but keeps the hue.
        Rect spectrum = picker.Spectrum.ToWindow(picker.Spectrum.ContentBounds);
        picker.HueSlider.Value = 200;
        Click(input, new(spectrum.X + 1, spectrum.Y + spectrum.Height - .5f));
        Check(picker.Color.R < 4 && picker.Color.G < 4 && picker.HsvColor.Hue == 200, $"Spectrum sets saturation/value and keeps the hue ({picker.HsvColor})");
        Click(input, new(spectrum.X + spectrum.Width - .5f, spectrum.Y + .5f));
        Check(picker.Color.ToHsv().Hue is > 198 and < 202 && picker.HsvColor.Saturation > .99f, "Top-right is the pure hue");
        // Hue slider drag.
        Rect hue = picker.HueSlider.ToWindow(picker.HueSlider.ContentBounds);
        Click(input, new(hue.X + picker.HueSlider.ThumbSize / 2, hue.Y + hue.Height / 2));
        Check(picker.HsvColor.Hue == 0 && picker.Color.R > 250, "Hue slider start is red");
        // Keyboard on parts.
        input.Focus(picker.HueSlider); Tap(input, Key.Right, KeyModifiers.Shift); Check(picker.HsvColor.Hue == 10, "Shift+Right moves hue by 10");
        input.Focus(picker.AlphaSlider); Tap(input, Key.Home); Check(picker.Color.A == 0, "Alpha Home is transparent");
        // Hex entry commits on Enter; invalid text reverts.
        input.Focus(picker.HexBox); picker.HexBox.Text = "#3366CC"; Tap(input, Key.Enter);
        Check(picker.Color == new Color(0x33, 0x66, 0xCC), $"Hex commits ({picker.Color})");
        picker.HexBox.Text = "zzz"; input.Focus(null); Check(picker.HexBox.Text == "#3366CCFF" && picker.Color == new Color(0x33, 0x66, 0xCC), "Invalid hex reverts on blur");
        picker.IsAlphaEnabled = false; picker.Color = new Color(1, 2, 3, 4);
        Check(picker.Color.A == 255 && !picker.AlphaSlider.IsVisible && picker.HexBox.Text == "#010203", "Disabling alpha keeps colors opaque");
        // Swatches.
        picker.Swatches.Add(new Color(10, 20, 30)); picker.Swatches.Add(new Color(200, 100, 50));
        LayoutEngine.Layout(input.Root!, new(300, 420));
        var swatch = ((Container)picker.Children[^1]).Children[1];
        Click(input, Center(swatch)); Check(picker.Color == new Color(200, 100, 50), "Clicking a swatch picks it");
        picker.PreviousColor = new Color(10, 20, 30); Click(input, Center(picker.Preview)); Check(picker.Color == new Color(10, 20, 30), "Clicking the preview restores PreviousColor");
        var channel = new ColorChannelSlider { Channel = ColorChannel.Green, Color = new Color(10, 20, 30).ToHsv() };
        channel.Value = 255; Check(channel.Color.ToColor() == new Color(10, 255, 30), "RGB channel sliders edit one channel");
        Throws<ArgumentOutOfRangeException>(() => channel.Channel = (ColorChannel)42);

        // Pixels: the spectrum's corners are white, the pure hue and black.
        var spec = new ColorSpectrum { Width = 100, Height = 100, Radii = new(0), Color = new HsvColor(240, 0, 0) };
        var row = new Container { Layout = LayoutMode.Absolute }; row.Children.Add(spec);
        using var bmp = new SKBitmap(100, 100); using var surf = SKSurface.Create(bmp.Info, bmp.GetPixels(), bmp.RowBytes)!;
        LayoutEngine.Layout(row, new(100, 100)); surf.Canvas.Clear(SKColors.Gray); WidgetRenderer.Render(surf.Canvas, row);
        var white = bmp.GetPixel(1, 1); var blue = bmp.GetPixel(98, 2); var black = bmp.GetPixel(60, 98);
        Check(white.Red > 230 && white.Blue > 230 && blue.Blue > 200 && blue.Red < 30 && black.Red < 15 && black.Blue < 15, $"Spectrum gradients ({white}, {blue}, {black})");
    }

    internal static void DatePickerBehavior()
    {
        var picker = new DatePicker { X = 10, Y = 10, Width = 180, Culture = CultureInfo.GetCultureInfo("en-US"), Today = () => new DateOnly(2026, 12, 11) };
        var other = new Box { X = 350, Y = 380, Width = 20, Height = 20 };
        var (input, _) = Host(400, 420, picker, other);
        Check(picker.SelectedDate is null && picker.DisplayText == "" && picker.MinDate == new DateOnly(1900, 1, 1), "No date by default");
        int changes = 0; picker.SelectedDateChanged += () => changes++;
        picker.SelectedDate = new DateOnly(2026, 3, 4); Check(picker.DisplayText == "3/4/2026" && changes == 1, "Short date in the culture's format");
        picker.DateFormat = "D"; Check(picker.DisplayText == "Wednesday, March 4, 2026", picker.DisplayText); picker.DateFormat = "d";
        Throws<ArgumentOutOfRangeException>(() => picker.SelectedDate = new DateOnly(1800, 1, 1));
        picker.SelectedDate = null;

        // Open, and pick a day by clicking.
        Click(input, Center(picker));
        Check(picker.IsDropDownOpen && picker.CalendarMode == CalendarViewMode.Month && picker.DisplayDate == new DateOnly(2026, 12, 11), "Opens on today's month");
        Rect cal = input.OpenPopups[0].Bounds;
        // en-US weeks start on Sunday; 1 December 2026 is a Tuesday, so the grid starts on 29 November.
        Point Day(int index) => new(cal.X + 8 + index % 7 * 36 + 18, cal.Y + 74 + index / 7 * 36 + 18);
        Click(input, Day(16));
        Check(picker.SelectedDate == new DateOnly(2026, 12, 15) && !picker.IsDropDownOpen && input.FocusedWidget == picker, "Clicking a day selects it and closes");

        // Keyboard navigation in the calendar.
        Tap(input, Key.Enter); Check(picker.IsDropDownOpen && picker.FocusedDate == new DateOnly(2026, 12, 15), "Enter opens on the selected date");
        Tap(input, Key.Right); Tap(input, Key.Down); Check(picker.FocusedDate == new DateOnly(2026, 12, 23), "Arrows move by day and week");
        Tap(input, Key.Down); Tap(input, Key.Down); Check(picker.FocusedDate == new DateOnly(2027, 1, 6) && picker.DisplayDate.Month == 1, "Moving past the month changes the month");
        Tap(input, Key.PageUp); Check(picker.DisplayDate.Month == 12 && picker.FocusedDate == new DateOnly(2026, 12, 6), "Page Up shows the previous month");
        Tap(input, Key.End); Check(picker.FocusedDate == new DateOnly(2026, 12, 31), "End goes to the month's last day");
        Tap(input, Key.Escape); Check(!picker.IsDropDownOpen && picker.SelectedDate == new DateOnly(2026, 12, 15), "Escape closes without choosing");
        Tap(input, Key.Space); Tap(input, Key.Home); Tap(input, Key.Enter);
        Check(picker.SelectedDate == new DateOnly(2026, 12, 1) && !picker.IsDropDownOpen, "Enter chooses the focused day");

        // Zooming out to months and years, then back in.
        picker.IsDropDownOpen = true; Tap(input, Key.Up, KeyModifiers.Control);
        Check(picker.CalendarMode == CalendarViewMode.Year, "Ctrl+Up zooms out to months");
        Click(input, new(cal.X + 8 + 252 / 2, cal.Y + 8 + 4 + 16)); // the title
        Check(picker.CalendarMode == CalendarViewMode.Decade, "Clicking the title zooms out to years");
        float tileW = 252 / 4f, tileH = (216 + 26) / 3f;
        Point Tile(int index) => new(cal.X + 8 + index % 4 * tileW + tileW / 2, cal.Y + 48 + index / 4 * tileH + tileH / 2);
        Click(input, Tile(9)); // 2020–2029 decade starts at 2019: index 9 is 2028
        Check(picker.CalendarMode == CalendarViewMode.Year && picker.DisplayDate.Year == 2028, $"Clicking a year drills into it ({picker.DisplayDate})");
        Click(input, Tile(1)); Check(picker.CalendarMode == CalendarViewMode.Month && picker.DisplayDate.Year == 2028 && picker.DisplayDate.Month == 2, "Clicking a month drills into it");
        // The Today button.
        Click(input, new(cal.X + 8 + 126, cal.Y + 74 + 216 + 6 + 16));
        Check(picker.SelectedDate == new DateOnly(2026, 12, 11) && !picker.IsDropDownOpen, "Today chooses today's date");

        // Limits and blackout dates.
        picker.MinDate = new DateOnly(2026, 12, 5); picker.MaxDate = new DateOnly(2027, 1, 20);
        picker.IsDateBlackedOut = d => d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
        Check(picker.SelectedDate == new DateOnly(2026, 12, 11), "A valid date survives new limits");
        Throws<ArgumentOutOfRangeException>(() => picker.SelectedDate = new DateOnly(2026, 12, 12));
        picker.IsDropDownOpen = true;
        Click(input, Day(14)); Check(picker.IsDropDownOpen && picker.SelectedDate == new DateOnly(2026, 12, 11), "Blacked-out days cannot be clicked");
        Tap(input, Key.PageUp); Check(picker.DisplayDate.Month == 12, "Navigation stops at MinDate's month");
        Tap(input, Key.Home); Check(picker.FocusedDate == new DateOnly(2026, 12, 5), "Focus is clamped to MinDate");
        picker.IsDropDownOpen = false;
        picker.MinDate = new DateOnly(2026, 12, 20); Check(picker.SelectedDate is null && changes > 0, "A date outside new limits is cleared");
        picker.MinDate = new DateOnly(1900, 1, 1); picker.IsDateBlackedOut = null;

        // First day of week and clearing.
        picker.FirstDayOfWeek = DayOfWeek.Monday; picker.SelectedDate = new DateOnly(2026, 12, 15);
        picker.IsDropDownOpen = true; Click(input, Day(8)); // Monday-first grid starts 30 November; index 8 is 8 December
        Check(picker.SelectedDate == new DateOnly(2026, 12, 8), "FirstDayOfWeek shifts the grid");
        input.Focus(picker); Tap(input, Key.Delete); Check(picker.SelectedDate is null, "Delete clears");
        picker.AllowClear = false; picker.SelectedDate = new DateOnly(2026, 12, 8); Tap(input, Key.Delete); Check(picker.SelectedDate is not null, "AllowClear=false keeps the date");
        picker.IsDropDownOpen = true; Click(input, Center(other)); Check(!picker.IsDropDownOpen, "Clicking outside closes the calendar");
        picker.Culture = CultureInfo.GetCultureInfo("de-DE"); Check(picker.DisplayText == "08.12.2026", picker.DisplayText);
    }

    internal static void Accessibility()
    {
        SwealiumApplication.Run(new() { Width = 400, Height = 400 }, window =>
        {
            var root = new Container();
            var slider = new Slider { Value = 30 }; slider.Accessibility.Name = "Volume";
            var combo = new ComboBox(); combo.Accessibility.Name = "Fruit"; combo.Items.Add("Apple"); combo.Items.Add("Pear"); combo.SelectedIndex = 0;
            var date = new DatePicker { Culture = CultureInfo.GetCultureInfo("en-US"), SelectedDate = new DateOnly(2026, 1, 2) }; date.Accessibility.Name = "Due";
            var picker = new ColorPicker();
            root.Children.Add(slider); root.Children.Add(combo); root.Children.Add(date); root.Children.Add(picker);
            window.Content = root;
            var nodes = window.Accessibility.CaptureSnapshot().Nodes;
            var s = nodes.Single(n => n.Name == "Volume"); var c = nodes.Single(n => n.Name == "Fruit"); var d = nodes.Single(n => n.Name == "Due");
            Check(s.Role == AccessibilityRole.Slider && s.Value == "30" && s.Actions.HasFlag(AccessibilityActions.SetValue), "Slider role, value and SetValue");
            Check(c.Role == AccessibilityRole.ComboBox && c.Value == "Apple" && c.State.HasFlag(AccessibilityState.Expandable) && !c.State.HasFlag(AccessibilityState.Expanded), "Combo box role, value and collapsed state");
            Check(d.Role == AccessibilityRole.ComboBox && d.Value == "1/2/2026", "Date picker value");
            Check(nodes.Any(n => n.Name == "Hue" && n.Role == AccessibilityRole.Slider) && nodes.Any(n => n.Name == "Hex"), "Color picker parts are exposed");
            Check(window.Accessibility.TryPerform(new(s.Id, AccessibilityAction.SetValue, "75")) && slider.Value == 75, "SetValue moves the slider");
            Check(window.Accessibility.TryPerform(new(c.Id, AccessibilityAction.SetValue, "pear")) && combo.SelectedIndex == 1, "SetValue selects by text");
            Check(window.Accessibility.TryPerform(new(d.Id, AccessibilityAction.SetValue, "2026-05-06")) && date.SelectedDate == new DateOnly(2026, 5, 6), "SetValue parses dates");
            Check(window.Accessibility.TryPerform(new(c.Id, AccessibilityAction.Invoke)) && combo.IsDropDownOpen, "Invoke opens the drop-down");
            nodes = window.Accessibility.CaptureSnapshot().Nodes;
            Check(nodes.Single(n => n.Name == "Fruit").State.HasFlag(AccessibilityState.Expanded) && nodes.Any(n => n.Role == AccessibilityRole.List && n.ParentId == 0), "Open lists are exposed under the window");
            window.Render();
            combo.IsDropDownOpen = false;
            window.RequestClose();
        });
    }
}
