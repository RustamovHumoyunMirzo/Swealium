using System.Diagnostics;
using System.Globalization;
using Swealium.Graphics;
using Swealium.Input;
namespace Swealium.UI;

/// <summary>
/// A plain-text editor widget. Editor is also reusable by custom widgets without inheritance.
/// <see cref="InputType"/> selects the on-screen keyboard, password masking and input filtering; numeric types
/// add <see cref="NumericUpDown"/> spin buttons.
/// </summary>
public class TextBox : Widget
{
    private enum SpinPart { None, Up, Down }
    private SpinPart hoverPart, pressedPart;
    private PointerId? spinPointer;
    private bool spinInside;
    private long nextRepeat;
    private bool viewportOwned;

    public TextBox()
    {
        Editor=new(this);Padding=new(8);Radii=new(4);MinWidth=80;FocusStroke=new(1,new(60,110,220));
        NumericUpDown=new(this);
    }
    public TextEditor Editor {get;}
    protected override Stroke GetDefaultStroke()=>new(1,BorderColor);
    public string Text {get=>Editor.Text;set=>Editor.Text=value;}
    public TextStyle Style {get=>Editor.Style;set=>Editor.Style=value;}
    public bool Multiline {get=>Editor.Multiline;set{Editor.Multiline=value;InvalidateLayout();}}
    public bool IsReadOnly {get=>Editor.IsReadOnly;set=>Editor.IsReadOnly=value;}
    public string Placeholder {get=>Editor.Placeholder;set=>Editor.Placeholder=value;}
    public Color PlaceholderColor {get=>Editor.PlaceholderColor;set=>Editor.PlaceholderColor=value;}
    public Color Background {get=>Editor.CandidateBackground;set=>Editor.CandidateBackground=value;}
    public Color BorderColor {get=>Editor.CandidateBorderColor;set=>Editor.CandidateBorderColor=value;}

    // Caret and selection appearance.
    public Color SelectionColor {get=>Editor.SelectionColor;set=>Editor.SelectionColor=value;}
    /// <inheritdoc cref="TextEditor.InactiveSelectionColor"/>
    public Color? InactiveSelectionColor {get=>Editor.InactiveSelectionColor;set=>Editor.InactiveSelectionColor=value;}
    /// <inheritdoc cref="TextEditor.SelectedTextColor"/>
    public Color? SelectedTextColor {get=>Editor.SelectedTextColor;set=>Editor.SelectedTextColor=value;}
    /// <inheritdoc cref="TextEditor.CaretColor"/>
    public Color? CaretColor {get=>Editor.CaretColor;set=>Editor.CaretColor=value;}
    /// <inheritdoc cref="TextEditor.CaretWidth"/>
    public float CaretWidth {get=>Editor.CaretWidth;set=>Editor.CaretWidth=value;}
    public CaretStyle CaretStyle {get=>Editor.CaretStyle;set=>Editor.CaretStyle=value;}
    /// <inheritdoc cref="TextEditor.CaretBlinkInterval"/>
    public TimeSpan CaretBlinkInterval {get=>Editor.CaretBlinkInterval;set=>Editor.CaretBlinkInterval=value;}
    /// <inheritdoc cref="TextEditor.IsCaretVisible"/>
    public bool IsCaretVisible {get=>Editor.IsCaretVisible;set=>Editor.IsCaretVisible=value;}

    // Content type and on-screen keyboard (IME) options.
    /// <inheritdoc cref="TextEditor.InputType"/>
    public InputType InputType {get=>Editor.InputType;set{Editor.InputType=value;InvalidateLayout();}}
    /// <inheritdoc cref="TextEditor.Capitalization"/>
    public TextCapitalization Capitalization {get=>Editor.Capitalization;set=>Editor.Capitalization=value;}
    /// <inheritdoc cref="TextEditor.AutoCorrect"/>
    public bool? AutoCorrect {get=>Editor.AutoCorrect;set=>Editor.AutoCorrect=value;}
    /// <inheritdoc cref="TextEditor.ShowSuggestions"/>
    public bool ShowSuggestions {get=>Editor.ShowSuggestions;set=>Editor.ShowSuggestions=value;}
    /// <inheritdoc cref="TextEditor.IsPasswordRevealed"/>
    public bool IsPasswordRevealed {get=>Editor.IsPasswordRevealed;set=>Editor.IsPasswordRevealed=value;}
    /// <inheritdoc cref="TextEditor.PasswordChar"/>
    public char PasswordChar {get=>Editor.PasswordChar;set=>Editor.PasswordChar=value;}
    /// <inheritdoc cref="TextEditor.MaxLength"/>
    public int MaxLength {get=>Editor.MaxLength;set=>Editor.MaxLength=value;}
    /// <inheritdoc cref="TextEditor.Culture"/>
    public CultureInfo? Culture {get=>Editor.Culture;set=>Editor.Culture=value;}

