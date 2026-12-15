#pragma warning disable CS8602
using Swealium.Graphics;
using Swealium.Input;
using Swealium.Native;
using Swealium.UI;
namespace Swealium.Tests;

internal static class ModalityTests
{
    private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    private static PointerEvent Mouse(PointerEventKind kind, Point at, int clicks = 1)
        => new(kind, at, kind is PointerEventKind.Down or PointerEventKind.Up ? PointerButton.Primary : PointerButton.None, clickCount: kind == PointerEventKind.Down ? clicks : 0);
    private static void Click(InputManager input, Point at, int clicks = 1) { input.ProcessPointer(Mouse(PointerEventKind.Down, at, clicks)); input.ProcessPointer(Mouse(PointerEventKind.Up, at)); }
    private static void Press(InputManager input, Key key, KeyModifiers modifiers = KeyModifiers.None)
    { input.ProcessKey(new(key, true, modifiers)); input.ProcessKey(new(key, false, modifiers)); }
    private sealed class Field : Widget
    {
        public Field() { IsFocusable = true; }
        public override void Draw(DrawingContext context) { }
    }
    private static Sdl.Event WindowEvent(SwealiumWindow window, uint type) => new() { Type = type, WindowId = window.Id };

    internal static void Popups()
    {
        int clicks = 0;
        var anchor = new Button { Text = "Anchor", X = 10, Y = 10, Width = 100, Height = 30 };
        var other = new Button { Text = "Other", X = 300, Y = 300, Width = 100, Height = 30 };
        other.Click += () => clicks++;
        var root = new Container { Layout = LayoutMode.Absolute };
        root.Children.Add(anchor); root.Children.Add(other);
        LayoutEngine.Layout(root, new(600, 400));
        var input = new InputManager { Root = root };
        var otherCenter = new Point(350, 315);
        Check(new Popup().Modality == PopupModality.NonModal && !new Popup().IsModal, "Popups are non-modal by default");

        // Non-modal light dismiss: a press outside closes the popup and still reaches the widget under it.
        var popup = new Popup { Content = new Container { Width = 80, Height = 40 } };
        PopupCloseReason? reason = null;
        popup.Closed += r => reason = r;
        Check(popup.Open(anchor), "Opened");
        Click(input, otherCenter);
        Check(!popup.IsOpen && reason == PopupCloseReason.PointerOutside && clicks == 1, $"Non-modal: closes and passes the click through ({clicks})");

        // Window modal light dismiss: the press closes the popup and is swallowed.
        popup.Modality = PopupModality.WindowModal;
        Check(popup.IsModal, "Modal");
        Check(popup.Open(anchor), "Reopened");
        Check(input.HitTestAt(otherCenter) is null, "Content below a modal popup is not hit");
        Click(input, otherCenter);
        Check(!popup.IsOpen && reason == PopupCloseReason.PointerOutside && clicks == 1, $"Modal: the outside click is swallowed ({clicks})");

        // Window modal without light dismiss: presses outside do nothing.
        popup.IsLightDismissEnabled = false;
        popup.Open(anchor);
        Click(input, otherCenter);
        Check(popup.IsOpen && clicks == 1, "A non-dismissable modal popup stays and blocks");
        Check(input.DismissForWindowInteraction(), "A window interaction stays blocked while it is open");
        Check(popup.IsOpen, "and does not close it");
        popup.Close();

        // OS-level interactions close light-dismiss popups.
        popup.IsLightDismissEnabled = true;
        popup.Modality = PopupModality.NonModal;
        popup.Open(anchor);
        Check(!input.DismissForWindowInteraction() && !popup.IsOpen && reason == PopupCloseReason.WindowInteraction, "A window interaction closes a light-dismiss popup");

        // A modal popup traps focus: Tab stays inside it.
        var inside = new TextBox { Width = 80 };
        var modal = new Popup { Content = inside, Modality = PopupModality.WindowModal };
        modal.Open(anchor);
        input.Focus(inside);
        Press(input, Key.Tab);
        Check(input.FocusedWidget == inside, "Tab stays inside a modal popup");
        modal.Close();
        Throws(() => popup.Modality = (PopupModality)9);
        var menu = new MenuFlyout { Modality = PopupModality.ApplicationModal };
        Check(menu.Modality == PopupModality.ApplicationModal, "Menus take a modality");
    }
    private static void Throws(Action action) { try { action(); } catch (ArgumentOutOfRangeException) { return; } throw new InvalidOperationException("Expected ArgumentOutOfRangeException"); }

