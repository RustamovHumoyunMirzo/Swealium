using System.Runtime.InteropServices;
using Swealium;
using Swealium.Graphics;
using Swealium.Input;
using Swealium.Native;
using Swealium.UI;
namespace Swealium.Tests;

internal static class DragDropTests
{
    private static void Check(bool value,string message){if(!value)throw new InvalidOperationException(message);}
    private static void Throws<T>(Action action)where T:Exception{try{action();}catch(T){return;}throw new InvalidOperationException($"Expected {typeof(T).Name}");}
    private sealed class Box:Widget{public override void Draw(DrawingContext context){}}
    private static PointerEvent Mouse(PointerEventKind kind,Point at,KeyModifiers? modifiers=null)=>new(kind,at,kind is PointerEventKind.Down or PointerEventKind.Up?PointerButton.Primary:PointerButton.None,modifiers:modifiers);

    private sealed class Fixture
    {
        internal readonly Container Root=new(){Layout=LayoutMode.Absolute};
        internal readonly Button Source=new(){X=0,Y=0,Width=50,Height=50,Text="Drag"};
        internal readonly Box Accepting=new(){X=100,Y=0,Width=80,Height=80,AllowDrop=true};
        internal readonly Container Rejecting=new(){X=200,Y=0,Width=80,Height=80,AllowDrop=true,Layout=LayoutMode.Absolute};
        internal readonly Box Child=new(){X=10,Y=10,Width=20,Height=20};
        internal readonly InputManager Input;
        internal readonly List<string> Log=[];
        internal Fixture()
        {
            Rejecting.Children.Add(Child);
            Root.Children.Add(Source);Root.Children.Add(Accepting);Root.Children.Add(Rejecting);
            LayoutEngine.Layout(Root,new(400,200));Input=new(){Root=Root};
            Accepting.DragInput+=e=>Log.Add($"A:{e.Kind}:{e.Effect}:{e.Position.X:0},{e.Position.Y:0}");
            Rejecting.DragInput+=e=>{Log.Add($"R:{e.Kind}");if(e.Kind!=DragEventKind.Leave)e.Effect=DragDropEffects.None;};
        }
    }

