# Windows report, run 3

Third run of the checks of `docs/windows-checks.md` on the same Windows laptop, on 2026-12-21, in the order of its
section "Run 3: what to check first". Run 2 is in `docs/windows-report-2.md`. Items are numbered for reference.
This report was pushed in parts while the run went on; this version is the finished one.

## Summary

Blockers: none. The run 2 blocker is fixed: TombIDE starts and closes in Debug and Release (item 1).

Worth a look first:

- WadTool: closing the Anim commands window without a change marks the animation changed, so closing the animation
  editor then asks to save (item 6.14). Seen twice by hand.
- WadTool: every wad open logs a `JsonException` from `ConversionResultReporter` ("The JSON property 'area' could not
  be mapped ... `ConversionResult`"); no popup, log only (item 6.12).
- WadTool test: ending one animation editor session closes a tool window of another (item 3.3.8). Possible product
  fault of WT-GOD-5.
- 15 failing tests (items 3.3.1 to 3.3.11): TombEditor.Tests 9, WadTool.Tests 5, ScriptingStudio 1 (flaky); details
  in 3.3. Still failing from run 2: items 3.3.6 and 3.3.7 (run 2 items 18 and 19) and 3.3.10 (125 percent toolbar
  separators). Several new ones look like tests that were not updated (3.3.1, 3.3.5, 3.3.9).
- No characterization golden changed; nothing was written with `TE_UPDATE_GOLDENS` (3.1). The known Linux-flaky
  `ARemoval_HidesTheValueAtOnce_AndRemovesItFromTheFile` passed.

Passed: start and close of all four apps (1); Tomb Editor closes with the close button after the command palette,
in every way tried (2.1 to 2.6, 6.25); window places on the second monitor (2.9 to 2.11); shaders rebuild with no
change (4); agent references current (5); the WadTool open, save, copy, new wad and editor window checks, and the
Tomb Editor menu, undo, hotkey and palette samples (6).

Later the same evening the owner set the primary monitor to 100 percent (the second stays at 125). Then the
two-scale checks passed: run 2 item 22 is fixed (2.12, section 7), the scale tests of run 2 all pass at 100 percent,
the three `ToolBarSeparatorTests` of 3.3.10 included (7.2), and WadTool Save As passed (6.9).

Not run (for the owner, listed in 6.3): the portal, Texture sounds and Bump maps windows (6.27 to 6.29), a level build
and play (6.30), and a few smaller items.

## Machine and commit

- Windows 11 Pro 10.0.26300 x64; keyboard layouts English (United Kingdom) (default, QWERTY) and Polish.
- GPU: NVIDIA GeForce RTX 3050 Laptop GPU, driver 610.91 (32.0.16.1091); also an Intel UHD Graphics. .NET SDK
  10.0.405; Vulkan SDK 1.4.370.0 (dxc 1.10.0.5607).
- Commit tested: `365e393555136dc8f272bc1a22eebf2bb4598f52` ("Order the checks of Windows run 3"), the tip of
  `claude/optimistic-cray-u36w42`. It already held the run 2 commits of `claude/windows-checks`, so the merge was a
  fast-forward; the results are on `claude/windows-checks`.
- Two monitors, both 1920x1080 at 125 percent: the primary, and a second one to its left (virtual desktop from X
  -1920). Run 2's two-monitor checks had the primary at 100 percent. Later in the evening the owner set the primary
  to 100 percent (work area to 1032) and the machine restarted; section 7 and items 2.12 and 6.9 were run then.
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
| 2.7 | The unsaved changes prompt on these closes (Cancel keeps the editor) | passed in part (item 6.25): SC_CLOSE on an edited level with the palette opened once asks "Your unsaved changes will be lost. Do you want to save?" (Yes / No / Cancel); No closes cleanly. Cancel not tried; for the owner |
| 2.8 | "Close window" on the taskbar | not run (it sends the same SC_CLOSE as 2.2 and 2.3) |
| 2.9 | Options keeps its place (run 2 item 5): moved and sized, closed by the Close button, OK and Cancel | passed: reopens at the same place and size each time; after a restart too; `state.windowPlacements` has `Options` |
| 2.10 | Main window moved to the second monitor (-1800,60, 1500x900), restart | passed: opens there; closed maximized there, opens maximized there and restores to that place |
| 2.11 | Level settings kept on the primary monitor while the main window is on the second, reopened after a restart and after the main window moved down 100 pixels | passed: opens on the primary at X 300; Y fitted to the work area (145 + 875 = 1020, the bottom of the work area) |
| 2.12 | WIN3-B: the same with the two monitors at different scales (the 33-pixel jump of run 2 item 22) | passed, see 7.1 (run later, with the primary at 100 percent) |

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
    failed. Expected:<7>. Actual:<7.2>." They passed at 100 percent in run 2, and pass at 100 percent in this run
    too (7.2), so they depend on the display scale only.
11. **TombIDE.ScriptingStudio `DockPanelMenuIconTests.TheHideItem_DrawsTheCloseImageOfTheHost_BeforeAndAfterAPaletteSwitch`**
    (passed in run 2; failed in the full run, passed in the rerun): "Assert.IsTrue failed. The template of the Hide
    item draws its icon." Flaky; guess: timing of the template after the palette switch while the machine was busy.
12. `ProjectCreationTests.TheShippedPackagesInstallAProjectThatOpens (trng,True)` is now inconclusive with the reason,
    as WIN3-A intended: "A virus scanner of this machine refused a shipped file of the trng package, so the install
    could not be checked here: Operation did not complete successfully because the file contains a virus or
    potentially unwanted software." Passed as a check; the other rows pass.

## 4. Shaders

`dotnet build -t:CompileShaders` in `TombLib/TombLib.Rendering.Graphics` with dxc 1.10.0.5607: exit 0, and no `.spv`
file changed, so there is nothing to commit. No `.hlsl` file changed between `e696be283` and `365e39355`; the only
shader change in that range is run 2's own rebuilt `RoomGeometry.ps.spv`.

## 5. Agent references

`dotnet run --project Tools/AgentReference -p:Platform=x64 -- --check`: passed, exit 0, all four current
(`tombeditor-commands.md`, `wadtool-commands.md`, `soundtool-commands.md`, `tombide-projects-commands.md`).
## 6. By-hand checks

Driven with UI Automation and Win32 messages (menus, buttons, file dialogs) and a few real key events. WadTool Debug
on its own user data folder, on copies of `TombEditor/Resources/assets/Wads/TombEngine.wad2` in a work folder; Tomb
Editor Debug on its own user data folder, on the new level it starts with.

### 6.1 WadTool

| # | Check | Result |
| --- | --- | --- |
| 6.1 | Start with no wad | passed: title "WadTool"; Save Wad2 and Save Wad2 as off; Animated textures, Mesh editor, Property editor and Convert off |
| 6.2 | Open destination (File menu, file dialog) | passed: title "WadTool - <path>"; Moveables 130, Textures 794; Save Wad2 off, Save Wad2 as on. Logs an error, see 6.12 |
| 6.3 | Open source | passed: both trees filled. Logs an error, see 6.12 |
| 6.4 | Change slot with nothing selected | passed: says "Error / You must have an object selected", nothing changes |
| 6.5 | Add object with nothing selected in the source | passed: "You must have two wads loaded and at least one source object selected." |
| 6.6 | Copy a moveable into a taken slot ((1) LARA_EXTRA_ANIMS) | passed: "Occupied slot" asks "replace it (Yes) or select another Id (No)", with Cancel. No opens "Select slot" listing free slots only; its Cancel copies nothing. Yes replaces: title gets `*`, Save Wad2 on, Edit menu "Undo Copy selected source objects" |
| 6.7 | The same copy a second time | passed: asks "Occupied slot" again; Cancel changes nothing |
| 6.8 | Save | passed: file written, `*` and Save Wad2 go off |
| 6.9 | Save As | passed (run later, after a restart): Save Wad2 as..., name typed into the file name box (Alt+N, real keys), Enter: the new file is written, the title shows its path, the old file is untouched. Save As onto an existing file, No to "already exists, replace?": back in the file dialog; Esc: nothing written, the title unchanged. (In the first attempt my driver posted messages to the dialogs instead of keys; the title then showed the file name only. That did not happen with real keys, so I put it down to the driver.) |
| 6.10 | New Wad2 | passed: asks the game version, OK gives "WadTool - Untitled"; copying into a free slot asks nothing (Moveables 1) |
| 6.11 | New Wad2 on the changed untitled wad, "Save changes? Yes", then Cancel the file prompt | passed: the wad stays as it was (title "Untitled*", Moveables 1) |
| 6.12 | Errors in the log | failed (no popup, log only): each wad open logged `ERROR ... A command or a surface of WadTool failed. System.Text.Json.JsonException: The JSON property 'area' could not be mapped to any .NET member contained in type 'WadTool.Commands.ConversionResult'.` at `ConversionResultReporter.HandleCommandRunCompleted` (ConversionResultReporter.cs line 36). Cause (close to certain): the reporter reads the value of every completed run as a `ConversionResult` before it checks the command id, and a value with other members (the open answer has `area`) throws. Two such errors in this session |
| 6.13 | Animation editor (Edit item on a moveable) | passed: opens "Animation editor - (1) PISTOLS_ANIM"; State changes and Anim commands open; closing with No to the save question leaves nothing open |
| 6.14 | Closing the Anim commands window without a change | failed: the animation editor's title gets `*`, and closing the editor then asks "You have unsaved changes. Do you want to save changes to animations?". Seen twice. The State changes window, opened and closed the same way, leaves no `*`. Guess: closing the Anim commands window applies its list back and marks the animation changed even when nothing changed |
| 6.15 | Animated textures (Tools) | passed: opens; it has no OK, closes with the title bar |
| 6.16 | Mesh editor (Tools) | passed: opens "Mesh editor - Mesh_0"; OK closes it |
| 6.17 | Property editor (Tools) | passed: opens "Item Properties"; OK closes it |
| 6.18 | Close WadTool with an unsaved wad | passed: "Save changes?", No; the log ends "WadTool has exited cleanly." |
| 6.19 | Copy objects between two wads the other way, statics and sprites, Convert wad to TombEngine | not run; for the owner |

### 6.2 Tomb Editor

| # | Check | Result |
| --- | --- | --- |
| 6.20 | Each top menu opens and lists its items | passed: File 10, Edit 14, View 6, Rooms 12, Items 17, Textures 13, Transform 27, Tools 7, Window 17, Help 2; items that need a selection or content are off |
| 6.21 | Menu commands: Rooms > New room > New room right, Transform > Flatten floor | passed: log `NewRoomRight`, `FlattenFloor`; Undo turns on |
| 6.22 | Edit > Undo and Edit > Redo | passed: log `Undo`, `Redo`; Undo and Redo turn on and off as expected |
| 6.23 | Hotkeys: Ctrl+Z, Ctrl+Y, Ctrl+Z (real key events) | passed: log `Undo`, `Redo`, `Undo`. Esc logs `CancelAnyAction` |
| 6.24 | View > Command palette... | passed: log `ShowCommandPalette`; Esc closes it |
| 6.25 | Close with the window's close button after the palette was opened, level changed | passed: the "Exit" prompt (item 2.7), No closes; log ends "Tomb Editor has exited cleanly." |
| 6.26 | Toolbar buttons, and a sample of hotkeys per command family | not run; for the owner |
| 6.27 | Portal window: one undo step "Edit portal", Ctrl+Z / Ctrl+Y, OK without change and Cancel add none, Toggle opacity then window then two undos | not run (needs a portal, double-click in the 3D view); for the owner. Its tests fail on this machine (3.3.2) |
| 6.28 | Texture sounds window: one step "Texture sounds", Undo and Redo, no step without a change | not run (needs a texture and selections in the texture panel); for the owner |
| 6.29 | Bump maps window: one step "Bumpmaps", custom bump file, Undo and Redo, cancelled picker adds no step | not run; for the owner |
| 6.30 | A level build and play | not run (needs a game folder and a level); for the owner |
| 6.31 | Settings import of WIN3-A (an old XML with a space name separator) | not run; for the owner |
| 6.32 | Agents: the new commands of AG-GAPS-4 and AG-GAPS-5 through their test hosts | passed through the tests (section 3); not tried with a live agent |

### 6.3 For the owner

Items 2.7 (Cancel), 6.19, 6.26 to 6.31: they need a person at the machine, a real level, or a game folder.

## 7. Two monitors at different scales

Run later the same evening, after the owner set the primary monitor to 100 percent and the machine restarted: the
primary 1920x1080 at 100 percent (work area to 1032), the second 1920x1080 at 125 percent to its left (X from -1920,
work area to 1020). Same build; Debug for the by-hand checks, Release for the tests; validation on.

### 7.1 Dialog places (WIN3-B, run 2 item 22)

Tomb Editor on a fresh user data folder. Level settings is 800x540 DIPs (1000x675 pixels at 125 percent). Windows
moved by script (`SetWindowPos` in physical pixels, at the size a drag gives on that monitor), so whether the dialog
jumps visibly as it opens could not be judged.

| # | Check | Result |
| --- | --- | --- |
| 7.1.1 | Main window on the 125 percent monitor (-1800,60, 1500x900); Level settings kept on the 100 percent monitor at 300,380 (800x540) and closed; main window moved down 40; Level settings reopened | passed: at 300,420, 800x540 (40 lower). Y 380 was chosen so the dialog fits at its 100 percent size but not at its 125 percent size (380 + 675 > 1032): with the fault of run 2 it would have opened at Y 357 |
| 7.1.2 | The same, main window moved down 100 | passed: at 300,480, 800x540 (bottom 1020, inside the work area) |
| 7.1.3 | The other way round: main window on the 100 percent monitor (100,60); Level settings kept on the 125 percent monitor at -1700,300 (1000x675); main window down 40 | passed: at -1700,340, 1000x675 |
| 7.1.4 | The same, main window down 100 (300 + 100 + 675 = 1075 would pass the end of the work area, 1020) | passed: fitted at -1700,345 (bottom 1020), with its size at 125 percent |
| 7.1.5 | Level settings moved from the 125 percent monitor to the 100 percent one, closed and reopened with the main window where it was | passed: reopens where it was left, with the size it was left at |

Tomb Editor then closed cleanly.

### 7.2 Tests that depend on the display scale

The tests of run 2's sections "At 100 percent" and "Two monitors", with the primary at 100 percent:

| Tests | Result |
| --- | --- |
| DarkUI.WPF.Tests, the whole project (`DialogCenteringTests`, `TemplatePixelTests` included) | 608 passed |
| TombEditor.Tests `EditorViewsThemeTests` | 1 passed |
| TombIDE.Tests `ShellViewsTests`, `StartPageViewTests`, `ButtonOutlineTests`, `NewProjectViewTests` | 38 passed |
| WadTool.Tests `ToolBarSeparatorTests`, `WadToolWindowBindingTests` | 6 passed (so 3.3.10 fails at 125 percent only) |
| SoundTool.Tests `MainWindowStyleTests` | 6 passed |
| TombIDE.ScriptingStudio.Tests `ArgumentHintSlideTests`, `FindInFilesViewLayoutTests`, `TextRenderingPageTests`, `ExplorerEditBoxTests`, `ScriptCatalogViewTests`, `ExplorerOperationsTests`, `DockPanelMenuIconTests` | 92 passed (3.3.11 included) |
| TombLib.Workbench.Tests `WorkbenchDialogCenteringTests` | 12 passed |
| TombLib.Tests `RememberedWindowPositionTests` | 5 passed |
