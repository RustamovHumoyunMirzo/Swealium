using System.Runtime.InteropServices;
using Swealium.Graphics;
using Swealium.Input;
using Swealium.Native;
namespace Swealium;

public partial class SwealiumWindow
{
    private readonly List<string> dropFiles = [];
    private string? dropText, dropSource;
    private Point dropPosition;
    private bool dropActive;

    /// <summary>Translates SDL drop events (begin, position, file, text, complete) into InputManager external drags.</summary>
    private void HandleExternalDrop(Sdl.Event e)
    {
        switch (e.Type)
        {
            case 0x1002: // begin
                ResetExternalDrop();
                dropActive = true;
                dropSource = Marshal.PtrToStringUTF8(e.DropSource);
                break;
            case 0x1004: // position
                if (!float.IsFinite(e.DropX) || !float.IsFinite(e.DropY)) break;
                dropPosition = new(e.DropX, e.DropY);
                Input.ProcessExternalDrag(dropActive ? DragEventKind.Over : DragEventKind.Enter, dropPosition);
                dropActive = true;
                break;
            case 0x1000: // file
            case 0x1001: // text
                dropActive = true;
                if (float.IsFinite(e.DropX) && float.IsFinite(e.DropY) && (e.DropX != 0 || e.DropY != 0)) dropPosition = new(e.DropX, e.DropY);
                dropSource ??= Marshal.PtrToStringUTF8(e.DropSource);
                if (Marshal.PtrToStringUTF8(e.DropData) is { } value)
                {
                    if (e.Type == 0x1000) dropFiles.Add(value);
                    else dropText = dropText is null ? value : dropText + "\n" + value;
                }
                break;
            case 0x1003: // complete
                if (dropFiles.Count > 0 || dropText is not null)
                    Input.ProcessExternalDrag(DragEventKind.Drop, dropPosition, new DragData { Files = dropFiles.ToArray(), Text = dropText, SourceApplication = dropSource });
                else
                    Input.ProcessExternalDrag(DragEventKind.Leave, dropPosition);
                ResetExternalDrop();
                break;
        }
    }
    private void ResetExternalDrop()
    {
        if (dropActive && !disposed) Input.ProcessExternalDrag(DragEventKind.Leave, dropPosition);
        dropFiles.Clear(); dropText = dropSource = null; dropPosition = default; dropActive = false;
    }
}
