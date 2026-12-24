# Final review: WadTool and WadTool.Core (commit 393577b4e)

## Verdict

WadTool can ship once findings 1 to 5 are fixed: three of them lose work without a word, one keeps the program from starting, one is a regression of the mesh search. All five are small or medium.
None is a blocker: every case needs a certain order of steps. Findings 1, 2, 3 and 4 were in the old WinForms program too (checked in 9a48dbd95; 3 only in part), so the port carried them over.
Debt is light to medium. Sessions, documents, history, the file service, the copy plans, the agent operations (`Wad*Edits`) and the split mesh editor are clean and easy to follow.
The debt sits in four places: the animation editor (one view model of about 2,400 lines in seven files over the mutable `AnimationEditor` class), the skeleton editor, `MainWindow` code-behind, and rules that exist twice (window and agent).

All paths are under ``. "Old" = the WinForms program did the same.

## Findings, best value first

**1. OK in the skeleton editor drops every edit when the tree is unbalanced**
- Kind: error. Severity: serious. Old.
- Where: `WadTool/Features/Dialogs/SkeletonEditor/SkeletonEditorWindowViewModel.cs:608-646`
- Wrong: with more Pop than Push, or with a second root, `SaveChanges` shows an "Error" box with OK and Cancel. OK returns `true` before `_bones` is written to the wad; `Save` closes with `true`, so the wad is marked changed but holds the old skeleton. Input: set Pop on a bone of a chain without Push, press OK, press OK in the box: all edits of the session are gone.
- Suggestion: OK in the box goes on to the write (the texts read like a warning), Cancel returns `false`. Or refuse with a plain message and stay open.
- Risk: low. Effort: S. Proven. When: before the merge.

**2. Undo in the animation editor can overwrite another animation**
- Kind: error. Severity: serious. Old.
- Where: `WadTool/Undo.cs:29-41`; no step and no clear at `WadTool/Features/Dialogs/AnimationEditor/AnimationEditorWindowViewModel.Editing.cs:77-94, 255-280, 298-308, 325-353`
- Wrong: a step is valid when the number of animations is the same as when it was taken, and it writes to its old index. Input: edit animation 5, delete animation 3, add or paste one (the count matches again), Ctrl+Z. The animation that is now 5 (formerly 6) is replaced by the old 5: one animation is lost, one exists twice, and the links of the restored one are the old ones.
- Suggestion: clear the undo stack whenever the list changes (`UndoManager.ClearAll`, as the mesh editor does at `MeshEditorWindowViewModel.cs:184`). Later: a step that holds the whole list, so that add, delete and split can be undone too.
- Risk: low. Effort: S. Proven. When: before the merge.

**3. The open State changes and Animation commands windows write old copies back**
- Kind: error. Severity: serious. Partly old.
- Where: `WadTool/Features/Dialogs/StateChangesEditor/StateChangesEditorWindowViewModel.cs:125-137` (compare `197-210`); `WadTool/Features/Dialogs/AnimCommandsEditor/AnimCommandsEditorWindowViewModel.cs:91-98, 245-252`; edits that do not tell the windows: `AnimationEditorWindowViewModel.Tools.cs:108-151`, `AnimationEditorWindowViewModel.Editing.cs:255-353`
- Wrong: both windows are modeless. On a change of the current animation they put the copy that they took on opening into the previous one, even when nothing was edited in them. The editor does not announce its own edits. Inputs, with a window open:
  - Split animation (it selects the second half): the first half gets all its old state changes or commands back, with ranges past its end.
  - Import a `.anim` or `.trw`, then select another animation: the imported state changes or commands are replaced by the old ones.
  - Delete another animation, then select another one: the old target numbers return, so state changes lead to the wrong animations.
- Also: edits that the State changes window has shown as saved are taken back without a word when another animation is selected.
- Suggestion: the editor sends `AnimationChangedMessage` after each of its edits and both windows take a new copy; restore only when the window itself changed the animation (`_hasSaved` exists and is checked in `DiscardChanges`, not here).
- Risk: medium (messages in both directions). Effort: M. Proven. When: before the merge.

