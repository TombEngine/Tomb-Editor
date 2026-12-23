# tombeditor-views: TombEditor/Features/** and TombEditor/Controls/** (393577b4e)

Read only: nothing built, nothing run. "Proven" means proven by reading the code, against `origin/develop` where the old form exists.
Paths are relative to `TombEditor/` unless they start with another top folder. `Dialogs/` = `Features/Dialogs/`, `Dock/` = `Features/DockableViews/`.

## Verdict

- It can ship once findings 1 to 3 are fixed. They are new since the move from WinForms, lose level data or hide settings, and each is a fix of a few lines. Finding 4 is old, but its fix is one line, so take it along.
- Debt: **light to medium**. Dialogs, dialog host, view models of the options, rooms, sector, object list and search panels are clean and alike.
- The debt that is left sits in few places: content browser, palette and item properties panels (logic in code-behind), the trigger window, English texts in code, window set-up repeated in 18 dialogs, missing undo steps.
- Panel3D and the 2D map are the old engine code on a new surface. Good enough; do not rewrite them for this release.

## Findings

### 1. The static mesh window sets the OCB to 0
error, **blocker**, proven, **before the merge**
- Where: `Dialogs/Static/StaticWindowViewModel.cs:27` (`_ocbText = "0"`), constructor `:55-74`, `Confirm` `:164-171`.
- Wrong: the constructor reads the OCB into `_newOcb` and the check boxes, but never into `OcbText`. `Confirm` writes `OcbText`. The WinForms form set the text on load (`FormStatic.cs:31`).
- Input: TRNG level, double-click a static with OCB 8, press OK. The OCB is 0. The box shows 0 while the check boxes show the real flags.
- Suggestion: set `_ocbText = staticMesh.Ocb.ToString()` in the constructor; add a test "open and OK changes nothing" (no test uses this view model).
- Look at the same time: `:134` writes the text as `ushort`, `:164` parses it as `short`. An OCB with the top bit set cannot be confirmed after a click on a check box.
- Risk: none. Effort: S.

### 2. A click on a folder in the event set editor takes the event set away from the volume
error, serious, proven, **before the merge**
- Where: `Dialogs/EventSetEditor/EventSetEditorWindowViewModel.cs` `OnSelectedNodeChanged` (:296, `SelectedSet = value?.Set`), `OnSelectedSetChanged` (:462, `_instance!.EventSet = value`); also through `SelectFolderNode` (:341, :388, :391).
- Wrong: a folder row has no set, so the volume gets `null`. In WinForms a folder click only cleared the editor fields (`FormEventSetEditor.cs:574-599`).
- Input: open the editor on a volume that has a set, click a folder (or create, rename or delete one), press OK. The volume has no event set any more, without a word.
- Suggestion: write `null` to the volume only in `UnassignSet` (and when the set itself is deleted). Add a test beside `EventSetUndoTests`.
- Risk: low. Effort: S.

### 3. The event set editor hides the activators and the volume options when they are needed
error, serious, proven, **before the merge**
- Where: `EventSetEditorWindowViewModel.cs:52` (`ShowVolumeOptions`), `FollowVolume` :166-182, `RefreshCommandStates` :882-887; `EventSetEditorWindow.xaml:33,78,161`.
- Wrong, a: the row of activators (xaml:161) is bound to `ShowVolumeOptions`. Opened without a volume, the editor hides it, so the activators of a set cannot be seen or edited. WinForms hid them only for global event sets.
- Wrong, b: `FollowVolume` never raises `ShowVolumeOptions`. Open the window without a volume, then select a volume in the 3D view: Enable, Adjacent rooms, Unassign and Activators stay hidden. The other way round they stay visible with nothing behind them.
- Wrong, c: `UnassignSetCommand` is not told when the selected set changes, so its button can stay grey.
- Suspected: for a volume without a set, `SelectedSet = _instance?.EventSet ?? SelectedSet` goes on showing the set of the previous volume, and picking that same set then assigns nothing. Missing: a run.
- Suggestion: bind the activators to "not global"; raise `ShowVolumeOptions` in `FollowVolume`; add the command to `RefreshCommandStates`.
- Risk: low. Effort: S.

