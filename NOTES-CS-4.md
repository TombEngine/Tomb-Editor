# CS-4: compiler sharing step 4, rooms

Item: `docs/tomblib-architecture.md` section 8, step 4. Share between `LevelData/Compilers/Rooms.cs` (classic) and
`LevelData/Compilers/TombEngine/Rooms.cs` the vertex merge (`GetOrAddVertex` over `Geometry/VertexMerger`) and the
portal shading (`MatchDoorShades` with `FindConnectedRooms`), after porting upstream PR TombEngine/Tomb-Editor#1210.

No agent commands: the item is compiler code only.

## Outcome in one paragraph

PR #1210 was **not ported**: measured on the compile levels, it puts a seam of light at every portal between two rooms
of other light (details below). As the coordinator notes ask for that case, only the vertex merge is shared and the
portal shading stays per engine. `FindConnectedRooms` turned out to have no caller in either compiler and is deleted.
Every golden (G4/G5 compiled output including the ImportedGeometry level, the TombEngine collision goldens, the
pathfinding goldens, G3 room geometry) is byte-identical at every commit; no golden was regenerated.

## Commits

1. **Lock the compiled room vertices bit for bit** (tests only). Before touching the code I checked what the goldens
   compare on Linux for the code I share:
   - classic room vertices, quads and triangles: in the room lines of `CompiledOutput.Portable` as a checksum of the
     integers, compared on Linux. Exact, except the TR5 vertex normal (a float, written with four decimals).
   - TombEngine room vertices and polygons: in the room lines too, but every float (position, color, normals, texture
     coordinates, tangents) with four decimals; their exact bits are only in the whole-file checksum, which is Windows
     only and not committed yet.
   - New `Tests/TombLib.Tests/LevelData/Compilers/RoomVertexGoldenTests.cs` with goldens
     `Compilers/Goldens/<Level>.vertices.txt` (14 levels): per room, a checksum of the exact values (`"R"` floats) of
     the TombEngine vertices (position, color, normal, glow, move, locked, portal flag) and polygons (shape, corners,
     animation, normal, texture coordinates, normals, tangents, binormals), and of the TR5 vertices. One line per room,
     so the files stay small. Ran five times on Linux without a difference. No texture pixels are involved, so nothing
     Windows-only was needed.
2. **Test that a portal gives the vertices both rooms share one color** (tests only).
   `PortalShadeMatchTests` compiles the shading level for TombEngine, TR4 and TR5 and checks that every vertex the hall
   and the side room share at their wall portal has one color; a fast compile (which skips the matching) shows that
   without the matching the two rooms light those vertices apart, so the test means something. It guards the portal
   shading that stays per engine, and it is the test that PR #1210 fails.
3. **Delete the unused FindConnectedRooms of both room compilers.** `FindConnectedRooms` and
   `FindConnectedRoomsCheckSector` only call each other in both files (upstream `develop` too). No output change.
