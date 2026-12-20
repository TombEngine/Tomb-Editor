# NOTES: BUG-01, compiler vertex merge

## What was built

The level compilers merged room vertices by hash code alone. `GetOrAddVertex` kept a `Dictionary<int, int>` (TombEngine)
or `Dictionary<int, ushort>` (classic) keyed on `GetHashCode()` with no equality check, so two different vertices whose
hashes collided became one vertex and deformed the room. The TombEngine hash was `HashCode.Combine`, which is seeded per
process, so which vertices collided changed from run to run. No agent command is involved; this is a compiler fix.

- `TombLib/TombLib/LevelData/Compilers/Geometry/VertexMerger.cs` (new): appends vertices to a list so that equal vertices
  share one index. A dictionary with a real equality comparer decides; distinct vertices keep first-seen order.
- `Geometry/TombEngineRoomVertexComparer.cs` (new): TombEngine room vertices are equal when position and color are equal.
- `Geometry/ClassicRoomVertexComparer.cs` (new): classic room vertices are equal when every field of `tr_room_vertex` is
  equal (position, `Lighting1`, `Attributes`, `Lighting2`, TR5 `Color`, `Normal`, `IsOnPortal`).
- `Compilers/Util/StableHash.cs` (new): an FNV-1a combination of 32-bit words, the same in every process. Floats go
  through `float.GetHashCode`, which is not seeded and gives zero and negative zero (and every NaN) one hash.
- `TombEngine/Rooms.cs` and `Compilers/Rooms.cs`: `GetOrAddVertex` takes a `VertexMerger` instead of the dictionary and
  list. The TombEngine one is now `internal static` (and `NormalizeColorRange` static) so tests can call it.
