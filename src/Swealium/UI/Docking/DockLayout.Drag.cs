using Swealium.Graphics;
namespace Swealium.UI;

public partial class DockLayout
{
    // One docking drag at a time (all UI runs on one thread): a tab being dragged, or a floating window being moved.
    private sealed class DragState
    {
        public DockPanel? Panel;
        public DockLayout? Source;
        public DockLayout? FloatingSource;
        public DockLayout? HoverLayout;
        public DockDropTarget? Target;
        public Point HoverPoint;   // in the hover layout's window
        public Point WindowPoint;  // in the source layout's window
    }
    private static DragState? drag;
    /// <summary>True while a panel or floating window is being dragged to dock.</summary>
    public static bool IsDragging => drag is not null;
    /// <summary>The drop target under the pointer during a drag, or null.</summary>
    public static DockDropTarget? CurrentDropTarget => drag?.Target;

    // Tab drags (driven by DockGroup).
    internal bool BeginTabDrag(DockPanel panel, DockGroup group, Point windowPoint)
    {
        if (drag is not null) return false;
        var e = new DockDragStartingEvent(panel);
        MainLayout.DragStarting?.Invoke(e);
        if (e.Cancel) return false;
        drag = new DragState { Panel = panel, Source = this };
        UpdateTabDrag(windowPoint);
        return true;
    }
    internal void UpdateTabDrag(Point windowPoint)
    {
        if (drag is not { Panel: { } panel } d) return;
        d.WindowPoint = windowPoint;
        var host = HostWindow;
        if (host is null) { Hover(this, windowPoint, panel, null); return; }
        var size = host.Size;
        bool inside = windowPoint.X >= 0 && windowPoint.Y >= 0 && windowPoint.X < size.Width && windowPoint.Y < size.Height;
        var screen = host.PointToScreen(windowPoint);
        var over = SwealiumApplication.WindowAt(screen) ?? (inside ? host : null);
        if (over is null) { d.HoverLayout = null; d.Target = null; }
        else Hover(MainLayout.FindLayoutIn(over, over == host ? windowPoint : over.PointFromScreen(screen), null), over == host ? windowPoint : over.PointFromScreen(screen), panel, null);
        // Leaving the window tears the panel off into a floating window that keeps following the pointer.
        if (!inside && d.HoverLayout is null && TearOffOnLeave && MainLayout.CanFloat && panel.CanFloat)
        {
            drag = null;
            var bounds = FloatBounds(panel, host);
            var grab = new Point(Math.Min(60, bounds.Width / 3), 16);
            if (MainLayout.Float(panel, new Rect(screen.X - grab.X, screen.Y - grab.Y, bounds.Width, bounds.Height)) && panel.DockLayout?.FloatingWindow is { } floatingWindow)
                floatingWindow.BeginMove(grab);
        }
    }
    internal void CompleteTabDrag()
    {
        var d = drag;
        drag = null;
        if (d?.Panel is not { } panel) return;
        if (d.Target is { } target) { Apply(target, panel); return; }
        // Released away from every layout: float it there.
        if (d.HoverLayout is null && MainLayout.CanFloat && panel.CanFloat && HostWindow is { } host)
        {
            var screen = host.PointToScreen(d.WindowPoint);
            var bounds = FloatBounds(panel, host);
            MainLayout.Float(panel, new Rect(screen.X - 40, screen.Y - 16, bounds.Width, bounds.Height));
        }
    }
    internal void CancelTabDrag() => drag = null;

    private static void Hover(DockLayout? layout, Point point, DockPanel? panel, DockLayout? floatingSource)
    {
        if (drag is not { } d) return;
        d.HoverLayout = layout;
        d.HoverPoint = point;
        d.Target = layout?.FindDropTarget(point, panel, floatingSource);
    }
    private void Apply(DockDropTarget target, DockPanel panel)
    {
        var layout = target.Layout;
        if (target.IsEdge && target.Position != DockPosition.Center) layout.DockAt(panel, target.Position, null, layout.EdgeSize(panel.DefaultSize, target.Position), -1);
        else layout.DockAt(panel, target.Position, target.Group, null, target.TabIndex);
        panel.Activate();
    }
    private float EdgeSize(float wanted, DockPosition position)
    {
        float extent = position is DockPosition.Left or DockPosition.Right ? ActualWidth : ActualHeight;
        return extent > 0 ? Math.Min(wanted, Math.Max(minimumDockSize, extent * .4f)) : wanted;
    }

