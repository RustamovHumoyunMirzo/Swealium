using System.Diagnostics;
using System.Globalization;
using SkiaSharp;
using Swealium;
using Swealium.Accessibility;
using Swealium.Animation;
using Swealium.Graphics;
using Swealium.Input;
using Swealium.UI;
namespace Swealium.Tests;

internal static class TextInputTests
{
    private static void Check(bool value,string message){if(!value)throw new InvalidOperationException(message);}
    private static void Throws<T>(Action action)where T:Exception{try{action();}catch(T){return;}throw new InvalidOperationException($"Expected {typeof(T).Name}");}
    private static PointerEvent Mouse(PointerEventKind kind,Point at)=>new(kind,at,kind is PointerEventKind.Down or PointerEventKind.Up?PointerButton.Primary:PointerButton.None);
    private static void Click(InputManager input,Point at){input.ProcessPointer(Mouse(PointerEventKind.Down,at));input.ProcessPointer(Mouse(PointerEventKind.Up,at));}
    private static void Tap(InputManager input,Key key){input.ProcessKey(new(key,true));input.ProcessKey(new(key,false));}
    private static (InputManager Input,Container Root) Host(Widget widget,float width=240,float height=60)
    {
        var root=new Container{Layout=LayoutMode.Absolute};root.Children.Add(widget);LayoutEngine.Layout(root,new(width,height));
        var input=new InputManager{Root=root};input.Focus(widget);return(input,root);
    }
    private static void Type(InputManager input,string text)=>input.ProcessText(new(text));

    internal static void CaretAndSelection()
    {
        var box=new TextBox{Width=200,Text="Hello"};
        Check(box.CaretColor is null&&box.CaretWidth==1&&box.CaretStyle==CaretStyle.Bar&&box.CaretBlinkInterval==TimeSpan.FromSeconds(1)&&box.IsCaretVisible,"Caret defaults");
        Check(box.InactiveSelectionColor is null&&box.SelectedTextColor is null,"Selection defaults keep the existing look");
        Throws<ArgumentOutOfRangeException>(()=>box.CaretWidth=0);Throws<ArgumentOutOfRangeException>(()=>box.CaretWidth=float.NaN);
        Throws<ArgumentOutOfRangeException>(()=>box.CaretStyle=(CaretStyle)7);Throws<ArgumentOutOfRangeException>(()=>box.CaretBlinkInterval=TimeSpan.FromMilliseconds(-1));
        var editor=box.Editor;
        Check(editor.CaretPhaseVisible(TimeSpan.FromMilliseconds(100))&&!editor.CaretPhaseVisible(TimeSpan.FromMilliseconds(700))&&editor.CaretPhaseVisible(TimeSpan.FromMilliseconds(1100)),"Caret blinks: visible for 60% of the interval");
        box.CaretBlinkInterval=TimeSpan.Zero;Check(editor.CaretPhaseVisible(TimeSpan.FromMilliseconds(700)),"Zero interval keeps the caret steady");

        var (input,_)=Host(box);box.Select(0,0);
        using(var layout=new TextLayout("Hello",box.Style))
        {
            Rect bar=new(10,5,1,20);
            box.CaretWidth=3;Check(editor.CaretShape(layout,bar)==new Rect(9,5,3,20),"A wide bar is centered on the caret position");
            float h=layout.GetCaretRectangle(new(1)).X-layout.GetCaretRectangle(new(0)).X;
            box.CaretStyle=CaretStyle.Block;Rect block=editor.CaretShape(layout,bar);
            Check(Math.Abs(block.Width-h)<.01f&&block.Height==20,"Block covers the next character");
            box.CaretStyle=CaretStyle.Underline;Rect under=editor.CaretShape(layout,bar);
            Check(Math.Abs(under.Width-h)<.01f&&under.Height==3&&under.Y==22,"Underline sits at the bottom and is CaretWidth thick");
            box.Select(5,0);box.CaretStyle=CaretStyle.Block;
            Check(Math.Abs(editor.CaretShape(layout,bar).Width-box.Style.FontSize/2)<.01f,"At the end of the text the block is half an em wide");
        }
        _=input;
    }

