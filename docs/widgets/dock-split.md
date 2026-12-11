# DockSplit

[Widget hub](README.md) · [Inherited Splitter API](splitter.md) · [Full contracts](../api/widgets.md#docksplit) · [DockLayout](dock-layout.md)

`public class DockSplit : Splitter` arranges [DockGroup](dock-group.md)s and other DockSplits in a [DockLayout](dock-layout.md). It is a [Splitter](splitter.md) with slimmer, grip-less dividers: DividerThickness 4, DividerHitExtent 3, GripStyle None, DividerColor RGB(226,230,236), DividerHoverColor RGB(170,192,232), Width/HeightSizing Fill.

```csharp
var center = new DockSplit(Orientation.Vertical, documents, bottomTools);
center.Panes[1].Length = GridLength.Fixed(170);
var layout = new DockLayout(new DockSplit(Orientation.Horizontal, explorer, center, properties));
```

The layout creates and removes splits as panels move: docking beside a group joins its split when the orientation matches and wraps it in a new split when not, and a split left with one child is replaced by that child. Panes docked at an edge get Fixed lengths, so tool windows keep their width when the window resizes; other panes get Fraction lengths. Override `DockLayout.CreateSplit` for a custom split.
