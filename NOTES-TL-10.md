# NOTES: TL-10, shared golden fixtures

Tests only; no product code changed and no golden file changed.

## What was built

- `Tests/Shared/Characterization/` now holds the fixtures that TombLib.Tests, TombEditor.Tests and WadTool.Tests
  share, all in namespace `TestSupport`:
  - `FixtureLevel.cs` (with `FixtureKind` and `FixtureHandles`): the level-building part of the old TombEditor fixture,
    moved with `git mv`. The editor part stays in TombEditor.Tests as `Characterization/FixtureEditor.cs`
    (`FixtureEditor.Create(kind)`, plus `ImmediateSynchronizationContext`, namespace unchanged).
  - `WadFixture.cs`, `WadTextDump.cs`: moved from WadTool.Tests with `git mv`, content unchanged.
  - `CatalogSetup.cs`: moved from WadTool.Tests; `CatalogSetup.EnsureLoaded()` replaces both the WadTool copy and
    `Tests/TombEditor.Tests/EngineCatalog.cs` (deleted; its four callers switched).
  - `LevelBuilder.cs`, `RoomBuilder.cs` (new): the one level builder. `LevelBuilder(version)` makes an empty level with
    the catalogs loaded; `AddRoom` (size, position, slot, ceiling), `AddFlipRoom` (the editor's steps, returns a builder
    for the flip room so its shape can differ), `Build`. `RoomBuilder`: `Floor`/`Ceiling` (flat), `FloorSteps`/
    `CeilingSteps` and `FloorSlope`/`CeilingSlope` toward any of the four directions with any height, `FloorCorners`/
    `CeilingCorners` (with diagonal split and split direction), `FloorSplit`/`CeilingSplit`, `Walls` (like the editor's
    `SetWall`: border walls are skipped and diagonal splits removed), `DiagonalWall` (rejects a border wall),
    `Flags` (monkey, box, not walkable, ...), `Portal` (wall, floor, ceiling; opposite portal and flip rooms included),
    `GhostBlock`, `Add` (any object or trigger). Water and the room's no-pathfinding flag are room properties set
    directly. This covers every shape AG-29 lists (steps and slopes of each height and direction, diagonal splits,
    water, monkey swings, portals, flipped rooms, ghost blocks, the no-pathfinding flags).
  - `FixtureLevel` is rebuilt on the builder (same steps in the same order).
  - `ChunkTreeDump.cs` (new): walks a PRJ2/WAD2 file with `ChunkReader`; one line per chunk (id, size), a checksum of
    each leaf, a head checksum for data before children, `maxDepth` to fold deep parents. Parents are found by
    structure: the bytes end in chunks whose ids are in the given set (`Prj2Chunks.ChunkList`,
    `ChunkTreeDump.IdsOf(typeof(Wad2Chunks))`). Sizes and checksums are of the inflated stream.
  - `README.md`: the kit and the builder API, with an example (the example was run on Linux).
- `Tests/TombLib.Tests/TombLib.Tests.csproj` links the whole kit (fixtures, builder, dumps, `Golden`, `LevelTextDump`,
  `LineDiff`, `Invariant`, `TextChecksum`). TombEditor.Tests links `CatalogSetup`, `FixtureLevel`, `LevelBuilder`,
  `RoomBuilder`; WadTool.Tests links `CatalogSetup`, `WadFixture`, `WadTextDump`.
- `Tests/TombLib.Tests/Characterization/ChunkTreeDumpTests.cs`: a changed byte changes only the line of its chunk, a
  compressed file has the same tree, a parent with a head shows its children while look-alike bytes of an unknown id
  stay a leaf, and the saved fixture level dumps with no unknown chunk, no trailing bytes, and rooms, room and sectors
  as nested parents.
- `Tests/TombLib.Tests/Characterization/RoomBuilderTests.cs`: slopes and steps of floor and ceiling toward each of the
  four directions (neighbouring sectors share edge heights; heights rise from the base toward the direction; steps
  are flat rows), `Walls` leaves border walls and removes splits, `DiagonalWall` rejects a border wall, and a portal
  added after `AddFlipRoom` is copied to the flip room with the opposite portal in the other room. A deliberately
  wrong direction mapping and a missing split reset were each caught by these tests (checked by hand, not committed).

- `docs/tomblib-architecture.md` section 5.1 points at the new fixture paths, the builder and `ChunkTreeDump`.