- `GetGeometryStatistics` (the editor's vertex and face count estimate, which repeats the classic merge) uses the same
  merger. It no longer lives in `Room.cs`: a separate move commit made it an extension method in
  `LevelData/Compilers/RoomGeometryStatistics.cs` (namespace `TombLib.LevelData`, seam S14 of
  `docs/tomblib-architecture.md`), so the level model names no compiler type and the `Room.cs` entry left
  `TombLibLayerExceptions`. Its caller (`TombEditor/Editor.cs`) is unchanged. The TombLib layering test would fail with
  the merger named from `Room.cs`.
- Nullable: the new files enable it; the touched members of the legacy files (both `GetOrAddVertex`,
  `ShadeMatchSignature`, `FloordataSequence`) sit in scoped `#nullable enable` / `#nullable restore` blocks, as `Room.cs`
  and `Level.cs` do. `RoomGeometryStatistics.cs` enables it for the whole file; the TombEngine check of the texture
  span went into a small helper so that the null-conditional read does not make every later `room.Level` a warning.
- `FloordataSequence` is now `internal` instead of `private` so that tests can reach it.

### The same flaw elsewhere in the compilers, also fixed

- `ShadeMatchSignature` (`Compilers/Structs.cs`, the key of the portal shade matching dictionaries of both compilers):
  `Equals` compared hash codes only, and the hash was a string hash (seeded per process). It now compares position,
  alternate group and water flag, with a stable hash.
- `FloordataSequence` (`Compilers/FloorData.cs`, the key of the aggressive floordata packing dictionary): same flaw, so
  two different floordata sequences with colliding string hashes could share one entry (wrong floor data, differing per
  run). It now compares both entry lists, with a stable hash. The old string form also made the FD list `[1, 2]` with
  plugin list `[3]` equal to FD list `[1, 2, 3]` with an empty plugin list; they are no longer equal.

### Decisions about the TombEngine key

- The key is position and color. `IndexInPoly` is not part of it: it is written once and never read anywhere, and the
  polygons that share a vertex also share its averaged normal (the `NormalHelpers`), so keying on the corner index would
  split every shared corner and turn smooth normals into faceted ones. That would be a change of output, not a fix.
- `IsOnPortal` is always `false` when the merge runs (it is set later, in `MatchDoorShades`), so it is not part of the
  key either.
- Color is part of the key. `RoomGeometry.Relight` averages colors over all vertices at one position, so in practice
  a position has one color and the vertex count does not change (a test checks this on a lit room with uneven floors).
  If a position ever carried two colors, both are now kept instead of the first one silently winning.
- The position compares the exact float. The old hash truncated to `int`, so two positions within the same unit were
  merged; room geometry positions are whole numbers, so this makes no difference for normal rooms.

### Output differences against the old code

Output differs only where the old code merged vertices that are not equal:
- hash collisions (the bug; random per run for TombEngine, fixed per input for classic);
- classic: vertices that differ only in `Lighting2` (TRNG with 32-bit room lighting packs the high color bits there, and
  the old hash left `Lighting2` out), or only in the TR5 `Color`;
- TombEngine: positions that truncate to the same integer, or the same position with two colors (see above).
Vertex order is unchanged: distinct vertices keep first-seen order, as before.

There is no golden of compiled level output in the repository (G4 and G5 of `docs/tomblib-architecture.md` are not
written yet), so no golden changes.

## Tests (run on Linux)

Rebased on the integration branch (with TL-00 and the renderer). `Tools/CloudSession/run-tests-linux.sh TombLib.Tests`:
353 passed, 99 failed, 8 skipped; every failure is in `Tools/CloudSession/linux-test-baseline.txt` (WPF or Windows).
`TombLibLayeringTests` (the layer guard, including `LayerExceptions_AreStillNeeded`) passes. New tests, all passing on
Linux; none needs Windows:

- `Tests/TombLib.Tests/LevelData/Compilers/Geometry/RoomVertexMergeTests.cs`
  - `TombEngineKeepsDistinctVerticesWithEqualHashCodesApart`, `ClassicKeepsDistinctVerticesWithEqualHashCodesApart`:
    search a seeded random sequence for two different vertices with equal comparer hash codes and feed them through the
    compilers' `GetOrAddVertex`; they stay two vertices.
  - `TombEngineMergesEqualVerticesWhateverTheirCornerInThePolygon`: equal vertices merge even with another corner index;
    another color is another vertex.
  - `TombEngineMergesARelitRoomIntoOneVertexPerPositionInFirstSeenOrder`: a 20 by 20 room with random floor and ceiling
    heights and a light; the merged list equals a first-seen distinct reference and has one vertex per position.
  - `ClassicMergesEqualVerticesAndKeepsColorsApart`: TR5 room, one vertex per position, another color is another vertex.
- `Tests/TombLib.Tests/LevelData/Compilers/ShadeMatchSignatureTests.cs`: signatures with equal hash codes are different
  keys; signatures with equal fields are one key.

- `Tests/TombLib.Tests/LevelData/Compilers/FloordataSequenceTests.cs`: sequences with equal hash codes are different
  keys; sequences with equal entries are one key and other floordata or plugin entries are another; FD `[1, 2]` with
  plugin `[3]` is not FD `[1, 2, 3]` (the old string hash made them equal).

There is no test that runs two processes. Determinism across runs follows from the equality: every merge and lookup now
decides by real equality. The dictionaries keyed on vertices and signatures are only looked up; the floordata packing
enumerates its keys to write them, but a `Dictionary` that is only added to enumerates in insertion order. So hash
values cannot reach the output; the stable hash only keeps the dictionary layout the same on every run.

## Not verified / check on Windows

- Compile a real TombEngine level and a TR4 or TRNG level before and after on Windows and compare in game.
- For TombEngine, compile the same level twice, in two separate editor runs, and compare the `.ten` files without bytes
  8 to 11. Those four bytes of the header (after `TEN\0` and the compiler version) are the hashed machine name for the
  quick start (`Environment.MachineName.GetHashCode()` in `TombEngine/TombEngine.cs`), a string hash that differs on
  every run by design: the editor passes the same hash to the engine, which compares the two. With those bytes left
  out, the files should be byte-identical. The compiler version bytes (4 to 7) also differ between editor builds.
- With aggressive floordata packing on (classic), the compiled floordata should be unchanged for an ordinary level.
- The full solution builds on Linux with 0 errors; the apps were not run.

## Left out

- The hashed machine name in the `.ten` header (see above) stays per process. It is not part of the vertex merge, and
  the engine compares it with the hash the editor passes on the command line, so it must stay as it is.
- `TombEngineVertex.GetHashCode` still uses `HashCode.Combine` (seeded) and `TombEngineVertex ==` still compares
  position only. Nothing hashes `TombEngineVertex` any more, and changing its equality is outside this fix.
- Texture comparison fallbacks that compare `GetHashCode()` of two textures
  (`TombEngineTexInfoManager.ParametersSimilar`, `TexInfoManager.ParentTextureArea.ParametersSimilar`): not a vertex
  merge and not a dictionary key; the textures there override their hash codes, and changing it would change texture
  packing. Worth a look separately.
- The imported geometry merge in both compilers scans the list with real equality (no hash); it is correct and was not
  touched.
