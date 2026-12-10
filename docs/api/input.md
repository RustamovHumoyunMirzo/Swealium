# Input API contracts

[Documentation index](../README.md) · [Complete signatures](reference.md) · [Routing guide](../input.md)

Namespace: Swealium.Input. Processing/routing is mutable and should stay on the UI thread.

Cursor/CursorKind, InputManager.DefaultCursor/CurrentCursor, widget inheritance, and custom cursor ownership are described in the [cursor reference](../cursors.md).

## InputManager

Sealed, public parameterless constructor. Each window exposes its own instance.

| Member | Result / contract |
| --- | --- |
| Root | Widget? get/set | Unparented unique input-tree root; replacement cancels existing interaction and releases previous root ownership |
| FocusedWidget | Widget? get | Current eligible widget focus |
| CapturedWidget | Widget? get | Automatically captured primary-press target |
| Modifiers | KeyModifiers get | Current routed keyboard modifier state, cleared by Cancel |
| HitTest(Point point) | Widget? | Topmost eligible hit in logical window coordinates; ensures known-root invalidated layout first |
| Focus(Widget? widget) | bool | true when focus request succeeds/no change; false for ineligible/detached/blocked targets; null clears |
| ProcessPointer(PointerEvent e) | void | Validates interaction, hover/capture, routes pointer event, and optionally synthesizes primary-release click |
| ProcessKey(KeyEvent e) | void | Routes to focused widget; default unhandled non-repeat Tab navigates |
| ProcessText(TextInputEvent e) | void | Routes only if focused widget opts into text input |
| Cancel() | void | Release capture, hover, and widget focus; cancels any drag and clears external drag state; sends direct cancel/leave notifications as needed |
| BeginDrag(source, data, allowedEffects = Copy\|Move, pointerId = null) | DragOperation | Starts an in-app drag; see [drag and drop](#drag-and-drop) |
| TryBeginDrag(source, data, allowedEffects, pointerId, out operation) | bool | Same, returning false instead of throwing when no drag can start |
| CurrentDrag | DragOperation? get | The in-app drag in progress |
| ProcessExternalDrag(kind, windowPosition, data = null) | void | Feeds a drag from another application |

Null event objects throw ArgumentNullException. Root assignment rejects an already-parented widget or a root owned by another input manager. HitTest may return null for no root/no hit/window policy blocking.

Window-owned managers suppress input while the window is hidden/minimized/closing/disposed or modal-blocked. Standalone managers have no native window guard; configure Root and run LayoutEngine.Layout yourself.

### Hit testing and capture

Eligibility excludes hidden, disabled, and IsHitTestVisible=false subtrees. The rounded ContainsPoint boundary clips descendants when ClipToBounds=true. Sibling order follows descending ZIndex with later insertion first for ties.

Primary Down captures its hit target and focuses the nearest focusable ancestor. Motion/Up routes to capture until primary release. Click is synthesized only if primary release hits the same target, is unhandled, and the target is still attached/eligible. Other buttons do not synthesize clicks.

Cancel goes directly to the captured widget; Enter/Leave go directly to each affected hover-path member. Bubbling input uses a snapshot of the source-to-parent path.

### Focus and navigation

Eligible focus requires attachment, effective IsVisible/IsEnabled, and IsFocusable. IsHitTestVisible is a pointer policy, not focus eligibility. Default Tab order is depth-first insertion order, independent of ZIndex. Shift reverses it; navigation wraps.

Focus removal updates IsFocused and calls the widget's focus hook/event. Changing Root cancels all interaction. Removed/disabled/invisible targets are invalidated during subsequent processing/render validation.

## Drag and drop

Guide: [drag and drop](../drag-and-drop.md).

**Targets.** Widget.AllowDrop (bool, default false) opts a widget in. While a drag moves, the target is the nearest AllowDrop ancestor-or-self of the hit widget whose effective eligibility allows input. DragEvents are delivered only to that target (no bubbling): protected virtual OnDragInput first, then the DragInput event. Enter precedes Over when the target changes; the old target receives Leave first. Over is repeated on every move and when a modifier key changes during an in-app drag.

**DragEvent** (sealed, InputEvent): Kind (DragEventKind Enter/Over/Leave/Drop), WindowPosition, local Position, Data, AllowedEffects, Effect, Modifiers, nullable PointerId (null for external drags), nullable DragSource (null for external drags), IsExternal. Effect is pre-set to the preferred allowed effect — Copy if Control is held and Copy is allowed, otherwise Move, Copy, then Link — and the handler may set it to None or exactly one allowed flag; other values throw ArgumentOutOfRangeException. The value after Enter/Over is the target's acceptance; Drop is delivered only when it is not None (otherwise the target receives Leave). The Effect after the Drop handler becomes DragOperation.Result. Effect is None and ignored for Leave.

**DragDropEffects** flags: None=0, Copy=1, Move=2, Link=4, All=7. **DragData** (sealed, immutable): Text, Files (never null, defensively copied, null entries rejected), Value (any in-process object), SourceApplication, HasText, HasFiles, IsEmpty, TryGetValue&lt;T&gt;(out T).

**In-app drags.** BeginDrag requires a non-empty subset of All, no active drag, an attached source whose input is available, and a pointer whose primary button/contact is pressed — the given pointerId, else the pressed pointer captured by the source, else a primary pressed pointer. It throws InvalidOperationException otherwise (TryBeginDrag and Widget.TryBeginDrag return false; null arguments and invalid effects still throw). Starting cancels that pointer's capture (the captured widget receives Cancel, so no click is synthesized) and immediately evaluates the target under the pointer. Until completion, every event of that pointer drives the drag: Move updates hover and target, primary Up drops, Leave sends Leave and clears the target. Escape key-down (marked handled), DragOperation.Cancel(), CancelPointer for that pointer, Cancel(), and Root replacement abort with Result None. For mouse drags, CurrentCursor reflects the accepted effect: Copy, Grabbing (Move), Alias (Link), or NoDrop.

**DragOperation** (sealed): Source, Data, AllowedEffects, PointerId, Position (window), Target, Effect (current acceptance), IsCompleted, Result, Completed (Action&lt;DragOperation&gt;, raised once), Cancel() (no-op once completed).

**External drags.** ProcessExternalDrag validates the kind and a finite position; Drop requires non-null data. Enter/Over update the target with an empty payload and AllowedEffects=Copy; Leave clears it; Drop re-evaluates the target at the position, then delivers Drop to an accepting target or Leave to a refusing one. Input that the window cannot currently process clears external state. SwealiumWindow translates SDL drop events: DROP_BEGIN starts a session, DROP_POSITION sends Enter/Over, DROP_FILE and DROP_TEXT accumulate (multiple text items join with a newline), and DROP_COMPLETE sends Drop when content arrived or Leave otherwise. Modal-blocked windows discard drops.

## InputEvent

Abstract base with protected constructor.

| Property | Access | Contract |
| --- | --- | --- |
| Source | get Widget? | Original target set during dispatch |
| CurrentTarget | get Widget? | Widget currently receiving the event |
| Handled | get/set bool, false initially | Stop later bubbling/default processing where applicable |

Source/CurrentTarget setters are internal. Fresh events begin untargeted. Reusing an event is discouraged because routing mutates its fields.

## PointerEvent

Constructor: PointerEvent(PointerEventKind kind, Point position, PointerButton button = None, Point wheelDelta = default, KeyModifiers? modifiers = null). Null uses InputManager's current modifier state when routed; explicit None overrides it for that event.

| Property | Meaning |
| --- | --- |
| Kind | Move, Down, Up, Wheel, Enter, Leave, or Cancel |
| WindowPosition | Original supplied logical window position |
| Position | CurrentTarget-local position during routing; initially the supplied position |
| Button | Changed pointer button, or None |
| WheelDelta | Scroll amounts; SDL's flipped direction is normalized by native decoding |
| Modifiers | Event modifier state; native pointer decoding combines tracked key transitions with native modifier state |

Properties are read-only to callers. The constructor also accepts optional pointerId, pressure, isPrimary, isEraser, tiltX, and tiltY. PointerId, DeviceKind, Pressure, IsPrimary, IsEraser, TiltX/TiltY, and Buttons describe the contact. See [multiple-pointer contracts](../multiple-pointers.md) for defaults, native decoding, capture, and lifetime.

PointerButton values: None, Primary, Middle, Secondary, Back, Forward. Native unknown buttons map to None.

## KeyEvent

Constructor: KeyEvent(Key key, bool isDown, KeyModifiers modifiers = None, bool isRepeat = false). Read-only Key/IsDown/Modifiers/IsRepeat describe one physical keyboard transition/repeat.

Character keys use physical identity; navigation also recognizes logical Home/End/arrows/Page keys from remapping and NumLock-off keypad navigation. NumLock-on keypad digits remain text input instead of navigation. Supported named groups are A–Z, D1–D9/D0, Enter/Escape/Backspace/Tab/Space, arrows, Home/End/PageUp/PageDown/Insert/Delete, F1–F12, and left/right Shift/Control/Alt/Super. Other native scancodes map to Unknown. See the generated [Key enum](reference.md#swealium-input-key) for every name/value.

KeyModifiers is a flags enum: None=0, Shift=1, Control=2, Alt=4, Super=8, CapsLock=16, NumLock=32. Left/right native modifiers collapse to their corresponding combined Swealium flag.

InputManager.Modifiers exposes current routed keyboard modifiers. ProcessKey merges event snapshots with held left/right modifier transitions, so custom hosts can send Shift down, a navigation key, then Shift up without repeating flags on each key. Cancel clears held state. InputManager may enrich a KeyEvent's Modifiers during routing; properties remain read-only to public callers.

## TextInputEvent

Constructor: TextInputEvent(string text). Read-only Text contains committed Unicode text. Native decoding copies the UTF-8 payload into a managed string before polling another event. The constructor itself is a simple data carrier and does not sanitize arbitrary manually supplied strings.

A focused widget must set AcceptsTextInput=true. Native text-service activation and TextInputArea placement are synchronized with that opt-in. CompositionInput/CandidatesInput, TextCompositionEvent/TextCandidatesEvent, and InputManager.ProcessComposition/ProcessCandidates supply preedit/candidate routing; see [text contracts](text.md) for ranges, validation, ownership, and editor behavior.


## Contact snapshots and capture

`Pointers` returns read-only PointerInfo snapshots; `GetPointer(PointerId)` returns one or null. `GetCapturedWidget(PointerId)` queries per-contact capture. `CapturePointer(PointerId, Widget)` and `ReleasePointerCapture(PointerId)` manage capture; `CancelPointer(PointerId)` cancels a contact. `PointerCaptureChanged` publishes PointerCaptureChangedEvent with identity, previous, and current widget. CapturedWidget remains a compatibility view of the mouse or primary contact.

PointerEvent adds optional int clickCount=0 and read-only ClickCount. Negative values throw ArgumentOutOfRangeException. SDL mouse button events supply their native click count; zero leaves repeated-click tracking to the attached TextEditor. Other hosts can provide counts explicitly.

InputManager.TextSelection is a get-only SharedTextSelection owned by that manager. Selectable Text widgets share its cross-widget range and copy buffer; editable models remain separate. See [shared selection contracts](text.md#sharedtextselection-and-textselectionpart).

PointerEvent.RemainingWheelDelta is a read-only normalized Point initialized from WheelDelta and reduced by scroll recipients. WheelDelta retains its original value. ScrollContainer Chain passes the remainder along the input route. See [overscroll contracts](../transforms-and-overscroll.md#overscroll-behavior).

Widget.ConsumePointer aliases IsHitTestVisible and defaults true. Ghost subtrees are skipped by hit testing; existing captures cancel during validation and manual capture is rejected for ghosts or descendants of ghosts. Normal ancestor bubbling still uses Handled independently. See [pointer consumption](../pointers-and-outlines.md#consumepointer).
