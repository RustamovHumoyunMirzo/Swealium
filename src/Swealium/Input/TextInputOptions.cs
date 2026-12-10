using System.Globalization;
namespace Swealium.Input;

/// <summary>
/// What a text field holds. It picks the on-screen keyboard layout on Android and iOS, masks passwords,
/// filters typed and pasted characters, and enables the number spinner for numeric types.
/// </summary>
public enum InputType
{
    /// <summary>Free text. Default keyboard; no filtering.</summary>
    TextString,
    /// <summary>An e-mail address. E-mail keyboard (with @ and .); whitespace is rejected.</summary>
    EmailString,
    /// <summary>A password. Characters are masked, copy and cut are disabled, and the keyboard turns off suggestions.</summary>
    PasswordString,
    /// <summary>A non-negative whole number. Digit keypad; only digits are accepted.</summary>
    Number,
    /// <summary>A whole number that may be negative. Digits and a leading minus sign.</summary>
    NumberSigned,
    /// <summary>A decimal number that may be negative. Digits, a leading minus sign and one decimal separator.</summary>
    NumberDecimal,
    /// <summary>A numeric PIN. Digit keypad, masked like a password; only digits are accepted.</summary>
    NumberPassword,
    /// <summary>A phone number. Phone keypad; digits, spaces and + - ( ) * # . , ; are accepted.</summary>
    Phone,
    /// <summary>A date. Date keyboard on Android; no filtering.</summary>
    Date,
    /// <summary>A time of day. Time keyboard on Android; no filtering.</summary>
    Time,
    /// <summary>A date and time. Date-time keyboard on Android; no filtering.</summary>
    DateTime,
    /// <summary>A URI or web address. URL keyboard on Android; whitespace is rejected.</summary>
    TextUri,
}

/// <summary>Automatic capitalization requested from the on-screen keyboard.</summary>
public enum TextCapitalization
{
    /// <summary>Sentences for text, none for e-mail, passwords, URIs and numbers.</summary>
    Automatic,
    None,
    Sentences,
    Words,
    /// <summary>Every letter (caps lock).</summary>
    Characters,
}

/// <summary>Shape of the text caret.</summary>
public enum CaretStyle
{
    /// <summary>A vertical bar <see cref="TextEditor.CaretWidth"/> units wide.</summary>
    Bar,
    /// <summary>A block covering the next character (or a character-wide block at the end of a line).</summary>
    Block,
    /// <summary>A horizontal line under the next character.</summary>
    Underline,
}

/// <summary>Per-type input rules and the native keyboard request derived from them.</summary>
internal static class TextInputRules
{
    internal static bool IsNumeric(InputType type) => type is InputType.Number or InputType.NumberSigned or InputType.NumberDecimal;
    internal static bool IsPassword(InputType type) => type is InputType.PasswordString or InputType.NumberPassword;
    internal static bool IsSingleLine(InputType type) => type != InputType.TextString;

    /// <summary>Removes characters that can never appear in <paramref name="type"/>.</summary>
    internal static string FilterCharacters(InputType type, string value, string decimalSeparator)
    {
        static bool Digit(char c) => c is >= '0' and <= '9';
        Func<char, bool>? allowed = type switch
        {
            InputType.Number or InputType.NumberPassword => Digit,
            InputType.NumberSigned => c => Digit(c) || c == '-',
            InputType.NumberDecimal => c => Digit(c) || c == '-' || c == '.' || decimalSeparator.Contains(c),
            InputType.Phone => c => Digit(c) || " +-()*#.,;".Contains(c),
            InputType.EmailString or InputType.TextUri => c => !char.IsWhiteSpace(c),
            _ => null,
        };
        if (IsSingleLine(type)) value = value.Replace('\n', ' ');
        if (allowed is null) return value;
        var builder = new System.Text.StringBuilder(value.Length);
        foreach (char c in value)
        {
            // A typed "." in a decimal field becomes the culture's separator, so both keyboards work.
            if (type == InputType.NumberDecimal && c == '.' && decimalSeparator != ".") { builder.Append(decimalSeparator); continue; }
            if (allowed(c)) builder.Append(c);
        }
        return builder.ToString();
    }

