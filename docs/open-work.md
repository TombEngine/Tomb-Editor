# Open work

What is known to be unfinished, wrong or undecided in the suite, by application and area, so anyone can pick up an
entry. The faults and the entries about code were checked against the code when they were written down; the limits of
the agent commands and the Windows checks come from the work that found them. Check an entry again before starting.
Remove it when it is done, and add one instead of leaving a note elsewhere.

What comes next and everything that was put off is in [work-plan.md](work-plan.md), and only there. Also not repeated here:

- the plans for large pieces: [god-files.md](god-files.md) (its section 4),
  [wadtool-architecture.md](wadtool-architecture.md) (its row "later" and its questions), [geometry-plan.md](geometry-plan.md) (`Room`, `Sector`,
  `RoomGeometry` and the features on top of them), [speed-and-memory.md](speed-and-memory.md);
- code that is hard to read, worst first, with the faults found in it: [code-cleanup.md](code-cleanup.md); moves of files and folders:
  [cleanup-lanes.md](cleanup-lanes.md);
- ideas for new features: [feature-proposals.md](feature-proposals.md);
- the findings of the review of the whole suite in December 2026, sorted and with their state: [review](review/README.md);
- the open findings 10 to 13, 16, 19 and 20 of the review of the agent interface, and its small ones: [agent-bridge-review.md](agent-bridge-review.md);
- known faults of the texture packers: [texture-packing.md](texture-packing.md);
- where the compiled levels disagree with the engines: [engine-corrections.md](engine-corrections.md), [pathfinding.md](pathfinding.md),
  [portals.md](portals.md); and where the two level compilers disagree with each other: section 8.1 of
  [tomblib-architecture.md](tomblib-architecture.md);
- what testers should know: [change-list.md](change-list.md); the changes to the windows that the design team still looks at:
  [interface-suggestions.md](interface-suggestions.md).

## Faults

Wrong behavior that was found and not fixed. Paths are relative to the repository root.

### Tomb Editor

- **A maximized undocked panel at 125 percent** has a 1 pixel line of the panel background beside its bar (run 6, 2.4,
  cosmetic).
- **Invisible faces are drawn under the highlight of the grid paint tool** in the texture views: `RoomGeometry.hlsl` adds the light
  of the highlight to a face that it had made invisible, so the face shows a light tint and hides the objects behind it. The highlight
  must leave out faces with `InvisibleOut`. Not fixed yet, because the shaders for DirectX can be compiled on Windows only.
- **A water portal is drawn without a surface** after `build.connect-rooms`, until the portal gets the opacity
  `traversableFaces` and its faces a texture. The answer of the command could say so, or the command could take the opacity
  ([agent-bridge-report.md](agent-bridge-report.md), 6).
- **Another level file in the level settings** (typed or chosen there, not with Save as) leaves the other paths as they are, so files
  that are stored relative to the level are missing at the next open, and an existing file at a typed path is replaced without a
  question. `LevelFileMove` could run when the settings are applied. The owner decides.
- **Autosaves of a damaged level.** After it is opened and edited, its autosaves push out the older whole backups after ten rounds. The
  message about the damage does not say so (`AutoSaveBackups.DeleteOldest`).
- **WadTool: a damaged reference project is reported at every start.** "Unload reference project" is greyed out then, because it needs a
  loaded one. Loading another project ends it (`WadToolCommandContributor.cs`).
- **An agent does not see changes in an open animated textures window.** The level is marked unsaved when the main window is used again
  or the tool window closes, so `level.open` and `level.new` replace the level without the refusal while the user still works in the
  window, and a backup waits as long (`TombEditorAnimatedTexturesContext.RecordChanges`).
- **A `.prj` handed to a running Tomb Editor.** The window comes to the front and the file is dropped without a message. Old.
- **A running Tomb Editor or SoundTool with administrator rights.** A normal start beside it probably fails without a message, and a
  file that it hands over is blocked by Windows. Old; not tried yet (`Program.cs`, `SingleInstanceManagement`).
- **"Import rooms" never places the rooms that the editor exported.** The export names a mesh `TeRoom_<slot>_<x>_<y>_<z>`
  (`RoomGeometryExporter`), and the import takes only a number after `TeRoom_` (`RoomGeometryFiles`), so the geometry lands in
  the level settings and in no room. Old, the same in `develop`.
- **After Save as into a copy of the level folder** the watcher of changed files stays on the files of the old folder until the settings
  or a resource list change (`LevelFileWatcher`).
- **`geometry.raise` on a diagonal wall without `halves`** moves the half inside the wall and answers success, although
  nothing visible changes (the same report, 7).
- **Paste can lose an object.** `Prj2Writer.SaveToPrj2OnlyObjects` gives each object an id of its room and 22 bits of
  its hash code; when two objects of a room agree, `Prj2Loader.LoadFromPrj2OnlyObjects` keeps the first only. A counter
  instead of the hash code would do, but the loader also finds trigger targets in the level by that id.
- **`Room.IsIllegalSlope`** (TombLib.Data) compares a slope with the stored corners of the next sector, so beside a
  detached diagonal half it reads the wrong heights. Only the tint of illegal slopes in the 3D view reads it.
- **A diagonal step whose halves do not cross can open more of a floor or ceiling portal than it meets.** `Room.MatchPortalSurfaces`
  takes the nearer half at each corner for itself, so corners of both halves together count as a triangle or as the whole sector. A main
  half that has only its own corner in the plane of the portal, over a flat step half in it, opens both triangles; with heights of 0 and 1
  click there are 64 such shapes (8 for each split, on the floor and the ceiling). The drawn faces and the collision of the raised half are
  gone then. Existing levels are built that way, so a fix changes them. Steps whose halves cross are matched half by half
  (`CrossingStepPortalTests`).
- **A node of an event set beyond 256 units is not placed.** The setter of `TriggerNode.ScreenPosition` ignores a value
  outside 0 to 256, while the option for the size of the node grid goes to 1024.
- **Settings changed by another program while Tomb Editor writes them**: the change is taken over, but the views that
  wait for the notice of a changed configuration do not follow it.
- **The lighting ray test ignores diagonal steps** (`RoomGeometry`), so a step casts no shadow. It also takes the whole sector of a
  diagonal wall as solid, so a light in the open half does not reach other sectors unless the geometry does not block it. Old behavior; a
  fix changes the lighting of existing levels.
- **A merge of rooms can cut a trigger or a floor portal that lies over a border wall.** `RoomMerge.IsSectorOfRoom` compares the position of
  the wall in its room with the areas of the other rooms in the level. So it depends on the position of the rooms whether the part over
  the wall stays.
- **The crop asks about portals and triggers although none goes**, for every room with a portal in a wall whose wall stays
  (`RoomResize.RemovesPortalsOrTriggers`; the command `rooms.crop` then wants `removeOutside`).
- **The agent command that rotates a group depends on the keyboard of the user.** `ObjectServices.Rotate` reads whether Alt is held, which turns
  the objects around the middle of the group; that is meant for the key commands alone.
- **The rotate tool records the undo of the selected room**, not of the room whose sectors turn (`SectorGestures.Turn`). The click of the 3D
  view turns sectors of the selected room only, so nobody sees it until another caller names another room. The turn and the mirror of the
  texture of a face do the same (`FaceTextureClicks.Replace`).
