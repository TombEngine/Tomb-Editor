# View: everything that is drawn

Read in the code on 2026-12-23, nothing was built or measured. **Every time and size is an estimate and can be off by two or three times. Measure before
you start and before you tell anybody a number** (see [the plan](../speed-and-memory.md)). The code has moved since, so look up a place by its name when the line is wrong.

"Large level" means 1024 rooms of 32x32 sectors (1 million sectors). "Usual level" means about 200 rooms and 30,000 to 100,000 sectors.
Paths: `TE/` = `TombEditor/`, `Core/` = `TombEditor.Core/Rendering/`, `Data/` = `TombLib/TombLib.Data/LevelData/`, `Gfx/` = `TombLib/TombLib.Rendering.Graphics/`.

The good news first: the 3D view itself is in good shape. Its slow points are what happens *around* it: too much is thrown away after a small change,
and a few small texts are worked out again for each frame.

## Speed, sorted by the time that users save

### 1. Content browser builds a full tile for every object, also for those that are not on the screen
- **User does:** opens a level, adds or reloads a wad, types in the search box, changes the filter, moves the tile size slider.
- **Where:** `TE/Features/DockableViews/ContentBrowser/ContentBrowserView.xaml:277-281` (`IsVirtualizing="False"` with a plain `WrapPanel`);
  `ContentBrowserViewModel.cs` `RefreshFilteredItems` and `RefreshAssets`.
- **Why slow:** each object gets a whole tile (about 12 elements, 2 shadow effects, about 10 bindings, 5 triggers). The panel has room for about 50 tiles, but all
  objects get one. Each search or filter calls `Refresh()`, which throws all tiles away and makes them again. A step of the size slider lays out all tiles.
- **Now (estimate):** 0.3 to 0.6 ms per tile: 300 objects 0.1 to 0.2 s, 2000 objects (several TombEngine wads) **about 1 s**, for each refresh that shows all of them.
- **After:** about 30 ms at any size.
- **Change:** a virtualizing wrap panel. All tiles have the same size, so it is simple: work out the visible rows and make only those. Four places in
  `ContentBrowserView.xaml.cs` need all tiles today and must use arithmetic on the index: `GetVisibleItems`, the bounds for the rubber band, `ScrollToItem` and the
  add animation (`_animatedElement`).
- **Size:** medium. **Risk:** no file output. What can change: scroll position, rubber band over tiles outside the screen, the gray tile while placing an object.
  `Tests/TombEditor.Tests/Features/DockableViews/ContentBrowser/ContentBrowserViewTests.cs` holds a part; the rubber band needs a new test.
- **Benchmark:** a WPF test on Windows with 300, 1000 and 3000 objects: time from setting `SearchText` to the end of the layout, and the number of `ListBoxItem`.

### 2. Adding, deleting, renaming or undoing a room throws away the whole 3D scene
- **User does:** new room, delete, **rename**, split, merge, duplicate, rotate, flip room on or off, paste rooms, and the undo of these.
- **Where:** `TE/Controls/Panel3D/Panel3D.cs:347-353` calls `InvalidateLevel()` for `RoomListChangedEvent`; `Core/LevelRenderer.cs:769` `InvalidateAllRooms` drops the
  texture atlas, all room meshes and all object meshes. `EditorActions.cs:1470-1480` `RenameRoom` raises this event only for a new name.
- **Why slow:** the next frame collects the texture areas of all rooms and of **all meshes of all wads** (on one core, `Core/TextureAtlas.cs:100-215`), sorts them, copies
  and uploads up to 16 layers of 64 MB, and builds each visible room and each visible object again.
- **Now (estimate):** usual level with big wads 0.2 to 0.6 s; large level with all rooms shown **1 to 3 s** for each such action.
- **After:** a few ms (only the rooms that changed).
- **Change:** for `RoomListChangedEvent` drop only the meshes and cached bounds of rooms that left the level or changed. The atlas can already take new rooms without
  moving the old ones (`TextureAtlas.TryIncludeRooms`, which painting uses). The other events (wads, textures, imported geometry, game version, new level) stay as they are.
