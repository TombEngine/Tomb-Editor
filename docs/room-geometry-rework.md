# The rework of `Room`, `Sector` and `RoomGeometry`

The detailed design of the rework. All steps of section 7 are done. The plan for the rework **and** the features is [geometry-plan.md](geometry-plan.md): the order, the reasons, and what is stored for sculpting and painting.
This document says what the three classes should look like, so that the features fit in without another rework. More about the features:
[face-overlays.md](face-overlays.md) (decals), [detail-geometry.md](detail-geometry.md) (facts for sculpting), [freeform-geometry.md](freeform-geometry.md) (brushes),
[seam-repair.md](seam-repair.md) and [diagonal-halves.md](diagonal-halves.md). Line numbers are those of December 2026.

## 1. The answer

**Is it a cleanup, or is it built around the features?** The features decide **where the borders are**. Nothing of the features themselves is built. That is more than tidying up, and much less
than a new geometry system.

The one idea behind it:

> **The sector stays the truth. A face is a result, and it is described in one list.**

- **Stored, saved and undone:** the sector grid, the room properties and the objects. A designer thinks in sectors, and so do collision, portals, triggers, and the classic games.
- **Worked out from it:** the faces. Everybody who draws, picks, textures, lights, exports or compiles reads the same list.

**Why a face should not become an object of its own with stored corners.** It sounds like the freer model, but the heights would then exist twice, in the sector and in the face.
Every tool that moves a corner would have to keep both in step, and Lara stands on the sector and not on the face. Free shapes come from brushes instead, which are objects in the room.
They have their own truth and deliver faces into the same kind of list.

**And sculpted points?** They are not corners of their own either. A face stores how far its points are moved away from the place that the sector gives them ([geometry-plan.md](geometry-plan.md), section 4). The sector stays the truth, and the
shape follows it.

## 2. What is good and stays

- The sector grid, `SectorSurface` with its two halves, `SectorFace` and its numbers.
- The wall rules in `SectorWallData`. They are tested since December 2026.
- A room is always rebuilt as a whole. That is simple, and rebuilding parts is a source of faults.
- Flat arrays for corners and light. The 3D view and the light need them for speed.
- The `.prj2` format.

## 3. What is wrong today

| Today | Why it hurts |
|---|---|
| `RoomGeometry` does two jobs: build faces and hold them | Each feature touches both |
| There is no "face". There are six lists side by side, and a range of 3 or 6 corners stands for "triangle" or "quad" | A subdivided face has neither 3 nor 6 |
| Which corner of a quad is the first is known in at least five places (`AddQuad`, `UpdateFaceTexture`, `RoomGeometryFace`, `FaceTexturing`, `RoomGeometryExporter`) | An overlay or a cut face would repeat all of them |
| A texture is turned to fit each triangle when the room is built, and again in different code when a face is textured | Both must agree by hand, also for ceilings |
| **Building the geometry changes the level**: it writes the default texture into the sectors | A function that only looks should not write. It also cannot run for a preview or a repair |
| `GetFaceTextures()` hands out the dictionary itself, and about 15 files loop over it in their own way | Decals would have to be added to each loop |
| The content of a sector is copied field by field in `Clone`, `ReplaceGeometry`, `Transform`, the clipboard, and the reader and writer of `.prj2` | One forgotten place loses data without a message |
| `ReplaceGeometry` hands over the split objects themselves instead of copies | No fault is known, because every source is used once today. It is a trap for the next tool |
| `Room` (2032 lines then) also holds portal rules, slope checks, height tools, split and resize, and copying of level settings | Hard to find anything |

## 4. The new shape

```
Room
 |- Properties, Objects, Sectors[x, z]          stored
 |
 |- RoomFaceBuilder   sectors -> faces           only reads
 |- DefaultTextures   fills untextured faces     the only step that writes, and it says so
 |- RoomFaces         the list                   what everybody reads: Plain, and later Drawn
 |- RoomLight         faces + lights -> colors
 |- RoomPicker        ray -> face
```

**Two lists of one type.** `Plain` holds the faces that the sectors give: today's list. `Drawn` will hold what is seen, with divided faces, moved points and stitching. The rework builds no `Drawn`. But it asks each reader once
which of the two it needs, and gives it that name. Until there are divided faces, both names lead to the same object. Who needs which is in [geometry-plan.md](geometry-plan.md), section 3. In short: heights, portals, slope checks and the
2D map need `Plain`, everything that shows, picks, lights, exports, counts or compiles needs `Drawn`.

So the property `Room.RoomGeometry` goes away in step 3. Its 30 files are changed in that step anyway, and a name that does not say which list it is would be the best way to pick the wrong one.

### 4.1 The face list

