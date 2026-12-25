# Independent diagonal halves for sector floors and ceilings: design

Status: phases 1 to 6 of section 10 are built; phase 7 and the shape tools (section 13) are not. Phase 1 of section 10 (the model) is built: `SurfaceHalf`, `DiagonalSplitExtensions` and the step half API of `SectorSurface` (TombLib/TombLib.Data/LevelData), the `FixHeight` clamp, `Transform`, the clipboard and the PRJ2 chunks; the API in the code differs from the sketch in section 4 in places. Phase 2 (geometry) is built: `RoomGeometry` draws the step triangle at the step half's heights, `GetDiagonalWallData` stands the diagonal wall on the step half at each end, the cardinal wall builders read `GetEdgeHeight`, and the floor triangle helpers of `Sector` (normals, lowest points, slide directions) give a detached step half its own plane. The smart raise of section 12 is built: `ConnectedHalvesPlan` (TombLib/TombLib.Data/LevelData/SectorEditing) plans the whole-face raise of keys, drags and `geometry.raise`, behind the option `Editor_RaiseConnectedDiagonalHalves` (on by default). It reads the step rule of section 12 per diagonal corner: a raise that would take the step half past the main half at either corner moves the whole sector. The solid half of a diagonal wall never moves with its floor, and a main half that is connected alone keeps the old refusal. Phases 3 and 4 (the compilers) are built: the shared `RoomSectorShape` (TombLib/TombLib.Compilers/LevelData/Compilers/Collision) reads the step half at its own heights through `StepHalfShape`, TombEngine writes its plane exactly, the classic rule writes a step that is the same at both ends exactly and the rounded average of a twisted one with a warning, TR1 and TR2 warn, and both compilers give floor and ceiling portals the step half's plane; the pathfinding generator is unchanged (docs/pathfinding.md, quirk 9), and its preview cache stamp hashes a detached step half, which the generator reads through the ceiling height. What needs a game is under "In a game" of [open-work.md](open-work.md). Phase 5 (UX) is built: the key picks the half and the arrow its corners (`SectorArrowEdit`, TombEditor.Core/SectorEditing), the diagonal arrows `DiagonalNWSE` and `DiagonalNESW`, the arrows of a selected half (`SelectionArrowCycle`), the Detach and Join commands (`DiagonalHalves`, TombLib/TombLib.Data/LevelData/SectorEditing; `geometry.detach-halves`, `geometry.join-halves`), the 3D markers (`HalfMarkers`) and the 2D tint of detached step halves. Phase 6 is built: `SurfaceHeights` of `sectors.get` answers a detached step half as `stepHalf` (`StepHalfHeights`, TombLib/TombLib.Data/LevelData/Analysis), the raise arguments `oppositeDiagonal` and `arrow` reach the six points through `SectorArrowEdit` as the keys do, `SurfaceShape` carries the step half (its plane in `HeightAt`, both halves in `IsSteep`, the ghost block on both copies of a diagonal corner), and `SectorReport` (`space.sector`), `rooms.map` and `rooms.section` show it only where a step half is detached, so the answers for every other surface are as they were. What is left is in [open-work.md](open-work.md). Paths are relative to the repository root unless noted. TEN = the TombEngine source, TRX = the LostArtefacts TRX source. Line numbers are from when this was written. Paths and line numbers are from when this was written; the edits of `EditorActions.cs` are in `TombEditor.Core/SectorEditing` now.

## 1. Summary

