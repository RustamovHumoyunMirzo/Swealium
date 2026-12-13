using System.Globalization;
using System.Text;
using System.Text.Json;
using Swealium.Graphics;
namespace Swealium.UI;

public partial class DockLayout
{
    /// <summary>
    /// Moves <paramref name="panel"/> into a new floating window at <paramref name="screenBounds"/> (null: over where
    /// the panel is now). A panel alone in a floating window just moves the window. Returns false when floating is off,
    /// the panel cannot float, or the layout is not in a window.
    /// </summary>
    public bool Float(DockPanel panel, Rect? screenBounds = null)
    {
        ArgumentNullException.ThrowIfNull(panel);
        var main = MainLayout;
        if (!main.CanFloat || !panel.CanFloat || main.HostWindow is not { } host) return false;
        if (panel.DockLayout is { IsFloating: true, FloatingWindow: { } existing } current && current.Panels.Count == 1)
        {
            if (screenBounds is { } move) existing.Position = new((int)move.X, (int)move.Y);
            return true;
        }
        Rect bounds = screenBounds ?? FloatBounds(panel, host, true);
        Detach(panel);
        main.closed.Remove(panel);
        var layout = main.CreateFloatingLayout();
        var group = NewGroup();
        group.Panels.Add(panel);
        layout.SetRoot(group);
        main.OpenFloatingWindow(layout, bounds, host);
        main.PanelFloated?.Invoke(panel);
        RaiseLayoutChanged();
        panel.Activate();
        return true;
    }
    // The size a floating window gets for a panel: about its docked size, but never tiny.
    private static Rect FloatBounds(DockPanel panel, SwealiumWindow host, bool overPanel = false)
    {
        float width = Math.Clamp(panel.ActualWidth > 0 ? panel.ActualWidth : 360, 260, 900);
        float height = Math.Clamp((panel.ActualHeight > 0 ? panel.ActualHeight : 260) + 32, 180, 700);
        if (!overPanel || panel.ActualWidth <= 0) { var c = host.PointToScreen(new(host.Size.Width / 2f, host.Size.Height / 2f)); return new(c.X - width / 2, c.Y - height / 2, width, height); }
        var at = host.PointToScreen(new(panel.TransformedBounds.X + 24, panel.TransformedBounds.Y + 24));
        return new(at.X, at.Y, width, height);
    }
    /// <summary>Creates the layout that fills a new floating window. Override to style it; it copies this layout's look by default.</summary>
    protected virtual DockLayout CreateFloatingLayout() => new()
    {
        DropMode = DropMode, GuideSize = GuideSize, GuideSpacing = GuideSpacing, EdgeGuideMargin = EdgeGuideMargin, ZoneFraction = ZoneFraction,
        GuideBackground = GuideBackground, GuideHotBackground = GuideHotBackground, GuideBorderColor = GuideBorderColor, GuideGlyphColor = GuideGlyphColor,
        PreviewColor = PreviewColor, PreviewBorderColor = PreviewBorderColor, ShowDragGhost = ShowDragGhost, GhostBackground = GhostBackground,
        GhostTextStyle = GhostTextStyle, Background = Background, MinimumDockSize = MinimumDockSize, TearOffOnLeave = TearOffOnLeave,
    };
    /// <summary>
    /// Creates the window for a floating layout: by default a borderless child window of <paramref name="owner"/> with a
    /// <see cref="TitleBar"/> (managed moves, so dragging it shows drop guides) above <paramref name="layout"/>. Override
    /// for different chrome; keep the window's managed moves (<see cref="SwealiumWindow.BeginMove"/>) to keep re-docking.
    /// </summary>
    protected virtual SwealiumWindow CreateFloatingWindow(SwealiumWindow owner, DockLayout layout, Rect screenBounds)
    {
        var window = owner.CreateChild(new WindowOptions
        {
            Title = layout.Groups.FirstOrDefault()?.SelectedPanel?.Title ?? "Panel",
            Width = (int)screenBounds.Width, Height = (int)screenBounds.Height,
            Position = new((int)screenBounds.X, (int)screenBounds.Y),
            Borderless = true, ShowInTaskbar = false, Background = FloatingWindowBackground, MinimumSize = new(200, 120),
        });
        var bar = new TitleBar { Mode = WindowDragMode.Managed, Buttons = TitleBarButtons.Maximize | TitleBarButtons.Close, WidthSizing = SizingMode.Fill };
        layout.floatingBar = bar;
        var frame = new Container { Background = FloatingWindowBackground, WidthSizing = SizingMode.Fill, HeightSizing = SizingMode.Fill, Stroke = new(1, new Color(190, 198, 212)) };
        frame.Children.Add(bar);
        frame.Children.Add(layout);
        window.Content = frame;
        return window;
    }
    private void OpenFloatingWindow(DockLayout layout, Rect bounds, SwealiumWindow host)
    {
        layout.owner = this;
        floating.Add(layout);
        var window = CreateFloatingWindow(host, layout, bounds);
        layout.window = window;
        window.Moving += e => OnFloatingMoving(layout, e);
        window.MoveCompleted += e => OnFloatingMoveCompleted(layout, e);
        window.Closing += e =>
        {
            if (layout.closingWindow) return;
            // Closing the window closes its panels; any panel can veto.
            layout.closingWindow = true;
            foreach (var panel in layout.Panels.ToList())
            {
                // Panels that cannot close go back to the main layout instead.
                if (!panel.CanClose) { DockBack(panel); continue; }
                if (!Close(panel)) { layout.closingWindow = false; e.Cancel = true; return; }
            }
        };
        window.Closed += () => { floating.Remove(layout); layout.window = null; RaiseLayoutChanged(); };
        FloatingWindowOpened?.Invoke(window);
    }
    private void CloseFloatingWindow()
    {
        if (window is not { } w || closingWindow) return;
        closingWindow = true;
        MainLayout.floating.Remove(this);
        if (!w.IsDisposed) w.RequestClose();
    }

