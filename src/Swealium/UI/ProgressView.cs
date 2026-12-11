using System.Diagnostics;
using System.Globalization;
using Swealium.Accessibility;
using Swealium.Animation;
using Swealium.Graphics;
namespace Swealium.UI;

/// <summary>How a <see cref="ProgressView"/> draws progress.</summary>
public enum ProgressViewMode
{
    /// <summary>A straight track that fills from one end.</summary>
    Bar,
    /// <summary>A circular track that fills clockwise from the top.</summary>
    Ring,
}
/// <summary>The condition a <see cref="ProgressView"/> reports. Each state has its own indicator color.</summary>
public enum ProgressState
{
    Normal,
    /// <summary>Work is on hold. An indeterminate view stops animating and shows a full track.</summary>
    Paused,
    /// <summary>Work failed. An indeterminate view stops animating and shows a full track.</summary>
    Error,
    /// <summary>Work finished successfully.</summary>
    Success,
}

/// <summary>
/// Shows how far an operation has gone, as a <see cref="ProgressViewMode.Bar"/> or a <see cref="ProgressViewMode.Ring"/>.
/// Determinate progress fills to <see cref="Value"/> between <see cref="Minimum"/> and <see cref="Maximum"/> and animates
/// smoothly between values; <see cref="IsIndeterminate"/> shows a looping activity animation instead. Optional extras:
/// a buffer value (as in media streaming), stepped <see cref="Segments"/>, a <see cref="Label"/>, a
/// <see cref="Description"/>, the value as text, and Paused, Error and Success states. Every color accepts a gradient.
/// </summary>
public class ProgressView : Widget
{
    private ProgressViewMode mode;
    private ProgressState state;
    private Orientation orientation;
    private double value, minimum, maximum = 100;
    private double? bufferValue;
    private bool indeterminate;
    private string label = "", description = "";
    private int segments;
    private float barThickness = 6, ringDiameter = 40, ringThickness = 4, preferredLength = 200, segmentGap = 3, spacing = 6, ringStartAngle = -90;
    private TextStyle labelStyle = new() { FontSize = 14, FontWeight = 600, Foreground = new(30, 36, 48) };
    private TextStyle valueTextStyle = new() { FontSize = 13, Foreground = new(80, 88, 102) };
    private TextStyle descriptionStyle = new() { FontSize = 12, Foreground = new(110, 118, 132) };
    private Func<ProgressView, string> valueTextFormatter = DefaultValueText;
    private TimeSpan valueDuration = TimeSpan.FromMilliseconds(250), indeterminateDuration = TimeSpan.FromMilliseconds(1600);
    private Func<double, double> easing = Easing.CubicOut;
    // The drawn fraction animates from animationFrom to the current Fraction.
    private float animationFrom;
    private long animationStart, indeterminateStart;
    private bool animating;

    internal Func<long> Clock { get; set; } = Stopwatch.GetTimestamp;

    public ProgressView()
    {
        IsHitTestVisible = false;
        indeterminateStart = Clock();
    }
    public ProgressView(ProgressViewMode mode) : this() => Mode = mode;

