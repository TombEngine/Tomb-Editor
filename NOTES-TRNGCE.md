# TRNGCE: TRNG Community Edition baseline

This item ports the TRNG-CE code baseline of the WinForms line (PR #1294) to the WPF line, together with the later upstream fix 2335e499c ("Fix TRNG-CE target", on the same upstream
feature branch `TRNGCE`). Five commits:

1. "Add TRNG Community Edition as a game version" (TombLib, Tomb Editor).
2. "Add the script profile of TRNG Community Edition" (scripting). Its commit message says "NG Center as the
   builder"; the builder is `ngScripter` (NG_Scripter.NET in process), and NG Center is the opt-in.
3. "Add TRNG Community Edition as a TombIDE engine" (TombIDE).
4. "Add the notes of the TRNG Community Edition baseline".
5. The review fixes, which port 2335e499c (see "Follow-up fix 2335e499c" below).

## What was built

### TombLib and Tomb Editor

- `TRVersion.Game.TRNGCE = 17`, between TRNG (16) and TombEngine (18). `Native()` maps it to TR4. The new
  extension `IsNG()` is true for TRNG and TRNGCE.
- Every `Game.TRNG` check was reviewed. Where the TRNG behavior also applies to CE, the check now uses `IsNG()`:
  - room 32-bit lighting and light packing;
  - NG conditions, NG parameters and triggers;
  - animated texture frames;
  - camera glide-out;
  - script ids and plugin trigger slots;
  - the level renderer;
  - the dialog view models (camera, replace object, trigger, room options, level settings, animated textures).
- `LevelSettingsWindowViewModel.IsTRNG` is now `IsNG`. `AnimatedTexturesWindowViewModel.IsTrng` is now `IsNg`.
- The two comparisons that relied on enum order are now explicit:
  - `EditorActions`: the `<= TRNG` compiler choice.
  - `ObjectServices`: the `>= TRNG` script id check.
- New `TombLib/TombLib/LevelData/Compilers/NgHeaderVersion.cs`: the TRNG version that the compiler writes into the
  NG header (the TOM and level version chunks), which the engine reads as a TRNG version.
  - CE always has the fixed version 1.3.0.7 (`NgHeaderVersion.Fixed`); `TRNGCE.dll` is not read, because CE numbers
    its own versions in another way.
  - TRNG reads it from `Tomb_NextGeneration.dll` as before (fallback 1.3.0.6).
  - Plugin triggers follow the header version (1.3.0.0 and later), so CE always supports plugins.
  - The classic compiler writes the TR4/NG level for CE as it does for TRNG.
- `TombLauncher`: `Tomb4ConvinienceImprovements.Do` takes the game version. The quick start patch stays for the
  non-NG TR4 engines, and closing the "Press CTRL" window (with the FLEP patch) stays for TRNG only. CE gets
  neither: the patch offsets are those of tomb4.exe with TRNG, and the window is the one of TRNG.
- Catalog code:
  - `TrCatalog.GetTombEngineSound` keys on `Native() == TR4`.
  - `GetVersionString` returns "TRNG Community Edition".
  - The catalog XML files under `TombLib/TombLib/Catalogs/` are unchanged.
- PRJ2 stores the enum value as a number. A round-trip test covers every version, including TRNGCE.
- The level settings game version picker lists `TRVersion.AllVersions`, so it shows CE without a change.
- Agent command descriptions list `trngce` (camelCase of the enum value):
  - `LevelFileArguments`;
  - `LevelSummary`;
  - the engine of `levelSettings` edit (`EditLevelSettingsArguments`);
  - the engine of the placeables list (`PlaceableListResult`);
  - the messages of the trigger, camera and object services.

### Scripting

- New profile `TombLib/TombLib.Scripting.Engines/Profiles/trngce.json`:
  - Iris script (`**/*.txt`, dialect `trng`) and Lua (`**/*.lua`) in the same script folder.
  - The `ngScripter` builder, triggered by `.txt` files only.
  - Required files Script.txt and English.txt.
  - The `trng` integration (level registration and rename) and the NG reference catalog.
- A `.lua` file opens in the Lua language with Lua autocomplete from the language server, without an engine API.
- New-file templates already work: `NewFileService` gives a new `.lua` file the Lua header.
- The NG Center options of the Scripting Studio (`OptionsService`) now follow the profile's builder (`ngScripter`)
  instead of the `trng` profile id. The studio's engine-branch allowlist in `NewProjectsArchitectureTests` is
  therefore empty.
