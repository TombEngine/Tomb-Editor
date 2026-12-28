# Feature proposals

Ideas that are not built yet, with their design. The ideas come from the owner and from level designers. The facts were checked against the code of this repository
and the `develop` branch of TombEngine (`6e77ecb`) on 2026-12-22. When each one comes is in [work-plan.md](work-plan.md), and only there. An idea that is
built leaves this page, except 4 and 5, which say how the data is stored, and 6, which says where the numbers come from; [change-list.md](change-list.md) then says what it does. The numbers stay as they were, since other documents name them.

Sizes: **small** is one contained change, **medium** touches several areas or needs a new file format field, **large** needs
phases and a design that the owner approves first.

## Summary

| # | Idea | Size | State |
|---|---|---|---|
| 1 | Fast lighting in large rooms | - | built |
| 2 | Export of animations and whole models from WadTool | medium | built, except the skin of TombEngine models |
| 3 | A panel with the problems of the level | medium | open |
| 4, 5 | Ghost blocks on diagonal walls, and with a diagonal of their own | - | built |
| 6 | Fog in the 3D view | - | built |
| 7 | Animated textures in the 3D view | - | built, for the faces of rooms |
| 8 | Position key frames for every mesh | medium here, small in the engine | waits for TombEngine |
| 9 | Rebuilding only a part of the room geometry | large | not worth it now |
| 10 | Hide and show objects, one by one or as a named group | small, then medium | open, with two questions |
| 11 | Lights in the 3D view as the engine shows them | medium | planned |
| 12 | The gizmo: world and local axes, size on the screen, two axes | small to medium | the first part is built, the rest is only noted |
| 13 | Slide directions and illegal slopes as each engine has them | small to medium | the directions are built, the illegal slopes are open |

## 2. Export of animations and models