    // Saving and restoring.
    /// <summary>
    /// Saves the arrangement as JSON: the tree with every split's sizes, each group's panels (by <see cref="DockPanel.Id"/>)
    /// and selected tab, floating windows with their screen bounds, and closed panels. Panel contents are not saved.
    /// </summary>
    public string SaveLayout()
    {
        var main = MainLayout;
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            w.WriteStartObject();
            w.WriteNumber("version", 1);
            w.WritePropertyName("root");
            WriteNode(w, main.root);
            w.WriteStartArray("floating");
            foreach (var layout in main.floating)
            {
                if (layout.window is not { IsDisposed: false } window) continue;
                w.WriteStartObject();
                var b = window.ScreenBounds;
                w.WriteNumber("x", b.X); w.WriteNumber("y", b.Y); w.WriteNumber("width", b.Width); w.WriteNumber("height", b.Height);
                w.WritePropertyName("root");
                WriteNode(w, layout.root);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteStartArray("closed");
            foreach (var panel in main.closed) w.WriteStringValue(panel.Id);
            w.WriteEndArray();
            if (main.MaximizedPanel is { } maximizedPanel)
            {
                // Full screen is not brought back on restore: it comes back maximized in the window.
                w.WriteString("maximized", maximizedPanel.Id);
                w.WriteString("maximizeMode", main.currentMode == DockMaximizeMode.Layout ? "layout" : "window");
            }
            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
    }
    private static void WriteNode(Utf8JsonWriter w, Widget? node)
    {
        switch (node)
        {
            case DockMaximizedPlaceholder stand: WriteNode(w, stand.Group); break;
            case DockGroup group:
                w.WriteStartObject();
                w.WriteString("type", "group");
                w.WriteStartArray("panels");
                foreach (var panel in group.Panels) w.WriteStringValue(panel.Id);
                w.WriteEndArray();
                w.WriteNumber("selected", group.SelectedPanel is { } s ? group.Panels.IndexOf(s) : -1);
                if (!group.RemoveWhenEmpty) { w.WriteBoolean("keepWhenEmpty", true); w.WriteString("emptyText", group.EmptyText); }
                w.WriteEndObject();
                break;
            case DockSplit split:
                w.WriteStartObject();
                w.WriteString("type", "split");
                w.WriteString("orientation", split.Orientation == Orientation.Horizontal ? "horizontal" : "vertical");
                var sizes = split.GetSizes();
                w.WriteStartArray("children");
                for (int i = 0; i < split.Panes.Count; i++)
                {
                    var pane = split.Panes[i];
                    w.WriteStartObject();
                    w.WriteNumber("size", MathF.Round(sizes[i], 2));
                    w.WriteBoolean("fixed", pane.Length.Unit == GridUnit.Fixed);
                    w.WriteBoolean("collapsed", pane.IsCollapsed);
                    w.WritePropertyName("node");
                    WriteNode(w, pane.Content);
                    w.WriteEndObject();
                }
                w.WriteEndArray();
                w.WriteEndObject();
                break;
            default: w.WriteNullValue(); break;
        }
    }

    /// <summary>
    /// Restores an arrangement saved with <see cref="SaveLayout"/>. Panels are matched by Id among the open and closed
    /// panels, then through <paramref name="resolvePanel"/> (create them there); unknown Ids are skipped. Open panels
    /// the saved layout does not mention end up in <see cref="ClosedPanels"/>. Floating windows reopen at their saved
    /// bounds, or dock at the right edge where floating is not possible. Throws JsonException for malformed JSON.
    /// </summary>
    public void RestoreLayout(string json, Func<string, DockPanel?>? resolvePanel = null)
    {
        ArgumentNullException.ThrowIfNull(json);
        var main = MainLayout;
        using var document = JsonDocument.Parse(json);
        var data = document.RootElement;
        if (data.ValueKind != JsonValueKind.Object) throw new JsonException("A saved dock layout is a JSON object.");
        var known = new Dictionary<string, DockPanel>();
        foreach (var panel in main.AllPanels.Concat(main.closed)) known.TryAdd(panel.Id, panel);
        DockPanel? Resolve(string id) => known.TryGetValue(id, out var p) ? p : resolvePanel?.Invoke(id);
        // Restoring rebuilds everything; if the saved data turns out malformed partway, the previous layout comes back.
        string backup = SaveLayout();
        try { main.Restore(data, known, Resolve); }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException or KeyNotFoundException or JsonException)
        {
            using var previous = JsonDocument.Parse(backup);
            main.Restore(previous.RootElement, known, id => known.GetValueOrDefault(id));
            throw new JsonException("The saved dock layout is malformed; the previous layout was kept.", ex);
        }
    }
    private void Restore(JsonElement data, Dictionary<string, DockPanel> known, Func<string, DockPanel?> Resolve)
    {
        var main = this;
        foreach (var layout in main.Family.ToList()) layout.EnsureRestored();
        // Take everything down.
        foreach (var layout in main.floating.ToList())
        {
            layout.closingWindow = true;
            foreach (var panel in layout.Panels) Detach(panel);
            layout.SetRoot(null);
            main.floating.Remove(layout);
            if (layout.window is { IsDisposed: false } w) w.RequestClose();
        }
        foreach (var panel in main.Panels) Detach(panel);
        // Also free panels left in groups that never reached the tree (an earlier restore that failed partway).
        foreach (var panel in known.Values) Detach(panel);
        main.SetRoot(null);
        main.closed.Clear();

        var used = new HashSet<DockPanel>();
        Widget? Build(JsonElement node)
        {
            if (node.ValueKind != JsonValueKind.Object || !node.TryGetProperty("type", out var type)) return null;
            if (type.GetString() == "group")
            {
                var group = main.NewGroup();
                if (node.TryGetProperty("panels", out var ids))
                    foreach (var id in ids.EnumerateArray())
                        if (id.GetString() is { } text && Resolve(text) is { } panel && used.Add(panel) && panel.group is null) group.Panels.Add(panel);
                if (node.TryGetProperty("keepWhenEmpty", out var keep) && keep.ValueKind == JsonValueKind.True)
                {
                    group.RemoveWhenEmpty = false;
                    if (node.TryGetProperty("emptyText", out var text) && text.ValueKind == JsonValueKind.String) group.EmptyText = text.GetString()!;
                }
                if (group.Panels.Count == 0 && group.RemoveWhenEmpty) return null;
                if (node.TryGetProperty("selected", out var sel) && sel.TryGetInt32(out int index) && index >= 0 && index < group.Panels.Count) group.SelectedPanel = group.Panels[index];
                return group;
            }
            if (type.GetString() != "split" || !node.TryGetProperty("children", out var children)) return null;
            var parts = new List<(Widget Node, float Size, bool Fixed, bool Collapsed)>();
            foreach (var child in children.EnumerateArray())
            {
                if (!child.TryGetProperty("node", out var inner) || Build(inner) is not { } built) continue;
                float size = child.TryGetProperty("size", out var s) && s.TryGetSingle(out float f) && float.IsFinite(f) && f >= 0 ? f : 0;
                parts.Add((built, size, child.TryGetProperty("fixed", out var x) && x.ValueKind == JsonValueKind.True,
                    child.TryGetProperty("collapsed", out var c) && c.ValueKind == JsonValueKind.True));
            }
            if (parts.Count == 0) return null;
            if (parts.Count == 1) return parts[0].Node;
            var orientation = node.TryGetProperty("orientation", out var o) && o.GetString() == "vertical" ? Orientation.Vertical : Orientation.Horizontal;
            var split = main.NewSplit(orientation);
            foreach (var part in parts)
            {
                var pane = split.Panes.Add(part.Node);
                pane.Length = part.Fixed ? GridLength.Fixed(part.Size) : GridLength.Fraction(Math.Max(1, part.Size));
                pane.IsCollapsed = part.Collapsed;
            }
            if (parts.All(p => p.Size > 0)) split.SetSizes(parts.Select(p => p.Size).ToArray());
            return split;
        }
        if (data.TryGetProperty("root", out var rootNode)) main.SetRoot(Build(rootNode));
        if (data.TryGetProperty("floating", out var floatingNodes))
            foreach (var entry in floatingNodes.EnumerateArray())
            {
                if (!entry.TryGetProperty("root", out var floatingRoot) || Build(floatingRoot) is not { } node) continue;
                float Read(string name, float fallback) => entry.TryGetProperty(name, out var v) && v.TryGetSingle(out float f) && float.IsFinite(f) ? f : fallback;
                var bounds = new Rect(Read("x", 100), Read("y", 100), Math.Max(200, Read("width", 360)), Math.Max(120, Read("height", 280)));
                if (main.CanFloat && main.HostWindow is { } host)
                {
                    var layout = main.CreateFloatingLayout();
                    layout.SetRoot(node);
                    main.OpenFloatingWindow(layout, bounds, host);
                }
                else main.InsertNode(node, DockPosition.Right, null, 280, true);
            }
        if (data.TryGetProperty("closed", out var closedIds))
            foreach (var id in closedIds.EnumerateArray())
                if (id.GetString() is { } text && Resolve(text) is { } panel && used.Add(panel)) main.closed.Add(panel);
        foreach (var panel in known.Values) if (used.Add(panel) && panel.KeepWhenClosed) main.closed.Add(panel);
        if (data.TryGetProperty("maximized", out var maximizedId) && maximizedId.GetString() is { } maxId && main.FindPanel(maxId) is { Group: not null } toMaximize && toMaximize.DockLayout == main)
            main.Maximize(toMaximize, data.TryGetProperty("maximizeMode", out var m) && m.GetString() == "layout" ? DockMaximizeMode.Layout : DockMaximizeMode.Window);
        RaiseLayoutChanged();
    }
}
