using SkiaSharp;
using Swealium;
using Swealium.Accessibility;
using Swealium.Graphics;
using Swealium.Input;
using Swealium.UI;
namespace Swealium.Tests;

internal static class ToggleTests
{
    private static void Check(bool value,string message){if(!value)throw new InvalidOperationException(message);}
    private static void Throws<T>(Action action)where T:Exception{try{action();}catch(T){return;}throw new InvalidOperationException($"Expected {typeof(T).Name}");}
    private static PointerEvent Mouse(PointerEventKind kind,Point at)=>new(kind,at,kind is PointerEventKind.Down or PointerEventKind.Up?PointerButton.Primary:PointerButton.None);
    private static void Click(InputManager input,Point at){input.ProcessPointer(Mouse(PointerEventKind.Down,at));input.ProcessPointer(Mouse(PointerEventKind.Up,at));}
    private static void Tap(InputManager input,Key key){input.ProcessKey(new(key,true));input.ProcessKey(new(key,false));}

    internal static void CheckBoxBehavior()
    {
        var box=new CheckBox{Text="Remember me"};
        Check(box.CheckState==CheckState.Unchecked&&!box.IsChecked&&!box.IsThreeState&&box.IsFocusable,"CheckBox defaults");
        Check(box.IndicatorSize==18&&box.Spacing==8&&box.Padding==new Thickness(4),"CheckBox geometry defaults");
        Throws<ArgumentNullException>(()=>box.Text=null!);Throws<ArgumentOutOfRangeException>(()=>box.IndicatorSize=0);
        Throws<ArgumentOutOfRangeException>(()=>box.Spacing=-1);Throws<ArgumentOutOfRangeException>(()=>box.CheckState=(CheckState)9);
        Throws<ArgumentOutOfRangeException>(()=>box.FontSize=float.NaN);

        var root=new Container{Layout=LayoutMode.Absolute};root.Children.Add(box);LayoutEngine.Layout(root,new(300,100));
        Size caption=TextMetrics.Measure("Remember me",box.Style);
        Check(Math.Abs(box.DesiredSize.Width-(18+8+caption.Width+8))<.01f&&Math.Abs(box.DesiredSize.Height-(Math.Max(18,caption.Height)+8))<.01f,"Intrinsic size is indicator, spacing, caption and padding");
        var empty=new CheckBox();empty.Measure(new(float.PositiveInfinity,float.PositiveInfinity));
        Check(empty.DesiredSize==new Size(26,26),"An empty caption measures the indicator alone");

        int changes=0;box.CheckedChanged+=()=>changes++;
        var input=new InputManager{Root=root};var center=new Point(box.ActualWidth/2,box.ActualHeight/2);
        Click(input,center);Check(box.IsChecked&&changes==1&&input.FocusedWidget==box,"Pointer click checks and focuses");
        Click(input,center);Check(!box.IsChecked&&changes==2,"Second click unchecks");
        input.ProcessPointer(Mouse(PointerEventKind.Down,center));Check(box.IsPressed,"Pointer press is visible");
        input.ProcessPointer(Mouse(PointerEventKind.Move,new(290,90)));Check(!box.IsPressed,"Leaving the hit shape clears pressed appearance");
        input.ProcessPointer(Mouse(PointerEventKind.Up,new(290,90)));Check(!box.IsChecked&&changes==2,"Release outside does not toggle");

        input.ProcessKey(new(Key.Space,true));input.ProcessKey(new(Key.Space,true,isRepeat:true));Check(box.IsPressed&&!box.IsChecked,"Space arms without toggling");
        input.ProcessKey(new(Key.Space,false));Check(box.IsChecked&&changes==3,"Space release toggles");
        Tap(input,Key.Enter);Check(box.IsChecked&&changes==3,"Enter does not toggle a check box");
        input.ProcessKey(new(Key.Space,true));input.Focus(null);input.Focus(box);input.ProcessKey(new(Key.Space,false));
        Check(box.IsChecked&&changes==3,"Focus loss cancels a pending keyboard toggle");

        box.IsChecked=true;Check(changes==3,"Assigning the current state raises nothing");
        box.IsThreeState=true;box.Toggle();Check(box.CheckState==CheckState.Indeterminate&&!box.IsChecked&&changes==4,"Three-state cycles to indeterminate");
        box.PerformClick();Check(box.CheckState==CheckState.Unchecked,"Indeterminate cycles to unchecked");
        box.IsThreeState=false;box.CheckState=CheckState.Indeterminate;box.Toggle();Check(box.CheckState==CheckState.Checked,"Two-state activation turns a coded indeterminate value into checked");
        box.Toggle();
        box.IsEnabled=false;box.PerformClick();Click(input,center);Check(box.CheckState==CheckState.Unchecked,"Disabled check boxes do not toggle");
    }

