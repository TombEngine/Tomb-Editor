# Windows checks

Much of the WPF rewrite was built and tested on Linux ([linux-builds.md](linux-builds.md)), where every test that needs WPF,
GDI+, user32, kernel32, the Windows audio codecs or a real GPU is skipped or fails for that reason alone; those
failures are listed in `Tools/CloudSession/linux-test-baseline.txt`. This file lists what each piece of that work asks of a
Windows machine, newest work last. Runs 1 to 6 (`windows-report.md` to `windows-report-6.md`) went through it; what no run
covered is in one list, "Windows checks still open" of [open-work.md](open-work.md), so start there. The working notes
that the sections were taken from are deleted; git has them (`git ls-tree --name-only 9c3e4a14d` lists them, and
`git show 9c3e4a14d:<file>` prints one).

`EditorForwardingTests`, which older sections name, ended with the class that it tested. What it checked is in
`TombEditor.Core.Tests` and in `ViewMessagesTests`.

## How to run the checks

0. Install on a bare machine: Git for Windows and the .NET 10 SDK, x64 (`global.json`: 10.0.100 or a later 10.0
   feature band). The Vulkan tests need a GPU driver with Vulkan 1.1 and, for `TOMBEDITOR_VK_VALIDATION=1`, the
   Vulkan SDK (LunarG), whose `dxc` and `spirv-val` step 2 also uses. Visual Studio is not needed.
1. Build: `dotnet build "Tomb Editor.slnx" -c Debug -p:Platform=x64`, then a Release build.
2. Shaders: the `.spv` files of the shaders changed on Linux were compiled with glslang, not dxc. Rebuild them with
   `dotnet build -t:CompileShaders` in `TombLib/TombLib.Rendering.Graphics` and see whether the `.spv` files change.
3. Run every test project (`dotnet test` on each project under `Tests/`). A test is a failure to report unless the
   section below says its golden is written on Windows for the first time.
4. Goldens. Run with `TE_UPDATE_GOLDENS=1` only:
   - for the goldens below that are written on Windows for the first time (the `*.Windows.txt` and `*.windows.txt`
     files and the `WindowsGolden` category), and
   - for the goldens below that were edited by hand on Linux, after the test without the variable has shown the
     difference.
   Never regenerate a golden only because its test fails: report the difference instead.
5. Agent references: `dotnet run --project Tools/AgentReference -p:Platform=x64 -- --check`.
6. Start each app (Tomb Editor, WadTool, SoundTool, TombIDE) in Debug once and close it.
7. The checks marked "by hand" need a person. List them in the report for the owner.

## Run 3: what to check first

Run 2 tested `e696be283`. Every section from "WadTool wad sessions (WT-GOD-1)" down is new since then. Check in
this order, and report each item as passed, failed (with the message) or not run:

1. **TombIDE starts and closes** in Debug and Release (the run 2 blocker: the duplicate command ids; WIN3-A renamed
   the five shell ids). Then Tomb Editor, WadTool and SoundTool start and close.
2. **Tomb Editor closes with the window's close button after the command palette was opened** (SC_CLOSE, WIN3-A), and
   a window placed on a second monitor reopens there and fits (WIN3-B).
3. **Every test project**, as in step 3 above, against the sections below. The largest moves since run 2: the Editor
   object is a forwarding wrapper (P35-J1 to P35-M), Command.cs is retired and its classes renamed `Interactive*`
   (GF-07 to GF-10B), and WadTool's tool object and WadActions.cs are gone (WT-GOD-1 to WT-GOD-7). The characterization
   goldens must not change; report any that does.
4. **By hand, Tomb Editor**: the menus, toolbar buttons and hotkeys of each command family (a sample per menu is
   enough), the command palette, Undo and Redo after the portal window, Texture sounds and Bump maps (UNDO-GAPS), and
   a level build and play.
5. **By hand, WadTool**: open, save, Save As, a new wad, Change slot with nothing selected (it says so), "Save changes?
   Yes" then cancel the file prompt (the wad stays), copying objects between wads (taken slots, the same copy twice),
   and each editor window opening and accepting.
6. **Agents**: the new commands of AG-GAPS-4 and AG-GAPS-5 through their test hosts, and step 5 above.

## From wave 3 (before tonight)
- BuildingCommandTests, LevelBuildCommandTests, LookCommandTests, LocalizationKeyTests.
- AgentCommands golden (TombEditorAgentRulesTests): written on Linux; if it differs, TE_UPDATE_GOLDENS=1.

## Quick wins (P1.5)
- #821: add the Delete.map-object characterization case with TE_UPDATE_GOLDENS=1; run
  CommandEffectsTests, CommandEffectsThroughTheHostTests, UndoRoundTripTests (Delete, AddPortal, AddTrigger goldens unchanged).
- #484 stricter wall-portal rule: BlueprintCommandTests and the build.connect-rooms tests.
- #932 window placement on two monitors (WindowConfiguration); DialogCenteringTests.
- New Windows-only tests: NodeViewModelPlacementTests (2), FlybyCameraUndoTests, ProjectSectionTests OpenLog x2 +
  ALogThatCannotBeOpened, MeshEditorWindowViewModelTests.AddingAnImage...; SoundTool command/undo tables (sound.changeId).
- By hand: "Windows checks still open" of [open-work.md](open-work.md).

## TRNG Community Edition
- Regenerate the AgentCommands golden (edited by hand).
- TombIDE.Core.Tests kernel32 tests incl. TrxVersionTests CE test and NewProjectTests download-separately test.
- A compiled CE level's NG header says 1.3.0.7; launching CE neither patches memory nor closes a window.