- **Size:** medium. **Risk:** a mesh that should be new but stays. Each caller of `RoomListChange()` must be checked: does it also raise an event for the rooms
  it changed, and for the neighbours behind portals? (`EditorActions.cs` 1449, 1479, 1551, 1757, 1813, 1998, 2351, 2411, 2489, 3226; `RoomClipboardData.cs:152`;
  `RoomUndoInstances.cs:107`; `Undo/RoomStructureUndoInstance.cs:160`.) The place of textures inside the atlas can differ; that is seen only if the atlas is full and
  scales textures down. Held by `LevelRendererTests`, `TextureAtlasTests` (`Tests/TombEditor.Core.Tests/Rendering`) and `LevelViewportTests`.
- **First small step:** `RenameRoom` needs no new scene. An event that says "only a name" gives this one alone with low risk.
- **Benchmark:** the fake graphics device of the tests; a level with 100, 400 and 1024 rooms and a wad with 500 objects; time of `RenderFrame` after `InvalidateAllRooms`
  against a frame after `InvalidateRoom` for one room.

### 3. The 2D map draws everything again for every mouse move
- **User does:** moves the mouse over the 2D map, with no button pressed.
- **Where:** `TE/Features/Map2D/Panel2DMap.Input.cs:169-177` calls `InvalidateVisual()` always, only because the column in the depth bar follows the mouse;
  `Panel2DMap.Rendering.cs:35` `OnRender`.
- **Why slow:** for each repaint and each visible room: the lowest and highest corner are searched in all sectors seven times (`DepthBar.CheckRoom` twice = 4,
  `Level.GetVerticallyAscendingRoomList` 1, `DrawRoom` 2), the sectors are walked twice more for fill and outline, and each sector edge of the outline is a `DrawLine` of its own.
  `GetRoomBrush` also searches the room in the list of selected rooms (`Editor.Forwarding.cs:457`), so with all rooms selected this is quadratic.
- **Now (estimate):** 200 rooms 5 to 10 ms, 1024 rooms with 30,000 to 60,000 lines **50 to 150 ms for each move**: the mouse feels sticky.
- **After:** 1 to 2 ms.
- **Change:** two layers: the map on one visual that is redrawn only when the level, the view or the selection changes, and the depth bar and probes on another that
  follows the mouse. Later: one frozen `StreamGeometry` per room, moved by a transform, which also makes panning and zoom fast.
- **Size:** medium. **Risk:** the look only: lines joined in one shape can differ by a pixel in the corners and in how half transparent lines overlap; the draw order must stay (rooms
  outside the depth range, haze, grid, rooms, probes). Two layers alone change nothing in the picture. No picture test today (`Map2D/DepthBarTests.cs` covers only the bar); write one first.
- **Benchmark:** count the calls and the time of the part without WPF (list, corners, outlines) at 200 and 1024 rooms; on Windows draw into a `DrawingVisual`.

### 4. With one object selected, every frame searches the triggers of the whole level
- **User does:** selects a moveable, static, camera, flyby camera or sink, then moves the camera or the object.
- **Where:** `TE/Controls/Panel3D/Panel3DText.cs:12-20` `GetObjectTriggerString`, called for each frame from `Panel3DLabels.cs` `BuildSceneLabels`.
- **Why slow:** to write "Triggered in Room ..." it goes through all rooms (`Level.ExistingRooms` makes a new list) and all sectors (`Data/Room.cs:452` `Triggers` makes a new
  `HashSet` for each room). This is the most usual state of the editor, and there is no cache.
- **Now (estimate):** 50,000 sectors about 0.5 ms, **1 million sectors 5 to 20 ms in every frame**, which halves the frame rate.
- **After:** near 0.
- **Change:** keep the text of the selected object; drop it when the selection changes, when a trigger is added, changed or removed, when a sector property or a room name changes, and at undo.
- **Size:** small. **Risk:** an old text if one event is missed; the lines must keep their order (rooms in order, triggers in the order they are found). No test today; write one that compares
  with the slow search after random edits.
- **Benchmark:** pure library code, can run here: the loop at 50,000 / 250,000 / 1 million sectors, time and bytes per call.

### 5. Dragging many rooms on the 2D map sends one full event per room and step
- **User does:** drags a group of joined rooms (`GetConnectedRooms` takes all rooms behind portals, often the whole level) on the map or in the depth bar.
- **Where:** `EditorActions.cs:3754` raises `RoomPositionChange` for each room, and `Panel2DMap.Input.cs:206-207` **raises the same event again for each room**.
  For each event `Panel2DMap.cs:206-213` reads the whole color scheme from the settings and makes 6 new brushes, and `Panel3D.cs:321-341` walks all sectors to find the portals.
