# NOTES-WT-GOD-4

Slice WT-GOD-4 of docs/wadtool-architecture.md (section 4.5, marked done there): `WadActions` is split into the cores
of `WadTool/Operations` and the prompts of the windows that ask, and `WadTool/WadActions.cs` is deleted. No agent
command was added or changed; `docs/agents/wadtool-commands.md` is current (`Tools/AgentReference --check` reports
every file current).

## What was built

Commits, in order (base `c1edc0f32`):

1. **Move the editor launchers of WadTool into EditorLaunch** (move only). `EditObject`, `EditLuaProperties`,
   `EditSkeleton` and `ShowMeshEditor` moved verbatim into `WadTool/Features/Dialogs/EditorLaunch.cs` (static class
   `EditorLaunch`); the shell and `WadToolDialogs.ShowMeshEditor` call them. `EditLuaProperties` went with the three
   that the slice names because it is the same kind of launcher and had no other home; WT-GOD-5 redesigns all four.
2. **Move the dialog-free parts of WadActions into the operations.** `WadPlaceholderMesh.Create` (the old
   `CreateFakeMesh`), `WadEngineConversion.ToTombEngine(wad, referenceWadPath)` (the conversion without its save),
   `WadAnimationFiles.WriteXml` and `ReadTrw`.
3. **Split WadActions into the file and content services and the prompts** (the main change):
   - Files: `WadFileService` takes the workspace and the settings session, no tool object. `CreateNew`,
     `CreateUntitled` (the start-up wad, which stays unsaved), `Open` and `Save` (agents), and for the window
     `Read(path, loadQuestions)`, `Install(area, wad, path)`, `Write(wad, path)` and `Replace(area, wad)`. `Write` is
     the one save core: it writes, reads a wad without a file back as the destination, marks it saved and lists a
     file other than the wad's own among the recent wads. `wad.save` checks its path and calls it; Save, Save As and
     the conversion of the window ask for the path, call it and report a failure.
     `Replace` is the one home of the rule that a destination replaced by another wad is marked unsaved: the tool
     object's `DestinationWad`/`SourceWad` setters forward to it, and `MainWindow.ShowInitialState` calls
     `CreateUntitled`. The loaders mark the destination saved after it, so the messages come in the order they came
     before (unsaved, then saved), which the Save As latch of the shell reads.
   - The shell (`WadToolShell`) asks through `IWadFilePrompts` (save the changes, pick a wad to open or to save, the
     game version of a new wad, the reference project, the questions of a legacy load) and then calls the file
     service: `NewWad`, `OpenDestination`, `OpenSource`, `Load(area, path)` (the old `LoadWad`, also used by
     `Program` for the start-up argument), `Save`, `ConvertToTombEngine`, `LoadReference`. Messages are the old ones.
   - Slots and copies: the shell asks through `IWadObjectPrompts` (slot, occupied slot, Lara of an older game,
     missing reference Lara, delete confirmation). `CopyQuestions.AskSlots` is the question logic of the old
     `CopyObject`; the shell then plans with `WadContentService.PlanCopy` (every occupied target is one the user chose
     to replace), asks about Lara with the plan (`CopyQuestions.AskUseReferenceLara`) and runs
     `WadContentService.RunCopy` as one step. The agent copy (`WadContentService.Copy`) is `PlanCopy` + `RunCopy`.
     `CreateObject` asks, then calls `WadContentService.CreateObject`. `ChangeSlot` asks, then calls
     `WadToolShell.AssignId` (over `WadObjectOperations.AssignId`): the slot move stays with the shell's other
     operations without a dialog (convert lighting, remove objects and the others that the agent commands share),
     which are not content of the copy service.
   - The reference wad of the TombEngine conversion and of the Lara replacement is a registered
     `TombEngineReferenceWad` record (`TryAddSingleton(TombEngineReferenceWad.Shipped)`), replacing the mutable static
     `WadActions.ReferenceWadPath`; tests register their own through `WadToolTestHost(referenceWad: ...)`.
   - Reference level: `ReferenceLevelPrompt.Browse(owner)` and `BrowseAndLoad(service, owner)` (the animation
     editor's sound toggles); `IReferenceLevelService.Load` stays the one loader.
   - Mesh and animation files: `MeshFilePrompts.Import` / `Export` and `GeometrySettingsPrompt.Ask` (the import or
     export settings window) ask; `WadMeshFiles.Read` (new) and `ExportInBackground` do the work.
     `AnimationFilePrompts.ImportXml` / `ImportFromModel` ask; `WadAnimationFiles.ReadXml` and
     `ReadModelAnimations` (new) read. The editors call them with the arguments they had (the destination wad, the
     configuration, their notifications and owner), so the editor view models need no new dependency.
   - `IWadToolDialogs` keeps the windows of the main window (options, about, animated textures, mesh editor, tree
     selection, close, owner). The questions moved to `WadFilePrompts` and `WadObjectPrompts`
     (`WadTool/Features/Main`, next to the shell that uses them); `WadFilePicker` folded into `WadFilePrompts`.
     `WadToolWindowSlot.Owner` gives the owner of a question (a handle of zero before the window exists).
   - `WadHistory.RunRecordedAfterAsking` is deleted with its last caller: the shell asks before it records.
4. **Rename the coverage tests of the WadTool characterization** (move only): `WadActionsCoverageTests` became
   `CharacterizationCoverageTests`; it keeps the lists of the animation editor model and the golden checks.
5. **Docs**: section 4.5 marks the slice done (and section 4.1 names the new browse prompt); `docs/windows-checks.md`
   has the checks below; this file.

### Ratchets

| Ratchet | Key | Ceiling before | Now |
|---|---|---|---|
| God file | `WadTool/WadToolClass.cs: lines` | 314 | 300 |
| God file | `WadTool/WadActions.cs: lines` | 986 | deleted with the file |
| God file | `WadTool/WadActions.cs: methods` | 19 | deleted with the file |
| God file | `WadTool/Features/Dialogs/AnimationEditor/AnimationEditorWindowViewModel*.cs: lines` | 2636 | 2639 (raised on purpose) |
| Ambient | `WadTool: WadToolClass` | 78 | 66 |
| Ambient | `WadTool: Mutable static state` | 3 | 2 |

The animation editor's parts grew by three `using` lines (`WadTool.Operations` in Tools and Menu, `WadTool.Services`
in Playback); nothing else in them grew. The comment beside the ceiling says so.