    /// <summary>Spin buttons and stepping rules used when <see cref="InputType"/> is a non-password number type.</summary>
    public NumericUpDown NumericUpDown {get;}
    /// <summary>True when spin buttons are shown: a Number, NumberSigned or NumberDecimal single-line field with NumericUpDown enabled.</summary>
    public bool ShowsSpinButtons=>NumericUpDown.IsEnabled&&TextInputRules.IsNumeric(InputType)&&!Multiline;

    /// <summary>
    /// The number in a numeric field, or null when it is empty or not a complete number (such as "-").
    /// Assigning clamps to NumericUpDown's range, rounds whole-number types, and replaces the text.
    /// Non-numeric input types return null; assigning to them throws InvalidOperationException.
    /// </summary>
    public double? Value
    {
        get
        {
            if(!TextInputRules.IsNumeric(InputType))return null;
            var style=InputType==InputType.NumberDecimal?NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint:NumberStyles.AllowLeadingSign;
            return double.TryParse(Text,style,NumberFormat,out double value)&&double.IsFinite(value)?value:null;
        }
        set
        {
            if(!TextInputRules.IsNumeric(InputType))throw new InvalidOperationException("Value requires a Number, NumberSigned or NumberDecimal InputType.");
            if(value is {} number&&double.IsNaN(number))throw new ArgumentOutOfRangeException(nameof(value));
            Text=value is {} v?Format(Coerce(v)):"";
        }
    }
    public double EffectiveMinimum=>InputType==InputType.Number?Math.Max(0,NumericUpDown.Minimum):NumericUpDown.Minimum;
    /// <summary>Steps up by NumericUpDown.Increment as one undoable edit. No effect for non-numeric, read-only or disabled fields.</summary>
    public void StepUp()=>Step(NumericUpDown.Increment);
    /// <summary>Steps down by NumericUpDown.Increment as one undoable edit.</summary>
    public void StepDown()=>Step(-NumericUpDown.Increment);

    public TextSelection Selection=>Editor.Selection;
    public int CaretIndex=>Editor.CaretIndex;
    public string SelectedText=>Editor.SelectedText;
    public string CompositionText=>Editor.CompositionText;
    public IReadOnlyList<string> Candidates=>Editor.Candidates;
    public int SelectedCandidate=>Editor.SelectedCandidate;
    public bool CandidatesHorizontal=>Editor.CandidatesHorizontal;
    public bool CanUndo=>Editor.CanUndo;
    public bool CanRedo=>Editor.CanRedo;
    public event Action? TextChanged {add=>Editor.TextChanged+=value;remove=>Editor.TextChanged-=value;}
    public event Action? SelectionChanged {add=>Editor.SelectionChanged+=value;remove=>Editor.SelectionChanged-=value;}
    public event Action? Submitted {add=>Editor.Submitted+=value;remove=>Editor.Submitted-=value;}
    public void Select(int start,int length)=>Editor.Select(start,length);
    public void SelectAll()=>Editor.SelectAll();
    public void ReplaceSelection(string value)=>Editor.ReplaceSelection(value);
    public void Copy()=>Editor.Copy();
    public void Cut()=>Editor.Cut();
    public void Paste()=>Editor.Paste();
    public void Undo()=>Editor.Undo();
    public void Redo()=>Editor.Redo();
    public void CancelComposition()=>Editor.CancelComposition();

