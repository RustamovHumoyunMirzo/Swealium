using System.Diagnostics;
using Swealium.Accessibility;
using Swealium.Graphics;
using Swealium.Input;
using Swealium.UI.Effects;
namespace Swealium.UI;

/// <summary>
/// A drop-down, context or sub menu of <see cref="MenuItem"/>s shown in a popup. Use <see cref="ShowAt(Widget)"/> next
/// to a widget, <see cref="ShowAt(Widget, Point)"/> at a point (context menus), or set <see cref="Widget.ContextFlyout"/>
/// to open it on right-click, Shift+F10 or the Menu key. Items with submenus open them on hover, click or Right.
/// Keyboard: Up/Down, Home/End, Right/Left for submenus, Enter/Space to invoke, Escape to close, and letters for access
/// keys. Menus taller than the window scroll with the built-in scrollbar.
/// </summary>
public class MenuFlyout
{
    private MenuStyle style = new();
    private readonly Popup popup;
    internal readonly MenuPanel panel;
    internal readonly MenuFlyout? parentMenu;
    internal MenuFlyout? openSubmenu;
    internal MenuBar? bar;
    internal MenuItem? barItem;
    private Widget? restoreFocus;
    private InputManager? input;
    private readonly Dictionary<MenuItem, MenuFlyout> submenus = [];

    public MenuFlyout() : this(new MenuItemCollection(null), null) { }
    internal MenuFlyout(MenuItemCollection items, MenuFlyout? parent)
    {
        Items = items;
        parentMenu = parent;
        if (parent is not null) { style = parent.style; AccessKeyCues = parent.AccessKeyCues; }
        panel = new MenuPanel(this);
        popup = new Popup { Content = panel, Spacing = parent is null ? 4 : 0, IsLightDismissEnabled = parent is null };
        popup.Closed += reason => OnPopupClosed(reason);
    }

    public MenuItemCollection Items { get; }
    /// <summary>Colors, fonts and sizes; submenus use the same style.</summary>
    public MenuStyle Style
    {
        get => style;
        set { ArgumentNullException.ThrowIfNull(value); value.Validate(); style = value; panel.ApplyStyle(); foreach (var sub in submenus.Values) sub.Style = value; }
    }
    /// <summary>When access keys are underlined. Default Always.</summary>
    public AccessKeyCueVisibility AccessKeyCues { get; set; } = AccessKeyCueVisibility.Always;
    /// <summary>Side of the anchor for <see cref="ShowAt(Widget)"/>; flips when there is no room. Default Bottom.</summary>
    public PopupPlacement Placement { get => popup.Placement; set => popup.Placement = value; }
    /// <summary>
    /// What the open menu blocks: nothing (default), its window, or the application, including the native title bar,
    /// window buttons and close requests, as a native menu does. Submenus follow the menu that opened them.
    /// </summary>
    public PopupModality Modality { get => popup.Modality; set => popup.Modality = value; }
    public bool IsOpen => popup.IsOpen;
    /// <summary>Window-space bounds of the open menu.</summary>
    public Rect Bounds => popup.Bounds;
    /// <summary>The open submenu, or null.</summary>
    public MenuFlyout? OpenSubmenu => openSubmenu;
    /// <summary>The highlighted item, or null.</summary>
    public MenuItem? HighlightedItem => panel.Highlighted;
    public event Action? Opened;
    public event Action? Closed;
    /// <summary>Raised on the top-level menu when any item in it or its submenus is invoked.</summary>
    public event Action<MenuItem>? ItemInvoked;
    protected virtual void OnOpened() { }
    protected virtual void OnClosed() { }

