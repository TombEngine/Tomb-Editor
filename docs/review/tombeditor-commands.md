# tombeditor-commands (te-int, 393577b4e)

## Verdict
Can ship after one small fix (1, the room export). Debt: light to medium.
The new part is good. `Commands/` is one clear, uniform pattern (table entry -> contributor -> `area.action` core -> services class). In the services, every check runs before the first change, undo is captured before the change, an edit that changes nothing pushes nothing, and a refusal throws before anything is touched. The cost is volume (about 28,300 lines) and one needless layer (18).
The weak spots are the older interactive paths in `EditorActions.cs` and `ObjectInteractiveCommands.cs`: some make no undo step, and one runs on an unguarded thread. Most of these are the same in origin/develop; 2(a) is new.
Good as they are: Composition, the Agent session, backup and startup, `ObjectsDeletionStep`, `RoomStructureUndoInstance`, `ClipboardHelper`.

All of this comes from reading. "Proven" means proven by the code path, not by a run.

## Findings

**1. A room export that cannot write its file ends the whole editor**
- Kind: error. Severity: serious (unsaved work is lost). When: before the merge. Proven. Effort S, low risk.
- Where: TombEditor/EditorActions.cs:3573-3604. The writers that throw: `new StreamWriter` in Exporters/Obj.cs:24 and Metasequoia.cs:20, and the file calls in Assimp.cs.
- What: the export runs in `new Thread(...).Start()` with no try/catch. `RoomGeometryExporter.ExportRooms` catches its own errors, but `exporter.ExportToFile` (3581) is outside that. The dispatcher handler (Program.cs:237-239) does not see other threads, and the AppDomain handler (Logging.cs:62) only logs, so the process ends.
- Failing input: export over a file that another program holds open, into a read-only folder, or onto a full disk.
- Also: when `ExportToFile` returns false, the user is told nothing.
- Suggestion: try/catch in the thread with an error message, plus a message for false. Better: `Task.Run` and await. Same in origin/develop.

**2. Cut deletes what Copy refused**
- Kind: error. Severity: serious (undo brings it back, but the clipboard holds something else). When: after; it is small enough to go in before. Proven. Effort S, low risk.
- Where: TombEditor/Commands/CopyPaste/ClipboardInteractiveCommands.cs:26-53; EditorActions.cs:3251-3292.
- What: Cut calls Copy and then deletes without knowing the result. The remark at :23 says "What the copy refuses is not deleted", which holds only for ghost blocks.
- Failing input: (a) an L-shaped or diagonal sector selection: Copy shows a refusal, then Cut flattens the sectors. This is new, because origin/develop had only rectangles. (b) An imported geometry without a model, or a group that has one: Copy returns silently and Cut deletes it.
- Suggestion: let the copy methods return bool and stop on false. No test covers Cut (Tests/TombEditor.Tests/Characterization/SkippedCommands.cs:69).

**3. The edit dialogs of camera, sink, sound source, memo, sprite and trigger make no undo step**
- Kind: error. Severity: serious. When: after. Proven. Effort S-M, low risk.
- Where: EditorActions.cs:736-795, 824-834. View models under TombEditor/Features/Dialogs: Camera/CameraWindowViewModel.cs:62, Sink/SinkWindowViewModel.cs:29, the SoundSource one at :113, the Memo one at :29, the Sprite one at :80, Trigger/TriggerWindowViewModel.cs:270.
- What: OK writes the object directly and only marks the level as changed. Ctrl+Z then undoes the step before it, which the user did not mean. The agent commands for the same edits do record undo, and so do the moveable, static, flyby, portal and light dialogs.
- Suggestion: in `EditObject`, capture with `ObjectStateCaptures` before the dialog and push an `ObjectStateUndoInstance` on OK. The captures exist; a sink uses the property step. Same in origin/develop.

**4. "Import rooms" changes the level without marking it unsaved and without undo**
- Kind: error. Severity: serious (closing the editor loses the import without a question). When: after. Proven. Effort M, medium risk.
- Where: EditorActions.cs:3608-3697; menu at TombEditor/MainWindow.xaml:146.
- What: it adds the geometry to the level settings and objects to rooms, with no undo step, no geometry or object event, and no check for a running resource change.
- Failing input: a file that does not load (the null model is dereferenced), or a mesh name without `_number` (`int.Parse(...Split('_')[1])` throws). Both leave the geometry behind in the settings.
- Suggestion: do it as `AddAndPlaceImportedGeometry` (2834) does, and add only after success. Or remove the command if nobody uses it. Same in origin/develop.

