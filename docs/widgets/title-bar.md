# TitleBar

[Widget hub](README.md) · [Inherited WindowDragHandle API](window-drag-handle.md) · [Full contracts](../api/widgets.md#titlebar)

`public class TitleBar : WindowDragHandle` is a complete custom title bar for borderless windows: an icon, the title, any child widgets (a menu bar, a search box), and minimize, maximize/restore and close buttons. The rest of the bar drags the window natively. Pair it with `WindowOptions.Borderless = true`; borderless resizable windows get resize borders automatically.

```csharp
SwealiumApplication.Run(new() { Title = "Studio", Borderless = true }, window =>
{
    var titleBar = new TitleBar { IconText = "◆", WidthSizing = SizingMode.Fill };
    titleBar.Children.Add(menuBar);   // menus right in the title bar
    var root = new Container();
    root.Children.Add(titleBar);
    root.Children.Add(content);
    window.Content = root;
});
```

| Public property | Default / contract |
| --- | --- |
| Title / IconText | null (the window's title) / null |
| TitleStyle / TitleAlignment / TitleSpacing | 13-unit RGB(30,36,48) / `Start` (or `Center`) / 12 |
| Buttons | `TitleBarButtons.All`; any combination of Minimize, Maximize, Close, or None |
| ButtonWidth | 46 (finite, > 0) |
| Height / Background / InactiveBackground | 32 / RGB(243,245,249) / null (keeps Background while the window is unfocused) |
| InactiveForeground / GlyphColor | RGB(140,146,158) / RGB(50,56,68) |
| ButtonHoverBackground / ButtonPressedBackground | RGBA(0,0,0,20) / RGBA(0,0,0,36) |
| CloseHoverBackground / ClosePressedBackground / CloseHoverGlyphColor | RGB(196,43,28) / RGB(160,36,24) / White |

`GetButtonBounds(button)` returns a caption button's bounds and `PerformButtonClick(button)` runs one. `ButtonClick(TitleBarButtonClickEvent)` comes first; set `Handled` to replace the default action (minimize, toggle maximize, `RequestClose`). Override `DrawButton(context, button, bounds, hovered, pressed, maximized, active)` for other glyphs, such as round macOS-style buttons on the left (with `Padding` to make room).