```csharp
public readonly record struct RoomFace(FaceId Id, FaceShape Shape, int FirstVertex, int VertexCount);

public sealed class RoomFaces
{
    public IReadOnlyList<RoomFace> Faces { get; }     // in the order they were built
    public bool TryGet(FaceId id, out RoomFace face);
    public TextureArea TextureOf(in RoomFace face);   // as the editor keeps it, one per face and not one per triangle
    public int Corner(in RoomFace face, int number);  // the only place that knows the order of the corners

    // One entry per triangle corner, as today:
    // positions, texture coordinates, light, coordinates for the editor grid
}
```

- **Texture coordinates belong to the corner, everything else of a texture to the face.** Today each triangle carries a whole `TextureArea` with turned coordinates. With coordinates per corner a face can
  be cut into any number of triangles, and the picture stays where it is. This one change carries sculpting, finer faces and the seam repair.
- `RoomGeometryFace` of the compilers already is half of this. It moves here instead of being invented again.
- `FaceShape` later gets a third value for divided faces. Until then nobody may take "not a triangle" for "a quad".
- A divided face is still **one** `RoomFace` with more triangles. Height tools and texture tools so keep working on whole faces, and only who asks for cells sees cells.
- Later each corner also remembers where it was before it was moved. Code that asks "does this corner lie on a portal, on the water, on the border?" goes through one method of the list from the start, so it can use that place then.

### 4.2 The name of a face

`FaceId` wraps `SectorFaceIdentity` (sector and `SectorFace`). The way to the sector is `TryGetSector(out ...)` and nothing else.

That small detour is the point: later a name can also mean "side 3 of this brush" or "cell 2, 5 of this floor", and every caller has already said what it does when there is no sector. **Only the wrapper
is built now.** Brush and cell are added by the feature that needs them.

Code about heights, portals, triggers and collision keeps `SectorFace` and never sees a `FaceId`.

### 4.3 The sector

```csharp
public sealed class Sector
{
    // Content: copied, turned, saved, undone
    Type, Flags, ForceFloorSolid
    SectorSurface Floor, Ceiling;
    ExtraFloorSplits, ExtraCeilingSplits;     // every copy of a sector copies the splits too
    SectorLooks Looks;                        // owns the textures and how they are turned, mirrored and copied

    // Links: belong to the place and are never copied
    Triggers, FloorPortal, WallPortal, CeilingPortal, GhostBlock
}
```

- `Clone` and `ReplaceGeometry` use one private method that copies the shape, with splits of their own. The textures have two ways, because the order (trap 1) differs: a copy has the order of its source
  (`SectorLooks.CopyFrom`), and a sector that takes over the geometry of another one keeps the places of the faces that had a texture, and leaves out the textures that its level does not have
  (`SectorLooks.TakeOver`). When rooms are merged, single faces are copied (`SectorLooks.CopyFace`).
- **One test lists every field of the sector and says for each: copied, turned, saved, on the clipboard, undone.** A new field makes it fail until somebody has decided. The undo of room structures has such
  a test already (`SectorFieldsAreAllAccountedFor`).
- "All textures of a room" becomes one function (open; the readers go over the sectors in two orders, and for the export the order counts).

**`SectorLooks` is the owner of everything that a face shows.** The rework puts only the textures in it. Decals, divisions, sculpted points and paint come in later as further fields, and share the copying, turning, mirroring and
comparing that the class has by then. `Sector` itself does not grow any more. (Not `SectorTextures`: a class of the renderer has that name.)

The textures stay a list of their own inside it and are not joined with the later fields to one record per face. The order in which textures were set decides the bytes of a level (trap 1), and a face that gets a decal before its texture would
change that order.

### 4.4 The room

`Room` keeps its data, its objects and small questions about itself. These have left it, each for a class of its own. All of them are static functions without state, in TombLib.Data:

| What | Where |
|---|---|
| Where a floor or a ceiling is open to the room behind its portal | `PortalConnections`, which returns a `RoomConnectionInfo` with a `RoomConnectionType` |
| The portals of the rooms around an edited room | `RoomEditing/NeighborPortals` |
| The check for illegal slopes | `Analysis/IllegalSlopes` |
| Height tools | `SectorEditing/SectorHeights` |
| Which extra splits are saved, and which lie where no wall is drawn | `SectorEditing/ExtraSplits` |
| Resize, split and copy of a room | `RoomEditing/RoomArea`, `RoomSplit` and `RoomCopy` |
| The level settings that a room needs in another level | `DependentLevelSettings`, with `CopyDependentLevelSettingsArgs` |

`Room` has no forwarding methods for them.

## 5. Do the features fit?

