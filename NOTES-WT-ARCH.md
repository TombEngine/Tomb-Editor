# NOTES-WT-ARCH

Item WT-ARCH of docs/god-files.md: research into the best structure for WadTool (hub, wads, item editors, commands,
services, lifetimes), compared with Tomb Editor and TombIDE, with a recommendation. Documents only.

## What was built

- `docs/wadtool-architecture.md` (new): the design document for the owner.
  - Section 1, WadTool as it is: the tool object by slice with its 457 member uses in 43 files, the 13 hub
    subscriptions and what they show (editor signals on the program hub, one editor undo stack cleared by hand,
    messages shown by every window, editors that read the destination instead of their wad, a message sent from a
    thread without a synchronization context); `WadActions` by family with callers and the dialog-free twin of each in
    `WadTool/Operations`; the commands, the shell and the cores; the editors (working copy, commit, undo, nested mesh
    editor modes); how agents address wads; composition, startup and shutdown; undo.
  - Section 2: what of Tomb Editor's target (level session, services, messenger rules, facades, three layers,
    ratchets, Core project) and of TombIDE's (sessions, messenger, containers per session, layering, startup and
    shutdown) fits WadTool and what does not, with the reason.
  - Section 3: options A (Tomb Editor's shape, one workspace session), B (wads as documents, a list), C (minimal, no
    sessions) and D (a session per open wad in two role slots, a session per open editor by target kind), each with
    lifetimes and disposal, moving items, undo, agent addressing, the cost of more wads or several editors later,
    migration and risk, and a comparison table.
  - Section 4, the recommendation (D): where each member of the tool object goes, the rules (scope kinds checked,
    messenger rules, entry points, cores and prompts, pure wad logic), what is shared with Tomb Editor and the
    workbench and what differs, lifetimes and the tests that create and dispose scopes without windows, the slices
    WT-GOD-0 to WT-GOD-7 that replace the earlier WT-GOD-1 sketch, the ratchets to add, and six open questions.
- `docs/god-files.md` section 9: now a short summary that points at the new document.

No commands, no code, no tests: the item is research only.

## Findings outside the design

- `WadActions.ExportMesh` (`WadTool/WadActions.cs:1094-1106`) reports a failed export with `tool.SendMessage` from a
  `new Thread`. `WadToolClass.RaiseEvent` sends through `SynchronizationContext.Current`, which is null on that
  thread, so the report throws a NullReferenceException on a background thread, which ends the process; an exception
  of the exporter itself is not caught there either. Not fixed here (documents only); it is worth its own small fix.
- Dead code that WT-GOD-0 removes: `WadActions.UpdateBoneAbsolutePositions` (no caller), the test-only
  `ImportModelAsStaticMesh`, `ConvertSelectedObjectUVMapping`, `ConvertSelectedObjectLighting`,
  `ConsolidateSelectedObjectTextures`, and the members `SelectedObjectEdited`, `AnimatedTexturesChanged()` and
  `ReferenceLevelChanged()` of the tool object.
- Duplicates listed for the slices, not merged here: the interactive copy `WadActions.CopyObject` and
  `WadObjectCopy.Plan` implement the same slot rules; `WadActions.LoadWad`/`SaveWad`/`CreateNewWad` and
  `WadFileService` load, save and install a wad twice; the messenger registration exists in Tomb Editor
  (`AddTombEditorMessenger`) and TombIDE (`AddTombIdeMessenger`) and WadTool would add a third; Tomb Editor's
  `INotificationService` does the job WadTool needs but sits in `TombEditor.Core` with `PopupType` in `TombLib`.

## Library candidates (IDEKit)

None. The Toolkit undo tracker already offers what the design needs (keyed histories, an active history that follows
the focus, `RecordSpanning` for one step over several histories).

## Not verified

- No build was run: the change is two Markdown files, and the lane was asked not to build the whole solution because
  disk is tight. The code is that of the base commit.
- Line numbers and counts were taken with `grep` on the base commit; they are rough where the document says so.
- The design is not prototyped: no spike was needed to answer a question (the container behaviours it relies on,
  sibling scopes from one root and keyed scoped services, are documented behaviour of Microsoft.Extensions.DependencyInjection).

## Check by hand on Windows

Nothing: no code changed. The owner reads `docs/wadtool-architecture.md` and answers the open questions of its section
4.7 before WT-GOD-1 starts.

## Left out

- The WadTool settings store (`WadTool/Settings`) and its relation to the settings framework of `TombLib.Workbench`:
  a separate concern from the lifetimes studied here.
- SoundTool, which has the same small-tool shape; the shared session plumbing of the recommendation would serve it
  if it ever needs a session.
