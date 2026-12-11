using Swealium.Graphics;
namespace Swealium.UI;

/// <summary>
/// A <see cref="Splitter"/> inside a <see cref="DockLayout"/>: its panes hold <see cref="DockGroup"/>s and other
/// DockSplits, forming the layout tree. The layout creates, nests and removes splits as panels are docked and closed;
/// you can also build a starting tree by hand. Defaults are slimmer than a plain splitter: a 4-pixel divider without a grip.
/// </summary>
public class DockSplit : Splitter
{
    public DockSplit()
    {
        DividerThickness = 4;
        DividerHitExtent = 3;
        GripStyle = SplitterGripStyle.None;
        DividerColor = new(226, 230, 236);
        DividerHoverColor = new(170, 192, 232);
        WidthSizing = SizingMode.Fill;
        HeightSizing = SizingMode.Fill;
    }
    /// <summary>Creates a split with one Fraction(1) pane per node (DockGroups or DockSplits).</summary>
    public DockSplit(Orientation orientation, params Widget[] nodes) : this()
    {
        Orientation = orientation;
        foreach (var node in nodes) Panes.Add(node);
    }
}