## Behaviour notes

- Same prompts and messages: the texts of the questions and of the notifications were copied from `WadActions` and
  `WadToolDialogs`. The characterization goldens are unchanged.
- Kept order: a replace of the destination announces the session, then marks it unsaved; a load marks it saved after
  (pinned on Linux by `WadToolShellFileAndCopyTests.AnOpenedDestinationIsMarkedUnsavedByTheReplace_...`).
- Small differences, none visible in a normal session:
  - A copy of ids that the source does not have skips them, as before, and no longer lists them among the copied slots
    that the tree selects.
  - Two objects of one copy never share a slot. The old questions let a later object take the slot of an earlier one
    (the earlier one picked the later one's free slot, or two moveables of an older game map to one slot of the newer
    engine), and a Yes then overwrote the earlier copy. Now an object whose slot an earlier object of the copy took
    goes straight to the slot window, which hides the slots of the earlier objects of its kind (automatic ones
    included, and no longer the numbers of other kinds), and is asked again if it still gives one of them (it does
    when it has no free slot to offer). `WadObjectCopy.Plan` refuses two objects for one slot, so the questions must
    never produce that.
  - `ChangeSlot` moves the slot through `WadToolShell.AssignId`, which moves the main selection with the object
    before the tree is told to select it; the old code selected in the tree only.
  - `ConvertToTombEngine` loads the saved file once (the old code read it back twice: once in the save of a wad without
    a file, once after).
  - `CreateObject` no longer marks the wad unsaved a second time after the change already did.
  - Save As of the window to another file lists that file among the recent wads, as `wad.save` does. The old check
    compared the destination with the path after the wad had taken it, so it only listed a file through the read-back.
  - A read-back that fails after the write (a wad2 that was just written) is reported as a failed save and leaves
    the wad unsaved; the old code told of the failed load and marked the wad saved anyway.
  - The agent copy announces the change also when it fails halfway (what was copied stays, so the tree and the
    history hear of it).
  - The log line of a failed XML animation write reads "Writing an animation to '...' failed.".
- `treeDestWad_MetadataChanged` (`MainWindow.Tree.cs`) keeps marking the destination unsaved through its document
  state: that is the mark of a change (the notes of the wad), not of a replace, so it is not a home of the replace
  rule that WT-GOD-3 asked to redesign.

## Review fixes

All six findings were confirmed by reading the code and fixed:

- The copy questions no longer give two objects one slot (see the behaviour notes); a Linux test plays the sequence.
- The save has one core, `WadFileService.Write`, for `wad.save` and the window; `CompleteSave` is gone and the shell
  no longer writes or reads back itself.
- The notes and the characterization comment name `WadToolShell.AssignId`, where the slot move is.
- The new static loggers are `s_logger`; the ratchet comments and an assertion message no longer cite ids or history.
- The place of `EditorLaunch` is explained under "Left out".

## Tests run on Linux