### 4. Undo of a room move in the depth bar moves the room by the wrong height
error, serious, proven, old (same in develop); one line, so take it along before the merge
- Where: `Features/Map2D/DepthBar.cs:407-408` and `:419`; `Undo.cs:763`.
- Wrong: the move uses `Clicks.ToWorld(delta)`, the undo step gets the plain clicks.
- Input: drag a room up 10 clicks in the depth bar (2560 units), press Ctrl+Z. The room goes down 10 units and stands off the height grid. Redo is wrong in the same way.
- Suggestion: `new VectorInt3(0, Clicks.ToWorld(_overallDelta), 0)`.
- Risk: none. Effort: S.

### 5. Ctrl+drag in the 2D map leaves an undo step for a move that did not happen
error, minor, proven, old, after
- Where: `Features/Map2D/Panel2DMap.Input.cs:376-381` and `:261`.
- Wrong: `_overallDelta` grows even when `moveRooms` is false (copy mode), and again at each mouse move.
- Input: Ctrl+drag a room by less than the distance that starts the copy, let go, Ctrl+Z. A room that never moved now moves.
- Suggestion: keep the distance for the copy threshold apart from the delta for the undo; count the latter only when rooms move.
- Risk: low. Effort: S.

### 6. Changes that are stored in the level but do not mark it as changed
error, minor (the edit can be lost without a question), proven, old, after
- Where: `Dock/TexturePanel/MainTextureMapView.cs:55,66` (default texture), `Dock/PalettePanel/PaletteGrid.cs:276` and `PaletteView.xaml.cs:77` (palette), `Dock/ContentBrowser/ContentBrowserView.Bridge.cs:190-192` (favorites), `Features/ContextMenus/MaterialObjectWpfContextMenu.cs:134` ("Copy Lua name" gives the object a new name).
- Input: open a level, set a default texture, close the program. No question to save; the default texture is gone.
- Suggestion: one method on the editor for each that writes the value and raises the change, as the other level settings do.
- Risk: low. Effort: S.

### 7. Five object dialogs and the item properties panel make no undo step
error (missing undo), minor, proven, old, after
- Where: `EditorActions.cs:693-849` (camera, sprite, sink, sound source, trigger, memo only send `ObjectChange`); `Dock/ItemPropertiesPanel/ItemPropertiesView.xaml.cs:119-123`.
- Input: change the timer of a trigger in its dialog, OK, Ctrl+Z. The step before that one is undone, the timer stays. An agent command that makes the same change can be undone.
- Suggestion: the parts exist (`ObjectStateCaptures.Trigger/Camera/Sprite/Memo/SoundSource/LuaProperties`, `ObjectStateUndoInstance`; `Commands/Objects/ObjectLuaProperties.cs:86` shows the use). Let one place push the step when a dialog is accepted, and take the pushes out of the Moveable (:93) and Static (:170) view models.
- Risk: low. Effort: M.

### 8. Cancel in the event set editor restores the wrong volume
error, minor, proven, old, after
- Where: `EventSetEditorWindowViewModel.cs:34`, `:100-101`, `RestoreState` `:854-880`.
- Wrong: `_backupVolumeState` holds "Enabled" and "Adjacent rooms" of the volume the window opened on, but they are written to the volume selected last. Volumes that had no set and got one keep it, although that set is no longer in the list.
- Input: open on volume A (enabled), select volume B (disabled), Cancel. B is now enabled.
- Suggestion: restore from the snapshot that the undo step already takes, and drop the second backup. Less code, and correct.
- Risk: low with a test. Effort: S.

