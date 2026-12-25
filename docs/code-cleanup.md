# Code cleanup: what is hard to read, worst first

Status: a list to choose from, nothing decided and nothing started. The maintainer picks what is done.

It comes from a reading of the whole suite except TombIDE at commit 0f422550a (December 2026): seven readers, one region each, and
a second reader who opened the worst entries and followed the faults in the code. Nothing was built or run for it, so a fault marked as
confirmed was followed in the code, not seen in the program. Compare a line with the code before you work on it.

Short: nothing left is as hard to read as the old texture packers were, and the new ones are fine. The trouble sits in about 20 places,
nearly always one very long method. Suggested first: the small faults, the conversion to TombEngine (tests first), the import of models, and
one settings store for WadTool and SoundTool. The readers of old formats stay as they are until there are sample files to test them with.

Short paths: `C/` = TombLib/TombLib.Compilers/LevelData/Compilers/, `LD/` = TombLib/TombLib.Data/LevelData/, `W/` = TombLib/TombLib.Data/Wad/,
`G/` = TombLib/TombLib.Data/GeometryIO/, `U/` = TombLib/TombLib.Data/Utils/, `R/` = TombLib/TombLib.Rendering/Rendering/,
`ER/` = TombEditor.Core/Rendering/, `TE/` = TombEditor/, `TEC/` = TombEditor.Core/, `WT/` = WadTool/, `ST/` = SoundTool/,
`TWPF/` = TombLib/TombLib.WPF/. READ (hard to say what it does) and KEEP (costly or risky to change) run from 0 to 10; the old texture
packers were 10 in both. "(u)": taken from the first reader, not opened by the second.

## The list

Tests: what holds the behaviour of this code today. Size: S up to a day, M some days, L more than a week, for one person who knows the code.
Risk = risk for users if it is rebuilt.

