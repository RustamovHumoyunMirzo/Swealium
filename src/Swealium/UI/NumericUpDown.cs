using Swealium.Graphics;
namespace Swealium.UI;

/// <summary>Arrangement of the spin buttons inside a numeric <see cref="TextBox"/>.</summary>
public enum SpinButtonLayout
{
    /// <summary>Up above down, at the right edge (desktop style).</summary>
    Stacked,
    /// <summary>Minus then plus, side by side at the right edge (touch friendly).</summary>
    SideBySide,
}

/// <summary>
/// Spin buttons and stepping rules of a <see cref="TextBox"/> whose <see cref="TextBox.InputType"/> is
/// Number, NumberSigned or NumberDecimal. Buttons step by <see cref="Increment"/>, repeat while held,
/// and the Up/Down and PageUp/PageDown keys step too. Set <see cref="IsEnabled"/> to false to remove all of it.
/// </summary>
public sealed class NumericUpDown
{
    private readonly TextBox owner;
    private bool enabled = true;
    private double minimum = double.NegativeInfinity, maximum = double.PositiveInfinity, increment = 1, largeIncrement = 10;
    private int? decimalPlaces;
    private float buttonWidth = 22;
    private SpinButtonLayout layout;
    private TimeSpan repeatDelay = TimeSpan.FromMilliseconds(400), repeatInterval = TimeSpan.FromMilliseconds(50);

    internal NumericUpDown(TextBox owner) => this.owner = owner;

    /// <summary>False hides the buttons and disables keyboard stepping. The field still filters to numbers. Default true.</summary>
    public bool IsEnabled { get => enabled; set { if (enabled == value) return; enabled = value; owner.InvalidateLayout(); } }
    /// <summary>Lowest value stepping or committing can produce. Number (unsigned) fields never go below 0. Default -∞.</summary>
    public double Minimum { get => minimum; set { if (double.IsNaN(value) || value > maximum) throw new ArgumentOutOfRangeException(nameof(value)); minimum = value; } }
    /// <summary>Highest value stepping or committing can produce. Default +∞.</summary>
    public double Maximum { get => maximum; set { if (double.IsNaN(value) || value < minimum) throw new ArgumentOutOfRangeException(nameof(value)); maximum = value; } }
    /// <summary>Step for the buttons and the Up/Down keys. Positive and finite. Default 1.</summary>
    public double Increment { get => increment; set { ValidateStep(value); increment = value; } }
    /// <summary>Step for PageUp/PageDown. Positive and finite. Default 10.</summary>
    public double LargeIncrement { get => largeIncrement; set { ValidateStep(value); largeIncrement = value; } }
    /// <summary>Fixed decimals for NumberDecimal fields (0–15). Null writes as many as the value needs. Default null.</summary>
    public int? DecimalPlaces { get => decimalPlaces; set { if (value is < 0 or > 15) throw new ArgumentOutOfRangeException(nameof(value)); decimalPlaces = value; } }
    /// <summary>When both limits are finite, stepping past one continues from the other. Default false.</summary>
    public bool Wraps { get; set; }
    /// <summary>On Enter or focus loss, clamp the typed value into range and apply <see cref="DecimalPlaces"/>. Default true.</summary>
    public bool CoerceOnCommit { get; set; } = true;
    /// <summary>Hold time before a pressed button starts repeating. Default 400 ms.</summary>
    public TimeSpan RepeatDelay { get => repeatDelay; set { if (value < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(value)); repeatDelay = value; } }
    /// <summary>Time between repeated steps while a button is held. Positive. Default 50 ms.</summary>
    public TimeSpan RepeatInterval { get => repeatInterval; set { if (value <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(value)); repeatInterval = value; } }

    public SpinButtonLayout Layout { get => layout; set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); layout = value; owner.InvalidateLayout(); } }
    /// <summary>Width of the stacked button column, or of each side-by-side button. Default 22.</summary>
    public float ButtonWidth { get => buttonWidth; set { CheckBox.ValidatePositive(value); buttonWidth = value; owner.InvalidateLayout(); } }
    public Color ButtonBackground { get; set; } = new(242, 244, 248);
    public Color ButtonHoverBackground { get; set; } = new(226, 231, 240);
    public Color ButtonPressedBackground { get; set; } = new(203, 213, 232);
    public Color GlyphColor { get; set; } = new(60, 66, 78);
    /// <summary>Glyph color when a step is impossible (at a limit, read-only or disabled).</summary>
    public Color DisabledGlyphColor { get; set; } = new(180, 184, 192);
    /// <summary>Line between the buttons and the text area. Transparent hides it.</summary>
    public Color SeparatorColor { get; set; } = new(205, 209, 217);
    /// <summary>Glyph stroke thickness. Default 1.5.</summary>
    public float GlyphThickness { get; set; } = 1.5f;

    /// <summary>Total width the buttons take from the field.</summary>
    public float TotalWidth => layout == SpinButtonLayout.Stacked ? buttonWidth : buttonWidth * 2;

    private static void ValidateStep(double value)
    {
        if (!double.IsFinite(value) || value <= 0) throw new ArgumentOutOfRangeException(nameof(value));
    }
}