### 9. Closing a dialog by its X keeps the color that was tried out
error, minor, proven, old, after
- Where: `Dialogs/Moveable/MoveableWindowViewModel.cs:113`, `Dialogs/Static/StaticWindowViewModel.cs:178`, `Dialogs/ImportedGeometryEditor/ImportedGeometryWindowViewModel.cs:185`; `Dialogs/SoundSource/SoundSourceWindowViewModel.cs:118,125`.
- Wrong: the old color comes back only in the `Cancel` command, and without telling the 3D view. In the sound source dialog the X leaves the test sound playing.
- Suggestion: do it in `OnClosed()` when the result is not true, as the Transform and flyby camera dialogs do. See 22.
- Risk: low. Effort: S.

### 10. Null reference on imported geometry without a model
error, minor, proven by code (first two), after
- Where: `Features/ContextMenus/MaterialObjectWpfContextMenu.cs:99` (`geo.Model.Info`), `EditorActions.cs:872` (paste). Suspected: `Controls/Panel3D/MouseHandler/Panel3DMouseDown.cs:294` puts a null model into `ChosenItems` on Alt+click.
- Input: right-click an imported geometry whose model was removed from the level settings, "Reload imported geometry". The crash question appears.
- Suggestion: leave the menu item out, and skip such instances, when `Model` is null.
- Risk: none. Effort: S.

### 11. The clipboard is written directly in nine places
error, minor, proven, after
- Where: `Commands/Objects/ObjectInteractiveCommands.cs:260,324`, `EditorActions.cs:4010`, `MaterialObjectWpfContextMenu.cs:124,135`, `Dialogs/Operation/OperationDialogWindow.xaml.cs:44`, `Dialogs/EventSetEditor/NodeEditorViewModel.cs:519`, `Dialogs/LevelSettings/LevelSettingsWindow.xaml.cs:72`, `Dialogs/Trigger/TriggerWindowViewModel.cs:301,308`.
- Input: copy while another program (remote desktop, clipboard manager) holds the clipboard. `SetText` throws and the crash question appears.
- Suggestion: use `ClipboardText.SetTextOrLog`, which exists for this in TombLib.WPF.
- Risk: none. Effort: S.

### 12. OK in the level settings while wads load drops them
error, minor, proven, after
- Where: `Dialogs/LevelSettings/LevelSettingsWindowViewModel.cs:208-231` and `:269` onward.
- Wrong: OK, Apply and Cancel stay usable during `AddWadsAsync` and `AddSoundCatalogsAsync`. The rows are added after the settings were taken over.
- Input: add a large wad, press OK at once. The wad is not in the level, without a message.
- Suggestion: OK and Apply can run only when neither command `IsRunning`.
- Also: the state of a wad row is not refreshed when the game version changes (`NotifyGameVersionChanged` :318-338).
- Risk: low. Effort: S.

### 13. The flatten tool drops extra ceiling splits
error, minor, proven, old, after
- Where: `Controls/Panel3D/MouseHandler/Panel3DMouseMove.cs:277-280`; the floor at :269-272 is right.
- Wrong: the list is cleared, then the loop runs to the count of that cleared list, so nothing is copied.
- Input: TombEngine room, ceiling with an extra split, drag the flatten tool over other sectors. They lose their ceiling splits and get none.
- Suggestion: count `_toolHandler.ReferenceSector.ExtraCeilingSplits`. Suspected besides: the reference is the live sector, so painting over it clears its own splits; copy them when the stroke begins.
- Risk: low. Effort: S.

### 14. The texture map stops listening once it is unloaded
error, minor, code proven, effect suspected, after
- Where: `Controls/WpfTextureMapView.cs:25-26`.
- Wrong: it subscribes in the constructor, unsubscribes on `Unloaded`, and never subscribes again. After the texture panel is docked elsewhere or hidden and shown, option changes no longer redraw the map. Missing: a run that shows when AvalonDock unloads it.
- Suggestion: subscribe on `Loaded`. Risk: none. Effort: S.

