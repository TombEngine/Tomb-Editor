# Windows report, run 3

Third run of the checks of `docs/windows-checks.md` on the same Windows laptop, on 2026-12-21, in the order of its
section "Run 3: what to check first". Run 2 is in `docs/windows-report-2.md`. Items are numbered for reference.
This report is pushed in parts while the run goes on; a section marked "in progress" is not finished.

## Summary

(in progress)

## Machine and commit

- Windows 11 Pro 10.0.26300 x64; keyboard layouts English (United Kingdom) (default, QWERTY) and Polish.
- GPU: NVIDIA GeForce RTX 3050 Laptop GPU, driver 610.91 (32.0.16.1091); also an Intel UHD Graphics. .NET SDK
  10.0.405; Vulkan SDK 1.4.370.0 (dxc 1.10.0.5607).
- Commit tested: `365e393555136dc8f272bc1a22eebf2bb4598f52` ("Order the checks of Windows run 3"), the tip of
  `claude/optimistic-cray-u36w42`. It already held the run 2 commits of `claude/windows-checks`, so the merge was a
  fast-forward; the results are on `claude/windows-checks`.
- Two monitors, both 1920x1080 at 125 percent: the primary, and a second one to its left (virtual desktop from X
  -1920). Run 2's two-monitor checks had the primary at 100 percent; this run could not change the scale (nobody at
  the machine), so the checks that need two different scales are not run (item 3).
- Every test run with `TOMBEDITOR_VK_VALIDATION=1`.

## Builds

| Build | Result |
| --- | --- |
| `Tomb Editor.slnx` Debug x64 | 0 errors, 814 warnings |
| `Tomb Editor.slnx` Release x64 | 0 errors, 809 warnings |

## 1. Start and close of the apps

Each app started for 30 seconds, its windows listed, then closed with `CloseMainWindow`.

| App | Debug | Release |
| --- | --- | --- |
| TombIDE | passed: window "TombIDE", responding, closed (exit 0) | passed, same |
| Tomb Editor | passed: window, responding, closed (exit 0) | passed, same |
| WadTool | passed: window, responding, closed (exit 0) | passed, same |
| SoundTool | passed: window "SoundTool - Untitled", responding, closed (exit 0) | passed, same |

No WARN, ERROR or FATAL line in the logs of these starts. The run 2 blocker (TombIDE's duplicate command id
`levels.rename`) is fixed.

## 2. Closing Tomb Editor, and the second monitor

Tomb Editor Debug on a separate user data folder (`TOMBEDITOR_USERDATA_DIR`). The palette was opened with the "Search
commands" button (log line `ShowCommandPalette`); it shows inside the main window.

| # | Check | Result |
| --- | --- | --- |
| 2.1 | Posted `WM_SYSCOMMAND SC_CLOSE`, palette never opened | passed: closed |
| 2.2 | SC_CLOSE after the palette was opened and closed by opening a menu | passed: closed (run 2 item 2 fixed) |
| 2.3 | SC_CLOSE with the palette left open | passed: closed |
| 2.4 | UI Automation `WindowPattern.Close`, palette closed by a menu, and palette left open | passed: closed both times |
| 2.5 | A real Alt+F4 (key events to the foreground editor) with the palette open | passed: closed; the log ends "Tomb Editor has exited cleanly." |
| 2.6 | Alt+F4 with the modal Options dialog in front | passed: only the dialog closed, the editor kept running |
| 2.7 | The unsaved changes prompt on these closes (Cancel keeps the editor) | not run: needs an edited level; for the owner |
| 2.8 | "Close window" on the taskbar | not run (it sends the same SC_CLOSE as 2.2 and 2.3) |
| 2.9 | Options keeps its place (run 2 item 5): moved and sized, closed by the Close button, OK and Cancel | passed: reopens at the same place and size each time; after a restart too; `state.windowPlacements` has `Options` |
| 2.10 | Main window moved to the second monitor (-1800,60, 1500x900), restart | passed: opens there; closed maximized there, opens maximized there and restores to that place |
| 2.11 | Level settings kept on the primary monitor while the main window is on the second, reopened after a restart and after the main window moved down 100 pixels | passed: opens on the primary at X 300; Y fitted to the work area (145 + 875 = 1020, the bottom of the work area) |
| 2.12 | WIN3-B: the same with the two monitors at different scales (the 33-pixel jump of run 2 item 22) | not run: both monitors were at 125 percent and nobody could change the scale; for the owner |

