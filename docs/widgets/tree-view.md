# TreeView

[Widget hub](README.md) · [Inherited Widget API](widget.md) · [Full contracts](../api/widgets.md#treeview) · [DataGrid](data-grid.md) · [List](list.md)

`public class TreeView : Widget` shows a hierarchy of expandable nodes for parent-child navigation, such as folders, categories or an outline. It draws only the rows on screen, so trees with thousands of visible nodes stay fast. Children can also be loaded the first time a node opens. Constructor defaults: IsFocusable=true, Padding=4, Radii=6, FocusStroke=2-unit RGB(60,110,220).

```csharp
var tree = new TreeView { Width = 260, HeightSizing = SizingMode.Fill };
var documents = new TreeViewNode("Documents") { IsExpanded = true };
documents.Children.Add(new TreeViewNode("Report.docx"));
documents.Children.Add(new TreeViewNode("Budget.xlsx"));
tree.RootNodes.Add(documents);
tree.ItemInvoked += node => Open(node.Content);
```

## Nodes

`TreeViewNode` is a plain class (not a widget). `Content` is any value; `TreeView.NodeText` turns it into the drawn text (default `ToString()`), and `Tag` holds extra data. `Children` and `TreeView.RootNodes` are `TreeViewNodeCollection`s. They reject null, a node that already has a parent or is a root, and a node that would contain itself, before anything is inserted. Removing a node detaches it and all its descendants, so it can be added again elsewhere.

| TreeViewNode member | Contract |
| --- | --- |
| Content / Tag | Any value; changing Content redraws |
| Children / Parent / TreeView / Depth | The collection, the parent node (null for roots), the owning tree and 0-based level |
| IsExpanded | Expanding raises `TreeView.Expanding` first; collapsing raises `Collapsed`. Works before the node is in a tree |
| HasUnrealizedChildren | Shows the chevron with no children yet; add them in `Expanding` (lazy loading), then set it false |
| HasChildren / IsVisibleInTree | Read-only |
| IsEnabled | false fades the row and blocks selection and invoking; the node can still expand |
| ExpandToRoot() / DescendantsAndSelf() | Opens every ancestor / depth-first enumeration |

```csharp
var network = new TreeViewNode("Network") { HasUnrealizedChildren = true };
tree.Expanding += node =>
{
    if (node != network || network.Children.Count > 0) return;
    foreach (var share in LoadShares()) network.Children.Add(new TreeViewNode(share));
    network.HasUnrealizedChildren = false;
};
```

## Properties

| Public property | Default / contract |
| --- | --- |
| RootNodes / VisibleNodes | Top-level nodes / the rows in display order |
| NodeText | `Content?.ToString()`; used for drawing, type-ahead and accessibility |
| SelectionMode | `Single`; `None` or `Multiple` (Ctrl toggles, Shift selects a range, Ctrl+A selects all) |
| SelectedNode / SelectedNodes | Assigning SelectedNode selects only it, expands its ancestors and scrolls to it |
| FocusedNode | The keyboard row; collapsing an ancestor moves it to that ancestor |
| ExpandOnItemClick | false: the chevron or a double-click toggles. True also toggles on a single click |
| RowHeight / Indent / ChevronSize | 30 / 20 / 8 |
| ShowLines / LineColor | false / RGB(200,205,214); guide lines from children to their parent |
| Style / Foreground / FontSize | 15-unit text |
| Background / ItemHoverBackground | White / RGB(236,240,248) |
| SelectedBackground / InactiveSelectedBackground / SelectedForeground | RGB(222,231,248) / RGB(232,235,241) while unfocused (null keeps SelectedBackground) / null |
| SelectionIndicatorColor | RGB(52,89,160) accent bar on selected rows; Transparent hides it |
| FocusedRowBorderColor / ChevronColor | RGBA(60,110,220,150) / RGB(90,96,110) |
| VerticalScrollBarStyle / VerticalScrollBarVisibility / OverlayScrollBars | The built-in scrollbar: the same `ScrollBarStyle` record, defaults and behavior as [ScrollContainer](scroll-container.md#style-both-axes-independently) / `Auto` / false (a gutter is reserved) |
| VerticalScrollBar | Read-only `ScrollBarInfo` geometry and state |
| DisabledOpacity / ScrollOffset | 0.45 / vertical scroll in units, clamped |

Methods: `ExpandAll()`, `CollapseAll()`, `ScrollIntoView(node)`. Events: `SelectionChanged`, `Expanding`, `Collapsed`, `ItemInvoked`. Override `DrawScrollBar(context, bar)` to draw the scrollbar yourself, `OnSelectionChanged()`, or `DrawNode(context, node, bounds, state)` for icons, badges or second lines. `state` is a `TreeViewNodeState` (Hovered, Selected, Focused, Disabled, Expanded).

## Interaction

A click selects a row and raises `ItemInvoked`. A click on the chevron only toggles, and a double-click toggles. Up/Down move, Right expands or enters the first child, Left collapses or goes to the parent, and Home/End/Page Up/Page Down jump. Enter toggles and invokes, Space selects (Ctrl+Space toggles in Multiple mode), and typing letters jumps to the next matching row. The wheel, a touch drag or the scrollbar (drag the thumb, press the track to page) scroll long trees.

## Accessibility

Automatic role is `AccessibilityRole.Tree`, and the value is the focused or selected node's text. `SetValue` selects the first enabled node with that text, case-insensitive, searching collapsed branches and revealing the match. `Invoke` toggles and invokes the focused node.

Run `dotnet run --project samples/Swealium.Sample -c Release -- --data-demo` to try the tree, the data grid and the range slider together.
