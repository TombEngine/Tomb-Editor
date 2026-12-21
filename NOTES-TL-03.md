# NOTES: TL-03, single-user relocations out of TombLib

Item TL-03 of `docs/tomblib-architecture.md` (section 3.3 plus the L39 items that touch TombLib core). Branch
`agents/TL-03`, cut from `8d05dcd5e`. No agent command was added or changed: the item only moves code. Built and
tested on Linux only.

## What was built

Each move is a commit with `git mv` and no content change (the layering map of TL-00 and its exception lists, which
name the paths, are updated in the same commit); namespace and `using` fixes follow in commits of their own.

1. **User data helpers into `TombLib/TombLib/UserData/`** (move only): `SuiteUserData`, `SuiteDataMigration`,
   `OldInstallScanner`, `LegacyInstallLocator`. The namespace stays `TombLib.Utils`, as section 3.3 and L39 decide, so
   none of the about 35 callers changes. Their tests already sat in `Tests/TombLib.Tests/UserData/`.
   `TombLibLayerMap` has one `UserData/` entry (TombLib, the Windows top library) in place of the four file entries;
   the Win32 platform exception names `UserData/LegacyInstallLocator.cs`; the four files left `ExistingUtilsFiles`.
2. **`BatchCompileList` into `LevelData/`** (move only): from `LevelData/Compilers/Util/`, so the folder matches its
   namespace `TombLib.LevelData`. The layering map now places it in the level library instead of the compilers, which
   is right for a file that TombIDE.Core writes and Tomb Editor reads; it uses only `XmlUtils`.
3. **`DirectoryUtils` into TombIDE.Core** (`TombIDE/TombIDE.Core/DirectoryUtils.cs`, beside `FolderOperations`): move,
   then namespace `TombIDE.Core`; `Engines/TombEngineQuirks.cs`, its only caller, drops `using TombLib.Utils`.
4. **`LevelSettingsWatcher` and `FileSystemWatcherManager` into Tomb Editor** (`TombEditor/FileWatching/`): move, then
   namespace `TombEditor.FileWatching` for both; `FileSystemWatcherManager` imports `TombLib.Utils` for `PathC` and
   drops two unused imports (`System.Text`, `System.Threading.Tasks`); `Editor.cs` gains `using TombEditor.FileWatching`
   (no member, state or `Editor.Instance` use added).
5. **`TombEngineTexInfoManager` namespace**: `TombLib.LevelData.Compilers` -> `TombLib.LevelData.Compilers.TombEngine`
   (the folder it is in), with its `TextureDestination` enum. Every caller is in that namespace or already imports it
   (`Tests/Shared/Characterization/CompiledPathfinding.cs`), so only the file changes. The path is unchanged, so the
   comment allow-list entry of `RepositoryHygieneTests` still matches.
6. **Plan updated** (`docs/tomblib-architecture.md`): one "done" line each in sections 3.1 (TL-01), 3.2 (TL-02, the
   TL-04 image decoding and `PngWriter`, the dialog enums), 3.3 (TL-03), and a status line under TL-01 to TL-04 in
   section 6.

Not moved because it is already done: `Room.GetGeometryStatistics` is the extension method of seam S14
(`LevelData/Compilers/RoomGeometryStatistics.cs`).

No behavior changes: the moved code is byte for byte the same apart from the namespace lines and imports. No project
file changed and no package was added or removed, so the output folder holds the same files (OUT by reasoning, not by
comparing two rebuilt output folders); TombLib, TombEditor and TombIDE.Core only gain or lose classes.

## Deviations from the plan, with the reason

- **The watchers are in `TombEditor/FileWatching/` with namespace `TombEditor.FileWatching`**, not at the root of
  TombEditor with namespace `TombEditor` as L39 wrote. AGENTS.md puts code that the editor core uses in a top-level
  domain folder whose namespace equals its path, and `FileSystemWatcherManager` had to change its namespace anyway.
  They stay in the `TombEditor` project (nullable disabled) rather than `TombEditor.Core` (nullable enabled): moving
  them to the core project would have needed a nullable rework of both files in the same lane, which is a content
  change the move rules keep out of a relocation.
- **`UserData/` keeps namespace `TombLib.Utils`**, as the plan says. That is one more folder whose namespace differs
  from its path; renaming it to `TombLib.UserData` is a one-commit change of about 35 files (TombEditor, WadTool,
  SoundTool, TombIDE, TombLib.WPF, Tools/ViewRender and the tests) if the owner wants it.

## Checks run (Linux)

- Full solution build (`dotnet build "Tomb Editor.slnx" -c Debug -p:Platform=x64`): 0 errors at the tip. No new
  warning in a touched file (the warnings left in `TombEngineTexInfoManager.cs`, `LegacyInstallLocator.cs` and
  `Editor.cs` were there before: CS8632, CS8073, CA1416).
- Tools that the solution does not build and that reference the moved code's projects: `Tools/AgentReference`,
  `Tools/ViewRender` and `Tools/DependencyAudit` build with 0 errors. `Tests/`, `Tools/`, `.github/` and `Installer/`
  were searched for the old paths and namespaces; only the layering map and exception lists named them.
- Tests with `Tools/CloudSession/run-tests-linux.sh`, compared with `linux-test-baseline.txt`:

| Project | Passed | Failed | Not in the baseline |
|---|---|---|---|
| TombLib.Tests | 815 of 949 | 99 | 0 |
| TombEditor.Core.Tests | 32 of 77 | 0 | 0 |
| TombIDE.Core.Tests | 1184 of 2705 | 1521 | 0 |
| WadTool.Tests | 116 of 303 | 171 | 0 |
| TombEditor.Tests | 220 of 1531 | 1310 | 0 |

- `TombLibLayeringTests` pass (every file mapped, no stale map entry, the exception lists still needed, the Utils list
  matches the folder), and the goldens are unchanged and pass: PRJ2, WAD2, room geometry, image codecs, the rows of
  the classic and TombEngine compile goldens that run on Linux, and the pathfinding goldens. No golden was regenerated.

## Not verified, check on Windows

- Run `TombLib.Tests` (the Windows compile goldens, which skip on Linux, must stay unchanged; the namespace move of
  `TombEngineTexInfoManager` cannot change compiled bytes), `TombIDE.Core.Tests` and `TombEditor.Tests`.
- SMOKE in Tomb Editor with "reload files automatically when changed" on: change a texture, a wad and an imported
  geometry file of an open level on disk and see them reload; edit the configuration file while the editor runs and see
  it picked up.
- TombIDE: create a TombEngine project (the asset copy through `DirectoryUtils.DeepCopy`), and build levels through
  the batch list (`BatchCompileList`) from TombIDE into Tomb Editor.
- The old install offer and the first-start migration of user data (the `UserData/` helpers) behave as before.

## Left out

- `ShellLauncher` stays in `Utils/`: it has four users (TombIDE.Core, Scripting Studio, Workbench.Wpf, TombLib.WPF), so
  it is not single-user code and section 3.3 does not list it. Section 7 would put process code in
  `TombLib.Workbench`; moving it there would let `TombLib.Workbench.Wpf` drop its reference to the whole of TombLib.
  That is a separate lane if wanted.
- The other L39 items are not in this item's scope: DeviceManager, the shader targets, IconPipeline and IconSources
  are outside TombLib core, and the geometry preset service would move *into* TombLib core, which section 7 of the
  plan now sends to `TombLib.Workbench` or the applications instead.
- No tests were added: the item only moves code, and the moved code keeps its behavior; the layering test guards the
  new places.