    /// <summary>Whether a complete or partially typed <paramref name="text"/> is acceptable for <paramref name="type"/>.</summary>
    internal static bool IsValidPartial(InputType type, string text, string decimalSeparator)
    {
        switch (type)
        {
            case InputType.Number:
            case InputType.NumberPassword:
                return text.All(char.IsAsciiDigit);
            case InputType.NumberSigned:
                return text.Length == 0 || ((text[0] == '-' ? text[1..] : text).All(char.IsAsciiDigit));
            case InputType.NumberDecimal:
            {
                string body = text.StartsWith('-') ? text[1..] : text;
                int separator = body.IndexOf(decimalSeparator, StringComparison.Ordinal);
                if (separator < 0) return body.All(char.IsAsciiDigit);
                return body[..separator].All(char.IsAsciiDigit) && body[(separator + decimalSeparator.Length)..].All(char.IsAsciiDigit);
            }
            default:
                return true;
        }
    }

    internal static TextCapitalization EffectiveCapitalization(InputType type, TextCapitalization requested) =>
        requested != TextCapitalization.Automatic ? requested : type == InputType.TextString ? TextCapitalization.Sentences : TextCapitalization.None;

    internal static bool EffectiveAutoCorrect(InputType type, bool? requested) => requested ?? type == InputType.TextString;

    /// <summary>SDL_TextInputType value. iOS maps it to UIKeyboardType; other platforms use it as a hint.</summary>
    internal static int SdlType(InputType type, bool revealed) => type switch
    {
        InputType.EmailString => 2,
        InputType.PasswordString => revealed ? 5 : 4,
        InputType.NumberPassword => revealed ? 8 : 7,
        // SDL's NUMBER is the iOS decimal pad. Phone, date, time and URI need punctuation it lacks, so they use text there.
        InputType.Number or InputType.NumberSigned or InputType.NumberDecimal => 6,
        _ => 0,
    };

    /// <summary>Android InputType bits (android.text.InputType), which give the exact keyboard SDL cannot name.</summary>
    internal static int AndroidInputType(InputType type, bool revealed, bool multiline, TextCapitalization capitalization, bool autoCorrect, bool suggestions)
    {
        const int Text = 0x1, NumberClass = 0x2, PhoneClass = 0x3, DateTimeClass = 0x4;
        int value = type switch
        {
            InputType.EmailString => Text | 0x20,
            InputType.PasswordString => Text | (revealed ? 0x90 : 0x80),
            InputType.TextUri => Text | 0x10,
            InputType.Number => NumberClass,
            InputType.NumberSigned => NumberClass | 0x1000,
            InputType.NumberDecimal => NumberClass | 0x1000 | 0x2000,
            InputType.NumberPassword => NumberClass | (revealed ? 0 : 0x10),
            InputType.Phone => PhoneClass,
            InputType.Date => DateTimeClass | 0x10,
            InputType.Time => DateTimeClass | 0x20,
            InputType.DateTime => DateTimeClass,
            _ => Text,
        };
        if ((value & 0xF) != Text) return value;
        value |= capitalization switch { TextCapitalization.Characters => 0x1000, TextCapitalization.Words => 0x2000, TextCapitalization.Sentences => 0x4000, _ => 0 };
        if (autoCorrect) value |= 0x8000;
        if (multiline) value |= 0x20000;
        if (!suggestions || IsPassword(type)) value |= 0x80000;
        return value;
    }

    internal static string DecimalSeparator(CultureInfo culture) => culture.NumberFormat.NumberDecimalSeparator;
}

/// <summary>Snapshot of the native text-input request; the window restarts native input when it changes.</summary>
internal readonly record struct NativeTextInputRequest(int Type, int Capitalization, bool AutoCorrect, bool Multiline, int AndroidInputType, int MaxLength, string Placeholder);
