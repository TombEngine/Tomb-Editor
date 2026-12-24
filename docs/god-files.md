# Retiring Command.cs and EditorActions.cs - design

Scope: `TombEditor/Command.cs` (2,190 lines; `CommandHandler`, the interactive command table; retired) and
`TombEditor/EditorActions.cs` (6,378 lines; 202 static methods), the two files of Tomb Editor that hold the work of
every area at once. Paths are relative to the repository root; line numbers and counts are from when this was written.
Counts of callers are occurrences of `EditorActions.<Name>` in the sources (not `Tests/`) outside EditorActions.cs,
so they are rough, and an overloaded name counts once for all its overloads.

Status: Command.cs is retired; EditorActions.cs is not. `Tests/TombEditor.Core.Tests/Architecture/GodFileRatchetTests.cs`
(Linux) stores ceilings for the lines and the methods of `EditorActions`; a measure that grows fails, and a measure that
drops fails until its ceiling is lowered to it in the same change (the measures of Command.cs went with the file). The Rooms family has
moved (GF-02): `CommandHandler` passes an `InteractiveCommandTable` (`Commands/InteractiveCommandTable.cs`, an `Add(name,
friendlyName, type, body)` over its `AddCommand`) to `RoomInteractiveCommands.AddTo`, which declares the 47 entries in the
order Command.cs did; every entry of the type is claimed by a group. The Objects family has moved (GF-03):
`ObjectInteractiveCommands.AddTo` declares its 56 entries, each a method of the class or, when the whole body is one call of
`EditorActions`, that call (the four wad entries, which the LevelSetup group claims, are of that kind); the body of
`EditObjectTransform` opens a window of a feature slice, so it stays a private method of `CommandHandler` that the table
passes in. The Lighting family (GF-04, `LightInteractiveCommands`, claimed by Lights), the File family (GF-05,
`LevelFileInteractiveCommands`, claimed by LevelFiles but the three builds, which LevelBuild claims) and the Edit family
(GF-06, `EditInteractiveCommands` in `Commands/Objects`, split among a new Clipboard group, Objects, Volumes and Navigation)
have moved the same way. The View, Windows and Settings families have moved (GF-07, GF-08): `ViewInteractiveCommands`
(`Commands/View`), `WindowInteractiveCommands` and `SettingsInteractiveCommands` (`Commands/Shell`) declare their entries through
the same `InteractiveCommandTable`, claimed by the View and Shell groups, which have no cores; `CommandHandler` passes in the bodies
of `EditLevelSettings` and `EditOptions`, which open windows of feature slices. The General family has moved (GF-09):
`GeneralInteractiveCommands` (`Commands/Modes`) declares its 42 entries, claimed by a new Modes group (the mode switches,
the tool keys, the highlighted split, the step height, `CancelAnyAction`), the View group (`ToggleFlyMode`), the Shell
group (the quit, the palette panel, the in-place searches, the command palette) and the undo contributor (`Undo`,
`Redo`, which it now claims as a group does). The Sectors group claims the three portal opacity toggles, so every one
of the 346 entries is claimed by a group and the contributor of the unclaimed entries declares none. The Geometry, Sectors and Textures
families have moved (GF-10A): `GeometryInteractiveCommands` and `SectorInteractiveCommands` (in `Commands/`, beside the Geometry
and Sectors groups) and `TexturingInteractiveCommands` (`Commands/Texturing`) declare their entries through the same table;
`CommandHandler` passes in the bodies of `RemapTexture` and `SearchTextures`, which open windows of feature slices. With
every family out, Command.cs went from 1,286 lines to 194 and declares no entry: it keeps the static constructor of
`CommandHandler`, which makes the table and passes it to each family, the passed-in bodies, the types (`CommandType`,
`CommandObj`, `CommandArgs`) and the lookup. GF-10B moved those to files of their own and deleted Command.cs and
`LegacyCommandContributor`: `CommandHandler` (the lookup, the static constructor and the passed-in bodies) is
`TombEditor/CommandHandler.cs`, at the root of the project beside the other code that still names feature slices, and
`CommandType`, `CommandObj` and `CommandArgs` are in `Commands/` (namespace `TombEditor.Commands`). GF-10B also renamed
the classes of the table from `Legacy*` to `Interactive*` (the commands are the interactive commands of the editor, kind
Interactive, as opposed to the agent commands): `InteractiveCommandTable`, `InteractiveCommandDescriptors`,
`InteractiveCommandStates` and the `<Family>InteractiveCommands` blocks; the command ids, names, hotkeys, menus and
goldens did not change. One `EditorActions` method has moved under this design: `SwitchToolOrdered`,
whose rule is `ToolOrder` of the mode slice (`TombEditor.Core/Modes`).

Related: [editor-state.md](editor-state.md) (the slices of `Editor`, letters A to N, used in the tables below),
[agents.md](agents.md) (the rules every agent command follows), [tomblib-architecture.md](tomblib-architecture.md),
section 7 (where new pure code goes).

## 1. How a command runs now

**The command table.** `CommandHandler` (`TombEditor/CommandHandler.cs`) is a static table of `CommandObj` (name, friendly name, `CommandType`,
`Action<CommandArgs>`), filled by its static constructor, which makes one `InteractiveCommandTable` and passes it to the
`AddTo` of the block of each family: 336 entries are declared there, one line each. A loop of the Windows block adds
`SwitchLayout1` to `SwitchLayout10`, so the table holds 346 entries at run time (the count in the first line of
`Tests/TombEditor.Tests/Characterization/Goldens/CommandCatalog.txt`). The constructor sorts the table by type with a
stable sort, so the commands of one type keep the order in which they are declared; the keyboard layout dialog, the
default hotkeys (`Hotkey.cs`) and the key contributor list them in that order. `CommandArgs` carries the `Editor`, the
owner window of the dialogs and the key. The name is the id that everything else uses: the menu
(`editor:EditorMenu.Command` in MainWindow.xaml), the toolbar (`ToolbarButtonRegistry`), the hotkeys and the key
bindings, the command palette, the view models that call `CommandHandler.GetCommand("Name")`, and the
characterization goldens.

**How an entry reaches the host.** Every entry of the table is claimed by exactly one command group (or the undo
contributor), which gives it to the command host of the workbench as an Interactive descriptor
(`InteractiveCommandDescriptors.Create`), run with the editor of `EditorAccessor` and the window of the moment. An entry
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
allows it. `AddTombEditor` registers each group with `AddCommandGroup<T>()` and its service as a singleton
`I<Area>Services`.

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

**Services.** The cores call a service of their area: `ISectorServices` (`SectorServices`, Geometry and Sectors),
`IRoomServices`, `IObjectServices` (`Commands/Objects`), `ILightServices` (`Commands/Lights`), `ITexturingServices`
(`Commands/Texturing`) and the others in their group folders. A service takes `EditorAccessor` and reads
`_editor.Current` when a method runs. Where a core changes the level the way an interactive command does, it calls the same
static `EditorActions` method, so both paths push the same undo instances and raise the same events: `SectorServices`
names `EditorActions` 25 times, `RoomServices` 17, `BuildingServices` 10, `ObjectServices` 7, `TexturingServices` 5.
`EditorActions` reaches the editor through `Editor.Instance` (EditorActions.cs:76), so the editor of the accessor must
be that instance; it is in production and in every test of the editor.

**Interactive bodies.** A claimed interactive command keeps a body that reads the selection, calls the core, and turns a
`CommandRefusedException` into the toast that the old command showed (`CommandRefusedException.ReportOn`):
`GeometryInteractiveCommands`, `SectorInteractiveCommands` and `RoomInteractiveCommands` (in `Commands/`), `ObjectInteractiveCommands`
(`Commands/Objects`) and the blocks of the other groups. The command table has no container, so these build the service
over the editor they are given (`SectorServices.For(editor)`, `ObjectServices.For(editor)`). Every family declares its
entries in a block of its own (`<Family>InteractiveCommands.AddTo`), one line each. `ObjectInteractiveCommands` is the pattern to follow: the body lives
in the folder of its group, and both drivers of the characterization (the command table and the host) run that one body.
A body that opens a window of a feature slice stays in `CommandHandler` and the table passes it to the block, so that
the command folders gain no new reference to the feature slices (AGENTS.md; three files of `Commands/` already name one:
`InteractiveCommandStates`, `KeyboardDialogLauncher` and `TombEditorKeyGate`); that is why `CommandHandler` sits at the root of the project
and not in `Commands/`.