    // Floating windows being moved by their title bars.
    private void OnFloatingMoving(DockLayout source, WindowMoveEvent e)
    {
        drag ??= new DragState { FloatingSource = source, Source = source };
        if (drag.FloatingSource != source) return;
        var target = e.TargetWindow is { } w ? FindLayoutIn(w, e.TargetPoint, source) : null;
        Hover(target, e.TargetPoint, null, source);
    }
    private void OnFloatingMoveCompleted(DockLayout source, WindowMoveEvent e)
    {
        var d = drag;
        if (d?.FloatingSource != source) return;
        drag = null;
        if (!e.IsCancelled && d.Target is { } target) DockFloating(source, target);
    }
    /// <summary>Docks everything in a floating window's layout at <paramref name="target"/> and closes the window.</summary>
    internal void DockFloating(DockLayout source, DockDropTarget target)
    {
        if (source.root is not { } node) return;
        var layout = target.Layout;
        var moved = source.Panels.ToList();
        if (target.Position == DockPosition.Center)
        {
            int index = target.TabIndex;
            foreach (var panel in moved)
            {
                layout.DockAt(panel, DockPosition.Center, target.Group, null, index);
                target = target with { Group = panel.group };
                if (index >= 0) index++;
            }
        }
        else
        {
            source.SetRoot(null);
            float? size = target.IsEdge ? layout.EdgeSize(moved.FirstOrDefault()?.DefaultSize ?? 280, target.Position) : null;
            layout.InsertNode(node, target.Position, target.Group, size, target.IsEdge);
            source.CloseFloatingWindow();
            foreach (var panel in moved) MainLayout.PanelDocked?.Invoke(panel);
            RaiseLayoutChanged();
        }
        moved.FirstOrDefault()?.Activate();
    }

    // Finds the deepest layout of this family inside a window that contains a point.
    private DockLayout? FindLayoutIn(SwealiumWindow window, Point point, DockLayout? exclude)
    {
        DockLayout? found = null;
        void Search(Widget widget)
        {
            if (!widget.IsVisible) return;
            if (widget is DockLayout layout && layout.MainLayout == this.MainLayout && !ReferenceEquals(layout, exclude) && layout.TransformedBounds.Contains(point)) found = layout;
            if (widget is Container container) foreach (var child in container.Children) Search(child);
        }
        if (window.Content is { } content) Search(content);
        return found;
    }

