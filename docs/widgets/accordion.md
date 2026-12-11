# Accordion

[Widget hub](README.md) · [Inherited Container API](container.md) · [Full contracts](../api/widgets.md#accordion) · [TabControl](tab-control.md)

`public class Accordion : Container` stacks collapsible sections. Each header expands to show its content, with an animated height. Constructor defaults: IsFocusable=true, Layout=Absolute, and no widget focus stroke (the focus ring is drawn around the focused header).

```csharp
var faq = new Accordion { ExpandMode = AccordionExpandMode.Single, WidthSizing = SizingMode.Fill };
faq.Items.Add("What is an access key?", new Text { Content = "The underlined letter in a menu title." }, isExpanded: true);
faq.Items.Add(new AccordionItem("Billing", billingPanel) { IconText = "💳", Description = "Managed by your admin", IsEnabled = false });
faq.Expanded += section => Log($"Opened {section.Header}");
```

## Sections

`AccordionItem` is a plain class: `Header`, optional `Description` (a second line), `IconText`, `Content` (any widget), `IsExpanded`, `IsEnabled` and `Tag`. Only expanded (or animating) content is a child of the accordion; collapsed content keeps its state while detached, and focus inside collapsing content moves to the accordion. `Items` is an `AccordionItemCollection`, which rejects null and sections that already belong to an accordion before inserting them.

## Properties

| Public property | Default / contract |
| --- | --- |
| ExpandMode | `Multiple` (any number), `Single` (at most one; the open one can be collapsed) or `SingleAlwaysOpen` (the open one cannot be collapsed by the user). Switching to a single mode keeps only the first open section |
| Variant | `Bordered` (one box with dividers), `Separated` (a card per section, `SectionSpacing` apart) or `Flush` (dividers only) |
| ChevronPlacement | `End`; `Start` or `Hidden`. The chevron rotates as the section opens |
| HeaderStyle / DescriptionStyle | 15-unit text at weight 600 / 12-unit grey |
| HeaderHeight / DescriptionHeaderHeight / HeaderPadding / IconWidth | 44 / 58 / 14 / 26 |
| SectionSpacing / ContentPadding / SectionRadii | 8 / 14,4,14,14 / 8 |
| HeaderBackground / HeaderHoverBackground / HeaderPressedBackground / ExpandedHeaderBackground / ExpandedHeaderForeground | White / RGB(245,247,251) / RGB(236,240,247) / White / null |
| ContentBackground / BorderColor / BorderThickness / DividerColor | White / RGB(222,226,233) / 1 / RGB(230,233,239) |
| ChevronColor / ChevronSize / DisabledForeground / FocusColor | RGB(110,118,132) / 9 / RGB(166,172,184) / RGB(52,89,160) |
| IsAnimated / AnimationDuration / AnimationEasing | true / 200 ms / `Easing.CubicOut` |
| FocusedItem | The section whose header has keyboard focus |

Methods: `Toggle(item)` (as a click would), `ExpandAll()` (Multiple mode only), `CollapseAll()` (not in SingleAlwaysOpen), `GetHeaderBounds(item)`, `GetContentBounds(item)`. Events: `Expanded(item)`, `Collapsed(item)`. Override `DrawHeader(context, item, bounds, state, progress)` (`AccordionHeaderState`: Hovered, Pressed, Expanded, Focused, Disabled; progress runs 0 to 1 while animating) or `DrawChevron(...)`.

## Interaction

Click a header to toggle it. With the accordion focused, Up/Down move between enabled headers, Home/End jump to the first/last, and Enter or Space toggles. Keys typed inside a section's content stay with the content.

## Accessibility

Automatic role is Group. The value is the focused header, with the Expandable state and Expanded while it is open. `Invoke` toggles the focused section and `SetValue` focuses a header by name.

Run `dotnet run --project samples/Swealium.Sample -c Release -- --menu-demo` to see all three variants.
