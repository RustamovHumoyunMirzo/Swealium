using System.Collections.ObjectModel;
using System.Text;
using Swealium.Graphics;
using Swealium.Input;
namespace Swealium.UI;

/// <summary>When access-key underlines are drawn.</summary>
public enum AccessKeyCueVisibility
{
    /// <summary>Always underline access keys.</summary>
    Always,
    /// <summary>Underline only while Alt is held or a menu is driven from the keyboard (the Windows default).</summary>
    WhenAltPressed,
    /// <summary>Never underline; access keys still work.</summary>
    Never,
}

/// <summary>
/// Access-key text: an ampersand marks the next character as the access key ("&amp;File" → File, access key F), and
/// "&amp;&amp;" is a literal ampersand. Without a marker the first letter or digit is used.
/// </summary>
public static class AccessText
{
    /// <summary>Removes the markers; returns the display text and the access key's index in it (−1 for none).</summary>
    public static (string Text, int AccessKeyIndex) Parse(string text, bool useFirstLetter = true)
    {
        ArgumentNullException.ThrowIfNull(text);
        var builder = new StringBuilder(text.Length);
        int index = -1;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '&' && i + 1 < text.Length)
            {
                if (text[i + 1] == '&') { builder.Append('&'); i++; continue; }
                if (index < 0) index = builder.Length;
                continue;
            }
            builder.Append(text[i]);
        }
        string display = builder.ToString();
        if (index < 0 && useFirstLetter) for (int i = 0; i < display.Length; i++) if (char.IsLetterOrDigit(display[i])) { index = i; break; }
        return (display, index);
    }
    /// <summary>The letter or digit a key types for access-key matching, or null.</summary>
    public static char? CharOf(Key key) => key switch
    {
        >= Key.A and <= Key.Z => (char)('a' + (key - Key.A)),
        >= Key.D1 and <= Key.D9 => (char)('1' + (key - Key.D1)),
        Key.D0 => '0',
        _ => null,
    };
    internal static bool Matches(char? accessKey, Key key) => accessKey is { } c && CharOf(key) is { } k && char.ToLowerInvariant(c) == k;

    /// <summary>Draws <paramref name="text"/> with the character at <paramref name="index"/> underlined.</summary>
    internal static void Draw(DrawingContext context, string text, int index, bool underline, Rect bounds, TextStyle style, TextOptions options, float thickness)
    {
        context.DrawText(text, bounds, style, options);
        if (!underline || index < 0 || index >= text.Length) return;
        // Measure the prefix and the character to place the underline; the text is drawn on one line.
        float total = TextMetrics.Measure(text.Length > 0 ? text : " ", style).Width;
        float before = index == 0 ? 0 : TextMetrics.Measure(text[..index], style).Width;
        float width = TextMetrics.Measure(text[..(index + 1)], style).Width - before;
        Size size = TextMetrics.Measure(text, style);
        float x = options.Alignment switch
        {
            TextAlignment.Center => bounds.X + (bounds.Width - total) / 2,
            TextAlignment.End => bounds.X + bounds.Width - total,
            _ => bounds.X,
        };
        float top = options.VerticalAlignment switch
        {
            TextVerticalAlignment.Center => bounds.Y + (bounds.Height - size.Height) / 2,
            TextVerticalAlignment.Bottom => bounds.Y + bounds.Height - size.Height,
            _ => bounds.Y,
        };
        float baseline = top + size.Height * .86f;
        context.FillRectangle(new(x + before, MathF.Round(baseline), Math.Max(1, width), thickness), style.Foreground);
    }
}

