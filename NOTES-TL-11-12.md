# NOTES: TL-11 and TL-12, PRJ2 and WAD2 save and load goldens (G1, G2)

Tests only; no product code changed. Branch `agents/TL-11-12`, cut from `a5c446820`. Built and tested on Linux.

## What was built

### Fixture helper

- `Tests/Shared/Characterization/FixtureLevel.cs`: new overload `FixtureLevel.CreateLevel(TRVersion.Game version)`.
  TombEngine builds the TombEngine fixture; every other version builds the rooms and objects of the legacy fixture
  through `new LevelBuilder(version)`, so the version-specific defaults of a new level (`ConvertLevelExtension`) are
  those of that version. `CreateLevel(FixtureKind)` now calls it with TombEngine or TR2, so the existing fixture and
  its goldens are unchanged (the same code path). README line updated.

### G1, PRJ2: `Tests/TombLib.Tests/LevelData/IO/Prj2GoldenTests.cs`

Goldens in `Tests/TombLib.Tests/LevelData/IO/Goldens/`.

- `TheSavedFixtureLevelOfEveryGameVersionIsWhatTheGoldenSays` (10 cases, `Prj2.<version>.txt`, every
  `TRVersion.Game`: TR1, TR2, TR3, TR4, TR5, TR1X, TR2X, TR3X, TRNG, TombEngine). For the fixture level:
  - asserts that two saves of the same level give the same bytes and that saving does not change the level dump;
  - golden: byte length + FNV checksum + the chunk tree (`ChunkTreeDump`, depth 3: each sector and each object of a
    room is one line with its checksum);
  - golden: what a load changes, as the `LineDiff` of the `LevelTextDump` of the saved level and of the loaded level
    (loaded with `new Prj2Loader.Settings()`, as the editor opens a level);
  - golden: whether a save of the loaded level gives the same bytes, and if not, the chunk tree diff;
  - golden: `LoadFromPrj2OnlySettings`, as the diff of the settings lines of the full load and of a level that holds
    only the settings read alone.
- `AChangedMovementProfileIsSavedInItsOwnChunk_AsTheGoldenSays` (`Prj2.TombEngine.MovementProfile.txt`): the TombEngine
  fixture with a non-default movement profile, so the `TeMovementProfile` chunk (written only when the profile
  differs from the default) is locked too. Its diff from `Prj2.TombEngine.txt` is exactly that chunk and the sizes
  above it.
- `TheObjectsOfARoomSavedAloneAreWhatTheGoldenSays` (10 cases, `Prj2Objects.<version>.txt`):
  `SaveToPrj2OnlyObjects` of the hall's position-based objects (what the editor's clipboard holds as an object group)
  and `LoadFromPrj2OnlyObjects` with the clipboard's settings. Golden: the chunk tree with the run-dependent parts
  left out (see below), the loaded settings as their difference from new settings, and the loaded objects added to an
  empty room, written by `LevelTextDump`.