    /// <summary>
    /// The drop target at <paramref name="windowPoint"/> (in this layout's window) for <paramref name="panel"/>, or null.
    /// The same rules as a drag: edge guides, then a tab strip, then the compass on the group, then zones.
    /// </summary>
    public DockDropTarget? GetDropTarget(Point windowPoint, DockPanel? panel = null) => FindDropTarget(windowPoint, panel, null);
    private DockDropTarget? FindDropTarget(Point p, DockPanel? panel, DockLayout? floatingSource)
    {
        Rect all = TransformedBounds;
        if (!all.Contains(p)) return null;
        if (root is null) return new(this, null, DockPosition.Center, -1, all, false);
        bool guides = dropMode != DockDropMode.Zones, zones = dropMode != DockDropMode.Guides;
        if (guides)
            foreach (var position in EdgePositions)
                if (EdgeGuideRect(all, position).Contains(p)) return new(this, null, position, -1, EdgePreview(all, position, panel), true);
        if (GroupAt(p) is not { } group) return null;
        bool own = panel is not null && panel.group == group;
        if (own && group.Panels.Count == 1) return null;
        Rect bounds = group.TransformedBounds;
        // Over a tab strip: join it at the insertion mark (or reorder, for the panel's own group).
        if (group.ToWindow(group.TabStripBounds).Contains(p)) return new(this, group, DockPosition.Center, InsertIndex(group, p), bounds, false);
        if (guides)
            foreach (var position in AllPositions)
                if (CompassRect(bounds, position).Contains(p))
                    return position == DockPosition.Center && own ? null : new(this, group, position, -1, SidePreview(bounds, position), false);
        if (!zones) return null;
        var zone = Zone(bounds, p);
        return zone == DockPosition.Center && own ? null : new(this, group, zone, -1, SidePreview(bounds, zone), false);
    }
    private static readonly DockPosition[] EdgePositions = [DockPosition.Left, DockPosition.Top, DockPosition.Right, DockPosition.Bottom];
    private static readonly DockPosition[] AllPositions = [DockPosition.Center, DockPosition.Left, DockPosition.Top, DockPosition.Right, DockPosition.Bottom];
    private DockGroup? GroupAt(Point p) => Groups.LastOrDefault(g => g.IsVisible && g.TransformedBounds.Contains(p));
    private static int InsertIndex(DockGroup group, Point p)
    {
        for (int i = 0; i < group.Panels.Count; i++)
        {
            Rect tab = group.ToWindow(group.GetTabBounds(group.Panels[i].tab));
            if (p.X < tab.X + tab.Width / 2) return i;
        }
        return group.Panels.Count;
    }
    private DockPosition Zone(Rect b, Point p)
    {
        float fx = b.Width > 0 ? (p.X - b.X) / b.Width : .5f, fy = b.Height > 0 ? (p.Y - b.Y) / b.Height : .5f;
        var (distance, position) = new[] { (fx, DockPosition.Left), (1 - fx, DockPosition.Right), (fy, DockPosition.Top), (1 - fy, DockPosition.Bottom) }.MinBy(t => t.Item1);
        return distance > zoneFraction ? DockPosition.Center : position;
    }
    /// <summary>A guide button of the compass drawn on a group (in the same coordinates as <paramref name="group"/>).</summary>
    protected Rect CompassRect(Rect group, DockPosition position)
    {
        float s = guideSize, step = guideSize + guideSpacing;
        float cx = group.X + group.Width / 2 - s / 2, cy = group.Y + group.Height / 2 - s / 2;
        return position switch
        {
            DockPosition.Left => new(cx - step, cy, s, s),
            DockPosition.Right => new(cx + step, cy, s, s),
            DockPosition.Top => new(cx, cy - step, s, s),
            DockPosition.Bottom => new(cx, cy + step, s, s),
            _ => new(cx, cy, s, s),
        };
    }
    /// <summary>An edge guide button (in the same coordinates as <paramref name="layout"/>).</summary>
    protected Rect EdgeGuideRect(Rect layout, DockPosition position)
    {
        float s = guideSize, m = edgeGuideMargin;
        float cx = layout.X + layout.Width / 2 - s / 2, cy = layout.Y + layout.Height / 2 - s / 2;
        return position switch
        {
            DockPosition.Left => new(layout.X + m, cy, s, s),
            DockPosition.Right => new(layout.X + layout.Width - m - s, cy, s, s),
            DockPosition.Top => new(cx, layout.Y + m, s, s),
            DockPosition.Bottom => new(cx, layout.Y + layout.Height - m - s, s, s),
            _ => new(cx, cy, s, s),
        };
    }
    private static Rect SidePreview(Rect b, DockPosition position) => position switch
    {
        DockPosition.Left => new(b.X, b.Y, b.Width / 2, b.Height),
        DockPosition.Right => new(b.X + b.Width / 2, b.Y, b.Width / 2, b.Height),
        DockPosition.Top => new(b.X, b.Y, b.Width, b.Height / 2),
        DockPosition.Bottom => new(b.X, b.Y + b.Height / 2, b.Width, b.Height / 2),
        _ => b,
    };
    private Rect EdgePreview(Rect all, DockPosition position, DockPanel? panel)
    {
        float size = EdgeSize(panel?.DefaultSize ?? 280, position);
        return position switch
        {
            DockPosition.Left => new(all.X, all.Y, size, all.Height),
            DockPosition.Right => new(all.X + all.Width - size, all.Y, size, all.Height),
            DockPosition.Top => new(all.X, all.Y, all.Width, size),
            _ => new(all.X, all.Y + all.Height - size, all.Width, size),
        };
    }