**4. A damaged reference project keeps WadTool from starting**
- Kind: error. Severity: serious. Old.
- Where: `WadTool/MainWindow.xaml.cs:136`, `WadTool/Services/ReferenceLevelService.cs:31-52`, `WadTool/Program.cs:115-144`
- Wrong: the constructor of the main window loads the remembered project with no catch. Input: the remembered `.prj2` exists but is damaged, cut off or locked by another program. The load throws, `Program.Run` shows "startup failure" and the program ends, at every start, until the file is gone or the settings file is edited by hand.
- Suggestion: load it in `ContentRendered`, where the start arguments are handled; on failure log, notify and keep the setting.
- Risk: low. Effort: S. Proven by reading. When: before the merge.

**5. The search of the mesh editor selects nothing in a closed branch, and nothing is scrolled into view**
- Kind: error (regression: the old list used `SelectNode` and `EnsureVisible`). Severity: serious.
- Where: `WadTool/Features/Dialogs/MeshEditor/MeshEditorTree.cs:185-227`; `WadTool/Features/Dialogs/MeshEditor/MeshEditorWindow.xaml.cs:109-117`
- Wrong: `Search` sets `IsSelected` on the node but does not open its parents. Every branch starts closed, so the node has no `TreeViewItem` and the binding never runs. Input: open the mesh editor, search the name of any mesh: nothing happens. `ContainerFromItem` of the tree itself knows only the two top nodes, so the scroll after a search, Find texture and the opening on an object does nothing either.
- Suggestion: call the existing `Select(node)` (110-136) in `Search`; find the container along the path, as `TombLib/TombLib.WPF/CustomControls/WadTreeView.xaml.cs:250-285` does (make it one shared helper). The test covers only the view model flag; add one with a real tree.
- Risk: low. Effort: S. Proven by reading. When: before the merge.

**6. Conversion to Tomb Engine drops data and says nothing**
- Kind: error. Severity: serious for TR1 to TR3 wads. Old.
- Where: `WadTool/Operations/WadEngineConversion.cs` (`Plan`, `ToTombEngine`, `FindSlot`), `TombLib/TombLib.Data/Wad/Wad2.cs:177-186`, `WadTool/Features/Main/WadToolShell.cs:455-463`
- Wrong: (a) several old slots map to one new slot and the last one wins. The catalogs have such groups: 10 in TR1 (lion, lioness and panther all go to `LION`), 10 in TR2, 3 in TR3, 1 in TR5. (b) Objects without a slot are left out, and so are `AnimatedTextureSets` and `UserNotes`. The window reports only "converted and saved". The agent answer reports (a) as if every object had arrived.
- Suggestion: take the next free slot of the catalog list, or report the clash; copy sets and notes; show what was left out, from the `Plan` that exists.
- Risk: low; a written wad changes only where objects were lost. Effort: S to M. Proven. When: after.

**7. Convert to Tomb Engine replaces the open wad without asking about unsaved changes**
- Kind: error, inconsistent. Severity: minor.
- Where: `WadTool/Features/Main/WadToolShell.cs:455-463`; the command needs only a destination (`WadTool/Commands/WadToolCommandContributor.cs`, `ToolsConvertToTombEngine`)
- Wrong: the converted wad takes the place of the destination. Unsaved edits of the old wad are never written to its own file and nobody is asked. A wad that is of Tomb Engine already is "converted" again (Lara is replaced by the one of the reference wad). The agent path checks both (`WadTool/Operations/WadFileService.cs:74-97`).
- Suggestion: call `CanDiscardChanges()` first and make the command unavailable for a Tomb Engine wad. Best: the shell calls the service and only adds the questions.
- Risk: low. Effort: S. Proven. When: after.

