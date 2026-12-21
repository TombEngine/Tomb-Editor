# Windows report

Results of the checks of `docs/windows-checks.md` on a Windows laptop. Work in progress: this file is updated as the
checks run.

## Machine and commit

- Commit tested: `e566aae4ac4c68d2fd5f6b0fe7e6a29b160072d1` (tip of `claude/optimistic-cray-u36w42`,
  "List the Windows checks of the detached halves geometry and the smart raise"). The results are on the branch
  `claude/windows-checks`.
- Windows 11 Pro 10.0.26300, x64. Keyboard layouts: English (United Kingdom) (default, QWERTY), Polish.
- GPU: NVIDIA GeForce RTX 3050 Laptop GPU, driver 610.91 (Windows driver version 32.0.16.1091, 2026-07-29), Vulkan
  1.4.341. Also an Intel UHD Graphics (integrated) with driver 31.0.101.5333; the tests ran on the NVIDIA GPU (the
  discrete one, as the Vulkan loader lists it first).
- .NET SDK 10.0.405.
- dxc 1.10.0.5607 (b6a4228f9), from the Vulkan SDK 1.4.370.0.

## How the checks were run

- Builds: `dotnet build "Tomb Editor.slnx" -c Release -p:Platform=x64` and `-c Debug`, then the four tools of the
  "Build the tools" step of `.github/workflows/job_build.yml` in Release.
- Tests: every project under `Tests/` with `dotnet test -c Release -p:Platform=x64 --no-build`, a trx logger and the
  filters of `job_build.yml` (`TestCategory!=Performance` for TombLib.Scripting.Wpf.Tests, `TestCategory!=Manual` for
  TombLib.Workbench.Tests, `TestCategory!=Performance&TestCategory!=Dump` for TombIDE.ScriptingStudio.Tests). The
  projects that CI does not run (TombEditor.Core.Tests, TombLib.Rendering.Graphics.Tests) ran without a filter.