**What exists.** WadTool writes single meshes, its own `.anim` files, and whole models (#539) with their animations to glTF, FBX and
Collada, or without animations to OBJ, MQO and X3D (`Wad/ModelFiles` in TombLib.Data). The skin of TombEngine models is missing.

**Formats**, tested with the Assimp version that the suite already ships, with two bones and two animations:

| Format | Animations survive | Opens in Blender 5.3 |
|---|---|---|
| glTF, binary glTF | yes | yes, clean |
| FBX | yes | yes, one action per bone |
| Collada (`.dae`) | yes | no, Blender removed it |
| 3DS | **no**, only the meshes | not tested |

**Design (done).** One exporter that builds the scene directly: a node per bone, the mesh on it, the key frames as
tracks, 30 ticks per second. glTF is the recommended format, then FBX, then Collada. 3DS is left out, because it keeps
neither the names nor the bones; OBJ, MQO and X3D take a model without animations. From the menu: the model, the
selected animations or all of them.

**What cannot be written:** state changes, animation commands and speeds have no place in these formats. The `.anim` files
stay the format that keeps everything. The skin of TombEngine models (vertices weighted to bones) is a second step.

**Tests:** export, import again, compare; the glTF files were also checked with the validator of Khronos and read with three.js.
Blender and 3ds Max have to be tried by someone who has them.

## 3. A panel with the problems of the level

The editor can already find out that Lara is missing, that a room cannot be reached, that a portal is bad, that a key
does not open its door. **Nobody can see it**: the checks (`LevelChecks`) and the analysis of whether a level can be
finished (`PlayabilityAnalysis`) have tests and no window.

**Design.** A dockable panel with one list: severity, room, message, suggestion. A double click selects the place. It runs
on request and after a compile, not while editing. The checks stay where they are (`TombLib.Data/LevelData/Analysis`).

**First:** put the seam warnings in order of size or leave them out of the default list. One level had 207 of them and
no visible crack; a panel like that would be closed and forgotten.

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

Built. "Show fog bulbs" and "Show distance fog" draw the fog of the engine in the lighting mode, the distance fog only while the camera flies or is previewed: the camera of the editor
is usually so far away that everything would be gone. `FogRules` in the spec of each engine says what the engine does, `Fog.hlsli` draws it per pixel, and `LevelFogReader` finds the values in the
script of the game without running it.

| Engine | Fog bulbs | Distance fog, in sectors | Read from |
|---|---|---|---|
| TR1, TR2, TR3 | none | 12 to 20, black. TR2 takes light away instead of mixing in black, so bright faces stay visible longer | nothing, the values are fixed |
| TR1X, TR2X, TR3X | none | the values of the script, otherwise 22 to 30, black | `*gameflow.json5` below `cfg` or `games`: `fog_start`, `fog_end` and `fog_color` of the level, then of the game |
| TR4 | in the color of `FOG=`, 5 at a time, within 20 sectors | 12 to 20 | `script.dat` beside the program |
| TRNG | as TR4, 32 at a time | `FogRange=`, otherwise from 12 to the far view | the same, with the block of TRNG at its end |
| TR5 | in their own color, 16 at a time | not shown | nothing |
| TombEngine | in their own color, 32 at a time, also on the sky | the values of the script, otherwise none | `Scripts/Gameflow.lua`: `level.fog = Flow.Fog(Color.new(r, g, b), start, end)` with plain numbers |

- **TR4 and TRNG** show either the bulbs with black in the distance, or no bulbs and the color of `FOG=` in the distance. The player chooses with "Volumetric FX", and the switch of the bulbs stands for
  that choice. `ForceVolumetricFX=` of the script goes first.
- **The far view of TRNG:** `LevelFarView=` counts when it is not larger than `WorldFarView=`, which is 20 when it is missing. Otherwise the fog ends at `WorldFarView=`. The view of the editor only
  gets the fog and is not cut off there.
- **Options of the player** do not count. When the script is missing, does not name the level or works out its values, the engine's default is shown, and a line at the top of the view says so. The script is
  read again when the user comes back to the editor.
- **Not proven:** that TR1 has 12 to 20 (only TRX says so); where the fog of TRNG ends without `FogRange=`, above all with `WorldFarView=` alone (the help says "20 or LevelFarView", and the code for it is
  not published). TR5 has no distance fog that could be proven, so its switch is grey.
- **Not exact:** the games work out the fog at the corners of a face, so a small bulb in a large face can be missing there. TR4 loads 20 bulbs of a level and leaves the others out, which the preview does not
  do. `LevelFarView=` also changes how far TRNG shows bulbs. `fog_transparency` of TRX, which fades into the sky, shows the color instead. Subtractive faces of TombEngine are not told apart.
  A script that TRNG encrypts (`Settings= SET_CRYPT_SCRIPT`) cannot be read, so the view shows the default of the engine and says that it could not read the script.
- **In TR4 a bulb also fogs what is between it and the camera**, in a tube as wide as the bulb. That is the formula of the game and not a fault of the preview.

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

Not now. The geometry of the largest room took 28 ms and its upload about 10; the lighting took up to 1650. Since then the
lighting was made fast, so the delay that was felt is gone. A partial build would need a new way to number the vertices, which undo, picking, the 3D view and both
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

**Questions for the owner:** should rooms go into the groups too, as Hammer does with everything in the map? And does the state
"hidden" belong in the level, or only to the computer of the person who hid it?

## 11. Lights in the 3D view as the engine shows them

Only the preview changes, never the compiled level. What the engines do, with the places in their sources, is in [light-of-the-3d-view.md](engine-checks/light-of-the-3d-view.md).
In this order:

**The fade of the light at portals (built).** The light of a room never reaches the next room, in the 3D view and in the game. But the compilers blend the colors of the corners that two rooms
share at a portal (`PortalShadeMatcher`), so the game fades from one room to the other. The blend is 3/4 of the room with the lower number and 1/4 of the other one, not a mean; it stays,
because a change would alter existing levels, and the lighting mode of the 3D view shows the same.

- `PortalLight` (`TombLib.Compilers/LevelData/Compilers/Lighting`) makes the vertices where rooms meet as the compiler does and runs its matcher over them. The colors of the room itself
  (`RoomFaces.Colors`) stay as they are, or the compiler would blend twice.
- A change of a light also draws the edges of the neighbor rooms again, without a new light calculation for them.
- **Left out:** the compilers also blend the vertices of imported geometry and of merged statics that lie on a portal. The view does not show the room lights on them yet.
- **Not wanted:** light that shines through a portal into the next room. The games do not do it either.
- **Not possible in the preview:** the engines cut a face with four corners into two triangles, and the texture packer turns some faces so that they
  share a texture. That can move the cut, and is known only after packing.

**Lights above 1.0 (built for the rooms).** Each engine draws them in its own way: TR4 and TR5 add gray, TombEngine and TRX multiply up to a limit. `LightRules.BrightRoomLight` and
`MaxRoomLight` say which. The shader of the rooms still adds the same gray for all, so `BrightRoomLight` in `TombEditor.Core/Rendering` keeps the light of a face at 1.0 and draws the face
once more on top, which adds the rest.

- **Not exact:** textures with holes in TR4 and TR5, on faces with corners on both sides of 1.0. A plain gray face would fill the holes, so the share of the shader is scaled instead.
- **Left out:** objects with a tint above 1.0 get the old gray. Their light is a product of the tint and the color of each vertex, which only the shader knows. The smallest change there: one more
  value for `Object.hlsl`, the share of gray (0.25, or 0 for the engines that multiply), and `texture * light` in place of `texture * min(light, 1)` when it is 0. With the same value in
  `RoomGeometry.hlsl`, the second face of the rooms could go.

**The lights of the room on objects (built)**, with one switch, "Show room lights on objects". Without it an object gets only its tint and the ambient light of the room.

- **Merged objects:** imported geometry with "Calculate from room lights", and statics that are merged into the room. The compiler bakes their light, and the view takes the same code
  (`ObjectVertexLight`): each such object gets a mesh of its own with the light in the colors of its vertices. `RoomLitObjects` makes the light in the frames, about 4 ms in each, and an object
  keeps its old light until the new one is ready.
- **Not exact:** the portals do not blend these objects, and in the classic engines a vertex of imported geometry at the same place as one of the room or of another object is joined with it
  by the build and takes its light. TR5: the build writes the light of these objects to fields that are not in a TR5 file, so they should be black there; the view shows the light as meant.
- **Moveables, and statics of TombEngine whose mesh is lit by normals:** the game lights these while it runs, each engine in its own way. `LightRules.ObjectLighting` names the class for it
  (`TombLib.Data/LevelData/Lighting/Objects`), `GameVertexLight` makes the light of the vertices, and the rest is as for merged objects. An object is lit again only when it, the ambient
  light or a light that lights it changes. Read in the sources of tomb4, tomb5, TRX and TombEngine:

  | Engine | Lights that count | How |
  |---|---|---|
  | TR1, TR2 (TRX) | the brightest bulb of the room | measured at the center of the object, gray, half strength at half of the outer range, soft around the object |
  | TR3 (TRX) | the last sun and the brightest bulb; every bulb in reach, the brightest too, raises the ambient light | a bulb reaches twice its range; TR3X shows the light of the room, the sun and the brightest bulb at half, as the PlayStation game does (the default of its "Lighting model"), TR3 on the PC in full (the ray of the bulb is cut at 2.0 before that, in both); in both, the bulbs raise the ambient light by half of their strength, without that cut |
  | TR4, TRNG | all of the room that reach the object | for each vertex, as if each mesh stood at the center of the object; a point light counts twice; the cone has a hard edge at the outer angle; from slot 108 (`GAME_PIECE1`) on, spotlights count twice too and point lights also raise the ambient light |
  | TR5 | as TR4 | once for each mesh; the file has no intensity but for shadow bulbs; point lights are soft around the object, the sun has 3/4 |
  | TombEngine | the strongest eight of the room and of the rooms up to two portals away, the sun of the own room only | the intensity counts twice, one light gives 2.0 at most; tint and vertex colors multiply all of it |

  Shadow bulbs take from the ambient light in TR4, TR5 and TombEngine. Fog bulbs give no light. A mesh with vertex colors, a moveable of a classic engine with a tint of its own, and a static
  mesh that is not merged of any other engine than TombEngine get no light of the room lights. An intensity
  above the highest one that the game gets (`LightRules.MaxFileIntensity`: 4.0, and 8.0 for the shadow bulbs of TR5) counts as that one; TombEngine has no limit, and TRX cuts TR3 at 4.0.
- **Not exact for them:** TombEngine lights each pixel, the view each vertex. The first frame of the first animation counts, and Lara is measured 512 units above her position from TR3 to TR5. Light above 2.0
  is cut. The room is the one of the object, not the one that its center is in, and the rooms around are taken unflipped. Left out: the fade over time, water, distance fog, sheen,
  cast shadows and ambient occlusion. The old games TR1 to TR3 were not read (TRX stands for them), and neither was TRNG (tomb4 stands for it).
- **Off by default**, by measurement (processor time, a room of 20 x 20 sectors with 8 lights, a busy machine). With 100 merged statics of 300 vertices a frame took 1.3 ms and not 1.0, and a
  frame while a light is dragged 6.8 ms and not 2.3; the objects followed about 60 frames later. With 1000 of them the light needed more than 500 frames. With 50
  moveables (22500 vertices) a frame took 0.4 to 0.5 ms and not 0.2, and 4.6 to 5.1 ms and not 0.2 while a light is dragged; they followed 3 to 9 frames later.
  To look for changed lights in 1000 rooms in a row with 8 lights each takes 1.4 ms of a frame, and 1.7 ms for TombEngine, which looks into the rooms around too. Faster
  would be: only the vertices that the changed light reaches, as `LitRoomState` does it for rooms, and one draw for all lit objects.

## 12. The gizmo

The switch between the axes of the world and those of the object is built. **Only noted, because both change how it feels for everybody:**

- **The same size on the screen from any distance.** Today it has a fixed size in the level and shrinks with the distance, so it is hard to grab from
  far away. Small to medium: `Size` in `BaseGizmo` and its users, the tolerance of the picking, and the settings for its size, which are
  in units of the level.
- **Moving along two axes at once**, with a small square between two arrows, for example to drag an object over the floor. Medium: new modes in
  `BaseGizmo`, drawing, picking and the snapping for two axes.

## 13. Slide directions and illegal slopes

**Built: the directions.** The arrows of "Draw slide directions" (`SlideDirections` in TombLib.Data) follow the engines and not an estimate.
They are read from the collision that the compiler writes (`RoomSectorShape`), not from the drawn floor:

- **When she slides.** TR3, TR4, TR5, the tomb4.exe under TRNG, and TRX: more than two clicks along X or along Z, each for itself (`TestLaraSlide`,
  `Lara_Col_TestSlide`). Tomb Engine: a plane of 36 degrees or more. TRX and Tomb Engine leave quicksand out.
- **Which way.** All of them choose one of four directions by the steeper axis, and X wins when both are equal. TR3, TR4, TR5 and TRX compare the exact
  tilts in clicks. Tomb Engine rounds them to whole sectors first (`GetSurfaceTilt`), with single precision, so that 5 clicks along X and 6 along Z
  count as alike there.
- **What the level file does to a slope.** The classic level file has each corner in whole clicks, one step for both ends of a diagonal (so a half that
  is drawn flat beside a slope tilts too), and in TR1 and TR2 one slope for the whole sector. A triangle that a diagonal step raises so far that its
  lowest corner is two clicks over the height of the sector is flat for Lara in TR3, TR4, TR5 and TRX. The arrows show all of it.
- **Not proven.** TR1 and TR2 themselves (the rule there is that of TRX and TR3), and that the original TRNG library leaves the function of TR4 as it is.
- Left: a few slopes in a game ([windows-checks.md](windows-checks.md)).

**Open: illegal slopes** (`IllegalSlopes`). They use the same directions, but where she is held up is a rule of the editor's own, with no function of an
engine behind it. It reads the drawn heights, without ghost blocks. **In TR1 and TR2 marks can be missing on folded floors and diagonal steps**: the
direction is that of the one slope that the level file has for the sector, and the drawn corners at that side can show no step where she stops. An
example is a diagonal step with the corners XnZp 768, XpZp 2304, XpZn 0 and XnZn 1536 beside a flat floor at 1280 toward the higher X: she slides
there and stops at a step of 5 clicks. Measured for TR2 against a check of the compiled shapes: in 160 rooms with everything 1102 marks went away with
the new directions, 63 of them where she is held up, and in 200 rooms of whole clicks 1430, 54 of them where she is held up. Marks on places that do
not hold her fell from 1330 to 297 and from 1635 to 303. To be compared with what the engines do when Lara slides against something, diagonal
steps, detached halves and portals included. The other questions about steep floors (`SectorSurface.HasSlope`, `SurfaceTriangle.IsSteep`,
`MovementRules`) still judge the drawn heights, so between two and two and a half clicks they say steep where a classic level file has two clicks.

## Other improvements for level designers

From the open issues and from what is missing next to the ideas above.

**Contained, no dependency:**

- **Direction of an object** (#1290): an arrow for rolling balls and the hinge side of trapdoors. Small.
- **Another object as a reference in the animation editor** (#1295). Medium.
- **Pathfinding boxes in the 3D view** (#884). The generator of the compiler (`PathfindingGenerator`) gives the boxes;
  running it without a compile and the drawing are missing. Medium.

**Starting the game:**

- **Play from here:** start the game at the selected sector. "Build and play" of Tomb Editor already starts TombEngine
  straight in the level (`/level`, `TombLauncher.TryLaunch`); what is missing is the place. A copy of the level compiled
  with Lara at the selected sector needs no change of the engine. Large value for every test of a level. Medium.

**After the refactor of `Room`:**

- **Linked rooms** (#1105): rooms that are always drawn together. Needs the engine too.
- **Moving objects to another room** (#46) and **grouping objects** (#787), as far as item 10 does not cover it.