**EditorActions.** A static class of 202 methods (186 names), most of them public, that the interactive bodies, the services,
Panel3D and its mouse handlers, the context menus, the gizmo, view models and the undo instances call. Its methods read
and write the editor through `private static Editor _editor => Editor.Instance` (the singleton, slice N of
editor-state.md section 1, and through it every slice but F and L), push undo steps on `_editor.UndoManager` (slice I,
`EditorUndoManager`, which lives in the WPF project and takes `Editor`), raise change notices (slice J), and 36 of them
open a dialog, a message box or a file dialog in the middle of their work.

## 2. Command.cs by family

This is the table as Command.cs held it before the families moved out; the file is retired (GF-10B), and the last
columns name where each family lives now. A family is the entries of one `CommandType`. "Entries" counts the `AddCommand` calls and, after the slash, the entries
at run time; "Lines" is the lines of those calls in Command.cs, a blank line each included (the rest of the file, about
150 lines, is the types, the lookup and the static constructor).

| Family | Entries | Lines | Claimed by a group | Where the bodies live | EditorActions it calls directly | ... and through the group's service |
|---|---|---|---|---|---|---|
| General (moved, GF-09) | 42 | 238, moved | all: Modes the mode switches, `SwitchTool1` to `14`, `HighlightSplit1` to `9`, the step height and `CancelAnyAction`; View `ToggleFlyMode`; Shell `QuitEditor`, the palette panel, the in-place searches and the command palette; the undo contributor `Undo` and `Redo` | `GeneralInteractiveCommands.AddTo` (`Commands/Modes`), one line each: the mode switches, the splits, undo, redo, the quit, the searches, the palette reset and the command palette are their one statement; `CancelAnyAction`, `SwitchTool` (over `ToolOrder` of `TombEditor.Core/Modes`) and `ChangeStepHeight` are methods of the block; the fly mode a method of `ViewInteractiveCommands`; the palette sampling the shared `SettingToggle` | - (`SwitchToolOrdered` moved to `ToolOrder`) | - |
| File (moved, GF-05) | 9 | 48, moved | LevelFiles, all but 3; `BuildLevel`, `BuildAndPlay`, `BuildAndPlayPreview` by LevelBuild | `LevelFileInteractiveCommands.AddTo` (`Commands/LevelFiles`), one line each: 8 are their one call of EditorActions, `NewLevel` a method of the block that calls `LevelFileServices` | `OpenLevel`, `SaveLevel` (2), `OpenLevelPrj`, `ConvertLevelToTombEngine`, `BuildLevel`, `BuildLevelAndPlay` (2), `ContinueOnFileDrop` | - |
| Edit (moved, GF-06) | 14 | 213, moved | all: `Cut`, `Copy`, `Paste` by Clipboard; `Delete`, `SelectAll`, the four delete-all commands and `SearchAndReplaceObjects` by Objects; the two event set editors by Volumes; `Search`, `WidenHalfSelection` by Navigation | `EditInteractiveCommands.AddTo` (`Commands/Objects`), one line each; the bodies with the group that claims them: `ClipboardInteractiveCommands` (`Commands/CopyPaste`; Cut runs Copy through `GetCommand("Copy")`), `ObjectInteractiveCommands`, `NavigationInteractiveCommands`; the event set editors and the search and replace are their one call of EditorActions; `Search` opens a window of a feature slice and its body is passed in from Command.cs | `TryCopyObject`, `TryCopySectors`, `TryPasteSectors`, `DeleteObject` (2), `DeleteObjectWithoutUpdate` (4), `DeleteRooms` (2), `FindMissingObjects`, `FlattenRoomArea`, `SetSurfaceWithoutUpdate`, `AddTrigger`, `EditEventSets` (2), `ReplaceObject` | - |
| Rooms | 47 | 242, moved | Rooms, all but 2: `EditAmbientLight` by Lights, `ToggleClassicPortalMirror` by Sectors | `RoomInteractiveCommands.AddTo`, one line each: 34 calls of the wrappers (`For(editor)`); 11 call EditorActions (the commands that ask the user mid-way; `DeleteRooms` through `RoomInteractiveCommands.DeleteSelected`); `EditAmbientLight` and `ApplyRoomProperties` take their bodies from Command.cs, which opens the windows of their feature slices | `DeleteRooms`, `TransformRooms` (4), `CropRoom`, `MergeRoomsHorizontally`, `SelectRoomsByTags`, `ExportRooms`, `ImportRooms`, `ToggleClassicPortalMirror` | `MakeNewRoom`, `RenameRoom`, `DeleteRooms`, `DuplicateRoom`, `CropRoomToArea`, `CropRemovesPortalsOrTriggers`, `SplitRoom`, `MergeRoomsHorizontally`, `CreateAdjoiningRoomOrRefuse`, `MoveRooms`, `TransformRooms`, `Select*Rooms`, `SelectRoomsByTags`; the wrappers call `CheckForLockedRooms`, `CheckForRoomAndSectorSelection` |
| Geometry (moved, GF-10A) | 70 | 330, moved | Geometry, all | `GeometryInteractiveCommands.AddTo` (`Commands/`, beside the group), one line each: a method of the block that reads the selection and calls the core (`Raise`, `Randomize`, `Realign`, `ConvertToQuads`, `Smooth`, `Average`, `FlipSplit`, `DetachHalves`, `JoinHalves`, `GridWalls`, `Flatten`, `Reset`, `AddPortal`) | - | `EditSectorGeometry`, `SmoothArea`, `SmoothRandom`, `SharpRandom`, `AverageSectors`, `FlattenRoomArea`, `RealignToStepHeight`, `ConvertAreaToQuads`, `FlipFloorSplit`, `FlipCeilingSplit`, `GridWalls`, `GridWallsSquares`, `CreatePortal`; the wrappers call `CheckForRoomAndSectorSelection`, `ChoosePortalDestination`, `MoveObjectRelative` |
| Sectors (moved, GF-10A) | 17 | 85, moved | Sectors, all | `SectorInteractiveCommands.AddTo` (`Commands/`, beside the group), one line each: a method of the block that reads the selection and calls the core (`SetKind`, `SetFlag`, `SetDiagonal`, `ToggleForceFloorSolid`) | - | `SetFloor`, `SetCeiling`, `SetWall`, `SetDiagonalFloorSplit`, `SetDiagonalCeilingSplit`, `SetDiagonalWall`, `ToggleSectorFlag`, `ToggleForceFloorSolid` |
| Objects (moved, GF-03) | 56 | 349, moved | Objects, all but 4; the 4 wad entries by LevelSetup (see 1) | `ObjectInteractiveCommands.AddTo` (`Commands/Objects`), one line each: 43 methods of the class, which holds the bodies of the 30 entries that call a core, of the 11 that call EditorActions in more than one call (dialogs, selection, clipboard) and the inline `SelectBookmarkedObject` and `AddImportedGeometry`; 12 entries whose whole body is one call of EditorActions make that call (8 of the Objects group, the 4 wad entries of LevelSetup); the body of `EditObjectTransform` is a method of `CommandHandler` that the table passes in (it opens a window of `Features/Dialogs/Transform`) | `AddTrigger` (2), `RenameObject`, `EditObject`, `EditColor`, `SelectFloorBelowObject`, `MoveObjectToOtherRoom`, `TryStampObject`, `BookmarkObject`, `FindItem`, `MoveLara`, `AddBoxVolumeInSelectedArea`, `AddGhostBlocks`, `SplitSectorObjectOnSelection`, `SetStaticMeshesColor`, `SetStaticMeshesColorToRoomAmbientLight`, `MakeQuickItemGroup`, `SelectObjectsInArea`, `GetObjectStatistics`, `CheckForRoomAndSectorSelection` (4), `VersionCheck` (2), `AddWad`, `RemoveWads`, `ReloadWads`, `ReloadSounds` | `RotateObject`, `MoveObjectRelative`, `PlaceObjectWithoutUpdate`, `PlaceGhostBlockWithoutUpdate`, `PlaceObjectGroupContents`, `DeleteObjects` |
| Textures (moved, CMD-TEX and GF-10A) | 28 | 231, moved | Texturing, all but 3; the 3 portal opacity toggles by Sectors | `TexturingInteractiveCommands.AddTo` (`Commands/Texturing`), one line each: 23 call a method of the block (the edits of the selected texture, and `FaceTexturing` and `LevelTextureFiles` for the faces and the texture files); the 3 portal opacity toggles are their one call of EditorActions; `RemapTexture` and `SearchTextures` open windows of feature slices and take their bodies from Command.cs | `SetPortalOpacity` (3) | - |
| Lighting (moved, GF-04) | 6 | 30, moved | Lights, all (and `EditAmbientLight`, of the type Rooms) | `LightInteractiveCommands.AddTo` (`Commands/Lights`), one line each, its one call of EditorActions | `PlaceLight` (6) | - |
| View (moved, GF-07) | 26 | 177, moved | View, all | `ViewInteractiveCommands.AddTo` (`Commands/View`), one line each: 23 toggle a viewport setting (`ISettings`) and call `ConfigurationChange` through the shared `SettingToggle.Toggle` (`Commands/SettingToggle.cs`); `ResetCamera` (the camera request of the editor), `RelocateCamera` (an editor action), `PreviewCamera` (a method of the block); the block also holds the body of `ToggleFlyMode` (type General, claimed by View) | - | - |
| Windows (moved, GF-08) | 17 / 26 | 36, moved | Shell, all | `WindowInteractiveCommands.AddTo` (`Commands/Shell`), one line each: `ToggleToolWindow` and `SwitchLayout` (the shell requests of the editor, `IShellCommands`), the pop-outs (`PopOutEditorDocument`, moved with them), the layout loop, the flyby timeline and statistics toggles (`ChangeLayout` over the current layout) | - | - |
| Settings (moved, GF-08) | 5 | 59, moved | Shell, all | `SettingsInteractiveCommands.AddTo` (`Commands/Shell`), one line each: starting WadTool or SoundTool (one `StartTool` helper), the keyboard layout dialog (still through the service locator: the command table has no container); `EditLevelSettings` and `EditOptions` take their bodies from Command.cs, which opens the windows of their feature slices | - | - |
| **All** | **337 / 346** | **2,038** | **all 346 entries** | | | |

