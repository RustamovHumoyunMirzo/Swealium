# TextBox

[Widget hub](README.md) · [Inherited Widget API](widget.md) · [Text/IME guide](../text.md) · [Full text contracts](../api/text.md#textbox-widget)

`public class TextBox : Widget` edits plain text with shaped display, grapheme-safe deletion, selection, clipboard, undo/redo, scrolling, and IME preedit/candidates. It does not interpret HTML. Constructor sets IsFocusable/AcceptsTextInput=true, Padding=8, Radii=4, MinWidth=80.

| Public property | Default / contract |
| --- | --- |
| Text | Empty committed string; null rejected; normalize CRLF/CR to LF, remove NUL, replace newlines with spaces in single-line mode |
| Style | Default immutable TextStyle; validated; invalidates layout |
| Multiline | false; enables newlines and width wrapping; false normalizes existing line breaks |
| IsReadOnly | false; blocks editing/history/cut/paste, leaves selection/copy available; updates AcceptsTextInput and cancels composition |
| Placeholder | Empty nonnull string; shown while committed and preedit text are empty |
| PlaceholderColor | RGB(140,140,145), independently configurable; solid or gradient |
| Editor | Read-only reusable TextEditor controller owned by this widget |
| Background / BorderColor | White / RGB(130,130,140); BorderColor supplies the resting default Stroke |
| FocusStroke | 1-unit blue Solid; ordinary Stroke rendering, used only when Stroke has not been explicitly set |
| SelectionColor | RGBA(70,110,210,100) |
| InactiveSelectionColor | null = SelectionColor; selection highlight while unfocused. Transparent hides an unfocused selection |
| SelectedTextColor | null = style foreground; color of selected characters |
| CaretColor | null = style foreground |
| CaretWidth | 1; bar width or underline thickness; finite and positive |
| CaretStyle | `Bar`, `Block` (half-opacity box over the next character) or `Underline` |
| CaretBlinkInterval | 1 s; visible for the first 60% of each period. `TimeSpan.Zero` keeps the caret steady |
| IsCaretVisible | true; false hides the caret but keeps editing and selection |
| InputType | `TextString`; see [input types](#input-types-and-on-screen-keyboards) |
| Capitalization / AutoCorrect / ShowSuggestions | `Automatic` / null (automatic) / true; on-screen keyboard options |
| IsPasswordRevealed / PasswordChar | false / U+2022 (•); masking for password types |
| MaxLength | 0 (unlimited); most UTF-16 characters user input can produce |
| Culture | null = current culture; decimal separator and number parsing |
| NumericUpDown | Spin-button settings for number input types; see [number spinner](#number-spinner) |
| Value / ShowsSpinButtons / SpinButtonBounds | Numeric value (double?) and spinner state |
| Selection / CaretIndex / SelectedText | Read-only UTF-16 range, active end, and selected substring |
| CompositionText | Read-only uncommitted preedit; initially empty |
| Candidates / SelectedCandidate / CandidatesHorizontal | Read-only snapshot, -1 for no selection, false initial orientation |
| CanUndo / CanRedo | Read-only history availability |
| TextInputArea | Inherited virtual property returning the attached controller's local scrolled caret rectangle |

```csharp
var editor = new TextBox { Multiline = true, Height = 180, Text = "A draft\nمرحبا" };
editor.TextChanged += () => SaveDraft(editor.Text);
root.Children.Add(editor);
window.Content = root;
window.Input.Focus(editor);
```

## Editing methods and events

Select(start,length) validates a UTF-16 range, snaps endpoints to preceding grapheme boundaries, and cancels composition. SelectAll selects the document. ReplaceSelection(string) normalizes and inserts text as one undoable operation, unless read-only. Text assignment clears history when changed; Undo/Redo restore text and selection using up to 100 edit snapshots; consecutive typing (one step per word) and a run of Backspace or Delete are each one snapshot. Ctrl+Backspace and Ctrl+Delete remove the previous or next word (in a masked password field, everything before or after the caret). A vertical mouse wheel over a single-line field is left to the page; Shift+wheel scrolls the field sideways. Copy/Cut/Paste use the native Unicode clipboard on the running UI thread. CancelComposition clears transient state and requests native composition dismissal without committing.

TextChanged fires after committed text mutation, not preedit. SelectionChanged fires when caret/selection resets and can repeat unchanged endpoints. Submitted fires on Enter in single-line mode. Inherited pointer/key/text/composition/candidate/focus hooks remain overridable and corresponding public events still run afterward.

## Input behavior

- Primary pointer down places the caret; drag extends selection under InputManager capture.
- Left/Right move visually within shaped lines. Shift extends from the preserved anchor.
- Home/End use the logical text start/end of the current shaped visual line, excluding its newline. This follows text order for RTL too. Shift+Home/End extends from the original caret anchor, preserving wrapped-line affinity for subsequent movement. Ctrl/Cmd+Home/End targets the document; adding Shift selects to that boundary. Held left/right Shift and NumLock-off keypad navigation are supported through native decoding.
- Up/Down, PageUp/PageDown, Ctrl/Cmd+Left/Right word movement, and select-all are supported.
- Ctrl/Cmd+C/X/V/Z/Y provide clipboard/history; Shift+Ctrl/Cmd+Z redoes. AltGr combinations are not treated as command shortcuts.
- Backspace/Delete remove whole extended graphemes, including surrogate pairs, combining sequences, and joined emoji.
- Enter inserts LF in multiline mode; Tab remains focus traversal.

The control scrolls internally to reveal the caret and clips to ContentBounds. Shift+wheel scrolls horizontally; already-horizontal deltas stay horizontal. Single-line editors also map a vertical wheel into horizontal movement. Wheel movement bubbles to an enclosing ScrollContainer when the applicable internal range is exhausted. ScrollContainer focus traversal reveals offscreen editor bounds. Its internal scrolling currently has no public scrollbar style/offset API; ScrollContainer's customizable bars control the outer content viewport.

Default and focus borders are ordinary Swealium Stroke values. Assigning Stroke explicitly suppresses both state defaults, even if the assigned stroke is empty/transparent/Hidden. Customize FocusStroke for the default focused appearance, or call ResetStroke to restore defaults after an explicit assignment. No hidden Draw-time border remains.

Preedit is underlined with selected-segment background. A native commit replaces the selection captured when composition started as one undoable edit. Focus loss, empty updates, Escape/cancellation clear transient state. Candidate rendering overlays the window tree; the OS IME owns navigation/conversion/commit. Provider behavior still requires manual testing. See the [IME guide](../text.md#ime-preedit-and-candidates) for platform limits.

The editor is not virtualized and has no rich-document editing or syntax-highlighting API. Use finite Height for a bounded editor viewport; otherwise content participates in intrinsic sizing (minimum one line, or three lines in multiline mode).

Selection dragging belongs to one pointer until release/cancellation. Semantic value and selection actions are available through the [accessibility boundary](../accessibility.md); native screen-reader adapters are not bundled.

Double click selects a Unicode word, triple click a visual line, and four clicks all text. Word/line dragging expands by the selected unit. TextBox delegates to its Editor; custom widgets can attach the same TextEditor without inheriting TextBox. See [selection and composition](../text-selection.md).

## Caret and selection appearance

Every part of the caret and selection can be styled:

```csharp
var code = new TextBox
{
    CaretStyle = CaretStyle.Block,
    CaretColor = new(255, 196, 0),
    CaretBlinkInterval = TimeSpan.FromMilliseconds(1200),
    SelectionColor = new(255, 196, 0, 90),
    SelectedTextColor = Color.Black,
    InactiveSelectionColor = Color.Transparent,   // hide the selection when focus moves away
};
```

`Bar` is centered on the insertion point and `CaretWidth` wide. `Block` covers the next character at half the caret color's opacity, so the character stays readable; at the end of a line it is half an em wide. `Underline` draws a `CaretWidth`-thick line under the next character. Typing, clicking or moving the caret restarts the blink so the caret is visible while you work.

## Input types and on-screen keyboards

`InputType` says what the field holds. It picks the keyboard on Android and iOS, filters what the user can type or paste, and masks passwords:

| InputType | Accepts | Android keyboard | iOS keyboard |
| --- | --- | --- | --- |
| TextString | Anything | Text | Default |
| EmailString | No whitespace | E-mail | E-mail |
| PasswordString | Anything, masked | Password | Default, secure entry |
| Number | Digits | Number | Decimal pad |
| NumberSigned | Digits and a leading `-` | Signed number | Decimal pad |
| NumberDecimal | Digits, a leading `-`, one decimal separator | Signed decimal | Decimal pad |
| NumberPassword | Digits, masked | Numeric password | Number pad, secure entry |
| Phone | Digits, space and `+ - ( ) * # . , ;` | Phone pad | Default |
| Date / Time / DateTime | Anything | Date / time / date-time | Default |
| TextUri | No whitespace | URI | Default |

Filtering applies to typing, pasting, IME commits and `ReplaceSelection`; characters that do not fit are dropped, and an edit that would leave an impossible number (a second separator, a minus in the middle) is ignored. Assigning `Text` in code is never filtered. In a NumberDecimal field a typed `.` becomes the culture's separator, so both keyboards work. Non-text types are always single line.

Password types draw `PasswordChar` once per character (a combining sequence or emoji counts as one), disable Copy and Cut, ask the keyboard for no suggestions, and hide the value from accessibility snapshots (`AccessibilityState.Protected`). Set `IsPasswordRevealed` for a "show password" toggle.

The remaining keyboard options follow the platform conventions:

- `Capitalization`: `Automatic` capitalizes sentences in TextString fields and nothing elsewhere; `None`, `Sentences`, `Words` and `Characters` override it.
- `AutoCorrect`: null enables autocorrection for TextString only; true or false forces it.
- `ShowSuggestions`: false turns off Android's suggestion strip (always off for passwords).
- `MaxLength`: also passed to the platform keyboard where supported.

They are sent to the platform when the field gains focus and resent if you change them while it is focused. Hardware keyboards ignore them. iOS has no SDL keyboard for phone, date, time or URI input, so those fields use the default keyboard there; the decimal pad has no minus key, so negative numbers on iOS come from the spin buttons. See [mobile](../mobile.md).

## Number spinner

`Number`, `NumberSigned` and `NumberDecimal` fields get spin buttons at the right edge. Each press steps by `NumericUpDown.Increment` as one undoable edit and repeats while held. Up/Down step from the keyboard and PageUp/PageDown by `LargeIncrement`. `Value` reads and writes the number:

```csharp
var quantity = new TextBox { InputType = InputType.Number, Value = 1 };
quantity.NumericUpDown.Minimum = 1;
quantity.NumericUpDown.Maximum = 99;

var price = new TextBox { InputType = InputType.NumberDecimal, Culture = CultureInfo.InvariantCulture };
price.NumericUpDown.Increment = 0.25;
price.NumericUpDown.DecimalPlaces = 2;
price.NumericUpDown.Layout = SpinButtonLayout.SideBySide;   // − and + buttons, easier to hit on touch screens
price.NumericUpDown.ButtonBackground = new(235, 245, 238);

var pin = new TextBox { InputType = InputType.NumberPassword };   // password types never show a spinner
var year = new TextBox { InputType = InputType.Number };
year.NumericUpDown.IsEnabled = false;                            // filtering only, no buttons or arrow keys
```

| NumericUpDown property | Default / contract |
| --- | --- |
| IsEnabled | true; false removes the buttons and arrow-key stepping |
| Minimum / Maximum | −∞ / +∞; Number (unsigned) fields never go below 0; NaN or min > max rejected |
| Increment / LargeIncrement | 1 / 10; positive and finite |
| DecimalPlaces | null (as many as needed); 0–15 fixes NumberDecimal output |
| Wraps | false; with finite limits, stepping past one continues from the other |
| CoerceOnCommit | true; Enter and focus loss clamp the typed value and apply DecimalPlaces |
| RepeatDelay / RepeatInterval | 400 ms / 50 ms |
| Layout | `Stacked` (up over down) or `SideBySide` (− then +) |
| ButtonWidth | 22; width of the column, or of each side-by-side button |
| ButtonBackground / ButtonHoverBackground / ButtonPressedBackground | RGB(242,244,248) / RGB(226,231,240) / RGB(203,213,232) |
| GlyphColor / DisabledGlyphColor / GlyphThickness | RGB(60,66,78) / RGB(180,184,192) / 1.5 |
| SeparatorColor | RGB(205,209,217); Transparent hides the dividing lines |

Stepping starts from 0 (clamped into range) when the field is empty or not yet a number, rounds whole-number types, and avoids floating-point noise (0.2 + 0.1 shows 0.3). A button whose step is impossible — at a limit without wrapping, read-only or disabled — draws its glyph in DisabledGlyphColor and ignores presses. Typing is never blocked by the range; out-of-range values are clamped when committed. `Value` is null for an empty or incomplete number such as "-", and assigning it clamps, rounds and formats with ASCII digits, an ASCII minus, the culture's decimal separator and no grouping.