    // Value.
    public ProgressViewMode Mode { get => mode; set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); mode = value; InvalidateLayout(); } }
    /// <summary>The current progress, kept between <see cref="Minimum"/> and <see cref="Maximum"/>. Default 0.</summary>
    public double Value
    {
        get => value;
        set
        {
            if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
            double next = Math.Clamp(value, minimum, maximum);
            if (next == this.value) return;
            float from = DisplayedFraction;
            bool wasComplete = this.value >= maximum;
            this.value = next;
            StartAnimation(from);
            OnValueChanged();
            ValueChanged?.Invoke();
            if (!wasComplete && next >= maximum) { OnCompleted(); Completed?.Invoke(); }
        }
    }
    public double Minimum
    {
        get => minimum;
        set
        {
            if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
            minimum = value;
            if (maximum < value) maximum = value;
            Coerce();
        }
    }
    /// <summary>The value at which progress is complete. Raised below Minimum, Minimum follows it down. Default 100.</summary>
    public double Maximum
    {
        get => maximum;
        set
        {
            if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
            maximum = value;
            if (minimum > value) minimum = value;
            Coerce();
        }
    }
    private void Coerce()
    {
        double next = Math.Clamp(value, minimum, maximum);
        if (next != value) { value = next; ValueChanged?.Invoke(); }
        if (bufferValue is { } b) bufferValue = Math.Clamp(b, minimum, maximum);
        animating = false;
    }
    /// <summary>
    /// A second, lighter fill ahead of the value (such as how much of a video has downloaded), drawn in
    /// <see cref="BufferColor"/>. Null draws none. Default null.
    /// </summary>
    public double? BufferValue
    {
        get => bufferValue;
        set
        {
            if (value is { } v && !double.IsFinite(v)) throw new ArgumentOutOfRangeException(nameof(value));
            bufferValue = value is { } b ? Math.Clamp(b, minimum, maximum) : null;
        }
    }
    /// <summary>Progress from 0 to 1.</summary>
    public double Fraction => maximum > minimum ? (value - minimum) / (maximum - minimum) : 0;
    /// <summary>True shows an endless activity animation instead of a value: for work whose length is unknown.</summary>
    public bool IsIndeterminate
    {
        get => indeterminate;
        set { if (indeterminate == value) return; indeterminate = value; indeterminateStart = Clock(); animating = false; InvalidateLayout(); }
    }
    public ProgressState State { get => state; set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); state = value; } }
    public event Action? ValueChanged;
    /// <summary>Raised when <see cref="Value"/> reaches <see cref="Maximum"/>.</summary>
    public event Action? Completed;
    protected virtual void OnValueChanged() { }
    protected virtual void OnCompleted() { }

    // Text.
    /// <summary>A caption: above a bar, or beside a ring. Also the default accessible name. Empty draws none.</summary>
    public string Label { get => label; set { label = value ?? throw new ArgumentNullException(nameof(value)); InvalidateLayout(); } }
    /// <summary>A second line of detail, such as "12 MB of 40 MB": below a bar, or under the label beside a ring.</summary>
    public string Description { get => description; set { description = value ?? throw new ArgumentNullException(nameof(value)); InvalidateLayout(); } }
    /// <summary>
    /// Draws the value as text: at the end of the label row (or after the bar when there is no label), or in the middle
    /// of a ring. Hidden while indeterminate. Default false.
    /// </summary>
    public bool ShowValueText { get => showValueText; set { showValueText = value; InvalidateLayout(); } }
    private bool showValueText;
    /// <summary>Formats the value text and the accessible value. Default: a whole percentage such as "42%".</summary>
    public Func<ProgressView, string> ValueTextFormatter { get => valueTextFormatter; set { valueTextFormatter = value ?? throw new ArgumentNullException(nameof(value)); InvalidateLayout(); } }
    public TextStyle LabelStyle { get => labelStyle; set { ArgumentNullException.ThrowIfNull(value); value.Validate(); labelStyle = value; InvalidateLayout(); } }
    public TextStyle ValueTextStyle { get => valueTextStyle; set { ArgumentNullException.ThrowIfNull(value); value.Validate(); valueTextStyle = value; InvalidateLayout(); } }
    public TextStyle DescriptionStyle { get => descriptionStyle; set { ArgumentNullException.ThrowIfNull(value); value.Validate(); descriptionStyle = value; InvalidateLayout(); } }
    /// <summary>Gap between the track and its texts. Default 6.</summary>
    public float Spacing { get => spacing; set { CheckBox.ValidateNonNegative(value); spacing = value; InvalidateLayout(); } }
    private static string DefaultValueText(ProgressView view) => Math.Round(view.Fraction * 100).ToString("0", CultureInfo.CurrentCulture) + "%";

    // Geometry.
    /// <summary>Direction of a bar. A vertical bar fills from the bottom and draws its value text below it.</summary>
    public Orientation Orientation { get => orientation; set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); orientation = value; InvalidateLayout(); } }
    /// <summary>
    /// Fills a bar from the other end (right to left, or top to bottom), and a ring counterclockwise. Default false.
    /// </summary>
    public bool IsDirectionReversed { get; set; }
    /// <summary>Thickness of a bar's track. Default 6.</summary>
    public float BarThickness { get => barThickness; set { CheckBox.ValidatePositive(value); barThickness = value; InvalidateLayout(); } }
    /// <summary>A bar's length when its width (or height, when vertical) is not set or stretched. Default 200.</summary>
    public float PreferredLength { get => preferredLength; set { CheckBox.ValidateNonNegative(value); preferredLength = value; InvalidateLayout(); } }
    /// <summary>Outer diameter of a ring. Default 40.</summary>
    public float RingDiameter { get => ringDiameter; set { CheckBox.ValidatePositive(value); ringDiameter = value; InvalidateLayout(); } }
    /// <summary>Stroke width of a ring. Default 4.</summary>
    public float RingThickness { get => ringThickness; set { CheckBox.ValidatePositive(value); ringThickness = value; } }
    /// <summary>Where a ring starts filling, in degrees clockwise from the 3 o'clock position. Default −90 (the top).</summary>
    public float RingStartAngle { get => ringStartAngle; set { if (!float.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value)); ringStartAngle = value; } }
    /// <summary>Rounds the ends of a ring's arc. Ignored when there are segments. Default true.</summary>
    public bool RoundCaps { get; set; } = true;
    /// <summary>Track corner radii of a bar. Null draws a pill. Each segment uses them too.</summary>
    public CornerRadii? TrackRadii { get; set; }
    /// <summary>
    /// Splits the track into this many equal steps with <see cref="SegmentGap"/> between them, as in a step or battery
    /// indicator. 0 draws a continuous track. Default 0.
    /// </summary>
    public int Segments { get => segments; set { if (value is < 0 or > 1000) throw new ArgumentOutOfRangeException(nameof(value)); segments = value; } }
    /// <summary>Gap between segments in logical pixels (along the circle for a ring). Default 3.</summary>
    public float SegmentGap { get => segmentGap; set { CheckBox.ValidateNonNegative(value); segmentGap = value; } }

    // Colors.
    public Color TrackColor { get; set; } = new(226, 230, 237);
    /// <summary>The fill in the Normal state. Gradients span the whole track.</summary>
    public Color IndicatorColor { get; set; } = new(52, 89, 160);
    public Color BufferColor { get; set; } = new(160, 180, 218);
    public Color PausedColor { get; set; } = new(196, 138, 20);
    public Color ErrorColor { get; set; } = new(196, 43, 28);
    public Color SuccessColor { get; set; } = new(16, 124, 16);
    /// <summary>Opacity multiplier while disabled. Default 0.45.</summary>
    public float DisabledOpacity { get => disabledOpacity; set { if (!float.IsFinite(value) || value < 0 || value > 1) throw new ArgumentOutOfRangeException(nameof(value)); disabledOpacity = value; } }
    private float disabledOpacity = .45f;
    /// <summary>The indicator color for the current <see cref="State"/>.</summary>
    public Color ActiveIndicatorColor => state switch
    {
        ProgressState.Paused => PausedColor,
        ProgressState.Error => ErrorColor,
        ProgressState.Success => SuccessColor,
        _ => IndicatorColor,
    };

    // Animation.
    /// <summary>Animates value changes. False jumps straight to the new value. Default true.</summary>
    public bool IsAnimated { get => isAnimated; set { isAnimated = value; if (!value) animating = false; } }
    private bool isAnimated = true;
    /// <summary>Length of a value change animation. Default 250 ms.</summary>
    public TimeSpan ValueAnimationDuration { get => valueDuration; set { if (value < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(value)); valueDuration = value; } }
    public Func<double, double> AnimationEasing { get => easing; set => easing = value ?? throw new ArgumentNullException(nameof(value)); }
    /// <summary>Length of one loop of the indeterminate animation. Default 1.6 s.</summary>
    public TimeSpan IndeterminateDuration { get => indeterminateDuration; set { if (value <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(value)); indeterminateDuration = value; } }
    /// <summary>True while the indeterminate animation is running (indeterminate, not paused or failed, and animated).</summary>
    public bool IsIndeterminateAnimating => indeterminate && state is ProgressState.Normal or ProgressState.Success && IsAnimated;

    /// <summary>The fraction being drawn, from 0 to 1, including a value change animation in progress.</summary>
    public float DisplayedFraction
    {
        get
        {
            float target = (float)Fraction;
            if (!animating) return target;
            double t = valueDuration <= TimeSpan.Zero ? 1 : (Clock() - animationStart) / (double)Stopwatch.Frequency / valueDuration.TotalSeconds;
            if (t >= 1) { animating = false; return target; }
            t = Math.Max(0, t);
            return animationFrom + (target - animationFrom) * (float)Math.Clamp(easing(t), -0.5, 1.5);
        }
    }
    private void StartAnimation(float from)
    {
        if (!IsAnimated || indeterminate || valueDuration <= TimeSpan.Zero || from == (float)Fraction) { animating = false; return; }
        animationFrom = from; animationStart = Clock(); animating = true;
    }
    // Position in the indeterminate loop, from 0 up (whole loops included).
    private double LoopTime => (Clock() - indeterminateStart) / (double)Stopwatch.Frequency / indeterminateDuration.TotalSeconds;

    private string ValueText => showValueText && !indeterminate ? valueTextFormatter(this) : "";
    private bool Vertical => mode == ProgressViewMode.Bar && orientation == Orientation.Vertical;

    // Layout.
    protected override Size MeasureContent(Size available)
    {
        string valueText = ValueText;
        Size labelSize = label.Length > 0 ? TextMetrics.Measure(label, labelStyle) : default;
        Size descriptionSize = description.Length > 0 ? TextMetrics.Measure(description, descriptionStyle) : default;
        // Reserve the widest likely value text so the layout does not shift as the value grows.
        Size valueSize = showValueText ? TextMetrics.Measure(valueText.Length > 0 && valueText.Length > 4 ? valueText : "100%", valueTextStyle) : default;
        if (mode == ProgressViewMode.Ring)
        {
            // Round up so the drawn text never falls a fraction of a pixel short and gets an ellipsis.
            float textWidth = MathF.Ceiling(Math.Max(labelSize.Width, descriptionSize.Width));
            if (textWidth > 0) textWidth += 1;
            float textHeight = labelSize.Height + descriptionSize.Height + (label.Length > 0 && description.Length > 0 ? 2 : 0);
            return new(ringDiameter + (textWidth > 0 ? spacing * 1.5f + textWidth : 0), Math.Max(ringDiameter, textHeight));
        }
        if (Vertical)
            return new(Math.Max(barThickness, valueSize.Width), preferredLength + (showValueText ? spacing + valueSize.Height : 0));
        float width = Math.Max(preferredLength, MathF.Ceiling(Math.Max(labelSize.Width, descriptionSize.Width)) + 1);
        bool inline = showValueText && label.Length == 0;
        if (inline) width += spacing + MathF.Ceiling(valueSize.Width) + 1;
        float height = Math.Max(barThickness, inline ? valueSize.Height : 0);
        if (label.Length > 0) height += Math.Max(labelSize.Height, showValueText ? valueSize.Height : 0) + spacing;
        if (description.Length > 0) height += descriptionSize.Height + spacing;
        return new(width, height);
    }

    /// <summary>The track rectangle (a ring's bounding square) in local coordinates after layout.</summary>
    public Rect TrackBounds
    {
        get
        {
            Rect content = ContentBounds;
            if (mode == ProgressViewMode.Ring)
            {
                float d = Math.Max(0, Math.Min(ringDiameter, Math.Min(content.Width, content.Height)));
                return new(content.X, content.Y + (content.Height - d) / 2, d, d);
            }
            Size valueSize = showValueText ? TextMetrics.Measure("100%", valueTextStyle) : default;
            if (Vertical)
            {
                float t = Math.Min(barThickness, content.Width);
                float h = Math.Max(0, content.Height - (showValueText ? spacing + valueSize.Height : 0));
                return new(content.X + (content.Width - t) / 2, content.Y, t, h);
            }
            float y = content.Y;
            if (label.Length > 0)
                y += Math.Max(label.Length > 0 ? TextMetrics.Measure(label, labelStyle).Height : 0, showValueText ? valueSize.Height : 0) + spacing;
            bool inline = showValueText && label.Length == 0;
            float rowHeight = Math.Max(barThickness, inline ? valueSize.Height : 0);
            float width = Math.Max(0, content.Width - (inline ? spacing + TextMetrics.Measure(MeasureValueSample, valueTextStyle).Width : 0));
            return new(content.X, y + (rowHeight - barThickness) / 2, width, Math.Min(barThickness, Math.Max(0, content.Height)));
        }
    }
    private string MeasureValueSample { get { string text = ValueText; return text.Length > 4 ? text : "100%"; } }

    // Drawing.
    public override void Draw(DrawingContext context)
    {
        IDisposable? fade = IsEnabled ? null : context.PushOpacity(disabledOpacity);
        try
        {
            if (mode == ProgressViewMode.Ring) DrawRing(context); else DrawBar(context);
            DrawTexts(context);
        }
        finally { fade?.Dispose(); }
    }

    // The indicator as [start, end] fractions of the track. The indeterminate ranges may run past either end.
    private (float Start, float End) IndicatorRange()
    {
        if (!indeterminate) return (0, DisplayedFraction);
        if (!IsIndeterminateAnimating) return (0, 1);
        if (mode == ProgressViewMode.Ring)
        {
            // An arc that grows and shrinks while the whole ring turns. Each loop the tail jumps ahead by the
            // shrink distance so the motion stays continuous across loops.
            double time = LoopTime, loop = Math.Floor(time), t = time - loop;
            const double minArc = 0.08, maxArc = 0.72;
            double arc = minArc + (maxArc - minArc) * Easing.SineInOut(t < .5 ? t * 2 : 2 - t * 2);
            double tail = t < .5 ? 0 : (maxArc - arc);
            double start = time * 0.75 + loop * (maxArc - minArc) + tail;
            return ((float)start, (float)(start + arc));
        }
        // A bar that sweeps across the track, stretching in the middle of its run.
        double p = LoopTime % 1;
        double length = 0.22 + 0.28 * Math.Sin(Math.PI * p);
        double head = -length + (1 + length) * Easing.CubicInOut(p);
        return ((float)head, (float)(head + length));
    }

    private void DrawBar(DrawingContext context)
    {
        Rect track = TrackBounds;
        if (track.Width <= 0 || track.Height <= 0) return;
        bool vertical = Vertical;
        float length = vertical ? track.Height : track.Width;
        bool reversed = IsDirectionReversed ^ vertical; // vertical bars fill from the bottom
        CornerRadii radii = TrackRadii ?? new CornerRadii(Math.Min(track.Width, track.Height) / 2);
        // Converts a [from, to] fraction range (from the fill origin) into a rectangle on the track.
        Rect Span(float from, float to, Rect within)
        {
            float a = Math.Clamp(from, 0, 1) * length, b = Math.Clamp(to, 0, 1) * length;
            if (reversed) (a, b) = (length - b, length - a);
            return vertical ? new(track.X, track.Y + a, track.Width, b - a) : new(track.X + a, track.Y, b - a, track.Height);
        }
        var parts = SegmentRanges();
        foreach (var (from, to) in parts)
        {
            Rect piece = Span(from, to, track);
            if (piece.Width > 0 && piece.Height > 0) context.FillRectangle(piece, TrackColor, radii.Normalize(new(piece.Width, piece.Height)));
        }
        void Fill(float from, float to, Color color)
        {
            if (to <= from) return;
            foreach (var (segmentFrom, segmentTo) in parts)
            {
                float a = Math.Max(from, segmentFrom), b = Math.Min(to, segmentTo);
                if (b <= a) continue;
                Rect segment = Span(segmentFrom, segmentTo, track), fill = Span(a, b, track);
                if (fill.Width <= 0 || fill.Height <= 0) continue;
                CornerRadii shape = radii.Normalize(new(segment.Width, segment.Height));
                using (context.PushClip(segment, shape))
                    context.FillRectangle(fill, color, radii.Normalize(new(fill.Width, fill.Height)));
            }
        }
        if (!indeterminate && bufferValue is { } buffer && maximum > minimum)
            Fill(0, (float)((buffer - minimum) / (maximum - minimum)), BufferColor);
        var (start, end) = IndicatorRange();
        Fill(start, end, ActiveIndicatorColor);
    }
    // The track's pieces as fractions of its length: one piece, or one per segment with the gaps left out.
    private List<(float From, float To)> SegmentRanges()
    {
        var list = new List<(float, float)>();
        float length = mode == ProgressViewMode.Ring ? MathF.PI * Math.Max(1, TrackBounds.Width - ringThickness) : Math.Max(1, Vertical ? TrackBounds.Height : TrackBounds.Width);
        if (segments <= 1) { list.Add((0, 1)); return list; }
        float gap = Math.Min(segmentGap / length, 0.5f / segments);
        float step = 1f / segments;
        // A ring's gaps sit centered on the segment boundaries; a bar has no gap at either end.
        for (int i = 0; i < segments; i++)
        {
            float from = i * step + (mode == ProgressViewMode.Ring || i > 0 ? gap / 2 : 0);
            float to = (i + 1) * step - (mode == ProgressViewMode.Ring || i < segments - 1 ? gap / 2 : 0);
            list.Add((from, to));
        }
        return list;
    }

    private void DrawRing(DrawingContext context)
    {
        Rect box = TrackBounds;
        float stroke = Math.Min(ringThickness, box.Width / 2);
        if (box.Width <= 0 || stroke <= 0) return;
        Rect oval = new(box.X + stroke / 2, box.Y + stroke / 2, box.Width - stroke, box.Height - stroke);
        if (oval.Width <= 0) return;
        float direction = IsDirectionReversed ? -1 : 1;
        var parts = SegmentRanges();
        bool continuous = parts.Count == 1;
        var cap = continuous && RoundCaps ? PathLineCap.Round : PathLineCap.Flat;
        void Arc(float from, float to, Color color, PathLineCap lineCap)
        {
            float sweep = (to - from) * 360;
            if (sweep <= 0.01f) return;
            using var path = new VectorPath();
            if (sweep >= 359.99f) path.AddEllipse(oval);
            else path.ArcTo(oval, ringStartAngle + direction * from * 360, direction * sweep, true);
            context.StrokePath(path, color, stroke, sweep >= 359.99f ? PathLineCap.Flat : lineCap);
        }
        foreach (var (from, to) in parts) Arc(from, to, TrackColor, PathLineCap.Flat);
        void Fill(float from, float to, Color color)
        {
            if (to <= from) return;
            if (to - from >= 1) { foreach (var (a, b) in parts) Arc(a, b, color, continuous ? cap : PathLineCap.Flat); return; }
            // Wrap the range into [0, 1), splitting it where it crosses the start.
            float shift = MathF.Floor(from);
            from -= shift; to -= shift;
            foreach (var (rangeFrom, rangeTo) in to > 1 ? new[] { (from, 1f), (0f, to - 1) } : [(from, to)])
                foreach (var (segmentFrom, segmentTo) in parts)
                {
                    float a = Math.Max(rangeFrom, segmentFrom), b = Math.Min(rangeTo, segmentTo);
                    if (b > a) Arc(a, b, color, cap);
                }
        }
        if (!indeterminate && bufferValue is { } buffer && maximum > minimum)
            Fill(0, (float)((buffer - minimum) / (maximum - minimum)), BufferColor);
        var (start, end) = IndicatorRange();
        if (indeterminate && IsIndeterminateAnimating && continuous && end - start < 1)
        {
            // One unbroken arc, even where it crosses the start angle.
            using var path = new VectorPath();
            path.ArcTo(oval, ringStartAngle + direction * start * 360, direction * (end - start) * 360, true);
            context.StrokePath(path, ActiveIndicatorColor, stroke, cap);
        }
        else Fill(start, end, ActiveIndicatorColor);
    }

    private void DrawTexts(DrawingContext context)
    {
        Rect content = ContentBounds, track = TrackBounds;
        string valueText = ValueText;
        var left = new TextOptions { Wrapping = TextWrapping.None, VerticalAlignment = TextVerticalAlignment.Center, Ellipsis = true };
        var right = left with { Alignment = TextAlignment.End };
        var center = left with { Alignment = TextAlignment.Center };
        if (mode == ProgressViewMode.Ring)
        {
            if (valueText.Length > 0) context.DrawText(valueText, track, valueTextStyle, center);
            float x = track.X + track.Width + spacing * 1.5f, width = content.X + content.Width - x;
            if (width <= 0 || (label.Length == 0 && description.Length == 0)) return;
            float labelHeight = label.Length > 0 ? TextMetrics.Measure(label, labelStyle).Height : 0;
            float descriptionHeight = description.Length > 0 ? TextMetrics.Measure(description, descriptionStyle).Height : 0;
            float total = labelHeight + descriptionHeight + (labelHeight > 0 && descriptionHeight > 0 ? 2 : 0);
            float y = content.Y + (content.Height - total) / 2;
            if (label.Length > 0) { context.DrawText(label, new(x, y, width, labelHeight), labelStyle, left); y += labelHeight + 2; }
            if (description.Length > 0) context.DrawText(description, new(x, y, width, descriptionHeight), descriptionStyle, left);
            return;
        }
        if (Vertical)
        {
            if (valueText.Length > 0)
                context.DrawText(valueText, new(content.X, track.Y + track.Height + spacing, content.Width, Math.Max(0, content.Y + content.Height - track.Y - track.Height - spacing)), valueTextStyle, center);
            return;
        }
        if (label.Length > 0)
        {
            float rowHeight = track.Y - spacing - content.Y;
            Rect row = new(content.X, content.Y, content.Width, Math.Max(0, rowHeight));
            float valueWidth = valueText.Length > 0 ? TextMetrics.Measure(valueText, valueTextStyle).Width : 0;
            context.DrawText(label, new(row.X, row.Y, Math.Max(0, row.Width - (valueWidth > 0 ? valueWidth + spacing : 0)), row.Height), labelStyle, left);
            if (valueText.Length > 0) context.DrawText(valueText, row, valueTextStyle, right);
        }
        else if (valueText.Length > 0)
        {
            float x = track.X + track.Width + spacing;
            context.DrawText(valueText, new(x, track.Y + track.Height / 2 - 20, Math.Max(0, content.X + content.Width - x), 40), valueTextStyle, right);
        }
        if (description.Length > 0)
        {
            float height = TextMetrics.Measure(description, descriptionStyle).Height;
            context.DrawText(description, new(content.X, track.Y + track.Height + spacing, content.Width, height), descriptionStyle, left);
        }
    }

    internal override AccessibilityRole DefaultAccessibilityRole => AccessibilityRole.ProgressBar;
    internal override string? DefaultAccessibilityValue
    {
        get
        {
            string text = indeterminate ? "Busy" : valueTextFormatter(this);
            return state == ProgressState.Normal ? text : $"{text} ({state})";
        }
    }
}
