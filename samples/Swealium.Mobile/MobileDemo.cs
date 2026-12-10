using Swealium;
using Swealium.Graphics;
using Swealium.Input;
using Swealium.UI;
// Android and iOS projects import platform namespaces implicitly (Android.Widget has its own Button,
// CheckBox and RadioButton), so pin the Swealium types this shared file uses.
using Button = Swealium.UI.Button;
using CheckBox = Swealium.UI.CheckBox;
using RadioButton = Swealium.UI.RadioButton;
using TextBox = Swealium.UI.TextBox;
using ToggleSwitch = Swealium.UI.ToggleSwitch;
using InputType = Swealium.Input.InputType;
using Text = Swealium.UI.Text;
using Container = Swealium.UI.Container;
using ScrollContainer = Swealium.UI.ScrollContainer;
using Color = Swealium.Graphics.Color;
using Point = Swealium.Graphics.Point;

namespace Swealium.MobileSample;

/// <summary>
/// Touch-first demo shared by the Android and iOS apps and the desktop sample (--mobile-demo).
/// Shows safe-area padding, drag-and-drop between columns, external file drops, toggles,
/// the on-screen keyboard and application lifecycle notifications.
/// </summary>
public static class MobileDemo
{
    public static readonly WindowOptions Options = new()
    {
        Title = "Swealium mobile", Width = 420, Height = 820,
        Background = new(20, 27, 40), Orientations = DisplayOrientations.All
    };

    public static void Run() => SwealiumApplication.Run(Options, window => Build(window));

    private static readonly TextStyle Body = new() { Foreground = Color.White, FontSize = 18 };
    private static readonly TextStyle Muted = new() { Foreground = new(170, 195, 225), FontSize = 15 };

    /// <summary>Builds the demo into <paramref name="window"/> and returns the task board for tests and smoke runs.</summary>
    public static Board Build(SwealiumWindow window)
    {
        var scroll = new ScrollContainer { Background = new(20, 27, 40), AllowDrop = true };
        var root = new Container { Gap = 16, Padding = new(20) };
        scroll.Children.Add(root);

        // Keep content clear of notches, rounded corners and system bars; refresh after rotation.
        void ApplySafeArea()
        {
            Thickness inset = window.SafeAreaInsets;
            scroll.Padding = inset;
        }
        ApplySafeArea();
        window.SafeAreaChanged += ApplySafeArea;

        root.Children.Add(new Text { Content = "Swealium on the go", Style = new() { Foreground = Color.White, FontSize = 28, FontWeight = 600 } });
        root.Children.Add(new Text { Content = "Drag cards between the columns with a finger or the mouse. Drop files from your desktop anywhere in the window.", Style = Muted });

        var board = new Board();
        root.Children.Add(board.View);

        var dropped = new Text { Content = "No files dropped yet.", Style = Muted };
        scroll.DragInput += e =>
        {
            if (!e.IsExternal) { e.Effect = DragDropEffects.None; return; }
            if (e.Kind == DragEventKind.Drop)
                dropped.Content = e.Data.HasFiles
                    ? $"Dropped {e.Data.Files.Count} file(s): {string.Join(", ", e.Data.Files.Select(Path.GetFileName))}"
                    : $"Dropped text: {e.Data.Text}";
        };
        root.Children.Add(dropped);

        var settings = new Container { Gap = 6, Padding = new(16), Radii = new(14), Background = new(32, 43, 62) };
        settings.Children.Add(new Text { Content = "Preferences", Style = new() { Foreground = Color.White, FontSize = 20, FontWeight = 600 } });
        settings.Children.Add(new ToggleSwitch { Text = "Sync over cellular", Style = Body, IsOn = true, TrackWidth = 52, TrackHeight = 30 });
        settings.Children.Add(new ToggleSwitch { Text = "Haptic feedback", Style = Body, TrackWidth = 52, TrackHeight = 30 });
        settings.Children.Add(new CheckBox { Text = "Send anonymous usage data", Style = Body, IndicatorSize = 24 });
        foreach (string mode in new[] { "Automatic theme", "Always light", "Always dark" })
            settings.Children.Add(new RadioButton { Text = mode, Style = Body, IndicatorSize = 24, IsChecked = mode == "Automatic theme" });
        root.Children.Add(settings);

        var note = new TextBox { Placeholder = "Tap to type — the on-screen keyboard appears", Height = 52, Style = new() { FontSize = 18 } };
        root.Children.Add(note);
        // Each field opens the matching keyboard on phones; number fields get large side-by-side spin buttons.
        root.Children.Add(new TextBox { Placeholder = "E-mail", InputType = InputType.EmailString, Height = 52, Style = new() { FontSize = 18 } });
        var guests = new TextBox { InputType = InputType.Number, Height = 52, Style = new() { FontSize = 18 } };
        guests.NumericUpDown.Layout = SpinButtonLayout.SideBySide;
        guests.NumericUpDown.ButtonWidth = 48;
        guests.NumericUpDown.Minimum = 1;
        guests.NumericUpDown.Maximum = 20;
        guests.Value = 2;
        root.Children.Add(guests);
        root.Children.Add(new TextBox { Placeholder = "Phone", InputType = InputType.Phone, Height = 52, Style = new() { FontSize = 18 } });

        var lifecycle = new Text { Content = "Lifecycle: running", Style = Muted };
        void OnLifecycle(ApplicationLifecycle change) => lifecycle.Content = $"Lifecycle: {change}";
        SwealiumApplication.LifecycleChanged += OnLifecycle;
        window.Closed += () => SwealiumApplication.LifecycleChanged -= OnLifecycle;
        root.Children.Add(lifecycle);

        var keyboard = new Text { Style = Muted };
        window.Paint += (_, _) => keyboard.Content = window.IsScreenKeyboardShown ? "On-screen keyboard: shown" : "On-screen keyboard: hidden";
        root.Children.Add(keyboard);

        window.Content = scroll;
        return board;
    }