## 3. Tests

Every project under `Tests/` with `dotnet test -c Release -p:Platform=x64 --no-build`, the CI filters for
`TombLib.Scripting.Wpf.Tests`, `TombLib.Workbench.Tests` and `TombIDE.ScriptingStudio.Tests`, display at 125 percent,
validation on. The failing classes were run a second time.

| Project | Total | Passed | Failed | Other |
| --- | --- | --- | --- | --- |
| DarkUI.WPF.Tests | 608 | 608 | 0 | 0 |
| SoundTool.Tests | 140 | 140 | 0 | 0 |
| TombEditor.Core.Tests | 384 | 384 | 0 | 0 |
| TombEditor.Tests | 2042 | 2033 | 9 | 0 |
| TombIDE.Core.Tests | 2717 | 2716 | 0 | 1 |
| TombIDE.ScriptingStudio.Tests | 1216 | 1213 | 1 | 2 |
| TombIDE.Tests | 330 | 330 | 0 | 0 |
| TombLib.Data.Tests | 106 | 106 | 0 | 0 |
| TombLib.Rendering.Graphics.Tests | 33 | 30 | 0 | 3 |
| TombLib.Scripting.Tests | 1386 | 1385 | 0 | 1 |
| TombLib.Scripting.Wpf.Tests | 445 | 443 | 0 | 2 |
| TombLib.Tests | 1173 | 1173 | 0 | 0 |
| TombLib.Theming.Wpf.Tests | 200 | 200 | 0 | 0 |
| TombLib.Workbench.Tests | 463 | 463 | 0 | 0 |
| WadTool.Core.Tests (new) | 32 | 32 | 0 | 0 |
| WadTool.Tests | 369 | 364 | 5 | 0 |

Against run 2: 9 new failures (7 of them in tests that did not exist in run 2), 6 still failing, 41 fixed. "Other" is
inconclusive by design: the TRNG row of `ProjectCreationTests` (see 3.3), the real recycle bin and symbolic link
tests of the studio, the X11, Wayland and Metal surfaces, a data gap of the TRNG constants, and two opt-in tests.

### 3.1 Goldens

No golden differs. All of these pass without `TE_UPDATE_GOLDENS`:

| Tests | Passed |
| --- | --- |
| `CommandCatalogTests` | 1 |
| `CommandEffectsTests` (`NewLevel` included: run 2 item 6 fixed) | 347 |
| `CommandEffectsThroughTheHostTests` | 339 |
| `UndoRoundTripTests`, `UndoRoundTripThroughTheHostTests` | 40, 39 |
| `DialogSkippedCommandTests`, `HotkeyLoaderTests`, `HotkeyMigrationTests` | 32, 17, 4 |
| `EditorForwardingTests` (the new methods of P35-EF to P35-M) | 54 |
| `TombEngineCompiledOutputGoldenTests` (no golden shows `ends=CRLF`) | 33 |
| `RoomVertexGoldenTests`, `PortalShadeMatchTests`, `TexturePackingGoldenTests`, `CompiledObjectTablesGoldenTests`, `SoundDetailsTests` | 16, 3, 17, 2, 5 |
| WadTool and TombEditor `AgentCommands` goldens (`WadToolAgentBridgeTests`, `TombEditorAgentRulesTests` golden test) | pass |

No golden of the checklist was missing on Windows, so nothing was written with the variable and no golden is
committed in this run.

### 3.2 Checks of the sections that pass