**8. The skeleton editor keeps two meshes per bone, and changes to one are lost**
- Kind: error, structure. Severity: serious for Lara with a skin, else minor. Old.
- Where: `WadTool/WadMeshBoneNode.cs`; `SkeletonEditorWindowViewModel.cs:90-104, 291-299, 379-393, 504-514, 577-590`
- Wrong: `node.Mesh` is what is drawn and edited; `node.Bone.Mesh` is what is saved. From the start they are different objects (the first is of the wad or of the skin, the second of the clone). Inputs: set the light type of a bone, then Edit mesh and OK: the light type is back to the old one. The change is also not visible in the view, which draws the other mesh. For a moveable whose dummy meshes are shown through its skin, Edit mesh and OK writes the skin mesh into the dummy bone.
- Suggestion: one mesh to edit (`Bone.Mesh`), and a separate, read-only mesh for display only where the skin stands in for a dummy.
- Risk: medium. Effort: M. Proven. When: after.

**9. A wad that changed on disk is overwritten without a question**
- Kind: error, inconsistent. Severity: serious but rare. Old.
- Where: `WadTool/Operations/WadFileService.cs` (`Write`, `Save`); no stamp anywhere in WadTool. Tomb Editor has it: `TombLib/TombLib.Data/LevelData/LevelFileStamp.cs`, `TombEditor/Commands/LevelFiles/LevelFileServices.cs:195, 219`
- Wrong: two windows of WadTool with the same wad, or a wad that a sync tool replaced: Save writes the older state over the newer file, by hand and by an agent.
- Suggestion: rename `LevelFileStamp` to a neutral name, keep one in the wad session at load and save, and ask (agent: refuse unless allowed).
- Risk: low. Effort: M. Proven. When: after.

**10. Static, sprite and skeleton editors close without asking**
- Kind: inconsistent, lost data. Severity: serious for long edits, else minor. Old.
- Where: `WadTool/Features/Dialogs/StaticEditor/StaticEditorWindowViewModel.cs:565`, `WadTool/Features/Dialogs/SpriteSequenceEditor/SpriteSequenceEditorWindowViewModel.cs:256`, `SkeletonEditorWindowViewModel.cs:617`
- Wrong: the close box, Escape or Cancel drops all edits. The mesh and the animation editor ask.
- Way to keep: the close question with `CanClose` of the mesh and animation editors.
- Risk: low. Effort: M (each needs a "changed" mark). Proven. When: after.

**11. The names with an exported offset are parsed in a second, unsafe way**
- Kind: error, duplicate. Severity: minor. Old.
- Where: `SkeletonEditorWindowViewModel.cs:379-386`; the right version is `WadTool/Operations/WadObjectEdits.cs:462-480`
- Wrong: a mesh named `TeMov_x` throws `IndexOutOfRangeException`; `1.5` is read with the culture of the system (15 on a German system). The offset is also taken off again at each Edit mesh while the name stays.
- Suggestion: call `WadObjectEdits.RemoveExportedOffset`, on import only.
- Risk: low. Effort: S. Proven. When: after.

**12. "Next frame" check of the animation editor reads old key frames**
- Kind: error. Severity: minor.
- Where: `WadTool/AnimationEditor.cs:176` (the right source is `:75-87`); `WadTool/Operations/WadAnimationImport.cs:91-94`
- Wrong: the check counts the key frames of `WadAnimation`, but the edited ones are in `DirectXAnimation` until the save. After adding or deleting frames in the target animation, the warning is false or missing. Both places use `>` where the last valid frame is `count - 1`, so a next frame equal to the count passes.
- Suggestion: `GetRealNumberOfFrames(anim.NextAnimation)` and `>=`; one rule for window and agent. First check with the engine that no "one past the end" value is in normal use.
- Risk: low (warning only). Effort: S. Stale count proven; `>=` suspected. When: after.

**13. Batch import exists twice, and the one of the window has no limit**
- Kind: error, duplicate. Severity: minor.
- Where: `AnimationListEdits.Import`, which `AnimationEditorFiles.ImportFolder` calls; `WadTool/Operations/WadAnimationService.cs:421-479` (limit `MaxFilledAnimations`)
- Wrong: the window takes the number at the start of the file name. `20240101_run.anim` and Yes fills twenty million animations. It fills with animations without key frames; the agent uses a rest pose.
- Suggestion: the window calls the plan of the service and keeps only questions and messages.
- Risk: low. Effort: M. Proven. When: after.

