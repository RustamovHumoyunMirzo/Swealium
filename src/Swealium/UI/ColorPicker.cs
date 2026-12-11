using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Globalization;
using Swealium.Accessibility;
using Swealium.Graphics;
using Swealium.Input;
namespace Swealium.UI;

/// <summary>A color component edited by a <see cref="ColorChannelSlider"/>.</summary>
public enum ColorChannel { Hue, Saturation, Value, Alpha, Red, Green, Blue }

/// <summary>
/// Picks a color: a saturation/brightness <see cref="Spectrum"/>, a <see cref="HueSlider"/>, an optional
/// <see cref="AlphaSlider"/>, a preview, a hex box and optional <see cref="Swatches"/>. The value is a
/// <see cref="Graphics.Color"/>; <see cref="HsvColor"/> keeps the hue while the color is gray. Every part is a public
/// widget you can restyle, hide or use on its own.
/// </summary>
public class ColorPicker : Container
{
    private HsvColor hsv = new(210, .67f, .63f);
    private Color? previousColor;
    private bool alphaEnabled = true, updating;
    private float swatchSize = 22;
    private readonly Container footer = new() { Layout = LayoutMode.Horizontal, Gap = 8 };
    private readonly WrapContainer swatchRow = new() { Gap = 6, LineGap = 6 };

    public ColorPicker()
    {
        Layout = LayoutMode.Vertical;
        Gap = 10;
        Padding = new Thickness(4);
        Spectrum = new ColorSpectrum { Height = 180 };
        HueSlider = new ColorChannelSlider { Channel = ColorChannel.Hue };
        AlphaSlider = new ColorChannelSlider { Channel = ColorChannel.Alpha };
        Preview = new ColorPreview(this) { Width = 48, Height = 32 };
        HexBox = new TextBox { Grow = 1, MaxLength = 9, Padding = new(8, 6), Placeholder = "#RRGGBB" };
        HexBox.Accessibility.Name = "Hex";
        HueSlider.Accessibility.Name = "Hue";
        AlphaSlider.Accessibility.Name = "Alpha";
        Spectrum.ColorChanged += () => Set(Spectrum.Color, Spectrum);
        HueSlider.ColorChanged += () => Set(HueSlider.Color, HueSlider);
        AlphaSlider.ColorChanged += () => Set(AlphaSlider.Color, AlphaSlider);
        HexBox.Submitted += CommitHex;
        HexBox.FocusChanged += () => { if (!HexBox.IsFocused) CommitHex(); };
        footer.Children.Add(Preview);
        footer.Children.Add(HexBox);
        Children.Add(Spectrum);
        Children.Add(HueSlider);
        Children.Add(AlphaSlider);
        Children.Add(footer);
        Children.Add(swatchRow);
        var swatches = new ObservableCollection<Color>();
        swatches.CollectionChanged += SwatchesChanged;
        Swatches = swatches;
        swatchRow.IsVisible = false;
        Sync(null);
    }

    /// <summary>The chosen color. Assigning keeps the current hue when the new color is gray.</summary>
    public Color Color { get => hsv.ToColor(); set => Set(value.ToHsv(hsv.Hue), null); }
    /// <summary>The chosen color in HSV, with full precision and a hue that survives gray colors.</summary>
    public HsvColor HsvColor { get => hsv; set => Set(value, null); }
    public event Action? ColorChanged;
    protected virtual void OnColorChanged(Color oldColor, Color newColor) { }