**5. Pasting or dropping rooms makes no undo step**
- Kind: error. Severity: minor. When: after. Proven. Effort M, medium risk (the merge also changes level settings).
- Where: `RoomClipboardData.MergeInto` (RoomClipboardData.cs:139-160); callers ClipboardInteractiveCommands.cs:119, Panel2DMap.Input.cs:466, Space2DMapWpfContextMenu.cs:26.
- What: after cutting and pasting rooms, only the cut can be undone. It also skips `EnsureNoResourceChangePending`. `newLevelSettings` (:150) is a full settings clone that nobody uses.
- Suggestion: `RoomStructureUndoInstance` plus a settings snapshot, as `DuplicateRoom` does for the rooms. Same in origin/develop.

**6. The "delete all" and "delete missing" commands, and Delete in the Search window, cannot be undone**
- Kind: inconsistent. Severity: minor. When: after. Proven. Effort M, low risk.
- Where: ObjectInteractiveCommands.cs:344-413; TombEditor/DeletionNotice.cs:82, 93; SearchWindowViewModel.cs:333-334.
- What: the normal Delete uses `ObjectsDeletionStep`; these do not. The questions say "can't be undone", so it is stated, but the reason for it is gone. In the Search window, undo brings back the rooms but not the objects.
- Keep: `ObjectsDeletionStep.Capture(...).Push()`. Drop the sentence from the texts.

**7. "Do you want to delete all lights in level?" deletes only the lights of the selected rooms**
- Kind: error (wrong text). Severity: minor. When: after. Proven. Effort S, no risk.
- Where: ObjectInteractiveCommands.cs:393-401.
- Also inconsistent: this question tests `== No` to stop, where the neighbours test for `Yes`; the same at EditorActions.cs:2531 and 3091. Escape is safe (`TombLib.WPF/MessageBoxEscapeHandler.cs` presses No). Suspected: closing the box another way (Alt+F4) may count as Yes; missing is what the message box package returns then. Keep the test for `Yes`.

**8. Cancelling the colour picker of a light leaves an empty undo step and drops the redo list**
- Kind: error. Severity: minor. When: after. Proven. Effort S, low risk.
- Where: EditorActions.cs:2597-2619 (push at 2609, before the picker opens); callers LightingViewModel.cs:198, EditorActions.cs:815.
- Suggestion: use `EditColor` (191-221), which pushes after OK.

**9. A failed background load is swallowed, and its undo step is recorded as if it had worked**
- Kind: error. Severity: minor. When: after. Proven by reading; the trigger is rare, because a reload normally keeps its own error. Effort S, low risk.
- Where: EditorActions.cs:3145-3166 (`ContinueWith` never looks at `task.Exception`); 2884-2890 and 2911-2937 (`while (!task.IsCompleted) Thread.Sleep(1)`, the fault is never read).
- Suggestion: await the task; on a fault, fail the scope, log, and tell the user.

**10. "Convert all textures to PNG" stops halfway without telling the views**
- Kind: error. Severity: minor. When: after. Proven. Effort S, low risk.
- Where: TombEditor/Texturing/LevelTextureFiles.cs:215-250.
- Failing input: three textures, answer No for the third. The first two already have a new path, but `LoadedTexturesChange` is not raised. A texture that is already PNG is offered for overwriting by itself, and the message always says "TGA".
- Suggestion: skip PNG files, check for load errors first, ask all questions first, and raise the event whenever something changed.

**11. A second start with a `.prj` file does nothing**
- Kind: error. Severity: minor. When: after. Proven. Effort S, low risk.
- Where: TombEditor/Program.cs:149-152 (result of `Send` ignored; only `.prj2` is passed on), TombEditor/MainWindow.Shell.cs:87 (compares `.prj2` with case), TombLib/Utils/SingleInstanceManagement.cs (ANSI text).
- Failing input: an editor is running, and the user double-clicks `old.prj` (supported at Program.cs:327): the new process ends silently. `LEVEL.PRJ2` is sent and then dropped. A path with characters outside the ANSI code page arrives broken.
- Suggestion: accept both extensions without case, send Unicode, and bring the running editor to the front when nothing was sent.