## Wave 4b (AG-24, AG-50, AG-51, AG-52)
- TombEditorAgentRulesTests, esp. the golden (rewritten on Linux from AG-51's composition).
- rules.guide with a section; LevelGuide.Read localization keys.
- AgentUndoTests and edit.undo-own over the bridge (agent.undo was renamed).
- The three TheReferenceDescribesTheCommandsAsTheProgramDoes tests;
  `dotnet run --project Tools/AgentReference -p:Platform=x64 -- --check` reports all four current.
- The four end-to-end tests (TombEditor, WadTool, SoundTool, Studio); start Tomb Editor by hand: bridge starts/stops with the window.
- The full walkthrough test must produce FirstLevel.ten.
- Read docs/agents/connect-an-agent.md against the real menus.

## Wave 4a (AG-03W, AG-26, AG-28, AG-62)
- Batch tests of Tomb Editor, WadTool, SoundTool (LegacyUndoBridgeBatchTests etc.), TombEditorAgentRulesTests.
- New Windows-only tests: the batch tests (7 Tomb Editor, 1 WadTool, 1 SoundTool), PathfindingQueryTests (7),
  AgentSessionQueryTests (3), UndoStepChangesTests (2).
- TombEditorAgentRulesTests: the golden (pinned on Linux), AgentUndo, LegacyUndoBridge, UndoBridgeHost tests.
- FirstLevelWalkthroughTests (level.playability answer was written by hand from the schema), LevelBuildCommandTests
  (fixture now has five findings), TheReferenceDescribesTheCommandsAsTheProgramDoes for 3 tools.
- By hand: run_batch in each tool (one question, one "Agent: <title>" undo step); edit.session-summary lists a batch
  as one run_batch step.
- Renames made during integration (agent ids may not start with the reserved agent. prefix): agent.undo ->
  edit.undo-own (AG-51), agent.summary -> edit.session-summary.

## P2 goldens (TL-11..TL-17)
- Run Prj2GoldenTests and Wad2GoldenTests (generated on Linux; should be platform independent).
- Generate the Windows-only goldens once with TE_UPDATE_GOLDENS=1 and commit: Imaging Platform.Windows.txt and
  Embedded.Windows.txt (GDI+), and the 27 *.windows.txt compiled-level goldens of TL-14-15.
- Confirm room colors of the spot-light room (Math.Cos/Sin) and PngWriter bytes (runtime zlib).
- CommandEffectsTests unchanged after the FixtureLevel overload.

## P1 final review fixes (merged at 21a900b66)
- Run `TombEditor.Tests` on Windows: the fixers hand-edited `Composition/Goldens/AgentCommands.txt` (paging shape `offset`/`limit`/`total`/`remaining`; `lights.move` now takes `toX`/`toY`/`toZ`; paged `portals/triggers/lights/volumes.list`; `level.summary` caps wads and catalogs at 200). On Linux I checked that every description in the golden matches the regenerated reference, but the golden test itself needs WPF.
- Agent settings UI: the "unavailable" InfoBar and the menu IsEnabled bindings for the agent switch were removed (AgentTool.IsAvailable is gone). Open the agent settings in WadTool, SoundTool and TombIDE's AI agents page and check nothing looks broken.
- Approval prompts: with two tools' agents asking at once, the second question now waits until the first box is closed (one box per process).
- TombIDE Scripting Studio bridge: if it failed to start, it retries when the main window is focused again.
- Agent file paths: `textures.load`, `importedGeometry.load`, `wads.add` and `soundCatalogs.add` refuse `C:tex.png` and `\tex.png`; a path relative to the saved level's folder still works.
- WadTool agent save/open now go through the shared path checks (`.wad2` extension and same-file checks).
- Slope rule: `SectorSurface.IsSlide` is now shared by the editor's slope tint and slide arrows and by the agent analysis. Look at a few slopes in the 3D view (2+2 compound tilts should not show as slides; one diagonal-step case now does).

## P2 cleanup and image decoding, P3 selection slice (merged at 8d05dcd5e)
- **Image decoding (most important):** write `Platform.Windows.txt` / `Embedded.Windows.txt` with `TE_UPDATE_GOLDENS=1` once at `275b9e3de` (old GDI+ decoding) and once at the tip, and diff them; look at 32-bit BMP alpha, 16-bit and gray+alpha PNG, GIF transparency, JPEG (Skia vs GDI+). Then load level textures in every format (PNG with/without gAMA, TGA 24/32/RLE, BMP, JPEG, GIF, PSD flat/alpha/layered, DDS, WMF) in Tomb Editor, a mesh texture in WadTool, and pictures on the TombIDE Game page.
- **TombEngine compile with Compress textures off:** opaque atlases are now RGB PNGs (were RGBA); check the engine loads them.
- **Taskbar progress** during a Tomb Editor compile (now Toolkit handles): progress shows and clears; with the app in the background the button flashes until brought forward (it used to flash once: owner decision pending).
- **Message boxes** Yes/No/Cancel and Abort/Retry/Ignore still return the right button with the same default (dialog enums now Toolkit's).
- **Folder pickers:** level settings in Tomb Editor and SoundTool's folder picker.
- **Selection (P3-S1):** select sectors, Ctrl-click and click objects then raise/lower with keys (target follows the last selection); mode switch with "Discard selection on mode switch" on/off; New/Open a level with sectors selected (no stale status bar, sector panel or trigger list); undo/redo room structure edits that restore a selection. Run `EditorForwardingTests`, `Surfaces/*`, `Controls/Panel3D/LevelViewportTests`.
- **Debug start-up:** `ValidateScopes` is on; a root resolution of a scoped service now throws, so start the Debug build of each app once.

## TL-03 relocations and P3 selection mask phase 1 (merged at e94866190)
- TL-03: Tomb Editor auto-reload of textures, wads, imported geometry and the configuration file (watchers moved to TombEditor/FileWatching); TombIDE: create a TombEngine project and run a batch build; the old-install offer and first-start migration (user data helpers moved to TombLib/UserData). Owner choice: rename the UserData namespace from TombLib.Utils to TombLib.UserData (~35 files)?
- P3-S2: selection behaves exactly as before for rectangles. Run TombEditorAgentRulesTests (the AgentCommands golden was regenerated: sector edit answers now carry Room/Area/Cells descriptions) and SectorGroupTests (the Cells test). Copy refuses a non-rectangular selection (none can be made by a gesture yet).
- Shaders: no dxc on Linux. Lanes that change shaders rebuild only those .spv with glslang for Lavapipe tests; rebuild them with dxc on Windows (`dotnet build -t:CompileShaders` in TombLib.Rendering.Graphics) before a beta and compare visuals.

## TL-20/21 seams and P3 selection mask phase 2 (merged at 8495a4904)
- TL-20/21: write the G8 imported-geometry Windows goldens and G7 `Embedded.Windows.txt` with `TE_UPDATE_GOLDENS=1`; SMOKE imported geometry in Tomb Editor (add, move, render, pick, relight, compile; geometry browser preview; WadTool unaffected). Level defaults (font, sky, TR5 extra pages) now decode through ImageC instead of GDI+: check a compiled level's font/sky look the same.
- P3-S3: **rebuild RoomGeometry.vs.spv/.ps.spv with dxc** (glslang-built now; all Lavapipe render tests pass with them). Try the gestures: 2D grid Ctrl+click toggles a sector, Ctrl+drag adds, Ctrl+Shift+drag removes; 3D Ctrl+Shift click/drag toggles/adds/removes. Portal Digger and Face Edit Group keep Ctrl+Shift inside the selection. Check the mask renders in 3D and 2D. Shape tools on a shape: smooth moves the whole shape, ignores the arrow.
- Owner to confirm (P3-S3, recommendations taken): Ctrl+Shift at press always means multi-select for sector tools (precise Floor2 drag now needs the modifiers pressed after the drag starts); Ctrl+Shift click with Brush/Pencil/Fill paints like a plain click (used to rotate); exact modifiers end Alt+Ctrl/Alt+Shift split flips and Shift+Ctrl rotate; 2D grid fills shapes only (rectangles keep outline); >256 rectangles shows a toast.

## TombLib.Data split and selection arrows (merged at e6d5be928)
- TL-22-24: TombLib.Data is a new net10.0 project (338 files moved, every rename 100%). On Windows: all tests including the new TombLib.Data.Tests CI step; a Release build with the output check (same 1845 files plus TombLib.Data.dll/.pdb/.deps.json) and the Pack-Suite required-files check; smoke the four apps (JPEG/GIF textures, classic and TombEngine compiles, level settings defaults, WadTool FLAC playback). The new Linux workflow `.github/workflows/tomblib-data-tests.yml` has not run on GitHub yet. Docs: `docs/tomblib.md`.
- P3-S4: selection arrows on split sectors, 5.3a by default. Owner picks 5.3a or 5.3 from the contact sheet (switch: `LevelRenderer.SplitArrowFit`). Rebuild RoomGeometry .spv with dxc. Check in Geometry mode on split sectors.
- Note from the contact sheet: in today's code, edge arrows never move a diagonal-split sector's halves, so all edge arrows show a cross there (unchanged behaviour, made visible). The open half of a diagonal wall under a corner arrow shows plain fill (the design disagreed with itself; one line to change).

## Compiler sharing step 3 and P3 half selection (merged at f69b44b98) - P3 COMPLETE
- CS-3: floor data and collision now share one `RoomSectorShape` (Compilers/Collision); G4/G5, pathfinding and new TombEngine collision goldens byte-identical on Linux. On Windows: the WindowsGolden tests, the new collision golden (written on Linux; check the same bits on x64 Windows), `TransformedRoomsFloorDataTests`.
- Owner decisions from CS-3 (disagreements kept, not fixed): (1) the classic compiler reads the split direction from heights rounded to clicks, so with non-whole-click heights it can split along the other diagonal than the editor draws; (2) in both compilers the ghost block does not change the split direction; (3) full walls next to portals: classic and TombEngine choose the neighbour portal differently.
- P3-S5: **regenerate the hand-edited goldens with `TE_UPDATE_GOLDENS=1` on a QWERTY machine** (CommandCatalog.txt, hotkey fixtures, KeyBindings defaults, Commands/WidenHalfSelection.txt) and run Characterization/*, KeyBindings/*, HotkeyMigrationTests, TombEditorAgentRulesTests, TombEditorAgentReferenceTests, SectorGroupTests. Rebuild RoomGeometry .spv with dxc. By hand: click each half of the four splits (floor and ceiling) and a diagonal wall; a small drag in a split sector selects it whole; Ctrl+Shift click adds/removes halves; Q/A/W/S on a selected half; drag tool on a selected flat half and on a sloped half; edge/corner arrows act on whole sectors and show them whole; texture fill and group texturing of a half; Edit > Widen half selection; with the option off every click selects whole sectors.

## Compiler sharing steps 4 and 5 (merged at 521e67994)
- CS-4: room vertex merge shared (Compilers/Geometry). **PR #1210 was NOT ported**: its edge test misses portal vertices one unit off the shared plane (every negative-side wall portal and every ceiling portal); on the Shading level all 28 shared vertices at the Hall/Side portal got different colours under the PR. A new PortalShadeMatchTests fails with the PR applied. Worth a comment on #1210 upstream (owner's call). Portal shading stays per engine.
- On Windows: run RoomVertexGoldenTests (exact float bits written on Linux; spot/sun lighting goes through Math.Cos/Sin, so the last bits may differ: compare at base 521e67994^ first, regenerate with TE_UPDATE_GOLDENS=1 if the base fails the same way); WindowsGolden tests; status bar vertex/face counts.
- CS-5: texture/sprite packing lookups and SpriteAllocator shared (Compilers/TexturePacking). On Windows: write Tr4UvRotate.packing.pages.Windows.txt with TE_UPDATE_GOLDENS=1, run WindowsGolden compile tests, compile a real level by hand.
- Owner decisions (disagreements kept, not fixed): TEN animation lookup sums squared corner distances (a quad 2 px off on both axes is an animation in classic but not in TEN); TEN skips the out-of-bounds checks for areas; TEN never remaps wad textures onto animations (its TextureSimilar copy is unused); TEN portal shading keys float positions by truncated integers; TEN padding pixel left empty. Each is a candidate fix with its own golden change.

## Compiler sharing step 6 and the notifications service
- Compile driver: the sound sources, cameras, flyby cameras, sinks and trigger
  parameters are shared between the classic and TombEngine compilers. Run the `WindowsGolden` tests (they cover
  `Ng.cs`, which now reads the camera tables), `CompiledObjectTablesGoldenTests` (written on Linux; if it fails, run
  it at the base commit first) and `TransformedRoomsFloorDataTests`. By hand: compile a TR4, a TRNG and a TombEngine
  level with cameras, sinks, flyby sequences and sound sources in flip rooms, and play the camera triggers.
- Notifications: run `EditorForwardingTests`,
  `KeyBindings/TombEditorKeysStartTests`, `Surfaces/*`, `Undo/*`, `Composition/*` and `Characterization/*`. By hand:
  toasts (paste with an empty clipboard, Copy Script ID, the fly mode hint, the Room Properties "applied" toast), the
  switch to the 2D map clears the toast, a broken key bindings file shows a warning at start, Help > Check for Updates.

## Detached halves geometry and the smart raise
- Geometry of detached halves: the compile goldens must stay byte-identical (no compiler changed);
  run the WPF part of `TombEditor.Tests`. By hand: open levels with diagonal steps and diagonal walls, with the
  slide-direction and illegal-slope overlays on; nothing should look different. No shader changed.
- Smart raise: the goldens `RaiseQA1Click`, `RaiseQA4Click`,
  `LowerQA1Click`, `LowerQA4Click`, `Redo.after-undo` and `Undo.after-edit` were produced on Linux by hand. Run
  `CommandEffectsTests`, `CommandEffectsThroughTheHostTests`, `UndoRoundTripTests` and `SectorGroupTests` (including
  `TheRaiseKeyMovesTheConnectedStepHalvesOfTheSelectionInOneStep_OnlyWithTheOptionOn`). If a golden differs only in its
  geometry hash, regenerate it with `TE_UPDATE_GOLDENS=1` and check that its sector lines are the same. By hand: the
  new option in Options > 3D window, on by default; a 3x3 sunken area with diagonal steps at its corners and a diagonal
  wall at its edge, raised with Q/A, W/S and the Drag tool: the step halves follow, nothing tears, one Ctrl+Z per key
  press; with the option off the old behaviour.

## Ratchet tests and the exit of the Tomb Editor container
Tools on a fresh Windows machine: Git, and the .NET 10 SDK x64 (global.json asks for 10.0.100 with latestFeature roll
forward; the Windows Desktop runtime comes with the SDK). The test projects need no GPU, but starting Tomb Editor
(the start, palette and exit checks below) needs a GPU driver with Vulkan 1.1 or newer: the current driver of the
laptop's integrated or discrete GPU. Check it with `vulkaninfo`, or by seeing that the 3D view draws.

- Run `Tests/TombEditor.Tests` `Composition/TombEditorCompositionTests` (two new tests: the program's services pass
  `ValidateOnBuild` + `ValidateScopes`; the exit stops a running agent bridge and closes the level session), then the
  whole project (the composition is reshaped: `Composition/*`, `KeyBindings/*`, `Surfaces/*`, `Agent/*`,
  `Characterization/*` including the `CommandCatalog.txt` golden, which must not change).
- Run `Tests/TombIDE.ScriptingStudio.Tests` `Workbench/RootExitTests` (now only the two named-layout tests) and
  `Tests/TombLib.Workbench.Tests` `DependencyInjection/ServiceProviderExitTests`.
- Start the Debug build of Tomb Editor: it must start (a registration whose constructor dependency is missing now throws
  at start). Open the command palette (the box at the right end of the menu row) at least once, turn the agent bridge
  on in Tools, then close the editor: it must exit promptly with no error box, and the log must end with "Tomb Editor has
  exited cleanly." with no "did not end in time" or "failed to end at exit" warning before it. The agent instance list
  beside the agent settings file must no longer list the closed window.
- Start a second instance with a .prj2 file while one runs (hand-over), and a batch build (a batch list `.xml` as the
  first argument): both exit as before (the batch run keeps its exit code).
- TombIDE: close it with a project and a script open; the named layouts are written as before (the exit helper moved).

## Room and object selection and the other picks
- Selection and picks in the level session: run `EditorForwardingTests` (7 new
  methods, written on Linux and never run). Run `Characterization/*`, `CommandEffectsTests`,
  `CommandEffectsThroughTheHostTests` and `UndoRoundTripTests`: the event order of every golden must be unchanged
  (`NewLevel`, `NewRoom*`, `DeleteRooms.*`, `Delete.object-*`, `SelectPreviousRoom`, `BookmarkObject`, `LocateItem`);
  a difference is a bug to report, not a golden to regenerate. Run `Surfaces/*`, `RoomStructureUndo/*`, `Undo/*`,
  `KeyBindings/TombEditorKeysStartTests`, `Composition/*` and `Controls/Panel3D/LevelViewportTests` (Vulkan).
- By hand: select rooms with sectors selected (status bar, trigger list, sector panel show no stale area); delete the
  selected object and an item of a Ctrl-click group; bookmark an object, delete it, "Select bookmarked object"; New
  and Open level with an object, a texture, a chosen item and a bookmark set (panels show the new level, no
  exception); undo/redo a room deletion; Alt-click an item; place a light after picking a palette color (it takes the color); pick a
  palette cell, New/Open level, place a light (it takes the color of the cell the palette panel shows selected); New
  level with a light placement armed (cursor resets, no exception).

## Compiling detached diagonal halves
- Compilers: a bare machine needs git and the .NET SDK of `global.json` (10.0.100
  or a later 10.0 feature band). Run the `WindowsGolden` tests of `TombLib.Tests`: the new `DetachedHalves` compile
  level gets its Windows goldens written for the first time (`TE_UPDATE_GOLDENS=1`), every other row must stay as it
  is. `TombEngineCollisionGoldenTests` and `RoomVertexGoldenTests` for `DetachedHalves` were written on Linux; if they
  differ, compare another level at the base commit first. Run `TransformedRoomsFloorDataTests` of `TombEditor.Tests`.
- In a game (no UI makes a detached half yet; use a test level): TR4/TRNG, a detached step with the same step at both
  ends and a twisted one (warning, average step), a diagonal wall with a tilted floor half; TR2, the warning and the
  tilt; TombEngine, both halves collide where drawn, Lara's deflection off a twisted step, enemies near a detached half
  (pathfinding reads it as the flat step at its apex); a floor portal through tilted open halves of stacked diagonal
  walls keeps both rooms visible.

## Editing the diagonal halves (UX)
- Goldens: `CommandCatalog.txt`, the hotkey fixtures `default.*.expected.txt`,
  the KeyBindings `defaults.*.txt` and `AgentCommands.txt` were edited on Linux for the four new commands
  `DetachFloorHalves`, `DetachCeilingHalves`, `JoinFloorHalves`, `JoinCeilingHalves` and the new agent commands
  `geometry.detach-halves` and `geometry.join-halves`. The characterization goldens `Commands/DetachFloorHalves.txt`,
  `Commands/DetachCeilingHalves.txt`, `Commands/JoinFloorHalves.txt` and `Commands/JoinCeilingHalves.txt` do not exist
  yet: write them with `TE_UPDATE_GOLDENS=1` on a QWERTY machine and review them (the detach goldens list the step
  heights of every sector of the fixture area; the join goldens show the refusal toast, as the fixture has no detached
  halves). Then run `Characterization/*`, `KeyBindings/*`, `HotkeyMigrationTests`, `TombEditorAgentRulesTests`,
  `TombEditorAgentReferenceTests`, `SectorGroupTests`, `FirstLevelWalkthroughTests` and `UndoRoundTripTests`; no other
  golden should change. No shader changed. `SectorGroupTests` now counts 70 Geometry commands, lists the two new cores
  in its table, runs `geometry.detach-halves` with the other cores and against `DetachFloorHalves` and
  `DetachCeilingHalves`, and has three new tests: a detach over an area that is partly under the ceiling portal of the
  hall (only the plain sectors change, one undo step; under the portal alone it is refused), a detach then join (one
  undo step each, every step half flat again, a second join refused) and a raise refused because its arrow names no
  corner of the half that moves. The sentence on that refusal in the `geometry.raise` description was added by hand to
  `TombEditor.json` and `docs/agents/tombeditor-commands.md`: regenerate the reference with Tools/AgentReference and
  check that it matches.
- By hand, on the four splits of a floor and of a ceiling and on a diagonal wall:
  - a click inside a selected half steps through its two edges and its diagonal, Ctrl+click through its three corners;
    a whole sector keeps the four edges and four corners; the arrow tiles match the contact sheet;
  - with an edge, corner or diagonal arrow, Q/A (W/S) move the main half's corners and Y/H (U/J) the step half's; the
    step half detaches on its first per-corner edit; the halves can cross but do not pass each other at both ends; cyan boxes (raise keys) and blue boxes
    (keys for the other half) mark the points that move, and a blue outline shows each step half;
  - a corner arrow at the corner of the other half shows the hint "nothing to move" and changes nothing (no undo step);
  - Y/H/U/J with an edge, corner or diagonal arrow on a sector with no split show the same hint; with the whole face
    they still do nothing but record an empty undo step, as before (`RaiseYH1Click`);
  - Transform menu and the 3D context menu: Detach / Join diagonal floor (ceiling) halves; detach keeps the look exactly
    (textures included) on a sloped plain sector and on a split sector; with a corner arrow the step half of a plain
    sector is the triangle at that corner; join flattens the step half at its apex; each is one Ctrl+Z;
  - the 2D map tints the detached floor step halves and outlines the detached ceiling step halves;
  - setting, rotating or removing a split (floor, ceiling, diagonal wall, Set floor/ceiling/wall) never leaves an old
    detached step half behind;
  - the Drag tool on a selected half with an edge or corner arrow moves that half's corners.

## Floor and ceiling portal planes keep their height
- CF-PP: compiler fix, no golden changed on Linux. Run the `WindowsGolden` tests
  of `TombLib.Tests`; they must be unchanged (no corpus level has a portal the fix changes), do not regenerate them.
  Run `FloorCeilingPortalPlaneTests`. By hand: a floor portal with a two-click step inside the opening (matching
  ceiling below), compiled for TR4 and TombEngine; look through it from above and below with the camera between the
  two heights: the room beyond is drawn whole, no flicker or cut-off. Then make that TombEngine floor portal a classic
  mirror and stand Lara on it: she is reflected once, not once per height.

## Textures commands in the Texturing group
- The Textures commands in the Texturing command group: run
  `Composition/TexturingCommandTests` (a new claim test), `Composition/CommandGroupSeamTests`,
  `Composition/InteractiveCommandHostTests`, `Characterization/CommandCatalogTests` (`CommandCatalog.txt`
  unchanged), `CommandEffectsTests` and `CommandEffectsThroughTheHostTests` (the Textures goldens unchanged; 17 new
  host cases of the claimed ids), `UndoRoundTripTests`, `UndoRoundTripThroughTheHostTests`,
  `DialogSkippedCommandTests` (`DialogSkips.txt` unchanged), `Undo/ResourceUndoTests`, `Undo/ClearAllTexturesUndoTests`,
  `Undo/SilentRoomPropertyWriterUndoTests`, `Undo/LevelSettingsUndoTests`, `Undo/PortalPropertyUndoTests`, `Surfaces/*`
  and `KeyBindings/*`. A golden difference is a bug to report, not a golden to regenerate.
- By hand, Face Edit mode: the keys of the selected texture (Shift+1 blend cycle, Shift+2 double-sided, Shift+3
  invisible, rotate and mirror, the tile selection size key), Ctrl+Alt+T/V/W; the Textures menu (add with a broken
  file, remove all and unload all with undo, reload, convert to PNG over an existing PNG, remap, search, animation
  ranges, clear in room and in level with undo); the texture panel's tile size and delete button, a click on the empty
  texture map, an image file dropped on the window; the Fill, Group, Brush, Pencil and Grid paint tools with the UV
  fixer on and off, the double-sided toast, the automatic skybox on the invisible texture, the drag tool on a wall;
  the toolbar's portal opacity buttons on a selected portal.

## Tomb Editor settings on the workbench settings (slice H part 1)
- The settings live in `TombEditorSettings.json` and `TombEditorState.json`
  beside the old `TombEditorConfiguration.xml`, which is imported once (`LegacyImport.txt` records it) and never written.
- Import of a real user's `TombEditorConfiguration.xml`: copy one from an old install (changed layout, colours, window
  places, a non-default theme) into `%AppData%\TombEditor\TombEditor\`, delete the two JSON files and
  `LegacyImport.txt`, start: Options shows the old values, windows open where they were, layout, toolboxes and theme
  are kept, the XML file's hash is unchanged, the start log lists any skipped value; a second start imports nothing.
- Start-up with no old file and no settings: defaults, no error, `LegacyImport.txt` written.
- Options dialog unchanged: change options on each page, OK, they apply at once; after closing, the JSON holds them
  and a restart shows them.
- Watcher reload: edit `editor.undoDepth` or a `viewColors.*` value in `TombEditorSettings.json` while the editor
  runs; it applies within a second or two, and a save that changes several colours raises one configuration change
  (one redraw), not one per colour. The theme picker saves `theme.colorTheme`; recent files reach
  `state.recentLevelFiles` at exit.
- Run `Tests/TombEditor.Tests/Settings/ConfigurationSettingsTests`, `ColorThemeMigrationTests` and `KeyBindings/*`.
- Run `Characterization/CommandEffectsTests` with `TE_UPDATE_GOLDENS=1`: the goldens must not change (the ` save=False`
  suffix of `ConfigurationChangedEvent` lines was removed by a mechanical replace on Linux).

## Arrows on split halves, placed where they act
- Shaders: rebuild with dxc (`dotnet build -t:CompileShaders` in
  `TombLib/TombLib.Rendering.Graphics`); only `RoomGeometry.ps.spv` should change against the glslang build committed
  on Linux; commit the dxc output.
- Run `TombEditor.Core.Tests`: `SplitArrowRenderingTests` with `TOMBEDITOR_VK_VALIDATION=1` on a real GPU, and
  `SplitArrowPicturesTests`.
- By hand (the placed, unstretched fit is the default): geometry mode, diagonal steps and diagonal walls on floor and
  ceiling, every arrow: each half shows its picture 0.4 of the sector wide where 5.3b of [selection-mask.md](selection-mask.md) says,
  nothing is cut at the diagonal, and a corner arrow at the half's own corner points at its marker box without
  covering it. Arrows on plain (unsplit) sectors look exactly as before.

## One empty state for the "click here to load" panels
- Tests: `TombLibWpfViewTests.ATextureMapWithoutItsTexture_ShowsTheSharedEmptyState_AndAClickOnItReachesTheMap`
  (new), `TombLibWpfViewTests.TheWadTreeViewWithoutAWad_ShowsAnEmptyState_AndAFailedSearchFlashesTheStatusError` (new
  text), `EditorViewsThemeTests`, `TombLibWpfViewTests.EveryDialogViewAndControlOfTheLibraryLoadsItsXaml`,
  `LocalizationKeyTests`, and the DarkUI.WPF scans (`SpacingRatchetTests`, the host allow-lists).
- By hand, in the Dark and Light themes, on a new level: the texture panel, the item browser, the imported geometry
  browser and the Content Browser show a muted, centered, wrapped hint with no button face and the hand cursor over the
  whole panel; a click opens the same dialog as before.
- A level with missing texture, wad and imported geometry files: the texture panel and both browsers show "File 'x'
  was not found.", "Click here to choose a replacement." and the path; a click opens the replace dialog.
- The texture dialogs (Footstep sounds, Bump maps, Texture remap, Texture preview, Animated textures) with no texture
  show the same hint; with a texture the hint is gone and selection, panning and zooming work as before.
- WadTool: the source and destination wad trees with no wad show "Click here to load a WAD file." with the hand cursor
  and open the file dialog on a click; the mesh editor texture map is unchanged.

## Fixes of the first Windows run: Tomb Editor and TombLib
(Items 1 to 6 and 13 to 15 of `docs/windows-report.md`.)
- TombEditor.Tests, failures of the report that must pass now: `TombEditorAgentRulesTests` (strict dialogs, the two
  selection tests, and the golden `AgentCommands.txt`, whose `textures.apply`, `textures.clear`, `textures.copy-room`
  and `animatedSets.add` lines were written on Linux from the reference catalog), `TexturingCommandTests.ApplyTextures...`,
  the `TheCore...EnglishText(s)_AndTheGroupClaimsNoLegacyCommand` tests of the Seam, Pathfinding, TextView, Blueprint,
  LightingAssistant and Playability groups, `TombEditorAgentEndToEndTests`, `FirstLevelWalkthroughTests`, the two
  `LevelDataCommandTests` of the report, `TombEditorAgentReferenceTests.TheReferenceDescribesTheCommandsAsTheProgramDoes`.
- New Windows-only test `Undo/TriggerAddUndoTests` (an added trigger can be redone); run `Undo/*`, `RoomStructureUndo/*`,
  `UndoRoundTripTests` and `UndoRoundTripThroughTheHostTests` (no golden changes).
- #821: run `CommandEffectsTests` with `TE_UPDATE_GOLDENS=1` once to write `Commands/Delete.map-object.txt` (the light
  of the hall is deleted, no room), review and commit it, then `CommandEffectsTests`, `CommandEffectsThroughTheHostTests`
  and `ThereAreNoGoldensOfCommandsThatAreNotRun` without the variable.
- TombLib.Data.Tests: the PngWriter tests (the compressed bytes have no golden any more: they are compared with what the
  runtime compresses on the machine of the test) and `TombLibDataReferenceTests` pass without the variable.
- TombLib.Tests: the 13 rows of `TombEngineCompiledOutputGoldenTests.TheCompiledSectionsAreWhatTheGoldenSays` pass (the
  Lua property script ends its lines with LF on every platform now). After `claude/windows-checks` is merged, write the
  `*.tombengine.windows.txt` goldens again with `TE_UPDATE_GOLDENS=1` (compiled file size and checksum change); the
  `*.classic.windows.txt` goldens must not change.
- TombLib.Scripting.Tests `WorkbenchArchitectureTests`; `Tools/AgentReference -- --check` reports all four current.
- By hand: add a trigger with the dialog, Ctrl+Z, Ctrl+Y brings it back (two triggers on one sector keep their order);
  in the 2D map, Delete on a light picked in Objects in room deletes the light, not the room; the palette categories of
  the seams, pathfinding, text view, blueprint, lighting assistant, playability and level guide commands are as before;
  a TombEngine level with Lua properties compiled on Windows runs with its properties.

## The tool failures of the first Windows run and the display scale
Run at a display scale of 125 percent, then once at 100 percent.
- DPI: every WPF test project now makes its process DPI-unaware when the test assembly loads
  (`Tests/Shared/UnscaledWpfTestProcess.cs`). Run DarkUI.WPF.Tests `TemplatePixelTests.TheHost_RendersAt96Dpi` first,
  then the pixel and size tests that failed at 125 percent: DarkUI.WPF.Tests (the whole project), TombEditor.Tests
  `EditorViewsThemeTests`, TombIDE.Tests `ShellViewsTests`, `StartPageViewTests`, `ButtonOutlineTests`, WadTool.Tests
  `ToolBarSeparatorTests`, TombIDE.ScriptingStudio.Tests `ArgumentHintSlideTests`, `FindInFilesViewLayoutTests`,
  `TextRenderingPageTests`, `ExplorerEditBoxTests`, and the dialog placement tests on two monitors.
- DarkUI.WPF.Tests `TokenConsumersTests` (the `Color_Text_Warning` reader was added by hand; if it fails, regenerate
  with `DARKUI_REGENERATE=1` and commit).
- SoundTool.Tests `MainWindowStyleTests`; WadTool.Tests `WadToolWindowBindingTests`, `WadToolCommandTests`,
  `WadToolUndoTests`, `WadToolAgentSwitchTests`.
- TombIDE.Core.Tests `AgentRelayStartupTests` and `ProjectCreationTests.TheShippedPackagesInstallAProjectThatOpens`
  (all rows, virus scanner on, twice); TombIDE.Tests `NewProjectViewTests`.
- TombIDE.ScriptingStudio.Tests `MenuAccessKeyTests`, `StepOrderTests`, `FlushGuardTests`, `CoreCommandsTests`,
  `StatusBarTests`, and `ScriptCatalogViewTests.CtrlPageDownInTheCatalog_...` and
  `ExplorerOperationsTests.ANewFileOfTheExplorer_...` (each failed once at 125 percent and passed in the rerun).
- By hand: create a TRNG project with FLEP in TombIDE with the virus scanner on; it is created, at most a few seconds
  later than usual.

## Portals checked against the engines
- PORT: portal builder shared by both compilers, four compiler fixes (sloped
  TombEngine portal normal, sloped ceiling portal normal, joined TombEngine portal normal, twisted portal sector). Run
  the `WindowsGolden` tests of `TombLib.Tests`: the `Portals` level is new, write its goldens
  (`Portals.classic.windows.txt`, `Portals.tombengine.windows.txt`) with `TE_UPDATE_GOLDENS=1`, review and commit them;
  `DetachedHalves` Windows goldens written before this change differ in their sloped ceiling portal normals (classic
  and TombEngine) and TombEngine portal normals and mirror, regenerate and review them; no other level may change.
  Run `PortalOracleTests`. By hand: compile a level with a floor portal and a ceiling portal over sloped sectors (one
  slope along X, one along both axes, a triangle, a twisted sector) and look through each opening from above, below
  and the side at a shallow angle. In TRX the room beyond is drawn whole, no flicker or cut-off, and the log has no
  "Fixed room ..., portal normal ..." warning; the same in the original TR4 (and TR3) engine, in particular the sloped
  ceiling portal seen from below; the same in TombEngine, also for an opening that mixes flat and sloped sectors. In
  TombEngine make a sloped floor portal and a sloped ceiling portal classic mirrors and stand Lara on and under them:
  the reflection lies in the plane of the slope and is drawn once.

## Geometry and Sectors commands in files of their own
- CMD-GEO: the legacy commands moved to `GeometryInteractiveCommands` and
  `SectorInteractiveCommands`, and the sector edits moved to `TombEditor.Core/SectorEditing`. Ids, titles, table order and
  cores are unchanged.
- Run these with no golden change, and do not regenerate the goldens:
  - `CommandEffectsTests` and `CommandEffectsThroughTheHostTests`;
  - `UndoRoundTripTests` and `UndoRoundTripThroughTheHostTests`;
  - `CommandCatalogTests`, `HotkeyLoaderTests` and `RandomCommandTests`.
- Run `SectorGroupTests` and `RoomGroupTests`.
- Keyboard layout dialog: the Geometry and Sectors commands are listed in the same order, with the same titles and
  keys.
- By hand, check that each of these is one Ctrl+Z:
  - Q/A/W/S raise and lower, plain and smooth;
  - the Drag tool and the height brushes;
  - Alt+click flip of a floor split, and of a ceiling split;
  - Cut of a sector area;
  - Smooth, Average, Flatten, Reset, Realign, Convert to quads and Random (smooth and sharp);
  - Grid walls in 3 and in 5 parts, and the squares variant;
  - Set floor, ceiling and wall, and the diagonal floor step, ceiling step and wall;
  - the sector flags, and force floor solid.
- Also by hand:
  - Add portal shows the room chooser when there are several candidates, and its messages at a corner and when there
    are no candidates.
  - New, adjoining and new-level rooms get their walls gridded as before.

## WadTool and SoundTool start (fix of report item 16)

- WadTool and SoundTool hung at start: the dialogs took the agent controller, whose bridge needs the command host, whose
  contributors need the dialogs. The dialogs now get the controller when Options opens (`Func<AgentToolController>`).
- Run `WadToolStartupGraphTests` and `SoundToolStartupGraphTests` (they build the real dialogs, which the other tests
  replace), then start both tools in Debug and Release: the main window opens; open Options > AI agents in each.
- Then the by-hand checks that item 16 blocked (report "Checks by hand", step 1 and the WadTool/SoundTool parts of 2).

## TombLib.Compilers and the pinned project graph
- TL-SPLIT: the level compilers moved from `TombLib` to the new
  `TombLib.Compilers` (97 files, every rename 100%, namespaces unchanged); only Tomb Editor and TombLib.Tests reference
  it. `TombLib` keeps Graphics, Input and the application support and no longer links the compilers.
- Build Debug and Release x64 and run every test project. The compiled output, collision, vertex, texture packing,
  object table and pathfinding goldens must be unchanged, including the `WindowsGolden` ones: do not regenerate.
- Release output: the same files as before plus `TombLib.Compilers.dll` and `.pdb`; `DirectXTexNet.dll` and its
  native files still there. Run `Installer/Velopack/Pack-Suite.ps1 -SkipPack` for the required-files check.
- Smoke Tomb Editor: compile a classic and a TombEngine level, open the enemy pathfinding preview, and load a level
  with JPEG and GIF textures. Start WadTool, SoundTool and TombIDE once.
- Build `Tools/ViewRender` and `Tools/ViewRender/StudioViews` (not built on Linux).

## Tomb Editor settings part 2: the configuration object is gone (slice H part 2)
- Tests: `Characterization/CommandEffectsTests` without `TE_UPDATE_GOLDENS`
  (the configuration changes of the goldens now come from the settings only; no golden may change), the
  `Characterization/CommandCatalogTests` golden (`CommandCatalog.txt`: the toolbar flags are setting ids now), every
  `Surfaces/*` test, `Theming/OptionsThemePickerTests`, `KeyBindings/*`, `Characterization/HotkeyLoaderTests` and
  `HotkeyMigrationTests`, `Composition/*`, `EditorForwardingTests`, `LevelViewportTests`, `EraserBrushUndoTests`.
  The part 1 tests `Settings/ConfigurationSettingsTests` and `ColorThemeMigrationTests` were deleted with the classes
  they covered.
- Old XML import: with no `TombEditorSettings.json`, `TombEditorState.json` and `LegacyImport.txt`, an old
  `TombEditorConfiguration.xml` and an old recent files list in the application settings, the first start shows the
  old options, layouts, window places, theme and recent files; the second start imports nothing.
- Options dialog: same look and pages; change a value on every page (including a view color and a color preset),
  Apply and OK apply at once; Page defaults resets the page; a restart keeps the values; the JSON holds only the
  values that differ from the defaults.
- 2D map colors (Options, View colors): with **Match the theme** the open map follows a change of the theme at once; **Classic
  (light)** is the white map in every theme; the preset Dark and a 2D background of your own stay readable in both.
- Window places: move and resize the main window and several dialogs (Search, Level settings, Options, Material
  editor, Event set editor); close and reopen them and restart: each opens where it was.
- Layouts: switch, save as, delete and restore layouts; toolbox positions, Statistics and the flyby timeline follow
  the layout; restart keeps the current layout.
- 3D view: every toggle of the View menu and the toolbar redraws at once and survives a restart; the object brush
  (radius, density, rotation by the wheel, shape, textures) is kept; field of view, mouse sensitivity and the
  high-quality light preview apply at once from Options.
- Autosave: enable it with a short interval in Options; it saves on the interval and stops when disabled.
- Undo depth: lower it in Options; the undo list is cut to the new depth.
- Last tool per mode: pick a tool in geometry, face edit and object placement mode, switch modes and restart: each
  mode gets its tool back.
- Recent files: open and save levels; File, Open recent lists them newest first (at most 10), "Clear recent file
  list" empties it, a missing file is taken off the list when it fails to open, and "open last project on startup"
  opens the newest one.
- Settings file watcher: edit `editor.undoDepth` or a `viewColors.*` value in `TombEditorSettings.json` while the
  editor runs; it applies within a second or two. The editor's own writes do not count as an edit: in object
  placement mode with the object brush, drag the brush radius and density sliders and switch the brush shape; the
  brush tool stays selected and the toolbar does not rebuild a second or two later. Closing a dialog (its window
  place is written) leaves the current tool alone too.
- Color picker: the custom colors are kept between picks and across a restart.

## Agent command gaps
- AG-GAPS: `rooms.edit`, `objects.edit`, `objects.duplicate`,
  `objects.replace`, `level.play` and `textures.replace`.
- Run `ObjectsCommandTests`, `RoomGroupTests`, `TexturingCommandTests`, `LevelBuildCommandTests` and
  `TombEditorAgentRulesTests` (with the committed `AgentCommands.txt`, written on Linux from the reference catalog).
- Room options panel: the room types per version (TR2 normal and water; TR3, TEN and TRX also quicksand; TRNG also
  rain 1-4 and snow 1-4), the reverb list (the long one in TR4 with the extra reverb presets), the light effect greyed
  in TR1, and typed tags stored in lower case. Nothing should look different.
- Search and replace objects: replace a moveable id in the selected rooms and in all rooms, with and without the full
  search and the full replace, and a light color; the result text and one Ctrl+Z as before.
- Remap texture: a tile to another tile, with scaling 2 and 0.5, with "untexture completely", with and without the
  animated textures; the faces and the status text as before.
- Build and play with a missing executable: the same message as before, the Game Paths hint on its own line.
- `level.play` from an agent with Lara and a game folder starts the game; with `preview: true` the Fast mode of the
  level settings is as before afterwards.
- `objects.edit` of a portal's opacity rebuilds the room and one Ctrl+Z restores it; the scale of a TEN static mesh
  resizes it and one Ctrl+Z restores it. `objects.duplicate` of a light lights the rooms of the copies.

## Agent command gaps of SoundTool, WadTool and TombIDE
- AG-GAPS-SUITE: new agent commands for SoundTool files and MAIN.SFX,
  WadTool state changes, animation commands and sprites, TombIDE level rename, move and delete, and the TombIDE
  launcher name, icon and splash picture.
- Run the new tests: `SoundToolFileCommandTests`, `WadToolAnimationDetailTests`, `WadToolSpriteCommandTests`,
  `LevelCommandsTests` and `BrandingCommandsTests`; and the changed `SoundToolCommandTests`,
  `SoundToolAgentBridgeTests`, `WadToolCommandTests`, `WadToolAgentBridgeTests`, `ProjectAgentBridgeTests`,
  `PlayTestWalkthroughTests`, and the launcher icon tests of TombIDE.Core.Tests (`LauncherIconServiceTests`,
  `LauncherIconSectionTests`) and `GamePageViewTests`, whose icon file is now made by `TestImages.Icon`.
- The WadTool `AgentCommands` golden was written on Linux; if it differs, report the difference before
  regenerating it.
- By hand: the state changes editor clamps and groups rows as before, the animation command editor offers the same
  types and conditions per game version, the sprite editor adds and replaces sprites as before, and the SoundTool
  menu commands for files, the reference project and MAIN.SFX still ask as before. In TombIDE, rename the launcher,
  change its icon and set a splash picture through an agent while the Game page is open: the page and the list of
  projects follow; and the Rename Level dialog still offers the script entries when the studio answers.

## WadTool guards: ratchets, container checks, dead members (WT-GOD-0)
- Start WadTool in Debug: the container is now built with `ValidateScopes` and
  `ValidateOnBuild`, so a registration that cannot be built throws at start. The main window opens; open Options >
  AI agents; close the window: the process ends (the container ends with `DisposeAtExit`, the agent bridge included).
  Start it with the agent bridge on (AI agents switch) and close it: the instance leaves the list of running instances.
- Run `WadToolCompositionTests.TheServicesOfTheProgram_PassTheChecksOfADebugBuild_WhenTheContainerIsBuilt` (Windows
  only, in the Linux baseline) and the WadTool.Tests that load WPF: `WadToolStartupGraphTests`,
  `WadToolCompositionTests`, `OptionsThemePickerTests` and `OptionsLocalizationTests` (the last two no longer dispose
  the tool object). The ratchets, the characterization and the scan tests ran on Linux.
- By hand: Tools > Animated textures still follows a change of the destination wad (the context lost only a branch for
  an event that nothing raised); the Selection menu conversions (lighting, texture mapping, consolidate) behave as before.

## Mode, tool, action and highlighted split
- The mode and tool service: run `EditorForwardingTests` (4 new methods, written
  on Linux and never run). Run `Characterization/*`, `CommandEffectsTests`, `CommandEffectsThroughTheHostTests` and
  `UndoRoundTripTests` without regenerating: no golden may change (`Switch*Mode`, `CancelAnyAction*`,
  `HighlightSplit1` to `9`, `SwitchTool1` to `14`, `NewLevel`). Run `Surfaces/*`, `Composition/*`, `KeyBindings/*`,
  `Undo/*`, `EditorLightingGatewayTests`, `WpfLightingRegressionTests` and `Controls/Panel3D/LevelViewportTests`.
- By hand: switch between every mode with the toolbar and the keys; each mode gets back the tool it had, also after a
  restart. With "Discard selection on editor mode switch" on, a switch clears the selected sectors; off, it keeps
  them. A toast shown in the 3D view disappears on a switch to the 2D map and back. Hover sectors and switch the mode
  or the tool with a key: no highlight stays behind. Change lights in another mode, then switch to Lighting: the rooms
  are relit when the mode shows. Arm a light placement or a camera relocation (the cursor is a cross), press Escape
  (the cursor resets), arm it again and open another level (the cursor resets, no exception, the mode and tool stay).
  Hold a split key (1 to 9) with a sector selected and press Q or A: the split moves, and the highlight of the split
  ends when the key is released. The tool palette and the object brush toolbox follow the tool and the mode.

## Rooms commands out of Command.cs
- GF-02: the 47 entries of the type Rooms moved from Command.cs to
  `RoomInteractiveCommands.AddTo`; the Rooms group claims them all but two, Lights claims `EditAmbientLight` and Sectors
  claims `ToggleClassicPortalMirror`. Ids, titles, keys, menu entries and the table order are unchanged.
- Run these with no golden change, and do not regenerate the goldens:
  - `CommandEffectsTests` and `CommandEffectsThroughTheHostTests` (new host case: `ToggleClassicPortalMirror`);
  - `UndoRoundTripTests` and `UndoRoundTripThroughTheHostTests`;
  - `CommandCatalogTests`, `DialogSkippedCommandTests` and `HotkeyLoaderTests`.
- Run `RoomGroupTests`, `SectorGroupTests`, `LightsCommandTests`, `CommandGroupSeamTests`,
  `InteractiveCommandHostTests` and `TombEditorAgentRulesTests`.
- Keyboard layout dialog: the Rooms commands are listed in the same order, with the same titles and keys.
- By hand, the Rooms menu and its keys: New room (up Ctrl+Shift+U, down Ctrl+Shift+D, left, right, front, back),
  Duplicate rooms (Ctrl+Shift+Alt+U), Crop room (Ctrl+Shift+Alt+O), Split room (Ctrl+Shift+Alt+S), Merge rooms
  horizontally, Delete rooms (Ctrl+Shift+Alt+D, in the 3D view and in the 2D map), Move rooms (Alt+arrows,
  Alt+PageUp, Alt+PageDown, and the 4-click moves), Transform rooms (Ctrl+F1 to Ctrl+F4), Select rooms (sky, water,
  outside, quicksand, connected Ctrl+Shift+Alt+C, by tags), Export rooms, Import rooms (in the command search only), Apply room properties;
  Ctrl+Tab selects the previous room.
- The room options panel: add, delete, duplicate, crop, split, lock, hide, move up and down, rename, previous room and
  the ambient light button (the color picker edits live, Cancel restores, one Ctrl+Z after OK).
- The toolbar's classic mirror toggle on a selected portal of a TombEngine level (one Ctrl+Z), and its message with no
  portal selected.

## Objects commands out of Command.cs
- GF-03: the bodies of the Objects commands moved to `ObjectInteractiveCommands`, and the LevelSetup group claims `AddWad`, `RemoveWads`, `ReloadWads` and `ReloadSounds`. Ids, titles, table order, keys
  and cores are unchanged.
- Run these with no golden change, and do not regenerate the goldens: `CommandCatalogTests`, `CommandEffectsTests`,
  `CommandEffectsThroughTheHostTests`, `UndoRoundTripTests`, `UndoRoundTripThroughTheHostTests`,
  `DialogSkippedCommandTests`, `HotkeyLoaderTests` and `KeyBindings/*`.
- Run `ObjectsCommandTests`, `LevelDataCommandTests`, `CommandGroupSeamTests`, `InteractiveCommandHostTests` and
  `TombEditorAgentRulesTests`.
- Keyboard layout dialog: the Objects commands are listed in the same order, with the same titles and keys.
- By hand, the keys: T and Shift+T (add trigger, with the bookmarked object), N (rename), O (properties), Ctrl+T
  (transform), Shift+arrows (rotate), Ctrl+R and Ctrl+Shift+R (rotate 5 and 45 degrees), Ctrl+arrows, Ctrl+PageUp and
  Ctrl+PageDown (move), Ctrl+B (stamp), Ctrl+M (move Lara), Alt+O (split a sector object), V (box volume in the
  selected area, TombEngine only), and the placement keys Alt+C, Alt+M, Alt+K, Alt+X, Alt+I, Alt+V and Shift+V.
- By hand, the menus: Edit > Stamp object, Bookmark object, Select bookmarked object, Edit object properties; Items >
  Add wad, Remove all wads, Reload all wads, Reload all sound catalogs, Add item > each kind, Add trigger, Locate item,
  Move Lara here, Select all objects in selected area, Select floor below current object, Split sector based object on
  selection, both static mesh color commands, Make quick itemgroup (TRNG), Copy object statistics
  into clipboard (paste it), Generate Lua names for unnamed objects; the object color of the palette panel and the
  ghost blocks of the sector options panel.

## WadTool wad sessions (WT-GOD-1)
- The open wads are sessions of a workspace, and the undo history belongs to
  the session of the destination.
- Run `WadTool.Tests` in full (the host tests of the history and the wads: `WadToolUndoTests`,
  `WadToolUndoSafetyTests`, `WadToolShellStateTests`, `WadToolCommandTests`, `WadToolActionTests`, the agent bridge
  and switch tests, `WadToolCompositionTests`, `WadToolStartupGraphTests`, `OptionsThemePickerTests`,
  `OptionsLocalizationTests`, `WadToolSettingsWiringTests`), `TombEditor.Tests` (the level session now uses the shared
  slot) and `TombLib.Workbench.Tests`. `WadTool.Core.Tests` and the WadTool ratchets ran on Linux.
- By hand in a Debug WadTool: with "make empty wad at startup", remove an object, undo, redo; open another destination:
  Undo is unavailable; change it and undo back: the unsaved mark follows the saved point. Opening a source keeps the
  undo of the destination. A selected object stays selected when the new destination has its slot and clears (with the
  preview) when it does not; a selection in the source survives a new destination. Open one file as both destination
  and source and copy between them. Accept the animation editor: the history ends with its barrier as before. Save a
  new wad (it is read back): its old steps are gone. Close WadTool: the process ends.

## WadTool configuration by constructor, a notification service per window (WT-GOD-2)
- The configuration and the settings session now reach the windows, editors,
  panels and operations by constructor, and each window shows only the messages posted to its own notifications.
- Run the WadTool.Tests that load WPF and touch the change: `WadToolCompositionTests` (the renamed
  `TheToolObjectIsOneInstanceThatTheNarrowInterfacesShare_AndTheReadersGetTheLiveConfigurationAndTheNotificationsOfTheMainWindow`
  and the Debug-checks test), `WadToolStartupGraphTests`, `WadToolShellStateTests`, `WadToolActionTests`,
  `MeshEditorWindowViewModelTests`, `WadToolStaticEditorTests`, `WadToolUndoSafetyTests`, `OptionsThemePickerTests`,
  `OptionsLocalizationTests`, `WadToolAgentSwitchTests` and the `Controls` panel tests.
- Start WadTool in Debug (the container is validated at build): the window opens with the stored placement, the
  recent wads list fills, the reference project of the options loads.
- Messages per window: in the main window, copy objects from a source wad (the "successfully copied" popup shows over
  the main preview); open the mesh editor and press Search with no texture area (the popup shows over the mesh editor
  only, not over the main window); open the animation editor and set a next animation past the list, then save (the
  warning shows in the animation editor only); in the static editor, import a broken 3D file (the error shows in the
  static editor only). Undo in the mesh editor past a change of the state ("Undo action ignored") shows in the mesh
  editor.
- Options: change a value (for example the undo depth or the animation editor's chain playback) and close with OK;
  restart: the value is kept. The editors still remember their toggles (mesh editor wireframe, alpha test, bilinear,
  grid; animation editor grid, gizmo, collision box, skin, smooth animation, sound preview type).
- The last used import, export and animation presets are still preselected in the geometry dialogs of the static,
  skeleton, mesh and animation editors.

## Compiler hygiene: the copies left after the sharing steps
- CS-7: the portal shading, the light effects of rooms, the mesh trees, the
  sound selection, sound map and sound details, the footstep sound and triggers of a sector, the parent area growth and
  the sprite sequences are shared between the classic and TombEngine compilers; dead copies were deleted. Run the
  `WindowsGolden` compile tests and the `.windows.txt` goldens: they must be unchanged, do not regenerate them. Run
  `RoomVertexGoldenTests`, `PortalShadeMatchTests`, `TexturePackingGoldenTests`, `CompiledObjectTablesGoldenTests` and
  `SoundDetailsTests`. By hand: compile a TR2, a TR4, a TRNG (32-bit room lighting), a TR5 and a TombEngine level with
  water rooms, portals between rooms of different light, flip rooms, sprites and sounds; play them and look at the
  portal seams and the water glow.

## WadTool mesh export (WT-EXPORT)
- The mesh export of the editors ran on a raw thread and reported a failure
  from there, which ended WadTool; it now runs on the thread pool and posts its report to the UI thread.
- Run `WadActionsMeshExportTests` (WadTool.Tests), and `ResourceUndoTests` and the `Surfaces` tests of
  TombEditor.Tests, which use the queued synchronization context that moved to `Tests/Shared`.
- By hand: in the mesh or static editor, export a good mesh (`.obj`, `.gltf`): files written, no message. Export to a
  read-only folder or a locked file, and a broken mesh if one is at hand: the error message appears and WadTool stays
  open.

## View state, camera and shell requests (P35-EF)
- Run `EditorForwardingTests` (7 new methods, written on Linux and never run).
  Run `Characterization/*`, `CommandEffectsTests`, `CommandEffectsThroughTheHostTests` and `UndoRoundTripTests`
  without regenerating: no golden may change (`ToggleFlyMode`, `ShowCommandPalette`, the `Show*` tool windows,
  `SwitchLayout*`, `Quit`, the commands that reset the camera, the commands that suspend and resume rendering). Run
  `Surfaces/*`, `Composition/*`, `KeyBindings/*`, `Undo/*`, `Agent/TombEditorAgentReferenceTests` and
  `Controls/Panel3D/LevelViewportTests`.
- By hand: fly mode on and off with the key and the toolbar; camera preview from the context menu of a camera, the
  key, the flyby timeline and the flyby camera dialog (the timeline follows a preview started anywhere); double-click
  in the 3D view resets the camera; move the camera to a sector from the 2D grid, Find Textures and the context menu
  of a trigger; a color pick hides the selection and a click shows it again; pick the texture of a face: the texture
  panel shows and centers it; the Window menu toggles each tool window and its check marks follow; the Layouts menu
  and the layout keys; File > Exit and the quit key ask to save as before; the command palette key; the keys that
  activate the default controls; drag geometry (rendering pauses and resumes); switch to another program and back
  (the 3D view redraws); the sector coloring animates in the trigger list and the sector options; select a flyby
  sequence, open another level, then paste or add a flyby camera (the sequence of the timeline is the one used).

## Undo history per level session
- The undo history as a service of the level session: run `EditorForwardingTests`
  (4 new methods, written on Linux and never run). Run `Characterization/*`, `CommandEffectsTests`,
  `CommandEffectsThroughTheHostTests`, `UndoRoundTripTests` and `UndoRoundTripThroughTheHostTests` without
  regenerating: no golden may change (`NewLevel` keeps `SelectedTexturesChangedEvent`, `UndoStackChangedEvent`,
  `LevelChangedEvent` in that order). Run `Undo/*` (`AgentUndoTests`, `LegacyUndoBridge*Tests`, `UndoBridgeHostTests`,
  `UndoStackEventTests`, `ResourceUndoTests`, `LevelSettingsUndoTests`, `EventSetUndoTests`), `RoomStructureUndo/*`,
  `Composition/*` (the Debug container builds `EditorUndoManager` as a scoped service with `ValidateOnBuild`, and
  `AgentSessionQueryTests`), `Surfaces/*` and `Agent/*`.
- By hand: make edits, undo and redo them; open another level and make a new one: Undo and Redo are greyed out at
  once in the menu and the toolbar, and the edits of the old level cannot be undone in the new one. The Edit menu
  names the steps in the language of the interface from the first step of a new level. Change the undo depth in the
  options: the history keeps that many steps. Reload a texture in the background and press Undo while it loads (the
  message "A resource is still being reloaded" shows); open the event set editor and check that Undo is blocked while
  it is open and comes back when it closes. Run an agent batch of edits: one "Agent: <title>" step, undone in one go;
  "Undo own" of an agent undoes only its own steps. Delete an object with triggers, undo: the object is selected and
  its triggers come back. Undo an added adjoining room: the parent room is selected.

## Agent command gaps of Tomb Editor, second pass
- AG-GAPS-2: ghost block corners, TEN portal reflections and TRNG static
  flags by name in `objects.edit`; `rooms.resize`; `objects.get-lua-properties` and `objects.set-lua-properties`;
  `textures.set-footstep`, `textures.set-bump` and `textures.get-tile-maps`.
- Run the new tests `TheCornersOfAGhostBlockAndTheReflectionsOfAPortalAreEditedAndReadBack`,
  `TheTrngFlagsOfAStaticMeshAreSetByName_AndTheScaleTakesTheBitsOfTheStandardFlags`,
  `TheLuaPropertiesOfAMoveableAreSetAsTheirTypesTakeThem_ReadBack_AndUndoneInOneStep` and
  `TheFootstepSoundsAndBumpLevelsOfSquaresAreSetAsUndoStepsOfTheLevelSettings`, and the changed `ObjectsCommandTests`,
  `RoomGroupTests`, `TexturingCommandTests` and `TombEditorAgentRulesTests` (with the committed `AgentCommands.txt`,
  written on Linux from the reference catalog; if it differs, report the difference before regenerating it).
- Static mesh window of a TRNG level: every check box and the scale box write the same OCB as before, and opening a
  mesh with a scalable OCB shows the same boxes (the bit layout moved to `NgStaticMeshOcb`).
- Resize room window: the limits of the four boxes, the oversized check box and warning, and Apply, as before (the
  rules moved to `RoomResize`).
- Texture sounds and Bump maps windows: Assign on a selection, the custom sounds offered per version (Custom3 to
  Custom8 only in TEN), the bump window disabled for a texture with a custom bump file, as before (the loops moved to
  `TextureTileMaps`). Their undo step is checked in the UNDO-GAPS section below.
- Item properties panel, the Lua properties of the material editor and of WadTool: the properties of a TEN enemy
  (HitPoints) and of a TRX object list, edit, reset and save as before (the catalog lookup moved to
  `ItemLuaProperties`; the default chain and the rule that a value equal to its default is not stored moved to
  `LuaPropertyDefinition.GetEffectiveDefault` and `LuaPropertyContainer.SetUnlessDefault`, which the grid calls).
- By hand through an agent: `objects.edit` with `reflectLara: false` on a TEN mirror portal, then one Ctrl+Z restores
  the mirror and the reflections; `rooms.resize` grows a room west and the sector selection follows; `textures.set-footstep`
  on a tile, then the texture panel shows the sound, and one Ctrl+Z (a level settings step) restores it.

## WadTool wad state on services and messages (WT-GOD-3)
- The unsaved mark, the change notices and the tree selection of a wad belong
  to its session, the reference level has a service, and the main window, the shell, the command availability, the
  agent instance list and the undo history follow messages instead of the hub of the tool object.
- Run `WadTool.Tests` in full, especially `WadToolCompositionTests` (two renamed tests), `WadToolShellStateTests`
  (Save and Save As availability), `WadToolCommandTests`, `WadToolActionTests`, `WadToolUndoTests`,
  `WadToolUndoSafetyTests`, `WadToolKeyBindingTests`, `WadToolAgentBridgeTests`, `WadToolAgentSwitchTests`,
  `WadToolAgentEndToEndTests`, `WadToolStartupGraphTests` and `WadToolWindowBindingTests`.
- By hand in WadTool (Debug): with "make empty wad at startup", the title reads "WadTool - Untitled*". Open a
  destination: the tree, the statistics and the title follow, the opened file leaves the recent list. Select objects
  in both trees: the preview, the buttons under it and the Selection menu follow. Change an object, save, Save As to
  another name: the title and the instance list of the agents show the new name. Load and unload the reference
  project from the menu and from the label: the label follows; restart: the project loads again. Edit animations and
  accept: the history ends with the barrier; open and cancel an editor: it does not. Change the notes of the wad after
  an undoable change, then undo: the title keeps the unsaved mark. Tools > Animated textures still follows a change of
  the destination; the animation editor still sees a reference level loaded from its playback.
- The reference level has one loader, the service: start WadTool with `-r <project>.prj2` and toggle the sound of
  the animation editor with no reference loaded (it asks for a project): each loads the project, the label follows,
  and the next start loads it again.

## Objects entries, Lighting, File and Edit commands out of Command.cs
- GF-04, GF-05, GF-06 and the follow-up of GF-03: the entries of the types
  Objects, Lighting, File and Edit moved from Command.cs to `ObjectInteractiveCommands.AddTo`, `LightInteractiveCommands.AddTo`,
  `LevelFileInteractiveCommands.AddTo` and `EditInteractiveCommands.AddTo`. Lights claims the Add light commands, LevelFiles the
  File commands but the three builds, LevelBuild the builds, a new Clipboard group Cut, Copy and Paste, Objects the
  object commands of the Edit menu, Volumes the two event set editors, and Navigation Search and Widen half selection.
  Ids, titles, keys, menu entries and the table order are unchanged.
- Run these with no golden change, and do not regenerate the goldens: `CommandCatalogTests` (its last section names
  `Commands/CopyPaste/ClipboardInteractiveCommands.cs: Copy`, edited by hand on Linux; that line is the only change),
  `CommandEffectsTests`, `CommandEffectsThroughTheHostTests` (new host cases: `AddPointLight`, `AddShadow`,
  `AddSunLight`, `AddSpotLight`, `AddEffectLight`, `AddFogBulb`, `NewLevel` and `WidenHalfSelection`),
  `UndoRoundTripTests`, `UndoRoundTripThroughTheHostTests`, `DialogSkippedCommandTests`, `HotkeyLoaderTests` and
  `KeyBindings/*`.
- Run `ClipboardCommandTests`, `ObjectsCommandTests`, `LightsCommandTests`, `LevelFileCommandTests`,
  `LevelBuildCommandTests`, `NavigationCommandTests`, `LevelDataCommandTests`, `TexturingCommandTests`,
  `CommandGroupSeamTests`, `InteractiveCommandHostTests` and `TombEditorAgentRulesTests`.
- Keyboard layout dialog: the Objects, Lighting, File and Edit commands are listed in the same order, with the same
  titles and keys.
- By hand, the File menu and its keys: New level (Ctrl+Shift+N, with the question about unsaved changes), Open
  (Ctrl+O), Save (Ctrl+S), Save as (Ctrl+Shift+S), Import TRLE level, Convert level to TombEngine, Build level
  (Shift+F5), Build and play (F5); the toolbar's three build buttons, Build and play in preview mode included.
- By hand, the Edit menu and its keys: Cut (Ctrl+X), Copy (Ctrl+C) and Paste (Ctrl+V) of an object, of sectors and, in
  the 2D map, of rooms (a cut of sectors flattens them in one Ctrl+Z); Delete (Delete), Select all (Ctrl+A), Search
  (Ctrl+F, the window comes to the front when already open), Search and replace objects (Ctrl+Shift+F), Widen half
  selection, Edit volume event sets, Edit global event sets, Delete missing objects, Delete objects, triggers and lights
  in selected rooms (each asks first); the toolbar's Copy and Paste buttons.
- By hand: each Add light command (point, shadow, sun, spot, effect, fog bulb) from the command palette starts the
  placement of its light; Ctrl+T or the object context menu's Transform opens the transform window.

## Agent command gaps closed: sample files, sprite alignment, splash settings, in-game pictures
- AG-GAPS-3: `sound.create` with `sampleFiles` and `sample.addFiles` in
  SoundTool; alignment arguments for `sprite.add` and `sprite.replace` and `sprite.align` in WadTool;
  `game.getSplash`, `game.setSplashSettings`, `game.listImages`, `game.setImage` and `game.changeIcon` with
  `addMissingSizes` alone in TombIDE.
- Run `SoundToolFileCommandTests`, `SoundToolUndoTests`, `SoundToolCommandTests`, `SoundToolAgentBridgeTests`,
  `WadToolSpriteCommandTests`, `WadToolCommandTests`, `WadToolAgentBridgeTests`, `BrandingCommandsTests`,
  `GameImageCommandsTests`, `ProjectAgentBridgeTests`, `ProjectAgentReferenceTests` and `SplashSettingsChangeTests`.
  The WadTool `AgentCommands` golden was written on Linux; if it differs, report the difference before
  regenerating it.
- By hand: Browse in SoundTool still adds, skips and warns as before; Recalculate alignment of the sprite editor
  still aligns as before. In TombIDE with the Game page open, change the splash bars and text color through an
  agent and see the controls follow (a change made in the page a moment before is kept); set the loading screen and
  the logo (fit and roundAlpha), use the blank, reset; on a TR1X project, add a 4:3 version of the legal screen from
  a 16:9 picture (cropToShape and saveBothAsPng) and see the shape menu of the page list it, then remove it; and
  complete a launcher icon that lacks 32 and 16 pixels.

## Level document per level session

- The level document, the opener of levels and the watcher of the level files as services: run `EditorForwardingTests` (5 new methods, written on Linux and never run) and
  `FileWatching/LevelFileWatcherTests`. Run `Characterization/*`, `CommandEffectsTests`,
  `CommandEffectsThroughTheHostTests`, `UndoRoundTripTests` and `UndoRoundTripThroughTheHostTests` without
  regenerating: no golden may change (`NewLevel` keeps `LevelChangedEvent`, `SelectedRoomChangedEvent`,
  `HasUnsavedChangesChangedEvent True`, `RoomListChangedEvent`, `ResetCameraEvent`, the four `Loaded*ChangedEvent`,
  `LevelFileNameChangedEvent`, `HasUnsavedChangesChangedEvent False` in that order). Run `Undo/*` (in particular
  `LevelSettingsUndoTests`, `ResourceUndoTests`, `EventSetUndoTests`), `RoomStructureUndo/*`, `Composition/*` (the
  Debug container builds `LevelDocument`, `LevelFileWatcher` and `EditorUndoManager` with `ValidateOnBuild`;
  `LevelFileCommandTests`), `BatchBuild/*`, `Surfaces/*` and `Agent/*`.
- By hand: the title bar shows the asterisk after an edit and loses it after a save; New, Open and Import of a level
  clear it, and the room list, the texture panel, the item browser and the 3D view show the new level. Level settings:
  add and remove a wad, a texture and imported geometry (an object of the removed geometry loses its model and the
  view redraws it), change the game version and the light quality with the high-quality light preview on; undo and
  redo each. With "Reload resources automatically when changed" on, change a texture, a wad and an imported geometry
  file on disk: the editor loads them again; turn the option off and on in the options and change a file again (it is
  watched again at once); open another level and change a file of the old one (nothing happens). Undo a geometry
  change and a room structure change: the 3D view pauses and draws again. Move a room up with the step height option
  on and off in a TR4 and a TombEngine level.

## Statistics and autosave off the editor (P35-L)
- Run `EditorForwardingTests` (4 new methods, written on Linux and never run:
  `ShowingTheStatisticsBarCountsTheLevel_...`, `AChangeOfAnObjectThroughTheEditorCountsTheLevelAgain_...`,
  `ACompileIsKeptWithTheStatistics_...`, `AnAutosaveReachesTheLegacySubscribers`). Run `Characterization/*`,
  `CommandEffectsTests`, `CommandEffectsThroughTheHostTests` and `UndoRoundTripTests` without regenerating: no golden
  may change. Run `Composition/*` (the Debug container builds `LevelAutoSave` and the scoped `ILevelStatistics` with
  `ValidateOnBuild`), `Surfaces/CommandStateRelayTests`, `Theming/StatusBarViewThemeTests` and `BatchBuild/*`.
- By hand, statistics: with the statistics bar shown, open a level: the counts of the level appear; select other rooms
  (the room counts and the vertices and faces follow); add, delete and move objects, lights (switch one off: it leaves
  the light count; an effect light is not dynamic), cameras and flyby cameras; add and delete rooms; edit the geometry
  and the textures of the selected room (vertices and faces follow) and of another room; change the game version;
  build the level: "Last level output" shows the boxes, overlaps and texinfos; open another level: it shows "compile
  level" again. Hide the bar, edit, show it again: the counts are up to date. Drag an object around quickly in a large
  level: the editor stays smooth and the counts settle on the final state.
- By hand, autosave: switch it on with a short interval in the options; edit a saved level: a backup
  `<name><separator><date>.backup.prj2` appears beside the level file and the status bar shows "Autosave OK: <time>";
  with cleanup on, only the newest backups of that level are kept; an untitled level backs up to the Autosave folder of
  the Tomb Editor user data; save the level: no backup while it has no unsaved changes; make the folder read-only:
  "Autosave failed!" in the status bar and the failure message in the main window. Switch autosave off: no more
  backups. Open another level and edit it: its backups are written beside its own file. With an interval of about
  30 seconds, edit, then keep toggling a view option (for example a layout or a toolbar) for the whole interval: the
  backup still comes on time (only the two autosave settings restart the wait). Change the interval in the options
  while a level has unsaved changes: the next backup comes one new interval after the change.

## View, Windows and Settings commands out of Command.cs (GF-07, GF-08)
- The entries of the types View, Windows and Settings moved to
  `ViewInteractiveCommands`, `WindowInteractiveCommands` and `SettingsInteractiveCommands`, claimed by the new View and Shell groups.
  Ids, titles, table order, keys and bodies are unchanged.
- Run these with no golden change, and do not regenerate the goldens: `CommandCatalogTests`, `CommandEffectsTests`,
  `CommandEffectsThroughTheHostTests` (it now runs the View, Windows and Settings cases through the host),
  `UndoRoundTripTests`, `UndoRoundTripThroughTheHostTests`, `DialogSkippedCommandTests`, `HotkeyLoaderTests` and
  `KeyBindings/*`.
- Run `ViewGroupTests`, `ShellGroupTests`, `CommandGroupSeamTests` (its stand-in groups now replace the Shell and View
  groups in the container), `InteractiveCommandHostTests`, `TombEditorAgentRulesTests`, `Surfaces/*` and
  `Agent/TombEditorAgentReferenceTests`.
- Keyboard layout dialog: the View, Windows and Settings commands are listed in the same order, with the same titles
  and keys.
- By hand, the keys: F6 (reset camera), Alt+Z (relocate camera), F8 (preview the selected camera or flyby; again to
  stop; the messages in fly mode and with nothing selected), Alt+T (texture panel).
- By hand, the View menu: Reset camera, Relocate camera, Draw untextured in Lighting Mode, Show real tint for objects
  (the check marks follow); the toolbar toggles: draw portals, all rooms, horizon, room names, cardinal directions,
  extra blending modes, transparency, bilinear filtering, illegal slopes, seam cracks, slide directions, the two
  picking toggles, and each item of the Draw objects drop-down (the 3D view redraws, the button stays in step).
- By hand, the Window menu: each tool window toggle and its check mark, Statistics display, Flyby timeline, Pop out
  2D map and Pop out 3D view; the Layouts submenu (switch to a saved layout).
- By hand, the Tools menu: Level settings, Editor options, Edit keyboard layout (and its message when the keys are not
  loaded), Start Wad Tool and Start Sound Tool, with a saved level (the tool opens it) and with an unsaved one.

## Windows run 2 fixes
- WIN2-A: the start of WadTool and SoundTool (report item 16) and the tool tests of
  report items 7 and 10.
- Run `WadToolStartupGraphTests` and `SoundToolStartupGraphTests`: they build the real dialogs and resolve the command
  host, the main window (not shown) and the agent controller. The test hosts of WadTool, SoundTool and the program
  container of `TombEditorCompositionTests` now report a dependency cycle through factory registrations as an
  exception that names the cycle (`Tests/Shared/FactoryCycleGuard.cs`), so such a cycle fails a test instead of
  hanging the run; run the whole of WadTool.Tests and SoundTool.Tests and `TombEditorCompositionTests` once to see that
  no test meets one.
- Run WadTool.Tests `WadToolUndoTests.EveryActionThatChangesTheWadUndoesAndRedoesThroughTheHost_...` (it has cases for
  `animation.setStateChanges`, `animation.setCommands`, `sprite.add`, `sprite.replace`, `sprite.remove` and
  `sprite.align` now) and `WadToolUndoSafetyTests.EveryCommandThatIsNotAQueryIsClassifiedByWhatItDoesToTheHistory`.
- Run again the tests of the report that the earlier fix brought up to date: SoundTool.Tests `MainWindowStyleTests`;
  WadTool.Tests `WadToolWindowBindingTests`, `WadToolCommandTests`, `WadToolAgentSwitchTests`.
- By hand: start WadTool and SoundTool in Debug and in Release; the main window opens within a few seconds; open
  Options > AI agents in each, turn the agent on and off, close and start again.

## Windows run 2 fixes
(Items 1 to 6, 8, 9 and 11 to 15 of `docs/windows-report.md`.) The fixes of those
items are the ones of the two sections "Fixes of the first Windows run" and "The tool failures of the first Windows
run" above; run their checks if run 2 did not. Two changes are new:
- The check that every agent argument that may be null can be left out now runs for every tool:
  `EveryArgumentThatMayBeNullCanBeLeftOut` of `TombEditorAgentReferenceTests`, `WadToolAgentReferenceTests`,
  `SoundToolAgentReferenceTests` and `ProjectAgentReferenceTests` (they pass on Linux too).
- `TombEngineCompiledOutputGoldenTests.TheCompiledSectionsAreWhatTheGoldenSays` (16 rows): the dump sums up the Lua
  property script by the text of its lines, and adds `ends=CRLF` when the script has CR in it. No golden changed; on
  Windows the rows must pass without the variable, and no row may show `ends=CRLF`.

The tests of the report that failed and must pass now: TombEditor.Tests `TombEditorAgentRulesTests`,
`TexturingCommandTests.ApplyTexturesTheFloorsThatTheRuleTakes_AndOneUndoTakesTheRunBack`, the
`TheCore...EnglishText(s)_AndTheGroupClaimsNoLegacyCommand` tests of `SeamQueryTests`, `PathfindingQueryTests`,
`TextViewQueryTests`, `BlueprintCommandTests`, `LightingAssistantQueryTests` and `PlayabilityQueryTests`,
`TombEditorAgentEndToEndTests`, `FirstLevelWalkthroughTests`, `LevelDataCommandTests`, `Undo/TriggerAddUndoTests`;
DarkUI.WPF.Tests `TokenConsumersTests`; TombIDE.Core.Tests `AgentRelayStartupTests` and
`ProjectCreationTests.TheShippedPackagesInstallAProjectThatOpens` (all rows, virus scanner on); TombIDE.Tests
`NewProjectViewTests`; TombIDE.ScriptingStudio.Tests `MenuAccessKeyTests`, `StepOrderTests`, `FlushGuardTests`,
`CoreCommandsTests`, `StatusBarTests`; TombLib.Data.Tests `PngWriterGoldenTests` and `TombLibDataReferenceTests`;
TombLib.Scripting.Tests `WorkbenchArchitectureTests`.

## Change notices of the level as messages (P35-J2)
- Run `EditorForwardingTests` (3 new methods, written on Linux and never run:
  `AChangeNoticeThroughTheEditorReachesTheServicesOfTheSessionBeforeTheLegacySubscribers_...`,
  `AChangeAnnouncedOnTheDocumentReachesTheLegacySubscribers_...`, `AChangeOfAGroupThroughTheEditorAnnouncesEachOfItsObjects`;
  and the changed `LevelSettingsAppliedThroughTheEditor_...` and `AReloadedFileOfTheLevel...`). Run
  `Characterization/*`, `CommandEffectsTests`, `CommandEffectsThroughTheHostTests`, `UndoRoundTripTests` and
  `UndoRoundTripThroughTheHostTests` without regenerating: no golden may change, in particular the place of
  `HasUnsavedChangesChangedEvent True` before the first change notice, and `SelectedObjectChangedEvent` between it and
  `ObjectChangedEvent Remove` (`SplitSectorObjectOnSelection*`). A difference is a bug of this change: report it, do
  not regenerate. Run `Undo/*`, `RoomStructureUndo/*`, `Composition/*`, `Surfaces/*` (`CommandStateRelayTests`),
  `FileWatching/*`, `BatchBuild/*`, `Agent/*` and `Undo/DeletionNoticeTests` (its search window part).
- By hand: edit a saved level (move an object, raise a sector, retexture a face, add and delete a room, change a room
  property, add a wad in the level settings): the title bar shows the asterisk at the first edit, the 3D view, the
  room list, the trigger list and the search window (scope "All objects") follow each edit. Select an object and
  delete it: the selection and its bookmark go. With the statistics bar shown, the counts follow the same edits. With
  "Reload resources automatically when changed" on, add a texture in the level settings and change its file on disk:
  it is loaded again. Autosave on with a short interval: a saved level writes no backup; after an edit the backup
  comes one interval later; save, wait, edit again: backups come again; toggle the autosave switch off and on while
  the level has unsaved changes: backups resume.

## Lighting of the rooms off the editor (P35-K)
- Run `EditorForwardingTests` (3 new methods, written on Linux and never run:
  `TheLightingOfTheEditorIsTheOneOfTheSession_...`, `ANewLevelHasALightingOfItsOwn_...`,
  `AnUndoLightsTheRoomsThatItRestoredThroughTheLightingOfTheSession`, and the existing
  `ASwitchToTheLightingModeRelightsTheRoomsThatWaitForIt_BeforeTheViewsHearTheSwitch`), `EditorLightingGatewayTests`,
  `WpfLightingRegressionTests`, `Undo/ObjectDeleteUndoTests`, `Undo/*`, `RoomStructureUndo/*` and `Agent/*` (the
  `lights.*` commands). Run `Characterization/*` (the room geometry goldens), `CommandEffectsTests`,
  `CommandEffectsThroughTheHostTests`, `UndoRoundTripTests` and `UndoRoundTripThroughTheHostTests` without
  regenerating: no golden may change. Run `Composition/*` (the Debug container builds the scoped `ILevelLighting` with
  `ValidateOnBuild`).
- By hand, in the geometry mode: move a light, change its color, delete it and undo: the room is not relit (the light
  of the 3D view stays as it was); enter the lighting mode: the rooms that changed are relit at once. In the lighting
  mode: move, recolor, add and delete lights, change the ambient light of a room (room properties and the ambient light
  editor), move a light into another room, undo and redo each: the light follows at once, both rooms of a move.
- By hand, the preview quality: switch "High quality light preview" in the options, in the geometry mode and then in
  the lighting mode: the rooms are marked and relit when the lighting mode is entered, or relit at once in the lighting
  mode. Change the light quality of the level (level settings) with the high quality preview on: the rooms follow.
- By hand, a new level and an opened level: the lighting mode lights their rooms; the agent command `lights.relight`
  lights rooms in every mode.

## Windows run 2 report fixes (WIN3-A)
- Items of docs/windows-report-2.md: 1 (TombIDE did not start), 2, 3, 4, 5, 7,
  9, 10 and 20.
- Run `ShellCommandHostTests` (TombIDE.Tests; the test of the whole composition needs Windows), `ProjectAgentBridgeTests`,
  `StatisticsBarViewModelTests`, `LegacyConfigurationReaderTests`, `SoundToolStartupGraphTests`, `SoundToolUndoTests`,
  `TombLibWpfViewTests` and `ProjectCreationTests.TheShippedPackagesInstallAProjectThatOpens` with Microsoft Defender
  on (the TRNG row is inconclusive with the reason when Defender refuses `tomb4.exe`, and passes when it does not).
- By hand, TombIDE: it starts. On the Levels page, F2 (Rename Level) and Delete still act on the selected level, as do
  the Level menu and the context menu of the list; the key list of the settings shows them. On the Game page, Rename
  Launcher, Change Icon and Change Splash still open their dialogs. Over the projects bridge, `levels.rename`,
  `levels.delete`, `game.renameLauncher`, `game.changeIcon` and `game.changeSplash` still work by their names.
- By hand, Tomb Editor close: start, open the command palette (its key or the Search commands box), close it with
  Escape or by opening a menu; then Alt+F4, "Close window" on the taskbar, a posted `WM_SYSCOMMAND SC_CLOSE` (Spy++
  or a script) and UI Automation's WindowPattern.Close each close the editor, with the unsaved changes prompt when a
  level has changes (Cancel keeps the editor open). The same with the palette left open. With a modal dialog open
  (Options), Alt+F4 closes the dialog, not the editor. If SC_CLOSE was still ignored before this fix in a Spy++
  trace, note which window procedure handled it: the cause was not found without Windows.
- By hand, settings import: with an old `TombEditorConfiguration.xml` whose `AutoSave_NameSeparator` is one space,
  start once without a `TombEditorSettings.json`: the JSON has no `autoSave.nameSeparator` (the space is the default)
  and no `editor.stepHeight`; the import reports only the settings that differ from the defaults. Start again: still no
  `editor.stepHeight`. Choose another step height in the statistics bar: it is written; choose 256 again: it is
  written as 256.
- By hand, Options: open Tools > Editor options, move and resize the dialog, close it with OK, Cancel or the Close
  button; open it again: it opens where it was, at that size. After a restart too: `state.windowPlacements` has an
  `Options` entry.
- By hand, the empty state of the texture map (Textures panel of a level without textures): a click on the hint
  reaches the map, as a click beside it does.

## WadTool interactive operations on cores and prompts (WT-GOD-4)
- `WadActions.cs` is gone: the main window asks through `IWadFilePrompts` and
  `IWadObjectPrompts` and calls `WadFileService` and `WadContentService`; the editors ask through `MeshFilePrompts`,
  `AnimationFilePrompts` and `ReferenceLevelPrompt`; the item editors open through the `EditorLauncher` of WT-GOD-5
  and the Lua properties through `LuaPropertiesLaunch`.
- Run `WadTool.Tests` in full, especially `WadToolUndoSafetyTests` (the copy questions, the reference wad of a test
  through `WadToolTestHost(referenceWad:)`), `WadToolAgentSwitchTests`, `WadToolShellStateTests`,
  `WadToolCommandTests`, `WadToolActionTests`, `WadToolCompositionTests`, `WadToolStartupGraphTests`,
  `WadToolAgentBridgeTests` and `WadToolWindowBindingTests`.
- By hand in WadTool (Debug): New wad (game version window, the question about unsaved changes); Open destination and
  source (file dialog, recent list, a legacy wad that asks for missing files); Save and Save As (Save As of an untitled
  wad reads it back as the destination; Save As to another file adds it to the recent list); Convert to TombEngine
  (file dialog, the saved wad opens).
- By hand, copy objects with and without "other slot": a free slot copies silently; an occupied slot asks Yes/No/Cancel
  and No opens the slot window; copy two objects where the first is occupied and pick the second one's own slot for it:
  the second goes straight to the slot window, which hides that slot, and both are copied; a Lara of an older game into a TombEngine wad asks about the reference Lara. New
  moveable, static and sprite sequence (slot window; an occupied slot is refused), Change slot, Delete (confirmation).
  Load and unload the reference project; the animation editor's sound toggles ask for a project when none is loaded.
- By hand in the editors: mesh import and export in the mesh, skeleton and static editors (file dialog, the settings
  window with the last preset, a non-ANSI path asks again); animation import from .anim, .trw and a 3D model (the
  picker when the file has several animations), export to .anim, and the batch import of the animation editor's menu.

## WadTool editor sessions (WT-GOD-5)
- A launcher opens every item editor in an editor session of its own, with its
  own undo stack and messenger; the editor signals left the hub of the tool object for messages of the session and
  events of the panels; the anim commands and state changes windows belong to the session of the animation editor.
- Run `WadTool.Tests` in full, especially `WadToolCompositionTests` (the launcher and `EditorToolWindows` under
  `ValidateOnBuild`, over the dialog host that `AddDialogHost` registers), `WadToolStartupGraphTests` (the real
  launcher resolves through the command host), `AnimationEditorToolsTests` (closing the animation editor closes its
  tool windows; ending an editor session closes its own and leaves another editor's open),
  `WadToolStaticEditorTests`, `WadToolUndoSafetyTests`, `WadToolAgentBridgeTests` and `WadToolCommandTests`; with
  `TOMBEDITOR_VK_VALIDATION=1` also `MeshEditorWindowViewModelTests`,
  `PanelRenderingAnimationEditorTests`, `PanelRenderingSkeletonTests` and `PanelRenderingStaticEditorTests`.
- By hand in WadTool (Debug), each editor from the main window: a static (move a light, select another light, Edit
  mesh: undo in the mesh editor, accept), a moveable (transform a bone, undo and redo, pick the gizmo, open Anim
  commands and State changes, play a state change with chained playback, load the reference level from the sound
  toggle, accept), a sprite sequence, the skeleton editor (pick a bone, move its offset, Choose mesh, Edit mesh), the
  mesh editor of the Tools menu and the debug one. Accept: the history ends with the barrier and the title shows the
  unsaved mark; cancel: neither. Reopen the animation editor: its undo is empty and its tool windows are closed.

## Windows run 2 report fixes (WIN3-B)
(Items 6, 8, 12 to 17 and 22 of `docs/windows-report-2.md`.) No golden changed;
do not regenerate any.
- TombEditor.Tests: `CommandEffectsTests.TheCommandDoesWhatTheGoldenSays` with the `NewLevel` golden as it is, and
  `EditorForwardingTests.ANewLevelSetOnTheEditorIsOpenedThroughTheOpener_...`, which now compares every event of a new
  level with the golden's order, the undo event included.
- TombEditor.Tests: `TombEditorAgentRulesTests` (the run of `geometry.join-halves` detaches the floor halves of its area
  first), `SurfaceParityTests` (the old menu gives the four Detach/Join halves items the rule of the sector commands),
  `InteractiveCommandHostTests.DisposingTheContainerDoesNotDisposeTheEditor`,
  `SurfaceTriggerTests.AClickOnAnItemWhoseRuleChangedWithoutANoticeDoesNotRunTheCommand`,
  `TexturingCommandTests.ReplaceMovesTheFacesOfATileToAnother_...` and
  `ObjectsCommandTests.TheEditOfAnObjectIsReadBackByGet_...`.
- DarkUI.WPF.Tests: `DialogCenteringTests` at 125 percent and at 100 percent, `ASavedPositionSetWhenTheViewLoads_...`
  especially; TombLib.Workbench.Tests `WorkbenchDialogCenteringTests` (the placement kit of the tests changed).
- By hand, two monitors (primary at 100 percent, a second at 125 percent): Tomb Editor on the 125 percent monitor, Level
  settings moved to the 100 percent monitor and closed; move the main window down by 40 pixels, then by 100, and open
  Level settings each time: it opens at the same offset from the main window (40 and 100 pixels lower), with its size
  of 100 percent, not pushed up to the bottom of the work area. The other way round (main window at 100 percent, Level
  settings kept low on the 125 percent monitor): it opens inside the work area. Note whether the dialog jumps visibly
  as it opens.

## General commands out of Command.cs, the Modes group, the tool keys and the portal opacity claims (GF-09)
- The 42 entries of the type General moved to `GeneralInteractiveCommands`
  (`Commands/Modes`), claimed by the new Modes group, the View group (`ToggleFlyMode`), the Shell group (the quit, the
  palette panel, the in-place searches, the command palette) and the undo contributor (`Undo`, `Redo`); the Sectors
  group claims the three portal opacity toggles. Ids, titles, table order, keys and bodies are unchanged; the tool
  keys select their tool through `ToolOrder` of the mode slice.
- Run these with no golden change, and do not regenerate the goldens: `CommandCatalogTests`, `CommandEffectsTests`,
  `CommandEffectsThroughTheHostTests` (it now runs the General cases and the three portal opacity cases through the
  host, `Undo`, `Undo.after-edit`, `Redo` and `Redo.after-undo` included), `UndoRoundTripTests`,
  `UndoRoundTripThroughTheHostTests`, `DialogSkippedCommandTests`, `HotkeyLoaderTests`, `KeyBindings/*` and
  `EditorForwardingTests`.
- Run `ModesGroupTests`, `ViewGroupTests`, `ShellGroupTests`, `SectorGroupTests`, `TexturingCommandTests`,
  `CommandGroupSeamTests`, `InteractiveCommandHostTests` (the new
  `EveryInteractiveCommandIsClaimedByExactlyOneGroup`), `Undo/UndoBridgeHostTests` (the new
  `TheContributorClaimsTheLegacyUndoAndRedo_...`), `Undo/AgentUndoTests`, `TombEditorAgentRulesTests`, `Surfaces/*` and
  `Agent/TombEditorAgentReferenceTests`.
- Keyboard layout dialog: the General commands are listed in the same order, with the same titles and keys.
- By hand (QWERTY defaults): Escape (ends a placement; with none, drops the selected sectors and object and the
  highlighted split), F1 to F4 and F7 (2D map, geometry, face edit, lighting, object placement; the mode toolbar
  follows), Ctrl+Z and Ctrl+Y (and the Edit menu and toolbar Undo and Redo), Alt+F4 and File > Quit editor, Shift+Z and
  View > Toggle fly mode (the WASD message; Escape leaves), Shift+F1 to Shift+F4 (the search box of room options, item
  browser, imported geometry browser, texture panel), Ctrl+Shift+P and View > Command palette, ] and [ and the
  Transform menu's step height entries (the status bar shows the new step height), 1 to 9 held over a selection (the
  split highlight).
- By hand, the tool keys: bind SwitchTool1 to SwitchTool14 in the keyboard layout dialog; in the geometry mode they
  select selection, brush, shovel, pencil, flatten, smooth, drag, ramp, quarter pipe, half pipe, bowl, pyramid,
  terrain and portal digger; in face edit the first six select selection, brush, pencil, fill, grid paint and group and
  the seventh turns the texture fixer on and off; on the 2D map they do nothing. The tool palette follows.
- By hand, the palette panel: its Sample from textures and Reset buttons.
- By hand, the toolbar's portal opacity buttons (none, solid faces, traversable faces) on a selected portal (one
  Ctrl+Z each) and their message with no portal selected.

## Event hub off the editor (P35-M)
- Run `EditorForwardingTests` (all; 3 new methods, written on Linux and never run:
  `TheEventsOfTheEditorAreTheEventsOfTheHub_InBothDirections`,
  `ARoomThatLeftTheLevelLeavesTheSelection_AndTheSubscribersHearTheNewRoomAndTheCameraBeforeTheRoomList`,
  `AChangeOfTheConfigurationSelectsTheToolThatTheSettingsKeep_BeforeTheSubscribersHearOfTheConfiguration`; the
  existing removal, room, camera, compile and statistics methods now run through the moved reactions). Run
  `Characterization/*` (the room goldens record the `ResetCameraEvent` of the selection repair and the order of the
  selection and the bookmark), `CommandEffectsTests`, `CommandEffectsThroughTheHostTests`, `UndoRoundTripTests` and
  `UndoRoundTripThroughTheHostTests` without regenerating: no golden may change. Run `Composition/*` (the Debug
  container builds the new hub and the scoped `SelectionRepair` with `ValidateOnBuild`), `Surfaces/*`, `Undo/*`,
  `RoomStructureUndo/*`, `Agent/*` and `EditorLightingGatewayTests`.
- By hand, rooms: select several rooms on the 2D map with the selected room among them, delete the selected room: the
  next kept room is selected and the camera frames it; delete a room that is selected but not first: the selected room
  and the camera stay; delete every selected room: the room the level opens with is selected. Undo each.
- By hand, objects: select and bookmark an object, delete it: the selection and the bookmark are cleared; undo.
- By hand, settings: change the tool, then the options (any setting) and apply: the tool stays; with the statistics bar
  hidden, show it from the options: it counts at once; build the level: the box, overlap and texture counts appear.
- By hand, "Select previous room" (Ctrl+Tab) after switching between two rooms, and after deleting the previous room
  (the command says that the previous room was deleted); save and reopen a level: it opens with the room that was
  selected.

## Undo steps of the portal, Texture sounds and Bump maps windows (UNDO-GAPS)
- The portal window makes one undo step on OK when it changed the effect or a
  reflection (the step of the Toggle opacity commands and `objects.edit`); the Texture sounds and Bump maps windows make
  one undo step of the level settings per opening, pushed when the window closes, with the old squares and the old
  custom bump file of every texture they changed.
- Run in `TombEditor.Tests`: `PortalWindowViewModelTests`, `FootStepSoundsWindowViewModelTests`,
  `BumpMapsWindowViewModelTests` (new, Windows only), and `PortalPropertyUndoTests`, `LevelSettingsUndoTests`,
  `TexturingCommandTests`, `TombEditorAgentRulesTests` (the `useFloor` text of `rooms.crop` in the committed
  `AgentCommands.txt` was edited on Linux to the description of the catalog).
- By hand in Tomb Editor (Debug), on a Tomb Engine level:
  - Portal window: double-click a portal, change the effect and two reflections, OK: one step named "Edit portal"
    (from the Edit object command it carries the name of the command); Ctrl+Z puts all back, Ctrl+Y applies all
    again. OK without a change and Cancel leave the undo list as it was. Toggle opacity, then the window, then Ctrl+Z
    twice: the first undo takes back only the window, the second only the opacity.
  - Texture sounds window (texture panel): assign two sounds to two selections, close with OK: one step named "Texture
    sounds"; Ctrl+Z restores both selections, Ctrl+Y applies both. Closing with the title bar button does the same
    (the window has no Cancel; Esc is OK). Opening and closing without a change adds no step.
  - Bump maps window (TR4, TRNG or TEN): assign levels, then pick a custom bump file for another texture, close: one
    step named "Bumpmaps"; Ctrl+Z restores the levels and removes the file, Ctrl+Y applies both. Remove a custom file:
    Ctrl+Z brings it back. Open the file picker on a texture without a file and cancel it: no step.

## Geometry, Sectors and Textures commands out of Command.cs (GF-10A)
- The 70 entries of the type Geometry moved to
  `GeometryInteractiveCommands.AddTo`, the 17 of the type Sectors to `SectorInteractiveCommands.AddTo` (both in `Commands/`,
  beside their groups) and the 28 of the type Textures to `TexturingInteractiveCommands.AddTo` (`Commands/Texturing`);
  Command.cs declares no entry now. Ids, titles, table order, keys, claims and bodies are unchanged; the remap and the
  search of textures get their bodies from Command.cs.
- Run these with no golden change, and do not regenerate the goldens: `CommandCatalogTests`, `CommandEffectsTests`,
  `CommandEffectsThroughTheHostTests`, `UndoRoundTripTests`, `UndoRoundTripThroughTheHostTests`,
  `DialogSkippedCommandTests`, `HotkeyLoaderTests` and `KeyBindings/*`.
- Run `SectorGroupTests` (its claim test now checks each group with `InteractiveClaim.Verify`), `TexturingCommandTests`,
  `InteractiveCommandFamilyTests` (three new rows: Geometry, Sectors, Textures), `CommandGroupSeamTests`,
  `InteractiveCommandHostTests`, `Surfaces/*` and `Agent/TombEditorAgentReferenceTests`.
- Keyboard layout dialog: the Geometry, Sectors and Textures commands are listed in the same order, with the same titles
  and keys.
- By hand (QWERTY defaults), geometry mode with sectors selected: Q, A, W, S, E, D, R, F with and without Shift and Alt
  (raise and lower, smooth with Alt), Y, H, U, J (the diagonal steps), P (Add portal; with two candidate rooms, the
  room chooser), Ctrl+3 and Ctrl+5 (grid walls), Ctrl+Alt+A to Ctrl+Alt+H (the random floors and ceilings),
  Ctrl+Alt+I and Ctrl+Alt+J (average); Q and A with an object selected move the object. The Geometry menu: every entry
  from Smooth random floor up to Grid walls in 5 (squares), Flatten floor and ceiling, Reset all geometry. Undo each.
- By hand, the Sector Options panel: floor, ceiling, wall, the diagonal steps and wall, box, death, monkeyswing, the four
  climb sides, not walkable, beetle and triggerer, force solid floor.
- By hand, face edit: Shift+1, Shift+2, Shift+3 (blend mode, double-sided, invisible), the rotate and mirror keys of the
  selected texture, Ctrl+Alt+T, Ctrl+Alt+V, Ctrl+Alt+W (texture floor, ceiling, walls), Ctrl+Alt+R (Remap texture),
  and the Textures menu: Add, Remove all, Unload all, Reload all, Convert all to PNG, Remap, Texture floor, walls and
  ceiling, Clear all in room and in level, Search textures, Edit animation ranges.
- By hand, the toolbar's three portal opacity buttons on a selected portal (one Ctrl+Z each).

## WadTool mesh editor parts and animation editor parts (WT-GOD-6)
- The mesh editor view model owns a part per area (`MeshEditorTree`,
  `MeshEditorTextureList`, `MeshEditorVertexTools`, `MeshEditorFaceAttributes`, `MeshEditorSphere`,
  `MeshEditorChanges`) and the window binds to them by path; its editing rules are in `TombLib.Data`
  (`TombLib.Wad.MeshEditing`). The animation editor's sound preview (`AnimationSoundPreview`) and keyframe edits
  (`KeyFrameEdits`) left its partials.
- The animation editor has a part per area too (docs/wadtool-architecture.md, section 4.5). `AnimationEditorBindingTests`
  finds a binding without its member, but not a wrong look: play a chain with a blend, drag the gizmo, and use the menus.
- Run `WadTool.Tests` in full, especially `MeshEditorWindowViewModelTests` (with `TOMBEDITOR_VK_VALIDATION=1`),
  `MeshEditorSwatchTests`, the mesh editor style tests, `WadToolUndoSafetyTests` and `WadToolWindowBindingTests`;
  watch the debug output of the mesh editor for binding errors.
- Run `DarkUI.WPF.Tests` `HostCSharpColorTests`: its allow-list names `MeshEditorVertexTools.cs` for the white
  starting vertex color, which moved there from the view model.
- By hand in WadTool (Debug): the mesh editor of the Tools menu, every mode (paint and Alt to read, apply to all),
  search and Find texture, the texture buttons (add, replace, delete, export, rotate, mirror, materials, animated
  textures), import, export and rename, undo and redo, OK (the unsaved mark only after an edit); the mesh editor of an
  object and of the static and skeleton editors (Cancel, accept). In the animation editor: Interpolate, Reverse,
  Mirror, Delete every nth frame, both Resample commands, and the sound preview under each condition.

## WadTool without the tool object (WT-GOD-7)
- `WadToolClass`, its hub, `IWadDocument` and `IWadSelection` are deleted: the
  commands, the shell and the dialogs read the workspace (`IWadWorkspace`), the document state and tree selection of
  each wad session and the reference level service. The animated texture editor works on a wad session and follows
  its messages; the mesh editor's Animated textures button binds to `TextureList.AnimationRangesCommand`.
- Run `WadTool.Tests` in full, especially `WadToolCompositionTests` (one test renamed), `WadToolShellStateTests`,
  `WadToolCommandTests`, `WadToolActionTests`, `WadToolUndoTests`, `WadToolUndoSafetyTests` (the animated texture, mesh
  editor and Lua properties tests), `WadToolKeyBindingTests`, `WadToolAgentBridgeTests`, `WadToolAgentSwitchTests`,
  `WadToolAgentEndToEndTests`, `WadToolStartupGraphTests`, `WadToolWindowBindingTests`, `AnimationEditorPanelTests`
  and `MeshEditorWindowViewModelTests`; watch the debug output of the mesh editor for binding errors.
- By hand in WadTool (Debug): New, Open (destination and source), Save, Save As, close of the program with unsaved
  changes; the title, the trees, the statistics and the Save and Save As items follow each step. The recent list: open
  a wad from it, clear it.
- Drag and drop: the WPF main window has no drop handler for wad files (no `Drop` or `AllowDrop` in `WadTool`); a wad
  dropped onto a tree or the window does nothing, as before this change.
- The reference level: load from the menu and from the label, unload, restart (it loads again); the animation editor's
  sound preview with it.
- Every editor window: open and accept, then open and cancel, each of the animation, skeleton, static, sprite sequence
  editors, the mesh editor of the Tools menu and of an object, the mesh editor and chooser of the static and skeleton
  editors, the Lua properties (accept after an edit marks the wad unsaved; the close box restores the values).
- Tools > Animated textures and the Animated textures button of the mesh editor (TombEngine wad): change a set and
  close; the wad is marked unsaved. Close without a change; it is not.
- Selection menu: the conversions run on the objects selected in the destination tree and are unavailable while the
  main selection is in the source tree; Delete and copy from the source take the selected objects.

## Command.cs retired, the command table classes renamed to Interactive (GF-10B)
- Command.cs is gone. `CommandHandler` (the lookup, the static constructor and the
  bodies that open windows of feature slices) is `TombEditor/CommandHandler.cs`; `CommandType`, `CommandObj` and
  `CommandArgs` are in `TombEditor/Commands` (namespace `TombEditor.Commands`). `LegacyCommandContributor` is deleted:
  every entry of the table is declared by the group that claims it. The classes of the table are renamed from `Legacy*`
  to `Interactive*` (`InteractiveCommandTable`, `InteractiveCommandDescriptors`, `InteractiveCommandStates`, the
  `<Family>InteractiveCommands` blocks). Ids, titles, table order, keys, menus and settings are unchanged.
- Run these with no golden change, and do not regenerate the goldens: `CommandCatalogTests` (only the last,
  path-keyed line `Commands/CopyPaste/ClipboardInteractiveCommands.cs: Copy` changed, by a script that reproduces the
  scan), `CommandEffectsTests`, `CommandEffectsThroughTheHostTests`, `UndoRoundTripTests`,
  `UndoRoundTripThroughTheHostTests`, `DialogSkippedCommandTests`, `HotkeyLoaderTests` and `KeyBindings/*`.
- Run `Composition/*`, in particular `InteractiveCommandHostTests` (the renamed `LegacyCommandContributorTests`; the
  guard `EveryInteractiveCommandIsClaimedByExactlyOneGroup` replaces the check that the legacy contributor declared
  nothing), `CommandGroupSeamTests` (the stand-in groups now claim everything that the Shell and View groups claim,
  and `AGroupClaimsByTypeAndByName_SoALaneCanTakeACommandOfAnotherType` checks that the excluded `DrawPortals` is in
  no catalog), `InteractiveCommandFamilyTests`, the group tests, `Undo/UndoBridgeHostTests`, `Surfaces/*`,
  `CommandPalette/*` and `Agent/TombEditorAgentReferenceTests`.
- By hand: start Tomb Editor and open a level. Every menu of the main window shows its items with their shortcut
  texts, and the items run; the toolbar buttons run and their toggles show their state; a few keys of each family (Q/A
  raise and lower, Ctrl+Z/Ctrl+Y, F1 to F4 the modes, Ctrl+S save, Delete). The keyboard layout dialog lists the commands in the same order with the same titles and keys. The command
  palette (Ctrl+Shift+P by default) lists the commands with their shortcuts and runs one. The Level settings and
  Options windows, Remap texture, Search textures, Search (Ctrl+F), Room properties and the object transform open
  from the menu (their bodies are passed in by `CommandHandler`).

## Sounds list, reloads, the selection and the compile undo step (AG-GAPS-4)
- New agent commands `sounds.list`, `resources.reload` (off by default in
  Auto) and `view.selection`; what `level.compile` and `level.play` fill in the level settings is now one undo step.
  The menu commands Reload all wads and Reload all sound catalogs moved into `WadAndCatalogFiles`; the sound list of
  the level settings window takes its rows from `LevelSounds` of TombLib.Data; Build level and the batch build fill in
  the settings as before.
- Run in `TombEditor.Tests` (new, Windows only): `LevelDataCommandTests`
  `TheSoundListNamesEachSoundWithItsCatalog_AndTheSelectedSoundsThatNoCatalogHolds` and
  `AReloadReadsTheFilesAgainWithoutAnUndoStep_AndListsTheFilesThatDidNotLoad`, `NavigationCommandTests`
  `TheSelectionIsReadWithoutChangingIt_TheSectorsAsAnAreaWithItsCells_AndAnObjectWithItsAddress`, and
  `LevelBuildCommandTests` `WhatACompileFillsInTheLevelSettingsIsOneUndoStep_ThatTheUndoTakesBack` and
  `APreviewPlaySetsTheFastModeForItsCompileOnly_AlsoWhenTheCompileFillsInTheSettings` (they compile the fixture into
  a temporary folder; the outcome may be a failed compile, only the undo step and the fast mode are checked). Run
  `LevelDataCommandTests`, `NavigationCommandTests`, `LevelBuildCommandTests` and `TombEditorAgentRulesTests` in full
  (the committed `AgentCommands.txt` was regenerated on Linux), and `Agent/*`, `Undo/LevelSettingsUndoTests` and
  `Surfaces/*`.
- By hand in Tomb Editor (Debug): Items > Reload all wads and Reload all sound catalogs with a wad file renamed on the
  disk (the error dialog as before, the item list follows); the Sound Infos page of the level settings window with
  its filter, a selected sound that no catalog holds (its row "[ Not present in any of loaded catalogs ]") and the
  sample counts as before; Build level on a level without a sound catalog (the default catalog is loaded and the
  message lists it, as before, with no undo step) and the batch build of a level.

## Agent gaps of WadTool and TombIDE (AG-GAPS-5)
- New commands: `wad.validate` (WadTool), `files.read` (Scripting Studio
  bridge) and `levels.setStartupFile` (projects bridge, off by default in Auto); `wad.new` takes only one of TR1, TR2,
  TR3, TR4, TR5 or TombEngine as its game version; the Animation Fixer reads its conditions from `WadAnimationRules`.
- Run `WadTool.Tests` `WadToolValidateCommandTests`, `CommandNamesTests`, `WadToolCommandTests`,
  `WadToolAgentBridgeTests` (the `AgentCommands` golden has `wad.validate`), `WadToolAnimationDetailTests` and
  `WadToolAgentEndToEndTests`.
- Run `TombIDE.ScriptingStudio.Tests` `Agent/AgentFileCommandsTests` (the four `files.read` tests, one on a
  Windows-1252 file),
  `Agent/AgentBridgeTests` and `Agent/StudioAgentEndToEndTests` (the list of the studio has `files.read`).
- Run `TombIDE.Tests` `Agent/LevelCommandsTests` (`TheStartupFileOfALevelIsAPrj2FileOfItsFolder_OrNoneForTheFileWrittenLast`)
  and `Hosting/ProjectAgentBridgeTests`.
- By hand in WadTool (Debug): Tools > Animation Fixer on a moveable with a broken next animation, end frame and state
  change; each check box fixes what it did before.
- By hand with an agent: `wad.validate` on a wad with a known broken animation lists it with its animation index;
  `files.read` on a script with unsaved typing answers the typing (`isUnsaved` true) and opens no tab, and on a closed
  TR4 strings file with accented letters answers them as the editor shows them; and
  `levels.setStartupFile` on a level with two `.prj2` files changes the file in the level details of the Level Manager
  at once, and `levels.build` builds that file.

## Windows run 3 fixes
- Run the tests that failed in `docs/windows-report-3.md`, items 3.3.1 to 3.3.11, once more:
  TombEditor.Tests `LevelBuildCommandTests`, `PortalWindowViewModelTests`, `ObjectsCommandTests`,
  `TombEditorAgentRulesTests`, `LevelDataCommandTests` and `FirstLevelWalkthroughTests`; WadTool.Tests
  `AnimationEditorToolsTests`, `MeshListSearchBoxTests` and `ToolBarSeparatorTests` (at 125 percent too);
  TombIDE.ScriptingStudio.Tests `DockPanelMenuIconTests`. All of them pass now. New: WadTool.Tests
  `ConversionResultReporterTests` and `AnimationToolWindowDiscardTests`, TombEditor.Tests `SectorTriggerPlacesTests`.
- By hand in WadTool: open a wad, and the log has no `JsonException` (item 6.12). In the animation editor, open Anim
  commands and close it with the title bar: the title gets no `*` and closing the editor asks nothing (item 6.14). The
  same with Cancel, and with Cancel of State changes. Add a command, close without OK: the command is gone from the
  timeline and there is still no `*`. Add a command and press OK: `*`, and Undo takes it back.

## Merge with the renderer branch
1. Done: the room shaders, rebuilt with `dotnet build -t:CompileDesktopShaders` in `TombLib/TombLib.Rendering.Graphics`.
   The target needs `dxc` and `spirv-cross` from the Vulkan SDK and `fxc` from the Windows SDK on the path, the Vulkan
   SDK first: the `dxc` of the Windows SDK has no SPIR-V support.
2. Then the pixel tests on each backend, with `TOMBEDITOR_RHI` set to `DX11` and to `OpenGL`:
   `dotnet test Tests/TombEditor.Core.Tests -p:WindowsRendererTests=true --filter TestCategory=LevelRendering` and
   `dotnet test Tests/TombLib.Rendering.Graphics.Tests -p:WindowsRendererTests=true --filter TestCategory=PreviewRendering`.
   `SelectionMaskTests`, `SelectionHalvesRenderingTests` and `SplitArrowRenderingTests` check the storage buffer.
3. The 27 new lines of `Tools/CloudSession/linux-test-baseline.txt`, with `TOMBEDITOR_VK_VALIDATION=1`: `LevelViewportTests`,
   `WpfTextureMapViewTests`, `ContentBrowserViewTests`, `ItemBrowserViewTests` (TombEditor.Tests),
   `WadToolWindowBindingTests` (WadTool.Tests) and `NativeRenderingPanelTests` (TombLib.Tests). Also
   `ImportedGeometryBrowserViewTests`, `LevelSettingsUndoTests`, and the panel tests in `Tests/WadTool.Tests/Controls`.
4. By hand, Tomb Editor, once per graphics API (Options, 3D window; restart): the title names the API; a rectangle, a shape
   (Ctrl+Shift+drag) and a diagonal half show the selection and its arrows; split highlights and the half markers.
5. By hand, Tomb Editor: paint a face with "Draw seam cracks" on and see the tint follow; a double-sided face shows its back
   in the texture view and not in the geometry view; the object brush wheel (Alt, Shift, Ctrl+Shift).
6. By hand, Tomb Editor: a texture, a wad and an imported geometry whose file is gone show one message, trimmed in a
   narrow panel, with the whole path in the tooltip; a click offers a replacement.
7. By hand, Tomb Editor: change the visibility, the lighting model and the alpha test of an imported geometry, undo and
   redo; the same for the depth of field of a flyby camera.
8. By hand, WadTool, once per graphics API: the title names the API; picking and the gizmos in the mesh, skeleton, static
   and animation editors; undo of a drag of the bounding sphere; the field of view in the options.
9. An old `TombEditorConfiguration.xml` with `Rendering3D_Backend` set to `OpenGL` imports as OpenGL.

## Run 5: the fixes of run 4
docs/windows-report-4.md. Short run: only what the fixes touch.

1. By hand, Tomb Editor, on Vulkan and on one other API, with the 3D view focused (click into it): Q raises the floor by one
   click, one Ctrl+Z takes one step back, and the log has each command once. Also Ctrl+Y, F2, F3 and Escape, and Q held
   for a second (one run for each repeat of the keyboard). With a command that opens a dialog, the dialog opens once.
   The arrow keys, PageUp and PageDown still move the camera and stop on release; fly mode still starts and ends.
   The same three ways where the key travelled twice by another path, each time Q or Ctrl+R once and one Undo step: click a tool
   in the floating tool palette and press the key without clicking the 3D view again; select an object, Shift+F1 (search in
   place) and Ctrl+R in its box, where typing, Backspace and Enter still work; float the Items panel, click its preview, and
   then its list, and press the key.
2. The same in WadTool: a shortcut in the 3D view of the animation editor runs once, and one Ctrl+Z takes back one step.
3. By hand, Tomb Editor: load an imported geometry and press "+" in its panel without clicking the geometry: the placed
   object has the model. Again after choosing an item in the Items panel.
4. By hand, Tomb Editor: open a level whose wad and texture are gone. The Content Browser names the wad and a click on it
   opens the file dialog; the texture panel shows the whole message at once. Reload a texture whose file has just gone and
   cancel the file dialog: the message stays.
5. WadTool, static editor: the "Rotation:" line shows all three angles.
6. By hand, Tomb Editor: undock a panel. Its title bar has the height, the icons and the colors of a docked one, also while
   the pointer is over a button. The whole bar moves the window, the top edge still resizes it, and maximize, restore,
   the menu and close work.
7. `TombEditorPostedKeyTests`, `WpfTextureMapViewTests`, `ContentBrowserViewTests`, `ImportedGeometryBrowserViewTests`
   (with `TOMBEDITOR_VK_VALIDATION=1`), `PortalWindowViewModelTests`, `DockCaptionTests`
   and `WadToolKeyBindingTests`, each project once.

## Run 6: the fixes of run 5

docs/windows-report-5.md. Short run: only what the fixes touch.

1. By hand, Tomb Editor: maximize an undocked panel, on the monitor with 100 percent and on the one with 125 percent. The
   whole title bar and the edges of the panel are on the screen. A drag of the bar, also at its lower edge, takes the window
   out of the maximized state. After restore the title bar is as before. Maximize once more after a restart with the panel
   maximized.
2. By hand, TombIDE: float the Script Catalog, click a row and press Ctrl+PageDown three times: the category changes each
   time and the tab stays. The same docked. Then an arrow key moves in the grid, and Ctrl+C copies the same column as after
   a change of the category with the box.
3. By hand, Tomb Editor: load a wad and press "+" in the Items panel without choosing an item: LARA is placed.
4. By hand, Tomb Editor: float the Items panel. With a file dialog open from it, the main window takes no input, and with
   one open from the main window the floating panel takes none. Close the dialog with OK and with Cancel: every window takes
   input again and Tomb Editor stays in front. Once with the folder dialog of the level settings too.
5. By hand, Tomb Editor: replace a missing texture with a file of another name through the message on the map: the list shows
   the new name.
6. `DockCaptionTests`, `ThreadWindowsBlockTests`, `ItemBrowserViewTests`, `WpfTextureMapViewTests` and
   `ScriptCatalogViewTests`, each class once.

## Run 7: the fixes of run 6

docs/windows-report-6.md. Short run: only what the fixes touch. Primary monitor at 100 percent, second monitor at 125 percent,
in the arrangement of run 6, unless a step says otherwise.

1. By hand, Tomb Editor: undock a panel and put it on the 125 percent monitor. The menu, maximize and close buttons work with
   one click each, and so does restore after maximize. Every row of the title bar drags the window, the lowest rows too, both
   normal and maximized, and the first row of the content below it does not. The only exception is the resize border at the top
   of a window that is not maximized: its first 5 rows (6 or 7 at 125 percent) resize it. All four edges and corners resize the
   window. The same on the 100 percent monitor, and once more after the panel was dragged from one monitor to the other and back.
2. The same buttons and drags on the 125 percent monitor in the other windows with the dock theme: the 2D map or the 3D view
   of Tomb Editor floated as a document, a panel of the animation editor of WadTool, and a panel and a script tab of
   TombIDE. The resize border of a floated document or script tab is 10 rows high (12 or 13 at 125 percent).
3. By hand, Tomb Editor: note the size of an undocked panel, maximize it, close Tomb Editor with the panel maximized and start
   it again. The panel opens maximized; restore gives the noted size and place. Do it on each monitor. Then maximize a panel
   by a drag to the top edge of the screen and repeat, and move a maximized panel to the other monitor with Win+Shift+Left or
   Right and repeat: after the restore it is on the monitor it was on last. Repeat the first case with TombIDE. If the owner
   agrees to change the scale: the move with Win+Shift once more with both monitors at 100 percent.
4. By hand, Tomb Editor: make the main window 1600 by 940 pixels on the 100 percent monitor and close it. Start it with the
   pointer on the 125 percent monitor: it opens with that size at that place. Close and start three times that way; the size
   stays. Then once with the pointer on the 100 percent monitor, and once closed on the 125 percent monitor and started with
   the pointer on the 100 percent one. Then close it maximized on the 100 percent monitor and start it with the pointer on the
   125 percent one: it opens maximized on the 100 percent monitor, and restore gives 1600 by 940. Note the place after the
   restore too. Last, leave the window half on each monitor, close it and start it with the pointer on either monitor: it opens
   on one of them, at once and without jumping between them.
5. The same start with the pointer on the 125 percent monitor in WadTool, whose main window shares the code, and in TombIDE
   and SoundTool, which have code of their own. A saved place on the monitor left of the primary one is not taken by
   SoundTool; that is known.
6. By hand, Tomb Editor: a dialog that remembers its place, such as the options, closed over a main window on one monitor and
   opened over the main window on the other, keeps its size (a quarter more pixels on the 125 percent monitor) and stands at
   the same place over the main window.
7. `ScriptCatalogViewTests` and `TreeSearchBoxTests` ten times each, and the whole `TombIDE.ScriptingStudio.Tests` project
   three times: no failure. Keep the hands off the keyboard for these, because other tests of the project read the real keys.
   Then run the four `CtrlPageDown` tests of `ScriptCatalogViewTests` five times while Shift is held down, which is what the
   old tests could not take: no failure. By hand, TombIDE: Ctrl+PageDown and Ctrl+PageUp in the Script Catalog and Ctrl+F in
   the Outline work as before.
8. `FloatingWindowChromeTests`, `FloatingWindowNormalBoundsTests`, `WindowChromeLayoutTests`, `DockCaptionTests`,
   `RememberedWindowPositionTests` and `WorkbenchKeyRouterTests`, each class once.
9. By hand, TombIDE: make the Options window small, open the AI agents page and unfold Advanced. The page scrolls to its last
   row, with the wheel too. The pages for the keyboard shortcuts and the theme still fill the window with one scroll bar.
10. By hand, Tomb Editor, with the Room Options panel open: delete room 0 of a level with several rooms. The slot stays empty
    in the list of rooms, and the room that is selected afterwards is a real one. Picking the empty slot in the list makes a
    room there. Search for a room by a part of its name: the room that was found is selected.
    Search for `1` with Enter pressed ten times: it steps through rooms only and makes none. With slot 0
    empty, search for a text that no room has and close the list: slot 0 stays empty.
11. By hand, Tomb Editor: build a new Tomb Engine level that has no sample folder. The build window shows a warning with the
    number of sounds left out. Raise a floor corner in a textured room and run `level.check` through an agent: `untextured`
    names the new faces.

The steps below belong to the work that came after the fixes of run 6. Start from a clean output folder.

Images and the text of the 3D views, without ImageSharp:

12. Start the four tools. The output has `runtimes\win-x64\native\libSkiaSharp.dll` and no `SixLabors*.dll`.
13. Tomb Editor, 3D view: room names, object labels and the status text with the default font, at 100 and 125 percent. Then a
    small font without bold, `Segoe UI Light`, and a room name with Chinese, Japanese, Korean and Cyrillic characters: no boxes.
    Thin strokes of small text are a little lighter than before; that is known.
14. WadTool: export a texture (mesh editor) and a sprite (sprite sequence editor) as PNG, BMP and JPG and open the files in
    another program. GIF is not offered. Type `x.gif` and `x.dds`: an error or a changed name, never a file of that name, and
    a file that has the name already stays as it is. A GIF still loads as a level texture.

Selection and clipboard (issue #1337):

15. Copy a flyby and paste it: the copy has the same sequence and the next number. Copy two flybys and a static together: all
    arrive, and one undo removes them. Paste into another level in the same window, into a second editor window, and after the
    first window was closed. Copy and paste a sector area, and rooms in the 2D map.
16. Object list: select three rows with Ctrl or Shift. All three are highlighted in the 3D view. Move them with Ctrl+arrow keys
    while the focus is in the list, delete them with one confirmation, and bring them back with one undo. Ctrl+click two
    objects in the 3D view: both rows are selected.
17. Select two light rows and delete one light with the right-click menu of the 3D view: the other stays selected, and the
    lighting panel shows its values at once. Delete two objects, undo, select both again, redo: nothing is selected, no error.
18. Select two ghost block rows and press Ctrl+C, then Ctrl+X: a message each time, and both stay. One ghost block alone is
    copied and cut as before.

Ported pull requests:

19. #1195: join two rooms with a wall portal, copy a raised sector and paste it beside the portal. The wall of the other room
    follows at once, and undo and redo restore both rooms. Repeat with a floor portal.
20. #1124: texture a wall with a group tool from an animated frame and compile for TR4 and Tomb Engine: all parts animate in step.
21. #1197: import a model with hard vertex color edges, set its lighting to vertex colors and compile for TR4: the edge stays hard.
22. #1332: "Copy internal name" in the properties of an item (Tomb Editor) and in the Lua properties window (WadTool), on a grey
    row too.
23. #1308: open the first of three flyby cameras of a saved level. The new buttons fit into the window, also for a TR3 level,
    and are disabled at the ends. Change two cameras: OK is one undo step. Set another sequence and another field of view, step
    on and back and cancel: the level, the timeline and the title are as before.

WadTool:

24. Animation editor, an animation of frame rate 2 or more with sounds and state changes: insert, delete, paste over a selection,
    interpolate, delete every nth, both resamples, reverse, mirror and split. Check the end frame, the timeline and the places
    of the sounds, with undo and redo (split has none).
25. The same editor, `TombEngine.wad2`, Lara, animation 42: three key frames added at the end move the end frame from 55 to 58,
    and they play. In animation 73 the end frame stays 8.
26. Animation Fixer on an animation whose end frame is too high: one undo step. Skeleton editor: add, move and delete a bone; the
    other bones keep their poses. Static editor: move and change a light; the shading is as before.
27. By agent, in Auto: `wad.convertToTombEngine`, `reference.open` and `animation.export` ask, `mesh.setFaces` does not. The preview
    follows `mesh.setFaces`, `mesh.setVertices` and `static.setLights` at once, and their undo.

TombIDE, by agent in Auto, on copies of projects:

28. `project.getPublishPlan` and `project.publish`: the zip holds what the plan says; a second run without `overwrite` is refused.
29. `project.updateEngine` on a project with an older engine. While it runs, closing the project, a build of a level, F9 in the
    studio and Create on an open New Level page are refused with a reason. Afterwards the backup folder is there and the version
    is the new one. With the game running the update is refused.
30. `levels.addScript`, then `levels.removeScript` on a TRNG, a TR2 or TR3, a TRX and a Tomb Engine project: the script is as it
    was. On the TRNG project with a level named "Compass" too: the inventory string stays.
31. `levels.openInTombEditor` with Tomb Editor closed, with the level open, with other unsaved work open, and with the agents of
    Tomb Editor switched off.
32. `projects.import` on a copy of a game folder without its `.trproj`: the project opens and the backup of the levels exists.
    `project.setFolder`, `game.deleteLogs` and `files.delete`: deleted files are in the recycle bin.

33. All test projects once.

## Run 8: before the testers get it

[change-list.md](change-list.md) says what is new. This run comes together with run 7. Clean output folder. First copy the settings of
the build that the testers have now, so that every tool starts with old settings and an old window layout.

Start and look (100 and 125 percent, dark and light theme):

1. All four tools start with the old settings: same shortcuts, same layout, no message. Compare each main window with
   [interface-suggestions.md](interface-suggestions.md): nothing cut off, no button without an icon.
2. Icons of toolbars, trees and menus are sharp and readable, in the light theme too. File icons in TombIDE (WAD, OBJ).
3. 3D view text beside the classic editor: same weight and spacing; the box of a label covers no other text.
4. The header of the sprite sequence list in WadTool ("Pr"), the buttons of Import PRJ and "New search" in Replace Object are whole.

5. Tomb Editor: select the lower or upper half of a diagonal sector without a texture, with an arrow (click the selection again), once
   in the geometry view and once in the texture view: the same half is highlighted.

Panels and small windows:

6. Tomb Editor at 1920 x 1080 and at 1280 x 720: panels scroll when they do not fit, and every control can be reached. The 3D
   preview of the Items panel stays inside its panel while it scrolls.
7. Drag every splitter in both directions: it follows the mouse, stops at the smallest size and does not jump or get stuck. The
   same with a floating panel, a flyout of the side bar, after Window > Layouts > default, after a restart, and with the main
   window half on each monitor.
8. Every resizable window at its smallest size: nothing cut off. The static editor and the animation editor at 125 percent.
   With two monitors of different size or scale: the dialogs that open over a window on the small one show their buttons, and on the
   large one they are not smaller than before.

Work as a person:

9. Save as into another folder with wads, textures and a model beside the level: open the new file, nothing is missing. Then
   replace the wad and the texture on the disk together while the level is open: both reload.
10. Lighting mode in a large room: drag a light quickly, change a sector, undo and redo, switch the quality. The light follows and
   looks the same after leaving and entering the mode.
11. Compile an old level for TR4 and one for Tomb Engine and play both. New warnings name things that are really missing.
12. WadTool, static editor: type a box the wrong way round and press OK; open an object with an upside-down box and press "Put in
    order"; undo. The row of the player and the new line of jump heights in the level settings are readable.
13. SoundTool: open, edit, save and compile a catalog. A French or German keyboard: the shortcuts with letters and digits.

With an agent:

14. The steps of the agent status: no bar moves or grows when an agent connects, a long command ends with "...", Stop works with the
    keyboard, TombIDE shows one entry for the projects and one for the scripts.
    While an agent imports a level in TombIDE, the project does not close.
15. In Auto: change the game folder, compile and play. Each asks, with the program and the file. A preview with `level.save` is refused.

The fixes of the final review ([review](review/README.md)):

16. Close with X, and once with Alt+F4: the question about unsaved changes in Tomb Editor and WadTool, delete all lights, delete an
    animation. Nothing is lost and nothing is deleted.
17. Release build: open five or more levels and wads that were made with old versions. No message about damaged parts for a file that
    opens fully in the classic editor. If one shows it, keep the file and note its version.
18. Tomb Editor starts while TombIDE compiles a level, and a double-click on a `.prj2` opens it in the running editor. The same with
    a released Tomb Editor (1.x or 2.0) running and this one started, and the other way round.
    Run Tomb Editor as administrator, then double-click a `.prj2`: note what happens (known to be weak, not new).
19. Event set editor, opened from the menu: select a volume in the 3D view, change its options, Cancel: the volume is as before. Open it
    from a volume: delete a folder, drag the set of the volume into a folder: the volume keeps its set.
20. Static object with an OCB: open its window, OK: the OCB stays. Drag a room in the depth bar of the 2D map and undo.
21. Options > 3D window: the switch for the safe mode is there and the page looks right. Change the game version of a level: sprites and
    overlays of the 3D view follow at once.
22. Export a room as `.obj`, `.gltf` and `.dae` over a file that another program has open: an error message, the editor stays. The same
    with a mesh of WadTool: the message names the file, not the mesh.
23. WadTool: static, sprite and skeleton editor closed with X, once with a change (it asks) and once without (it does not). Animation
    editor: filter to one animation, delete it, edit another and undo. Convert an old wad to Tomb Engine.
24. TombIDE, two TR3 projects with "Keep the compiler window open": build both. The second says that it waits, and goes on when the
    window of the first is closed.
25. Setup on a clean Windows, if a virtual machine or Windows Sandbox is at hand: "Checking Setup on a clean Windows" in
    `Installer/Velopack/VELOPACK.md`. Leave it out and say so if there is none.

26. All test projects once. The tests that fail on Linux only are in `Tools/CloudSession/linux-test-baseline.txt`; here they pass.

## Run 9: the engine rules, the search in lists and what the rewrite had lost

[change-list.md](change-list.md) says what is new; "Different on purpose" there is no fault. These points need a real mouse,
keyboard or monitor, or a real game; the rest is covered by tests. Points 1 to 6 first.

Trigger window (the rules of the older engines did not change; compare with the classic editor when in doubt):

1. Select ONE switch, key hole, puzzle hole and bridge, then add a trigger: the type starts as Switch, Key, Key and Dummy.
2. TRNG level: flipeffect 371 and its Timer list open quickly, scroll with the wheel and the bar, and keep their width. Flipeffect 54,
   then 78: pick a timer, OK, open it again: the same value.
3. Type in a closed list: the search starts with the first letter, also with a dead key or an input method. Enter steps through the
   matches and does not press OK. Escape leaves the search, a second Escape closes the window. After Cancel nothing has changed.
   The same in the list of rooms: Enter goes on after the second match, and Escape makes no room in an empty slot.
4. A level with your own `.trg` plugins: their triggers are in the lists, and the script text is as in the classic editor.

Levels:

5. Compile and play one level for each engine that you have. Compile an old TR5 level with packed samples.
6. TombIDE, a TR2 or TR3 project: build the script. The game has the new script although the compiler window still waits for a key.

Tomb Editor:

7. Level settings, every list: Delete button and key, Up, Down, typing in cells with Tab, Enter and Escape; the preview and the tooltips.
   The same typing in one list of WadTool, SoundTool and TombIDE. 100, 125 and 150 percent.
8. Event sets: drag sets and folders (a line shows the place), right click on a node opens the function list, choose one.
9. Fast right clicks on a sector with several triggers: each click selects the next one, its name stays visible.
10. Scroll bars of the texture panel, footstep sounds, bump maps, texture remap and animated textures: drag, double click, and a selection
    that is dragged past the edge. Dark and light theme.
11. Animated textures and bump maps: change something, close, close the level: it asks about saving. With Cancel it does not.
12. Load a wad while another panel is in front: that panel stays, the object brush and the key for "Add item" work at once.
13. A sprite in TR1 or TR2 whose sequence is missing: its marker is visible and can be selected.
14. Color picker, material editor and animated textures open where they were closed. Start once with the settings of the old version:
    one message about changed keys.

WadTool, SoundTool and TombIDE:

15. Skeleton editor: type a position without Enter, then right click another bone, or press Ctrl+Up: the number goes to the first bone.
    The same with the timeline (wheel), a shortcut and a click into another window.
16. Animation editor: change a command and press OK in the editor: it is saved. The same with X: it asks. State list: open, search, pick.
17. Sprite editor: drag sprites to another place; the marker shows where. Mesh editor: pick a vertex, type its number.
18. Object lists: Shift+click over a closed group selects no hidden objects, and the question before Delete names the count.
19. The toolbars of the mesh and animation editor: the separators are thin lines with even gaps (`ToolBarSeparatorTests` fails under Wine).
20. TombIDE: a resource file opens with the programs of the side bar, with their icons.

21. All test projects once. `SkeletonEditorWindowTests.ControlAndAnArrowKeyMoveTheBone_FromTheTreeAndFromANumberBox` lost the keyboard focus
    twice in about twenty runs under Wine: note it if it fails here.

## Run 10: the search box, the 2D map and the fixes of run 9

Only what changed after the commit of run 9, and all test projects. [change-list.md](change-list.md) says what is new; "Different on
purpose" there is no fault. These points need a real mouse, keyboard or monitor. Points 1 to 4 first.

Fixed after run 9:

1. Level settings, imported geometry: Delete asks. Yes deletes the model; No, Escape and the X of the question keep it.
2. Animation editor: type a number, save, type another one without Enter, close: it asks. Save and open again: the last number is there. Undo
   goes back one number at a time.
3. Blend curve of WadTool: drag both handles into every corner. They stay whole and can be taken again. Skeleton and static editors: drag
   the gizmo, turn and scale the static, place, drag and delete a light, then Ctrl+Z step by step: each drag is one step, and the view
   follows. Mesh editor: paint faces of two meshes, then undo: it goes back to the first mesh.

The search box:

4. In each tool, one list with a search and one drop-down list: type, wait, clear with the cross and with Escape. Enter only filters. Down goes
   into the list with a visible mark, and the arrow keys go on from there. The selected row is selected again after clearing.
   - Tomb Editor: keyboard layout, sound source, function list of a node, sounds in the level settings, Options, content browser.
   - WadTool: animation list, slot window. SoundTool: the list of sounds. TombIDE: start page, project switcher, script catalog, problems.
5. These three go to the next match with Enter: mesh editor, search of the event sets, object tree of WadTool.
6. Delete: in the search box of the keyboard layout it edits the text. In SoundTool and in the animation list it takes only rows that are
   shown.
7. The list of flipeffects in a TRNG level and the list of rooms in a large level: typing stays quick, the drop-down keeps its size and place
   on both monitors.

Tomb Editor:

8. 2D map, with **Match the theme** and with **Classic (light)** (Options, View colors), in a dark and a light theme: rooms, holes, numbers and
   the depth bar can be read. Change the theme while the map is open: it follows at once. The preset Dark and a 2D background of your own.
9. 2D map at 100, 125 and 150 percent, zoomed far out and in: sharp outlines with closed corners. Moving and zooming in a large level stays
   smooth.
10. Node editor, at 100, 125 and 150 percent: drag the list of event sets as wide as it goes and make the window small: nothing is cut off.
11. Node editor, wheel and touchpad: over a list and a number of a node it changes the value, over the empty canvas it moves the graph,
    with Ctrl it zooms. No blue frame after a key, there and in the texture map, the flyby timeline and the bar of the animation editor.
12. 3D view: names in Japanese, Chinese, Korean and Cyrillic, small and large font size.
13. Icons at 100 and 150 percent, dark and light theme: search and close in the boxes, the notice bars, and the commands in the command
    palette of Tomb Editor.

Tests:

14. All test projects once. Look at these: `PrimitiveSizeTests`, `EngineAnswersTests` of Tomb Editor and SoundTool (Tomb Editor three times),
    and `SoundSourceWindowTests.DownInTheSearchGoesToTheFirstMatch`, which lost the keyboard focus once under Wine.
15. Only to measure: `EngineTriggerWindowTests.TheTriggerWindowOfTheEngines_StaysAsItIs` takes 19 minutes in the build on GitHub and about one
    minute under Wine. Run it alone and note the time. Then record its first two minutes with `dotnet-trace` (profile
    `dotnet-sampled-thread-time`) and put the 40 most expensive functions into the report, with and without the ones that they call.
    Note the memory and processor use of the test after 1, 3 and 6 minutes, and whether the virus scanner is busy.

## Corrected catalogs

For the branch `claude/catalogs`. It changes which object and sound of TR1 to TR5 becomes which one in Tomb Engine, and a few names. The
entries were checked in the sources of the engines, never in a game. This check asks the games: **was the old entry wrong, and is the new
one right?** Try to prove the new entry wrong, too. An entry whose old value turns out right is the most important result of all.

Two builds, each in a folder of its own: "old" is `Nickelony/NEW-WPF`, "new" is `claude/catalogs`. All changed entries with their numbers are
in the tables of pull request 1341. Write the expected result down before each try. Work with copies of all wads and levels.

**1. The names, asked of the engine itself.** Start a Tomb Engine level with a script that prints `tostring(TEN.Objects.ObjID.<name>)` for each
old and each new name of the tables, and for the five Tomb Engine objects that got another name. Expected: every new name gives a number, the
one in the table. An old name gives nothing, or the number of another object. Put the whole list into the report.

**2. Every object, converted by both builds.** For each game make a new wad with a simple object in every slot of the tables, convert it to Tomb
Engine with both builds, and list the slots that came out and the objects that were left out. Slots that two objects share (listed in the pull
request) need a wad each. Expected: the old build leaves the object out or puts it where the column "Before" says, the new build where "After"
says. One line per entry, none left out.

**3. The same object in the old game and in Tomb Engine.** This is the proof. Three pictures or notes for each: what the number does in the old
game; what Tomb Engine does with the wad of the old build; what it does with the wad of the new build. The first and the third must agree.
A light or an emitter does its work in code, so a simple object is enough for it. Use the settings (OCB, trigger) that the object needs, and
say which.

| Game to play | Objects |
| --- | --- |
| TR1X | 179 flame emitter |
| TR2X | 251 embers, 253 flame, 264 earthquake |
| TR3X or tomb3 | 318, 319, 321 lights; 330, 331 flames; 334, 335, 336 smoke; 347 bats |
| TR3X or tomb3, picked up and looked at in the inventory | 160, 165, 168, 173, 175, 178, 179 |
| TR2X, picked up and looked at in the inventory | 164, 170 |
| TR4 | 115 darts, 382 steam, 394 and 395 lights |
| no engine for TR5 here, only Tomb Engine with both wads | 95 spiders, 149 explosion, 365 steam |

**4. Objects that need their own animations.** They need a level of the original game, because a simple object proves nothing. Look for levels on
this computer (`.phd`, `.tr2`, `.tr4`, `.trc`), open them only as the source, and download nothing. Without them, write "not tested, no original
level" for each of these. With them, do point 3: TR1 65 and 66 (trapdoors: with the old build Lara can pull them open by hand, with the new one
only a trigger opens them), TR2 91, 95 and 245, TR3 19, 94, 106 and 113, TR4 93 (hammerhead) and 486, TR5 276, 324, 326 and 344.

**5. Sounds.** Compare the sample files that TombIDE brings for TR1, TR2 and TR3 with those for Tomb Engine: for each changed sound, is the file of the
old game closer to the Tomb Engine sound "Before" or "After"? Compare length and waveform, not the name of the file. Say for each: the same
recording, similar, different, or no file. TR5 has no files here. Leave three of each kind in the report folder so that a person can listen.

**6. "Remove unused objects".** One level each for TR1, TR2 and TR3 with an object that makes another one (the pull request names them). With the
option on, the new build keeps the second object and the old build drops it.

**7. An old event.** Save a Tomb Engine level with the old build that has a node with `CLASSIC_ROLLINGBALL`. Open the event with the new build: the node
still shows that object. Play it: the node works with the new build and fails with the old one.

**The report** has one table with every changed entry and one of these results: confirmed in the game, confirmed by the engine's own list,
confirmed by the conversion only, not tested (and why), or **the correction is wrong**. Count each kind at the top.

## Ghost blocks on diagonal walls

Tests: `LevelRendererTests` and `LevelViewportTests` (with `TOMBEDITOR_VK_VALIDATION=1`), `GhostBlockGeometryUndoTests`, `ObjectsCommandTests`,
`LevelFileCommandTests`.

By hand, in Tomb Editor:

1. Make a diagonal wall, place a ghost block on it and select it: three handles at the floor and three at the ceiling, none in the solid
   half. Move one with the arrow and with Q and A, then all of them with no handle selected. The body covers only the open half and does
   not flicker along the wall. Undo takes each step back.
2. Give the wall another corner with a second click on its button while the ghost block has offsets: the offsets turn with it, and one
   Undo brings both back. Make it a full wall: only the marker stays. Remove the wall: four handles.
3. Place a ghost block in a full wall: a message, and nothing is placed.
4. Open a level of an older version that has moved ghost blocks on diagonal walls: one message lists the rooms and sectors, and the list
   can be read to the end. Save the level and open it again: no message.
   Import such a level into a TombIDE project, import a whole project that has one, and put one into the levels folder of an open
   project and press Refresh: TombIDE shows the same text under the name of the file, once, and Tomb Editor shows none after it.

In the game (Tomb Engine, and TR4 or TRNG):

5. A diagonal wall with a ghost block that raises the floor in front of it by one click, one that tilts it, and one that lowers the
   ceiling: Lara stands, slides and bumps her head there as the ghost block shows, and the wall itself stays solid.
6. A diagonal step with a ghost block without offsets over a triangle floor portal: Lara falls through the open half.
7. An enemy that walks over a floor with a moved ghost block, in a room whose floor is not at height 0: it takes the same way as Lara.
8. A pit with a floor portal, too wide to jump over, and a bridge of ghost blocks over it, once raised by a click and once by the ceiling
   of the room below: an enemy crosses the bridge to Lara and does not fall. An enemy in the pit under the bridge stays there.
9. A diagonal step two clicks high over a triangle floor portal, with a ghost block that lowers only the corner of the raised half by two
   clicks: Lara stands on the raised half and falls through the other one.

## Crossing halves and diagonal ghost blocks

Tests: `DetachedHalvesRenderingTests`, `DiagonalGhostBlockRenderingTests` and `LevelViewportTests` (with `TOMBEDITOR_VK_VALIDATION=1`),
`GhostBlockDiagonalCommandsTests`, `GhostBlockContextMenuTests`, `SectorOptionsViewTests`, `ObjectsCommandTests`. Four goldens need their
values from Windows: `CrossingHalves` and `DiagonalGhostBlocks`, each as `.classic.windows.txt` and `.tombengine.windows.txt`.

**The level.** `DiagonalShapesLevelTests` (Tests/TombLib.Data.Tests) writes it for TombEngine, TRNG, TR4, TR2X and TR2, with its texture,
when the variable `TOMBEDITOR_LEVEL_DIR` names a folder. Add a wad with Lara and an enemy, and build. Lara starts in the south of the first
room and looks along the rows. Each row has the same shape four times, from west to east with the main half at XnZp, XpZp, XpZn and XnZn.
The usual wall of a step is red, the wall beyond the crossing green, the other half blue.

| Room | Row (z) | Shape |
| --- | --- | --- |
| Crossing halves | 2 | floor; the other half is a click lower at the west end and a click higher at the east end |
| | 4 | ceiling |
| | 6 | floor and ceiling |
| | 8 | floor, with the higher end in the west |
| Ghost blocks | 2 | step of two clicks over a plain floor |
| | 4 | step of a click over a slope |
| | 6 | step of a click over a fold; in some columns the fold runs along the other line |
| | 8 | wall half over a plain floor |
| | 10 | wall half over a slope |
| | 11 | step of a click over a pit with a floor portal: only the main half closes the pit |

By hand, in Tomb Editor:

1. Open the level: the crossing steps are closed on both sides, without a hole and without flicker. Paint the green wall alone, and undo.
2. Select a crossing step: the status bar names what the collision does not hold. The level check lists the same steps.
3. Raise one half with Q or Y until it is past the other at both ends: it stops there.
4. Place a ghost block on a plain floor and select it. The tooltips of the diagonal buttons name the ghost block. Press the button for the
   floor step three times and the one for the wall once: the step appears, turns twice, then half of the sector is a wall. The drawn sector
   does not change. Each press is one undo. The buttons "Set floor" and "Set ceiling" take the step or the wall off again, and their tooltips
   say so.
5. Move the handles of both halves with the arrow and with the keys. Turn and remove the diagonal in the context menu.
6. Copy the ghost block to another sector, and turn and mirror the room: the diagonal goes with it.
7. Open the level in version 2.0: it opens, and the ghost blocks show their four corners.

In the game (TombEngine, TR4 or TRNG, TR3; TR1 and TR2 for the warnings):

8. Ghost blocks: Lara stands on the raised half, climbs up to it, and is stopped by the wall half on the diagonal, from both sides. An enemy
   takes the same way. Over the pit she stands on one half and falls through the other.
9. Ghost blocks over a fold along the other line: the collision is that of the ghost block, and the drawn fold is gone from it.
10. Crossing steps: walk over each end, along the diagonal and across it. Write down for each engine where Lara stands too high or too low,
    goes through the wall or is stopped by nothing. TombEngine: the heights should be right, and the step is not seen as one where the two
    halves meet in the middle: run along such a step and along one whose halves cross elsewhere, and compare how Lara is turned.

## Run 11: the fixes before version 3.0

Done. All points work but these:

- 5, TR1 and TR5: no game was there, only the files were looked at. TR1X keeps an antitrigger and an antipad apart.
- 5, TR3 was played with tomb3 2.0.2.0, which is a changed engine.
- 5, TR4: sequence 8 plays when it is the first one of the level. [open-work.md](open-work.md) says when it does not.
- 5, TR4: the move timer counts. The view jumps with 0 and slides with 10.
- 6, TR3X: the room with a sprite has none in the game, because the editor leaves it out.

Only what changed after run 10. [change-list.md](change-list.md) says what is new, and [engine-corrections.md](engine-corrections.md) what is
known to be wrong and left. Most corrections of the engines were only read in their sources, so this run is the first time that a game says
yes or no. A "no" is a result too: write down what the game did.

**A. Without a person: tests**

1. All test projects once. Look at these: `LevelRendererTests` and `LevelViewportTests` with `TOMBEDITOR_VK_VALIDATION=1`, `WadSampleSizeTests`,
   `ClassicCompiledOutputGoldenTests` and the DirectXTex golden, the safe saving tests (rights and hard links on NTFS), and `EngineAnswersTests`
   of the four tools.
2. Save a level, a wad and a sound catalog ten times each in a folder of OneDrive and on a network share, with the virus scanner on. Then look
   for files that were left behind beside them.

**B. Without a person: levels that show the result by themselves**

Build each level through the agent commands, one room or two and Lara, in a folder of its own. Write the expected result down first. Build it
once with this branch and once with `Nickelony/NEW-WPF`, and compare the files. "Same file" means that only the build says something new. Name
the levels after the points, and put into each start room only what the point needs, so that a person sees the result within seconds.

3. TRNG:
   - A door behind the condition "Present inventory item" in one sector. Before it never opened; now it opens when Lara has the item.
   - A door with the timer -5 and two triggers that each have a part of the code bits. Before one of them opened it; now it waits for both.
   - Six flyby cameras in sequence 0, one in sequence 1, and action 45 on the last one. It starts sequence 1.
   - Two animation ranges of frames, the first one also on an additive face, and flip effect 56 on range 2. It changes range 2.
   - A scrolling range of two frames, only on additive faces. It scrolls.
   - Condition 34 on a static mesh, and a running timed object of the same number. The timer is not reset.
   - Frames of 16 textures cut into 130 parts by a group tool. All parts play at the speed of the set.
4. Ghost blocks, in TombEngine and in TRNG (points 5 to 9 of [Ghost blocks on diagonal walls](#ghost-blocks-on-diagonal-walls)). The most
   important one is the bridge of ghost blocks over a pit with a floor portal: an enemy crosses it and does not fall.
5. TR1 to TR5, as far as the original games are there. TR2Main and tomb3 are changed engines, so say which program played the level.
   - TR1: an antitrigger on an open door. It does not close the door; an antipad does.
   - TR2 or TR3: two flip rooms with the flip maps 0 and 1. Both flip with a trigger of flip map 0.
   - TR4: a flyby in sequence 7 plays. The same one in sequence 8 does not, or something else goes wrong. Same file.
   - TR4: two cameras on neighbouring sectors, each looking at a target of its own, once with the move timer 0 and once with 10. Does the view
     jump with one and slide with the other?
   - TR5: a finish trigger with the number 3 in the first of three levels. It goes to the second. A secret trigger does nothing. Same file.
   - One room of 32 by 32 sectors in any of them: all walls stand in place.
6. TR3X: a level with 257 rooms and an enemy that walks under a floor portal of one of the last rooms: it takes the right way. One room with a
   sprite in it: the sprite is there.
7. TombEngine: an imported arch with sharp and round edges looks as in its model file. A texture with a custom bump map shows it.

**C. With a person, about 15 minutes**

8. Play the levels of B.
9. Points 1 to 4 of [Ghost blocks on diagonal walls](#ghost-blocks-on-diagonal-walls).
10. Undo with a real mouse in Tomb Editor: drag a gizmo, Ctrl+drag an object and a room in the 2D map, place and paste an object by a click in
    the 3D view, try a color in the color picker and cancel. Each is one step, or none after Cancel. Go from the animated textures window to
    the main window and back: one step for each visit.
11. Drag a ramp or a pyramid with a shape tool, over other ground and back: the ground comes back while you drag.
12. 2D map: drag a locked room and answer Yes. It moves as far as you had dragged it.
13. SoundTool: move the window to the second monitor, close and open it, also with another scale on each monitor. It comes back in the same place.

**D. Only when the two pull requests on top are checked too**

14. `claude/texture-packing`: build a copy of a large TRNG level with it and with this branch, and compare the two files. They are the same.
15. `claude/animation-editor`: play a chain of animations with a blend, drag the gizmo in a key frame, and open every menu once.

## Run 12: the new features and the commands in parts

For the branch `claude/new-features`, which also holds the commands of Tomb Editor in parts (`claude/refactor`). Only what no run has seen
yet. An agent does everything but D, and plays the levels itself. Write the expected result down before each try; a "no" is a result too.

**A. Tests**

1. All test projects once, in Release. Look at `AgentNotes*`, `LevelNotes*`, `TrianglesByAgentsTests`, `ScriptIdTests`, `RoomSpriteTests`,
   `ClassicLimitTests`, `LevelRendererTests` (the tint of room sprites) and the drawing tests of the diagonal shapes, with
   `TOMBEDITOR_VK_VALIDATION=1`.
2. The four goldens `CrossingHalves` and `DiagonalGhostBlocks` have no values from Windows yet, so their tests fail. Copy the measured files
   into the report folder.

**B. The programs, without a game**

3. The commands in parts, which should do exactly what they did: double click on an object in the 3D view, Ctrl+click and Ctrl+drag
   selections, dropping objects from the browser and files from Explorer, the trigger window for a group with a switch, the questions before
   something is deleted, the file dialogs of Open, Save as, Import and Export, a `.prj` import, a conversion to TombEngine, and starting the
   game after a build.
4. Notes for agents: write notes in the level settings of Tomb Editor and on the Game page of TombIDE. The file `AGENTS.md` lies beside the
   level and in the project folder. Change it in another program while the window is open. Rename the project folder while TombIDE shows it.
   Go through both boxes with the keyboard alone and with Narrator.
5. Tick "Only square floors and ceilings". An agent is refused a raised corner, a diagonal wall and a ghost block with one raised corner,
   and makes them when it was told that the user asked for them. By hand all of them can still be made.
6. Points 1 to 7 of [Crossing halves and diagonal ghost blocks](#crossing-halves-and-diagonal-ghost-blocks).
7. Change a TR4 level with a new moveable, a camera and a static mesh to TRNG. Each has a number behind its name then. One undo brings TR4
   back. The file of the TR4 level is the same as the one that `Nickelony/NEW-WPF` builds.
8. The glide timer of a camera can be set in TR3, TR4 and TR5, and trigger timers above 127 give a warning there.

**C. Levels in the game**

Each level in a folder of its own, one room or two and Lara. Say which program played it.

9. Points 8 to 10 of [Crossing halves and diagonal ghost blocks](#crossing-halves-and-diagonal-ghost-blocks), with pictures. The ghost blocks
   are the important half: they should behave as drawn steps and walls do.
10. TR3 and TR3X: a room with a merged static mesh and two room sprites, one with a red tint. Both are there, at the height of the 3D view.
    TR3 shows the red one red, TR3X shows both as they are.
11. TR3: a room with an imported mesh of 1600 vertices. It plays with the program of the template, and the build warns.
12. TRNG: a room with an imported mesh of 8500 vertices. The build warns; the game crashes or draws it wrong when the room is seen, or the
    limit is not there.
13. TRNG: the level of point 7, with the moveable in a TRNG trigger. The trigger finds it.

**D. With a person, about 10 minutes**

14. Look at the notes boxes and at the 3D view of a selected ghost block with a diagonal: are the handles easy to hit, and is it clear which
    half moves?

## Run 13: the fixes after run 12 and the new windows

What a test under Wine cannot show. [change-list.md](change-list.md) says what each fix does.

1. Two monitors with different scales (100 and 150 percent), the second one also left of the first. On each of them: a right click in the 3D
   view, on a selected sector and in the 2D map opens its menu under the pointer, also at the right and the bottom edge. The same for the
   function list of a node in the event sets, for the preview beside a path in the level settings, and for the messages in the corner of the
   3D view.
2. Click into the 3D view, Ctrl+Shift+P, "level settings", Enter, ten times, once with Enter held. The window stays open and the level is not
   marked as changed. The same with "editor options" and with the quick pick of TombIDE.
3. Type a letter with an accent key, such as ^ and e, into the palette over the 3D view. It arrives once.
4. `EngineTriggerWindowTests` alone with `dotnet test`, five times. The test program ends within some seconds. Before, the data binding could be
   taken away under the UI thread at the end; Wine shows an exception there, not a hang.
5. Work with a large level for some time. The log has no warning of `LevelStatisticsService`, and the statistics bar shows the numbers of the
   level after a quick row of undo and redo.
6. Start Tomb Editor with a level. Start it again with the path of another level and `--new-window` behind it, with "Allow multiple instances"
   off: a second window opens, and the first keeps its level. Open the level of the first window in the second one: it asks, with No as the
   default answer. After the first window is closed it does not ask. The same start without `--new-window` gives the file to the first window.
7. The same through agents: `levels.openInTombEditor` with `newWindow` for two levels, and an agent session of its own in each window. Both
   work at the same time, and `level.open` refuses the level of the other window.
8. Turn and mirror a room that has a ghost block with a diagonal step and one with a diagonal wall, all four turns. The diagonals go with the
   room, one undo brings everything back, and the room keeps its name and its flip map.
9. The notes box in the level settings and on the Game page of TombIDE: Shift+Tab leaves it backwards. Type, then leave the page and press
   Escape in the question: the text is still there.
10. "Import TRLE level..." with a real `.prj` file, if there is one, beside which a `.prj2` file of the same name lies. The first Save asks: No
    opens "Save as", Cancel changes nothing, Yes replaces the file.
11. TombIDE, script editor: let an agent create a file, type into its tab, and undo the creation. If the undo goes through, the tab closes; if
    it is refused because of the typing, the tab and the text stay.
12. A pool with a hall above it, both with a flip room in the same group: the pool is dry, its flip room is water, the hall and its flip room
    have the light effect "Reflection". In TR4 or TRNG and in TombEngine, let a trigger flip the group: the hall then shows the reflection of
    the water. A second pool that is water first and dry after the flip: its reflection goes away.
13. The tool palette and the object brush toolbox over the 3D view. They stay when you open the level settings or a dialog, click into an
    undocked panel, or work in another program. An undocked panel, a dialog and the window of another program that lie over them cover them;
    they never lie on top of a window that is in front of the editor, also right after they appeared there. Minimize, restore and maximize the
    main window, switch with Alt+Tab, and move it to the second monitor: they go with it and leave no trace on the taskbar. While another
    program is in front, a click on a tool brings the editor to the front and chooses the tool; while a dialog is open, it does nothing. Drag
    them by the grip. With the option "Show side grips for
    nodes" on, the grip of a node looks the same, in the dark and in a light theme.
14. Select an area with a flat diagonal step in it, click it until an edge arrow shows, and press Q and A, then drag it. The step stays flat and
    shows a cross on its raised half. Select only the step: the same keys move its corners. Undo brings back every height.
15. What the user sees, with a real agent in Tomb Editor. Give one floor and one wall a texture that is turned the wrong way. Look at
    the floor, rest the mouse on it, go to the chat window and write "this texture is misaligned, fix it": the agent names the right face
    and changes only that. The same with the mouse on the wall while the floor is in the middle of the view: the agent says which one it
    takes. The same again after a look around in fly mode, through a water surface, and with an object in front of the wall. Let the agent
    ask for the picture: it shows the same as the 3D view, with the marks on the right places. The view, the selection and the mouse do not
    move. With the 2D map open or the window minimized the agent says that it sees no 3D view. Also `LevelViewportTests`, whose window
    Wine cannot draw.
16. Four rooms with the light effect "Glow" and the strengths 1 to 4, in TR4 or TRNG: strength 4 shimmers as widely as strength 3 and is the brightest.
17. Face edit, a wall with three pieces: right-click the Grid Paint tool. "Count wall pieces as rows" lies under a line, without a tick. Turn it on, click
    the upper piece with 2x2 and a texture of two rows, and drag along the wall: the rows meet at the same pieces everywhere, and one undo takes the
    whole drag back. The tick is still there after a restart. Off again, the texture goes over the whole wall.
18. Fly mode: while it is on, its button on the toolbar looks pressed. It goes out with the button, the key and Escape, and "Toggle fly mode" in the
    View menu has a check mark for as long. During the preview of a camera and while a flyby sequence plays, the button and Shift+Z end the preview and
    start the fly mode, and the timeline stops. With "Draw horizon" on and a wad whose horizon reaches more than 7,800 units from its origin, no
    black hole shows in the middle of the view while the camera turns.
19. The repairs that change a compiled level, each seen once in the game. [change-list.md](change-list.md) says what was wrong before.
    - A pool under a hall that also has one lower square away from the pool: the surface shimmers, reflects and moves as without that square (any engine).
    - A room whose faces are all invisible, with a bright colored light in it, and Lara inside: the light colors her (TR4 or TRNG, and TombEngine).
    - Two dark rooms with a portal between them, and two bright rooms with a portal beside them, all with a corner at the same place: the dark
      ones stay dark there.
    - A light of intensity 8 next to Lara lights her as brightly as one of 4 (TR4 or TRNG).
    - An enemy that has to walk through a portal into a flipped room, and one that crosses a pit which the flip map has filled: both come (TR4 or TRNG,
      and TombEngine).
    - TombEngine, a sun with a lens flare: it shows also while the camera is in a room without the horizon and looks out into one with it.
    - TombEngine, a merged static with vertices that move or glow by themselves, in a room with an effect: it keeps them.
    - TombEngine, a grate on a wall portal, its texture double-sided and with a bump map, seen from the room behind it: light a flare and turn the
      view. The bump map shows, and the light on the grate stays as it is while only the view turns.
20. A real model with bones, saved from Blender as FBX and as Collada (from 3ds Max too, if it is there): import it with animations in WadTool of this
    version and of 2.0.2. Skeleton, meshes and animations are the same. A cube with hard edges in a TombEngine level keeps them in the game (#1080).
21. All test projects once, as in step 3 of "How to run the checks". Recorded levels fail, since the repairs of point 19 change them and only Windows can record
    them again: `Shading.classic.windows.txt`, and all 19 files `*.tombengine.windows.txt` and `*.tombengine.compressed.windows.txt`. Put the measured
    files (`GoldenActual` in the folder for temporary files) into the folder of the report, and change nothing in the tests. Three levels have no
    recorded values from Windows yet, and their tests end as inconclusive: `Edges`, `Effects` and `Lights`, each with `.classic.windows.txt` and
    `.tombengine.windows.txt`. After the run of all tests, run `ClassicCompiledOutputGoldenTests` and `TombEngineCompiledOutputGoldenTests` once
    with the environment variable `TE_UPDATE_GOLDENS=1` (they fail on purpose), copy these six new files into the folder of the report, and then
    undo every change in the `Goldens` folders. `DevelopOutputTests` passes; if it does not, copy its message.

## Run 14: what came after run 13

Points 1 to 5 were built after the commit of run 13 (`d6c2ad850`) and have only been tested automatically. The points from 6 on are what run 13
had to leave out.

1. Level settings, the preview beside the path of a texture and of a wad: open it, then click beside it, on another row, and into the 3D view behind.
   The preview closes and Tomb Editor stays in front, also with the window of another program right behind it.
2. "Edit volume event sets" and "Edit global event sets": open the window of a saved level and press Cancel at once, then the same with the X and with
   Escape. The level is not marked as changed. Change something and press Cancel: it is taken back, and the title and the 3D view fit.
3. TombIDE, Game page: rename the launcher of a project and press Undo in the status bar as fast as possible, ten times. The old name is back each
   time, without an error, and so is the row on the start page. While the launcher runs or another program holds it, the rename either
   works or is refused with a message after about one and a half seconds, and the page does not freeze meanwhile.
4. `level.style` with `style` "tomb-raider-4" through a real agent, in a small level and in the largest one that is there: it answers within some
   seconds, the window can be used meanwhile, the level is not marked as changed, and three numbers that can be counted by hand (enemies,
   secrets, triggers with a fixed camera) are right.
5. The guides through a real agent: `rules.guide`, `rules.engine-guide` in a Tomb Engine and in a TR4 level, `rules.design-guide` for Tomb
   Raider 4 with and without `reference`. Let the agent build two bare rooms after them and note what it did not understand, which command it
   missed and which number did not fit. In Tomb Engine it takes a volume for a part of a sector and a trigger for a whole one; in TR4 it asks for no volume.
   Then `rules.trigger-guide` in a TRNG level and in a Tomb Engine level: each names only what its engine has, and `triggers.options` without a target type gives the
   overview. In a TRNG level, `rules.engine-guide` with `scripting` true: let the agent make one of its setups in a copy of a project, build it and try it in the game.
6. Two monitors with 100 and 150 percent: points 1 and 13 of run 13.
7. The accent key "^" and "e" in the palette over the 3D view, with a keyboard layout that has it.
8. Point 11 of run 13, the refused undo: type into the tab of a file that an agent created, and undo the creation from the history of the
   agent, not from the tab. If no way leads to the refusal, say so.
9. Point 20 of run 13 with 3ds Max, if it is there.
10. All test projects once with the screen at 100 percent, and at 125 percent with `__COMPAT_LAYER=DPIUNAWARE` set. In run 13, 34 tests failed at
    125 percent because of the scale alone. `TombIDE.ScriptingStudio.Tests` belongs to them: GitHub does not run it for a pull request.
11. A grate in the 3D view with bilinear filtering on: its soft edge shows the room behind it, not the horizon. With the filtering off, the
    textures get hard pixels, and the icons of lights and cameras and the arrows of the sectors stay smooth.
12. Fly mode shows a small white cross in the middle of the 3D view, sharp at 100, 125 and 150 percent, readable on a white and on a black
    texture. It goes with Escape and with the start of a camera preview. "Draw crosshair in Fly Mode" in the options turns it off, also after
    a restart. Aim at a wall with it and tell the agent "this texture is wrong": it names that wall.
    The same after leaving fly mode with Escape, and with Alt+Tab straight out of the flight, also with other sectors selected before the flight.
    Turn the camera a little with the right mouse button and ask again: it takes what is in the middle now. Then click another sector and ask again: it takes
    the clicked one. Turn that sector out of the view and ask again: it takes the middle.
13. The scripts of [play-test-guide.md](play-test-guide.md), as they stand there, in a copy of a Tomb Engine game (Windows PowerShell 5.1). They were written
    new after scripts that ran, and were only compiled and tried with stand-ins so far.
    - The folder without `PLAY-TEST-COPY.txt`: the script refuses it and deletes no log.
    - The usual run: the game never shows, `ROBOT OK arrived` and `ROBOT END` come, two pictures lie in `Screenshots`, the sound says `muted` at the start
      and `open` at the end, and the level of the sound is above 0.
    - With `-Program` set to a file that is not there: the answer names the error, and no game and no mute is left.
    - The script killed in the middle: the game closes too. The next run takes the mute back.
    - A game that ends by itself, one that is frozen from outside, and one that writes no log (another program as `-Program`): the script ends each time and
      says why.
    - `-Arguments '-level Data\<file>.ten'` instead of the title script: does the level start by itself?
14. `edit.history` through a real agent: drag an object, paint some faces, type a light value, let the agent change a room, undo one step, star a favorite in the content
    browser, and save a texture of the level in a picture editor. Save the level, change something else and undo a step from before the save. Then ask the agent, without
    naming the command: what changed since the save, why the level is unsaved, what happened to one of the rooms, and who changed it. It answers from the history and not by comparing
    files. Each change is there once, with the right author and time, no drag has a second line without an undo step, the save stands between the changes, and the undone steps
    say so. Save again and open another level: its history is empty.
15. TombIDE with a project of release 2.0.2 whose level folders hold `project.trlvl`: names and startup files are right, the files stay as they are, and a new level, a
    rename and another startup file write none. Copy a level folder with such a file into the levels folder and refresh: the level is named after its folder.
16. Divided walls and portals, in a copy of a level: divide a wall between two rooms that touch, below and above where the opening will be, with a different texture on each
    part. Make the portal once with "Add portal" by hand, once through a real agent (`geometry.add-portal` and `build.connect-rooms`). The parts that stay keep their divisions
    and textures on both sides, and nothing stands in the opening. Undo, redo, save and open again: the same. Delete the portal: the wall is as before. Build the level and
    look at the wall in the game.

## Run 15: the new work on WadTool

A wad with Lara, an enemy and a static is needed, and Blender.

1. WadTool, "Selection > Export 3D model..." with Lara as glTF, all animations. Open the file in Blender and, if there is one, 3ds Max: the
    size, the texture and the running animation look as in WadTool. The same with FBX and Collada.
2. Move some key frames of that file in Blender, export it as glTF and bring it back with "Import frames only..." of the animation editor. The
    animation keeps its state, its commands and its links, one undo takes the import back, and the feet do not slide.
3. "Selection > Resize..." for an enemy with 1.5, and for another one with a different factor for each axis. Play its animations in WadTool, save,
    build a level and play it: it walks without sliding, its shadow and its collision fit, and one undo in WadTool brings the old size back.
    Then open the saved wad again: the window shows the factors and the original size, "Reset" and "Resize" give the first size back, and the
    enemy walks and jumps as it did at first. The same for a static that was scaled in the static editor.
    The window opens beside the 3D view and can be moved, also with WadTool maximized and on a second monitor with another scaling. The view shows
    every change of a number at once, also while an arrow is held on a large model, and the camera does not move. Lara keeps her skin. Cancel, Escape and
    the close button show the old size again; "Resize" keeps the picture without a flash. The title shows no unsaved change before "Resize".
4. Static editor: scale with the handles, with "Keep proportions" on and off. The static stretches along its own axis also when it is turned,
    the light on it stays right, and OK writes what the view showed.
5. Static and animation editor: turn the static or the root, press the button with the three arrows and drag each arrow. The object follows the
    pointer along the arrow. The rings do the same as before. The button keeps its state after a restart of WadTool.
6. While a handle is dragged, the 3D view of the static, animation, skeleton and mesh editor tells the change, and the words go away with the
    release. They are readable on a screen with 150 % scaling.
7. Skeleton editor, "Replace all bones from file" with a model from Blender or Metasequoia that has a bone with two materials and one of quads and
    triangles, as FBX, OBJ and glTF. Each bone gets its own whole mesh, and no message speaks of another number of meshes. A model with one
    material and triangles only gives the same result as before.
8. Copy objects of a Tomb Engine wad into new wads for TR4 and TR3: Lara, her weapon animations, an enemy, a door and a snowmobile. Each lands in the
    slot with its own name. Only the snowmobile asks for a slot, and the message names it and the game. With "choosing the slot" every slot of the
    game is offered.
9. Convert a TR4 wad with an enemy or a Lara animation that leaves footprints on sand to Tomb Engine, compile a level with it and walk over sand: the
    prints are left and right in turn. In the animation editor the right foot is flip effect 33 and has no condition.
10. Copy Lara of a TR3 wad into a new Tomb Engine wad and answer No to the reference Lara. Her animations play the same sounds as in the TR3 wad.
11. Import a 3D file with a picture of 1024 x 256 pixels, whose faces are each smaller than 256 pixels, as the horizon of a new TR4 wad, and compile a
    level with it: there is no warning "has incorrect parent area", and the horizon looks as in the 3D program.
12. Resize a model until it grows out of the view, with the Resize window open. Over the 3D view of the main window the right button turns, with Ctrl
    zooms and with Shift moves the camera, the middle button moves it and the wheel zooms, and the preview stays. The Resize window keeps the keyboard:
    a number that is half typed stays, and Enter and Escape work at once after a drag. A click in the view selects nothing, and the menus, the
    trees, a dropped file, a shortcut and the close button of the main window do nothing. The wheel over a number box does what it did before.
    Cancel shows the old size from the new place of the camera. Repeat it with the Resize window lying over the view, with WadTool maximized, on a
    second monitor with another scaling, after Windows+D and back, and after a click from another program into the view. Close WadTool from the
    taskbar while the Resize window is open: it does what it does with every open dialog.
13. All tests of WadTool, `WadTool.Tests` and `WadTool.Core.Tests`.

## Run 16: the editor without its global object

One level with several rooms, wads, a flyby and event sets, a second one and a third one. Write the time and keep the log file for every surprise. Points 1 to 5 come
first, because everything else in Tomb Editor stands on them.

1. `LevelViewportTests` with `TOMBEDITOR_VK_VALIDATION=1` on Vulkan. No other machine can run them on Vulkan.
2. Start with no level, with a level as argument, and by a double click on a `.prj2` while the program runs. Title, status bar and panels are right each time.
3. Open the search window, the volume event set editor and the animated textures. Open a second and a third level with them open. Then select rooms, objects and sectors:
   all panels and the three windows follow the new level, none shows the old one. (A fault shows only from the second level on.)
4. Open a broken level and one of a newer version: the message comes, and the level before stays open and can be worked in.
5. Open two levels with large wads in turn, five times each: the memory in the task manager stays about the same after the second time.
6. Room change, sector selection, texture painting, then ten steps of undo and redo in the 3D view and ten in the 2D map.
7. Drag an object, the gizmo and a large sector selection with the statistics bar shown: as smooth as in the version before. The same in a second level.
8. Switch all modes by key and by toolbar. The first switch to the 2D map shows its hint, and the hint goes when you go back. The lighting mode shows the new light after a change
   made in another mode.
9. Object brush: a stroke, erase, undo. Change the brush settings in both toolboxes: each follows the other.
10. Fly mode by key: it moves, Escape ends it, and keys work as commands again. Flyby preview: play, scrub in the timeline, Escape. Preview of one camera from its menu, Escape. A command
    key during a preview ends the preview first.
11. Float a panel, dock it as a tab, switch tabs, load each saved layout, reset the layout. The panels keep working. Then change a setting of the texture map: the map in the docked panel
    follows.
12. Options: colors, toolbar buttons, mouse settings, step height: everything changes at once, without a restart.
13. Each tool window with the main window minimized and restored, on two monitors with 100 and 150 percent: the places are remembered.
14. Change a wad and a texture file outside of the program: both load again. The same just before another level is opened: no message about the old one, no unsaved mark in the new one. Replace
    a wad: item browser and content browser follow.
15. Level settings: change the game version, the light quality and a texture path; Apply, undo, redo.
16. Compile and play. Wait for an automatic backup: the message in the status bar. Close with unsaved changes: Cancel, then Save.
17. Copy a room and a group of objects from one running editor to another, also while another program holds the clipboard. File dialogs: open, save as, export of a room, import of
    geometry.
18. One agent session: it adds a room, paints, backs up, undoes. The user undoes one of its steps. Then open another level during the session and let the agent read the level: it sees the
    new one.

## Run 17: the building of rooms and the 3D view

The code that builds the rooms of a level was put in order. Its output has to stay the same, apart from the backs of double-sided faces in Tomb Engine: they get their
direction turned around, for the light and the bump maps on them.

1. All test projects once, as in step 3 of "How to run the checks". Recorded levels fail, since that repair changes them and only Windows can record them again:
   `Shading.classic.windows.txt` and all files `*.tombengine.windows.txt` and `*.tombengine.compressed.windows.txt`. Put the measured files (`GoldenActual` in the
   folder for temporary files) into the folder of the report, and change nothing in the tests. Any other recorded level that fails is a fault to report, with its
   measured file. A row that ends as inconclusive because Windows never recorded it: run its test class once with `TE_UPDATE_GOLDENS=1` (it fails on purpose), copy
   the new files into the folder of the report, and undo every change in the `Goldens` folders.
2. Tomb Engine, a level with a double-sided grate, once on a wall and once on a floor, and one with a bump map on it: seen from both sides in the light of a flare,
   neither side is black or lit from the wrong side. A static that is merged into the room and has double-sided faces looks right from both sides as well.
3. A large level for Tomb Engine and one for TR4 or TRNG that an earlier version compiled: both compile without a new warning, the file of the Tomb Engine level is at most some
   percent larger, and a walk through a few rooms shows no hole, no missing wall and no wrong light.
4. "Animate textures" (View menu, and a button of the toolbar beside the slide directions; a toolbar of an older version gets it through "Customize..." in
   its context menu) in a level of each engine that is there. Water, waterfalls and flames move, a turned and a mirrored face and a triangle too, at about the speed and in the direction of the game. Compare one
   waterfall with the game: the direction counts, not the exact speed.
   - The Task Manager shows no load of the editor while another program is in front, while the window is minimized, in the 2D map, and while the
     camera looks at a wall without an animated face. The textures go on as soon as the editor is back in front.
   - Painting, undo, and a change in the window of the animated textures show at once. Light and the bilinear filter look the same on the moving faces.
   - A large level with many animated faces: moving the camera feels as smooth as with the option off.
   - The button stays pressed after a restart.
5. "Gizmo arrows along the object" (toolbar, beside the fly mode): a static turned by 30 degrees moves along its own arrows, in steps, and Undo takes the
   whole drag back. Off again, it moves on the grid as always. A sun and a spot turn the arrows, a point light, a sink and a sound source do not. The size
   of a turned box volume changes along the handle that is dragged. While something is dragged, the text beside the object tells the change, readable
   and without covering the arrows.
6. Lighting mode, two rooms with clearly different ambient light and a portal between them: the light fades over the last sector on both sides, without a
   hard edge. Move a light near the portal: the edge of the other room follows at once, and dragging is as smooth as before. Make the portal solid: the hard
   edge is back. Build the level and compare the place with the game, once for TR4 and once for Tomb Engine.
7. Lighting mode with a light of intensity 2 close to a wall with a dark and a bright texture, in a Tomb Engine level and in a TR4 level, with Vulkan, DirectX 11 and
   OpenGL. Tomb Engine: the texture gets brighter and its black stays black. TR4: it gets a little milky. No flicker and no stripes on the bright faces
   while the camera moves. A selected and a highlighted bright sector look like others. Compare with the game.
   With "Animate textures" on, an animated face in that light moves without a still picture shining through.
8. Lighting mode with "Show room lights on objects" in the View menu on (it is off at first): imported geometry with "Calculate from room lights" and a merged static mesh are
   brighter near a light and dark away from it. Drag the light: they follow, a little later in a large room, and the view stays smooth. A selected object has the color of the
   selection. Off: they look as before. Build the level and compare with the game, once for TR4 and once for Tomb Engine. The switch survives a restart.