### 15. Small wrong results
error, minor, proven unless marked, after; S each, low risk
- `Dock/ItemBrowser/ItemBrowserViewModel.cs:198`: after a wad reload the panel jumps to the first item, because it compares objects and the reload makes new ones. Compare the id.
- `Dock/PalettePanel/PaletteGrid.cs:178-179`: a click pushes an undo step even when the object cannot be colored (:241 leaves after that).
- `Dialogs/TextureRemap/TextureRemapWindowViewModel.cs:190`: animated textures are remapped without undo; the rooms are undoable. The agent command (`Commands/Texturing/TexturingServices.cs:332-348`) shows the right form.
- `Dialogs/EventSetEditor/ArgumentViewModel.cs`: showing an event writes its arguments back; an argument that names a missing object becomes the first object of the list.
- `Dialogs/EventSetEditor/LevelScriptViewModel.cs:192-202`: Browse writes the script path to the level at once, Cancel does not take it back. That the level is not marked as changed is suspected.
- `Features/Map2D/Panel2DMap.Input.cs`: a double-click on the depth bar also adds a depth probe on the map behind it.

### 16. The content browser is a view with an application inside
structure, none for the user, proven, after
- Where: `Dock/ContentBrowser/ContentBrowserView.xaml.cs` (646 lines), `ContentBrowserView.Bridge.cs` (457), `ContentBrowserViewModel.cs` (615).
- Wrong: the code-behind holds the editor, the thumbnail queue, file drop and favorites. The view model raises nine events only so that the "bridge" can act on them. Its neighbour `ItemBrowserViewModel` simply takes the editor.
- Also: the thumbnail cache has keys with wad time stamps although it is emptied at every reload; loading a level rebuilds the content browser three times and the item browser twice.
- Suggestion: the view model takes the editor; the thumbnail queue becomes its own class; the bridge file goes. One rebuild per level load.
- Risk: medium. Effort: L.

### 17. The flyby timeline holds a property editor that nobody can see
remains, none, proven, old, after
- Where: `Features/FlybyTimeline/ViewModel/FlybyTimelineViewModel.Properties.cs` (whole file, 146 lines), the fields `CameraSpeed`, `CameraFov`, `CameraRoll`, `CameraRotationX/Y`, `CameraTimer`, `CameraFlags`, `CanEditProperties` and their upkeep in the other parts; `FlybyCameraItemViewModel` (`Number`, `Timecode`, `IsSelected`, `RoomName`).
- Wrong: `FlybyTimelineView.xaml` binds none of them and no code outside the view model or test reads them. Of the item only `Camera` and `IsDuplicateIndex` are read. The constructor `FlybyPreview(level, sequence, camera)` has only a test as its caller (`FlybyPreviewTests.cs:84`).
- Suggestion: delete; the item becomes a record of two values.
- Risk: low (the compiler finds the rest). Effort: S/M.

### 18. Three panels keep their logic in the view
structure, none, proven, after
- Item properties: `ItemPropertiesView.xaml.cs` (124 lines) has no view model of its own; it picks definitions, writes texts and sends the OCB warning on every change of the object.
- Palette: `PaletteGrid.cs` and `PaletteView.xaml.cs` read `Editor.Instance`, write level settings and start undo steps, beside a `PaletteViewModel` that does part of the same.
- `ItemBrowserView`, `ImportedGeometryBrowserView`, `SectorOptionsView`, `TriggerListView` subscribe to editor events a second time beside their view models.
- Suggestion: move the logic to the view models; keep only drawing and mouse input in `PaletteGrid`. This is also the place to fix 6 and 7.
- Risk: medium. Effort: M.

