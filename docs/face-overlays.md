# Overlays: a second texture on a face

A plan for later, not for now. It belongs after the refactor of `Room`, `Sector` and `RoomGeometry`. It keeps what the branches `Nickelony/Decals`
(2024) and `Nickelony/Decals-v2` (last changed in September 2025) taught. Everything here comes from reading code; nothing was tried in a game.

An **overlay** is a second texture on a face that already exists, on the same corners. A **decal** in the sense of a sign at any place and any
size is something else, see the end.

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
| TR1X, TR2X, TR3X | the depth test is "less" and nothing sets another one for rooms (`batcher.c`) | the overlay would probably not show; needs a small change in TRX |

An overlay needs a texture with holes or a blend mode. A solid one hides its base, and the order of two solid faces is not certain.

## Where the data lives

The branch put the layer into the key of a face (`FaceLayerInfo`), so every piece of code that asks for a face had to say which layer it means:
35 files changed, many of them only to say "base". It also built a second set of vertices with their own light for each overlay.

Better:

- `SectorFace`, `GetFaceTexture` and the list of face textures stay as they are and mean the base.
- Overlays are a **list of their own**, empty for nearly every sector: face, texture, and later more than one per face, in order.
- The list belongs to the **sector**, not to the room or the level. Copy, paste, turn, mirror, resize, split and undo of rooms work on
  sectors today. A list in the room would have to follow all of them by hand, and each place that is forgotten loses overlays or puts them elsewhere.
- The room geometry does not hold overlays. The 3D view and the compilers go over the base faces first and then over the overlays, and an
  overlay takes the corners, the light and the diagonal of the face it lies on. It then cannot be out of step with it.
- With one common face list that knows the owner of a face ([freeform-geometry.md](freeform-geometry.md), section 10), an overlay
  names a face of that list. Brushes and sculpted floors get overlays without more work.

In the `.prj2` the base textures keep their chunk, and overlays get a chunk of their own with a new number. An older editor then opens the level without the
overlays. The branch wrote **all** textures in a new chunk, so an older editor would have shown the whole level without textures. The numbers 19 and 20
were used by the branch and stay unused.

## What to take from the branch

- The way it works: a switch in the tool palette, then every texture tool paints the overlay; "invisible" takes the overlay away.
- Outlines around the faces that have an overlay, in face mode only.
- Footstep sounds come from the base.
- No offset: the same corners as the base, drawn later.
- Turning the overlay like the base, as the condition above.

Not to take: the layer in the key of a face, the file format, the second set of vertices.

## Painting and real decals

- **Painting the world** (freeform-geometry.md, section 9, way (b)) is an overlay whose picture the editor draws. It needs exactly this list, so overlays
  come first and painting builds on them.
- **A decal at any place and size** covers parts of several faces. The editor has to cut it along them, so its triangles are not those of
  the base and it would flicker. It needs a small distance from the wall or a depth offset in the engine, and is a tool of its own.

## Order of the work

1. The condition in both packers, with tests: still, frames, scrolling, turned, two-sided, triangles.
2. The list in the sector, the file, copy and paste, turn, mirror and undo.
3. The 3D view, the switch in the tool palette, the texture tools.
4. A test level for TR4, TRNG and TombEngine: every turn of an overlay on every turn of a base, still and animated.