    /// <summary>Spin-button area in local coordinates; empty when no buttons are shown.</summary>
    public Rect SpinButtonBounds
    {
        get
        {
            if(!ShowsSpinButtons)return default;
            float width=Math.Min(NumericUpDown.TotalWidth,Math.Max(0,ActualWidth-2));
            return new(ActualWidth-1-width,1,width,Math.Max(0,ActualHeight-2));
        }
    }
    private Rect PartBounds(SpinPart part)
    {
        Rect area=SpinButtonBounds;
        if(NumericUpDown.Layout==SpinButtonLayout.Stacked)
        {
            float half=area.Height/2;
            return part==SpinPart.Up?new(area.X,area.Y,area.Width,half):new(area.X,area.Y+half,area.Width,area.Height-half);
        }
        float each=area.Width/2;
        return part==SpinPart.Down?new(area.X,area.Y,each,area.Height):new(area.X+each,area.Y,area.Width-each,area.Height);
    }
    private SpinPart PartAt(Point point)
    {
        if(!ShowsSpinButtons||!Contains(SpinButtonBounds,point))return SpinPart.None;
        return Contains(PartBounds(SpinPart.Up),point)?SpinPart.Up:SpinPart.Down;
    }
    private static bool Contains(Rect r,Point p)=>p.X>=r.X&&p.X<r.X+r.Width&&p.Y>=r.Y&&p.Y<r.Y+r.Height;
    private bool CanStep(SpinPart part)
    {
        if(!IsInteractable||IsReadOnly||!Editor.IsEnabled)return false;
        if(NumericUpDown.Wraps&&double.IsFinite(EffectiveMinimum)&&double.IsFinite(NumericUpDown.Maximum))return true;
        double? value=Value;
        if(value is null)return true;
        return part==SpinPart.Up?value<NumericUpDown.Maximum:value>EffectiveMinimum;
    }

    /// <summary>Keeps the editor's text viewport clear of the spin buttons.</summary>
    private void SyncViewport()
    {
        if(ShowsSpinButtons)
        {
            Rect content=ContentBounds;
            Editor.Viewport=new(content.X,content.Y,Math.Max(0,content.Width-NumericUpDown.TotalWidth),content.Height);
            viewportOwned=true;
        }
        else if(viewportOwned){Editor.Viewport=null;viewportOwned=false;}
    }
    protected override void ArrangeContent(Rect contentBounds)=>SyncViewport();
    protected override Size MeasureContent(Size available)
    {
        if(!ShowsSpinButtons)return Editor.Measure(available);
        float spin=NumericUpDown.TotalWidth;
        Size text=Editor.Measure(new(Math.Max(0,available.Width-spin),available.Height));
        return new(text.Width+spin,text.Height);
    }
    public override void Draw(DrawingContext context)
    {
        SyncViewport();
        context.FillRectangle(new(0,0,ActualWidth,ActualHeight),Background,Radii);
        Editor.Draw(context);
        if(!ShowsSpinButtons)return;
        RepeatIfHeld();
        DrawSpinButtons(context);
    }