4. **Share how the room compilers merge the vertices of room geometry** (the sharing step; all goldens unchanged).
   New in `TombLib/TombLib/LevelData/Compilers/Geometry/` (namespace `TombLib.LevelData.Compilers.Geometry`, internal):
   - `RoomGeometryFaces.Written(room, maxTexCoordSpan, reporter)`: the faces of a room's own geometry that a compiler
     writes, in the same order, leaving out the same faces with the same warnings (no geometry, invisible texture,
     missing image, coordinates out of bounds; a hidden room has none).
   - `RoomGeometryFace`: the sector, face, shape, texture and first geometry vertex of a face; its corners in the order
     the engines draw them (quad, ceiling quad, triangle), its front texture (mirrored for ceilings) and back texture
     (the double-sided copy of TombEngine, the reversed copy of TR1/TR2).
   - `RoomVertexMerger<TVertex>`: adds a corner of the room geometry to the compiler's vertex list through
     `VertexMerger`.
   - `RoomGeometryRules<TVertex>` names the per-engine points: `CreateVertex` (the body of each old `GetOrAddVertex`),
     `Comparer` (the existing `ClassicRoomVertexComparer` / `TombEngineRoomVertexComparer`) and `MaxTexCoordSpan`
     (256 or 1024 pixels). `ClassicRoomGeometryRules` and `TombEngineRoomGeometryRules` hold the code of the two copies
     unchanged; for that, `PackLightColor`, `PackColorTo32Bit` (classic) and `NormalizeColorRange` (TombEngine) are now
     internal instead of private.
   - Both `GetOrAddVertex` methods are gone. The compilers keep what is theirs: texture infos and polygons, the TR5
     vertex normal (a small `SetRoomNormal` helper in the classic file), TombEngine's blend mode, material and normal
     helpers.
   - `RoomGeometryStatistics` (the editor's vertex and face count of a room) uses the same walk and the classic rules,
     as it used the classic `GetOrAddVertex` before; its texture span still follows the level's engine.
   - `TombLibLayeringTests` gets a placement rule for `LevelData/Compilers/Geometry/` (no renderer, drawing or NLog),
     like the one CS-3 added for `Collision/`.
   - `RoomVertexMergeTests` build vertices through the rules instead of `GetOrAddVertex`.
5. **Docs and notes**: section 8 status line, `docs/tomblib.md` (where the shared room geometry code lives), the two
   `docs/pathfinding.md` nits from CS-3 (the ghost-block quirk now points at `Collision/RoomSectorShape.cs:50-56`; the
   follow-up row for floor data and collision says the sector reading is shared and the encoders stay per engine), and
   this file.

## Why PR #1210 was not ported

The PR (open, by Copilot, against `develop`) replaces the portal bounding-box test of `MatchDoorShades` in both compilers
with `PortalShadeMatchHelper.IsCandidate`: a vertex is matched only if it lies on one of the four edges of the portal
quad, within 0.001 units. That is wrong for this compiler's portals:

- **The portals of one side of every wall and of every ceiling lie one unit off the plane where the rooms meet.** The
  classic and the TombEngine compilers put a `WallNegativeX`/`WallNegativeZ` portal at `xMin + 1024 - 1` (one unit
  into the wall sector, e.g. `X=1023` of the side room in `Shading.tombengine.txt`, whose wall plane is at 1024) and a
  ceiling portal one unit above the ceiling. The room's geometry stays on the wall or ceiling plane, one unit away
  from the portal edges. The bounding box of
  `MatchDoorShades` grows by one unit on its upper side (`x2 = x + 1`), which is what reaches those vertices; the edge
  test never does. So the room on that side of a portal never gets its shared vertices matched, while the room on the
  other side does: the two meet with different colors.
- **Vertices inside the opening.** A portal quad spans the lowest floor to the highest ceiling over the opening; the
  floor and ceiling vertices of the shared edge between those (steps, slopes along the portal) lie inside the quad,
  not on its edges, and are dropped too (reasoning; the compile levels do not separate this case from the first).

Measured (a scratch probe over every compile level, TombEngine, comparing each pair of coincident vertices of two rooms
joined by a portal): at the base commit the shading level has 28 such pairs and all have one color; with the PR all 28
differ, and the vertices flagged as on a portal drop from 30 to 13 (the other levels have the same light on both sides,
so only their portal flags change). The port also changes the compiled output goldens of 7 levels for both compilers
(MonkeySwings, WallPortals, FloorPortals, FlipRooms, Ceilings, Shading, Objects). `PortalShadeMatchTests` fails with
the PR for TombEngine, TR4 and TR5.

The PR's concern (a vertex inside the box that coincides with a vertex of the other room by chance gets the other
room's light) can be real, but a fix needs the one-unit offset of those portals and has to keep the vertices inside
the opening. Left for the owner; once decided, it can land in one place if the shading is shared then.

## What was not shared, and why

- **The portal shading (`MatchDoorShades` and the step that applies the matched colors).** Per the coordinator notes:
  with PR #1210 not ported, it stays per engine. How it could be shared later: the two copies run the same algorithm
  (portal filter by interpolation mode, opacity, flip state and water pairing; the bounding box with its one-unit
  growth; the signature; the per-candidate re-read of the reference color) over different room, vertex, portal and
  color types. A clean shape is a matcher over a small neutral view of the compiled rooms (world positions as
  `Vector3`, which reproduces both the classic integer and the TombEngine float comparisons exactly, portal corners,
  flags) with a rules object for the color: the color of a vertex, and the blend of two colors (classic: 13-bit
  grayscale for TR1/TR2, 16-bit, the 24-bit NG pair or the TR5 32-bit color; TombEngine: the float average).
- **Static mesh merging and imported geometry** of `BuildRoom`: they make vertices from other sources with other
  rules (classic positions rounded, TombEngine floats, normals, shades as effects); not the `GetOrAddVertex` path and
  not in this item.

## Disagreements between the copies (for the owner, not fixed)

- **Portal shading compares TombEngine positions as floats but keys them as integers.** The TombEngine `MatchDoorShades`
  compares vertex positions as floats (`room.Info.X + v1.Position.X == ...`) but stores the matched color under the
  truncated integer position (`(int)v1.Position.X + room.Info.X`). Merged static meshes and imported geometry can have
  vertices off the integer grid: two such vertices a fraction apart share one key, so the later match overwrites the
  earlier. The classic compiler works in whole units throughout. Kept per engine.
- **TombEngine never blends in grayscale** (`MatchDoorShades(..., false, ...)`); the classic compiler does for TR1 and
  TR2. A format difference, not a bug.
- **`TombEngineVertex.IndexInPoly`** (the corner of the face that first added the vertex, kept by
  `TombEngineRoomGeometryRules`) is never read and not written to the level. Removing it changes no level file, but
  the G5 golden lists every field of a compiled vertex, so its text would change; left for a cleanup that regenerates
  that golden with this reason.
- The TombEngine step that applies the matched colors assigns `v.Color` twice in a row (harmless).

## Tests run on Linux

- Full solution build: 0 errors, 963 warnings (the same count as the base commit; none in touched files).
- `Tools/CloudSession/run-tests-linux.sh TombLib.Tests` with the compiler, pathfinding, room geometry, architecture,
  room vertex, portal shade and shade signature tests: all pass, including the classic and TombEngine compiled output
  goldens (G4/G5, ImportedGeometry included), the new exact room vertex goldens, the TombEngine collision goldens, the
  pathfinding goldens, the G3 room geometry goldens (which hold `GetGeometryStatistics`), `RoomVertexMergeTests`,
  `PortalShadeMatchTests` and `TombLibLayeringTests`.
- `newfail.sh` over TombLib.Tests (834 of 970 pass), TombEditor.Core.Tests, TombIDE.Core.Tests and WadTool.Tests: no
  failure outside the Linux baseline.

## To check on Windows

- `TombLib.Tests`, category `WindowsGolden` (`TheCompiledFile...WhatTheWindowsGoldenSays` for classic and TombEngine):
  those goldens are not committed yet. When they are written, write them from the base commit and from this branch
  and compare (the sharing step changed no byte on Linux).
- `RoomVertexGoldenTests` was written on Linux. The vertex colors come from the relight, which calls `Math.Cos` and
  `Math.Sin` for spot and sun lights (C runtime), so the last bits of some colors may differ on Windows. If the test
  fails there, run it on the base commit first: if it fails the same way, the Windows run is authoritative
  (section 5.3): regenerate there with `TE_UPDATE_GOLDENS=1` and say so.
- `TombEditor.Tests` that read room statistics need WPF (Linux baseline); the statistics themselves are covered by the
  G3 goldens on Linux.
- By hand: the room vertex and face counts in Tomb Editor's status bar (they come from `GetGeometryStatistics`) for a
  room with ceilings, double-sided faces and a missing texture, before and after; compile a TR4 and a TombEngine level
  with portals between rooms of other light and look at the seams in game if you want an end-to-end check.

## Library candidates (IDEKit)

None: the item is suite compiler code.
