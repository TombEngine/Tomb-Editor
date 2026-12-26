# Freeform geometry: brushes, splits, sculpting and painting (design)

Status: design only. Nothing is built, nothing was tried in a game. TombEngine first.

**The plan is [geometry-plan.md](geometry-plan.md).** It decides the order of the work, how sculpting and painting are stored, and how paint
is shown. This document is the design of the brushes, with the facts about textures, light, collision and painting that
the plan rests on.

How to read the marks: "TEN:" is a path inside the `TombEngine` folder of the TombEngine source, version 2.0.2. All
other paths are in this repository. "Not checked" means: assumed, or only read and never seen in a game.

## 0. Summary

- **Brushes are the right idea, halves and quarters of a sector are not.** A brush is a convex shape that stands
  anywhere in a room, at any angle. A quarter sector is then only a small brush, also in the middle of a sector.
- **Splits belong to the brush.** The user places lines on it. A line decides where a quad ends and where the texture
  starts again.
- **The game can already do more than we thought.** TombEngine has "bridges". A bridge box works at any angle and any
  place: Lara stands on it, and the code finds its edges for grabbing at any angle. But it has one size per object
  slot. Brushes of any size need a small engine change.
- **Brushes come after sculpting and painting.** Those two work without an engine change, as Jujumanjiji's experiment has shown
  (section 14). Sculpting stays for looks only.
- **Animated textures are the hardest texture problem, not the number of texture infos.** Scrolling textures look
  solvable in the compiler alone. Animations by frames need a small shader change to be cheap.
- **Painting the world is possible without an engine change**: paint and ground are mixed into one solid picture. Save
  masks, not pictures, so the same work can later feed a real blending shader.

| Decided or recommended |
|---|
| No raised halves or quarters as sector faces |
| Brush = room object, never part of `Sector` or `SectorFace` |
| Split lines per brush axis, shared by all sides |
| One texture per cell, whole tiles |
| Rooms and brushes are never cut automatically |
| Hidden faces are left out by the compiler only, later |
| TombEngine only at first |
| No free dragging of corners, no limit for the number of brushes, masks of 128 points a sector, enemies ignore brushes |

One question is open: does the TombEngine team want the brush collision. The reasons for the last line are in
[geometry-plan.md](geometry-plan.md), section 9.

## 1. Short answer and honest doubts

**Do brushes and sculpting replace halves and quarters?** For building shapes: yes, and they do more. For gameplay: not
fully. A real sector step is known to the whole game. A brush is an object on top of a sector. With collision as a
bridge (section 7), a half-sector step made from a brush compares like this:

| Topic | Real step (sector heights) | Brush as a bridge |
|---|---|---|
| Lara stands, runs, jumps on it | yes | yes |
| Climb up, grab the edge | yes, on the four main directions and diagonals | yes in the code, at any angle |
| Sliding along its side | smooth | worse, the wall logic knows only the sector grid |
| Ladders, monkey swing | yes | no, these are sector flags |
| Enemies plan a path over it | yes | no, they plan with the sector below and may jump up through its side |
| Triggers | all | normal ones yes; pad and antipad no; lava and death floor are ignored on it |
| Footsteps | per texture | sound of the sector below |
| Water surface | portal | not changed by a brush |

So the advice for builders is: big, walkable shapes for enemies stay sectors. Ledges, pillars, stairs, beams, rubble,
turned blocks and small steps become brushes.

**Is it worth it?** Doubt 1: before the engine change, a brush is only for looks, and an imported model can do that
today. The gain is then comfort: no Blender, textures and light from the level. Doubt 2: this is a second geometry
system that somebody must maintain. It must stay small: no cutting, no concave shapes, no collision for sculpting.

**What first?** Divided faces, sculpting and painting, then brushes, and the collision of brushes last. An earlier version
of this design had brushes first. Doubt 1 speaks against that: sculpting is useful from the first day, and brushes are
only fully useful after an engine change. The common core (cells that are textured, lit, picked and compiled) is built
with the divided faces, so brushes get smaller.

## 2. What the user sees

**A brush.** The user picks "Add brush: box, wedge or cylinder" and clicks a floor. A box of one sector stands there.
The gizmo moves, turns and sizes it, as for box volumes today. Snapping is only a help: 512 units, 128 with Shift, 1
with Ctrl (`TombEditor/Gizmo.cs:46-50`). Turning snaps to 45 degrees, to 5 with Shift, and is free with Ctrl, as for
volumes (`:34-40`).

**Splits.** The tool "Split" shows a line under the mouse on a brush side. A click places it. A line runs around the
whole brush, so all sides fit. Lines can be dragged and deleted. "Even tiles" asks for a size, for example 512, and
places all lines at once. This is the usual way.

**Texturing.** In texture mode every cell is one face: click with Brush, fill the side with Fill, rotate and mirror as
on sectors. A new brush takes the selected texture for all sides. A copy (Ctrl+C, Ctrl+V) keeps shape, splits and
textures.