**14. The animation import fails for `.ANIM` and for a file without key frames**
- Kind: error. Severity: minor. Where: `AnimationEditorFiles.ImportAnimation`
- Wrong: the extension is compared with case, so `WALK.ANIM` goes to the 3D importer and fails. `animation.KeyFrames[0]` is outside the `try`: an exported empty animation gives the raw exception box.
- Suggestion: use `AnimationFile.GetFormat` and `WadAnimationImport.RequireSkeleton`, which the agent import uses.
- Risk: low. Effort: S. Proven. When: after.

**15. Rejected input leaves an empty undo step and an unsaved mark**
- Kind: error. Severity: minor. Old. Where: `AnimationEditorFrameTools` (the text: `AskForNumber`)
- Wrong: three commands push the step before they check the number, each with a comment that this is kept. The message says "greater than one" for Insert frames, where one is valid.
- Suggestion: swap the lines, delete the comments, correct the text.
- Risk: none. Effort: S. Proven. When: after.

**16. Replace animation commands reports a wrong number of animations**
- Kind: error, old remains. Severity: minor. Old.
- Where: `WadTool/Features/Dialogs/ReplaceAnimCommands/ReplaceAnimCommandsWindowViewModel.cs:176-191`
- Wrong: `alreadyFound` is reset for each command, so the number of animations is always the number of commands. A comment says it is kept unchanged.
- Suggestion: reset it once per animation. Also delete `AnimationEditor.ReplaceAnimCommands` (`WadTool/AnimationEditor.cs:325-368`): a second copy of the loop that only a test calls (`Tests/WadTool.Tests/Characterization/WadOperationCharacterizationTests.cs:548`); test the real one.
- Risk: none. Effort: S. Proven. When: after.

**17. Changing a command with a negative value to Play sound shows an exception**
- Kind: error. Severity: minor.
- Where: `WadTool/Controls/AnimCommandEditor.xaml.cs:171-177`
- Wrong: the sound index is limited at the top only. Input: a Set position command with Y = -100, change its type to Play sound: `_soundItems[-100]`.
- Suggestion: `Math.Clamp(soundId, 0, Count - 1)`, and set the parameter to 0 with the change of type.
- Risk: none. Effort: S. Index proven; whether the number box corrects the value first was not run. When: after.

**18. Remap vertex marks the wad unsaved before the editor is accepted**
- Kind: error. Severity: minor. Where: `WadTool/Features/Dialogs/MeshEditor/MeshEditorVertexTools.cs:195-203`
- Wrong: open Edit mesh from the static or skeleton editor, remap a vertex, Cancel everything: the wad is marked unsaved and the undo list of the main window is ended with a barrier, though nothing changed. A remap of nothing also leaves an empty undo step.
- Suggestion: drop `MarkUnsaved()` (`MeshEditorChanges` records it), push the step only when something will change.
- Risk: low. Effort: S. Proven. When: after.

**19. A damaged image shows the raw exception box in the mesh editor**
- Kind: error. Severity: minor. Where: `WadTool/Features/Dialogs/MeshEditor/MeshEditorTextureList.cs:138, 227`
- Wrong: `ImageC.FromFile` without a catch. The sprite editor catches the same and tells the user.
- Suggestion: one helper for both. Risk: none. Effort: S. Proven. When: after.

**20. Replace all bones from file has no error handling of its own**
- Kind: error, duplicate. Severity: minor. Where: `SkeletonEditorWindowViewModel.cs:517-568`
- Wrong: a broken file shows the raw exception box; the file and the settings questions are a copy of `WadTool/Services/GeometrySettingsPrompt.cs` and `MeshFilePrompts`, without their checks. The tree is built again for each bone.
- Suggestion: a multi-mesh import in `MeshFilePrompts`; one reload after the loop. Risk: low. Effort: S. Proven. When: after.

