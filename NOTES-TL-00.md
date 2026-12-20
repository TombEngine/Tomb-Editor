# NOTES-TL-00: TombLib layering ratchet test

Item TL-00 of `docs/tomblib-architecture.md`. Tests only; no production code changed.

## What was built

- `Tests/TombLib.Tests/Infrastructure/TombLibSourceScan.cs`: a Roslyn syntax scan (no compilation) of every `.cs` file under
  `TombLib/TombLib`. Per file it records the TombLib types it names (resolved through the enclosing namespaces, the using
  directives and written qualifiers, so `LevelData.Level` inside `namespace TombLib` counts, with a leading alias of a using
  directive expanded, so `LD.Room` after `using LD = TombLib.LevelData` counts), the System.Drawing types it names,
  the dotted names it writes (for `SharpDX`, `DirectXTexNet`, `Microsoft.Win32`, `NLog`), the identifiers it uses, and whether it
  declares native interop (`DllImport`, `LibraryImport`, `extern`, `ComImport`). Comments and literals never count. Each file is
  parsed with and without `DEBUG`. A member, parameter or local with the name of a type hides the type in an expression (as C#
  does), but not in a type-only position, which removed the one false edge the scan found (`RoomGeometryExporter.Model`).
  The member name of a conditional access (`holder?.Level`) and the first name of an extended property pattern
  (`{ Room.Level: null }`) are members of a value, never types.
  The GDI+ type list comes from the `System.Drawing.Common` assembly by reflection; the primitives are the types of
  `System.Drawing.Primitives`.
- `Tests/TombLib.Tests/Architecture/TombLibLayerMap.cs`: folders and single files mapped to the five target libraries of
  section 4.1 (full split), ranked `TombLib.Core < TombLib.Wad < TombLib.LevelData < TombLib.LevelData.Compilers < TombLib`.
  Longest entry wins. Single-file overrides: the SharpDX-free cameras, `Spline`, `Material`, `IRenderableObject` (Core);
  `Wad/Catalog/` (Core); `AnimatedTextureSet`, `NgEncryption` (Wad); `RoomGeometryExporter`, `ResourcesC/` (LevelData);
  `WadSoundPlayer`, `LevelSettingsWatcher`, the app-support files of `Utils/`, `Services/`, `Input/` (TombLib).
- `Tests/TombLib.Tests/Architecture/TombLibLayerExceptions.cs`: the named exceptions, one entry per file with a reason and the
  exact higher types it may still use (so a new use of another higher type in the same file still fails), the platform
  allow-list per API with a reason, and the list of files `Utils/` already holds.
