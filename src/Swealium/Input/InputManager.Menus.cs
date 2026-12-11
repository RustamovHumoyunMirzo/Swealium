using Swealium.Graphics;
using Swealium.UI;
namespace Swealium.Input;

/// <summary>A widget that reacts to window-wide keys: Alt+letter access keys, an Alt tap or F10, and shortcuts.</summary>
internal interface IAccessKeyScope
{
    /// <summary>Alt+letter (or Alt+digit). Return true when it opened or invoked something.</summary>
    bool ProcessAccessKey(KeyEvent e);
    /// <summary>A lone Alt tap or F10. Return true when the scope took keyboard focus.</summary>
    bool ProcessMenuKey();
    /// <summary>A key gesture such as Ctrl+S, offered when nothing else handled the key.</summary>
    bool ProcessShortcut(KeyEvent e);
}

public sealed partial class InputManager
{
    private bool altTapPending;
    private int accessKeyRequests;

    /// <summary>
    /// True while Alt is held or a menu is being driven from the keyboard. Widgets whose access-key cues are set to show
    /// "when Alt is pressed" underline their access keys while this is true.
    /// </summary>
    public bool AreAccessKeyCuesShown => accessKeyRequests > 0 || heldModifiers.Contains(Key.LeftAlt) || heldModifiers.Contains(Key.RightAlt);
    internal void RequestAccessKeyCues(bool show) => accessKeyRequests = Math.Max(0, accessKeyRequests + (show ? 1 : -1));

    private void TrackAltTap(KeyEvent e)
    {
        bool alt = e.Key is Key.LeftAlt or Key.RightAlt;
        if (e.IsDown && alt && !e.IsRepeat) altTapPending = (e.Modifiers & (KeyModifiers.Control | KeyModifiers.Shift | KeyModifiers.Super)) == 0;
        else if (e.IsDown && !alt) altTapPending = false;
    }
    /// <summary>Window-wide menu keys, after the focused widget had its chance.</summary>
    private void ProcessMenuKeys(KeyEvent e)
    {
        if (e.Handled || root is null) return;
        bool alt = e.Key is Key.LeftAlt or Key.RightAlt;
        if (!e.IsDown && alt && altTapPending)
        {
            altTapPending = false;
            foreach (var scope in Scopes()) if (scope.ProcessMenuKey()) { e.Handled = true; return; }
            return;
        }
        if (!e.IsDown) return;
        if (e.Key == Key.F10 && (e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift | KeyModifiers.Super)) == 0)
        {
            foreach (var scope in Scopes()) if (scope.ProcessMenuKey()) { e.Handled = true; return; }
        }
        if (e.Modifiers.HasFlag(KeyModifiers.Alt) && (e.Modifiers & (KeyModifiers.Control | KeyModifiers.Super)) == 0 && AccessText.CharOf(e.Key) is not null)
        {
            altTapPending = false;
            foreach (var scope in Scopes()) if (scope.ProcessAccessKey(e)) { e.Handled = true; return; }
        }
        if (Modifier(e.Key) == KeyModifiers.None)
            foreach (var scope in Scopes()) if (scope.ProcessShortcut(e)) { e.Handled = true; return; }
        // Shift+F10 or the Menu key opens the focused widget's context menu.
        if (e.Key == Key.ContextMenu || (e.Key == Key.F10 && e.Modifiers.HasFlag(KeyModifiers.Shift)))
        {
            for (Widget? node = FocusedWidget; node is not null; node = node.Parent)
                if (node.ContextFlyout is { } flyout && node.IsInteractable) { e.Handled = flyout.ShowAt(node, new Point(Math.Min(12, node.ActualWidth), Math.Min(node.ActualHeight, 24)), true); return; }
        }
    }
    private List<IAccessKeyScope> Scopes()
    {
        List<IAccessKeyScope> result = [];
        if (TopModal is { Content: { } modal }) Collect(modal);
        else if (root is not null) Collect(root);
        return result;
        void Collect(Widget widget)
        {
            if (!widget.IsVisible || !widget.IsInteractable) return;
            if (widget is IAccessKeyScope scope) result.Add(scope);
            if (widget is Container container) foreach (var child in container.Children) Collect(child);
        }
    }
    /// <summary>A secondary-button release opens the nearest context menu.</summary>
    private bool OpenContextMenu(Widget? hit, Point window)
    {
        for (Widget? node = hit; node is not null; node = node.Parent)
            if (node.ContextFlyout is { } flyout && node.IsInteractable)
            {
                if (!System.Numerics.Matrix3x2.Invert(node.WorldTransform, out var inverse)) return false;
                var local = System.Numerics.Vector2.Transform(new(window.X, window.Y), inverse);
                if (node.IsFocusable) Focus(node);
                return flyout.ShowAt(node, new Point(local.X, local.Y));
            }
        return false;
    }
}