**Sculpting.** The user takes a sculpting tool and drags over a floor, wall or ceiling. The face divides itself, and its
points move. A tint shows where the picture is far from the collision.

**Painting.** The user chooses a paint texture, a radius and a softness, and paints over floors, walls and brushes in
one stroke. The faces below keep their texture.

## 3. What exists today

### Editor

Short paths: "Data/" is `TombLib/TombLib.Data/`, "Compilers/" is `TombLib/TombLib.Compilers/LevelData/Compilers/`.

| What | Where | Meaning here |
|---|---|---|
| 99 face names in one byte | `Data/LevelData/SectorEnums/SectorFace.cs` | must not grow |
| Room mesh, from sectors only | `Data/LevelData/RoomGeometry.cs:73-118` | brushes do not go in here |
| Box volume with size and rotations | `Data/LevelData/Instances/VolumeInstance.cs:60` | the model for a brush |
| Imported models in the room mesh | `Compilers/RoomMeshes/TombEngineRoomMesh.cs`, `AddImportedGeometry` | free faces in a room work |
| Same for the older engines | `Compilers/RoomMeshes/ClassicRoomMesh.cs`, `AddImportedGeometry` | looks only |
| Baked light per corner | `RoomGeometry.cs:1185`, `:1341` | reusable for brushes |
| Undo: position, size, rotation | `TombEditor/Undo.cs:205-277` | works for a brush as it is |
| Copy through the prj2 writer | `TombEditor/ObjectClipboardData.cs:32` | works when a brush can be saved |
| Unknown chunks are skipped | `Data/IO/ChunkReader.cs:74-76` | old editors open the file and warn |
| Check for T-junctions (AG-27) | `docs/agents.md:273` | must learn about subdivided surfaces |

### TombEngine

- A bridge is an item with floor and ceiling height functions. It enters every sector that its turned box touches, also
  in neighbor rooms (TEN: `Objects/Generic/Object/BridgeObject.cpp:213`).
- Five bridge slots are set up: flat and tilt 1 to 4 (TEN: `Objects/Generic/generic_objects.cpp:97-128`).
- **`ID_BRIDGE_CUSTOM` exists, but nothing sets it up.** It is in the list of bridges (TEN: `Specific/level.cpp:81`)
  and in our catalog (`TombLib/TombLib/Catalogs/Engines/TombEngine/Moveables.xml:998`), but it has no functions. Only
  one search for overhangs names it, for steep tilts (TEN: `Game/Lara/lara_overhang.cpp:82`). It looks like a reserved
  place for exactly this. Placing one today may crash (not checked).
- `CollisionMesh` is a class for any triangle mesh with fast ray tests (TEN: `Physics/Objects/CollisionMesh.h`). Camera
  and shots already use it for bridges (TEN: `Game/collision/Los.cpp:334-345`).
- Volumes only trigger events. They have no collision (TEN: `Game/control/volume.h:24`). A builder told us that a Lua
  collection named DEX lets Lara climb turned shapes through volumes. A web search found nothing about it. Not checked.

## 4. Brushes

### 4.1 Data

A brush is one more room object, `BrushInstance`, with position, size and three rotations like a box volume. It holds
one **unchangeable** record:

- the shape: box, wedge, or prism with 3 to 16 sides. All are convex.
- the split lines: a list for each of the three brush axes, as a fraction from 0 to 1.
- the textures: one per side, and one for each cell that differs from its side.
- switches: solid or not, sharp or smooth sides, casts shadow.

Every edit makes a new record. Undo then only keeps the old one. This is simple and cannot miss a field.

Free dragging of corners and edges is not planned. Box, wedge and prism cover most of the wish, and sculpting covers the
rest on sectors. It would stay possible: the shape becomes a list of corners, and the build step refuses a shape that is
not convex.

### 4.2 Splits

**Per axis or per side?** Recommended: per axis. A line at one third of X cuts the top, the bottom, the front and the
back at the same place. All sides fit, so there is no T-junction inside a brush, and nothing has to be stitched. Lines
per side would give fewer faces, but every edge between two sides needs stitching.

A plain box has 6 quads and 24 corners. With 2 x 2 x 2 cells it has 24 and 54, with 4 x 4 x 4 cells 96 and 150, with
8 x 8 x 8 cells 384 and 486.

- For TombEngine these numbers are harmless. For the older engines a room has about 2800 faces.
- A wedge is split along its run and its width only. The two end faces become strips. Height lines would also fit
  without T-junctions, but they cut the slope at odd places and leave pieces with three or five corners.
- The sides of a prism are its columns. It has height lines. Its caps are not split in the first version.
- Fractions mean that lines move with the brush when it is sized. They never fall outside and never get lost. Corner
  positions are rounded to whole units when the mesh is built, so neighbor cells share them exactly.

**Identity of a cell.** The strips between the lines get a small number when they are made. The number never changes
and is never used again in this brush. A cell is (side, strip, strip). This is not an index, so:

- moving a line changes nothing else;
- adding a line cuts one strip in two: the first keeps its number, the second gets a new one and copies the textures;
- removing a line keeps the first strip and drops the second. Undo brings the old record back, with all textures.

### 4.3 Faces and picking

`SectorFace` stays as it is. Code that works with "a face" today takes a room, a sector and a `SectorFace`. A second
kind is needed: (brush, side, strip, strip). Do not squeeze both into one number. Use one small type with two cases,
and let only texturing, picking, selection and search use it. Everything about heights, triggers and portals keeps
`SectorFaceIdentity`.

Picking gives the object in object mode and the cell in texture mode. The fast pick by boxes (`RoomGeometry.cs:1507`)
can be reused per brush.

### 4.4 Geometry and light

- One pure function turns the record into a list of cells: corners, texture, normal, cell name. No dialogs, no room.
- The list is cached per brush. A moved brush does not rebuild the room, only its own list. Then the light runs for it.
- The light function takes a room, a light, a position and a normal (`RoomGeometry.cs:1185`), so it works as it is.
- Hard edges are the default: each side keeps its own normal and light. A prism can be smooth around its sides.
- **A brush casts no shadow at first**, because the light test looks at sectors only (`RoomGeometry.cs:1118`). A test
  against the brushes of the room is a later step. For a convex shape it is short and exact math.

### 4.5 A brush on a floor, and brushes that touch

**On a floor.** This reading of the code is confirmed: a brush shares no edge with the floor. The floor is built from
sectors only and runs on under the brush. There is no hole and no T-junction. So **nothing is cut and nothing is
stitched**. Hammer and Quake cut because their whole world is made of brushes and their compilers need closed volumes.
Here the room is already closed. Cutting the floor would give each floor tile its own shape (more corners, more texture
infos, new T-junctions), change the floor's light each time a brush moves, and mix brush data into sector faces. A
command "subdivide the floor here" can help the light. Cutting could be a manual command later, never automatic.

**Two brushes that touch.** The cases:

| Case | What one sees with nothing removed | What cutting would need |
|---|---|---|
| Two faces cover each other exactly | nothing; each looks into the other brush | drop both faces: easy |
| Small face on a bigger one | the small one is hidden, the rest of the big one looks right | a hole in the big face |
| Brushes that overlap in volume | the inner parts are hidden, outside looks right | full cutting of solid shapes |
| Outer faces in the same plane, side by side | right; a light seam only where the corners differ | nothing |
| Outer faces in the same plane, overlapping | **flicker**, both are drawn at the same depth | cut one of them |

| | (a) remove nothing | (b) compiler leaves out fully hidden faces | (c) full cutting |
|---|---|---|---|
| Math | none | small: same plane, opposite direction, all corners inside | large: clipping of polygons |
| Rounding faults | none | harmless: in doubt the face stays | real holes, thin slivers, T-junctions |
| Texture infos, animation | no change | fewer | many cut pieces (section 5) |
| Gain in TombEngine | - | a little: fewer corners and less light to bake | almost none |
| Gain in older engines | - | useful: room faces are limited | none, more faces |

**Recommended: (a) first, (b) later, (c) never automatically.** Rules for (b):

- Leave out a face only if one single opaque brush side covers it. Not if the covering face is transparent, double
  sided, untextured or invisible.
- Only the compiler does this. The editor data is never cut. Move a brush away and everything is there again.
- Hidden faces do not let light through or block it: the light test does not read faces at all.
- The flicker case is found by a check. The fix is a move: make the brushes touch and not overlap, or move one by 8
  units. An offset of 8 units is safe up to about 64 sectors away (detail-geometry.md, section 8).

**Light across a seam of two brushes.** The baked light depends on position and normal. Two flush sides with a corner
at the same place get the same light there, without stitching. The room mesh today averages the light of all corners at
one place, whatever their direction (`RoomGeometry.cs:1465-1480`). Brushes must average only corners with nearly the
same normal. Where the corners do not match, the light differs a little between them. "Even tiles" on both fixes it.

### 4.6 Rooms, saving, commands, compiling

- **Room borders.** A brush belongs to one room and is lit by it. It may stick out. Then it is cut off when the room is
  seen through a portal, like imported models (not checked in a game). Warn when it leaves the room by more than a few
  units.
- **Room moves and turns.** Brushes follow like other objects. Mirroring needs work: `ObjectInstance.Transform` only
  negates the Y angle. A brush must also swap its sides and reverse its lines. Split and flipped rooms: not checked.
- **Saving.** A new object chunk with child chunks, like the imported geometry (`Data/LevelData/IO/Prj2Writer.cs:968`).
  Old editors skip it and warn before saving. Files without brushes stay the same byte by byte.
- **Undo.** Move, size and turn use the existing step. Shape, splits and textures: one new step with the old record.
- **Agent commands** (per docs/agents.md): `brush.add`, `brush.edit`, `brush.split`, `brush.tile`, `brush.texture`,
  `brush.get`. They call the same functions as the window. They refuse with a clear answer on other engines.
