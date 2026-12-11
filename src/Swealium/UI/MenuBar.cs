using Swealium.Accessibility;
using Swealium.Graphics;
using Swealium.Input;
namespace Swealium.UI;

/// <summary>How a menu bar title is being drawn.</summary>
[Flags]
public enum MenuBarItemState { None = 0, Hovered = 1, Highlighted = 2, Open = 4, Disabled = 8 }

/// <summary>
/// A row of menu titles ("&amp;File", "&amp;Edit", ...) that open drop-down <see cref="MenuFlyout"/>s. Desktop keyboard
/// behavior: Alt+letter opens the menu whose access key matches (Alt+F opens File), tapping Alt or pressing F10 moves
/// focus to the bar, Left/Right move between titles (also from an open menu), Down/Enter/Space open, Escape steps back,
/// and item shortcuts such as Ctrl+S work anywhere in the window. Access keys are underlined while Alt is held or the bar
/// is driven from the keyboard; set <see cref="AccessKeyCues"/> to Always to underline them all the time.
/// A title without items acts as a command.
/// </summary>
public class MenuBar : Widget, IAccessKeyScope
{
    private TextStyle textStyle = new() { FontSize = 14, Foreground = new(30, 36, 48) };
    private MenuStyle menuStyle = new();
    private readonly Dictionary<MenuItem, MenuFlyout> flyouts = [];
    private readonly List<(MenuItem Item, Rect Bounds)> titles = [];
    private MenuFlyout? open;
    private int highlight = -1, hovered = -1;
    private bool active, switching;
    private Widget? savedFocus;
    private float itemPadding = 10, itemSpacing = 2;

    public MenuBar()
    {
        Items = new MenuItemCollection(null);
        Items.ItemsChanged += InvalidateLayout;
        Padding = new Thickness(4, 2);
        Accessibility.Role = AccessibilityRole.MenuBar;
    }
    /// <summary>The top-level titles. Their <see cref="MenuItem.Items"/> are the drop-down menus.</summary>
    public MenuItemCollection Items { get; }
    /// <summary>Adds a top-level menu and returns it, so its items can be added: <c>bar.Add("&amp;File").Items.Add(...)</c>.</summary>
    public MenuItem Add(string text) { var item = new MenuItem(text); Items.Add(item); return item; }

    public TextStyle TextStyle { get => textStyle; set { ArgumentNullException.ThrowIfNull(value); value.Validate(); textStyle = value; InvalidateLayout(); } }
    public Color Background { get; set; } = new(246, 247, 250);
    public Color BorderColor { get; set; } = new(222, 226, 233);
    /// <summary>Thickness of the bottom border. Default 1.</summary>
    public float BorderThickness { get; set; } = 1;
    public Color HoverBackground { get; set; } = new(232, 236, 244);
    public Color OpenBackground { get; set; } = new(220, 228, 244);
    /// <summary>Background of the title highlighted from the keyboard.</summary>
    public Color HighlightBackground { get; set; } = new(220, 228, 244);
    public Color? OpenForeground { get; set; }
    public Color DisabledForeground { get; set; } = new(166, 172, 184);
    public CornerRadii ItemRadii { get; set; } = new(4);
    /// <summary>Horizontal padding inside each title. Default 10.</summary>
    public float ItemPadding { get => itemPadding; set { CheckBox.ValidateNonNegative(value); itemPadding = value; InvalidateLayout(); } }
    /// <summary>Gap between titles. Default 2.</summary>
    public float ItemSpacing { get => itemSpacing; set { CheckBox.ValidateNonNegative(value); itemSpacing = value; InvalidateLayout(); } }
    public float AccessKeyUnderlineThickness { get; set; } = 1;
    /// <summary>When title access keys are underlined. Default WhenAltPressed, as on Windows.</summary>
    public AccessKeyCueVisibility AccessKeyCues { get; set; } = AccessKeyCueVisibility.WhenAltPressed;
    /// <summary>When access keys in the drop-down menus are underlined. Default WhenAltPressed.</summary>
    public AccessKeyCueVisibility MenuAccessKeyCues { get; set; } = AccessKeyCueVisibility.WhenAltPressed;
    /// <summary>Appearance of the drop-down menus and their submenus.</summary>
    public MenuStyle MenuStyle
    {
        get => menuStyle;
        set { ArgumentNullException.ThrowIfNull(value); value.Validate(); menuStyle = value; foreach (var f in flyouts.Values) f.Style = value; }
    }
    /// <summary>Whether Alt+letter, Alt and F10 work. Default true.</summary>
    public bool AreAccessKeysEnabled { get; set; } = true;
    /// <summary>Whether item shortcuts such as Ctrl+S work while the bar is in the window. Default true.</summary>
    public bool AreShortcutsEnabled { get; set; } = true;