    /// <summary>Opens the menu beside <paramref name="anchor"/> on the <see cref="Placement"/> side. False when it cannot open.</summary>
    public bool ShowAt(Widget anchor) { popup.AnchorRect = null; return Show(anchor, false); }
    /// <summary>Opens the menu at <paramref name="position"/> in <paramref name="anchor"/>'s coordinates, as context menus do.</summary>
    public bool ShowAt(Widget anchor, Point position) => ShowAt(anchor, position, false);
    internal bool ShowAt(Widget anchor, Point position, bool fromKeyboard)
    {
        ArgumentNullException.ThrowIfNull(anchor);
        Point window = anchor.ToWindow(position);
        popup.AnchorRect = new Rect(window.X, window.Y, 0, 0);
        var placement = popup.Placement; popup.Placement = PopupPlacement.Bottom; popup.Spacing = 0;
        bool shown = Show(anchor, fromKeyboard);
        popup.Placement = placement; popup.Spacing = parentMenu is null ? 4 : 0;
        return shown;
    }
    /// <summary>Opens below (or above) a window-space rectangle such as a menu bar title.</summary>
    internal bool ShowAtRect(Widget anchor, Rect window, bool fromKeyboard)
    {
        popup.AnchorRect = window;
        popup.Spacing = 0;
        bool shown = Show(anchor, fromKeyboard);
        popup.Spacing = 4;
        return shown;
    }
    /// <summary>Closes this menu and its submenus.</summary>
    public void Close() => popup.Close();
    /// <summary>The submenu flyout used for <paramref name="item"/>'s items (created on demand).</summary>
    public MenuFlyout GetSubmenu(MenuItem item)
    {
        if (!submenus.TryGetValue(item, out var sub)) submenus[item] = sub = new MenuFlyout(item.Items, this);
        return sub;
    }

    internal bool Show(Widget anchor, bool fromKeyboard)
    {
        ArgumentNullException.ThrowIfNull(anchor);
        if (!Items.Any(i => i.IsVisible)) return false;
        Widget top = anchor; while (top.Parent is not null) top = top.Parent;
        input = top.RootOwner;
        var focus = input?.FocusedWidget;
        bool wasOpen = popup.IsOpen;
        panel.Reset(fromKeyboard);
        if (!popup.Open(anchor)) return false;
        if (!wasOpen && parentMenu is null) restoreFocus = focus;
        if (parentMenu is null || fromKeyboard) input?.Focus(panel);
        if (!wasOpen) { OnOpened(); Opened?.Invoke(); }
        return true;
    }
    internal void ShowSubmenu(MenuPanel parentPanel, Rect row, bool fromKeyboard)
    {
        popup.Placement = PopupPlacement.Right;
        Rect bounds = parentPanel.TransformedBounds;
        popup.AnchorRect = new Rect(bounds.X, row.Y - style.Padding.Top, bounds.Width, row.Height);
        Show(parentPanel, fromKeyboard);
    }
    internal void Layout() { if (popup.IsOpen) popup.Layout(); }
    internal MenuFlyout Root { get { var m = this; while (m.parentMenu is not null) m = m.parentMenu; return m; } }
    internal InputManager? Input => input;
    internal bool CuesShown => AccessKeyCues == AccessKeyCueVisibility.Always ||
        (AccessKeyCues == AccessKeyCueVisibility.WhenAltPressed && (panel.OpenedFromKeyboard || Root.panel.OpenedFromKeyboard || input?.AreAccessKeyCuesShown == true));