    internal static void CaretPixels()
    {
        using var bitmap=new SKBitmap(200,40);using var surface=SKSurface.Create(bitmap.Info,bitmap.GetPixels(),bitmap.RowBytes)!;
        var box=new TextBox{Width=200,Height=40,Text="",Background=Color.White,CaretColor=new(220,0,0),CaretWidth=4,CaretBlinkInterval=TimeSpan.Zero};
        var (input,root)=Host(box,200,40);Check(input.FocusedWidget==box,"Box is focused");
        surface.Canvas.Clear(SKColors.Black);WidgetRenderer.Render(surface.Canvas,root);
        // Caret height follows the platform font's line height, so check its width and that it is visible, not a pixel total.
        var columns=new HashSet<int>();var rows=new HashSet<int>();int red=0;
        for(int x=0;x<20;x++)for(int y=0;y<40;y++){var c=bitmap.GetPixel(x,y);if(c.Red>180&&c.Green<60&&c.Blue<60){red++;columns.Add(x);rows.Add(y);}}
        Check(columns.Count is >=2 and <=5&&rows.Count>=6,$"A 4-unit caret is drawn in CaretColor ({columns.Count} columns, {rows.Count} rows, {red} pixels)");
        box.IsCaretVisible=false;surface.Canvas.Clear(SKColors.Black);WidgetRenderer.Render(surface.Canvas,root);
        red=0;for(int x=0;x<20;x++)for(int y=0;y<40;y++){var c=bitmap.GetPixel(x,y);if(c.Red>180&&c.Green<60&&c.Blue<60)red++;}
        Check(red==0,"IsCaretVisible=false hides the caret");

        box.Text="WWWW";box.Select(0,4);box.IsCaretVisible=true;box.SelectionColor=new(0,0,255);box.SelectedTextColor=new(0,255,0);
        surface.Canvas.Clear(SKColors.Black);WidgetRenderer.Render(surface.Canvas,root);
        int green=0,blue=0;for(int x=0;x<120;x++)for(int y=0;y<40;y++){var c=bitmap.GetPixel(x,y);if(c.Green>200&&c.Red<80)green++;if(c.Blue>200&&c.Red<60&&c.Green<60)blue++;}
        Check(green>20&&blue>20,$"Selected text uses SelectedTextColor over SelectionColor (green {green}, blue {blue})");
        input.Focus(null);box.InactiveSelectionColor=Color.Transparent;
        surface.Canvas.Clear(SKColors.Black);WidgetRenderer.Render(surface.Canvas,root);
        blue=0;green=0;for(int x=0;x<120;x++)for(int y=0;y<40;y++){var c=bitmap.GetPixel(x,y);if(c.Blue>200&&c.Red<60&&c.Green<60)blue++;if(c.Green>200&&c.Red<80)green++;}
        Check(blue==0&&green==0,"A transparent InactiveSelectionColor hides the selection and its text color when unfocused");
    }