    /// <summary>When set, the preview shows this color beside the new one (for example the color before editing). Click it to go back.</summary>
    public Color? PreviousColor { get => previousColor; set => previousColor = value; }
    /// <summary>Show the alpha slider and edit alpha in hex. When false, the color is kept opaque. Default true.</summary>
    public bool IsAlphaEnabled
    {
        get => alphaEnabled;
        set { alphaEnabled = value; AlphaSlider.IsVisible = value; if (!value && hsv.Alpha < 1) Set(hsv.WithAlpha(1), null); else Sync(null); HexBox.Placeholder = value ? "#RRGGBBAA" : "#RRGGBB"; }
    }
    public bool IsSpectrumVisible { get => Spectrum.IsVisible; set => Spectrum.IsVisible = value; }
    public bool IsHueSliderVisible { get => HueSlider.IsVisible; set => HueSlider.IsVisible = value; }
    public bool IsPreviewVisible { get => Preview.IsVisible; set { Preview.IsVisible = value; footer.IsVisible = value || HexBox.IsVisible; } }
    public bool IsHexInputVisible { get => HexBox.IsVisible; set { HexBox.IsVisible = value; footer.IsVisible = value || Preview.IsVisible; } }

    /// <summary>Preset colors shown as clickable swatches below the editor. Empty hides the row.</summary>
    public ObservableCollection<Color> Swatches { get; }
    public float SwatchSize { get => swatchSize; set { CheckBox.ValidatePositive(value); swatchSize = value; foreach (var s in swatchRow.Children) { s.Width = value; s.Height = value; } } }
    public CornerRadii SwatchRadii { get; set; } = new(4);
    /// <summary>Ring drawn around the swatch that matches the current color.</summary>
    public Color SwatchSelectionColor { get; set; } = new(52, 89, 160);
    public Color SwatchBorderColor { get; set; } = new(0, 0, 0, 40);

    // Parts.
    public ColorSpectrum Spectrum { get; }
    public ColorChannelSlider HueSlider { get; }
    public ColorChannelSlider AlphaSlider { get; }
    /// <summary>The swatch showing the current color (and <see cref="PreviousColor"/>).</summary>
    public Widget Preview { get; }
    public TextBox HexBox { get; }

