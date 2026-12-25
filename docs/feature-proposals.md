# Feature proposals

Status: scoping of 2026-12-22, nothing here is built. The ideas come from the owner and from level designers. The facts were
checked against the code of this repository and the `develop` branch of TombEngine (`6e77ecb`). Numbers were measured on a
Linux machine with 4 cores; they say what is slow, not how long it takes on another computer.

Sizes: **small** is one contained change, **medium** touches several areas or needs a new file format field, **large** needs
phases and a design that the owner approves first.

## Summary

| # | Idea | Size | Reach | When |
|---|---|---|---|---|
| 1 | Fast lighting in large rooms | medium | yes | now, no refactor needed |
| 2 | Animation import fault, then animation and whole model export | small, then medium | yes | now |
| 3 | A panel with the problems of the level | medium | yes | now |
| 4 | Ghost blocks on diagonal walls | small | yes | done |
| 5 | Ghost blocks that are diagonal steps or walls themselves | medium | yes | done |
| 6 | Fog in the 3D view | medium | yes | after the engine rules |
| 7 | Animated textures in the 3D view | medium | yes | the first feature of Tomb Editor after `Editor.cs` is gone |
| 8 | Position keyframes for every mesh | medium here, small in the engine | not yet: the engine has no support | backlog (owner decision, 2026-12-22) |
| 9 | Rebuilding only a part of the room geometry | large | not worth it now | with the detail geometry, if at all |
| 10 | Hide and show objects, one by one or as a named group | small, then medium | yes | after the refactor of `EditorActions` |

"The engine rules" is the planned refactor that puts the differences between the engines in one place. Items 4 to 8 change
the compilers or behave differently per engine, so they would add to the scattered version checks or collide with that work.
Items 1 to 3 do not touch them and can be done before it or beside it.

## 1. Fast lighting in large rooms

**The geometry is not the slow part.** Times in milliseconds for one change in a room of TombEngine:

| Room | Lights | Geometry | Lighting, fast preview | Lighting, real quality | 3D view |
|---|---|---|---|---|---|
| 32 x 32 | 40 | 10 | 25 to 81 | 235 to 249 | 4 |
| 64 x 64 | 80 | 15 | 153 to 170 | 672 to 693 | 17 |
| 100 x 100 | 150 | 28 | 630 to 676 | 1602 to 1647 | 25 |

(Two runs. The 3D view is one whole frame, drawn by a software driver without lights or objects. The refresh of the other
panels was not measured.)

Every change lights every vertex of the room again with every light, on one core. `Room.SmartBuildGeometry` works out which
area changed and then does not use it.

**Design.**

1. Calculate the vertices of a room on all cores. The colors stay the same bit for bit; measured 2 to 4 times faster.
2. Calculate only the vertices that a change can reach: those within the old and the new range of a light that was
   edited; for a changed sector, those of the new faces and those within the range of every light that reaches the sector,
   because the sector can cast a new shadow. Every such vertex still adds up all lights in the same order.

   | Room | Quality | Whole room today | One light moved | One sector raised |
   |---|---|---|---|---|
   | 32 x 32, 40 lights | real | 249 | 15 | 48 |
   | 64 x 64, 80 lights | real | 693 | 9 | 33 |
   | 100 x 100, 150 lights | fast | 676 | 7 | 17 |
   | 100 x 100, 150 lights | real | 1647 | 16 | 45 |

   Measured with a prototype outside the editor, which found the vertices but did not yet average the colors at shared
   corners. For the moved light the colors were compared and equal to those of a full calculation.
3. A sun reaches the whole room, so a room with a sun gets only step 1 when the sun or a sector changes. If that is still
   felt while dragging, use the fast preview during the drag and the real quality on release.

**Risks.** The build throws the colors away, so the colors of unchanged faces must be carried over by face. A test compares
the partial result with a full one after random edits; that test is the safety of the whole change.

## 2. Animation import fault, then export

**Fault found on the way (reproduced).** The importer matches an animation track to a mesh when the name of the track
*contains* the name of the mesh (`GeometryIO/Importers/Assimp.cs`, `meshNameList.IndexOf(... Contains ...)`). With `bone1` to
`bone12`, the tracks of 10, 11 and 12 are added to `bone1` and their own bones stay still. The default names of Blender
(`Cube`, `Cube.001`) fail in the same way. Names with leading zeros work. Fix: an equal name first, and a looser match only
when it is the only one.

