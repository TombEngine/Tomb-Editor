# AG-GAPS-4: sounds, reloads, the selection and the compile undo step

Branch `agents/AG-GAPS-4`. It was built and tested on Linux only. It adds the three Tomb Editor commands that the owner
approved and checks the scout's finding about `level.compile`.

## What was built

### `sounds.list` (Query)

- It lists the sounds of the loaded catalogs. Each sound has its id, its name, the catalog it is taken from (the first
  loaded catalog with that id wins, as `LevelSettings.GlobalSoundMap` and the compiler decide), whether it is
  selected, the number of samples it names and how many of them the sample paths of the level hold. The selected sounds
  that no catalog holds are listed too, named by the engine catalog (`TrCatalog`), with no catalog. All the sounds are
  ordered by id, those missing from every catalog included.
- Filters: `name` (part of the name, any case), `catalog` (the index from `levelSettings.get`; out of range is bad
  input) and `selectedOnly`. It pages with `offset` and `limit` like the other lists (50 by default, 200 at most). The
  answer also gives the totals: sounds in catalogs, selected sounds, and selected sounds that no catalog holds.
- The rows come from `TombLib.Data/LevelData/Analysis/Sounds/LevelSounds.cs` (`LevelSounds.Of`, `LevelSounds.HasName`).
  The Sound Infos page of the level settings window now builds its rows from the same list
  (`LevelSettingsWindowViewModel.PopulateSoundInfoList`). The page should look the same as before.
- The sample folders are searched once per page, and only when the page holds a sound from a catalog. The window does
  the same once per refresh. For the MAIN.SFX games and for a sound with no samples, `samplesFound` is null
  (`WadSoundInfo.SampleCount` gives -1 there).

### `resources.reload` (Action, off by default in Auto, like `wads.*`)

- `kinds`: one or more of `wads`, `soundCatalogs`, `textures`. Every file of each kind is read again. The lists, their
  order and their paths do not change.
- It runs the code of the menu commands without their dialogs:
  - Reload all wads and Reload all sound catalogs moved out of `EditorActions` into
    `TombEditor/LevelResources/WadAndCatalogFiles.cs`. The menu passes a `GraphicalDialogHandler`; the agent passes null.
  - The textures use `LevelTextureFiles.ReloadAll`, the same call as Reload all textures.
- The answer gives:
  - the number of files of each kind that were read again;
  - each file that did not load, with its kind, index, stored and resolved path and the loader's error (at most 200,
    then a count);
  - the objects that have no model now, and the selected sounds that no catalog holds;
  - the fingerprint of the level settings that `wads.remove` and `soundCatalogs.remove` take.
- No undo step, as for the menu commands: only the content of the files is read again, and an undo could not bring
  back what the files held before. It refuses while the user has a resource change pending
  (`CommandResources.EnsureNoChangePending`), as the other resource commands do. An empty `kinds` is bad input.
- A texture whose file cannot be read, or that has no path, shows the unloaded placeholder after the reload
  (`LevelTexture.Reload`). A texture without a path gets no load error there, unlike a wad or a catalog, so `failed`
  lists every file without a path with its own error. The answer so reports every texture whose image was dropped.
- `ReloadedResource` is a new enum. `TombLib.LevelData.ReloadableResourceType` was not reused because it includes
  `ImportedGeometry`, and no Reload command of the editor covers imported geometry (`importedGeometry.*` loads models
  through its own commands).

### `view.selection` (Query)

- It reads what the user has selected and changes nothing. It gives:
  - the selected room (slot and name) and all the selected rooms;
  - the selected sectors as `area` (their bounds, as the sector commands take it) and, when they are not a whole
    rectangle, as `cells` (at most 256, then a count), with whether only diagonal halves were selected;
  - the selected object as an `ObjectSummary` with the fingerprint of its room's object list, which is the address
    the objects commands take;
  - or, for a Ctrl group, the summaries of its objects (at most 200);
  - whether the 3D view is showing (false on the 2D map).