    private void OnPopupClosed(PopupCloseReason reason)
    {
        openSubmenu?.Close();
        openSubmenu = null;
        if (parentMenu is not null && ReferenceEquals(parentMenu.openSubmenu, this)) parentMenu.openSubmenu = null;
        var focused = input?.FocusedWidget;
        bool focusInMenus = focused is not null && (ReferenceEquals(focused, panel) || IsMenuPanel(focused));
        if (parentMenu is null)
        {
            if (focusInMenus || focused is null) { if (restoreFocus is not null && input?.IsAttachedTo(restoreFocus) == true) input.Focus(restoreFocus); else input?.Focus(null); }
            restoreFocus = null;
            bar?.OnMenuClosed(this, reason);
        }
        else if (focusInMenus && parentMenu.IsOpen) input?.Focus(parentMenu.panel);
        OnClosed();
        Closed?.Invoke();
    }
    private static bool IsMenuPanel(Widget widget) => widget is MenuPanel;
    /// <summary>Closes the whole chain and invokes the item.</summary>
    internal void Invoke(MenuItem item)
    {
        var root = Root;
        root.Close();
        item.PerformClick();
        root.ItemInvoked?.Invoke(item);
        root.bar?.RaiseItemInvoked(item);
    }
    /// <summary>Invokes the first enabled item (here or in submenus) whose shortcut matches.</summary>
    internal bool TryShortcut(KeyEvent e)
    {
        var item = FindShortcut(Items, e);
        if (item is null) return false;
        Invoke(item);
        return true;
    }
    internal static MenuItem? FindShortcut(IEnumerable<MenuItemBase> items, KeyEvent e)
    {
        foreach (var entry in items)
        {
            if (!entry.IsVisible || entry is not MenuItem { IsEnabled: true } item) continue;
            if (item.Shortcut is { } gesture && gesture.Matches(e) && !item.HasItems) return item;
            if (FindShortcut(item.Items, e) is { } nested) return nested;
        }
        return null;
    }
}

/// <summary>How a menu item is being drawn.</summary>
[Flags]
public enum MenuItemState { None = 0, Highlighted = 1, Disabled = 2, Checked = 4, SubmenuOpen = 8 }

/// <summary>The drawn list of a <see cref="MenuFlyout"/>, shown as popup content.</summary>
internal sealed class MenuPanel : Widget
{
    private readonly MenuFlyout owner;
    private readonly List<(MenuItemBase Item, float Y, float Height)> rows = [];
    private readonly ScrollBarController bars = new(ScrollDirection.Vertical);
    private readonly DropShadow shadow = new();
    private float scroll, contentHeight;
    private int highlight = -1, pending = -1;
    private long pendingSince;
    private PointerId? pressPointer;

    public MenuPanel(MenuFlyout owner)
    {
        this.owner = owner;
        IsFocusable = true;
        FocusStroke = default;
        Effects.Add(shadow);
        Accessibility.Role = AccessibilityRole.Menu;
        owner.Items.ItemsChanged += () => { var item = Highlighted; BuildRows(); highlight = item is null ? -1 : rows.FindIndex(r => ReferenceEquals(r.Item, item)); InvalidateLayout(); };
        ApplyStyle();
    }
    /// <summary>The pointer reached an open submenu: keep its item highlighted and cancel a pending switch.</summary>
    internal void KeepSubmenu(MenuFlyout submenu)
    {
        pending = -1;
        int index = rows.FindIndex(r => r.Item is MenuItem m && ReferenceEquals(m.Items, submenu.Items));
        if (index >= 0) highlight = index;
    }
    internal bool OpenedFromKeyboard { get; private set; }
    internal MenuItem? Highlighted => highlight >= 0 && highlight < rows.Count ? rows[highlight].Item as MenuItem : null;
    private MenuStyle S => owner.Style;
    internal void ApplyStyle()
    {
        var s = S;
        Padding = s.Padding;
        Radii = s.Radii;
        shadow.Color = s.ShadowColor; shadow.Radius = new(s.ShadowRadius, s.ShadowRadius); shadow.Offset = s.ShadowOffset;
        bars.VerticalStyle = s.ScrollBarStyle;
        InvalidateLayout();
    }
    internal void Reset(bool fromKeyboard)
    {
        OpenedFromKeyboard = fromKeyboard;
        scroll = 0; pending = -1;
        BuildRows();
        highlight = fromKeyboard ? NextSelectable(-1, 1) : -1;
    }
    private void BuildRows()
    {
        rows.Clear();
        float y = 0;
        foreach (var item in owner.Items)
        {
            if (!item.IsVisible) continue;
            float h = item switch
            {
                MenuSeparator => S.SeparatorThickness + S.SeparatorMargin * 2,
                MenuHeader => S.HeaderHeight,
                MenuItem { Description: { Length: > 0 } } => S.DescriptionItemHeight,
                _ => S.ItemHeight,
            };
            rows.Add((item, y, h));
            y += h;
        }
        contentHeight = y;
    }
    private bool IconColumn => rows.Any(r => r.Item is ToggleMenuItem or MenuItem { HasIcon: true });
    private static bool Selectable(MenuItemBase item) => item is MenuItem { IsEnabled: true };
    private int NextSelectable(int from, int step)
    {
        int count = rows.Count;
        for (int n = 1; n <= count; n++)
        {
            int i = ((from + step * n) % count + count) % count;
            if (from < 0 && step > 0) i = n - 1;
            if (Selectable(rows[i].Item)) return i;
        }
        return -1;
    }

