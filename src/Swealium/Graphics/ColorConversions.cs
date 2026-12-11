using System.Globalization;
namespace Swealium.Graphics;

/// <summary>
/// A color in the HSV (hue, saturation, value) model with alpha, used by <see cref="UI.ColorPicker"/>.
/// Hue is in degrees [0, 360); saturation, value and alpha are in [0, 1]. Unlike <see cref="Color"/>, it keeps the
/// hue of grays and black, so a picker does not lose the hue while saturation or value is zero.
/// </summary>
public readonly record struct HsvColor
{
    public HsvColor(float hue, float saturation, float value, float alpha = 1)
    {
        if (!float.IsFinite(hue) || !float.IsFinite(saturation) || !float.IsFinite(value) || !float.IsFinite(alpha)) throw new ArgumentOutOfRangeException(nameof(hue));
        Hue = ((hue % 360) + 360) % 360;
        Saturation = Math.Clamp(saturation, 0, 1);
        Value = Math.Clamp(value, 0, 1);
        Alpha = Math.Clamp(alpha, 0, 1);
    }
    public float Hue { get; }
    public float Saturation { get; }
    public float Value { get; }
    public float Alpha { get; }

    public HsvColor WithHue(float hue) => new(hue, Saturation, Value, Alpha);
    public HsvColor WithSaturation(float saturation) => new(Hue, saturation, Value, Alpha);
    public HsvColor WithValue(float value) => new(Hue, Saturation, value, Alpha);
    public HsvColor WithAlpha(float alpha) => new(Hue, Saturation, Value, alpha);

    /// <summary>Converts to an 8-bit <see cref="Color"/>, rounding each channel.</summary>
    public Color ToColor()
    {
        float h = Hue / 60f, c = Value * Saturation, x = c * (1 - Math.Abs(h % 2 - 1)), m = Value - c;
        (float r, float g, float b) = (int)h switch { 0 => (c, x, 0f), 1 => (x, c, 0f), 2 => (0f, c, x), 3 => (0f, x, c), 4 => (x, 0f, c), _ => (c, 0f, x) };
        return new(Byte(r + m), Byte(g + m), Byte(b + m), Byte(Alpha));
    }
    /// <summary>Converts an 8-bit color. Grays get hue 0; use <see cref="Color.ToHsv(float)"/> to keep a hue.</summary>
    public static HsvColor FromColor(Color color) => color.ToHsv();
    public static implicit operator Color(HsvColor hsv) => hsv.ToColor();
    internal static byte Byte(float unit) => (byte)Math.Clamp(MathF.Round(unit * 255), 0, 255);
}

public readonly partial record struct Color
{
    /// <summary>Creates a color from hue in degrees, saturation and value in [0, 1], and an 8-bit alpha.</summary>
    public static Color FromHsv(float hue, float saturation, float value, byte alpha = 255) => new HsvColor(hue, saturation, value, alpha / 255f).ToColor();

    /// <summary>
    /// Converts to HSV. <paramref name="fallbackHue"/> is used when the hue is undefined (grays, black and white),
    /// so pickers can keep the hue the user chose.
    /// </summary>
    public HsvColor ToHsv(float fallbackHue = 0)
    {
        float r = R / 255f, g = G / 255f, b = B / 255f;
        float max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), delta = max - min;
        float hue = fallbackHue;
        if (delta > 0)
        {
            if (max == r) hue = 60 * (((g - b) / delta) % 6);
            else if (max == g) hue = 60 * ((b - r) / delta + 2);
            else hue = 60 * ((r - g) / delta + 4);
        }
        float saturation = max == 0 ? 0 : delta / max;
        return new(hue, saturation, max, A / 255f);
    }

    /// <summary>Formats as #RRGGBB, or #RRGGBBAA when <paramref name="includeAlpha"/> is true (CSS order).</summary>
    public string ToHex(bool includeAlpha = false) =>
        includeAlpha ? string.Create(CultureInfo.InvariantCulture, $"#{R:X2}{G:X2}{B:X2}{A:X2}") : string.Create(CultureInfo.InvariantCulture, $"#{R:X2}{G:X2}{B:X2}");

    /// <summary>
    /// Parses CSS-style hex colors: #RGB, #RGBA, #RRGGBB or #RRGGBBAA, with or without the leading #, ignoring
    /// surrounding whitespace and case.
    /// </summary>
    public static bool TryParseHex(string? text, out Color color)
    {
        color = default;
        if (text is null) return false;
        ReadOnlySpan<char> s = text.AsSpan().Trim();
        if (s.StartsWith("#")) s = s[1..];
        foreach (char ch in s) if (!char.IsAsciiHexDigit(ch)) return false;
        static byte Nibble(char c) => (byte)(char.IsAsciiDigit(c) ? c - '0' : (char.ToUpperInvariant(c) - 'A' + 10));
        static byte Short(char c) => (byte)(Nibble(c) * 17);
        static byte Pair(ReadOnlySpan<char> p) => (byte)(Nibble(p[0]) * 16 + Nibble(p[1]));
        switch (s.Length)
        {
            case 3: color = new(Short(s[0]), Short(s[1]), Short(s[2])); return true;
            case 4: color = new(Short(s[0]), Short(s[1]), Short(s[2]), Short(s[3])); return true;
            case 6: color = new(Pair(s[..2]), Pair(s[2..4]), Pair(s[4..6])); return true;
            case 8: color = new(Pair(s[..2]), Pair(s[2..4]), Pair(s[4..6]), Pair(s[6..8])); return true;
            default: return false;
        }
    }
    /// <summary>Parses a hex color like <see cref="TryParseHex"/>, throwing FormatException when invalid.</summary>
    public static Color ParseHex(string text) => TryParseHex(text ?? throw new ArgumentNullException(nameof(text)), out var color) ? color : throw new FormatException($"'{text}' is not a hex color.");
}