**12. "Unlock and continue?" unlocks but does not continue**
- Kind: error. Severity: minor. When: after. Proven. Effort S, low risk; RoomGroupTests pins it.
- Where: EditorActions.cs:2513-2536; callers RoomInteractiveCommands.cs:138, DepthBar.cs:335, Panel2DMap.Input.cs:368.
- Suggestion: return false after the unlock, or change the question. Same in origin/develop.

**13. Undo of a new room has no redo and drops the redo list**
- Kind: inconsistent. Severity: minor. When: after. Proven. Effort S-M, low risk.
- Where: EditorActions.cs:1440-1458; TombEditor/Undo.cs:84-96.
- Keep: `RoomStructureUndoInstance`, which all other room commands use. `AddRoomUndoInstance` can then go.

**14. Realign and convert to quads push an empty undo step when nothing changes**
- Kind: inconsistent. Severity: minor. When: after. Proven. Effort S, low risk.
- Where: TombEditor/Commands/SectorServices.cs, `Realign` and `ConvertToQuads`. The other sector cores compare first.

**15. Two block-and-reset pairs are not safe against an exception**
- Kind: error. Severity: minor. When: after. Suspected (I found no input that makes them throw). Effort S, no risk.
- Where: Undo.cs:895-907 blocks undo and raises the counter before `LevelSettingsSnapshot.Capture`; a throw there blocks undo until restart. EditorActions.cs:2738-2753 sets and resets FastMode without `finally`.
- Suggestion: capture first; use try/finally.

**16. A failed undo step warns and then also throws into the old command**
- Kind: error. Severity: minor. When: after. Suspected (missing: whether a key or menu still reaches the table entry). Effort S.
- Where: TombEditor/Undo/LegacyUndoBridge.cs:611-617; GeneralInteractiveCommands.cs:32-33.
- Suggestion: route the table entries for Undo and Redo to the contributor, or do not rethrow there.

**17. SetPortalOpacity marks the level as changed when nothing changed**
- Kind: inconsistent. Severity: minor. When: after. Proven. Effort S, no risk.
- Where: EditorActions.cs:3406-3412.

**18. 29 `I...Services` interfaces with one implementation each**
- Kind: over-engineered. Severity: none. When: after. Proven. Effort M, low risk.
- Where: TombEditor/Commands/**/I*Services.cs, 1,283 lines. Not one is named in Tests/.
- What: the interfaces repeat every signature and carry the docs; the classes say `<inheritdoc />`. A change to one command touches both.
- Suggestion: move the docs into the classes, register the classes, and delete the interfaces. IObjectServices and IRoomServices are gone; 28 files with 959 lines are left. Largest: ISectorServices, ITexturingServices. Keep the interfaces with real doubles in the tests: IGameLauncher, IRecentLevelFiles, IClipboardQuery, IGraphicsDeviceSource.

**19. Two ways to capture the state of the same object for undo**
- Kind: structure. Severity: none today (no property is lost now). When: after. Proven. Effort M, medium risk (undo).
- Where: `ChangeObjectPropertyUndoInstance` (Undo.cs:279-409: an `object[]` read back by index and cast) against `ObjectStateCaptures` with `ObjectStateUndoInstance`. Users of the old one: CameraServices.cs:122, LightServices.cs:199, ObjectServices.cs:632, FlybyCameraEditing.cs:36, EditorActions.cs:206, 803, 2566, 2579, 2590, 2609, MoveableWindowViewModel.cs:93, StaticWindowViewModel.cs:170, PaletteGrid:179, FlybyTimelineViewModel.Properties.cs:101 and .Selection.cs:354.
- What: a new property must be added in two places; the old one already misses camera, memo and the play mode of a sound source.
- Keep: `ObjectStateCaptures`; add the wad object id for moveables and statics and one `PushObjectState(obj)` helper. Do it with 3.

**20. `FaceTexturing.GetFaces` holds the same 40 lines five times**
- Kind: structure. Severity: none. When: after. Proven. Effort S-M, low risk (a pure function, easy to test).
- Where: TombEditor/Texturing/FaceTexturing.cs:425-629.
- Suggestion: a table from direction to its three faces, and one body: about 40 lines instead of 205. Return a small record instead of `float[2]`.