    private void DrawSpinButtons(DrawingContext context)
    {
        var spin=NumericUpDown;Rect area=SpinButtonBounds;
        if(area.Width<=0||area.Height<=0)return;
        var outer=Radii.Normalize(new(ActualWidth,ActualHeight));
        float tr=Math.Max(0,outer.TopRight-1),br=Math.Max(0,outer.BottomRight-1);
        foreach(var part in new[]{SpinPart.Up,SpinPart.Down})
        {
            Rect r=PartBounds(part);
            bool enabled=CanStep(part);
            Color fill=!enabled?spin.ButtonBackground:pressedPart==part&&spinInside?spin.ButtonPressedBackground:hoverPart==part?spin.ButtonHoverBackground:spin.ButtonBackground;
            CornerRadii radii=spin.Layout==SpinButtonLayout.Stacked
                ?(part==SpinPart.Up?new(0,tr,0,0):new(0,0,br,0))
                :(part==SpinPart.Up?new(0,tr,br,0):default);
            context.FillRectangle(r,fill,radii);
            DrawGlyph(context,r,part,enabled?spin.GlyphColor:spin.DisabledGlyphColor);
        }
        if(spin.SeparatorColor.A>0)
        {
            context.FillRectangle(new(area.X,area.Y,1,area.Height),spin.SeparatorColor);
            if(spin.Layout==SpinButtonLayout.Stacked)context.FillRectangle(new(area.X,area.Y+MathF.Floor(area.Height/2),area.Width,1),spin.SeparatorColor);
            else context.FillRectangle(new(area.X+MathF.Floor(area.Width/2),area.Y,1,area.Height),spin.SeparatorColor);
        }
    }
    private void DrawGlyph(DrawingContext context,Rect r,SpinPart part,Color color)
    {
        float size=Math.Min(r.Width,r.Height)*.32f,cx=r.X+r.Width/2,cy=r.Y+r.Height/2,thickness=NumericUpDown.GlyphThickness;
        if(size<=0||thickness<=0)return;
        if(NumericUpDown.Layout==SpinButtonLayout.Stacked)
        {
            float dir=part==SpinPart.Up?-1:1,half=size*.55f;
            using var chevron=new VectorPath().MoveTo(new(cx-size,cy-dir*half)).LineTo(new(cx,cy+dir*half)).LineTo(new(cx+size,cy-dir*half));
            context.StrokePath(chevron,color,thickness,PathLineCap.Round,PathLineJoin.Round);
            return;
        }
        using var sign=new VectorPath().MoveTo(new(cx-size,cy)).LineTo(new(cx+size,cy));
        if(part==SpinPart.Up)sign.MoveTo(new(cx,cy-size)).LineTo(new(cx,cy+size));
        context.StrokePath(sign,color,thickness,PathLineCap.Round,PathLineJoin.Round);
    }

    protected override void OnPointerInput(PointerEvent e)
    {
        base.OnPointerInput(e);
        SyncViewport();
        if(e.Kind is PointerEventKind.Enter or PointerEventKind.Move)SetHover(PartAt(e.Position));
        else if(e.Kind==PointerEventKind.Leave)SetHover(SpinPart.None);
        if(spinPointer==e.PointerId)
        {
            if(e.Kind==PointerEventKind.Move)spinInside=PartAt(e.Position)==pressedPart;
            if(e.Kind is PointerEventKind.Up or PointerEventKind.Cancel)EndSpin();
            e.Handled=true;
            return;
        }
        if(e.Kind==PointerEventKind.Down&&e.Button==PointerButton.Primary&&PartAt(e.Position) is var part and not SpinPart.None)
        {
            e.Handled=true; // the editor must not move the caret or start a selection
            if(spinPointer is not null||!CanStep(part))return;
            spinPointer=e.PointerId;pressedPart=part;spinInside=true;
            StepPart(part);
            nextRepeat=Stopwatch.GetTimestamp()+(long)(NumericUpDown.RepeatDelay.TotalSeconds*Stopwatch.Frequency);
        }
    }
    private void SetHover(SpinPart part)
    {
        hoverPart=part;
        // Text I-beam over the text, the normal arrow over the buttons (unless the app chose its own cursor).
        if(part!=SpinPart.None&&ReferenceEquals(Cursor,Input.Cursor.Text))Cursor=Input.Cursor.Default;
        else if(part==SpinPart.None&&ReferenceEquals(Cursor,Input.Cursor.Default))Cursor=Input.Cursor.Text;
    }
    private void EndSpin(){spinPointer=null;pressedPart=SpinPart.None;spinInside=false;Commit(false);}
    private void RepeatIfHeld()
    {
        if(pressedPart==SpinPart.None||!spinInside)return;
        long now=Stopwatch.GetTimestamp();
        if(now<nextRepeat)return;
        if(!CanStep(pressedPart)){return;}
        StepPart(pressedPart);
        nextRepeat=now+(long)(NumericUpDown.RepeatInterval.TotalSeconds*Stopwatch.Frequency);
    }
    /// <summary>Test seam: performs one held-button repeat if one is due at <paramref name="timestamp"/>.</summary>
    internal void RepeatAt(long timestamp){if(pressedPart!=SpinPart.None&&spinInside&&timestamp>=nextRepeat&&CanStep(pressedPart)){StepPart(pressedPart);nextRepeat=timestamp+(long)(NumericUpDown.RepeatInterval.TotalSeconds*Stopwatch.Frequency);}}
    internal long NextRepeatTimestamp=>nextRepeat;
    private void StepPart(SpinPart part)=>Step(part==SpinPart.Up?NumericUpDown.Increment:-NumericUpDown.Increment);