    internal static void NativeBlocking()
    {
        SwealiumApplication.Run(configure: window =>
        {
            var anchor = new Button { Text = "Anchor", Width = 100, Height = 30 };
            window.Content = new Container { Layout = LayoutMode.Absolute, Children = { anchor } };
            window.Render();
            var popup = new Popup { Content = new Container { Width = 80, Height = 40 }, Modality = PopupModality.WindowModal };
            PopupCloseReason? reason = null;
            popup.Closed += r => reason = r;

            // The close button (or Alt+F4) closes a modal popup instead of the window.
            popup.Open(anchor);
            Check(window.IsNativelyBlocked, "A modal popup blocks the window's native controls");
            window.HandleSdlEvent(WindowEvent(window, 0x210));
            Check(!popup.IsOpen && reason == PopupCloseReason.WindowInteraction && !window.IsCloseRequested, "Close request closes the popup, not the window");
            Check(!window.IsNativelyBlocked, "Unblocked after it closes");

            // A non-dismissable modal popup keeps the window open.
            popup.IsLightDismissEnabled = false;
            popup.Open(anchor);
            window.HandleSdlEvent(WindowEvent(window, 0x210));
            Check(popup.IsOpen && !window.IsCloseRequested, "A non-dismissable modal popup blocks closing");
            popup.Close();

            // Moving, minimizing and maximizing close light-dismiss popups, modal or not.
            popup.IsLightDismissEnabled = true;
            popup.Modality = PopupModality.NonModal;
            foreach (uint type in new uint[] { 0x205, 0x209, 0x20a, 0x217 })
            {
                reason = null;
                popup.Open(anchor);
                window.HandleSdlEvent(WindowEvent(window, type));
                Check(!popup.IsOpen && reason == PopupCloseReason.WindowInteraction, $"Window event 0x{type:x} closes the popup");
            }

            // A hit test of the custom title bar is a press, except on Windows, where moving over the bar raises it too.
            popup.Open(anchor);
            window.HandleSdlEvent(WindowEvent(window, 0x211));
            Check(popup.IsOpen == OperatingSystem.IsWindows(), "Moving over a custom title bar keeps popups open on Windows");
            popup.Close();

            // An application-modal popup blocks the other windows: closing one closes the popup instead.
            var second = SwealiumApplication.CreateWindow(new WindowOptions { Title = "Second" });
            popup.Modality = PopupModality.ApplicationModal;
            popup.Open(anchor);
            Check(second.IsNativelyBlocked && SwealiumApplication.ApplicationModalHolder(second) == window, "Other windows are blocked");
            second.HandleSdlEvent(WindowEvent(second, 0x210));
            Check(!popup.IsOpen && !second.IsCloseRequested, "Closing another window closes the application-modal popup");
            Check(!second.IsNativelyBlocked, "Other windows are unblocked");

            // Without a modal popup, a close request closes the window.
            window.HandleSdlEvent(WindowEvent(window, 0x210));
            Check(window.IsCloseRequested, "Closes normally");
            second.RequestClose();
        });
    }

    private static (InputManager Input, Container Root, DockLayout Layout, Container Bar) Host()
    {
        var bar = new Container { Height = 30, WidthSizing = SizingMode.Fill };
        var layout = new DockLayout();
        var root = new Container { Layout = LayoutMode.Vertical, Width = 1000, Height = 700 };
        root.Children.Add(bar); root.Children.Add(layout);
        LayoutEngine.Layout(root, new(1000, 700));
        return (new InputManager { Root = root }, root, layout, bar);
    }
    private static Point TabCenter(DockPanel panel)
    {
        Rect tab = panel.Group!.ToWindow(panel.Group.GetTabBounds(panel.tab));
        return new(tab.X + tab.Width / 2, tab.Y + tab.Height / 2);
    }

