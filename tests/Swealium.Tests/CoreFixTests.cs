using Swealium.Graphics;
using Swealium.Input;
using Swealium.UI;
namespace Swealium.Tests;

internal static class CoreFixTests
{
    private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    private static (InputManager Input, Container Root) Host(Widget content, float width, float height)
    {
        var root = new Container { Layout = LayoutMode.Absolute };
        root.Children.Add(content);
        LayoutEngine.Layout(root, new(width, height));
        return (new InputManager { Root = root }, root);
    }
    private static void Press(InputManager input, Key key, KeyModifiers modifiers = KeyModifiers.None)
    { input.ProcessKey(new(key, true, modifiers)); input.ProcessKey(new(key, false, modifiers)); }

    internal static void TextEditing()
    {
        // Ctrl+Backspace and Ctrl+Delete remove a word.
        var box = new TextBox { Width = 300, Text = "hello brave world" };
        var (input, _) = Host(box, 400, 60);
        input.Focus(box);
        box.Select(box.Text.Length, 0);
        Press(input, Key.Backspace, KeyModifiers.Control);
        Check(box.Text == "hello brave ", $"Ctrl+Backspace deletes the previous word ({box.Text})");
        box.Select(0, 0);
        Press(input, Key.Delete, KeyModifiers.Control);
        Check(box.Text == "brave ", $"Ctrl+Delete deletes the next word and its space ({box.Text})");

        // In a password field they clear to the edge, revealing nothing about word boundaries.
        var password = new TextBox { Width = 300, InputType = InputType.PasswordString, Text = "two words" };
        var (pinput, _) = Host(password, 400, 60);
        pinput.Focus(password);
        password.Select(4, 0);
        Press(pinput, Key.Backspace, KeyModifiers.Control);
        Check(password.Text == "words", $"Masked Ctrl+Backspace clears to the start ({password.Text})");

        // Typing is grouped into one undo step per word; a Backspace run is one step.
        var typed = new TextBox { Width = 300 };
        var (tinput, _) = Host(typed, 400, 60);
        tinput.Focus(typed);
        foreach (var c in "abc def") tinput.ProcessText(new(c.ToString()));
        Check(typed.Text == "abc def", "Typed");
        typed.Undo();
        Check(typed.Text == "abc", $"Undo removes the last word ({typed.Text})");
        typed.Undo();
        Check(typed.Text == "", $"Undo removes the first word ({typed.Text})");
        typed.Redo(); typed.Redo();
        Check(typed.Text == "abc def", "Redo");
        Press(tinput, Key.Backspace); Press(tinput, Key.Backspace); Press(tinput, Key.Backspace);
        Check(typed.Text == "abc ", "Backspaced");
        typed.Undo();
        Check(typed.Text == "abc def", $"A Backspace run is one undo step ({typed.Text})");
        Press(tinput, Key.Left);
        tinput.ProcessText(new("X"));
        Press(tinput, Key.End);
        tinput.ProcessText(new("Y"));
        typed.Undo();
        Check(typed.Text == "abc deXf", $"Moving the caret starts a new step ({typed.Text})");
    }

    internal static void WheelOverSingleLineField()
    {
        // A vertical wheel over an overflowing single-line field scrolls the page, not the field.
        var scroll = new ScrollContainer { Width = 300, Height = 150 };
        var page = new Container { Gap = 10 };
        var field = new TextBox { Width = 120, Text = new string('w', 200) };
        page.Children.Add(field);
        page.Children.Add(new Container { Height = 1000 });
        scroll.Children.Add(page);
        var (input, _) = Host(scroll, 300, 150);
        Rect b = field.TransformedBounds;
        input.ProcessPointer(new(PointerEventKind.Wheel, new(b.X + 20, b.Y + b.Height / 2), wheelDelta: new(0, -1)));
        Check(scroll.VerticalOffset > 0, $"The page scrolled ({scroll.VerticalOffset})");
    }

    internal static void WindowRequests()
    {
        // Maximize, minimize, restore, raise, flash and move are requests the window manager may refuse; the dummy
        // driver refuses them all, and none may throw.
        SwealiumApplication.Run(configure: window =>
        {
            window.Maximize(); window.Minimize(); window.Restore(); window.Center();
            window.Position = new(20, 20);
            window.RequestAttention();
            window.RequestClose();
        });
    }
}