- `TOMBEDITOR_VK_VALIDATION=1` was set for every test run. Without it, every Vulkan test ends inconclusive ("Requires
  Vulkan validation layers" / "Run with TOMBEDITOR_VK_VALIDATION=1 on a Vulkan host"), so a plain `dotnet test` on
  Windows does not exercise the GPU at all. The validation layer comes with the Vulkan SDK.

## Builds

| Build | Result |
| --- | --- |
| Release, solution | passed, 0 errors, 980 warnings |
| Debug, solution | passed, 0 errors, 985 warnings |
| Tools (ViewRender, DarkUiAbRender, DependencyAudit, IconPipeline), Release | passed |

The builds also warn NU1902/NU1903: SixLabors.ImageSharp 3.1.8 has known moderate and high severity
vulnerabilities (GHSA-rxmq-m78w-7wmc, GHSA-v76p-62qx-wwq2, GHSA-wmxv-xphr-5c9g, GHSA-jjfr-hcj7-qf5w), referenced by
TombLib.Data and the projects above it.

## Shaders

`dotnet build -t:CompileShaders -p:Platform=x64` in `TombLib/TombLib.Rendering.Graphics` changed exactly two files,
the glslang-built ones:

| File | glslang (bytes) | dxc (bytes) |
| --- | --- | --- |
| `Shaders/RoomGeometry.vs.spv` | 9240 | 9300 |
| `Shaders/RoomGeometry.ps.spv` | 15220 | 14032 |

`spirv-val` (run by the target) accepted both. The render tests pass with the glslang files and with the dxc files
alike (same results before and after): TombLib.Rendering.Graphics.Tests 30 passed, 3 inconclusive (the Wayland, X11
and Metal surface tests, which run only on Linux or macOS); the `Vulkan` category of TombLib.Tests (8), TombEditor.Tests
(17) and WadTool.Tests (16) all passed. Committed in "Rebuild the RoomGeometry shaders with dxc on Windows".

## Tests

Display scale: the laptop's display is at 125 percent. `DarkUI.WPF.Tests.TemplatePixelTests.TheHost_RendersAt96Dpi`
fails with "The test process is DPI-aware at a display scale other than 100 percent", and most pixel and size
failures of DarkUI.WPF.Tests are that scale (0.8 = 1/1.25, 1.6 for 2, 75.2 for 75). The tests do not force 96 DPI, so
on a machine at another scale than 100 percent they fail. The results below are at 125 percent; see "Rerun at 100
percent" for the rerun.

Results so far (Release, `TOMBEDITOR_VK_VALIDATION=1`):

| Project | Total | Passed | Failed | Other |
| --- | --- | --- | --- | --- |
| DarkUI.WPF.Tests | 608 | 575 | 33 | 0 |
| SoundTool.Tests | 118 | 117 | 1 | 0 |
| TombEditor.Core.Tests | 143 | 143 | 0 | 0 |
| TombEditor.Tests | 1832 | 1817 | 15 | 0 |
| TombIDE.Core.Tests | 2705 | 2703 | 2 | 0 |

### Failures that are not caused by the display scale

1. **`textures.apply` refuses calls without `area`** (4 tests of TombEditor.Tests:
   `TombEditorAgentRulesTests.EveryCoreOnTheListRunsWithStrictDialogs_AndShowsNothing`,
   `TombEditorAgentRulesTests.NoListedActionTouchesTheSelectionOfTheUser_ExceptTheFixUpsThatAreNamed`,
   `TombEditorAgentRulesTests.NoListedActionTouchesTheSelectionWhicheverObjectTheUserHasSelected_ExceptTheFixUpsThatAreNamed`
   (33 rows), `TexturingCommandTests.ApplyTexturesTheFloorsThatTheRuleTakes_AndOneUndoTakesTheRunBack`).
   Message: `Expected:<Completed>. Actual:<InvalidArguments>. textures.apply: Invalid arguments: JSON deserialization
   for type 'TombEditor.Commands.Texturing.ApplyTextureArguments' was missing required properties including: 'area'.`
   Cause (best guess): `TombEditor/Commands/Texturing/TexturingArguments.cs:130` declares `SectorRect? Area` without
   a default, so the deserializer treats it as a required constructor parameter although its description says "the
   whole room when left out". `= null` is probably missing; `ClearTextureArguments` at line 153 has the same shape.
2. **Group categories missing from the English file** (6 tests, one per group:
   `SeamQueryTests`, `PathfindingQueryTests`, `TextViewQueryTests`, `BlueprintCommandTests`, `LightingAssistantQueryTests`,
   `PlayabilityQueryTests`, each `TheCore...EnglishText(s)_AndTheGroupClaimsNoLegacyCommand`).
   Message: `Assert.IsTrue failed. The English file has no category Seams.Category.` (and `Pathfinding`, `TextViews`,
   `Blueprints`, `LightingAssistant`, `Playability`). Stack: `GroupCommandRow.Verify` (`Tests/TombEditor.Tests/Composition/GroupCommandRow.cs:40`).
   Cause: the sections `Seams` (line 1659), `Pathfinding` (1663), `TextViews` (1673), `Blueprints` (1679),
   `LightingAssistant` (1730) and `Playability` (1824) of `TombLib/TombLib.WPF/Resources/Localization/EN/TombEditor.json`
   have no `"Category"` key, unlike `Geometry` (line 1491).
3. **Agent end-to-end test cannot build the bridge**:
   `TombEditorAgentEndToEndTests.AnAgentThroughTheRelay_ListsTheCommands_ReadsARoom_RenamesIt_AndTakesTheRenameBackWithAgentUndo`:
   `System.InvalidOperationException: No service for type 'TombLib.WPF.Services.Abstract.ILocalizationService' has
   been registered.` at `TombEditorAgentServiceCollectionExtensions.<AddTombEditorAgent>b__0_2` /
   `CreateBridge`. Cause (best guess): `TombEditor/Composition/TombEditorAgentServiceCollectionExtensions.cs:50`, `:70`
   and `:88` resolve `ILocalizationService`, which the test's service collection (and possibly the app's, if the
   agent is added before localization) does not register.
4. **The walkthrough document expects a check that it did not ask for**:
   `FirstLevelWalkthroughTests.TheWalkthroughBuildsChecksAndCompilesTheLevel_AndEveryCallAnswersAndLeavesTheUndoStepsAsTheDocumentShows`:
   `level.check (line 169) does not answer as the document shows (line 173): $.checks[1]: no item of the answer after
   the ones matched before matches {"id": "playability", "errors": 0, "warnings": 0}; the answer is [{"id":"seams",...`.
   Cause: `docs/first-level-walkthrough.md:169` asks `{"checks": ["seams"]}`, but the hand-written answer at line 173
   also lists `playability` (added by 69e17771b, "Merge the playability check and level.playability (AG-26)"). Either
   the query should ask for both checks or the answer should list seams only.