    // Drawing the guides, the preview and the drag ghost.
    public override void DrawOverlay(DrawingContext context)
    {
        base.DrawOverlay(context);
        if (drag is not { } d) return;
        Rect me = TransformedBounds;
        Rect Local(Rect r) => new(r.X - me.X, r.Y - me.Y, r.Width, r.Height);
        if (ReferenceEquals(d.HoverLayout, this))
        {
            var target = d.Target;
            if (target is { } t)
            {
                DrawDropPreview(context, Local(t.Preview), t);
                if (t.TabIndex >= 0 && t.Group is { } g) DrawInsertCaret(context, Local(InsertCaret(g, t.TabIndex)));
            }
            if (dropMode != DockDropMode.Zones && root is not null)
            {
                foreach (var position in EdgePositions)
                    DrawGuide(context, Local(EdgeGuideRect(me, position)), position, true, target is { IsEdge: true } e && e.Position == position);
                if (GroupAt(d.HoverPoint) is { } group && !(d.Panel?.group == group && group.Panels.Count == 1))
                {
                    Rect bounds = group.TransformedBounds;
                    foreach (var position in AllPositions)
                    {
                        if (position == DockPosition.Center && d.Panel?.group == group) continue;
                        bool hot = target is { IsEdge: false, TabIndex: < 0 } h && h.Group == group && h.Position == position && CompassRect(bounds, position).Contains(d.HoverPoint);
                        DrawGuide(context, Local(CompassRect(bounds, position)), position, false, hot);
                    }
                }
            }
        }
        if (ShowDragGhost && d.Panel is { } panel && ReferenceEquals(d.Source, this) && d.FloatingSource is null)
            DrawDragGhost(context, new(d.WindowPoint.X - me.X, d.WindowPoint.Y - me.Y), panel);
    }
    private static Rect InsertCaret(DockGroup group, int index)
    {
        Rect strip = group.ToWindow(group.TabStripBounds);
        float x = strip.X;
        if (group.Panels.Count > 0)
        {
            Rect tab = group.ToWindow(group.GetTabBounds(group.Panels[Math.Min(index, group.Panels.Count - 1)].tab));
            x = index < group.Panels.Count ? tab.X : tab.X + tab.Width;
        }
        return new(x - 1.5f, strip.Y + 4, 3, Math.Max(0, strip.Height - 8));
    }
    /// <summary>Draws the highlighted area where the panel would land. Override for a custom look.</summary>
    protected virtual void DrawDropPreview(DrawingContext context, Rect bounds, DockDropTarget target)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0) return;
        Rect inner = new(bounds.X + 3, bounds.Y + 3, Math.Max(0, bounds.Width - 6), Math.Max(0, bounds.Height - 6));
        context.FillRectangle(inner, PreviewColor, 6);
        context.StrokeRectangle(inner, PreviewBorderColor, new CornerRadii(6), 2);
    }
    /// <summary>Draws the insertion mark between tabs when dropping onto a tab strip.</summary>
    protected virtual void DrawInsertCaret(DrawingContext context, Rect bounds) => context.FillRectangle(bounds, PreviewBorderColor, 1.5f);
    /// <summary>
    /// Draws one guide button. <paramref name="isEdge"/> is true for the four layout-edge buttons; <paramref name="isHot"/>
    /// while the pointer is on it. Override for a custom look.
    /// </summary>
    protected virtual void DrawGuide(DrawingContext context, Rect bounds, DockPosition position, bool isEdge, bool isHot)
    {
        var radii = new CornerRadii(7);
        context.FillRectangle(bounds, isHot ? GuideHotBackground : GuideBackground, radii);
        context.StrokeRectangle(bounds, isHot ? GuideGlyphColor : GuideBorderColor, radii, isHot ? 1.5f : 1);
        Rect g = new(bounds.X + 8, bounds.Y + 8, Math.Max(0, bounds.Width - 16), Math.Max(0, bounds.Height - 16));
        if (g.Width <= 0 || g.Height <= 0) return;
        context.StrokeRectangle(g, GuideGlyphColor, new CornerRadii(2), 1.25f);
        float part = isEdge ? .32f : .5f;
        Rect fill = position switch
        {
            DockPosition.Left => new(g.X, g.Y, g.Width * part, g.Height),
            DockPosition.Right => new(g.X + g.Width * (1 - part), g.Y, g.Width * part, g.Height),
            DockPosition.Top => new(g.X, g.Y, g.Width, g.Height * part),
            DockPosition.Bottom => new(g.X, g.Y + g.Height * (1 - part), g.Width, g.Height * part),
            _ => new(g.X + 3, g.Y + 3, Math.Max(0, g.Width - 6), Math.Max(0, g.Height - 6)),
        };
        context.FillRectangle(fill, position == DockPosition.Center ? GuideGlyphColor with { A = 150 } : GuideGlyphColor, 1);
    }
    /// <summary>Draws the dragged panel's title beside the pointer (<paramref name="pointer"/> in local coordinates).</summary>
    protected virtual void DrawDragGhost(DrawingContext context, Point pointer, DockPanel panel)
    {
        string text = panel.IconText is { Length: > 0 } icon ? icon + "  " + panel.Title : panel.Title;
        Size size = TextMetrics.Measure(text, GhostTextStyle);
        Rect pill = new(pointer.X + 14, pointer.Y + 12, size.Width + 20, size.Height + 10);
        context.FillRectangle(pill, GhostBackground, pill.Height / 2);
        context.DrawText(text, pill, GhostTextStyle, new TextOptions { Wrapping = TextWrapping.None, Alignment = TextAlignment.Center, VerticalAlignment = TextVerticalAlignment.Center });
    }
}
