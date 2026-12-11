using SkiaSharp;
using Swealium.Graphics;
using Swealium.Input;
using Swealium.UI;
namespace Swealium.Tests;

internal static class MenuTests
{
    private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    private static void Throws<T>(Action action) where T : Exception { try { action(); } catch (T) { return; } throw new InvalidOperationException($"Expected {typeof(T).Name}"); }
    private static PointerEvent Mouse(PointerEventKind kind, Point at, PointerButton button = PointerButton.Primary)
        => new(kind, at, kind is PointerEventKind.Down or PointerEventKind.Up ? button : PointerButton.None, clickCount: 1);
    private static void Click(InputManager input, Point at, PointerButton button = PointerButton.Primary)
    {
        input.ProcessPointer(Mouse(PointerEventKind.Down, at, button));
        input.ProcessPointer(Mouse(PointerEventKind.Up, at, button));
    }
    private static void Tap(InputManager input, Key key, KeyModifiers modifiers = KeyModifiers.None)
    {
        input.ProcessKey(new(key, true, modifiers));
        input.ProcessKey(new(key, false, modifiers));
    }
    /// <summary>Alt+key as a keyboard sends it: Alt down, key down/up, Alt up.</summary>
    private static void AltKey(InputManager input, Key key)
    {
        input.ProcessKey(new(Key.LeftAlt, true, KeyModifiers.Alt));
        Tap(input, key, KeyModifiers.Alt);
        input.ProcessKey(new(Key.LeftAlt, false));
    }
    private static (InputManager Input, Container Root) Host(float width, float height, params Widget[] widgets)
    {
        var root = new Container { Layout = LayoutMode.Absolute };
        foreach (var w in widgets) root.Children.Add(w);
        LayoutEngine.Layout(root, new(width, height));
        return (new InputManager { Root = root }, root);
    }
    private static Point Center(Rect r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);
    private static SKBitmap Render(Container root, InputManager input, int w, int h)
    {
        var bitmap = new SKBitmap(w, h);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Black);
        WidgetRenderer.Render(canvas, root);
        WidgetRenderer.RenderPopups(canvas, input);
        return bitmap;
    }
    private sealed class Field : Widget
    {
        public Field() { IsFocusable = true; }
        public override void Draw(DrawingContext context) { }
    }

    internal static void AccessTextAndItems()
    {
        Check(AccessText.Parse("&File") == ("File", 0), "Ampersand marks the access key");
        Check(AccessText.Parse("Save &As...") == ("Save As...", 5), "Marker in the middle");
        Check(AccessText.Parse("Fish && &Chips") == ("Fish & Chips", 7), "Double ampersand is literal");
        Check(AccessText.Parse("Edit") == ("Edit", 0), "First letter by default");
        Check(AccessText.Parse("Edit", false) == ("Edit", -1), "No implicit key when asked");
        Check(AccessText.Parse("…  42") == ("…  42", 3), "First letter or digit");
        Check(AccessText.CharOf(Key.F) == 'f' && AccessText.CharOf(Key.D0) == '0' && AccessText.CharOf(Key.Tab) is null, "Key characters");
        Check(new KeyGesture(Key.S, KeyModifiers.Control).ToString() == "Ctrl+S", "Gesture text");
        Check(new KeyGesture(Key.D1, KeyModifiers.Control | KeyModifiers.Shift).ToString() == "Ctrl+Shift+1", "Gesture digit text");
        Check(new KeyGesture(Key.S, KeyModifiers.Control).Matches(new KeyEvent(Key.S, true, KeyModifiers.Control | KeyModifiers.NumLock)), "Lock keys are ignored");
        Check(!new KeyGesture(Key.S, KeyModifiers.Control).Matches(new KeyEvent(Key.S, true, KeyModifiers.Control | KeyModifiers.Shift)), "Extra modifiers do not match");

        var item = new MenuItem("Save &As...");
        Check(item.DisplayText == "Save As..." && item.EffectiveAccessKey == ('A', 5), "Item access key");
        item.AccessKey = 'v';
        Check(item.EffectiveAccessKey == ('v', 2), "Explicit access key is found in the text");
        var menu = new MenuFlyout();
        var a = menu.Items.Add("Cut", shortcut: new KeyGesture(Key.X, KeyModifiers.Control));
        Check(a.DisplayShortcut == "Ctrl+X", "Shortcut text comes from the gesture");
        a.ShortcutText = "⌘X";
        Check(a.DisplayShortcut == "⌘X", "Shortcut text override");
        Throws<InvalidOperationException>(() => new MenuFlyout().Items.Add(a));
        Throws<ArgumentNullException>(() => menu.Items.Add((MenuItemBase)null!));
        var parent = new MenuItem("Parent");
        var child = new MenuItem("Child");
        parent.Items.Add(child);
        Throws<InvalidOperationException>(() => child.Items.Add(parent));
        var loop = new MenuItem("Loop");
        child.Items.Add(loop);
        Throws<InvalidOperationException>(() => loop.Items.Add(parent));
        Check(child.Parent == parent && parent.HasItems, "Parent links");

        var bold = new ToggleMenuItem("Bold");
        int toggled = 0; bold.CheckedChanged += () => toggled++;
        bold.PerformClick(); Check(bold.IsChecked && toggled == 1, "Toggle checks");
        bold.PerformClick(); Check(!bold.IsChecked && toggled == 2, "Toggle unchecks");
        var group = new MenuFlyout();
        var left = new RadioMenuItem("Left", "align", true); var center = new RadioMenuItem("Center", "align"); var other = new RadioMenuItem("Big", "size", true);
        group.Items.Add(left); group.Items.Add(center); group.Items.Add(other);
        center.PerformClick();
        Check(center.IsChecked && !left.IsChecked && other.IsChecked, "Radio items uncheck their group only");
        center.PerformClick();
        Check(center.IsChecked, "Clicking a checked radio keeps it checked");
        int clicks = 0; var off = new MenuItem("Off", () => clicks++) { IsEnabled = false };
        off.PerformClick();
        Check(clicks == 0, "Disabled items do not invoke");
        Throws<ArgumentOutOfRangeException>(() => new MenuFlyout().Style = new MenuStyle { ItemHeight = 0 });
    }

    private static (MenuBar Bar, MenuItem File, MenuItem Edit, MenuItem Save, MenuItem Recent, List<string> Log) Bar()
    {
        var log = new List<string>();
        var bar = new MenuBar { X = 0, Y = 0, Width = 500, Height = 30 };
        var file = bar.Add("&File");
        file.Items.Add("&New", () => log.Add("new"), new KeyGesture(Key.N, KeyModifiers.Control));
        var save = file.Items.Add("&Save", () => log.Add("save"), new KeyGesture(Key.S, KeyModifiers.Control));
        file.Items.AddSeparator();
        var recent = new MenuItem("&Recent");
        recent.Items.Add("one.txt", () => log.Add("one"));
        recent.Items.Add("two.txt", () => log.Add("two"));
        file.Items.Add(recent);
        file.Items.Add("E&xit", () => log.Add("exit"));
        var edit = bar.Add("&Edit");
        edit.Items.Add("&Undo", () => log.Add("undo"), new KeyGesture(Key.Z, KeyModifiers.Control));
        bar.Add("&Help").Click += () => log.Add("help");
        return (bar, file, edit, save, recent, log);
    }

    internal static void MenuBarKeyboard()
    {
        var (bar, file, edit, _, recent, log) = Bar();
        var field = new Field { X = 0, Y = 100, Width = 100, Height = 30 };
        var (input, root) = Host(600, 400, bar, field);
        input.Focus(field);
        var invoked = new List<string>(); bar.ItemInvoked += i => invoked.Add(i.DisplayText);

        // Alt+F opens File with its first item highlighted.
        AltKey(input, Key.F);
        Check(bar.OpenItem == file && bar.OpenMenu!.HighlightedItem?.DisplayText == "New", "Alt+F opens File");
        Check(input.FocusedWidget is not Field, "Focus moves into the menu");
        Tap(input, Key.Down);
        Check(bar.OpenMenu!.HighlightedItem?.DisplayText == "Save", "Down moves the highlight");
        Tap(input, Key.Down);
        Check(bar.OpenMenu!.HighlightedItem == recent, "Separators are skipped");
        Tap(input, Key.Right);
        var sub = bar.OpenMenu!.OpenSubmenu;
        Check(sub is { IsOpen: true } && sub.HighlightedItem?.DisplayText == "one.txt", "Right opens a submenu");
        Tap(input, Key.Left);
        Check(!sub!.IsOpen && bar.OpenItem == file, "Left closes the submenu only");
        Tap(input, Key.Right); Tap(input, Key.Down); Tap(input, Key.Enter);
        Check(log.SequenceEqual(["two"]) && bar.OpenMenu is null && !bar.IsActive, "Enter invokes and closes everything");
        Check(input.FocusedWidget == field, "Focus returns to where it was");
        Check(invoked.SequenceEqual(["two.txt"]), "ItemInvoked is raised");

        // Access keys inside an open menu, Left/Right between menus, Escape steps back.
        AltKey(input, Key.F);
        Tap(input, Key.Right);
        Check(bar.OpenItem == edit, "Right in a menu opens the next menu");
        Tap(input, Key.Left);
        Check(bar.OpenItem == file, "Left opens the previous menu");
        Tap(input, Key.X);
        Check(log[^1] == "exit" && bar.OpenMenu is null, "A letter invokes the item with that access key");
        AltKey(input, Key.E);
        Tap(input, Key.Escape);
        Check(bar.OpenMenu is null && bar.IsActive && bar.HighlightedItem == edit, "Escape closes the menu and keeps the title highlighted");
        Tap(input, Key.Escape);
        Check(!bar.IsActive && input.FocusedWidget == field, "A second Escape leaves the bar");

        // Alt tap and F10 focus the bar; arrows move; Down opens.
        input.ProcessKey(new(Key.LeftAlt, true, KeyModifiers.Alt));
        Check(input.AreAccessKeyCuesShown, "Holding Alt shows access-key cues");
        input.ProcessKey(new(Key.LeftAlt, false));
        Check(bar.IsActive && bar.HighlightedItem == file && bar.OpenMenu is null, "Tapping Alt highlights the first title");
        Check(input.AreAccessKeyCuesShown, "Cues stay on while the bar is active");
        Tap(input, Key.Right);
        Check(bar.HighlightedItem == edit, "Right moves between titles");
        Tap(input, Key.Down);
        Check(bar.OpenItem == edit, "Down opens the highlighted title");
        input.ProcessKey(new(Key.LeftAlt, true, KeyModifiers.Alt)); input.ProcessKey(new(Key.LeftAlt, false));
        Check(bar.OpenMenu is null && !bar.IsActive && input.FocusedWidget == field, "Tapping Alt again closes everything");
        Check(!input.AreAccessKeyCuesShown, "Cues go away");
        Tap(input, Key.F10);
        Check(bar.IsActive, "F10 activates the bar");
        Tap(input, Key.H);
        Check(log[^1] == "help" && !bar.IsActive, "A title without a menu is a command");
        // Alt combined with another key is not a tap.
        input.ProcessKey(new(Key.LeftAlt, true, KeyModifiers.Alt)); Tap(input, Key.Tab, KeyModifiers.Alt); input.ProcessKey(new(Key.LeftAlt, false));
        Check(!bar.IsActive, "Alt+Tab is not an Alt tap");
        AltKey(input, Key.Q);
        Check(bar.OpenMenu is null, "Unknown access keys do nothing");

        // Shortcuts work anywhere in the window.
        Tap(input, Key.S, KeyModifiers.Control);
        Check(log[^1] == "save", "Ctrl+S invokes Save");
        file.Items[1].IsVisible = true;
        ((MenuItem)file.Items[1]).IsEnabled = false;
        int count = log.Count;
        Tap(input, Key.S, KeyModifiers.Control);
        Check(log.Count == count, "Disabled items ignore their shortcut");
        bar.AreShortcutsEnabled = false;
        Tap(input, Key.N, KeyModifiers.Control);
        Check(log.Count == count, "Shortcuts can be turned off");
        bar.AreAccessKeysEnabled = false;
        AltKey(input, Key.F);
        Check(bar.OpenMenu is null, "Access keys can be turned off");
        _ = root;
    }

    internal static void MenuBarPointer()
    {
        var (bar, file, edit, _, recent, log) = Bar();
        var field = new Field { X = 0, Y = 300, Width = 100, Height = 30 };
        var (input, root) = Host(600, 400, bar, field);
        input.Focus(field);
        Point fileAt = Center(bar.GetItemBounds(file)), editAt = Center(bar.GetItemBounds(edit));
        Click(input, fileAt);
        Check(bar.OpenItem == file && input.FocusedWidget is not Field, "Clicking a title opens its menu");
        Check(bar.OpenMenu!.HighlightedItem is null, "Pointer-opened menus have no highlight");
        Check(bar.OpenMenu.Bounds.Y >= bar.ActualHeight - 1, "The menu drops below the bar");
        input.ProcessPointer(Mouse(PointerEventKind.Move, editAt));
        Check(bar.OpenItem == edit, "Hovering another title switches menus");
        Click(input, editAt);
        Check(bar.OpenMenu is null && input.FocusedWidget == field, "Clicking the open title closes it and restores focus");

        Click(input, fileAt);
        var menu = bar.OpenMenu!;
        menu.Style = menu.Style with { SubmenuOpenDelay = TimeSpan.Zero };
        Rect b = menu.Bounds;
        float row = menu.Style.ItemHeight, top = b.Y + menu.Style.Padding.Top;
        float sepH = menu.Style.SeparatorThickness + 2 * menu.Style.SeparatorMargin;
        Point recentAt = new(b.X + 40, top + row * 2 + sepH + row / 2);
        input.ProcessPointer(Mouse(PointerEventKind.Move, recentAt));
        Check(menu.HighlightedItem == recent && menu.OpenSubmenu is { IsOpen: true }, "Hovering a submenu item opens it");
        var sub = menu.OpenSubmenu!;
        Check(sub.Bounds.X >= b.X + b.Width - 1, "The submenu opens to the right");
        Click(input, new(sub.Bounds.X + 30, sub.Bounds.Y + menu.Style.Padding.Top + row / 2));
        Check(log.SequenceEqual(["one"]) && bar.OpenMenu is null && !sub.IsOpen, "Clicking a submenu item invokes it and closes all");
        Check(input.FocusedWidget == field, "Focus is restored after invoking");

        Click(input, fileAt);
        Click(input, new(300, 350));
        Check(bar.OpenMenu is null, "Clicking outside closes the menu");
        Click(input, fileAt);
        Click(input, new(bar.OpenMenu!.Bounds.X + 30, top + row / 2));
        Check(log[^1] == "new", "Clicking an item invokes it");

        // Rendering: the open title and the menu are drawn; access keys are underlined with Alt held.
        file.Items.Add(new MenuHeader("Recent files"));
        Click(input, fileAt);
        using (var bitmap = Render(root, input, 600, 400))
        {
            var t = bar.GetItemBounds(file);
            var px = bitmap.GetPixel((int)t.X + 2, (int)(t.Y + t.Height / 2));
            Check(Math.Abs(px.Red - bar.OpenBackground.R) <= 2 && Math.Abs(px.Blue - bar.OpenBackground.B) <= 2, "Open title is highlighted");
            Check(bitmap.GetPixel((int)(bar.OpenMenu!.Bounds.X + bar.OpenMenu.Bounds.Width - 6), (int)(bar.OpenMenu.Bounds.Y + bar.OpenMenu.Bounds.Height / 2)) == SKColors.White, "The menu background is drawn");
        }
        bar.Deactivate();
        Check(CountDark(bar, input, root, file, false) < CountDark(bar, input, root, file, true), "Holding Alt underlines the access key");
        bar.AccessKeyCues = AccessKeyCueVisibility.Always;
        Check(CountDark(bar, input, root, file, false) == CountDark(bar, input, root, file, true), "Always shows cues without Alt");
    }
    private static int CountDark(MenuBar bar, InputManager input, Container root, MenuItem title, bool alt)
    {
        if (alt) input.ProcessKey(new(Key.LeftAlt, true, KeyModifiers.Alt));
        using var bitmap = Render(root, input, 600, 400);
        if (alt) { input.ProcessKey(new(Key.LeftAlt, false)); bar.Deactivate(); }
        var t = bar.GetItemBounds(title);
        int dark = 0;
        for (int y = (int)t.Y; y < (int)(t.Y + t.Height); y++)
            for (int x = (int)t.X; x < (int)(t.X + t.Width); x++)
            { var p = bitmap.GetPixel(x, y); if (p.Red < 120 && p.Green < 120) dark++; }
        return dark;
    }

    internal static void ContextMenuAndButton()
    {
        var log = new List<string>();
        var field = new Field { X = 50, Y = 50, Width = 200, Height = 100 };
        var context = new MenuFlyout();
        context.Items.Add(new MenuHeader("Clipboard"));
        context.Items.Add("Cu&t", () => log.Add("cut"), new KeyGesture(Key.X, KeyModifiers.Control));
        context.Items.Add("&Copy", () => log.Add("copy"));
        context.Items.Add("&Paste", () => log.Add("paste")).IsEnabled = false;
        context.Items.Add(new MenuItem("&Delete", () => log.Add("delete")) { IconText = "🗑", Description = "Removes the selection" });
        field.ContextFlyout = context;
        var button = new MenuButton { X = 300, Y = 50, Width = 140, Height = 36, Text = "Export" };
        button.Items.Add("PDF", () => log.Add("pdf"));
        button.Items.Add("PNG", () => log.Add("png"));
        var (input, root) = Host(600, 400, field, button);

        Click(input, new(120, 80), PointerButton.Secondary);
        Check(context.IsOpen && input.FocusedWidget is not null, "Right-click opens the context menu");
        Check(Math.Abs(context.Bounds.X - 120) < 1 && Math.Abs(context.Bounds.Y - 80) < 1, "The context menu opens at the pointer");
        Tap(input, Key.C);
        Check(log.SequenceEqual(["copy"]) && !context.IsOpen && input.FocusedWidget == field, "Access key in a context menu");
        Tap(input, Key.F10, KeyModifiers.Shift);
        Check(context.IsOpen && context.HighlightedItem?.DisplayText == "Cut", "Shift+F10 opens the context menu with the first item highlighted");
        Tap(input, Key.Down); Tap(input, Key.Down);
        Check(context.HighlightedItem?.DisplayText == "Delete", "Disabled items and headers are skipped");
        Tap(input, Key.Escape);
        Check(!context.IsOpen && input.FocusedWidget == field, "Escape closes the context menu");
        Tap(input, Key.ContextMenu);
        Check(context.IsOpen, "The Menu key opens the context menu");
        Tap(input, Key.X, KeyModifiers.Control);
        Check(log[^1] == "cut" && !context.IsOpen, "Shortcuts work inside an open menu");
        using (var bitmap = Render(root, input, 600, 400)) { }

        Click(input, Center(new(button.X, button.Y, button.ActualWidth, button.ActualHeight)));
        Check(button.IsMenuOpen, "MenuButton opens its menu");
        Tap(input, Key.Escape);
        Check(!button.IsMenuOpen, "Escape closes it");
        button.IsSplit = true;
        int primary = 0; button.Click += () => primary++;
        LayoutEngine.Layout(root, new(600, 400));
        Click(input, new(button.X + 20, button.Y + 18));
        Check(primary == 1 && !button.IsMenuOpen, "The main part of a split button clicks");
        Rect arrow = button.ArrowBounds;
        Click(input, new(button.X + arrow.X + arrow.Width / 2, button.Y + 18));
        Check(button.IsMenuOpen && primary == 1, "The arrow part of a split button opens the menu");
        Tap(input, Key.Escape);
        input.Focus(button);
        Tap(input, Key.Down);
        Check(button.IsMenuOpen && button.Flyout.HighlightedItem?.DisplayText == "PDF", "Down opens the menu from the keyboard");
        Tap(input, Key.Enter);
        Check(log[^1] == "pdf" && input.FocusedWidget == button, "Invoking returns focus to the button");
    }

    internal static void MenuScrolling()
    {
        var host = new Field { X = 10, Y = 10, Width = 50, Height = 20 };
        var (input, root) = Host(300, 200, host);
        var menu = new MenuFlyout();
        for (int i = 0; i < 40; i++) menu.Items.Add($"Item {i}");
        Check(menu.ShowAt(host), "Opens");
        Check(menu.Bounds.Height <= 200, "The menu fits the window");
        input.Focus(menu.panel);
        Tap(input, Key.End);
        Check(menu.HighlightedItem?.DisplayText == "Item 39", "End highlights the last item");
        using (var bitmap = Render(root, input, 300, 200))
        {
            var s = menu.Style.ScrollBarStyle;
            Rect b = menu.Bounds;
            bool bar = false;
            for (int y = (int)b.Y + 4; y < (int)(b.Y + b.Height - 4); y++)
            {
                var p = bitmap.GetPixel((int)(b.X + b.Width - menu.Style.Padding.Right - s.Inset - s.Thickness / 2), y);
                if (p.Red < 160) bar = true; // the thumb, at the bottom after End
            }
            Check(bar, "The built-in scrollbar is drawn");
        }
        Tap(input, Key.Home);
        Check(menu.HighlightedItem?.DisplayText == "Item 0", "Home goes back to the top");
        Tap(input, Key.I);
        Check(menu.HighlightedItem?.DisplayText == "Item 1", "Several matches cycle the highlight");
        Throws<ArgumentNullException>(() => menu.ShowAt(null!));
        Check(!new MenuFlyout().ShowAt(host), "An empty menu does not open");
    }

    internal static void AccordionBehavior()
    {
        var acc = new Accordion { X = 0, Y = 0, Width = 300, Height = 400, IsAnimated = false };
        var (input, root) = Host(300, 400, acc);
        var a = acc.Items.Add("General", new Field { Height = 80 }, isExpanded: true);
        var b = acc.Items.Add("Privacy", new Field { Height = 60 });
        var c = new AccordionItem("Locked", new Field { Height = 40 }) { IsEnabled = false, Description = "Admins only" };
        acc.Items.Add(c);
        LayoutEngine.Layout(root, new(300, 400));
        Check(a.Content!.Parent is not null && b.Content!.Parent is not null && b.Content.Parent!.Parent is null, "Only expanded content is hosted");
        Check(acc.GetContentBounds(a).Height == 80 + acc.ContentPadding.Vertical, "Expanded content gets its height");
        Check(acc.GetHeaderBounds(b).Y == acc.GetHeaderBounds(a).Y + acc.HeaderHeight + 80 + acc.ContentPadding.Vertical, "Headers stack under content");
        Check(acc.GetHeaderBounds(c).Height == acc.DescriptionHeaderHeight, "Descriptions make taller headers");
        Throws<InvalidOperationException>(() => new Accordion().Items.Add(a));
        Throws<ArgumentNullException>(() => acc.Items.Add((AccordionItem)null!));

        var events = new List<string>();
        acc.Expanded += i => events.Add("+" + i.Header); acc.Collapsed += i => events.Add("-" + i.Header);
        Click(input, Center(acc.GetHeaderBounds(b)));
        LayoutEngine.Layout(root, new(300, 400));
        Check(a.IsExpanded && b.IsExpanded && events.SequenceEqual(["+Privacy"]), "Multiple mode keeps others open");
        Click(input, Center(acc.GetHeaderBounds(c)));
        Check(!c.IsExpanded, "Disabled sections do not toggle");
        acc.ExpandMode = AccordionExpandMode.Single;
        Check(a.IsExpanded && !b.IsExpanded, "Single mode keeps only the first open section");
        LayoutEngine.Layout(root, new(300, 400));
        Click(input, Center(acc.GetHeaderBounds(b)));
        Check(!a.IsExpanded && b.IsExpanded, "Single mode collapses the others");
        LayoutEngine.Layout(root, new(300, 400));
        Click(input, Center(acc.GetHeaderBounds(b)));
        Check(!b.IsExpanded, "Single mode can collapse the open section");
        acc.ExpandMode = AccordionExpandMode.SingleAlwaysOpen;
        b.IsExpanded = true;
        LayoutEngine.Layout(root, new(300, 400));
        Click(input, Center(acc.GetHeaderBounds(b)));
        Check(b.IsExpanded, "SingleAlwaysOpen keeps the open section");
        acc.CollapseAll();
        Check(b.IsExpanded, "CollapseAll respects SingleAlwaysOpen");
        acc.ExpandMode = AccordionExpandMode.Multiple;
        acc.ExpandAll();
        Check(a.IsExpanded && b.IsExpanded && c.IsExpanded, "ExpandAll in Multiple mode");
        acc.CollapseAll();
        Check(!a.IsExpanded && !b.IsExpanded, "CollapseAll");

        // Keyboard.
        input.Focus(acc);
        Check(acc.FocusedItem == b, "The last clicked header keeps focus");
        Tap(input, Key.Home);
        Check(acc.FocusedItem == a, "Home");
        Tap(input, Key.Space);
        Check(a.IsExpanded, "Space toggles");
        Tap(input, Key.End);
        Check(acc.FocusedItem == b, "End skips disabled sections");
        Tap(input, Key.Up);
        Check(acc.FocusedItem == a, "Up");
        Tap(input, Key.Enter);
        Check(!a.IsExpanded, "Enter toggles");
        // Focus inside collapsing content returns to the accordion.
        a.IsExpanded = true;
        LayoutEngine.Layout(root, new(300, 400));
        input.Focus(a.Content);
        Check(input.FocusedWidget == a.Content, "Content takes focus");
        a.IsExpanded = false;
        Check(input.FocusedWidget == acc, "Collapsing moves focus out of hidden content");
    }

    internal static void AccordionAnimationAndRendering()
    {
        long now = 0;
        var acc = new Accordion { X = 0, Y = 0, Width = 300, Height = 300, Clock = () => now, AnimationDuration = TimeSpan.FromMilliseconds(200) };
        var (input, root) = Host(300, 300, acc);
        var a = acc.Items.Add("General", new Field { Height = 100 });
        LayoutEngine.Layout(root, new(300, 300));
        a.IsExpanded = true;
        Check(a.Content!.Parent is not null, "Content is hosted as soon as expanding starts");
        void Frame() { using (Render(root, input, 300, 300)) { } LayoutEngine.Layout(root, new(300, 300)); }
        LayoutEngine.Layout(root, new(300, 300));
        Check(acc.GetContentBounds(a).Height == 0, "The animation starts collapsed");
        now = System.Diagnostics.Stopwatch.Frequency / 10;
        Frame();
        float half = acc.GetContentBounds(a).Height;
        Check(half > 0 && half < 100 + acc.ContentPadding.Vertical, "Height grows during the animation");
        now = System.Diagnostics.Stopwatch.Frequency;
        Frame();
        Check(acc.GetContentBounds(a).Height == 100 + acc.ContentPadding.Vertical, "Animation finishes at full height");
        a.IsExpanded = false;
        Check(a.Content.Parent is not null, "Collapsing content stays until the animation ends");
        now += System.Diagnostics.Stopwatch.Frequency;
        Frame(); Frame();
        Check(a.Content.Parent?.Parent is null, "Collapsed content leaves the tree");
        acc.IsAnimated = false;

        foreach (var variant in Enum.GetValues<AccordionVariant>())
        {
            acc.Variant = variant;
            acc.ChevronPlacement = variant == AccordionVariant.Flush ? AccordionChevronPlacement.Start : AccordionChevronPlacement.End;
            a.IsExpanded = true;
            LayoutEngine.Layout(root, new(300, 300));
            using var bitmap = Render(root, input, 300, 300);
            var h = acc.GetHeaderBounds(a);
            var bg = bitmap.GetPixel((int)(h.X + h.Width / 2), (int)(h.Y + 3));
            Check(variant == AccordionVariant.Flush ? bg == SKColors.Black : bg == SKColors.White, $"{variant} header background is drawn (Flush draws none)");
            int chevronX = variant == AccordionVariant.Flush ? (int)(h.X + acc.HeaderPadding) : (int)(h.X + h.Width - acc.HeaderPadding - acc.ChevronSize - 4);
            bool chevron = false;
            for (int y = (int)h.Y; y < (int)(h.Y + h.Height); y++) for (int x = chevronX; x < chevronX + (int)acc.ChevronSize + 6; x++) if (bitmap.GetPixel(x, y).Red < 200) chevron = true;
            Check(chevron, $"{variant} draws the chevron");
        }
    }
}