- **Now (estimate):** 0.05 to 0.15 ms per event: 1000 rooms x 2 = **0.1 to 0.3 s for each step of one sector**.
- **After:** under 20 ms.
- **Change:** remove the second loop (`MoveRooms` did it already); read the colors only at a change of the configuration (also at the start); use the portal list that is cached.
- **Size:** small. **Risk:** low; half as many events, and an outside listener that counts them would see that. `EditorActionsTests` holds the move itself.
- **Benchmark:** count the events for one step and time the listeners with 100 and 1000 rooms; partly possible here.

### 6. A new level builds the content browser and the item list three times
- **User does:** opens a level.
- **Where:** `TE/Editor.Forwarding.cs:637-648` raises level, wads and imported geometry one after the other; `ContentBrowserView.Bridge.cs:333-379` does a full `RefreshAssets` for each of them,
  and each `RefreshAssets` resets the list 3 to 5 times (`Filter = null`, `Clear`, one `Add` per object, `Filter = ...`, the filter box, `RefreshFilteredItems`).
  `ItemBrowserViewModel.cs:131-137` builds its list two times.
- **Now (estimate):** 300 objects 0.3 to 0.5 s, 2000 objects **1 to 4 s of the time to open a level** (with finding 1 not yet fixed; about 50 ms if it is).
- **After:** one build.
- **Change:** mark the list as old and build it once after the events (a dispatcher call), and fill the list inside `DeferRefresh()` or as one new list.
- **Size:** small. **Risk:** the chosen item is set from the list right after the wads event; that order must stay. `ContentBrowserViewTests` holds a part.
  Those tests read the list directly after the event, so they need a wait or a direct call.
- **Benchmark:** count calls of `RefreshAssets` and list resets for one level open (Windows).

### 7. Fly mode searches the room of the camera in all sectors of the level
- **User does:** flies through the level.
- **Where:** `TE/Controls/Panel3D/Panel3DCameraMovement.cs:82-103` (a timer of 1 ms) calls `Editor.GetRoomAtPosition` (`Editor.cs:542`).
- **Why slow:** for each room it works out the box first (`Data/Room.cs:405`: two walks over all sectors) and only then compares. If the camera is outside of all rooms, all are walked.
- **Now (estimate):** 50,000 sectors 0.3 ms, **1 million sectors 5 to 15 ms for each tick**, on the thread that also draws.
- **After:** under 0.01 ms.
- **Change:** test X, Z and the flip state first, which need no sector, and search the corners only for rooms that pass. Ten lines, same answer (still the first room in order).
  The flyby timeline uses the same method (`FlybyTimelineViewModel.Timeline.cs:80`).
- **Size:** small. **Risk:** very low. No test; write one with random points against the old method.
- **Benchmark:** library code, can run here: random points inside and outside, three level sizes.

### 8. Each picture for an agent (`view.look`) builds a renderer for the whole level
- **User does:** lets an agent look at the level, often many times in a row.
- **Where:** `TE/Commands/Navigation/LookServices.cs:81`, `Core/LevelLookRenderer.cs:55-69`: a new `LevelRenderer` for each picture, dropped after it.
- **Why slow:** the same full atlas build as in finding 2, with all rooms and all wads, also for a picture of one room.
- **Now (estimate):** 0.2 to 0.6 s for a usual level, 1 to 3 s for a large one; the editor stands still meanwhile. **After:** about 20 to 50 ms for the second and later pictures.
- **Change:** keep one renderer for looks and drop it when the level changes (any change event) or after 30 seconds without a look.
- **Size:** small to medium. **Risk:** the remarks in the class say why it is new each time: nobody tells it of changes. A missed event gives an old picture. Do it after finding 2.
- **Benchmark:** fake device; two looks after each other at 100 and 1024 rooms.