| Feature | Goes into | Changes in the three classes |
|---|---|---|
| Decals | a list in `SectorLooks`; read after the base faces, with the same corners and light | one field |
| Divided faces with a texture per cell | a cell in `FaceId`, a list in `SectorLooks`, the builder makes `Drawn` out of `Plain` | one field, a second part of the builder |
| Sculpted floors, ceilings and walls | offsets beside the division | none, the same part of the builder |
| Stitching of neighbors | the last step of `Drawn`. It also looks at the faces of other rooms at a portal | in that part |
| Paint | masks beside the division, mixed by the compiler | none |
| Closing seams | a step after the light, only when compiling; it can come before the rework and then moves here | none |
| Brushes, with splits and loop cuts | an object in the room with a face list of its own | a second kind of `FaceId` |
| Diagonal ghost blocks (done) | collision of the sector, not the faces | none |
| Crossing halves (done) | two more numbers in `SectorFace`, at the end | `CrossingStepWalls`, called by the builder |
| Visibility groups | a filter when drawing and picking | none |

**Is it good enough?** Decals are the test. They come right after the rework. If they need changes in code that has nothing to do with textures, the list is not finished and gets repaired then, before anything
bigger stands on it. The full list of conditions is in [face-overlays.md](face-overlays.md), "What the refactor must leave behind".

## 6. Traps

Things in the code that look like accidents, but decide the bytes of a compiled level. The rework must keep all of them.

1. **The order of the faces in a compiled level is the order in which their textures were set.** The compilers go over the keys of the dictionary, and the `.prj2` keeps this order. A sorted or more compact
   store looks like an obvious improvement and would change every level. `SectorLooks` keeps the order.
2. **Two orders exist.** The corners lie in the order of building, the lookup is sorted by sector and face number. When two faces are equally far away, picking takes the later one of the sorted order.
3. **Light belongs to triangle corners, not to face corners.** Corners at one place share the average of their light, and a quad counts twice at two of its corners. Four corners per quad would change the light
   of every level. This is why the arrays stay as they are.
4. **So overlays, brushes and repaired seams must not take part in that average.** They take finished light, or the walls around them change.
5. The default texture is also written to the second triangle of a floor that is drawn as one quad, where nobody sees it. It appears when the floor is split later.
6. A quad on a ceiling starts at another corner than a quad on a floor or a wall.
7. The import of old `.prj` files uses its own wall code (`LegacyWallGeometry`). It stays apart.
8. When the heights of two sectors cross along their common side, two walls stand back to back in one plane, and the edge of a floor runs through the middle of a wall. This is right for plain rooms and stays as it is. The builder of
   `Drawn` has to cut such a wall first.
9. Textures of faces that do not exist at the moment stay in the sector, but are not written to the `.prj2`. A wall that comes back while the level is open has its texture again.

## 7. Steps

Each step is a commit, or a few, that can be tried and merged by itself. **Compiled levels, `.prj2` files, light and speed stay the same after each one.**
The plan calls them R0 to R6.

| # | Step | For | Size |
|---|---|---|---|
| 0 | More stored results first: the whole face list of a room that has everything (order, corners, textures, light), compiled levels for a classic engine and TombEngine, timings, the field test of section 4.3 (done) | safety | medium |
| 1 | One method for the walls of all directions (done: `RoomExtensionMethods.GetWallData`) | tidy | small |
| 2 | Take light and picking out of `RoomGeometry`, only moving code (done: `RoomLight`, which asks `VertexLighting` and `LightObstruction`, and `RoomPicker`) | tidy | small |
| 3 | `RoomFace` and `FaceId`; move the readers over in groups: compilers, export, texturing and picking, checks, 3D view. Each reader says `Plain` or `Drawn`. The old lists go away at the end (done: `RoomFaceBuilder` fills the `RoomFaces` of the room) | **features** | large |
| 4 | The default texture as a step of its own (done: `DefaultTextures`, which `Room.Rebuild` calls after the faces are built) | **features** | small |
| 5 | `SectorLooks` with the textures, one way to copy a sector (done: `Sector.Looks`; section 4.3 names the ways to copy) | **features** | medium |
| 6 | Take the parts of section 4.4 out of `Room` (done; section 4.4 names the classes) | tidy | medium |

**Steps 0 to 5 are what decals need. Step 6 is hygiene** and better a pull request of its own: it moves many lines, helps no feature, and would hide the interesting part in a review.

**When:** before the speed work. The new features are on hold. The rework needs none of them. Crossing halves and diagonal
ghost blocks are built already. The split of `EditorActions` is done, so the calls to adapt are in the classes of
each area ([god-files.md](god-files.md)).

**In a game:** nothing should look different, so the laptop only compiles a few real levels before and after and compares the files. A look at the 3D view, painting on ceilings and walls, and undo is
worth doing by hand.

## 8. Not part of it

- No new values in `SectorFace` (crossing halves have brought theirs since) and no free corners in a sector.
- No faces, layers, cells or brushes "for later". Only the wrapper of section 4.2 and the two names `Plain` and `Drawn`.
- No partial rebuild of a room and no new geometry library.
- No change of the order in trap 1. Sorted faces might even pack textures better, but that changes every level and is a question for the texture packers.
- No faults are fixed on the way. What is found gets its own commit before or after.