    internal static void InApp()
    {
        var f=new Fixture();var data=new DragData{Value=42,Text="forty-two"};
        int clicks=0,cancels=0;f.Source.Click+=()=>clicks++;f.Source.PointerInput+=e=>{if(e.Kind==PointerEventKind.Cancel)cancels++;};
        DragOperation? op=null;DragOperation? completed=null;
        f.Source.PointerInput+=e=>{if(e.Kind==PointerEventKind.Move&&e.Buttons.HasFlag(PointerButtons.Primary)&&f.Input.CurrentDrag is null){op=f.Input.BeginDrag(f.Source,data);op.Completed+=o=>completed=o;}};

        Throws<InvalidOperationException>(()=>f.Input.BeginDrag(f.Source,data));
        f.Input.ProcessPointer(Mouse(PointerEventKind.Down,new(10,10)));
        f.Input.ProcessPointer(Mouse(PointerEventKind.Move,new(20,10)));
        Check(op is not null&&f.Input.CurrentDrag==op&&cancels==1&&!f.Source.IsPressed,"BeginDrag cancels the source's capture and press");
        Check(op!.Source==f.Source&&op.AllowedEffects==(DragDropEffects.Copy|DragDropEffects.Move)&&op.Target is null,"Operation reports its source and allowed effects");
        Check(f.Input.CurrentCursor==Cursor.NoDrop,"No accepting target shows the no-drop cursor");
        Throws<InvalidOperationException>(()=>f.Input.BeginDrag(f.Source,data));

        f.Input.ProcessPointer(Mouse(PointerEventKind.Move,new(110,20)));
        Check(f.Log.SequenceEqual(["A:Enter:Move:10,20","A:Over:Move:10,20"]),"Enter then Over with local coordinates and the preferred Move effect: "+string.Join(" ",f.Log));
        Check(op.Target==f.Accepting&&op.Effect==DragDropEffects.Move&&f.Input.CurrentCursor==Cursor.Grabbing,"Move shows the grabbing cursor");
        f.Input.ProcessKey(new(Key.LeftControl,true));
        Check(op.Effect==DragDropEffects.Copy&&f.Log[^1]=="A:Over:Copy:10,20"&&f.Input.CurrentCursor==Cursor.Copy,"Pressing Control re-evaluates the target and prefers Copy");
        f.Input.ProcessKey(new(Key.LeftControl,false));f.Log.Clear();

        f.Input.ProcessPointer(Mouse(PointerEventKind.Move,new(215,15)));
        Check(f.Log.SequenceEqual(["A:Leave:None:115,15","R:Enter","R:Over"]),"Leaving one target before entering the next (hit on a child resolves to its AllowDrop parent): "+string.Join(" ",f.Log));
        Check(op.Target==f.Rejecting&&op.Effect==DragDropEffects.None&&f.Input.CurrentCursor==Cursor.NoDrop,"A rejecting target leaves Effect None");
        f.Log.Clear();
        f.Input.ProcessPointer(Mouse(PointerEventKind.Up,new(215,15)));
        Check(f.Log.SequenceEqual(["R:Over","R:Leave"])&&completed==op&&op.IsCompleted&&op.Result==DragDropEffects.None,"Releasing over a rejecting target sends Leave and completes with None");
        Check(clicks==0&&f.Input.CurrentDrag is null&&f.Input.CurrentCursor!=Cursor.NoDrop,"No click follows a drag and the cursor resets");

        // Second drag: drop on the accepting target, which picks Copy explicitly.
        f.Log.Clear();completed=null;op=null;DragEvent? dropped=null;
        Action<DragEvent> accept=e=>{if(e.Kind==DragEventKind.Drop){dropped=e;e.Effect=DragDropEffects.Copy;}};f.Accepting.DragInput+=accept;
        f.Input.ProcessPointer(Mouse(PointerEventKind.Down,new(10,10)));f.Input.ProcessPointer(Mouse(PointerEventKind.Move,new(20,10)));
        f.Input.ProcessPointer(Mouse(PointerEventKind.Move,new(150,60)));f.Input.ProcessPointer(Mouse(PointerEventKind.Up,new(150,60)));
        Check(dropped is {Kind:DragEventKind.Drop,IsExternal:false}&&dropped.DragSource==f.Source&&dropped.Data.TryGetValue<int>(out int value)&&value==42&&dropped.Data.Text=="forty-two","Drop delivers the in-app payload and source");
        Check(dropped!.Position==new Point(50,60)&&dropped.PointerId==PointerId.Mouse,"Drop reports local position and pointer");
        Check(op!.Result==DragDropEffects.Copy&&completed==op,"The drop handler's effect becomes the result");
        Throws<ArgumentOutOfRangeException>(()=>dropped.Effect=DragDropEffects.Link);Throws<ArgumentOutOfRangeException>(()=>dropped.Effect=DragDropEffects.Copy|DragDropEffects.Move);
        f.Accepting.DragInput-=accept;

        // Escape, explicit Cancel and pointer cancellation all abort with Leave.
        foreach(var abort in new Action[]{()=>f.Input.ProcessKey(new(Key.Escape,true)),()=>op!.Cancel(),()=>f.Input.CancelPointer(PointerId.Mouse),()=>f.Input.Cancel()})
        {
            f.Log.Clear();op=null;completed=null;
            f.Input.ProcessPointer(Mouse(PointerEventKind.Down,new(10,10)));f.Input.ProcessPointer(Mouse(PointerEventKind.Move,new(20,10)));f.Input.ProcessPointer(Mouse(PointerEventKind.Move,new(120,10)));
            abort();
            Check(op!.IsCompleted&&op.Result==DragDropEffects.None&&f.Log[^1].StartsWith("A:Leave")&&f.Input.CurrentDrag is null,"Abort sends Leave and completes with None");
            f.Input.ProcessPointer(Mouse(PointerEventKind.Up,new(120,10)));
        }
        op.Cancel();Check(op.Result==DragDropEffects.None,"Cancel after completion is a no-op");

        // Touch drags use the contact that pressed and drop on release.
        f.Log.Clear();var finger=new PointerId(PointerDeviceKind.Touch,5,1);DragOperation? touchOp=null;
        var touchSource=new Box{X=0,Y=100,Width=50,Height=50};f.Root.Children.Add(touchSource);LayoutEngine.Layout(f.Root,new(400,200));
        touchSource.PointerInput+=e=>{if(e.Kind==PointerEventKind.Move&&f.Input.CurrentDrag is null)touchOp=f.Input.BeginDrag(touchSource,new DragData{Text="t"},DragDropEffects.Copy);};
        f.Input.ProcessPointer(new(PointerEventKind.Down,new(10,110),PointerButton.Primary,pointerId:finger));
        f.Input.ProcessPointer(new(PointerEventKind.Move,new(20,110),pointerId:finger));
        f.Input.ProcessPointer(new(PointerEventKind.Move,new(120,20),pointerId:finger));
        Check(touchOp!.PointerId==finger&&touchOp.Effect==DragDropEffects.Copy&&f.Input.CurrentCursor!=Cursor.Copy,"Touch drags negotiate effects without changing the mouse cursor");
        f.Input.ProcessPointer(new(PointerEventKind.Up,new(120,20),PointerButton.Primary,pointerId:finger));
        Check(touchOp.Result==DragDropEffects.Copy&&f.Input.GetPointer(finger) is null,"Touch release drops and retires the contact");

        Throws<ArgumentOutOfRangeException>(()=>f.Input.BeginDrag(f.Source,data,DragDropEffects.None));
        Throws<ArgumentNullException>(()=>f.Input.BeginDrag(f.Source,null!));
    }