**21. The names "Legacy..." mark the only undo history the editor has**
- Kind: readability. Severity: none. When: after. Proven. Effort M, low risk.
- Where: TombEditor/Undo/: LegacyUndoBridge (710 lines), LegacyStepEntry, LegacyStepEventArgs, LegacyRunMark, LegacyUndoTexts.
- What: a new reader takes it for code on its way out. `EditorUndoManager` still derives from the TombLib `UndoManager`, whose stacks it does not use.
- Suggestion: rename (`EditorUndoHistory`, `UndoStepEntry`, ...). Later, cut the inheritance.

**22. The XML part of `HotkeySets` is used only by tests**
- Kind: remains. Severity: none. When: after. Proven. Effort S-M, low risk.
- Where: TombEditor/Hotkey.cs:122-233 (IXmlSerializable, ReadXml, WriteXml, ParseHotkeys, ICloneable). Production only uses `new HotkeySets(layout)` (HotkeyXmlMigration.cs:84, TombEditorKeyContributor.cs:41).
- Suggestion: move it to the test project or delete it with its tests.

**23. Dead members and parameters**
- Kind: remains. Severity: none. When: after. Proven. Effort S, no risk.
- Where: `CommandHandler.GetCommand(string, CommandArgs)`, `GetCommand(string, Func<CommandArgs>)` and `ResolveCommandArgs` in TombEditor/CommandHandler.cs; `CommandArgs.KeyData` (Commands/CommandArgs.cs:16), used only by them; `backupPos` (Undo.cs:430); `newLevelSettings` (RoomClipboardData.cs:150); `newAlternateRoomIndex` (EditorActions.cs:2390).
- An unused `IWindowOwner owner` in EditorActions.cs at 1367, 2445, 2495, 3251, 3286, 3294, 3314, 3363, 3397, 3415.

**24. The rule that switches the game version for a wad is written twice**
- Kind: structure. Severity: none today. When: after. Proven. Effort M, medium risk.
- Where: LevelSetupServices.cs:495-525 (agent) and EditorActions.cs:2983-3022 (user). Adding a wad also has two paths.
- Suggestion: one rule in Core that returns the new version and the notes; both callers show it in their own way.

**25. The lists of what changed are built in three ways**
- Kind: inconsistent. Severity: none. When: after. Proven. Effort S, low risk.
- Where: `AddIf` in ChangedValues.cs (ObjectPropertyEdit, RoomServices); its own `AddIfChanged` in LightSettingsRules; manual `if ... changed.Add` in CameraServices, VolumeServices, TriggerServices, ImportedGeometryServices, LevelSetupServices.
- Keep: `AddIf`.

**26. The two "set-flag" commands do not do the same**
- Kind: inconsistent. Severity: minor (an agent that repeats a call turns the flag off again). When: after. Proven. Effort S, low risk.
- Where: `sectors.set-flag` only toggles (SectorCommandArguments.cs:284, SectorServices.cs:371-393); `rooms.set-flag` takes an optional value (RoomCommandArguments.cs:261, RoomServices.cs:374).
- Keep: the optional value of the rooms command.

**27. The settings change is wrapped by hand in about 14 places**
- Kind: structure. Severity: none. When: after. Proven. Effort S, low risk.
- Where: `EnsureNoChangePending` followed by `UpdateLevelSettingsWithUndo` in ImportedGeometryServices.cs:110, the Rules services :100, LevelBuildServices.cs:222, TexturingServices.cs:349, 387, 421, 441, 514, 551, LevelSetupServices.cs:221, 293, 313, 339, 359.
- Suggestion: one method that does both, so no new command can forget the check.

**28. Small rules that exist twice**
- Kind: structure. Severity: none. When: after. Proven. Effort S, low risk.
- Where: the tint check (ImportedGeometryServices.cs:25, 285 and ObjectPropertyEdit.cs:413); the colour check (LevelSetupServices.cs:662 and LightSettingsRules.cs:131); `MaxLoadedFiles` (TexturingServices.cs:47 and LevelSetupServices.cs:30); `CheckNotLoaded` (TexturingServices.cs:744 and LevelSetupServices.cs:691); the script id allocation (EditorActions.cs:1232-1250 and 1253-1285).