- **Scaling and resizing an object announce the selected object** instead of the one that changed (`ObjectTransforms.ScaleTo` and `ResizeTo`).
  It is the same object for the gizmo and the keys.
- **The color window of a light edits the selected light**, whichever light was asked for (`ObjectWindows.Edit`). By the code, Alt and a
  double click on a light in the 3D view while another one is selected shows it. Not tried in the program.
- **"Copy" of the menu over an object copies the selected object**, not the one under the mouse, when another object is selected
  (`ClipboardInteractiveCommands.TryCopyObject`, `ObjectClipboardData`). To see it: select a camera, right-click a light, choose Copy and
  paste.
- **"Add wad" finds the sound catalog beside a wad only while the level has no file** (`LevelWadFiles.Add`). The files of a saved level get
  paths such as `$(LevelDirectory)\a.wad2`, and the catalog is looked for at that text and not at the full path. The level settings window
  does the same (`ReferencedWadLoader.Load`). To see it: save the level, add a wad that has an .xml or .sfx beside it, and look at the
  sound catalogs in the level settings.
- **A wad that is skipped leaves its sound catalog** (`LevelWadFiles.Add`). To see it: add a damaged wad with a catalog beside it together
  with a good wad to a level without a file, and answer "Ignore".
- **A model that a saved level has already is loaded a second time when its file is dropped again** (`ImportedGeometryFiles.Place`), because
  the path of the model, which starts with `$(LevelDirectory)`, is made relative once more and matches nothing. To see it: save the level,
  drop the same .obj into the 3D view twice, and look at the imported geometries in the level settings.
- **"Remove all wads" of a level without wads asks about "ALL 0 wad files"**, and Yes marks the level as changed without an undo step
  (`LevelWadFiles.RemoveAll`).
- **A new file for a resource in the level settings window marks the level as changed at once**, also when the window is canceled after it
  (`ResourceReplacement.Replace` tells the document of the level about a copy of the settings).
- **A flip effect that plays a sound but names none stops the detection of the sounds with an exception** (`UsedSounds.AddOfTriggers`),
  and so Build level of a level without selected sounds. To see it: a trigger with the flip effect 168 of a TRNG level and an empty timer.
  Not tried in the program.
- **A recent level whose file is gone stays in the list, and the message "Project file not found!" never comes.** The progress window
  catches the error and shows it itself, so the code after it that removes the entry is never reached (`LevelFileDialogs.Open`). To see
  it: delete a level that is in the recent files and open it from the list.
- **The progress window says "Wad successfully loaded" for a wad that is missing**, and the same for the other files of a level
  (`Prj2Loader`): the line is written when the reference is read, before the file is. The level opens and nothing in the window tells
  that a file is missing.
- **"Build level and play" turns the fast mode of the level settings off**, also when an agent had turned it on (`levelSettings.edit`), and
  also when the build is refused (`LevelBuildDialogs.BuildAndPlay`). `level.play` puts the old value back. The mode is not saved with the
  level.
- **Splitting a room names its flip room with an unbalanced ")"**: "Room 5 Split from Hall)", while the base room is called
  "Room 5 (split from Hall)" (`RoomSplitting.Split`).
- **A new wall portal removes the extra splits of the selected wall, and their textures, without a word** (`RoomPortals.ClearSplits`,
  `RoomBlueprintBuilder.Open`), the part of the wall that stays visible below or above the opening included. The other side of the portal
  keeps its splits, and so does a wall that the portal digger or "New room" opens (`AdjoiningRooms.Make`). The older editor does the same,
  to show the splits of the room behind. Undo brings them back. Better: keep the splits that divide the part that stays, on both sides.
  No date (2026-12-26): few people make a portal between two finished rooms by hand, and it changes what they know.
- **The first press that adds a split to a wall with a portal starts at the wrong height when the two rooms do not lie at the same height**
  (`Room.IsFloorSplitInVoid` and `IsCeilingSplitInVoid` take the height of the room behind the portal away, but the split belongs to
  this room). The split then lies below the floor or above the ceiling and is not seen until it is moved far enough.
- **A merge of rooms counts walls as overlap**, so it asks about rooms that share only inner walls, and a wall inside the first room wins
  over a floor of the next one (`RoomMerge.AddSectors`).
- **Undo of a new room while a trigger elsewhere still points at it.** The undo takes the room away and the trigger keeps the room that is
  gone. It takes an edit without an undo step to get there, such as the trigger window (`ObjectWindows.Edit`): make a room, let an
  old trigger point at it in that window, press Ctrl+Z. `RoomStructureSnapshot.CanRestore` could refuse, as the undo of a new room did
  before it had a redo.
- **The content browser shows nothing selected after a wad was loaded**, although an item is chosen: it hears which item the item browser
  chose while its own list is still the one of the wads before (`ContentBrowserViewModel`). To see it: load the first wad of a level while
  the content browser is open.
- **Imported geometry that can no longer be picked stays selected**, and a selected model is deselected when picking is allowed again
  (`MainWindow.ApplyConfigurationToPanel3D`): the condition with `DisablePickingForImportedGeometry` is the wrong way round. Read in the
  code; not tried in the program.
- **A texture map that was taken off the window and shown again** (a panel that floats, another layout) no longer follows the settings and
  a new default texture until something else draws it (`WpfTextureMapView` unsubscribes in `Unloaded` and never subscribes again).
- **`level.compile-log` answers with the log of the level before** after another level was opened, and the number of the compile goes on
  (`CompileHistory` keeps both for the program and not for the level).
- **Closing after the command palette**: `SC_CLOSE` did not reach the window. A hook in `MainWindow.Shell.cs` answers
  it; why the message is lost is not known.

### Level compilers

- **A sprite that is too large still counts in its sequence** (`TexturePacking/SpriteSequences.cs`, both compilers). It
  gets no texture, but the offset of every later sequence includes it, so they point past their own sprites. Left
  because what the engines expect of the count was not proven.
- **Faults of the texture packers** that change level files when they are fixed: the same texture file twice in a level, and two smaller ones
  ([texture-packing.md](texture-packing.md), "Known faults").
- **The effect strength of a dry room above water mixes with that of the water** (`RoomLighting.WaterSchemeOf`, water * 4 + room). It is
  right for the strengths 1 to 4 of both. With the room at strength 0 the row belongs to the next weaker water, and water of strength 1 then
  gets row 4, which has no waves. What strength 0 should mean there was never said, so it stays.
- **Two textures with the same hash code count as one** (`TexturePacking/TexInfoLookupRules.cs` and its two rules). It takes
  two paths with an equal hash code, which is very unlikely; the same file twice is the case that happens.
- **Two batch builds of Tomb Engine levels at the same time in one game folder** disturb each other: one of them ended with "Could not find file
  ...\NodeCatalogs\Creatures.lua", because each build replaces the script files of the folder. Seen once.
- **Two batch builds at the same time** can fail with "A generic error occurred in GDI+": both write the same
  `OutputDebug\*.png` files in the current folder ([agent-bridge-report.md](agent-bridge-report.md), 8; seen once, Debug).
- **"Compiled TexInfo 905 is broken"** and the same for 906 are logged at every compile of a debug build, probably for textures
  of `TombEngine.wad2` (the same report, 8).
