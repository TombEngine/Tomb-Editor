# How a command of Tomb Editor runs, and where its logic is

Two files of Tomb Editor held the work of every area at once: `Command.cs` (2,190 lines), the table of the interactive commands with
their bodies, and `EditorActions.cs` (6,378 lines, 202 static methods), what they and the views called. Both are gone. This document
describes what took their place, where new logic goes, and where each of the old methods is now. Paths are relative to the repository root.

Related: [editor-state.md](editor-state.md) (the state of the program and of the open level), [agents.md](agents.md) (the rules every agent command follows),
[tomblib-architecture.md](tomblib-architecture.md), section 7 (where new pure code goes).

## 1. How a command runs

**The command table.** `CommandHandler` (`TombEditor/CommandHandler.cs`) is a static table of `CommandObj` (name, friendly name, `CommandType`,
`Action<CommandArgs>`), filled by its static constructor, which makes one `InteractiveCommandTable` and passes it to the
`AddTo` of the block of each family: 336 entries are declared there, one line each. A loop of the Windows block adds
`SwitchLayout1` to `SwitchLayout10`, so the table holds 346 entries at run time (the count in the first line of
`Tests/TombEditor.Tests/Characterization/Goldens/CommandCatalog.txt`). The constructor sorts the table by type with a
stable sort, so the commands of one type keep the order in which they are declared; the keyboard layout dialog, the
default hotkeys (`Hotkey.cs`) and the key contributor list them in that order. `CommandArgs` carries the session of
the open level and the owner window of the dialogs. The name is the id that everything else uses: the menu
(`editor:EditorMenu.Command` in MainWindow.xaml), the toolbar (`ToolbarButtonRegistry`), the hotkeys and the key
bindings, the command palette, the view models that call `CommandHandler.GetCommand("Name")`, and the
characterization goldens.

**How an entry reaches the host.** Every entry of the table is claimed by exactly one command group (or the undo
contributor), which gives it to the command host of the workbench as an Interactive descriptor
(`InteractiveCommandDescriptors.Create`), run by `InteractiveCommandRunner` with the open level and the window of the moment. An entry
that no group claims would be in no catalog, so its menu item, button and key would run nothing;
`InteractiveCommandHostTests.EveryInteractiveCommandIsClaimedByExactlyOneGroup` guards that. Whether a menu item or a
toolbar button is enabled, shown or checked comes from `InteractiveCommandStates`, which gates the surfaces only, so a
key still runs a command that its menu item shows dimmed, as it always did.

**Command groups.** A group derives from `CommandGroupContributor` and passes a `CommandGroupClaim`: the types whose
entries it claims, single entries included whatever their type, single entries excluded (`Resolve` refuses a name that
is not in the table, an include that the types claim already, and an exclude of a type that is not claimed). The group
declares each claimed interactive id itself, with the shared descriptor of an entry, and no two groups claim the same
id, so the catalog holds each id once. Beside the interactive ids a group declares its cores: Actions
and Queries with `area.action` ids (`<Area>CommandIds.cs`), a typed arguments record and a typed answer
(`<Area>Arguments.cs`, `<Area>Results.cs`), made with `Core`, `CancellableCore` and `Query`. A core shows nothing: a bad
argument throws `CommandInvalidArgumentsException`, a state that cannot take the change throws `CommandRefusedException`
(the run ends as unavailable). The agent bridge reaches a core only when `TombEditor/Agent/TombEditorAgentRules.cs`
allows it. `AddTombEditorCommandGroups` registers each group with `AddCommandGroup<T>()`, once for the program, and
`AddTombEditorCommandServices` the services of the cores, once for each open level; a group takes them as `ICurrent<T>`.