    protected override Size MeasureContent(Size available)
    {
        BuildRows();
        var s = S;
        float icon = IconColumn ? s.IconColumnWidth : 0, text = 0, shortcut = 0;
        bool arrows = false;
        foreach (var (item, _, _) in rows)
        {
            switch (item)
            {
                case MenuHeader header: text = Math.Max(text, TextMetrics.Measure(header.Text.Length > 0 ? header.Text : " ", s.HeaderStyle).Width); break;
                case MenuItem menu:
                    text = Math.Max(text, TextMetrics.Measure(menu.DisplayText.Length > 0 ? menu.DisplayText : " ", s.TextStyle).Width);
                    if (menu.Description is { Length: > 0 } d) text = Math.Max(text, TextMetrics.Measure(d, s.DescriptionStyle).Width);
                    if (menu.DisplayShortcut.Length > 0) shortcut = Math.Max(shortcut, TextMetrics.Measure(menu.DisplayShortcut, s.ShortcutStyle).Width);
                    arrows |= menu.HasItems;
                    break;
            }
        }
        float width = s.ItemPadding * 2 + icon + text + (shortcut > 0 ? s.ShortcutSpacing + shortcut : 0) + (arrows ? 20 : 0);
        width = Math.Clamp(width, s.MinWidth, Math.Max(s.MinWidth, s.MaxWidth));
        width += bars.Gutters(new(float.PositiveInfinity, available.Height - Padding.Vertical), new(width, contentHeight)).Width;
        return new(width, contentHeight);
    }
    private Rect Viewport
    {
        get
        {
            Rect v = bars.Layout(ContentBounds, new(ContentBounds.Width, contentHeight));
            bars.Offset = new(0, scroll);
            scroll = bars.Offset.Y;
            return v;
        }
    }
    private Rect RowRect(int i) { Rect v = Viewport; return new(v.X, v.Y + rows[i].Y - scroll, v.Width, rows[i].Height); }
    private int RowAt(Point p)
    {
        Rect v = Viewport;
        if (!v.Contains(p)) return -1;
        float y = p.Y - v.Y + scroll;
        for (int i = 0; i < rows.Count; i++) if (y >= rows[i].Y && y < rows[i].Y + rows[i].Height) return i;
        return -1;
    }
    private void ScrollIntoView(int i)
    {
        if (i < 0) return;
        Rect v = Viewport;
        if (rows[i].Y < scroll) scroll = rows[i].Y;
        else if (rows[i].Y + rows[i].Height > scroll + v.Height) scroll = rows[i].Y + rows[i].Height - v.Height;
        _ = Viewport;
    }

