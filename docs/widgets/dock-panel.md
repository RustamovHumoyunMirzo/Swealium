# DockPanel

[Widget hub](README.md) · [Inherited Container API](container.md) · [Full contracts](../api/widgets.md#dockpanel) · [DockLayout](dock-layout.md)

`public class DockPanel : Container` is one dockable piece of content in a [DockLayout](dock-layout.md): a tool window or a document. It lives as a tab in a [DockGroup](dock-group.md). Constructor defaults: Layout=Overlay with stretched content, Background White.

```csharp
var output = new DockPanel("Output", logView)
{
    IconText = "📋", DefaultPosition = DockPosition.Bottom, DefaultSize = 180, Id = "output",
};
output.Closing += e => e.Cancel = !ConfirmClose();
layout.Show(output);   // docks at the bottom, or where it was last
```

| Public member | Default / contract |
| --- | --- |
| Title / IconText | The tab text; the icon is drawn before it. Title is non-null |
| Id | Defaults to Title. Used by `SaveLayout`, `RestoreLayout` and `FindPanel`; non-empty |
| CanClose / CanMove / CanFloat / CanMaximize | true / true / true / true. CanClose shows the tab's close button |
| KeepWhenClosed | true: a closed panel stays in `ClosedPanels` for `Show` |
| DefaultPosition / DefaultSize | Right / 280: where `Show` docks a panel with no previous place |
| Group / DockLayout / IsOpen / IsFloating / IsSelected / IsActive | Read-only state |
| Close() / Activate() / Float() / Maximize(mode) | Close is cancellable; Activate selects the tab and focuses the panel |
| IsMaximized | True while the panel is the selected tab of a maximized group |
| Closing / Closed | Closing (`DockPanelClosingEvent.Cancel`) and the protected `OnClosing`/`OnClosed` |

Accessibility: the Group role, named by Title.