    internal static void RadioBehavior()
    {
        var root=new Container{Layout=LayoutMode.Vertical};
        var small=new RadioButton{Text="Small"};var medium=new RadioButton{Text="Medium"};var large=new RadioButton{Text="Large"};
        var before=new Button{Text="Before"};var after=new Button{Text="After"};
        root.Children.Add(before);root.Children.Add(small);root.Children.Add(medium);root.Children.Add(large);root.Children.Add(after);
        LayoutEngine.Layout(root,new(300,400));
        Check(small.GetGroup().SequenceEqual([small,medium,large]),"Unnamed radios group with their unnamed siblings");
        var input=new InputManager{Root=root};
        var log=new List<string>();foreach(var r in new[]{small,medium,large})r.CheckedChanged+=()=>log.Add($"{r.Text}:{r.IsChecked}");

        // An unchecked group is a single Tab stop at its first member.
        input.Focus(before);Tap(input,Key.Tab);Check(input.FocusedWidget==small,"Tab enters an unchecked group at its first member");
        Tap(input,Key.Tab);Check(input.FocusedWidget==after,"The rest of the group is skipped");

        Click(input,new(10,medium.Bounds.Y+medium.ActualHeight/2));
        Check(medium.IsChecked&&!small.IsChecked&&input.FocusedWidget==medium,"Clicking checks and focuses");
        Click(input,new(10,medium.Bounds.Y+medium.ActualHeight/2));Check(medium.IsChecked,"Clicking a checked radio keeps it checked");
        large.IsChecked=true;Check(!medium.IsChecked&&log.SequenceEqual(["Medium:True","Medium:False","Large:True"]),"Programmatic checking unchecks peers before announcing itself");

        input.Focus(before);Tap(input,Key.Tab);Check(input.FocusedWidget==large,"Tab enters a checked group at the checked member");
        input.ProcessKey(new(Key.Down,true));Check(input.FocusedWidget==small&&small.IsChecked&&!large.IsChecked,"Arrow keys wrap, move focus, and check");
        input.ProcessKey(new(Key.Up,true));Check(input.FocusedWidget==large&&large.IsChecked,"Up/Left move backward");
        medium.IsEnabled=false;input.ProcessKey(new(Key.Left,true));Check(input.FocusedWidget==small&&small.IsChecked,"Arrow navigation skips disabled members");
        medium.IsEnabled=true;
        Tap(input,Key.Tab);Check(input.FocusedWidget==after,"Tab leaves the group after the checked member");
        input.ProcessKey(new(Key.Tab,true,KeyModifiers.Shift));Check(input.FocusedWidget==small,"Shift+Tab re-enters at the checked member");
        large.IsChecked=false;small.IsChecked=false;input.Focus(small);Tap(input,Key.Space);Check(small.IsChecked,"Space checks the focused radio");

        // Named groups span containers; unnamed siblings and other names stay independent.
        var form=new Container();var left=new Container();var right=new Container();form.Children.Add(left);form.Children.Add(right);
        var a=new RadioButton{GroupName="shipping"};var b=new RadioButton{GroupName="shipping"};var other=new RadioButton{GroupName="billing"};var loose=new RadioButton();
        left.Children.Add(a);right.Children.Add(b);right.Children.Add(other);right.Children.Add(loose);
        Check(a.GetGroup().SequenceEqual([a,b])&&loose.GetGroup().SequenceEqual([loose]),"Named groups are tree-wide and ordinal");
        a.IsChecked=true;other.IsChecked=true;loose.IsChecked=true;b.IsChecked=true;
        Check(!a.IsChecked&&b.IsChecked&&other.IsChecked&&loose.IsChecked,"Groups are independent");
        b.GroupName="";Check(b.GroupName is null,"Empty group names normalize to null");
        var detached=new RadioButton();detached.IsChecked=true;Check(detached.GetGroup().Count==1,"A parentless radio is its own group");
    }

