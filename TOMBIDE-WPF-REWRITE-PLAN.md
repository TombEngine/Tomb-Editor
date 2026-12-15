# TombIDE WPF rewrite plan

Written 2026-11-25 at `tomb-gate4` HEAD `74631b030` (`Nickelony/Toolkit-preview.50`, NEW-WPF merged), then
revised after an Opus checkpoint review the same day. This plan turns `TOMBIDE-PROJECT-REDESIGN-SEED.md` into
phases and supersedes it where they differ.

## 1. Inputs and authority

| Source | What it decides |
|---|---|
| Design, revision 10: https://claude.ai/artifact/NZi6YdgdtCx7XUFVVyT9ER (source `tomb-gate4-work\design\tombide-wpf\tombide-wpf-design.html`) | Every view, flow and layout. The newest revision box wins over older notes. |
| Game page design, locked 2026-11-29 (source `tomb-gate4-work\design\tombide-wpf\utilities-redesign.html`) | The Game page that replaces Utilities (8.2): views U01 to U19, the image slots of every engine with their sources, the screen shape previews, the decisions Q1 to Q14. |
| Owner decisions (2026-11-25), restated in section 2 | Data format, engines, architecture, multi-project, dialogs. |
| `C:\Users\Nicke\Desktop\Spec.md` (April 2026) | Feature parity checklist and requirement IDs, minus the deltas in section 3. |
| `tomb-gate4-work\design\engine-spec-research.md` | Inventory of the 72 per-engine behaviors (38 data, 23 parameterized, 11 code quirks), with file:line references. Its "derived manifest" option is rejected. |
| `AGENTS.md` | Coding rules. |

Old TombIDE code (`TombIDE`, `TombIDE.ProjectMaster`, `TombIDE.Shared`) is a feature-parity baseline only. Read it
to learn behavior, then write new code; do not port class layouts.

## 2. Decisions this plan builds on

**Data**
- The new `.trproj` is JSON with `formatVersion`, a JSON Schema and System.Text.Json source generation. The
  extension stays. A file whose first non-blank character is `<` is the XML V1 format.
- V1 migrates one way: the original is kept as `<name>.trproj.v1.bak`, and the user is told clearly. The JSON file is
  the save target after migration. The never-shipped V2 classes are deleted in phase 9 (V1 loads through them today:
  `TrprojFile.FromFile` and `FromLegacy`).
- The project file is `<sanitized project name>.trproj` and is renamed with the project. The display name is kept
  as typed. (Today the file is named after the engine exe and is not renamed.)
- `.trproj` stores the engine id, not a `TRVersion.Game` number.
- TR1 and TR1X are one engine (owner, 2026-11-25): in TombIDE, TR1 always meant TR1X. The catalog has a single
  `tr1x` id. Migration maps a V1 `TR1` project to `tr1x` without checking the exe, and new projects get `tr1x`.
  Very old Tomb1Main projects are still `tr1x`: their old file names (`Tomb1Main.exe`, `Tomb1Main_ConfigTool.exe`,
  `Tomb1Main_gameflow.json5`) are kept as extra names in the `tr1x` record, with no code of their own. If one ever
  needs special code, support is dropped instead.
- A "legacy project structure" is a project with no `Engine` folder and no `PLAY.exe` or `launch.exe` launcher
  (owner, 2026-11-25). It is a project layout, not an engine age: it gets its own notice, and has nothing to do with
  old engine versions such as Tomb1Main.
- App-wide XML configs (`TombIDEProjects.xml`, Tomb Editor configs) stay as they are.

**Engines**
- An in-code catalog: one plain-data `EngineDefinition` record per engine (names, folders, executables, script
  languages, feature flags, update rules). The 11 true quirks live in small services keyed by engine. No
  scattered switches on the engine outside the catalog and those services.
- No community engine spec files, and no design shaped for them.
- Only TombEngine and TRLE are always bundled; the rest are packages. A package source abstraction exists from the
  start: bundled source now, "Install from file..." now, a remote source (HTTPS, SHA-256 per package in the index)
  later. A package manifest holds only id, version, hash and the "About this engine" Markdown.
- New projects always get the latest engine version; updates are always on. TR2Main and tomb3 leave New project but
  existing projects keep working.
- Zip extraction is always confined to its target folder.

**Architecture**
- `TombIDE.Core`: domain, persistence, engine catalog, packages, sessions, services. No UI types.
- `TombIDE.Presentation`: view models per slice on CommunityToolkit.Mvvm, no WPF types, so the Avalonia port
  reuses them.
- `TombIDE.Wpf`: the app, views, DI composition. Views only.
- Core and Presentation keep the repository's `net8.0-windows` target, because `.prj2` access, exe version reading
  and the TEN API builder come from TombLib, which is `net8.0-windows`. "UI-free" is enforced by architecture tests
  on namespaces and references, not by the target framework. The Avalonia port is a UI port on Windows, so this
  does not block it; splitting TombLib is not part of this plan.
- Vertical slices as matching folders in the three projects (`StartPage`, `ProjectSetup`, `LevelManager`,
  `PluginManager`, `Publish`, `EngineUpdate`, `Shell`, `Game`).
- DI everywhere; `IDE.Instance` disappears with `TombIDE.Shared`.
- No active-project singleton: Core and Presentation services take the session or project as input; only the shell holds the
  front-session pointer. An architecture test fails on static mutable project or session state and on a global
  current-project accessor in Core and Presentation.
- Several projects open at once from day 1: one session per project, switched with the logo button.
- Dialogs come from `Nickelony.Toolkit.Dialogs` (phase 2), not MvvmDialogs. Rename is a dialog; multi-section forms
  (New Level, Import Level, Update Engine, Publish, project setup) are pages.
- No menu strip outside the Scripting Studio (revision 10).
- The Scripting Studio is reused as is through its hosting contract. Utilities is rebuilt as the Game page (owner,
  2026-11-29; 8.2).

## 3. Spec deltas (Spec.md sections superseded)

| Spec ID | Now |
|---|---|
| [EXEC-NONGOALS] multi-project not required | Required on day 1. |
| [ARCH-BOUNDARY], [ARCH-SHAPE] | The studio and `TombLib.Scripting.*` are reused, not rewritten; projects are named as in section 2. |
| [ARCH-STACK], [ARCH-LOCALIZATION] MvvmDialogs, CMessageBox | `Nickelony.Toolkit.Dialogs` and its MessageBox. |
| [DATA] V1 stays the save target | JSON is the save target after a one-way migration with a backup. |
| [SCRIPT-*], [EDITOR-*], [FLOW-NG-STATUS], [FLOW-REFERENCE-INFO], [FLOW-FILE-CREATE], [FLOW-FOLDER-CREATE], [FLOW-ITEM-RENAME] | Out of scope: Scripting Studio features, done and hosted. |
| [SHELL-MENU], [SHELL-TOOLBAR] | No menu strip outside the studio; commands move as in the design's chrome table. |
| [SHELL-DOCKING] | The studio docks; the shell uses sidebar modes and pages. |
| [LEVEL-BANNER] | Status bar engine item plus an inline notice (design V09). |
| [UTIL-*] and the matching [DONE-GATES] rows | Met by the Game page (8.2), which replaces the Utilities section (design `tomb-gate4-work\design\tombide-wpf\utilities-redesign.html`). |
| [TASK-FLOWS] | Pages and dialogs as in the design (start host pages, Level Manager sub-pages, rename dialog). |

Everything else in Spec.md stays a parity requirement. Each slice records the IDs it covers in its commit.

## 4. Working rules

- Branch `Nickelony/TombIDE-Rewrite` (the older `Nickelony/TombIDE-WPF` and `-02` branches are earlier owner work, left
  untouched) in the worktree `C:\Users\Nicke\source\repos\tomb-gate4-ide`, from `74631b030`.
  Upstream Toolkit work happens in `LanguageServer-ck` (`src/Toolkit`) on its own branch.
- Commit per step with the plan tick in the same commit. Never push.
- The old TombIDE keeps building and running until phase 9. The new app builds next to it as `TombIDE.Wpf`.
- Both apps build into the shared `Build` folder and would share `Configs/TombIDEProjects.xml`. The old app drops
  projects it cannot read and rewrites that file. Until phase 9 the new app takes a config folder override, and
  migration runs only on copies of test projects.
- Steps build and test only the projects they touch (`dotnet build` / `dotnet test` on the test project). A full
  solution build runs at each checkpoint:
  `MSBuild "Tomb Editor.sln" -p:Configuration=Debug -p:Platform=x64 -p:StanzaRepoRoot=none -restore -m -nr:false`.
  Tests: `StanzaRepoRoot=none`, `dotnet test <proj> -p:Platform=x64 --no-build`. Tests stay GPU-free.
- New test projects are added to `.github/workflows/job_build.yml`; since nothing is pushed, the check is running
  the same commands locally. (That workflow also lists test projects missing on this branch: fix it in 0.4.)
- Models: Sonnet executes, Haiku for mechanical work, an Opus checkpoint after each phase (not per step).
- UI: existing DarkUI.WPF primitives only; never invent a look-alike. Margins and padding get the most care. Any
  removed or reshaped old feature is flagged in the commit and in section 6, never dropped silently.
- No franchise names anywhere, including test data.

Sizes: S is up to 1 agent-day, M is 2 to 4, L is 1 to 2 weeks.

## 5. Phases