**29. The contributor base repeats one chain six times, and the interactive table only forwards**
- Kind: over-engineered. Severity: none. When: after. Proven. Effort S, low risk.
- Where: TombEditor/Commands/CommandGroupContributor.cs (title, category, description in six factory methods); InteractiveCommandTable (49 lines around one `Action`).
- Suggestion: one private `Describe`; let the table own its list and the check for duplicate names.

**30. Seven or eight files for a group with one command**
- Kind: over-engineered. Severity: none. When: after. Proven. Effort S-M, low risk.
- Where: LevelGuide, AgentSession, Seams, Blueprints, Placeables, Playability under TombEditor/Commands/.
- Suggestion: after 18, keep ids, arguments and results of such a group in one file. Leave the large groups as they are.

**31. The remarks of `TombEditorAgentRules` retell the command lists by hand**
- Kind: readability. Severity: none. When: after. Proven. Effort S, no risk.
- Where: TombEditor/Agent/TombEditorAgentRules.cs:37-102.
- What: 65 dense lines name the commands that the pinned lists below already hold; they will go stale. Keep the reasons (selection, history, what is left out) and drop the lists.

**32. Remarks that tell the past**
- Kind: remains. Severity: none. When: after. Proven. Effort S, no risk.
- Where: about 22 places ("as the old command did", "declared exactly as before", "moved here"), for example RoomInteractiveCommands.cs:18, 232; ObjectInteractiveCommands.cs:24, 156; ObjectsCommandContributor.cs:37; InteractiveCommandStates.cs:20, 26; RoomServices.cs:20; SurfaceCommand.cs:16; HotkeyXmlMigration.cs:60; EditorKeyMap.cs:43; CommandRefusedException.cs:14, 33, 40; KeyBindingEditSession.cs:18, 23; SectorSelectionArguments.cs:13; LegacyUndoBridge.cs:24.
- Suggestion: say what the code does now. The history is in git.

**33. Fixed English texts beside translated ones**
- Kind: inconsistent. Severity: minor (a translated editor shows mixed languages). When: after. Proven. Effort M, low risk.
- Where: DeletionNotice.cs, LevelTextureFiles.cs, ResourceChangeScope.cs:74, LevelSettingsSnapshot.cs:327, MainWindow.xaml.cs:623, 806, `EditorSurfaceBindings.s_panelTabTitles`, ObjectInteractiveCommands.cs, EditorActions.cs.
- Keep: the language files.

**34. `LegacyUndoTexts` holds a second copy of the English texts**
- Kind: structure. Severity: none. When: after. Proven. Effort S, low risk.
- Where: TombEditor/Undo/LegacyUndoTexts.cs:16-49; LegacyUndoBridgeTests.cs:520 exists only to keep the copies equal.
- Suggestion: fall back to the key or to the English file.

**35. The layout code of the main window belongs in a class of its own**
- Kind: structure. Severity: none. When: after. Proven. Effort M, medium risk (saved layouts).
- Where: TombEditor/MainWindow.xaml.cs:813-1119 (load, save, menu; two ways to recreate a panel), in a file of 1,119 lines.

**36. `LevelSettingsSnapshot` is the hardest file to follow in the undo code**
- Kind: readability. Severity: none. When: after. Proven. Effort M, medium risk.
- Where: TombEditor/Undo/LevelSettingsSnapshot.cs (598 lines; reflection, about a dozen changing fields).
- Suggestion: split the reflection compare and copy from the state of one restore. Do not change its behaviour.

**37. Small slips**
- Kind: readability. Severity: none. When: after. Proven. Effort S, no risk.
- TombEditor/Rooms/RoomSplitting.cs: the name of the flip room of a split room has an unbalanced ")". TombLauncher.cs:170: the comment says 2 seconds, the limit (:150) is 4000 ms. EditorActions.cs switches `#nullable` 14 times.

## Known entries
I found no entry in the scout reports or the open work to be wrong.

## Not looked at
- Not read or only skimmed: KeyBindingMigrations, the body of HotkeyXmlMigration, TombEditorKeyGate, TombEditorKeys and the override store, SplitHighlightKeys, ShortcutToolTipConverter, ObjectDetailsReader, CompileLog, LevelGuideServices.
- Only samples: the *Arguments, *Results and *CommandIds files, and the contributors.
- Tests only by search. Nothing was built or run, so every finding rests on reading.
- Dialog view models only where a command of this area opens them.