## 3. EditorActions.cs by area

An area is a set of methods that one service owns in the target layout (section 4). The slices are the letters of
[editor-state.md](editor-state.md) section 1 that a method reads or writes through `_editor` in its own body (A sector
selection, B room and object selection, C other picks, D mode and tool, E view and camera, G notifications, H
configuration, I undo, J level document and change notices, K lighting, M event hub); what it reaches through other
EditorActions methods is not repeated, and every method that edits geometry also reaches D, H, J and M through
`SmartBuildGeometry`. "UI" is `dialog` when the body opens a dialog, a message box or a file dialog, `owner` when it
only takes the owner window to pass on, and `clipboard` when it reads or writes the clipboard. "Callers" is outside /
inside / tests: occurrences of `EditorActions.<Name>` in the sources outside the file (Command.cs, Panel3D, the
services, view models, `Tools/`), calls inside the file from other methods, and occurrences in `Tests/`. "Wrapped by"
names the files under `TombEditor/Commands` that call the method, so a core already shares it.

| Area | Methods (names) | Lines | Names wrapped | Names with UI | Slices |
|---|---|---|---|---|---|
| Sector geometry | 28 (26) | 1,190 | 19 | 0 | B D H I J M |
| Sector flags and portals | 6 (6) | 189 | 4 | 3 | A B D G H I J |
| Room structure | 28 (24) | 1,072 | 14 | 9 | A B D G H I J |
| Room selection and exchange | 11 (10) | 240 | 5 | 4 | B G J |
| Objects | 46 (42) | 941 | 8 | 11 | A B C D E G H I J K |
| Triggers and event sets | 7 (5) | 205 | 3 | 2 | B C H I J |
| Lights | 7 (7) | 78 | 0 | 1 | B C D G I J K |
| Texturing | 18 (18) | 917 | 3 | 0 | B C D E G H I J |
| Clipboard and selection guards | 7 (7) | 150 | 1 | 5 | A B D G H I J |
| Resources: wads, textures, imported geometry | 22 (20) | 520 | 6 | 13 | B C G H I J |
| Sounds | 7 (7) | 139 | 0 | 1 | J |
| Level files and drops | 7 (7) | 218 | 0 | 6 | G H J |
| Level build | 7 (6) | 131 | 2 | 2 | G J |
| Tools (moved, GF-09) | 1 (1) | 52 | 0 | 0 | D |
| **All** | **202 (186)** | **6,042** | **65** | **57** | |

The other 336 lines are the usings, the logger, `_editor`, the two portal messages, `s_floorTriangles` and
`s_ceilingTriangles`, the private enum `SmoothGeometryEditingType`, the `ObjectCommands` property and two mutable
static fields of the texture attribute message (`_textureAtrributeMessageState`, `_textureAttributeMessageCount`,
counted by the mutable static state ratchet).

No caller was found for `SelectConnectedRooms` (the command of that name goes through `RoomServices`),
`ExportCurrentRoom` and `MoveSelectedRooms`. The lane of their area confirms that with the search list of AGENTS.md
("Before calling code unused") and deletes them.

`SmartBuildGeometry` (rebuild a room area, relight it when the mode is Lighting, raise the geometry change) is called
24 times inside the file and by `BuildingServices`; it is the shared end step of every geometry edit and moves first,
with the heights lane (section 5), into a room rebuild service that the other areas take by injection.

## 4. Target layout

**Command.cs: entries by family, claims by group.** Each family moves out of Command.cs into a static class
`<Family>InteractiveCommands` in the folder of the group that owns most of it (`Commands/Objects/ObjectInteractiveCommands.cs`,
`Commands/Texturing/TexturingInteractiveCommands.cs`, ...). The class holds the entries of the family, in the order Command.cs
declares them, and every body that is more than one call; `CommandHandler` builds its table from the families. A family
is one block, so the stable sort by type keeps the order that the keyboard layout dialog and the hotkey defaults show,
whatever order the blocks are added in. The family is the unit of the move, the group is the unit of the claim: `Delete`
and `SelectAll` stay in the Edit block and stay claimed by Objects. The first family lane writes the shape (a small
`InteractiveCommandTable` with an `Add(name, friendlyName, type, body)` that `CommandHandler` passes to each family); the
others copy it. Once the last family had moved, `CommandObj`, `CommandArgs` and `CommandType` moved to files of their
own under `Commands/` and `CommandHandler` to `TombEditor/CommandHandler.cs` (it passes in the bodies that open windows
of feature slices, so that `Commands/` gains no new reference to `Features/`, AGENTS.md), Command.cs was deleted, and so were its measures in the
ratchet (GF-10B).

Every family ends claimed by a group, so that no interactive id is left unclaimed; `LegacyCommandContributor`, which
declared the unclaimed ones, was deleted with Command.cs:

| Family | Group that claims it |
|---|---|
| Geometry, Sectors | Geometry, Sectors (done, GF-10A; the blocks sit beside the two groups in `Commands/`) |
| Rooms | Rooms (done, GF-02), `ExportRooms`, `ImportRooms` and `ApplyRoomProperties` included; the room exchange service that GF-25 builds for `ExportRooms` and `ImportRooms` serves the Rooms group. `EditAmbientLight` with Lights, `ToggleClassicPortalMirror` with Sectors (portals), both claimed |
| Objects | Objects (done, GF-03); `AddWad`, `RemoveWads`, `ReloadWads`, `ReloadSounds` with LevelSetup |
| Edit | (done, GF-06) Cut, Copy, Paste: a new Clipboard group (the clipboard is app-wide, editor-state.md section 4), in `Commands/CopyPaste`, because a namespace `TombEditor.Commands.Clipboard` would hide `System.Windows.Clipboard` below `TombEditor.Commands`; the delete-all commands, `DeleteMissingObjects` and `SearchAndReplaceObjects`: Objects; the event set editors: Volumes; `Search` and `WidenHalfSelection`: Navigation |
| Textures | Texturing (done, CMD-TEX and GF-10A); the three portal opacity toggles with Sectors (portals), claimed (GF-09) |
| Lighting | Lights (done, GF-04) |
| File | LevelFiles; `BuildLevel`, `BuildAndPlay`, `BuildAndPlayPreview`: LevelBuild (done, GF-05) |
| View | the View group (done, GF-07); its bodies reach the settings service (`ISettings`) and the camera requests through the editor |
| Windows, Settings | the Shell group (done, GF-08); its bodies reach `IShellCommands` through the editor and open the dialogs through `DialogHost` |
| General | (done, GF-09) a new Modes group (`Commands/Modes`: mode, tool, highlight split, step height, `CancelAnyAction`); `ToggleFlyMode` with View (the camera of the 3D view, beside the preview); the quit, the palette panel, the in-place searches and the command palette with Shell (requests to the main window and its panels); `Undo`, `Redo` with the undo contributor |

A family lane adds no agent command: a claimed id keeps its Interactive descriptor, and a core is added by an agent
item, under the rules of agents.md, when an agent needs it.

**EditorActions.cs: one service per area, three layers.**

1. *Pure rules over the level data* (no editor, no undo, no WPF): the planning of a geometry edit, the random and
   smoothed heights, grid walls and quads, the crop, merge and split of rooms, the faces of a texturing pass, the sound
   assignment, the statistics. They go in TombLib where tomblib-architecture.md section 7 puts them:
   `TombLib/TombLib.Data/LevelData/<Feature>/` beside `SectorEditing` (where `ConnectedHalvesPlan` lives),
   `Analysis/` for read-only questions, as small classes with plain record results, tested on Linux in
   `Tests/TombLib.Data.Tests`, the project that covers TombLib.Data, in the folder that mirrors the code's folder
   (`ConnectedHalvesPlanTests` is in `Tests/TombLib.Data.Tests/LevelData/SectorEditing/`).
2. *The service of the area* (pushes one undo step and raises the change notices; it is told its target, see "Told, not
   looked up" below): instance methods of the service of section 3's area, taking the narrow seams by constructor. The
   existing services take the methods: `SectorServices` (sector geometry, flags and portals), `RoomServices` (room
   structure and selection), `ObjectServices`, `TriggerServices` and `VolumeServices`, `LightServices`,
   `TexturingServices`, `LevelSetupServices` and `ImportedGeometryServices` (resources), `LevelFileServices`,
   `LevelBuildServices`; new ones for the room rebuild (`SmartBuildGeometry`), the room exchange, the clipboard and the
   sound assignment. A method that only an interactive body needs becomes an internal method of the service, not a core.
   While the undo instances take `Editor` (slice I) and the change notices are members of `Editor` (slice J), a
   service that pushes undo stays in `TombEditor/Commands/<Area>/`; once those slices are services of TombEditor.Core,
   the services move to `TombEditor.Core/<Area>/` and get Linux tests. A service that needs neither (a query over the
   level and the selection) goes to `TombEditor.Core/<Area>/` at once.
3. *Prompts* (dialogs and message boxes, 36 methods): they stay in TombEditor behind one interface per area
   (`IRoomPrompts`, `IResourcePrompts`, ...) registered in `AddTombEditorDialogServices`, with the dialog
   implementation; the service never shows a dialog, the interactive body asks the prompt and passes the answer as an
   argument, as `RoomInteractiveCommands` does already ("the dialog decides what the core takes as an argument"). A test
   gives the answer.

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

No forwarding: a lane moves the methods of its area and all their callers in one change and deletes them from
`EditorActions`; it leaves no `EditorActions.X` that only forwards (AGENTS.md, Code Organization). A caller with a
container takes the interface by constructor; a caller without one (Panel3D and its mouse handlers, the context menus,
`Gizmo`) uses the `For(editor)` factory of the service at its entry point, as the interactive bodies do, with the editor it
already holds, never a new `Editor.Instance`. The shared guards (`CheckForRoomAndSectorSelection`, `VersionCheck`,
`CheckForLockedRooms`) go to the interactive-body layer of the group that uses them, because they show toasts and prompts.
When the last area has moved, `_editor`, the logger and the constants go, EditorActions.cs is deleted with its measures,
and the counts of `AmbientAccessRatchetTests` drop by the file's three uses of `Editor.Instance` and its two mutable
static fields.

## 5. Lanes

Each lane is one family of Command.cs or one area of EditorActions.cs (the two largest areas in two parts), small
enough for one agent, on its own `agents/GF-nn` branch. Parallel lanes touch Command.cs or EditorActions.cs in
disjoint places; they all lower the same ceilings, so every merge after the first conflicts on
`GodFileRatchetTests.cs`, and the merge sets each ceiling to the measure of the merged tree (the failing test names it).

Dependencies on other work:
- **P3P-5** (sector and geometry editing of the P3+ UX lane) edits `SectorCommandWrappers` (now the blocks
  `GeometryInteractiveCommands` and `SectorInteractiveCommands`), `SectorServices` and the geometry methods of EditorActions:
  GF-01, GF-20 and GF-21 start after it merges.
- **P35-H1** (the configuration slice H) moves `Configuration` behind a service: the View, Windows and Settings families
  (GF-07, GF-08) write the configuration through it, so they start after it merges.
- **The mode and tool slice D** (editor-state.md step 5): the General family and `SwitchToolOrdered` (GF-09) start
  after it.
- **The undo slice I** (editor-state.md step 7) and **the change notices J** (step 8): before them the services of
  section 4 stay in TombEditor; after them, one lane per area moves its service to TombEditor.Core (GF-40, later).
- **CMD-TEX** moves the Textures family (its own item, after GF-01 so it uses the family shape); GF-30 and GF-31
  start after it.

| Lane | Scope | Size | After |
|---|---|---|---|
| GF-01 | Geometry and Sectors families: `InteractiveCommandTable` and the family shape; the entries out of Command.cs. Done another way: the table and the shape came with GF-02, the bodies with CMD-GEO, and GF-10A moved the 87 entries into `GeometryInteractiveCommands` and `SectorInteractiveCommands`, which stay beside the two groups in `Commands/` | 415 lines of Command.cs | P3P-5 |
| GF-02 | Rooms family; the 11 bodies that call EditorActions into `RoomInteractiveCommands`; the claims of the five excluded entries | 242 | GF-01 |
| GF-03 | Objects family; the bodies that call EditorActions and the 3 inline ones into `ObjectInteractiveCommands` (a body that is one call stays that call, see 4); the 4 wad entries claimed by LevelSetup | 349 | GF-01 |
| GF-04 | Lighting family, claimed by Lights | 30 | GF-01 |
| CMD-TEX | Textures family, claimed by Texturing (own item). Done: the bodies and the claim (CMD-TEX), the 28 entries in `TexturingInteractiveCommands.AddTo` (GF-10A) | 231 | GF-01 |
| GF-05 | File family, claimed by LevelFiles and LevelBuild | 48 | GF-01 |
| GF-06 | Edit family; the Clipboard group; claims split as in section 4 | 213 | GF-01, GF-03 |
| GF-07 | View family, the View group | 177 | GF-01, P35-H1 |
| GF-08 | Windows and Settings families, the Shell group | 95 | GF-01, P35-H1 |
| GF-09 | General family, the Modes group; `SwitchToolOrdered` (the Tools area) into the mode and tool service | 238 + 52 | GF-01, slice D |
| GF-10 | Retire Command.cs (done). GF-10A: the Geometry, Sectors and Textures families out, so Command.cs declared no entry. GF-10B: `CommandType`, `CommandObj` and `CommandArgs` to files of their own under `Commands/`, `CommandHandler` with its lookup, static constructor and passed-in bodies to `TombEditor/CommandHandler.cs` (a move commit), Command.cs deleted with the two measures of `GodFileRatchetTests`, `LegacyCommandContributor` deleted (every entry was claimed), and the classes of the table renamed from `Legacy*` to `Interactive*` | about 190 | GF-01 to GF-09, CMD-TEX |
| GF-20 | Sector geometry, heights: `SmartBuildGeometry` into the room rebuild service; `EditSectorGeometry`, the smoothing, `ShapeGroup`, `ApplyHeightmap`, `SmoothRandom`, `SharpRandom`, `AverageSectors`, `FlattenRoomArea`, `RealignToStepHeight` | 15 methods, 591 lines | P3P-5, GF-01 |
| GF-21 | Sector geometry, splits and walls: the split flips, the diagonals, `RotateSectors`, `SetWall`, `SetFloor`, `SetCeiling`, `SetSurfaceWithoutUpdate`, `GridWalls`, `GridWallsSquares`, `ConvertAreaToQuads` | 13 methods, 599 lines | GF-20 |
| GF-22 | Sector flags and portals; `ChoosePortalDestination` behind a prompt | 6 methods, 189 lines | GF-20 |
| GF-23 | Room structure, create and delete: `MakeNewRoom`, `RenameRoom`, `DeleteRooms`, `CreateAdjoiningRoom*`, `DuplicateRoom`, the free slot checks, the alternate rooms | 12 methods, 452 lines | GF-02, GF-20 |
| GF-24 | Room structure, reshape and move: crop, merge, split, `TransformRooms`, `MoveRooms`, the locked room checks | 16 methods, 620 lines | GF-23 |
| GF-25 | Room selection and exchange; the room exchange service; delete the three methods without callers | 11 methods, 240 lines | GF-02 |
| GF-26 | Objects, transform and colors: move, rotate, scale, resize, reset, the colors | 18 methods, 250 lines | GF-03 |
| GF-27 | Objects, placement, deletion and selection: place, delete, find, bookmark, the item group, the statistics, the script ids | 28 methods, 691 lines | GF-26 |
| GF-28 | Triggers and event sets | 7 methods, 205 lines | GF-03, GF-06 |
| GF-29 | Lights | 7 methods, 78 lines | GF-04, GF-26 |
| GF-30 | Texturing, apply: `ApplyTextureToFace`, `ApplyTexture`, `GetFaces`, `TexturizeWallSection` and their helpers | 10 methods, 623 lines | CMD-TEX |
| GF-31 | Texturing, the rest: pick, find, rotate, mirror, `TexturizeGroup`, `TexturizeAll`, the tile size, `ClearAllTexturesInLevel` | 8 methods, 294 lines | GF-30 |
| GF-32 | Clipboard and selection guards; the clipboard service | 7 methods, 150 lines | GF-06 |
| GF-33 | Resources: wads, textures, imported geometry; `IResourcePrompts` | 22 methods, 520 lines | GF-03, GF-05 |
| GF-34 | Sounds: the assignment rules to TombLib.Data (Linux tests in TombLib.Data.Tests), the service over them | 7 methods, 139 lines | none |
| GF-35 | Level files and drops | 7 methods, 218 lines | GF-05 |
| GF-36 | Level build | 7 methods, 131 lines | GF-05 |
| GF-37 | Retire EditorActions.cs: the constants, the logger and `_editor`; delete the file and its measures | the rest | GF-09, GF-20 to GF-36 |
| GF-40 | Later, one lane per area: move the service to `TombEditor.Core/<Area>/` with Linux tests | per area | slices I and J |

Order: GF-01 first (it fixes the shape), with GF-34 beside it (no dependency). Then GF-02 to GF-06 and CMD-TEX in
parallel (separate families), and GF-20, GF-25, GF-26, GF-35 and GF-36 as their families land. GF-07 and GF-08 follow
P35-H1, GF-09 follows slice D, and GF-10 and GF-37 close.

## 6. Safety net per lane

- **Characterization goldens unchanged.** `Tests/TombEditor.Tests/Characterization`: `CommandCatalogTests`
  (`Goldens/CommandCatalog.txt`: names, types, friendly names, hotkeys, menu entries, toolbar buttons),
  `CommandEffectsTests` and `CommandEffectsThroughTheHostTests` (`Goldens/Commands`, one file per command case, both
  drivers), `UndoRoundTripTests` and `UndoRoundTripThroughTheHostTests` (`Goldens/Undo`), and
  `DialogSkippedCommandTests` (`Goldens/DialogSkips.txt`). A lane does not regenerate them (`TE_UPDATE_GOLDENS`): a
  changed golden is a changed behavior, and the lane stops and says so. The one expected change is path-keyed: the
  last section of CommandCatalog.txt lists the files that call `GetCommand("Name")`, so a body that moves with such a
  call (Cut runs `GetCommand("Copy")`, GF-06) adds its new file there; the lane regenerates the catalog and the diff
  shows that line only.
- **The groups' tests.** `Tests/TombEditor.Tests/Composition` (`CommandGroupSeamTests`, `SectorGroupTests`,
  `RoomGroupTests`, `ObjectsCommandTests`, `InteractiveCommandHostTests`): each id declared once, by exactly one
  group, with the shared descriptor of an entry (`InteractiveCommandDescriptors`). A lane that claims a family adds its
  ids to the group test of that group.