**21. Export of an animation deletes the old file before it writes the new one**
- Kind: error. Severity: minor. Where: `WadTool/Operations/WadAnimationFiles.cs:62-100`
- Wrong: a full disk or a failed write loses the previous export. `Wad2Writer.SaveToFile` writes a temporary file first.
- Suggestion: write to a temporary file, then `File.Move(..., overwrite: true)`. The same call would close the short gap between delete and move in `TombLib/TombLib.Data/Wad/Wad2Writer.cs:39-40`.
- Risk: none. Effort: S. Proven. When: after.

**22. Small wrong results in the editors, one line each**
- Kind: error. Severity: minor. Effort: S each. Proven unless noted. When: after.
  - `MeshEditorWindowViewModel.cs:516`: a rename that changes only the case does nothing and says nothing. Use `Ordinal`.
  - `SkeletonEditorWindowViewModel.cs:571-601`: Set to all and the hide question of Set skin walk `_moveable.Meshes`, so bones that were added in this session are left out.
  - `AnimationEditor.cs:252-253` (old): with `reverse`, the middle is `CurrentFrameIndex`, an absolute number, while the step counts from the selection. Selection 10 to 20 with the cursor at 12 gives no easing. Subtract `Selection.X`, as the loop case does.
  - `AnimCommandsEditorWindowViewModel.cs:176-202` (old): the comment says a command without a frame is not copied; the code copies it once per frame. Suspected: which of the two is meant.
  - `SpriteSequenceEditorWindowViewModel.cs:172, 215, 269`: Cancel in the file dialog clears the remembered folder; empty `catch { }` at 210 and 317.
  - `AnimationEditorWindowViewModel.Save`: Ctrl+S while the Animation commands window is open writes its live preview, which was not accepted yet. The close path shuts the windows first for this reason. Suspected: whether Ctrl+S is reachable with every focus.
  - `StateChangesEditorWindowViewModel.cs:213-217`: OK with no edit still adds an undo step and marks the animation changed.

**23. Selection conversions leave out the skin mesh**
- Kind: inconsistent, error. Severity: minor.
- Where: `WadTool/Operations/WadObjectOperations.cs:25-110` against `WadTool/Operations/WadObjectEdits.cs:342-352`
- Wrong: Convert lighting and UV mapping walk `moveable.Meshes`; the agent operations use `GetMeshes`, which adds `Skin`. A converted Lara with a skin keeps the old mode on the skin.
- Suggestion: use `GetMeshes` everywhere; it also removes two nearly equal loops. Ask the owner first whether the skin is left out on purpose.
- Risk: medium. Effort: S. Difference proven, intent unknown. When: after.

**24. A save that failed is shown in a popup that goes away**
- Kind: error, inconsistent. Severity: minor. Where: `WadTool/Features/Main/WadToolShell.cs:488-493`; also `WadTool/Services/MeshFilePrompts.cs:57-60`
- Wrong: the text holds the whole exception with its stack; a user who looks away believes the wad is saved. A failed mesh import is not logged at all.
- Suggestion: a message box with `exception.Message` for a failed save; the stack goes to the log.
- Risk: none. Effort: S. Proven. When: after.

**25. The animation editor is one large object over several files**
- Kind: structure. Severity: none.
- Where: `WadTool/Features/Dialogs/AnimationEditor/AnimationEditorWindowViewModel*.cs` (seven partial files, 2,441 lines), `WadTool/AnimationEditor.cs` (381 lines, public fields that anyone sets)
- Wrong: partial files hide that all parts share one state; the view model holds the panel, the timeline and the curve control and guards itself with `_allowUpdate`. Findings 2, 3 and 12 come from this: nobody owns "the list changed".
- Now: a class per area with its own state, which the view model puts together (section 4.5 of [wadtool-architecture.md](../wadtool-architecture.md)); `AnimationEditor` has properties.
- Suggestion: follow the mesh editor (`MeshEditorContext` with `MeshEditorTree`, `MeshEditorTextureList`, `MeshEditorVertexTools`). First cut: playback; second: the animation list with add, delete, paste and split, over the same `WadAnimationEdits` as the agent; the parameters last. `AnimationEditor` then keeps the key frame tools.
- Risk: medium. Effort: L. When: after.