`InteractiveCommandHostTests` 10, `InteractiveCommandFamilyTests` 7, `CommandGroupSeamTests` 13, `SurfaceParityTests` 3
(run 2 item 13 fixed), `ModesGroupTests`, `ViewGroupTests`, `ShellGroupTests`, `SectorGroupTests` 69 (run 2 item 14
fixed), `TombEditorCompositionTests` 8, `FootStepSoundsWindowViewModelTests` 3, `BumpMapsWindowViewModelTests` 2,
`PortalPropertyUndoTests` 4, `LevelSettingsUndoTests` 26, `WadToolStartupGraphTests`, `SoundToolStartupGraphTests` (run
2 item 7 fixed), `WadToolUndoTests` 13 and `WadToolUndoSafetyTests` 26 (run 2 items 10 and 11 fixed), `SoundToolUndoTests`,
`WadToolCompositionTests`, `MeshEditorWindowViewModelTests`, `WadActionsMeshExportTests`, `WadToolValidateCommandTests`,
`ShellCommandHostTests`, `ProjectAgentBridgeTests`, `LevelCommandsTests`, `AgentFileCommandsTests` 14,
`LegacyConfigurationReaderTests` 9, `DialogCenteringTests` 17 at 125 percent (run 2 item 8 fixed),
`WorkbenchDialogCenteringTests` 12, `HostCSharpColorTests`, the four `*AgentReferenceTests`, `TombLibWpfViewTests` (run 2
item 20 fixed). TombLib.Workbench.Tests `ARemoval_HidesTheValueAtOnce_AndRemovesItFromTheFile` passed.

### 3.3 Failures

Each with its message. "Guess" marks a cause that was not proven.

1. **`LevelBuildCommandTests.WhatACompileFillsInTheLevelSettingsIsOneUndoStep_ThatTheUndoTakesBack`** (new, fails twice):
   "Assert.IsTrue failed. Default sound catalog was preloaded automatically. Also executable path was upgraded to new
   TEN directory structure." Cause (read in the code, close to certain): the test looks for a line that contains
   "Executable path" (ordinal, capital E). `EditorActions.PrepareSettingsForBuild` writes "Executable path" only when it
   filled in nothing before; here the default sound catalog is found beside the test binaries, so the line reads
   "Also executable path". The test should not depend on whether a default catalog is present.
2. **`PortalWindowViewModelTests`**, three tests (new, Windows only, fail twice):
   `OkIsOneStepNamedAfterTheWindow_ThatRestoresTheEffectAndTheReflections_AndRedoesThem`: "Assert.IsFalse failed.";
   `OkWithoutAChangeAndCancelMakeNoStep`: "Assert.IsFalse failed.";
   `TheStepOfTheWindowIsUndoneBeforeAnOlderToggleOfTheOpacity_SoEachUndoTakesBackOnlyItsOwnChange`: "Assert.IsFalse
   failed. The newest step is the one of the window." Guess: after `Undo()` the reflections are not back, or (second
   test) an undo step exists although OK made no change and Cancel was pressed. `PortalPropertyUndoInstance` copies the
   reflections correctly, so the step may not reach the history of `editor.UndoManager` in this test host, or the
   portal of `UndoTestSupport.CreateSelectedPortal` fails the step's `Valid` check. Not traced further.