    /// <summary>Two columns of cards; cards move between columns by drag and drop.</summary>
    public sealed class Board
    {
        public Container View { get; } = new() { Layout = LayoutMode.Horizontal, Gap = 12, HeightSizing = SizingMode.Content };
        public Container Todo { get; }
        public Container Done { get; }

        public Board()
        {
            Todo = Column("To do", ["Sketch the layout", "Wire the data", "Ship a preview"]);
            Done = Column("Done", ["Set up the project"]);
        }

        private Container Column(string title, string[] cards)
        {
            var column = new Container { Gap = 8, Padding = new(12), Weight = 1, MinHeight = 220, Radii = new(14), Background = new(32, 43, 62), AllowDrop = true };
            column.Children.Add(new Text { Content = title, Style = new() { Foreground = Color.White, FontSize = 19, FontWeight = 600 } });
            foreach (string card in cards) column.Children.Add(Card(card));
            column.DragInput += e =>
            {
                bool isCard = e.Data.TryGetValue<Button>(out var dragged);
                if (!isCard) { e.Effect = DragDropEffects.None; return; }
                switch (e.Kind)
                {
                    case DragEventKind.Enter:
                    case DragEventKind.Over:
                        e.Effect = DragDropEffects.Move;
                        column.Background = new(48, 66, 96);
                        break;
                    case DragEventKind.Leave:
                        column.Background = new(32, 43, 62);
                        break;
                    case DragEventKind.Drop:
                        column.Background = new(32, 43, 62);
                        if (!ReferenceEquals(dragged.Parent, column))
                        {
                            dragged.Parent?.Children.Remove(dragged);
                            column.Children.Add(dragged);
                        }
                        break;
                }
            };
            View.Children.Add(column);
            return column;
        }

        private static Button Card(string text)
        {
            var card = new Button { Text = text, Background = new(52, 89, 160), Radii = new(10), Padding = new(12, 14), FontSize = 16 };
            Point? start = null;
            card.PointerInput += e =>
            {
                if (e.Kind == PointerEventKind.Down && e.Button == PointerButton.Primary) start = e.WindowPosition;
                if (e.Kind is PointerEventKind.Up or PointerEventKind.Cancel) start = null;
                if (e.Kind != PointerEventKind.Move || start is not { } origin || !e.Buttons.HasFlag(PointerButtons.Primary)) return;
                float dx = e.WindowPosition.X - origin.X, dy = e.WindowPosition.Y - origin.Y;
                if (dx * dx + dy * dy < 64) return; // 8-unit threshold keeps taps as clicks
                start = null;
                if (!card.TryBeginDrag(new DragData { Value = card, Text = card.Text }, DragDropEffects.Move, e.PointerId, out var drag)) return;
                card.Opacity = .5f;
                drag.Completed += _ => card.Opacity = 1;
            };
            return card;
        }
    }
}