    internal static void InputTypes()
    {
        var box=new TextBox{Width=200};var (input,_)=Host(box);
        Check(box.InputType==InputType.TextString&&box.Capitalization==TextCapitalization.Automatic&&box.AutoCorrect is null&&box.ShowSuggestions&&box.MaxLength==0&&box.PasswordChar=='•',"Text input defaults");
        Throws<ArgumentOutOfRangeException>(()=>box.InputType=(InputType)99);Throws<ArgumentOutOfRangeException>(()=>box.Capitalization=(TextCapitalization)9);
        Throws<ArgumentOutOfRangeException>(()=>box.MaxLength=-1);Throws<ArgumentOutOfRangeException>(()=>box.PasswordChar='\n');

        void Reset(InputType type){box.InputType=type;box.Text="";}
        Reset(InputType.Number);Type(input,"1a2");Type(input,"-");Type(input,".5");Check(box.Text=="125","Number keeps digits only: "+box.Text);
        Reset(InputType.NumberSigned);Type(input,"-");Type(input,"12");Type(input,"-");Check(box.Text=="-12","NumberSigned accepts only a leading minus: "+box.Text);
        box.Culture=CultureInfo.GetCultureInfo("de-DE");
        Reset(InputType.NumberDecimal);Type(input,"-3");Type(input,".");Type(input,"5");Type(input,",");Type(input,"7");
        Check(box.Text=="-3,57"&&box.Value==-3.57,"NumberDecimal maps '.' to the culture separator and allows one: "+box.Text);
        box.Culture=CultureInfo.InvariantCulture;
        Reset(InputType.Phone);Type(input,"+1 (555) 010-99#x");Check(box.Text=="+1 (555) 010-99#","Phone keeps dial characters: "+box.Text);
        Reset(InputType.EmailString);Type(input,"a b@c.d");Check(box.Text=="ab@c.d","E-mail drops whitespace");
        Reset(InputType.TextUri);Type(input,"https://x .y");Check(box.Text=="https://x.y","URIs drop whitespace");
        Reset(InputType.Date);Type(input,"2026-12-10");Check(box.Text=="2026-12-10","Date is not filtered");
        Reset(InputType.TextString);box.MaxLength=5;Type(input,"abcdefg");Type(input,"h");Check(box.Text=="abcde","MaxLength truncates input");
        box.Text="longer than five";Check(box.Text=="longer than five","Assigning Text in code is not limited or filtered");
        box.MaxLength=0;Reset(InputType.Number);box.Text="abc";Check(box.Text=="abc"&&box.Value is null,"Code may assign any text; Value is null when it is not a number");
        box.Text="";box.ReplaceSelection("4x2");Check(box.Text=="42","ReplaceSelection is filtered like typing");
        Reset(InputType.Time);box.Multiline=true;Type(input,"a\nb");Check(box.Text=="a b","Non-text types stay single line");box.Multiline=false;

        Reset(InputType.PasswordString);Type(input,"s3crét");
        Check(box.Editor.IsMasked&&box.Text=="s3crét","Passwords keep the real text and display masked");
        box.SelectAll();box.Cut();Check(box.Text=="s3crét","Cut is disabled for passwords");
        box.IsPasswordRevealed=true;Check(!box.Editor.IsMasked,"Revealing shows the characters");box.IsPasswordRevealed=false;
        float Measured()=>box.Editor.Measure(new(float.PositiveInfinity,float.PositiveInfinity)).Width;
        box.Text=new string('W',20);
        using(var bullets=new TextLayout(new string('\u2022',20),box.Style))
            Check(Math.Abs(Measured()-bullets.Size.Width)<.5f,$"Masked text measures as one bullet per character ({Measured()} vs {bullets.Size.Width})");
        box.Text=string.Concat(Enumerable.Repeat("e\u0301",20));Check(box.Text.Length==40,"Combining characters stay in the real text");
        using(var bullets=new TextLayout(new string('\u2022',20),box.Style))
        {
            // Zero-width fillers keep indices aligned; fonts may shape them in fallback runs, so allow rounding, not a second bullet each.
            float width=Measured(),one=bullets.Size.Width/20;
            Check(Math.Abs(width-bullets.Size.Width)<one*2,$"A grapheme cluster shows as a single bullet ({width} vs {bullets.Size.Width})");
        }
        Reset(InputType.NumberPassword);Type(input,"12ab34");Check(box.Text=="1234"&&box.Editor.IsMasked&&!box.ShowsSpinButtons,"PINs are digits, masked, without spin buttons");
    }