    public override void Draw(DrawingContext context)
    {
        UpdatePending();
        var s = S;
        Rect box = new(0, 0, ActualWidth, ActualHeight);
        var radii = s.Radii.Normalize(new(box.Width, box.Height));
        if (s.BorderThickness > 0) ToggleVisuals.Indicator(context, box, radii, s.BorderColor, s.Background, s.BorderThickness);
        else context.FillRectangle(box, s.Background, radii);
        Rect v = Viewport;
        bool cues = owner.CuesShown;
        float icon = IconColumn ? s.IconColumnWidth : 0;
        using (context.PushClip(v))
        {
            for (int i = 0; i < rows.Count; i++)
            {
                Rect row = RowRect(i);
                if (row.Y + row.Height < v.Y || row.Y > v.Y + v.Height) continue;
                switch (rows[i].Item)
                {
                    case MenuSeparator:
                        context.FillRectangle(new(row.X + s.ItemPadding / 2, row.Y + s.SeparatorMargin, row.Width - s.ItemPadding, s.SeparatorThickness), s.SeparatorColor);
                        break;
                    case MenuHeader header:
                        context.DrawText(header.Text, new(row.X + s.ItemPadding, row.Y, row.Width - s.ItemPadding * 2, row.Height), s.HeaderStyle, ToggleVisuals.CaptionOptions);
                        break;
                    case MenuItem item:
                        DrawItem(context, item, row, i, icon, cues);
                        break;
                }
            }
        }
        bars.Draw(context, (c, bar) => ScrollBarController.DrawDefault(c, bar, s.ScrollBarStyle));
    }
    private void DrawItem(DrawingContext context, MenuItem item, Rect row, int index, float icon, bool cues)
    {
        var s = S;
        bool enabled = item.IsEnabled && IsInteractable, highlighted = index == highlight && enabled;
        bool submenuOpen = owner.openSubmenu is { IsOpen: true } sub && ReferenceEquals(sub.Items, item.Items);
        if (highlighted || submenuOpen) context.FillRectangle(row, s.HighlightBackground, s.ItemRadii);
        Color fg = !enabled ? s.DisabledForeground : highlighted && s.HighlightForeground is { } hf ? hf : s.TextStyle.Foreground;
        Rect iconBox = new(row.X + s.ItemPadding, row.Y + (row.Height - s.IconSize) / 2, s.IconSize, s.IconSize);
        if (item is ToggleMenuItem { IsChecked: true } toggle)
        {
            Color check = enabled ? s.CheckColor : s.DisabledForeground;
            float cx = iconBox.X + iconBox.Width / 2, cy = iconBox.Y + iconBox.Height / 2, k = s.IconSize / 16;
            if (toggle is RadioMenuItem) context.FillRectangle(new(cx - 3.5f * k, cy - 3.5f * k, 7 * k, 7 * k), check, new CornerRadii(3.5f * k));
            else { context.DrawLine(new(cx - 5 * k, cy), new(cx - 1.5f * k, cy + 3.5f * k), check, 2); context.DrawLine(new(cx - 1.5f * k, cy + 3.5f * k), new(cx + 5.5f * k, cy - 4 * k), check, 2); }
        }
        else if (item.DrawIcon is { } draw) draw(context, iconBox, fg);
        else if (item.IconText is { Length: > 0 } glyph)
            context.DrawText(glyph, iconBox, s.TextStyle with { Foreground = fg, FontSize = s.IconSize * .9f }, new TextOptions { Wrapping = TextWrapping.None, Alignment = TextAlignment.Center, VerticalAlignment = TextVerticalAlignment.Center });
        float textX = row.X + s.ItemPadding + icon;
        float right = row.X + row.Width - s.ItemPadding - (item.HasItems ? 16 : 0);
        var (display, accessIndex) = (item.DisplayText, item.EffectiveAccessKey.Index);
        var textStyle = s.TextStyle with { Foreground = fg };
        if (item.Description is { Length: > 0 } description)
        {
            float half = row.Height / 2;
            AccessText.Draw(context, display, accessIndex, cues, new(textX, row.Y + 4, right - textX, half - 2), textStyle, BottomCaption, s.AccessKeyUnderlineThickness);
            context.DrawText(description, new(textX, row.Y + half, right - textX, half - 4), s.DescriptionStyle with { Foreground = enabled ? s.DescriptionStyle.Foreground : s.DisabledForeground }, TopCaption);
        }
        else AccessText.Draw(context, display, accessIndex, cues, new(textX, row.Y, right - textX, row.Height), textStyle, ToggleVisuals.CaptionOptions, s.AccessKeyUnderlineThickness);
        if (item.DisplayShortcut is { Length: > 0 } shortcut)
            context.DrawText(shortcut, new(textX, row.Y, right - textX, row.Height), s.ShortcutStyle with { Foreground = enabled ? s.ShortcutStyle.Foreground : s.DisabledForeground },
                new TextOptions { Wrapping = TextWrapping.None, Alignment = TextAlignment.End, VerticalAlignment = TextVerticalAlignment.Center });
        if (item.HasItems)
        {
            float cx = row.X + row.Width - s.ItemPadding - 5, cy = row.Y + row.Height / 2;
            Color arrow = enabled ? s.SubmenuArrowColor : s.DisabledForeground;
            context.DrawLine(new(cx - 2, cy - 4), new(cx + 2, cy), arrow, 1.5f);
            context.DrawLine(new(cx + 2, cy), new(cx - 2, cy + 4), arrow, 1.5f);
        }
    }
    private static readonly TextOptions BottomCaption = new() { Wrapping = TextWrapping.None, VerticalAlignment = TextVerticalAlignment.Bottom };
    private static readonly TextOptions TopCaption = new() { Wrapping = TextWrapping.None, VerticalAlignment = TextVerticalAlignment.Top };

