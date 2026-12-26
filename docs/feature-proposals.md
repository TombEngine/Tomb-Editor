# Feature proposals

Ideas that are not built yet, with their design. The ideas come from the owner and from level designers. The facts were checked against the code of this repository
and the `develop` branch of TombEngine (`6e77ecb`) on 2026-12-22. When each one comes is in [work-plan.md](work-plan.md), and only there. An idea that is
built leaves this page, except 4 and 5, which say how the data is stored; [change-list.md](change-list.md) then says what it does. The numbers stay as they were, since other documents name them.

Sizes: **small** is one contained change, **medium** touches several areas or needs a new file format field, **large** needs
phases and a design that the owner approves first.

## Summary

| # | Idea | Size | State |
|---|---|---|---|
| 1 | Fast lighting in large rooms | - | built |
| 2 | Export of animations and whole models from WadTool | medium | in work; the import fault is repaired |
| 3 | A panel with the problems of the level | medium | open |
| 4, 5 | Ghost blocks on diagonal walls, and with a diagonal of their own | - | built |
| 6 | Fog in the 3D view | medium | open |
| 7 | Animated textures in the 3D view | medium | planned |
| 8 | Position key frames for every mesh | medium here, small in the engine | waits for TombEngine |
| 9 | Rebuilding only a part of the room geometry | large | not worth it now |
| 10 | Hide and show objects, one by one or as a named group | small, then medium | open, with two questions |
| 11 | Lights in the 3D view as the engine shows them | medium | planned |
| 12 | The gizmo: world and local axes, size on the screen, two axes | small to medium | the first part is planned |
| 13 | Slide directions and illegal slopes as each engine has them | small to medium | open |
| 14 | Playing a level out of sight and without sound, for agents | small in the engine, medium in a library | scoped, open |

## 2. Export of animations and models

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

Classic engines treat bulbs differently (TR4 ignores the color).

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
- Agents get the groups as commands: list, create, add, remove, show and hide.

**Questions for the owner:** should rooms go into the groups too, as Hammer does with everything in the map? And does the state
"hidden" belong in the level, or only to the computer of the person who hid it?

## 11. Lights in the 3D view as the engine shows them

Only the preview changes, never the compiled level. What the engines do, with the places in their sources, is in [light-of-the-3d-view.md](engine-checks/light-of-the-3d-view.md).
In this order:

**The fade of the light at portals (built).** The light of a room never reaches the next room, in the 3D view and in the game. But the compilers blend the colors of the corners that two rooms
share at a portal (`PortalShadeMatcher`), so the game fades from one room to the other. The blend is 3/4 of the room with the lower number and 1/4 of the other one, not a mean; it stays,
because a change would alter existing levels, and the lighting mode of the 3D view shows the same.

- `PortalLight` (`TombLib.Compilers/LevelData/Compilers/Lighting`) makes the vertices where rooms meet as the compiler does and runs its matcher over them. The colors of the room itself
  (`RoomGeometry.VertexColors`) stay as they are, or the compiler would blend twice.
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

**The lights of the room on objects**, with one switch, "Show room lights on objects". Today an object gets only its tint and the ambient light of the room.

- **Built:** imported geometry with "Calculate from room lights", and statics that are merged into the room. The compiler bakes their light, and the view takes the same code
  (`ObjectVertexLight`): each such object gets a mesh of its own with the light in the colors of its vertices. `RoomLitObjects` makes the light in the frames, about 4 ms in each, and an object
  keeps its old light until the new one is ready.
- **Not exact:** the portals do not blend these objects, and in the classic engines a vertex of imported geometry at the same place as one of the room or of another object is joined with it
  by the build and takes its light. TR5: the build writes the light of these objects to fields that are not in a TR5 file, so they should be black there; the view shows the light as meant.
- **Next:** moveables, and statics of TombEngine whose mesh is lit by normals. Each engine picks the lights in its own way: TR4 takes all of the room, TombEngine the strongest eight nearby, TRX
  the brightest one in TR1 and TR2 and the sun with the brightest bulb in TR3. Other statics of TR4 get no light of the room.
- **Off by default**, by measurement (processor time, a room of 20 x 20 sectors with 8 lights, a busy machine). With 100 merged statics of 300 vertices a frame took 1.3 ms and not 1.0, and a
  frame while a light is dragged 6.8 ms and not 2.3; the objects followed about 60 frames later. With 1000 of them the light needed more than 500 frames. Faster
  would be: only the vertices that the changed light reaches, as `LitRoomState` does it for rooms, and one draw for all lit objects.