**26. List rules of animations exist twice**
- Kind: structure, duplicate. Severity: none today.
- Where: `AnimationEditorWindowViewModel.Editing.cs:77-94, 255-280`, `AnimationEditorWindowViewModel.Parameters.cs`; `WadTool/Operations/WadAnimationEdits.cs` (`CreateRestPose`, `WithDeleted`, `WithProperties`)
- Wrong: add, delete and frame rate are written once for the window and once for the agent. Split, the fixer and the key frame edits already share.
- Now: the new animation (`CreateRestPose`) and the links past a deleted one (`MoveLinksDown`) are shared. The end frame after a new frame rate is not: `AnimationEditorParameters.OnFrameRateChanged` divides in single precision and `WithProperties` in double, so some halves round apart (end frame 1, rate 2 to 7: 3 against 4). Which one is right has to be decided first.
- Suggestion: the window uses the operations, as Split does. Do it with 13 and 25. Risk: medium. Effort: M. When: after.

**27. `WadToolShell` holds operations without any dialog**
- Kind: structure. Severity: none. Where: `WadTool/Features/Main/WadToolShell.cs:498-606` (641 lines, 14 constructor arguments)
- Wrong: convert lighting, UV mapping, consolidate, remove and assign id are commands of the agent as well, but live in the class of the window.
- Suggestion: move them to `WadContentService`; the shell keeps questions and messages. Risk: low. Effort: S to M. When: after.

**28. The "Save As" latch**
- Kind: over-engineered. Severity: minor. Where: `WadToolShell.cs:72, 120-123, 131-139, 634-639`
- Wrong: Save As stays off for a wad that was opened and not changed yet, and three message registrations, a flag and `IDisposable` keep it so. A user who wants a copy of a wad must change it first.
- Simpler: Save As is available when a destination is open. Risk: none. Effort: S. When: after.

**29. `MainWindow` does the work of a view model**
- Kind: structure, old remains. Severity: none. Where: `WadTool/MainWindow.xaml.cs` (453 lines, 15 constructor arguments), `MainWindow.Tree.cs`, `MainWindow.Menu.cs`
- Wrong: the view model has three texts; visibility of buttons, labels, recent files, context menus and statistics are set in code-behind on controls with WinForms names (`butEditSkeleton`, `treeDestWad_...`).
- Suggestion: move visibility and labels to bindings first (they follow `MainSelection`), then the recent list. Risk: low. Effort: M. When: after.

**30. The same checks for agent requests in five to seven classes**
- Kind: duplicate. Severity: none.
- Where: `RequireFingerprint` and its text in `WadMeshEdits`, `WadSkeletonEdits`, `WadSpriteEdits`, `WadAnimationEdits.cs:65`, `WadAnimatedTextureEdits.cs:67`, `WadKeyFrameEdits.cs:45`, `WadContentService`; `RequireRange` in `WadAnimationEdits.cs:236`, `WadStateChangeEdits.cs:140`, `WadAnimCommandRules.cs:108` (all under `WadTool/Operations/`)
- Suggestion: one internal static `EditChecks`. Risk: none. Effort: S. When: after.

**31. Small copies inside the editors**
- Kind: duplicate. Severity: none. Effort: S each. When: after.
  - Move up and down of a multi-selection: `SpriteSequenceEditorWindowViewModel.cs:122-157`, `StateChangesEditorWindowViewModel.cs:284-319`.
  - Presets of the blend curve: `AnimationEditorParameters.OnBlendPresetIndexChanged`, `BlendCurveEditorWindow.xaml.cs:55-80` (a view that holds the rule).
  - Label of an animation by hand in four places (`AnimationList.cs:45`, `Editing.cs:89`, `Parameters.cs:22`, `Tools.cs:151`) beside `GetAnimationLabel` (`AnimationList.cs:69`).
  - Visibility and collision box of the static editor: twelve one-line partials and two copies of the code; one small box part used twice.
  - Enabled flags of the static lights: `StaticEditorWindowViewModel.cs:356-389` and `413-450`; one method that sets all from the lighting type.