- **Warnings about the collision of a sector come twice in TR1X and TR2X** (the `Ceilings` golden shows it).
- **A flyby in sequence 8 or 9 of TR4** plays right only as the first sequence after the level was loaded (read in the original tomb4.exe,
  [tr4-tr5-trng-ten.md](engine-checks/tr4-tr5-trng-ten.md), section 4, entry 4). The first start was seen in the game; a sequence 8 after another one was
  not tried. The highest sequence stays 7, and the build warns.

### WadTool

- **The rotation and position fields of the animation editor share one undo step** until another frame, selection, bone or
  animation is picked. A change of the transform mode is applied to the whole edit again, so a step per field needs a rule
  for what the mode covers then (`AnimationEditor.UpdateTransform`).
- **An embedded texture is saved as an external one.** `MeshEditorTextureList.AddTextureFiles` with `isExternal` false
  keeps `image.FileName`, and `Wad2Writer` writes a relative path from it. `ReplaceTexture` clears the name; adding
  should too.
- **`Wad2Writer._filename` is static**: `SaveToStream` writes texture paths against the file that was saved last.
- **The import of a 3D file leaves out faces with more than four corners and says nothing**, `mesh.import` as well as the window
  (`AssimpImporter.ReadFaces`). Such a face could be cut into triangles, or at least be counted in the answer.
- **The mesh export reads the live mesh on a worker** (`WadMeshFiles.ExportInBackground`). An edit during a long export
  can give a broken file; export a copy.

### TombIDE

- **Undo after "Save As" or a rename in the text editor** can write the file from before, or refuse and lose the step. It
  takes a rare order: the file was open in two tab groups, its first tab was closed, one undo and redo, then "Save As" and
  an undo. The step comes from the CodeKit packages (`DocumentTextUndoEntry` keeps the path it was made for) and is repaired
  there; it reaches TombIDE with the next packages. The string table does not have this fault.
- **Script Catalog**: after a change of the category by key a cell has the focus but no row is selected, so Ctrl+C
  copies nothing until an arrow key or a click selects one (run 6, 3.3).

### Found in a Windows run

The numbers are the points of the seventh Windows run, unless another run is named.

- **Thin fonts are hard to read in the 3D view** (13.2). The default font is bold and is not affected.
- **Main windows above 880 pixels lose height** when the pointer is on the 125 percent monitor at the start: Tomb Editor and WadTool (4.1, 5.1).
- **"Launch Game" starts while the engine is being replaced** (29.3).
- **`levels.removeScript` on TRNG** writes "EMPTY STRING SLOT 1" for "EMPTY STRING SLOT 01" (30.2).
- **The top rows of a maximized document window** do not drag it (2.2).
- Tests: `HorizontalEdgesOfHintedGlyphsLandOnPixelRows` expects one row too many for two sizes (33.1); some tests of the Scripting Studio and the
  workbench fail now and then under load (7.1, 7.2, 33.2).
- **An undocked panel on the 125 percent monitor** comes back at a wrong place when the pointer is on the other one (3.2).
- **The main preview of WadTool shows no shades** and no lights of a static (27.2).
- **A message box of TombIDE with only OK** does not close with Enter or Space (34.2).
- The shipped `API.xml` of Tomb Engine uses the undefined type `RotationAxis` (34.3), and the list of animations has class names as accessible
  names (34.4).
- **A new project for TR1X, TR2X or TR3X does not start its game** (run 9, 5.3). The shipped `gameflow.json5` names a first level that does not exist
  (`level1.phd`, `level1.tr2`), and a level made in TombIDE becomes the second one. The game plays when the first entry is taken out of
  `gameflow.json5` and `strings.json5`. Old.
- **The tool palette keeps its old size** when the scale of the screen changes while Tomb Editor runs, until the main window is
  minimized and restored (run 13, 13). Seen once.
- **The check mark of "Toggle fly mode" is never seen**: the menu cannot be opened during fly mode, and opening it in another way ends the mode
  (run 13, 18). The mark can go when the menu is worked on.
- **Tomb Engine refuses a level in which no face is visible** ("Level has no textured room geometry"), and Tomb Editor compiles it without a
  message (run 13, 19).
- **34 window tests fail while the screen stands at 125 percent** (run 13, 21), nearly all in `DarkUI.WPF.Tests`. `Tests/Shared/UnscaledWpfTestProcess.cs`
  should keep the scale away from them, but the process becomes aware of it after about a second. They pass with `__COMPAT_LAYER=DPIUNAWARE`.
- **A Collada animation that starts at frame 1**, as Blender writes it, gets an empty first frame and one frame with doubled angles (run 13, 20).
  Old, the same in 2.0.2.

### Kept on purpose for now

- `SetArbitaryRotationsYX` turns a stored X rotation of -90 degrees into -90 plus 180 degrees on Y at every load
  (lights, flyby cameras, imported geometry): section 5.3 of [tomblib-architecture.md](tomblib-architecture.md).
- **The color that rooms share at a portal depends on their order** (`PortalShadeMatcher.BlendColors`, both compilers). Each room halves the color
  so far and adds half of the color of the room behind the portal. Two rooms so get 3/4 of the color of the room with the lower number and 1/4 of
  the other one, not a mean. In a row of three rooms by number, the middle one has 9/16, the last one 4/16 and the first one 3/16. A true mean
  would change how the portals of existing levels look when they are compiled again, so it stays. `PortalShadeMatcherTests` holds the numbers. When
  the 3D view shows the fade at portals, it should show the same colors.
- **TR4 fog bulbs stay in their place among the other lights** (`ConvertLights` of the classic compiler). tomb4 leaves the fog bulbs out of its list for
  moving objects, but reads the intensity of the next light by its place in the shorter list (`ProcessRoomData`, `specific/drawroom.cpp`, lines
  408-479). After one fog bulb in a room, each other light so has the intensity of the entry before it: the first one that of the fog bulb, which is
  always 1. Two checks of the type (the strength of a shadow, and the limit of the angle of a spotlight) read that entry too. The color, place, range and
  type are the light's own. Only Lara and other moving objects show it. Writing the fog bulbs last would avoid it, but it would change the light in
  existing levels.

## Questions for the owner

### Behavior to confirm or decide

- **Arrows on split sectors.** The placed, unstretched arrows ([selection-mask.md](selection-mask.md), 5.3b) wait for a
  look at the contact sheet (`SplitArrowRenderingTests` with `TOMBEDITOR_RENDER_DIR`). After that the triangle fit and
  `LevelRenderer.SplitArrowFit` go. On a diagonal wall the open half under a corner arrow shows a plain fill.
- **Selection gestures** built from the recommendations: Ctrl+Shift at the press always selects, for the Drag and shape
  tools too (not for the Portal Digger and the Group tool inside the selection); the split flip and the rotation need
  exactly Alt or exactly Shift; Ctrl+Shift click on a face with the Brush, Pencil or Fill paints like a plain click (it
  used to rotate the texture); the 2D grid fills shapes only and outlines rectangles; the keys refuse a selection of
  more than 256 rectangles; the smooth edit of a shape ignores the arrow.
- **Smart raise** ([diagonal-halves.md](diagonal-halves.md), section 12). Should a main half that cannot move alone take
  the whole sector with it, as the step half does? Should the hidden half of a diagonal wall rise with its floor?
- **Seam cracks**: the toggle shares the icon `Misc/wireframe`, and its tint was chosen without seeing it on a real
  level.