- `Tests/TombLib.Tests/Architecture/TombLibLayeringTests.cs` (10 tests):
  - `EverySourceFile_BelongsToALibrary`, `EveryMapEntry_NamesAnExistingFolderOrFile`, `NoTombLibType_IsSplitAcrossLibraries`.
  - `NoFile_UsesAHigherLibrary` and `LayerExceptions_AreStillNeeded` (a stale entry fails: the list only shrinks).
    Reads of `ImportedGeometry.DirectXModel` / `DirectXTexture` count as uses of the renderer types they hand out, even without
    the type name written.
  - `PlatformApis_StayInTheFilesThatAlreadyUseThem` and `PlatformExceptions_AreStillNeeded`: System.Drawing beyond the
    primitives, SharpDX, DirectXTexNet, `Microsoft.Win32`, native interop.
  - `NewUtilsFiles_UseNoOtherTombLibCode`: a file new in `Utils/` may name no other TombLib type (section 7).
  - `AnalysisAndPathfindingCode_StaysPure`: `LevelData/Analysis/` may use only `Color` and `Point` of System.Drawing, no
    NLog, and no type declared in `Graphics/` or `LevelData/Compilers/`; `LevelData/Compilers/Pathfinding/` no
    System.Drawing at all and no type declared in `Graphics/`. The forbidden folders are checked by where a type is
    declared, not by its library or namespace: the cameras, `Spline`, `Material` and `IRenderableObject` of `Graphics/`
    map to TombLib.Core, so the layer test alone lets them through, and `Spline` is in namespace `TombLib`, not
    `TombLib.Graphics` (which is why the review's suggested namespace prefix was not used).
    `PlacementRules_CatchRendererAndCompilerTypes_WhateverLibraryTheyMapTo` runs the same rules on probe sources.
  Each failure message names the rule, the file, the type or API, and the library and folders where the code should go.
- `Tests/TombLib.Tests/Infrastructure/TombLibSourceScanTests.cs` (6 tests): relative qualified names count and comments do
  not; member names hide types in expressions only; a conditional access or property pattern member is not a type; a name
  behind a namespace alias (`LD.Level`, `LD::Level`) is a use; `#if DEBUG` code is seen; usings, attributes and Win32 names
  are found.
- `Tests/TombLib.Tests/TombLib.Tests.csproj`: `Microsoft.CodeAnalysis.CSharp` package (same version property as
  TombLib.Scripting.Tests).

## Measured edges versus section 2.1

The scan reproduces the cycles of section 2.1 with these differences:

- `Utils/IDialogDescription.cs` does not use `Tr4Wad` (an unused `using TombLib.Wad.Tr4Wad`); the plan's lexical scan
  counted it.
- `GeometryIO/RoomGeometryExporter.cs` has an unused `using TombLib.Graphics`; no edge.
- Added hidden edges the plan's scan could not see: `LevelData/Room.cs`, `LevelData/Instances/ImportedGeometryInstance.cs`,
  `LevelData/Compilers/Rooms.cs` and `LevelData/Compilers/TombEngine/Rooms.cs` read `ImportedGeometry.DirectXModel` (renderer
  `Model`). These are part of the imported-geometry seam.
- Edges that the target map already resolves need no exception: `Ray -> ArcBallCamera`, `WadMesh -> Material`,
  `WadTexture : IRenderableObject`, `Wad2 -> AnimatedTextureSet`, `TrLevel -> NgEncryption`, compilers -> `Spline`.

## After the new renderer was merged

The new renderer (`wpf_new_renderer`, merged into the agent work after wave 1) removed SharpDX and the Direct3D model types
from `TombLib/TombLib`, so the lists shrank to match (`LayerExceptions_AreStillNeeded` and `PlatformExceptions_AreStillNeeded`
named every stale entry):

- `Platform`: the three SharpDX entries are gone (the Direct3D 11 renderer files of `Graphics/`, `Graphics/Material.cs` and
  `LevelData/ImportedGeometry.cs`). The SharpDX rule stays, so a new use still fails.
- `Layering`: `LevelData/ImportedGeometry.cs` keeps only `TombLib.Graphics.Submesh`; `Room.cs` keeps only its compiler types;
  the entries of `ImportedGeometryInstance.cs`, `Compilers/Rooms.cs` and `Compilers/TombEngine/Rooms.cs` are gone.
- `ImportedGeometry.DirectXModel` now hands out `ImportedGeometry.Model`, a type of the level model, and `DirectXTexture` no
  longer exists, so the list of members that hand out a higher type (`s_exposingMembers`) is empty. The hidden edges of the
  imported-geometry seam listed above are therefore gone too.

After the change all 16 layering and source-scan tests pass on Linux.

## Tests run on Linux

- `Tools/CloudSession/run-tests-linux.sh TombLib.Tests -- --filter "FullyQualifiedName~TombLibLayering|FullyQualifiedName~TombLibSourceScan"`:
  16 of 16 pass (after the review fixes).
- Full `TombLib.Tests` run (after the review fixes): 298 pass, 95 fail; the 87 distinct failing names are all in
  `Tools/CloudSession/linux-test-baseline.txt` (WPF). `RepositoryHygieneTests` pass with the new files committed.
- Checked by hand that the tests fail with the intended messages: probe files with a renderer type, a `DirectXModel` read, a
  `Bitmap`, NLog and `Size` in `LevelData/Analysis/`, a `Point` in `LevelData/Compilers/Pathfinding/`, a new `Utils/` file
  naming `Level`, and a file in an unmapped folder using the registry; and bogus or stale exception entries. All removed.
- Full solution build: 0 errors, no warnings in the new files.

## To check on Windows

- Run `TombLib.Tests` with the filter above. The tests need no WPF; the only platform difference is that
  `System.Drawing.Common` comes from the Windows Desktop runtime instead of the 6.0 package. Its exported GDI+ types should
  match; if `PlatformExceptions_AreStillNeeded` or `PlatformApis_StayInTheFilesThatAlreadyUseThem` differ between the two,
  the type list is the cause.

## Not done, and how to update

- Only files under `TombLib/TombLib` are scanned. Sources the project links from elsewhere are outside the scan:
  `SharedSources/GlobalPaths.cs`, compiled in through `LinkGlobalPaths`, holds a shell32 `DllImport`
  (`DefaultPaths.SystemDirectory`) that the platform rule neither lists nor guards.

- No mapping for `LevelData/TRVersion.cs` (section 4.4, S1): the file does not exist yet, and the map rejects entries for
  missing paths. The change that splits `TRVersion` out adds `("LevelData/TRVersion.cs", TargetLibrary.Core)` and deletes the
  `TRVersion` exceptions, which then fail as stale.
- The map follows the full split (section 4.1). For the lean cut, Core, Wad and LevelData become one assembly; the exceptions
  between them then stop mattering for the build but still mark the seams of the full split.
- `Services/` and `Input/` are mapped to `TombLib` (app support), as the plan's leaves; nothing below uses them, so another
  placement would change no result.
- When the split moves files, update the map paths (a moved folder fails `EveryMapEntry_NamesAnExistingFolderOrFile`) and the
  exception paths, and later replace the source scan by the assembly-reference test of section 4.5.

## Library candidates (IDEKit)

None. The scan is suite-specific test code built on Roslyn's public syntax API.