- The editor already has a "second half": a **diagonal step**. When `DiagonalSplit != None`, one triangle (the "main half") uses three of the four stored corners. The other triangle (the "step half") is drawn **flat at the height of one corner** (the apex). So the step half has 1 height of its own, not 3.
- That makes the feature small and clean. **Give the step half its own heights at the two diagonal corners** (4 stored corners + 2 new = the owner's 6 points). If they are not set, they equal the apex, which is exactly today's flat step. Old levels look and compile exactly as before.
- **No new `SectorFace` is needed.** The vertical faces along the diagonal already exist: `Wall_Diagonal_QA/WS/Middle/Floor2..9/Ceiling2..9` (TombLib/TombLib.Data/LevelData/SectorEnums/SectorFace.cs:12-125). They are built by `GetDiagonalWallData` (SectorGeometry/RoomExtensionMethods.cs:813-1000).
- **TombEngine can represent this fully.** It stores two independent planes per surface (one per triangle), at full precision. **TR3/TR4/TR5/TRNG and TRX can represent it only within limits.** The step must have the same height at both diagonal corners, and the heights must fit a few bits (section 5). **TR1/TR2 cannot represent it at all.** Recommendation: warn, never block, and compile the closest shape.
- **Storage: two ints inline in `SectorSurface`, plus a flag in its existing padding.** This costs 16 bytes per sector (about 1.6 MB per 100k sectors). A sparse sidecar is not smaller unless it also takes over the subdivision lists (section 6). The inline fields are copied by value, so clone, undo, paste, `ReplaceGeometry` and the ghost-block arithmetic carry them with no extra code.
- **Keys:** none new. Q/A and W/S move the main half; Y/H and U/J (already "raise diagonal step") move the step half. The existing edge and corner arrows choose which of the 6 points move (section 8).

## 2. How a surface is modelled today

- `Sector` (TombLib/TombLib.Data/LevelData/Sector.cs:14-41) has these fields:
  - `SectorSurface Floor`, `SectorSurface Ceiling` (value structs, lines 33-34);
  - `List<SectorSplit> ExtraFloorSplits` and `ExtraCeilingSplits` (lines 29-30, at most 8 each);
  - `Dictionary<SectorFace, TextureArea> _faceTextures` (line 31);
  - a `Triggers` list, three portal references and a ghost-block reference.
- `SectorSurface` (SectorStructs/SectorSurface.cs:10-37) holds `bool SplitDirectionToggled`, `DiagonalSplit DiagonalSplit` (a byte) and four int corners `XnZp, XpZp, XpZn, XnZn`, in world units (256 per click).
  - Helpers: `Min/Max` (63-70), `HasSlope` (42-49), `IsQuad` (54), `SplitDirectionIsXEqualsZ` (72-125), `SplitDirectionIsXEqualsZWithDiagonalSplit` (130-136), `GetHeight/SetHeight(SectorEdge)` (138-248), `GetActualMin/Max` (150-215), operators `+`/`-` (254-258), `WorldToClicks` (264-273).
- `SectorSplit` (SectorStructs/SectorSplit.cs) is a class with the same four corners and no diagonal flags. Subdivisions only cut wall faces into bands. They make no horizontal geometry.
- **What a diagonal step means today** (RoomGeometry.cs:568-657 `BuildDiagonalSplitFace`). With `DiagonalSplit.XpZn`:
  - The XpZn triangle is the main half and uses h1/h2/h3.
  - The XnZp triangle is flat at h0 (= XnZp) at all three of its vertices (lines 578-594).
  - On a wall sector the main half is the wall and is not built (`!isWall`); the flat half is the floor of the diagonal wall.
  - So the stored XpZp and XnZn belong to the main half only. The step half implicitly uses the apex at those corners.
- The direction of the diagonal is forced by the split (SectorSurface.cs:130-136). `Floor` vs `Floor_Triangle2` depends on that split (RoomGeometry.cs 578-649).
- **The wall along the diagonal:** `TryAddDiagonalFaces` (RoomGeometry.cs:133-148) calls `GetDiagonalWallData` (RoomExtensionMethods.cs:813-1000).
  - For a floor step, the wall runs from the main half's diagonal corners (`qaStartY/qaEndY`) up to the apex (`startMinY/endMinY = Floor.XnZp` for XpZn, lines 836-852). Extra splits are banded along it.
- **Cardinal walls** next to a step half also use the apex. There are four override blocks per wall direction: e.g. RoomExtensionMethods.cs:127-166 for +Z, likewise 323-361, 519-557 and 715-753.
- **Editing today:**
  - `Room.RaiseSector(..., diagonalStep)` (Room.cs:1924-1960) raises either the apex alone or the other three corners.
  - `RaiseSectorStepWise` (Room.cs:1962-1993) keeps the floor step half at or below the main half: Y cannot raise the apex past the main half's diagonal corner, and A cannot lower the main half below it. With auto-switch (mouse drag only) it rotates the split instead.
  - `SetDiagonalFloorSplit` (TombEditor/EditorActions.cs:2788-2860) flattens: it sets both diagonal corners to the highest corner.

## 3. PRJ2 today and the new chunk

- Writer: TombLib/TombLib.Data/LevelData/IO/Prj2Writer.cs:450-529. Each sector is a `TeS` chunk with one-byte sub-chunks:
  - `SectorProperties` (0);
  - `SectorFloorOnly2` (7) and `SectorCeilingOnly2` (8): a flag (split toggle | DiagonalSplit << 1) and 4 LEB128 heights (461-474);
  - `SectorFloorSubdivisions2` (9) and `SectorCeilingSubdivisions2` (10): a count and 4 heights each;
  - textures (16-18).
- Ids: Prj2Chunks.cs:134-147. Sector sub-chunk ids **11-15 are free**.
- Loader: Prj2Loader.cs:850-1017. It returns `false` for an unknown id. `ChunkReader.ReadChunks` (TombLib/TombLib.Data/IO/ChunkReader.cs:62-110) then skips the chunk and marks `UnknownChunksFound`.
- **New chunks:** `SectorFloorStepHalf = {11}` and `SectorCeilingStepHalf = {12}`.
  - Payload: two LEB128 ints (the step half's heights at the two diagonal corners, lowest-X corner first). LEB128 is signed 64-bit, so the full height range is supported with no offsets.
  - Written only when the split is set, the halves are detached, and they differ from the apex.
  - The loader sets the two values and the detached flag, whatever order the chunks come in.
- Old files have no chunk and load with flat steps, as today. Older editors skip the chunk (and report unknown chunks), so they still open new files and see the old flat step.

## 4. Consumers and the access pattern

Counts below are from grep over TombLib, TombEditor and Tests, excluding `.claude/worktrees`:
- direct `.Floor/.Ceiling.Xn..` corner reads: 344 in 21 files;
- `GetHeight(...)`: 97;
- `.Min/.Max`: 28;
- `DiagonalSplit`: 481 in 34 files.

**Most of these do not change.** The four stored corners keep their meaning: they are the main half (and, for the apex, the step half's third corner). Only code that builds or evaluates the **step half** changes, about **45-60 call sites in ~18 files**:

| Area | Where | Change |
|---|---|---|
| Surface API | SectorSurface.cs `Min/Max`, `HasSlope`, `GetActualMin/Max`, `+`/`-`, `WorldToClicks`, `SetHeight(int)` | include or propagate the 2 values |
| Render geometry | RoomGeometry.cs:578-649 (4 flat triangles) | use step-half heights |
| Diagonal wall | RoomExtensionMethods.cs:827-1000 (`startMinY/endMinY` and the `IsAnyWall` variants) | step-half heights per end |
| Cardinal walls | RoomExtensionMethods.cs 127-166, 323-361, 519-557, 715-753 | replace the "apex at both ends" blocks with an edge-aware accessor (net code removal) |
| Sector ops | Sector.cs `Transform` (333-536), `FixHeight` (545-593), triangle normals/slopes (596-743) | rotate the values; clamp; per-triangle planes |
| Editing | Room.cs 1869-1993, EditorActions.cs:124-380 (arrows), 2788-3090 (set/clear split), ToolHandler.cs:40-130 | route to a half (section 8) |
| TEN compiler | Compilers/TombEngine/FloorData.cs:378-604; portal planes TombEngine/Rooms.cs:1471-1510 | explicit per-triangle planes |
| Classic compiler | Compilers/FloorData.cs:815-1121; portal planes Compilers/Rooms.cs:1602-1630 | encode a constant step, warn otherwise |
| Pathfinding | Compilers/Pathfinding/PathfindingGenerator.cs:405-450 (`GetHeight`, shared by classic and TEN) and 532 (`IsSteep`) | read heights per triangle (unverified how deep) |
| IO/clipboard | Prj2Writer/Loader, TombEditor/SectorsClipboardData.cs:41-128 | new chunk, 2 values + flag |
| Agent/analysis | Analysis/SurfaceShape.cs (`Of`, `HeightAt`, `IsSteep`, `WithGhost`), Commands/SectorCommandArguments.cs:245-258 `SurfaceHeights`, SectorReport | add the step half |

Proposed API (on `SectorSurface`; the "half" is a semantic name, not a face):

```csharp
public enum SurfaceHalf : byte { Main, Step }        // Step exists only when DiagonalSplit != None
public bool StepHalfDetached;                         // fits the existing padding byte
int StepDiagonalA, StepDiagonalB;                     // private: the step half at the two diagonal corners (lower-X end first)

int  GetHeight(SectorEdge corner, SurfaceHalf half);  // defaults: Step -> apex when not detached; Main -> stored corner
void SetHeight(SectorEdge corner, SurfaceHalf half, int value); // setting a Step diagonal corner detaches
int  GetEdgeHeight(Direction side, SectorEdge corner); // height at a corner as seen from the edge on that side (the half that owns the edge)
(SectorEdge Corner, int Height)[] GetTriangle(SurfaceHalf half);
SurfaceHalf HalfOf(SectorFace face);                   // Floor/Floor_Triangle2 -> Main/Step for the current split
```

- Existing `GetHeight(edge)` keeps its meaning (the stored corner), so the 344 reads stay as they are.
- A vertex is addressable as (surface, corner, half). That is the handle a future per-vertex drag needs; no dragging is designed here.

## 5. Engine support

### TombEngine: full support

- The runtime has two triangles per surface, each with its own `Plane`, plus a `SplitAngle` (TEN TombEngine/Game/collision/floordata.h:77-96).
- The loader reads a "fake plane" per triangle as floats (TEN Specific/level.cpp:1120-1134, converted at 856-872).
- Height queries use the plane of the triangle the point is in (floordata.cpp:199-214). So a step along the diagonal is native, at any height.
- A step is detected by the triangles' planes differing in height at the sector centre (floordata.cpp:107-130). The code has a TODO: this misses steps whose two halves cross ("criss-cross") along the diagonal. It feeds the deflection off diagonal steps (lara_collide.cpp:54-59).
- The collision mesh builds the step wall from per-triangle vertices (TEN Game/room.cpp ~399-430).
- What Tomb Editor writes today (Compilers/TombEngine/FloorData.cs:549-645): two planes from three points each. For a diagonal step, `RoomSectorShape` (385-546) raises the step half by `DiagonalStepAtXn` and `DiagonalStepAtXp`, one for each corner on the diagonal.
  - The step half's collision plane is therefore flat at the height of its apex, as the editor draws it, also on sloped sectors.
  - The new design writes the step half's real three corners. That supports the feature, with no runtime or format change.

### TR3, TR4, TR5, TRNG (and TRX targets): supported within a range

- The encoding is a function word and a data word (Compilers/FloorData.cs:1026-1036):
  - two **per-triangle offsets** `t00`/`t01` (the "h1/h2"): 5-bit signed, bits 5-9 and 10-14 of the function word;
  - four **shared corner values** `t10..t13`: 4-bit unsigned.
- TRX reads the same layout:
  - `Room_ReadTriangulation` (TRX src/trx/game/rooms/floor_data.c:502-546), with `M_DecodeSplit`: 5-bit sign extension, x256 = one click (171-179);
  - each triangle's slope comes from the shared corner values and its height adds its own offset (geometry.c:82-148).
- Both triangles read the same values at the two diagonal corners and add their own offset. So **each half can have its own slope, but the step across the diagonal is the same at both ends** (offset difference).
- The compiler already uses the per-triangle values:
  - for diagonal steps (`DiagonalStep` in the offset, FloorData.cs:882-918, 977-983, 1109);
  - for diagonal walls, where the wall triangle gets an offset of about half the room height so it acts as solid (1112-1120). This is probably the "floordata trickery" the owner remembers.
- Owner note (2026-12-20): the behavior that BUG-03 ([compiler-fixes.md](compiler-fixes.md), #805) showed, a second
  split that tilts the half the player stands on, is this same per-triangle freedom. The design uses it on purpose:
  each half's own plane is what the classic engines can already collide with, within the limits below.
- Supported cases:
  - **Supported:** a step that is the same height at both diagonal corners. Each half may slope away from the diagonal.
  - **Supported:** a diagonal wall whose floor half is sloped. The wall half's plane does not matter, so the shared diagonal values can be the floor half's.
  - **Range:** offsets from -16 to +15 clicks, corner values from 0 to 15 clicks, both per sector. Past these the compiler already clamps and warns (`TriangleCollisionGetSigned` and `TriangleCollisionGetUnsigned`, FloorData.cs:995-1017).
  - **Not representable:** a step whose height differs between the two ends (a twisted step). Compile the closest constant step (the rounded average) and warn per sector. The render still shows the true shape.
- `TriangleCollisionGetUnsigned` (FloorData.cs:1009) clamps the corner values with `Math.Clamp(Value, 0, 15)` and warns.
- TRX: `Sectors.HasTriangles` of the specs of TR1X and TR2X is true. They therefore also get triangle entries, which TRX's shared code reads (floor_data.c:466-481).

### TR1/TR2 (original): not supported

- No triangle entries exist. `Sectors.HasTriangles` of their specs is false, so the compiler writes one quad tilt per surface (FloorData.cs:1038-1060). Today's diagonal steps are already approximated this way.
- Behaviour: compile the tilt and warn once per affected sector, like today. The geometry still renders.

**Editor policy for all engines:** do not refuse the edit (it can be undone). Show a warning when the target engine cannot represent the shape (status message, and the compiler warning). The owner prefers warnings over blocking.

## 6. Memory

These are estimates for 64-bit .NET, not measured. The default dictionary capacity primes are 3, 7, 17; `new List<T>()` points at a shared empty array.

- A `Sector` object is about 120 B:
  - 16 B header;
  - 7 references x 8 = 56 B;
  - 2 x `SectorSurface` of 20 B (bool, byte, padding, 4 ints);
  - 4 B for type, flags and the solid bool.
- Objects allocated with every sector: 3 `List` objects x 32 B (two subdivision lists and `Triggers`), and the face-texture `Dictionary` object at about 80 B.
  - The dictionary's arrays appear on the first texture. Each entry is about 80 B (a 64 B `TextureArea` plus hash, next and key).
  - A sector with 2 to 7 textured faces costs about 300-640 B in those arrays.
- **Total: about 0.6-0.95 KB per sector, roughly two thirds of it face textures.**
- Size of a big level: classic rooms are limited to 32x32 (Catalogs/Engines/TR1|TR2/Limits.xml `RoomDimensions=32`); TEN has no limit.
  - A large real level: 200-400 rooms of about 12x12 to 16x16, so **30k-100k sectors**.
  - Theoretical classic worst case: 1024 x 32x32 ~ 1.05M sectors.

Options for the feature:
- **(a) Inline fields:** 2 ints per surface, flag in the padding. The struct grows from 20 to 28 B, so +16 B per sector: **1.6 MB per 100k sectors**, 16 MB in the worst case.
- **(b1) Sidecar reference in each surface struct:** +8 B reference, with padding about +12 B per surface. That is about the same as (a) or worse, so it is not worth it.
- **(b2) One appendix reference on `Sector`:** +8 B per sector (0.8 MB per 100k), plus about 40 B per sector that uses the feature. But everything that copies a surface by value would have to fetch the heights separately:
  - `Clone` (Sector.cs:52-73), `ReplaceGeometry` (145-167), undo (TombEditor/Undo.cs:478 uses `Clone`), the clipboard, `SurfaceShape.Of(SectorSurface)`;
  - and `Min/Max` on the surface could not see the step half.
- **Recommendation: (a).** The 8-16 B difference per sector is noise next to about 1 KB per sector. Inline value fields cannot be forgotten by a copy path. Choose (b2) only if it is merged with the subdivision appendix below; then the change saves memory overall.

**Is per-sector memory worth caring about?** Only a little, and this is an estimate:
- `RoomGeometry` per sector is probably larger than the `Sector` itself. It keeps vertex lists (32 B per vertex), a 64 B `TextureArea` per triangle, the `SharedVertices` dictionary of lists, and the range lookup (RoomGeometry.cs:35-45).
- Level texture images take 4 B per pixel (16 MB per 2048^2 page) plus render copies, and wad sound samples add more. I did not measure these; the owner's suspicion that textures and sounds dominate is very likely right.
- Even 1M sectors x 70 B is about 70 MB, so the sector graph matters only for extreme TEN levels.

### Memory of subdivisions

- Every sector allocates **two empty `List<SectorSplit>`** (Sector.cs:29-30): 2 x 32 B plus 2 references = **80 B per sector**. There is no backing array until the first add, because .NET shares one static empty array.
- At 100k sectors that is **~8 MB**; the worst case is ~80 MB. Almost all sectors have no subdivisions.
- Fix A (lazy lists):
  - Keep two nullable fields. Expose `IReadOnlyList<SectorSplit>` that returns a shared empty list, plus `AddExtraFloorSplit`, `ClearExtraFloorSplits`, ... for writes.
  - Saves 64 B per sector. There are 154 references in 19 files; only **~28 mutation sites** must change. `Count`, indexing, `foreach` and `ElementAtOrDefault` compile unchanged on `IReadOnlyList`.
- Fix B (appendix):
  - One `SectorAppendix?` reference holds both lists (and, if (b2) were chosen, the step-half heights).
  - Saves 72 B per sector, with the same call-site cost.
- Verdict: behaviour is unchanged and the risk is low. But the saving is a few MB on a typical big level, small next to textures. **Worth doing only as an opportunistic cleanup** (phase 7). Not needed for this feature.

## 7. Recommended design

**Data model:**
- `SectorSurface` gains `StepHalfDetached` (in the existing padding byte) and two private ints: the step half at the diagonal corners. They are meaningful only when `DiagonalSplit != None && StepHalfDetached`; otherwise they read as the apex.
- `SectorFace` has two values at its end for the wall beyond the point where the halves cross: `Wall_Diagonal_QA_Reverse` (99) and `Wall_Diagonal_WS_Reverse` (100).
- `SectorSplit` gets nothing. A subdivision along the diagonal wall is one line with one value per diagonal end, so it needs no copies. The diagonal wall's normalisation range simply becomes main-half corner to step-half corner (SectorWallData.Normalize, SectorWallData.cs:282).

**Crossing halves:**
- The step half of a floor can be above the main half at **one** end of the diagonal, and that of a ceiling below it. Past it at both ends is the step turned round, which the edit tools and `Sector.FixHeights` refuse, as they always did. On a diagonal wall the open half never passes the wall's corners.
- The wall of the step ends where the halves cross. Beyond that point stands one face that looks the other way, `Wall_Diagonal_QA_Reverse` on the floor and `Wall_Diagonal_WS_Reverse` on the ceiling (`CrossingStepWalls`). The extra splits belong to the wall of the main half and do not cut it.
- The texture of the reverse face stays in the sector when the halves no longer cross. It is not drawn or saved then.
- Only a step half with heights of its own (`StepHalfDetached`) has a reverse face. Levels from before can hold a flat step half that a sloped main half passes at one end; it is drawn and compiled as before, with a hole there. The next edit of the sector gives the step half heights of its own, and the hole closes.
- An older editor reads the two numbers as faces that it never draws, and leaves their textures out when it saves. It opens a level with detached halves read-only anyway.
- `SectorRules.HasCrossingDiagonalSteps` tells whether the collision of an engine holds such a step. Only TombEngine does: TR3, TR4, TR5 and TRX have one step for both ends of the diagonal, and TR1 and TR2 write one slope for the whole surface.
- `SectorRules.MissesStepsThatCrossInTheMiddle` (TombEngine): the engine finds a diagonal step by comparing the two planes of the floor in the middle of the sector (`FloorInfo::IsSurfaceDiagonalStep`), so it can miss one whose halves cross exactly there. It may still see it, because the planes have rounding errors. The heights are right. When it misses the step, Lara is turned by 5 degrees instead of 12 when she runs along it, and an electric cleaner or a squishy block does not turn back in front of it. No ceiling is asked. The status bar, the level check `diagonalSteps`, the notes of the sector commands and both compilers warn.

**Geometry:**
- `BuildDiagonalSplitFace` builds the step triangle from `GetTriangle(Step)`.
- `GetDiagonalWallData` uses the step-half heights per end, instead of the apex at both ends.
- The cardinal wall builders use `GetEdgeHeight`, which removes the four "apex at both ends" blocks per direction.
- Picking needs no change, because it is geometry based (`RoomGeometry.RayIntersectsGeometry`, RoomGeometry.cs:1353).

**Compilers:**
- TEN: `RoomSectorShape` carries six heights. Each plane comes from its triangle's own three corners: the step half's own corners replace the `DiagonalStepAtXn`/`DiagonalStepAtXp` apex offsets (set in TombEngine/FloorData.cs:457-498, read by `GetSplitPlane` at 515-545). The portal planes (TombEngine/Rooms.cs:1476-1493) use the step-half plane instead of a flat plane.
- Classic: the step is the step half minus the main half at each diagonal end. If the two are equal, encode it as today (offset). If not, use the rounded average and `ReportWarn`. Wall sectors use the floor half's diagonal values for the shared corner values.
- TR1/TR2: keep the tilt approximation and add a warning.

**Rotate and mirror** (Sector.cs:333-536):
- Expand the step half to a 4-slot corner array (two slots used). Apply the same `TransformValueDiagonalQuad` used for the corners, then pack it back.
- The "REMOVE this when we have better diagonal steps" swaps of `Floor`/`Floor_Triangle2` (Sector.cs 443-453, 508-518) stay as they are; the halves follow `DiagonalSplit`.

**Ghost blocks:** apply the ghost corner offset to both copies of a diagonal corner (TombEngine/FloorData.cs:401-407; FloorData.cs equivalent; Spatial). All of them read `Sector.GetCollisionSurface`. A ghost block can also have a diagonal of its own; it takes the place of the drawn one ([feature-proposals.md](feature-proposals.md), 4 and 5).

**Undo, copy and paste:**
- Undo stores `Sector.Clone()` (TombEditor/Undo.cs:478), which copies the structs, so nothing changes there.
- The clipboard format (SectorsClipboardData.cs:41-128) adds the flag and 2 ints. It is short-lived, so no versioning is needed.

**Set and clear commands:**
- `SetDiagonalFloorStep`/`Ceiling`/`Wall` and "remove split" (EditorActions.cs:2788-3090) reset `StepHalfDetached` when they create or remove a split.
- New **"Detach diagonal halves"** command:
  - On a surface with no split, the step half is the triangle at the selected corner arrow (`stepCorner` for the agent), else the lower triangle of a floor (the higher of a ceiling), as section 8 item 2 says. The surface is cut along the diagonal it is drawn with.
  - It sets `DiagonalSplit` to the opposite corner and copies the current diagonal heights into the step half. A split surface keeps its split, and its step half takes the apex at both diagonal corners. The geometry does not change, and later edits move the halves apart.
  - It leaves full walls, border walls and a surface with no split under a portal alone (`DiagonalHalves.CanDetach`, which reads the sector itself, portals included).
- New **"Join diagonal halves"** command: it clears the flag, so the step half is flat at the apex again.
- Neither command has a default hotkey; both are in the menu, the sector context menu and agent commands.

**Agent commands and analysis:**
- `SurfaceHeights` (SectorCommandArguments.cs:251-258) gains an optional `StepHalf { int AtLowXEnd, int AtHighXEnd }`, in full units.
- New `geometry.detach-halves` and `geometry.join-halves`. The existing raise arguments `OppositeDiagonal` and `Arrow` (118-127) address the 6 points with the same rules as the UI.
- `SurfaceShape` (Spatial) gains the two values. `HeightAt` (93-114) evaluates the step triangle as a plane instead of `HeightOf(Opposite(corner))`, and `IsSteep` checks both halves.
- `SectorReport` and the text views show "step half: a/b".
  - Built as an optional field that is left out of the answer unless the step half is detached: `stepHalf` of `sectors.get` (units relative to the room) and of
    the floor and ceiling of `space.sector` (world heights, ghost blocks included), and `notes` of a grid of `rooms.map` and `rooms.section`
    (`x X, z Z: step half: a/b` in clicks). The lowest and highest heights of a surface and its map cell count the step half's own corners; a diagonal wall's
    cell shows the range of its step half.

## 8. Editing the halves (UX)

What exists today:
- Keys (TombEditor/Hotkey.cs:289-330):
  - Q/A raise and lower the floor (QA), W/S the ceiling (WS), E/D and R/F the extra floor and ceiling splits;
  - Shift = 4 clicks, Alt = smooth;
  - **Y/H = floor diagonal step, U/J = ceiling diagonal step** (Command.cs:571-610, `Raise(..., true)` -> `RaiseSectorStepWise(diagonalStep: true)`).
  - On a sector with no split, Y/H/U/J currently do nothing: `RaiseSector`'s switch has no `None` case (Room.cs:1929-1945).
- Arrows: clicking inside the selection cycles edge arrows N->E->S->W->whole face; Ctrl+click cycles corners NW->NE->SE->SW->whole face (Panel3DMouseUp.cs:44-75).
  - `EditSectorGeometry` (EditorActions.cs:124-380) turns the arrow into corners.
  - For split floors and ceilings it currently **skips edge arrows** (345-346) and limits corner arrows (350-361).
- Mouse drag in 3D picks the half from the clicked face: `ReferenceIsOppositeDiagonalStep` (ToolHandler.cs:41-125) maps Floor or Floor_Triangle2 and the side walls to "step half".
- Ghost blocks have per-corner control cubes. They are picked in Panel3DPicking.cs:140-172 (`SelectedCorner`, GhostBlockInstance.cs:13) and moved with the gizmo (Gizmo.cs:155-201).

Proposal (no new keys):
1. **The key picks the half and the arrow picks the corners.** Q/A (W/S) move the main half; Y/H (U/J) move the step half. Within that half, only the corners the arrow covers move:
   - **Whole face:** the whole half moves (as today).
   - **Edge arrow:** each cardinal edge belongs to one half. The key's half moves those of the edge's two corners it has. For example, Y on the step half's edge raises the apex and that end of the step half (tilting it); Q on the same edge raises only the main half's diagonal corner there.
   - **Corner arrow on a diagonal corner:** Q/A move the main half's copy and Y/H the step half's copy. All 6 points are reachable with keys that already exist.
   - **Corner arrow on the apex:** Y/H tilt the step half. Q/A have nothing to move, so show a status hint.
2. **Detaching happens on first use.** If the step half is not yet detached, a per-corner step edit first copies the apex to both diagonal copies, then applies the edit. **Decided (owner, 2026-12-21):** on a sector with no split, Y/H/U/J stay no-ops; on a split sector they edit the step half (a selected half: the other half) as in item 1. A surface with no split gets its halves from the command "Detach diagonal halves" (menu and context menu, key-bindable, no default key, `geometry.detach-halves`), which keeps the geometry exactly: the surface is cut along the diagonal it is drawn with, and the step half is the triangle at the selected corner arrow, else the lower triangle of a floor (the higher of a ceiling). "Join diagonal halves" (`geometry.join-halves`) makes the step half flat at its apex again. Each is one undo step.
   - **Arrows of a selected half (owner, 2026-12-21):** a click inside a selected half steps through its two cardinal edges and its diagonal edge (the new arrows `DiagonalNWSE` and `DiagonalNESW`), Ctrl+click through its three corners; whole sectors keep the four edges and four corners. The arrow tiles of each half show what its keys move there.
   - **Steps in an area keep their shape (owner, 2026-12-25):** an edge, corner or diagonal arrow of Q/A, W/S or a drag on several whole sectors shapes the ground around the diagonal steps, as in the classic editor: an edge leaves them alone, and a corner arrow moves only the steps whose split is named after that corner. The rules above hold for one selected step, for selected halves and for Y/H/U/J (`SectorArrowEdit.KeepsSteps`).
3. **Mouse drag** keeps using the clicked triangle (`ReferenceIsOppositeDiagonalStep`), extended to detached halves and to edges/corners as above.
4. **Showing what will move:**
   - In 3D, while a corner or edge arrow is active on split sectors, outline the step half and draw small corner markers (like the ghost-block cubes) on the points that Q/A vs Y/H would move.
   - In the 2D grid, tint the step half (SectorColoringInfo already knows the split).
5. Smooth editing (Alt) keeps skipping split surfaces (EditorActions.cs:202-203).
6. The future per-vertex drag can reuse the ghost-block marker, picking and gizmo path with the (surface, corner, half) handle from section 4. It is not designed here.

## 9. Tests (Linux)

Where they can run:
- `Tests/TombEditor.Core.Tests` targets `net10.0` and references TombLib through TombEditor.Core, so it runs on Linux.
- `Tests/TombLib.Tests` falls back to `net10.0-windows` (Directory.Build.props:3); unverified whether it runs on Linux.
- Put the pure TombLib tests in a net10.0 project.

Cases:
- **Surface API:** defaults (not detached -> apex), `GetHeight(corner, half)`, `GetEdgeHeight`, and `Min/Max/HasSlope` with a raised step corner.
- **Transform:** 4 rotations = identity, mirror twice = identity, and the step corners follow `DiagonalSplit` through all 8 transforms.
- **PRJ2:** round-trip through a memory stream; a file without the chunk loads flat; a chunk with an unknown id is skipped.
- **Geometry:** the step triangle has three distinct heights; the diagonal `QA` face spans different heights at its two ends; cardinal walls next to the step half use its edge heights.
- **TEN collision:** the two planes match the geometry at all six corners.
- **Classic floordata:**
  - a constant step decodes back exactly (extend `Compilers/FloordataSequenceTests.cs`);
  - a twisted step gives a warning plus the average;
  - TR2 gives a tilt plus a warning;
  - the unsigned clamp fix.
- **Edit routing:** the arrow + half table above; the limit where the halves would be past each other at both ends; detach keeps the geometry; join restores the flat step.
- **Spatial:** `SurfaceShape.HeightAt` on a detached half.

## 10. Phases and effort (one developer, rough)

1. **Model:** model and API, `FixHeight` invariant, `Transform`, clone, clipboard, PRJ2 chunk, tests. 2-3 days.
2. **Geometry:** render geometry, diagonal and cardinal wall data, slope helpers (Sector.cs 596-743). 3-4 days.
3. **TEN compiler:** planes, portal planes, TEN pathfinding check. 2-3 days.
4. **Classic compiler:** encoding and warnings, TR1/TR2 warning, unsigned clamp fix. 1-2 days.
5. **UX:** arrow and half routing, Y/H/U/J, detach and join commands, 3D and 2D indicators, drag. 3-5 days.
6. **Agents and analysis:** agent arguments and commands, Spatial `SurfaceShape`, reports and text views. 1-2 days.
7. **Optional:** lazy subdivision lists. 1-2 days.

Total: about 13-21 days.

## 11. Risks and what is unverified

- The classic "constant step" conclusion is derived from the encoder (FloorData.cs) and the TRX decoder (floor_data.c, geometry.c). It was not tested in a TR3/TR4 engine. TRNG/TR5 were not checked; the owner says they behave the same.
- TEN step detection (`IsSurfaceDiagonalStep`) uses the plane heights at the sector centre. A variable-height step will still be detected, because the invariant keeps the step on one side. Lara's deflection angle on steep or twisted steps was not tested.
- The pathfinding emulation (`PathfindingGenerator`, shared by classic and TEN) was not traced in depth. It may need per-triangle heights for correct box heights near detached halves.
- All memory figures are estimates from field layouts, not profiler measurements. Texture and sound costs were not measured.
- The classic compilers (TR3 to TRNG) produce a tilted collision plane for a "flat" step on a sector whose main half slopes along the diagonal: their `DiagonalStep` (Compilers/FloorData.cs:832) adds one constant step to both diagonal corners of the main half. This was found by reading the code, not by running it, and is worth confirming in-game. TEN already keeps the step half flat at its apex (section 5), so the new code changes TEN behaviour only for detached halves.
- UX item 2 (Y/H on a sector with no split now detaching) would change what an old key does on plain sectors. **Decided (owner, 2026-12-21): no.** Y/H/U/J stay no-ops there; the Detach diagonal halves command detaches a plain surface instead.

## 12. Smart raise of connected halves

### Today

- **Call path.** Q/A, W/S, E/D and R/F call `SectorCommandWrappers.Raise` (TombEditor/Commands/SectorCommandWrappers.cs:60-87). That goes through `SectorServices.Raise` (TombEditor/Commands/SectorServices.cs:89-99) to `EditSectorGeometry`, with the selection's arrow and `oppositeDiagonal = false`.
  - Y/H and U/J pass `true` (Command.cs:571-610).
  - Keys never pass `autoSwitchDiagonals`. Only the mouse drag does (Panel3DMouseMove.cs:158-164).
- **Whole-face edit of QA/WS on each sector** (EditorActions.cs:290-301). It calls `RaiseSectorStepWise` (Room.cs:1962-1993), which calls `RaiseSector` (1924-1960).
  - On a split sector, Q/A move only the main half's three corners. The step half stays at its apex (Y/H move the apex only).
  - Q/A always skip the apex, whatever the step heights.
  - When the two halves meet at the diagonal, A does nothing on that sector: the step rule (Room.cs:1968-1975) refuses and keys have no auto-switch. Floors keep the step half at or below the main half. W/S and U/J mirror this on ceilings.
- **Diagonal walls.** The main half is the wall. So Q/A move only the wall half's hidden corners, and the visible floor triangle (the apex) never follows Q/A. Only Y/H move it.
- **Result:** in a raised rectangle, every split sector and diagonal wall tears.

### Rule (local, deterministic, no flood fill)

It applies to whole-face QA/WS edits on selections larger than 1x1.

- **Before editing anything,** compute a plan from a snapshot of the room. For each split sector S in the selection, each half H has two outer (cardinal) edges; a diagonal-wall half is never floor.
- **H is connected** if, for at least one of its outer edges, all of these hold:
  - the neighbour across the edge is **inside the selection**, in the same room;
  - the neighbour's facing edge is floor (ceiling for WS): not a full wall, and not the wall half of a neighbouring diagonal wall;
  - the two edges match **height for height at both corners**.
- Edge heights are read per half. For a step half today that is the apex at both ends, as the cardinal-wall code already does (RoomExtensionMethods.cs:127-166).
- **Plan per sector:**
  - main half only connected: today's behaviour;
  - step half only: move the apex (as Y/H would);
  - both: move all four corners, so the step is kept;
  - none: today's behaviour.
- If moving only the step half would break the step rule, move the whole sector instead.
- **Diagonal walls:** only the floor half can connect. When it does, the wall half moves with it, as a full wall moves with the floor around it (#723). Left behind, it would cut the wall in two at the old
  height when the floor is lowered or the ceiling raised.
- **Selection border:** neighbours outside the selection never count, because they do not move. Sectors connected through portals are left out for now (single room).
- **Sectors without a split:** unchanged.
- **Edge and corner arrows, smooth edits (Alt), the terrain, dome and slope tools:** unchanged. Only whole-face key and drag raises use the plan.
- **Single-sector selection:** keep today's behaviour. The user is editing that sector on purpose, and Y/H already target the other half.
- **Ceilings (W/S):** the same rule with the ceiling heights and the ceiling step rule.

### Data, setting, undo

- **Works on today's data:** the step half's edge is the apex at both ends. It can ship before the 6-height feature.
- **With independent halves:** read edge heights with `GetEdgeHeight`, and "move the step half" moves the apex and both diagonal copies. The rule itself does not change.
- **Setting:** "Raise connected diagonal halves with the selection", **default on**, because it matches what users mean. Turning it off gives the old per-sector behaviour.
- **Undo:** `EditSectorGeometry` already pushes one geometry undo for the edit (EditorActions.cs:126-137), so the plan is part of that one step.

### Tests and effort

- Put the plan in TombLib as a pure function, for example `Room.PlanConnectedHalves(area, vertical)` returning a decision per sector. Then it can be unit-tested in a net10.0 project on Linux without the editor.
- Cases:
  - a 3x3 room whose corner sectors are split, with Q raising all of them evenly;
  - a step half that matches its neighbours vs one that does not;
  - a diagonal-wall floor half following Q;
  - the selection border;
  - a 1x1 selection unchanged;
  - ceilings;
  - the step-rule fallback to moving the whole sector.
- Effort: about 1.5-3 days, including the setting. Independent of phases 1-6.

## 13. Shape tools on split sectors (owner request, after the halves)

- Today the dome, smooth and other shape tools skip diagonally split sectors, so the triangles of diagonal steps and
  the floor halves of diagonal walls never follow the shape (see selection-mask.md, tool groups).
- With today's data the step half has one height (the apex), so a shape tool cannot bend it. Once the halves have
  their own heights (section 7), a shape tool evaluates the shape at all six points of a split surface: the main half
  at its three corners and the step half at its own three, and the wall half of a diagonal wall is left alone.
- All engines allow it, as the editor already allows TombEngine-only geometry in older targets for decoration: the
  render shows the true shape, and the compiler warns where an engine's collision cannot represent it (section 5),
  never blocks.
- Order: smart raise (section 12, works on today's data), then the halves (section 7), then this. It is not part of
  the agent work.
