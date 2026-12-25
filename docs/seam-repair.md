# Closing seams when a level is compiled

A plan, nothing is built. Its place among the other features is in [geometry-plan.md](geometry-plan.md), step S. It comes from the owner: a box in the options of a room, for people who do not want to align every corner by hand. Read in code only, nothing was tried in a game.

## The problem

A **T-junction** is a corner of one face that lies inside the edge of another face. The long edge does not know the corner. So the light jumps there, and the picture can show a thin crack.

In rooms seen through water it is worst. TR2 and TR4 then move each corner on the screen to the side, by its height on the screen, and TRX has the same effect. The corner in the middle moves away
from the long straight edge, and a gap opens and closes (`tr2main: 3dsystem/3d_gen.cpp`, `tomb4: specific/drawroom.cpp`). Movement of the water itself goes up and down only, in TR4 and in TombEngine,
so it moves a corner along a wall edge and not away from it.

Today the way out is to add a split or to match the heights, and then to texture the wall again.

## What exists

`SeamCheck` (`TombLib.Data/LevelData/Analysis/Seams`) finds every T-junction, inside a room and across its portals: the face, the edge and the heights of the corners on it. That is all that a
repair needs to know. In rooms made of sectors these are always **vertical edges of walls**.

## The setting

- One box in the Room Options panel, beside the others there, for example "Close seams when compiling". **Per room, and off in new and old rooms.** Some builders use a seam on purpose, because the light breaks there.
- It cuts only the faces of that room. The corners of the rooms behind its portals count too. An edge that belongs to the neighbor needs the box in the neighbor.
- The level in the editor does not change: no split is used up, no texture is touched, collision stays the same. Without the box, a level compiles to the same bytes as before.
- A room with the box is left out of the seam warnings and of "Draw seam cracks", except for the faces that could not be repaired.
- The compiler says how many seams it closed, and at which faces it could not.

## How

A wall quad is drawn as two triangles, and the long edge belongs to one of them. That triangle is cut from its opposite corner to each corner on the edge:

- The texture stays exactly where it was, because the new coordinates lie on the same edge of the same triangle. The diagonal of the quad has to stay the same.
- The new corner gets the light of the corner that is already there. So the light no longer jumps. It is what a split made by hand gives, and the wall near the seam can look a little different.
- A corner on the edge costs one more triangle, and a cut quad becomes triangles. Inside a room the corner mostly exists already.

**No second way.** Moving the corner onto the edge was considered. It does not help here, because the corner is on the edge already. Moving it to the end of the edge would change the shape of the room.

**One cut for all.** Divided and sculpted faces need the same cut: the triangle of an edge is cut to each point that lies on it ([geometry-plan.md](geometry-plan.md), section 5). There it happens only where a point was moved away from
the edge. With this box it happens at every point. So write it as one function over triangles that knows nothing of walls, and keep it when the divided faces come.

## What to look out for

| Problem | Answer |
|---|---|
| Each piece shows another part of the texture, so it needs a texture info of its own | Harmless in TombEngine. In the old engines count them and warn near the limit. One room is mostly no problem. |
| Animations by frames | A piece can be animated like the parts of a group texture (`AnimatedTexturePart`), when the piece names the whole frame as its parent area. Each different piece costs one sequence. |
| Scrolling textures and videos | TR4 scrolls whole tiles only, and videos fill a whole face. Leave these faces as they are and name them in the message. In TombEngine scrolling pieces may work, see [freeform-geometry.md](freeform-geometry.md), section 5.4. |
| Decals and paint | They have to be cut like their base ([face-overlays.md](face-overlays.md)). |
| Two-sided faces, flip rooms | Cut both sides alike. A flip room needs a decision: its own box, or the one of its base room. |
| Divided faces and brushes | They can have such corners on any edge, not only on vertical ones. `SeamCheck` has to learn that first. |
| Sculpted rooms with moving water | The water moves each corner by itself, also those that lie exactly on an edge. Such a room should always get the full cut, with or without the box. |
| Walls that stand back to back | When the heights of two sectors cross, a floor edge runs through the middle of a wall ([room-geometry-rework.md](room-geometry-rework.md), trap 8). Harmless while nothing moves. For the full cut in water, the wall has to be cut there first. |

## When

It does not have to wait for the rework of `Room`, `Sector` and `RoomGeometry`. Both compilers already take the faces of a room from one list
(`Compilers/Geometry/RoomGeometryFaces.cs`), so the cut can happen right behind it, in one place. The room setting is one more like "Exclude from pathfinding": room, file, undo, panel, agent command.

- **First:** the box, the cut, the light, the message, still textures and animations by frames. Medium to small.
- **After the rework:** the 3D view shows the closed seams too, because it then uses the same list. Divided faces and brushes.

Tests: each kind of wall with one and with several corners on one and on both edges, across a portal, an animated and a scrolling wall; `SeamCheck` finds nothing in the result; the texture is at the same place at
every point of the wall. In a game: a water room with and without the box, seen from above the water.