3. **`ObjectsCommandTests.TheLuaPropertiesOfAMoveableAreSetAsTheirTypesTakeThem_ReadBack_AndUndoneInOneStep`** (new):
   "An objects test failed: Assert.AreEqual failed. Expected:<LuaPropertiesResult { ... Properties =
   System.Collections.Generic.List`1[TombEditor.Commands.Objects.LuaPropertyEntry] }>. Actual:<...the same...>". The
   two print the same 401 characters. Cause (close to certain): the record has a `List` member, which record equality
   compares by reference, as in run 2 item 17.
4. **`ObjectsCommandTests.TheTrngFlagsOfAStaticMeshAreSetByName_AndTheScaleTakesTheBitsOfTheStandardFlags`** (new):
   "Assert.AreEqual failed. Expected:<1028>. Actual:<1030>." The test expects `4 | 1024` after `ngFlags {
   disableCollision, hardShatter }`; the OCB also has the bit of value 2. Guess: the statue of the fixture starts with
   OCB 2 (or 2 is in its standard flags) and the edit keeps it, where the test assumes OCB 0.
5. **`TombEditorAgentRulesTests.EveryCoreOnTheListRunsWithStrictDialogs_AndShowsNothing`** (still failing, new message):
   "Assert.IsTrue failed. textures.get-tile-maps has no run in the tables of the groups." Guess: AG-GAPS-2 added
   `textures.get-tile-maps` to the list without a row in the test's run tables.
6. **`LevelDataCommandTests.EachEditIsOneUndoStep_AndTheUndoAndTheRedoRestoreTheLevel`** (still failing, run 2 item 18):
   "A level data test failed: ... edit trigger: the undo restores the level." Only one line of 195 differs: sector
   (6,3) of room 0 has `triggers=[trigger[(6,2)-(6,3)], trigger[(6,3)-(7,3)]]` before and
   `[trigger[(6,3)-(7,3)], trigger[(6,2)-(6,3)]]` after the undo. The checklist says this test must pass now.
7. **`FirstLevelWalkthroughTests.TheWalkthroughBuildsChecksAndCompilesTheLevel_AndEveryCallAnswersAndLeavesTheUndoStepsAsTheDocumentShows`**
   (still failing, run 2 item 19): "level.playability (line 181) does not answer as the document shows (line 185):
   $.entries[0]: no item of the answer after the ones matched before matches {"kind": "pickup", "room": 1, "x": 3,
   "z": 6, "reached": true, "step": 0, "problem": "none"}; the answer is []". The checklist says this test must pass
   now.
8. **WadTool `AnimationEditorToolsTests.EndingAnEditorSessionClosesItsToolWindows_AndLeavesThoseOfAnotherEditorOpen`**
   (new, fails twice): "Assert.AreEqual failed. Expected:<0>. Actual:<1>. The windows of another editor stay open."
   Disposing the first editor session closed one tool window of the second session too. Guess: a product fault of
   WT-GOD-5 (the tool windows of a session are closed by type, or a window registers with the wrong session); worth a
   look, since a user with two animation editors would lose a window.
9. **WadTool `MeshListSearchBoxTests.TheMeshListSearchIsASearchBoxThatSubmitsTheSearchAndKeepsEscapeForTheDialog`**
   (passed in run 2, fails twice): "Assert.AreEqual failed. Expected:<SearchCommand>. Actual:<Tree.SearchCommand>. Enter
   runs the search, as the key binding did." Cause (close to certain): WT-GOD-6 moved the mesh list to the
   `MeshEditorTree` part and the window now binds `Tree.SearchCommand`; the test still expects the old path.
10. **WadTool `ToolBarSeparatorTests`**, three tests (still failing at 125 percent, run 2 item 21): "Assert.AreEqual
    failed. Expected:<7>. Actual:<7.2>." They passed at 100 percent in run 2.
11. **TombIDE.ScriptingStudio `DockPanelMenuIconTests.TheHideItem_DrawsTheCloseImageOfTheHost_BeforeAndAfterAPaletteSwitch`**
    (passed in run 2; failed in the full run, passed in the rerun): "Assert.IsTrue failed. The template of the Hide
    item draws its icon." Flaky; guess: timing of the template after the palette switch while the machine was busy.
12. `ProjectCreationTests.TheShippedPackagesInstallAProjectThatOpens (trng,True)` is now inconclusive with the reason,
    as WIN3-A intended: "A virus scanner of this machine refused a shipped file of the trng package, so the install
    could not be checked here: Operation did not complete successfully because the file contains a virus or
    potentially unwanted software." Passed as a check; the other rows pass.

## 5. Agent references

`dotnet run --project Tools/AgentReference -p:Platform=x64 -- --check`: passed, exit 0, all four current
(`tombeditor-commands.md`, `wadtool-commands.md`, `soundtool-commands.md`, `tombide-projects-commands.md`).