    /// <summary>The open drop-down, or null.</summary>
    public MenuFlyout? OpenMenu => open is { IsOpen: true } ? open : null;
    /// <summary>The title whose menu is open, or null.</summary>
    public MenuItem? OpenItem => OpenMenu?.barItem;
    /// <summary>True while the bar has keyboard focus from Alt, F10 or a menu.</summary>
    public bool IsActive => active;
    /// <summary>The title highlighted from the keyboard, or null.</summary>
    public MenuItem? HighlightedItem => highlight >= 0 && highlight < titles.Count ? titles[highlight].Item : null;
    /// <summary>Raised when any item in the bar's menus (or a title without a menu) is invoked.</summary>
    public event Action<MenuItem>? ItemInvoked;
    public event Action<MenuItem>? MenuOpened;
    public event Action<MenuItem>? MenuClosed;
    protected virtual void OnItemInvoked(MenuItem item) { }

    /// <summary>The drop-down flyout used for <paramref name="item"/> (created on demand), to customize it.</summary>
    public MenuFlyout GetMenu(MenuItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (!Items.Contains(item)) throw new ArgumentException("The item is not a title of this menu bar.", nameof(item));
        if (!flyouts.TryGetValue(item, out var flyout))
        {
            flyouts[item] = flyout = new MenuFlyout(item.Items, null) { Style = menuStyle };
            flyout.bar = this; flyout.barItem = item;
        }
        flyout.AccessKeyCues = MenuAccessKeyCues;
        return flyout;
    }
    /// <summary>Bounds of a title in the bar's coordinates after layout (empty when hidden).</summary>
    public Rect GetItemBounds(MenuItem item) { foreach (var (i, b) in titles) if (ReferenceEquals(i, item)) return b; return default; }
    /// <summary>Opens <paramref name="item"/>'s menu. With <paramref name="fromKeyboard"/> the first item is highlighted.</summary>
    public bool OpenMenuFor(MenuItem item, bool fromKeyboard = false)
    {
        int index = titles.FindIndex(t => ReferenceEquals(t.Item, item));
        if (index < 0) { Layout(); index = titles.FindIndex(t => ReferenceEquals(t.Item, item)); }
        return index >= 0 && Open(index, fromKeyboard);
    }
    /// <summary>Closes any open menu and leaves keyboard mode, returning focus to where it was.</summary>
    public void Deactivate()
    {
        bool wasActive = active;
        active = false; highlight = -1;
        if (open is { IsOpen: true } flyout) { switching = true; flyout.Close(); switching = false; }
        open = null;
        if (wasActive) Input()?.RequestAccessKeyCues(false);
        RestoreFocus();
    }

    // Layout.
    private void Layout()
    {
        titles.Clear();
        float x = ContentBounds.X, h = ContentBounds.Height;
        foreach (var entry in Items)
        {
            if (!entry.IsVisible || entry is not MenuItem item) continue;
            float w = TextMetrics.Measure(item.DisplayText.Length > 0 ? item.DisplayText : " ", textStyle).Width + itemPadding * 2;
            titles.Add((item, new Rect(x, ContentBounds.Y, w, h)));
            x += w + itemSpacing;
        }
    }
    protected override Size MeasureContent(Size available)
    {
        float width = 0;
        int count = 0;
        foreach (var entry in Items)
            if (entry.IsVisible && entry is MenuItem item) { width += TextMetrics.Measure(item.DisplayText.Length > 0 ? item.DisplayText : " ", textStyle).Width + itemPadding * 2; count++; }
        if (count > 1) width += itemSpacing * (count - 1);
        return new(width, Math.Max(24, TextMetrics.Measure("Ag", textStyle).Height + 10));
    }
    protected override void ArrangeContent(Rect bounds) => Layout();
    private int TitleAt(Point p) { for (int i = 0; i < titles.Count; i++) if (titles[i].Bounds.Contains(p)) return i; return -1; }

