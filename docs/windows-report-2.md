# Windows report, run 2

Second run of the checks of `docs/windows-checks.md` on the same Windows laptop, on 2026-12-21. The first run is in
`docs/windows-report.md`; item numbers here are new.

## Summary

- **TombIDE does not start (Debug and Release): "Duplicate command id in catalog: levels.rename."** The shell
  catalog (`ShellCommandIds.LevelRename`) and the new agent commands (`AgentCommandIds.RenameLevel`, added by 94681ac32
  "Give agents the rename, move and delete of a TombIDE level") both use `levels.rename`; `levels.delete` is shared
  too. The window opens behind an unhandled error and the process does not close. No TombIDE test builds both
  catalogs into one host, so the test projects pass (item 1).
- WadTool and SoundTool start in Debug and Release, Options > AI agents opens in both, and they close cleanly: the fix
  of the first run's item 16 works. Tomb Editor starts and closes cleanly in Debug and Release.
- **After the command palette has been opened once, Tomb Editor ignores `WM_SYSCOMMAND SC_CLOSE`** (the message of
  Alt+F4 and of "Close window" on the taskbar); the title bar Close button and a plain `WM_CLOSE` still close it
  (item 2).
- Settings: the old XML is imported once, Options shows its values, values changed in Options survive a restart, the
  main window and Level settings open where they were, and the settings file watcher works. Three faults: a space
  separator of the autosave name is imported as an empty string, `editor.stepHeight` (the default) is written to the
  JSON at every start, and the Options dialog does not keep its place (items 3 to 5).
- Builds pass (Debug, Release, all five tools). The merged tip changed `RoomGeometry.hlsl`; its pixel shader was
  rebuilt with dxc and committed; the render tests pass with it.
- Tests (125 percent display scale): 41 new failures against run 1, 80 fixed. 27 of the new ones came from goldens
  that did not exist yet, had to be written again on Windows, or missed the new commands; they pass now. One passed in
  a rerun. The other 13, and the ones still failing from run 1, are listed below with their messages (items 6 to 21; item 22 is from the two-monitor checks).
  `CommandEffectsTests.NewLevel` differs from its golden (two events swap places); it was not regenerated (item 6).
- Goldens: 25 written on Windows (kind b) and the three hotkey fixtures regenerated (kind c, four missing lines each).
- The agent references are current; `Pack-Suite.ps1 -SkipPack` passes its required-files check.
- At 100 percent every display scale test of the checklist passes, also the two that fail at 125 percent (items 8
  and 21).