**32. `AnimCommandEditor` is a WinForms control in WPF**
- Kind: old remains. Severity: none. Where: `WadTool/Controls/AnimCommandEditor.xaml.cs`
- Wrong: eleven nearly equal `ValueChanged` handlers copy numbers by hand, guarded by flags. Finding 17 comes from this.
- Suggestion: a small view model per command type with bindings; it needs only the game version and the reference level, not the whole editor. Risk: medium. Effort: M. When: after.

**33. Messages inside operations**
- Kind: structure. Severity: none. Where: `WadTool/Operations/WadMeshFiles.cs` (`ExportInBackground`, `ReportExportError`)
- Wrong: the only operation that takes `INotificationService`; the other operations return or throw. There is also no message when a background export succeeded, and closing the program stops it halfway.
- Suggestion: move both to `MeshFilePrompts`, tell the user when it is done. Risk: low. Effort: S. When: after.

**34. Dead parameter and state for tests only**
- Kind: old remains, over-engineered. Severity: none.
  - `AnimationEditor.SaveChanges(IWindowOwner? owner = null)` (`WadTool/AnimationEditor.cs:185`): no caller passes an owner; delete the parameter and the question.
  - `WadHistory.IsRecording` (`WadTool/History/WadHistory.cs:182`): only tests read it, and its comment explains who does not. Make it `internal` with one line.
- Risk: none. Effort: S. Proven by search. When: after.

**35. Comments that tell the history**
- Kind: old remains. Severity: none.
- Where: for example `WadTool/MainWindow.xaml.cs:142`, `WadTool/Program.cs:64`, `AnimationEditorWindowViewModel.cs:218, 470`, `CurrentAnimationPanel.xaml.cs:49, 56`, `MeshEditorWindow.xaml.cs:152`, `MeshEditorWindowViewModel.cs:87`; "HACK: bounce undo" at `AnimationEditorWindowViewModel.Tools.cs:97-99`; the debug menu loads `Editor\TRCatalog.xml` (`MainWindow.Menu.cs:20`), a path that no longer exists.
- Suggestion: say what the code does and why, without WinForms; delete the debug item. Risk: none. Effort: S. When: after.

## Good, in one line each

- Wad session, editor session and document state (`WadTool.Core`): clear owner for each piece of state; a nested editor cannot reach the undo of another.
- `WadHistory` and `WadChange`: refuses a change inside a change; editors end the history with a barrier only when they changed something.
- `WadFileService`, `WadContentService` and `Wad*Edits`: work on copies, return or throw, easy to test.
- Ownership of a wad between the main window and the editors is right: editors work on clones or on a target of the session, and the launcher announces an accepted change once.
- The mesh editor's split into parts is the model for the other editors.
- `WadTool.Core` has no history comments and nothing to clean up.

## Checked and found right

- Undo in the mesh editor does write back to the wad. Delete texture without a mesh is disabled. Painting faces has undo.
- After Cancel in the mesh editor nothing stays in the wad (apart from the mark of finding 18).

## What I did not look at

- Nothing was built or run; "proven" means proven by reading the path.
- Only skimmed or not read: most XAML (read: the tree and toolbar of the mesh editor), `PanelRenderingStaticEditor`, `PanelTextureMap`, the gizmos, `Configuration.cs`, `WadTool/Settings/**`, `WadTool/Agent/**`, the argument records, and the agent contributors other than `WadToolCommandContributor`.
- Not checked: leaks of rendering resources, and high DPI.
- Whether a new wad without objects but with notes or texture sets should be asked about on close (`WadIsEmpty` ignores both, `TombLib/TombLib.Data/Wad/Wad2.cs:43`).
- Known points of `docs/open-work.md` and the scout reports are left out; I found none of them wrong in this area.