- **The agent references.** `docs/agents/tombeditor-commands.md` stays as it is: a family lane adds no core, so
  `dotnet run --project Tools/AgentReference -p:Platform=x64 -- --check` passes on Linux and
  `TombEditorAgentReferenceTests.TheCommittedReferenceIsCurrent` on Windows. A change of a core's description is a
  regeneration with a reason in the commit.
- **The ratchets.** `GodFileRatchetTests` (the lines and the methods of EditorActions.cs, the measures of Command.cs
  having gone with the file; lower the ceilings to the new measures in the same commit) and
  `AmbientAccessRatchetTests` (no new `Editor.Instance`, `EditorAccessor` or service locator use; a moved method that
  reads the editor through a service lowers the counts), both on Linux. A lane that adds a command group raises the
  `EditorAccessor` ceiling by one, because each group passes the accessor to the `CommandGroupContributor`
  constructor; no other new use is allowed.
- **New Linux tests** for what a lane moves to TombLib or TombEditor.Core: the pure rules against the old behavior on
  small levels (the characterization fixture builders in `Tests/Shared` help), under the AGENTS.md test rule. A test
  goes in the project that covers the code it tests: `Tests/TombLib.Data.Tests` for TombLib.Data, `Tests/TombLib.Tests`
  for TombLib, `Tests/TombEditor.Core.Tests` for TombEditor.Core; run each of them and compare with the Linux
  baseline.
- **Windows only**: the characterization tests, the group tests and the agent reference comparison of the program run
  only on Windows (`Tools/CloudSession/linux-test-baseline.txt` lists them), so a lane built on Linux reports them
  as its Windows checks ([windows-checks.md](windows-checks.md)), with the UI it touched: the menu items and keys of
  the moved family, a dialog that moved behind a prompt, the keyboard layout dialog (the order of its list).

## 7. Checklist for one lane

1. Only this family or area. List its entries or methods and their callers from the tables above, and check them
   against the tree (the numbers drift).
2. Family lane: write the `<Family>InteractiveCommands` block in the order of Command.cs, move the bodies, claim the family
   in its group (section 4), register nothing new. Area lane: split the pure rules into TombLib.Data with tests in
   TombLib.Data.Tests, move the methods into the service with constructor seams, put the dialogs behind the prompt
   interface, migrate every caller, delete the methods from EditorActions. No moved method reads the selection, the picks, the
   mode or the camera (section 4, "Told, not looked up").
3. A move of a file is its own commit (AGENTS.md, Moving Files and Types).
4. Lower the ceilings of `GodFileRatchetTests` (and of `AmbientAccessRatchetTests` where a count dropped).
5. Comments state behavior, not plans (RepositoryHygieneTests). Build the solution with 0 errors and no new warnings
   in the touched files; run TombLib.Data.Tests, TombLib.Tests, TombEditor.Core.Tests and TombEditor.Tests and
   compare with the Linux baseline.