    internal static void External()
    {
        var f=new Fixture();DragEvent? last=null;f.Accepting.DragInput+=e=>last=e;
        f.Input.ProcessExternalDrag(DragEventKind.Over,new(120,30));
        Check(f.Log.SequenceEqual(["A:Enter:Copy:20,30","A:Over:Copy:20,30"])&&last!.IsExternal&&last.Data.IsEmpty&&last.PointerId is null,"External hover delivers Copy with an empty pending payload");
        f.Input.ProcessExternalDrag(DragEventKind.Over,new(350,150));
        Check(f.Log[^1].StartsWith("A:Leave"),"Moving off the target sends Leave");
        f.Log.Clear();
        f.Input.ProcessExternalDrag(DragEventKind.Drop,new(130,40),new DragData{Files=["/tmp/a.txt","/tmp/b.png"],SourceApplication="files"});
        Check(f.Log.SequenceEqual(["A:Enter:Copy:30,40","A:Over:Copy:30,40","A:Drop:Copy:30,40"]),"A drop without prior hover still enters, overs and drops");
        Check(last!.Data.Files.SequenceEqual(["/tmp/a.txt","/tmp/b.png"])&&last.Data.HasFiles&&!last.Data.HasText&&last.Data.SourceApplication=="files","Files arrive with the drop");
        f.Log.Clear();f.Input.ProcessExternalDrag(DragEventKind.Drop,new(220,20),new DragData{Text="x"});
        Check(f.Log.SequenceEqual(["R:Enter","R:Over","R:Leave"]),"A rejecting target receives Leave instead of Drop");
        f.Log.Clear();f.Input.ProcessExternalDrag(DragEventKind.Enter,new(120,30));f.Input.ProcessExternalDrag(DragEventKind.Leave,default);
        Check(f.Log[^1].StartsWith("A:Leave"),"Explicit Leave clears the target");
        f.Accepting.IsEnabled=false;f.Log.Clear();f.Input.ProcessExternalDrag(DragEventKind.Over,new(120,30));Check(f.Log.Count==0,"Disabled widgets are not drop targets");
        Throws<ArgumentNullException>(()=>f.Input.ProcessExternalDrag(DragEventKind.Drop,default));
        Throws<ArgumentOutOfRangeException>(()=>f.Input.ProcessExternalDrag((DragEventKind)9,default));
        Throws<ArgumentOutOfRangeException>(()=>f.Input.ProcessExternalDrag(DragEventKind.Over,new(float.NaN,0)));
        Throws<ArgumentNullException>(()=>new DragData{Files=null!});Throws<ArgumentException>(()=>new DragData{Files=[null!]});
        var source=new[]{"a"};var copy=new DragData{Files=source};source[0]="b";Check(copy.Files[0]=="a"&&!copy.TryGetValue<string>(out _),"DragData copies file lists");
    }