- Two monitors (100 and 125 percent): the placement tests pass, and windows and dialogs keep their monitor across
  restarts and instances (#932). One minor fault: a dialog kept on the lower-scale monitor is fitted with its size at
  the owner's scale and opens up to 33 pixels higher than saved (item 22).

## Machine and commit

- Same machine as run 1: Windows 11 Pro 10.0.26300 x64, keyboard layouts English (United Kingdom) (default, QWERTY)
  and Polish; NVIDIA GeForce RTX 3050 Laptop GPU, driver 610.91; .NET SDK 10.0.405; Vulkan SDK 1.4.370.0 (dxc
  1.10.0.5607).
- `origin/claude/optimistic-cray-u36w42` was at `e696be28358e868e0b521718e649d2beb36d81c5` ("Merge GF-03: Command.cs
  Objects family out of Command.cs"). It was merged into `claude/windows-checks` without conflicts as `01df1f418`;
  every build and test of this report ran on that merge or on the commits after it, which change only `.spv` files,
  goldens and this report.
- Display scale 125 percent for all tests and app starts, as in run 1. At the end the display was set to 100 percent
  and the display scale tests of the checklist ran once more (see "At 100 percent").

## How the checks were run

- `TOMBEDITOR_VK_VALIDATION=1` for every test run (without it the Vulkan tests end inconclusive).
- Every test project with `dotnet test -c Release -p:Platform=x64 --no-build`, with the CI filters for
  `TombLib.Scripting.Wpf.Tests` (`TestCategory!=Performance`), `TombLib.Workbench.Tests` (`TestCategory!=Manual`) and
  `TombIDE.ScriptingStudio.Tests` (`TestCategory!=Performance&TestCategory!=Dump`).
- Failures were compared test by test with the results of run 1 at 125 percent.
- The settings checks ran on a separate user data folder (`TOMBEDITOR_USERDATA_DIR`): the shell of the session runs in
  a packaged app whose view of `%AppData%` is virtualized, so files deleted there come back from the real folder.
- The by-hand checks were done with UI Automation (menus, dialogs, values, window moves) where that was possible;
  the rest is listed at the end.

## Builds

| Build | Result |
| --- | --- |
| `Tomb Editor.slnx` Release x64 | 0 errors, 915 warnings |
| `Tomb Editor.slnx` Debug x64 | 0 errors, 920 warnings |
| Release again after the shader rebuild | 0 errors |
| Tools: AgentReference, DarkUiAbRender, DependencyAudit, ViewRender, ViewRender/StudioViews (Debug x64) | 0 errors each |

The Release output has `TombLib.Compilers.dll`, `DirectXTexNet.dll` and `runtimes\win-x64\native\DirectXTexNetImpl.dll`.
It has no `.pdb` file for any assembly, so the missing `TombLib.Compilers.pdb` matches the others.
`Installer/Velopack/Pack-Suite.ps1 -Version 2.1.0 -SkipPack` (work and output folders outside the repository)
published and staged 1,528 files (464.8 MB) and passed the required-files check; the staged list has
`TombLib.Compilers.dll` and both DirectXTexNet files.

## Shaders

The tip changed `RoomGeometry.hlsl` and committed a `RoomGeometry.ps.spv` compiled by glslang (15,772 bytes).
`dotnet build -t:CompileShaders -p:Platform=x64` in `TombLib/TombLib.Rendering.Graphics` changed only that file
(dxc, 14,644 bytes). `spirv-val --target-env vulkan1.1` passes. With it, at 125 percent and with validation on:

| Tests | Result |
| --- | --- |
| `TombLib.Rendering.Graphics.Tests` | 30 passed, 3 inconclusive (the X11, Wayland and Metal surface tests, not for Windows) |
| `TombLib.Tests` `TestCategory=Vulkan` | 8 passed |
| `TombEditor.Tests` `TestCategory=Vulkan` | 17 passed |
| `WadTool.Tests` `TestCategory=Vulkan` | 16 passed |
| `TombEditor.Core.Tests` `SplitArrowRenderingTests`, `SplitArrowPicturesTests` | 15 passed |

Committed as `8ed54c8e1` (kind a).

## Goldens

### Written on Windows (committed in 5c19ab37e, kind b)

Written with `TE_UPDATE_GOLDENS=1`, then checked by two runs without the variable (both pass).

- `LevelData/Compilers/Goldens/Portals.classic.windows.txt`, `DetachedHalves.classic.windows.txt` and
  `TombEngine/Goldens/Portals.tombengine.windows.txt`, `DetachedHalves.tombengine.windows.txt`: new levels; the same
  sections as the other levels.
- The 15 `*.tombengine.windows.txt` goldens (14 levels and `Objects.tombengine.compressed.windows.txt`) written
  again: in each, only the line of the whole file and the line of the dynamic data changed. Every compiled file is 1
  byte bigger; the dynamic data is 16 bytes smaller in 14 files and 18 bytes smaller in `ImportedGeometry` (973 to
  955). No `*.classic.windows.txt` golden changed.
- `TombLib.Data.Tests/Utils/Goldens/ImageCodecs/PngWriter.Windows.txt` (it differs from `PngWriter.Linux.txt`).
- `Characterization/Goldens/Commands/Delete.map-object.txt` (#821): the light of the hall is deleted, the room is not;
  the objects after it move down one index, so the trigger's target `room#0.obj#3` becomes `obj#2`.
- `Commands/DetachFloorHalves.txt`, `DetachCeilingHalves.txt`, `JoinFloorHalves.txt`, `JoinCeilingHalves.txt`
  (QWERTY): the detach goldens give every sector of the area `(2,2)-(5,4)` a step (`step=0/256` on the sloped sector,
  `0/0` on the flat ones; `3072/3072` for the ceiling), one undo step and one `RoomGeometryChangedEvent`; the join
  goldens leave the level unchanged and show "No sector of the area has a floor (ceiling) with detached halves to
  join."

The same update run of `CommandEffectsTests` also rewrote `Commands/NewLevel.txt`; that change was reverted (item 6).

### Hand-edited goldens (committed in 1bfaaa61d, kind c)

`HotkeyMigrationTests.TheFixturesAreWhatTheSerializerWrites` failed without the variable:

```
default: the result no longer matches ...\Characterization\HotkeyFixtures\default.xml
  line 59: expected [    <HotkeySet CommandName="DisableGeometryPicking" Hotkeys="UseDefault" />]
  line 59: actual   [    <HotkeySet CommandName="DetachCeilingHalves" Hotkeys="UseDefault" />]
```

The regeneration on the en-GB layout added exactly these lines to `default.xml`, `azerty.xml` and `customized.xml`
(the test stops at the first fixture, so only `default.xml` showed in the message):

```
@@ -58,0 +59,2 @@
+    <HotkeySet CommandName="DetachCeilingHalves" Hotkeys="UseDefault" />
+    <HotkeySet CommandName="DetachFloorHalves" Hotkeys="UseDefault" />
@@ -119,0 +122,2 @@
+    <HotkeySet CommandName="JoinCeilingHalves" Hotkeys="UseDefault" />
+    <HotkeySet CommandName="JoinFloorHalves" Hotkeys="UseDefault" />
```

The other hand-edited goldens of the diagonal halves (`CommandCatalog.txt`, KeyBindings `defaults.qwerty.txt`,
`defaults.qwertz.txt`, `defaults.azerty.txt`, `Composition/Goldens/AgentCommands.txt`) were rewritten by the same run
byte for byte the same.

### Characterization goldens that must not change

| Tests | Result |
| --- | --- |
| `CommandCatalogTests` | 1 passed |
| `CommandEffectsTests` | 346 passed, 1 failed: `NewLevel` (item 6) |
| `CommandEffectsThroughTheHostTests` | all pass now that the five new goldens exist |
| `UndoRoundTripTests` | 40 passed |
| `UndoRoundTripThroughTheHostTests` | 39 passed |
| `DialogSkippedCommandTests` | 32 passed |
| `HotkeyLoaderTests`, `RandomCommandTests` | 17 and 17 passed |
| `TombLib.Tests` `WindowsGolden` and `TombEngineCompiledOutputGoldenTests` | 49 passed |

The whole of `Characterization/*` and `KeyBindings/*` after the golden commits: 905 passed, 1 failed (`NewLevel`), in
two runs.

## Agent references

`dotnet run --project Tools/AgentReference -p:Platform=x64 -- --check`: exit 0, all four current
(`tombeditor-commands.md`, `wadtool-commands.md`, `soundtool-commands.md`, `tombide-projects-commands.md`).

## Starting the apps

Each app was started for 25 seconds, its windows listed, then closed with `CloseMainWindow`:

| App | Debug | Release |
| --- | --- | --- |
| Tomb Editor | window, responding, closed (exit 0), log ends "exited cleanly" | same |
| WadTool | window, responding, closed (exit 0) | same |
| SoundTool | window, responding, closed (exit 0) | same |
| TombIDE | window and an error window, did not close in 8 s, killed (item 1) | same |

`WadToolStartupGraphTests` passes; `SoundToolStartupGraphTests` fails (item 7), although SoundTool itself starts.
Options > AI agents opens in WadTool and in SoundTool (switch off, the three modes greyed, Advanced and Copy agent
setup). WadTool with the agent switch turned on: its instance file appears in `Shared\AgentInstances`, and after the
window is closed the process ends (exit 0), the log says "The agent bridge stopped." and "WadTool has exited
cleanly.", and the instance file is gone.

Tomb Editor with the agent switch on (Debug): the command palette opens (log `ShowCommandPalette`); after a close by
the title bar button the bridge stops, the instance file is removed, the log ends with "Tomb Editor has exited
cleanly." and has no "did not end in time" or "failed to end at exit" warning. Closing it by message is item 2. A
second start while one runs hands over and ends at once.

## Settings (Tomb Editor)

On an empty user data folder with only an old `TombEditorConfiguration.xml` (run 1's file with
`Editor_UndoDepth` 37, `AutoSave_TimeInSeconds` 321, `Rendering3D_FieldOfView` 63 and the main window at 140,90,
1250x720, not maximized):

- First start: `LegacyImport.txt` says "The configuration of an earlier version was imported: 6 settings.", the log has
  the same line, `TombEditorSettings.json` holds the three values, and the main window opens at 140,90 with a size of
  1250x720 DIPs (1563x900 pixels at 125 percent). The XML hash is unchanged
  (`89B99587081F25C1...`). The settings code reads `X`/`Y` as screen pixels and `Width`/`Height` as DIPs, so the
  old values are used as they are; whether an old file written by a DPI-unaware version means the same was not
  checked.
- Second start: nothing imported, `LegacyImport.txt` unchanged, the window at the same place.
- Options shows 321 and 37 (General) and 63 (3D window). Changed: autosave interval 333, autosave keep count 12,
  undo depth 41, "Grid border walls in new rooms" on, field of view 72, "Show FPS" on; OK. The JSON holds them at
  once; after a restart Options shows all six.
- Window places: the main window moved to 260,140 and sized 1400x850 pixels, Level settings to 500,120 1000x760: both
  reopen there, also after a restart (Level settings is stored relative to the main window). Options does not (item
  5).
- Watcher: `editor.undoDepth` changed from 41 to 44 in the JSON while the editor ran; Options showed 44 three seconds
  later.
- Start with an empty folder: defaults, no error, `LegacyImport.txt` says "There was no configuration of an earlier
  version to import.", the window opens maximized.

## Tests

### Counts (125 percent, before the golden commits)

| Project | Total | Passed | Failed | Other |
| --- | --- | --- | --- | --- |
| DarkUI.WPF.Tests | 608 | 607 | 1 | 0 |
| SoundTool.Tests | 125 | 123 | 2 | 0 |
| TombEditor.Core.Tests | 336 | 336 | 0 | 0 |
| TombEditor.Tests | 1870 | 1844 | 26 | 0 |
| TombIDE.Core.Tests | 2712 | 2711 | 1 | 0 |
| TombIDE.ScriptingStudio.Tests (30 min) | 1212 | 1208 | 2 | 2 |
| TombIDE.Tests | 317 | 317 | 0 | 0 |
| TombLib.Data.Tests | 86 | 85 | 0 | 1 |
| TombLib.Rendering.Graphics.Tests | 33 | 30 | 0 | 3 |
| TombLib.Scripting.Tests | 1381 | 1380 | 0 | 1 |
| TombLib.Scripting.Wpf.Tests | 445 | 443 | 0 | 2 |
| TombLib.Tests | 1111 | 1092 | 15 | 4 |
| TombLib.Theming.Wpf.Tests | 200 | 200 | 0 | 0 |
| TombLib.Workbench.Tests | 461 | 461 | 0 | 0 |
| WadTool.Tests | 324 | 319 | 5 | 0 |

Against run 1: 41 new failures, 11 still failing, 80 fixed (all DPI pixel and size tests except the WadTool toolbar
separators, the agent rule fixes, the TombIDE engines test and others). After the golden commits, 27 of the new
failures pass: the 15 TombEngine Windows goldens, the 10 cases of the 5 missing command goldens (direct and through
the host), `TheTextOfACommandDoesNotDependOnTheCultureOfTheMachine` (it read `Delete.map-object.txt`) and
`HotkeyMigrationTests.TheFixturesAreWhatTheSerializerWrites`. Two focus-sensitive tests passed in a rerun (below).
"Other" is inconclusive: goldens not yet written at the time, and platform-only tests.

### Reruns

| Test | Full run | Reruns |
| --- | --- | --- |
| `TreeSearchBoxTests.ControlFInTheTree_...` | failed | passed |
| `ScriptCatalogViewTests.CtrlPageDownInTheCatalog_...` (also failed in run 1) | failed | passed |
| `ExplorerOperationsTests` | passed | passed |
| `DialogCenteringTests.ASavedPositionSetWhenTheViewLoads_IsLeftWhereItIs` | failed | failed twice (item 8) |
| `ProjectCreationTests.TheShippedPackagesInstallAProjectThatOpens (trng,True)`, virus scanner on | failed | failed twice (item 9) |

The first two depend on the keyboard focus, and Tomb Editor was used by hand on the machine during the full run.

### Failures to fix

1. **TombIDE does not start.** Debug and Release, log:
   ```
   FATAL TombIDE.Hosting.UnexpectedErrorReporter | Unhandled exception | System.ArgumentException
   Duplicate command id in catalog: levels.rename. (Parameter 'descriptors')
      at Nickelony.Toolkit.Commands.CommandCatalogSnapshot..ctor(...)
      at Nickelony.Toolkit.Commands.MutableCommandCatalog.Register(...)
      at TombLib.Workbench.Commands.CommandHost.Register(ICommandContributor contributor)
      at TombLib.Workbench.DependencyInjection.WorkbenchServiceCollectionExtensions.CreateHost(...)
      ...AddAgentBridge... TombIDE.Hosting.AgentServiceCollectionExtensions...AddTombIdeAgent...
      at TombIDE.Hosting.ShellKeys.StartAsync(IServiceProvider provider, Window window)
   ```
   `TombIDE/TombIDE.Presentation/Shell/Commands/ShellCommandIds.cs:101` `LevelRename = "levels.rename"` and
   `TombIDE/TombIDE.ScriptingStudio/Agent/AgentCommandIds.cs:125` `RenameLevel = "levels.rename"`; `levels.delete`
   is in both files too. The second came with 94681ac32. A test that builds the shell catalog and the agent commands
   into one host, as the program does, would catch it.
2. **Tomb Editor ignores SC_CLOSE after the command palette was opened.** Debug, agent switch on or off. Start, press
   "Search commands" (the palette opens), then close the palette (a menu opened and closed) or leave it open:
   `WM_SYSCOMMAND SC_CLOSE` posted to the main window does nothing (UI Automation's WindowPattern.Close too), three
   tries of 10 to 15 s each. A posted `WM_CLOSE`, or the title bar Close button, closes it at once and cleanly.
   Without opening the palette, SC_CLOSE closes it in 0.5 s. Alt+F4 and "Close window" on the taskbar send SC_CLOSE,
   so users will likely see the same; not tried with real keys.
3. **The autosave name separator loses its space on import.** The old XML has `<AutoSave_NameSeparator> </AutoSave_NameSeparator>`
   (one space, also the new default); the import writes `"autoSave.nameSeparator": ""` to the JSON, so autosave names
   lose their separator. `LegacyConfigurationReader.cs:81` loads with `XDocument.Load(reader)` without
   `LoadOptions.PreserveWhitespace`, which drops a value made only of white space. The import of a configuration
   that has only default values reported "imported: 2 settings" for this reason (and item 4).
4. **`editor.stepHeight` is written at every start.** `"editor.stepHeight": 256` is in `TombEditorSettings.json` after
   a start with an empty folder and no old file, although 256 is its default; the checklist says the JSON holds only
   values that differ from the defaults.
5. **The Options dialog does not keep its place.** Moved to 300,200 and sized 900x700, then closed by OK, Cancel or
   the window's Close: it reopens at its first place (558,187 803x756), in the same run. `state.windowPlacements` has
   no `Options` key; the old XML had no `Window_FormOptions_*` either, so this is not a regression, but the checklist
   (slice H part 2) lists Options among the dialogs that keep their place.
6. **`CommandEffectsTests.NewLevel`: two events swap places.** Golden, then actual:
   ```
    events:
   -  SelectedTexturesChangedEvent
      UndoStackChangedEvent undo=False redo=False
   +  SelectedTexturesChangedEvent
      LevelChangedEvent
   ```
   The golden was last changed in a3e78d759. eb07cf679 ("Move the room and object selection and the other picks
   into the level session") says the golden order stays as it was, but its `EditorForwardingTests` filter out
   `UndoStackChangedEvent`, so they would not see this. The checklist names `NewLevel` among the goldens whose event
   order must not change. Not regenerated.
7. **`SoundToolStartupGraphTests.TheCommandHostAndTheRealDialogsResolveWithoutACycle`**: "Unable to resolve service for
   type 'TombLib.Theming.Wpf.AppThemeService' while attempting to activate 'SoundTool.Services.SoundToolDialogs'." The
   program starts, so the test host with `realDialogs: true` probably lacks a registration that the program has.
8. **`DialogCenteringTests.ASavedPositionSetWhenTheViewLoads_IsLeftWhereItIs`** (DarkUI.WPF.Tests, passed in run 1,
   fails in all three runs): "Expected a difference no greater than <2> between expected value <40> and actual value
   <50>. The saved left is kept; dialog (50,75 403x265)." It passes at 100 percent, so it depends on the display
   scale, like the tests that the DPI-unaware test process fixed.
9. **`ProjectCreationTests.TheShippedPackagesInstallAProjectThatOpens (trng,True)`**, Microsoft Defender on: now a
   clear message, still a failure: "ProjectSetupException: A file of the project was blocked by another program: The
   file '...\projects\Shipped\Engine\tomb4.exe' could not be written ... System.IO.IOException: Operation did not
   complete successfully because the file contains a virus or potentially unwanted software." Defender flags the
   shipped TRNG `tomb4.exe`; the other rows pass.
10. **`SoundToolUndoTests.EveryCommandThatChangesTheCatalogUndoesAndRedoesThroughTheHost`** (passed in run 1): "These
    commands are neither undone in the table nor listed as not changing the catalog: catalog.new, catalog.open,
    catalog.save, catalog.saveAs, reference.open, sfx.build, sfx.extract" (the new SoundTool file commands).
11. **`WadToolUndoSafetyTests.EveryCommandThatIsNotAQueryIsClassifiedByWhatItDoesToTheHistory`** (passed in run 1)
    and `WadToolUndoTests.EveryActionThatChangesTheWadUndoesAndRedoesThroughTheHost_...` (still failing): unclassified
    `sprite.add, sprite.replace, sprite.remove, animation.setStateChanges, animation.setCommands`.
12. **`TombEditorAgentRulesTests`**, three tests: "geometry.join-halves has no run in the tables of the groups." and
    twice "KeyNotFoundException: The given key 'geometry.join-halves' was not present in the dictionary."
    (`geometry.detach-halves` passes.)
13. **`SurfaceParityTests.EveryMenuItemOfTheWindowIsTheSameAsBefore_InEveryStepOfTheWalk`**: "624 differences from the
    old menu in 57 steps (156 items)", for example "[the editor as it opens] menu: Transform > DetachFloorHalves:
    enabled was True and is False". Every difference shown is one of the four new Detach/Join commands (enabled,
    item enabled, and both after opening): the old menu snapshot has them enabled where the editor now disables them.
14. **`SectorGroupTests`**: `ARaiseCommandWithAStepHeightOfZeroDoesNothing_NoStepAndNoToast` ("Assert.IsFalse
    failed.") and `TheCommandsThatTakeTheStepHeightOfTheEditorDoNothingForAStepHeightOfZero_NoStepNoToastAndNoException`
    ("Assert.IsFalse failed. randomize"); both passed in run 1.
15. **`LegacyCommandContributorTests.DisposingTheContainerDoesNotDisposeTheEditor`**: "The editor has no autosave
    timer field; the test has to follow the editor." and **`SurfaceTriggerTests.AClickOnAnItemWhoseRuleChangedWithoutANoticeDoesNotRunTheCommand`**:
    "The editor has no field _bookmarkedObject." Both tests read private fields that moved.
16. **`TexturingCommandTests.ReplaceMovesTheFacesOfATileToAnother_InTheRoomsGiven_AndOneUndoTakesItBack`**: "Expected:<1>.
    Actual:<2>. A replace that changes nothing makes no step."
17. **`ObjectsCommandTests.TheEditOfAnObjectIsReadBackByGet_AndAKindOrVersionThatLacksAValueIsRefusedWithTheValuesItHas`**:
    "The answer of the edit is the object as objects.get reads it." Expected and actual print the same 920
    characters, so the records differ in a member their text does not show (a list compared by reference, for
    example).
18. **`LevelDataCommandTests.EachEditIsOneUndoStep_AndTheUndoAndTheRedoRestoreTheLevel`** (still failing): "edit
    trigger: the undo restores the level." The undo puts the two triggers of sector (6,3) back in the other order:
    `triggers=[trigger[(6,2)-(6,3)], trigger[(6,3)-(7,3)]]` before, `[trigger[(6,3)-(7,3)], trigger[(6,2)-(6,3)]]`
    after. The checklist expects two triggers on one sector to keep their order.
19. **`FirstLevelWalkthroughTests.TheWalkthroughBuildsChecksAndCompilesTheLevel_...`** (still failing):
    "level.playability (line 180) does not answer as the document shows (line 184): $.entries[0]: no item ... matches
    {"kind": "pickup", "room": 1, "x": 3, "z": 6, "reached": true, ...}; the answer is []".
20. **`TombLibWpfViewTests.ATextureMapWithoutItsTexture_ShowsTheSharedEmptyState_AndAClickOnItReachesTheMap`** (new):
    "A click on the hint is a click on the map, which loads a texture." (`Assert.AreSame` failed.)
21. **WadTool `ToolBarSeparatorTests`** (3, still failing at 125 percent): the separators measure 7.2 against 7; the
    DPI-unaware test process does not cover them. They pass at 100 percent.
22. **A dialog kept on a monitor of a lower scale than its owner's is fitted with its size at the owner's scale.**
    Two monitors: the primary at 100 percent (1920x1080, work area to 1032) and a second one to its left at 125
    percent. Tomb Editor's main window on the 125 percent monitor, Level settings (1000x700 DIPs) moved to the 100
    percent monitor and closed: stored offset 2100,90 from the owner. After the main window moved down by 40 and by
    100 pixels, the dialog reopened at Y 157 both times instead of 190 and 250, although it fits there (bottom 890 and
    950). 157 is 1032 - 875, and 875 pixels is the dialog's height at 125 percent, not its 700 pixels on the monitor
    it opens on. The saved offset then follows (Y 90, 57, -3). The dialog stays on screen, so this is minor. The
    other way round (owner at 100 percent, dialog kept at 125 percent) the fit uses the new size and is right (bottom
    at 1020, the end of the work area).

### At 100 percent

After the run above, with the display at 100 percent (same build, validation on), the tests that section "The tool
failures of the first Windows run and the display scale" names:

| Tests | Result |
| --- | --- |
| DarkUI.WPF.Tests `TemplatePixelTests.TheHost_RendersAt96Dpi` (first) | 1 passed |
| DarkUI.WPF.Tests, the whole project | 608 passed (`DialogCenteringTests` included) |
| TombEditor.Tests `EditorViewsThemeTests` | 1 passed |
| TombIDE.Tests `ShellViewsTests`, `StartPageViewTests`, `ButtonOutlineTests`, `NewProjectViewTests` | 38 passed |
| WadTool.Tests `ToolBarSeparatorTests`, `WadToolWindowBindingTests` | 6 passed |
| SoundTool.Tests `MainWindowStyleTests` | 6 passed |
| TombIDE.ScriptingStudio.Tests `ArgumentHintSlideTests`, `FindInFilesViewLayoutTests`, `TextRenderingPageTests`, `ExplorerEditBoxTests`, `ScriptCatalogViewTests`, `ExplorerOperationsTests` | 88 passed |

So at 125 percent only items 8 and 21 still depend on the display scale.

### Two monitors

A second monitor was then turned on: the primary 1920x1080 at 100 percent, the second 1920x1080 at 125 percent, to
the left of it (virtual desktop from X -1920). Same build, validation on.

| Tests | Result |
| --- | --- |
| DarkUI.WPF.Tests `DialogCenteringTests`, `TemplatePixelTests` | 25 passed |
| TombLib.Workbench.Tests `WorkbenchDialogCenteringTests` | 12 passed |
| TombLib.Tests `RememberedWindowPositionTests` | 3 passed |
| TombEditor.Tests `FloatingWindowPlacementTests`, `NodeViewModelPlacementTests`, the `Dialogs` and `Settings` tests | 54 passed |
| TombIDE.Core.Tests `WindowPlacementRulesTests` | 18 passed |
| TombIDE.Tests `ShellWindowPlacementTests` | 3 passed |
| WadTool.Tests `WadToolSettingsTests`, `ToolBarSeparatorTests` | 61 passed |

The checks of #932 (`NOTES-QW-TE2.md`), on a separate user data folder, with windows moved by the window system as a
drag does (places in physical pixels):

- Start-up: Tomb Editor's main window on the 125 percent monitor (-1800,60, 1500x900) opens there again; closed
  maximized there, it opens maximized there and restores to the same place. WadTool the same (-1700,100, 1400x850,
  and maximized), and its log ends "WadTool has exited cleanly.". A saved main window taller than the work area
  opened fitted to it.
- One instance: Level settings opens centered over its owner on either monitor. Moved to the other monitor and
  closed, it opens there again. With the main window moved, it opens at the same offset from it, moved onto the
  monitor when the offset would put it past an edge (item 22 is the one fault). The Search window also opens
  centered and, kept on the other monitor, opens there again.
- Two instances (`editor.allowMultipleInstances` on, one settings folder): instance A on the 100 percent monitor,
  instance B on the 125 percent one. Level settings moved and closed in A, then opened in B: it opens beside B's
  main window on B's monitor (X -1500 = B's left + the offset; Y fitted to the work area), not where A left it. A
  then opens it beside its own main window again.
- A saved place off every monitor (main window at 4200,1500, Level settings at offset 5000,-3000, written into the
  state file): the main window opens at the bottom-right corner of the primary work area (720,312), the dialog at its
  top (920,0). No warning in the log.

Not checked: unplugging a monitor while the apps run (the off-screen place stands in for it), and the look of the 3D
views and the docked panels after a start on the second monitor.

## Status per section of windows-checks.md

| Section | Tests | Other checks |
| --- | --- | --- |
| Compiler sharing steps 4 and 5 | `RoomVertexGoldenTests` 16, `PortalShadeMatchTests` 3, WindowsGolden pass | `Tr4UvRotate.packing.pages.Windows.txt` was written in run 1; status bar counts and a real compile by hand |
| Compiler sharing step 6 and notifications | `CompiledObjectTablesGoldenTests`, `TransformedRoomsFloorDataTests`, `EditorForwardingTests` 25, `TombEditorKeysStartTests`, `Undo/*` 302 pass; `Surfaces/*` items 13, 15; `Composition/*` items 12, 15, 16, 17 | by hand |
| Detached halves geometry and smart raise | compile goldens unchanged; `SectorGroupTests` item 14, the rest pass | by hand |
| Ratchet tests and the exit of the container | `TombEditorCompositionTests` 8, `RootExitTests` 2, `ServiceProviderExitTests` 4 pass | start, palette, agent switch and exit: done (item 2); .prj2 hand-over and batch build by hand; TombIDE blocked by item 1 |
| Room and object selection | `EditorForwardingTests`, `RoomStructureUndo/*` 42, `LevelViewportTests` 16 pass; `NewLevel` item 6 | by hand |
| Compiling detached diagonal halves | DetachedHalves goldens written; `TombEngineCollisionGoldenTests` 16, `RoomVertexGoldenTests` pass | in a game, by hand |
| Editing the diagonal halves (UX) | goldens written and fixtures regenerated; `TombEditorAgentReferenceTests` 4 pass; items 12, 13, 14, 19; references current | by hand |
| Floor and ceiling portal planes | WindowsGolden unchanged, `FloorCeilingPortalPlaneTests` 4 pass | by hand |
| Textures commands | `CommandGroupSeamTests` 14, `DialogSkippedCommandTests`, the five `Undo/*` classes pass; items 15, 16 | by hand |
| Settings part 1 | (part 1 tests deleted in part 2) | import, Options, watcher: done (items 3 to 5) |
| Arrows on split halves | dxc shader committed; split arrow tests pass | by hand |
| One empty state | `EditorViewsThemeTests`, `LocalizationKeyTests`, `SpacingRatchetTests` pass; item 20 | by hand |
| Fixes of run 1 (TE and TombLib) | `TombEditorAgentEndToEndTests`, `TriggerAddUndoTests`, `TombLibDataReferenceTests`, `WorkbenchArchitectureTests` pass; items 12, 18, 19; goldens written | by hand |
| Tool failures and display scale | at 125 percent all pass except items 8, 9, 21 (`TemplatePixelTests` 8, `ShellViewsTests` 14, `StartPageViewTests` 12, `ButtonOutlineTests` 7, `TokenConsumersTests` 3 and the others pass) | at 100 percent all pass; on two monitors the placement tests pass and the #932 checks pass except item 22 |
| Portals checked against the engines | Portals goldens written; `PortalOracleTests` 68 pass | in a game, by hand |
| Geometry and Sectors commands | goldens unchanged except `NewLevel`; `RoomGroupTests` 73 pass; item 14 | keyboard layout dialog and Ctrl+Z checks by hand |
| WadTool and SoundTool start | `WadToolStartupGraphTests` passes, `SoundToolStartupGraphTests` item 7 | both start in Debug and Release, Options > AI agents opens |
| TombLib.Compilers and the project graph | goldens unchanged | Release output and Pack-Suite: done; ViewRender and StudioViews build; smoke compile by hand; TombIDE item 1 |
| Settings part 2 | `OptionsThemePickerTests` 25, `HotkeyLoaderTests`, `EraserBrushUndoTests` 9 pass; hotkey fixtures regenerated | import, second start, Options, restart, window places, watcher: done; the rest by hand |
| Agent command gaps | `RoomGroupTests`, `LevelBuildCommandTests` 4 pass; items 12, 16, 17 | by hand |
| Agent command gaps of the suite | all named tests pass; WadTool `AgentCommands` golden unchanged; items 10, 11 | by hand; TombIDE parts blocked by item 1 |
| WadTool guards | `WadToolCompositionTests` 5, `WadToolStartupGraphTests`, `OptionsThemePickerTests`, `OptionsLocalizationTests` pass | Debug start, Options > AI agents, exit with the bridge on: done |
| Mode, tool, action, highlighted split | `EditorLightingGatewayTests` 24, `WpfLightingRegressionTests` 12 pass; `NewLevel` item 6 | by hand |
| Rooms commands | `RoomGroupTests`, `LightsCommandTests` 9, `CommandGroupSeamTests` pass; items 12, 14, 15 | by hand |
| Objects commands | items 15, 17, 18, 12 | by hand |

## Checks by hand, for the owner

Not done in this run (they need a person, a game or a level with content):

1. TombIDE, once item 1 is fixed: start it, close it with a project and a script open (named layouts written), the
   Rename Level dialog, launcher name, icon and splash picture through an agent, a TRNG project with FLEP with the
   virus scanner on.
2. Two monitors: unplug one while Tomb Editor runs, and look at the 3D views and docked panels after a start on the
   second monitor.
3. Tomb Editor: a second instance with a `.prj2` file while one runs, and a batch build with a batch list `.xml`.
4. Settings part 2: a view color and a color preset in Options, Page defaults, layouts (switch, save as, delete,
   restore), every View menu and toolbar toggle across a restart, the object brush settings, autosave on a short
   interval, a lower undo depth cutting the undo list, the last tool per mode across a restart, recent files, the
   color picker's custom colors, the Search, Material editor and Event set editor window places, and the watcher with
   the brush sliders.
5. The keyboard layout dialog: the Geometry, Sectors, Rooms and Objects commands in the same order with the same
   titles and keys.
6. Every by-hand list of the sections above: the diagonal halves editing, the smart raise, selection and picks,
   textures and paint tools, the empty states in Dark and Light, the Rooms and Objects menus and keys, the room
   options panel, Search and replace objects, Remap texture, the toasts, Help > Check for Updates.
7. In the games: compiled levels with detached halves, sloped and twisted portals, mirrors on sloped portals, camera
   triggers in flip rooms, and a TombEngine level with Lua properties.
8. WadTool: the state changes, animation command and sprite editors, Tools > Animated textures following the
   destination wad, the Selection menu conversions, the empty wad trees. SoundTool: the file, reference project and
   MAIN.SFX menu commands.