- These are the shapes that `view.focus` takes and answers (`SectorRect`, `ObjectSummary`). It is not the same record
  as `FocusResult`: that one carries the camera, and `view.selection` moves no camera.
- It reads through `ISelection` of the editor from `EditorAccessor`. The mode is read from the editor in the same way
  as `view.focus` reads it. The injected mode and session services were not used, because the test rig builds them
  apart from the test editor.
- The agent instructions now say: use it when the user speaks of this room, these sectors or this object.

### The compile undo step (the scout's finding)

- The finding is correct. Before a compile, `EditorActions.PrepareSettingsForBuild` filled in what the level lacked
  and changed the live settings: the default sound catalog when there is none, the sounds when none are selected and
  auto-assign is on, the stock sample path, and the newer Tomb Engine executable layout. These values are saved in the
  prj2. `level.compile` and `level.play` made this change with no undo step.
- Fixed:
  - `PrepareSettingsForBuild` now takes the `LevelSettings` to fill in.
  - The agent compile (`LevelBuildServices.Prepare`) fills in a clone. Only when something was filled in, it applies
    the clone with `UpdateLevelSettingsWithUndo`, as one undo step of the run, which `edit.undo-own` takes back. When
    nothing was filled in, no step is made.
  - The lines of `prepared` in the answer say what was filled in.
  - Build level of the menu and the batch build still fill in the live settings in place, as before.
- Because the settings object can now be replaced before the compile, the fast mode of a `level.play` preview is set
  inside the compile run (`Run`, restored in `finally`), not around `Compile`. Otherwise the preview's fast mode would
  have been copied into the new settings. `level.play` launches with the settings after the compile and names that
  executable in its answer.
- The text of `level.compile`, `level.play`, the `prepared` field and `docs/first-level-walkthrough.md` say that the
  fill-in is one undo step. The game files that a compile writes are not part of the undo history.

### The answer shape of `level.play`

- `level.play` answers `{compile: <the level.compile answer>, started, executable, error}`. Since the `level.compile`
  answer has a `compile` field (its number), the path to that number is `compile.compile`. Renaming either field
  changes the pinned contract: the `AgentCommands.txt` golden of both commands, and
  `docs/first-level-walkthrough.md`, which reads the `level.compile` answer. Left as is.

## How it was verified (Linux)

- Full solution build (`dotnet build "Tomb Editor.slnx" -p:Platform=x64 --no-incremental`): 0 errors, 736 warnings.
  The only warning in a touched file is the CS8073 in `EditorActions.cs` that was already there at the base (its line
  moved).
- `TombLib.Tests` `LevelSoundsTests` (2 new tests): pass. They cover the first catalog winning, the selected sounds
  that no catalog holds and the name filter.
- `TombEditor.Core.Tests` Architecture: 16 pass. The ceiling of `EditorActions.cs: lines` was lowered from 4238 to
  4227, because the reload bodies moved out.
- `Tools/CloudSession/run-tests-linux.sh --new TombEditor.Tests`: the only new failures are the 4 new tests. They need
  WPF (`WindowsBase`) and were added to `linux-test-baseline.txt`.
- `AgentCommands.txt` was regenerated with the reference catalog of `TombEditorAgentReference`. With the same
  generator, the base golden came out byte for byte the same, so only the three new commands and the new text of
  `level.compile` and `level.play` changed.
- `docs/agents/tombeditor-commands.md` was regenerated; `dotnet run --project Tools/AgentReference -p:Platform=x64 --
  --check` passes for all four references.

## Review fixes

- The remark of `LevelBuildCommandContributor` said the compile fills in the settings without an undo step; it now
  says that the fill-in is one undo step of the run and that Build level of the menu makes none.
- The `textures` field of the `resources.reload` answer said a texture without a file is kept as it is. That was
  wrong (see above); the description and the `failed` list are fixed, and the reload test adds a texture without a
  path.