/// <summary>A keyboard shortcut such as Ctrl+S, shown beside a menu item and invoking it.</summary>
public readonly record struct KeyGesture(Key Key, KeyModifiers Modifiers = KeyModifiers.None)
{
    /// <summary>True when the event is this key with exactly these Ctrl/Alt/Shift/Super modifiers.</summary>
    public bool Matches(KeyEvent e) => e.IsDown && e.Key == Key && (e.Modifiers & Mask) == (Modifiers & Mask);
    private const KeyModifiers Mask = KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift | KeyModifiers.Super;
    public override string ToString()
    {
        var parts = new List<string>();
        if (Modifiers.HasFlag(KeyModifiers.Control)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(KeyModifiers.Super)) parts.Add(OperatingSystem.IsMacOS() ? "Cmd" : "Win");
        if (Modifiers.HasFlag(KeyModifiers.Alt)) parts.Add(OperatingSystem.IsMacOS() ? "Option" : "Alt");
        if (Modifiers.HasFlag(KeyModifiers.Shift)) parts.Add("Shift");
        parts.Add(Key switch
        {
            >= Key.D1 and <= Key.D9 => ((char)('1' + (Key - Key.D1))).ToString(), Key.D0 => "0",
            Key.PageUp => "Page Up", Key.PageDown => "Page Down", Key.Escape => "Esc", Key.Delete => "Del",
            _ => Key.ToString(),
        });
        return string.Join('+', parts);
    }
}

/// <summary>Base class of everything a menu can hold: commands, toggles, radio items, separators and headers.</summary>
public abstract class MenuItemBase
{
    private bool visible = true;
    internal MenuItemCollection? collection;
    /// <summary>The item whose submenu holds this item, or null for top-level and flyout items.</summary>
    public MenuItem? Parent => collection?.Owner;
    public bool IsVisible { get => visible; set { visible = value; Changed(); } }
    /// <summary>Any value you want to keep with the item.</summary>
    public object? Tag { get; set; }
    internal void Changed() => collection?.RaiseChanged();
}

/// <summary>A line between groups of items.</summary>
public sealed class MenuSeparator : MenuItemBase { }

/// <summary>A non-interactive section title.</summary>
public sealed class MenuHeader(string text) : MenuItemBase
{
    private string text = text ?? throw new ArgumentNullException(nameof(text));
    public string Text { get => text; set { text = value ?? throw new ArgumentNullException(nameof(value)); Changed(); } }
}

/// <summary>
/// A command. Text may mark an access key with an ampersand ("&amp;Save"); without one the first letter is the access
/// key. Items with <see cref="Items"/> open a submenu instead of invoking.
/// </summary>
public class MenuItem : MenuItemBase
{
    private string text;
    private char? accessKey;
    private bool enabled = true;
    private KeyGesture? shortcut;
    private string? shortcutText, iconText, description;
    private Action<DrawingContext, Rect, Color>? drawIcon;

    public MenuItem(string text, Action? click = null)
    {
        this.text = text ?? throw new ArgumentNullException(nameof(text));
        Items = new MenuItemCollection(this);
        if (click is not null) Click += click;
    }
    /// <summary>The caption, with an optional ampersand before the access key.</summary>
    public string Text { get => text; set { text = value ?? throw new ArgumentNullException(nameof(value)); Changed(); } }
    /// <summary>The caption without access-key markers.</summary>
    public string DisplayText => AccessText.Parse(text, false).Text;
    /// <summary>Overrides the access key. Null uses the ampersand marker, or the first letter.</summary>
    public char? AccessKey { get => accessKey; set { accessKey = value; Changed(); } }
    /// <summary>The access key in effect and its index in <see cref="DisplayText"/> (−1 when it does not occur there).</summary>
    public (char? Key, int Index) EffectiveAccessKey
    {
        get
        {
            var (display, index) = AccessText.Parse(text);
            if (accessKey is { } key) return (key, display.IndexOf(key.ToString(), StringComparison.CurrentCultureIgnoreCase));
            return index >= 0 ? (display[index], index) : (null, -1);
        }
    }
    public bool IsEnabled { get => enabled; set { enabled = value; Changed(); } }
    /// <summary>A shortcut that invokes the item while its menu bar is in the window (or while its menu is open).</summary>
    public KeyGesture? Shortcut { get => shortcut; set { shortcut = value; Changed(); } }
    /// <summary>Text shown on the right. Null shows <see cref="Shortcut"/>.</summary>
    public string? ShortcutText { get => shortcutText; set { shortcutText = value; Changed(); } }
    /// <summary>A short text icon (an emoji or symbol) drawn in the icon column.</summary>
    public string? IconText { get => iconText; set { iconText = value; Changed(); } }
    /// <summary>Draws a custom icon into the icon column with the item's current text color. Wins over IconText.</summary>
    public Action<DrawingContext, Rect, Color>? DrawIcon { get => drawIcon; set { drawIcon = value; Changed(); } }
    /// <summary>A second, smaller line under the text.</summary>
    public string? Description { get => description; set { description = value; Changed(); } }
    /// <summary>Submenu items. A non-empty submenu makes the item open it instead of invoking.</summary>
    public MenuItemCollection Items { get; }
    public bool HasItems => Items.Any(i => i.IsVisible);
    public event Action? Click;
    /// <summary>Invokes the item as if it were clicked (when enabled and without a submenu).</summary>
    public void PerformClick() { if (enabled && !HasItems) { OnClick(); Click?.Invoke(); } }
    protected virtual void OnClick() { }
    internal string DisplayShortcut => shortcutText ?? shortcut?.ToString() ?? "";
    internal bool HasIcon => drawIcon is not null || iconText is { Length: > 0 };
}