    private void Set(HsvColor value, Widget? source)
    {
        if (updating) return;
        if (!alphaEnabled) value = value.WithAlpha(1);
        Color old = hsv.ToColor();
        bool changed = value != hsv;
        hsv = value;
        Sync(source);
        if (changed && old != hsv.ToColor()) { OnColorChanged(old, hsv.ToColor()); ColorChanged?.Invoke(); }
        else if (changed) ColorChanged?.Invoke(); // hue or precision changed without an 8-bit difference
    }
    private void Sync(Widget? source)
    {
        updating = true;
        try
        {
            if (!ReferenceEquals(source, Spectrum)) Spectrum.Color = hsv;
            if (!ReferenceEquals(source, HueSlider)) HueSlider.Color = hsv;
            if (!ReferenceEquals(source, AlphaSlider)) AlphaSlider.Color = hsv;
            if (!HexBox.IsFocused) HexBox.Text = hsv.ToColor().ToHex(alphaEnabled);
        }
        finally { updating = false; }
    }
    private void CommitHex()
    {
        if (Color.TryParseHex(HexBox.Text, out var parsed))
        {
            if (!alphaEnabled) parsed = parsed with { A = 255 };
            if (parsed != hsv.ToColor()) Set(parsed.ToHsv(hsv.Hue), HexBox);
        }
        HexBox.Text = hsv.ToColor().ToHex(alphaEnabled); // normalize or revert invalid text
    }
    private void SwatchesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        swatchRow.Children.Clear();
        foreach (var color in Swatches) swatchRow.Children.Add(new Swatch(this, color) { Width = swatchSize, Height = swatchSize });
        swatchRow.IsVisible = Swatches.Count > 0;
    }

    internal static void DrawCheckerboard(DrawingContext context, Rect area, CornerRadii radii, float cell = 6)
    {
        using var clip = context.PushClip(area, radii);
        context.FillRectangle(area, Color.White);
        Color dark = new(204, 208, 214);
        for (float y = area.Y, row = 0; y < area.Y + area.Height; y += cell, row++)
            for (float x = area.X + (row % 2 == 0 ? 0 : cell); x < area.X + area.Width; x += cell * 2)
                context.FillRectangle(new(x, y, Math.Min(cell, area.X + area.Width - x), Math.Min(cell, area.Y + area.Height - y)), dark);
    }
    internal static void DrawThumb(DrawingContext context, Point center, float diameter, Color fill)
    {
        float r = diameter / 2;
        context.FillEllipse(new(center.X - r - 1, center.Y - r - 1, diameter + 2, diameter + 2), new(0, 0, 0, 110));
        context.FillEllipse(new(center.X - r, center.Y - r, diameter, diameter), Color.White);
        float inner = Math.Max(0, diameter - 6);
        if (inner > 0) context.FillEllipse(new(center.X - inner / 2, center.Y - inner / 2, inner, inner), fill with { A = 255 });
    }

    private sealed class ColorPreview(ColorPicker owner) : Widget
    {
        public override void Draw(DrawingContext context)
        {
            Rect box = new(0, 0, ActualWidth, ActualHeight);
            CornerRadii radii = new(4);
            DrawCheckerboard(context, box, radii);
            if (owner.previousColor is { } previous)
            {
                float half = box.Width / 2;
                context.FillRectangle(new(0, 0, half, box.Height), previous, new CornerRadii(4, 0, 0, 4));
                context.FillRectangle(new(half, 0, box.Width - half, box.Height), owner.Color, new CornerRadii(0, 4, 4, 0));
            }
            else context.FillRectangle(box, owner.Color, radii);
            context.StrokeRectangle(box, owner.SwatchBorderColor, radii, 1);
        }
        protected override void OnClick() { if (owner.previousColor is { } previous) owner.Color = previous; }
        internal override AccessibilityRole DefaultAccessibilityRole => AccessibilityRole.Image;
        internal override string? DefaultAccessibilityValue => owner.Color.ToHex(owner.alphaEnabled);
    }

    private sealed class Swatch : Widget
    {
        private readonly ColorPicker owner;
        public Swatch(ColorPicker owner, Color color)
        {
            this.owner = owner; SwatchColor = color; IsFocusable = true; Cursor = Swealium.Input.Cursor.Pointer;
            FocusStroke = new(2, new Color(60, 110, 220));
            Accessibility.Name = color.ToHex(color.A < 255);
        }
        public Color SwatchColor { get; }
        public override void Draw(DrawingContext context)
        {
            Radii = owner.SwatchRadii;
            Rect box = new(0, 0, ActualWidth, ActualHeight);
            if (SwatchColor.A < 255) DrawCheckerboard(context, box, Radii, 5);
            context.FillRectangle(box, SwatchColor, Radii);
            bool current = owner.Color == SwatchColor;
            context.StrokeRectangle(new(.5f, .5f, box.Width - 1, box.Height - 1), current ? owner.SwatchSelectionColor : IsPointerOver ? new(0, 0, 0, 90) : owner.SwatchBorderColor, Radii, current ? 2 : 1);
        }
        protected override void OnClick() => owner.Color = SwatchColor;
        protected override void OnKeyboardInput(KeyEvent e) { if (e.IsDown && e.Key is Key.Space or Key.Enter) { owner.Color = SwatchColor; e.Handled = true; } }
        internal override AccessibilityRole DefaultAccessibilityRole => AccessibilityRole.Button;
        internal override AccessibilityActions DefaultAccessibilityActions => AccessibilityActions.Invoke;
        protected override bool OnAccessibilityAction(AccessibilityActionRequest request)
        {
            if (request.Action != AccessibilityAction.Invoke) return false;
            owner.Color = SwatchColor; return true;
        }
    }
}

/// <summary>
/// A two-dimensional saturation (horizontal) and value (vertical) area for the current hue, drawn with
/// <see cref="Gradient"/>s. Drag to choose; arrow keys move by 1% (10% with Shift).
/// </summary>
public class ColorSpectrum : Widget
{
    private HsvColor color = new(0, 1, 1);
    private PointerId? dragPointer;
    private float thumbSize = 16;