Fifteen groups and the undo contributor claim the entries of the table, all 346 of the catalog golden: Geometry and Sectors (every entry of
their type; Sectors also `ToggleClassicPortalMirror` and the three portal opacity toggles, the commands of the selected portal), Rooms (every entry of its type but `EditAmbientLight` and `ToggleClassicPortalMirror`),
Lights (every entry of the type Lighting, plus `EditAmbientLight`), Objects (every entry of its type but `AddWad`,
`RemoveWads`, `ReloadWads` and `ReloadSounds`, plus `Delete`, `SelectAll`, `DeleteMissingObjects`, `DeleteAllObjects`,
`DeleteAllTriggers`, `DeleteAllLights` and `SearchAndReplaceObjects` of the type Edit), LevelSetup (those four wad
entries, by name), Texturing (every entry of its type but the three portal opacity toggles), LevelFiles (every entry of
the type File but `BuildLevel`, `BuildAndPlay` and `BuildAndPlayPreview`), LevelBuild (those three, by name), Clipboard
(`Cut`, `Copy` and `Paste`; it has no cores), Volumes (`EditVolumeEventSets` and `EditGlobalEventSets`), Navigation
(`Search` and `WidenHalfSelection`), View (every entry of its type and `ToggleFlyMode`; it has no cores), Shell (every
entry of the types Windows and Settings, and `QuitEditor`, `SamplePaletteFromTextures`, `ResetPalette`, the four
`InPlaceSearch*` and `ShowCommandPalette` of the type General; it has no cores), Modes (every entry of the type General
but those of View, Shell and the undo contributor; it has no cores) and the undo contributor (`TombEditorUndoContributor`,
`Undo` and `Redo`, beside `edit.undo` and `edit.redo`). No entry is left unclaimed. The other groups
(Triggers, Cameras, FlipMaps, ...) pass `CommandGroupClaim.None` and declare cores only.

**Services.** The cores call a service of their area: `SectorServices` (Geometry and Sectors), `RoomServices`, `ObjectServices`
(`Commands/Objects`), `ILightServices` (`Commands/Lights`), `ITexturingServices` (`Commands/Texturing`) and the others in their group
folders. The first three exist twice: the one of the user selects what it made (`UserRoomServices`), the one of an agent leaves the
selection of the user alone (`AgentRoomServices`). A service belongs to the level session and takes what it uses by constructor
([editor-state.md](editor-state.md)). Where a core changes the level the way an interactive command does, it calls the same class of the
area (section 2), so both push the same undo steps and send the same messages.

**Interactive bodies.** A claimed interactive command keeps a body that reads the selection, asks the user, calls the core or the class of
the area, and turns a `CommandRefusedException` into a toast (`CommandRefusedException.ReportOn`). Every family declares its entries in a
block of its own (`<Family>InteractiveCommands.AddTo`), one line each, in the folder of the group that owns most of it;
`ObjectInteractiveCommands` is the pattern to follow. The command table has no container, so a body names the class that does the
work (`InteractiveCommandTable.Body<T>`), which comes from the session of the level that the command runs on. A body that opens a window of a feature slice is passed to the block by `CommandHandler`, so
that the command folders gain no new reference to the feature slices (AGENTS.md); that is why `CommandHandler` sits at the root of the
project and not in `Commands/`.

A new entry of the table is one line in the block of its type, claimed by a group. An agent command is a core of a group, under the rules of
agents.md. The goldens of `Tests/TombEditor.Tests/Characterization` hold the names, the order, the keys, the effects and the undo steps of
all entries for both ways to run them.

## 2. Where the logic goes

There are three layers.

1. *Pure rules over the level data* (no services, no undo, no WPF) go in `TombEditor.Core/<Area>/`, as small classes with plain results,
   tested on Linux in the folder of `Tests/TombEditor.Core.Tests` that mirrors theirs. A rule that another program or the compilers need too
   goes to TombLib.Data (`LevelData/<Feature>/`, or `Analysis/` for a read-only question).
2. *The classes of the area* push the undo step and raise the change notices: a small class for each family of methods in a folder at the
   top of the `TombEditor` project (`Rooms/`, `Objects/`, `LevelResources/`, ...). Each is a service of the level session and takes the
   services that it uses by constructor. The 3D view, the 2D map, the undo steps and the services of the command groups call the same
   class. What only a core of an agent needs stays in the service of its group. A caller never makes such a class: a service of the level
   takes it by constructor, and what outlives the level takes `ICurrent<T>`.
3. *Questions and windows* come before the change: the interactive body, or a class for the windows of the area (`LevelFileDialogs`,
   `ObjectWindows`, `RoomCropDialog`), asks and passes the answer as an argument. The resources and the level files ask in the middle of
   their work, with the shared boxes (`UserDialogs`). There are no interfaces for the prompts: a test answers the real boxes
   (`Tests/TombEditor.Tests/Infrastructure/DialogAnswers.cs`).