- The default paths of `LevelSettings` use the platform separator. The tests write them with `\` before saving
  (`PinPathSeparators`: game folder, level file, executable, Lua script, sample folders); on Windows that is a no-op,
  so the goldens are meant to be the same on both platforms.

### G2, WAD2: `Tests/TombLib.Tests/Wad/Wad2GoldenTests.cs`

Goldens in `Tests/TombLib.Tests/Wad/Goldens/`.

- `TheSavedFixtureWadIsWhatTheGoldenSays_AndLoadsAndSavesAgainUnchanged` (`Wad2.Fixture.txt`): `WadFixture.Create()`
  with a pinned `Timestamp`; asserts two saves are identical; golden: the `WadTextDump` diff from the saved wad to
  the loaded wad (only the sounds, which `SaveToStream` does not write: they go to the XML next to a wad file), byte
  length + checksum + full chunk tree, and "save of the loaded wad: the same bytes".
- `TheTombEngineWadLoadsAndSavesAsTheGoldenSays` (`Wad2.TombEngine.txt`): `TombEditor/Resources/assets/Wads/TombEngine.wad2`
  read from the source tree with `LoadFromStream` (keeps the stored stamp). Golden: the full `WadTextDump`; whether a
  save with the stored stamp reproduces the shipped file (it does, byte for byte); then, with the pinned stamp, length
  + checksum + chunk tree at depth 1 (one line per texture, sprite, moveable and static) and "save of the loaded wad:
  the same bytes". Asserts no unknown chunk on load and in the written tree.
- Both tests assert that no texture has a file name, because the writer's relative texture path depends on a static
  field (below).
- `Wad2.TombEngine.txt` is about 1.4 MB (21,500 lines), most of it the text dump of the 60 MB wad. If that is too much
  for the repository, the dump part can be cut to the chunk tree, which still says which object changed.

## Determinism and bugs found (also in `docs/tomblib-architecture.md` section 5.3)

- `SaveToPrj2OnlyObjects` ids objects by room and `GetHashCode()` cut to 22 bits: the bytes, chunk sizes and file
  length differ from run to run. The objects golden shows the objects chunk and its children by id only (`size=*`),
  the file length as `*`, and the settings chunk with sizes but without checksums (its bytes start from new settings,
  whose default paths are platform dependent; the same writer is locked byte for byte by the full-level goldens).
  Two objects of one room with the same cut hash get the same id and the loader drops the second (`TryAdd`): a latent
  clipboard bug, about 1 in 100,000 per golden case for the hall's 9 to 11 objects. Not fixed.
- `Wad2Writer._filename` is static: `SaveToStream` writes relative texture paths against the last file `SaveToFile`
  wrote in the process. The goldens' wads have no texture files (asserted).
- `SetArbitaryRotationsYX` turns a stored X rotation of exactly -90 into Y + 180 on every load (boundary `> 270`). The
  fixture's spot light in the upper room points straight down, so in every version "save of the loaded level" differs
  in that light's chunk (`TeLig5`). Harmless for a light's direction; a flyby camera or imported geometry at -90 would
  turn. Not fixed.
- A full load of a TombEngine level forces `RemapAnimatedTextures` to false; `LoadFromPrj2OnlySettings` keeps the
  stored value (visible in `Prj2.TombEngine.txt`).
- Default `LevelSettings` paths use `Path.DirectorySeparatorChar` (pinned, see above).

Other round-trip changes the goldens show, which look intended:

- null `FontTextureFilePath`, `SkyTextureFilePath`, `Tr5ExtraSpritesFilePath` come back as `''`, null
  `GameEnableExtraBlendingModes` as `false`, null Lua names as `''` (TombEngine), and `LevelFilePath` is set.
- Legacy versions drop Lua names and Lua properties; TombEngine objects lose their `ScriptId` (the TombEngine chunks
  do not store it).
- A texture on a face that has no geometry (the fixture's `Wall_PositiveX_QA` of sector [2,2] of the hall) is not
  saved.
- The ghost block's selected corner (UI state) is not saved.
- A level loaded with `IgnoreTextures` keeps no texture paths, so saving it would lose them. No caller saves such a
  level (SoundTool and WadTool only read a reference level), so it is noted only.

## Tests run on Linux

- Full solution build: 0 errors; no warnings in the touched files.
- `Tools/CloudSession/run-tests-linux.sh TombLib.Tests -- --filter "FullyQualifiedName~Prj2GoldenTests|FullyQualifiedName~Wad2GoldenTests|FullyQualifiedName~ChunkTreeDumpTests|FullyQualifiedName~Prj2MovementProfileTests"`:
  30 tests, run five times after the final change, all pass every time (an earlier version printed the length of
  the objects file and flickered; that is why it is masked now).
- Whole `TombLib.Tests`: 714 pass, 99 fail, all 99 in `linux-test-baseline.txt` (no new failure).
- Whole `TombEditor.Tests` (links `FixtureLevel`): 211 pass, the failures are all in the baseline.
- The goldens were generated with `TE_UPDATE_GOLDENS=1` on Linux and stored with LF.

## Check on Windows

- Run `TombLib.Tests` with the filter above without `TE_UPDATE_GOLDENS`. The goldens are expected to be the same on
  Windows: the bytes hold no MathF, GDI+ or DirectXTex output, the platform paths are pinned, and the level dumps
  appear only as differences between two dumps made on the same machine. If a golden differs on Windows, the Windows
  output is authoritative: regenerate with `TE_UPDATE_GOLDENS=1` and look at what differs (likely a path the loader
  resolves differently, for example the texture or imported geometry path, which name files that do not exist).
- `TombEditor.Tests` `CommandEffectsTests` (`TheFixtureLevelIsWhatTheGoldenSays`, `TheLegacyFixtureLevelIsWhatTheGoldenSays`):
  must still pass unchanged after the `FixtureLevel` overload (they fail on Linux for path separators only, as before).

## Left out

- No product code was changed for the findings above (P2 golden wave rule).
- Legacy `.prj`, `.wad` and TR level import stay uncovered (no fixture files in the repository, as section 5.2 says).

## Library candidates (IDEKit)

None.