    private static Sdl.Event Drop(uint type,uint window,float x,float y,nint data=0,nint source=0)
    {
        var e=new Sdl.Event{Type=type,WindowId=window,DropX=x,DropY=y};
        if(IntPtr.Size==8){e.DropSource64=source;e.DropData64=data;}else{e.DropSource32=source;e.DropData32=data;}
        e.DropX=x;e.DropY=y;return e;
    }
    internal static void NativeDrops()
    {
        SwealiumApplication.Run(new(){Width=300,Height=200},window=>
        {
            var root=new Container{AllowDrop=true};var log=new List<DragEvent>();root.DragInput+=log.Add;window.Content=root;
            nint file=Marshal.StringToCoTaskMemUTF8("/home/user/photo.png"),second=Marshal.StringToCoTaskMemUTF8("C:\\notes.txt"),app=Marshal.StringToCoTaskMemUTF8("explorer"),text=Marshal.StringToCoTaskMemUTF8("dragged text");
            try
            {
                window.HandleSdlEvent(Drop(0x1002,window.Id,0,0,source:app));
                window.HandleSdlEvent(Drop(0x1004,window.Id,40,50));window.HandleSdlEvent(Drop(0x1004,window.Id,60,70));
                Check(log.Select(e=>e.Kind).SequenceEqual([DragEventKind.Enter,DragEventKind.Over,DragEventKind.Over])&&log[^1].Position==new Point(60,70),"SDL drop positions drive Enter/Over");
                window.HandleSdlEvent(Drop(0x1000,window.Id,60,70,file));window.HandleSdlEvent(Drop(0x1000,window.Id,60,70,second));
                window.HandleSdlEvent(Drop(0x1003,window.Id,0,0));
                var drop=log[^1];
                Check(drop.Kind==DragEventKind.Drop&&drop.Data.Files.SequenceEqual(["/home/user/photo.png","C:\\notes.txt"])&&drop.Data.SourceApplication=="explorer"&&drop.Position==new Point(60,70),"SDL file events accumulate into one Drop");
                log.Clear();
                window.HandleSdlEvent(Drop(0x1002,window.Id,0,0));window.HandleSdlEvent(Drop(0x1001,window.Id,10,20,text));window.HandleSdlEvent(Drop(0x1003,window.Id,0,0));
                Check(log[^1] is {Kind:DragEventKind.Drop}&&log[^1].Data.Text=="dragged text"&&log[^1].Position==new Point(10,20),"SDL text drops deliver Text");
                log.Clear();
                window.HandleSdlEvent(Drop(0x1002,window.Id,0,0));window.HandleSdlEvent(Drop(0x1004,window.Id,5,5));window.HandleSdlEvent(Drop(0x1003,window.Id,0,0));
                Check(log.Select(e=>e.Kind).SequenceEqual([DragEventKind.Enter,DragEventKind.Over,DragEventKind.Leave]),"A completed drag without content is a Leave");
                var dialog=window.ShowDialog(new(){Width=100,Height=80});log.Clear();
                window.HandleSdlEvent(Drop(0x1004,window.Id,5,5));Check(log.Count==0,"Modal-blocked windows ignore drops");
                dialog.CloseDialog(DialogResult.Ok);
            }
            finally{Marshal.FreeCoTaskMem(file);Marshal.FreeCoTaskMem(second);Marshal.FreeCoTaskMem(app);Marshal.FreeCoTaskMem(text);}
            window.RequestClose();
        });
    }

    internal static void Mobile()
    {
        Check(SwealiumApplication.OrientationHint(DisplayOrientations.All)=="LandscapeLeft LandscapeRight Portrait PortraitUpsideDown"&&SwealiumApplication.OrientationHint(DisplayOrientations.Portrait)=="Portrait","Orientation flags map to SDL hint names");
        Check(!SwealiumApplication.IsMobile,"Desktop test host is not mobile");
        var seen=new List<ApplicationLifecycle>();void Record(ApplicationLifecycle change)=>seen.Add(change);
        SwealiumApplication.LifecycleChanged+=Record;
        try
        {
            SwealiumApplication.Run(new(){Width=320,Height=240,Orientations=DisplayOrientations.Landscape},window=>
            {
                Check(window.SafeArea==new Rect(0,0,window.ClientSize.Width,window.ClientSize.Height)&&window.SafeAreaInsets==new Thickness(0),"Desktop safe area is the full client area");
                Check(!window.IsScreenKeyboardShown,"No on-screen keyboard on the headless desktop");
                int safe=0;window.SafeAreaChanged+=()=>safe++;window.HandleSdlEvent(new Sdl.Event{Type=0x215,WindowId=window.Id});Check(safe==1,"Safe-area changes are raised");
                var root=new Container();var focus=new TextBox();root.Children.Add(focus);window.Content=root;window.Input.Focus(focus);
                var keys=new List<Key>();focus.KeyboardInput+=e=>keys.Add(e.Key);
                window.HandleSdlEvent(new Sdl.Event{Type=0x300,WindowId=window.Id,ScanCode=282});window.HandleSdlEvent(new Sdl.Event{Type=0x301,WindowId=window.Id,ScanCode=282});
                Check(keys.SequenceEqual([Key.Back,Key.Back])&&!window.IsCloseRequested,"Back is routed as Key.Back and does not close a desktop window");
                SwealiumApplication.SimulateLifecycle(0x103);Check(SwealiumApplication.IsInBackground,"Entering background suspends rendering");
                window.Render();
                SwealiumApplication.SimulateLifecycle(0x104);SwealiumApplication.SimulateLifecycle(0x105);Check(SwealiumApplication.IsInBackground,"Still background until the app is interactive");
                SwealiumApplication.SimulateLifecycle(0x106);SwealiumApplication.SimulateLifecycle(0x102);
                Check(!SwealiumApplication.IsInBackground&&seen.SequenceEqual([ApplicationLifecycle.EnteringBackground,ApplicationLifecycle.EnteredBackground,ApplicationLifecycle.EnteringForeground,ApplicationLifecycle.EnteredForeground,ApplicationLifecycle.LowMemory]),"Lifecycle events arrive in order");
                Throws<ArgumentOutOfRangeException>(()=>window.CreateChild(new(){Orientations=(DisplayOrientations)64}));
                window.RequestClose();
            });
        }
        finally{SwealiumApplication.LifecycleChanged-=Record;}
        Check(!SwealiumApplication.IsInBackground,"Run resets the background gate");
    }
}