- **TombEngine compiler.** After the room's own faces (`AddOwnFaces` in `Compilers/RoomMeshes/TombEngineRoomMesh.cs`), add the cells with the
  same texture and blend rules. Do not go through the imported geometry code: it compares each corner with all corners
  of the room (`Compilers/Geometry/TombEngineImportedGeometryVertices.cs:50`), which gets slow with many brushes.
- **Statistics and export** must know brushes too.

## 5. Textures, texture infos and animation

### 5.1 A repeat needs a split

A face cannot repeat a texture inside itself. Coordinates outside the picture are refused
(`Data/Utils/Texture.cs:336-358`), because all pictures lie side by side on large pages. So a face must end where the
texture starts again. **The splits are exactly these cuts.**

- **One texture per cell**, as on sectors: no extra texture infos when cells show whole tiles. **First step.**
- **One texture per side that repeats by size**: the same faces, only the editor places the lines. That is the command
  "Even tiles".
- **One texture stretched over many cells**: in TombEngine all pieces share the info of the whole face, see 5.2. In the
  older engines one info per different piece. Only for sculpting.

So **a brush with many splits is cheap as long as each cell shows a whole tile.** Only a cut picture costs more.

### 5.2 Plain textures

- The packers look for a texture info with the same corners, also turned (`TexInfoLookupRules.FindRotation`,
  `Compilers/TexturePacking/TexInfoLookupRules.cs`), and turn the face to fit (`FaceCorners.Turn`). So a turned piece
  shares its info. A **mirrored** piece does not, because turning cannot mirror it.
- TombEngine: there is no limit (`Limits.xml`), and each polygon has its own coordinates in the level file. So the pieces
  of a divided face need **no info of their own**. They keep the number of the info of the whole face, and each corner
  takes its share between the corners of that info when the coordinates are written
  (`Compilers/TombEngine/Rooms.cs`, `PrepareRoomBuckets`). It is proven in a game (section 14).
  It also saves the search for each piece.
- Trap: a face that is textured anew loses its `ParentArea`, unless the texture is a picked part
  (`FaceTexturing.KeepParentAreaOfPart`). A subdivided face must set it when it makes its pieces.

### 5.3 Animation by frames

Today a face that shows a part of a frame gets its own small animation
(`Compilers/TexturePacking/AnimatedTexturePart.cs`). The same piece on another sector shares it, also when it is
turned. A mirrored piece makes a new one. So the cost depends on the number of different pieces, not on the number of
sectors:

| One animated set, stretched over | Sequences | Infos: 4 frames | 8 frames | 16 frames |
|---|---|---|---|---|
| 2 x 2 cells | 4 | 16 | 32 | 64 |
| 4 x 4 cells | 16 | 64 | 128 | 256 |
| 8 x 8 cells | 64 | 256 | 512 | 1024 |

These numbers are for quads that are not mirrored. Bent cells are triangles: count double. Mirrored too: double again.

- TombEngine: no limit is reached, but each sequence is one more small texture and at least one more draw call in each
  room that uses it (one bucket per sequence: `PrepareRoomBuckets` in `Compilers/TombEngine/Rooms.cs`; the draw loop is TEN:
  `Renderer/RendererDraw.cpp:3355-3393`). Three sets at 8x8 are 192 of them. That is bad.
- TRNG: 1024 sequences (`Compilers/TexturePacking/TrngAnimationTables.cs`). The last ones above it stand still, with a
  warning. Sixteen sets at 8x8 use it up, and fewer when pieces are bent or mirrored.

**The fix is a small engine change.** Today the shader ignores the coordinates of an animated polygon. It takes corner
0 to 3 of the current frame (TEN: `Shaders/AnimatedTextures.hlsli:70-109`). That is why pieces need their own
animation. The change: find the place of the corner inside its first frame, and take the same place in the current
frame. The function already gets all it needs: the coordinates, the number of the first frame, and all frames. So:

- one function in one shader file, and one mark per corner that says "piece". The packed effects field has free bits
  above the corner number (TEN: `Renderer/RendererEnums.h:87`). Old faces keep the old path and look the same.
- the mark can be found while loading, so the level format may stay (not checked).
- our compiler puts a piece into the sequence of its whole frame. All pieces then share **one** sequence and **one**
  draw call. Turning no longer matters. Size: small in the engine, medium in our compiler.

### 5.4 Scrolling textures and videos

`AnimatedTexturePart.Find` skips both (`AnimatedTexturePart.cs`, the loop over the sets). A cut water face would stand
still. But the engine is different here from what we expected:

- For scrolling, the shader **keeps** the polygon's own coordinates and moves them per pixel, wrapping at the border of
  the picture (TEN: `Shaders/AnimatedTextures.hlsli:21-47` and `:101-109`).