**Told, not looked up.** A method that changes the level takes as arguments what it changes (the rooms, the area, the
objects) and every choice of the user that shapes the result (the texture, the tool, the step height). It never reads
the selection, the picks, the mode or the camera (when the rooms are lit again is the business of `ILevelLighting`).
The interactive body reads them, once, before the call; an agent command has them in its arguments. What belongs to
one user (selection, picks, mode, tool, camera, clipboard) stays apart from what belongs to the level (rooms,
settings, undo history), and a service that holds state of the level holds none of a user. A method that changes the
selection afterwards, as an added object is selected, returns what it made, and the interactive body selects it. This
makes each method testable without an editor window and lets a script, an agent or a second user call it. It is not
more than that: no user ids in the signatures, no locks and no network code before a feature needs them; who made a
step is known to the run of the command, which the undo history already records.

## 3. Where the old methods are

The pure rules have their tests on Linux. Methods without a caller were deleted.

| Method | Pure rules (TombEditor.Core) | Service (TombEditor) |
|---|---|---|
| `EditSectorGeometry`, `SmoothArea`, the split flips, the diagonals, `SetWall`, `SetFloor`, `SetCeiling`, the random heights, `AverageSectors`, `FlattenRoomArea`, `RealignToStepHeight`, `ConvertAreaToQuads`, the grid walls, `ToggleSectorFlag`, `ToggleForceFloorSolid` | `SectorEditing/`: `SectorRegionRaise`, `SectorArrowEdit`, `SurfaceHeightEdits`, `SectorShapeEdits`, `SectorFlagEdits`, `WallGrid` | `Commands/SectorServices` |
| Texturing, all but the picked texture | `Texturing/SelectedTextureEdits` | `Texturing/FaceTexturing`, `Texturing/LevelTextureFiles` |
| The files of rooms, wads and catalogs, behind their dialogs | none | `LevelResources/RoomGeometryFiles`, `LevelResources/WadAndCatalogFiles` |
| `SmartBuildGeometry` | none | `Rooms/RoomRebuild` |
| `ShapeGroup`, `ApplyHeightmap`, `SmoothSector`, `RotateSectors` | `SectorEditing/GroupShapeEdits`, `SectorShapeEdits.Turn` | `SectorEditing/SectorGestures`, for the mouse of the 3D view, which holds one so a drag makes none |
| `CheckForRoomAndSectorSelection`, `VersionCheck` | none | `Commands/InteractiveChecks` |
| `CreatePortal`, `SetPortalOpacity`, `ToggleClassicPortalMirror`, `ChoosePortalDestination` | none | `Rooms/RoomPortals`; the bodies in `Commands/PortalInteractiveCommands`, the question in `Features/Dialogs/ChooseRoom/PortalDestinationDialog` |
| `MakeNewRoom`, `GridWallsOfNewRoom`, `DuplicateRoom` | `Rooms/RoomCopyName` | `Rooms/NewRooms` |
| `CreateAdjoiningRoom`, `CreateAdjoiningRoomOrRefuse` | `Rooms/AdjoiningRoomPlan` | `Rooms/AdjoiningRooms`; a caller that shows the refusal uses `CommandRefusedException.ReportOn` |
| `DeleteRooms`, `AlternateRoomEnable`, `AlternateRoomDisable`, `AlternateRoomDisableWithWarning`, `RenameRoom` | none | `Rooms/RoomDeletion`, `Rooms/FlipRooms`, `Rooms/RoomNames`; the questions in `Commands/RoomInteractiveCommands` |
| `RequireFreeRoomSlots`, `HasFreeRoomSlots`, `FullLevelMessage` | none | `Rooms/FreeRoomSlots` |
| `CropRoom`, `CropRoomToArea`, `CropRemovesPortalsOrTriggers` | `RoomResize.RemovesPortalsOrTriggers` (TombLib.Data) | `Rooms/RoomCropping`; the window and the question in `Features/Dialogs/ResizeRoom/RoomCropDialog` |
| `MergeRoomsHorizontally` | `Rooms/RoomMerge` | `Rooms/RoomMerging`; the questions in `Commands/RoomInteractiveCommands` |
| `SplitRoom`, `TransformRooms`, `TransformSelectedRooms`, `ConfirmOutsidePortalRemoval` | none | `Rooms/RoomSplitting`, `Rooms/RoomTransforms`; the question in `Commands/RoomInteractiveCommands` |
| `MoveRooms`, `CheckForLockedRooms`, `UnlockRooms` | `Rooms/RoomPositions` | `Rooms/RoomMoves`, `Rooms/LockedRooms`; the question in `Commands/RoomInteractiveCommands` |
| `SelectWaterRooms`, `SelectSkyRooms`, `SelectQuicksandRooms`, `SelectOutsideRooms`, `SelectRoomsByTags` | `RoomTags.Match` (TombLib.Data) | `Rooms/MatchingRooms`; the window in `Features/Dialogs/SelectRoomByTags/RoomTagsDialog` |
| `ExportRooms`, `ImportRooms` | none | `Commands/RoomFileInteractiveCommands` |
| `ResetObjectRotation`, `ResetObjectScale`, `RotateObject`, `ScaleObject`, `ResizeObject`, `MoveObject`, `MoveObjectRelative`, `GetMovementPrecision` | `Objects/ObjectMovement`, `Objects/ObjectAngles`, `Objects/ObjectSizes` | `Objects/ObjectTransforms`; the precision of a drag in `Gizmo` |
| `ApplyObjectColor`, `EditColor` | none | `Objects/ObjectColors` |
| `RebuildLightsForObject`, `GetLightingRoomsForObject` | `Lighting/LitRooms` | none |
| `MoveObjectToOtherRoom`, `SetStaticMeshesColor`, `SetStaticMeshesColorToRoomAmbientLight` | none | `Commands/Objects/ObjectInteractiveCommands` over `ObjectServices` |
| `PlaceObject`, `PlaceObjectWithoutUpdate`, `PlaceObjectGroupContents`, `PlaceGhostBlockWithoutUpdate`, `PasteObject` | none | `Objects/ObjectPlacing`, `Objects/GhostBlockPlacing`; the bodies in `Commands/Objects/ObjectPlacement` |
| `DeleteObjects`, `DeleteObject`, `DeleteObjectWithoutUpdate`, `FindMissingObjects` | `Objects/MissingObjects` | `Objects/ObjectDeletion`, `Objects/ObjectRemoval`; the questions in `Commands/Objects/ObjectDeletionCommands` |
| `AllocateScriptIds` | `Objects/NewObjectIds` | none |
| `MultiSelect`, `SelectObjectsInArea`, `FindItem`, `FindImportedGeometry`, `RenameObject`, `TryStampObject`, `BookmarkObject`, `SelectFloorBelowObject`, `MoveLara`, `SplitSectorObjectOnSelection`, `AddGhostBlocks`, `AddBoxVolumeInSelectedArea`, `GetObjectStatistics` | `Objects/ObjectGroups`, `Statistics/SlotCounts` | `Objects/ObjectSearch`; the bodies in `Commands/Objects/ObjectInteractiveCommands` |
| `EditObject`, `MakeQuickItemGroup`, `ReplaceObject` | none | `Features/Dialogs/ObjectWindows`, `Features/Dialogs/QuickItemGroup/QuickItemGroupDialog`; the replacing opens its window where it is called |
| `AddTrigger` with a window | `Triggers/NewTriggers` | `Features/Dialogs/Trigger/TriggerDialog`; the choice between the selected and the bookmarked object in `Commands/Objects/ObjectInteractiveCommands` |
| `AddTriggers` | none | `Triggers/TriggerPlacing` |
| `DeleteEventSet`, `ReplaceEventSetNames` | `Triggers/EventSetNames` | `Triggers/EventSetDeletion` |
| `EditEventSets` | none | `Features/Dialogs/EventSetEditor/EventSetEditorTool` |
| `PlaceLight` | none | the body in `Commands/Lights/LightInteractiveCommands` |
| `UpdateLight`, `UpdateLightType`, `UpdateLightQuality`, `EditLightColor` | none | `Lights/LightEdits` |
| `RotateTexture`, `MirrorTexture`, `PickTexture` | none | `Texturing/FaceTextureClicks` |
| `FindTextures` | `Texturing/TextureSearch` | none |
| `TryCopyObject`, `TryCopySectors`, `TryPasteSectors` | `SectorEditing/SectorPaste` (before) | the bodies in `Commands/CopyPaste/ClipboardInteractiveCommands` |
| `AddWad`, `AddWadsToLevel`, `AutoswitchGameVersion`, `RemoveWads`, `RemoveAllWads`; `AddImportedGeometry`, `AddImportedGeometryToLevel`, `AddAndPlaceImportedGeometry`; `ReloadResource`, `ReloadResourceFromPath`; `ReloadWads`, `ReloadSounds` | none | `LevelResources/LevelWadFiles`, `ImportedGeometryFiles`, `ResourceReplacement`; the two reloads are entries of the command table over `WadAndCatalogFiles` |
| `AutodetectAndAssignSounds`, `AssignHardcodedSounds`, `AssignCatalogSounds`, `AssignSoundSourcesSounds`, `AssignWadSounds`, `AssignTriggerSounds` | `TombLib.Data/LevelData/UsedSounds` | none; the question is in `LevelSettingsWindowViewModel` |
| `ContinueOnFileDrop`, `OpenLevel`, `OpenLevelPrj`, `SaveLevel`, `ConvertLevelToTombEngine` | none | `LevelFiles/LevelFileDialogs`, over `Commands/LevelFiles/LevelFileServices` |
| `DragDropFileSupported`, `DragDropCommonFiles` | none | `LevelFiles/DroppedFiles` |
| `PrepareSettingsForBuild`, `AutoLoadSamplePath`, `CompileLevel`, `FormatElapsedSmart` | `LevelBuild/BuildPreparation`, `LevelBuild/LevelCompilation` | none |
| `BuildLevel`, `BuildLevelAndPlay`, `IsLaraInLevel` | `LaraStart` (TombLib.Data) | `LevelBuild/LevelBuildDialogs`, over `Commands/LevelBuild/LevelBuildServices` |