## 12. The gizmo

**World and local axes in Tomb Editor.** A switch: the arrows follow the world, or the object as it is turned. While something is dragged, the change is shown beside the gizmo. WadTool gets both
first; the same code (`BaseGizmo`) then serves Tomb Editor.

**Only noted, because both change how it feels for everybody:**

- **The same size on the screen from any distance.** Today it has a fixed size in the level and shrinks with the distance, so it is hard to grab from
  far away. Small to medium: `Size` in `BaseGizmo` and its users, the tolerance of the picking, and the settings for its size, which are
  in units of the level.
- **Moving along two axes at once**, with a small square between two arrows, for example to drag an object over the floor. Medium: new modes in
  `BaseGizmo`, drawing, picking and the snapping for two axes.

## 13. Slide directions and illegal slopes

The arrows of "Draw slide directions" and the tint of "Draw illegal slopes" are to follow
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

## 14. Playing a level out of sight and without sound

Scope only, nothing is built. An agent that plays a level should take neither the screen, the keyboard nor the speakers of the user. There are
three places where this can live.

**In the engine (the best place).** A start option such as `/background`: the window stays hidden and the game makes its sounds without playing
them. It is the same on every system, needs no trick of the system, and nothing has to be put back after a crash.

- Tomb Engine opens its window and reads its input through SDL 3 and has parts for Windows, Linux and macOS, so a hidden window is one flag. It
  draws with DirectX 11 only, so it does not run on the other two without a layer such as Wine yet. Besides the flag it needs: the volume of the
  whole output at 0 (`EnableSound` off is wrong, the sound functions then return at once and no trigger of a sound can be checked), no pause and
  no locked input for a window that never has the focus (`HandleWindowFocusLost`), and pictures of a window that is not shown (untried). The
  decision is the engine team's.
- TRX has `--headless`: no window, no sound, the log names each music track, on all three systems. It works only together with `--test-replay`, a
  file of recorded keys. A replay can hold expectations as well. Whether an agent can write such a file by hand is untried.

**In a library of the Toolkit**, for games that cannot be changed (TRNG and the original engines). It is general: "run a program out of sight,
silent, and end it with me". The packages `Nickelony.Toolkit.Subprocess` and `.Windows` already start programs and end them with their parent, so
it would be a small package beside them, which says per system what it can do.

| System | Out of sight | Silent |
|---|---|---|
| Windows | A desktop of its own (tried in more than 60 runs with Tomb Engine 2.0.2) | The mute of its audio session (tried) |
| Linux | A display of its own (Xvfb; the window tests of this repository run that way) | A sound output that goes nowhere, set for this program alone (untried) |
| macOS | No public way found | From 14.2 through an audio tap, which asks the user for the right to record sound (read, untried) |

The games that would need it exist for Windows only.

**In the hands of the agent**, with a guide and scripts. Works now on Windows, changes no program, and the agent can adapt it to its system.

**Recommendation:** the guide now; the option in Tomb Engine when its team agrees, and `level.play` then only passes it on; the library only
when agents often play TRNG levels. "Play from here" and "A picture from the game for agents" below gain from the same option.

## Other improvements for level designers

From the open issues and from what is missing next to the ideas above.

**Contained, no dependency:**

- **Direction of an object** (#1290): an arrow for rolling balls and the hinge side of trapdoors. Small.
- In work with item 2: importing only the frames of an animation (#662), and resizing a model in WadTool (#917).
- **Another object as a reference in the animation editor** (#1295). Medium.
- **Pathfinding boxes in the 3D view** (#884). The preview data exists for agents (`pathfinding.map`); the drawing is missing. Medium.

**Starting the game:**

- **Play from here:** start the game at the selected sector. "Build and play" of Tomb Editor and `level.play` already start TombEngine
  straight in the level (`/level`, `TombLauncher.TryLaunch`); what is missing is the place. A copy of the level compiled with Lara at the
  selected sector needs no change of the engine. Large value for every test of a level. Medium.
- **A picture from the game for agents:** start the compiled level, put the camera at a place and answer the picture. An agent did this with a
  script of its own in a copy of the game, because no picture of the editor shows the light, the fog and the sky as the player sees them.
  It needs a place to start from (the item above), a small script that sets the camera, and a way for the game to write a picture and end.
  Medium; the last part is a question for Tomb Engine.

**After the refactor of `Room`:**

- **Linked rooms** (#1105): rooms that are always drawn together. Needs the engine too.
- **Moving objects to another room** (#46) and **grouping objects** (#787), as far as item 10 does not cover it.
