# TL-14 and TL-15: goldens of the compiled level files (G4 classic, G5 TombEngine)

Branch `agents/TL-14-15`, cut from `a5c446820`. Built and tested on Linux only. Tests and test kit only; no product
code changed. No agent commands (this item adds goldens, not MCP commands).

## What was built

A full compile of small levels built in code, for every classic game version (TR1, TR2, TR3, TR4, TRNG, TR5, TR1X,
TR2X, TR3X) and for TombEngine, written as golden text in two parts.

Test kit (`Tests/Shared/Characterization/`, namespace `TestSupport`, linked into TombLib.Tests):

- `CompileLevels.cs`: the levels. Ten levels of AG-29's `PathfindingLevels` (steps, slopes, diagonal splits, walls,
  water, monkey swings, wall portals, floor portals, flip rooms, ghost blocks) and three of its own: `Ceilings` (ceiling
  slopes toward each direction, ceiling steps, ceiling diagonal splits per corner with and without the toggled split,
  ceiling splits, a sector whose floor and ceiling are both split, a ceiling portal), `Shading` (rooms of different
  ambient light joined by a wall portal, point, spot, sun, shadow and effect lights, a water room under a floor portal,
  a glowing and moving light effect) and `Objects` (Lara, other moveables, statics, a camera, a sink, flyby cameras, a
  sound source and triggers of several kinds, among them a switch with an extra action). Every face of every room gets
  one of eight areas of a 256x256 texture in memory (some double-sided, some additive), a frame animation (no UV
  rotation, which goes through GDI+) covers three of the areas, and every level gets a wad built in code from
  `WadFixture` (Lara with bones, skin, animations, state changes and commands; a second moveable; two statics; a sprite
  sequence). `FillGameFolder` writes a sound catalog and a generated WAV (a sawtooth tone in the sample rate and bits of
  the game version) into the game folder for the objects level.
- `CompiledLevel.cs`: runs the public `CompileLevel` of `LevelCompilerClassicTR` or `LevelCompilerTombEngine` into a
  game folder under the temporary folder (deleted afterwards), with the working folder set there for the Debug-only
  diagnostic files, and hands the compiler to a callback before it is disposed.
- `CompilerStateText.cs`: reads private fields, properties and methods of a compiler by reflection (a renamed member
  fails with "the test has to follow the change") and writes values as lines: compiler structures field by field in
  declaration order, rooms by name, other editor model objects by type name only, floats with four decimals.
- `CompiledOutput.cs`: the text of one compile.
  - `Portable` (compared on every platform): the warnings; every room (its fields, lists as count and checksum,
    portals in full, helper fields that are not written left out); the floor data words in full; the plugin floor data;
    the object textures and animated textures as the compiler writes them (`WriteTextureInfos`,
    `WriteAnimatedTextures` into memory); meshes, mesh pointers, animations, state changes, dispatches, commands, mesh
    trees, frames, moveables, statics, sprites, cameras, flybys, sound sources, boxes, overlaps, zones, items and AI
    items as count and checksum; the sound map, the sound infos and the loaded samples; the 32-bit texture pages; the
    TRX extra data (the `GenerateTrx*` lists). For TombEngine also the materials as written, the Lua property script,
    and the pixels of every atlas, map and sprite page decoded from the PNG files in the level file (ImageSharp, as the
    owner decided: pixels, not bytes), and the sound part of the media block.
  - `WindowsOnly` (compared on Windows only): the checksum of the whole file; for TR4, TRNG and TR5 the inflated
    texture, font and sky, and geometry blocks; for TombEngine the file without the version and machine-hash bytes,
    the three LZ4 blocks inflated, and the sky page decoded.

Tests (`Tests/TombLib.Tests/LevelData/Compilers/`):

- `ClassicCompiledOutputGoldenTests`: per level, every classic version in one golden.
  `TheCompiledSectionsOfEveryClassicVersionAreWhatTheGoldenSays` (13 cases, `Goldens/<level>.classic.txt`, every
  platform) and `TheCompiledFilesOfEveryClassicVersionAreWhatTheWindowsGoldenSays` (13 cases,
  `Goldens/<level>.classic.windows.txt`, `[TestCategory("WindowsGolden")]`, inconclusive off Windows).