    internal static void Pixels()
    {
        using var bitmap=new SKBitmap(120,40);using var surface=SKSurface.Create(bitmap.Info,bitmap.GetPixels(),bitmap.RowBytes)!;
        var row=new Container{Layout=LayoutMode.Horizontal,Background=Color.White};
        var check=new CheckBox{IsChecked=true,IndicatorSize=24,Padding=new(0)};var mixed=new CheckBox{IndicatorSize=24,Padding=new(0),Margin=new(8,0,0,0),CheckState=CheckState.Indeterminate};
        var radio=new RadioButton{IsChecked=true,IndicatorSize=24,Padding=new(0),Margin=new(8,0,0,0)};var off=new RadioButton{IndicatorSize=24,Padding=new(0),Margin=new(8,0,0,0)};
        row.Children.Add(check);row.Children.Add(mixed);row.Children.Add(radio);row.Children.Add(off);
        LayoutEngine.Layout(row,new(120,24));surface.Canvas.Clear(SKColors.Black);WidgetRenderer.Render(surface.Canvas,row);
        static bool Near(SKColor c,byte r,byte g,byte b)=>Math.Abs(c.Red-r)<=6&&Math.Abs(c.Green-g)<=6&&Math.Abs(c.Blue-b)<=6;
        Check(Near(bitmap.GetPixel(3,20),52,89,160),"Checked box fills with CheckedBackground");
        Check(Near(bitmap.GetPixel(10,17),255,255,255),"Check mark is drawn in MarkColor");
        Check(Near(bitmap.GetPixel(32+12,12),255,255,255)&&Near(bitmap.GetPixel(32+3,12),52,89,160),"Indeterminate draws a centered bar");
        Check(Near(bitmap.GetPixel(64+12,12),255,255,255)&&Near(bitmap.GetPixel(64+4,12),52,89,160),"Checked radio draws a dot inside the accent circle");
        Check(Near(bitmap.GetPixel(96+12,12),255,255,255)&&Near(bitmap.GetPixel(96,12),120,130,145),"Unchecked radio draws border and background");
        Check(Near(bitmap.GetPixel(96,0),255,255,255),"Radio corners outside the circle stay transparent over the container");
    }

    internal static void Accessibility()
    {
        SwealiumApplication.Run(new(){Width=300,Height=200},window=>
        {
            var root=new Container();var terms=new CheckBox{Text="Accept terms"};var mixed=new CheckBox{Text="Some",CheckState=CheckState.Indeterminate};
            var yes=new RadioButton{Text="Yes"};var no=new RadioButton{Text="No"};
            root.Children.Add(terms);root.Children.Add(mixed);root.Children.Add(yes);root.Children.Add(no);window.Content=root;
            var host=window.Accessibility;var nodes=host.CaptureSnapshot().Nodes;
            var termsNode=nodes.Single(n=>n.Name=="Accept terms");var yesNode=nodes.Single(n=>n.Name=="Yes");
            Check(termsNode.Role==AccessibilityRole.CheckBox&&yesNode.Role==AccessibilityRole.RadioButton,"Automatic check box and radio roles");
            Check(termsNode.Actions.HasFlag(AccessibilityActions.Invoke)&&!termsNode.State.HasFlag(AccessibilityState.Checked),"Unchecked state and invoke action");
            Check(nodes.Single(n=>n.Name=="Some").State.HasFlag(AccessibilityState.Mixed),"Indeterminate maps to Mixed");
            Check(host.TryPerform(new(termsNode.Id,AccessibilityAction.Invoke))&&terms.IsChecked,"Invoke toggles a check box");
            Check(host.TryPerform(new(yesNode.Id,AccessibilityAction.Invoke))&&yes.IsChecked&&!no.IsChecked,"Invoke selects a radio button");
            nodes=host.CaptureSnapshot().Nodes;
            Check(nodes.Single(n=>n.Id==termsNode.Id).State.HasFlag(AccessibilityState.Checked)&&nodes.Single(n=>n.Id==yesNode.Id).State.HasFlag(AccessibilityState.Checked),"Checked state is published");
            terms.IsEnabled=false;Check(!host.TryPerform(new(termsNode.Id,AccessibilityAction.Invoke))&&terms.IsChecked,"Disabled check boxes reject invoke");
            window.RequestClose();
        });
    }

    internal static void LayoutEnumValidation()
    {
        var container=new Container();
        Throws<ArgumentOutOfRangeException>(()=>container.Layout=(LayoutMode)42);
        Throws<ArgumentOutOfRangeException>(()=>container.HorizontalContentAlignment=(Alignment)42);
        Throws<ArgumentOutOfRangeException>(()=>container.VerticalContentAlignment=(Alignment)(-1));
        Throws<ArgumentOutOfRangeException>(()=>container.HorizontalAlignment=(Alignment)42);
        Throws<ArgumentOutOfRangeException>(()=>container.VerticalAlignment=(Alignment)42);
        container.HorizontalAlignment=null;container.VerticalAlignment=Alignment.Center;
        Check(container.Layout==LayoutMode.Vertical&&container.HorizontalAlignment is null&&container.VerticalAlignment==Alignment.Center,"Rejected values leave the previous state");
    }
}