/// <summary>A check-box item: clicking toggles <see cref="IsChecked"/>.</summary>
public class ToggleMenuItem(string text, bool isChecked = false) : MenuItem(text)
{
    private bool isChecked = isChecked;
    public bool IsChecked
    {
        get => isChecked;
        set { if (isChecked == value) return; isChecked = value; OnCheckedChanged(); CheckedChanged?.Invoke(); Changed(); }
    }
    public event Action? CheckedChanged;
    protected virtual void OnCheckedChanged() { }
    protected override void OnClick() => IsChecked = !IsChecked;
}

/// <summary>
/// A radio item: checking it unchecks the other radio items with the same <see cref="GroupName"/> in the same menu.
/// Clicking a checked item keeps it checked.
/// </summary>
public class RadioMenuItem(string text, string groupName = "", bool isChecked = false) : ToggleMenuItem(text, isChecked)
{
    public string GroupName { get => group; set => group = value ?? throw new ArgumentNullException(nameof(value)); }
    private string group = groupName ?? throw new ArgumentNullException(nameof(groupName));
    protected override void OnClick() => IsChecked = true;
    protected override void OnCheckedChanged()
    {
        if (!IsChecked || collection is null) return;
        foreach (var other in collection.OfType<RadioMenuItem>()) if (!ReferenceEquals(other, this) && other.group == group) other.IsChecked = false;
    }
}

/// <summary>
/// Items of a menu, menu bar or submenu. Null, an item already in a menu, and an item that would contain itself are
/// rejected before insertion.
/// </summary>
public sealed class MenuItemCollection : ObservableCollection<MenuItemBase>
{
    internal MenuItemCollection(MenuItem? owner) => Owner = owner;
    internal MenuItem? Owner { get; }
    internal event Action? ItemsChanged;
    internal void RaiseChanged() { ItemsChanged?.Invoke(); Owner?.Changed(); }
    /// <summary>Adds a command item and returns it.</summary>
    public MenuItem Add(string text, Action? click = null, KeyGesture? shortcut = null) { var item = new MenuItem(text, click) { Shortcut = shortcut }; Add(item); return item; }
    /// <summary>Adds a separator.</summary>
    public void AddSeparator() => Add(new MenuSeparator());
    private void Validate(MenuItemBase item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.collection is not null) throw new InvalidOperationException("The item already belongs to a menu. Remove it first.");
        for (var p = Owner; p is not null; p = p.Parent) if (ReferenceEquals(p, item)) throw new InvalidOperationException("A menu item cannot contain itself.");
    }
    protected override void InsertItem(int index, MenuItemBase item) { Validate(item); item.collection = this; base.InsertItem(index, item); RaiseChanged(); }
    protected override void SetItem(int index, MenuItemBase item)
    {
        var old = this[index];
        if (ReferenceEquals(old, item)) return;
        Validate(item);
        old.collection = null; item.collection = this;
        base.SetItem(index, item);
        RaiseChanged();
    }
    protected override void RemoveItem(int index) { this[index].collection = null; base.RemoveItem(index); RaiseChanged(); }
    protected override void ClearItems() { foreach (var item in this) item.collection = null; base.ClearItems(); RaiseChanged(); }
    protected override void MoveItem(int oldIndex, int newIndex) { base.MoveItem(oldIndex, newIndex); RaiseChanged(); }
}