- `TombEngine/TombEngineCompiledOutputGoldenTests`: `TheCompiledSectionsAreWhatTheGoldenSays` (13 cases,
  `TombEngine/Goldens/<level>.tombengine.txt`), `TheCompiledFileIsWhatTheWindowsGoldenSays` (13 cases,
  `<level>.tombengine.windows.txt`) and `TheFileWithTexturesCompressedByDirectXTexIsWhatTheWindowsGoldenSays` (the
  objects level with `CompressTextures`, `Objects.tombengine.compressed.windows.txt`); the last two are
  `WindowsGolden`.

Docs: `docs/tomblib-architecture.md` section 5.1 (the new kit), 5.3 (the traps below) and 10 (the game-folder open
point answered); `Tests/Shared/Characterization/README.md` (the new files and how Windows-only goldens work).

Tooling: `Tools/CloudSession/run-tests-linux.sh` copied the stub assembly of System.Drawing.Common 6.0
(`lib/net6.0`, which throws `PlatformNotSupportedException` everywhere but Windows) instead of its Unix build
(`runtimes/unix/lib/net6.0`). Every compile reads the default font or sky page through GDI+, so nothing compiled on
Linux. The script now copies the Unix build (one line); with `libgdiplus` installed, GDI+ works there.

## What the compilers need (the open point of section 10)

Nothing has to exist in the game folder. The classic compiler warns and assumes TRNG 1.3.0.6 when
`Tomb_NextGeneration.dll` is missing, and empty font, sky and TR5 extra paths take the embedded pages. TombEngine warns
when the game executable is missing and copies the node scripts into `Scripts/Engine/NodeCatalogs` of the game folder.
Samples are looked up in the sound paths of the level settings (the kit points them at `Sound/Samples` of the game
folder). From a wad nothing in particular is needed; a wad with Lara built in code compiles for every engine. Faces
must be textured (untextured faces are skipped), the engine catalogs and `NgCatalog` must be loaded, and an in-memory
level texture needs `ImageC.FileName` (TombEngine keys its materials by it; read from the code, an empty name leaves a
null material that `EnsureUniqueMaterialNames` dereferences).

## Nondeterminism and bugs found (not fixed; also in section 5.3)

- The TombEngine header holds the TombLib version and `Environment.MachineName.GetHashCode()`, randomized per process:
  no two compiles give the same file. The Windows golden leaves bytes 4 to 11 out.
- Debug builds of both compilers write `Portals.txt` (with `File.OpenWrite`, which does not truncate) and
  `OutputDebug\*.png` into the working folder; on Linux the names contain a backslash. The kit sets the working folder
  to the temporary game folder during the compile.