6. Report the Windows tests of section 6 to run and the UI to open; what the lane left goes into
   [open-work.md](open-work.md).

## 8. EditorActions.cs, method by method

Line is where the method starts (its XML documentation included); Lines include the documentation; Callers are
outside / inside / tests as in section 3. An overloaded name is one row (`x2`), with the line of its first overload and
the lines of all of them.

### Sector geometry

| Method | Line | Lines | Callers | Slices | UI | Wrapped by |
|---|---|---|---|---|---|---|
| `SmartBuildGeometry` | 111 | 13 | 4 / 24 / 0 | DHJM | - | BuildingServices |
| `EditSectorGeometry` | 133 | 239 | 4 / 0 / 0 | I | - | SectorServices |
| `DiagonalStepOf` (private) | 373 | 3 | 0 / 1 / 0 | - | - | - |
| `SmoothSector` | 482 | 16 | 2 / 0 / 0 | I | - | - |
| `SmoothArea` | 499 | 40 | 1 / 0 / 0 | I | - | SectorServices |
| `SmoothSectorCorner` (private) | 540 | 59 | 0 / 2 / 0 | - | - | - |
| `ShapeGroup` | 600 | 61 | 1 / 0 / 0 | D | - | - |
| `ApplyHeightmap` | 662 | 28 | 1 / 0 / 0 | D | - | - |
| `FlipFloorSplit` | 691 | 23 | 2 / 0 / 0 | I | - | SectorServices |
| `FlipCeilingSplit` | 715 | 23 | 2 / 0 / 0 | I | - | SectorServices |
| `SetDiagonalFloorSplit` | 2808 | 80 | 1 / 0 / 0 | I | - | SectorServices |
| `SetDiagonalCeilingSplit` | 2889 | 80 | 1 / 0 / 0 | I | - | SectorServices |
| `SetDiagonalWall` | 2970 | 82 | 1 / 0 / 0 | IJ | - | SectorServices |
| `RotateSectors` | 3053 | 28 | 1 / 0 / 0 | BIJ | - | - |
| `SetWall` | 3082 | 22 | 1 / 0 / 0 | IJ | - | SectorServices |
| `SetFloor` | 3105 | 7 | 1 / 0 / 0 | IJ | - | SectorServices |
| `SetCeiling` | 3113 | 7 | 1 / 0 / 0 | IJ | - | SectorServices |
| `SetSurfaceWithoutUpdate` | 3121 | 21 | 2 / 2 / 0 | - | - | - |
| `SmoothRandom` x2 | 3379 | 32 | 1 / 1 / 0 | DI | - | SectorServices |
| `SharpRandom` x2 | 3413 | 26 | 1 / 1 / 0 | DI | - | SectorServices |
| `AverageSectors` | 3441 | 25 | 1 / 0 / 0 | I | - | SectorServices |
| `GridWalls` | 3467 | 83 | 1 / 0 / 0 | DI | - | SectorServices |
| `GridWallsSquares` | 3551 | 129 | 3 / 2 / 0 | DHI | - | LevelFileServices, SectorServices |
| `FlattenRoomArea` | 3889 | 30 | 5 / 1 / 0 | I | - | SectorServices |
| `RealignToStepHeight` | 6343 | 19 | 1 / 0 / 0 | I | - | SectorServices |
| `ConvertAreaToQuads` | 6363 | 14 | 1 / 0 / 0 | I | - | SectorServices |

### Sector flags and portals

| Method | Line | Lines | Callers | Slices | UI | Wrapped by |
|---|---|---|---|---|---|---|
| `ToggleSectorFlag` | 3143 | 69 | 1 / 0 / 0 | HIJ | - | SectorServices |
| `ToggleForceFloorSolid` | 3213 | 19 | 1 / 0 / 0 | IJ | - | SectorServices |
| `ChoosePortalDestination` | 3233 | 15 | 2 / 0 / 0 | B | dialog | GeometryInteractiveCommands |
| `CreatePortal` | 3249 | 52 | 4 / 0 / 0 | ABDHIJ | - | BuildingServices, SectorServices |
| `SetPortalOpacity` | 5490 | 17 | 3 / 0 / 3 | BDGHIJ | owner | - |
| `ToggleClassicPortalMirror` | 5508 | 17 | 1 / 0 / 2 | BGIJ | owner | - |

### Room structure

| Method | Line | Lines | Callers | Slices | UI | Wrapped by |
|---|---|---|---|---|---|---|
| `MakeNewRoom` | 2614 | 19 | 2 / 0 / 0 | BHIJ | - | RoomServices |
| `RenameRoom` | 2634 | 11 | 1 / 0 / 15 | IJ | - | RoomServices |
| `DeleteRooms` | 2646 | 77 | 9 / 0 / 17 | BDGHIJ | dialog | RoomServices |
| `CropRoom` | 2724 | 30 | 2 / 0 / 0 | - | dialog | - |
| `CropRemovesPortalsOrTriggers` | 2755 | 9 | 1 / 1 / 0 | - | - | RoomServices |
| `CropRoomToArea` | 2765 | 42 | 1 / 1 / 3 | ABDHIJ | - | RoomServices |
| `AlternateRoomEnable` | 3302 | 28 | 2 / 0 / 12 | DHIJ | - | FlipMapServices |
| `AlternateRoomDisableWithWarning` | 3331 | 13 | 1 / 0 / 0 | J | dialog | - |
| `AlternateRoomDisable` | 3345 | 33 | 1 / 1 / 5 | BIJ | - | FlipMapServices |
| `CreateAdjoiningRoom` | 3681 | 8 | 2 / 0 / 4 | - | - | - |
| `CreateAdjoiningRoomOrRefuse` | 3690 | 198 | 3 / 1 / 0 | BDHIJ | - | BuildingServices, RoomServices |
| `MergeRoomsHorizontally` x2 | 3920 | 329 | 3 / 1 / 7 | BDHIJ | dialog | RoomServices |
| `SplitRoom` x2 | 4251 | 58 | 2 / 1 / 8 | ABDHIJ | owner | RoomServices |
| `RequireFreeRoomSlots` | 4316 | 10 | 0 / 2 / 0 | - | - | - |
| `HasFreeRoomSlots` | 4327 | 7 | 0 / 2 / 0 | J | - | - |
| `DuplicateRoom` x2 | 4338 | 48 | 1 / 1 / 3 | BDHIJ | owner | RoomServices |
| `CheckForLockedRooms` | 4405 | 25 | 3 / 0 / 0 | GH | dialog | RoomInteractiveCommands |
| `UnlockRooms` | 4431 | 15 | 0 / 1 / 2 | IJ | - | - |
| `ConfirmOutsidePortalRemoval` (private) | 5245 | 7 | 0 / 1 / 0 | - | dialog | - |
| `TransformRooms` x2 | 5253 | 48 | 9 / 2 / 0 | BDHIJ | owner | RoomServices |
| `TransformSelectedRooms` | 5256 | 7 | 0 / 1 / 9 | B | - | - |
| `ReplaceTransformedRoomsInSelection` (private) | 5311 | 11 | 0 / 1 / 0 | B | - | - |
| `MoveSelectedRooms` | 5918 | 2 | 0 / 0 / 0 | - | - | - |
| `MoveRooms` | 5921 | 37 | 5 / 0 / 0 | DHIJ | - | RoomServices |

### Room selection and exchange

| Method | Line | Lines | Callers | Slices | UI | Wrapped by |
|---|---|---|---|---|---|---|
| `SelectConnectedRooms` | 4311 | 4 | 0 / 0 / 0 | BJ | - | - |
| `ExportCurrentRoom` | 5614 | 4 | 0 / 0 / 0 | B | owner | - |
| `ExportRooms` | 5619 | 81 | 2 / 1 / 0 | BGJ | dialog | - |
| `ImportRooms` | 5701 | 90 | 1 / 0 / 0 | BGJ | dialog | - |
| `SelectWaterRooms` | 6037 | 5 | 1 / 0 / 0 | J | - | RoomServices |
| `SelectSkyRooms` | 6043 | 5 | 1 / 0 / 0 | J | - | RoomServices |
| `SelectQuicksandRooms` | 6049 | 5 | 1 / 0 / 0 | J | - | RoomServices |
| `SelectOutsideRooms` | 6054 | 5 | 1 / 0 / 0 | J | - | RoomServices |
| `SelectRoomsByTags` x2 | 6060 | 32 | 2 / 1 / 0 | J | dialog | RoomServices |
| `TrySelectRooms` (private) | 6094 | 9 | 0 / 5 / 0 | B | - | - |

