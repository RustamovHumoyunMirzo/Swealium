using System.Globalization;
using System.Diagnostics;
using Swealium.Graphics;
using Swealium.UI;
namespace Swealium.Input;

/// <summary>A plain-text editor with shaped display, grapheme editing, selection, undo and native IME composition.</summary>
public sealed class TextEditor
{
    private string text = "", composition = "";
    private string placeholder = "";
    private TextStyle style = new();
    private bool multiline, dragging, readOnly;
    private PointerId? selectionPointer;
    private PointerId lastClickPointer;
    private Point lastClickPoint;
    private long lastClickTime;
    private int clickSequence,dragUnit=1;
    private TextSelection dragRange;
    private void ResetClickSequence(){clickSequence=0;lastClickTime=0;}
    private int ClickCount(PointerEvent e)
    {
        long now=Stopwatch.GetTimestamp();
        bool near=lastClickPointer==e.PointerId&&Math.Abs(e.WindowPosition.X-lastClickPoint.X)<=5&&Math.Abs(e.WindowPosition.Y-lastClickPoint.Y)<=5;
        clickSequence=e.ClickCount>0?Math.Min(4,e.ClickCount):near&&lastClickTime!=0&&Stopwatch.GetElapsedTime(lastClickTime,now).TotalMilliseconds<=500?Math.Min(4,clickSequence+1):1;
        lastClickPointer=e.PointerId;lastClickPoint=e.WindowPosition;lastClickTime=now;
        return clickSequence;
    }
    private int anchor, caret, compositionStart, compositionLength, preeditStart, preeditLength;
    private float scrollX, scrollY;
    private bool alternate;
    private bool ensureCaret = true;
    private Size lastViewport;
    private long blink = Stopwatch.GetTimestamp();
    private readonly List<State> undo = [], redo = [];
    private IReadOnlyList<string> candidates = Array.Empty<string>();
    private sealed record State(string Text, int Anchor, int Caret);
    // Consecutive typing, or a run of Backspace or Delete, is one undo step.
    private enum EditKind { None, Typing, Backspace, Delete }
    private EditKind lastEdit;
    private int lastEditCaret;
    private bool lastTypedSpace;
    private long lastEditTime;
    private void EndEditGroup() => lastEdit = EditKind.None;
    private readonly Widget owner;
    private bool enabled=true;
    internal bool PreserveText {get;set;}
    internal bool LockReadOnly {get;set;}
    private Rect? viewport;
    public TextEditor(Widget owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        if(owner.TextEditor is not null)throw new InvalidOperationException("The widget already has a text editor.");
        this.owner=owner;owner.TextEditor=this;owner.IsFocusable=true;owner.AcceptsTextInput=true;owner.Cursor=Cursor.Text;
    }
    public Widget Owner=>owner;
    public bool IsEnabled {get=>enabled;set{enabled=value;owner.AcceptsTextInput=value&&!IsReadOnly;if(!value){dragging=false;selectionPointer=null;CancelComposition();ResetClickSequence();}}}
    public Rect? Viewport {get=>viewport;set{if(value is {} bounds)ImageLayout.ValidateRect(bounds);viewport=value;ensureCaret=true;}}
    /// <summary>Optional fresh caller-created layout for read-only formatted text. PlainText must equal Text.</summary>
    public Func<float,TextLayout>? LayoutFactory {get;set;}
    private TextVerticalAlignment verticalAlignment;
    public TextVerticalAlignment VerticalAlignment {get=>verticalAlignment;set{if(!Enum.IsDefined(value))throw new ArgumentOutOfRangeException(nameof(value));verticalAlignment=value;ensureCaret=true;}}
    internal SharedTextSelection? SharedSelection
    {
        get{Widget root=owner;while(root.Parent is not null)root=root.Parent;return root.RootOwner?.TextSelection;}
    }
    internal void SetSharedRange(int start,int end){anchor=Snap(start);caret=Snap(end);alternate=false;ResetCaret(false);}
    private Rect ContentBounds=>Viewport??owner.ContentBounds;
    private bool IsFocused=>owner.IsFocused;
    private bool AcceptsTextInput {set=>owner.AcceptsTextInput=value&&IsEnabled;}
    private void InvalidateLayout()=>owner.InvalidateLayout();
    public string Text
    {
        get => text;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (text == value) return;
            text = Normalize(value); CancelComposition(); undo.Clear(); redo.Clear();
            anchor = caret = Snap(Math.Min(caret, text.Length)); Changed();
        }
    }
    public TextStyle Style { get => style; set { ArgumentNullException.ThrowIfNull(value); value.Validate(); style = value; InvalidateLayout(); } }
    public bool Multiline
    {
        get => multiline;
        set { if (multiline == value) return; multiline = value; Text = Normalize(text); InvalidateLayout(); }
    }
    public bool IsReadOnly { get => readOnly; set { if(LockReadOnly&&!value)throw new InvalidOperationException("This text widget is read-only.");readOnly = value; AcceptsTextInput = !value; if (value) CancelComposition(); } }
    public string Placeholder { get => placeholder; set { ArgumentNullException.ThrowIfNull(value); placeholder = value; } }
    public Color CandidateBackground { get; set; } = Color.White;
    public Color CandidateBorderColor { get; set; } = new(130,130,140);
    public Color PlaceholderColor {get;set;}=new(140,140,145);
    public Color SelectionColor { get; set; } = new(70,110,210,100);
    /// <summary>Selection highlight while the editor is not focused. Null uses <see cref="SelectionColor"/>; Transparent hides it.</summary>
    public Color? InactiveSelectionColor { get; set; }
    /// <summary>Foreground of selected characters. Null keeps the style's foreground.</summary>
    public Color? SelectedTextColor { get; set; }

    private Color? caretColor;
    private float caretWidth = 1;
    private CaretStyle caretStyle;
    private TimeSpan caretBlinkInterval = TimeSpan.FromSeconds(1);
    /// <summary>Caret color. Null uses the style's foreground.</summary>
    public Color? CaretColor { get => caretColor; set => caretColor = value; }
    /// <summary>Bar width, or underline thickness, in logical units. Must be positive and finite. Default 1.</summary>
    public float CaretWidth { get => caretWidth; set { if (!float.IsFinite(value) || value <= 0) throw new ArgumentOutOfRangeException(nameof(value)); caretWidth = value; } }
    public CaretStyle CaretStyle { get => caretStyle; set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); caretStyle = value; } }
    /// <summary>Full blink period; the caret is visible for the first 60% of it. Zero keeps the caret steady. Default 1 second.</summary>
    public TimeSpan CaretBlinkInterval { get => caretBlinkInterval; set { if (value < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(value)); caretBlinkInterval = value; } }
    /// <summary>False hides the caret while keeping editing and selection. Default true.</summary>
    public bool IsCaretVisible { get; set; } = true;

    private InputType inputType;
    private TextCapitalization capitalization;
    private char passwordChar = '\u2022';
    private int maxLength;
    /// <summary>Kind of content. Picks the on-screen keyboard, masks passwords and filters typed or pasted characters.
    /// Assigning <see cref="Text"/> in code is never filtered.</summary>
    public InputType InputType { get => inputType; set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); if (inputType == value) return; inputType = value; CancelComposition(); InvalidateLayout(); } }
    /// <summary>Automatic capitalization requested from on-screen keyboards. Ignored by hardware keyboards.</summary>
    public TextCapitalization Capitalization { get => capitalization; set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); capitalization = value; } }
    /// <summary>Keyboard autocorrection. Null enables it for <see cref="InputType.TextString"/> only.</summary>
    public bool? AutoCorrect { get; set; }
    /// <summary>Keyboard word suggestions on Android. Always off for passwords. Default true.</summary>
    public bool ShowSuggestions { get; set; } = true;
    /// <summary>For password types, shows the characters instead of masking them. Copy and cut stay disabled.</summary>
    public bool IsPasswordRevealed { get => revealed; set { if (revealed == value) return; revealed = value; InvalidateLayout(); } }
    private bool revealed;
    /// <summary>Character drawn for each masked character. Default U+2022 (•).</summary>
    public char PasswordChar { get => passwordChar; set { if (char.IsControl(value) || char.IsSurrogate(value)) throw new ArgumentOutOfRangeException(nameof(value)); passwordChar = value; InvalidateLayout(); } }
    /// <summary>Most UTF-16 characters user input may produce; 0 means unlimited. Assigning Text in code is not limited.</summary>
    public int MaxLength { get => maxLength; set { ArgumentOutOfRangeException.ThrowIfNegative(value); maxLength = value; } }
    /// <summary>Culture for the decimal separator and number parsing. Null uses the current culture.</summary>
    public CultureInfo? Culture { get; set; }
    internal CultureInfo EffectiveCulture => Culture ?? CultureInfo.CurrentCulture;
    /// <summary>True when the content is displayed masked.</summary>
    public bool IsMasked => TextInputRules.IsPassword(inputType) && !revealed && LayoutFactory is null;

    internal NativeTextInputRequest NativeRequest
    {
        get
        {
            var caps = TextInputRules.EffectiveCapitalization(inputType, capitalization);
            bool correct = TextInputRules.EffectiveAutoCorrect(inputType, AutoCorrect);
            bool lines = Multiline && inputType == InputType.TextString;
            int sdlCaps = caps switch { TextCapitalization.Sentences => 1, TextCapitalization.Words => 2, TextCapitalization.Characters => 3, _ => 0 };
            return new(TextInputRules.SdlType(inputType, revealed), sdlCaps, correct, lines,
                TextInputRules.AndroidInputType(inputType, revealed, lines, caps, correct, ShowSuggestions), maxLength, placeholder);
        }
    }

    /// <summary>Applies the input type and length rules to text about to replace [start, start+length). Null rejects the edit.</summary>
    private string? Accept(int start, int length, string value)
    {
        string separator = TextInputRules.DecimalSeparator(EffectiveCulture);
        value = TextInputRules.FilterCharacters(inputType, value, separator);
        if (maxLength > 0)
        {
            int room = Math.Max(0, maxLength - (text.Length - length));
            if (value.Length > room)
            {
                int cut = room;
                if (cut > 0 && char.IsHighSurrogate(value[cut - 1])) cut--;
                value = value[..cut];
            }
        }
        string result = text.Remove(start, length).Insert(start, value);
        return TextInputRules.IsValidPartial(inputType, result, separator) ? value : null;
    }

    private string Mask(string value)
    {
        if (!IsMasked || value.Length == 0) return value;
        var starts = StringInfo.ParseCombiningCharacters(value);
        var chars = new char[value.Length];
        Array.Fill(chars, '\u200B'); // zero-width: keeps indices 1:1 with the real text so hit testing and selection still work
        foreach (int index in starts) chars[index] = passwordChar;
        return new string(chars);
    }
    public TextSelection Selection => new(Math.Min(anchor, caret), Math.Abs(anchor - caret));
    public int CaretIndex => caret;
    public string SelectedText => text.Substring(Selection.Start, Selection.Length);
    public string CompositionText => composition;
    public IReadOnlyList<string> Candidates => candidates;
    public int SelectedCandidate { get; private set; } = -1;
    public bool CandidatesHorizontal { get; private set; }
    public bool CanUndo => undo.Count > 0;
    public bool CanRedo => redo.Count > 0;
    public event Action? TextChanged;
    public event Action? SelectionChanged;
    public event Action? Submitted;

    public void Select(int start, int length)
    {
        if (start < 0 || length < 0 || start > text.Length - length) throw new ArgumentOutOfRangeException(nameof(start));
        dragging=false;selectionPointer=null;
        CancelComposition(); EndEditGroup(); anchor = Snap(start); caret = Snap(start + length); alternate = false; ResetCaret();
    }
    public void SelectAll()
    {
        if(owner is Text&&SharedSelection is {} shared){shared.SelectAll();return;}
        Select(0,text.Length);
    }
    public void ReplaceSelection(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (!IsEnabled||IsReadOnly) return;
        CancelComposition();
        if (Accept(Selection.Start, Selection.Length, Normalize(value)) is { } accepted) Replace(Selection.Start, Selection.Length, accepted);
    }
    /// <summary>Replaces the whole text as one undoable edit without input filtering; used by the number spinner.</summary>
    internal void ReplaceAll(string value)
    {
        if (!IsEnabled || IsReadOnly) return;
        CancelComposition(); Replace(0, text.Length, Normalize(value));
    }
    public void Copy()
    {
        if(owner is Text&&SharedSelection is {} shared){shared.Copy();return;}
        if(TextInputRules.IsPassword(inputType))return;
        if(Selection.Length>0)Clipboard.SetText(SelectedText);
    }
    public void Cut() { if (!IsReadOnly && Selection.Length > 0 && !TextInputRules.IsPassword(inputType)) { Copy(); ReplaceSelection(""); } }
    public void Paste() { if (!IsReadOnly) ReplaceSelection(Clipboard.GetText()); }
    public void Undo() => Restore(undo, redo);
    public void Redo() => Restore(redo, undo);
    private void Restore(List<State> source, List<State> destination)
    {
        if (IsReadOnly || source.Count == 0) return;
        CancelComposition(); EndEditGroup(); destination.Add(new(text, anchor, caret));
        State state = source[^1]; source.RemoveAt(source.Count - 1);
        text = state.Text; anchor = state.Anchor; caret = state.Caret; Changed();
    }
    private void Replace(int start, int length, string value, EditKind kind = EditKind.None)
    {
        if (length == 0 && value.Length == 0) return;
        bool space = value.Length > 0 && char.IsWhiteSpace(value[0]);
        bool continues = kind != EditKind.None && kind == lastEdit && undo.Count > 0 && anchor == caret
            && Stopwatch.GetElapsedTime(lastEditTime).TotalSeconds < 2
            && kind switch
            {
                // Typing continues at the caret; a space after a word starts a new step, as in most editors.
                EditKind.Typing => length == 0 && start == lastEditCaret && !(space && !lastTypedSpace),
                EditKind.Backspace => start + length == lastEditCaret,
                _ => start == lastEditCaret,
            };
        if (!continues) { undo.Add(new(text, anchor, caret)); if (undo.Count > 100) undo.RemoveAt(0); }
        redo.Clear();
        text = text.Remove(start, length).Insert(start, value);
        caret = anchor = Snap(start + value.Length, forward: true); alternate = false;
        lastEdit = kind; lastEditCaret = caret; lastEditTime = Stopwatch.GetTimestamp();
        if (kind == EditKind.Typing) lastTypedSpace = space;
        Changed();
    }
    private string Normalize(string value)
    {
        if(PreserveText)return value;
        value = value.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\0", "");
        return Multiline ? value : value.Replace('\n', ' ');
    }
    private int[] Boundaries() => StringInfo.ParseCombiningCharacters(text).Append(text.Length).Distinct().ToArray();
    private int Snap(int index, bool forward = false)
    {
        int[] boundaries = Boundaries(); int found = Array.BinarySearch(boundaries, Math.Clamp(index, 0, text.Length));
        return found >= 0 ? boundaries[found] : boundaries[Math.Clamp(forward ? ~found : ~found - 1, 0, boundaries.Length - 1)];
    }
    private int Previous(int index) => Boundaries().LastOrDefault(i => i < index);
    private int Next(int index) => Boundaries().FirstOrDefault(i => i > index, text.Length);
    private void Changed() { ResetClickSequence();SharedSelection?.Invalidate(this);InvalidateLayout();ResetCaret(false);TextChanged?.Invoke(); }
    private void ResetCaret(bool claim=true)
    {
        ensureCaret=true;blink=Stopwatch.GetTimestamp();
        if(claim&&!dragging)SharedSelection?.Claim(this);
        SelectionChanged?.Invoke();
    }
    public void CancelComposition() => ClearComposition(true);
    private void ClearComposition(bool notifyNative)
    {
        bool active = composition.Length > 0 || candidates.Count > 0;
        composition = ""; preeditStart = preeditLength = 0;
        candidates = Array.Empty<string>(); SelectedCandidate = -1; CandidatesHorizontal = false;
        if (active && notifyNative)
        {
            Widget node = owner; while (node.Parent is not null) node = node.Parent;
            node.RootOwner?.CancelNativeComposition();
        }
    }
    private string DisplayText => composition.Length == 0 ? text : text.Remove(compositionStart, compositionLength).Insert(compositionStart, composition);
    private int DisplayCaret => composition.Length == 0 ? caret : compositionStart + preeditStart + preeditLength;
    private TextLayout Layout(float width)
    {
        if(IsReadOnly&&LayoutFactory is {} factory)
        {
            var supplied=factory(width)??throw new InvalidOperationException("LayoutFactory returned null.");
            if(supplied.PlainText!=text){supplied.Dispose();throw new InvalidOperationException("LayoutFactory.PlainText must equal Text.");}
            return supplied;
        }
        var options = new TextOptions { Wrapping = Multiline ? TextWrapping.Word : TextWrapping.None };
        string shown = Mask(text);
        if (composition.Length == 0)
        {
            var selection = Selection;
            if (SelectedTextColor is not { } selected || selection.Length == 0 || !SelectionVisible)
                return new(shown, Style, options, Multiline ? width : float.PositiveInfinity);
            int end = selection.Start + selection.Length;
            return new([new(shown[..selection.Start], Style), new(shown[selection.Start..end], Style with { Foreground = selected }), new(shown[end..], Style)],
                options, Multiline ? width : float.PositiveInfinity);
        }
        string composed = Mask(composition);
        List<TextRun> runs = [new(shown[..compositionStart], Style)];
        var composing = Style with { Underline = true };
        runs.Add(new(composed[..preeditStart], composing));
        runs.Add(new(composed.Substring(preeditStart, preeditLength), composing with { Background = SelectionColor }));
        runs.Add(new(composed[(preeditStart + preeditLength)..], composing));
        runs.Add(new(shown[(compositionStart + compositionLength)..], Style));
        return new(runs, options, Multiline ? width : float.PositiveInfinity);
    }
    public Size Measure(Size available)
    {
        using var layout = Layout(available.Width);
        return new(Math.Max(80, layout.Size.Width), Math.Max(Style.FontSize * Style.LineHeight * (Multiline ? 3 : 1), layout.Size.Height));
    }
    private float VerticalOffset(TextLayout layout)=>VerticalAlignment switch{TextVerticalAlignment.Center=>(ContentBounds.Height-layout.Size.Height)/2,TextVerticalAlignment.Bottom=>ContentBounds.Height-layout.Size.Height,_=>0};
    private Rect Caret(TextLayout layout)
    {
        Rect caretRect = layout.GetCaretRectangle(new(DisplayCaret, alternate)); Rect area = ContentBounds;
        if(LockReadOnly){scrollX=scrollY=0;ensureCaret=false;return new(area.X+caretRect.X,area.Y+VerticalOffset(layout)+caretRect.Y,1,caretRect.Height);}
        Size viewport = new(area.Width, area.Height);
        if (ensureCaret || viewport != lastViewport)
        {
        if (caretRect.X < scrollX) scrollX = caretRect.X;
        if (caretRect.X + caretRect.Width > scrollX + area.Width) scrollX = Math.Max(0, caretRect.X + caretRect.Width - area.Width);
        if (caretRect.Y < scrollY) scrollY = caretRect.Y;
        if (caretRect.Y + caretRect.Height > scrollY + area.Height) scrollY = Math.Max(0, caretRect.Y + caretRect.Height - area.Height);
        }
        lastViewport = viewport; ensureCaret = false;
        scrollX = Math.Clamp(scrollX, 0, Math.Max(0, layout.Size.Width + 1 - area.Width));
        scrollY = Math.Clamp(scrollY, 0, Math.Max(0, layout.Size.Height - area.Height));
        return new(area.X + caretRect.X - scrollX, area.Y + VerticalOffset(layout) + caretRect.Y - scrollY, 1, caretRect.Height);
    }
    public Rect TextInputArea { get { using var layout = Layout(ContentBounds.Width); return Caret(layout); } }
    private Color CurrentSelectionColor => IsFocused ? SelectionColor : InactiveSelectionColor ?? SelectionColor;
    private bool SelectionVisible => CurrentSelectionColor.A > 0;
    /// <summary>Whether the caret is in the visible phase of its blink cycle. Steady when the interval is zero.</summary>
    internal bool CaretPhaseVisible(TimeSpan sinceReset) =>
        caretBlinkInterval == TimeSpan.Zero || sinceReset.Ticks % caretBlinkInterval.Ticks < caretBlinkInterval.Ticks * 6 / 10;
    public void Draw(DrawingContext context)
    {
        using var layout = Layout(ContentBounds.Width); Rect caretRect = Caret(layout); Rect area = ContentBounds;
        if (text.Length == 0 && composition.Length == 0 && Placeholder.Length > 0)
            context.DrawText(Placeholder, area, Style with { Foreground = PlaceholderColor }, new() { Wrapping = TextWrapping.None });
        else context.DrawTextLayout(layout, new(area.X - scrollX, area.Y + VerticalOffset(layout) - scrollY), composition.Length == 0 && SelectionVisible ? Selection : null, CurrentSelectionColor, area);
        if (IsEnabled && IsFocused && !IsReadOnly && IsCaretVisible && CaretPhaseVisible(Stopwatch.GetElapsedTime(blink)))
        {
            Rect shape = CaretShape(layout, caretRect);
            float top = Math.Max(area.Y, shape.Y), bottom = Math.Min(area.Y + area.Height, shape.Y + shape.Height);
            float left = Math.Max(area.X, shape.X), right = Math.Min(area.X + area.Width, shape.X + shape.Width);
            Color color = caretColor ?? Style.Foreground;
            if (caretStyle == CaretStyle.Block) color = color with { A = (byte)(color.A / 2) };
            if (bottom > top && right > left) context.FillRectangle(new(left, top, right - left, bottom - top), color);
        }
    }
    /// <summary>Caret rectangle for the current style, in the same coordinates as <paramref name="caret"/> (a 1-unit bar).</summary>
    internal Rect CaretShape(TextLayout layout, Rect caret)
    {
        if (caretStyle == CaretStyle.Bar || composition.Length > 0)
            return new(caret.X - (caretWidth - 1) / 2, caret.Y, caretWidth, caret.Height);
        // Width of the next character on the same line, or half an em at a line end.
        float advance = Style.FontSize / 2;
        int index = DisplayCaret;
        if (index < text.Length)
        {
            Rect here = layout.GetCaretRectangle(new(index, alternate)), next = layout.GetCaretRectangle(new(Next(index)));
            if (Math.Abs(next.Y - here.Y) < .1f && Math.Abs(next.X - here.X) > .1f) advance = Math.Abs(next.X - here.X);
        }
        return caretStyle == CaretStyle.Block
            ? new(caret.X, caret.Y, advance, caret.Height)
            : new(caret.X, caret.Y + caret.Height - caretWidth, advance, caretWidth);
    }
    internal void ProcessPointer(PointerEvent e)
    {
        if(!IsEnabled||e.Handled)return;
        if (e.Kind == PointerEventKind.Down && e.Button == PointerButton.Primary)
        {
            if(e.IsPrimary&&(!dragging||selectionPointer==e.PointerId))
            {
                CancelComposition();dragging=true;selectionPointer=e.PointerId;dragUnit=ClickCount(e);
                if(e.Modifiers.HasFlag(KeyModifiers.Shift)){dragUnit=1;ResetClickSequence();Place(e.Position,true);}
                else if(dragUnit==1)Place(e.Position,false);
                else {dragRange=RangeAt(e.Position,dragUnit);anchor=dragRange.Start;caret=dragRange.Start+dragRange.Length;alternate=false;ResetCaret();}
                if(owner is Text)SharedSelection?.Begin(this,e,dragUnit);
            }
            e.Handled=true;
        }
        else if (e.Kind == PointerEventKind.Move && dragging&&selectionPointer==e.PointerId) {
            if(Math.Abs(e.WindowPosition.X-lastClickPoint.X)>5||Math.Abs(e.WindowPosition.Y-lastClickPoint.Y)>5)ResetClickSequence();
            if(owner is Text&&SharedSelection is {} shared)shared.Drag(this,e);
            else if(dragUnit==1)Place(e.Position,true);
            else
            {
                var range=RangeAt(e.Position,dragUnit);
                if(range.Start<dragRange.Start){anchor=dragRange.Start+dragRange.Length;caret=range.Start;}
                else{anchor=dragRange.Start;caret=Math.Max(dragRange.Start+dragRange.Length,range.Start+range.Length);}
                alternate=false;ResetCaret();
            }
            e.Handled=true;
        }
        else if (e.Kind is PointerEventKind.Up or PointerEventKind.Cancel&&selectionPointer==e.PointerId){SharedSelection?.End(this,e.PointerId);dragging=false;selectionPointer=null;if(e.Kind==PointerEventKind.Cancel)ResetClickSequence();}
        else if (e.Kind == PointerEventKind.Wheel)
        {
            if(LockReadOnly)return;
            using var layout=Layout(ContentBounds.Width);
            float x=e.WheelDelta.X,y=e.WheelDelta.Y;
            // Shift+wheel scrolls sideways. A plain vertical wheel over a single-line field is left for the page to scroll.
            if (e.Modifiers.HasFlag(KeyModifiers.Shift)) {if (x==0) x=y;y=0;}
            else if (!Multiline) y=0;
            float nextX=Math.Clamp(scrollX-x*Style.FontSize*3,0,Math.Max(0,layout.Size.Width+1-ContentBounds.Width));
            float nextY=Math.Clamp(scrollY-y*Style.FontSize*3,0,Math.Max(0,layout.Size.Height-ContentBounds.Height));
            if (nextX!=scrollX||nextY!=scrollY) {scrollX=nextX;scrollY=nextY;e.Handled=true;}
        }
    }
    internal TextSelection RangeAt(Point point,int unit)
    {
        if(unit>=4)return new(0,text.Length);
        using var layout=Layout(ContentBounds.Width);
        var local=new Point(point.X-ContentBounds.X+scrollX,point.Y-ContentBounds.Y-VerticalOffset(layout)+scrollY);
        return unit==2?layout.GetWordRange(layout.HitTestCharacter(local)):layout.GetLineRange(layout.HitTest(local));
    }
    internal int HitIndex(Point point)
    {
        using var layout=Layout(ContentBounds.Width);
        return Snap(layout.HitTest(new(point.X-ContentBounds.X+scrollX,point.Y-ContentBounds.Y-VerticalOffset(layout)+scrollY)).Index);
    }
    private void Place(Point point, bool extend)
    {
        using var layout = Layout(ContentBounds.Width);
        var hit = layout.HitTest(new(point.X - ContentBounds.X + scrollX, point.Y - ContentBounds.Y - VerticalOffset(layout) + scrollY));
        EndEditGroup(); caret = Snap(hit.Index); alternate = hit.Alternate; if (!extend) anchor = caret; ResetCaret();
    }
    internal void ProcessText(TextInputEvent e)
    {
        if (!IsEnabled||IsReadOnly) return;
        if (composition.Length > 0)
        {
            int start = compositionStart, length = compositionLength;
            ClearComposition(false);
            if (Accept(start, length, Normalize(e.Text)) is { } accepted) Replace(start, length, accepted);
        }
        else if (IsEnabled && !IsReadOnly)
        {
            CancelComposition();
            var selection = Selection;
            if (Accept(selection.Start, selection.Length, Normalize(e.Text)) is { } accepted)
                Replace(selection.Start, selection.Length, accepted, selection.Length == 0 ? EditKind.Typing : EditKind.None);
        }
        e.Handled = true;
    }
    internal void ProcessComposition(TextCompositionEvent e)
    {
        if (!IsEnabled||IsReadOnly) return;
        if (e.Text.Length == 0) { ClearComposition(false); return; }
        if (composition.Length == 0) { compositionStart = Selection.Start; compositionLength = Selection.Length; }
        composition = e.Text; preeditStart = e.SelectionStart; preeditLength = e.SelectionLength;
        ensureCaret = true; blink = Stopwatch.GetTimestamp(); e.Handled = true;
    }
    internal void ProcessCandidates(TextCandidatesEvent e)
    {
        if (!IsEnabled||IsReadOnly) return;
        candidates = e.Candidates; SelectedCandidate = e.SelectedIndex; CandidatesHorizontal = e.Horizontal; e.Handled = true;
    }
    internal void FocusChanged() { if (!IsFocused) { ResetClickSequence();dragging = false;selectionPointer=null; ClearComposition(false); } blink = Stopwatch.GetTimestamp(); }
    internal void ProcessKey(KeyEvent e)
    {
        if (!IsEnabled||e.Handled||!e.IsDown) return;
        ResetClickSequence();
        if(owner is Text&&SharedSelection is {} shared&&shared.ProcessKey(e)){e.Handled=true;return;}
        if (composition.Length > 0) { if (e.Key == Key.Escape) CancelComposition(); return; }
        bool command = (e.Modifiers & (KeyModifiers.Control | KeyModifiers.Super)) != 0 && !e.Modifiers.HasFlag(KeyModifiers.Alt);
        bool shift = e.Modifiers.HasFlag(KeyModifiers.Shift);
        if (command)
        {
            switch (e.Key)
            {
                case Key.A: SelectAll(); break;
                case Key.C: Copy(); break;
                case Key.X: Cut(); break;
                case Key.V: Paste(); break;
                case Key.Z: if (shift) Redo(); else Undo(); break;
                case Key.Y: Redo(); break;
                default: goto navigation;
            }
            e.Handled = true; return;
        }
        navigation:
        int target = caret;
        switch (e.Key)
        {
            case Key.Backspace:
            case Key.Delete:
                if (!IsReadOnly)
                {
                    if (Selection.Length > 0) ReplaceSelection("");
                    else if (command)
                    {
                        // Ctrl+Backspace / Ctrl+Delete remove a word; in a masked field, everything before or after
                        // the caret, so word boundaries are not revealed.
                        int edge;
                        if (IsMasked) edge = e.Key == Key.Backspace ? 0 : text.Length;
                        else
                        {
                            using var words = Layout(ContentBounds.Width);
                            var positions = words.NativeBlock.WordBoundaryIndicies.Select(words.FromCodePoint).Distinct().ToArray();
                            edge = e.Key == Key.Backspace ? positions.LastOrDefault(i => i < caret) : positions.FirstOrDefault(i => i > caret, text.Length);
                        }
                        edge = Snap(edge, forward: e.Key == Key.Delete);
                        if (e.Key == Key.Backspace) Replace(edge, caret - edge, ""); else Replace(caret, edge - caret, "");
                    }
                    else if (e.Key == Key.Backspace) { int start = Previous(caret); Replace(start, caret-start, "", EditKind.Backspace); }
                    else Replace(caret, Next(caret)-caret, "", EditKind.Delete);
                }
                break;
            case Key.Enter:
                if (Multiline) ReplaceSelection("\n");
                // A single-line field without a Submitted handler lets Enter reach its parents, such as a dialog's default button.
                else if (Submitted is null) return;
                else Submitted.Invoke();
                break;
            case Key.Left:
            case Key.Right:
                bool right = e.Key == Key.Right;
                if (command)
                {
                    using var words = Layout(ContentBounds.Width);
                    var positions = words.NativeBlock.WordBoundaryIndicies.Select(words.FromCodePoint).Distinct().ToArray();
                    target = right ? positions.FirstOrDefault(i => i > caret, text.Length) : positions.LastOrDefault(i => i < caret);
                }
                else if (!shift && Selection.Length > 0) target = right ? Selection.Start + Selection.Length : Selection.Start;
                else target = VisualMove(right);
                Move(target, shift); break;
            case Key.Home:
            case Key.End:
                if (command) { target = e.Key == Key.Home ? 0 : text.Length; alternate = false; }
                else
                {
                    using var layout = Layout(ContentBounds.Width);
                    var edge = layout.LineEdge(new(caret, alternate), e.Key == Key.End);
                    target = edge.Index; alternate = edge.Alternate;
                }
                Move(target, shift); break;
            case Key.Up:
            case Key.Down:
            case Key.PageUp:
            case Key.PageDown:
                using (var layout = Layout(ContentBounds.Width))
                {
                    Rect rectangle = layout.GetCaretRectangle(new(caret, alternate));
                    float x = rectangle.X;
                    float y = rectangle.Y + rectangle.Height / 2;
                    if (e.Key == Key.Up) y -= rectangle.Height;
                    if (e.Key == Key.Down) y += rectangle.Height;
                    if (e.Key == Key.PageUp) y -= ContentBounds.Height;
                    if (e.Key == Key.PageDown) y += ContentBounds.Height;
                    var hit = layout.HitTest(new(x,y)); target = hit.Index; alternate = hit.Alternate;
                }
                Move(target, shift); break;
            default: return;
        }
        e.Handled = true;
    }
    internal int NavigationIndex(int index,Key key,bool command)
    {
        int saved=caret;bool savedAlternate=alternate;caret=Snap(index);alternate=false;
        try
        {
            if(key is Key.Left or Key.Right)
            {
                if(!command)return VisualMove(key==Key.Right);
                using var words=Layout(ContentBounds.Width);
                var positions=words.NativeBlock.WordBoundaryIndicies.Select(words.FromCodePoint).Distinct().ToArray();
                return key==Key.Right?positions.FirstOrDefault(i=>i>caret,text.Length):positions.LastOrDefault(i=>i<caret);
            }
            using var layout=Layout(ContentBounds.Width);
            if(key is Key.Home or Key.End)return layout.LineEdge(new(caret),key==Key.End).Index;
            var rect=layout.GetCaretRectangle(new(caret));
            float delta=key is Key.PageUp or Key.PageDown?ContentBounds.Height:rect.Height;
            if(key is Key.Up or Key.PageUp)delta=-delta;
            return Snap(layout.HitTest(new(rect.X,rect.Y+rect.Height/2+delta)).Index);
        }
        finally{caret=saved;alternate=savedAlternate;}
    }
    private int VisualMove(bool right)
    {
        using var layout = Layout(ContentBounds.Width);
        Rect current = layout.GetCaretRectangle(new(caret, alternate));
        var positions = Boundaries().SelectMany(index => new[] { new TextPosition(index), new TextPosition(index, true) })
            .Select(position => (Position: position, Rect: layout.GetCaretRectangle(position)))
            .Where(item => Math.Abs(item.Rect.Y-current.Y) < .1f && (right ? item.Rect.X > current.X+.1f : item.Rect.X < current.X-.1f))
            .OrderBy(item => Math.Abs(item.Rect.X-current.X)).ToArray();
        if (positions.Length > 0) { alternate = positions[0].Position.Alternate; return positions[0].Position.Index; }
        alternate = false; return right ? Next(caret) : Previous(caret);
    }
    private void Move(int target, bool extend) { EndEditGroup(); caret = Snap(target); if (!extend) anchor = caret; ResetCaret(); }

    // Candidate events are informational: the operating system owns conversion/selection/commit.
    public void DrawCandidates(DrawingContext context, Size viewport)
    {
        if (Candidates.Count == 0 || !IsFocused) return;
        Rect caretRect = TextInputArea;
        caretRect=owner.ToWindow(caretRect);
        int first = Math.Max(0, SelectedCandidate), count = Math.Min(9, Candidates.Count - first);
        var labels = Enumerable.Range(first, count).Select(i => new TextLayout($"{i+1}. {Candidates[i]}", Style)).ToArray();
        try
        {
            float cellHeight = labels.Max(l => l.Size.Height) + 8;
            float width = CandidatesHorizontal ? labels.Sum(l => l.Size.Width+16) : labels.Max(l => l.Size.Width)+16;
            width = Math.Min(viewport.Width, width);
            float height = Math.Min(viewport.Height, CandidatesHorizontal ? cellHeight : count * cellHeight);
            float x = Math.Clamp(caretRect.X, 0, Math.Max(0, viewport.Width-width));
            float y = caretRect.Y + caretRect.Height;
            if (y+height > viewport.Height) y = Math.Max(0, caretRect.Y-height);
            Rect panel = new(x,y,width,height);
            context.FillRectangle(new(x,y,width,height), CandidateBackground, 3);
            context.StrokeRectangle(new(x,y,width,height), CandidateBorderColor, cornerRadius: 3);
            for (int i=0; i<count; i++)
            {
                float w = CandidatesHorizontal ? labels[i].Size.Width+16 : width;
                float visibleWidth = Math.Max(0, Math.Min(w, panel.X+panel.Width-x));
                float visibleHeight = Math.Max(0, Math.Min(cellHeight, panel.Y+panel.Height-y));
                if (visibleWidth <= 0 || visibleHeight <= 0) break;
                var rect = new Rect(x,y,visibleWidth,visibleHeight);
                if (i+first == SelectedCandidate) context.FillRectangle(rect, SelectionColor);
                context.DrawTextLayout(labels[i], new(x+8,y+4), clip: rect);
                if (CandidatesHorizontal) x += w; else y += cellHeight;
            }
        }
        finally { foreach (var label in labels) label.Dispose(); }
    }
}