### 19. The trigger window computes its parameters in code-behind
structure, none, proven, after
- Where: `Dialogs/Trigger/TriggerWindow.xaml.cs:90-172`, `TriggerWindowViewModel.cs` (`SetCurrentParameters`, `SetCurrentParametersAfterRangeUpdate`).
- Wrong: the chain "type decides target, target decides timer" is engine knowledge, lives in events of controls, needs a guard against itself and cannot be tested.
- Suggestion: bindable parameter and range pairs in the view model, one method that recomputes the ranges.
- Risk: medium (order matters for TRNG); write tests of the ranges first. Effort: M.

### 20. Dialogs whose view copies state by hand
structure, none, proven, after
- Where: `Dialogs/ResizeRoom/ResizeRoomGridControl.cs` and `ResizeRoomWindow.xaml.cs`, `Dialogs/FootStepSounds/FootStepSoundsWindow.xaml.cs`, `Dialogs/BumpMaps/BumpMapsWindow.xaml.cs`, `Dialogs/TextureRemap/TextureRemapWindow.xaml.cs`.
- Wrong: the views listen to `PropertyChanged` or own events and push values into the control. The foot step and bump map files are the same but for names and one click handler.
- Suggestion: dependency properties on the controls and bindings; one shared base for the two texture sound/bump windows.
- Risk: low. Effort: M.

### 21. Each dialog asks for its own window placement
inconsistent, none, proven, after (**best cleanup for its size**)
- Where: `WindowPlacementStore.Remember(this, Editor.Instance.Settings, "X")` in 18 code-behinds: Transform, FindTextures, FootStepSounds, Moveable, Options, EventSetEditor, RoomProperties, FlybyCamera, TextureRemap, Sprite, Search, Static, ImportedGeometry, Memo, ReplaceObject, LevelSettings, Trigger, BumpMaps.
- Wrong: `DialogHost.Show` already takes a `DialogPlacement` (used by `MaterialEditorDialog.cs:20` and WadTool `AnimatedTextureChanges.cs:37`), so there are two ways.
- Suggestion: put the key into `EditorDialogCatalog`, where each dialog is registered anyway. Many code-behinds are then empty, and `Editor.Instance` leaves the views. Keep the present key strings, or users lose their window sizes.
- Risk: low. Effort: M.

### 22. The end of a dialog has six names
inconsistent, none, proven, after
- Where: own `Closed +=` in FindTextures, Options, EventSetEditor, SoundSource, RoomProperties, FlybyCamera, ResizeRoom, Sprite, Search, ImportedGeometry, ReplaceObject and LevelSettings windows, leading to `Cleanup`, `Dispose`, `Detach` or `OnWindowClosed`; `DialogViewModel.OnClosed()` in Transform, FootStepSounds and BumpMaps.
- Suggestion: keep `OnClosed()`, which the dialog host calls. Panels keep `Cleanup`.
- Risk: low. Effort: M. Solves 9 on the way.

### 23. English texts beside translated ones
inconsistent, none while English is the only language, proven, after
- Where: `TriggerListViewModel`, `ItemBrowserViewModel`, `ItemPropertiesView`, `TexturePanelViewModel.OpenMaterialEditor`, `ContentBrowserViewModel`, `StatisticsBarViewModel`, `EditorToolbarView`, all of `Features/ContextMenus`, `AmbientLightEditor`, `UpdateActions`, `OldInstallActions`, `ImportedGeometryWindowViewModel` (lighting models), file filters in LevelSettings and LevelScript, `OptionsWindowViewModel.ReportCommit`, `FunctionListWindow`, `SpriteWindow`, `Panel3DLabels`, `Panel2DMap`, the flyby messages (one of them written twice).
- Suggestion: menus and panels first. Keep `ILocalizationService`; `AppLocalization.Instance[..]` and `LevelSettingsStrings.Get` are second ways to the same texts.
- Risk: none. Effort: L, in pieces.

### 24. The toolbox lists its 21 tools three times
over-engineered, none, proven, after
- Where: `Features/Panel3D/ToolPalette/ToolboxViewModel.cs` (21 `Is...Checked` flags, 21 assignments) and its XAML.
- Suggestion: one `SelectedTool` property and an enum-to-bool converter or a list of tool entries. Its summary ("icon assignment remains in code-behind", :14-16) is untrue; the icons are at :23-25.
- Risk: low. Effort: M.