    internal static void DockMaximize()
    {
        var (input, root, layout, bar) = Host();
        void Relayout() => LayoutEngine.Layout(root, new(1000, 700));
        var doc1 = new DockPanel("One", new Field()) { DefaultPosition = DockPosition.Center };
        var doc2 = new DockPanel("Two", new Field()) { DefaultPosition = DockPosition.Center };
        var explorer = new DockPanel("Explorer", new Field()) { DefaultPosition = DockPosition.Left, DefaultSize = 240 };
        var output = new DockPanel("Output", new Field()) { DefaultPosition = DockPosition.Bottom, DefaultSize = 150 };
        layout.Dock(doc1); layout.Dock(doc2); layout.Dock(explorer, DockPosition.Left); layout.Dock(output, DockPosition.Bottom);
        Relayout();
        var docs = doc1.Group!;
        Rect before = docs.TransformedBounds;
        docs.SelectedPanel = doc1;
        string normal = layout.SaveLayout();
        DockGroup? changed = docs;
        int events = 0;
        layout.MaximizedChanged += g => { changed = g; events++; };

        // Layout mode: the group fills the layout; the bar above stays.
        Check(layout.Maximize(doc1, DockMaximizeMode.Layout) && layout.IsMaximized && layout.MaximizedGroup == docs && docs.SelectedPanel == doc1, "Maximized");
        Check(changed == docs && events == 1 && doc1.IsMaximized && !doc2.IsMaximized && docs.IsMaximized, "Raised, flags set");
        Relayout();
        Check(docs.TransformedBounds == layout.TransformedBounds && bar.IsVisible, $"The group fills the layout ({docs.TransformedBounds})");
        Check(layout.Groups.Count() == 3 && layout.Panels.Count == 4 && doc1.DockLayout == layout, "Every group still belongs to the layout");
        Check(layout.SaveLayout().Contains("\"maximized\": \"One\""), "Saved maximized");
        Check(layout.RestoreMaximized() && !layout.IsMaximized && changed is null && events == 2, "Restored");
        Relayout();
        Check(docs.TransformedBounds == before, $"Back in its place ({docs.TransformedBounds} vs {before})"); Check(layout.SaveLayout() == normal, "Same saved layout:\n" + layout.SaveLayout() + "\n---\n" + normal);

        // Window mode hides the widgets around the layout and brings them back.
        Check(doc2.Maximize(), "Window mode by default");
        Relayout();
        Check(!bar.IsVisible && layout.CurrentMaximizeMode == DockMaximizeMode.Window && docs.TransformedBounds == new Rect(0, 0, 1000, 700), $"Fills the window ({docs.TransformedBounds})");
        layout.ToggleMaximize(doc2);
        Relayout();
        Check(bar.IsVisible && !layout.IsMaximized && docs.TransformedBounds == before, "Toggled back");

        // Shortcuts: Ctrl+Shift+F12 toggles, Escape restores.
        var field = (Field)doc1.Children[0];
        docs.Activate(doc1);
        input.Focus(field);
        Press(input, Key.F12, KeyModifiers.Control | KeyModifiers.Shift);
        Check(layout.MaximizedGroup == docs && input.FocusedWidget == field, "Gesture maximizes and keeps focus");
        Press(input, Key.Escape);
        Check(!layout.IsMaximized && input.FocusedWidget == field, "Escape restores and keeps focus");
        Press(input, Key.F12, KeyModifiers.Control | KeyModifiers.Shift);
        Press(input, Key.F12, KeyModifiers.Control | KeyModifiers.Shift);
        Check(!layout.IsMaximized, "The gesture toggles");
        layout.MaximizeGesture = null;
        Press(input, Key.F12, KeyModifiers.Control | KeyModifiers.Shift);
        Check(!layout.IsMaximized, "A null gesture is off");
        layout.MaximizeGesture = new(Key.F12, KeyModifiers.Control | KeyModifiers.Shift);

        // The maximize button at the end of the strip.
        Relayout();
        Rect strip = docs.ToWindow(docs.TabStripBounds);
        var button = new Point(strip.X + strip.Width - docs.TabHeight / 2, strip.Y + strip.Height / 2);
        Click(input, button);
        Check(layout.MaximizedGroup == docs, "The strip button maximizes");
        Relayout();
        strip = docs.ToWindow(docs.TabStripBounds);
        Click(input, new(strip.X + strip.Width - docs.TabHeight / 2, strip.Y + strip.Height / 2));
        Check(!layout.IsMaximized, "and restores");
        docs.ShowMaximizeButton = false;
        Relayout();
        Click(input, button);
        Check(!layout.IsMaximized, "No button when hidden");
        docs.ShowMaximizeButton = true;

        // Double-click can maximize instead of floating.
        docs.TabDoubleClickAction = DockTabDoubleClickAction.Maximize;
        Relayout();
        Click(input, TabCenter(doc1)); Click(input, TabCenter(doc1), 2);
        Check(layout.MaximizedGroup == docs && !doc1.IsFloating, "Double-click maximizes");

        // Structural changes restore first, and the tree stays consistent.
        layout.Dock(new DockPanel("Three", new Field()) { DefaultPosition = DockPosition.Center }, DockPosition.Right, docs);
        Check(!layout.IsMaximized && layout.Groups.Count() == 4, "Docking beside restores");
        layout.Maximize(output);
        bool closedOk = output.Close(); Check(closedOk && !layout.IsMaximized && layout.Groups.All(g => g.DockLayout == layout && g.Parent != layout) && layout.Children.Count == 1, $"Closing the last panel of the maximized group restores ({closedOk} {layout.IsMaximized} {string.Join(",", layout.Groups.Select(g => g.Parent?.GetType().Name))})");
        layout.Maximize(doc1);
        layout.Show(explorer);
        Check(!layout.IsMaximized, "Showing a hidden panel restores");
        layout.Maximize(doc1);
        layout.Show(doc2);
        Check(layout.MaximizedGroup == docs && docs.SelectedPanel == doc2, "Showing a panel of the maximized group keeps it");

        // Saved maximized layouts come back maximized (full screen comes back as window).
        string saved = layout.SaveLayout();
        layout.RestoreMaximized();
        layout.RestoreLayout(saved, id => null);
        Check(layout.IsMaximized && layout.MaximizedPanel?.Id == "Two" && layout.CurrentMaximizeMode == DockMaximizeMode.Window, "Restored maximized");
        layout.RestoreLayout(normal, id => null);
        Check(!layout.IsMaximized && bar.IsVisible, "Restoring a normal layout un-maximizes");

        // Opt-outs.
        doc1.CanMaximize = false;
        Check(!layout.Maximize(doc1), "Panel opt-out");
        doc1.CanMaximize = true;
        layout.CanMaximize = false;
        Check(!layout.Maximize(doc1) && !docs.Maximize(), "Layout opt-out");
        Check(!layout.Maximize(new DockPanel("Loose")), "An undocked panel cannot be maximized");
    }
}
