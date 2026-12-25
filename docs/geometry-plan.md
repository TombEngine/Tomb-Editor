# The geometry plan: rooms, sectors, sculpting, painting, decals and brushes

**On hold (owner, 2026-12-25):** everything built on the rework (closing seams, decals, divided faces, sculpting, painting, brushes) is off the queue and has no date. The plan stays as
it is for the day they come back. The rework itself comes before the speed work now.

The one plan for two things that belong together: the rework of `Room`, `Sector` and `RoomGeometry`, and the features that are built on it. Nothing is built yet. The other
documents hold the details and are linked where they are needed. Where one of them says something else, this plan counts.

Much of it was learned from the editor of **Jujumanjiji**, who tried sculpting, recesses and texture painting in a test version of Tomb Editor 2.0.2 for TombEngine. See
[Credit](#11-credit).

## 1. For the owner, in one page

**Which approach is better, ours or theirs?** Each is better in one half.

- **Theirs is better as a proof and in the use.** It works in a game, without a change of the engine. Our order "brushes first, sculpting much later" was wrong, and so was our
  limit to floors and ceilings.
- **Ours is better as a foundation.** Their sculpting is tied to the exact height of each point. Raise a floor by one click, and the hills on it are gone. Turn a room, and they
  stay behind. That is fine for one builder who knows it, and not for an editor that everybody uses.

**The answer: their features and their way to paint, on our foundation.** One idea carries all of it:

> **A face owns its looks.** Texture, decal, paint and sculpted points belong to the face, as the texture does today. They go where the texture goes: up and down with the floor,
> along when the room is turned, copied, cut or joined. The sector below them stays what Lara stands on.

**What comes from the other editor**

- Sculpting of floors, ceilings **and walls**, in all directions, over the border from one face to the next.
- Painting that is mixed into one solid picture when the level is compiled. It cannot flicker and needs no sorting.
- The trick by which a divided face costs no extra texture infos in TombEngine.
- The tools: raise, lower, smooth, flatten, noise, moving points, a soft edge, the real shape as a wire.

**What does not come**

- The way it is stored, and the second copy of the room geometry.
- Doors and openings that only look like ones, bevels, welding, and the editing of texture coordinates by hand. Recesses come later and in a simpler form (section 6).
- The window with 16 modes. Ours has five sculpting tools and three sliders.

**The order**

1. What is planned already: the speed work, and the end of `Editor.cs`.
2. The rework, in steps that nobody sees ([room-geometry-rework.md](room-geometry-rework.md)).
3. Decals. They are the smallest feature and show whether the rework is good.
4. Divided faces, then sculpting, then painting. All three without a change of the engine.
5. Brushes, then recesses.
6. Last, because the engine must change: collision of brushes, and a real blending shader.

"Close seams when compiling" stands alone and can come at any time.

**What is decided**

| Question | Decision |
|---|---|
| Sculpting and painting before brushes? | **Yes.** Both are proven and need no engine change. A brush without collision is only for looks, and an imported model can do that today. |
| Lara stands on the sector and not on the sculpted shape. Is a clear warning in the 3D view enough? | **Yes.** The engine (2.0.2) knows only two planes for each floor. The tint shows where feet would sink in or float, and one button fits the sector to the shape. If the engine learns more one day, nothing in the plan stands in the way. |
| Doors for looks, bevels and texture coordinates by hand? | **Left out.** Brushes make better doors and frames. It can be looked at again when builders miss something. |
| Open levels of the other editor? | **No.** It was an experiment that was never released, so there are none. |

## 2. The comparison

"Theirs" is an experiment of one builder, so gaps in it are no surprise. The column says what its code does, read and not run. "Proven" means that its author's pictures show it in the game.

| Part | Theirs | We take | We do differently, and why |
|---|---|---|---|
| **Storage of points** | in the sector, with the position of the point as the key, height included | the sector as the owner | The key is a name inside the face (section 4). With the height in the key, one raised corner loses a quarter of the points of that sector, a raised floor half of them, and lowering the ceiling half |
| **Mesh** | the room geometry is built twice, and the compiler works the grid out a third time | the plain shape is kept beside the drawn one, for collision and as a wire | One type and one builder with two results. The compiler reads the same list as the 3D view, so both always show the same |
| **Stitching** | none. A divided face beside a plain one leaves open edges | nothing | One stitching step, which also closes the seams of plain rooms |
| **Division** | one number for the sector: 2, 4 or 8 for all its faces | the three sizes | Each face has its own, and walls count columns and rows apart. A sector often needs one fine wall and a plain floor |
| **Recesses** | panels with frame, bevel, depth and an own point list for each | the wish for niches with straight sides | A box sunk into a face, made with the code of the brushes (section 6) |
| **Painting** | masks of 128 x 128 per coat, mixed into one solid picture per face. **Proven** | the mixing, the masks, the stroke as a ball in the world | The picture is as sharp as the texture below it, material maps are mixed too, the masks are compressed, and animated ground works in another way (section 7) |
| **Compiling** | pieces keep the texture info of the whole face. **Proven** | exactly this. **It is better than what we had planned** | Also for scrolling textures, which they do not divide |
| **Picking** | boxes over blocks of triangles | ours does the same already | A hit names the face and the cell, so all texture and height tools go on working |
| **Tools** | about 16 modes, soft edge, one press of the mouse is one undo step | the good ones, see section 8 | Five instead of 16. A face divides itself at the first stroke |
| **Undo** | copies the whole room for each stroke | one stroke is one step | Only the touched faces are kept, because the data of a face is never changed, only replaced |
| **Interface** | one crowded window | the plain shape as a wire | The tools sit in the existing tool palette |
| **Turning, mirroring, copying** | copied with the sector, but **not turned or mirrored** | - | Turned and mirrored like the texture |
| **Rooms behind a portal** | nothing. Shared edges come apart | - | Edges at portals are stitched with the faces of the other room |
| **Light** | the light of the plain corners, spread over the points | this, while the mouse button is down | Afterwards each point gets its own light |
| **Statistics** | count the plain room only | - | Count what is compiled |

## 3. The foundation

```
Room
 |- Properties, Objects, Sectors[x, z]          stored
 |
 |- Plain    the faces of the sectors            what is solid: heights, checks, portals
 |- Drawn    Plain + details + stitching         what is seen: 3D view, picking, textures, light,
 |                                               exports, statistics, both compilers
 |- RoomLight, RoomPicker, DefaultTextures       see room-geometry-rework.md
```

**Two results, one type, one builder.** `Plain` is the list of faces of today. `Drawn` adds the divided faces, the moved points and the stitching. When neither the room nor the
rooms behind its portals have details, `Drawn` **is** the same object as `Plain`. So a level without new features costs nothing and compiles to the same bytes.

The rework builds the type and `Plain`, and gives each reader the right name to ask for. `Drawn` comes with the divided faces.

**Why not one of the other ways?**

| Way | Good | Why not |
|---|---|---|
| A visual mesh beside the normal one (theirs) | the old code stays untouched, it works soon | The shape is worked out in three places. Every reader has to choose by itself, and some forget it: their statistics count too little |
| One list with more triangles (our older design) | only one thing exists | Portals, slope checks and height tools need the plain shape. They would have to find it between the triangles |
| **Two results of one builder** | each reader says once which of the two it needs | The wrong choice is possible. So the names say what they are, and the rework decides for each reader |

**Who sees what**

| Reader | Sees |
|---|---|
| 3D view, picking, texture tools, exports, statistics, light, compilers | `Drawn` |
| Collision, floor data, pathfinding, triggers, height tools, slope checks, portals, 2D map | the sectors, or `Plain` |
| Seam check | `Drawn`, also across portals |
| Shadows of the baked light | the sectors, as today. The test starts at the place where the point was before it was moved. A point below the floor would be dark otherwise |
| Engines without details (from the engine spec) | `Plain` only |

Each drawn corner remembers **where it was before it was moved**. The shadow test, the seams and the effects at portals and water surfaces (`PositionOnPortalFast` in the
TombEngine compiler) need that place.

### The owner of the looks

```csharp
// Part of the content of a sector. Copied, turned, mirrored, saved and undone as one thing.
public sealed class SectorLooks
{
    // SectorFace  -> TextureArea      as today, in the order in which they were set (this order decides the compiled bytes)
    // SectorFace  -> Decal            added by step F1
    // SurfaceName -> SurfaceDetail    added by step F2
}

// The whole floor of a sector, the second half of a diagonal step, the same for the ceiling, or one wall face.
public readonly record struct SurfaceName(...);

// Never changed, only replaced. Undo keeps the old one.
public sealed record SurfaceDetail
{
    int Columns, Rows;                       // walls count them apart
    ImmutableArray<PointOffset> Offsets;     // three shorts for each point, in the axes of the room; empty when nothing was moved
    ImmutableArray<CellTexture> Cells;       // only the cells that differ from the face
    ImmutableArray<PaintCoat> Paint;         // texture, size, mask
}
```

- The rework builds `SectorLooks` with the textures only. Each feature adds its field, and the field test of the rework names every place that must know it.
- `SectorFace` keeps its numbers and learns nothing of cells.
- **Floors and ceilings have one grid over the whole square, not one for each triangle.** The two triangles of a floor change when a corner is raised or the split is turned. The
  square does not. Only the second half of a diagonal step has a grid of its own, because it has its own heights.
- The sides of a brush use the same `SurfaceDetail` and the same builder. That is why sculpting, painting and cells are written once.

## 4. Where a moved point lives, and what happens to it

This is the heart of the plan. **A point is named by its place inside its face, never by its height.**

- On a wall: column from left to right, row from bottom to top. Both are shares of the face.
- On a floor or ceiling: column and row in the square of the sector.
- What is stored is how far the point was moved, in units: up to one sector in each direction.

**Points that lie at one place always move as one.** The builder brings all points with the same place before moving together and takes the mean of what is stored for them. So a
face can never come apart from its neighbor, whatever is stored. The tools write the same value to all of them.

**Other ways that were weighed**

| Key | Result |
|---|---|
| Position with height (theirs) | Simple, and two faces share a point by themselves. Lost at every change of a height. Old points stay in the file and come back when the old height does |
| One grid for the room | No shared points at all. But each tool that resizes, splits, joins, turns or copies rooms has to learn it |
| Face and grid number alone, without the common place | Edges open as soon as two faces disagree |
| **Name inside the face, brought together when building** | Follows the sector through all tools. The cost is the bringing together, which is done anyway to share light |

**Checked with a test program on the real faces of `RoomGeometry`**, 4 x 4 cells on each face of a sector, 400 rooms. How many of the points are still found after an edit:

| Edit | Key with the height | Name in the face |
|---|---|---|
| Floor raised by one click | 50 % | 80 % |
| One corner raised | 74 % | 90 % |
| Split direction of the floor turned | 94 % | 100 % |
| Ceiling lowered | 51 % | 75 % |
| A split of a wall moved | 98 % | 100 % |

What the name does not find are walls that did not exist before the edit, so nothing was lost there. What the key with the height finds are the faces that did not move.

### What happens at each operation

"Moves along" means: the shape stays on the face, at its new place. Texture, decal and paint of a face share one fate, and it is the fate of its texture today.

| Operation | Sculpted points | Paint |
|---|---|---|
| Raise, lower, smooth, flatten, move a corner | moves along | moves along |
| Turn the split direction, flat floor becomes sloped | kept, one grid for both triangles | kept |
| Diagonal step made or removed | kept. The second half starts with a copy | kept, same |
| Heights of a half changed, halves that cross | moves along. The wall between them is cut at the crossing | moves along |
| Wall grows or shrinks | stretches with the wall, the depth of the bumps stays | the mask stretches with the wall. The paint **texture** keeps its size |
| New split in a wall | the part that keeps its name keeps its shape, the new part is plain | same |
| Wall vanishes, because the neighbor was raised | kept while the level is open, comes back with the wall. **Dropped when saved**, like its texture today | same |
| Portal over a sculpted floor or wall | the face vanishes and is kept in the same way. The edge around the hole is stitched with the other room | same |
| Portal removed | comes back | comes back |
| Resize, crop, split and join rooms | moves along with its sector | same |
| Move a room to another neighbor | kept. New shared edges are matched once, when the portal is made | kept |
| Rotate, mirror | turned and mirrored, points and directions | mask turned and mirrored |
| Copy and paste sectors | copied. Where two edges meet they become one | copied |
| Flip room made | copied with the room. A stroke on an edge at a portal writes to both versions | copied. Afterwards each version has its own |
| Triggers, sector flags, climbing, ghost blocks | no effect | no effect |
| Texture the face again | kept | kept. The paint lies above it |
| Divide finer | kept, new points lie between the old ones | kept |
| Divide coarser | points that no longer exist are dropped, undo brings them back | kept |
| Change to an engine without details | kept in the level, **not drawn and not compiled**, with a message that lists the rooms | same |
| Undo, redo | the old records are put back in every touched room | same |
| Save with an older editor | **lost**, the older editor warns first | same |

**The five hardest cases**

| Case | What happens | Known from |
|---|---|---|
| Diagonal steps with halves that cross | Two walls stand back to back in one plane, and the edge of a floor runs through the middle of a wall. The wall must be cut there **before** it is divided. Without that, 9 to 20 % of the test rooms had a gap | tested, 600 rooms |
| Ghost block under a sculpted floor | Nothing changes for the eye. The tint compares the drawn shape with the ghost block, because Lara stands on it | read |
| Portal in the middle of a sculpted floor | The floor of that sector vanishes. The points at the edge of the hole also lie on walls of the room below, so both rooms must know them | the method tested with two rooms side by side, a floor portal not |
| Two flipped rooms | The edge at a portal is the same in both versions or it opens after the flip. The builder looks at both versions of the neighbor and at its own other version | thought through, not tested |
| A wall disappears because the neighbor was raised | It keeps its name while the level is open. The points of the floor above are no longer shared and move alone | tested as an edit after sculpting |

**How it was checked.** 1,200 random rooms, half of them with diagonal steps, heights of their own, crossings and wall splits. Faces with different divisions side by side, soft
strokes with noise in all directions, and in every second room edits after the sculpting. Result: no room with a gap, and no edge further than 0.001 units from its points. 400
rooms, turned and mirrored with the real code (`Level.TransformRooms`): all 846,337 points where they belong. Not checked: anything in a game.

## 5. Walls, shared edges and T-junctions

One step at the end of `Drawn`, in this order:

1. Cut a wall where the floor or ceiling in front of it runs through its middle.
2. Place the points of all divided faces. Points at one place become one.
3. A corner of a **plain** face that lies on the edge of a sculpted one goes along with this edge.
4. When a point has left the straight edge of a neighbor, cut the triangle of that edge from its opposite corner to the point. Repeat until nothing is left.

**Light at such an edge.** A point that is still on the edge of a plain face takes the light of this edge, between its two corners. When the edge was cut, both faces have the
point and share its light. So the light never jumps at a border.

The neighbor of a sculpted face so gets a few more triangles, while its texture and its data stay as they are. About one triangle in eight came from this step in the test rooms.
This replaces the older rule "the edge takes the lower resolution", which would have kept all edges stiff.

**Seam repair is the same code.** With "Close seams when compiling" ([seam-repair.md](seam-repair.md)), step 4 cuts at every point on an edge and not only at moved ones. In rooms
with moving water a detailed room should always be treated so, because the water effect moves each corner by itself.

**Across portals.** The builder of a room also looks at the faces of the other room that touch the common border, with their details, and stitches its own faces to them. It
builds only its own. Tested with 600 test rooms that were cut in two along a line, as two rooms meet at a portal: no gap. With each half built alone, every pair had one. So:

- Building has two rounds: `Plain` of all rooms, then `Drawn`. A change near a portal builds the neighbor again, as the height tools do today.
- A stroke writes a shared point in every room that has it, also in flip rooms.
- When a portal is made, or sectors are pasted beside one, the points on the border are matched once.
- **What is left:** where three or more rooms meet in one corner, the builder of each room sees only its own neighbors. There the rooms agree because the tools wrote the same
  value, and not by construction. The seam check reports a corner that does not agree.

## 6. Recesses, bevels, doors, loop cuts

They exist in the other editor partly because it has no brushes. What a builder wants, and how it is made here:

| The builder wants | How | Kind |
|---|---|---|
| Rock, dents, uneven ground, a worn edge | sculpting | point offsets |
| A soft niche in a wall | sculpting, pushed in | point offsets |
| A niche with straight sides, a window without a view | **recess** | a third, small thing |
| A panel, frame, pillar, beam or step that stands out | brush | object |
| A door that can be walked through | a portal or split sectors, with brushes as its frame | exists |
| A door that only looks like one | a recess with a brush, or a texture | - |
| A bevel | a narrow wedge brush, or sculpting. No tool at first | - |
| A loop cut | on a brush it is a split line. On sectors: "divide", which can later be offered for a row of walls at once | tool |
| Welding two points | not needed, points at one place are one point | - |
| Moving texture coordinates by hand | not at first. Cells take textures of their own | - |

**A recess** is a box that is sunk into one face: place, size, depth and one texture for the sides and the back. The face gets a rectangular hole. The five inner faces come from
the function that builds the sides of a box brush, turned inside out. It is stored in the `SurfaceDetail` of its face, so it follows section 4. It cannot be harmful for Lara: she
stops at the wall before it. A face has either a recess or sculpted points, not both. It comes after brushes, and it may turn out that nobody asks for it, because four brushes
around a hole do the same.

## 7. Textures: divided faces, animation, decals, painting

### Texture infos and animated ground, the short answers

| Question | Answer |
|---|---|
| Does a divided or sculpted face need more texture infos? | **No, in TombEngine.** Each piece keeps the info of the whole face and only takes its own part of the picture, when the coordinates are written (`PrepareRoomBuckets`). The other editor does this, and it works in the game |
| Scrolling textures (water, lava) on divided faces? | **Yes, no extra cost.** The shader moves the own coordinates of each piece, so all pieces belong to one sequence. Read in the shader, must be tried in a game first |
| Textures with frames? | Each different piece needs a sequence: 4 at 2 x 2, 16 at 4 x 4 for one animation, **no matter how many faces use it**. 8 x 8 is refused for them. A small change in a shader of the engine would make them free ([freeform-geometry.md](freeform-geometry.md), section 5.3) |
| Videos? | Fill a whole face. They are not divided |
| The other engines? | They get no divided faces at first. Decals are planned for them too and count as faces |

### Decals

One more texture on a face, on the same corners, drawn later. The design stays as it is in [face-overlays.md](face-overlays.md). They work with animations, and they are the first
test of the rework.

### Painting

Each coat of paint is a texture and a **mask**, a small gray picture that says how strong the paint is at each point. The stroke is a ball in the world, so it runs over corners,
walls and room borders. Three ways to show it:

| | One solid picture (theirs) | A second face with a soft picture (our older plan) | Strength in the corners |
|---|---|---|---|
| Proven in a game | **yes** | no | no |
| Engine change | none | none | needed, small |
| Border of the paint | soft, 128 points a sector | the same | very soft, only as fine as the cells |
| The texture below | mixed in, so the picture must be as large as it | untouched and sharp | untouched |
| Animated ground | impossible, the animation stops | works | works |
| Sorting | none, it is a solid face | each face is sorted in each frame, and a glowing decal is drawn below the paint | - |
| Material and normal maps | must be mixed too | those of the ground shine through | - |
| Texture memory | a picture per painted face | a picture per painted face | none |

**Decision: one solid picture where the ground stands still, a second soft face where it is animated.** What is saved is the same for both: the masks and the names of the
textures, never the picture. A blending shader of the engine can use these masks later, and the builder has to change nothing.

What we do better than the original:

- **Size.** The picture gets the size of the ground texture, at least 128 and at most 256 points. Theirs is always 128, so a sharp ground gets blurry.
- **Smooth reading** of both textures instead of the nearest point.
- **Material maps** (normal, roughness and the others) are mixed with the same mask.
- **The paint texture lies in the world**, one tile a sector, and not in the face. So it runs on over splits and sector borders.
- A floor that is covered completely needs no picture. It simply gets the paint texture.

**The cost in memory.** Pages of 4096 points, 8 points of border, counted with the packer of the compiler. Each page has a picture and a normal map. "Compressed" includes the
smaller copies for distance.

| Points per face | 500 painted faces | 5,000 painted faces |
|---|---|---|
| 64 | 1 page, 43 MB | 2 pages, 85 MB |
| 128 | 1 page, 43 MB | 7 pages, 299 MB |
| 256 | 3 pages, 128 MB | 23 pages, 981 MB |

Without compression, which is the setting of a new level today, it is 128 MB for each page: 7 pages are 896 MB. So the statistics show the number and the memory of painted
pictures, and the editor suggests compression above two pages. 5,000 faces are a level in which nearly everything is painted. Paths and dirt need a few hundred.

- **Shape of the picture:** 128 points for each sector of length, so a high wall gets a higher mask and picture. The two triangles of a floor share one picture, and cells with
  textures of their own are mixed in.
- **Paint on a sculpted face:** the stroke meets the points where they are seen. The paint texture is laid out by the places before the points were moved, so it does not slide
  when somebody sculpts afterwards.
- **Several coats:** up to three on a face. All are mixed into the one picture, so more coats cost nothing in the game.
- **Borders and smaller copies:** the border of 8 points around each picture is made from its own edge, as for all textures. Two painted neighbors meet without a line, because
  both read the paint at the same place in the world.
- **See-through ground** (holes, glass): the picture keeps the holes. Paint on a face that adds light is refused.
- **Decal above paint:** the order is right by itself, because the painted face is solid.
- **In the file:** a mask of 128 x 128 is 16 KB, and 3 to 9 KB packed. 500 faces with one coat are 1.5 to 4.5 MB. The `.prj2` is not packed as a whole, so the masks have to be.

## 8. Tools and interface

- **Sculpt** is a group in the tool palette of the geometry mode: raise and lower, smooth, flatten, noise, move points. Three sliders: radius, strength, soft edge. No key changes
  its meaning.
- **A face divides itself at the first stroke**, into 4 x 4. Beginners never have to learn about divisions. "Divide" (2, 4, 8, plain again) is there for those who want it.
- "Move points" selects points or a rectangle of points, and the usual gizmo moves them. A corner of the sector moves only for the eye. A hint says that the height tools move the
  real corner.
- **The plain shape is shown as a wire** while a sculpting tool is active.
- **Paint** is a switch beside the texture tools: ground, decal, paint. The texture window chooses the paint, as always. An eraser, radius, strength and soft edge.
- A stroke is one undo step.

**Collision: what Lara stands on**

| Feature | Lara stands on | What the user sees and is told |
|---|---|---|
| Sculpting | the sector | A tint from a quarter of a click on. Advice: up to there nobody notices. Above it, "Fit sector to shape" or split the sector |
| Sculpted walls | the plain wall | Bumps into the room can cover Lara's arm or the camera. The same tint |
| Recess, paint, decal | the plain face | No tint, nothing can go wrong |
| Brush, first version | nothing, she walks through | The window says "for looks only", and the level check lists brushes on the walkable floor. Advice: ghost blocks for simple shapes, or a bridge |
| Brush, after the engine change | the brush | Enemies plan with the sector below, and the guide says so |

A quarter of a click (64 units) is a guess that a game must confirm.

**Undo with several authors, and agent commands.** A change is a list of places (room, sector, surface) with the old and the new record. That list is what a new undo library
wants to know, and what a command answers. So each stroke is a function "room, stroke -> new records" in TombLib that the mouse and the commands share: `detail.divide`,
`detail.sculpt`, `detail.set`, `paint.stroke`, `decal.set`, `brush.*`. Texture tools go through one function that lists all textures of a room with face, cell and layer.

## 9. Brushes

The design of [freeform-geometry.md](freeform-geometry.md) stays: an object in the room, unchangeable shape, split lines per axis, nothing is cut by itself. Changes after what we
learned:

- **They come after sculpting and painting**, and their sides use `SurfaceDetail` and the common builder. The first version is smaller through that.
- **The first shape is the box only**, with splits, textures per cell, decals and paint. Wedge and prism follow. Free dragging of corners is not planned: the wedge and the prism
  cover the wishes that we know.
- Brushes are not stitched to sectors. Two brushes that touch get the same corners by snapping.
- The faces of a brush have their own light and never change the light of the walls beside them.

**The questions that were open**

| Question | Answer |
|---|---|
| Size of the stored masks | **128 points a sector.** Works in the other editor, and packed they are small |
| How large and how many brushes | **No limit in the data.** The statistics count their faces like all others, and the level check warns |
| Free dragging of single corners | **No.** Sculpting covers it for sectors, wedge and prism for brushes |
| Finer light beside plain sectors | **Settled by the tools:** a soft edge ends the shape before the border, and the border has the same light on both sides. If it still looks wrong in a game, the light of the plain corners is spread over the points, which the other editor does |
| Enemies on brushes | **They ignore them.** Large walkable shapes stay sectors |
| Older engines | **Decals only.** A later step may give them brushes for looks |
| Does the TombEngine team want collision for brushes | **Still open.** Ask when the first version is in use and builders miss it. Nothing before it depends on the answer |

**Views from the sides, as in Hammer** (idea of the owner, 2026-12-25; no date, nothing decided). A recommendation for the day brushes exist:

- **Make shapes as in Hammer, look around as in Blender.** Drawing a box on a grid and pulling its sides fits an editor of sectors. Editing single points,
  edges and faces of free meshes stays in Blender, whose models can be imported.
- **First, straight views in the one 3D view:** top, front and side without perspective, with a grid and wires. It needs a camera without perspective,
  since there is only a perspective one, and picking and gizmo in it. It helps to align objects even without brushes. Medium.
- **Then, if builders miss it, several views at once.** `Panel3D` is one control with one camera and a renderer of its own. More of them need shared
  buffers on the graphics card, one selection and one drag over all views, and a layout with panels. Large; easier once each mouse tool is a class of its own.

## 10. The work in steps

Sizes compare the steps with each other. Every step can be merged alone, and every feature is useful if it is the last one.

### The rework

The details are in [room-geometry-rework.md](room-geometry-rework.md). After every step levels compile to the same bytes. Users see nothing.

| Step | Contains | How it is tested | Size |
|---|---|---|---|
| R0 | Stored results: faces, light, compiled levels, times. The test that names every field of a sector | is the test | medium |
| R1 | One method for the walls of all directions | R0, wall tests | small |
| R2 | Light and picking leave `RoomGeometry` | R0 | small |
| R3 | The face list with names. **Each reader says whether it needs `Plain` or `Drawn`**, which are still the same | R0, after each group of readers | large |
| R4 | Default textures as a step of its own | R0, undo of a new room | small |
| R5 | `SectorLooks` and one way to copy, turn and compare a sector | field test, turn a room four times | medium |
| R6 | The other parts leave `Room`. A pull request of its own, no feature needs it | R0 | medium |

In a game: a few real levels before and after, and a look at painting on walls and ceilings in the editor.

### The features

| Step | Contains | How it is tested | To try in a game | What a user gets | Size |
|---|---|---|---|---|---|
| **S** Seams | The cut of section 5, behind the face list of the compilers. Box in the level settings, for all rooms. Needs no rework | `SeamCheck` finds nothing in the result | water room with and without | no cracks in water rooms | medium |
| **F1** Decals | Second texture, the condition for both packers, file, tools | every turn of a decal on every turn of a face, still, frames, scrolling | one level per game, also TRX | a waterfall over any rock | medium |
| **F2** Divided faces | `SurfaceDetail`, `Drawn`, stitching also across portals, texture for one cell, pieces that share a texture info, scrolling pieces, file, clipboard, statistics. In three parts: data and file, mesh, textures for cells | the random rooms of section 4 become a test in the repository. All operations of the table | scrolling water on 4 x 4, light beside a plain floor | a floor in 4, 16 or 64 parts, each with its own texture | large |
| **F3** Sculpting | The five tools, points at portals and in flip rooms, fast redraw during a stroke, light per point, tint, wire, "Fit sector to shape", commands | strokes over sectors, rooms and portals leave no seam. Undo in two rooms | walk over hills of 32, 64 and 128 units, hills in a water room, camera at a bumpy wall, a point pushed out of the box of its room (is it still drawn?) | natural ground and rock without Blender | large |
| **F4** Painting | Masks, brush, preview, mixed picture with material maps, soft face on animated ground | a stroke over an edge fits on both sides, picture from mask, page count | paint over a border of two rooms, on a floor with normal map, under a glowing decal, on scrolling ground | paths, moss, dirt with soft borders | large |
| **F5** Box brush | The object, gizmo, splits, texture per cell, light, paint and decals on its sides, compiled for looks | file, mirror, undo, no seam inside a brush | flicker where brushes touch | pillars, steps, beams without Blender | large |
| **F6** More shapes | Wedge, prism, shadow of brushes, then recesses | as F5 | light beside a pillar | ramps, columns, niches | medium |
| **F7** With the engine | Three independent things: collision of brushes, frames on divided faces, blending shader with the saved masks | with the TombEngine team | all of it | playable brushes, cheaper animation, sharp paint | large each |

Attractors ([attractors.md](attractors.md)) and visibility groups ([feature-proposals.md](feature-proposals.md), item 10) do not depend on this order. Both get easier after R3.

**The file.** Each feature adds chunks inside the sector chunk, with numbers that are free there (13 to 15 and from 21 on, because 19 and 20 were used by an old branch). They are
written only when they are used, so an old level stays the same file. An older editor skips them, warns, and loses them when it saves. The masks are packed. No change of the
reader or the writer beyond that: the size of a sector chunk may already grow as large as it needs. Brushes are an object chunk.

**Speed.** With the test program, not optimized. The plain build of the large room takes 7 to 11 ms.

| Room, every face divided | 2 x 2 | 4 x 4 | 8 x 8 |
|---|---|---|---|
| 12 x 12 sectors | 13 ms, 5,000 triangles | 21 ms, 19,000 | 78 ms, 73,000 |
| 32 x 32 sectors | 25 ms, 37,000 | 108 ms, 147,000 | 598 ms, 585,000 |

- During a stroke only the places of points change, not the triangles, except at the first touch of an edge. So the stroke moves points in the existing buffer. The full build and
  the light come when the button is released.
- The light is the slow part. It grows with the points, and a large room already takes over a second without details. Release starts the calculation in the background, and the
  spread light stays until it is done. This is why the speed work comes first.
- Memory of the points is small: 690 KB for the large room at 4 x 4.
- Compiling: divided faces add polygons but no searches for texture infos. Painted faces add one picture each, which goes past the search because no other face can share it.

## 11. Credit

**Jujumanjiji** wrote the test version that this plan learned from. It was an experiment and never released. From there come sculpting on all faces, the mixed paint picture, the shared texture info of divided faces, recesses,
and the proof that all of this needs no change of the engine. The author allows the use.

Every commit that uses this code or follows it, also when it was written from scratch after reading, ends with:

```
Co-Authored-By: Jujumanjiji <22884756+Jujumanjiji@users.noreply.github.com>
```

The first feature that uses or follows this work also adds the name **Jujumanjiji**, in the alphabetical order of the lists, to:

- the "Code" line of the About window that all four tools share (`TombLib/TombLib.WPF/Features/About/AboutWindow.xaml`),
- "Thanks to" in `README.md`,
- the patch notes of that feature in `Installer/Changes.txt`.

## 12. Risks, and what would change the plan

| Risk | How it is kept small | What would change the plan |
|---|---|---|
| Corners where three or more rooms meet open after an edit | the tools write to all, the seam check reports | If it happens often: a common edge list for the level, instead of points in each face |
| Collision and looks drift apart, levels feel bad | tint, "Fit sector to shape", small first strength | If players sink in all the time: a limit for floors, not for walls |
| Scrolling pieces do not work in the game | tried before F2 is built on it, by changing a compiled level | Then faces that scroll stay whole, as in the other editor |
| Painted levels need too much texture memory | statistics, compression, full tiles need no picture | If 256 points are too much in real levels: 128 for all, or the blending shader earlier |
| Mixed pictures look flat or different beside unpainted faces | material maps are mixed too, one test floor half painted | Then the soft second face for faces with strong maps |
| Bumps show the border of a texture tile | cells of a face share one tile, so there is no border inside | - |
| The wrong list is read (`Plain` or `Drawn`) | names, the decision once in R3, a test room with details for all readers in F2 | If mistakes go on: `Plain` is hidden inside the classes that need it |
| Decals need changes outside the texture code | they are the test | Repair the face list before F2 |
| Two ways to build one thing: sculpting and brushes | the table of section 6 goes into the guide | If F3 covers the wishes, brushes shrink to box and wedge |
| Levels with much detail are slow on weak computers | triangles in the statistics | A warning for a room, as with other limits |

**What is only read and never tried in a game:** scrolling pieces, the mixing of material maps, everything about light beside plain sectors. The first of these is a small
experiment and should come before F2.