    internal static void NativeKeyboardRequests()
    {
        var box=new TextBox();
        NativeTextInputRequest R(InputType type){box.InputType=type;return box.Editor.NativeRequest;}
        var text=R(InputType.TextString);
        Check(text.Type==0&&text.Capitalization==1&&text.AutoCorrect&&text.AndroidInputType==(0x1|0x4000|0x8000),"Text: sentences, autocorrect");
        Check(R(InputType.EmailString) is {Type:2,Capitalization:0,AutoCorrect:false,AndroidInputType:0x21},"E-mail keyboard");
        Check(R(InputType.PasswordString) is {Type:4,AndroidInputType:0x81|0x80000},"Hidden password, no suggestions");
        box.IsPasswordRevealed=true;Check(R(InputType.PasswordString) is {Type:5,AndroidInputType:0x91|0x80000},"Visible password");
        Check(R(InputType.NumberPassword) is {Type:8,AndroidInputType:0x2},"Visible PIN");box.IsPasswordRevealed=false;
        Check(R(InputType.NumberPassword) is {Type:7,AndroidInputType:0x12},"Hidden PIN");
        Check(R(InputType.Number) is {Type:6,AndroidInputType:0x2}&&R(InputType.NumberSigned) is {Type:6,AndroidInputType:0x1002}&&R(InputType.NumberDecimal) is {Type:6,AndroidInputType:0x3002},"Number keypads");
        Check(R(InputType.Phone) is {Type:0,AndroidInputType:0x3},"Phone pad on Android, text keyboard on iOS");
        Check(R(InputType.Date).AndroidInputType==0x14&&R(InputType.Time).AndroidInputType==0x24&&R(InputType.DateTime).AndroidInputType==0x4,"Date and time keyboards");
        Check(R(InputType.TextUri) is {Type:0,AndroidInputType:0x11,AutoCorrect:false},"URI keyboard");
        box.InputType=InputType.TextString;box.Capitalization=TextCapitalization.Characters;box.AutoCorrect=false;box.ShowSuggestions=false;box.Multiline=true;box.MaxLength=12;box.Placeholder="Code";
        var custom=box.Editor.NativeRequest;
        Check(custom is {Capitalization:3,AutoCorrect:false,Multiline:true,MaxLength:12,Placeholder:"Code"}&&custom.AndroidInputType==(0x1|0x1000|0x20000|0x80000),"IME options reach the native request");
        box.Capitalization=TextCapitalization.Words;Check(box.Editor.NativeRequest.Capitalization==2&&(box.Editor.NativeRequest.AndroidInputType&0x2000)!=0,"Word capitalization");

        SwealiumApplication.Run(new(){Width=320,Height=200},window=>
        {
            var root=new Container();var field=new TextBox{InputType=InputType.NumberDecimal};root.Children.Add(field);window.Content=root;
            window.Input.Focus(field);window.Render();
            field.InputType=InputType.EmailString;field.Capitalization=TextCapitalization.None;window.Render();
            field.InputType=InputType.PasswordString;window.Render();window.Input.Focus(null);window.Render();
            window.RequestClose();
        });
    }