## 4. What is left

- The classes of layer 2 stay in the WPF project while the undo history (`EditorUndoManager`) is a type of it. When
  it is in TombEditor.Core, the classes can follow, one area at a time, and get tests on Linux.
- `LevelFiles/LevelFileDialogs` and `LevelBuild/LevelBuildDialogs` name two windows of the feature slices, the progress window
  (`Features/Dialogs/Operation`) and the options of the import (`Features/Dialogs/ImportPrj`), as `EditorActions.cs` did. The progress
  window belongs to no feature and could move to a folder at the top of the project.
- `TombEditor/MainWindow.xaml.cs` (1,141 lines) still does several jobs: the window, the dock layouts (about 300 lines), the panel of the
  flyby timeline, updates, recent files, messages and the title. The dock layouts and the flyby panel can leave first, each with its own
  state.
- `TombEditor/Undo.cs` (1,038 lines) is many classes in one file: ten kinds of undo steps and `EditorUndoManager`. One file for each class
  is enough; nothing has to change in them. The history shows the steps more services than it should (`SessionServiceAccessTests` keeps
  others from using them).
- `EditorGeometryRenderer.cs` (1,319 lines) and `LevelRenderer.cs` (1,025) in `TombEditor.Core/Rendering` are long and have one job each.
  The ghost blocks and the flyby path, and the table of the arrows and the selection mask, could be classes of their own.

## 5. WadTool

WadTool had the same shape on a smaller scale: `WadTool/WadToolClass.cs`, which held all of its state;
`WadTool/WadActions.cs`, the counterpart of the static class; and the largest view models of the suite
(`MeshEditorWindowViewModel`, the partials of `AnimationEditorWindowViewModel`). Its design is in
[wadtool-architecture.md](wadtool-architecture.md): what each held, the options for its lifetimes (an app scope, a
session per open wad in two role slots, a session per open editor), and the slices WT-GOD-0 to WT-GOD-7, which are
done: the tool object and `WadActions.cs` are deleted. It reuses the patterns above where they fit (a service per area
with its prompts, the ratchet tests); it needs no command groups, because every WadTool command is a workbench
descriptor already. Both view models are split now into a class per area with its own state; the ratchets of their
lines stay, so that nothing grows back.