| # | What | What is wrong | READ | KEEP | Tests | Size | Risk | Advice |
|---|---|---|---|---|---|---|---|---|
| | **SEVERE** | | | | | | | |
| 1 | LD/IO/PrjLoader.cs (2317), with LD/SectorGeometry/LegacyWallGeometry.cs | One method of nearly 1900 lines (from line 97) reads the old project file, repairs portals and builds the level, with gotos, static fields as hand-over and comments that are wrong. | 9 | 7 | none | L | high: old projects | LEAVE; repair the faults below |
| 2 | C/Rooms.cs BuildRoom 164-835 and C/TombEngine/Rooms.cs BuildRoom 133-700, normals 1022-1238 | Each engine family has one method of 570 to 670 lines, up to nine levels deep, that does the same seven steps in its own way. | 8 | 8 | good | L | high: every level file | WITH THE NEXT WORK THERE (package 3) |
| 3 | LD/Room.cs (2158), RoomGeometry.cs (1628), Sector.cs (869), SectorGeometry/RoomExtensionMethods.cs | One class knows geometry, light, portals, objects and copying; walls are built by four copies that differ only in direction. | 7 | 9 | good | L | high | LEAVE to docs/geometry-plan.md |
| | **BAD** | | | | | | | |
| 4 | TE/Texturing/FaceTexturing.cs (912): ApplyTextureToFace 164-391, GetFaces 440-647, TexturizeWallSection | The same calculation of texture corners stands three times, the same choice of faces five times, once per direction; one comment reads "WTF? But it works!". | 8 | 7 | some | M | middling: seen at once, undo helps | WITH THE NEXT WORK THERE; GetFaces can go first (package 6) |
| 5 | W/TrLevels/TrLevelOperations.cs (619) and W/Tr4Wad/Tr4WadOperations.cs (737) | The conversion of old objects exists twice and has drifted: each copy has repairs the other lacks. | 7 | 8 | none | M | high: silent damage to imported objects | LEAVE until sample files exist |
| 6 | W/TrLevels/TrLevel.cs LoadLevel 46-1019, Structs.cs (586) | One method of nearly 1000 lines reads five level formats, reads values only "for debugging" and has its own copies of the compilers' structs. | 7 | 7 | none | L | high | LEAVE (format code, one commit in the history at hand) |
| 7 | C/FloorData.cs: BuildFloorData, BuildFloorDataForSector; C/TombEngine/FloorData.cs | Two methods of about 300 lines; the search for the room behind a wall or ceiling stands several times, and one height is averaged and thrown away. | 7 | 7 | good | M | high: collision in the game | WITH THE NEXT WORK THERE (package 4) |
| 8 | TE/Features/Panel3D: MouseHandler/Panel3DMouseMove.cs 48-385, Panel3DMouseDown.cs, ToolHandler.cs | One stroke of any tool runs through two methods of about 300 lines that ask again and again which tool is active. | 8 | 7 | some | L | middling: undo helps | WITH THE NEXT WORK THERE (package 7) |
| 9 | LD/IO/TombEngineConverter.cs (667) | Rules for single objects, renumbering and copying in one pass; slot numbers in shared state; faults follow from it. | 7 | 7 | some: wads yes, projects none | M | middling | TACKLE NOW (package 2) |
| 10 | G/Importers/Assimp.cs ImportFromFile 151-574; W/WadMesh.cs ImportFromExternalModel 595-803 | Two methods of 420 and 210 lines, one after the other for the same model, with a search over all vertices for each vertex and a comment "ULTRA HACK". | 7 | 6 | some | M | middling | TACKLE NOW, faults first (package 5) |
| 11 | G/RoomGeometryExporter.cs 91-329 | Corner tables for floor, ceiling and triangles are written out twice, with dead factors. | 7 | 6 | none | M | small | Faults now (package 5); the tables with step R3 of the geometry plan |
| 12 | C/Wad.cs 31-205 and 213-549 | Mesh size is counted by hand; unused objects, frames and animations are handled in one method. | 7 | 7 | good | M | high | WITH THE NEXT WORK THERE |
| 13 | LD/IO/Prj2Loader.cs (2168), Prj2Writer.cs (1054) | Long readers and writers of the project file. | 6 | 7 | good | L | high | LEAVE (decided by the owner) |
| 14 | TE/Features/Panel3D/Brush/Helper.cs (977), Actions.cs, Panel3DObjectBrush.cs | One stroke is spread over static fields, fields of the view and settings; the loops over the area stand two or three times. | 6 | 7 | some | M | middling | WITH THE NEXT WORK THERE (package 7); the fault now |
| 15 | U/ScriptingUtils.cs GetAllNodeFunctions 73-272 | The parser of the node catalogs is one deep method; an error drops the rest of a file in silence. | 7 | 5 | none of the parser | S | middling: event nodes | WITH THE NEXT WORK THERE; message about the error now |
| 16 | R/SectorTextures.cs 252-656 | 400 lines of nested switches hold what could be a table by direction. | 6 | 6 | good | M | small: only shown | LEAVE until step R5 of the geometry plan |
| | **MIDDLING** | | | | | | | |
| 17 | TWPF/Features/AnimatedTextures/AnimatedTexturesWindowViewModel.Procedural.cs 108-386 | One method of nearly 280 lines checks, changes the set, computes eleven effects and refreshes the window. | 7 | 5 | none | M | small | WITH THE NEXT WORK THERE |
| 18 | TE/Undo.cs ChangeObjectPropertyUndoInstance 255-383 | Values are stored by position in an untyped list that is written out twice; one value was forgotten. | 5 | 6 | some | S | small | TACKLE NOW (package 1) |
| 19 | WT/AnimationEditor.cs UpdateTransform 216-293 | Undo, six modes and repair of values in one loop, with a wrong turning point in two modes. | 6 | 5 | some | S | small | TACKLE NOW with its fault (package 1) |
| 20 | WT/Settings/WadToolSettingsStore.cs (432), ST/Settings/SoundToolSettingsStore.cs (353) | The same class twice, about 200 equal lines, already drifted. | 3 | 5 | good | M | small: settings | TACKLE NOW (package 8) |
| 21 | ER/EditorGeometryRenderer.cs (1319), worst 704-869 | Many kinds of geometry in one class; the ghost block body is one long method. | 6 | 6 | some | M | small: only shown | WITH the speed work |
| 22 | ER/RenderScene.cs, ER/ServiceObjectRenderer.cs (875), R/Preview/WadObjectPreviewRenderer.cs | A constructor with 52 and a method with 22 parameters; shader flags as bare numbers 1, 2, 4, 8, 16. | 6 | 5 | some | M | small | WITH the speed work; naming the flags is S |
| 23 | TEC/SectorEditing/SectorRegionRaise.cs 73-287, GroupShapeEdits.cs | One method of 215 lines with a goto; a short formula beside it that nobody can follow. | 7 | 3 | good | M | small | WITH THE NEXT WORK THERE |
| 24 | TE/Undo/LevelSettingsSnapshot.cs (605), LegacyUndoBridge.cs (710) (u) | Much state and a fixed order of calls, but explained and tested. | 6 | 5 | good | M | middling | LEAVE |
| 25 | WT/Controls/PanelRenderingMesh.cs (928), the static, animation and skeleton panels | Four views repeat the same frame of mouse, gizmo and clean-up; setters start edits. | 6 | 6 | some | M | small | WITH THE NEXT WORK THERE |
| 26 | WT/Features/Dialogs: StaticEditor view model (872), ReplaceAnimCommands (246), StateChangesEditor (396) (u), AnimCommandsEditor (366) | Two boxes as two copies; hits matched by a running counter; two sister dialogs save by opposite rules. | 5 | 5 | some | M | middling: edits in dialogs | WITH THE NEXT WORK THERE |
| 27 | TWPF/Controls/Rendering/RenderingPanel.Input.cs WndProc 150-275 | A switch over raw hexadecimal message numbers. | 6 | 5 | some | S | small | WITH THE NEXT WORK THERE: names for the numbers are enough |
| 28 | TWPF/CustomControls/AnimationTrackBar.cs OnRender 457-649 | One method draws everything, in passes whose number changes the meaning. | 7 | 4 | some | M | small | LEAVE |
| 29 | TE/Features/Map2D/DepthBar.cs 584-677 | Merging of triangles with three gotos and a variable whose name says the opposite. | 7 | 4 | good | S | small | LEAVE |
| 30 | TE/MainWindow.xaml.cs (1123) (u in part) | Docking, layouts, view settings, menus and closing in one window class; long rather than hard. | 5 | 5 | some | M | small | WITH the end of Editor.cs |
| 31 | Message boxes: TWPF/UserDialogs.cs, MessageBoxService.cs, MessageBoxEscapeHandler.cs, WorkbenchMessageBoxService.cs | Several ways to ask one question; Escape works by the English captions of the box. | 4 | 6 | some | M | small | WITH THE NEXT WORK THERE |
| 32 | Options windows of Tomb Editor and WadTool beside the shared one (u in part) | The same dialog written twice, beside a third one that could serve both. | 4 | 6 | some | L | small | LEAVE until options are changed anyway |
| 33 | TE/LevelResources/RoomGeometryFiles.cs 78-166 | Reads a number out of a name in a way that never fits the names the editor writes. | 6 | 4 | some, none for the placing | M | small | WITH its fault, after a decision (fault 3) |
| 34 | LD/EventSet.cs, LD/VisualScripting/TriggerNode.cs | Equality through a hash that forgets fields; arguments put in order by position instead of name. | 4 | 5 | some, none for FixArguments | S | middling: event nodes | TACKLE NOW (package 1) |
| 35 | C/Textures.cs 243-300, U/ImageQuantizer.cs (u) | Dithering of 16-bit pages does not do what its name says; 1000 lines of quantizer have one caller. | 6 | 5 | good | S | small: looks change | owner decision (open point below) |
| 36 | C/LevelCompilerClassicTR.cs, LevelCompilerTombEngine.cs, C/TombEngine/Wad.cs, ER/LevelRenderer.cs, TextureAtlas.cs, ObjectRenderer.cs, R/SectorColoringInfo.cs (all u) | Order of steps held by shared fields; long classes. | 6 | 6 | good or some | M | high to small | WITH the speed work |
| 37 | TE/FileWatching/FileSystemWatcherManager.cs (467), TE/TombLauncher.cs (420) | Own thread and locks; start of the game, patching and reading in one static class. | 6 | 5 | some (u) | M | small | LEAVE |
| 38 | Event set editor (946), trigger window (u), node editor (u), content browser (u), level settings window (u), flyby timeline (u), 2D map input | View models with several jobs, guard flags and repeated grids. | 5 | 5 | some | M each | small | WITH THE NEXT WORK THERE |
| 39 | LD/LevelSettings.cs, Level.cs, Instances/* (GhostBlock, Trigger, ImportedGeometry, ObjectInstance), SectorSurface.cs | Lists of fields kept in several places; four equal blocks when settings are applied. | 4 | 6 | good | M | middling | WITH THE NEXT WORK THERE |
| 40 | W/Wad2Loader.cs LoadMoveables 663-996, G/Importers/Metasequoia.cs | Long nested reading of a format; plain once the format is known. | 6 | 5 | good | M | high | LEAVE |
| 41 | U/ImageC, NgParameterInfo, W/WadSounds, WadSample, AnimationPose, WadSoundPlayer (u except WadSample) | Classes with several jobs and old habits. | 5 | 5 | some | M | middling | WITH THE NEXT WORK THERE |
| 42 | TWPF/Controls/TextureMapBase.cs, WadTreeView, TriggerParameterView, LocalizationService.WithKeysFor, AnimatedTexturesWindowViewModel (u except the search in WadTreeView) | Controls that hold rules, and calls that change more than their name tells. | 5 | 5 | some | S-M | small | WITH THE NEXT WORK THERE |
| 43 | Twins: item and imported geometry browser, bump map and footstep windows, command contributors, agent registration and Program start of the apps (u) | Two or three near copies each. | 3 | 5 | some | S-M | small | WITH THE NEXT WORK THERE |
| 44 | WT/Features/Main/WadToolShell.cs, MainWindow, SkeletonEditor, MeshEditor, AnimCommandEditor (u), animation list and files; ST/ViewModels/MainViewModel.cs and the nine places of one sound (u) | Classes with several jobs; a new sound field needs nine edits. | 4 | 5 | some | M | small | WITH THE NEXT WORK THERE |
| 45 | TE/Commands: LevelSetupServices, ObjectServices, TexturingServices (u); G/Exporters/Assimp.cs | Many operations in one class, or a new option in four places. | 3 | 5 | some | M | small | WITH THE NEXT WORK THERE |
| | **SLIGHT** | | | | | | | |
| 46 | C/Structs.cs, Tr1.cs to Tr5.cs, TombEngine/Structs.cs, graphics backends | Near copies that follow the format of each game; backends keep a few calls nobody uses. | 4 | 4 | good | S | - | LEAVE |
| 47 | TextureAnimations, TrngScrollingTextures, ParentTextureArea of the new packing | A lookup that also notes a use, done twice in Find. | 5 | 4 | good | S | - | LEAVE |
| 48 | NgXmlBuilder, LuaApiBuilder | Tools run by hand by maintainers, with steps that never run. | 6 | 4 | none | M | none for users | LEAVE |
| 49 | Dead code named in the reports (for example averaged heights in FloorData, dead sound dump in TrLevel, leftover Console.WriteLine at C/TombEngine/Rooms.cs:1050, unused index list) | Reading time only. | 2 | 1 | - | S | none | with package 1, in a commit of its own |
| 50 | Everything else in the second tables of the seven reports (u) | Small habits: guard flags, long parameter lists, English texts. | 2-4 | 2-4 | mixed | S | small | LEAVE |

## Packages, in the suggested order

Changes to code that writes game files or project files are a risk of their own. Where there are no tests, the test comes first and is counted in the size.

| # | Package | Goal | Entries | Needed first | Size | Must not change | Clashes, and when |
|---|---|---|---|---|---|---|---|
| 1 | Batch of small faults | Repair faults of a few lines each, one commit and one test each; no rebuilding | 18, 19, 34, 49; faults 2, 5, 7, 8, 10, 13 to 21 | Nothing for most. If time allows, a decision on "Import rooms" (fault 3) and on the Escape key (open point below), which could then join | M in total, S each | Files that are saved, except where a wrong value is repaired; the order of arguments in good node graphs | Faults 5, 7 and 8 touch the 3D view and the 2D map, so not while those files are open in the removal of Editor.cs. Else: now |
| 2 | Conversion of projects to TombEngine | Projects from TRNG get the same corrections as those from TR4; two wads never share a slot; then split into slots, rules per object and copying | 9; faults 1, 6 | Tests of a whole project conversion with two small wads made in code (TR4 and TRNG); there are none today | M, half of it tests | The result for TR4 projects with one wad (record it first) | None. Now |
| 3 | One way to build rooms | Break both BuildRoom methods into the same named steps (own faces, merged statics, imported geometry, vertex effects, sprites, statics). Two families stay two families; do not force one shared base | 2; faults 11, 12 | Tests are there (recorded output of classic and TombEngine levels, vertices, texture packing). Add a level with double-sided faces and merged statics that glow or move | L | Every byte of the recorded levels; repairs of faults in commits of their own | Speed work in the compilers: same files. Do it as the first step of that work, and before step R3 of the geometry plan, which exchanges the face list both methods read |
| 4 | Floor data | One search for the room behind a wall and ceiling, used by all places; drop the height that is not used | 7 | Tests are there; add ceiling portals beside walls if the recorded levels lack them | M | Every byte of the recorded levels | Speed work in the compilers; after or beside package 3 |
| 5 | Models in and out | Strongest four weights per vertex; export of rooms gives a clear message in place of a failure; then cut ImportFromFile and ImportFromExternalModel into steps | 10, 11; faults 4, 9 | A test with a vertex of five weights; one skinned sample from Blender; tests that record the export of a room | M | Models that import well today; names and material order in the exported file | The room exporter waits for step R3 of the geometry plan, only its fault is due now. The importer clashes with nothing |
| 6 | Texturing of faces | One GetFaces that takes the direction; later the corner rules from one place | 4 | Tests that record the four corners for each face shape, turn and mirror; today only clicks, picked parts and one turn command are covered | M (GetFaces alone S after the tests) | Where the picture lies on a face; the undo steps | docs/geometry-plan.md wants the corner rules replaced by its face list, and docs/open-work.md (279) wants the pure part in Core. So GetFaces and tests now, corner rules only with R3 |
| 7 | Mouse tools of the 3D view | One class for each tool with press, move and release; the two long methods only choose the tool. The object brush gets one object that lives for one stroke | 8, 14 | Tests for each tool: press, drag, release, undo. LevelViewportTests is a base; most tools are missing | L, a third of it tests | Undo steps, modifier keys, the order gizmo before tool | The removal of Editor.cs changes the same lines. Only after it is finished |
| 8 | One settings store for the apps | One class for WadTool and SoundTool; SoundTool also writes a failed change again when it closes | 20; fault 22 | Both have tests; keep them running unchanged | M | Place and form of the settings files, reading of older ones | None. Any time; good between larger pieces |

Order: 1, 2, 5 and 8 are free now. 3 and 4 open the speed work in the compilers. 7 follows the end of Editor.cs. 6 is split over now and R3.
Not proposed on purpose: the readers of old formats (1, 5, 6). They have no tests and no sample files that may be shared, almost nobody changes them, and a slip there damages old projects without a sign.
The import of old `.prj` files (entry 1, fault 23) waits on purpose: the maintainer looks for a better reference for the format after New Year 2027.
Until then nothing in it is changed.
If the owner can supply a few old projects and levels for local use, entry 5 (the twin conversion) is the first that would be worth it.

## Faults

"Confirmed" means followed in the code to the effect, not run. "Known" means it stands in docs/open-work.md or docs/review.

### Confirmed

| # | Where | What the user sees | How bad | Size |
|---|---|---|---|---|
| 1 | LD/IO/TombEngineConverter.cs:206, 225 (version passed on at 440) | Converting a TRNG project to TombEngine skips the collision corrections for ANIMATING12 to 16, FIREROPE and TURN_SWITCH, because the test asks for exactly TR4. Objects keep a wrong collision. | Bad: every TRNG project with these objects, no message | S + tests |
| 2 | LD/VisualScripting/TriggerNode.cs:85-105, called when a level is loaded | If a newer node catalog removed or renamed an argument that is not the last one, the values of the later arguments move to the wrong places. | Bad but seldom: no message, and the next save keeps it | S |
| 3 | TE/LevelResources/RoomGeometryFiles.cs:78-166 against G/RoomGeometryExporter.cs | "Import rooms" adds the model but never places the rooms that the editor itself exported. Known (open-work, line 87). | Bad: the command does not do its job | M; decide first whether the command stays |
| 4 | G/Importers/Assimp.cs:358, W/WadMesh.cs:659-690 | On a skinned model a vertex with more than four bones keeps the four with the highest numbers and not the strongest, so the skin bends wrongly. | Bad for skinned TombEngine models | S |
| 5 | TE Panel3DMouseMove.cs:262-283, ToolHandler.cs | The Flatten tool deletes the extra splits of all sectors it goes over, because it empties the sector it copies from. Known in part (tombeditor-views 13). | Middling: each use on sectors with splits; undo brings them back | S |
| 6 | LD/IO/TombEngineConverter.cs:409, 392, 486 | With two or more wads, extra objects of both can get the same ANIMATING slot; one hides the other. | Middling: projects with several wads | S + tests |
| 7 | TE/Features/Panel3D/Brush/Helper.cs:475, 634-640, 713-719, 966 | With "place in adjacent rooms" and a selection, the object brush places, erases or selects in the wrong part of the next room. | Middling; undo helps | S |
| 8 | TE/Features/Map2D/Panel2DMap.Input.cs, near 334 | Another mouse button released during a drag of rooms: the rooms stay moved without an undo step. | Middling, seldom | S |
| 9 | G/RoomGeometryExporter.cs:204-209, 271-276 | A texture area across the border of a 256 pixel page: the whole export of rooms fails with a raw message, or the face shows the wrong page. | Middling, seldom | S |
| 10 | TE/Undo.cs:274-278 | Undo of the colour of a room sprite does not bring the colour back. | Small, always | S |
| 11 | C/TombEngine/Rooms.cs, near 257-261, 281-285, 421-428 | The back of a double-sided room face gets normals of zero. The shader of the engine then takes the direction to the camera, so moving lights on the back change with the view and bump maps do not work there. | Middling: only backs that are seen, only with moving light or bump maps | M, touches level files |
| 12 | C/TombEngine/Structs.cs:202 | A merged static that glows gets no movement from the room; one with its own movement can lose it. Known (compilers 34). | Small | S |
| 13 | WT/AnimationEditor.cs:258 | The two reverse modes for changing several frames do not fade if the selection does not start at frame 0. | Small to middling; undo helps | S |
| 14 | WT AnimationSoundPreview.cs:145-168 | With exactly two footstep sounds the preview can hang WadTool. Known. | Bad when met, seldom | S |
| 15 | W/WadSample.cs:425-428 | A sound file that cannot be read becomes silence, noted only in the log; the build says nothing. | Middling, seldom | S |
| 16 | LD ItemInstance.Replace:59, ImportedGeometryInstance.Replace:104 | "Replace with properties" does nothing if the object type is the same. | Small | S |
| 17 | TE EventSetEditorWindowViewModel.cs:745, 765 | A new or copied event set can get the name of another one. Nodes and the engine look sets up by name, so the second is never found, and renaming one moves the references of both. | Middling | S |
| 18 | WT MeshEditorWindowViewModel.cs:254-338 | Each painted vertex builds the whole mesh again, although the paint tool asks for the colours only. Slow on large meshes; not measured. | Small | S |
| 19 | Clipboard.SetText in ten places of TE | An error if another program holds the clipboard. Known (tombeditor-views 11). | Small | S |
| 20 | U/ScriptingUtils.cs:248-254 | An error in a node catalog file drops the rest of the file without a message in the release build. | Middling for authors of nodes | S |
| 21 | "Reload imported geometry" on an instance without a model (MaterialObjectWpfContextMenu.cs:107). Known (tombeditor-views 10); StatisticsBarViewModel.cs:168-177: the warning for the largest object count can never show; ReplaceObject swap keeps an old text; the ReplaceAnimCommands status shows a wrong number | Error, or a wrong text | Small | S |
| 22 | ST/Settings/SoundToolSettingsStore.cs | A change of settings that could not be written is lost at closing, without a word. | Small | S, in package 8 |
| 23 | LD/IO/PrjLoader.cs:989-993, 1062-1064, 1209; texture ranges with gaps; LegacyWallGeometry.cs:197 (start and end of the floor exchanged) | Import of an old .prj: missing portals or a failed import in seldom cases, wrong animation data on ranges with gaps, wrong middle walls where the edge slopes. The wall line is the same in the old editor. | Middling, seldom | S each, but only with sample projects |
| 24 | W/TrLevels/TrLevelOperations.cs:576-578 | Objects of a level with a damaged state change cannot be loaded at all. | Seldom | S |
| 25 | C/Textures.cs:243-300 | Dithered 16-bit pages: green and blue errors exchanged, spread to the wrong place. Known in part (compilers 31). | Small tint | S, changes looks |
| 26 | LD/EventSet.cs:73-84 with TriggerNode.cs:71 | Two sets with the same name that differ only in order, "else" or lock count as equal; a pasted volume then takes the one that is there. | Small, seldom | S |
| 27 | LD ImportedGeometryComparer (near 426), Prj2Writer.cs:276 | Two entries of the same model that differ only in "mapped UV" become one after saving. Known in part (tomblib-data 38). | Small, seldom | S |
| 28 | G/Exporters/Assimp.cs:31-77 | Export to some formats overwrites and deletes files named _proxy.obj and _proxy.mtl in the user's folder. | Very seldom, but a loss | S |
| 29 | WT WadObjectOperations.cs:41, 104, 146 | The skin of a TombEngine object is left out when light or texture mapping is converted. Known (wadtool 23). | Small | S |

Latent, no way for a user found: U/VertexNormalAverageHelper.cs:30-31 (index1 tested twice), U/BinaryReaderEx.cs 36, 53, 70 (a cut file reads as zeros), WadStatic.Clone shares its lights, Prj2Writer.cs:920-922.

### Refuted

- C/TombEngine/TombEngine.cs:317 and TE/TombLauncher.cs:37, machine name hash differs in each run: the engine does check it, but each way to start the game builds the level first in the same run. It would become a fault with "play without building".
- NgXmlBuilder/Program.cs:431, wrong condition: true, but the result means the same.
- R/Preview/GizmoRenderer.cs:124-132, buffer never grows: the code after it makes the buffer larger and fills it again.
- FloorData.GetBalancedRealHeight: computes an average and does not use it. Dead work, no wrong result.

### Open

- C/TombEngine/Rooms.cs near 1106 against Wad.cs:212, two formulas for the binormal: compare with what the engine reads.
- Procedural.cs:332-338, pan on areas that are not rectangles: corners 2 and 3 look exchanged, also in the old version. A look at one such area settles it.
- WT AnimCommandsEditorWindowViewModel.cs:200-202, commands without a frame are copied for each frame against the comment: the owner says which is meant.
- Abort, Retry, Ignore boxes: Escape answers Ignore, the X answers Abort. The owner says which is wanted.
- C/FloorData.cs:721, end mark on a trigger without actions: a level with such a trigger settles it.
- WT WadToolShell.ConvertToTombEngine has no guard of its own against a damaged reference wad: a run with a broken file settles it.
- WT MainWindow.xaml.cs:113-114, notes of the source wad can be edited but nothing marks the wad as changed: try it.
- Options window of Tomb Editor (108-112) reads all rows again when a setting changes from outside: is there a way to do so while it is open?
- LD Room.CopyDependentLevelSettings 1849-1861 and Room.Resize:185. In the first, an animated set that uses two new textures may end the search before the sets of the second are copied: a test with two textures settles it.
- NgXmlBuilder 615-630 would write "Target" lists as "Timer" on the next run: compare a run with the shipped file.
- LuaApiBuilder/ApiXmlParser.cs:134-144: the step for the description is indeed never reached; whether today's API file has such a field was not looked up.

## Left out on purpose

- Sharing the header, struct and writer code of TR1 to TR5: it follows five file formats; one method for all would be harder to read.
- One base class for the classic and the TombEngine compiler: two formats, and each changes for its own reasons. Same names for the same steps are enough.
- Splitting Prj2Loader and Prj2Writer: decided by the owner; the order of chunks is the file format.
- Splitting LevelSettings, WadContentService, option tables and command tables only because they are long: flat lists.
- Own work on Room, Sector, RoomGeometry, the wall twins, neighbour tables and SectorTextures: docs/geometry-plan.md covers them. Not named there and worth a line in the plan: the twins RayTraceX and RayTraceZ, and the areas in Room.SmartBuildGeometry that only a debug check reads.
- Anything in Editor.cs and Editor.Forwarding.cs: being removed.
- Renaming "Legacy" classes, moving magic colour replacement (8 places) or angle wrapping into one helper: one line each, no fault came of it.
- Splitting LevelSettingsSnapshot and the undo bridge: the state is needed, explained and tested.
- More work on the new texture packing: the part that is left follows the order rules of the engine.
- Smaller graphics interface, three ICommand classes, own folder dialog, dialog buttons by hand in 40 windows: works, gains little; change when a window is touched.
- Rebuilding the ghost block, bump map, footstep and browser twins for their own sake: seldom changed.
- NgXmlBuilder and LuaApiBuilder: run by hand by maintainers.
- English texts in the code: a matter for the translation, not of structure.