    internal static void NumericUpDownBehavior()
    {
        var box=new TextBox{Width=160,InputType=InputType.Number,Culture=CultureInfo.InvariantCulture};var spin=box.NumericUpDown;var (input,root)=Host(box,200,40);
        Check(box.ShowsSpinButtons&&spin.IsEnabled&&spin.Increment==1&&spin.LargeIncrement==10&&spin.Layout==SpinButtonLayout.Stacked&&spin.ButtonWidth==22,"Spinner defaults");
        Check(box.EffectiveMinimum==0&&double.IsPositiveInfinity(spin.Maximum)&&spin.CoerceOnCommit&&!spin.Wraps,"Unsigned numbers start at zero");
        Throws<ArgumentOutOfRangeException>(()=>spin.Increment=0);Throws<ArgumentOutOfRangeException>(()=>spin.Minimum=double.NaN);
        Throws<ArgumentOutOfRangeException>(()=>spin.DecimalPlaces=16);Throws<ArgumentOutOfRangeException>(()=>spin.RepeatInterval=TimeSpan.Zero);
        Rect spinArea=box.SpinButtonBounds;Check(spinArea.Width==22&&Math.Abs(spinArea.X-(160-23))<.01f,"Buttons sit inside the right border");
        Check(box.Editor.Viewport is {} vp&&Math.Abs(vp.X+vp.Width-(160-8-22))<.01f,"Text stops before the buttons");

        Point up=new(spinArea.X+11,spinArea.Y+4),down=new(spinArea.X+11,spinArea.Y+spinArea.Height-4);
        Click(input,up);Check(box.Text=="1"&&box.Value==1&&input.FocusedWidget==box,"Up from empty steps from zero");
        Click(input,up);Click(input,down);Click(input,down);Check(box.Text=="0","Down stops at the unsigned minimum");
        Click(input,down);Check(box.Text=="0","Down at the minimum is a no-op");
        box.Undo();Check(box.Text=="1","Each step is one undoable edit");

        Tap(input,Key.Up);Tap(input,Key.PageUp);Check(box.Value==12,"Up and PageUp step from the keyboard: "+box.Text);
        Tap(input,Key.PageDown);Tap(input,Key.Down);Check(box.Value==1,"Down and PageDown step down");

        // Holding a button repeats after RepeatDelay, every RepeatInterval.
        box.Text="5";input.ProcessPointer(Mouse(PointerEventKind.Down,up));Check(box.Text=="6","Press steps once");
        long due=box.NextRepeatTimestamp;box.RepeatAt(due-1);Check(box.Text=="6","No repeat before the delay");
        box.RepeatAt(due);box.RepeatAt(box.NextRepeatTimestamp);Check(box.Text=="8","Held button repeats");
        input.ProcessPointer(Mouse(PointerEventKind.Move,new(10,10)));box.RepeatAt(long.MaxValue/2);Check(box.Text=="8","Sliding off the button pauses repeats");
        input.ProcessPointer(Mouse(PointerEventKind.Up,new(10,10)));Check(box.Text=="8","Release ends the press");

        // Text area clicks still place the caret.
        box.Text="1234";Click(input,new(14,20));Check(box.CaretIndex<4,"Clicking the text moves the caret");

        spin.Minimum=-5;spin.Maximum=5;box.InputType=InputType.NumberSigned;box.Value=99;Check(box.Text=="5","Value clamps into range");
        box.Value=-2.6;Check(box.Text=="-3","Whole-number types round");
        spin.Wraps=true;box.Value=5;box.StepUp();Check(box.Text=="-5","Wrapping continues from the other end");box.StepDown();Check(box.Text=="5","And back");
        spin.Wraps=false;box.Text="42";Tap(input,Key.Enter);Check(box.Text=="5","Enter clamps typed values");
        box.Text="-40";input.Focus(null);Check(box.Text=="-5","Focus loss clamps typed values");input.Focus(box);
        spin.CoerceOnCommit=false;box.Text="40";Tap(input,Key.Enter);Check(box.Text=="40","CoerceOnCommit=false keeps typed values");spin.CoerceOnCommit=true;

        box.InputType=InputType.NumberDecimal;spin.Minimum=double.NegativeInfinity;spin.Maximum=double.PositiveInfinity;spin.Increment=.1;
        box.Text="0.2";box.StepUp();Check(box.Text=="0.3","Decimal steps avoid floating-point noise: "+box.Text);
        spin.DecimalPlaces=2;box.StepUp();Check(box.Text=="0.40","DecimalPlaces fixes the format");
        box.Text="1.005";Tap(input,Key.Enter);Check(box.Text=="1.01","Commit rounds to DecimalPlaces: "+box.Text);
        box.Value=-0.0001;Check(box.Text=="0.00","No negative zero");

        box.IsReadOnly=true;box.StepUp();Check(box.Text=="0.00","Read-only fields do not step");box.IsReadOnly=false;
        spin.Layout=SpinButtonLayout.SideBySide;LayoutEngine.Layout(root,new(200,40));
        Rect pair=box.SpinButtonBounds;Check(Math.Abs(pair.Width-44)<.01f,"Side-by-side buttons are two widths");
        spin.DecimalPlaces=null;box.Text="1";Click(input,new(pair.X+pair.Width-6,20));Click(input,new(pair.X+6,20));Click(input,new(pair.X+6,20));
        Check(box.Text=="0.9","Plus is on the right and minus on the left: "+box.Text);

        spin.IsEnabled=false;LayoutEngine.Layout(root,new(200,40));
        Check(!box.ShowsSpinButtons&&box.SpinButtonBounds==default&&box.Editor.Viewport is null,"Disabling removes the buttons and frees the text area");
        Tap(input,Key.Up);Check(box.Text=="0.9","Disabled spinner ignores arrow keys");
        Throws<InvalidOperationException>(()=>new TextBox().Value=1);Check(new TextBox{Text="5"}.Value is null,"Text fields have no Value");
    }