**What exists.** WadTool writes single meshes and its own `.anim` files. Whole models (#539) and animations in a format of
a 3D program are missing.

**Formats**, tested with the Assimp version that the suite already ships, with two bones and two animations:

| Format | Animations survive | Opens in Blender 5.3 |
|---|---|---|
| glTF, binary glTF | yes | yes, clean |
| FBX | yes | yes, one action per bone |
| Collada (`.dae`) | yes | no, Blender removed it |
| 3DS | **no**, only the meshes | not tested |

**Design.** One exporter that builds the scene directly: a node per bone, the mesh on it, the key frames as tracks, 30 ticks
per second. The existing exporters go through a temporary OBJ file and lose the skeleton. Offer glTF as the recommended format,
then FBX, then Collada; 3DS for whole models without animations, with a note that says so. From the menu: the model, the
selected animations or all of them; and the same for the agent commands.

**What cannot be written:** state changes, animation commands and speeds have no place in these formats. The `.anim` files
stay the format that keeps everything. The skin of TombEngine models (vertices weighted to bones) is a second step.

**Tests:** export, import again, compare; and open the files in Blender. 3ds Max has to be tried by someone who has it.

## 3. A panel with the problems of the level

The editor can already find out that Lara is missing, that a room cannot be reached, that a portal is bad, that a key does
not open its door or that a room is too dark. **Only agents can see it**: `level.check`, `level.playability` and
`lights.check` have no window.

**Design.** A dockable panel with one list: severity, room, message, suggestion. A double click selects the place. It runs
on request and after a compile, not while editing. The checks stay where they are (`TombLib.Data/LevelData/Analysis`).

**First:** put the seam warnings in order of size or leave them out of the default list. One level had 207 of them and no
visible crack ([agent-bridge-report-2.md](agent-bridge-report-2.md), 7); a panel like that would be closed and forgotten.

## 4 and 5. Diagonal ghost blocks (#774)

**What works:** on a diagonal *step* a ghost block moves both halves together. On a diagonal *wall* it moves the floor and
ceiling of the open half; the offset of the corner in the solid half is kept without effect
(`GhostBlockInstance.IsHiddenCorner`). Full walls are refused.

A level file marks a ghost block with offsets on a diagonal wall with the chunk `TeGhostDiag` beside `TeGhost2`. Without the mark
the file is from a version where it had no effect, and the loader sets its offsets to zero with a message
(`LegacyRepair.ResetGhostBlocksOnDiagonalWalls`). The flags of the chunk also hold the diagonal of its own below.

**A diagonal of its own** (`GhostBlockInstance.Diagonal.cs`): a step in the floor, in the ceiling or in both, or a wall in one half
(`HasWallHalf`; then the floor and the ceiling have the same split). `Sector.GetCollisionSurface` gives the drawn surface with the
offsets and the split of the ghost block, so the compilers, the pathfinding boxes and the checks need no case of their own. In the
chunk `TeGhostDiag` the flags hold the two splits (bits 0 to 2 and 3 to 5), whether a step half has two heights of its own (bits 6
and 7, followed by two numbers each) and the wall (bit 8). Without a diagonal the bytes are those from before. An older editor
ignores the flags and shows the four corners.

A surface has one diagonal in every engine. When the sector is drawn with the other one, that of the ghost block replaces it, with a
warning. TR1 and TR2 have one slope for a whole surface and no solid half, so they get a warning too (`DiagonalStepsCheck`). On a drawn wall the diagonal has no effect.

## 6. Fog (#42, #702)

**Fog bulbs** have everything they need in the level: position, range, strength and color. TombEngine calculates them with a
short formula per vertex (`ShaderLight.hlsli`, up to 32 bulbs per view), which can be copied as it is, so the preview can be
close to the game. The shaders of rooms, objects, sprites and the sky all need it.

**Distance fog** of TombEngine is set in the level script (`Flow.Level`), which the editor does not read. Give the 3D view
values of its own at first (color, start, end). Reading them from the script is a separate, later step.

Classic engines treat bulbs differently (TR4 ignores the color), which is why this comes after the engine rules.

**Cost:** four shaders in three forms each. Vulkan can be tested on Linux; DirectX 11 needs a build and a look on Windows.

## 7. Animated textures in the 3D view

**Design.** The faces with an animated texture go into a small buffer of their own, whose texture coordinates are written
again for each step of the animation; the rest of the room stays as it is. Two phases:

1. Frame animations, on all engines.
2. Scrolling textures (UVRotate, rivers, waterfalls), which need a wrap inside the texture tile in the shader.

The 3D view draws only when something changes today. With this option on it draws all the time, so it is a toggle, it stops
when the window is not active, and it is off by default. The matching of a face to its animated set is code of the compilers
(`TexturePacking`) and must be shared, or the preview and the game will disagree about what moves.

**For the user** (decided by the owner, 2026-12-25):

- One toggle, "Animate textures", beside the other show and hide buttons of the 3D view, in the View menu and as a command. Off by default, so nobody
  gets movement without asking, and remembered like the others.
- It draws only when a picture changes, and pauses when the editor is in the background or no animated face is in view.
- **A rough preview is enough.** Use the speed that the level stores (frames per second, scroll speed) where there is one, and one typical speed where
  the game takes it from its script. No tables of speeds per engine and no reading of scripts.
- Pictures for agents stay still.

## 8. Position keyframes for every mesh

**Backlog.** The owner parked this until TombEngine supports it.

**What it is.** A keyframe holds one position, for the first mesh, and a rotation for each mesh. A mesh can turn around its
joint but not leave it. Sliding doors, cranes and falling pieces are built with an invisible first mesh far away, so that a
very small turn looks like a slide. The request is a position for each mesh as well.

**It is not extreme.** The engine calculates all bones in one function (`Renderer::UpdateAnimation`), which already has the
place where the position goes: today it is the fixed joint, plus the position for the first mesh only.

| Where | What |
|---|---|
| TombEngine | positions in `FrameData`, reading them, adding them in `UpdateAnimation`, and blending them with the rotations |
| Level file | a list of positions per keyframe, empty for animations that have none |
| Wad file | an optional chunk per keyframe, so old wads load as before |
| WadTool | moving any mesh with the gizmo, copying, mirroring, resampling, undo, bounding boxes, `.anim` files |
| Import | the position tracks of the other meshes; today they are thrown away |
| Tomb Editor | the preview of the object |

**Limits to tell the designers:**

- TombEngine allows **32 meshes per object** (`BONE_COUNT_MAX`, and a 32 bit mask), so a debris animation has at most 32 pieces.
- Only TombEngine. The old engines store no such data.
- A pot that plays an animation when it is shot is a further change of the engine: such pots are static objects, which have no
  animations.

**Order.** The TombEngine team decides first, because the level format changes on both sides at once. Then the export of item
2, because these animations will be made in Blender or 3ds Max. No refactor is needed first.

## 9. Rebuilding only a part of the room geometry

Not now. The geometry of the largest room took 28 ms and its upload about 10; the lighting took up to 1650. Item 1 removes the
delay that is felt. A partial build would need a new way to number the vertices, which undo, picking, the 3D view and both
compilers rely on. Divided and sculpted faces multiply the triangles; how a stroke
stays fast without a partial build is in [geometry-plan.md](geometry-plan.md), section 10.

## 10. Hide and show objects, and visibility groups

The owner wants both together (2026-12-23), after the example of the visgroups of the Hammer editor. Today only whole kinds of
objects can be hidden, and imported geometry with a switch of its own.

**Phase 1, hide and show** (#891, small). "Hide selected", "Hide unselected" and "Show all", in the menu, as commands with
shortcuts and in the right-click menu. View state only: nothing is saved, and it is no undo step.

**Phase 2, groups** (medium).

- **A small panel "Visibility groups"** that docks like the others: a list with a check box, the name, a color and the number of
  objects. One click hides or shows a group. Double click selects its objects. New, rename and delete are there too.
- **Adding objects** goes by the selection: right-click, "Add to group", with the names and "New group...", or dropping the
  selection on a group. A field in the windows of the objects can follow; it would have to be in every one of them, so it is not
  the main way.
- **An object can be in several groups**, as in Hammer. It is hidden when one of its groups is hidden.
- **Hidden objects** are not drawn, not clicked, and not caught by a selection rectangle. The object list shows them grayed out.
  Selecting one there, or by a search, shows it for as long as it is selected.
- **Hidden is not left out.** A hidden object is compiled as always, so nobody loses objects by forgetting a check box. #787 asks for
  groups that are left out of the level; that is a second switch of the group, "Not in the game", with a line in the compile log.
- **Saved in the level:** the groups, their members and which are hidden, in a chunk that is written only when there are groups, so
  all other levels keep their bytes. An older editor skips the chunk and says that it found data it does not know; saving there
  loses the groups.
- Changing the groups is an undo step, hiding and showing is not. Copied objects stay in their groups within one level.
- Agents get the groups as commands: list, create, add, remove, show and hide.

**Questions for the owner:** should rooms go into the groups too, as Hammer does with everything in the map? And does the state
"hidden" belong in the level, or only to the computer of the person who hid it?

## Other improvements for level designers

From the open issues and from what is missing next to the ideas above.

**Worth doing before a refactor** (contained, no dependency):

- **Direction of an object** (#1290): an arrow for rolling balls and the hinge side of trapdoors. Small.
- **Import only the frames of an animation** (#662), keeping state changes and commands. Small; fits item 2.
- **Resize a model** in WadTool (#917). Medium: meshes, joints, keyframes and collision together.
- **Another object as a reference in the animation editor** (#1295). Medium.
- **Pathfinding boxes in the 3D view** (#884). The preview data exists for agents; the drawing is missing. Medium.

**Later, the gizmo of Tomb Editor and WadTool.** Both change how it feels for everybody, so they wait on purpose.

- **The same size on the screen from any distance.** Today it has a fixed size in the level and shrinks with the distance, so it is hard to grab from
  far away. Small to medium: `Size` in `BaseGizmo` and its users, the tolerance of the picking, and the settings for its size, which are
  in units of the level.
- **Moving along two axes at once**, with a small square between two arrows, for example to drag an object over the floor. Medium: new modes in
  `BaseGizmo`, drawing, picking and the snapping for two axes.

**Without a date: where Lara slides, exactly as each engine does it.** The arrows of "Draw slide directions" and the tint of "Draw illegal slopes" are to follow
the engines and not an estimate. Read in the sources so far:

- **When she slides.** TR3, TR4, TR5 and TRX: more than two clicks along X or along Z, each for itself (`TestLaraSlide`, `Lara_Col_TestSlide`; TRX
  leaves swamps out). Tomb Engine: a plane of 36 degrees or more. The editor has both rules (`SectorSurface.IsSlide`). TR1, TR2 and TRNG are to be read.
- **Which way.** All of them choose one of four directions by the steeper axis, and X wins when both are equal. TR3, TR4, TR5 and TRX compare the exact
  tilts in clicks. Tomb Engine rounds them to whole sectors first (`GetSurfaceTilt`).
- **The fault.** For the old engines the editor compares rounded normals (`Sector.GetSlopeDirection`), so two different tilts often look equal and it
  shows X. By calculation, 42 of the 280 steep slopes up to 16 clicks along X and Z get a wrong arrow, for example 4 clicks along X and 5 along Z.
  With the tilts of the triangle in whole clicks, one function serves the old engines and TRX, and one Tomb Engine.
- **Illegal slopes** (`Room.IsIllegalSlope`) are a rule of the editor's own, with no function of an engine behind it. To be compared with what
  the engines do when Lara slides against something, diagonal steps, detached halves and portals included.
- Small to medium. Tests for each engine with all pairs of tilts; then a few slopes in a game.

**After `Editor.cs`, with the animated textures: the light at portals as in the game.** The light of a room never reaches the next room, in the 3D view and in the game. But the
compilers give the corners that two rooms share at a portal the mean of both colors (`PortalShadeMatcher`), so the game fades from one room to the
other, and the 3D view shows a hard edge.

- **What it takes:** the same matching for the colors that the 3D view draws, with the rules of the compilers: the setting of the room, water beside a
  dry room, solid portals, flip rooms, and no matching in fast mode. The colors of the room itself must stay as they are, or the compiler
  blends twice.
- A change of a light then also draws the edges of the neighbor rooms again. They need no new light calculation.
- Medium. It waits for the end of `Editor.cs`, because that work moves the lighting and the 3D view.
- **Not wanted:** light that shines through a portal into the next room. The games do not do it either.
- **Not possible in the preview:** the engines cut a face with four corners into two triangles, and the texture packer turns some faces so that they
  share a texture. That can move the cut, and is known only after packing.

**After the refactor of `Room`:**

- **Linked rooms** (#1105): rooms that are always drawn together. Needs the engine too.
- **Moving objects to another room** (#46) and **grouping objects** (#787), as far as item 10 does not cover it.
- **Play from here:** start the game at the selected sector. "Build and play" of Tomb Editor and `level.play` already start TombEngine
  straight in the level (`/level`, `TombLauncher.TryLaunch`); what is missing is the place. A copy of the level compiled with Lara at the
  selected sector needs no change of the engine. Large value for every test of a level. Medium. It does not have to wait for
  the refactor.
- **A picture from the game for agents:** start the compiled level, put the camera at a place and answer the picture. An agent did this with a
  script of its own in a copy of the game, because no picture of the editor shows the light, the fog and the sky as the player sees them.
  It needs a place to start from (the item above), a small script that sets the camera, and a way for the game to write a picture and end.
  Medium; the last part is a question for Tomb Engine.

## Recommended order

1. The faults of the agent bridge review, and the import fault of item 2.
2. The engine rules, as planned. Items 1, 2 and 3 can run beside it, because they touch other files.
3. Animated textures (7) right after `Editor.cs` is gone, because that work changes the 3D view; fog (6) later. Diagonal ghost blocks (4 and 5) are done.
4. The refactor of `Room`, then the items that wait for it.