### Objects

| Method | Line | Lines | Callers | Slices | UI | Wrapped by |
|---|---|---|---|---|---|---|
| `ResetObjectRotation` | 377 | 26 | 4 / 0 / 4 | IJ | - | - |
| `ResetObjectScale` | 404 | 13 | 1 / 0 / 0 | IJ | - | - |
| `ApplyObjectColor` | 418 | 5 | 2 / 2 / 2 | - | - | - |
| `NotifyObjectColorChanged` (private) | 424 | 8 | 0 / 2 / 0 | J | - | - |
| `CaptureObjectColors` (private) | 433 | 7 | 0 / 1 / 0 | - | - | - |
| `RestoreObjectColors` (private) | 441 | 5 | 0 / 1 / 0 | - | - | - |
| `EditColor` | 448 | 31 | 4 / 3 / 0 | EI | dialog | - |
| `AddGhostBlocks` | 873 | 2 | 1 / 0 / 0 | - | - | - |
| `AddBoxVolumeInSelectedArea` | 876 | 25 | 1 / 0 / 0 | ABIJ | owner | - |
| `GetMovementPrecision` | 902 | 8 | 0 / 1 / 0 | - | - | - |
| `ScaleObject` | 911 | 19 | 6 / 0 / 0 | BJ | - | - |
| `ResizeObject` | 931 | 11 | 3 / 0 / 0 | BJ | - | - |
| `MoveObject` x3 | 943 | 50 | 4 / 4 / 2 | IJK | - | LightServices |
| `MoveObjectRelative` | 996 | 5 | 2 / 0 / 0 | I | - | ObjectServices, GeometryInteractiveCommands |
| `MoveObjectToOtherRoom` | 1002 | 7 | 2 / 0 / 1 | - | - | - |
| `RotateObject` | 1010 | 44 | 4 / 0 / 0 | IJ | - | ObjectServices |
| `RenameObject` | 1066 | 30 | 2 / 0 / 0 | GJ | dialog | - |
| `EditObject` | 1097 | 175 | 7 / 0 / 0 | BGIJ | dialog | - |
| `DeleteObjects` | 1311 | 51 | 5 / 1 / 18 | BHIJ | dialog | ObjectServices |
| `FindMissingObjects` | 1363 | 7 | 2 / 0 / 0 | - | - | - |
| `DeleteObject` | 1371 | 5 | 3 / 0 / 33 | - | owner | - |
| `DeleteObjectWithoutUpdate` | 1377 | 44 | 7 / 2 / 2 | DHJK | - | - |
| `AllocateScriptIds` x2 | 2406 | 34 | 4 / 5 / 0 | J | - | CameraServices, VolumeServices |
| `AllocateScriptIdsWithCache` (private) | 2442 | 18 | 0 / 1 / 0 | J | - | - |
| `PlaceObject` | 2469 | 2 | 20 / 2 / 0 | - | - | - |
| `PlaceObjectWithoutUpdate` x2 | 2472 | 17 | 2 / 4 / 0 | BJ | - | ObjectServices |
| `PlaceGhostBlockWithoutUpdate` | 2491 | 18 | 2 / 0 / 1 | BJ | - | ObjectServices |
| `PlaceObjectGroupContents` | 2510 | 30 | 1 / 0 / 0 | BIJ | - | ObjectServices |
| `SelectObjectsInArea` | 2541 | 32 | 4 / 0 / 0 | ABG | owner | - |
| `MultiSelect` | 2574 | 39 | 2 / 1 / 0 | B | - | - |
| `SelectFloorBelowObject` | 5441 | 14 | 2 / 0 / 0 | ABG | - | - |
| `MoveLara` | 5456 | 2 | 3 / 0 / 0 | - | owner | - |
| `GetCurrentItemWithMessage` | 5557 | 8 | 0 / 1 / 0 | - | - | - |
| `FindItem` | 5566 | 21 | 2 / 0 / 0 | BGJ | - | - |
| `FindImportedGeometry` | 5588 | 20 | 2 / 0 / 0 | BGJ | - | - |
| `ReplaceObject` | 5609 | 4 | 2 / 0 / 0 | - | dialog | - |
| `SplitSectorObjectOnSelection` | 5959 | 12 | 1 / 0 / 5 | AG | - | - |
| `BookmarkObject` | 5972 | 5 | 3 / 1 / 0 | CG | - | - |
| `SetStaticMeshesColorToRoomAmbientLight` | 6104 | 2 | 1 / 0 / 4 | B | - | - |
| `SetStaticMeshesColor` | 6108 | 9 | 1 / 0 / 1 | B | dialog | - |
| `MakeQuickItemGroup` | 6119 | 49 | 1 / 0 / 0 | BGJ | dialog, clipboard | - |
| `GetObjectStatistics` | 6315 | 27 | 1 / 0 / 0 | J | - | - |

### Triggers and event sets

| Method | Line | Lines | Callers | Slices | UI | Wrapped by |
|---|---|---|---|---|---|---|
| `AddTrigger` x3 | 739 | 116 | 4 / 4 / 0 | BCHJ | dialog | - |
| `AddTriggers` | 742 | 14 | 2 / 2 / 0 | IJ | - | BuildingServices |
| `EditEventSets` | 1422 | 20 | 2 / 2 / 0 | - | dialog | - |
| `DeleteEventSet` | 1443 | 29 | 4 / 0 / 6 | IJ | - | VolumeServices |
| `ReplaceEventSetNames` | 1473 | 26 | 2 / 0 / 0 | - | - | VolumeServices |

### Lights

| Method | Line | Lines | Callers | Slices | UI | Wrapped by |
|---|---|---|---|---|---|---|
| `RebuildLightsForObject` | 1055 | 2 | 6 / 6 / 1 | K | - | - |
| `GetLightingRoomsForObject` | 1058 | 7 | 1 / 1 / 0 | - | - | - |
| `PlaceLight` | 2461 | 7 | 7 / 0 / 0 | CDJ | - | - |
| `UpdateLight` | 4447 | 19 | 2 / 2 / 3 | BIJK | - | - |
| `UpdateLightQuality` | 4467 | 10 | 1 / 0 / 0 | BIJK | - | - |
| `UpdateLightType` | 4478 | 10 | 1 / 0 / 0 | IJK | - | - |
| `EditLightColor` | 4490 | 23 | 1 / 1 / 0 | GIJ | dialog | - |

### Texturing

| Method | Line | Lines | Callers | Slices | UI | Wrapped by |
|---|---|---|---|---|---|---|
| `RotateTexture` | 1500 | 15 | 1 / 0 / 0 | BIJ | - | - |
| `MirrorTexture` | 1516 | 14 | 1 / 0 / 0 | BIJ | - | - |
| `PickTexture` | 1531 | 34 | 1 / 0 / 0 | CEH | - | - |
| `FindTextures` | 1566 | 87 | 1 / 0 / 0 | BJ | - | - |
| `FaceIsPortal` (private) | 1654 | 13 | 0 / 1 / 0 | - | - | - |
| `CheckTextureAttributes` (private) | 1668 | 28 | 0 / 2 / 0 | GH | - | - |
| `ShouldAutoSwitchToSkybox` (private) | 1699 | 3 | 0 / 2 / 0 | H | - | - |
| `SwitchToSkybox` (private) | 1703 | 5 | 0 / 2 / 0 | J | - | - |
| `PushTextureUndo` (internal) | 1709 | 13 | 1 / 3 / 0 | I | - | TexturingServices |
| `ApplyTextureToFace` (internal) | 1723 | 229 | 2 / 5 / 0 | DI | - | TexturingServices |
| `ApplyTexture` | 1953 | 14 | 2 / 0 / 5 | J | - | - |
| `GetFaces` | 1968 | 205 | 1 / 2 / 0 | - | - | - |
| `GetAreaExtremums` (private) | 2174 | 21 | 0 / 2 / 0 | - | - | - |
| `TexturizeWallSection` | 2196 | 92 | 0 / 3 / 0 | - | - | - |
| `TexturizeGroup` | 2289 | 69 | 4 / 0 / 0 | BJ | - | TexturingServices |
| `TexturizeAll` | 2359 | 46 | 9 / 3 / 1 | BJ | - | - |
| `ClearAllTexturesInLevel` | 4807 | 24 | 1 / 0 / 3 | I | - | - |
| `SetSelectionTileSize` | 6031 | 5 | 2 / 0 / 0 | H | - | - |