- The compiler gives a scrolling set with one frame a picture of exactly its own size
  (`TombEngineAtlasBuilder.BuildAnimationAtlas`).

So a piece with its own coordinates inside that picture should scroll correctly **without an engine change**. Only our
compiler must put the piece into the sequence of the whole frame, and keep that frame first in the list. A sequence of
its own would be wrong: each piece would scroll inside itself. Read in code, not tried in a game.

Videos fill a whole face by design (TEN: `Renderer/RendererDraw.cpp:4022-4033`). Refuse to subdivide them.

### 5.5 Rules

1. Brush cells show whole tiles by default. These animate like any sector face, with no extra cost.
2. Until 5.4 is built: subdividing a scrolling face is refused, with a message. The face stays whole.
3. Until 5.3 is built: a face with frames may be subdivided to 2x2 or 4x4, not 8x8. The editor shows the extra count.
4. Free cuts make more different pieces than even ones. So: lines snap to whole texture pixels when a side shows a
   stretched picture, "Even tiles" is the main tool, and the statistics show "extra texture infos" and "extra
   animations".
5. **Older engines**: limits are 1800 (TR1), 2000 (TR2), 4000 (TR3) and 32767 (TR4, TR5) texture infos and 2800 faces
   per room. One sector picture in 8x8 pieces is 64 infos; 29 such pictures fill TR1. Recommended: nothing at first. If
   wanted later: brushes for looks, whole tiles only, counted **before** compiling. No subdivided surfaces.

## 6. Light

**How the light works.** The editor bakes the light into the corners. The picture between them is a straight mix.
TombEngine adds light per pixel only for moving lights, for example flares and gunfire (TEN:
`Renderer/RendererFrame.cpp:937`). So the lamps of the level are only as fine as the corners.

**What finer faces change.** A lamp above the middle of a sector with a short range does not reach the four corners. A
plain floor stays dark there. A subdivided floor shows the light pool. That is the worst case: two equal sectors side
by side look different. With large, soft lights the difference is small.

What limits it:

- On the border to a plain neighbor the points take the light of that edge ([geometry-plan.md](geometry-plan.md),
  section 5). So along the border the light is the same on both sides. There is no hard step, but the change happens
  within one cell.
- The light of the plain corners can be mixed over all inner points. Then a divided sector looks like its neighbor.
  Cheap and safe. It is shown during a stroke. It stays the way out if the finer light
  looks wrong in a game.

**Around a pillar.** A plain floor does not know the pillar. The options:

| Option | Result | Cost |
|---|---|---|
| SSAO in TombEngine | dark line where faces meet, always correct | none; but game and player can turn it off |
| Brush casts baked shadow | right only if the floor has corners near the pillar | small math, needs a finer floor |
| "Darken where a brush touches" at bake | on a plain floor the whole sector gets dark | only useful with 4x4 or finer |
| Paint a contact shadow | best picture, any shape, plain floor stays | needs painting (section 9) |

Recommended: rely on SSAO first (its strength was not judged in a game). Then let brushes cast shadow. Do not add the
"darken" option. The paint tool can do it better later.

**Bake time.** It grows with the number of corners. An 8x8 surface has 81 points instead of 4. The largest known room
took up to 1650 ms for light. Unchanged light is kept today, so only the changed
surface is new work. Bake at the end of a stroke, not while the mouse moves.

## 7. Collision in TombEngine

### 7.1 Without any engine change: what works

**Yes, a brush can reach the game as a bridge, but only in fixed sizes.** The box of a bridge comes from the frames of
its slot: the collision mesh from frame 0 of animation 0 (TEN: `BridgeObject.cpp:155`), heights and ledges from the
frame that is shown (TEN: `Math/Objects/GameBoundingBox.cpp`, the constructor from an item). There are five usable
slots, and an item has no size in the level file (TEN: `Specific/level.cpp:226-262`). So one level can have one flat
size and one size for each tilt.

- `Moveable:SetScale` in Lua does not help: it changes only the picture, not the box.
- An untested idea: a flat bridge with several frames, one per size, and a script that picks the frame. Heights and
  ledges would follow the frame. Camera and shots would not, because they use the collision mesh.

What the code does for such a box:

- Height: the point is turned into the box by the Y angle, then tested (TEN: `Game/collision/floordata.cpp:762-812`).
  0, 10 and 45 degrees are all the same to it. Pitch and roll are ignored.
- Ledges: the search for the nearest ledge takes the turned box and uses its real side planes (TEN:
  `Game/collision/collide_room.cpp:767-1059`). So the edge of a box turned by 10 degrees gives a ledge at 10 degrees.
  Lara must look at it within 40 degrees (TEN: `Game/Lara/lara.h:9`).
- Pushing back from a side: `FindGridShift` gives 0 when both points are in the same sector (TEN:
  `collide_room.cpp:79-82`). Lara is stopped, but not placed exactly before the side. This is the weak point.

Other ways without an engine change:

- **Static mesh with a box.** It is pushed out correctly at any angle (TEN: `Game/collision/collide_item.cpp:952`). But
  Lara cannot stand on it in a dry room, and touching it blocks grabbing (`HitStatic`, TEN:
  `Game/Lara/lara_tests.cpp:283`, `:559`). Good for thin posts only.
- **Volume and Lua.** A volume has no collision, and a script that moves Lara fights with her own movement.
- **By hand.** The builder places a brush for looks and puts bridges or ghost blocks inside. Works today.

### 7.2 Three levels

| | No engine change (fixed box) | Small change (shape from the level) | Large change |
|---|---|---|---|
| Any size and shape | no, one size per slot | yes, convex | yes, any mesh |
| Standing, jumping onto | yes | yes | yes |
| Slopes | tilt 1 to 4 clicks per sector | any; slides over 36 degrees | yes |
| Running into the side | stops; may sink in a little | clean, if the push uses the side planes | clean |
| Climb up, grab at 0, 45, 10 degrees | yes in the code | yes | yes, also curved edges |
| Moving along the edge, corners | edge yes, corners not sure | same | yes, with attractors |
| Ladders, monkey swing | no | no | possible |
| Camera, shots | yes | yes | yes |
| Enemies | walk by the sector; may jump up on it | same | needs new path data |
| Pushables on top | flat top: tolerated | same | - |
| Footsteps | sector below | a material per brush is easy | yes |

**Small change.** Set up `ID_BRIDGE_CUSTOM`: the level holds a list of convex meshes, and each brush item points to
one. Five places need it:

1. the collision mesh of the bridge comes from the level and not from the animation (`BridgeObject.cpp:128-180`);
2. floor and ceiling height by a vertical ray on that mesh. The engine's own comment asks for it: "TODO: Try querying
   collision mesh instead." (`floordata.cpp:758`);
3. the floor normal, which is a list of fixed tilts today (`Game/collision/Point.cpp:469-503`);
4. the side planes in the ledge search (`collide_room.cpp:767-1059`);
5. the push away from a side with these planes instead of the sector grid (`collide_room.cpp:585-682`).

This changes the level format, so a solid brush needs a game with the new engine version.

**Large change.** Attractors (grab lines, started in the engine but commented out: TEN:
`Objects/Generic/Object/BridgeObject.h`) and mesh collision for Lara. This is the engine team's own project. Do not
wait for it, and do not plan on it.

**Smallest useful first step:** no code at all. Build a test level with the flat bridge at 0, 45 and 10 degrees, in the
middle of a sector and across a room border. Try all rows of the table. This tells if "brush as a bridge" feels good
enough. If it does not, only looks and the large change remain.

**Older engines and TRX.** Bridges there have fixed heights by code, and some know only sector borders. TRX has one
file for them with several fixes for wrong heights and invisible walls. Collision for brushes is not realistic there.
Looks only, and only if someone asks (section 5.5). TRX could get more later, but that is TRX work.

## 8. Sculpting and brushes

How sculpting is stored, built and stitched is in [geometry-plan.md](geometry-plan.md), sections 3 to 5. Animated faces need the rules of
section 5.5.

**Do brush sides and sector faces share one "subdivided surface"?** Yes: the record of a face (`SurfaceDetail`: division,
moved points, textures of cells, paint) and the builder that makes triangles from it. What differs is small:

| | Sector face | Brush side |
|---|---|---|
| Lines | even: 2, 4 or 8, walls also more rows | free, set by the user |
| Texture | one picture over all cells; single cells may differ | one tile per cell; single cells may differ |
| Edge | stitched to the neighbor | must stay flat, or the brush opens |
| Name of a cell | division, column, row | stored strip numbers |

[face-overlays.md](face-overlays.md) says how a cell is named and what happens to its texture when the division changes. Sculpting of
brush sides is possible with inner points only. Do it only if people ask. Collision stays the plain brush.

**A brush on a sculpted floor.** Lara stands on the flat collision, not on the hills. A brush should stand on the
collision height too, or go a little into the ground. Do not make brushes follow the hills.

## 9. Painting the world

A modified Tomb Editor paints a second texture freely over the level (section 14). It uses way (b), and mixes the ground
into the picture. These are all ways that exist.

**The trick in plain words.** Every painted surface gets its own small picture that says how strong the paint is at
each point. The stroke is a ball in the 3D world. For each small point of each touched surface, the editor asks "is
this point inside the ball?" and writes the result. No texture needs to fit to its neighbor, because the question is
asked in the world and not in the picture. That is why it runs over corners and walls "like it is nothing". It is not a
decal.

### 9.1 The ways

| | (a) ready tiles | (b) made pictures | (c) corner weights | (d) mask and shader | (e) decals |
|---|---|---|---|---|---|
| How | 2nd face, alpha tile | 2nd face, own picture | alpha per corner | mixes 2-4 textures | box projects a picture |
| Detail | as the tile | 64 to 256 points a sector | very blurry | sharp, soft border | sharp, but small |
| Engine change | none | none | small | large | large |
| Texture memory | low | high, see 9.2 | low | low | low |
| Over an animated face | yes | yes | yes | yes | not today |
| Sectors, brushes, sculpted | yes | yes | only good when sculpted | yes | yes |
| Old engines | no alpha blending | no | no | no | no |