### 9. Vulkan asks the driver for memory once for each room and object mesh
- **User does:** opens or rebuilds a large level (each time of finding 2), changes between the geometry, texture and lighting mode.
- **Where:** `Gfx/Backends/Vulkan/VkDevice.cs:545` `AllocMemory`, used by each `CreateBuffer` (line 813).
- **Why:** a buffer has its own `vkAllocateMemory`, which is slow, and drivers allow only a limited number at once (4096 is a usual limit; the code does not read it).
  1024 rooms x 3 modes is already 3072, plus one for each kind of object. **A very large level can therefore fail, not only be slow.**
- **Now (estimate):** 0.05 to 0.2 ms each: 50 to 200 ms for 1024 rooms. **After:** a few ms, and no limit to hit.
- **Change:** take blocks of 16 to 64 MB and give out parts (a simple free list is enough).
- **Size:** medium. **Risk:** wrong alignment or reuse of a part that the GPU still reads; the delayed delete (`_pendingDeletes`) must also cover the parts. Held by `Tests/TombLib.Rendering.Graphics.Tests`.
- **Benchmark:** needs a real driver: 1000 and 5000 buffers of 50 KB, time and failure.

### 10. With a sound source selected, every frame sorts all sounds
- **Where:** `Panel3DLabels.cs:214-219` -> `SoundSourceInstance.SoundNameToDisplay` -> `Data/LevelSettings.cs:937` `WadTryGetSoundInfo` -> `GlobalSoundMap` (line 152: a new sorted dictionary).
- **Now (estimate):** 0.5 to 1 ms and about 130 KB for each frame with 2000 sounds. **After:** near 0.
- **Change:** let `WadTryGetSoundInfo` search the catalogs directly and stop at the first with this number. The same call is used by the compiler and by lists.
- **Size:** small. **Risk:** very low: the first catalog wins in both ways; check that the rules for skipped catalogs are the same.
- Same source, far worse factor, not in my area: `SelectedAndMissingSounds` and `SelectedAndAvailableSounds` (`LevelSettings.cs:960-969`) build the whole map again **for each selected sound** (quadratic).
- **Benchmark:** library code, can run here with 200 and 2000 sounds.

### Smaller ones

| What | Where | Gain (estimate) |
|---|---|---|
| Thumbnails: 10 pictures, then a wait of 50 ms; 60 visible tiles need 0.35 s of only waiting. Work for up to 8 ms, then go on at once | `ContentBrowserView.Bridge.cs:30,70` | 3x |
| Thumbnails: the atlas is thrown away after each batch and made again at each scroll | `ContentBrowserView.Bridge.cs:258` | 2x for scrolling |
| Sector grid paints all tiles (up to 1024) again for each selection step and for object changes in *any* room; one layer for tiles, one for the selection, and a check of the room | `Panel2DGrid.cs:129-139`, `SectorTileRenderer.cs:27` | 2 to 5 ms to under 1 ms |
| Sector colors: 9 shapes x all priorities per tile, portals looked up up to 8 times | `SectorColoringInfo.cs:226-500` | 3x of 1 ms |
| Boxes of the selected rooms search all corners each frame (option is off by default) | `EditorGeometryRenderer.cs:614` | 10 ms with all of 1024 rooms selected |
| Lighting mode: list of merged statics searched for each visible static and frame | `LevelSettings.cs:955`, `ObjectRenderer.cs:241` | under 1 ms |
| Bump and foot step maps write all visible labels again at each mouse step of a selection | `GranularTextureMapView.cs:62-118` | 3x of 3 ms |

## Memory, sorted by what a user feels

### M1. The old level can stay in memory after a new one is opened
- **Where:** `TE/Controls/Panel3D/ToolHandler.cs:39,349` (`Disengage` does not clear `ReferenceRoom`), `Panel3DObjectBrush.cs:33,68` (`_brushCursorRoom` is never cleared),
  `Core/LevelRenderer.cs:82,551` (`_selectionMaskRoom`, not cleared by `InvalidateAllRooms`).
- **What:** one room leads to its level, and the level to all rooms, settings, textures and wads. After any use of a tool these fields hold the old level until the tool is used again in the new one.
- **Size:** the whole old level: 100 MB to over 1 GB with big wads, while the new level is loaded too. **Cure:** set the three fields to null at `LevelChangedEvent`. A few lines, low risk (check the reads of `ReferenceRoom` in `Panel3DMouseMove.cs:78,132`).
- **Not proved:** the undo history or other panels could hold it too. **To measure:** a `WeakReference` to the old level after a full collection, with these fields set and not set.