### Clipboard and selection guards

| Method | Line | Lines | Callers | Slices | UI | Wrapped by |
|---|---|---|---|---|---|---|
| `PasteObject` | 1273 | 37 | 2 / 0 / 0 | GJ | clipboard | - |
| `CheckForRoomAndSectorSelection` | 4388 | 9 | 7 / 1 / 0 | ABG | owner | RoomInteractiveCommands, GeometryInteractiveCommands, SectorSelectionArguments |
| `VersionCheck` | 4398 | 6 | 2 / 6 / 0 | G | - | - |
| `TryCopyObject` | 5323 | 34 | 2 / 0 / 0 | BG | owner, clipboard | - |
| `TryCopySectors` | 5358 | 7 | 1 / 0 / 0 | B | owner, clipboard | - |
| `TryStampObject` | 5366 | 19 | 2 / 0 / 0 | BDG | owner | - |
| `TryPasteSectors` | 5386 | 38 | 1 / 0 / 0 | ABDHIJ | owner, clipboard | - |

### Resources: wads, textures, imported geometry

| Method | Line | Lines | Callers | Slices | UI | Wrapped by |
|---|---|---|---|---|---|---|
| `AddAndPlaceImportedGeometry` x2 | 4654 | 36 | 2 / 1 / 3 | BIJ | owner | ImportedGeometryServices |
| `AddImportedGeometry` | 4679 | 13 | 2 / 0 / 0 | I | owner | - |
| `LoadImportedGeometry` (private) | 4693 | 30 | 0 / 2 / 0 | J | dialog | - |
| `AddImportedGeometryToLevel` | 4739 | 21 | 1 / 2 / 1 | IJ | - | ImportedGeometryServices |
| `AddTexture` | 4763 | 43 | 2 / 1 / 10 | IJ | dialog | - |
| `UnloadTextures` | 4832 | 8 | 1 / 0 / 0 | J | dialog | - |
| `UnloadAllTextures` | 4843 | 16 | 0 / 1 / 4 | IJ | - | - |
| `RemoveTextures` | 4862 | 8 | 1 / 0 / 0 | J | dialog | - |
| `RemoveAllTextures` | 4873 | 18 | 0 / 1 / 6 | CIJ | - | - |
| `RemoveTexture` x2 | 4894 | 26 | 2 / 1 / 2 | CIJ | dialog | TexturingServices |
| `AddWad` | 4926 | 77 | 5 / 1 / 1 | IJ | dialog | LevelSetupServices |
| `AddWadsToLevel` | 5006 | 33 | 1 / 1 / 4 | GIJ | - | LevelSetupServices |
| `AutoswitchGameVersion` | 5042 | 40 | 2 / 1 / 5 | GH | - | LevelSetupServices |
| `RemoveWads` | 5083 | 8 | 1 / 0 / 0 | J | dialog | - |
| `RemoveAllWads` | 5094 | 13 | 0 / 1 / 6 | IJ | - | - |
| `ReloadWads` | 5110 | 9 | 1 / 0 / 0 | J | owner | - |
| `ReloadResource` | 5120 | 10 | 5 / 0 / 1 | - | dialog | - |
| `ReloadResourceFromPath` | 5131 | 56 | 0 / 1 / 2 | GIJ | dialog | - |
| `ReplaceResourceFiles` (private) | 5188 | 47 | 0 / 1 / 0 | J | - | - |
| `ReloadSounds` | 5236 | 8 | 1 / 0 / 0 | J | owner | - |

### Sounds

| Method | Line | Lines | Callers | Slices | UI | Wrapped by |
|---|---|---|---|---|---|---|
| `AutoLoadSamplePath` | 6169 | 39 | 0 / 1 / 0 | - | - | - |
| `AutodetectAndAssignSounds` | 6209 | 11 | 1 / 1 / 0 | - | dialog | - |
| `AssignHardcodedSounds` | 6221 | 15 | 1 / 1 / 0 | - | - | - |
| `AssignCatalogSounds` | 6237 | 7 | 1 / 0 / 0 | - | - | - |
| `AssignSoundSourcesSounds` | 6245 | 15 | 1 / 1 / 0 | J | - | - |
| `AssignWadSounds` | 6261 | 10 | 1 / 1 / 0 | J | - | - |
| `AssignTriggerSounds` | 6272 | 42 | 0 / 1 / 0 | J | - | - |

### Level files and drops

| Method | Line | Lines | Callers | Slices | UI | Wrapped by |
|---|---|---|---|---|---|---|
| `ContinueOnFileDrop` | 90 | 20 | 5 / 2 / 0 | J | dialog | - |
| `DragDropFileSupported` | 5425 | 15 | 3 / 0 / 0 | - | - | - |
| `DragDropCommonFiles` | 5459 | 30 | 3 / 0 / 0 | J | owner | - |
| `SaveLevel` | 5526 | 30 | 2 / 1 / 0 | GJ | dialog | - |
| `ConvertLevelToTombEngine` | 5792 | 25 | 1 / 0 / 0 | - | dialog | - |
| `OpenLevel` | 5818 | 52 | 6 / 2 / 0 | GJ | dialog | - |
| `OpenLevelPrj` | 5871 | 46 | 2 / 1 / 0 | HJ | dialog | - |

### Level build

| Method | Line | Lines | Callers | Slices | UI | Wrapped by |
|---|---|---|---|---|---|---|
| `BuildLevel` | 4516 | 32 | 2 / 1 / 0 | GJ | dialog | - |
| `PrepareSettingsForBuild` | 4549 | 29 | 3 / 1 / 0 | - | - | LevelBuildServices |
| `CompileLevel` | 4579 | 19 | 3 / 1 / 0 | - | - | LevelBuildServices |
| `FormatElapsedSmart` x2 (private) | 4599 | 29 | 0 / 2 / 0 | - | - | - |
| `BuildLevelAndPlay` | 4630 | 16 | 2 / 0 / 0 | GJ | owner | - |
| `IsLaraInLevel` | 4647 | 6 | 0 / 1 / 0 | J | - | - |

### Tools

| Method | Line | Lines | Callers | Slices | UI | Wrapped by |
|---|---|---|---|---|---|---|
| `SwitchToolOrdered` (moved, GF-09: `ToolOrder` in `TombEditor.Core/Modes`, the Modes bodies) | 5978 | 52 | 14 / 0 / 0 | D | - | - |

## 9. WadTool

WadTool had the same shape on a smaller scale: `WadTool/WadToolClass.cs`, the counterpart of `Editor`;
`WadTool/WadActions.cs`, the counterpart of `EditorActions.cs`; and the largest view models of the suite
(`MeshEditorWindowViewModel`, the partials of `AnimationEditorWindowViewModel`). Its design is in
[wadtool-architecture.md](wadtool-architecture.md): what each held, the options for its lifetimes (an app scope, a
session per open wad in two role slots, a session per open editor), and the slices WT-GOD-0 to WT-GOD-7, which are
done: the tool object and `WadActions.cs` are deleted. It reuses the patterns above where they fit (a service per area
with its prompts, the ratchet tests); it needs no command groups, because every WadTool command is a workbench
descriptor already. Both view models are split now into a class per area with its own state; the ratchets of their
lines stay, so that nothing grows back.