Why (a) and (b) work today: a face on the same corners, drawn later, does not flicker (detail-geometry.md, section 8).
A picture with soft alpha makes the compiler choose alpha blending by itself (`BlendModeOf` in `Compilers/RoomMeshes/TombEngineRoomTextures.cs`).
The base face keeps its texture info and its animation. Things to know:

- Each painted face goes into the list of transparent faces, which the engine sorts in every frame (TEN:
  `Renderer/RendererSorted.cpp:500-540`). Hundreds in view are probably fine, many thousands not (not measured).
- Two painted faces on one base face have no safe order. Mix all paint into **one** picture per face, with the same
  corners and the same diagonal as the base.
- A decal lies above the paint, but a glowing one would be drawn below it. See [face-overlays.md](face-overlays.md),
  "Paint and decal on the same face".
- The painted picture has no normal map or other material maps. On a base with strong relief it can look flat.
- For (c): the engine sets the alpha of each room corner to 1 (TEN: `Renderer/RendererCompatibility.cpp:480`), and the
  level file has no such value. So a format change is needed for a blurry result. Not worth it alone.
- For (d): a room corner has one pair of coordinates today (TEN: `Renderer/Graphics/Vertices/Vertex.h`). A second pair
  is needed. The materials offer a type, four free values and normal, height, roughness and similar maps, for **one**
  texture (TEN: `Specific/Structures/MaterialData.h`). Nothing there mixes two materials. The types are default,
  reflective and sky reflective (TEN: `Shaders/Materials.hlsli:8-10`).
- (b) has two forms: a transparent face above the ground, or **one solid picture with the ground mixed in**. The points
  about sorting, order and relief above count for the first form only.
- (a) and the first form of (b) are overlays. How to store them, and why animated ones stood still in an earlier try, is in
  [face-overlays.md](face-overlays.md).
- For (e): the engine's decals are bullet holes and burn marks: at most 48, dark spots made by math, without a picture
  (TEN: `Game/effects/Decal.h:14`, `Shaders/Rooms.hlsl:151-179`). The editor could project a sign or a crack and cut it
  to the faces. That is a nice separate tool, not painting.

### 9.2 Numbers for (b)

A page has 4096 x 4096 points. Compressed it needs 16 MB, uncompressed 64 MB, and a third more with smaller copies for
distance. Compression is off by default (`Data/LevelData/LevelSettings.cs:247`).

| Points per sector face | Faces on a page (about) | 2000 painted faces, compressed | uncompressed |
|---|---|---|---|
| 64 x 64 | 3800 | 8 MB | 33 MB |
| 128 x 128 | 960 | 33 MB | 131 MB |
| 256 x 256 | 225 | 131 MB | 524 MB |

These are the pictures alone. Every page also has a normal map, which doubles the memory. Numbers with it, for the solid
form, are in [geometry-plan.md](geometry-plan.md), section 7. In (d) the textures stay sharp at any size and only the border of the paint is
soft.

### 9.3 Decision

- **First step: (b) as one solid picture**, and a transparent face only where the ground is animated. **The mask is saved
  and not the picture.** Reasons, sizes and memory are in [geometry-plan.md](geometry-plan.md), section 7.
- **Best end state: (d)** with the same saved masks. The user loses nothing when the engine learns it.
- **Saving.** Masks are mostly empty or full, so they compress well. Strokes would be smaller, but the result would change
  with each change of the brush code or the geometry. Pictures are the largest and cannot move to (d).
- **Undo.** Masks are never changed, only replaced. A stroke keeps the old ones. 50 touched faces need less than 1 MB.
- **When a wall gets higher** the mask stretches with it, and the paint texture keeps its size.

## 10. Shared groundwork

The rework of `Room`, `Sector` and `RoomGeometry` is designed in [room-geometry-rework.md](room-geometry-rework.md). Two things there matter for
brushes: a face list whose names can lead to something else than a sector, and one clean path in both compilers for
faces that do not come from a sector. Imported models can move there later.

**Must not be done:** new values in `SectorFace`, free geometry inside `Sector`, a general "mesh editor", partial rebuild of
rooms, a new geometry library, empty interfaces for later features.

## 11. Steps

The order of all features is in [geometry-plan.md](geometry-plan.md), section 10. Brushes are the steps F5 to F7 there. In more detail:

| Step | What | Tests | Size |
|---|---|---|---|
| before | Test level with today's bridges, turned. Answers the main question of section 7, no code | in a game | small |
| F5 | Box for looks, one texture per side | build function, `.prj2` round trip, mirror, undo; an old level compiles to the same bytes | large |
| F5 | Splits, texture per cell, "Even tiles" | strip numbers and textures survive add, move, remove and undo; no T-junction inside a brush | medium |
| F6 | Wedge, prism, baked shadow, flicker check; then recesses and hidden faces | the cases of section 4.5; in doubt a face stays | medium |
| F7 | Collision: engine change and level data | compiled shapes against the brush, and an engine test level | large, two teams |

