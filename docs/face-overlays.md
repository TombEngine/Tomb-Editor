# Overlays: paint and decals on a face

A plan for later, not for now. It belongs after the refactor of `Room`, `Sector` and `RoomGeometry`. It keeps what the branches `Nickelony/Decals`
(2024) and `Nickelony/Decals-v2` (last changed in September 2025) taught. Everything here comes from reading code; nothing was tried in a game.

An **overlay** is one more texture on a face that already exists, on the same corners. There are two kinds:

| Layer, from below | What it shows | Example |
|---|---|---|
| Base | the texture of the face, as today | rock |
| Paint, at most one | a picture that the editor draws from the strokes of the brush | moss that runs over several walls |
| Decal, at most one | a texture that the user picked, with a blend mode, still or animated | a waterfall that glows over the rock |

So a face has at most three textures, and a waterfall needs no texture of its own for each kind of rock. The data keeps the overlays as a list with
a kind, so a later version could allow more. The editor and the compilers allow one of each kind.

A sign at any place and any size is something else, see "Decals at any place" below.

## Why the animations stopped

Two things meet in the classic compiler:

1. The packer keeps few texture infos by turning the corners of a face until its texture fits an info that exists
   (`Result.Rotation`, `FaceCorners.Turn`). A quad is drawn as the triangles (0,1,2) and (0,2,3), so a face that is turned by one or three corners
   is cut along the **other diagonal**. The two triangles then have slightly different depths than those of the base, and the faces flicker.
2. `Decals-v2` solved that by giving the overlay the turn of the base. But the new way into the packer (`AddTexture` with `forceRotation`) goes
   straight to the list of ordinary textures. It never looks into the lists of the animations, so an animated overlay became a still picture of
   its first frame.

Two smaller faults of the same branch: the back side of a two-sided face is turned like the front side of the base, not like its back side; and
the faces come in the order of a dictionary, so an overlay can come before its base and then has nothing to follow.

## The fix

The turn is not a number to force on the packer but a **condition** for its search: "find a texture info for this face whose turn is one of these".
The condition holds for the ordinary list, for the animations that exist and for a new one.

- **Overlay still, base anything:** use an info with the wanted turn, or make one. At most one more info for that texture and turn.
- **Overlay with frames:** when the animation exists only with the wrong turn, make a second copy of the sequence with every frame turned by the
  same number of corners. It costs as many infos as the sequence has frames, once for each turn that is used, not once for each face.
- **Overlay that scrolls:** TR4 moves the two upper and the two lower corners by their number (`tomb4: AnimateTextures`, `v1`/`v2` and `v3`/`v4`),
  so its order cannot change. Then the overlay decides and the **base** follows. So both textures of a face have to be known before either is packed.
- **Both scroll, a quarter turn apart:** not possible in the old engines. The editor says so when the overlay is applied.

A half turn cuts along the same diagonal, so two turns out of four fit. Whether a half turn is always free of flicker is likely but not
promised by Direct3D; a test level decides whether the condition is "same diagonal" or "same turn".

Levels without overlays compile byte for byte as before, because then there is no condition.

## What the engines do with it

| Engine | Same corners, drawn later | So |
|---|---|---|
| TombEngine | passes the depth test (less or equal); see-through faces are drawn after the solid ones | works; same condition on the turn, texture infos are no concern |
| TR3, TR4, TRNG | less or equal; faces with holes or blending are drawn after the solid ones | works with the condition |
| TR1X, TR2X, TR3X | in the code of December 2026 the depth test is "less" for rooms (`batcher.c`); in July 2025 it was "less or equal" | **open**: try it in today's TRX, see below |

**TRX.** Going by the code alone, today's TRX would leave out a second face at the same depth. Decals may well have been seen working there: older versions accepted the same
depth, and the first branch (`Nickelony/Decals`) moved each decal 8 units off its face, which passes either test. So one test level per game comes first. If the decal is missing, "less or
equal" for room faces in TRX is the small fix.

To pass on to the TRX team, by the owner, once the test level shows it (nothing was reported so far):