- **Extension point for a CE Lua API.** Add an engine quirk for CE in `TombIDE.Core/Engines/EngineQuirkProvider.cs`
  that writes API stubs and a `.luarc.json` into the script folder, as `TombEngineQuirks` does with `TenApiStubs`.
  The Lua language server then picks up the API. `docs/scripting-studio.md` says the same.

### TombIDE

- New engine `trngce`, display name "TRNG Community Edition", in `TombIDE/TombIDE.Core/Engines/BuiltInEngines.cs`.
  - `ListOrder` 2, directly above TRNG; the later engines moved down by one.
  - Level format "TRNGCE", script profile `trngce`, the TR4 data file, release and log layout.
  - Plugins always on, in the same plugin layout as TRNG (shared `s_ngPlugins`). No FLEP.
  - The installed version is the `FileVersion` of `TRNGCE.dll`, as in 2335e499c.
- Detection:
  - `tomb4.exe` with `TRNGCE.dll` beside it is CE, also when `Tomb_NextGeneration.dll` is there too.
  - Data rule: `ExecutableRules.Extends` names the engine a rule extends. When both companion files are present,
    `EngineDetector` drops the engine that the other candidate extends.
  - The legacy `.trproj` game version "TRNGCE" maps to `trngce`; the trproj schema lists the engine id. The review
    asked to drop the legacy mapping, as no released TombIDE wrote that value. It stays: the shared test fixtures
    create every engine's project as a V1 `.trproj` and read it through this map, so without it no `trngce` fixture
    project could be created. It costs one line.
- No package ships:
  - `InstallLayout.DownloadedSeparately = true` for CE, and no `TRNGCE.zip` is in the repository.
  - `BundledPackageSource` skips such engines, and the remote source is not asked for them.
  - Until a package is installed with Install from File (a zip with an `engine.json` manifest, id `trngce`), the
    offer is `EngineAvailability.DownloadSeparately`.
  - The New Project page shows "Download separately" and a localized summary
    (`TombIDE.Shell.NewProject.Summary.DownloadSeparately`), and it cannot go to step two.
  - The agent `project.create` command refuses with a specific message.
- Localization, English: the CE tagline and About text, the state text and the summary text in
  `TombLib/TombLib.WPF/Resources/Localization/EN/TombIDE.json`.
- **Level badge placeholder:** `TombIDE/TombIDE/Resources/Badges/TRNGCE_LVL.png` is a copy of `TRNG_LVL.png`, the
  same bytes as the badge of PR #1294. A comment in `TombIDE.csproj` marks it as a placeholder. The owner's badge
  (SVG, rendered to the same size) replaces this file.
- The launcher icon is `Defaults/Game Icons/TRNG.ico` until CE has an icon of its own.
- Docs: `docs/tombide.md` (engine ids, `DownloadedSeparately`, `Extends`) and `docs/scripting-studio.md`.

## Follow-up fix 2335e499c

The upstream branch `TRNGCE` has a second commit after the baseline of PR #1294, "Fix TRNG-CE target" (2335e499c),
by another contributor. The first version of this item copied the baseline only; the review fixes port the
follow-up:

- The NG header of a CE level has the fixed version 1.3.0.7, with plugins always on; `DetectTRNGVersion` reads
  `Tomb_NextGeneration.dll` only, for TRNG (`NgHeaderVersion`, tested on Linux).
- The TombLauncher quick start patch and the closing of the "Press CTRL" window run for TRNG only.
- The installed version of CE is the `FileVersion` of `TRNGCE.dll`.

The rest of 2335e499c changes WinForms code that the WPF line no longer has (`Command.cs`, ProjectMaster, the
WinForms TombIDE forms, `FormAnimatedTextures`) or the wording of messages and of the catalog name ("TRNG-CE"). The
WPF line keeps "TRNG Community Edition" as the display name, which the TombIDE engine and the localization use too.

## What the CE maintainers must provide

- **The Lua API**: stubs plus a `.luarc.json`, shipped in the engine package or in TombIDE resources. TombIDE then
  needs a CE quirk like `TombEngineQuirks` (see the extension point above).
- **The file layout**: confirm that the Lua files live beside the Iris script files in the script folder, and which
  Lua files are required, if any. The profile has `**/*.lua` from the script root and requires only Script.txt and
  English.txt. Also confirm:
  - whether CE still ships `Tomb_NextGeneration.dll` beside `TRNGCE.dll` (detection handles both cases);
  - that the NG header version 1.3.0.7 is right for every CE build (upstream 2335e499c chose it), and that the
    `FileVersion` of `TRNGCE.dll` is the version to show;
  - whether CE needs a quick start helper of its own in Tomb Editor's launcher (it gets none now);
  - whether the NG Center/NG_Scripter build is right for CE.