    public override void Draw(DrawingContext context)
    {
        if (titles.Count != Items.Count(i => i.IsVisible && i is MenuItem)) Layout();
        context.FillRectangle(new(0, 0, ActualWidth, ActualHeight), Background, Radii);
        if (BorderThickness > 0) context.FillRectangle(new(0, ActualHeight - BorderThickness, ActualWidth, BorderThickness), BorderColor);
        var input = Input();
        bool cues = AccessKeyCues == AccessKeyCueVisibility.Always || (AccessKeyCues == AccessKeyCueVisibility.WhenAltPressed && (active || input?.AreAccessKeyCuesShown == true));
        for (int i = 0; i < titles.Count; i++)
        {
            var (item, bounds) = titles[i];
            var state = MenuBarItemState.None;
            if (!item.IsEnabled || !IsInteractable) state |= MenuBarItemState.Disabled;
            if (i == hovered) state |= MenuBarItemState.Hovered;
            if (i == highlight && active) state |= MenuBarItemState.Highlighted;
            if (open is { IsOpen: true } && ReferenceEquals(open.barItem, item)) state |= MenuBarItemState.Open;
            DrawTitle(context, item, bounds, state, cues);
        }
    }
    /// <summary>Draws one title. Override to restyle; the base draws the background, text and access-key underline.</summary>
    protected virtual void DrawTitle(DrawingContext context, MenuItem item, Rect bounds, MenuBarItemState state, bool showAccessKey)
    {
        bool disabled = state.HasFlag(MenuBarItemState.Disabled);
        Color? fill = disabled ? (Color?)null : state.HasFlag(MenuBarItemState.Open) ? OpenBackground : state.HasFlag(MenuBarItemState.Highlighted) ? HighlightBackground : state.HasFlag(MenuBarItemState.Hovered) ? HoverBackground : (Color?)null;
        if (fill is { } f) context.FillRectangle(bounds, f, ItemRadii);
        Color fg = disabled ? DisabledForeground : state.HasFlag(MenuBarItemState.Open) && OpenForeground is { } o ? o : textStyle.Foreground;
        var (display, index) = (item.DisplayText, item.EffectiveAccessKey.Index);
        AccessText.Draw(context, display, index, showAccessKey, bounds, textStyle with { Foreground = fg },
            new TextOptions { Wrapping = TextWrapping.None, Alignment = TextAlignment.Center, VerticalAlignment = TextVerticalAlignment.Center }, AccessKeyUnderlineThickness);
    }

    // Opening and closing.
    private InputManager? Input() { Widget top = this; while (top.Parent is not null) top = top.Parent; return top.RootOwner; }
    private void Activate()
    {
        if (active) return;
        var input = Input();
        if (input is null) return;
        var focused = input.FocusedWidget;
        if (focused is not MenuPanel && !ReferenceEquals(focused, this)) savedFocus = focused;
        active = true;
        input.RequestAccessKeyCues(true);
        IsFocusable = true;
        input.Focus(this);
    }
    private void RestoreFocus()
    {
        var input = Input();
        var focused = input?.FocusedWidget;
        if (input is not null && (focused is null || ReferenceEquals(focused, this) || focused is MenuPanel))
        {
            if (savedFocus is not null && input.IsAttachedTo(savedFocus)) input.Focus(savedFocus); else input.Focus(null);
        }
        savedFocus = null;
        IsFocusable = false;
    }
    private bool Open(int index, bool fromKeyboard)
    {
        if (index < 0 || index >= titles.Count) return false;
        var item = titles[index].Item;
        if (!item.IsEnabled || !IsInteractable) return false;
        var input = Input();
        if (!active)
        {
            var focused = input?.FocusedWidget;
            if (focused is not MenuPanel && !ReferenceEquals(focused, this)) savedFocus = focused;
        }
        if (!item.HasItems) { Deactivate(); Invoke(item); return true; }
        var flyout = GetMenu(item);
        if (ReferenceEquals(open, flyout) && flyout.IsOpen) return true;
        if (open is { IsOpen: true } previous) { switching = true; previous.Close(); switching = false; }
        highlight = index;
        open = flyout;
        Rect title = titles[index].Bounds;
        flyout.Placement = PopupPlacement.Bottom;
        if (!flyout.ShowAtRect(this, ToWindow(new Rect(title.X, 0, title.Width, ActualHeight)), fromKeyboard))
        { open = null; return false; }
        MenuOpened?.Invoke(item);
        return true;
    }
    internal void OnMenuClosed(MenuFlyout flyout, PopupCloseReason reason)
    {
        if (flyout.barItem is { } item) MenuClosed?.Invoke(item);
        if (switching || !ReferenceEquals(flyout, open)) return;
        open = null;
        if (reason == PopupCloseReason.Escape) return;
        Deactivate();
    }
    /// <summary>Escape in an open menu: close it and keep the title highlighted, as desktop menus do.</summary>
    internal void EscapeFromMenu(MenuFlyout flyout)
    {
        int index = titles.FindIndex(t => ReferenceEquals(t.Item, flyout.barItem));
        bool keyboard = active;
        switching = true; flyout.Close(); switching = false;
        open = null;
        if (!keyboard) { Activate(); }
        highlight = index;
        Input()?.Focus(this);
    }
    /// <summary>Left/Right in an open menu: open the neighboring title's menu.</summary>
    internal void MoveFromMenu(int step)
    {
        if (open?.barItem is not { } current) return;
        int index = titles.FindIndex(t => ReferenceEquals(t.Item, current));
        int next = Next(index, step);
        if (next < 0 || next == index) return;
        if (!active) { var saved = savedFocus; Activate(); savedFocus ??= saved; }
        if (titles[next].Item.HasItems) Open(next, true);
        else { switching = true; open.Close(); switching = false; open = null; highlight = next; Input()?.Focus(this); }
    }
    private int Next(int from, int step)
    {
        int count = titles.Count;
        for (int n = 1; n <= count; n++)
        {
            int i = ((from + step * n) % count + count) % count;
            if (titles[i].Item.IsEnabled) return i;
        }
        return -1;
    }
    private void Invoke(MenuItem item)
    {
        item.PerformClick();
        RaiseItemInvoked(item);
    }
    internal void RaiseItemInvoked(MenuItem item) { OnItemInvoked(item); ItemInvoked?.Invoke(item); }

