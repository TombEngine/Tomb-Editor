# NOTES TL-22 to TL-24: TombLib.Data, its Linux tests and the documentation

Items TL-22, TL-23 and TL-24 of `docs/tomblib-architecture.md`, on branch `agents/TL-22-24` from `8495a4904`.
No agent commands: this item adds no command, query or setting.

## What was built

Commits, in order:

1. `Move the level and wad data of TombLib into TombLib.Data` (TL-22): `git mv` of 338 files (Core, Wad and LevelData
   of the layering map, with the embedded resources) from `TombLib/TombLib` to `TombLib/TombLib.Data`, same folders, no
   content change (every rename is 100%). New `TombLib.Data.csproj` (`net10.0`, root namespace `TombLib`, `Nullable`
   disable, `AllowUnsafeBlocks`, `LinkGlobalPaths`, the packages of the moved code, the catalogs linked from
   `TombLib/TombLib/Catalogs` with the same output paths, the embedded resources with explicit `LogicalName`). New
   `TombLib.csproj`: references `TombLib.Data`, keeps DirectXTexNet, SkiaSharp, RecyclableMemoryStream,
   System.IO.Hashing and the System.IO.Pipelines anchor, no longer links `GlobalPaths` (no code left there uses
   `DefaultPaths`). Solution entry.
   - Found by the compile: the compilers use two internals of the moved code (`TextGrid` of the level text views in
     `EnemyZoneMap`, `QuantizationHelper.ConvertAlpha` in `Compilers/Textures.cs`), so `TombLib.Data` has
     `InternalsVisibleTo TombLib`. Making the two public instead is a small follow-up if the owner prefers it.
2. `Name the root namespace of TombLib.Data among the namespace exceptions`: the AGENTS.md exception line.
3. `Scan TombLib and TombLib.Data in the layering tests` (TL-24, layering map): the source scan reads both projects,
   each file relative to its project folder, so the map and the exception lists keep their entries. `TargetLibrary`
   names the project that compiles it; new test `EverySourceFile_SitsInTheProjectOfItsLibrary`; the map entries must
   exist in the project of their library. Checked by hand that a file in the wrong project fails the new test.
4. `Say where the JPEG and GIF decoder comes from now that TombLib.Data holds the decoders`: remarks of
   `SkiaImageDecoder` and `ImageDecoders`. Behavior note: the SkiaSharp decoder registers itself through a module
   initializer of the TombLib assembly. Before the split a decode always ran TombLib code first; now a decode through
   `TombLib.Data` alone reads no JPEG or GIF until TombLib code has run. TombEditor, WadTool, SoundTool and TombIDE all
   touch `SuiteUserData` (TombLib) at the start of `Main`, so the applications behave as before.
5. `Split the image decoding goldens by the decoders they need` (content, before the test move): the SkiaSharp and
   platform goldens go to `NativeImageDecodingGoldenTests` in TombLib.Tests, which adds the SkiaSharp decoder in its
   `ClassInitialize`; `Golden.VerifyForPlatform` in the shared kit replaces the private helper. Golden files unchanged.
6. `Move the PRJ2, WAD2 and image goldens into TombLib.Data.Tests` (TL-23): new `Tests/TombLib.Data.Tests` (`net10.0`,
   references `TombLib.Data` only). Moved with their golden files (all 100% renames): `Prj2GoldenTests` (G1),
   `Wad2GoldenTests` (G2), `ImageDecodingGoldenTests` (managed decoders and embedded pages) and `PngWriterGoldenTests`
   (G7), the image corpus; `ImageCorpus.cs` and `ImageDump.cs` to `Tests/Shared/Characterization` (both test projects
   use them). `.gitattributes`/`.gitignore` corpus paths updated. `TombLib.Data` has `InternalsVisibleTo
   TombLib.Data.Tests` (`Prj2Chunks`).
7. `Guard the references of TombLib.Data in an architecture test`: `Tests/TombLib.Data.Tests/Architecture/
   TombLibDataReferenceTests.cs` checks the built assembly: plain .NET, no other suite assembly, no renderer, UI or
   native image decoder (SharpDX, Silk.NET, SkiaSharp, DirectXTexNet, WPF, WinForms), no Windows-only assembly but
   NAudio.Flac (a shrinking list). Windows-only is read from the assembly's `TargetPlatform`/`SupportedOSPlatform`
   attributes: the target framework attribute of a `-windows` build names only .NET and its version.
8. `Run the TombLib.Data tests in the Windows build and on Linux`: a step in `job_build.yml` after TombLib.Tests, and a
   new workflow `.github/workflows/tomblib-data-tests.yml` (ubuntu-24.04, plain `dotnet test`, on pull requests that
   touch the library, its catalogs, its tests or the shared build files, and on demand).
9. `Point the design notes at the level data files in TombLib.Data`: paths in `diagonal-halves.md`, `selection-mask.md`
   and `detail-geometry.md`.