    internal static void ToggleSwitchBehavior()
    {
        long now=1_000_000;long Ms(double ms)=>(long)(ms*Stopwatch.Frequency/1000);
        var sw=new ToggleSwitch{Text="Wi-Fi"};sw.Clock=()=>now;
        Check(!sw.IsOn&&sw.IsAnimated&&sw.AnimationDuration==TimeSpan.FromMilliseconds(180)&&sw.IsFocusable&&sw.TrackWidth==44&&sw.TrackHeight==24,"ToggleSwitch defaults");
        Throws<ArgumentOutOfRangeException>(()=>sw.TrackWidth=0);Throws<ArgumentOutOfRangeException>(()=>sw.AnimationDuration=TimeSpan.FromSeconds(-1));
        Throws<ArgumentNullException>(()=>sw.AnimationEasing=null!);Throws<ArgumentOutOfRangeException>(()=>sw.DisabledOpacity=2);
        Throws<ArgumentOutOfRangeException>(()=>sw.LabelPlacement=(SwitchLabelPlacement)5);Throws<ArgumentOutOfRangeException>(()=>sw.ThumbSize=-1);
        var (input,root)=Host(sw,300,60);input.Focus(null);
        Size caption=TextMetrics.Measure("Wi-Fi",sw.Style);
        Check(Math.Abs(sw.DesiredSize.Width-(44+10+caption.Width+8))<.01f,"Measures track, spacing and caption");

        int toggles=0;sw.Toggled+=()=>toggles++;
        Point center=new(sw.TrackBounds.X+10,sw.TrackBounds.Y+12);
        Click(input,center);
        Check(sw.IsOn&&toggles==1&&input.FocusedWidget==sw,"Click turns it on");
        Check(sw.IsAnimating&&sw.ThumbPosition==0,"The thumb starts where it was");
        now+=Ms(90);float mid=sw.ThumbPosition;Check(mid>.5f&&mid<1,$"Half-way through, CubicOut is past the middle ({mid})");
        now+=Ms(100);Check(sw.ThumbPosition==1&&!sw.IsAnimating,"The thumb rests at the end");
        Rect track=sw.TrackBounds,thumb=sw.ThumbBounds;
        Check(Math.Abs(thumb.X+thumb.Width-(track.X+track.Width-3))<.01f&&thumb.Width==18,"On thumb sits at the right inset");

        sw.AnimationEasing=Easing.Linear;sw.IsOn=false;now+=Ms(45);Check(Math.Abs(sw.ThumbPosition-.75f)<.01f,"Linear easing, a quarter of the way back");
        sw.IsOn=true;Check(Math.Abs(sw.ThumbPosition-.75f)<.01f&&sw.IsAnimating,"Reversing mid-flight continues from the current position");
        now+=Ms(500);
        sw.IsAnimated=false;sw.IsOn=false;Check(sw.ThumbPosition==0&&!sw.IsAnimating,"IsAnimated=false snaps");
        sw.IsAnimated=true;sw.AnimationDuration=TimeSpan.Zero;sw.IsOn=true;Check(sw.ThumbPosition==1,"Zero duration snaps");sw.AnimationDuration=TimeSpan.FromMilliseconds(180);
        toggles=0;

        Tap(input,Key.Space);Check(!sw.IsOn&&toggles==1,"Space toggles");Tap(input,Key.Enter);Check(sw.IsOn&&toggles==2,"Enter toggles");
        now+=Ms(500);

        // Drag the thumb: from on, drag left past the middle → off, without a click toggle.
        Point thumbCenter=new(sw.ThumbBounds.X+9,sw.ThumbBounds.Y+9);
        input.ProcessPointer(Mouse(PointerEventKind.Down,thumbCenter));Check(sw.IsPressed&&sw.ThumbBounds.Width==22,"Pressed thumb stretches by PressedThumbGrowth");
        input.ProcessPointer(Mouse(PointerEventKind.Move,new(thumbCenter.X-6,thumbCenter.Y)));
        Check(sw.IsDragging&&sw.ThumbPosition<1&&sw.ThumbPosition>0,"Dragging moves the thumb with the pointer");
        input.ProcessPointer(Mouse(PointerEventKind.Move,new(thumbCenter.X-40,thumbCenter.Y)));Check(sw.ThumbPosition==0,"Drag position clamps to the track");
        input.ProcessPointer(Mouse(PointerEventKind.Up,new(thumbCenter.X-40,thumbCenter.Y)));
        Check(!sw.IsOn&&toggles==3&&!sw.IsDragging,"Releasing past the middle switches off once (no extra click toggle)");
        now+=Ms(500);thumbCenter=new(sw.ThumbBounds.X+9,sw.ThumbBounds.Y+9);
        input.ProcessPointer(Mouse(PointerEventKind.Down,thumbCenter));input.ProcessPointer(Mouse(PointerEventKind.Move,new(thumbCenter.X+5,thumbCenter.Y)));
        input.ProcessPointer(Mouse(PointerEventKind.Up,new(thumbCenter.X+5,thumbCenter.Y)));
        Check(!sw.IsOn&&toggles==3&&sw.IsAnimating,"A short drag springs back without toggling");

        sw.IsEnabled=false;now+=Ms(500);Click(input,center);Check(!sw.IsOn,"Disabled switches ignore clicks");sw.IsEnabled=true;
        sw.OnText="On";sw.OffText="Off";sw.Measure(new(float.PositiveInfinity,float.PositiveInfinity));float width=sw.DesiredSize.Width;
        sw.IsOn=true;sw.Measure(new(float.PositiveInfinity,float.PositiveInfinity));Check(sw.DesiredSize.Width==width,"State text reserves the wider label so layout does not jump");
        sw.LabelPlacement=SwitchLabelPlacement.Before;LayoutEngine.Layout(root,new(300,60));
        Check(Math.Abs(sw.TrackBounds.X+sw.TrackBounds.Width-(sw.ActualWidth-4))<.01f,"Before puts the caption on the left and the track on the right");
    }