    // Submenus.
    private void SetHighlight(int index, bool fromPointer)
    {
        if (index >= 0 && !Selectable(rows[index].Item)) index = fromPointer ? -1 : highlight;
        if (index == highlight && pending < 0) return;
        highlight = index;
        if (!fromPointer) { ScrollIntoView(index); pending = -1; CloseSubmenuIfOther(); return; }
        // Pointer: open or switch submenus after the delay, so diagonal moves toward an open submenu do not close it.
        pending = index; pendingSince = Clock();
        UpdatePending();
    }
    internal Func<long> Clock { get; set; } = Stopwatch.GetTimestamp;
    private void UpdatePending()
    {
        if (pending == -1 && highlight == -1) return;
        if (pending < -1 || (pending == -1)) return;
        if (Stopwatch.GetElapsedTime(pendingSince, Clock()) < S.SubmenuOpenDelay && S.SubmenuOpenDelay > TimeSpan.Zero) return;
        int index = pending; pending = -1;
        if (index != highlight) return;
        CloseSubmenuIfOther();
        if (index >= 0 && rows[index].Item is MenuItem { HasItems: true } item) OpenSubmenu(index, item, false);
    }
    private void CloseSubmenuIfOther()
    {
        if (owner.openSubmenu is not { } open) return;
        if (Highlighted is { } item && ReferenceEquals(open.Items, item.Items)) return;
        open.Close();
        owner.openSubmenu = null;
    }
    private void OpenSubmenu(int index, MenuItem item, bool fromKeyboard)
    {
        var sub = owner.GetSubmenu(item);
        if (!ReferenceEquals(owner.openSubmenu, sub)) { owner.openSubmenu?.Close(); owner.openSubmenu = sub; }
        sub.ShowSubmenu(this, ToWindow(RowRect(index)), fromKeyboard);
        if (fromKeyboard && sub.IsOpen) sub.panel.highlight = sub.panel.NextSelectable(-1, 1);
    }
    private void Activate(int index, bool fromKeyboard)
    {
        if (index < 0 || rows[index].Item is not MenuItem { IsEnabled: true } item) return;
        if (item.HasItems) { highlight = index; OpenSubmenu(index, item, fromKeyboard); return; }
        owner.Invoke(item);
    }