- `WadTool.Tests` through `Tools/CloudSession/run-tests-linux.sh --new WadTool.Tests WadTool.Core.Tests`: no failure
  outside `Tools/CloudSession/linux-test-baseline.txt`. The ratchets, the characterization (goldens unchanged, the
  copy and the animation XML import now through `WadToolShell.CopyObjects` and `AnimationFilePrompts.ImportXml`),
  `WadToolSettingsWiringTests` (through `WadToolShell.Load`), `WadActionsMeshExportTests` and the new
  `Features/Main/WadToolShellFileAndCopyTests` (three tests: the order of the marks of a load and the recent list,
  the unsaved start-up wad and the saved new wad, the questions and the single undoable step of a copy onto an
  occupied slot, with a cancel that changes nothing) pass. After the review: `TheFirstSaveOfAnUntitledWadReadsItBack_...`
  (the shell's save over `WadFileService.Write`: read-back, saved mark, recent list) and
  `AnObjectWhoseSlotAnEarlierObjectOfTheCopyTook_...` (the No-then-collision sequence of the review; it fails on the
  old questions) pass too. `ToolScope` takes optional test prompts for them.
- `TombLib.Tests` repository tests (hygiene) pass.
- `dotnet run --project Tools/AgentReference -p:Platform=x64 -- --check`: every reference current.
- Full solution build: 0 errors. The warnings in the touched files are the ones they had: `EditorLaunch.cs` carries the
  CS8625/CS8629 of the moved launchers, and the editor view models keep their nullable warnings at the lines they
  had (the mesh editor's `ExportMesh` passes a possibly null mesh, as it did to `WadActions.ExportMesh`). The new files
  have none.

## Check on Windows

Appended to `docs/windows-checks.md` ("WadTool interactive operations on cores and prompts (WT-GOD-4)"):

- Run `WadTool.Tests` in full, especially `WadToolUndoSafetyTests` (the copy questions, the reference wad of the test
  through `WadToolTestHost(referenceWad:)`, the halfway failure without the deleted `RunRecordedAfterAsking` part),
  `WadToolAgentSwitchTests`, `WadToolShellStateTests`, `WadToolCommandTests`, `WadToolActionTests`,
  `WadToolCompositionTests`, `WadToolStartupGraphTests`, `WadToolAgentBridgeTests` and `WadToolWindowBindingTests`.
- By hand in WadTool (Debug): New wad (game version window, the question about unsaved changes), Open destination and
  source (file dialog, recent list, a legacy wad that asks for missing files), Save and Save As (Save As of an untitled
  wad reads it back as the destination), Convert to TombEngine (the file dialog, the saved wad opens). Copy objects
  with and without "other slot": a free slot copies silently; an occupied slot asks Yes/No/Cancel; No opens the slot
  window; a Lara of an older game into a TombEngine wad asks about the reference Lara. New moveable, static and sprite
  sequence (slot window, an occupied slot is refused); Change slot; Delete (confirmation). Load and unload the
  reference project; the animation editor's sound toggles ask for a project when none is loaded.
- By hand in the editors: mesh import and export in the mesh, skeleton and static editors (file dialog, the import or
  export settings window with the last preset, a non-ANSI path asks again); animation import from .anim, .trw and a 3D
  model (the animation picker when the file has several), export to .anim, and the batch import of the animation
  editor's menu.

## Not verified

- Everything that needs WPF: the prompts, the file dialogs, the settings windows, the main window and the Windows
  tests listed above. The prompts were checked by reading them against the old `WadActions` and `WadToolDialogs`.

## Library candidates (IDEKit)

None.

## Left out

- `EditorLaunch` keeps the moved launchers as they were (static, the tool object passed in); the launcher of editor
  sessions is WT-GOD-5. It sits in `Features/Dialogs` beside the editors it opens because it is a verbatim move
  (block namespace, the CS8625/CS8629 of the launchers): its callers are the shell and `WadToolDialogs`, so it is not
  one feature's code, and WT-GOD-5 replaces it with the editor session launcher in its own place. The editor file prompts are static classes with the signatures the editors need, so WT-GOD-5
  can call them from editor view models without change.
- Sprite commands were not touched (AG-GAPS-3).
- The tool object keeps its forwarders (`DestinationWad`/`SourceWad` now forward to `WadFileService.Replace`); they go
  in WT-GOD-7.
- `WadActionsMeshExportTests` keeps its name, which `docs/windows-checks.md` and NOTES-WT-EXPORT.md name; it tests
  `WadMeshFiles.ExportInBackground`.
- `docs/wadtool-architecture.md` sections 1.2 and 4.6 describe the state before the slices and keep naming
  `WadActions`.