Commits: split the editor part out (content), the move (`git mv`, namespace and usings only), the builder and the
catalog setup (content), the chunk dump and the TombLib.Tests links (content).

## What was checked (Linux)

- Full solution build: 0 errors; no new warnings in touched files (one existing CS8625 in `WadToolUndoTests.cs` moved
  up one line because an unused using was removed).
- `run-tests-linux.sh TombLib.Tests WadTool.Tests TombEditor.Tests` before and after: the same failing tests
  (TombLib.Tests 285 pass now, 282 before plus the 3 new ones; WadTool.Tests 73; TombEditor.Tests 199).
- After the review fixes: `run-tests-linux.sh TombLib.Tests -- --filter FullyQualifiedName~Characterization` passes
  all 21 tests (4 `ChunkTreeDumpTests`, 17 `RoomBuilderTests`); the whole TombLib.Tests run passes 303 and fails
  only tests in `linux-test-baseline.txt`. Full solution build: 0 errors. The fixture level only calls `Walls` on an interior
  sector with no split, so the `Walls` fix leaves its dump and PRJ2 bytes as they were.
- Goldens byte-equal, checked on Linux with a temporary test (not committed): the `LevelTextDump` of the fixture level
  (TombEngine and TR2) and the bytes of its PRJ2 save are identical before and after the builder rewrite; PRJ2 saving
  of the fixture is deterministic over two runs. On Linux the dump differs from `FixtureLevel.txt` only in path
  separators of default settings (`Path.Combine`), the same before and after, so that is the platform, not this change.
- WadTool goldens: with the Linux `libblake3_dotnet.so` copied into the test output by hand, 48 of 49 WadTool
  characterization tests pass on Linux (all goldens equal); `ImportMesh_ObjFileAsStatic` fails only because the
  Assimp native library for Linux is not in the output.

## Check on Windows

- TombEditor.Tests: `CommandEffectsTests` (`TheFixtureLevelIsWhatTheGoldenSays`,
  `TheLegacyFixtureLevelIsWhatTheGoldenSays`, `TheDumpOfTheFixtureDoesNotDependOnTheCultureOfTheThread`, every command
  case), `UndoRoundTripTests`, `UndoRoundTripThroughTheHostTests`, `RandomCommandTests`, the `Composition` and
  `Surfaces` tests, `RoomStructureUndoTests`, `EraserBrushUndoTests`, `EditorLevelBuilderTests`. All without
  `TE_UPDATE_GOLDENS`; no golden may change.
- WadTool.Tests: the `Characterization` tests and the tests in the project root that use `WadFixture`.
- TombLib.Tests: `ChunkTreeDumpTests`, `RoomBuilderTests` (both also pass on Linux).

## For other branches

- `FixtureLevel.CreateEditor(kind)` is now `FixtureEditor.Create(kind)`; `EngineCatalog.EnsureLoaded()` (TombEditor
  tests) and `CatalogSetup.Ensure()` (WadTool tests) are now `CatalogSetup.EnsureLoaded()`.
- `FixtureLevel`, `FixtureKind`, `FixtureHandles`, `WadFixture`, `WadTextDump` and `CatalogSetup` are in namespace
  `TestSupport`; a test file that uses them needs `using TestSupport;`.
- AG-29: build the synthetic pathfinding levels with `LevelBuilder`/`RoomBuilder` (TombLib.Tests links them). TL-11 to
  TL-14: the fixture level, the wad fixture, the dumps and `ChunkTreeDump` are linked into TombLib.Tests.

## Found in passing (not changed)

- `ChunkWriter` with `Compression.Zlib` writes an empty compressed block: `Dispose` deflates `_writer.BaseStream`
  without flushing `BinaryWriterFast` or rewinding the memory stream. No writer uses compression, so nothing is
  affected; the test builds its compressed file by hand.
- A PRJ2 save and load of a built level changes some settings: null `FontTextureFilePath`, `SkyTextureFilePath`,
  `Tr5ExtraSpritesFilePath` come back as empty strings, null `GameEnableExtraBlendingModes` as `false`, and
  `LevelFilePath` is set. The rooms come back identical. TL-11 has to allow for this when it compares dumps.
- `run-tests-linux.sh` does not copy the Linux natives of Blake3 and Assimp, so the wad tests fail on Linux for that
  reason alone (see above).

## Left out

- The AG-29 levels themselves: AG-29 writes them with the builder.

## Library candidates (IDEKit)

None.