### M2. About 128 MB stay reserved after the first picture of a level
- **Where:** `Core/TextureAtlas.cs:309-345` builds a whole layer (4096 x 4096 x 4 = 64 MB) in one pooled array; `Gfx/Backends/Vulkan/VkDevice.Uploads.cs:115-142` grows its upload buffer to the same 64 MB and never
  gives it back; the shared pool keeps the array for a time too. With DX11 a further array of 64 MB is made only to clear (`Dx11Device.cs:444`).
- **How often:** at each level open and each rebuild of finding 2. **Cure:** upload each layer in strips of 256 rows (4 MB). Peak 128 MB to about 8 MB; same pixels.
  The strips must be cut so that a texture that crosses a border is copied in two parts. Clear in strips too.
- **Size:** small to medium. **Risk:** low, `TextureAtlasTests` compares the pixels. If a pooled array is used, it must be cleared as today, or old pixels show in the gaps.
- **To measure:** peak and rest of the managed memory with the fake device; the upload buffer by its `Capacity`.

### M3. Tiles of the content browser that nobody sees
- Finding 1 again: about 20 to 30 KB of WPF objects for each tile, so **40 to 60 MB at 2000 objects**, made new at each search and thrown away, which gives long pauses of the collector. **Cure:** finding 1.
- The pictures are 64 KB each (128 x 128) and are kept for all objects that were ever on the screen: up to 128 MB at 2000. A limit of about 500 pictures is enough. Small change.

### M4. The 2D map makes megabytes of garbage for each mouse move
- Finding 3 again: WPF records about 48 bytes for each line; with 40,000 lines the record grows by doubling to about 2 MB, so about **4 MB on the large object heap for each repaint**, plus one list for each room.
  At 60 moves a second that is over 200 MB each second and forces full collections. **Cure:** finding 3.

### M5. Garbage in each frame while an object is selected
- Findings 4 and 10 again: about 100 to 200 KB for each frame (one `HashSet` for each room, a new room list, the sorted sounds): about 10 MB each second at 60 frames. **Cure:** the kept text.

### Smaller ones

| What | Where | Bytes |
|---|---|---|
| Texture panel keeps a second copy of each texture that was ever shown, until the list of textures changes; keep the last two | `TextureMapBase.cs:59,902` | 16 MB for a texture of 512 x 8192 |
| Room meshes of all three modes stay on the graphics card once shown; drop those of other modes after some time | `LevelRenderer.cs:45` | about 50 MB for each mode at 100,000 sectors |
| A look of an agent holds a second full atlas beside that of the view | `LevelLookRenderer.cs:62` | 64 MB for each layer |
| Mesh undo of WadTool copies the whole mesh for each brush stroke (at most 30 steps) | `WadTool/Undo.cs:55` | about 1 MB a step at 10,000 vertices |

## Looked at and found fine
- **3D frame:** rooms are drawn from kept meshes; painting or lighting rebuilds only this room; arrays are reused; frames are capped at the refresh rate of the display, however many events come.
- **Which rooms are visible** (`RoomVisibility`), **objects** (`ObjectRenderer`: instances, kept boxes), service objects, sprites, flyby path, gizmo, sorting of transparent rooms.
- **Atlas while painting:** only new areas are added. **Packer:** constant time for each texture.
- **Picking with the mouse:** search trees for rooms and meshes, kept until an edit.
- **Text:** letters are kept, only new ones are uploaded; 4 MB for each view.
- **Item preview:** one object at a time; the timer stops when it is hidden.
- **WadTool views** (animation, mesh, static, skeleton): work grows only with the one mesh shown; a drag of colors or positions updates the buffer and does not make a new one; views are disposed when their window closes.
- **Texture panel:** drawing is one image and one outline. **GPU objects** are deleted with a delay and not left to the finalizer.

## Seen on the way (not about speed)
- `TE/Controls/WpfTextureMapView.cs:26` stops listening to the editor at `Unloaded` and never starts again. If a dock tab is hidden and shown, a change of the settings may no longer repaint the texture map. Not tested.

## Order that I would take
7, 5, 10, 4 and M1 are small and safe. Then 1 with 6, then 2, then 3 and M2. 8 after 2. 9 when very large levels matter.