### 25. The object brush reads 14 settings for every candidate
over-engineered, none, proven, after (fits the planned lane L45)
- Where: `Features/Panel3D/ObjectBrush/Helper.cs` (`Brush(editor)`), `Actions.cs` (static `_strokeUndoList`, `MouseDirectionAngle`).
- Wrong: each access rebuilds all settings, also inside the placement loop. The position cache is built by the same code in two methods; the pencil fills a cache that is always empty.
- Suggestion: a stroke object made on mouse down that holds settings, undo list and cache.
- Risk: low. Effort: M.

### 26. "Apply to selected rooms" finds properties by their display name
over-engineered, minor, proven, after
- Where: `Dialogs/RoomProperties/RoomPropertiesWindowViewModel.cs:74-111`.
- Wrong: for each room and row it walks all properties and compares display texts. Two properties with the same display name would both be written, and a translated name would write none. `PropertyRow.Name` exists and is unused.
- Suggestion: keep the `PropertyInfo` in the row.
- Risk: low. Effort: S.

### 27. Dropping objects into the 3D view has two paths
over-engineered, none, proven, after
- Where: `Controls/Panel3D/MouseHandler/Panel3DMouse.cs`, `OnMouseDragAndDrop`.
- Wrong: one branch for a single item, one for an array, both build the instances again, though `Helpers.CreateObjectInstance(IWadObject)` exists.
- Suggestion: treat a single item as an array of one. Risk: low. Effort: S.

### 28. Lines that do nothing: `_ = ...WithKeysFor(this)`
remains, none, proven, after
- Where: `TransformWindowViewModel.cs:53`, `FootStepSoundsWindowViewModel.cs:55`, `SinkWindowViewModel.cs:22`, `ChooseRoomWindowViewModel.cs:36`, `SpriteWindowViewModel.cs:38`, `SelectRoomByTagsWindowViewModel.cs:26`, `MemoWindowViewModel.cs:22`, `QuickItemGroupWindowViewModel.cs:31`; WadTool: `NewWad2` :21, `BlendCurveEditor` :26, `SelectSlot` :42.
- Wrong: the result is thrown away and the call has no effect; the constructor parameter is there only for it.
- Suggestion: delete line and parameter. Risk: none. Effort: S.

### 29. Focus on open is done in two ways
inconsistent, none, proven, after
- Where: by hand in the Sink, SelectRoomByTags, ChooseRoom, Memo and Moveable windows; by `FocusOnLoadBehavior` in SoundSource, Static and QuickItemGroup.
- Suggestion: keep the behavior. Risk: none. Effort: S.

### 30. View models are written in mixed styles
inconsistent, none, proven, after
- Where: hand-written `SetProperty` beside `[ObservableProperty]` in the TexturePanel, ItemBrowser, ImportedGeometryBrowser, TriggerList, Lighting and LevelSettings (sound filter) view models; fields without underscore in the RoomOptions and SectorOptions view models; loggers named `Logger`, `_logger`, `logger` and `s_logger`; the editor sometimes as `editor ?? Editor.Instance`, sometimes read directly.
- Suggestion: keep the attribute, `_x`, `s_logger`, and the optional parameter that tests can fill.
- Risk: none. Effort: M, by the file when it is touched.

### 31. Small duplicates
inconsistent, none, proven, after; S each
- Records "value and name" per dialog: `DofModeItem`, `SoundPlayModeItem`, `TextureSearchTypeItem`, `ScopeItem`, `LightingModelOption`. One generic record will do.
- Five code bits packed by hand in the Moveable (`:61-65`, `:96-100`) and Trigger view models; `FlybySequenceHelper.GetFlagBit/SetFlagBit` does it already.
- `SetSectorColoringInfoPriority` in `TriggerListViewModel.cs:74` and `SectorOptionsViewModel.cs:177`.
- "Find next, wrap around" in SoundSource, KeyboardLayout, `SetTreeSearch` and `FunctionListWindow`.
- Paint grid size to factor, twice in `Panel3DMouseMove.cs`.