    protected override void OnKeyboardInput(KeyEvent e)
    {
        base.OnKeyboardInput(e);
        if(!e.IsDown||e.Handled||!TextInputRules.IsNumeric(InputType))return;
        if(e.Key==Key.Enter){Commit(true);return;}
        if(!ShowsSpinButtons||CompositionText.Length>0||e.Modifiers.HasFlag(KeyModifiers.Alt))return;
        double delta=e.Key switch{Key.Up=>NumericUpDown.Increment,Key.Down=>-NumericUpDown.Increment,Key.PageUp=>NumericUpDown.LargeIncrement,Key.PageDown=>-NumericUpDown.LargeIncrement,_=>0};
        if(delta==0)return;
        Step(delta);e.Handled=true;
    }
    protected override void OnFocusChanged()
    {
        base.OnFocusChanged();
        if(IsFocused)return;
        if(spinPointer is not null){spinPointer=null;pressedPart=SpinPart.None;spinInside=false;}
        Commit(true);
    }

    private NumberFormatInfo NumberFormat
    {
        get
        {
            // Culture decimal separator, ASCII minus and no grouping: exactly what the input filter accepts.
            var format=(NumberFormatInfo)Editor.EffectiveCulture.NumberFormat.Clone();
            format.NegativeSign="-";format.PositiveSign="+";format.NumberGroupSeparator="";
            return format;
        }
    }
    private double Coerce(double value)
    {
        double min=EffectiveMinimum,max=NumericUpDown.Maximum;
        if(InputType!=InputType.NumberDecimal)value=Math.Round(value,MidpointRounding.AwayFromZero);
        else if(NumericUpDown.DecimalPlaces is {} places)value=RoundDecimal(value,places);
        return Math.Clamp(value,min,max);
    }
    /// <summary>Rounds the way the digits read: 1.005 → 1.01, even though the double is 1.00499…</summary>
    private static double RoundDecimal(double value,int places)
    {
        if(Math.Abs(value)>=7.9e27)return Math.Round(value,places,MidpointRounding.AwayFromZero);
        decimal exact=decimal.Parse(value.ToString("R",CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture);
        return (double)Math.Round(exact,places,MidpointRounding.AwayFromZero);
    }
    private string Format(double value)
    {
        if(value==0)value=0; // no "-0"
        if(InputType!=InputType.NumberDecimal)return value.ToString("0",NumberFormat);
        return NumericUpDown.DecimalPlaces is {} places?value.ToString("F"+places,NumberFormat):value.ToString("0.###############",NumberFormat);
    }
    private void Step(double delta)
    {
        if(!TextInputRules.IsNumeric(InputType)||!IsInteractable||IsReadOnly||!Editor.IsEnabled)return;
        double min=EffectiveMinimum,max=NumericUpDown.Maximum;
        double start=Value??Math.Clamp(0,min,max);
        double next=RoundDecimal(start+delta,10);
        if(NumericUpDown.Wraps&&double.IsFinite(min)&&double.IsFinite(max))
        {
            if(next>max)next=start>=max?min:max;
            else if(next<min)next=start<=min?max:min;
        }
        string text=Format(Coerce(next));
        if(text!=Text)Editor.ReplaceAll(text);
    }
    /// <summary>Clamps and normalizes the typed number, as on Enter or focus loss.</summary>
    private void Commit(bool explicitCommit)
    {
        if(!explicitCommit||!NumericUpDown.CoerceOnCommit||!TextInputRules.IsNumeric(InputType)||IsReadOnly||!Editor.IsEnabled)return;
        if(Value is not {} value)return;
        double coerced=Coerce(value);
        if(coerced==value&&NumericUpDown.DecimalPlaces is null)return;
        string text=Format(coerced);
        if(text!=Text)Editor.ReplaceAll(text);
    }

    internal void DrawCandidates(DrawingContext context,Size viewport)=>Editor.DrawCandidates(context,viewport);
}