    public ColorSpectrum()
    {
        IsFocusable = true;
        Radii = new CornerRadii(6);
        ClipToBounds = false; // the thumb may overhang the edges
        FocusStroke = new(2, new Color(60, 110, 220));
        Cursor = Swealium.Input.Cursor.Crosshair;
        MinHeight = 40;
        Accessibility.Name = "Saturation and brightness";
    }
    public HsvColor Color { get => color; set { if (color == value) return; color = value; ColorChanged?.Invoke(); } }
    public event Action? ColorChanged;
    public float ThumbSize { get => thumbSize; set { CheckBox.ValidatePositive(value); thumbSize = value; } }
    public Color BorderColor { get; set; } = new(0, 0, 0, 40);
    public bool IsDragging => dragPointer is not null;

    protected override Size MeasureContent(Size available) => new(160, 120);
    /// <summary>The whole rectangle, plus half a thumb around it, picks colors; rounded corners do not cut out the extremes.</summary>
    public override bool ContainsPoint(Point local) => local.X >= -thumbSize / 2 && local.Y >= -thumbSize / 2 && local.X <= ActualWidth + thumbSize / 2 && local.Y <= ActualHeight + thumbSize / 2;
    /// <summary>Thumb center in local coordinates.</summary>
    public Point ThumbCenter
    {
        get { Rect c = ContentBounds; return new(c.X + color.Saturation * c.Width, c.Y + (1 - color.Value) * c.Height); }
    }
    public override void Draw(DrawingContext context)
    {
        Rect c = ContentBounds;
        if (c.Width <= 0 || c.Height <= 0) return;
        CornerRadii radii = Radii.Normalize(new(c.Width, c.Height));
        Color hue = Graphics.Color.FromHsv(color.Hue, 1, 1);
        context.FillRectangle(c, Gradient.Horizontal(Graphics.Color.White, hue), radii);
        context.FillRectangle(c, Gradient.Vertical(new Color(0, 0, 0, 0), Graphics.Color.Black), radii);
        context.StrokeRectangle(c, BorderColor, radii, 1);
        if (!IsInteractable) context.FillRectangle(c, new Color(255, 255, 255, 140), radii);
        ColorPicker.DrawThumb(context, ThumbCenter, thumbSize, color.ToColor());
    }
    private void SetFrom(Point local)
    {
        Rect c = ContentBounds;
        if (c.Width <= 0 || c.Height <= 0) return;
        float s = Math.Clamp((local.X - c.X) / c.Width, 0, 1), v = 1 - Math.Clamp((local.Y - c.Y) / c.Height, 0, 1);
        Color = new HsvColor(color.Hue, s, v, color.Alpha);
    }
    protected override void OnPointerInput(PointerEvent e)
    {
        base.OnPointerInput(e);
        if (e.Kind == PointerEventKind.Down && e.Button == PointerButton.Primary && IsInteractable) { dragPointer = e.PointerId; SetFrom(e.Position); e.Handled = true; }
        else if (e.Kind == PointerEventKind.Move && dragPointer == e.PointerId) { SetFrom(e.Position); e.Handled = true; }
        else if (e.Kind is PointerEventKind.Up or PointerEventKind.Cancel && dragPointer == e.PointerId) { dragPointer = null; e.Handled = true; }
    }
    protected override void OnKeyboardInput(KeyEvent e)
    {
        if (!e.IsDown || !IsInteractable) return;
        float step = e.Modifiers.HasFlag(KeyModifiers.Shift) ? .1f : .01f;
        HsvColor? next = e.Key switch
        {
            Key.Left => color.WithSaturation(color.Saturation - step),
            Key.Right => color.WithSaturation(color.Saturation + step),
            Key.Up => color.WithValue(color.Value + step),
            Key.Down => color.WithValue(color.Value - step),
            _ => null
        };
        if (next is { } n) { Color = n; e.Handled = true; }
    }
    internal override string? DefaultAccessibilityValue => string.Create(CultureInfo.CurrentCulture, $"Saturation {color.Saturation:P0}, brightness {color.Value:P0}");
}