### 32. Dead code
remains, none, proven, after; S
- `SetOwnerFromHwnd` in `Dialogs/WadPreview/WadPreviewWindow.xaml.cs:76` and in `Dialogs/TexturePreview/TexturePreviewWindow.xaml.cs:50`: no callers.
- `NodeEditorView.xaml.cs:294` (`OnKeyDown`): the window handles the same keys earlier (`EventSetEditorWindow.xaml.cs:89`).
- 24 `[DesignerSerializationVisibility]` attributes in `Controls/Panel3D/Panel3D.cs`: they speak to the WinForms designer. The same in five `WadTool/Controls/PanelRendering*.cs`.

### 33. Comments that tell the past, and odd names
readability, none, proven, after; S
- `Controls/Panel3D/Panel3D.cs:187`, `Panel3DLabels.cs:15,33,187-188`, `Panel3DObjectBrush.cs:31`, `Features/Map2D/Panel2DMap.cs:62,247`, `DepthBar.cs:730`, `EditorToolbarView.xaml.cs` (summary): they compare with a renderer or control that is gone.
- `FlybyTimelineView.xaml.cs:33` and `FlybyTimelineViewModel.cs:204`: "previous owner" and `parentForm`; it is the owner window.
- `DepthBar.cs:518` has a swear word; `groupGetArea` (:607) and `groupBuildRoomSequences` start in lower case.
- `#nullable enable` stands in the wrong place in `MoveableWindow.xaml.cs` and `TextureRemapWindow.xaml.cs`.

### 34. Four flags guard the event set editor against itself
readability, none, proven, after (with the planned split)
- Where: `EventSetEditorWindowViewModel.cs`: `_repopulating`, `_syncingTreeSelection`, `_lockTree`, `_lockUi`.
- Wrong: selected node, selected set and set of the volume are three states that write each other. Findings 2 and 3 come from that.
- Suggestion: the selected node is the one state; the set follows from it; the volume is written only by the user's commands.
- Risk: medium. Effort: M.

### 35. The 2D map redraws everything at each mouse move
readability/performance, minor, suspected, after
- Where: `Features/Map2D/Panel2DMap.Input.cs` and `Panel2DMap.Rendering.cs`. WinForms redrew only the depth bar column. Missing: a measurement on a large level.
- Suggestion: measure; if slow, draw the depth bar as its own visual. Effort: M.

## Good as it is

- `EditorDialogCatalog`, `DialogHost`/`DialogViewModel`, `ToolbarButtonRegistry`, command palette, updates.
- View models: object list, sector options, room options, search, options commit, keyboard layout, player movement, flyby camera (edit session), transform, undo step of the bump map and foot step dialogs.
- Controls: `Panel2DGrid` with `SectorTileRenderer`, `GranularTextureMapView`, `EditorItemPreview`, settings snapshot of `Panel3D`, flyby preview and timeline control.

The items of `scout-tombeditor.md` that I met are right as far as I saw them; none is repeated here.

## What I did not look at

- `FlybySequenceCache.cs`, `FlybySequenceTiming.cs`, `FlybyTimelineControl.Rendering.cs`, `FlybyTimelinePalette.cs`.
- `ArgumentTemplateSelector`, `NodeLinkRenderer`, `NodeEditorKeyMap`, `NodeEditorView.xaml`, `ObjectBrush/Constants.cs`, `ToolHandler.cs` about :230-330.
- The XAML of most dialogs only in samples: bindings to missing names, tab order and access keys were not checked one by one.
- Nothing was run, so look, focus, docking and drawing speed are not judged.