- Until August 2025 the old 3D renderer set "less or equal" (`src/libtrx/gfx/3d/3d_renderer.c`, `glDepthFunc(GL_LEQUAL)`).
- Commit d545f0054, "tr2: use tr1 rendering" (5 August 2025, pull request [#3734](https://github.com/LostArtefacts/TRX/pull/3734)), removed that file. Nothing sets the
  test for rooms since then, so OpenGL uses its default, "less". Neither the commit nor the pull request mentions it, so it looks unintended.
- The question to them: can room faces use "less or equal" again? `mesh_batcher/batcher.c` also goes back to "less" by hand after it draws faded objects.
- Not known: which test TR1 used before that commit; its room drawing was rewritten earlier, from March 2025.

A decal needs a texture with holes or a blend mode. A solid one hides its base, and the order of two solid faces is not certain.

### Paint and decal on the same face

The order "base, paint, decal" does **not** come by itself. TombEngine draws the solid faces, then all faces with the blend mode "add", and after
that the faces with soft alpha (`RendererDraw.cpp`, the render passes; `Renderer.h`, `IsSortedBlendMode`). "Subtract", "exclude", "screen" and "lighten"
come before soft alpha too (`RendererSorted.cpp`, `getBlendPriority`). Paint has soft alpha. So a glowing waterfall would be drawn first, and the paint
would cover it.

The way out: **where the base stands still, the compiler mixes base and paint into one solid picture.** Then only the decal is a second face.

- The order is right in every engine, and there is no see-through face to sort for the paint.
- It costs space: the picture needs the size of the base texture to stay as sharp. With 256 x 256 points for each painted sector face, 2000 faces need
  131 MB compressed, against 33 MB for paint of 128 points ([freeform-geometry.md](freeform-geometry.md), section 9.2). So mix only faces that have paint **and** a decal,
  and leave the paint as a face of its own elsewhere.
- Normal maps and other material maps of the base have to be mixed or repeated for that picture too, or the face looks flat.
- Where the base is animated, mixing is not possible. Paint and decal on it together need a small change in TombEngine (faces of one room on the same
  corners in the order of the file). Until then the editor says that the paint covers the decal.

## Where the data lives

The branch put the layer into the key of a face (`FaceLayerInfo`), so every piece of code that asks for a face had to say which layer it means:
35 files changed, many of them only to say "base". It also built a second set of vertices with their own light for each overlay.

Better:

- `SectorFace`, `GetFaceTexture` and the textures of a sector stay as they are and mean the base.
- Overlays are a **list of their own**, empty for nearly every owner: the name of the face, the kind (paint or decal), and the texture or the mask.
- The list belongs to the **owner of the face**: the sector, and later the brush. It does not belong to the room or the level. Copy, paste, turn, mirror, resize,
  split and undo of rooms work on sectors today. A list in the room would have to follow all of them by hand, and each place that is forgotten loses
  overlays or puts them elsewhere.
- The room geometry does not hold overlays. The 3D view and the compilers go over the base faces first and then over the overlays, and an
  overlay takes the corners, the light and the triangles of the face it lies on. It then cannot be out of step with it.

In the `.prj2` the base textures keep their chunk, and overlays get a chunk of their own with a new number. An older editor then opens the level without the
overlays and warns before it saves. The branch wrote **all** textures in a new chunk, so an older editor would have shown the whole level without
textures. The numbers 19 and 20 were used by the branch and stay unused.

## Finer faces: texture one small quad

When a face is divided into cells, the user must be able to texture one single cell, and also the whole face at once. `SectorFace` alone cannot name a
cell, and it should not learn to. A face gets a name of three parts:

| Part | On a sector | On a brush |
|---|---|---|
| Owner | the sector | the brush |
| Side | a `SectorFace` | top, front, ... |
| Cell | the whole side, or one cell | the whole side, or one cell |

- **The whole side has a texture, and single cells may differ from it.** Only the cells that differ are stored. A face that nobody divided is named and
  stored exactly as today.
- Base, paint and decal all use this name. So a decal can lie on one small quad or on the whole side.
- The tools choose: a click textures the cell, and the group tools texture the whole side, as they do with sectors today.

**When the division changes.** On sectors a cell is named by its division, column and row, for example "2 x 2, right, front". This name keeps its meaning
when the face is divided further:

- **Finer:** nothing is lost and nothing changes on screen. The four new cells show their quarter of the picture that was there, until one of them gets its own texture.
- **Coarser:** textures of cells that no longer exist are removed. One undo step brings them back. The cell that takes their place shows the texture
  that belongs to its own name, or that of the whole side.
- On brushes the cells keep the numbers of their strips, see freeform-geometry.md, section 4.2.

## What to take from the branch

- The way it works: a switch in the tool palette, then every texture tool paints the overlay; "invisible" takes the overlay away.
- Outlines around the faces that have an overlay, in face mode only.
- Footstep sounds come from the base.
- No offset: the same corners as the base, drawn later.
- Turning the overlay like the base, as the condition above.

Not to take: the layer in the key of a face, the file format, the second set of vertices.

## Roadblocks

Known problems, with the answer that looks best today. The first five can change the data or the compiler, so settle them before building.

| Problem | Answer |
|---|---|
| Paint would cover a glowing decal in TombEngine | Mix paint and still base into one picture, see above. |
| **A finer base cuts the overlay too.** An overlay must have the same triangles as its base, also when the floor is flat. A waterfall over a side of 4 x 4 cells becomes 16 pieces. | Scrolling pieces should work in TombEngine with a change in our compiler only. Pieces of an animation by frames cost one sequence each until the shader is changed (freeform-geometry.md, 5.3 and 5.4). TR4 scrolls whole tiles only: refuse, with a message. |
| Turned corners flip the diagonal | The condition for the packer, see "The fix". |
| A wall face disappears when heights change, and comes back later | Keep the overlay in the data like the base texture today, and do not draw it. |
| Paint on a wall that gets higher, a sector that is split, a room that is turned | Open (freeform-geometry.md, section 13). Decals only turn and mirror like the base. |
| A cell next to a plain neighbor leaves gaps along the edge | Stitching, detail-geometry.md, section 6. It cuts cells at the border into triangles, so a cell has 3, 4 or more corners. |
| Light is baked in the corners, so finer faces show finer light and a border to plain ones | The switch "keep the light of the plain face" (freeform-geometry.md, section 6). A light map would need the engine. Overlays always use the light of the base. |
| The base is invisible or a portal without a texture | There is nothing to lie on. Keep the overlay, do not draw it, and list it in the level checks. |
| The back side of a two-sided face | The overlay follows; each side needs its own turn in the compiler. |
| Footstep sounds and bump maps | They come from the base. Moss that sounds like moss is a later wish. |
| Old engines have few faces and texture infos | Each decal is one more face (about 2800 in a room). Count it in the statistics and warn before compiling. |
| Tools that go over all textures: replace, remove, find, search untextured, export, agents, clean up | One function that lists every texture of a room with the name of its face and its layer. Tools use it instead of walking over sectors themselves. |
| Copied sectors store the face as one byte | Fine while `SectorFace` does not grow. Overlays and cells get fields of their own. |

## What the refactor must leave behind

The rework of `Room`, `Sector` and `RoomGeometry` builds none of this. It is good enough when each line below is true:

1. A face is described in **one** place by its name, corners, triangles, light and base texture. The 3D view, picking, texturing, export, checks and both
   compilers read this list and do not work it out again.
2. The name has room for an owner that is not a sector and for a cell. Today both are always "sector" and "whole".
3. No code outside the list assumes 3 or 6 corners for each face, or that a face number leads to a sector.
4. Code that needs a real wall or floor (heights, portals, triggers, collision) keeps using `SectorFace` and never sees cells or overlays.
5. "All textures of a room" is one function.
6. A sector is copied, turned, mirrored, saved and undone as a whole, in one place for each. A new list in the sector is then added in these places and nowhere else.
7. The packer takes a condition for the turn, or can get one without changing its callers.
8. Compiled levels, `.prj2` files and speed are the same as before.

How to know that it worked: **decals are the first user of the new list.** Build them right after it. When they need changes in code that has nothing to do with
textures, the list is not finished, and that is the moment to repair it, before brushes and finer faces are built on it.

## Painting and decals at any place

**Painting the world** (freeform-geometry.md, section 9, way (b)) is the paint layer. It needs exactly this list, so decals come first and
painting builds on them.

**Decals at any place** and of any size, such as a sign, cover parts of several faces. The editor has to cut them along the faces, so their triangles are not
those of the base and they would flicker. They need a small distance from the wall or a depth offset in the engine, and are a tool of their own.

## Order of the work

1. The condition in both packers, with tests: still, frames, scrolling, turned, two-sided, triangles. The packers should be cleaned up first, see
   [texture-packing.md](texture-packing.md).
2. The list in the sector, the file, copy and paste, turn, mirror and undo.
3. The 3D view, the switch in the tool palette, the texture tools. Decals can ship here.
4. Textures for single cells, together with the first feature that divides a face.
5. The paint layer, and mixing it with a still base.
6. With step 3: a test level for TR4, TRNG and TombEngine: every turn of a decal on every turn of a base, still and animated. With step 5: paint and a glowing
   decal on the same face.