    internal static void ToggleSwitchPixels()
    {
        using var bitmap=new SKBitmap(60,30);using var surface=SKSurface.Create(bitmap.Info,bitmap.GetPixels(),bitmap.RowBytes)!;
        var sw=new ToggleSwitch{Padding=new(0),IsAnimated=false,OnTrackColor=new(0,160,0),OnBorderColor=new(0,160,0),OnThumbColor=Color.White};
        var row=new Container{Layout=LayoutMode.Absolute,Background=Color.Black};row.Children.Add(sw);
        static bool Near(SKColor c,byte r,byte g,byte b)=>Math.Abs(c.Red-r)<=8&&Math.Abs(c.Green-g)<=8&&Math.Abs(c.Blue-b)<=8;
        LayoutEngine.Layout(row,new(60,30));surface.Canvas.Clear(SKColors.Black);WidgetRenderer.Render(surface.Canvas,row);
        Check(Near(bitmap.GetPixel(12,12),95,104,118)&&Near(bitmap.GetPixel(32,12),255,255,255),"Off: dark thumb on the left of a white track");
        sw.IsOn=true;surface.Canvas.Clear(SKColors.Black);WidgetRenderer.Render(surface.Canvas,row);
        Check(Near(bitmap.GetPixel(12,12),0,160,0)&&Near(bitmap.GetPixel(32,12),255,255,255),"On: white thumb on the right of the accent track");
        Check(Near(bitmap.GetPixel(0,0),0,0,0),"Pill corners stay transparent");
    }

    internal static void Accessibility()
    {
        SwealiumApplication.Run(new(){Width=300,Height=200},window=>
        {
            var root=new Container();var sw=new ToggleSwitch{Text="Bluetooth",IsOn=true};var secret=new TextBox{Placeholder="Password",InputType=InputType.PasswordString,Text="hunter2"};
            root.Children.Add(sw);root.Children.Add(secret);window.Content=root;
            var nodes=window.Accessibility.CaptureSnapshot().Nodes;
            var switchNode=nodes.Single(n=>n.Name=="Bluetooth");var passwordNode=nodes.Single(n=>n.Name=="Password");
            Check(switchNode.Role==AccessibilityRole.Switch&&switchNode.State.HasFlag(AccessibilityState.Checked)&&switchNode.Actions.HasFlag(AccessibilityActions.Invoke),"Switch role, state and invoke");
            Check(passwordNode.Value is null&&passwordNode.State.HasFlag(AccessibilityState.Protected)&&passwordNode.SelectionLength==0,"Passwords hide their value");
            Check(window.Accessibility.TryPerform(new(switchNode.Id,AccessibilityAction.Invoke))&&!sw.IsOn,"Invoke toggles the switch");
            window.RequestClose();
        });
    }
}