- **Taskbar**: after a compile in the background the button flashes until the window is brought forward; it used to
  flash once.
- **Old event sets with nodes outside the grid** (#882): is a command that resets their positions wanted?
- **A default key for `game.openLog`** in TombIDE. It has none.
- **Portal shading and stray vertices** (the idea of PR #1210 upstream, which is labelled for closing): a vertex that meets one of the
  other room by chance, inside the box around a portal, takes its light. The PR matches only the vertices on the portal edge, which
  gives seams at portals between rooms of other light. A fix has to allow for the one unit by which some portals are off the shared
  plane, and keep the vertices inside the opening ([tomblib-architecture.md](tomblib-architecture.md), section 8, step 4).
- **Editors of WadTool**: the questions of [wadtool-architecture.md](wadtool-architecture.md), 4.7.
- **The image filters of the file dialogs** (`ImageC.FileExtensions`): PCX and DDS can be read but are not offered; WMF
  and EMF are offered but need GDI+, so they are read on Windows only. (GIF is settled: it can be opened and is no
  longer written, 2026-12-22.)

### Structure

- The namespace of `TombLib/UserData` is `TombLib.Utils`; `TombLib.UserData` would fit (about 35 files).
- Application support out of `TombLib`: `Configuration`, `RecentFileList`, `SingleInstanceManagement`, `ShellLauncher`,
  `UserData`, `PopupEnums`. With `ShellLauncher` in `TombLib.Workbench`, `TombLib.Workbench.Wpf` needs `TombLib` less.
- `TombLib.Compilers` still has the namespace `TombLib.LevelData.Compilers` and its folders `LevelData/Compilers`.

## Tomb Editor

### Diagonal halves and selection

- `geometry.raise` follows the user's option for connected halves: no argument overrides it. The answer
  names other sectors that moved (`alsoMoved`), but not which halves. Sectors connected through portals are not planned.
- No command sets the four corners or the step half of a sector to given heights; an agent reaches them by raising. (`objects.edit` does
  it for a ghost block.)
- A release of TombEngine that compares the two planes of a step along the whole diagonal, not only in the middle of the sector, sets
  `MissesStepsThatCrossInTheMiddle` to false (`Engines/Specs/TombEngine.cs`), and the warnings about halves that cross in the middle stop.
- The two planes of a fold, which meet along the diagonal, can differ in the middle of the sector by a rounding error of the level compiler
  (`RoomSectorShape.GetSplitPlane`), and TombEngine then takes the fold for a diagonal step. Heights that the compiler works out without a
  division by the normal would be equal there.
- `rooms.build` flattens a detached half of a wall that it writes again.
- Dragging a single corner is not built ([diagonal-halves.md](diagonal-halves.md), section 8, item 6). Diagonal arrows
  have no pictures of their own.
- **Ramps, stairs and noise skip a sector with a diagonal step** (`SectorRegionCorners`): it keeps its heights. How they should treat one is designed
  in [diagonal-halves.md](diagonal-halves.md), section 13, and was to follow the halves, which are built.
- Of the selection mask ([selection-mask.md](selection-mask.md)) these are left: copy and paste of a selection that is no rectangle, one trigger for each
  rectangle of it, and a lasso or circle to select with. Of the halves, lists of wall splits that are made only when a sector has some.
- Wall faces take the arrow picture of the floor's split, on a ceiling too (`LevelRenderer.ArrowIndex`). The CPU path of `SectorTextures` (`SelectionArea`) has no use
  since the Vulkan renderer.

### Code

- **An undo step of geometry holds the whole room** (`GeometryUndoInstance`) and puts all of it back. With one user that is right,
  since steps are undone in order. Undoing the step of one author while later steps of another stay would take back their work
  in that room too. Record only the sectors that changed; it also saves memory. Needed before undo by author is used, and a
  change of its own, not part of a move.
- `CommandHandler` still opens seven windows of feature slices for the command families; they belong behind a prompt of
  the slice. The keyboard layout dialog reads the service locator.
- The pure part of `FaceTexturing` (fitting UVs) belongs in `TombEditor.Core`.
- The settings behind the 3D view toggles are listed twice: `ViewInteractiveCommands` and `ToolbarButtonRegistry`.
- `room.Rebuild(ShouldRelight, ...)` is still written in many places; `TombEditor/Rooms/RoomRebuild` does it.
- `Commands/` holds the files of the Geometry, Sectors and Rooms groups directly; the other groups have a folder.
  `LevelAutoSave.cs` lies at the root of the project.
- Nothing checks in Debug that the state services are called on the UI thread.
- `PaletteViewModel` keeps the colors of the last texture palette and nobody reads them; `PaletteGridFeed` has the copy that is used.
- `RoomGeometry.Build(useLegacyCode: true)` throws for a sector without an extra floor split. Only the PRJ import calls
  it, whose sectors always have one.
- **Follow-ups of the command palette:** the one-time changes of key bindings exist twice (`TombEditor/Commands/KeyBindingMigrations.cs` and
  `TombIDE/TombIDE/Hosting/KeyBindingMigrations.cs`; the shared part belongs in `TombLib.Workbench/Keys/SharedKeyBindingOverrideStore.cs`), and their
  tests leave a `.migrations` file in the temporary folder. The command center box has a fixed margin, puts its tooltip together in code, has no compact form in a narrow window
  and does not follow a change of the language (`CommandPaletteBar.cs`). Tomb Editor registers the whole theme bridge of the Toolkit at the start, with the themes of the
  code editor and the docking; what that costs was never measured. `Tools/ViewRender/README.md` lists `CommandCenterBox` among the views of the Scripting Studio.
- The options window is its own schema and not the shared options of the workbench.

## Agent commands

The rules for the commands are in [agents.md](agents.md). What each command cannot do is in its description, which [the
references](agents) list; the entries below are wider than one command.

### All tools

- **WadTool and SoundTool have no session summary** and offer no undo to an agent. Their undo groups carry no author,
  which the summary and an undo of own steps need; the rest waits for entry notifications of the undo library (below).
- SoundTool has no `AgentRunGuard`, so its undo steps are not marked as an agent's and a run is not refused while the
  user is busy.
- An MCP client that ignores `tools/list_changed` keeps the relay's own two tools until it reconnects. A tool that runs
  elevated is not in the list of instances. No window shows the name that an agent sees.

### Tomb Editor

- `level.open`, `level.import` and `level.compile` hold the UI thread until they end, since the loaders and the compiler
  read the live level; `level.open` and `level.import` cannot be cancelled.
- `level.compile` answers warnings as text without room and sector, takes no output path, and `level.compile-log` does
  not know the compiles of the menu. What the compiler checks on its own is not in `level.check` (`LevelChecks`).
- `sounds.list` answers the number of samples of a sound but not their names (small).
- Event set nodes are replaced as whole chains (large; probably not worth it). A smaller step: `eventSets.add` could make a chain
  of one node with its values, such as the one that plays a track. Then music needs no Lua, and the user can change it in the
  event set window.
- `lights.list`, `portals.list`, `triggers.list` and `volumes.list` answer two kinds of `fingerprint`: each entry has the one of
  the object list of its room, which the objects commands take, and the answer has one of its own values
  (`LevelInfoServices`), which they refuse with "the room changed; list again". Another name for the second, or a refusal that
  tells the two apart, would help.
- `lights.check`, `textures.check` and `textures.tiles` use thresholds that were chosen by judgment
  (`LightingThresholds`) and never tuned on a real level.
- The spatial queries, `level.playability` and `pathfinding.*` do not model everything: monkey swings, ropes, poles,
  pushables, bridges, timed triggers, volumes and event sets, the step and drop of single enemies.
- Textures are given as rectangles, so a triangle of a tile cannot be chosen. One texture cannot be reloaded alone, and
  imported geometry not at all. An import setting of a geometry cannot be changed after the import.
- `objects.add` cannot choose the sequence of a room sprite (`objects.edit` can). `rooms.list` has no fingerprint.
- `view.look` draws no light meshes, bounding boxes or slope tints, and shows no flyby camera.
- `view.current` names a face or an object, not a place in its texture: how a face with a bad seam meets its neighbors is
  still asked from `textures.check` or `seams.list`. Its list of faces takes no account of the objects in front of them.
  From run 13 (15): neither it nor `sectors.get` says that a texture is turned or mirrored, and `textures.check` looks at the edges only, so a
  tile that is turned alone is not found; with an object under the pointer, `face` is the wall behind it; the mark of the pointer can cover a small
  tile; the refusal does not say whether the 2D map is open or the window is minimized.
- The answer after a preview that kept nothing says `levelChanged: true`, and `edit.session-summary` lists the steps of another connection as
  those of the one that asks (run 13, 15).
- **A picture is brighter than the game.** The default shading `textured` draws without light. `lit` uses the light of the rooms as the
  engine shows it. Shadows, ambient occlusion, fog, reflections and the post-processing of the game are missing in both; they need a
  picture from the game (see [feature-proposals.md](feature-proposals.md)).
- `rooms.resize` past a wall portal leaves the portal inside the room, as the window does; `level.check` finds it.
- `level.check` reads a level with every flip map off. `level.playability` and the queries of `space.*` can turn some on.
- **Checks that were left out** of `level.check`, since they would find what is ordinary. No level of a real game was there to try them on:
  - Holes in models, as edges that only one face uses: in `TombEngine.wad2` 514 of 693 meshes have some, in 57 of the 132 moveables, since the
    meshes of a body are open at its joints. Grass, signs and curtains have them too. The check would need the volume that `WalkThroughStatics`
    measures.
  - Objects that reach through a wall into another room, or into each other (large). Furniture against a wall and trees through a ceiling are
    ordinary, so a limit is hard to find.
  - Openings with nothing behind them: an invisible face in a room without the horizon. Rooms whose walls are imported geometry have
    invisible faces everywhere.
- **A wrong value of an enum does not name the allowed ones.** The answer is made in `CommandJson.DescribeBindingFailure` of
  `Nickelony.Toolkit.Commands`, which this repository only has as a package: it could look up the enum at the path of the error and list its
  names. A converter in the editor would lose the list of the names in the schema of the command.
- **Import of old levels**: the trigger of a flyby keeps the number of its sequence, which the import takes for the id of an object, so it can
  end up at another object or at none, and only some of these are reported. The names that a conversion to Tomb Engine gives to objects can be those of
  another slot. A texture animation with speed 0 moves after it. An import answers that all is well while its wad, texture or sound catalog is missing,
  and no command changes the path of a level texture. The conversion of a level has no command, only a menu entry.
- `level.playability` finds the doors of a script by their names in quotes in the script of the level. Names that a script puts together, and the
  modules that it requires, are not read.
- Answer fields without a description: about 60 in the [reference](agents/tombeditor-commands.md) of Tomb Editor and about 140
  in that of the [Scripting Studio](agents/tombide-commands.md), most of them of the `editor.*` commands of CodeKit.
- From [agent-bridge-report-2.md](agent-bridge-report-2.md): no command takes a project off the list of TombIDE when its folder is gone (4); `level.play` does not name
  `game.readLog`, and `wads.add` and `wad.save` do not name `resources.reload` (5); `alignment` does not say that a ceiling shows a texture mirrored (8); `edit.undo-own` does
  not say that the level stays unsaved after it (11).
- Approvals are message boxes. A slim bar with Allow and Deny in the window of the tool was an idea for later.
- From [agent-bridge-report.md](agent-bridge-report.md), 7 and 8: `sectors.set-diagonal` takes no corner, `rooms.delete` takes
  `rooms` where others take `room`, the relay lost its selected window after a `levels.build` of TombIDE (seen once), and the seam
  findings of `level.check` have no order by the size of the gap.
- The Gameplay page of the level settings shows the findings of `MovementProfile` in English and saves a profile that
  has some.
- `edit.history` lists what happened to a level since it was opened, with its saves, for agents only. Left: the same for WadTool
  and SoundTool, and a window or a panel that shows the user the list. The names of changes without an undo step are English.
  Several agents count as one author until the undo history knows them apart.

### Tomb Editor, wishes of an agent that built a whole level

The most useful first. Nothing of it is begun.

- **Keep the texture when a wall is divided.** The piece that keeps its name shows the whole tile on a smaller face, and the new pieces have none, in
  the editor as well as for an agent. Cut the tile with the wall, so that the wall looks as before. Today the answers only list the faces. When a
  division falls on the last one that is used, the same piece of wall also gets another name and loses its texture.
- **`seams.fix`** for a room or an area: carry out what `seams.list` proposes, with the textures kept (above). An opening needs the same divisions on
  both sides, so it has to work across portals. The same could be a button at the seam cracks of the 3D view. Whether seams can be closed at the compile
  instead is told in [seam-repair.md](seam-repair.md).
- **Divisions that nothing needs**, as information in `level.check`: no corner of a neighbor at that height, and the same texture runs through on
  both sides. With it a command that takes one division away; today only `geometry.reset` does, and it sets back the whole sector.
- **`volumes.add` with an area and a name.** It takes one sector and puts the volume on its middle, and `size` is only its size. So
  each volume beside a doorway takes four calls: add, `objects.rename`, `objects.list`, `objects.move`. Two corners in parts of
  a sector, a lower and an upper height, and the Lua name would make it one (`AddVolumeArguments`).
- **The openings with the textures around them**: `portals.list` with the faces that touch each opening on both sides and their
  areas, to find the doorways where one kind of wall stops dead at another. `textures.check` does not look for that.
- **The faces that a portal shows after `opacity`**: `objects.edit` could name them with their heights, as the shape commands name
  `untexturedFaces`. A face in a wall opening can keep a tile from before the portal, stretched over the new height, and no
  check calls it bare.
- **Move a strip of sectors by one**, with its portal, its heights and its textures, for example a doorway along its wall. Today that is a few hundred
  calls, because each height that `sectors.get` answers has to become a distance first (exact heights, below, are the other half of it).
- **Whether an obstacle can be skipped**: `level.playability` with one way taken out, such as a sector or a ledge that Lara is meant to need.
- **Pickups that float**: `level.check` or the 3D view could show the height that the game gives a pickup. TombEngine, TR4 and TRNG lift it by the lower
  edge of its bounds (`InitializePickup`).
- **Switches that lock Lara out**: a `LEVER_SWITCH` or a ceiling switch of TombEngine whose trigger has a timer opens a door once and stays pulled.
  `level.playability` could name it.
- **`textures.replace` with a list of pairs** in one undo step, all places read before one is written, animated sets included. With one area in a call, a
  call can hit a place that the one before has just filled.
- **Objects that hang in the air or sink into the floor**, as information in `level.check`: the lowest points of the model against the floor below.
- **Exact heights.** Set the corners and the divisions of sectors to given heights (see Diagonal halves and selection), and name the corner for
  `sectors.set-diagonal` instead of a turn (below). Bring open neighbors that differ by less than a given amount to one height, and find the steps
  under half a click between open neighbors.
- **Which rooms a person changed** since the last edit or save of the agent, for example a count of changes in `rooms.list`, so that an agent can ask before
  it builds such a room again.
- **A picture of an object from all sides**: four sides and one from below, with Lara beside it, and a picture of one frame of an animation.
- **Dark objects in the `lit` pictures** of `view.look`: static meshes look nearly black where the game lights them. The lights on objects are section 11 of
  [feature-proposals.md](feature-proposals.md). For merged ones they are built (`RenderScene.ShowRoomLightsOnObjects`), but the pictures of `view.look` do not use them yet.
- **`build.slope` through a corner**: take diagonal walls along and move their open halves with the slope.
- **Tiles that belong together corner by corner**, such as a set of 16 for broken walls: a command that lays them from a list of broken corners, or a
  check that takes the set and names the corners that do not agree.
- **Set a sector as `sectors.get` answers it**, with its corners, splits and textures, in one command. Then a sector can be read, changed and put back.
- **One check after a change of the shape**: cracks and bare faces (`level.check` does both), squeezed tiles, and objects that now hang in the air or lie in
  the ground, for one room.
- **An index by wish** in the building guide ("a slope around a corner", "a hidden crawl way", "a broken wall") with the commands for each.
- **The length of a flyby sequence**, in frames, in the answer of `flybys.list`. Today the right speed is found by playing.
- The order of that agent after the whole level: the texture kept when a wall is divided, exact heights, one check after a change of the shape,
  tiles that belong together, objects in the air, and a picture of an object from all sides.
- Suspected only: two pictures of `view.look` with light, taken right after `lights.add`, showed the rooms around much too dark; the next ones were right.
  It did not come back in two tries.
- **Findings marked as seen** in `textures.check`, and tiles marked as borders. In one level nearly all of about 550 findings were borders that end where
  they should, and the few real ones were lost among them.
- **Places that Lara cannot use**: an opening between two sectors that is lower than she is, although both sectors are high enough; a solid static in a passage
  one sector wide; a crawlspace without room to stand up at its end; an uneven floor before a keyhole or a pedestal; a pit without a way out that does not
  kill.
- **Compare the two versions of a flip room** in heights and textures. Static meshes that only one version has are listed already.
- **Animated sets after a changed picture**: when the file of a texture was changed, name the sets whose places look different now.
- **A tile shown two by two** in `textures.preview`, because a fault at its edge shows only beside a copy.
- **Walls of `rooms.build`**: the walls of a new room get their floor at 0 and their ceiling at 12 clicks whatever the blueprint says, so in a room with a
  floor below 0 or a higher ceiling each wall is drawn in two pieces, which nobody asked for. They could take the lowest floor and the highest
  ceiling of the blueprint, as the new sectors of a room that grows do.
- Suspected only: a scrolling animated set (`uvRotate`) of a wad on a static mesh showed other tiles of its sheet in the game. The compiled data is
  right: the atlas of the animation is exactly the frame, and faces that leave out 0.6 pixels at each edge still go from edge to edge of it, on a
  static mesh as in a room (`ScrollingWadTextureTests`). The engine draws both in the same way. The cause is not known; it needs the level or the wad.

### WadTool

- Not covered: the import of a skin mesh, moving vertices and posing with the gizmo. Fine editing is left to Blender on purpose.
- `textures.list` names the same picture once for each import that brought it (`WadObjectEdits.GetTextures` compares references), so
  `texture.replace` changes only the bone of one import. The wad file holds it once (`Wad2.MeshTexturesUnique`), and after it is
  opened again the list does too. The import could take the picture that is there, with `Wad2.MergeSimilarTextures`.
- No call imports a whole figure: `mesh.import` takes one file and one bone. A list of files with their bones would do.
- An image file cannot be the source of an animated frame, and bones that vertices are weighted to cannot change their number:
  the save drops the first, and the skeleton editor has no code for the second.
- The key frame tools of the animation editor do not move the animation commands, the state change ranges and the incoming
  links; the agent commands do. Whether the editor should is a question for the owner.
- Saving a wad2 keeps only the textures that a mesh uses, so an animated frame with another texture is lost with a warning in
  the log. "Consolidate textures" does not update the animated sets.
- `wad.validate` does not check the skin mesh or the slots of statics.
- An idea: what `view.current` is in Tomb Editor for the panels of WadTool, so that an agent knows which mesh, bone or face
  of a mesh the user looks at. The parts that carry over are `ViewCamera` (the camera from the matrix of a frame) and
  `PointerTrail` (where the mouse rested); the picking of the panels is their own.

### TombIDE

- The agent commands of the projects bridge cannot be undone.
- The Agents page is in the options of the Scripting Studio, so somebody without a project cannot turn `tombide-projects` on,
  although [connect-an-agent.md](connect-an-agent.md) says that it works without one. "TombIDE" and "TombIDE projects" are easy
  to mix up ([agent-bridge-report.md](agent-bridge-report.md), 4).
- A new Tomb Engine project has no `title.ten`, and the walkthrough does not say so (the same report, 5).
- Scripting: no folder commands, no compile check without writing the output; `files.rename` leaves
  the bookmarks at the old name.
- `ProjectAgentReference` passes a null shell to the contributors; a narrow interface of `ShellViewModel` would end
  that.
- No end-to-end test drives the projects bridge.
- **A changed order of the levels** leaves old saved games that do not fit any more, because they hold the number of their level (`savegame.cpp` of
  TombEngine), and TombIDE says nothing. A note at the build or at the move of a level would do.

## Compilers and TombLib

- **Not covered by goldens**: import of `.prj`, `.wad` and `.tr4` files (no samples that may be shared), TR5 with
  sounds, animated textures that move their UVs in the compiled level, interlaced PNG files, sound infos in a compiled
  level.
- `TombEngineVertex.IndexInPoly` is written and never read. Removing it changes the text of the compiled output golden.
- `IRenderableObject` (one implementer, `WadTexture`) and `Submesh.MeshBaseIndex` have no reader. Neither has
  `ResourcesC.font` with its resource `font.bin`, the sprite font of the old renderer, outside of the tests. Removing it
  changes the golden `Embedded.txt` and its test (`ImageDecodingGoldenTests`), and `InputAndCoreMigrationTests`.
- `ChunkWriter` with `Compression.Zlib` writes an empty block. Nothing uses it.
- Both level compilers start and end alike (the check for a wad, the game limits, the statistics) and prepare items in
  the same way up to the structures they write.
- Portal and ghost block properties of `Sector` have no nullable annotations.
- Room.cs, Sector.cs and RoomGeometry.cs are the next large files. The plan for them, and for decals, divided faces, sculpting, painting and brushes, is [geometry-plan.md](geometry-plan.md); the details of the rework are in
  [room-geometry-rework.md](room-geometry-rework.md). The rework can begin; the features are on hold without a date. The first of these features also credits Jujumanjiji in the About window, `README.md` and the patch notes (section 11 of the plan). The level loaders stay as they are.
- To try in a game before divided faces are built ([geometry-plan.md](geometry-plan.md), section 12): a compiled TombEngine level in which a face with a scrolling texture shows only a part of it. Does the part scroll like the whole?
- Edges that Lara can grab (attractors, #729) are for later: they need the engine first, and they would also make edges of brushes and divided sectors grabbable. The review of the old branch and
  the plan are in [attractors.md](attractors.md).
- An imported model without normals seems to get normals as long as its import scale. Seen in a test, not looked into. `ApplyAxesTransforms`
  scales the normals as well.
- Left in the conversion to TombEngine, all read in the code: an object that no wad has keeps its TR4 number, which is another object there;
  the binocular and target graphics become ANIMATING slots; the new files replace files of the same name without a question, and two wads
  with the same file name in different folders write the same file; a missing wad and a cancelled conversion end in a raw error message;
  the log speaks of "ANIMATING above 16" where the slots start at 33.
- Left in the import and export of models: two materials of the same name share one picture; joining a mesh that has colors or bone weights with
  one that has none ends in an error; a Metasequoia file without materials does too; the movement of an imported animation ignores
  the scale of the import; pictures of the same name overwrite each other's pages in "Export rooms".

## WadTool

- A wad whose external texture is gone uses the stored copy and says so only in the log. Tomb Editor shows a message on
  the map.
- About 50 messages are English text in the code instead of the localization (`Notify("...")`): the mesh, animation and
  skeleton editors, `WadToolShell` and the file prompts.
- Adding several images that are in the list already shows one message for each.
- `AppThemeService` lives until the process ends; the container is disposed without it.

## SoundTool

- The context menu of the sound list has one entry, Change ID.

## TombIDE

- `GameStopper` and `GameProcessProbe` find the processes of a game each in its own way. `project.rename` of the agents
  repeats how `ProjectRenameFlow` updates the recent projects.
- `ApiReference.Read` and `TextPages.Read` cut a text into pages twice.
- DarkUI.WPF has no button with the accent color that does not also take Enter (`IsDefault`). The update button in the title bar of TombIDE therefore builds its face by hand
  (`TitleBarView.xaml`), and its hover washes the blue out to gray in the Light theme.

## Tests

- **Copies of helpers** (lane L36 of [cleanup-lanes.md](cleanup-lanes.md)): a temporary folder in several test classes beside
  `TombLib.Theming.Wpf.Tests/Support/TempFolder.cs`; dispatcher pumps in about ten classes beside `StaUiThread.Wait`;
  `FakeAgentPrompt` in WadTool.Tests and
  SoundTool.Tests beside `RecordingAgentPrompt`; readers of `ProjectReference` in four projects; the position of a
  sector corner in three.
- `CommandNames.CamelName` (WadTool) and `EnumNames.Of` (Tomb Editor) are the same rule.
- The start of TombIDE is not checked by `FactoryCycleGuard`, as the other three tools are.
- Fail now and then under load: `WadToolAgentSwitchTests.TheWindowThatServesStopsAsSoonAsTheFileSaysOff...`, three
  `LayoutTests` of the Scripting Studio (run 4, 5.2 and 5.3).
- The tests that click, drag or turn the wheel through `WindowMouse` (`NodeEditorViewTests`, `PickedTexturePartTests`, `ImportedGeometryListTests`,
  `Panel2DGridTests`, `TombLibWpfViewTests`) fail now and then on a desktop that something else uses. WPF asks Windows where the pointer is, and there is
  one pointer for all programs, so a person or a window over the one of the test takes it away.
- `renderer-tests.yml` runs only for a pull request with the label `test-renderer` or by hand; it was skipped for every
  push of the renderer merge.

## Library proposals (IDEKit)

General-purpose features that the suite would use from the Nickelony packages. None is in 1.0.0-preview.83.13.

### Command palette

- **A command typed in full does not come first** (`QuickPickRanker.FilterByWords`): the recently used entries stand in the order of their
  last use, and "clockwise" also matches "counterclockwise", so Enter can run the other command. An entry whose name equals
  the text goes first.
- **An accent key and the space bar give only a space** in a palette that opens over the 3D view; "~" is lost. After a
  letter, or when the box had the keyboard before, it arrives.

### Commands and MCP

- **Resources and prompts** (`Nickelony.Toolkit.Commands.Mcp`). The server answers tools only. Wanted:
  - `CommandMcpServerOptions.Resources` (URI, name, title, description, MIME type, an async read `Func<Uri,
    CancellationToken, Task<CommandMcpResourceContents>>`) and `ResourceTemplates` (a URI template with a list
    callback);
  - `Prompts` (name, title, description, described arguments, and `Func<IReadOnlyDictionary<string, string>,
    CancellationToken, Task<CommandMcpPromptResult>>`);
  - the capabilities with `listChanged` and an exposure predicate like the one of the commands. They only read, so no
    approval.

  `AgentBridgeOptions` would pass them on. The suite would serve `tombeditor://guide/level-building` (with a template
  for a section) and a prompt `build-level` from `LevelGuideServices.Read`, and the TombEngine API as
  `tombide://api/{module}` instead of `api.list` and `api.read`; `api.search` stays, since resources have no search.
- **Apply a change at once** (`Nickelony.CodeKit.Editor.Commands`). `EditorCommandHooks.ApplyChangeAsync` would add
  `editor.applyChange` with the arguments of `editor.proposeChange` and an answer per document (version, changed
  ranges). The library builds the texts, the host applies them as one undo step. The suite would give it
  `AgentDocumentWriter.WriteAsync` and delete `TextReplacements`.
- **Wait for current diagnostics**: an optional time limit on `editor.getDiagnostics` and
  `editor.getWorkspaceDiagnostics`, so an agent gets the problems of the text as it is now. `script.check` becomes a
  filter over it.
- **A relay for several instances** (`CommandMcpRelay.RunAsync` with a list of instances and a choice) and a public
  `ConnectAsync(name)`; the suite has both in `TombLib.Workbench/AgentBridge`.
- **Run options**: a mark on a command that keeps no undo step, a gate around each run, one approval for a batch.
- **Answers**: a text attachment beside the JSON (text maps, compile logs), a shared type for paged answers, a
  structured answer of `list_commands`, descriptions on `UndoCommandResult`.
- **Schemas**: an outline of a schema and a Markdown catalog (`Tools/AgentReference` has both), `EditorCommandFactory`
  able to describe its commands without a context, a mark that hides a member of an enum, and a refusal of comma lists
  for enums that are not flags.
- Helpers for arguments that are file paths (the suite has `AgentFilePaths`) and a pager for the lines of a text.

### Undo

- **Entry notifications** (`Nickelony.Toolkit.Undo`): `UndoHistory.EntryChanged` with the entry and what happened to it
  (Recorded, Undone, Redone, Removed), raised also when entries leave the history (eviction, end of the redo list,
  clear, barrier). It may replace `Changed`, which has no arguments. WadTool and SoundTool would feed
  `AgentSessionJournal` from it, and `LegacyUndoBridge.StepChanged` could go.
- **Who played a step**: the author of an undo or redo in `RunCompletedEventArgs` and in that event, instead of the
  ambient `AgentRunOrigin.UndoAuthor`.

### Settings, windows, files, images

- From `TombLib.Workbench/Settings`: a snapshot of settings that follows changes, a store that writes behind, a cache, a
  store in memory for tests, a store for window places.
- A `SynchronizationContext` over `IUiDispatcher` (the watcher of the level files has its own).
- The scale of each monitor in `ScreenDescriptor`, so `WindowFitRequest` fits a window at the scale of its monitor and
  `RememberedWindowPosition.Place` needs no second fit.
- A single flash in `WindowAttentionHandle` beside the one that lasts until the window is in front.
- Start a program without waiting for it (`IProcessLauncher`), and show a file in the file manager.
- A retry on sharing violations inside `AtomicFileWriter`, which would replace `HeldFileReplaceRetry` of TombIDE.Core.
- Image decoding: options for the PNG gamma, for alpha in BMP and TGA, for the extra channel of a PSD, whether the
  file stores transparency, BGRA pixels, and an adapter for Skia. Not an option that reads incomplete files: those fail
  by decision ([tomblib-architecture.md](tomblib-architecture.md), Decisions).

## Data from others

- **The catalogs** (`TombLib/TombLib/Catalogs/Engines`): no entry has a `category`, which `TrCatalog` reads, so the list of what can be placed guesses
  the kind from the name.
- **TRNG Community Edition**: the makers have to give the Lua API stubs with a `.luarc.json`, the layout of the files,
  whether the NG header is 1.3.0.7, whether a level has a Lua file of its own, the package (`engine.json` with the id
  `trngce`), a launcher icon and a badge (`TombIDE/TombIDE/Resources/Badges/TRNGCE_LVL.png` is a placeholder), and what
  NG_Scripter needs to build for it.

## Windows checks still open

[windows-checks.md](windows-checks.md) lists the checks of each piece of work; runs 1 to 13 (there is no
report 8) covered the builds, every test project, the goldens and the shaders, and runs 9, 11 and 12 played small levels for most engines in the
game. Run 13 went through its 21 points; run 14 is prepared there, with what came later. What no run covered needs a person, a
game or a real agent.

### By hand, all tools

- A real keyboard, held keys too: the runs sent keys. On OpenGL, the keys with the list of the Items panel in front, a
  command that opens a dialog, and the camera keys (arrows, PageUp, PageDown); how the 3D views feel on each graphics
  API.
- File dialogs of WadTool and SoundTool; folder pickers; message boxes (Yes/No/Cancel, Abort/Retry/Ignore) return the
  right button.
- A single monitor at 125 percent: the title bar buttons of an undocked panel; `ToolBarSeparatorTests` with the primary
  monitor at 125 percent. A monitor that is unplugged while a window is on it. Two instances on monitors with other
  scales: where the dialogs open.
- Import of a real `TombEditorConfiguration.xml` from an older release, one with a space as separator too. Two running
  instances take over each other's settings. Every page of the options.
- Help > Check for Updates. The old install offer at the first start.

### By hand, Tomb Editor

- The toolbar, the menus and the keys of each command family, a sample per family. The order in the keyboard layout
  window.
- The exit: Cancel at the question to save, and Close window of the taskbar.
- Portal, Texture sounds and Bump maps windows, with one undo each. Level Settings > Gameplay: the rows, the warning,
  undo, save and open again. Room options, Resize room, Search and replace objects, Remap texture, the TRNG flags of a
  static mesh, item properties.
- Selection and halves: the lists in [diagonal-halves.md](diagonal-halves.md) (section 11) and under "Editing the
  diagonal halves" and "P3 half selection" of windows-checks.md; smart raise with Q, A, W, S and the drag.
- Textures in every format (PNG with and without gamma, TGA, BMP, JPEG, GIF, PSD, DDS, WMF); a missing file message in a
  panel narrower than 286 pixels; imported geometry (add, move, relight, compile, reload when the file changes).
- The taskbar shows the progress of a compile and flashes in the background.

### By hand, WadTool and SoundTool

- Copy between wads both ways, statics and sprites too, the same object twice; Convert to TombEngine.
- The editors for state changes, animation commands and sprites; animated textures that follow the destination; a mesh
  export to a file that is read-only or in use; FLAC playback; Change slot with nothing selected.
- Import of `.anim`, `.trw`, `.fbx` and `.dae` animations. The scroll grid over a looping animation (#1307), the
  automatic fit of a mesh with more than 256 vertices (#1244), an image that is in the list already (#906), an external
  texture that was moved (#1324).
- In the mesh editor, the heads of the sphere arrows are outside of the view at the default zoom (run 4, 6.5; look at it
  once).
- SoundTool: File and Reference menus, MAIN.SFX of TR2 and TR3, Change ID (#462), the message for too many samples
  (#968).

### By hand, TombIDE

- Exit with a project and a changed script open. Rename Level. Launcher name, icon and splash picture. Open Game Log for
  TEN, TRNG (after a crash) and TR1X (#755). A TRNG project with FLEP and a virus scanner.
- TRNG Community Edition: the page in New Project, Install from File, a level whose NG header says 1.3.0.7, a launch
  that patches nothing, Lua and IrisScript in the studio.
- The notes for agents, at the end of the Game page, and in the level settings of Tomb Editor: is the font easy to read,
  and does it follow the options of the script editor in TombIDE? What does Narrator say in the box? Escape at the
  question about an outside change, when the page is left and when TombIDE closes, goes back to both texts.

### In a game

- With the original games: TR1, an antitrigger leaves an open door open and an antipad shuts it; TR5, a finish trigger with the number 3 in the first
  of three levels goes to the second one, and a secret trigger does nothing.
- TR4: a flyby in sequence 8 after one in another sequence, and a second start of it. Another sequence plays, or none.
- TR3 and TR5: two cameras that look at targets of their own, with the move timer 0 (the view jumps) and 10 (it slides), as TR4 does.
- Compile one real level per engine with the last release and with this one, compare the files and play them. For TEN
  leave out bytes 4 to 11 of the header, which differ in every run.
- Portals: sloped and stepped floor and ceiling portals seen from both sides (TR3, TR4, TRX without a "portal normal"
  line in the log, TEN); a TEN mirror on a slope; no seams; water, glow, sprites, sounds, cameras and flybys through
  them.
- Diagonal steps and walls that are tilted (#805) in TR2, TR4 and TEN; detached halves in each engine; triggers of
  cameras in flip rooms; a door that `build.door` made closes the right side; a TEN level with Compress textures off and
  one with Lua properties.

### With an agent

- Follow [the first-level walkthrough](first-level-walkthrough.md) with a real MCP client, with its play test.
- The projects bridge: create, build, start and stop a game, plugins, two instances at once.
- Two tools that ask for an approval at the same moment show one box after the other; refused paths (`C:tex.png`,
  `\tex.png`).
- Scripting: `files.create` undone while its tab is open; a new TR4 script with an accented letter is written as
  Windows-1252, as New File does; whether the Lua server says which version its problems are for.
- `rooms.build`, `pathfinding.*` against the compiled level, `lights.levels` against the Lighting mode, `textures.check`
  and `seams.list` on real levels, the time of `view.look` on a large level.
- WadTool: copy Lara from TR4 to TEN. TombIDE: the line endings of `splash.xml` after the first change; a 4:3 picture
  for TR1X.