/// <summary>
/// A horizontal slider for one <see cref="ColorChannel"/> of a color, whose track shows the gradient of that channel
/// (over a checkerboard for alpha). Arrow keys change it by 1 (degree or percent; 10 with Shift), Home/End jump to the ends.
/// </summary>
public class ColorChannelSlider : Widget
{
    private HsvColor color = new(0, 1, 1);
    private ColorChannel channel;
    private PointerId? dragPointer;
    private float trackHeight = 12, thumbSize = 18;

    public ColorChannelSlider()
    {
        IsFocusable = true;
        ClipToBounds = false;
        FocusStroke = new(2, new Color(60, 110, 220));
        Radii = new CornerRadii(6);
        Cursor = Swealium.Input.Cursor.Pointer;
    }
    public ColorChannel Channel { get => channel; set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); channel = value; } }
    /// <summary>The whole color; the slider edits only its <see cref="Channel"/>.</summary>
    public HsvColor Color { get => color; set { if (color == value) return; color = value; ColorChanged?.Invoke(); } }
    public event Action? ColorChanged;
    public float TrackHeight { get => trackHeight; set { CheckBox.ValidatePositive(value); trackHeight = value; InvalidateLayout(); } }
    public float ThumbSize { get => thumbSize; set { CheckBox.ValidatePositive(value); thumbSize = value; InvalidateLayout(); } }
    public bool IsDragging => dragPointer is not null;

    /// <summary>Largest channel value: 360 for hue, 255 for red/green/blue, 1 otherwise.</summary>
    public double Maximum => channel switch { ColorChannel.Hue => 360, ColorChannel.Red or ColorChannel.Green or ColorChannel.Blue => 255, _ => 1 };
    /// <summary>The channel's value in its own units (degrees, 0–255 or 0–1).</summary>
    public double Value
    {
        get
        {
            Color rgb = color.ToColor();
            return channel switch
            {
                ColorChannel.Hue => color.Hue, ColorChannel.Saturation => color.Saturation, ColorChannel.Value => color.Value, ColorChannel.Alpha => color.Alpha,
                ColorChannel.Red => rgb.R, ColorChannel.Green => rgb.G, _ => rgb.B
            };
        }
        set
        {
            if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
            Color = With(Math.Clamp(value, 0, Maximum));
        }
    }
    private HsvColor With(double v)
    {
        float f = (float)v;
        if (channel is ColorChannel.Red or ColorChannel.Green or ColorChannel.Blue)
        {
            Color rgb = color.ToColor();
            byte b = (byte)Math.Round(v);
            rgb = channel switch { ColorChannel.Red => rgb with { R = b }, ColorChannel.Green => rgb with { G = b }, _ => rgb with { B = b } };
            HsvColor converted = rgb.ToHsv(color.Hue);
            return converted.WithAlpha(color.Alpha);
        }
        return channel switch
        {
            ColorChannel.Hue => color.WithHue(f >= 360 ? 359.999f : f),
            ColorChannel.Saturation => color.WithSaturation(f),
            ColorChannel.Value => color.WithValue(f),
            _ => color.WithAlpha(f),
        };
    }
    protected override Size MeasureContent(Size available) => new(160, Math.Max(trackHeight, thumbSize));
    public override bool ContainsPoint(Point local) => local.X >= 0 && local.Y >= 0 && local.X <= ActualWidth && local.Y <= ActualHeight;
    private Rect Track { get { Rect c = ContentBounds; return new(c.X, c.Y + (c.Height - trackHeight) / 2, c.Width, trackHeight); } }
    /// <summary>Thumb center in local coordinates.</summary>
    public Point ThumbCenter
    {
        get
        {
            Rect t = Track;
            float travel = Math.Max(0, t.Width - thumbSize);
            return new(t.X + thumbSize / 2 + travel * (float)(Value / Maximum), t.Y + t.Height / 2);
        }
    }
    private Color[] Stops()
    {
        Color rgb = color.ToColor();
        return channel switch
        {
            ColorChannel.Hue => Enumerable.Range(0, 7).Select(i => Graphics.Color.FromHsv(i * 60 % 360, 1, 1)).ToArray(),
            ColorChannel.Saturation => [color.WithSaturation(0).WithAlpha(1).ToColor(), color.WithSaturation(1).WithAlpha(1).ToColor()],
            ColorChannel.Value => [Graphics.Color.Black, color.WithValue(1).WithAlpha(1).ToColor()],
            ColorChannel.Alpha => [rgb with { A = 0 }, rgb with { A = 255 }],
            ColorChannel.Red => [rgb with { R = 0, A = 255 }, rgb with { R = 255, A = 255 }],
            ColorChannel.Green => [rgb with { G = 0, A = 255 }, rgb with { G = 255, A = 255 }],
            _ => [rgb with { B = 0, A = 255 }, rgb with { B = 255, A = 255 }],
        };
    }
    public override void Draw(DrawingContext context)
    {
        Rect t = Track;
        if (t.Width <= 0 || t.Height <= 0) return;
        CornerRadii radii = new CornerRadii(t.Height / 2).Normalize(new(t.Width, t.Height));
        if (channel == ColorChannel.Alpha) ColorPicker.DrawCheckerboard(context, t, radii, t.Height / 2);
        context.FillRectangle(t, Gradient.Horizontal(Stops()), radii);
        context.StrokeRectangle(t, new Color(0, 0, 0, 40), radii, 1);
        if (!IsInteractable) context.FillRectangle(t, new Color(255, 255, 255, 140), radii);
        Color thumb = channel switch { ColorChannel.Hue => Graphics.Color.FromHsv(color.Hue, 1, 1), ColorChannel.Alpha => color.ToColor(), _ => color.WithAlpha(1).ToColor() };
        ColorPicker.DrawThumb(context, ThumbCenter, thumbSize, thumb);
    }
    private void SetFrom(float x)
    {
        Rect t = Track;
        float travel = Math.Max(1, t.Width - thumbSize);
        Value = Math.Clamp((x - t.X - thumbSize / 2) / travel, 0, 1) * Maximum;
    }
    protected override void OnPointerInput(PointerEvent e)
    {
        base.OnPointerInput(e);
        if (e.Kind == PointerEventKind.Down && e.Button == PointerButton.Primary && IsInteractable) { dragPointer = e.PointerId; SetFrom(e.Position.X); e.Handled = true; }
        else if (e.Kind == PointerEventKind.Move && dragPointer == e.PointerId) { SetFrom(e.Position.X); e.Handled = true; }
        else if (e.Kind is PointerEventKind.Up or PointerEventKind.Cancel && dragPointer == e.PointerId) { dragPointer = null; e.Handled = true; }
    }
    private double SmallStep => channel switch { ColorChannel.Hue => 1, ColorChannel.Red or ColorChannel.Green or ColorChannel.Blue => 1, _ => .01 };
    protected override void OnKeyboardInput(KeyEvent e)
    {
        if (!e.IsDown || !IsInteractable) return;
        double step = SmallStep * (e.Modifiers.HasFlag(KeyModifiers.Shift) ? 10 : 1);
        switch (e.Key)
        {
            case Key.Left: case Key.Down: Value = Value - step; break;
            case Key.Right: case Key.Up: Value = Value + step; break;
            case Key.Home: Value = 0; break;
            case Key.End: Value = Maximum; break;
            default: return;
        }
        e.Handled = true;
    }
    internal override AccessibilityRole DefaultAccessibilityRole => AccessibilityRole.Slider;
    internal override string? DefaultAccessibilityValue => Maximum == 1 ? Value.ToString("P0", CultureInfo.CurrentCulture) : Math.Round(Value).ToString(CultureInfo.CurrentCulture);
    internal override AccessibilityActions DefaultAccessibilityActions => AccessibilityActions.SetValue;
    protected override bool OnAccessibilityAction(AccessibilityActionRequest request)
    {
        if (request.Action != AccessibilityAction.SetValue || request.Value is null) return false;
        string text = request.Value.Trim().TrimEnd('%', '°');
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out double v) && !double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return false;
        if (!double.IsFinite(v)) return false;
        if (Maximum == 1 && request.Value.Contains('%')) v /= 100;
        Value = v;
        return true;
    }
}