    protected override void OnPointerInput(PointerEvent e)
    {
        base.OnPointerInput(e);
        _ = Viewport;
        if (pressPointer != e.PointerId && bars.HandlePointer(e)) { scroll = bars.Offset.Y; e.Handled = true; return; }
        switch (e.Kind)
        {
            case PointerEventKind.Move when e.DeviceKind != PointerDeviceKind.Touch:
            {
                owner.parentMenu?.panel.KeepSubmenu(owner);
                int row = RowAt(e.Position);
                if (row >= 0) SetHighlight(row, true);
                break;
            }
            case PointerEventKind.Leave when owner.openSubmenu is not { IsOpen: true }: highlight = -1; pending = -1; break;
            case PointerEventKind.Down when e.Button is PointerButton.Primary or PointerButton.Secondary:
                pressPointer = e.PointerId; e.Handled = true; break;
            case PointerEventKind.Up when pressPointer == e.PointerId:
            {
                pressPointer = null; e.Handled = true;
                int row = RowAt(e.Position);
                if (row >= 0 && Selectable(rows[row].Item)) { highlight = row; Activate(row, false); }
                break;
            }
            case PointerEventKind.Cancel when pressPointer == e.PointerId: pressPointer = null; break;
            case PointerEventKind.Wheel when bars.MaximumOffset.Y > 0:
                scroll = Math.Clamp(scroll - e.WheelDelta.Y * S.ItemHeight * 1.5f, 0, bars.MaximumOffset.Y); e.Handled = true; break;
        }
    }
    protected override void OnKeyboardInput(KeyEvent e)
    {
        if (!e.IsDown || !ReferenceEquals(e.Source, this)) return;
        OpenedFromKeyboard = true;
        bool root = owner.parentMenu is null;
        switch (e.Key)
        {
            case Key.Down: SetHighlight(NextSelectable(highlight, 1), false); break;
            case Key.Up: SetHighlight(highlight < 0 ? NextSelectable(-1, -1) : NextSelectable(highlight, -1), false); break;
            case Key.Home: SetHighlight(NextSelectable(-1, 1), false); break;
            case Key.End: SetHighlight(NextSelectable(0, -1), false); break;
            case Key.Right:
                if (Highlighted is { HasItems: true, IsEnabled: true } sub) OpenSubmenu(highlight, sub, true);
                else if (owner.Root.bar is { } bar) bar.MoveFromMenu(1);
                break;
            case Key.Left:
                if (!root) owner.Close();
                else if (owner.bar is { } bar) bar.MoveFromMenu(-1);
                break;
            case Key.Enter: case Key.Space: Activate(highlight, true); break;
            case Key.Escape:
                if (root && owner.bar is { } menuBar) menuBar.EscapeFromMenu(owner);
                else owner.Close();
                break;
            case Key.Tab: break; // focus stays in the menu
            default:
                if (FindShortcutHere(e)) break;
                if (!AccessKey(e.Key)) return;
                break;
        }
        e.Handled = true;
    }
    private bool FindShortcutHere(KeyEvent e)
    {
        if (e.Modifiers == KeyModifiers.None || MenuFlyout.FindShortcut(owner.Root.Items, e) is not { } item) return false;
        owner.Invoke(item);
        return true;
    }
    /// <summary>Letters pick items by access key: one match activates it, several cycle the highlight.</summary>
    private bool AccessKey(Key key)
    {
        if (AccessText.CharOf(key) is null) return false;
        var matches = Enumerable.Range(0, rows.Count).Where(i => rows[i].Item is MenuItem { IsEnabled: true } m && AccessText.Matches(m.EffectiveAccessKey.Key, key)).ToList();
        if (matches.Count == 0) return true;
        if (matches.Count == 1) { highlight = matches[0]; Activate(matches[0], true); return true; }
        int next = matches.FirstOrDefault(i => i > highlight, matches[0]);
        SetHighlight(next, false);
        return true;
    }
    internal override string? DefaultAccessibilityValue => Highlighted?.DisplayText;
}