10. `Document the two TombLib projects and where new code goes` (TL-24): new `docs/tomblib.md`; AGENTS.md pointer
    (design documents list and a bullet under Architecture and Composition); work plan (lean split done, C7 exception
    covers `TombLib.Data`, L39 parts done or gone); `tomblib-architecture.md` status of TL-22 to TL-24 and the new
    analysis folder path in section 7.

## What was checked (Linux)

- B: full solution build, Debug x64, 0 errors. Warnings: the non-NuGet warnings of the whole build are the same set as
  at the base once `TombLib.Data/` paths are read as `TombLib/` (340 unique lines both); the 124 warnings of the moved
  and remaining TombLib code are identical (`--no-incremental` build). New NuGet warnings: the known ImageSharp
  advisories now also show for `TombLib.Data` and `TombLib.Data.Tests`, which reference the package.
- TOOLS: ViewRender, StudioViews, DarkUiAbRender, DependencyAudit, AgentReference and IconPipeline build with 0 errors.
- OUT (clean `Build (x64)` before and after the move, Debug): 1845 files before, 1850 after. The same files with the
  same sizes, catalogs included (342 catalog files, identical), plus `TombLib.Data.dll` and `.pdb` in `net10.0` and
  `net10.0-windows` and `TombLib.Data.deps.json` in `net10.0`. Changed sizes, all expected: `TombLib.dll` 2293248 ->
  541696 (and its `.pdb`), `TombEditor.dll` and `TombLib.WPF.dll` +512 bytes (an assembly reference to TombLib.Data),
  the `.deps.json` of the assemblies above TombLib (+371 bytes each) and their `.pdb` files (+40 to 44 bytes).
  Not from this change: a later rebuild after the TOOLS builds had `SharpVectors.Model.dll` from another target folder
  of the package (1073664 -> 1073152 bytes); the icon tool and TombLib.Icons write different builds of it into the
  shared folder, last writer wins.
- GREP: `TombLib/TombLib/` paths in Tests, Tools, .github and Installer name only what stayed (`Catalogs`,
  `LevelData/Compilers/...`); the layering scan root was the one path to fix. In docs, the level data paths of three
  design notes were updated; `tomblib-architecture.md` keeps its historical paths where they describe the plan.
- Tests on Linux:
  - `dotnet test Tests/TombLib.Data.Tests` with no script, Debug and Release: 33 passed (29 moved goldens and tests,
    4 reference checks); the moved goldens ran three times without a difference.
  - With `Tools/CloudSession/run-tests-linux.sh` and the baseline check: TombLib.Tests (936 tests, 0 new failures;
    the layering tests pass), TombEditor.Core.Tests, TombIDE.Core.Tests, WadTool.Tests, SoundTool.Tests,
    TombLib.Workbench.Tests, TombLib.Scripting.Tests, TombEditor.Tests: 0 new failures each.
  - TombLib.Rendering.Graphics.Tests (plain `dotnet test`): 10 passed, 23 skipped (no Vulkan driver here).
  - `NativeImageDecodingGoldenTests` alone (filter): both pass, so the explicit SkiaSharp registration works.

## Not verified, check on Windows

- T-all on Windows, including the new `TombLib.Data.Tests` (CI step) and TombLib.Tests. The embedded pages golden of
  `ImageDecodingGoldenTests` has no Windows file yet (`Embedded.Windows.txt`), so it is inconclusive there, as before.
- Release build and OUT on Windows (`Build (x64)` of a Release build): the same file set plus TombLib.Data; check that
  `bzPSD.dll`, `NAudio.Flac.dll` and the catalogs are still next to `TombEditor.exe`, and that the release package
  script (`Installer/Velopack/Pack-Suite.ps1`) passes its required-files check.
- SMOKE: start Tomb Editor, WadTool, SoundTool and TombIDE from the build output. In Tomb Editor open a level whose
  textures include a JPEG or GIF (SkiaSharp decoder registered by TombLib), compile it for a classic engine and for
  TombEngine (compilers use the internals of TombLib.Data), and open the level settings (catalogs, default font and sky
  pages from the embedded resources). In WadTool load a wad with a texture from a file and play a FLAC sample.
- The new Linux workflow has not run on GitHub; run it once with `workflow_dispatch`.

## Left out, and why

- G3 (room geometry goldens, TL-13) stays in TombLib.Tests: every dump includes the counts of
  `RoomGeometryStatistics.GetGeometryStatistics`, which is compiler code in TombLib, and the goldens must stay byte for
  byte the same. It can move with the compiler tests if the compilers get a project of their own (full split), or once
  the statistics leave the dump in a deliberate golden change.
- The SkiaSharp (JPEG, GIF) and platform decoder goldens of G7 stay in TombLib.Tests: they need the image layer in
  TombLib, and `TombLib.Data.Tests` references `TombLib.Data` alone on purpose.
- The full split (TL-30 to TL-34) is optional and not part of this item.
- `InternalsVisibleTo TombLib` on TombLib.Data could be replaced by making `TextGrid` and
  `QuantizationHelper.ConvertAlpha` public; left as is to keep the move free of content changes.

## Library candidates (IDEKit)

None. Nothing in this item needed a library feature.