Dependencies: 0, then 1. Phase 2 can run beside 1 and 3. Phase 3 needs 1. Phase 4 needs 1 and 2. Phase 8.1 runs right
after 4, because the level and plugin flows send script requests to the studio. Phases 5, 6 and 7 need 3, 4 and
8.1 and can run in parallel. Phase 8.2 needs 4 and 8.1 (the session's script requests). Phase 9 comes last.

### Phase 0. Groundwork and characterization tests

- [x] 0.1 Create the worktree and branch, commit this plan there, and mark the seed "superseded by
      TOMBIDE-WPF-REWRITE-PLAN.md" at its top.
- [x] 0.2 Zip-slip fix in the shipping code: route every extraction site through `FileExtractionService.ExtractEntries`
      (`FormProjectSetup.ExtractEntries` and its music loops, `TRNGPluginInitializationService` `.parc` entries,
      `TombEngineUpdateService` direct `ExtractToFile`), reject any entry whose full path leaves the target folder,
      and test that one method.
- [x] 0.3 `Tests/TombIDE.Fixtures`: fixture projects generated in code (no checked-in placeholder exes), each test
      working on its own temp copy. Expected results are JSON with engine-id strings and fixture-relative paths. The
      fixtures are linked into both the characterization tests and `TombIDE.Core.Tests`.
- [x] 0.4 `Tests/TombIDE.Characterization.Tests` against the legacy code, GPU-free, no UI:
  - V1 `.trproj` read and write round trip through `TrprojFile.FromFile` / `FromLegacy` (all eight engine project
    types, custom script folder, external levels).
  - Engine detection (`GameProjectIdentifier`), including `TRX.exe` by `.phd`/`.tr2` count; the TR3X gap
    (`GameProjectIdentifier.cs:327`) is recorded as the expected value and flagged.
  - Version string parsing (`TRXVersionHelper`, the `0.x` mapping), plus one case that reads a real exe taken out of
    a tracked preset zip.
  - Engine update file rules: first extract an internal `ApplyUpdate(project, presetsDir)` seam from
    `TombEngineUpdateService` and `TRXUpdateService` (their `UpdateEngine` opens a MessageBox first), then test it.
  - Level rename: `LevelRenameService` renames the folder only; the script and language entries are already pinned
    by the studio's `FinishingRulesTests`, so reference those.
  - Project rename: record today's behavior (the `.trproj` keeps the exe-based name) as the expected value.
  - The other items the research asks to pin (its section 6.1: items 8-11, 13, 16, 37, 47-50, 53-57).
  Also fix the stale test project entries in `job_build.yml`.
- [x] 0.5 Create empty `TombIDE.Core`, `TombIDE.Presentation`, `TombIDE.Wpf` and `Tests/TombIDE.Core.Tests`, and
      add them to the solution and the workflow.
- [x] 0.6 Architecture tests, reusing `SourceScanner` (`Tests/TombLib.Scripting.Tests/Architecture`): Core and
      Presentation use no `System.Windows*` namespaces and reference no WPF or WinForms assembly of their own;
      nothing outside the engine catalog and quirk services branches on an engine id; new projects never reference
      `TombIDE.Shared`, `TombIDE.ProjectMaster` or `TombIDE`.

| | |
|---|---|
| Exit | Characterization tests pass on legacy code in Debug and Release x64; the empty projects build; architecture tests pass; the full solution builds. |
| Size | S |

### Phase 1. Core: engines, project model, persistence

- [x] 1.1 `EngineDefinition` records and the catalog for TombEngine, TRLE, TRNG, TR1X, TR2X, TR3X, TR2Main and
      tomb3, with the ids the phase 0 fixtures use (`ten`, `trle`, `trng`, `tr1x`, `tr2x`, `tr3x`, `tr2main`, `tomb3`), from the research inventory (categories A and B). A test checks each record's values against the
      inventory rows.
- [x] 1.2 The quirks the fixtures need: the V1 `TR1` value read as the `tr1x` engine (today it is stored as `TR1`
      in the `.trproj` and written as `TR1X` into the `.prj2`); the TRX version mapping; TRX exe identification
      (fix the TR3X gap and flag it).
- [x] 1.3 Project model: project, levels (`.trlvl` read as today), languages, folders, relative paths.
- [x] 1.4 JSON `.trproj` with `formatVersion`, schema file, source-generated serializer, atomic save
      (`Nickelony.Toolkit.AtomicFiles`).
- [x] 1.5 V1 reader and one-way migration: `<name>.trproj.v1.bak`, a migration result the UI can announce, the file
      renamed to the sanitized project name. Copies of test projects only (section 4). Reading must not write to
      disk: the legacy V1 read writes `project.trlvl` into every listed level folder (pinned in phase 0); the Core
      reader does not, and migration writes only the new `.trproj` and the backup.

| | |
|---|---|
| Exit | The `.trproj`, detection and version fixtures give the same result through Core as through legacy, or a flagged intended fix. Core tests pass; no UI. |
| Size | M |

### Phase 2. Toolkit Modal and Dialogs (upstream, `LanguageServer-ck`)

Decided 2026-11-26 after `tomb-gate4-work\design\dialogs-audit.md`: build our own, designed for WPF and Avalonia
equally. MvvmDialogs 9.x references WinForms (folder browser), has no async, no Avalonia and no net8 build; the
HanumanInstitute fork's WPF package targets only net462 and net10.0-windows. Neither has overlays, focus handling by
role, a dialog view model base, validation or a frame. Keep the API close to the HanumanInstitute fork (async show,
view locator, lifecycle interfaces) so a later switch stays cheap. Nothing has shipped, so public APIs may break when
that is justified.

- [x] 2.1 `Nickelony.Toolkit.Modal` (UI-free core): button roles, outcome, presentation mode.
- [x] 2.2 `Nickelony.Toolkit.Modal.Wpf` and `.Avalonia`, seeded from the MessageBox host code: window and in-window
      overlay hosts, focus trap and restore, Enter and Esc by role, owner choice, screen fit (`Toolkit.Windowing`).
      One shared behavior test suite runs on both.
- [x] 2.3 `Nickelony.Toolkit.MessageBox(.Wpf, .Avalonia)` on Modal only: its own role and presentation types are
      dropped for Modal's, and every caller in tomb-gate4 is updated.
- [x] 2.4 `Nickelony.Toolkit.Dialogs` (UI-free core, depends on Modal): `IDialogService` (view-model-first, async
      result), dialog view model base (title, typed result, accept and cancel, can-accept tied to validation, busy
      state with only Cancel live), picker settings (open, save, folder), modeless windows owned by a view model.
- [x] 2.5 `Nickelony.Toolkit.Dialogs.Wpf` and `.Avalonia`: service, view locator (registry and DataTemplate),
      lookless dialog window frame (content and a role-ordered button row), pickers (`Microsoft.Win32` on WPF, no
      WinForms; StorageProvider on Avalonia).
- [x] 2.6 `QuickPickBox` template: move the local `PART_Input` padding and brushes and the placeholder margin into
      styleable values; radius default 0; shadow as a plain setter. 2.4 to 2.6 were completed upstream on
      `toolkit/modal-dialogs` (`d0a974f18..e8e8b4d42`) and packed in 2.8.
- [x] 2.7 Swap `TombLib.WPF.Dialogs` for Toolkit Dialogs in Tomb Editor, SoundTool and WadTool (about 15 view models
      and their tests), then delete `TombLib.WPF.Dialogs`. No adapter.
      Done for 51 dialogs (30 Tomb Editor, 13 WadTool, 1 SoundTool, 7 in TombLib.WPF). A dialog view is now a `DialogView`
      (content, never a window), its view model derives from `DialogViewModel`, and `DialogCatalog` registers both with the size
      of the window. The service, the catalog and `DialogHost` are registered by `WPFInitializer.InitializeWPF`, which also
      installs `DialogsThemeBridge` (window style and frame colors) for the three applications.
- [x] 2.8 Pack a new preview, bump `NickelonyVersion`, DarkUI styles for the modal host and the dialog frame.
      Packed as `1.0.0-preview.81.1` (104 packages), `NickelonyVersion` bumped, and the Modal overlay and window style and the
      Dialogs frame keys are mapped in the theme bridge.

| | |
|---|---|
| Exit | Upstream tests pass on WPF and Avalonia; the dependency audit finds no WinForms reference; Tomb Editor, SoundTool and WadTool dialogs work on Toolkit Dialogs. |
| Size | L (estimate 14 to 19 agent-days for all six packages, about 6,000 production lines of which 1,500 move from MessageBox) |

### Phase 3. Core services

- [x] 3.1 Extraction and packages: the path-confined extraction service (async, progress, cancellation),
      `IEnginePackageSource`, the bundled source over `TIDE/Templates/Presets`, an "Install from file..." source,
      the index format with SHA-256 (remote source itself deferred).
      Done as `TombIDE.Core.Extraction` (`ConfinedPath`, `IArchiveExtractor`) and `TombIDE.Core.EnginePackages` (the folder is not called
      `Packages`, which `.gitignore` swallows): packages are zip files; a package has an engine id, an optional version, an optional hash and the
      About Markdown; the bundled source reads `packages.json` (index with SHA-256) when it exists and otherwise the file each engine names in
      `InstallLayout.PresetArchive`; "Install from file..." needs an `engine.json` manifest (id, version, about) at the root of the zip. Each engine
      record now carries its `InstallLayout` (package, layers, icon, folders).
- [x] 3.2a Project creation: engine install steps per engine, music and sounds step, FLEP as today, TEN post-install
      fixups, TEN API stubs and `.luarc.json` (generate missing ones on open, never overwrite).
      Done as `ProjectCreator` (`TombIDE.Core.ProjectSetup`): validation first (name, `Engine`, folders, engine, package, optional input), the install of the
      layers of `InstallLayout` as one confined extraction with progress and cancellation, relocation of a custom script or plugins folder, the music pack
      and the original audio, the quirks (`IEngineQuirks`, keyed by engine in `Engines/`: the Tomb Engine fixups and API stubs), the launcher with its
      icon, then the `.trproj`. `TenApiStubs` is the port of the legacy `TENApiService` (stamp, manifest, swap, files of the author kept); the quirk
      completes a project that is opened and never replaces what is there. Tests install every offered engine from fixture packages, four of them
      from the packages that ship with the IDE.
- [x] 3.2b Project import: detection, suggested levels folder, `.prj2` backup and game setting change.
      Done as `ProjectImporter` (`Plan` for the page: engines left, suggested levels folder, number of `.prj2` files, next backup folder; `ImportAsync`
      with progress and cancellation) over the existing `ProjectDetector`, `LevelsBackup`, and `Prj2GameSettings` (`TombIDE.Core.LevelManager`), which
      the start-up scan and the level import use as well. The expected game settings are those of the shared `level-setup.json`, so the import gives the
      `.prj2` files what the legacy code gave a new level, for all eight engines.
- [x] 3.3 Project open and rename: missing folder handling, Browse, nearest existing folder; script and levels
      folder rebinding ([SHELL-PATH-REBIND]); the start-up level folder scan and the stray `.prj2` warning
      ([SHELL-STARTUP-LOAD]).
      Done as `ProjectOpener` (migrates the XML format, returns the project with its first problem, or a missing-file result with the nearest folder
      that exists), `ProjectRelocation` (nearest existing folder; the project file in the folder that the user browsed to), `ProjectFolderService`
      (plan and apply a change of the script, levels or plugins folder: the checks are the rules of the engine, the levels that leave the list are
      shown for the one confirmation, applying returns the new `Project` and nothing restarts), `ProjectRenamer` (name, folder and file renamed
      together, rebased paths, rollback of the folder move) and `LevelFolderScanner` (`TombIDE.Core.LevelManager`: new level folders, game settings,
      stray `.prj2` files).
- [x] 3.4a Level create (template plus the script generator section per engine) and import (copy with progress).
      Done as `LevelCreator` (folder, `.prj2` from `Prj2Template`, `project.trlvl`, entry in the `.trproj`; a failed or canceled creation is undone) and
      `LevelImporter` (copy the named file, copy the selected files, or keep in place; progress, cancellation, the folder of a copy that does not finish
      is removed). The script generator section is `LevelScriptSection` (what the page offers for an engine: target, default ambient sound, horizon,
      audio folder) plus a `ScriptRegistration` in the result when the user asked for it: the studio writes the entries (the legacy `ScriptGenerator` is
      dead code and is not ported). `LevelNames` keeps the legacy rules. The `.prj2` settings for all eight engines are the shared `level-setup.json`.
- [x] 3.4b Level rename, remove, reorder, main `.prj2` selection, resources.
      Done as `LevelRenamer` and `LevelRenamePlanner` (the options of the Rename Level page for the engine, the status that the studio reports, the typed
      name; the renamed folder, level file and project entry; `ScriptRenameNeeded` for the studio), `LevelListService` (move, move by an offset,
      remove with the recycle bin only for a level inside the levels folder, choose the main `.prj2` file), `LevelFiles` and `LevelChecks` (files of a
      level without backups, the latest file, the check of a level), `LevelResources` (textures, wads and geometry of the main `.prj2`, settings only)
      and `IFolderRecycler`. The rename options of all eight engines are the shared `level-rename.json`.
- [x] 3.5 Build: Tomb Editor batch build with stdout reporting and exit codes (approved change in Tomb Editor), the
      output stream, cancel. Fix the batch-build "A wad must be loaded" dialog hang first.
      Done in two commits. Tomb Editor (`TombEditor/BatchBuild`): batch mode shows no window of any kind (the legacy path opened the
      "Open level" and "Build level" operation dialogs, and a level without a wad reached the compiler, which threw into a dialog that stayed
      open); levels build on a worker thread with the application dispatcher kept alive, unloadable resources are warnings, startup failures
      and unhandled exceptions end the run with the report. The standard output is a tab separated report (`TEB START`, `LEVEL`, `PROGRESS`,
      `INFO`, `WARN`, `RESULT`, `ERROR`, `END`; documented on `BatchReport`; the console log and the compiler's console output are switched
      off in batch mode, so that only report lines remain). Exit codes: 0 success, 1 unexpected error, 2 invalid arguments, 3 at least one level
      not built, 4 canceled, 5 startup failed. The batch list format, the custom output folder and the deletion of the list after a finished
      run are unchanged. Core (`TombIDE.Core.Build`, `TombIDE.Core.Processes`): `BuildOutputParser` (never throws; unknown or unreadable
      lines are kept as text), `IBuildService` / `BuildService` over `IProcessRunner` (`ProcessRunner` starts the program with no window and
      kills the process tree on cancel), `BuildRequest.ForLevel` and `ForProject` (the file a level opens, the levels that are there, in list
      order), a batch list file per build in the temp folder, and a result per level with its warnings. A canceled, failed or unstartable
      build gives a result; it does not throw. A contract test in `TombEditor.Tests` feeds the real report writer to the Core parser and
      compares the exit codes. Verified with the real exe on generated projects (a good level, no wad, broken file, missing file, not a
      `.prj2`, empty list, unreadable list): no window, only report lines on stdout, the documented exit codes.
- [x] 3.6 Engine update service: rules as data, quirks, backup, game-running check, TEN API regeneration.
      Done as `TombIDE.Core.EngineUpdate`. The rules are data in the engine record (`UpdateRules`: the oldest version, the reason below it, the
      paths with their delete-first folder and version gate, and now the archives of the IDE that are extracted whole after the package
      (`ReplacingLayers`, the external libraries of the Tomb Engine) and the ones that only add what is missing (`MissingResourceLayers`);
      `UpdatePath.Matches` names how a path matches the entries of a package). `EngineUpdateService`: `GetStatusAsync` (not supported, package
      unavailable, blocked by the version, available, up to date = Reapply, newer than the package), `CheckPreflightAsync` (all blockers in one
      list: no `Engine` folder, a program of the project running through `IGameProcessProbe`, files that are locked or read-only), and
      `UpdateAsync` (preflight again, the package from the source with its hash checked, a backup of every file that is replaced or deleted in
      `_UPDATE_BACKUP/<time> from <version>` of the project, then the replace; cancel is honored until the replace starts; a failed replace puts every file back,
      removes the files and folders the update made and deletes the backup, or says that it did not manage and keeps the backup). The step after the files is
      the engine quirk `IEngineQuirks.AfterUpdateAsync` (Tomb Engine: the API stubs of the new version through `TenApiStubs`, and `.luarc.json` when it is one that the IDE
      wrote; an edited one is kept with a warning); a failure there is a warning in the result, not a reason to undo. The file rules of the legacy update services (the characterization
      tests `EngineUpdateTests`, shared fixture `engine-update.json`) hold through Core for the Tomb Engine, with and without the 1.6 crossing, and the three TRX engines.
- [x] 3.7 Plugin services (TRNG): install from zip or folder, deploy, remove, script references, display names,
      the PARC migration, the plugin pipeline quirks.
      Done as `TombIDE.Core.PluginManager` (`IPluginService` / `PluginService`) over `PluginLayout`, a new data record in `EngineFeatures.Plugins` (the pattern of the
      library and of the script files, the name file and its `NAME#` line, the description file, the logo extensions and the legacy `plugins.parc`). The pipeline needs no
      code quirk: everything that differs is a file pattern or a folder, so nothing in the slice knows which engine it is (the research counted it as category C; no
      `IEngineQuirks` member was needed). `ListAsync` (alphabetical, display names from the name file with the DLL file name as the fallback, description, the first
      file that really is an image as the logo, `IsDeployed` for the Install-or-Remove action), `InitializeAsync` (the PARC migration: an empty plugins folder is filled
      from `plugins.parc` and from the plugins that shipped inside the IDE, which win), `InstallAsync` (zip file, with confined extraction, or folder; staged in a
      temp folder first, so a source that is not a plugin, an unsafe entry and a cancel change nothing; merged over the plugin folder; deployed; the result has the
      `PluginScriptRequest` for the studio's `AddPluginEntry` and `AddNgString`, and a warning when only the deploy failed), `DeployAsync` (libraries into the engine folder,
      script files into the folder of the plugin mnemonics: the same `Refresh Plugin List` as the legacy deploy and script synchronization) and `RemoveAsync` (library and
      folder into the recycle bin through `IFolderRecycler.RecycleFile` and `Recycle`, the folder checked to be inside the plugins folder, then deploy again).
- [x] 3.8 Publish (archive) service; `.tide` never ships.
      Done as `TombIDE.Core.Publish` (`IPublishService` / `PublishService`) over the `ReleaseLayout` of the engine record (folders, files, patterns of files in the engine
      folder, the empty saves folder; the characterization fixture `release-archive.json` gives the same archive for all eight engines through Core). The archive has the shipped
      files below `Engine/`, the launcher (or else the engine executable) and the README at its root; the `.tide` folder of the studio is left out at any depth
      (`ProjectFolderNames.State`), and no other file that the legacy publish left out exists: the `.API` stubs and `.luarc.json` keep shipping (owner, 2026-11-22), and no
      folder outside `Engine/` (levels, plugins, `_UPDATE_BACKUP`) is reached. `SuggestFileName` (the name with underscores, Spec 2.9.8), `PlanAsync` (what the archive will
      contain, for the page), `PublishAsync` (async, progress after every file, cancel): the zip is written beside its final place and moved when done.

| | |
|---|---|
| Exit | Each service has tests on generated fixtures; the matching phase 0 behaviors hold through Core, or a flagged intended fix. |
| Size | L |

Phase 3 checkpoint (Opus review, 2026-11-27): 18 findings over `6acd2a615..ed938d48c` (3 high, 10 medium, 4 low, 1 style), fixed in `c8a0c085a..` the commit
of this note, with tests and new section 6 rows. The Tomb Editor batch mode had none. Left for later: whole-document `.trproj` writes from a stale `Project`
(a per-project write gate in the session, phase 4), no lock against two updates of one project from two processes (phase 4), the shared `TIDE/NGC` folder (only
regenerated `plugin_*.script` copies are removed, so it is safe until 8.1), the `.trlvl` file is not written atomically, and the backup-name rule of `Prj2Files` (legacy).

### Phase 4. Shell

- [x] 4.1 `TombIDE.Wpf` app, DI composition, localization (`TombIDE.json` sections), single instance, file
      association ([START-CLI]), taskbar jump list by project name, config folder override (section 4).
      Done as `TombIDE.Wpf` (`Program.cs`, `Hosting/`, `Views/`) over `TombIDE.Core.Hosting`. The composition is a plain `ServiceCollection` on top of the one that `WPFInitializer`
      makes for the other applications (the dialogs, the message box, the localization service and the DarkUI theme come with it), not a Generic Host: the app has no
      configuration system, background services or logging pipeline beyond NLog, and the container is built with `ValidateOnBuild`. There is no `App.xaml`: `WPFInitializer`
      makes the `Application`, as it does in SoundTool. `AddTombIdeCore` registers the Core services (one write gate, one lock service, one session manager, the level, plugin,
      build, update and publish services), `AddTombIdeShell` the shell (`ShellViewModel`, the page factories, `ISessionStudioFactory`, the window); a slice adds its
      registrations there. Texts: `Localizer` of `Toolkit.Localization` (Presentation and views; `ShellLocalization` makes it over the files of TombLib.WPF, in the language that its service loaded), keys are the `Shell` section of `TombIDE.json` (`TombIDE.Shell.*`); dialogs: `ShellDialogs` registers the
      framed Close Projects review. Command line ([START-CLI], `CommandLineOptions`): the first file is the project that opens at once, a file that is not a `.trproj` is refused with the old
      message and a start that began with it exits; `--config-dir`, `--mcp-relay` and `--wait-for-exit` are switches. Single instance (`IdeInstance` over `Toolkit.SingleInstance`, `StartupCommandGate`): the first start owns a lock and a pipe of the user that are named after the configuration folder, a later start hands the files of its command line over (as full paths, resolved in the folder of the second start) and exits without a window, the running window comes to the front; commands that arrive before the window is ready wait in the gate (the hand-over itself is acknowledged when the owner has received it).
      Jump list (`JumpListPlanner`, `JumpListService`): the recent projects by project name, the one opened last first, at most ten, written at start and whenever the list
      changes; the entries start the executable with the project file and, when the command line named one, the same `--config-dir`. Config folder (`ConfigFolder`): `--config-dir`,
      then the environment variable `TOMBIDE_WPF_CONFIG_DIR`, then `%APPDATA%\TombIDE\WpfPreview`; the `Configs` folder of the program (the old IDE's) is refused whatever way it is named, so the
      new app never reads or writes the shared `TombIDEProjects.xml`; phase 9 removes the override. The log file is `TombIDE(WPF)Log.txt`, not the one of the old IDE. The main
      window has the DarkUI window style and shows the empty shell (start page host, status bar with the engine of the project in front), and a session shows the empty page. The
      `.trproj` file association stays with the old executable until phase 9 (the installer registers `TombIDE.exe`).
- [x] 4.2a Title bar: logo switcher button (projects, New, Open, Close Project, Start Page, Exit), Launch Game with
      the launch gate and TEN `-debug`, Help button.
      Done as the title bar content of the main window (design R1, R10: a 40 px bar over the Low surface with the caption buttons on its right edge). DarkUI.WPF got the generic slot that revision 2 asked for
      (`WindowOptions.TitleBarContent` and `TitleBarHeight`: the content replaces the icon and the title text and spans the bar, the caption buttons sit over it); a window that does not set it is
      unchanged. `TitleBarView` has the logo button (the logo over the 48 px sidebar column, the project name, its engine badge, the unsaved dot, the chevron), the list it opens (a popup under
      the bar: Start Page, the open projects with a tick, "Active" mark, state and close button, the recent projects, Create, Open (Ctrl+O), Import, Close Project, Exit, the key hint; a filter box
      above five open projects; the arrow keys, Enter and Esc walk it, and it opens focused on the project in front), Launch Game, Open Project Folder, and the Help button (Check for Updates, About).
      The first and last column of the bar share one width, so the Command Center of 4.2b stays on the axis of the window. View models (`SwitcherViewModel` with flat `SwitcherEntry` rows,
      `TitleBarViewModel`, `ProjectActions` on each session, `StartPageHostViewModel.Kind` for the New and Import placeholders) are in Presentation; the regions are injected into `ShellViewModel`
      and attached to it. Core: `GameLauncher` (`TombIDE.Core.Launching`: the launch gate, `IProgramStarter` to start the program) reads the engine data only: `EngineFeatures.DebugLaunchArgument`
      (the Tomb Engine `-debug`) and `CompiledScriptFile` (the file that the classic engines need before the game starts: [SHELL-HOTKEYS]); `RecentProjectSummaryReader` gives a recent project its name
      and engine without opening it; `EngineDefinition.LevelBadge` names the badge picture of an engine. TombLib.Icons got the `General/help` glyph (SVG and the four bitmap buckets).
- [x] 4.2b Centered Command Center (QuickPick, popup over the box) and global Back and Forward over the session's
      navigation history (50 entries, merge nearby, truncate Forward; rules in design V07b).
      Done in the title bar of 4.2a. The Command Center is the box of the design (24 px, the text box look of DarkUI, the search icon, "Go to file or command" and the key) on a button, centered on the axis of
      the bar with Back and Forward as two flat 28 px buttons at its left; it opens the quick pick of the Toolkit (`QuickPickController` in `CommandCenterViewModel`, three modes: go to a page with no
      prefix, `>` the commands, `#` the projects, `?` the list of modes), shown by the `QuickPickPresenter` of the Scripting Studio over the box (600 px wide, its input at the y of the box) with
      `NickelonyThemeBridge` installed at start; the items chosen last are kept in `CommandCenterRecents.json` of the configuration folder. The commands come from `ShellCommandCatalog` (`ShellViewModel.Commands`),
      the one list that the commands mode shows and that the key bindings of step 4.6 bind. Navigation: `NavigationEntry` has an optional place in a document (`NavigationLocation`), and `SessionNavigation` merges
      a place in the same document within 10 lines into the current entry, drops Forward on a new place, keeps 50 entries, and skips and forgets an entry that cannot be shown (a deleted file, a page without a
      factory); `ShellViewModel.NavigateBackCommand` and `NavigateForwardCommand` work on the project in front, are disabled without history, and the tooltips name the target ("Back to Gameflow.lua:42 (Alt+Left)").
      The Scripting Studio still has its own Back and Forward in its toolbar until step 8.1 routes them here; the files mode of the quick pick joins the first mode then too.
- [x] 4.3 Sidebar modes, sidebar shortcuts and the FLEP button ([SHELL-SHORTCUTS]), VS Code discovery, mode and
      extension prompt ([SHELL-VSCODE]), status bar with the engine item, mode headings, sub-page heading and
      breadcrumb pattern, the 33 px header bands.
      Done as the body of the shell window: the sidebar (48 px on the Low surface, flush with the main view: tiles of 46 by 50 px with a 24 px picture and a 10 px label, in the order Levels, Script,
      VS Code or Plugins, Utilities; the tile of the mode that is shown is selected; a separator; the program shortcuts of 40 px with 28 px icons; the plus button), the status bar (22 px: the message,
      "n projects open" when there are several, and the engine item: a flat 22 px button with the engine and its installed version) and the page of a mode (the heading of the mode, 52 px: its
      picture, its title, the muted context "3 levels", over the empty state). The pages come from `ModePageFactoryBase` classes (Level Manager first, so that it is the page that a new session
      starts on; the Plugin Manager only for an engine with plugins), the VS Code tile only for an engine that opens its script folder in a code editor (data of the engine, no engine id in the code),
      and `ISessionPageFactory` got the title, the picture, the sidebar label, the mode it belongs to and whether the project offers it. The shortcuts ([SHELL-SHORTCUTS]) are kept in `IdeSettings.json` of the configuration folder
      (`TombIDE.Core.Settings`: `IdeSettingsStore`, atomic and one turn at a time, a file that cannot be read is set aside as `.corrupt`; `SidebarShortcutRules`: seeded with the Tomb Editor, the WadTool and the
      SoundTool next to the IDE, no duplicates, removal and order, names of programs), dragged into order in real time, removed from a context menu, and FLEP is the shortcut at the very top of a project
      whose engine has FLEP and has `flep.exe` in its engine folder. VS Code ([SHELL-VSCODE]) is `CodeEditorWorkflow` over `IVsCodeLocator` (`code` on the path, the places of the installer, the verified path kept
      in the settings): when it is missing the user chooses to open the download page, to select `Code.exe` (checked to be Visual Studio Code) or to cancel, and a missing Lua extension is offered once with
      Install, Not Now and Don't Ask Again (kept); the questions are `IShellQuestions`, shown in the message box of the studio with the buttons of the answers. The sub-page heading pattern is
      `SubPageHeadingViewModel` and `SubPageHeadingView` (Back as the Back of the title bar, the breadcrumb with 12 px chevrons, the muted step line, Back disabled while the page works) and the 33 px
      header band is the `ShellHeaderBand` style; both wait for the pages of phases 5 to 7. A new test project, `Tests/TombIDE.Wpf.Tests`, loads and renders the views offscreen on an STA thread (CI step added).
- [x] 4.4 Sessions and multi-project: `ProjectSession` per open project and the session manager (open, switch,
      close, missing folder), background projects, Close Projects review dialog, and a check that two studios
      run in one process.
      Done in Core (`TombIDE.Core.Sessions`) and Presentation (`TombIDE.Presentation.Shell`), with two studios checked in one process.
      `ProjectSession` is one open project: the `Project` that every service takes as input, the lock, `UpdateDocumentAsync`, `RenameAsync` (the project folder cannot be
      renamed with the lock file open in it, so the rename has the file to itself, lets go of the lock and takes it again in the new folder). `ProjectSessionManager` opens
      (lock first, so a second process is refused before anything is migrated; then `ProjectOpener`, which migrates the XML format), finds a session by project file or by
      folder (an open project is never opened twice), `RelocateAsync` (a moved project: `ProjectRelocation.Locate` in the folder that the user picked), and closes. It does not
      know which session is in front: the shell holds that pointer (plan section 2). The write gate: `IProjectDocumentWriter` / `ProjectDocumentWriter` is the one writer of the
      `.trproj` of a session. A service hands over a change function; the writer takes the turn of that file, reads the file as it is, applies the change, writes atomically and
      raises `DocumentChanged`, which the manager gives to the session, so a service that writes through the shared writer updates `session.Project` without being told. The six
      services that wrote the file from their own copy of the project (`LevelCreator`, `LevelImporter`, `LevelFolderScanner`, `LevelListService`, `LevelRenamer`,
      `ProjectFolderService`) use it now (a default constructor keeps a gate of its own, the container gives all of them one); each finds its level by folder in the current
      document, a name that was taken meanwhile is refused inside the turn, and two creations or imports take turns so that a failed one cannot remove the folder of the one that
      won. Cross-process: `ProjectLockService` holds `.tide/project.lock` open without sharing for as long as the session lives (the file system is the lock, so a killed process
      leaves none; a test kills a real process), and the second opener gets `LockedByAnotherProcess` with the holder (process, computer, user, time). A project folder that cannot
      hold the lock file opens unlocked. Presentation: `ShellViewModel` (open, switch, close, background sessions, `CloseAllAsync`), `ProjectSessionViewModel` (studio, navigation
      history, pages), `CloseProjectsReviewViewModel` (a Toolkit `DialogViewModelBase`; the view is step 4.2 or the app), `SessionNavigation`, `ISessionPageFactory`,
      `ISessionStudio`, the region view models (`TitleBar`, `Sidebar`, `StatusBar`) and the `Localizer`. The tests are in `TombIDE.Core.Tests` (Sessions, Shell) and
      `TombIDE.ScriptingStudio.Tests` (`TwoStudiosTests`).
- [x] 4.5 Recent projects store over `TombIDEProjects.xml` with today's de-duplication rules ([START-PERSISTENCE]).
      Done as `TombIDE.Core.Recents` (`IRecentProjectsStore` / `RecentProjectsStore`) over the folder that the app was given (the config override of 4.1): the file is the
      list of strings that the old IDE reads and writes (`TombIDEProjects.xml`), written atomically, and a test reads it back with the legacy XML utilities. The rules are the
      old ones: a project is told by the folder of its project file (without regard to case), a project that is listed is selected and not added again, the list keeps the order
      that the user gave it (`MoveAsync`), and `RecordOpenedAsync` adds a project that is not listed ([START-CLI]) and repairs the entry of a renamed or migrated project file.
      What is new: an entry whose file is gone stays on the list (`RecentProject.IsMissing`, spec START-PERSISTENCE), the time of the last opening is kept in
      `TombIDEProjects.opened.json` beside the list (the XML format has no room for it; the start page groups by it), and a list that cannot be read is kept as `.corrupt`
      and the list starts empty. No phase 0 test covers the list (the legacy code keeps it inside `FormStart`), so the rules are pinned in `RecentProjectsStoreTests`.
- [x] 4.6 Global hotkeys and the shortcut infrastructure ([SHELL-HOTKEYS], [SHELL-SHORTCUT-INFRA]).
      Done as one registry for the shell, built on the workbench that the Scripting Studio uses and not beside it: `ShellCommandCatalog` (one list, 4.2b) becomes the commands of a `CommandHost`
      (`Hosting/ShellCommandContributor`, which also declares the default keys from the table `ShellShortcuts.Defaults`), `WorkbenchKeyBindings` keeps the user's overrides in `ShellKeyBindings.json`
      of the configuration folder, checks every change for conflicts and restores defaults, and a `WorkbenchKeyRouter` on the window feeds it (`Hosting/ShellKeys`, started after the window exists
      so the file is read off the UI thread's critical path; until it is loaded the defaults are shown and nothing is bound). A command that cannot run (Launch Game on the start page) lets its key
      fall through to the control with the focus. The keys are F4 Launch Game, F3 Open Project Folder, Ctrl+Alt+P the project switcher, Ctrl+O open a project, Ctrl+P go to page, Ctrl+Shift+P
      all commands (F1 is "type first available ID" of the script editor, owner round 6), Alt+Left and Alt+Right Back and Forward; every other command is one Ctrl+Shift+P away, so every primary action is reachable from the keyboard. The tooltips, the Command Center rows
      and the Help menu read the text from the registry (`IShortcutTexts`), so a rebind shows everywhere. The Help menu and the Command Center have "Keyboard Shortcuts...", a dialog
      (`ShortcutsViewModel`, one row per command: type a shortcut, Set or Enter, Reset, Reset All to Defaults; a shortcut that another command has is refused and names that command). Tests: the
      hotkey table (no duplicates, every default is a catalog command, the design's keys), the dialog's view model, the real key bindings over a temporary file (defaults, a rebind kept for the
      next start, a reset, a conflict) and the dialog's XAML.
- [x] 4.7 Loading view (exe icon), external change and reload prompt, launcher auto-update
      ([START-LAUNCHER-UPDATE]).
      Done as the steps that a project goes through when it opens (`SessionStartup`, `Shell/Loading/`) and the surface that shows them (design V08, `Views/LoadingView`): the content area shows it
      while `IsStarting` (the sidebar and the project buttons are disabled, as 4.3 left them), 480 px wide in the middle with the game executable's icon, "Opening <name>", the folder and the engine, the
      progress bar with Cancel, the line of the step that runs, and the steps with a tick, an angle for the current one and muted pending ones: reading the project file, converting it (only for a project
      of the older formats, "one time"), checking the launcher, completing the project files (the engine quirk of 4.8) and, for a project with a studio, preparing the Scripting Studio. Cancel stops the
      start, closes the project and shows the start page. The notice that the project file was converted is not part of the surface any more (owner review, 2026-11-27): it is an inline notice at the top of the pages of the session, with Show Backup in Explorer and Dismiss; nothing has to be confirmed. What the steps
      find goes to the status bar and never interrupts. Launcher auto-update: `LauncherUpdater` (`TombIDE.Core.Launching`) replaces a `PLAY.exe` whose original file name is `launch.exe` and whose product
      version is older than the bundled one, and keeps its 16, 32, 48 and 256 px icons (`WindowsLauncherFiles`: the version resource, and the icons through `IconUtilities` and FreeImage, as the legacy
      `FormStart` did); a launcher of the user's own, a missing bundled launcher or an unreadable version changes nothing, and a launcher that cannot be replaced is reported and left as it is. External
      changes: when the window comes to the front, `ExternalChangeReview` compares the project file of each open project (the one in front and the ones in the background) with the project that the
      session holds (`ProjectSession.CheckDiskAsync`, one turn with the writes, so a write of the session itself is never an edit from outside) and asks once for a changed file: Reload takes what the
      file holds, Keep Mine writes the open project over it; a deleted file is a status message. Every studio is told (`ISessionStudio.NotifyWindowActivated`, a default member) so that the Changed on
      Disk pane of step 8.x has its trigger; the pane and the review of the documents are the studio's (V20). Tests: the update rules over a fake of the files, the real `PLAY.exe` (version facts and the
      icon that survives a replacement), the disk comparison, the steps and the surface, Cancel, the review, and the XAML of both views. Not done: the mini progress bar in the status bar during the start
      (the status bar has no progress item yet, 6.x), and the "Updating the project's level list" and "Loading plugins" steps, which join the list with the slices that own them (6.x, 7.x).
- [x] 4.8 Host plumbing: agent relay, application relaunch, deferred studio mount, async close gate (today in
      `Program.cs` and `FormMain`).
      Done as five ports of the old `Program.cs` and `FormMain`, each UI-free where it can be. Agent relay (`Hosting/AgentRelay`, the check at the top of `Program.Main`, before any WPF
      type): `--mcp-relay` runs `CommandMcpRelay` and creates no window; a test starts the real executable and checks that no UI library was loaded, no window exists and the exit
      code is 1 with a message when nobody listens. Application relaunch (`TombIDE.Core.Hosting.ApplicationRelaunch`): the wait for the old process (id and start time), the start of
      the new one after `Main` released everything, and the configuration folder handed on; `IApplicationHost` (Presentation) has `Exit` and `RequestRelaunch`, `WpfApplicationHost`
      keeps the start info for `Main`, and `ShellViewModel.RestartAsync` closes every project first. Deferred studio mount (`DeferredStudioMount`, `StudioMount`,
      `IProjectPreparation`, `EngineProjectPreparation`): the files that the studio needs (the quirk `CompleteOpenedProjectAsync`, the API stubs of the Tomb Engine) are made on a pool thread
      behind `ProjectSessionViewModel.IsStarting`, and the studio mounts when the view has offered its container (`AttachStudioContainer`), whichever of the two comes last; a session
      that begins to close meanwhile mounts nothing. Async close gate (`WindowCloseGate` of the Toolkit, attached in `ShellWindow` with `AttachCloseGate`; the local `AsyncCloseGate` went in pass B): the first close of the main window is canceled, the shell asks (the Close
      Projects review, the studio of every project), and the window closes again once it agreed; the end of the Windows session with nothing unsaved closes at once. The studio
      itself is hosted in step 8.1: `ISessionStudio` / `ISessionStudioFactory` are the seam (the default factory gives no studio), and `IScriptingStudioRequests` per session comes with it.

| | |
|---|---|
| Exit | The shell opens and switches several migrated test projects, with empty mode pages; every primary action is keyboard reachable; two studio instances coexist. |
| Size | L |

Phase 4 checkpoint (Opus review, 2026-11-27): 12 findings over `d65ce39b2..4ecfe7e9c` (3 high, 4 medium, 4 low, 1 style), fixed in `09b141864..` the commit
of this note, with tests and new section 6 rows: a closed reload question wrote the open project over the external edit, the launcher update could leave a broken
`PLAY.exe`, a locked `TombIDEProjects.xml` or `IdeSettings.json` was treated as damaged and written over, Reload could adopt an older document, the review ran during
the close, the mode tiles lost their state on a click or a UI Automation toggle (DarkUI.WPF `BoundToggleButton`), and smaller view and test fixes. Left for later:
the open projects of the switcher do not scroll on their own above five (the whole list scrolls), the messages of `Program.cs` before the services exist are not
localized, the Command Center box is a template of its own (DarkUI has no box button), a rename whose lock cannot be taken again leaves the session unlocked with a
log line, and the single-instance semaphore is per Windows session while the pipe name is per computer.

Phase 4 foundation (4.1, 4.4, 4.5 and 4.8 are done; the seams for 4.2, 4.3, 4.6 and 4.7):

- Regions: `ShellViewModel` has `TitleBar`, `Sidebar` and `StatusBar` (empty view models for the steps to fill) and `MainContent`, which is the current page of the front
  session or `StartPage` (the host of the phase 5 pages). `Views/ShellWindow.xaml` has the rows; `Views/ShellTemplates.xaml` maps each view model to its view.
- A mode page or sub-page: a `ShellPageViewModel`, its view and data template, and an `ISessionPageFactory` registered in `AddTombIdeShell` (the first one registered is the page
  that a new session starts on). `ProjectSessionViewModel.NavigateTo(id)` and its `Navigation` (`SessionNavigation`: 50 entries, going somewhere drops Forward) feed Back and Forward.
- A dialog: a Toolkit `DialogViewModelBase` view model in Presentation (the Close Projects review is the example), its view under `Views/`, and `ShellDialogs.Register`.
  `ShellViewModel` is the owner that is passed to `IDialogService`.
- Texts: view models read `Localizer` keys (`TombIDE.Shell...`), which are the `Shell` section of `TombLib.WPF/Resources/Localization/EN/TombIDE.json`; views use the `Localize` extension of
  `Toolkit.Localization.Wpf` with an absolute key (`~TombIDE.Shell...`). The tests give the view models a real `Localizer` over an echo of that file (`EchoLocalizer`), and `LocalizationKeyTests` checks every key
  of the code and the views against the real file.
- Services: `AddTombIdeCore` registers every Core service as a singleton over one write gate; a service that changes a project takes the `Project` of the session as input and
  changes the document through `IProjectDocumentWriter` (or `ProjectSession.UpdateDocumentAsync`), never from a copy of its own.
- Config folder override: `--config-dir <folder>`, then `TOMBIDE_WPF_CONFIG_DIR`, then `%APPDATA%\TombIDE\WpfPreview`; a run that is not the real thing (a test, a smoke run) gives a
  temp folder. The `Configs` folder of the program is refused.
- Studio: `ISessionStudioFactory` (step 8.1 registers the real one, `SessionStudioFactory`) and `ProjectSessionViewModel.AttachStudioContainer` / `DetachStudioContainer` (the view of the Script mode calls them each time it
  is loaded and unloaded, and when its page changes to another project's).

### Phase 5. Start host

- [x] 5.1 Start page: recents with groups, search, inline row actions, context menu, missing projects, three tiles,
      first-run empty state.
      Done as `TombIDE.Presentation.StartPage` (`StartPageViewModel`, `StartPageListItem` with `StartPageGroupHeading` and `StartPageProjectRow`, `StartPageGrouping`) and `StartPageView`
      in the start host (`StartPageHostViewModel.Home`; New Project and Import Project still show their placeholder until 5.2 and 5.3). Covers [START-RECENTS], [START-ACTIONS],
      [START-PERSISTENCE] and [START-SESSION]. The list is one flat sequence that is built again from the list of projects and the open sessions whenever one of them changes (and each
      time the page is shown): the projects that are open come first under "Open projects" with their state (the dot of the state legend, "Unsaved changes", the Active mark) and are not
      listed again among the recent ones (V27), then the recent projects in the groups Today, Yesterday, This week (two to six days) and Older, by the calendar day of the last opening in the
      time zone of the user (`TombIDEProjects.opened.json`; a project with no time is Older), newest first. The search narrows by name or folder (a group with no match loses its heading; "No
      project matches the search."); the heading context reads "7 projects" or "3 open, 6 projects". A row shows the icon of its launcher (`RecentProjectSummary` got `LauncherPath` and
      `IsLegacyStructure`), the name, the 24 by 18 badge, the chips (Active, Not available, Legacy project structure) and the folder; the selected row shows Rename Project..., Open Project
      Folder and Remove from List as 24 by 24 buttons with the translucent overlays (`ShellRowCloseButton`), the context menu has the same commands (Open bold, Rename F2, Open Project Folder,
      Remove from List Del, the menu key and the arrow keys as the DarkUI list gives them), Enter and a double click open (or switch to) the project, and the primary button reads "Open Selected
      Project" or "Switch to Selected Project". A project whose file is gone stays on the list, muted in its identity only, with Browse... (`ShellViewModel.BrowseForMissingProjectAsync`, the
      entry follows the project that was found), Open Folder (the nearest folder that exists) and Remove from List. Remove from List asks nothing: the status bar offers Undo
      (`IShellStatus.Report(message, actionText, action)`, `IRecentProjectsStore.RestoreAsync` puts the entry back at its place with its time). The three tiles (`ShellTileViewModel`,
      `ShellTileButton`: Low tone, 64 px, a 32 px picture, hover, pressed and focus as the design's tile states) are beside the list, and with no project at all they are the first-run page
      (V02: "No projects yet", no list and no search box, the first tile has the keyboard focus). Dropping a `.trproj` file on the page opens it. New TombLib.Icons glyphs: `General/home`,
      `General/list-remove` and `General/download` (SVG and the four bitmap buckets; the design drew them inline and asked for real icons).
- [x] 5.2 New project, steps 1 and 2 (engine list with About panel, offline and Retry, Install from file).
      Done. Covers [FLOW-NEW-PROJECT], [FLOW-FIND-MUSIC] and [EXEC-DEFAULTS] (design V03, V04). Core (`TombIDE.Core.EnginePackages`): `IEnginePackageCatalog` / `EnginePackageCatalog` gives
      the page one `EngineOffer` for each engine that new projects are offered (`EngineAvailability`: Bundled, Installed, Download, UnavailableOffline, NotAvailable) over three sources: the
      bundled one (`BundledPackageSource` now reads the manifest of a package that has one, for its version and its About text), `InstalledPackageSource` (the packages that "Install from
      file..." keeps, a copy in `EnginePackages` of the configuration folder; the newest version of an engine counts) and the remote source, which is not built (`DeferredRemotePackageSource`
      answers that it cannot be reached, so the offline state shows and Retry asks it again; `EnginePackage.SizeBytes` and `PackageProblem.SourceUnavailable` and `EngineNotOffered` are
      new). A package on this computer wins over a download, and the remote source is only asked when an engine has no package here. Presentation (`TombIDE.Presentation.ProjectSetup`):
      `NewProjectViewModel` (step 1: name, location, engine list with `EngineRowViewModel`, About panel, Retry, Install from File...; step 2: `NewProjectOptionsViewModel`, one row for each
      thing that the engine data allows: levels location, script location or the sentence that says where the fixed folder is, plugins location, FLEP, music pack with its link, original audio
      folder; Create with progress, Cancel, the error above the footer, and the opening of the new project in a session), `FolderChoiceViewModel`, `SetupPageViewModelBase` (heading, busy
      state with only Cancel live, summary line, progress; Import Project of 5.3 derives from it), `SetupFolderRules`, `SetupErrorText`. The location follows the name until the user types one;
      Browse adds the name to the folder that was picked. Next waits for a valid name, location and engine; Create waits for a valid sheet and, for an engine that asks for a music pack, a zip
      file or the choice to go without. Back and Alt+Left leave a page of the start host for the start page unless it works (`ShellViewModel.NavigateBackCommand`). Wpf: `NewProjectView`
      in the frame of a setup page (`PageFrame` and the style `ShellPageFrame`: heading, a column of 872 px, summary, footer; reused by 5.3 and the pages of 6.x), `SetupPageResources.xaml`,
      and `MarkdownView` (TombLib.Workbench.Wpf, the Markdown of the CodeKit in the DarkUI theme) for the About panel. The tagline and the text of each engine ship in `TombIDE.json`
      (`Shell.NewProject.Engines.<id>`); the manifest of a package overrides the text. Section 7 picks: FLEP is an add-on that ships with the IDE (`Extras/FLEP.zip`, not part of the TRNG
      package and not a download), a check box on step 2 that is on by default; the plugins folder of an engine with plugins is choosable on step 2 (Core supported it; the default is the
      project folder). Not done: the remote source itself (a later step; the page already has its states), the mini progress bar in the status bar (the status bar names the project that is
      created; the page has the bar), and the progress of a download inside `ProjectCreator` (it acquires the package without reporting; a source that downloads reports through `AcquireAsync`).
- [x] 5.3 Import project, with the conversion notice.
      Done. Covers [FLOW-IMPORT-PROJECT] (design V05). The flow starts with the file dialog (the tile, the Command Center and the switcher ask for the game's `.exe`, so the heading arrow is the
      only Back; a canceled dialog leaves the page), and dropping a game `.exe` on the start page does the same. `ImportFolderResolver` (Core) turns the program into the project folder (the
      folder that holds the `Engine` folder, at any depth, or the folder of the program) and finds the project files that the folder has. `ImportProjectViewModel` (derives from
      `SetupPageViewModelBase`) shows what `ProjectImporter.Plan` found: the program, the launcher, the engine with its installed version (and, muted, "x is available; the import does not
      update" when a package that the IDE offers is newer), an engine list when the files do not tell the engine (none is chosen for the user), the name (the name of the folder, selected),
      the script folder (text for an engine with a fixed folder, a box with Browse for one that the user chooses), the levels folder (suggested and made on import when the folder has none),
      what the detection missed (a line for each issue), and the Backup section: the check box (on) with the number of `.prj2` files whose game setting changes and the next backup folder.
      Import runs `ImportAsync` with progress ("Updating .prj2 files... 3 of 12"), Cancel, and the error above the footer, then opens the project in a session. A folder that has a project
      file of TombIDE 1.x shows the one-time conversion notice (design V05: the file, its `.v1.bak` backup, how to go back) and its form is read only: Import opens that project, which converts
      it, and the dismissible notice of the session (step 4.7) announces it again where it is needed; a folder that has a project file of this version is opened as it is. Wpf: `ImportProjectView`
      in the `PageFrame` of 5.2. Not done: the green tint of the suggested levels path (DarkUI has no token for it; the muted line says "Suggested path").
- [x] 5.4 Rename Project dialog (shared rename dialog view).
      Done first of the four steps (the start page rows of 5.1 call it). Covers [FLOW-RENAME-PROJECT]. `RenameDialogViewModel` (`TombIDE.Presentation.Rename`) is the shared dialog of design V06 and V15:
      the name box, one line that is the muted help and becomes the error (so the dialog keeps its height), and sections of lines and options with live previews (`RenameSectionViewModel`,
      `RenameLineViewModel`, `RenameOptionViewModel`, an option that cannot be used shows its reason in place of the preview); `RenameDialogView` is its one view, 520 px wide, and Rename Level
      (6.4) derives a view model from the same base and registers it with the same view. `ProjectRenameDialogViewModel` validates the name (empty, `Engine`, a project file that is there, a
      folder that exists while the folder option is on, nothing to change) and shows the project file and the folder that follow the name. `ProjectRenameFlow` runs it for a project that is open
      (`ProjectSessionViewModel.RenameAsync` over `ProjectSession.RenameAsync`) and for one that is only on the list (opened without a window, renamed, closed), and makes the list of projects
      follow the new project file; `ShellViewModel.RenameProjectAsync` and the Command Center command "Rename Project..." (`RenameProjectCommand`, for the project in front; no default key,
      because F2 belongs to the editors of the studio) are the entries. The studio restart that the 8.1 checkpoint left open is done for the folder rename: the studio is asked about its unsaved
      documents (the project comes to the front first), stopped so that its files are let go of, and after the rename (also a failed one) a new studio is made by the studio factory and mounts
      into the container that the view offered (`StudioMount.Replace`). A rename of the name alone keeps the studio running, because no path of the studio changes. The folder rebinding of
      the script, levels and plugins folders comes with the 6.x pages and uses the same restart.

| | |
|---|---|
| Exit | Create, import, open and rename a project of every engine in the new app; the spec IDs of each step recorded. |
| Size | M |

Phase 5 and consolidation checkpoint (Opus review, 2026-11-27): 20 findings over `3c92a5d5c..2f3004bae` (phase 5, upstream passes A and B, pack 81.3; 0 high,
6 medium, 11 low, 3 style), fixed in `6a8c3af57..` the commit of this note, with tests and amended section 6 rows. Medium: a change of the session that waited
for a rename wrote the old project file path (the writer now takes the project as it is when the turn comes); a times sidecar that was in use was read as empty
inside a change and every other project lost its time; a list that the old IDE writes in place could be read half-written and replaced as damaged (now read
without a write share); opening a project while the rename of a project that is only on the list runs threw; a damaged `IdeSettings.json` that could not be
set aside let a `JsonException` escape the sidebar (a regression of F6); an import wrote a second project file into a folder whose project file had another
name or was locked. Low: the New Project folders are checked again before the install writes, and its I/O errors are the page's; Remove from List and Undo say
when the list cannot be changed; a case-only rename is followed by the list, and a project opened while the rename dialog was shown has its own message; a rename whose folder keeps its name leaves the studio running, and a studio that
cannot start again no longer replaces the rename's outcome; a failed move back no longer makes the old folder again for the lock; the exceptions that the
Toolkit types throw where the local code did not (`FolderPaths.IsSameOrInside`, `ConfinedPath` for an entry that is not a path, the studio's recycle bin) are
mapped back; the NG Center gate name and the keys that the code builds at run time are pinned by tests. Style: a stale doc comment of `IProjectDocumentWriter`, sorted usings, the owner comment of the shell's
message boxes (the process-wide `DialogOwner`, the 6a exception), the XAML of TombIDE.Wpf tab-indented like the other TombIDE projects (`.editorconfig` names
`*.xaml` now). Checked and fine: every behavior that the phase 3, phase 4 and 8.1 checkpoints fixed still holds with its pinning tests (the recycle bin flags
and refusal, extraction planned before writing and per file atomic, `.luarc.json`, atomic `.prj2` and `.trproj` writes with the migration's write outcome,
rename and levels-folder containment, Not Now, the launcher's one atomic write and the refusal of a signed one, corrupt versus transient lists and settings,
studio-first keys with the F4 and Ctrl+Alt+P fall-through, the close question with the project in front through `WindowCloseGate`, the NG Center name
byte for byte); the Subprocess swap keeps working folder, arguments, encoding and window flags; Core and Presentation stay UI-free, no engine branching
outside `Core/Engines`, no new service locator, no franchise names; both localizers load the same language ("en", fixed by `WPFInitializer`; the Toolkit one
reads it once at start, so a run-time language switch, which nothing offers today, would need it to follow); every 6b "kept" reason holds, and none can move
to the Toolkit without the design change that each names. The Lua language server: "ClientUnavailable" in the pass B smoke run was not caused by the
rewrite. That run started `TombIDE\TombIDE.Wpf\bin\x64\Debug\net8.0-windows\TombIDE.Wpf.exe`, the output of a `dotnet build` of the project alone, which has no
`TIDE` folder, so `LuaServerSetup.GetExecutablePath` found no `TIDE\LuaLS\bin\lua-language-server.exe` (reproduced: that exe shows "server failed" and
ClientUnavailable); the exe of `Build (x64)\net8.0-windows` (and a copy of it) starts the server for the test project and for a TEN project made by New
Project, again after a folder rename restarts the studio, and closes it with the project. Smoke runs must use the `Build (x64)` output. Left for later: a
cancelled import says only "Canceled" (the backup folder and the files already updated are not named; each file was written whole); a session whose rename
failed and whose folder could not be moved back still points at the old folder (only the lock is guarded); the phase 6 services take a `Project` snapshot,
so they should write through the session or the new `Func<Project>` overloads of `IProjectDocumentWriter` to follow a rename that runs meanwhile; the start
page menu spells F2 and Del itself (waits for the shortcut display of section 6b); `KeyboardOptionsView.xaml` and `ThemeOptionsView.xaml` of the studio are
still space-indented (outside the range); the studio project is not covered by the engine-branching architecture test; `AsyncCloseGateTests` live upstream now.

### Phase 6. Level Manager

- [x] 6.1 List pane: band toolbar, search, drag reorder (disabled while filtered), Alt+Up/Down, inline actions,
      action row with icons, empty-state tiles.
      Done as `TombIDE.Presentation.LevelManager` (`LevelManagerPageViewModel`, `LevelListViewModel`, `LevelRowViewModel`, `LevelManagerServices`) and `LevelManagerView` / `LevelListView`; the page replaces the placeholder
      of the first mode. Covers [LEVEL-LIST], [LEVEL-MAIN-PRJ2] (the list side) and [SHELL-TOOLBAR] for the list (design V09 to V12, R10). The heading has the icon, the title, "n levels" and, on its right, Re-build All Levels,
      a separator and Publish... as toolbar buttons (disabled until `LevelManagerPageViewModel.RebuildAllLevelsAsync` and `PublishAsync` are set by 6.5 and 6.7). The list pane is the Low pane with its 33 px toolbar band
      (Create a New Level..., Import an Existing Level..., Refresh List as an icon), the search box 8 px under it ("1 of 4" in the box), the rows (name, `~/file.prj2` or the full path of an external level with "(Ext.) ", a
      warning mark for a level whose folder or files are gone, the slot for the build state that 6.5 fills through `LevelRowViewModel.SetBuildState`), Rename Level, Open Level Folder and Delete Level as translucent icon
      buttons on the selected row, the context menu, and the action row (the hint, Re-build Level, Open in Tomb Editor as the default button). Rename Level and Re-build Level wait for
      `LevelListViewModel.RenameLevelAsync` (6.4) and `RebuildLevelAsync` (6.5). Reorder: drag and drop with a Highlight insertion bar and a dimmed row (`LevelListView`, over `MoveRowAsync`), Alt+Up and Alt+Down, and
      all off while a search narrows the list (the hint says so); the rows are reconciled with the project and not replaced, so the selection, the keyboard focus and the build state survive a change. The empty list shows
      "No levels yet" and two tiles (the tile template of the start page moved to `ShellStyles.xaml`; `ShellTileViewModel.IsOnLowPane` gives them the normal tone inside the Low pane). Keys: Enter, F2, Delete, Alt+Up and Alt+Down are
      commands of the shell's registry (`ShellCommandIds.Level*`, category Levels, defaults in `ShellShortcuts`, rebindable, listed in the Command Center), answered by the page in front (`IPageCommandSource`,
      `PageCommandRelay`); their keys work only while the keyboard focus is in the list (`PageKeyScope` on the list, `PageKeyFocus` asked by `ShellCommandContributor`, so a text box keeps Delete and F2), the Command Center and
      the buttons run them from anywhere. Services: `ILevelList`, `ILevelCreator`, `ILevelImporter` and `ILevelFolderScanner` have `Func<Project>` overloads, and the pages use only those, so a write follows a rename of the project
      that runs meanwhile (`LevelServicesFollowRenameTests`). The first read of the list scans the levels folder (the start-up scan, [SHELL-STARTUP-LOAD]) and Refresh List does it again, with the result in the status bar. Seams
      for the next steps: `ISessionPageFactory.IsReusable` and `Create(session, argument)` (a sub-page that starts empty each visit, its entry carrying an argument), `ProjectSessionViewModel.GetPage` and `DialogOwner`,
      `IShellPrompts.ConfirmAsync` (a two-button question whose default is Cancel), `LevelManagerServices` (the services of the pages in one object), `LevelErrorText` (what Core says about a level, as a sentence).
      Verified in the real exe (temporary copy of a Tomb Engine test project, `--config-dir`; pictures in `tomb-gate4-work\smoke-run\tombide-phase6`): the list and its rows, a level whose folder is gone, the Delete key asking
      its question over the list (Cancel is the default), Move Level Down from the Command Center writing the order, Create. Not checked in the exe: the drag itself (the OLE loop needs the real pointer; the view model
      under it is tested), and the Alt chords (a posted key does not set the modifier state that WPF reads; the same registry path works for Delete).
- [x] 6.2 Details pane: `.prj2` selection grid, Resources tab.
      Done as `LevelDetailsViewModel` (with `Prj2FileRowViewModel`, `LevelResourceViewModel` and `LevelResourceGroupViewModel`) and `LevelDetailsView`, beside the list with a draggable splitter (design V10, V11, R5, R10; covers
      [LEVEL-MAIN-PRJ2] and [LEVEL-RESOURCES]). The pane is the Low pane with a 33 px header band ("Selected level: Root Cellars", on the line of the list's toolbar band) and, under it, the new keyed style
      `EmbeddedTabControlStyle` of DarkUI.WPF (design R5: the strip is flush at the top of the pane on the header-row tone, the selected tab takes the pane tone and opens into the content, no border of its own; next to
      `SidebarTabControlStyle`). Settings: the two radio buttons (the latest `.prj2` by date, or a specific file of the folder) and the grid of the files (File and Modified, a "Backup" chip, on the page tone inside the Low
      pane); the choice is written to the project file at once through the project of the session (`ILevelList.SetMainFileAsync`, which also keeps the `.trlvl` of the level), the grid has no selection and waits while the level
      follows the latest file, switching to a specific file keeps the file that the level opens now, backups are listed only with "Show all .prj2 files" or when the level opens one. Resources: read only while the tab is shown (and
      again when the level changes while it is), "Loading resources..." meanwhile, three groups with their counts in a tree that fills the tab (`AlternatingTreeView` of DarkUI), each file with its picture, its name and the
      folder it comes from (relative to the level folder when both are on one drive), "File not found" in the error color for a file that the level names and that is gone (`LevelResources.ListAsync` keeps those files; the
      older `ReadAsync` still leaves them out), a message when the level names none; double click and Open run the file through the shell (a wad in the Wad Tool, found next to the IDE through `SuiteTools.FindProgram`), Open
      Containing Folder reveals it, Open With... opens the Windows "Open with" dialog. With no level selected the pane says what it will show; with no levels at all the pane and the splitter are hidden and the list fills the
      page. Verified in the real exe on a temporary copy of a Tomb Engine project (`smoke-run\tombide-phase6`): the pane for a level that names its file (the grid with its one file, the radio choice) and the Resources tab of a
      level that has none; the Resources tree with files is covered offscreen and by the view model tests (a real `.prj2` with a texture, a missing texture and a wad). Not done: the grid and the tree do not watch the folder
      for changes, they read again when a level is selected or the list is refreshed.
- [x] 6.3 New Level and Import Level pages with the shared script generator section.
      Done as `NewLevelPageViewModel` and `ImportLevelPageViewModel` over `LevelFormViewModelBase`, the shared `ScriptSectionViewModel`, and the views `NewLevelView`, `ImportLevelView`, `LevelNameFields` and
      `ScriptSectionView` (design V13, V14, R9; covers [FLOW-NEW-LEVEL], [FLOW-IMPORT-LEVEL] and [EXEC-DEFAULTS]). Both are sub-pages of the Level Manager ("Level Manager > New Level", page ids `levels.new` and
      `levels.import`, made again for each visit through `ISessionPageFactory.IsReusable`; the Import entry of the history carries the picked file): the page frame, the 148 px label grid, the summary line and the footer of
      the setup pages (`PageFrame`, `SetupPageResources.xaml`; `FormLabel` and `FormValue` moved there), and the heading Back that goes back in the history of the project. The busy state is shared with the start host pages
      through the new base `OperationPageViewModelBase` (a `ShellPageViewModel`; `SetupPageViewModelBase` derives from it): while the level is made or the files copy, the form is disabled, Back is off and only Cancel works. New Level:
      the name starts as the first free "New Level", the name is checked as it is typed (`LevelNames`: characters that a script cannot have are removed, plain English text, a level of that name, a folder with files in it), the
      data file name follows the name in a read-only box until "Use custom PRJ2 / DATA name" is checked, the summary says which file will be made from which template, and Create makes the level through
      `ILevelCreator`, asks the studio of the session to register it when the Script section says so, goes back to the list with the new level selected and says "Created ..." in the status bar. Import Level: the file dialog
      comes first (a backup, a file that is not a `.prj2`, or a file already inside the levels folder is refused there, with `LevelImporter.CheckSource`), then the page: the source, the name, the three modes (the picked file;
      the selected files of its folder, listed with their dates, a backup unchecked and disabled with its reason, Select All and Deselect All; the whole folder kept in place with the check box that sets its Game settings),
      the Script section, the summary, progress with Cancel through `ILevelImporter`. The Script section follows the engine data (`LevelScriptSection`: the check box text names the Lua file, the main script or the gameflow
      file; the horizon is offered only by an engine that has it; the audio folder is the engine's; the line under it says which files change) and gives `ScriptChoice` to both pages; the studio registration is
      `ISessionScriptRequests.RegisterLevelAsync`, and a studio that fails after the level was made leaves the level and shows an error box. Verified in the real exe on a temporary copy of a Tomb Engine project
      (`smoke-run\tombide-phase6`): the New Level page (name selected and focused, the Script section), Create with a typed name (the level, its folder, its `.prj2` and the entry at the end of the list, the new level selected,
      "Created Smoke Level" in the status bar, the registration reaching the studio), Back and Cancel. Not checked in the exe: the Import Level page (its file dialog needs a person; the page is covered offscreen with
      real files and by the view model tests, which copy, import the selected files and keep a folder in place for the classic engines, and cancel through an importer that waits).
- [x] 6.4 Rename Level dialog.
      Done as `LevelRenameDialogViewModel` (`TombIDE.Presentation.Rename`, derives from the shared `RenameDialogViewModel` of 5.4 and uses its view, registered in `ShellDialogs`) and `LevelRenameFlow` (the page
      sets `LevelListViewModel.RenameLevelAsync` with it; F2, the row icon, the menu and the Command Center all end there). Covers [FLOW-RENAME-LEVEL] (design R9, V15). "Files and folders" has the folder option
      ("Rename the level folder as well (Recommended)", on, with the `Levels/Old -> Levels/New` preview that follows the typed name) and the line "PRJ2 / DATA name" with its note that a rename keeps it
      (open question 4); "Script" has the option to rename the entries that the engine keeps for a level, worded and previewed after `LevelDefaults.RenameEntries` (the language entry, the script entry, or both;
      no engine id in the code) and disabled with the reason under it when the scripts lack the entry (`LevelRenamePlanner`, over what `session.ScriptRequests.GetLevelStatusAsync` reports). An external level
      keeps its folder and the dialog says so. OK is disabled while the name is empty after the characters that a folder or a script cannot hold are removed, while another level has the name, while the folder
      option is on and a folder of that name is there, and while nothing would change. The rename goes through the project of the session (`ILevelRenamer.RenameAsync(Func<Project>, ...)`, pinned in
      `LevelServicesFollowRenameTests`), the studio then renames the entries (`ScriptRequests.RenameLevelAsync`; a studio that fails after the rename leaves the renamed level and tells the user), the list reloads
      with the renamed level selected, and the status bar says what was renamed. `ILevelRenamer` is part of `LevelManagerServices` now.
- [x] 6.5 Build output pane, Re-build Level, Re-build All Levels.
      Done as `BuildOutputViewModel` (with `BuildOutputLine` and `BuildProblem`, `TombIDE.Presentation.LevelManager`) and `BuildOutputView` under the list and the details of the Level Manager (design V16; covers [LEVEL-LIST]
      and [FLOW-NG-STATUS] for the build). Re-build Level (the action row, the menu and the command `levels.rebuild`) and Re-build All Levels (the heading and the new Command Center command `levels.rebuildAll`, which works
      from the Level Manager) make a `BuildRequest` from the project of the session when the user asks (`BuildRequest.Levels` names the level of each file, so an event of the build finds its row) and run it through
      `IBuildService`, which starts Tomb Editor in its batch mode with no window. The events become: the build state of the rows (`LevelRowViewModel.SetBuildState`: queued, the percentage while it runs, a tick, or Failed), the lines
      of the Output pane (an icon for each kind, a running level's line updated in place with its percentage and step, the result of a level as a tick or an error line with "Open in Tomb Editor" and "Level settings" links, the
      warnings of the loader and the compiler, a summary at the end), the Problems tab (the levels that failed and the warnings, with their count on the tab), the strip (the compile icon, "Re-build All Levels: 3 of 4", the progress
      bar with the level and its step over it, Cancel Build), and the status bar (the message "Building Sun Altar (3 of 4)", a new mini progress bar and "1 failed" in the error color; `IShellStatus.ReportProgress`). One build runs at a
      time for a project: a level that is re-built meanwhile is queued ("Queued" in its row) and starts when the build before it is done; Re-build All Levels, Create a New Level and Import an Existing Level are disabled while a build runs and
      Re-build Level is disabled for a level that is building or queued (design M02). Cancel Build kills the process that was started (the service does it), empties the queue and gives the unfinished levels back their old state; closing the project
      cancels its build; only the project in front writes to the status bar (a project that comes to the front shows its build from then on). A level with no `.prj2` file is refused with a line in the pane; an editor that cannot be started, or
      a build that ends without a report, is an error line and leaves the rows as they were. The pane opens with the first build, keeps the lines of the runs before (Clear Output empties it) and closes only when no build runs. `IBuildService`
      writes nothing to the project file, so it takes no `Func<Project>` overload: the request is made from `session.Session.Project` at the moment of the click, which is as new as such a call can be. Owner feedback (2026-11-29): the pane is drawn as the list and the details above it (the Low tone with the Border_Low edge, the 33 px `ShellHeaderBand`, 16 px gutter and content inset, no box around the lines) with the Output and Problems tabs in `EmbeddedTabControlStyle`, which now also has a strip at the bottom (`TabStripPlacement="Bottom"`, DarkUI.WPF), and the icon of the engine notice is centered on its text. Not done: the Output header's "Show output from" is
      only a label (the build is the one source), the pane has a fixed height of 206 px (no splitter), and the build of a project in the background does not show in the project switcher's state legend (design V22).
- [x] 6.6 Update Engine page and the engine status item and notice states.
      Done as `TombIDE.Presentation.EngineUpdate` (`SessionEngineStatus`, `EngineStatusTracker`, `EngineNoticeViewModel`, `UpdateEnginePageViewModel`, `UpdateEnginePageFactory`), the views `UpdateEngineView` and `EngineNoticeView`, and
      `UpdatePackageSource` in Core. Covers [ENGINE-UPDATES] and [LEVEL-BANNER] (design V09, V19). The state of the engine of each open project is read from `IEngineUpdateService.GetStatusAsync` (and its preflight) against the packages of the
      IDE (`UpdatePackageSource`: the bundled ones and the ones installed from files, the installed one winning when its version is not older, as the new project page decides; the remote source joins when it is built) and kept per session by
      the tracker. The engine item of the status bar shows the engine and its installed version, then the state: a tick and "Latest", the warning icon and "Update available", "Outdated" (too old to update automatically, or the next release needs a
      migration) or "Newer than this TombIDE"; an engine that the IDE does not update shows its name only and its item opens nothing. A state that needs the user adds a notice under the heading of the Level Manager in the notice frame
      (the update available, with Update Engine...; the same with the button disabled and "Close the game to update." when the preflight finds the game running or a file open; a version that cannot be updated automatically, with its reason;
      an engine newer than this TombIDE, with Check for TombIDE Updates) and a legacy project structure adds the non-blocking note with "What does this mean?". The page is "Level Manager > Update Engine" in the frame of the other sub-pages
      and has the four states of the design: Available (the headline, the package and its source, what is replaced, what is kept, the checks "Before updating", Not Now and Update Engine, with Check Again while a check fails; an up-to-date engine
      offers Reapply Engine Update there), Working (one progress bar with the step, Cancel until the files start to be replaced, Back off, the mini bar and "Updating Tomb Engine..." in the status bar), Done (what was replaced, where the backup is,
      the warnings, Show Backup in Explorer, Re-build All Levels, which goes to the Level Manager and starts the build, and Done) and Failed (what went wrong and that the previous files were put back, or where they are, Show Log, Close and Try Again). `Update Engine...` and
      `Reapply Engine Update...` are commands of the registry (category Levels, no default key; they open the same page, for an engine that the IDE can update). After an update the item and the notice read the state again.
- [x] 6.7 Publish page (README in the CodeKit editor with the studio's settings).
      Done as `PublishPageViewModel` (`TombIDE.Presentation.Publish`, with `PublishPageFactory`, page id `levels.publish`) and `PublishView`. Covers [FLOW-ARCHIVE] (design V18, 2.9.8). "Level Manager > Publish...", opened by the heading button, the context
      command `levels.publish` of the registry and the Command Center: the README on the left, the archive file with Browse on the right (the path starts as `<project folder>\<name_with_underscores>.zip` from `SuggestFileName`; it is checked as it is
      typed: not empty, a valid file name, `.zip`, the folder is there), "The archive will contain" (the engine and launcher files, the compiled levels by the data file extension of the engine, the README, the estimated size, from `IPublishService.PlanAsync`),
      the reminder to verify the archive, and Generate Archive, the default button. An archive that is there is asked about (two buttons, Cancel the default; the service replaces it only when the new one is whole). While the archive is written the form is
      disabled, Back is off, the footer is the progress bar ("62 %  -  Compressing Engine/Bin/x64/TombEngine.exe") with Cancel, and the status bar has the message and the mini bar; Cancel leaves no file. When it is done the footer says "Archive created: X.zip (96 MB)" with
      Show in Explorer and Generate Again; a failure is an error line above the footer. `IPublishService.PlanAsync` and `PublishAsync` have `Func<Project>` overloads (the page lives for minutes, so it gives the project of the session when the work starts, and a rename
      of the project folder meanwhile is followed; pinned in `PublishServiceTests`). The README is edited in the text editor of the Scripting Studio of the project: `IScriptingStudioHost.CreateTextEditorAsync` (new in the hosting contract, `IStudioTextEditor`) makes
      the CodeKit text editor in plain text mode, with no line numbers, with `EditorSurface.ApplyStyle` (the colors of the editor theme) and the font, the size and the word wrap of the studio's editor settings, which it follows live (`StudioTextEditor`,
      tested in `TwoRunningStudiosTests`); `PublishView` puts it in its place through `ScriptingSessionStudio.CreateTextEditorAsync`, and a project without a studio gets a plain text box. `IBuildService` and `IPublishService` write nothing to the project file; only the publish
      needed the overload, because its page outlives a rename (the build page makes its request at the click).
- [x] 6.8 Delete Logs command (owner decision 2026-11-29: the old Utilities button "Delete all logs and error dumps from the engine folder" becomes a Level Manager command next to Publish, with its Command Center entry).
      Done as `LogCleaner` (`TombIDE.Core.Utilities`, `ILogCleaner`: `FindAsync` lists what would go, `DeleteAsync` moves it into the recycle bin through `IFolderRecycler`, a folder counts once, an item that cannot be moved is left and counted,
      a file that went away meanwhile is no failure) and `LogCleaningFlow` (Presentation). What counts as a log or an error dump is data of the engine record, `EngineDefinition.Logs` (`LogLayout` in `TombIDE.Core/Engines`: file names and patterns of the engine
      folder, patterns below it, folders that hold only logs): every engine has the common rules (`*.log` anywhere in its folder and a `logs` folder, `LogLayout.Standard`), and the classic engines add the crash files of their patched executable
      (`DETECTED CRASH.txt`, `db_patches_crash.bin`, `LastExtraction.lst`, `Last_Crash_*.txt` and `.mem`, `*_warm_up_log.txt`); no engine id is in the code. The command is "Delete Logs..." on the Level Manager heading after Publish, and `levels.deleteLogs`
      ("Delete Logs and Error Dumps...", category Levels, no default key) in the registry and the Command Center. It finds first: nothing found says "No log files or error dumps were found." in the status bar and asks nothing; otherwise one question with
      two buttons whose default is Cancel names the number ("Move 12 log files and error dumps of the engine folder into the recycle bin?"), and the status bar reports "Moved 12 log files and error dumps into the recycle bin." or, when some could not be
      moved, how many. The `.tide` state folder of the studio and the `_UPDATE_BACKUP` folder are never listed.

| | |
|---|---|
| Exit | Every Level Manager flow works on a TombEngine, a TRNG and a TRX test project, including the script requests to the studio. |
| Size | L |

Phase 6 checkpoint (Opus review, 2026-11-29): 8 findings over `c7dd4b17a..8ff614e59` (6.1 to 6.8 and the owner restyle; 1 high, 2 medium, 4 low, 1 style), fixed in `5205db655..` the commit
of this note, with tests and new section 6 rows. High: a page whose operation runs (Update Engine, Publish, New Level, Import Level) could be left through the sidebar, the title bar's Back
and Forward, the Command Center, the engine item and the notice; the page is made again on each visit, so the operation went on without its page and a second engine update could start over
the same engine folder, and the project could be closed (or the IDE exited) while the update replaced files. `ShellPageViewModel.CanLeave` and `ProjectSessionViewModel.CanLeaveCurrentPage`
now hold the session on the page (navigation refused, Back, Forward, Rename Project and Update Engine disabled, the close and the exit refused with a message that names the page; New Level
and Import Level end their operation before they go back). Medium: Delete Logs followed junctions and symbolic links below the engine folder (the recursive `*.log` enumeration of .NET
enters them) and would have recycled the logs of another folder (`FolderReader.GetOwnFiles` skips reparse points, a `logs` folder that is a link is left); a build of the levels did not hold
what it uses: Rename Level and Delete Level worked on a level that was building or queued, Publish could archive a level that Tomb Editor was writing, and Update Engine could replace the
engine folder that the build writes into (the compiled levels and the node catalogs); the first two are disabled for such a level, Publish while a build runs, and Update Engine lists the
build as a failed check, checked again at the click. Low: the bar of the Output strip was cut at the bottom (a 22 px box around the 24 px DarkUI bar; owner feedback, re-shot in
`ten-05-build-running.png`); `EmbeddedTabControlStyle` named the TombIDE Level Manager and its design ids in DarkUI.WPF and read the strip placement through an ancestor binding
(`TabItem.TabStripPlacement` in a `MultiTrigger` now); the smoke's TEN build wrote into the build output of the repository (below); the studio was not covered by the engine-branching architecture test (now a
ratchet over `TombIDE.ScriptingStudio` and `.Hosting` with the three existing branches of `OptionsService` as the baseline). Style: the null-forgiving operator in `BuildRequest.ForProject`. The build output path of the smoke run: the `.ten` that the TEN
re-build wrote to `Build (x64)\net8.0-windows\Game\data\Moss Garden.ten` came from the fixture, not from TombIDE. The smoke put a level made with `Level.CreateSimpleLevel` over the
broken test `.prj2`, and that level keeps the editor's default game settings (`$(EditorDirectory)\Game`); TombIDE builds a level with the game settings of its `.prj2`
(`BatchCompileList.Location` stays empty), as the legacy `LevelCompileService` did, and a level that New Level or Import Level makes points at the engine folder of the project
(`Prj2Template`, `Prj2GameSettings`). The generator of the smoke now writes the project's game settings into the level, the smoke checks that the copy has the `.ten` and the build output
has no `Game` folder, and the stray folder was removed; the re-run writes `Engine\data\Moss Garden.ten` of the copy. Checked and fine: renames go through `ILevelRenamer.RenameAsync(Func<Project>)`
and `session.ScriptRequests`; every write of the pages goes through the session or a `Func<Project>` overload (the remaining `Session.Project` reads make requests at the click or read only);
Cancel Build kills the editor, empties the queue and gives the rows back their state, and closing the project cancels the build; the engine update keeps its backup and its rollback in Core
(phase 3) and the page shows Restored or the backup folder; the publish stages the archive beside the output and a cancel leaves no file; Delete Logs lists only `EngineDefinition.Logs`, never
`.tide` or `_UPDATE_BACKUP`, and moves into the recycle bin; Core stays UI-free, Presentation WPF-free, no active-project singleton, no engine branching outside `Core/Engines`, no global
main-window lookup in the new views (owners come from `session.DialogOwner`); `IScriptingStudioHost.CreateTextEditorAsync` / `IStudioTextEditor` keep the hosting contract small (the
editor follows the studio's settings on the UI thread and is disposed by the view, a stopped studio gives the fallback text box); the Output pane's scroll bar is the DarkUI scroll bar (its
thumb is at the minimum length because the pane keeps every line of every run); no hard-coded key text (the reorder hint and the tooltips read the shortcut service); CRLF, tabs, ASCII and no
franchise names in the range. Left for later: the Output pane keeps every line of every run (no cap, not virtualized; Clear Output empties it) and scrolls to the end on each new line even when
the user scrolled up; a project rename from the start page list of a background project with a busy page is refused only for an open session that the shell knows; Launch Game stays available
while a page works (the update's preflight refuses a running game before it replaces files); the TEN archive takes `Engine/Scripts/.API` and `.luarc.json` with the scripts (phase 3 layout,
to look at with the release layout); the README typed by the smoke once had stray characters (`tioSmoke README`), a timing of the smoke's key input, not seen in the app. Tests at the end: TombIDE.Core.Tests 1961, TombIDE.Wpf.Tests 106, Characterization 333 and the full
ScriptingStudio suite 954 of 957 (1 skipped); its two failures under the load of the whole run (`ReloadTests.DecideLater_ChangesNothing_AndASaveMeetsTheConflict`, a wait for the
question that timed out, and `EngineRequestTests.Ten_RegisteringALevel_...`) pass alone and with their classes, and the studio code is unchanged in this checkpoint: timing flakes to watch.

### Phase 7. Plugin Manager

- [x] 7.1 List with display names, band toolbar, install progress, banner and horizontal splitter, Markdown
      description, Download More Plugins link.
      Done as `TombIDE.Presentation.PluginManager` (`PluginManagerPageViewModel`, `PluginListViewModel`, `PluginRowViewModel`, `PluginDetailsViewModel`, `PluginDescription`, `PluginErrorText`,
      `PluginManagerServices`, `PluginManagerPageFactory`, which replaces the placeholder of the mode) and `PluginManagerView` / `PluginListView` / `PluginDetailsView` (design V17, V17b, R10;
      covers [PLUGIN-MANAGER]). It is built from what the Level Manager has: the heading (the picture, the title, "4 plugins", and on its right Download More Plugins as a hyperlink with the
      arrow glyph, which opens the address that the engine record holds, `PluginLayout.DownloadAddress`), the notice of a converted project file, then the list pane and the details pane, both
      the Low pane with the Border_Low edge and the 33 px `ShellHeaderBand`, the 16 px page margin and a draggable splitter. The list has the band (Install Plugin from .zip Archive..., Install
      Plugin from Folder..., Refresh Plugin List as an icon), the search box (a DarkUI `SearchBox` since R8 lane I, which the list of levels uses as well; the old `ListSearchBox` is gone, the ids `LevelSearch` and `PluginSearch` stay on the box and the count is its `ItemStatus`), rows
      with the display name and the DLL file name under it, Open Plugin Folder and Remove from Project as the translucent icon buttons of the selected row (Install in place of Remove for a plugin that
      is not deployed), the context menu, and the empty state with two tiles; a .zip archive or a folder dropped on the list is installed. The details have the band "Selected plugin: X", the
      banner (the image of the plugin, `FileImageConverter`, read whole), the horizontal splitter, the compact header and the description in `MarkdownView` (Markdown when it has marks of
      Markdown, plain text otherwise: `MarkdownView.IsPlainText`; links open through `ShellLauncher`). An install shows in the plugin's own row: the slim bar, the step, and Cancel Install, a filled
      stop glyph that is new in TombLib.Icons (`Misc/action_stop_filled`, design M04), and in the status bar; `PluginProgress.CanCancel` is off once the files are copied into the project.
      After an install the studio of the session is asked for the entries of the plugin (`session.ScriptRequests.AddPluginAsync`: `Plugin=` in the script, the string in the language file) and
      told that the plugins changed; Refresh, removal and deployment tell it as well. Core: `IPluginService` has an overload of every operation that takes `Func<Project>` (the install asks
      again after staging; a plugin that the list read before the project folder moved is found again in the plugins folder by the name of its folder and its library), pinned in
      `PluginServicesFollowRenameTests` (it also installs a plugin whose paths are longer than 260 characters). The page cannot be left while an operation runs (`CanLeave`, as the phase 6
      checkpoint established), and all the page commands are in the registry (category Plugins, `plugins.*`, key scope `plugins.list` for the two that act on the selected plugin), with no default
      key: Delete belongs to Delete Level and the registry gives one chord to one command (section 6; the phase 7 checkpoint gives Delete to both lists through one shared command). Verified in the real exe on a temporary copy of a TRNG test project (`--config-dir`;
      pictures and notes in `tomb-gate4-work\smoke-run\tombide-phase7`, the project copied to a short temporary folder): the empty state, install from a .zip file through the real file dialog
      (the plugin folder, the library in the engine folder, the script file in the folder of the mnemonics, `Plugin= 1, plugin_lanterns, IGNORE` in `Script.txt` and the string in `English.txt`,
      the status bar), the details with the banner and the rendered description, install from a folder (a plugin with no display name and a plain description), the search, Refresh, and the
      removal (the question, then the plugin folder and its library in the engine folder and its script copy gone, and its entries in the scripts kept); the Plugin Manager is not offered for the Tomb Engine,
      and the Command Center does not go to it there. Not checked in the exe: a drop on the list (the OLE drop needs the real pointer; the view model
      under it is tested), Cancel Install in the running exe (the install of a test plugin ends in milliseconds; the view model and the row are tested with a service that waits), and a
      deployment that fails (tested with a library held open). A path longer than 260 characters: the install of such a plugin works through .NET (the test pins it), and the exe has no `longPathAware`
      manifest, so the shell steps that are not .NET (the recycle bin, the explorer) may refuse such a path with a message that names it; the manifest is left alone (section 6, to confirm).

      Owner nits (2026-11-29, pictures and notes in `tomb-gate4-work\smoke-run\tombide-nits`; section 6 rows "Plugin description by file extension" to "Download More Plugins button"): the description is decided by the file
      extension and has no box and no label, at 14 px; the banner is centered and never scaled up; every splitter has the grip (`GripGridSplitterStyle`); Download More Plugins is a header button over `PluginLayout.DownloadSources` (a list of
      label and address, a dropdown for several; verified in the exe with two sources put in the data for the picture only); the Level Manager has a resizable Output pane whose height is kept in `IdeSettings.json`.

Phase 7 checkpoint (Opus review, 2026-11-29): 10 findings over `8cfff1c64..c26155b6b` (7.1; 6 medium, 4 low), fixed in `439d84814..` the commit of this note, with tests and new
section 6 rows. Medium: the deploy wrote the `plugin_*.script` files into the shared `TIDE\NGC` folder while the NG Center build of another open project could be reading the scripts it
had staged there (the deploy now takes the turn of `NgCenterGate`, moved from `TombLib.Scripting.IrisScript` to `TombLib.Scripting.Building` so that Core can use it); the install from a
folder entered junctions and symbolic links (it copied folders from outside the plugin, and a link back to a folder above copied without end) and, with the temporary folder itself picked,
copied its staging folder into itself (`PluginInstaller` skips reparse folders and the staging folder, and counts the files with `FolderReader.GetOwnFiles`); a banner file that does not
decode threw from `FileImageConverter` into the unhandled exception handler and stayed locked (`FileFormatException` was not caught, and a failed `UriSource` keeps the file open; the image
is read whole into memory now); a zip file whose list of entries is damaged threw `InvalidDataException` past the page (now `PluginProblem.SourceUnreadable`); an unexpected exception in an
install left the list busy and the project held on the page (the end of the install is in a `finally`); `MarkdownView` showed an empty description when the selection moved between a
Markdown and a plain-text description (its shared property callback read `e.NewValue`, which is the `bool` of `IsPlainText` on that change). Low: Del did nothing in the plugin list (design
V17), because the registry gives a chord to one command and Delete was Delete Level's: Delete is now one shell command, Delete Selected Item... (`page.deleteSelected`), that the page in front
answers with Delete Level or Remove Plugin from Project, scoped to both lists, so a search box keeps Delete (section 6); a new plugin whose copy into the project failed left a half-written
folder that was listed and deployed (it is deleted; a reinstall over an older version keeps the newer files); the second install label was cut at the Refresh icon in a list pane dragged
narrow (short labels below 440 px of band, full names in the tooltips, design R10); the rows of both pages had no automation name (UI Automation and screen readers read the type name of the
view model; the name of the plugin and the display name of the level now). Verified in the real exe (pictures `p7c-*`, `p7long-*` and notes `notes-p7c-*.txt` in the phase 7 smoke folder):
the banner and the Markdown and plain descriptions in turn, Delete in the search box (nothing) and in the list (the question, then the removal), and a project root of 244 characters (a
plugin file path of 553 characters installed and removed with no error; section 6, long paths, recommendation: no manifest change now). Checked and fine: installs stage in
`%TEMP%\tombide-plugin\<guid>` and ask for the project again after staging (`Func<Project>`), a cancel before the copy changes nothing, the zip extraction is confined by the Core extractor;
removal moves into the recycle bin and does not follow links (`FolderReader.GetOwnFiles`); the script entries go through `session.ScriptRequests` and work with the studio not running;
`CanLeave` holds the page while an operation runs, as the phase 6 locks do; `DownloadAddress` is data of the engine record only; Core stays UI-free and Presentation WPF-free; no franchise
names, no hard-coded key text, no null-forgiving operator in the production code of the range; the search box of the Level Manager keeps the automation id `LevelSearch`; its count is the `ItemStatus` of the box (`LevelSearchCount` and `PluginSearchCount` went with `ListSearchBox`). Left for later: the tooltips
and the menus of both lists read the shortcut once and do not follow a change in Keyboard Shortcuts... until the page is made again (as in phase 6); Cancel Install clicked in the moment the
copy into the project starts is ignored without a word; a reinstall over an existing plugin that fails midway keeps a mix of old and new files (section 6); a plugin folder that is itself a
junction is removed by the shell's recycle bin, which moves the link and not its target (not tested in the exe); the tests keep some `!` of phase 7.1. Tests at the end: TombIDE.Core.Tests 1995, TombIDE.Wpf.Tests 118, Characterization 333 and the full
ScriptingStudio suite 956 of 957 (1 skipped); the two timing flakes of the phase 6 checkpoint passed in the whole run this time.

| | |
|---|---|
| Exit | Install, deploy and remove a plugin on a TRNG test project, with its script references. |
| Size | M |

### Phase 8. Studio hosting and the Game page

- [x] 8.1 Studio hosting contract (runs right after phase 4): a WPF mount next to the WinForms one, the engine id
      instead of `TRVersion.Game`, `IScriptingStudioProjectSource` over a `ProjectSession`, and studio requests per
      session (today one relay is resolved globally in `FormMain`).
      Done in five commits. Contract (`TombIDE.ScriptingStudio.Hosting`): `IScriptingStudioProjectSource` carries `EngineId` and `ScriptProfileId` instead of `TRVersion.Game`; the host takes the profile
      from its own engine data (`EngineDefinition.ScriptProfile` in the new IDE, `LegacyEngines` in the old one), so the studio holds no table of engines and the contract no longer references TombLib.
      `IScriptingStudioHost` has two lives: it runs from `Start` (or the first `Mount`) to `StopAsync`, and it is shown while mounted. New: `Start`, `IsMounted`, the WPF `Mount(Decorator, Window)` next to
      the WinForms one, and `Unmount`, which releases what a mount made and keeps the content and the services, so the studio can be unmounted and mounted again, into the same container or another
      one (mount and unmount are symmetric; a studio that is mounted elsewhere moves). The WPF mount never registers the window as the dialog owner of the process (the shell window does that once;
      several studios share it); a studio that never started writes nothing when it stops; requests wait for a startup that is running. The old IDE keeps its WinForms mount.
      Seams (Presentation): `ISessionStudio` got `Start`, `Unmount` and `NotifyWindowDeactivated`; `StudioMount` starts the studio when its files are ready (the studio runs for every open project,
      shown or not) and mounts it into the newest container that a view offers, and a container that went away unmounts only when it still holds the studio; `ISessionScriptRequests` is what the
      pages of a session ask of the scripts, in the types that the Core services produce (`ScriptRegistration`, `LevelScriptStatus`, `PluginScriptRequest`), and `StudioRequestMapper` (Wpf) maps
      them to the studio's own requests over the studio of that session; a session without a studio changes nothing (`NoScriptRequests`). `ProjectSessionScriptingSource` is the contract over a
      `ProjectSession`. The Script page of a session with a studio is `ScriptPageViewModel` and `ScriptPageView` (no heading, no margin; the studio is the child of a `StudioSurface`, offered with
      the window it is in; it also follows a change of the data context, because the shell shows the page of another project in the same view and WPF then raises neither Loaded nor Unloaded: found
      in the real exe). The Close Projects review and the close gate ask each studio (`HasUnsavedWork`, `RequestCloseAsync`); File > Exit of a studio closes the application through the gate.
      One container for each project (`StudioContainers`, in the studio project): the studio's composition has one command host, one set of key bindings and one palette for a container, and a
      project registers its commands into the host when it starts, so a second project in the same container cannot register its commands (the host refuses a command id twice). Each session
      gets a container of its own (documents, tabs, search, file watcher, language servers and their processes, request router, build, command handlers; a language server starts on the first
      document that needs one, and a project in which no Lua file was opened starts none; closing a project ends exactly its own services). Shared: the settings store and the named layouts of the
      user (their files are written from the state in memory, so two stores over one file would write each other's changes away); not shared: the key bindings (a shortcut changed in one studio
      is read by the studio of another project when it next starts). What the studio remembers (settings, key bindings, layouts, drafts, agent bridge settings) is in the configuration folder of
      the run. Keys: while the keyboard focus is inside a studio, the shell's commands are unavailable for the key (so it falls through to the studio) except Launch Game and the project
      switcher, which the studio does not bind (`StudioFocus`). Plugin script files (the flag of phase 3): the shared `TIDE/NGC` folder stays (NG Center finds `plugin_*.script` next to itself), and
      the studio's NG Center build owns it for the length of a build: before every build it stages the plugin scripts of its own project (those another project left are removed), and one build runs
      at a time in the process (`PluginScriptStaging`, `NgCenterGate`); the editor already read the mnemonics of a project from its own plugins folder. Tests: the mount point, the source for
      all eight engines, the mapper, the session studio over a recording host, the view (load, unload, new view, another project's page in the same view), the focus probe, two real studios in two
      containers that open, edit, save and answer their close question at once (`TwoRunningStudiosTests`), the NG Center staging and gate. Verified in the real exe on temporary copies of a Tomb
      Engine and a TRNG test project (screenshots in `tomb-gate4-work\smoke-run\tombide-8.1`). Not done, left for the 8.1 checkpoint and the later steps: the studio does not follow a rename of
      the project or a rebinding of the script, levels or plugins folder until it starts again (the Rename Project dialog of 5.4 and the folder pages of 6.x restart the studio of the session);
      the studio's own Command Center box in its toolbar row, its own Back and Forward and its files palette are not joined to the title bar yet; the shell's Back and Forward do not record places in
      documents; no mini progress or tab indicator for a silent change (the status bar says it); the old WinForms mount stays until phase 9.
- [ ] 8.2 Game page (owner decision 2026-11-29: Utilities is built new for the initial release, not hosted). One
      scrolling page, design `tomb-gate4-work\design\tombide-wpf\utilities-redesign.html` (U01 to U19, locked
      2026-11-29): Project (name, launcher, locations), Launcher icon, Splash screen (the splash.xml editor embedded,
      with a live preview), In-game images (slots from the engine record, each full-screen picture with a screen
      shape preview). Publish and Delete Logs stay on the Level Manager (6.7, 6.8). Every old control has a place
      (U12); the old WinForms section is not moved into a temporary project.
- [x] 8.2a Engine image slots (Core, data). `TombIDE.Core/Engines/ImageSlot.cs`: `ImageSlot` (id, label key,
      locator, rules, blank kind, default source, screen fit); the locators `FixedFile`, `PakImage`,
      `GameflowJsonPath` (gameflow file and JSON path, the picture folders in the order the game searches them:
      both TRX layouts, `Engine\cfg\trN` with `Engine\data\images` and `Engine\games\trN-custom` with its own
      `images`), `LuaCall` (file, function) and `LuaLevelProperty` (file, level, property); `ImageRules` (formats,
      exact or allowed sizes, alpha rule: any or binary, BMP black key); `ScreenFit`: `Stretch` (TRLE and TRNG
      load.bmp, to confirm in the game), `Smart` (TRX: stretched within 10 %, side bars when the picture is
      narrower than the screen, center crop when it is wider), `Cover` (Tomb Engine full-screen pictures), none for
      logos; `ShapeVersions` (TRX: `WxH` folders next to the picture holding the same file name, the picture ranked
      as 16:9). `EngineDefinition.Images` replaces `EngineFeatures.StartupImage` and `InGameLogo`; the launcher
      sections follow `ProjectStructure` (a launcher exists). Tests: the slots of all eight engines (U10). Size S.
      Done (2026-11-29). `ImageSlot` (id, label key, locator, rules, blank, default, fit, shape versions, may be not set, missing is information, script link file), the locators
      `FixedFileLocator`, `PakImageLocator` and the script references `GameflowJsonPathLocator` (a JSON path with array filters such as
      `title.sequence[type=display_picture,legal=true].path`, and the layouts: the game flow file, the folder that new pictures are written to, and the folders the game searches in
      order), `LuaCallLocator` and `LuaLevelPropertyLocator`; `ImageRules` (native and accepted extensions, the conversion target, the BMP depth, the allowed sizes, the alpha rule,
      black as the transparent key); `ImageDefault` (a template file or an entry of an archive of the templates folder); `ScreenFit` (None, Stretch, Smart, Cover);
      `ShapeVersionRules` (the shape that the game ranks the picture as, and the shapes that the page offers); `ScreenShape` and `ImageSize`. `EngineDefinition.Images` replaces
      `EngineFeatures.StartupImage` and `InGameLogo`; the data is in `EngineImageSlots` (the classic engines: loading screen and logo; TRX: legal screen and menu image, both
      layouts for each of the three games; the Tomb Engine: loading screen, title loading screen, intro image and logo; TR2Main and tomb3 have none). A slot's id is stable
      (`loading-screen`, `title-logo`, `legal-screen`, `menu-image`, `title-loading-screen`, `intro-image`) and its label key is `Game.Slot.<Name>` (the strings are for 8.2d and
      8.2e). Tests (`ImageSlotTests`, 24): the slots of all eight engines, both TRX layouts, the fit and versions of each, and that every picture a package ships is in the bundled
      templates (a real read of the archives).
- [x] 8.2b Image services (Core). `TombIDE.Core/Game/`: `ImageInspector` (size, format, bit depth, alpha
      histogram), `ImageFixes` (fit, resize down, round alpha, crop to a shape, 24-bit BMP, PNG), `UkLogoPak` (read
      and write the PAK), `ImageSlotStore` (resolve a slot to its file as the game does, write atomically, Use Blank,
      Reset from the package or the templates, an Undo copy; TRX versions added, replaced and removed, saved under
      the picture's exact file name and renamed with it), `ShapePreview` (pure geometry: the version the game picks
      for a screen shape, by the smallest relative error, and the drawn rectangle for stretch, side bars, crop and
      cover; tested with the cases of U16 and U17), the reference reader for gameflow.json5 and Gameflow.lua, and the
      name change through `ISessionScriptRequests` (Q4). A picture decoder: SkiaSharp (MIT) reads BMP, JPEG and WEBP,
      Pfim (the library that Tomb Editor reads TGA with) reads TGA, PCX has a small decoder of its own (owner decision 2026-11-29, see the section 6 row "Picture decoding"). Size M.
      Done (2026-11-29), `TombIDE.Core/Game/`. Pictures: `ImageDecoder` (`IImageDecoder`; PNG with the managed decoder of the Toolkit, BMP, JPEG and WEBP with SkiaSharp, TGA with Pfim,
      PCX with a decoder of our own (8-bit with a palette, 24-bit in planes, run-length coded); a 32-bit bitmap without an alpha mask is opaque), `ImageEncoder` (PNG and 24-bit BMP only;
      nothing writes WEBP or JPEG), `ImageInspector` (size, type, depth, alpha histogram, black and near-black counts), `ImageFixes` (fit, fill, resize, round alpha at 128, crop to
      a shape; none upscales, none changes its input), `ImageCandidate` and `ImageChecker` (a picture is read, checked against its slot and offered fixes before anything is
      written; a copy when the game reads its type, otherwise converted; "Fix Both and Use" is `ApplyDefaultFixes`; the splash-like sizes choose the largest size the picture has
      pixels for, Fit or Fill), `UkLogoPak` (the old PAK code: the raw size as a 32-bit prefix, zlib, 512 x 256 x 3 bytes; black is transparent, an opaque black pixel becomes
      `#010101`). Scripts: `ScriptReferenceReader`, `ScriptReferenceEditor` and `ScriptReferenceChange` read the name of a picture in a JSON5 game flow (a tolerant scanner that
      keeps every byte; array filters in the path) or in `Gameflow.lua` (a small lexer that skips comments), and work out text edits that replace the name inside its quotes, add it
      where the script keeps such names, or remove it again; `IScriptReferenceChanger` changes it (`FileScriptReferenceChanger` edits the file atomically). `ISessionScriptRequests`
      now extends it: `StudioRequestMapper` asks the studio's new `IScriptingStudioRequests.ChangeTextAsync` (the router applies the edits Core worked out to the open document or
      the file, one undo step; the studio stays free of engine knowledge), and `NoScriptRequests` edits the file itself. `ImageSlotStore` (`IImageSlotStore`, registered as a
      singleton with `IImageDecoder`): `ReadAsync` (status Default, Custom, Blank, NotSet, Missing, Unreadable, ScriptMissing; the information state of the intro image; versions;
      problems), `LoadPictureAsync`, `CheckAsync`, `UseAsync`, `UseBlankAsync`, `ResetAsync`, `RemoveAsync`, `CheckVersionAsync`, `AddVersionAsync` and `RemoveVersionAsync`, each
      with an `ImageSlotUndo` that holds the old bytes and the opposite script change in paths relative to the project folder. Every operation takes a `Func<Project>` and asks it
      again when it has the turn, writes atomically inside the engine folder and never through a junction, recycles what it removes, and takes its files back when the script cannot
      be changed. A picture of another type than the name says is written next to the original under the same name and the name changes (the package's file is never deleted); a
      version has the exact file name of the picture, so "Save Both as PNG" makes the picture, its versions and the name PNG. `ShapePreview` is the pure geometry (the version the
      game picks by the smallest relative error, then stretch within a tenth, side bars, crop, cover). Tests (Core 2165, 132 new in `TombIDE.Core.Tests.Game`, with the router and
      mapper tests of the studio): decoding of every type with generated pictures, the fixes, the candidates of every engine, the real package scripts, the U16 and U17 geometry,
      the store on a TR1X, a TR2X, a TR3X, a TRNG, a TRLE and a Tomb Engine project (both TRX layouts), the rename of the project folder between the look and the write, a junction,
      a failing script and a busy file.
- [x] 8.2c Launcher, icon and splash (Core). `LauncherIconReader` (the images of the icon group resource: sizes
      and bitmaps; no shell cache, no temporary exe), the size check (256, 48, 32 and 16 px, 24 optional) and "add
      the missing sizes" (written through `ExecutableIconWriter` as `LauncherFile` does; a signed launcher is
      refused), `LauncherRenamer` (`FileNamePolicy`, the engine's own exe names refused), the `SplashSettings`
      record and `SplashSettingsStore` (the element names and enum spellings of splash.xml today, the defaults,
      clamped ranges, an atomic save), the `SplashPicture` rules, Live Preview through `IGameLauncher` (`-p`, the
      TombIDE launcher only). Size M.
      Done (2026-11-29), `TombIDE.Core/Game/` (registered as singletons next to `IImageSlotStore`). Launcher icon: `ILauncherIconService` (`LauncherIconService`) reads the images
      of the icon resource of the launcher with the Toolkit's `ExecutableIconReader` (no shell cache, no temporary exe) into `LauncherIconState` (status, images largest first with
      their pixels, the missing sizes among 256, 48, 32 and 16 with `CanFix`, `IsDefault` by comparing the images with the engine's default .ico, `IsSigned`); 24 px is allowed and
      never required. `CheckAsync` reads an .ico of the user into a `LauncherIconCandidate`; `AddMissingSizes` makes the small sizes from the largest image (never enlarging, so a
      missing 256 has no fix); `UseAsync` and `ResetAsync` write through `ExecutableIconWriter` atomically over the launcher found at the write (`Func<Project>`), a signed launcher
      is refused with its own failure and left as it was, and `LauncherIconUndo` writes the old images back (the launcher as it was when it had none). `Project.FindProjectLauncher`
      finds the launcher of the project and looks again when it is not where the layout of the folder said (the launcher was renamed), and `FindLauncher` uses it, so Launch Game,
      the launcher update and Publish follow a rename. `ILauncherRenamer` (`LauncherRenamer`, the port of Rename Launcher): `Check` gives the status (Ok, NoLauncher, Empty,
      Unchanged, Taken, EngineExecutable, Invalid) and the cleaned name (illegal characters left out, a typed `.exe` is not doubled, `FileNamePolicy.Windows` and the device names
      refuse the rest; the executable names come from the engine record); `RenameAsync` moves the file (a case-only change through a name in between) and asks for the project again
      at the write. Splash: `SplashSettings` (`SplashAccent`, `SplashGradientFlow`, `SplashColor`, `SplashBar`; the defaults of the template; opacities 0 to 255, display time 1000
      to 5000 ms), `SplashSettingsStore` (`splash.xml` with the element names and the spellings of the launcher, changed in place so that comments, other elements and a color that
      did not change keep their text, written atomically in one turn after the other and not at all when nothing changes, so a debounced page can call it freely; color names come
      from an own table of the 140 HTML names, Core uses no System.Drawing), `SplashPicture` (the `splash.bmp` slot for the image slot store: three 2:1 sizes, PNG and JPG
      converted, Fit or Fill, a project with no picture is NotSet and no problem, Remove Picture is `RemoveAsync` with Undo). Live Preview: `IGameLauncher.EvaluateSplashPreview`
      and `StartSplashPreview` run the launcher with `-p` only when its original file name is `launch.exe`. The architecture test now bans `System.Drawing` in the source of Core
      and Presentation (the assembly cannot be banned: TombLib brings System.Drawing.Common). Tests (Core 2278, 113 new in this step): the launcher icon on the real launcher and
      the default icons of the repository, the renamer, the splash settings on the template file, the splash picture and the preview, and the rename of the project folder between
      the look and the write for each.
- [x] 8.2d Presentation. `Presentation/Game/`: `GamePageViewModel` (sections, the scroll-spy target, the problem
      list with next and previous, the status bar count, the screen shape of the page), `ProjectSectionViewModel`
      (rename commands, location rows from `ProjectFolderService` plans), `LauncherIconSectionViewModel`,
      `SplashSectionViewModel` (debounced save, Undo), `ImageSlotViewModel` (one class for every slot, with its
      shape menu items and caption from `ShapePreview`), Command Center entries from the slots. The old preview
      settings in `IdeSettings` are retired; `StandardAspectRatioPreviewEnabled` becomes the remembered screen shape.
      Notices (U20): `NoticeViewModel`, `NoticeAction`, `NoticeProblem` and `NoticeSeverity`
      (`TombIDE.Presentation/Shell/Notices`); `EngineNoticeViewModel` and `ConversionNoticeViewModel` produce them.
      Size M.
      Done (2026-11-29), `TombIDE.Presentation/Game` and `Shell/Notices`. The page (`GamePageViewModel`, a mode page and an `IPageCommandSource`, id `game`, which replaces the Utilities placeholder
      and its `UtilitiesPageFactory`) has four sections that derive from `GameSectionViewModel` (title, guide, details, problems, the jump bar item): `ProjectSectionViewModel` (the name with
      Rename Project... through `ProjectSessionViewModel.RenameProjectRequest`, which the shell sets; the launcher with Rename Launcher... over the shared rename dialog
      `LauncherRenameDialogViewModel` with `.exe` after the box and Undo; the locations as `LocationRowViewModel`s with the muted "Project folder" prefix, Open, Copy Full Path and Change... or
      Fixed, where a change plans through `ProjectFolderService`, asks once with the summary, applies and starts the studio again through the new
      `ProjectSessionViewModel.RunWithStudioRestartAsync`), `LauncherIconSectionViewModel` (the cells of 256, 48, 32 and 16 px and the optional 24, the notice with Add the missing sizes, a chosen
      .ico that waits with its fix, Reset, Undo; Core got `ILauncherIconService.AddMissingSizesAsync` for the icon that the launcher has), `SplashSectionViewModel` (`SplashBarViewModel` for each
      bar, the colors as `SplashColor`, the time in seconds, saved through the dispatcher's `Schedule` 400 ms after the last change, "Saved splash.xml", Restore Defaults with Undo, Live Preview
      and its reason) and `ImageSlotsSectionViewModel` (one `ImageSlotViewModel` for each slot of the engine data). `ImageSlotViewModel` serves every slot and the splash picture: state and
      status line, the actions as `SlotActionViewModel` (the primary one, Use Blank, Reset, the script link, Show in Explorer), a chosen file checked first and written at once or kept as a
      pending notice with a fix for each problem (Fix Both and Use, Cancel, a single fix writes when nothing else is wrong), the problems of a picture that the project has (a missing file
      offers Reset to Default), the preview from `ShapePreview` on the shape of the page with its caption, and the menu of the chip (`ShapeMenuViewModel`: the four shapes with what the game uses,
      the note of the rule, Add, Replace and Remove the version, Undo). `ScreenShapeSelection` is the one shape of the page, kept in `IdeSettings.GamePreviewShape`. Busy handling is
      `GameBusyState`: while a write runs the commands that change the project wait and `CanLeave` is false. The problems of the sections are `GameProblem`s in the order of the page: the jump bar
      item shows the count of its section, F8 and Shift+F8 (`game.nextProblem`, `game.previousProblem`, only while the page is shown) step through them as `GameScrollRequest`s that the view takes,
      and `IShellStatus.ReportPageProblems` gives the status bar the total ("3 problems", a button that goes to the next one); the session makes the page when it has started
      (`ISessionPageFactory.IsPreparedAtStart`), so the count is there without a visit. Command Center: the commands of `GameCommandIds` (Rename Launcher..., Change Launcher Icon...,
      Reset Launcher Icon to Default, Change Splash Picture..., Edit Splash Screen Bars, Live Preview of the Splash Screen, Change Script, Levels and Plugins Folder..., Open Engine, Script and
      Levels Folder, one Change <slot>... for each slot that any engine has) run from any page and bring the page and the section into view first (`RevealingCommand`). Notices (U20):
      `NoticeViewModel` (severity with the one icon mapping, title, message, actions, link, problems each with its fixes, footer, dismiss), `NoticeAction`, `NoticeProblem`, `NoticeSeverity`;
      `EngineNoticeViewModel` and `ConversionNoticeViewModel` derive from it and the Import Project notice is one. Undo of image, icon and launcher changes goes through the status bar and
      `Undo.UndoAsync` over the session's script requests. Tests (Core.Tests `GamePage`, 74 view model tests with a harness over the real services and a fixture of every engine; the notices, the
      keys of every text that the page builds from a data value, the Core icon fix). Core 2,278 -> 2,352.
- [x] 8.2e WPF. `Wpf/Game/`: the page and section views, the jump bar (a scroll-spy behavior), the slot view with
      the screen shape chip and its menu (U16, U17), the icon strip, the splash preview (gradient bars over the
      picture). DarkUI.WPF: the `InfoBar` control (U20; the icon, the first text line and the actions share one
      24 px band, so the icon is centered on the first line); `SessionNoticeView`, `EngineNoticeView` and the Import
      Project notice move onto it and are deleted. The color popup is built from the existing `DropDownButton`,
      `ColorPicker` and `ColorPickerButton`, and the alphas and the time use `NumericUpDown`. Slot actions are
      toolbar button lists under the text, and one problem row template is shared with the Level Manager's
      Problems tab. TombLib.Icons: the Game glyph. Localization keys for every string. Size M.
      Done (2026-11-29), in `TombIDE.Wpf/Views`, `Controls` and `Imaging` (the folder is `Views`, as for the other pages). `GamePageView` (the heading and the jump bar in the pinned header,
      the 872 px column under it; the scroll spy is `ScrollSpy.FindCurrent`, tested; a jump or a Command Center entry scrolls at once (no animation: the DarkUI test scan allows none) and puts the focus on the title
      of the section; the page reads the files again when the view is shown again), `GameSectionHeader` (title, guide, expander), `GameProjectSectionView`, `GameIconSectionView` (the images at
      real size on a dark and a light surface, which stack when the column is narrow; an .ico dropped on the section), `GameSplashSectionView` (the 514 px preview column and the controls
      beside it in a wrap panel, a picture dropped on the preview, the empty state, the bars disabled with their reason), `GameImagesSectionView` and `GameSlotView` (the settings row of
      the setup pages; the actions as toolbar buttons with an ellipsis; `PicturePreview` draws the picture by the layout of the engine, or a logo at real size on a checkerboard; the chip is a
      `DropDownButton` with the menu; the caption strip; a picture dropped on the preview). Pixels become a frozen `BitmapSource` only in `RasterImageConverter`. `SplashPreview` draws the
      bars as gradients at their own opacity (18 px and 48 px at 512 px, the mock's heights), `ColorField` is the color popup (a `DropDownButton` over recent and standard swatches made of
      `ColorPickerButton`s and the `ColorPicker`; Esc puts back the color it opened with). DarkUI.WPF: `InfoBar` and its band panel (the glyph of the application or one of the severity, the
      title, the message, actions that move under the text below 320 px of text, content, a footer over a hairline, a close button, a group for UI Automation) in `Styles/InfoBar.xaml`.
      One template in `ShellTemplates.xaml` maps every `NoticeViewModel` to it (actions, link, problem rows, footer buttons); `SessionNoticeView`, `EngineNoticeView` and the frame of Import
      Project are deleted. `ProblemRow` (14 px icon, semibold subject, text, the fixes as toolbar buttons under it, hairline, 8 px padding) is the row of the notices and of the Problems tab
      of the Level Manager. The status bar has the "N problems" button. TombLib.Icons has `Misc/ide-game` (SVG and the four buckets, drawn with GDI+ because the node rasterizer is not
      installed); the mode loader takes any key with a category. Every string is in `TombIDE.json` (`Shell.Game`, the slot labels in `Game`). Tests: `TombIDE.Wpf.Tests` `GamePageViewTests` (14:
      the sections, the jump bar, a jump and the scroll spy, the slots, the chip and caption, the icon surfaces, the splash section and its preview pixels, the project rows, the legacy
      structure, the status bar item, the pending picture's rows and footer, the bitmap converter, the scroll spy rule) and `Controls/InfoBarTests` (9: the frame, the band centering, a long
      text, the move of the actions, the glyphs, content and footer, close, automation), and the notice tests of the old views moved onto the `InfoBar`. The DarkUI.WPF test project is on the
      branch of the DarkUI modernization and not on this one, so the InfoBar tests are in `TombIDE.Wpf.Tests` (section 6). Wpf 123 -> 147.
- [x] 8.2f Verification. The real exe on temporary copies of a TRNG, a TR1X, a TR2X, a TR3X and a Tomb Engine
      project and a TRNG project of the legacy structure: every slot changed, fixed, blanked and reset, a TRX
      version added and removed, the icon written and checked in Explorer, splash.xml edited and Live Preview run,
      renames, folder changes. The screen shapes once in each game (a 4:3 and a 21:9 window): TRX side bars, crop
      and a 4x3 version; Tomb Engine crop; the TRNG stretch confirmed or the slot's fit corrected. A pseudo-localized
      run (labels 50 % longer) of the Game page and the migrated notices: no clipped, overlapping or wrapped button.
      Screenshots in `tomb-gate4-work\smoke-run\tombide-8.2`. Size S.
      Done in part (2026-11-29), in the real exe on copies of projects that the New Project flow made (TRNG, TR1X, TR2X, TR3X, Tomb Engine, and the TRNG one flattened to the legacy
      structure); the pictures and icons were generated (no game material); the scripts, a notes file for each run and the screenshots are in `tomb-gate4-work\smoke-run\tombide-8.2`.
      Checked and fine: TRNG loading screen and logo (change, a PNG, JPG and 32-bit bitmap converted, Use Blank, Reset to Default, Undo through the status bar, refusals with their reason for a
      file that is no picture, a GIF and a text file, Fit and Round Alpha fixes of a logo that is too big or has soft edges); TR1X and TR2X legal screen (a PNG and a JPG in place of the WebP with
      the name changed in gameflow.json5 and taken back by Undo, the picture saved next to the original, a 4:3 version added with Save Both as PNG, the chip and its menu); the launcher icon
      (a partial .ico with its Add 48 and 16 px fix and Undo, an .ico without 256 px offered no fix, a full one, Reset; the icon resource read back, and Explorer at 256, 48, 32 and 16 px
      shows the new icon; the shell's own image cache read through a second process stayed old for 48 and 256 px, which is the cache and not TombIDE); Rename Launcher (".exe" after the
      box, the engine's name refused, the rename and its Undo); the splash picture written as splash.bmp with its bars drawn; the pages of the Tomb Engine, TR3X and the legacy project
      (the launcher sections say why they are empty); the jump bar's accent strip and the scroll spy in the dark and the light theme and in a narrow window; a pseudo-localized run (every
      string 50 % longer with accents) of the whole page, the pending-picture notice, the refused-file notice and the Level Manager's Problems tab: nothing clipped, overlapped or wrapped
      in the Game page (the sidebar clips "Plugins", see section 6). Found in the real exe and fixed, each in its own commit with a test: the script requests of the page ran on a pool
      thread and failed in the studio while the game flow was open in an editor, so a TRX or Tomb Engine picture that renames the picture was always refused; the screen shape menu was
      empty (a popup is outside the logical tree, so a binding by element name found nothing) and the chip could not be read on a white picture; Replace and Remove a Version stayed
      disabled after a write; the rename dialog never drew `.exe`; Rename Launcher had no dialog view and failed with "DataTemplate.DataType cannot be type Object"; the color popup
      opened on white and did not change the field (the same element-name binding); the jump bar's items were 24 px high and cut off the accent; problem rows drew their line under
      them (two lines above the footer, none under the title) and the text of the file-name problem named only ".webp"; InfoBar raised a UI Automation event while its template was being
      replaced, which ended in "Value does not fall within the expected range" and two notices drawn inside each other whenever a UI Automation client (a screen reader) ran, and it named
      itself after its content object, and a notice without a link had a blank button; an unexpected exception of a picture action reached the user as its own text. Not checked, so
      not claimed: the screen shapes in the games (no game was run: the TRX data of the games is not on this machine, and a Tomb Engine or TRNG window was not driven), so the TRX side bars,
      crop and 4:3 version, the Tomb Engine crop and the TRNG stretch are still the rows "To confirm" in section 6; the splash bars' heights against the launcher; splash.xml edits, the
      debounced save, Restore Defaults with Undo, Live Preview and the Esc of a color field (the popup was found broken and is fixed, but not exercised again in the exe after the
      fix); the TR3X, Tomb Engine and legacy slots changed (only their pages were opened); Remove a Version, Replace and Undo of a version after the menu fix (unit tests only); the drop of
      a picture on a preview and on the icon (no way to drop without the real pointer); F8 and Shift+F8, the status bar's problem button, the Command Center commands of the page, the
      folder changes and their confirmation; the engine, conversion and Import Project notices below 320 px and their close button (a window cannot be made narrower than about 1000 px);
      the startup time with the page made at the start. Tests after the fixes: Core 2353, Wpf 154, Characterization 333, ScriptingStudio 958 (1 skipped).
      Part B and the owner items (2026-11-29, 8.2g, commits b9bb02ff4..6c4ea0876), in the real exe on temporary copies with a `--config-dir` of their own, scripts `p2-*.ps1` and screenshots in
      `tomb-gate4-work\smoke-run\tombide-8.2`. Checked and fine: outline buttons, the one icon surface with Dark and Light, and the mosaic (full icon, no 256 px, a missing 32 px, 48 px only, no
      icon; dark and light); the Large icons tile measured with PrintWindow on an Explorer window of our own: 96 px for the launcher (an executable; an .ico file shows 90 px inside the 96 px
      cell; Extra large 244, Medium 45), not 128, so `LauncherIconSizes.LargeIconsView` is 96; Go to Gameflow.lua and the TRX and Tomb Engine links open the script with the caret on the
      reference (the TRNG slots have no link); Don't Show Again on the engine notice (per project and offered version, in `.tide\state\notices.json`, back after reopening only for a newer
      version); the splash settings (every field wrote the right element of splash.xml, the save came 438 ms after the change with "Saved splash.xml", Restore Defaults and its Undo, the
      color popup and Esc putting the old color back); Live Preview of the launcher (`PLAY.exe -p`), whose bars are 26 px above and 75 px below the picture whatever its size (the editor
      had drawn 18 and 48 px at 512 px: corrected in `fce99e3f7`); folder changes (a folder without the main script is refused with its reason and the project file stays; a valid one is
      confirmed once and written); Command Center (the Game commands from the Levels page bring the section into view; a disabled command does nothing); F8 and Shift+F8 only on the Game page
      with wrapping, and the status bar's problem button; the conversion notice and its Dismiss; slots changed, blanked, reset and undone on TR3X, Tomb Engine and the legacy TRNG project;
      Add, Replace and Remove a Version with Undo; the startup with the page made at the start (median of 7 alternating runs: first window 990 ms at 27159f0ba and 1007 ms now, the Levels page
      1933 and 1927 ms: no change). Found and fixed, each with a test: the splash bars' heights and place, notice glyph and actions off center, the chip text on the baseline and the 24 px toggle
      inside a 20 px drop-down, previews aliased by the graphics card, Undo in the status bar that looked like text. Not checked, so not claimed: drag and drop; the in-game screen shapes (still
      "To confirm"); the Show Backup in Explorer click; the close button of an InfoBar in the exe (no notice there is closable, the unit test covers it, and the 300 px layout is a test); the
      text of the confirmation of a folder change was not captured (the dialog was answered by its button); the files of a version were not listed by the script (a path bug), so the content of
      a replaced version is checked by unit tests only; the Problems tab of the Level Manager was not reached by the script. Tests: Core 2393, Wpf 179, Characterization 333, ScriptingStudio 960
      (1 skipped; `Ten_RegisteringALevel_...` failed once in a full run and passed alone and in the run before, a timing flake that is not in the code of this step).
      8.2h done (2026-11-30, Opus checkpoint review of 029a9bd49..ed42b08c6, commits ff7ff937a..f4763a19d, one per item or tight group, each built and tested). M1 a script change that throws
      or is cancelled takes the written files back (the page treats a cancelled change as quiet); M2 an undo that cannot put a file back is not done and says so (the file stays held, a script
      that is back is not asked again), with the error boundary of a change; M3 the Undo of the Game page belongs to its project (hidden while another is in front, gone when it closes, waits while
      the page writes, goes through the gate of the store and of the icon service) and S8 the problem counts of a closed project leave the status bar; M4 splash.xml is read with a status
      (read, missing, unreadable, invalid) and a file that is unreadable or invalid is never written over (notice, controls off); M5 the settings that wait 400 ms are written before Live
      Preview, Launch Game, leaving the page and closing the project; S1 no text of an exception reaches the user (`LauncherNameStatus.Failed`); S2 a refresh stops one section at most; S3 the
      file changer refuses a script that is not UTF-8; S4 previews follow the display (`ScaledImage` replaces the converter that read the main window once); S5 a picture change is refused while
      its script has unsaved changes (`HasUnsavedChangesAsync` in the studio and session requests, answered on the UI thread by `DocumentAccess`); S6 the mapper of the studio requests is given its
      dispatcher; S7 the undo of an icon change refuses to write an old launcher over a new one (hash); S9 the crash box (`UnexpectedErrorReporter`); A the shape menu under the chip, right
      aligned (`DropDownAlignment`), 340 px wide; B the mosaic items bottom aligned and the tile label "Scaled to 96 px"; C plurals and the mixed icon warning; the nits (InfoBar
      `CloseButtonName`, CS0108, redundant calls, bounded cache, SkiaSharp condition, localized undo description); the flaky `Ten_RegisteringALevel_...` now awaits the reload pass. In the real
      exe on temporary copies (scripts `p3-*.ps1`, screenshots `p3-*.png` in `tomb-gate4-work\smoke-run\tombide-8.2`): A the menu opens under the chip inside the window and its note wraps
      (`p3-menu-1-open.png`); B the sizes of a row stand on one bottom edge, full and no-256 icon, dark and light (`p3-icon-mosaic-*.png`); C one missing size and mixed sizes
      (`p3-icon-warning-one16.png`, `-mixed.png`, `-two.png`); M4 an invalid splash.xml shows the notice and stays byte for byte (`p3-splash-invalid.png`); M5 Live Preview 79 ms after the change,
      the file had 5000 when the launcher started (`p3-flush-after.png`); M3 the Undo is gone while the second project is in front (`p3-undo-1-a-in-front.png`, `-2-b-in-front.png`); S5 the
      refusal with the script dirty in the studio, no file touched (`p3-unsaved-3-refused.png`). Not checked in the exe: the DPI change redraw (unit tests only, no second display), S9
      (an unhandled exception cannot be raised from the UI), S7 and the Undo of a launcher that an update replaced (unit tests), closing the project with a change waiting (unit test).
      Tests at the end: Core 2435, Wpf 190, Characterization 333, ScriptingStudio 963 (1 skipped).
      8.2i done (2026-11-30, follow-up Opus review of ed42b08c6..bb3171265, one commit per item or tight group, each built and tested; nothing was run in the real exe, no change of this round
      is visible beyond its texts). F1 the store answers a splash write with Written, Unchanged or Refused, and a refused write (the file became unreadable or invalid while the page was
      shown) is a failed save: no "Restored" message and no Undo offer, Live Preview does not run, the file status is applied (notice, controls off); F2 the after-save message of a save is taken
      when the save is chained and travels with it, so a save that was in flight neither reports a later Restore Defaults early nor takes its Undo away; F3 a refresh of the section waits for
      the save in flight before it reads splash.xml; F4 (with open question a) the unsaved-script check moved to just before the script is changed and runs only when the change has a script
      step, so a picture of the type that the script names already is used while the script is dirty, a change that would rename it is refused with "Save or close X first" and its files are
      taken back (the rollback of M1), and the Undo asks the same before it does anything; F6 (with open question b) a slot that cannot read its file because another program holds it
      (`IOException`, `UnauthorizedAccessException`) keeps what it showed and logs a warning (a slot never read says that the file cannot be read, with no fix), and Unreadable with Reset to Default
      stays for unexpected errors; an undo that failed because a file is held or a script is not saved offers the Undo again in the status bar with the reason as its message, and a new try that
      succeeds clears the notice; F7 the Show in Explorer failures name the file and carry no exception text (`TombIDE.Shell.Game.ShowFailed`), `FixExistingAsync` has the slot boundary, a
      script that is not UTF-8 is logged and refused with its own reason (`ImageSlotProblem.ScriptEncoding`, thrown by the file changer), the chain of splash saves ignores a cancelled save before
      it (`SuppressThrowing`), and the test of the failed undo waits for the page to be idle. Differences from the review: the unsaved check of the Undo is in `ImageSlotUndo.UndoAsync` (the
      one place that knows the scripts of a change) and not in `ImageSlotStore.UndoAsync`; the refused splash write asks the file again (`CheckFileStatusAsync`) for its status and shows the
      notice of a failed write when the file is readable again by then; the Undo that is offered again after a failure carries the reason (the notice text) as its message and is not
      offered when the script does not name the picture any more or is not UTF-8, where another try cannot help; the file changer throws an `ImageSlotException` for a script that is not
      UTF-8 where it returned `false`, and the Undo shows the same reason. Found by the new tests: the notice of a failed Undo stayed after a new try that succeeded (fixed). The icon section
      and the launcher rename keep their undo as it was (the review named the slots only). Tests at the end: Core 2451, Wpf 190, Characterization 333, ScriptingStudio 963 (1 skipped).
      Known edge case, not fixed (F5, before this range, M1-adjacent, rare: it needs a write lock on the script or a document store that stays held for about a second). `ChangeScriptAsync`
      treats every failure of the studio as "the script was not changed" and rolls the picture files back, but two results contradict it: an open, clean Gameflow.lua whose automation save
      fails (write-locked) keeps the new name in the buffer, which is then dirty, and a closed script that was written but whose document release stays "in progress" for 20 tries answers
      "written, but the store still holds it" with `Succeeded: false`. The files are rolled back while the editor or the disk names the new picture, and the page says "The script was not
      changed". Suggested fix of the reviewer: in the failure path of `RunAsync`, send a best-effort reverse change (`NewValue` to `OldValue`) before `RestoreFiles` (when the script still
      names the old picture `Compute` returns `null`, so the reverse change is harmless), and optionally let `ChangeTextAsync` count the "written, still held" outcome as success.

| | |
|---|---|
| Exit | 8.1: the studio opens, edits and saves in two sessions at once. 8.2: every old Utilities function works from the Game page on a migrated project of every engine (and of the legacy structure) with no `TombIDE.Shared` reference, and the screen shape previews match the games. |
| Size | 8.1 M, 8.2 L (8.2a S, 8.2b M, 8.2c M, 8.2d M, 8.2e M, 8.2f S) |

8.1 checkpoint (Opus review, 2026-11-27): 6 findings over `6fdbb3ad9..ce1169bd2` (2 high, 2 medium, 1 low, 1 style), fixed in `e6573fe96..` the commit of this note,
with tests and section 6 rows. High: the studio binds F4 (and Shift+F4) to walk the results of a search and leaves it to the host only without results, but the
shell took F4 for Launch Game before the studio saw it (now the studio has every key first while the focus is in it, and Launch Game and the switcher take
what it lets through, `StudioKeyFallThrough`); the close question of a background project ("save the changes to Script.txt?") was asked over the studio of the
project in front (the project now comes to the front in the Script mode first). Medium: the NG Center gate was per process while the old and the new IDE share
`TIDE/NGC` (a named mutex per folder now, abandoned turns taken over); the test host let "Width and Height must be non-negative" through instead of finding its
cause, a stack panel in the rig of `TwoRunningStudiosTests` that made a workbench 62034 px tall and its AvalonDock auto-hide window with it (the rig has bounded
rows now, the filter is gone, and the WPF mount says that the container must be bounded). Low: the studio factory waited on the UI thread for the disposal of a
container that failed. Checked and fine: Core and Presentation stay UI-free, no active-project singleton, the studio has no engine table (`LegacyEngines` is the old
IDE's, until phase 9), the mount takes its window from the view, the old WinForms mount does what it did, the stop order (stop steps, content, scope, then the
lock) and the flush of the shared stores at exit, the language server of a project ends when the project closes (0.4 s after Close Project in the real exe, no
process left), and the focus in a popup of a studio counts as the studio. The Lua language server left the requests of the open document (`documentHighlight`,
`documentSymbol`, `documentColor`) unanswered for as long as it was open; the "waited 30 s" and "waited 19 s" log lines are the age of those requests when the bound
passed or the session was torn down, not a wait of the teardown, which took 0.2 to 0.4 s and blocked nothing. That is a question for the Lua client or server
(it is not 8.1's and was not chased here). Left for later: the studio does not follow a rename or a rebinding of its folders until it starts again (5.4 and 6.x restart
it); the studio's own Command Center box, its Back and Forward and its files palette duplicate the title bar's (a hosting option that hides them and the join
of the files mode and the document places into the shell's history, a later 8.x step); a key binding changed in one studio reaches the others when they next
start; a shell command that the user moves to a key the studio does not use is unavailable inside the studio; the studio's dialogs without an owner of their own
use the process-wide `DialogOwner` (the shell window), which option B of section 6a would make per window; the session end of Windows with nothing unsaved stops
no studio (4.8, unchanged).

### Phase 9. Swap and cleanup

- [ ] 9.1 `TombIDE.Wpf` becomes `TombIDE.exe`; installer and build output updated; the config folder override
      removed.
- [ ] 9.2 Delete `TombIDE` (WinForms), `TombIDE.ProjectMaster` and `TombIDE.Shared` with the V2 classes; update
      `TombIDE.REGSVR` and `Tests/TombLib.Tests`.
- [ ] 9.3 Retire the characterization tests against legacy code; keep their fixtures on Core.
- [ ] 9.4 Validation checklist: migration, localization coverage, keyboard paths, destructive actions, recovery; Spec
      ID checklist complete; Opus final review.

| | |
|---|---|
| Exit | The full solution builds with no reference to the deleted projects; all tests pass; the checklists are complete. |
| Size | M |

## 6. Flagged deviations

Record here every old feature that is removed or reshaped, with the reason and the owner's answer.

| Item | Change | Owner |
|---|---|---|
| New project engine list | TR2Main and tomb3 removed; existing projects supported | Approved |
| Engine version picker | Removed; always latest | Approved |
| Menu strip outside the studio | Removed; commands moved (design chrome table) | Approved |
| `.trproj` file name | Project name instead of the exe name, renamed with the project | Approved |
| TR3X detection | `TRX.exe` can now be identified as TR3X (bug fix) | Fix, to confirm |
| TR1 engine id | V1 `TR1` projects become `tr1x`; one engine in the catalog | Approved |
| Level `DataFileName` | Dropped on migration and not announced: no release uses it and the user cannot act on it | Approved (2026-11-26) |
| `launchFile` | Not part of format 3; V1 `LaunchFilePath` is ignored and the launcher is always derived from the files | Approved (2026-11-26) |
| `TR3X.exe` | Not an engine executable and not in the release lists: all presets ship `Engine/TRX.exe` and no evidence shows that the name existed | Approved (2026-11-26) |
| New project, custom script folder | The legacy install extracted the scripts into `<project>/Script` and pointed the project at the empty custom folder; the scripts now go to the folder the user chose (a plugins folder behaves the same) | Fix, to confirm |
| New project, failed or canceled install | The legacy install left a partial project; Core removes what the install created (a folder that was there and empty is left empty), and checks that the project opens before it keeps it. A folder that was there and empty is checked again just before the install writes (the package is acquired in between, which can take minutes); one that got files meanwhile is refused and left alone (phase 5 checkpoint) | Fix, to confirm |
| New project, music pack | Core accepts none (the project gets an empty `music` folder); the legacy find-music form required one. Whether the page requires it is a UI decision (phase 5) | To confirm |
| Import, game settings of the `.prj2` files | The legacy import changed none (the start-up scan changed the new levels when the project opened); the import now changes every non-backup `.prj2` below the levels folder, as the spec says (2.9.2). A file that already has the settings is not rewritten, a file that is rewritten keeps its time of the last change (so that "the file changed last" is not moved by the update), and a file that cannot be read is reported while the import goes on | Fix, to confirm |
| Import, backup folder name | `_BACKUP`, then `_BACKUP_2`, `_BACKUP_3`: the first free name (the legacy numbering took the highest number it could parse) | To confirm |
| Levels folder change | The levels that the project lists inside the old levels folder leave the list; levels outside of it, and levels that are inside the new folder too, stay (the legacy change cleared the whole list, external levels included) | To confirm |
| Levels folder above the project | New project, import and a change of the levels folder refuse a levels folder that holds the project folder (a parent folder or the root of a drive): every `.prj2` below the levels folder is a level of the project, so the import would have changed the game settings of the levels of other projects. The project folder itself stays allowed. The legacy pages did not check it (phase 3 checkpoint) | Fix, to confirm |
| Start-up scan | A new folder that has a level file (`.trlvl`) keeps the name in it (the legacy scan overwrote it with the folder name); a level that is listed and whose folder or files are gone stays listed and is marked (3.4b), where the legacy list dropped it from the project file on every load | To confirm |
| Project folder name | A renamed project folder is named after the sanitized name, as the project file is (the legacy rename removed the illegal characters and kept the rest) | Follows from the file name decision |
| New and imported level, same name | A level whose name (without regard to case) is the name of a level that the project lists is refused; the legacy code only refused a folder that had files | To confirm |
| Import level, audio folder | The audio folder of an engine comes from its record for both pages (`music` for the TRX engines); the legacy import page always opened `audio` (research item 47) | Fix, to confirm |
| Invalid level in the list | A listed level whose folder, main `.prj2` file or level files are gone stays in the list and is checked (`LevelChecks`: folder missing, no level file, main file missing); the legacy list dropped it from the project file on every load, and a folder with only backups made its validity check throw | Fix, to confirm |
| Level name, characters removed at the end | A name whose last characters are removed (`Temple !`) is trimmed again, so it does not end in a space that Windows drops from the folder name (the legacy rule kept `Temple ` with its folder `Temple`, and a later rename of the folder found a false "folder exists") | Fix, to confirm |
| Level rename, level file | The `.trlvl` is rewritten with the rename (the legacy rename left it to the next save of the project, with the same end state); the folder option is off when the folder cannot be renamed (the legacy page had it switched on) | Follows from the legacy end state |
| Engine update, backup and recovery | New: the files that an update replaces or deletes are copied to `_UPDATE_BACKUP/<time> from <version>` first (design V19 and Spec 2.8; the legacy update said "This action cannot be reverted"), and an update that fails while replacing puts every file back. The backup folder is kept after a successful update ("Show Backup in Explorer"); it never ships (3.8) | Follows from the design |
| Engine update, preflight | New: the update refuses to start while a program of the project runs, a file it replaces is open or read-only, or the project has no `Engine` folder, and lists all of them together (Spec 2.8); the legacy update only checked the folder | Follows from the design |
| Engine update, Settings.lua | The legacy Tomb Engine update took the first package entry called `Settings.lua` wherever it was (the engine scripts have one in `Scripts/Engine/PhotoMode`), so the update that crosses 1.6 could miss `Scripts/Settings.lua`; the rules name the path now | Fix, to confirm |
| Engine update, API stubs | The legacy update did the API step in its own try block and showed a message when it failed; it is a warning in the result now. `.luarc.json`: the legacy update wrote it again whatever it held; the update now writes it only when it is missing or is a file that the IDE wrote (the current or an earlier shipped form, compared as JSON), and keeps an edited one with a warning (phase 3 checkpoint; plan 3.2a says that it is never overwritten) | Fix, to confirm |
| Plugin display name | A plugin without a display name shows its DLL file name with the extension as its name (design R10: "A plugin without a display name shows its DLL file name as the name"); the legacy list showed the file name without the extension. The name file `NAME#` line, an empty one counting as none, is unchanged | Follows from the design |
| Plugin list order | The list is alphabetical by name (Spec 2.6); the legacy list was in the order of the folders | Follows from the spec |
| Plugin install from a folder | Copies the folder with everything in it, subfolders too (the legacy install from a folder copied only the files of its top level; the install from a zip file kept the subfolders) | Fix, to confirm |
| Plugin install and the engine | A plugin whose library cannot be copied into the engine folder (the game is running) is installed and listed with a warning, and shows Install in its row (design R3); the legacy install showed an error box. The plugin folder and the old `plugins.parc` are extracted confined to the plugins folder (plan step 0.2) | Follows from the design |
| Plugin logo | Only a file that has the header of an image is offered as the logo; the legacy code took the first image file that decoded | Same end state |
| Plugin script files | The folder of the plugin mnemonics is the IDE's (`TIDE/NGC`) and is shared by all projects: a deploy removes the `plugin_*.script` files of plugins that are not in this project, as the legacy deploy did. With several projects open at once the last deploy wins in that folder, so the Scripting Studio no longer relies on it (8.1): before every NG Center build it stages the plugin scripts of the project that is built and removes the ones another project left (a project without plugins sees none), and one NG Center build runs at a time in the folder, across processes (8.1 checkpoint: the old and the new IDE share it); for one open project nothing changes | Decided in 8.1 (to confirm) |
| Recycle bin (level and plugin removal) | An item that the shell cannot recycle (a network share, a `subst` drive, a drive without a recycle bin, an item too large for it) is refused with an error and left in place, and the shell shows no window. The legacy removal used the shell with all its dialogs (it asked before deleting for good); the first Core version passed `OnlyErrorDialogs`, which deletes such an item for good without asking (checked on a `subst` drive), and is replaced (phase 3 checkpoint) | Fix, to confirm |
| Publish, an archive that is there | The legacy publish deleted the archive at the path first, and a cancel deleted whatever was at the path (the old archive too); the new archive is written beside it and replaces it only when it is done, so a cancel or a failure leaves the old archive and no partial file | Fix, to confirm |
| Publish, nothing to ship | A project with no file of the engine (the launcher alone is not a game) is refused; the legacy publish wrote an archive of the launcher and the README | Fix, to confirm |
| Batch build in Tomb Editor | A first argument that ends in `.xml` is always batch mode: an empty or unreadable list is exit code 2 with an error line (the legacy code started the full editor window); a list entry that is not a `.prj2` file is reported as skipped and is not a failure; a level project without a wad fails with `NO_WAD` instead of opening a dialog | Fix, to confirm |
| Old TombIDE, Re-build | The old TombIDE launches the batch build with a shell start and never read its output; it used to see the "Open level" and "Build level" windows of the editor, and now sees nothing until the build is done. The new IDE shows the output pane instead (phase 6.5). `BuildLevel` and `OpenLevel` lose their batch-only `silent` parameters | Follows from the approved change |
| Project list, missing projects | An entry whose project file is gone stays on the list and is shown as missing; the legacy start page dropped it and rewrote `TombIDEProjects.xml` with the valid projects only (spec START-PERSISTENCE: "avoid silently deleting recent projects just because a drive or network path is temporarily unavailable") | Follows from the spec |
| Project list that cannot be read | Only a list that is not valid XML is kept as `.corrupt` and starts empty; a list that is in use or denied is shown empty for the moment and no change is written over it, and an entry that is not a path is skipped. The first 4.5 version treated every read error as damage, so the next open wrote a one-entry list over a list that was only locked (phase 4 checkpoint). The list is read without a write share, so a list that the old IDE is writing in place is "in use", not a damaged list; a times file that is in use refuses a change instead of losing the times of the other projects (phase 5 checkpoint) | Fix, to confirm |
| Project list, last opened time | `TombIDEProjects.opened.json` beside the list holds the time of the last opening for the start page groups (Today, Yesterday); the XML list itself is unchanged and an old release ignores the new file | New |
| Two processes, one project | New: a project that another process has open is refused with who holds it (the `.tide/project.lock` file, held open for as long as the project is open); the legacy IDE had no lock and two IDEs could write one project. Not read-only: a read-only session would need every service and the studio to respect it. A project folder that cannot hold the file (read-only) opens without the lock. The old IDE does not take the lock, so it is not kept away by it | Follows from the phase 3 checkpoint |
| Changes of the project file | The services that wrote the `.trproj` from their own copy of the project now change it through one gate that reads the file when its turn comes; two operations from an old project no longer take each other's level back. A name that is taken while a creation or rename runs is refused inside the turn (`NameInUse`) | Fix, from the phase 3 checkpoint |
| Single instance | New: a second start of the IDE on the same configuration folder hands its command line (a project file) to the running window and exits; the legacy IDE had no single instance, and opening a `.trproj` file started another process | New |
| Remembered project at start | Not part of 4.1: the legacy "Remember" check box on the start page (`RememberedProject`) opened the project at the next start; whether the new shell restores the projects of the last run is open question 5 of section 7 | To decide |
| Back to start, restart after a path change | The legacy IDE ended its process and started it again for "Back to start" (back to the project list) and after a change of the script or levels folder. With several projects open at once, Back to start is the start pages in front with every project in the background (`ShowStartPage`), and a path change needs no restart (3.3 rebinds in the session). The relaunch itself is kept (`RestartAsync`) for what needs a new process | Follows from multi-project |
| Window title bar | The title bar of the main window is 40 px and holds the shell (logo button, Command Center, project actions, Help); the window title is no longer drawn there (it stays for the taskbar). The window needs 1000 px of width (it was 800), so that the bar keeps its parts; DarkUI.WPF has the generic title bar content slot (`WindowOptions.TitleBarContent`) | Follows from the design (R1, R2) |
| Launch Game | A game that runs already is not started a second time (the status bar says so; the legacy button started a second one); a launcher that cannot be started is an error box (the legacy code swallowed the exception). The compiled script message and the switch to the Scripting Studio are the legacy ones, and the data of each engine says which file it needs | Follows from the design (V25) |
| Sidebar logo menu | Back to Start Window, Create Archive, Reapply Engine Update and Exit leave the sidebar logo: the logo button list has Start Page and Exit, Publish and Reapply Engine Update are Level Manager commands (phase 6), as the design chrome table says | Follows from the design (C2) |
| Help button | Check for TombIDE Updates opens the releases page in the browser (TombIDE has no updater of its own); About TombIDE is a message box with the version, until the About dialog of the suite is shared | To confirm |
| Recent projects in the list | A recent project is shown with its name and engine badge, read from its project file when the list opens (a file that cannot be read shows the name of the file); the legacy start page read the whole project. Reading writes nothing, so an XML project is migrated only when it is opened | New |
| Command Center | The Command Center is the box of the title bar for every page and not a button of the Scripting Studio toolbar; its first mode lists the pages of the project in front (the studio's files join it later), and in the Script mode Ctrl+P is the studio's file palette while the focus is in the studio (8.1: the shell's key yields to the studio's own). `#` searches projects (the Tomb Editor workbench table gives `#` to the workspace symbols of the studio, which has its own palette) | Follows from the design (R1, R7) |
| Back and Forward | The history is per project and in memory (design V07b): pages and modes now, the places in documents when the studio reports them (not joined in 8.1); an entry whose file is deleted or whose page is gone is skipped and forgotten | Follows from the design |
| Sidebar plugin tile | An engine without plugins has no Plugin Manager tile; the legacy sidebar showed it disabled with a tooltip ([SHELL-MODES]: hidden if not supported) | Follows from the spec |
| Sidebar settings | The sidebar shortcuts and the verified Visual Studio Code are kept in `IdeSettings.json` of the configuration folder (the legacy IDE kept them in its XML configuration); they are not copied from the old configuration, so a user starts with the tools of the suite and the code editor is found again | To confirm |
| Sidebar settings that cannot be read | Only an `IdeSettings.json` that is not valid JSON is set aside as `.corrupt`; a file that is in use or denied gives the defaults for the moment and a change is refused (logged) instead of writing the defaults over the user's shortcuts and code editor. The first 4.3 version set any unreadable file aside and ignored a failed write (phase 4 checkpoint). A damaged file that cannot be set aside refuses a change with an `IOException` (since F6 its `JsonException` escaped the sidebar) and is never written over (phase 5 checkpoint) | Fix, to confirm |
| Visual Studio Code | The flow of the legacy `VSCodeUtils` is kept (find it, offer the download, select `Code.exe`, offer the Lua extension, "Don't Ask Again"); the answers are buttons of one question each (the legacy box had them too) and a path that does not start Visual Studio Code is an error box, as before | Same behavior |
| Mode pages | Each mode shows its heading over an empty state until its slice is built; the Script mode has no heading (the studio fills the area, design V07), so its placeholder is the empty state alone, and it is what a session without a studio shows; a session with a studio shows the studio (8.1); the Command Center lists the pages meanwhile | Until the later phases |
| Conversion notice | The shell of step 4.4 told the user about a converted project file in a message box; it is now a notice (design V08, Q11, see the next row) and a message in the status bar, and asks nothing because the original is kept | Follows from the design |
| Conversion notice, persistent | A project file that the open converted (or a backup that it made) is announced by an inline notice under the heading of the pages of that session, with "Show Backup in Explorer" and Dismiss, until it is dismissed; nothing blocks the start and nothing has to be acknowledged. The first 4.7 version put the notice under the steps of the loading surface, which is replaced by the page within a second or two, so it could be missed. Reason: the change is safe already (the original is kept), so a blocking step would add friction on every converted project, while a persistent notice cannot be missed. It is the state of the session and never comes back for the same conversion (the next open finds a converted file). DarkUI has no info bar, so the view is the design's notice pattern (V08, V09) made of a DarkUI Border, buttons and the info icon (`SessionNoticeView`); each mode page shows it under its heading | Owner review (2026-11-27) |
| Launcher update | The check of the launcher runs as a step of opening the project, and reports to the status bar; the legacy `FormStart` did it silently and swallowed every failure (a launcher that cannot be replaced is now reported) | Follows from the spec ([START-LAUNCHER-UPDATE]) |
| Launcher update, replacement | The new launcher is made beside the old one (bundled file and icons) and takes its place in one rename; a failed copy, a failed icon or a launcher in use leaves the old one whole. The legacy update and the first 4.7 version copied over `PLAY.exe` and then wrote the icons into it, so a failure in between left a broken or icon-less launcher (phase 4 checkpoint) | Fix, to confirm |
| Project file changed on disk | The legacy IDE had no check of the project file against the open project; the new shell asks Reload or Keep Mine when the window comes to the front | New in the spec ([SHELL-RELOAD]) |
| Project file changed, closing the question | The question is a message box with Reload, Keep Mine and Not Now; closing it (Esc, the close button) is Not Now and writes nothing, and the same edit is not asked about again. The 4.7 dialog treated a closed question as Keep Mine and wrote the open project over the edit (phase 4 checkpoint) | Fix, to confirm |
| Keyboard shortcuts | The shell's shortcuts are one registry with a file of overrides (`ShellKeyBindings.json`) and a dialog to change them; the old IDE had fixed keys and no way to change them. Every command has a category (Project, Navigation, Game, Help; data of `ShellCommandCatalog`), which the Command Center rows show after the title, as the studio's palette does, and the dialog groups by it (a heading per category, commands by title, a filter over all groups) | New in the spec ([SHELL-SHORTCUT-INFRA]); categories and filter from owner review (2026-11-27) |
| Shortcut keys | Alt+F4 (the window's own close) and the mouse back and forward buttons are not mapped; "Keyboard Shortcuts..." has no default key | The first is the system's, the others can be bound in the dialog |
| Studio in the new IDE | The Script mode shows the Scripting Studio of the project in front, and the studio of every open project runs from the moment its project opened (it restores its tabs and answers the requests of the pages whether or not its mode is on screen); the old IDE ran one studio and mounted it at start as well. Unsaved text in any studio counts in the Close Projects review and in the question of each project's close | Follows from the plan (8.1) |
| Studio keys and shell keys | While the keyboard focus is inside a studio (a popup of the studio included) the studio has every key first: the keys that it binds itself (Ctrl+P, Ctrl+Shift+P, F3, Ctrl+O, Alt+Left, Alt+Right, and F4 and Shift+F4 while a search has results) are the studio's, and the shell's command for the same key is unavailable. A key that the studio lets through reaches Launch Game (F4) and the project switcher (Ctrl+Alt+P) afterwards, so F4 launches the game unless the studio walks the results of a search with it, as in the old IDE (the first 8.1 version took F4 for the game before the studio saw it). A shell command that the user moves to a key the studio does not use is still unavailable inside the studio. The Command Center box of the title bar is unchanged, and the studio still has its own box and its own Back and Forward in its toolbar row until a later step joins them to the shell's | New (8.1, routing fixed at the 8.1 checkpoint); the duplicate boxes are left for a later step |
| Studio services | One service container for each open project; the settings store and the named layouts of the user are shared by all of them, the key bindings are not (a shortcut changed in one studio is read by the others when they next start). Language servers, file watchers and documents are per project and end with it | New (8.1) |
| Studio files | The new IDE keeps what the studio remembers (settings, key bindings, named layouts, drafts of unsaved text, agent bridge settings) in its configuration folder, not in the `Configs` folder of the program and `%LOCALAPPDATA%\TombIDE`; they are not copied from the old IDE, so a user starts with the defaults (phase 9 decides what happens when the override of the configuration folder is removed) | To confirm |
| Studio and a renamed or rebound project | The studio builds its workspace from the folders of the project when it starts; a rename of the project folder (it needs the files of the studio let go of) or a change of the script, levels or plugins folder is seen by the studio after it starts again. Rename Project (5.4) does it for the folder rename: the studio is asked about its unsaved documents, stopped, and made again over the renamed project in the same container (also when the rename failed, so that the project is not left without a studio); a rename of the name alone keeps it running. The pages of 6.x that change a script, levels or plugins folder restart the studio the same way. A rename whose folder already has the target name (a trailing dot) leaves the studio running; a studio that cannot be made or started again is logged and the session goes on without one until the project opens again, and the rename is reported as done (phase 5 checkpoint) | Done for the rename in 5.4; 6.x for the folders |
| Rename Project dialog | One shared rename dialog (design R9, V06): the name, a help line that becomes the error, and "Files and folders" with the project file (always renamed with the project) and the option to rename the project folder as well, each with its live preview. OK is disabled for an empty name, `Engine`, a project file that is there, a folder that exists (folder option on) and when nothing would change. The legacy FormRenameProject had the name and the folder check box; the folder option is on only when the folder is named after the sanitized project name now, so that a folder with another name is not renamed by surprise | Follows from the design; the default of the folder option to confirm |
| Rename of a project that is not open | A project that is on the list of the start page and not open can be renamed: it is opened without a window (lock, migration of an XML file), renamed and closed, and the list of projects follows the new file with its time of the last opening; a project that another process has open is refused with who holds it. Opening the project while that rename runs says that it is being renamed (it threw before, phase 5 checkpoint); a rename that changes only the case is followed by the list | New |
| Import project, an existing project file | A folder that already has a `.trproj` file is not imported a second time: the page shows its read-only detection, the conversion notice for a file of TombIDE 1.x, and its primary button opens the project (which converts the old file, keeps `<name>.trproj.v1.bak` and shows the dismissible notice of the session). The legacy page did not look for a project file and would have written a second one. Core refuses a folder that has a project file of any name (it refused only the new name), and a project file that cannot be read now counts as one, so the folder is opened (which says why) and never gets a second project file (phase 5 checkpoint) | New |
| Import project, the file dialog first | The program of the game is asked for before the page opens (the design's previous step), also from the Command Center and the switcher; the legacy form showed the same page after its dialog. A game `.exe` dropped on the start page starts the import | Follows from the design (V05) |
| New project, packages | The engine list shows the engines of the catalog that new projects are offered, in the order of the catalog, each with the state of its package. A package that ships in the presets folder is "Bundled": today the folder has the packages of all eight engines, so a normal install shows every engine as Bundled and the offline state appears only when the installer ships fewer packages (the plan says only Tomb Engine and TRLE are always bundled). "Install from File..." keeps a copy of the package in `EnginePackages` of the configuration folder and offers it from then on (the newest version wins, an installed package wins over a bundled one of the same version). The remote source is not built: an engine with no package here shows "Unavailable offline" and Retry asks the source again | Follows from the plan (section 2) and the design (V03); remote source deferred |
| New project, About text | The "About this engine" text of the page is the Markdown of the package manifest (`engine.json`, also for a bundled package that has one); the packages that ship today have no manifest, so the text and the tagline of each engine ship in `TombIDE.json`, and a package that has its own text wins | Follows from the design (R6) |
| New project, default location | The project folder is made below `Documents\TombIDE Projects` until the user picks another folder, named after the sanitized project name; the legacy form had its own default (the last folder used). The folder of the last project is not remembered yet | To confirm |
| New project, music pack | For an engine that asks for a music pack the page requires a zip file or the choice "Install project without any music" (the legacy find-music form required the same); the zip is checked (a zip file with its number of files) before Create is enabled | Follows from the legacy form and the design (V04) |
| New project, FLEP and plugins | FLEP is a check box of step 2 for the engine that has it (on by default; the add-on ships with the IDE), and the plugins location of step 2 is choosable (design V04, Spec 2.9.1); the legacy page had FLEP on step 1 and always used the `Plugins` folder of the project | Section 7 picks, to confirm |
| Start page, order of the list | The recent projects are ordered by the time of the last opening and grouped (Today, Yesterday, This week, Older); "Move up" and "Move down" are gone (design V01). The order that the user gave the list stays in `TombIDEProjects.xml` (`MoveAsync` is kept for an old release and for a later drag order), but the page does not show it, and a project that was never opened since the times file exists is listed in the list order inside Older | Follows from the design (V01) |
| Start page, Remove from List | No "Are you sure?" box: the entry goes at once and the status bar offers Undo (`RestoreAsync`: the same place, the same time of the last opening); the legacy start page asked first and renamed the item "Delete". The files of the project are never touched. A list that cannot be changed now (the other TombIDE holds it longer than 5 s) leaves the entry and says so in the status bar, for Undo too | Design proposal V01 (open question 9 of the design), to confirm |
| Start page, the open session checkbox | "Reopen the last session's projects at startup" is not built (the action row has the primary button only): whether the shell restores the projects of the last run is open question 5 (section 7) | To decide |
| Start page, chips | "Not available" (the project file is gone) and "Legacy project structure" are shown. The chip "Engine x is newer than this TombIDE" needs the version of the package of the engine for every row (the bundled packages do not name it) and is left to the engine status of step 6.6 | Open until 6.6 |
| Start page, a missing project | A project whose file is gone shows the name of the file (the name inside the project file cannot be read any more); its Open command is Browse, and Rename is not offered | New |
| Status bar, an action | The status bar message can carry one action ("Removed X from the list. Undo") until the next message; nothing in the status bar was clickable but the engine item before | New |
| Two processes, the app-wide files | The list of recent projects (`TombIDEProjects.xml` and its opened-time sidecar), `IdeSettings.json` and `ShellKeyBindings.json` are safe when two TombIDE processes write them at the same moment (owner-approved extra of phase 5, the prerequisite of 6a option A): every write takes a short lock on a file beside the one it guards (`CrossProcessFileLock`: `name.lock`, kept open without sharing and deleted when closed, so a killed process gives the turn back; a mutex was not used because it belongs to a thread and these writes wait on files), reads the file as it is then, applies its change to that content and writes atomically. The shortcuts merge per command: `SharedKeyBindingOverrideStore` applies only what the process changed since it last read the file, so a rebind of the other process is not taken back (the toolkit store would refuse the save, and its own merge has no lock). A writer waits up to 5 s for its turn; a file that stays locked is an `IOException`, which the stores already treat as a file that cannot be written now. `WorkbenchKeyBindingsFactory` and `AddWorkbenchKeyBindings` take an optional store for this. The studio's own stores are not changed. The single-instance check stays | Owner approved (2026-11-27) |
| Rename Project command | "Rename Project..." is a command of the Command Center and of the list of shortcuts for the project in front, with no default key (F2 belongs to the editors of the studio); F2 on a row of the start page renames that project | New |
| NG Center builds | A build waits for the NG Center build that runs in the same folder of the IDE, in this process or in another one (the old IDE, or a new IDE on another configuration folder; a named mutex of the Windows session, so a process that is killed during a build gives the turn back), and removes the plugin scripts that another project left there before it runs; the old IDE had one open project, so nothing changes for it beyond waiting for a build of the new one | New (8.1, across processes from the 8.1 checkpoint) |
| Closing a project with unsaved scripts | Before the studio of a project asks about its unsaved documents (when the project closes, at exit, at a restart), the project comes to the front in the Script mode, so the question ("save the changes to Script.txt?") is asked over the text that it is about; the exit asks the background projects first, as before, and a project with nothing unsaved is not moved. Cancel leaves the project in front with its text. The old IDE had one project, so its question was always over its own studio | Follows from multi-project (8.1 checkpoint) |
| Errors and announcements of the shell | They are shown in the message box of the Toolkit, in the window over the project in front, like the questions of the shell and the studio; the old box of TombLib.WPF was a separate window with another look. Nothing else changes: the same texts, the same single button | Consolidation (upstream pass A, F24) |
| Suggested name of a release archive | A project called like a device of Windows (`CON`, `NUL`, `COM1`) suggests `_CON.zip` and so on, and a trailing dot is dropped; the name was `CON.zip`, which Windows cannot create | Fix (pass A, F8) |
| Show Backup in Explorer | The backup of a converted project file is selected in its folder; the old call passed the argument quoted as a whole, so Explorer opened the Documents folder instead | Fix (pass A, F13) |
| Launcher update, a launcher without an icon | The old launcher gave the new one the generic executable icon that the shell shows; now a launcher whose icon resource cannot be read or is not there gets the bundled launcher as it is (the images of an icon that exists are kept in every size, with the alpha channel, instead of four sizes through a bitmap) | Consolidation (pass A, F5) |
| Scripting Studio, delete to the recycle bin | The studio's recycle bin is the shell recycle bin of the Toolkit (`ShellRecycleBin`), as the level and plugin removal use: an item that the shell would erase for good (a drive without a bin that can take it, an item too large for it, a drive that the check does not know) is refused with the reason and left in place, and the shell shows no window. The old call (`Microsoft.VisualBasic` with `OnlyErrorDialogs`) erased such an item without asking, and showed its own error window. `CanRecycle` is the Toolkit's (fixed drives only, as before) | Fix (pass B, item 6) |
| Level list, keys | Enter (open in Tomb Editor), F2 (rename), Delete, Alt+Up and Alt+Down (move) are commands of the shell's registry (`levels.*`, category Levels): they are listed in the Command Center and in Keyboard Shortcuts..., can be rebound, and their keys work only while the keyboard focus is in the list (a text box keeps Delete and F2). The legacy tree handled F2 and Delete itself and had no key to open or move a level | Follows from the design (V10, V17b) |
| Level order | Drag and drop (a Highlight insertion bar, the dragged row dimmed), Alt+Up and Alt+Down, and Move Up and Move Down in the context menu replace the arrow buttons; all of it is off while a search narrows the list, and the hint says "Clear the search to reorder". The order is the list order in the project file and nothing else (the script is not touched) | Follows from the design (V10, R2, R4) |
| Level list, toolbar and search | The list has a search box over the names ("1 of 4" in the box) and its toolbar inside the pane (Create, Import, Refresh); Re-build All Levels and Publish... are on the heading, Rename Level, Open Level Folder and Delete Level are icon buttons on the selected row, and every action is in the context menu. The legacy list had a toolbar of icon buttons above the tree | Follows from the design (V10, R3, R10) |
| Delete Level | The question has two buttons and Cancel is the default (Enter never deletes; the legacy box was Yes and No with Yes first). A level inside the levels folder goes into the recycle bin with its folder; an external level, or one whose folder is gone, only leaves the list (its files are never touched); the status bar says what was removed | Same behavior, the default button to confirm |
| Open in Tomb Editor, a level that cannot be used | An error box names what is wrong (the folder or the `.prj2` file is gone) and says to refresh the list or remove the level; the legacy code asked "Would you like to refresh the level list?" | To confirm |
| Scan of the levels folder | The start-up scan of the levels folder (new level folders join the list) runs when the Level Manager of a project is first shown, and Refresh List runs it again, with the result in the status bar (new levels found, `.prj2` files that lie directly in the levels folder); the legacy start was a blocking Loading form, and Refresh asked it again. The selected level stays selected | To confirm |
| Level rows | A row shows the file that the level opens (`~/file.prj2`; the full path and the "(Ext.) " prefix for an external level) and, at its end, where its last build is (6.5) and a warning mark for a level that cannot be used (see "Invalid level in the list") | Follows from the design (V10) |
| Main `.prj2` file of a level | The choice is written to the project file when it is made (the radio button or the grid; there is no Apply), as the legacy panel did. Switching to "a specific file" keeps the file that the level opens at that moment (the one changed last) selected; backups of the level editor are listed only with "Show all .prj2 files", or when the level opens one | Same behavior, the switch rule to confirm |
| Resources tab | A file that the level names and that is gone is listed and marked "File not found" (the legacy tab left it out); double click or Open runs a file with the program that the shell has for it and a wad in the Wad Tool; Open With... is the Windows "Open with" dialog (the legacy menu listed the programs pinned to the sidebar); the groups and their counts are always shown for a level that names resources, and a message says when it names none | Follows from the design (V11); Open With to confirm |
| New Level and Import Level pages | They are pages of the Level Manager ("Level Manager > New Level", "Import Level"), not forms (design R9); the fields, their order and their labels are the legacy ones. The New Level page starts with the first free "New Level" (the legacy form started empty) and the name is checked while it is typed; the summary line says what Create will do | Follows from the design (V13, V14, R9); the suggested name is new |
| Import Level, invalid sources | A file that cannot be imported (a backup of the level editor, a file that is not a `.prj2`, a file already inside the levels folder) is refused with a message right after the file dialog and the page never opens (the legacy code did the same checks in the list); the design explains it next to the item on the page | To confirm |
| Import Level, modes | The mode starts as "only the picked file" when its folder has one `.prj2` file besides backups and as "the selected files" (all of them checked) when it has several; the legacy form started on the first mode. The mode that keeps the folder in place has the check box "Set the Game settings of the .prj2 files in the folder to those of the project" (on) in place of the Yes and No question that the legacy form asked when Import was pressed | Follows from the design (V14); the starting mode to confirm |
| Rename Level, options | The dialog keeps the options of the legacy form (name, rename the folder, rename the script entries) and its texts per engine, which now come from `LevelDefaults.RenameEntries`; "PRJ2 / DATA name" is shown as kept (design R9). The folder option stays available when the new name is the name of the folder already (its preview says that the folder keeps its name); the legacy form switched it off then. An entry that the scripts lack disables the script option with the reason under it, as the legacy error labels did | Follows from the design (R9, V15) |
| Rename Level, name check | Another level that has the name (without regard to case) and a folder that exists (with the folder option on) are errors under the name box while the user types, and OK waits; the legacy form let the service refuse them when Apply was pressed (a message box). A studio that cannot rename the entries after the rename is an error box that says the level was renamed; the legacy form closed on the exception | Follows from the design (R9); the error box to confirm |
| Re-build, the output | Re-build Level and Re-build All Levels show the Output pane of the build (design V16): Tomb Editor builds without its own window (the approved batch change of 3.5) and TombIDE shows each event as a line, the state of the rows, the Problems and the status bar. The legacy IDE started the batch with a shell start and showed nothing of it. One build runs at a time per project; a level that is re-built while another builds is queued, where the legacy list started a second editor process for each request | Follows from the design (V16, M02) |
| Re-build, status bar | The status bar shows the build of the project in front: the message, a mini progress bar and the number of levels that failed; the legacy status strip had no build item. The mini bar and the failure count are new items (`IShellStatus.ReportProgress`) | Follows from the design (V16, V22) |
| Command Center, Re-build All Levels | "Re-build All Levels" is a command of the registry (`levels.rebuildAll`, category Levels, no default key) that runs while the Level Manager is the page in front; the legacy menu had it in the Tools menu | New (every primary action is keyboard reachable) |
| Engine item of the status bar | The item shows the state of the version after the engine and its version (design V09, R10: Latest, Update available, Outdated, Newer than this TombIDE) and opens Update Engine only for an engine that the IDE can update; the legacy header showed the version and its state ("Latest" in green) on the Level Manager banner and offered an Update button there. The notice sentences are the design's | Follows from the design (V09, R10) |
| Engine states that need data | "Outdated, no update service for this engine" (design V09, "TR1X 0.9.2, the latest is 1.0.1, update it manually") needs the latest version of an engine that the IDE has no update for, and the IDE has no such data: an engine without update rules (TRLE, TRNG, TR2Main, tomb3) shows its name and installed version and no state, and TRLE its name only | To confirm (needs a version per engine in the catalog) |
| Update Engine, the checks | The page lists the checks before updating (the Engine folder, the game not running, the engine files writable and not open) from the preflight of the update service (Spec 2.8); an update that cannot start waits for "Check Again" and the footer says "Fix what is marked, then check again." (the design said "TombIDE checks again when the game closes"; a poll would run on its own after the page was left). The free space check of the design is not made: the update service does not measure it | Follows from the design (V19); no poll, no free space check |
| Update Engine, release notes | The design's "Release notes" link is not shown: no engine record or package manifest holds an address for it | Open until the package manifest has one |
| Update Engine, packages | An update uses the bundled package or the one that the user installed from a file (the newer one); an engine with neither shows "TombIDE has no package of X to update from". The legacy update took the bundled package only | Follows from the plan (section 2) |
| Update Engine commands | "Update Engine..." and "Reapply Engine Update..." are commands of the registry and of the Command Center (the legacy logo menu had Reapply Engine Update; the sidebar logo menu lost both, see "Sidebar logo menu") | Follows from the design (C2) |
| Publish page | Publish... opens a page of the Level Manager ("Level Manager > Publish", design V18) in place of the legacy form (FormGameArchive); the archive path is a box on the page with Browse and is checked before Generate Archive, where the legacy form opened a Save dialog when Generate was pressed (design question Q8, spec 2.9.8). The README is the text editor of the Scripting Studio with the studio's font and colors (design R3), not a rich text box. The progress, the cancel and the result are in the footer, not in a wait form and message boxes | Follows from the design (V18, R3, Q8) |
| Publish, the compiled levels line | "The archive will contain" counts the compiled levels by the data file extension of the engine (`.ten`, `.tr4`), where the design names the folder `Engine\Data`; the folder differs for each engine and the extension is engine data already | Follows from the design (V18) |
| Delete Logs, the recycle bin | The files go into the recycle bin (the legacy command deleted them for good, and ignored a file that it could not delete); a file that cannot be moved is left and counted in the status bar, and the recycle bin refusal of section 6 (a drive without a bin) applies | Fix, to confirm |
| Delete Logs, the question | One question with two buttons, Cancel the default, names the number of items before anything moves; the legacy button deleted at once and showed a message box with the count afterwards. The result is in the status bar, not in a message box | Follows from the owner decision (2026-11-29); the question to confirm |
| Delete Logs, where and which files | The command is on the Level Manager heading and in the Command Center, not in the Utilities section (which keeps its button until the Game page of 8.2 replaces it). Which files count comes from the engine record: the crash files of the patched classic executable only for TRLE and TRNG (the legacy command looked for them in every engine), `*.log` and a `logs` folder for every engine as before; the `.tide` and `_UPDATE_BACKUP` folders are never touched (new) | To confirm |
| A page that works holds the project | While a page of a project runs its operation (Update Engine, Publish, New Level, Import Level) the project stays on that page: the sidebar, Back and Forward, the Command Center, the engine item and the notice do not leave it, Rename Project is unavailable, and closing the project or the IDE is refused with a message that names the page. The legacy forms were modal; the first 6.x pages could be left, the operation went on without its page, and a second engine update could start (phase 6 checkpoint) | Fix, to confirm |
| A build holds its levels | Rename Level and Delete Level are unavailable for a level that is building or queued, Publish is unavailable while a build runs, and Update Engine shows the build as a check that fails ("A level is being built"), because Tomb Editor writes into the engine folder while it builds. The legacy IDE started the build in a window of Tomb Editor and did not know when it ended (phase 6 checkpoint) | Fix, to confirm |
| Delete Logs, links | A junction or a symbolic link below the engine folder is not followed, and a `logs` folder that is a link is left: the files behind it are not the engine's. The legacy command (and the first 6.8 version) followed links with its recursive `*.log` search (phase 6 checkpoint) | Fix, to confirm |
| Script section | Its text and files come from the engine data (a Lua file for each level; a `[Level]` section of the main script; an entry of the gameflow file), and the horizon row only for an engine that has the option. The design's state "script generation is not available" (classic TR1) does not occur, because TR1 is TR1X in the new IDE and has a gameflow file. A studio that cannot register the level after it was made leaves the level and says so in an error box (the legacy form did the same) | Follows from the design (V13) |
| Plugin Manager page | The page of the design (V17, V17b, R10): the heading with the muted count and Download More Plugins as a hyperlink on its right, the list pane (a 33 px toolbar band with Install Plugin from .zip Archive..., Install Plugin from Folder... and Refresh Plugin List as an icon, the search box, the rows) and the details pane (a band "Selected plugin: X", the banner, a horizontal splitter, the compact header and the description). A row shows the display name with the DLL file name under it in muted text; a plugin with no display name shows the file name as its name and no second line, which would say the same twice. The legacy page had the tree list with four icon buttons, the "Download more plugins..." button under the list, and a label and field grid for the details | Follows from the design (V17, V17b, R10) |
| Plugin Manager, search and empty state | The list has a search box over the name and the file name ("1 of 4" in the box); with no plugin it shows "No plugins yet" with two tiles (Install Plugin from .zip Archive..., Install Plugin from Folder...) and the search box is disabled. The legacy list had no search and no empty state. The search box is one control (the DarkUI `SearchBox`, formerly `ListSearchBox`) that the list of levels uses too | Follows from the design (V17b, R6, L03, L04) |
| Plugin install, progress | The install runs in the row of the plugin that is installed (named after the zip file or the folder until the plugin is read): a slim bar, the step as the muted line ("Installing: copying the files (40 %)") and Cancel Install, a filled stop glyph (`Misc/action_stop_filled`, new in TombLib.Icons, design M04); the status bar has the message and the mini bar. Cancel stops the install until the files are copied into the project; then the button is off, because a half-written plugin folder is worse than a finished install (`PluginProgress.CanCancel`). The legacy install ran with no progress and no cancel | Follows from the design (V17, R3, M04) |
| Plugin Manager, holding the project | While an install, a removal, a deployment or a refresh runs the project stays on the Plugin Manager (`CanLeave`: the sidebar, Back and Forward, the Command Center, Rename Project and the close of the project wait), as the phase 6 checkpoint established for the pages that work. The design calls these operations modeless; they are, in that the page stays usable (search, selection, details, Open Plugin Folder), and only leaving the page and the commands that change the project are held until the operation ends | Fix, to confirm (design V17 says modeless) |
| Plugin install, the sources | A zip file or a folder from the two file dialogs, or dropped on the list (new, design V17; a drop that holds neither says so in the status bar; several dropped sources are installed one after the other). The installed plugin is selected, its entries are added to the scripts through the studio of the session (`session.ScriptRequests`: `Plugin=` in the script and the string in the language file, as the legacy install did) and the studio reads the plugin mnemonics again; a studio that cannot follow is an error box that says that the plugin was installed (the legacy page closed on the exception) | Follows from the design (V17) |
| Plugin removal | One question with two buttons whose default is Cancel (the legacy box was Yes and No). It names the plugin, says that the folder and the library in the engine folder go into the recycle bin, and that the entries of the plugin in the scripts are not removed (the service never removed them; the legacy text did not say so). The status bar says what was removed and the list selects the next plugin. A plugin whose files are gone is not asked about: the list is read again | Same behavior, the default button and the text to confirm |
| Plugin deployment | Opening the Plugin Manager and Refresh Plugin List do what the legacy list did on every refresh: make the plugins folder, take the plugins of an older install when the folder is empty, deploy the libraries to the engine folder and the script files to the folder of the plugin mnemonics, and tell the studio. A library that the game holds cannot be deployed: the refresh says so in the status bar, the plugin stays in the list and shows Install in place of Remove (design R3), and Install (the row, or the menu) deploys again once the game is closed. The legacy refresh let the exception through | Follows from the design (R3) |
| Plugin description | The description (the text file of the plugin) is rendered as Markdown when it has a mark of Markdown (a heading, a list item, code, a link, bold text, a table, a quote) and shown as plain text with its own line breaks otherwise (`PluginDescription.LooksLikeMarkdown`; design R1). Both are selectable and scroll in the same viewer (`MarkdownView`, which has `IsPlainText` now). Links open in the browser of the user through `TombLib.Utils.ShellLauncher`; this also makes the links of the "About this engine" text of New Project work, which did nothing before. The legacy page showed plain text in a rich text box | Follows from the design (R1) |
| Plugin banner | The image that the plugin ships is the banner at the top of the details, at the width of the pane, with a horizontal splitter under it that gives the banner and the description more room. A plugin without an image has no banner row and no splitter (the legacy page always showed an empty logo panel with "No logo"). The image is read whole through .NET, so that its file is not held open (also when it cannot be decoded) and a path over 260 characters is read; an image that cannot be decoded is no banner and a line in the log (phase 7 checkpoint: such a file reached the unhandled exception handler) | Follows from the design (R3); no empty banner, to confirm |
| Plugin commands and keys | Install Plugin from .zip Archive..., Install Plugin from Folder..., Refresh Plugin List, Open Plugin Folder, Remove Plugin from Project... and Download More Plugins are commands of the registry (category Plugins, in the Command Center and in Keyboard Shortcuts...); they work while the Plugin Manager is in front, and the key of the two that act on the selected plugin works only while the keyboard focus is in the list (`plugins.list`). None has a default key of its own; Del removes the selected plugin (design V17) through Delete Selected Item... (next row) | Follows from the design (V17) |
| Delete in the lists of the pages | The registry gives a chord to one command, so Delete is one shell command, Delete Selected Item... (`page.deleteSelected`, category Project), that the page in front answers with its own command: Delete Level in the Level Manager, Remove Plugin from Project in the Plugin Manager; both ask first. Its key works while the focus is in either list (`ShellPageCommands.GetKeyScopes`), so a search box keeps Delete. Delete Level lost its own default key (it was Delete) and Remove Plugin from Project has none; both stay in Keyboard Shortcuts... and the Command Center, and their menus and tooltips name the key of the shared command unless the user bound one of their own (`ShellPageCommands.GetShortcut`). Verified in the real exe: Delete in the plugin list asks to remove the selected plugin, Delete in its search box asks nothing (phase 7 checkpoint) | Fix, to confirm (one bindable Delete for every list) |
| Plugin toolbar in a narrow list | The two install labels need about 430 px; below 440 px of band the buttons show "Install from .zip..." and "Install from Folder..." with the full names in their tooltips (design R10). The list pane can be dragged down to 360 px, where the second full label was cut at the Refresh icon (phase 7 checkpoint) | Follows from the design (R10) |
| Plugin install from a folder, links | A junction or a symbolic link to a folder below the source folder is not copied: it leads out of the plugin, or back to a folder above it, which copied without end (the copy entered it). A source folder that holds the staging folder of the install (the temporary folder of the system itself was picked) is copied without that part. The legacy install copied the top level of the folder only (phase 7 checkpoint) | Fix, to confirm |
| Plugin install, a copy that fails | A new plugin whose files cannot be copied into the project whole (a file in use, a full disk) leaves no folder behind: a half-written folder was listed, deployed and read by the level editor as a plugin. A plugin installed before keeps what was copied over it (those are files of the newer version, and installing it again finishes the update); its old files are not restored (phase 7 checkpoint) | Fix, to confirm |
| Plugin install, a damaged zip file | A zip file whose list of entries is damaged (it opens as a zip file, its central directory does not read) is "cannot be read" (`PluginProblem.SourceUnreadable`), as a file that is no zip file is; it reached the unhandled exception handler of the page. An unexpected failure of an install also gives the page back (the busy state, Cancel and the hold on the project end in a `finally`) (phase 7 checkpoint) | Fix |
| Plugin scripts and the NG Center build | The deploy writes the plugin scripts into the folder of NG Center under the turn that the NG Center build takes (`NgCenterGate`, now in `TombLib.Scripting`): with several projects open, the deploy of one project could replace the plugin scripts that the build of another had staged and was reading. A deploy waits for a build that runs, in this process or another (phase 7 checkpoint) | Fix |
| Download More Plugins | The page of more plugins is data of the engine record (`PluginLayout.DownloadAddress`, the address of the legacy button); the link is on the heading (design R10) and opens through the shell, and a failure is an error box. An engine record without an address has no link | Follows from the design (R10) |
| Plugin operations and a rename of the project | `IPluginService` has an overload of each operation that takes a function for the project as it is now (the rule of the phase 5 checkpoint): the install asks again after it staged the source, the others when they start, so a rename that moved the project folder meanwhile does not send the files into the old folder (`PluginServicesFollowRenameTests`). A plugin that the list read before the move is found again in the plugins folder as it is now, by the name of its folder and of its library; a folder that only has the name of a plugin is not taken for it | Fix, from the phase 5 checkpoint |
| Plugin paths longer than 260 characters | A plugin whose files, once installed into the project, have paths longer than MAX_PATH is installed by Core (.NET reads and writes such paths without the long path setting of Windows; `PluginServicesFollowRenameTests` pins it, and pins that a path that cannot be held refuses the install as a whole with `PluginProblem.InstallFailed` and leaves no half-written plugin folder, because the files are staged first and a new plugin folder that the copy could not fill is deleted). The steps that are not .NET (the recycle bin of the shell on removal, Open Plugin Folder) may refuse such a path, and then the page shows the error that names the plugin or the folder. The executable has no `longPathAware` entry in its manifest and the machine setting is off; opting in is a decision for the owner and is not made here. Phase 7 checkpoint, in the real exe with the machine setting off: a project at 244 characters (plugins folder 268) installed a zip file, a folder and a plugin with a file path of 553 characters, listed and showed them, and removed the deep plugin and a plugin whose folder is over 260 characters into the recycle bin with no error; the same at a short root (file path 367). Recommendation: leave the manifest as it is until a user reports a path that fails (Open Plugin Folder and the file dialogs are the steps left untested), then add `longPathAware` to the TombIDE manifest | To confirm (manifest `longPathAware`; recommended: not now) |
| Utilities section | Rebuilt as the Game page (8.2): one scrolling page with a jump bar and four sections, in place of hosting the WinForms section | Approved (2026-11-29) |
| Game page name | The sidebar tile, the heading and the Command Center category are "Game", with a new picture glyph | Follows from the design (Q1, U13) |
| Full folder paths toggle | "Expand $(ProjectDirectory) keys into full paths" and its setting `ViewFullFolderPaths` are removed: a path inside the project reads "Project folder\..." with a muted prefix; the tooltip and Copy Full Path give the full path | Follows from the design (U12) |
| Launcher icon preview | 256, 48, 32 and 16 px (24 optional) at real size, read from the icon resource, on one surface with a Dark-and-Light pair (see "Icon surfaces"); the 128 px cell and the setting `LightModePreviewEnabled` are removed; a missing size is a problem with a fix | Follows from the design (Q2, U05) |
| Questions before Reset, Use Blank, Remove Picture and Restore Defaults | They act at once, with Undo in the status bar while the page is open; folder changes keep their summary dialog | Follows from the design (Q3) |
| Pictures that do not fit | Fixed instead of refused (resize or fit, round alpha, crop to a shape, the missing icon sizes); PNG and JPG are converted for the BMP slots; the user's own file is never changed | Follows from the design (U05) |
| TRX picture of another type | Written next to the original and the name changed in gameflow.json5 through the studio; WEBP is never encoded and the package's file never deleted; its versions for other screen shapes are saved under the new name | Follows from the design (Q4, U16) |
| splash.xml | Saved on each change (debounced, atomic) instead of when the window closed; the display time is shown in seconds (1.0 to 5.0) and stored in ms; the accents stay None and Acrylic blur | Follows from the design (Q8, Q10, Q11) |
| Screen shape preview | The 4:3 / 16:9 preview of the TRNG loading screen (setting `StandardAspectRatioPreviewEnabled`) becomes one screen shape (4:3, 16:10, 16:9, 21:9) for every full-screen picture of the page, drawn as the engine draws it (stretch, side bars, crop); TRX versions for other shapes are added, replaced and removed from it | Follows from the design (U16, U17) |
| TRNG loading screen on other screen shapes | Drawn stretched, the old service's rule; the engine has no public source to check it against | To confirm in the game (not run in 8.2f: no game window was driven) |
| Rename Project on the Game page | Available here too, next to the start page and the switcher | Follows from the design (Q13) |
| Legacy project structure on the Game page | The launcher sections are shown with the reason instead of being hidden | Follows from the design (Q12) |
| Notices | One DarkUI.WPF `InfoBar` for every notice (conversion, engine state, Import Project, Game page); the three copies are removed | Follows from the design (U20) |
| Game page buttons | Toolbar buttons; the slot actions as a list under the text; Remove Picture as an icon with its tooltip | Follows from the design (U20) |
| Tomb Engine title screen background | No slot: the engine stores the path of `SetTitleScreenImagePath` and never reads it | Follows from the design (Q5, U18) |
| Plugin description by file extension | Owner decision (2026-11-29), replacing the content check of the row "Plugin description": a `.md` file is rendered as Markdown and a `.txt` file is plain text, whatever marks the text has; a plugin that ships both shows the `.md`; a `.md` file with no text does not hide the `.txt` (to confirm). `PluginDescription.LooksLikeMarkdown` is deleted. The names are engine data (`PluginLayout.TextDescriptionExtension` and `MarkdownDescriptionExtension`, both named after the library, as the `.txt` was), `PluginInfo.DescriptionFormat` carries the answer. Plain text keeps its spaces, tabs and line breaks exactly and has no Markdown formatting | Owner decision (2026-11-29) |
| Plugin description look | No box, no lighter background and no "Plugin description:" label (the key is removed): the text sits on the surface of the pane. Body text is 14 px like the Markdown preview of a code editor (`markdown.preview.fontSize`), headings scale from it (the CodeKit scales), in the font of the interface (the toolkit default), for plain text too. `MarkdownView.BodyFontSize` is new; the "About this engine" text keeps 11 px | Owner decision (2026-11-29) |
| Plugin banner | Centered horizontally in the details pane, scaled down to the width of the pane inside the 16 px inset when it is wider, never scaled up (that blurs it), with no padding of its own: the row is as tall as the image, 16 px under the title band. A tall image is held to 60 % of the pane (to confirm; the splitter changes the height, and a banner made smaller by it is centered too) | Owner decision (2026-11-29) |
| Splitter grips | One keyed style, `GripGridSplitterStyle` in DarkUI.WPF (five 2 by 2 px dashes, 3 px apart, Border_High; Text on hover and drag; a row splitter draws them horizontally), on the list and details splitters of the Level Manager and the Plugin Manager, the banner and description splitter, and the new Output splitter. The default GridSplitter style of DarkUI.WPF is not changed, so the other tools keep theirs | Owner decision (2026-11-29) |
| Level Manager Output pane height | A splitter with the grip above the Output pane resizes it; the pane is at least 120 px and the list and details at least 240 px. The height is the user's, in `IdeSettings.json` (`BuildOutputHeight`, written 400 ms after the last change), not the project's; the default stays 206 px. A page that is open already does not follow a change made on the page of another project until it is made again (to confirm) | Owner decision (2026-11-29) |
| Download More Plugins button | A header button of the style of Re-build All Levels and Publish... (the external-link icon is fixed, the same for every source), not a hyperlink. `PluginLayout.DownloadAddress` is now `DownloadSources`, a list of `{ Label, Address }` in the engine data (no user file). One source opens its page; several open a list under the button (right edge on the button, an arrow on the button shows it) with each label and its domain in muted text, and the Command Center command opens that list. TRNG has its one source; the label "Community forum thread" is a placeholder until the owner gives the curated list; a second source is one more `new(label, address)` in `BuiltInEngines.cs` | Owner decision (2026-11-29); label to confirm |
| Image slot data | The slots of an engine, their locators (fixed file, pak image, the name in a game flow or Lua script), rules, fit mode and defaults are in `EngineDefinition.Images` (`EngineImageSlots`); the page, the services and the Command Center entries have no engine branch. A TRX project has two layouts (the game flow in `cfg/trN` with the pictures in `data/images`, or in `games/trN-custom` with its own `images`), the first whose game flow file exists is the project's; the folders of the layout are in the order the game searches them | Follows from the design (U10, U18) |
| Picture decoding | SkiaSharp 3.119.4 (MIT) decodes BMP, JPEG and WEBP in Core, and only its x64 native library ships (`Directory.Build.targets` takes the copies of the other platforms out of the copied files; the runtime identifier of the build is not set). TGA goes through Pfim, the same library and version (`PfimVersion`, one property) that Tomb Editor reads TGA with; a TGA is read and always converted, never kept (owner decision 2026-11-29: it is accepted for every slot, and never native). PCX has a small managed decoder of its own (8-bit with the palette at the end, 24-bit in three planes, both run-length coded; anything else is refused). PNG uses the managed decoder of the Toolkit. Nothing encodes WEBP, JPEG, TGA or PCX (a changed picture of those types becomes a PNG or a bitmap). FreeImage is no longer used by Core; the old TombIDE project keeps it until it is removed | Owner decision 2026-11-29: SkiaSharp (cross-platform, Avalonia already carries Skia; FreeImage.Standard ships Windows-only natives and has had no release since 2018) |
| Name of a picture in a script | A change of the name in `gameflow.json5` or `Gameflow.lua` is a request of the session's script requests (`ISessionScriptRequests.ChangeAsync`): Core works out the text edits, the studio applies them to the document that is open (one undo step) or to the file; a session without a studio edits the file itself (the only request that a session without a studio does not drop, because the picture that was written must be named) | Follows from the design (Q4) |
| Versions for other screen shapes | A version has to be near its folder's shape (within 3 %), has the exact file name of the picture and is a file of its type (a PNG or a bitmap are written from pixels, any other type only by copying); saving both as PNG takes the versions along. The folders of other shapes that the game uses are listed but not offered. A problem of an existing version has no fix: the page does not change a file that the user put there | To confirm |
| Undo of the Game page | The undo copies are kept in memory while the page is open (the old bytes and the opposite change of the script, in paths relative to the project folder so that a rename of the project is followed); an undo whose script was changed meanwhile is refused and touches no file | Follows from the design (Q3) |
| Launcher icon sizes | The check wants 256, 48, 32 and 16 px (24 optional); "Add the missing sizes" makes smaller ones from the largest image and never enlarges, so a missing 256 has no fix; every other image of an icon that the user chose is kept; a signed launcher is refused (the writer would break the signature) | Follows from the design (Q2, U05) |
| Launcher found after a rename | `Project.FindProjectLauncher` looks again for the launcher (the program whose original file name is `launch.exe`) when the one that the project had is gone, so a renamed launcher stays the launcher for Launch Game, the update, Publish, the icon and the preview without the session making a new project | Follows from the design (U06) |
| Splash colors | The 140 HTML color names are an own table in Core (the old page and the launcher used the color translator of System.Drawing, which Core must not use, owner rule for a later port); colors are written as `#RRGGBB`, an unchanged color keeps its text (`White`) | Owner decision (2026-11-29) |
| System.Drawing in Core and Presentation | Banned in source by the architecture test (assembly references cannot be banned: System.Drawing.Common comes through TombLib) | Owner decision (2026-11-29) |
| Game page, Command Center and F8 | The commands of the page (Rename Launcher..., the icon, splash, folder and open commands, one Change <slot>... for each slot that any engine has) are in the registry (category Game, `game.*` ids) and run from any page: they go to the Game page, bring the section into view and then work. Go to the Next and Previous Problem (F8, Shift+F8) run only while the page is shown, as the studio's F8 does. A command for a slot that the engine of the project does not have is disabled | Follows from the design (U11, U13) |
| Game page, the problem count | The page is made when the session has started (`IsPreparedAtStart`), not on the first visit, so that the status bar says "3 problems" for a project that has some; it reads the pictures of the project in the background of the start. The icon counts as one problem however many sizes it lacks; a picture that waits for a fix counts one for each of its problems; a file that was refused and an information state (the intro image of the Tomb Engine) count none | Follows from the design (U05) |
| Game page, one fix | A fix of a waiting picture that leaves nothing wrong writes the picture at once, where the design shows Fix Both and Use for the whole set; the footer button is "Fix and Use" for one fixable problem and "Fix Both and Use" for several | To confirm |
| Game page, Go to Gameflow.lua and Open Settings.lua | The link opens the script in the Scripting Studio with the caret on the picture's reference, or where the reference would be added when the script names none (the logo of the Tomb Engine is not named by a script, so Settings.lua opens at the top). The new host request is `IScriptingStudioRequests.OpenAtAsync(file, line, column)` (counted from 0, as the text positions of the studio are). It is routed like the other requests: `ISessionScriptRequests.OpenAtAsync(ScriptLocation)`, `StudioRequestMapper` (on the thread of the studio), `ScriptRequestRouter`, then `INavigationService.GoToAsync`, which is the path of a jump to a definition, so the tab opens or is shown and the place that the user leaves joins the navigation history. Core finds the place (`ScriptReferenceEditor.Locate`, `ImageSlotStore.FindScriptLocationAsync`) in the script as it is on disk when the link is used; the unsaved text of an open document is not consulted, so a line can be off by what was edited and not saved. A session without a studio (`NoScriptRequests.CanOpenAt` is false) has the button disabled, and its tooltip says that the Scripting Studio is not available. The TRX slots have the same link now ("Go to gameflow.json5"), which the design did not list | Owner decision (2026-11-29); the TRX link and the unsaved text to confirm |
| Game page, drop on a TRX preview | A picture dropped on a preview is the main picture; the version for the shape of the preview is added from the chip's menu. The design's question "main picture or version?" is not asked | To confirm |
| Game page, outside changes | The page reads the project's files again when its view is shown again and when the project folder moves; there is no file watcher, so a file that is replaced while the page is shown is seen on the next visit or Refresh of the page | To confirm |
| Game page, Open in the Default Image Editor | The context menu of a preview has Change Picture... and Show in Explorer; Open in the Default Image Editor is not built (the program starter has no "open file" call) | To confirm |
| Game page, splash save and Undo | The write waits 400 ms after the last change; "Saved splash.xml" is the message of the status bar, and the message of Restore Defaults (with its Undo) replaces it when its write is done, so that the Undo stays offered | Follows from the design (Q3, Q8) |
| Game page, launcher rename | Rename Launcher also offers Undo (the launcher is named back); the dialog is the shared rename dialog with `.exe` after the box (`NameSuffix`) | Follows from the design (U06) |
| Game page, folder changes | A change plans through `ProjectFolderService`, asks once (the summary, the levels that leave the list, "the Scripting Studio starts again") and applies with the studio stopped and made again (`RunWithStudioRestartAsync`, as the rename of the project folder does); a script folder without the main script is refused before anything is asked | Follows from the design (U11) |
| Launcher icon fix of the launcher's own icon | `ILauncherIconService.AddMissingSizesAsync` makes the sizes from the largest image of the icon that the launcher has and writes it with Undo; the service had only the fix of a chosen .ico | Follows from the design (U05) |
| Screen shape setting | `IdeSettings.GamePreviewShape` (a width and a height) is the remembered shape, one for the page and every project; the old `StandardAspectRatioPreviewEnabled` is not read | Follows from the design (U16) |
| InfoBar | The notice is `DarkUI.WPF.CustomControls.InfoBar` (a content control with a severity, a glyph, a title, a message, actions, content, a footer and a close button; it knows no application type). Its default style is applied through the theme dictionary: a control that is not in a window has to be given the style explicitly (the tests do) | Follows from the design (U20) |
| InfoBar tests | The DarkUI.WPF test project (`Tests/DarkUI.WPF.Tests`) is only on the branch `Nickelony/DarkUI-modernization`, not on this one, so the InfoBar tests are in `Tests/TombIDE.Wpf.Tests/Controls` and move there when that branch is merged; the suite of that project could not be run against this branch (its goldens belong to the modernized styles) | To confirm |
| Notice link and the Import Project note | The link of the engine notice (the legacy structure) is a toolbar button under the message; the Import Project notice has its body and its note as one message | Follows from the design (U20) |
| Problems tab of the Level Manager | The rows are the shared `ProblemRow` (8 px padding over a hairline, subject in semibold with a colon), not the 20 px line of before | Follows from the design (U20) |
| Splash preview bars | Checked against the launcher (8.2g, `PLAY.exe -p` at 100 % scaling, PrintWindow of its window, `smoke-run\tombide-8.2\p2-60-launcher-splash-*.png`): the launcher draws the picture at its own size and the bars outside it, 26 px above and 75 px below whatever the size of the picture (a 1024 x 512 picture gives a window of 1024 x 613, a 512 x 256 picture 512 x 357), and centers its message in the bottom bar, in bold. The mock's 18 px and 48 px bars drawn over the picture were wrong; the preview (`SplashPreview`) now draws the bars outside the picture at 26 and 75 px scaled by 512 over the width of the picture, and centers the message. The acrylic accent is still a gradient stand-in (a capture cannot show the blur) | Fix (8.2g) |
| Icon surfaces | Owner decision (2026-11-29), replacing the stacked dark and light surfaces: one surface (Windows dark `#1F1F1F` or light `#F3F3F3`) with a Dark-and-Light pair of toggle buttons above it. The section starts on the current theme of the application (`Defaults.CurrentTheme`, set by the view when it is first shown) and the choice is kept while the page is open, never saved. The surface holds the images at real size and, wrapped under them when the column is narrow, the tile that imitates the Large icons view of Explorer, placed after the 256 px image so that the previews run from the largest to the smallest (256, the scaled tile, 48, 32, 24, 16; owner), in italics so that it does not read as a real image: the 256 px image scaled down to 96 px, labeled "Scaled from 256 to 96 px". 96 is what Explorer really draws for the launcher, measured on Windows 11 at 100 % display scaling in a window that was started for the purpose (PrintWindow, `smoke-run\tombide-8.2\p2-explorer-*.png`): the icon of an executable with a solid 256 px image covers the whole 96 x 96 px cell of the Large icons view, and an .ico file is drawn 90 x 90 px in the same cell with a margin (Extra large icons cover 244 px and Medium icons 45 px of an .ico file); the size is not 128 | Owner decision (2026-11-29) |
| Game glyph | `Misc/ide-game` in TombLib.Icons (a picture in a frame); the PNG buckets were drawn with GDI+ because `buckets.js` needs packages that are not installed here, and are to be regenerated by the pipeline | To confirm |
| Game page, requests to the studio | The mapper of the session (`StudioRequestMapper`) runs every request on the thread of the studio: the picture store works on pool threads and the studio reads the text of an editor that belongs to its own thread (8.2f, real exe) | Fix |
| Popups and element names | The content of a drop-down (the screen shape menu, the color popup) is outside the logical tree of its button: a binding by `ElementName` finds nothing from inside it. The menu is a view model with a data template and the color popup has the field as its data context (8.2f, real exe). A new popup follows the rule | Fix; rule |
| Screen shape chip | The chip sits on a dark, mostly opaque surface, so that its light text reads on a white picture | Fix (8.2f) |
| InfoBar and UI Automation | The changed name is raised only while the notice is on screen and with its real names, a refusal of an element that went away is skipped, and the name is the title and the message (a content control is named after its content object by default); a notice without a link has no blank button (8.2f, real exe, with a UI Automation client attached) | Fix (8.2f) |
| Problem rows | The hairline is above a row, not under it: one line between neighboring rows and under the title of the notice, and the footer has its own line over its buttons (8.2f, owner) | Owner decision (2026-11-29) |
| Game page, unexpected exceptions | The picture actions catch what they do not expect at the action boundary, log it with the slot or file and show a localized sentence; the text of an exception is not shown | Fix (8.2f, owner) |
| Game page, UI Automation of the item lists | The items of the jump bar, the slot actions and the rows of the chip menu are plain `ItemsControl` items: the buttons inside them are in the raw view of UI Automation only and the item is named after the view model (`SlotActionViewModel { ... }`); a screen reader may not reach them by the control view. An `AutomationProperties.Name` and a template that exposes the button are to be settled | To confirm |
| Game page, a refused file | The error notice of a refused file stays until it is dismissed or the next file is chosen; an Undo, a Reset or a version change does not clear it | To confirm |
| Light theme | The shell has no switch for it; checked by applying `Theme.Light` while the page was open, where the icons that were loaded before stay white (the inversion is set at start). A start in the light theme is not checked | To confirm |
| Sidebar at long labels | With every label 50 % longer the sidebar column (48 px) clips "Plugins"; the Game page itself does not clip | To confirm |
| Outline buttons for notices | The actions of a notice and the fixes of a problem row (the rows that the Game page's picture check and the Level Manager's Problems tab share) are `ButtonOutline` buttons, a style of DarkUI.WPF (`Styles/Button.xaml`, the keys follow `ButtonFlat*`): a 1 px border in the control-border brush and no fill at rest, so that the button takes on the color of the notice; the fills of the normal button on hover and press; the standard focus visual and a disabled state; an icon before the text is optional; the width fits the content and a vertical list keeps the buttons at the left. The border of a fix lines up with the text above it (the row's content has no negative margin any more). The footer buttons (Cancel, Fix Both and Use) stay normal buttons, the link of the legacy notice stays a text button | Owner decision (2026-11-29) |
| Slot action lists in the outline style | The list under the text of a slot (Change Picture..., Use Blank, Reset to Default, Go to Gameflow.lua, Show in Explorer) is not changed; `smoke-run\tombide-8.2\p2-slotlist-current.png` and `p2-slotlist-outline.png` show one list in both styles. Should the lists follow? | To confirm |
| InfoBar, glyph and actions of a notice of 2 or more lines | Owner report (2026-11-29): the glyph and the actions are centered vertically on the block of the text, not on its first line (a text has at least the 24 px of one line, so a notice of one line is as before). Side by side, the row is as high as the tallest of the text and the actions, and a tall action centers the text too; with the actions under the text, the glyph is centered on the text alone and the actions stay below, right-aligned. `smoke-run\tombide-8.2\p2-infobar-centre-BEFORE.png` and `-AFTER.png` show the conversion notice. The close button stays at the top right, as it does in most notices (the owner did not ask for it to move; no notice of the application is closable yet) | Fix (owner); close button to confirm |
| Icon mosaic and its fallback slots | Owner decision (2026-11-29), after the old WinForms page (`SettingsIcon`: 256 px at the left, the 128 px tile and the small sizes at its right, 6 px apart; the panels never disappeared): a plain Grid and WrapPanel, no new control. The 256 px slot is on the left and sets the height; the scaled tile (96 px, measured) is at the top of the right column and the sizes that the icon holds wrap under it (48 and 32, then 24 and 16), largest first. The slots do not collapse: 256, 48, 32 and 16 px are always there, 24 px only when the icon holds it (it is optional). A size that the icon lacks shows what Windows draws (`LauncherIconPreview`, pure logic with tests): the nearest larger image scaled down to the slot, or, when nothing larger exists, the largest image at its own size, centered in the slot (the Extra large view of Explorer and the old page); the slot has a dashed frame, the label "Windows uses 48 px" (short under a small slot) and a UI Automation name that says it is a fallback. The tile comes from the 256 px image, scaled down to 96 px ("Scaled from 256 to 96 px"); with no 256 px image it shows the largest image as it is, centered in its 96 px cell, with the dashed fallback frame and the label "Windows uses 48 px" (a smaller image is never enlarged, only a larger one is scaled down into a smaller slot; owner correction). A launcher with no icon (`NoIcon`) shows the empty dashed slots and "This launcher has no icon. Windows shows its default program icon.": the system icon is not extracted. The Dark and Light pair sits above the whole group. Screenshots `smoke-run\tombide-8.2\p2-icon-mosaic-*.png` | Owner decision (2026-11-29); the fallback slots and the empty slots for no icon (not the Windows default program icon) to confirm |
| Screen shape chip, text on the baseline | Owner report (2026-11-29). Two causes, no nudging: the toggle button inside `DropDownButton` had a fixed height of 24 px whatever the height of the control (the chip is 20 px), and the chip had the default vertical padding of 3 px, which with the 1 px frame left 12 px for a 15 px line, so the line hung below the middle. The DarkUI.WPF template now gives the toggle button the height of the control (24 px by default, so no other drop-down changes), and the chip has no vertical padding. The other combos and drop-downs of the Game page (the splash flow and accent, the color fields) have their natural 24 px and were checked in the exe | Fix (owner) |
| Picture previews scaled on the CPU | Owner report (2026-11-29): the previews looked pixelated. WPF shrinks a bitmap on the graphics card, which aliases badly at ratios of five or more (1920 x 1080 into a frame of 216 px), whatever the scaling mode. `PreviewScaler` (TombIDE.Wpf.Imaging) cuts the part of the picture that the layout shows (the crop of a screen shape) and scales it with `RasterImage.Resize` (an area filter in linear light) to the exact device pixels of the destination, which is snapped to whole device pixels and drawn 1:1; the scaled bitmaps are cached for each picture and key (the crop and the pixel size, a few for each picture), so a redraw or a change of theme does not scale again. A picture that is not larger than its destination in both directions is not scaled here, WPF enlarges it with its own filter (nothing is enlarged on the CPU). The tile of the icon mosaic and the slots that show a larger image scaled down use the same converter. Measured: 1920 x 1080 to 384 x 216 takes about 10 ms and 3840 x 2160 about 28 ms, once for each picture and size, on the UI thread; that was judged not worth a background thread. `smoke-run\tombide-8.2\p2-preview-scaling-BEFORE-*.png` and `-AFTER-*.png` | Fix (owner) |
| Undo in the status bar | Owner report (2026-11-29): the Undo after a change was bare text. It is now `ButtonLink` (new in DarkUI.WPF, `Styles/Button.xaml`): the accent color with an undo glyph, an underline and a fill on hover, a stronger fill when pressed, the standard focus visual, as high as the bar (22 px, the bar was 22 px before and is 22 px after, measured with UI Automation and shown in `p2-statusbar-undo-BEFORE.png` and `-AFTER.png`), so the hit target is the whole height. An outline button would have had 1 px of air above and below in 22 px and crowded the text, and the owner did not want the bar to grow, so the link form was chosen. Its name and access key are those of the action. The other status bar items that act (the engine item with its state, the "N problems" button) are flat items with an icon and a hover fill, which is how a status bar item reads; they were not changed | Owner decision (2026-11-29): link form chosen over the outline; to confirm |
| Drop-down arrow gap | Owner report (2026-11-29): a small gap between the text of the screen shape chip and its arrow. `DropDownButton` takes it from the combo box (`Defaults.ComboBox_ArrowBox_Padding.Right`, 3 px, as `Defaults.ToolBar_DropDownButtonContentMargin`), so every drop-down button has it | Owner decision (2026-11-29) |
| Plus icons on Add items | Owner suggestion (2026-11-29): the Add items of the Game page have the existing `General/plus_math` glyph, 16 px, 6 px before the text: Add or Replace a Version in the shape menu, and the Add N px action of the launcher icon notice and of its problem row (the fix button of a problem row can now show an icon). No new glyph was drawn; Remove a Version and the other items have none, as before | To confirm (does Remove Version want a minus?) |
| Engine update notice, Don't Show Again | The notice that offers a newer version of the engine has a second button after Update Engine..., "Don't Show Again". It hides the notice for the offered version (`SessionEngineStatus`, `_hiddenUpdate`) in that project only; the engine item of the status bar stays ("Update available") and still opens the update; a newer offered version shows the notice again, and hiding that one replaces the answer. The answer is `{"hidden": {"engine-update": "<version>"}}` in `.tide\state\notices.json`, through `IProjectNoticeStore` (`ProjectNoticeStore` in Core). Core has no store of its own besides the project lock, so the store is the Toolkit's `WorkspaceStateStore` that the Scripting Studio keeps its state in (`ProjectStateService`): Core takes the package `Nickelony.Toolkit.WorkspaceState` (the studio and Core now share the `.tide`, `state` and ignore-file text as constants of `ProjectStateFolder`), opens it with the same marks, and a state file that cannot be read shows the notice and is replaced by the next answer. An answer that cannot be written hides the notice for the session only (logged). The other engine notices (manual update, newer than this TombIDE, legacy structure) have no such button | Owner decision (2026-11-29) |
| Status-bar Undo belongs to its project | Opus checkpoint 2026-11-29 (M3, Q2). The Undo of the Game page is reported with its project (`IShellStatus.Report(owner, ...)`): it is shown only while that project is in front, is gone when the project closes, answers only while the page is idle (the offer stays until then) and goes through the gate of the store (`UndoAsync`). The Undo of the start page's removed project belongs to no project and is always offered. The problem counts of a closed project leave the status bar (S8) | To confirm |
| Undo that cannot put a file back | Opus checkpoints 2026-11-29 and 2026-11-30 (M2, F6). The undo is not done, the notice says so (a file may be open in another program, or the script must be saved), the file that failed is kept and a script that is back is not asked again; the Undo is offered again in the status bar with the reason as its message, and a click tries once more. It is not offered when the script does not name the picture any more or is not UTF-8 | Fix |
| Picture change while the script has unsaved changes | Opus checkpoints 2026-11-29 and 2026-11-30 (S5, Q1, F4). A change that would edit the name in a script (a picture of another type than the name says, a reset to the name of the package, a version saved as PNG) is refused when that script is open in the Scripting Studio with unsaved changes: "Save or close gameflow.json5 first", the files that were written are taken back, and the Undo of such a change is refused the same way. A change that leaves the name as it is (a picture of the same type, a version) is made, and slots that no script names are not affected. The check is asked of the studio (`HasUnsavedChangesAsync`) just before the script is changed; without a studio the file is changed itself | To confirm |
| Locked file when a slot is read again | Opus follow-up 2026-11-30 (F6, open question b). A picture that another program holds, or that cannot be opened, is not a corrupt picture: the slot keeps what it showed before and logs a warning, and Reset to Default is not offered for it; a slot that was never read says that the file cannot be read, with no fix. A file that is malformed or that a decoder fails on is still "cannot be read" with Reset to Default. The page shows the file as it is on the next visit or Refresh once the other program lets go | To confirm |
| splash.xml that cannot be read | Opus checkpoint 2026-11-29 (M4). A file that is unreadable (held by another program) or not a settings file is never replaced: the notice says so and the settings controls are off; an empty file counts as none and is filled by the first change | Fix |
| Splash settings flushed | Opus checkpoint 2026-11-29 (M5). The change that waits 400 ms is written before Live Preview (which does not run on the old file when the write failed), before Launch Game, when the page is left and before the project closes (`ProjectSessionViewModel.RegisterPendingWork`) | Fix |
| Shape menu placement | Opus checkpoint 2026-11-29 (A, Q3). The menu opens under the chip, its right edge on the right edge of the chip (`DropDownButton.DropDownAlignment`, a custom placement), and is 340 px wide so that its note wraps | To confirm |
| Mosaic row alignment | Opus checkpoint 2026-11-29 (B, Q4). The images of a row of the icon mosaic share their bottom edge, so the sizes under them are on one line; the tile label is "Scaled to 96 px" on one line, the whole sentence is its tooltip | To confirm |
| Crash box | Opus checkpoint 2026-11-29 (S9, Q5). An unhandled exception of the UI is logged as fatal and shown as one localized sentence that names the log, one box at a time; the exception of a task that nobody awaited is logged and observed, and nobody is told | To confirm |
| Text of exceptions | Opus checkpoint 2026-11-29 (S1). No message of an exception reaches the user on the Game page: the texts name the file or the slot and the likely cause, the exception is in the log. A failed rename of the launcher has the status `LauncherNameStatus.Failed` | Fix |
| Icon warning texts | Opus checkpoint 2026-11-29 (C). One text for one size and one for more, and for sizes of which some can be made and some cannot the text names both; a slot with one problem "has a problem", with more "has problems"; the unit px is a format string | Fix |
| Scripts that are not UTF-8 without a studio | Opus checkpoints 2026-11-29 and 2026-11-30 (S3, F7). The changer that edits the file itself decodes strictly and refuses a script that is not UTF-8 (ANSI, UTF-16), so that its characters are not corrupted; the picture is taken back, the refusal is logged, and the notice says that the script is not saved as UTF-8 (and not that it names another picture) | Fix |
| Undo of an icon change on an updated launcher | Opus checkpoint 2026-11-29 (S7). When the launcher had no icon the undo writes back the old program only while the file is the one that the change wrote (a hash); an updated launcher is never overwritten and the notice says so | Fix |

## 6a. Later, only if users ask for it

Owner, 2026-11-27: build these only on demand; add no machinery for them now.

- Several TombIDE windows, option A (cheaper, about a day): allow more than one process. The project lock already
  refuses a project open elsewhere. Needed: the recent projects, `IdeSettings.json` and `ShellKeyBindings.json`
  stores re-read and merge inside their writes (done in phase 5, see section 6); opening a project held by another window brings that window to the
  front instead of refusing; the single-instance check stays the default, with a setting or switch for more windows.
  Cost: one process, studio and language servers per window; app-wide prompts and settings are per window.
- Several TombIDE windows, option B (a few agent-days, shell only): pop a project out into a second window of the
  same process. One `ShellViewModel` per window over the shared session manager; per-window title bar, Command
  Center, history and key routing; exit and the Close Projects review across windows. The studio moves between
  windows; the Game page (8.2) is WPF, so no WinForms section is left to re-parent.
- Rules that keep both cheap, and are good practice anyway: a studio mount can be detached and re-attached (8.1),
  and new shell code makes no global main-window lookups (owners are passed in). Known exception (8.1 checkpoint): the studio's message boxes and its
  Options and About windows take the process-wide `DialogOwner`, which the shell window registers; option B gives them the window of their mount instead.

## 6b. Consolidation onto the Toolkit pack 1.0.0-preview.81.3 (pass B)

Each item replaces a local copy by the upstream type; behavior is unchanged except where section 6 has a row. What was kept, and why:

- QuickPick (item 2): `QuickPickBoxLayout` and `QuickPickRowStyles.xaml` are gone. The row list of the Toolkit has a style of its own (rows as wide as the entry, hover only on a row that can be accepted and is not selected), and the DarkUI look is the one bridge mapping `QuickPickBoxRowBackgroundHover` in `NickelonyThemeBridge.xaml` (hovered highlight at its opacity, as the DarkUI menu items). `InMemoryQuickPickRecentStore` replaced both private copies.
- F9, Command Center commands mode: kept as `ShellCommandsQuickPickProvider`. The app container has a command host with the 18 shell commands, but `CommandQuickPickProvider` would change what the user sees (one icon per command becomes the icon of the category, the rows sort by title and get "recently used" and "other commands" headings, an unavailable command shows its reason), and the Command Center view model would need the Toolkit command packages and a runner (Presentation tests build it without a host). That is a design change, not a consolidation; it stays a candidate for the day the Command Center joins the studio's commands (8.x).
- Close gate (item 4): `AsyncCloseGate` of Presentation and its tests are gone; `ShellWindow` calls `AttachCloseGate` (Toolkit Windowing.Wpf), which also hooks `Application.SessionEnding`, so the window's own `NotifySessionEnding` and the hook in `Program.cs` went. The question is still `ShellViewModel.CloseAllAsync` (unsaved studio question per project, the project brought to front first, Cancel keeps the window open); the gate itself is tested upstream.
- Placement (item 5): `DialogWindowPlacement` (user32 interop in TombLib.WPF) is gone: the dialog window reads its visible owner (`GetVisibleOwner`, a native one included) and centers with `CenterOverOwner` / `CenterOnCursorScreen` of Windowing.Wpf, in the same cases as before (owner, centering over a maximized owner, taskbar button when ownerless, saved size and position). `SetOwner(IWindowOwner)`, `DialogOwner.Attach`, the agent review window and the studio host name a native owner with the Toolkit's `SetOwner` / `GetNativeWindow`. Kept: the WPF-owner link in `SetOwner(IWindowOwner)` and the pre-show arithmetic of `WindowConfiguration.RecenterOnOwner` (it runs before the window has a handle, and the Toolkit extensions create one), and the owner resolution of `DialogHost` (it picks a WPF owner or a native handle for the dialog service, which is not centering).
- Recycle bin (item 6): `ShellFolderRecycler` is a thin `IFolderRecycler` over `ShellRecycleBin` (the interface stays for the tests, and keeps the "a folder is not a file" checks); `WindowsRecycleBin` of the studio is `IRecycleBin` over it too. The behavior change of the studio is the row of section 6.
- Extraction (item 7): `ArchiveExtractor`, `ConfinedPath` and `ExtractionOptions` (with its progress and result records) of Core are gone; callers use `ArchiveExtractor`, `ConfinedPath` and `ArchiveExtraction*` of `Nickelony.Toolkit.ArchiveExtraction` (the package that left FileOperations). `IArchiveExtractor` stays as the seam of the tests (the update tests make the second layer fail, which the real extractor cannot be told to do), and `ToolkitArchiveExtractor` is its one implementation, a delegate to the Toolkit class. The tests of the guarantees (confinement, atomic files, cancel, progress, several layers) stay in `ArchiveExtractionTests` and run against the Toolkit code.
- Atomic files (item 8, writes; F3): `InstalledPackageSource`, `UpdateBackup.CopyOver` (it keeps the time of the backup file, as `File.Copy` did), `PublishService` (the files are listed before the archive is staged, so a staged file beside the output is never listed) and the launcher replacement publish through `AtomicFileWriter.WriteStreamAsync`; `RecentProjectsStore` and `Prj2GameSettings` end with `ThrowIfNotWritten`. The write errors that reach the callers are now the original `IOException` or `UnauthorizedAccessException` of the failed write (the stores and callers already catch both) instead of an `IOException` that names the outcome; the message of a level that could not be updated in the import summary is the system's. Kept: `ProjectFileWriter` maps the outcome itself, because the migrator tells a write that failed for certain (`WriteFailed`, it rolls back) from one whose state is unknown (`WriteStateUnknown`, it does not), and `ThrowIfNotWritten` gives one `IOException` for both. The launcher is made in a private temporary copy and then published whole, because the icon goes into a file by its path (IconUtilities, the icon writer of the Toolkit still cannot grow the section headers of the bundled launcher: being fixed upstream, after which the launcher can drop IconUtilities and publish through the writer directly) and the file that the writer stages is open while it owns it. Resolved with pack 1.0.0-preview.81.3 (the icon writer now grows the section headers, and refuses a signed file unless `RemoveSignature` is set): `IconUtilities` and its package reference are gone from Core; `LauncherFile.Publish` puts the icon into the bytes of the bundled launcher with `ExecutableIconWriter.Replace` and publishes them through `AtomicFileWriter.WriteAsync`, so the private temporary copy is gone too. `ProjectCreator.AddLauncher` and `WindowsLauncherFiles.ReplaceKeepingIcons` both use it. A signed launcher is reported (`NotSupportedException`, a failed update in `LauncherUpdater`, an install failure in the creator), never stripped; the bundled launcher is not signed. The legacy WinForms projects (`TombIDE`, `TombIDE.ProjectMaster`) keep `IconUtilities`.
- Locks and gates (item 8): `ProjectLock` holds an `ExclusiveFileLock` (the holder naming and the "held by" message are unchanged: the holder JSON is written into the file and read back from `HolderInformation`); `ProjectDocumentWriter` takes its per-file turns from `KeyedTurnGate<string>`; `NgCenterGate` is a `CrossProcessGate` named with `NameForPath("TombIDE.NgCenter", folder)`, which yields the same name as before (`Local\TombIDE.NgCenter.<hash>`), so the old and the new IDE still meet on one gate. `CrossProcessFileLock` (phase 5) is kept as the retry policy over `ExclusiveFileLock.Acquire`: the Toolkit lock answers at once, and the 5 s wait with an asynchronous delay is what keeps the UI thread free (`CrossProcessGate` waits on a thread and belongs to it, which these awaiting writes do not suit). A lock that stays unavailable now ends as an `IOException` with the cause inside (an access error was rethrown as it was before; the stores catch both).

Out of scope of pass B, recorded for later (each one is a separate change; none blocks the rewrite):

- Localization, repo-wide (size M): move `TombLib.WPF` (`LocalizationService`, `ILocalizationService`, the `Localize` markup extension and the localizer calls that go through them) onto `Toolkit.Localization`, which `TombIDE.Wpf` already uses for the shell. It is possible now with `LocalizerOptions.TypeNameSuffixes` (the `ViewModel` suffix that `LocalizationService` strips from the type name to build the key becomes an option of the localizer). The audit found a quirk to settle first: `LocalizationService.GetFullKey` in `TombLib.WPF` treats a key that starts with `~` as absolute, trims the tildes (`TrimStart('~')` takes every leading tilde, not one), and then still adds the namespace and component prefix, so an absolute key is never absolute (`isAbsoluteKey` is only used to trim). Decide whether `~Key` means "no prefix" (what the name says) or "keep it as it is", and check which keys of the language files rely on the current result, before the move; the tests must pin the chosen rule.
- Page navigation history (Back/Forward of the shell): an upstream feature with its own package (the history, the stack of pages and their state restore); the shell keeps its own `SessionNavigation` (Presentation) until the package exists, and the studio keeps the `NavigationHistory` of CodeKit for its documents.
- File names: `FileNamePolicy.Windows.Validate` of the Toolkit (the rule that `ExplorerFileOperations` already uses) should replace the hand-written check in the studio `NewFileService` (`Path.GetInvalidFileNameChars` and the `.` / `..` test; the Windows policy is the stricter rule set of the explorer, to be compared name by name before the switch), and optionally `LevelNames.ValidateName` in Core, which would then also show the same messages as the explorer. A behavior change for names that the old check accepted, so it needs a row in section 6.
- "In use" messages: `FileHolderLocator` of the Toolkit (Restart Manager: which process holds a file) for the messages that say a file or folder is in use (launcher replacement, level rename, project move or delete, the recycle step), instead of the generic text.
- Shell launching: the remaining `Process.Start` with `UseShellExecute = true` in the WPF and shared libraries move onto `TombLib.Utils.ShellLauncher` (it validates the target, reveals a path in Explorer and maps the failures): `AboutWindow` (`TombLib.WPF`, the web site links), `HoverFeature` (`TombLib.Scripting.Wpf`, the hover links), and `TombLauncher` (`TombEditor`). The WinForms projects of the old TombIDE (`SideBar`, `ProjectMaster`, `Shared`) are retired in phase 9 and are left alone.
- `ProjectStateFolder` (`TombLib/TombLib.Scripting/State/ProjectStateFolder.cs`) and the storage of the `.tide` folder (owner, 2026-11-29): the storage is already the Toolkit's `Nickelony.Toolkit.WorkspaceState` (`WorkspaceStateStore`), which the Scripting Studio uses through `ProjectStateService` and `DocumentDraftService` (and, since 8.2g, `TombIDE.Core` for the notices that a user hid, `ProjectNoticeStore`). What is left in `ProjectStateFolder` is the name `.tide` (with the name `state` and the ignore-file text that the studio and Core must agree on) and the skip rule for scans: a path below the project root is excluded when any of its segments is `.tide`, so a nested `Scripts\.tide` is excluded too. `TombIDE.Core` references the whole of `TombLib.Scripting` (CodeKit.Editor, LanguageFeatures, Lsp) only for that one static class. The proposed fix, as separate changes: (1) upstream, `WorkspaceStateStore` gets an `IsInStateFolder`-style check (is this path inside the state folder of this workspace?), with the rule that a nested segment counts as an option, so the scans ask the store that already knows its container folder instead of a static class that repeats the name; (2) the `.tide` constant (with `state` and the ignore-file text) moves to base `TombLib`, which Core, the studio and the builders already reference; (3) Core drops its `TombLib.Scripting` reference, so that the architecture test of Core can forbid the editor packages in Core.
- Shortcut display: the shortcut texts of TombIDE (the Shortcuts view, the Command Center hints, the menu gestures) show the key names of the invariant culture (`Ctrl+P`, `Shift+Alt+F`) until the upstream KEYS-39 change (localized key names, from the keyboard layout) lands in CodeKit; then the display moves onto it and the strings in the language files that spell key names are dropped. Waiting on upstream; nothing to do in this repository before that.

## 7. Open questions for the owner

- Is FLEP part of the TRNG package or a separate download? (Picked in 5.2: neither; it is an add-on that ships with the IDE and a check box on step 2, on by default.)
- Is the TRNG plugins folder choosable on New project step 2? (Picked in 5.2: yes, with the project folder as the default.)
- Dialog button order: Cancel then OK (current rule), or OK first?
- Should level rename also rename the `.prj2` and the compiled level? Today it does not.
- Session restore on start, background projects, publish target, Remove from List without a prompt, conversion
  notice wording (the earlier list on the design page).

## 8. Budget plan for the week of 2026-11-23

Weekly usage is at 79% (21% left) on 2026-11-25, and it resets on Sunday 2026-11-29 at 07:00 local time. The
estimates are rough; phase 1 was cut to fit after the checkpoint review.

| Work | Estimate |
|---|---|
| Phase 0 | 3-4% (actual: about 1%) |
| Phase 1, its checkpoint and fixes | actual: about 1% |
| Phase 2.1-2.3, its review and fixes (upstream `toolkit/modal-dialogs`, adc900f08..e146294da) | actual: about 1% |
| Phase 1 (cut scope above) | 5-7% |
| Opus checkpoint of 0 and 1, and fixes | 2% |
| Phase 2, first steps (stretch) | as far as the budget goes |

- Started early on Thursday 2026-11-26: phase 0, then phase 1, then the checkpoint and its fixes.
- With budget left after the checkpoint, continue phase 2 in step order (2.1 Modal core first), committing per
  step, and park cleanly at the stop line.
- Stop and park at 99% used (owner, 2026-11-25).
- Phases 3 to 9 start next week.