- `LevelCompiler` joins the temporary file path with a hard-coded `\`; on Linux the `.tmp` file lands beside the output
  folder and is moved into place on dispose.
- TR5 compresses samples through the Windows ACM codecs, so a TR5 level with sounds does not compile on Linux; the
  objects level gives TR5 no sound (TR5 sample writing is not covered).
- Five runs of all new tests on Linux (`run-tests-linux.sh TombLib.Tests` with the filter `CompiledOutputGoldenTests`)
  gave no difference; three separate processes gave the same Windows-only text on Linux too, whole files included.

## Not verified

- No golden was written on Windows. The portable goldens were written on Linux; they print floats with four decimals
  and hold no GDI+ output, so they should match on Windows, but a value on a rounding edge of the fourth decimal
  could differ (the C runtime's sine and power can differ in the last bit). If a portable golden fails on Windows, the
  Windows result is authoritative: regenerate there and say so in the commit.
- The `.windows.txt` goldens do not exist yet. The 27 `WindowsGolden` tests compare through `Golden.VerifyOnceWritten`:
  while their golden is missing (and `TE_UPDATE_GOLDENS` is not set) they end inconclusive on Windows too, so the CI
  test job (`job_build.yml` runs TombLib.Tests on windows-latest with no filter) stays green until someone writes them
  there (see below). They are inconclusive on Linux in any case. Once a Windows golden is committed, a difference fails
  on Windows as usual.
- DirectXTex compression (`CompressTextures`) only runs on Windows; its golden is one of the missing ones.
- Imported geometry is not in these levels (it is G8 and needs a device).

## To do on Windows

1. Build, then run `dotnet test Tests/TombLib.Tests/TombLib.Tests.csproj --filter "FullyQualifiedName~CompiledOutputGoldenTests"`
   with `TE_UPDATE_GOLDENS=1` once (the run fails on purpose; before that run the 27 Windows tests are inconclusive),
   review that only `*.windows.txt` files were added and
   that the portable goldens did not change, commit them, and run again without the variable: 53 tests pass.
2. Run the same filter twice more to see that the Windows goldens are stable (the TombEngine machine hash is excluded;
   anything else that moves is a new trap for section 5.3).
3. No UI changed; nothing to open.

## Review fixes

- CI: the Windows-only goldens use the new `Golden.VerifyOnceWritten` (inconclusive while the golden is not written,
  with a message that says to write it on Windows with `TE_UPDATE_GOLDENS=1`), so the 27 tests no longer fail the
  Windows CI job before the goldens exist.
- `CompilerStateText` printed `BezierCurve2` (a `TombLib.Types` class) by its type name, so the blend curves of the
  TombEngine animations and state changes, which `TombEngineMoveable.Write` writes, were missing from the portable
  `moveables` checksum. It now prints a curve as its four points in the order of the file (Start, End, StartHandle,
  EndHandle). The 13 `.tombengine.txt` goldens were regenerated; only their `moveables` line changed (the fixture wad
  has a non-linear blend curve on Lara's walk).
- `CompiledPathfinding` (AG-29) now uses the reflection access of `CompilerStateText` (`Call`, `RequiredField`, and
  `SetField`, moved there) instead of its own copies; `CompiledOutput` uses `RequiredField` too. The AG-29 pathfinding
  goldens are byte-equal (`PathfindingGoldenTests` pass unchanged).
- The `trx texture pages` finding is not a GDI+ leak today: the levels keep the default `TrxTextureBitDepth`, so
  `GenerateTrxTexPages` yields nothing and `PackTextureMap32To8Bit` never runs (every golden holds `n=0`). A comment in
  `CompiledOutput` says so and that an 8-bit depth would belong in the Windows part.
- `CompiledLevel` creates and fills the temporary folder inside the `try`, so it is deleted when filling fails, and
  says that a compile changes the working folder of the process; both test classes are `[DoNotParallelize]`.
- Section 5.2 of `docs/tomblib-architecture.md`: the G4 row points to the answer in section 10 instead of the unsure note.

## Tests run on Linux

- `Tools/CloudSession/run-tests-linux.sh TombLib.Tests -- --filter "FullyQualifiedName~CompiledOutputGoldenTests"`:
  26 passed, 27 skipped (inconclusive: the Windows goldens), five runs in a row, no flicker. After the review fixes,
  the same filter plus `PathfindingGoldenTests`, `RepositoryHygiene` and the layering tests: 58 passed, 27 skipped.
- `Tools/CloudSession/run-tests-linux.sh TombLib.Tests` (whole project): 717 passed, 35 skipped, 99 failed; the
  failures are 91 test names, exactly the TombLib.Tests entries of `Tools/CloudSession/linux-test-baseline.txt` (WPF
  and Windows-only tests). No new failure and none fixed by the System.Drawing change. The same after the review
  fixes. `RepositoryHygieneTests`, `TombLibLayeringTests` and `DependencyLayeringTests` pass.
- Full solution build (`dotnet build "Tomb Editor.slnx" -c Debug -p:Platform=x64`): 0 errors, no warning in a touched
  file (the ImageSharp advisories on TombLib.Tests come from the package that TombLib references).

## Left out

- The legacy `.prj`, `.tr4`, `.wad` imports (no fixture files, section 5.2).
- UV-rotating animated textures (GDI+ bicubic resampling): could be a Windows-only golden later.
- Per-sector text of the TombEngine collision (the sectors of a room are a checksum, the classic floor data is printed
  word by word): if the floor data sharing step needs to see where a TombEngine sector differs, the dump can print the
  sectors of a room one per line.

## Library candidates (IDEKit)

None.