- The `moreCells` field of `view.selection` now says that the cells after the 256 are not listed and that each part
  of a split change needs the bounds of its own cells as its area (`SectorRect.ToRegion` refuses other bounds).
- `sounds.list` is named among the paged queries of the Bounded answers rule in `docs/agents.md`.
- The fast mode of a preview moved into `Run`; a new test plays a preview whose compile runs and replaces the settings,
  and checks that the fast mode is restored. The old assertion in the refusal test uses a compile that never starts.
- `AgentCommands.txt` was edited for the two changed descriptions only, and the reference was regenerated with
  `Tools/AgentReference`; `--check` passes. The new test is Windows only and is in `linux-test-baseline.txt`.

## Check on Windows

- New agent commands: `sounds.list`, `resources.reload` (off by default in Auto) and `view.selection`. What
  `level.compile` and `level.play` fill in the level settings is now one undo step.
- Reload all wads and Reload all sound catalogs moved into `WadAndCatalogFiles`. The sound list of the level settings
  window takes its rows from `LevelSounds` of TombLib.Data. Build level and the batch build fill in the settings as
  before.
- Run these new tests in `TombEditor.Tests` (Windows only):
  - `LevelDataCommandTests`: `TheSoundListNamesEachSoundWithItsCatalog_AndTheSelectedSoundsThatNoCatalogHolds` and
    `AReloadReadsTheFilesAgainWithoutAnUndoStep_AndListsTheFilesThatDidNotLoad`;
  - `NavigationCommandTests`:
    `TheSelectionIsReadWithoutChangingIt_TheSectorsAsAnAreaWithItsCells_AndAnObjectWithItsAddress`;
  - `LevelBuildCommandTests`: `WhatACompileFillsInTheLevelSettingsIsOneUndoStep_ThatTheUndoTakesBack` and
    `APreviewPlaySetsTheFastModeForItsCompileOnly_AlsoWhenTheCompileFillsInTheSettings`. They compile the fixture
    into a temporary folder. The compile may fail; the tests check only the undo step and that the fast mode of a
    preview is restored on the settings that the compile replaced.
- Run `LevelDataCommandTests`, `NavigationCommandTests`, `LevelBuildCommandTests` and `TombEditorAgentRulesTests` in
  full, because the committed `AgentCommands.txt` was regenerated on Linux. Also run `Agent/*`,
  `Undo/LevelSettingsUndoTests` and `Surfaces/*`.
- By hand in Tomb Editor (Debug):
  - Items > Reload all wads and Reload all sound catalogs, with a wad file renamed on the disk: the error dialog
    shows as before, and the item list follows.
  - The Sound Infos page of the level settings window: its filter, a selected sound that no catalog holds (its row
    reads "[ Not present in any of loaded catalogs ]") and the sample counts, all as before.
  - Build level on a level with no sound catalog: the default catalog is loaded and the message lists it, as before,
    with no undo step.
  - The batch build of a level.

## Left out

- `level.play` `compile.compile`: kept, see above. A later rename would update the golden, the reference and the
  walkthrough together.
- `resources.reload` does not cover imported geometry. Its models load through `importedGeometry.load`, and the editor
  has no Reload command for them.
- `sounds.list` does not list the sample file names of a sound or the other values of the catalog entry (volume,
  range, chance, pitch). It gives the counts only. Size S if wanted: an `entry` Query by id.
- Build level of the menu still fills in the settings with no undo step. It is a user command, and changing it was
  outside this item. Making it one step means one call of `UpdateLevelSettingsWithUndo` in `EditorActions.BuildLevel`
  and the batch builder. Size S, but it changes what the user sees in the undo list.
- None of the four new `TombEditor.Tests` tests has been run: they need WPF.

## Library candidates (IDEKit)

- None. The new code is specific to Tomb Editor (level settings, catalogs, the selection of the editor). Paging and
  fingerprints already come from the suite (`AnswerPage`, `QueryFingerprint`).