The scrolling pieces of section 5.4 come with the divided faces (F2). The change of the shader for frames (5.3) and the mask shader
(9.1, d) are in F7 and do not depend on the collision.

## 12. Risks, tests in a game, questions

### Risks

- **Brushes stay for looks** if the engine team does not want their collision. Builders then place bridges by hand.
- **Lara at turned sides**: sinking in, snapping to the top, sliding badly. Only a game can tell.
- **Two ways to build one thing.** New users may build whole levels from brushes, without enemy paths.

### Test levels

1. Flat bridge at 0, 10 and 45 degrees: stand, run against each side, jump on, grab each edge, move along it and around
   the corner, camera behind it, shoot at and over it.
2. The same across two sectors, across a room border, and half in water.
3. Tilt bridges, turned: walk up, slide, grab the high edge.
4. An enemy, a pushable, a pad trigger and lava at a bridge.
5. A small lamp over a plain and a subdivided floor, side by side; an imported pillar with SSAO on and off.
6. Two flush and two overlapping coplanar models, to see the flicker.
7. A scrolling texture on faces that show only a part of it, after a hand-made change in the compiler.
8. 2000 transparent faces over a floor, to measure the drawing time.

### Questions that are settled

| Question | Answer |
|---|---|
| Is a brush for looks only useful enough to ship before collision? | Yes, if the window says "for looks only". |
| Which shapes first? | Box. Then wedge and prism. No free corners. |
| Is it fine that enemies ignore brushes? | Yes, and the guide says it. |
| Do older engines get brushes? | Not now. Refuse with a clear message. |
| Is paint at 128 points per sector good enough? | The masks have 128. The picture is as sharp as the ground, up to 256. |

### Questions for the TombEngine team

| Question | Recommended answer |
|---|---|
| Is `ID_BRIDGE_CUSTOM` reserved for shapes from the level? | Use it for that. |
| May the level file get a list of convex collision meshes? | Yes, one new block and a new version number. |
| Will bridges push Lara with their real side planes? | Yes, it also helps today's turned bridges. |
| Will an animated polygon keep its own coordinates inside the frame? | Yes, with a mark, so old levels look the same. |
| Would a mask shader with 2 to 4 materials be welcome? | Later, after the first paint step shows the need. |

## 13. Look at again before building

Not decided on purpose:

- **The test level with turned bridges.** If they feel bad, sections 1 and 7 must be written again.
- **Light around pillars and at finer faces**: look at test 5.
- **The level with solid subdivided floors** that the owner has seen (detail-geometry.md, owner notes). Which engine
  version was it? It could change what is possible.
- **The DEX scripts.** If someone has them, read how they do it.
- **Splits per axis.** Try it with real builders. If the many cells on the other sides annoy them, look again at lines
  per side with stitched edges.
- **A loop cut like Ctrl+R in Blender.** On a brush it is what a split line is: one line around the whole shape. For sectors it is only an idea: each
  face is subdivided on its own, so walls do not follow a floor by themselves, and a loop cut could be a guide that divides the faces it runs through. A cut
  through a whole room gets heavy quickly.
- **Fractions or units for lines.** Fractions stretch the tiles when a brush grows. Maybe builders want the tiles to
  keep their size and get more of them.
- **Animation**: did scrolling pieces really work without the engine? Is the shader change accepted?
- **Hidden faces**: count them in a real level. If few, do not leave them out at all.
- **Overlap of brushes and moving things**: doors, pushables and flipped rooms beside brushes were not looked at.
- **Paint on a brush that gets a new line**: the mask belongs to the whole side, so it should not notice. Check it.
- **Export, import, undo and copy** of rooms with many brushes and masks: what is written, and how much memory.
- **Names in the window.** "Brush" already means the paint tool and the object brush. The new object needs another word
  in the window, for example "Shape" or "Block".

## 14. The test version of Jujumanjiji

Jujumanjiji tried sculpting, recesses and painting in a test version of Tomb Editor 2.0.2 for TombEngine, and allows us to learn from it. It was an
experiment and never released. It showed two things that are better than what we had planned:

- A piece of a divided face keeps the texture info of the whole face and takes its share when the coordinates are written (section 5.2).
- The coats of paint are mixed with the ground into one solid picture, which replaces the texture. So nothing has to be sorted.

It also showed that both work without a change of the engine, while Lara stands on the sectors. What we take and what we do differently is in
[geometry-plan.md](geometry-plan.md), section 2.

**Credit.** Every commit that uses this code, or an idea from it, names the author as a co-author, also when it is written from scratch after reading.
The line is in [geometry-plan.md](geometry-plan.md), section 11.