- **Per-level Lua**: whether levels get Lua files, and how they are named and registered. Nothing is built for it:
  a new level only gets the TRNG script entries.
- **The preset download**: a `TRNGCE.zip` engine package with an `engine.json` manifest (id `trngce`) and a place to
  download it. Two ways to ship it:
  - Users install it with Install from File.
  - Or bundle it: drop `DownloadedSeparately` and add `Presets/TRNGCE.zip` to the templates.
- **The level badge**: an SVG that replaces `TombIDE/TombIDE/Resources/Badges/TRNGCE_LVL.png`.
- **A launcher icon**, if CE should not use `TRNG.ico`.

## Tests

### Ran on Linux

TombLib.Tests, filtered (33 of 33 passed after the review fixes):

- `TRVersionTests` (new);
- `NgHeaderVersionTests` (new: the fixed CE header version, TRNG reads its own, plugins from 1.3);
- `Prj2GameVersionTests` (new);
- the pathfinding goldens;
- the engine limits.

The 14 pathfinding goldens were regenerated with `TE_UPDATE_GOLDENS=1`. The changes are additions only, and each
TRNGCE section equals its TRNG section.

TombIDE.Core.Tests, the full suite: no failure outside `Tools/CloudSession/linux-test-baseline.txt` except the new
tests that need kernel32 (see the Windows list) and data rows of existing tests that fail with the same missing kernel32 but are not
in the baseline ("dropped above the first level" and the like, "sharing violation"); this item does not touch them. These pass:

- `EngineCatalogTests`;
- `EngineDetectionTests` (CE alone, and both DLLs);
- `EnginePackageTests`, including the new downloaded-separately offer test;
- `ImageSlotTests`, `LogCleanerTests`, `ProjectMigrationTests`, `EngineDescriptionTests`;
- the shared fixtures and the architecture tests.

TombLib.Scripting.Tests and TombIDE.Tests (full suites): no failure outside the baseline.

### Need Windows

- **The AgentCommands golden of TombEditor.Tests.** `Tests/TombEditor.Tests/Composition/Goldens/AgentCommands.txt`
  was edited by hand:
  - 23 enums gained `trngce`;
  - five descriptions were changed to match the code.

  Regenerate it with `TE_UPDATE_GOLDENS=1` on Windows and check that the diff is empty.
- **TombIDE.Core.Tests that stamp version resources (kernel32):**
  - `TrxVersionTests.TheCommunityEditionReadsTheFileVersionOfItsOwnLibrary_NotTheLibraryOfTrng` (the fixture stamps a
    different `ProductVersion`, so it guards the field);
  - `NewProjectTests.AnEngineThatIsDownloadedSeparatelySaysSoWhenItIsSelected_AndCannotGoToStepTwo`;
  - the fixture tests for the trngce rows, for example `TheReleaseRulesShipWhatTheReleaseFixturesExpect (trngce)`.
- **TombLib.Scripting.Tests that use Windows paths:**
  - `BuiltInScriptEngineProfilesTests.Trngce_OwnsTextFilesLikeTrngAndLuaFilesBesideThem`;
  - the `trngce` row of `OnlyTheIrisScriptEnginesHaveTheNgReferenceCatalog`.
- **TombIDE.ScriptingStudio.Tests (WPF):** the `trngce` row and the catalog test in `ScriptWorkspaceTests`.
- **TombIDE.Tests (WPF):**
  - `NewProjectViewTests`: seven engine rows;
  - `ProjectSessionScriptingSourceTests`.
- **Manual checks:**
  - The New Project page: CE above TRNG, the "Download separately" state and its summary. Then Install from File
    with a test package, and create a project.
  - The level settings game version picker in Tomb Editor lists "TRNG Community Edition".
  - Compile a level with CE: the NG header version is 1.3.0.7, no warning about a missing library, and plugin
    triggers are written.
  - Launch a CE level from Tomb Editor: no patch and no window is closed; TRNG still closes its "Press CTRL" window.
  - The Scripting Studio on a CE project: Iris autocomplete in Script.txt; Lua editing and plain Lua completion
    in a `.lua` file; ngScripter build on save; NG Center opt-in build.

## What was left out

- No `TRNGCE.zip` preset and no download URL, as the item asks.
- No CE Lua API, no `.luarc.json` and no per-level Lua.
- No real badge or launcher icon (placeholders, as above).
- `#nullable enable` was added to `Enumerations.cs`, which needed no other change. It was not added to the large
  legacy TombLib and Tomb Editor files that got one-line `IsNG()` changes (`WadMoveable.cs` alone gets six
  nullability warnings that would change its public API). This follows the earlier waves. The new files are
  nullable-enabled.

## Library candidates (IDEKit)

None.
