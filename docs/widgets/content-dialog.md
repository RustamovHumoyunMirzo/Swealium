# ContentDialog

[Widget hub](README.md) · [Inherited Container API](container.md) · [Full contracts](../api/widgets.md#contentdialog) · [Dialogs guide](../dialogs.md)

`public class ContentDialog : Container` is a modal dialog drawn inside the window over a dimming overlay, with a title, any content and up to three buttons. Use it for confirmations, short forms and pickers that belong to one window. For a separate operating-system window, use [`ShowDialogAsync`](../dialogs.md).

```csharp
var name = new TextBox { Placeholder = "Project name", WidthSizing = SizingMode.Fill };
var dialog = new ContentDialog
{
    Title = "New project",
    Content = name,
    PrimaryButtonText = "Create",
    CloseButtonText = "Cancel",
};
dialog.ButtonClick += e => e.Cancel = e.Button == ContentDialogButton.Primary && name.Text.Length == 0;
if (await dialog.ShowAsync(window) == DialogResult.Ok) CreateProject(name.Text);
```

## Modality

While a dialog is open, the overlay takes every pointer event outside it, only widgets inside the dialog (and popups it opens) can take focus, Tab cycles through the dialog, and the window's access keys and shortcuts are off. Light-dismiss popups and tooltips close when it opens. Focus moves to the first focusable widget in the content (or the default button) and returns to where it was on close. Dialogs stack: a dialog can open another, and closing it returns to the one below.

## Buttons and results

| Member | Default / contract |
| --- | --- |
| PrimaryButtonText / SecondaryButtonText / CloseButtonText | "" (hidden). Non-empty text shows the button |
| PrimaryButtonResult / SecondaryButtonResult / CloseButtonResult | Ok / No / Cancel |
| PrimaryButton / SecondaryButton / CloseButton | The `Button` widgets, for any styling |
| DefaultButton | `Primary`; `Secondary`, `Close` or `None`. Enter (when the focused widget does not use it) invokes it, and it gets the accent style. Setting it restyles the three buttons |
| CloseOnEscape / EscapeResult | true / Cancel |
| IsOverlayDismissEnabled | false; true closes with EscapeResult on a press outside the dialog |

`ShowAsync(widget)` or `ShowAsync(window)` returns `Task<DialogResult>`; showing an open dialog throws InvalidOperationException. `Hide(result)` closes it from code and returns false when it is not open or `Closing` vetoed it. Events: `Opened`, `ButtonClick(ContentDialogButtonClickEvent)` (set `Cancel` to keep it open, for validation), `Closing(ContentDialogClosingEvent)` (set `Cancel`), `Closed(result)`. A single-line `TextBox` without a `Submitted` handler passes Enter on, so Enter in a form field submits the dialog.

## Appearance and movement

| Public property | Default |
| --- | --- |
| Title / TitleStyle | "" (hidden) / 20-unit weight 600 |
| Background / BorderColor / BorderThickness / Radii / Padding / Gap | White / RGB(220,224,231) / 1 / 10 / 24 / 16 |
| MinWidth / MaxWidth / WindowMargin | 320 / 560 / 16 (the dialog stays this far inside the window) |
| Shadow / OverlayColor | A `DropShadow` / RGBA(10,14,22,110) |
| IsDraggable / DialogOffset | true: drag the title area to move the dialog; the offset from the center resets on open |
| IsAnimated / AnimationDuration / AnimationEasing | true / 160 ms / `Easing.CubicOut`: the overlay fades and the dialog rises in, and both reverse on close |

Run `dotnet run --project samples/Swealium.Sample -c Release -- --window-demo` to try it next to a native dialog window.