5. **`LevelDataCommandTests.EachEditIsOneUndoStep_AndTheUndoAndTheRedoRestoreTheLevel`**: `A level data test failed:
   Assert.AreEqual failed. Expected:<Completed>. Actual:<Unavailable>. add trigger: There is nothing to redo.` The
   undo of `triggers.add` (case at `Tests/TombEditor.Tests/Composition/LevelDataCommandTests.cs:368`) completes but
   leaves no redo step. Best guess: the undo of the trigger add is recorded in a way that clears the redo stack (or the
   add pushes two entries, one of them a no-op).
6. **`LevelDataCommandTests.ARemovedModelLeavesItsObjectsWithoutAModel_AndTheListFilterAndFingerprintCoverEveryPage`**:
   `Expected:<1>. Actual:<2>. The fixture places the crate once.` (`LevelDataCommandTests.cs:291`). The fixture adds
   the crate once (`Tests/Shared/Characterization/FixtureLevel.cs:317`); best guess: the count of objects without a
   model also counts a copy of it (for example in a flip room of the hall) or counts one object twice.
7. **SoundTool: a command that is not a host command**:
   `MainWindowStyleTests.EveryMenuItemAndButtonWithACommandRunsItThroughTheCommandHost`: `Assert.IsTrue failed. No
   menu item or button has a command of its own.` Best guess: the agent menu item at `SoundTool/MainWindow.xaml:44`
   (`AgentSwitch.CopySetupCommand`) or the Stop button of the agent status indicator in the status bar
   (`TombLib/TombLib.Workbench.Wpf.Hosting/AgentBridge/AgentStatusIndicator.xaml:43`, `StopCommand`).
8. **DarkUI token consumers are stale**: `TokenConsumersTests.TheConsumersColumn_ListsTheFilesThatReadEachToken` and
   `TokenConsumersTests.TheTokenTableDocument_HoldsTheTablesOfTheTokenFile`. The scan finds
   `TombLib/TombLib.Workbench.Wpf.Hosting/AgentBridge/AgentStatusIndicator.xaml` reading `Color_Text_Warning`, which
   `DarkUI/DarkUI.WPF/Theming/darkui-tokens.json` does not list, so `darkui-token-table.md` says 13 reader files
   where the scan finds 14. Fix: regenerate both with `DARKUI_REGENERATE=1` (not done here: they are not goldens of
   this checklist).
9. **TombIDE.Core.Tests**, to be rerun alone (may be timing or the virus scanner):
   - `AgentRelayStartupTests.TheRelaySwitchRunsTheRelayWithoutLoadingTheUiLibraries`: `CollectionAssert.Contains
     failed.` (`Tests/TombIDE.Core.Tests/Hosting/AgentRelayStartupTests.cs:54`: `Nickelony.Toolkit.Commands.Mcp` is not
     among the modules of `TombIDE.exe --mcp-relay` after 1.5 s).
   - `ProjectCreationTests.TheShippedPackagesInstallAProjectThatOpens (trng,True)`: `ProjectSetupException: A file of
     the project was blocked by another program: The file '...\projects\Shipped\Engine\tomb4.exe' could not be
     written` (`AtomicFileWriter.PublishAsync` / `FileSystem.ReplaceFile`). Likely the virus scanner holding the new
     exe.

### Failures that come from the display scale (to be confirmed at 100 percent)

- DarkUI.WPF.Tests: `TheHost_RendersAt96Dpi`, `EveryPrimitiveAndState_DrawsTheCommittedPixels` (Dark, Light, Black,
  WinRoomEdit: 200 to 206 cells differ), `EveryCell_HasOneValueOnAllThemes_ExceptTheAllowList` (sizes such as
  `5.6x24`), `FamilyFocusVisualStyle_DrawsTheSamePixelsAsTheSystemFocusVisual` (6 rows), the `ControlChrome*` pixel
  tests, `PlaceholderAlignmentTests` (one pixel off), `DialogFooterTests` (75.2 for 75), `WindowCaptionButtonTests`
  (0.8 for 1), `FlatButtonStateTests` (6.4 for 7), `TextRenderingTests.ClassicText_...` (21 colors for 2).
- TombEditor.Tests: `EditorViewsThemeTests.TheViewsOfTheEditorLoadTheirXamlOnEveryTheme` (`Dark tool size`: a tool
  button is not exactly 26 x 22).