/// <summary>Appearance of drop-down, context and sub menus. Immutable; change it with a <c>with</c> expression.</summary>
public sealed record MenuStyle
{
    public TextStyle TextStyle { get; init; } = new() { FontSize = 14, Foreground = new(30, 36, 48) };
    public TextStyle ShortcutStyle { get; init; } = new() { FontSize = 13, Foreground = new(120, 128, 142) };
    public TextStyle DescriptionStyle { get; init; } = new() { FontSize = 12, Foreground = new(120, 128, 142) };
    public TextStyle HeaderStyle { get; init; } = new() { FontSize = 12, FontWeight = 600, Foreground = new(120, 128, 142) };
    public Color Background { get; init; } = Color.White;
    public Color BorderColor { get; init; } = new(214, 219, 228);
    public float BorderThickness { get; init; } = 1;
    public CornerRadii Radii { get; init; } = new(8);
    public Thickness Padding { get; init; } = new(4);
    public Color ShadowColor { get; init; } = new(0, 0, 0, 60);
    public float ShadowRadius { get; init; } = 12;
    public Point ShadowOffset { get; init; } = new(0, 4);
    public float ItemHeight { get; init; } = 32;
    /// <summary>Item height when the item has a Description.</summary>
    public float DescriptionItemHeight { get; init; } = 48;
    public float HeaderHeight { get; init; } = 28;
    public float ItemPadding { get; init; } = 10;
    public CornerRadii ItemRadii { get; init; } = new(4);
    /// <summary>Width of the column for icons, checks and radio dots, shown when any item uses it.</summary>
    public float IconColumnWidth { get; init; } = 26;
    public float IconSize { get; init; } = 16;
    public float MinWidth { get; init; } = 180;
    public float MaxWidth { get; init; } = 420;
    /// <summary>Gap between the text and the shortcut column.</summary>
    public float ShortcutSpacing { get; init; } = 32;
    public Color HighlightBackground { get; init; } = new(229, 236, 250);
    public Color? HighlightForeground { get; init; }
    public Color DisabledForeground { get; init; } = new(166, 172, 184);
    public Color CheckColor { get; init; } = new(52, 89, 160);
    public Color SubmenuArrowColor { get; init; } = new(110, 118, 132);
    public Color SeparatorColor { get; init; } = new(226, 229, 236);
    public float SeparatorThickness { get; init; } = 1;
    public float SeparatorMargin { get; init; } = 4;
    public float AccessKeyUnderlineThickness { get; init; } = 1;
    /// <summary>Hover time before a submenu opens. Default 250 ms; zero opens at once.</summary>
    public TimeSpan SubmenuOpenDelay { get; init; } = TimeSpan.FromMilliseconds(250);
    /// <summary>The scrollbar of menus taller than the window: the built-in ScrollContainer scrollbar.</summary>
    public ScrollBarStyle ScrollBarStyle { get; init; } = new() { Thickness = 8, Inset = 2 };

    internal void Validate()
    {
        foreach (var t in new[] { TextStyle, ShortcutStyle, DescriptionStyle, HeaderStyle }) { ArgumentNullException.ThrowIfNull(t); t.Validate(); }
        ArgumentNullException.ThrowIfNull(ScrollBarStyle);
        ScrollBarStyle.Validate();
        foreach (var v in new[] { ItemHeight, DescriptionItemHeight, HeaderHeight, IconSize, MinWidth, MaxWidth, AccessKeyUnderlineThickness })
            if (!float.IsFinite(v) || v <= 0) throw new ArgumentOutOfRangeException(nameof(MenuStyle));
        foreach (var v in new[] { BorderThickness, ShadowRadius, ItemPadding, IconColumnWidth, ShortcutSpacing, SeparatorThickness, SeparatorMargin })
            if (!float.IsFinite(v) || v < 0) throw new ArgumentOutOfRangeException(nameof(MenuStyle));
        if (SubmenuOpenDelay < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(MenuStyle));
    }
}