    // Input.
    protected override void OnPointerInput(PointerEvent e)
    {
        base.OnPointerInput(e);
        int index = TitleAt(e.Position);
        switch (e.Kind)
        {
            case PointerEventKind.Move:
                hovered = index;
                // With a menu open, hovering another title switches to its menu.
                if (index >= 0 && open is { IsOpen: true } && !ReferenceEquals(open.barItem, titles[index].Item) && titles[index].Item.HasItems) Open(index, false);
                break;
            case PointerEventKind.Leave: hovered = -1; break;
            case PointerEventKind.Down when e.Button == PointerButton.Primary:
                e.Handled = true;
                if (index < 0) break;
                if (open is { IsOpen: true } && ReferenceEquals(open.barItem, titles[index].Item)) { Deactivate(); break; }
                if (titles[index].Item.HasItems) Open(index, false);
                break;
            case PointerEventKind.Up when e.Button == PointerButton.Primary:
                e.Handled = true;
                if (index >= 0 && !titles[index].Item.HasItems && titles[index].Item.IsEnabled) Open(index, false);
                break;
        }
    }
    protected override void OnKeyboardInput(KeyEvent e)
    {
        if (!e.IsDown || !ReferenceEquals(e.Source, this) || !active) return;
        switch (e.Key)
        {
            case Key.Left: highlight = Next(highlight, -1); break;
            case Key.Right: highlight = Next(highlight, 1); break;
            case Key.Home: highlight = Next(-1, 1); break;
            case Key.End: highlight = Next(0, -1); break;
            case Key.Down: case Key.Up: case Key.Enter: case Key.Space: Open(highlight, true); break;
            case Key.Escape: Deactivate(); break;
            case Key.Tab: Deactivate(); return; // let Tab move focus on
            default:
                if (AccessText.CharOf(e.Key) is null || e.Modifiers.HasFlag(KeyModifiers.Control)) return;
                int match = titles.FindIndex(t => t.Item.IsEnabled && AccessText.Matches(t.Item.EffectiveAccessKey.Key, e.Key));
                if (match >= 0) Open(match, true);
                break;
        }
        e.Handled = true;
    }
    protected override void OnFocusChanged()
    {
        // Focus moved somewhere other than our menus (a click elsewhere): leave keyboard mode.
        if (IsFocused || !active) return;
        var focused = Input()?.FocusedWidget;
        if (focused is MenuPanel) return;
        savedFocus = null;
        Deactivate();
    }

    bool IAccessKeyScope.ProcessAccessKey(KeyEvent e)
    {
        if (!AreAccessKeysEnabled || !IsInteractable) return false;
        if (titles.Count == 0) Layout();
        int match = titles.FindIndex(t => t.Item.IsEnabled && AccessText.Matches(t.Item.EffectiveAccessKey.Key, e.Key));
        if (match < 0) return false;
        if (!active) Activate();
        return Open(match, true);
    }
    bool IAccessKeyScope.ProcessMenuKey()
    {
        if (!AreAccessKeysEnabled || !IsInteractable) return false;
        if (active || open is { IsOpen: true }) { Deactivate(); return true; }
        if (titles.Count == 0) Layout();
        int first = Next(-1, 1);
        if (first < 0) return false;
        Activate();
        highlight = first;
        return true;
    }
    bool IAccessKeyScope.ProcessShortcut(KeyEvent e)
    {
        if (!AreShortcutsEnabled || !IsInteractable) return false;
        if (MenuFlyout.FindShortcut(Items, e) is not { } item) return false;
        if (open is { IsOpen: true }) Deactivate();
        Invoke(item);
        return true;
    }

    internal override bool KeepsFocusOnPress => true;
    internal override string? DefaultAccessibilityValue => OpenItem?.DisplayText ?? HighlightedItem?.DisplayText;
}
