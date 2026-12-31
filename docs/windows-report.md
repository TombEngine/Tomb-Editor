# Windows report

Results of the checks of `docs/windows-checks.md` on a Windows laptop, run on 2026-12-21.

## Summary

- **WadTool and SoundTool hang at start, in Debug and Release: no window ever opens** (item 16). A dependency cycle
  through factory registrations (`CommandHost` -> contributors -> shell -> dialogs -> `AgentToolController` ->
  `AgentBridgeHost` -> `CommandHost`) recurses until the stack guard of Microsoft.Extensions.DependencyInjection moves
  the resolution to another thread, which then waits for the singleton lock that the main thread holds. The tests do
  not see it because they replace the dialogs service. This blocks every by-hand check of the two tools.
- Tomb Editor and TombIDE start and close cleanly in Debug (with `ValidateScopes`).
- Builds pass (Debug, Release, tools). The two glslang `.spv` files were rebuilt with dxc; the render tests pass with
  both.
- 15 test projects: 40 tests of the Linux baseline still fail; most are new code whose tests were not updated (items
  1 to 15). Many WPF pixel and size tests fail only because the display runs at 125 percent; all pass at 100 percent.
- 31 Windows-only goldens were written and committed; the hand-edited goldens are exactly what Windows writes (no
  change); the new image decoding gives the pixels of GDI+ on every file GDI+ could read.
- The agent references are current.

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

## Goldens

### Written on Windows for the first time (committed, kind b)

`TE_UPDATE_GOLDENS=1` with the filter `TestCategory=WindowsGolden` (TombLib.Tests) and the two platform image tests,
so that no portable golden was touched. Committed in "Write the Windows-only goldens for the first time":

- 14 `Tests/TombLib.Tests/LevelData/Compilers/Goldens/*.classic.windows.txt` and 14
  `Tests/TombLib.Tests/LevelData/Compilers/TombEngine/Goldens/*.tombengine.windows.txt` (the checklist says 27; there
  are 28 since the ImportedGeometry level of TL-20/21), and `Objects.tombengine.compressed.windows.txt`;
- `Tests/TombLib.Tests/LevelData/Compilers/Goldens/Tr4UvRotate.packing.pages.Windows.txt` (CS-5);
- `Tests/TombLib.Tests/Utils/Goldens/ImageCodecs/Platform.Windows.txt` and
  `Tests/TombLib.Data.Tests/Utils/Goldens/ImageCodecs/Embedded.Windows.txt`.

Two more runs without the variable: 31 of 31 pass both times, so the Windows goldens are stable (TL-14-15 step 2).
`Embedded.Windows.txt` is byte-equal to `Embedded.Linux.txt`, and its three "(level settings)" pictures equal the
"(stream)" pictures (TL-20/21).

### Compiled files at 275b9e3de and at the tip

The Windows goldens were also written in a separate worktree at `275b9e3de` (before the image decoding, CS-3 to CS-6
and P3P-2 merges) and compared with the tip:

- All 13 `*.classic.windows.txt` of that commit are byte-equal at the tip: the compiler sharing steps and the
  detached halves changed no byte of a classic compiled file on Windows (CS-3, CS-4, CS-6, P3P-2).
- `Objects.tombengine.compressed.windows.txt` is equal (the DDS path is unchanged, as TL-04-IMG says).
- The 13 `*.tombengine.windows.txt` differ in two lines each, `file without version and machine` and `media`
  (for example Walls: file 261991 -> 233253 bytes, media 2945751 -> 2744011 bytes); `geometry`, `dynamic data` and the
  rest are equal. That is the intended change of TL-04-IMG: with Compress textures off, opaque atlases are now RGB PNG
  files instead of RGBA, so the media section is smaller.

### Image decoding: GDI+ (275b9e3de) against the tip

`Platform.Windows.txt` written at both commits (old: `ImageC.FromStream` -> `System.Drawing.Image.FromStream`, GDI+;
tip: the new decoders) and `Embedded.Windows.txt` (equal at both). Per file of the corpus:

| File | 275b9e3de (GDI+) | Tip |
| --- | --- | --- |
| PNG rgba8, rgb8, gAMA 45455 / 100000, gray8, gray-alpha8, rgb16, palette-trns | pixels | same pixels |
| `bmp-bgra32.bmp` | opaque (alpha ignored) | same: opaque, so the opaque rule of the suite agrees with GDI+ |
| BMP rgb24, top-down, palette8 | pixels | same pixels |
| `pcx-palette8.pcx`, `pcx-rgb24.pcx` | not decoded: `System.ArgumentException` | decoded |
| `psd-rgb8-flat.psd` | not decoded: `AggregateException (NullReferenceException)` | decoded |
| PSD rgb8, rgba8-rle | pixels | same pixels |
| JPEG 420-q90, 444-q95, progressive, gray | pixels | same pixels, also equal to `SkiaSharp.txt` and `Platform.Linux.txt` |
| GIF palette-transparent, animated | pixels | same pixels, also equal to `SkiaSharp.txt` |

So on this corpus the new decoding gives the pixels of GDI+ for every format GDI+ read, and it reads three files GDI+
could not. Not checked: a V5 bitmap with an alpha mask (no such file in the corpus); the "by hand" texture loads.

### Hand-edited goldens (kind c)

Regenerated with `TE_UPDATE_GOLDENS=1` on this machine (English UK layout, which the hotkey test takes as QWERTY:
the fixtures were written, not refused) for `TombEditor.Tests.Characterization.*`, `TombEditor.Tests.KeyBindings.*`
and `TombEditorAgentRulesTests`: 382 goldens were written, among them `Composition/Goldens/AgentCommands.txt`,
`Characterization/Goldens/CommandCatalog.txt`, `Characterization/Goldens/Commands/WidenHalfSelection.txt`, the smart
raise goldens (`RaiseQA1Click`, `RaiseQA4Click`, `LowerQA1Click`, `LowerQA4Click`, `Redo.after-undo`,
`Undo.after-edit`), the hotkey fixtures and `KeyBindings/Goldens/defaults.{qwerty,qwertz,azerty}.txt`. `git diff` is
empty after the run: every hand-edited golden is exactly what Windows writes, so there is nothing to commit and no
difference to record. Their tests pass without the variable too. `RoomVertexGoldenTests`,
`CompiledObjectTablesGoldenTests`, `Prj2GoldenTests`, `Wad2GoldenTests` and `TexturePackingGoldenTests` pass on
Windows as written on Linux, so they were not regenerated.

Not done: the `Delete.map-object` characterization case of #821. It needs a new row in the test code
(`CommandCases`), and this run changes no test code; the cloud session can add the row, then a Windows run writes its
golden.

Portable goldens that fail on Windows (reported, not regenerated): the 13 TombEngine section goldens (item 13 below,
CRLF in the Lua property script) and `PngWriter.txt` (item 14, zlib).

## Agent references

`dotnet run --project Tools/AgentReference -p:Platform=x64 -- --check` exits 0 and reports `Current` for
`docs/agents/tombeditor-commands.md`, `wadtool-commands.md`, `soundtool-commands.md` and
`tombide-projects-commands.md`. The three `TheReferenceDescribesTheCommandsAsTheProgramDoes` tests and
`TombEditorAgentReferenceTests` pass.

## Starting the apps

Each app was started from `Build (x64)\net10.0-windows` (Debug), left for 20 seconds, then closed through its main
window. The user data folder already held the files of the first start (migration of an empty older install).

| App | Result |
| --- | --- |
| Tomb Editor | window after a few seconds ("Tomb Editor 2.1+e566aae4a... - Untitled"), closed with exit code 0. Log: 6 INFO lines and 144 WARN lines, all from `TrCatalog` ("Unrecognized name 'DOOR_TYPE4_MIP'", "Invalid ID value ... in TRCatalog" for door, steam emitter and similar names of the catalog). No error. |
| WadTool | **hangs: no window after 20 s (and after 30 s, with an empty user data folder too, and in Release)**, see item 16. Had to be killed. |
| SoundTool | **hangs the same way**, see item 16. Had to be killed. |
| TombIDE | window "TombIDE" after a few seconds, closed with exit code 0. Log: 6 INFO lines, "TombIDE has exited cleanly". |

No `ValidateScopes` exception in Tomb Editor or TombIDE. The 144 `TrCatalog` warnings name entries of the catalog that the
reader does not know (WadTool logs the same ones); not checked whether they are new on this branch.
## Tests

Display scale: the laptop's display is at 125 percent. `DarkUI.WPF.Tests.TemplatePixelTests.TheHost_RendersAt96Dpi`
fails with "The test process is DPI-aware at a display scale other than 100 percent", and the pixel and size tests
of the WPF projects fail at that scale (0.8 = 1/1.25, 1.6 for 2, 75.2 for 75). The tests do not force 96 DPI, so on a
machine at another scale than 100 percent they fail. Every project ran once at 125 percent; then the WPF projects
(DarkUI.WPF, SoundTool, TombEditor, TombIDE, TombIDE.Core, WadTool, TombLib.Scripting.Wpf, TombLib.Theming.Wpf,
TombLib.Workbench, and the 11 failed tests of TombIDE.ScriptingStudio) ran again with the display at 100 percent (set
back to 125 afterwards). The tables give both; "real" failures fail at 100 percent too.

### Counts

Release, `TOMBEDITOR_VK_VALIDATION=1`, the filters of `job_build.yml`. Trx files are not committed (they are large);
the failures are listed below.

| Project | Total | Passed | Failed at 125 % | Failed at 100 % | Not run |
| --- | --- | --- | --- | --- | --- |
| DarkUI.WPF.Tests | 608 | 575 (606 at 100 %) | 33 | 2 | 0 |
| SoundTool.Tests | 118 | 117 | 1 | 1 | 0 |
| TombEditor.Core.Tests | 143 | 143 | 0 | - | 0 |
| TombEditor.Tests | 1832 | 1817 (1818 at 100 %) | 15 | 14 | 0 |
| TombIDE.Core.Tests | 2705 | 2703 | 2 | 2 | 0 |
| TombIDE.ScriptingStudio.Tests (30.7 min) | 1214 | 1201 | 11 | 6 | 2 (a) |
| TombIDE.Tests | 311 | 306 (310 at 100 %) | 5 | 1 | 0 |
| TombLib.Data.Tests | 78 | 75 | 2 | - | 1 (b) |
| TombLib.Rendering.Graphics.Tests | 33 | 30 | 0 | - | 3 (c) |
| TombLib.Scripting.Tests | 1381 | 1379 | 1 | - | 1 |
| TombLib.Scripting.Wpf.Tests | 445 | 443 | 0 | 0 | 2 |
| TombLib.Tests | 989 | 944 | 14 | - | 31 (d) |
| TombLib.Theming.Wpf.Tests | 200 | 200 | 0 | 0 | 0 |
| TombLib.Workbench.Tests | 444 | 444 | 0 | 0 | 0 |
| WadTool.Tests | 303 | 295 (298 at 100 %) | 8 | 5 | 0 |

(a) `TheRealRecycleBin_TakesTheFile` needs `TOMBIDE_TEST_REAL_RECYCLE_BIN=1`; `AFileSymbolicLink_IsNeverFollowedByADelete_ARenameOrAnOverwrite`:
"This machine cannot make a symbolic link: A required privilege is not held by the client" (no Developer Mode).
(b) `Embedded.Windows.txt` not written yet (see Goldens). (c) The Wayland, X11 and Metal surface tests. (d) The 27
`*.windows.txt` compile goldens, `Platform.Windows.txt`, `Tr4UvRotate.packing.pages.Windows.txt` and
`Objects.tombengine.compressed.windows.txt`, all not written yet (see Goldens).

### Tests of the Linux baseline

`Tools/CloudSession/linux-test-baseline.txt` lists 3754 tests. On Windows (at 125 percent): 3700 passed, 40 failed,
1 not run, 13 without a result.

- Still failing on Windows at 100 percent too (these matter most):
  - TombEditor.Tests: `EveryCoreOnTheListRunsWithStrictDialogs_AndShowsNothing`,
    `NoListedActionTouchesTheSelectionOfTheUser_ExceptTheFixUpsThatAreNamed`,
    `NoListedActionTouchesTheSelectionWhicheverObjectTheUserHasSelected_ExceptTheFixUpsThatAreNamed`,
    `ApplyTexturesTheFloorsThatTheRuleTakes_AndOneUndoTakesTheRunBack` (item 1 below);
    `TheCoreIsAnActionWithItsEnglishTexts_AndTheGroupClaimsNoLegacyCommand`,
    `TheCoreOfTheGroupIsAQueryWithItsEnglishText_AndTheGroupClaimsNoLegacyCommand`,
    `TheCoresOfTheGroupAreQueriesWithTheirEnglishTexts_AndTheGroupClaimsNoLegacyCommand` (item 2);
    `AnAgentThroughTheRelay_ListsTheCommands_ReadsARoom_RenamesIt_AndTakesTheRenameBackWithAgentUndo` (item 3);
    `TheWalkthroughBuildsChecksAndCompilesTheLevel_AndEveryCallAnswersAndLeavesTheUndoStepsAsTheDocumentShows` (item 4);
    `EachEditIsOneUndoStep_AndTheUndoAndTheRedoRestoreTheLevel` (item 5);
    `ARemovedModelLeavesItsObjectsWithoutAModel_AndTheListFilterAndFingerprintCoverEveryPage` (item 6).
  - TombIDE.Core.Tests: `TheRelaySwitchRunsTheRelayWithoutLoadingTheUiLibraries`,
    `TheShippedPackagesInstallAProjectThatOpens (trng,True)` (item 9; both failed again in the second run).
  - DarkUI.WPF.Tests: `TheConsumersColumn_ListsTheFilesThatReadEachToken`,
    `TheTokenTableDocument_HoldsTheTablesOfTheTokenFile` (item 8).
  - WadTool.Tests: `EveryMenuItemAndButtonThatHasACommandIsACommandOfTheHost_AndTheShortcutsAreThereAfterTheKeysAreAttached`,
    `EveryActionThatChangesTheWadUndoesAndRedoesThroughTheHost_AndTheWadIsTheSameAfterEachStep`,
    `EveryTextOfTheCommandFileIsUsed_AndEveryUsedTextIsThere`,
    `AnAgentIsRefusedAtItsNextCallWhenAnotherWindowTurnedTheBridgeOff_WithoutACooldown`,
    `ARunThatWasApprovedWhileOnIsRefusedAfterAnotherWindowWritesOff_AndAQueryIsNotFound` (item 10).
- Failing only at 125 percent (pass at 100 percent): the other 16 DarkUI.WPF.Tests of the baseline, TombIDE.Tests
  `ARowIs52PixelsTallWithABadgeOf24By18AndTheButtonsShowOnTheSelectedRow`, WadTool.Tests
  `AnimationEditorToolBarSeparatorsAreSeparators`, `MeshEditorToolBarSeparatorsAreSeparators`,
  `TimelineTransportSeparatorIsASeparator`.
- Not run: TombLib.Scripting.Wpf.Tests `ShowTheFourLanguages_UntilTheWindowIsClosed` (a manual harness that waits for
  a person). `Typing_ColorsTheTypedLettersInTheFirstFrame` (Performance category, left out by the CI filter) was run
  alone and passed.
- Without a result: 11 lines of the baseline are not test names but the first word of a test's display name (lines 393
  `A`, 584 `An`, 766 `French`, 773 `German`, 895 `No`, 1168 `The`, 1369 `Two`, 2600 `dropped`, 2601 `sharing`, 3425
  `a` and the `an`/`not` lines of TombLib.Theming.Wpf.Tests): `run-tests-linux.sh` cuts names at the first space, so
  these cannot be matched. Every test of those classes ran; the only failures are the ones listed here.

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
9. **TombIDE.Core.Tests**:
   - `AgentRelayStartupTests.TheRelaySwitchRunsTheRelayWithoutLoadingTheUiLibraries`: `CollectionAssert.Contains
     failed.` (`Tests/TombIDE.Core.Tests/Hosting/AgentRelayStartupTests.cs:54`: `Nickelony.Toolkit.Commands.Mcp` is not
     among the modules of `TombIDE.exe --mcp-relay` after 1.5 s).
   - `ProjectCreationTests.TheShippedPackagesInstallAProjectThatOpens (trng,True)`: `ProjectSetupException: A file of
     the project was blocked by another program: The file '...\projects\Shipped\Engine\tomb4.exe' could not be
     written` (`AtomicFileWriter.PublishAsync` / `FileSystem.ReplaceFile`). Likely the virus scanner holding the new
     exe.
   Both failed the same way in the second run (at 100 percent), so neither is a one-off.
10. **WadTool.Tests** (fail at 100 percent too):
    - `WadToolWindowBindingTests.EveryMenuItemAndButtonThatHasACommandIsACommandOfTheHost_AndTheShortcutsAreThereAfterTheKeysAreAttached`:
      `MenuItem is bound to RelayCommand, not to a command of the host.` Best guess: the agent menu item bound to
      `AgentSwitch.CopySetupCommand`, as in SoundTool (item 7).
    - `WadToolCommandTests.EveryTextOfTheCommandFileIsUsed_AndEveryUsedTextIsThere`: `Assert.IsTrue failed.
      AgentStartFailedCaption`: the WadTool command text `AgentStartFailedCaption` is no longer used (or used and
      missing); likely left behind when the agent "unavailable" paths were removed (P1 final review).
    - `WadToolUndoTests.EveryActionThatChangesTheWadUndoesAndRedoesThroughTheHost_AndTheWadIsTheSameAfterEachStep`:
      `The case has arguments of a type that the test does not know.` (`WadToolUndoTests.RunWith`): a command case gained
      an argument type that `RunWith` does not handle.
    - `WadToolAgentSwitchTests.ARunThatWasApprovedWhileOnIsRefusedAfterAnotherWindowWritesOff_AndAQueryIsNotFound`:
      `StringAssert.Contains failed. String 'Refused: The application could not ask for approval, so the command
      'lighting.toNormals' did not run. A later call asks again.' does not contain string 'Agent access is off or the
      settings cannot be read'.` and `AnAgentIsRefusedAtItsNextCallWhenAnotherWindowTurnedTheBridgeOff_WithoutACooldown`:
      `The library logs the refusal at Error level, with the plain text: ... Error: The appro...`. Best guess: since
      the approval prompts wait one box per process (P1 final review), a run after the switch is turned off in another
      window is refused by the approval step ("could not ask for approval") before the switch check gives its plain
      message; the order of the two checks changed.
11. **TombIDE.Tests** `NewProjectViewTests.StepOneHasTheEngineListOf272PixelsBesideTheFieldsAndTheRenderedAboutText`:
    `Assert.AreEqual failed. Expected:<6>. Actual:<7>.` at `Tests/TombIDE.Tests/Views/NewProjectViewTests.cs:73`
    (`engines.Items.Count`). TRNG Community Edition added a seventh engine; the test still expects six.
12. **TombIDE.ScriptingStudio.Tests** (fail at 100 percent too; the suite is not in the Linux baseline):
    - `MenuAccessKeyTests.EveryCommandOfTheCatalog_IsInTheMenuTableOrInTheListOfTheOnesThatAreInNoMenuOnPurpose_AndNeverInBoth`:
      `Expected:<0>. Actual:<40>. TR4: files.write is in neither the table nor Unplaced`, and the same for
      `files.create`, `files.rename`, `files.list`, `script.check`, `api.list`, `api.read`, `api.search`, for each of
      the five languages. The new agent commands are not in the menu table nor in the list of commands in no menu.
    - `StepOrderTests.TheStartupSteps_RunStageByStage_InTheOrderTheRestoreNeeds`: `CollectionAssert.AreEqual failed.
      (Different number of elements.)`; the actual order holds the new steps `AgentCommands, AgentFileCommands,
      AgentCheckCommand, AgentApiCommands` and `AgentBridgeController`, which the expected list does not.
    - `FlushGuardTests.NoNewCodeOfTheStudioReadsTheTextOfTheStoreOnItsOwn`: `Expected:<10>. Actual:<12>. The readers
      of the store text changed: AgentChangeReview.cs, AgentCheckCommand.cs, AgentCommands.cs, AgentDocumentWriter.cs,
      DocumentAccess.cs, ...`: new agent code reads the store text directly.
    - `CoreCommandsTests.TheMenusFollowVsCode_FileEditSelectionViewGoBuildHelp_AndHideWhatTheLanguageCanNeverDo`,
      `CoreCommandsTests.TheDividersOfTheMenus_AreThoseOfTheReview_IncludingTheOnesBeforeTheSubmenus` and
      `StatusBarTests.TheStudioFillsTheThreeZones`: `CollectionAssert.AreEqual failed. (Different number of
      elements.)`. Best guess: the agent menu entries and the agent status indicator added items that the pinned
      lists do not have.
    - At 125 percent only (pass at 100 percent): `ArgumentHintSlideTests.TheBoxFollowsTheWayTheTextIsDrawn_...`
      (1124.8 for 1125), `FindInFilesViewLayoutTests.TheBoxesOfTheThreeRowsEndAtTheSameX_...` (323.2 for 322.4),
      `TextRenderingPageTests.TheCodeEditorText_IsDrawnAliasedOrSmooth_AsTheChoiceSays`,
      `ScriptCatalogViewTests.CtrlPageDownInTheCatalog_SwitchesTheCategory_AndLeavesTheTab` ("The catalog takes the
      key."), `ExplorerOperationsTests.ANewFileOfTheExplorer_StartsWithTheHeaderComment_AndAFileOfNoLanguageStaysEmpty`
      ("The undo of a create removes a file that holds only its header."). The last two do not look DPI related; they
      may be timing, but they passed in the rerun.
13. **TombLib.Tests, the portable TombEngine goldens** (`TombEngineCompiledOutputGoldenTests.TheCompiledSectionsAreWhatTheGoldenSays`,
    13 rows: Slopes, Ceilings, WallPortals, MonkeySwings, FloorPortals, ImportedGeometry, Steps, Shading, FlipRooms,
    DiagonalSplits, GhostBlocks, Water, Walls, Objects). Each differs in one line only, for example
    `line 89: expected [lua property script: 6 n=17 fnv=39e021e68d25a2d7]` / `actual [lua property script: 6 n=17
    fnv=e11e6e5195de09bf]`. Cause: `LuaPropertyScriptBuilder.BuildFullPropertyScript`
    (`TombLib/TombLib.Data/LuaProperties/LuaPropertyScriptBuilder.cs:144` on) joins the script with
    `StringBuilder.AppendLine`, which is CRLF on Windows, and `Tests/Shared/Characterization/CompiledOutput.cs:152`
    splits it on `'\n'` only, so every line keeps a `\r` and the checksum differs. Same line count, so it is the line
    ending only. Either the builder writes `\n` (a change of the compiled file on Windows) or the dump normalizes
    `\r\n`; the goldens were not regenerated.
14. **TombLib.Data.Tests**:
    - `PngWriterGoldenTests.TheFilesOfFixedPicturesAreWhatTheGoldenSaysAndDecodeToThePictures`: the compressed bytes
      differ (`pattern 37x23: bytes=225` on Linux, `bytes=313` on Windows; `IDAT length=168` against `256`; `gradient
      64x64: bytes=298` against `333`). The checklist expected this ("PngWriter bytes (runtime zlib)"): the zlib of the
      Windows runtime compresses differently. The pictures still decode (the test fails on the byte golden). The golden
      needs a Windows variant or the test should compare the decoded pixels only; not regenerated.
    - `TombLibDataReferenceTests.TombLibData_ReferencesNoWindowsOnlyAssembly_ButTheKnownOnes`: `Expected:<0>.
      Actual:<6>. TombLib.Data references assemblies built for Windows only: System.Console, System.Drawing.Common,
      System.Drawing.Primitives, System.IO.Compression, System.IO.FileSystem.DriveInfo, System.Security.Cryptography.`
      Best guess: the test reads the referenced assemblies from the shared output folder (`BuildRelease (x64)`), where
      the Windows build of the solution puts the Windows-targeted copies of those framework assemblies, so it measures
      the folder and not TombLib.Data. On Linux it passes because only net10.0 builds are there.
15. **TombLib.Scripting.Tests** `WorkbenchArchitectureTests.Workbench_OnlyReferencesNeutralToolkitPackages`:
    `TombLib.Workbench may reference only the neutral Toolkit packages: Nickelony.Toolkit.UserPipes`.
    `TombLib/TombLib.Workbench/TombLib.Workbench.csproj:25` references it unconditionally; either the allow list of the
    test misses it or the reference belongs in a Windows project.

16. **WadTool and SoundTool never open their window** (Debug and Release, with the normal and with an empty user data
    folder). The process stays alive with 1 s of CPU, no visible window, and its log stops after the catalog load.
    How it was found (no product code changed): a startup hook (`DOTNET_STARTUP_HOOKS`) that logs assembly loads,
    first-chance exceptions, lock contention and the `Microsoft-Extensions-DependencyInjection` event source, and
    prints `Environment.StackTrace` on the main thread inside the loop. In WadTool the main thread resolves the same
    four services 125 times in a row (`AgentToolSwitch`, `AgentRunGuard`, `IUiDispatcher`, `ILogger<CommandHost>`), then
    a pool thread starts waiting on a lock that the main thread owns (`ContentionStart`, owner = the main thread) and
    nothing else happens. The main thread stack repeats:
    - `WorkbenchServiceCollectionExtensions.CreateHost` (the `CommandHost` factory) resolves every `ICommandContributor`
      (`TombLib/TombLib.Workbench/DependencyInjection/WorkbenchServiceCollectionExtensions.cs:213`);
    - `WadToolCommandContributor` (`WadTool/Composition/WadToolServiceCollectionExtensions.cs:143`) needs
      `WadToolShell`, which needs `IWadToolDialogs` = `WadToolDialogs`, whose constructor takes `AgentToolController`
      (`WadTool/Services/WadToolDialogs.cs:40`, since 05e1bc31f);
    - the `AgentToolController` factory resolves `AgentBridgeHost` (`WadToolServiceCollectionExtensions.cs:220`);
    - the `AgentBridgeHost` factory resolves `AgentToolSwitch`, `AgentRunGuard`, then `CommandHost` (line 197 and 199),
      which is still being built, so `CreateHost` runs again.
    A constructor cycle would throw "A circular dependency was detected", but through factories the container cannot
    see it: it recurses until its `StackGuard` finds the stack too deep and continues the resolution on a new thread
    while the main thread waits for it; the new thread then blocks on the lock of the singleton that the main thread is
    building. SoundTool does the same (`SoundToolDialogs` takes `AgentToolController`, `SoundTool/Services/SoundToolDialogs.cs:27`;
    127 rounds of `IUiDispatcher` and `ILogger<CommandHost>`).
    The tests miss it because they register their own `IWadToolDialogs`/`ISoundToolDialogs` before the
    `TryAddSingleton` of the real one, so the real dialogs (and the edge to the controller) are never built. A test
    that builds the container of `AddWadTool`/`AddSoundTool` with the real dialogs and resolves `MainWindow` (or just
    `CommandHost`) with a time limit would catch it. Possible fixes: give the dialogs a `Func<AgentToolController>` or
    `Lazy<>`, or let `AgentBridgeHost` get the `CommandHost` later. Tomb Editor is not affected.

### Failures that come from the display scale (pass at 100 percent)

- DarkUI.WPF.Tests: `TheHost_RendersAt96Dpi`, `EveryPrimitiveAndState_DrawsTheCommittedPixels` (Dark, Light, Black,
  WinRoomEdit: 200 to 206 cells differ), `EveryCell_HasOneValueOnAllThemes_ExceptTheAllowList` (sizes such as
  `5.6x24`), `FamilyFocusVisualStyle_DrawsTheSamePixelsAsTheSystemFocusVisual` (6 rows), the `ControlChrome*` pixel
  tests, `PlaceholderAlignmentTests` (one pixel off), `DialogFooterTests` (75.2 for 75), `WindowCaptionButtonTests`
  (0.8 for 1), `FlatButtonStateTests` (6.4 for 7), `TextRenderingTests.ClassicText_...` (21 colors for 2).
- TombEditor.Tests: `EditorViewsThemeTests.TheViewsOfTheEditorLoadTheirXamlOnEveryTheme` (`Dark tool size`: a tool
  button is not exactly 26 x 22).
- TombIDE.Tests: `ShellViewsTests.TheSidebarIs48PixelsWideWithModeTilesOf48By50`,
  `ShellViewsTests.TheTitleBarKeepsItsPartsAndTheCommandCenterStaysOnTheAxisOfTheBar` (23.2 for 24),
  `StartPageViewTests.ARowIs52PixelsTallWithABadgeOf24By18AndTheButtonsShowOnTheSelectedRow` (23.2 for 24),
  `ButtonOutlineTests.AtRestItHasTheControlBorderAndNoFillSoItTakesTheColorOfItsSurface` (#FF4B5358 for #FF4F5355).
- WadTool.Tests: `ToolBarSeparatorTests` (3 tests, 7.2 for 7).
- TombIDE.ScriptingStudio.Tests: the five listed under item 12.

Suggestion: make the WPF test hosts render at 96 DPI whatever the display scale (or skip the pixel tests with a clear
message), so that a developer at 125 or 150 percent gets a clean run; `TheHost_RendersAt96Dpi` already detects it.

## Status per section of windows-checks.md

"Passed", "failed" and "not run" refer to what could run on this machine; the checks that need a person are in the
last section.

| Section | Status | Details |
| --- | --- | --- |
| How to run the checks: build | passed | Debug and Release, 0 errors. |
| How to run the checks: shaders | passed | Two `.spv` changed and were committed; render tests pass. |
| How to run the checks: tests | failed | See Tests: items 1 to 15. |
| How to run the checks: goldens | passed | Written and committed (kind b); no hand-edited golden differs (kind c). |
| How to run the checks: agent references | passed | All four current. |
| How to run the checks: start each app | **failed** | WadTool and SoundTool hang (item 16); Tomb Editor and TombIDE pass. |
| From wave 3 | failed | BuildingCommandTests (6), LevelBuildCommandTests (3), LookCommandTests (14), LocalizationKeyTests (9) pass. TombEditorAgentRulesTests: the golden passes (Windows writes it unchanged), 3 tests fail on `textures.apply` (item 1). |
| Quick wins (P1.5) | failed | #821 Delete.map-object case not added (needs a test code change; see Goldens). CommandEffectsTests (342), CommandEffectsThroughTheHostTests (209), UndoRoundTripTests (40) pass, goldens unchanged. #484: BlueprintCommandTests 6 pass, 1 fails on a missing category (item 2). #932: DialogCenteringTests (17) and the window placement tests (18) pass; two monitors by hand. NodeViewModelPlacementTests (2), FlybyCameraUndoTests (1), ProjectSectionTests (16), MeshEditorWindowViewModelTests (4), SoundTool command and undo tables (11, 13) pass. |
| TRNG Community Edition | failed | AgentCommands golden unchanged on Windows. TrxVersionTests (38) and NewProjectTests (30) pass. TombIDE.Tests `NewProjectViewTests` still expects 6 engines (item 11). `ProjectCreationTests (trng,True)` fails writing `tomb4.exe` (item 9). The NG header and the launch of CE are by hand. |
| Wave 4b | failed | TombEditorAgentRulesTests: see wave 3. LevelGuide tests (6) and AgentUndoTests (3) pass. The three reference tests pass and `--check` is current. End-to-end tests: 4 pass, the Tomb Editor one fails (item 3). The walkthrough test fails on the seams answer (item 4), so FirstLevel.ten was not produced by it. |
| Wave 4a | failed | LegacyUndoBridgeBatchTests (7) and every batch test (21), AgentSessionQueryTests (4), UndoStepChangesTests (2), the UndoBridgeHost tests (11), LevelBuildCommandTests pass. PathfindingQueryTests: 8 pass, 1 fails on a missing category (item 2). FirstLevelWalkthroughTests: item 4. |
| P2 goldens | failed | Prj2GoldenTests (23) and Wad2GoldenTests (2) pass. Windows goldens written. PngWriter bytes differ (zlib, item 14). Room colors of the spot-light room: RoomVertexGoldenTests (14) pass, so `Math.Cos/Sin` give the Linux bits. |
| P1 final review fixes | failed | AgentCommands golden: Windows writes it unchanged. The agent settings in WadTool and SoundTool cannot be opened (item 16); TombIDE's page is by hand. The approval and path tests pass (AgentApprovalPromptTests 12). The WadTool agent switch message changed (item 10). |
| P2 cleanup and image decoding, P3 selection slice | partly passed | Image decoding compared at 275b9e3de and the tip (see Goldens). EditorForwardingTests (14), LevelViewportTests (16), Surfaces pass. Debug start-up: Tomb Editor and TombIDE pass; WadTool and SoundTool hang (item 16, not a scope error). The rest is by hand. |
| TL-03 relocations and P3 selection mask phase 1 | passed (tests) | TombEditorAgentRulesTests golden unchanged; SectorGroupTests (65) pass. Shaders rebuilt. The rest is by hand. |
| TL-20/21 and P3 selection mask phase 2 | passed (tests) | G8 imported geometry goldens and `Embedded.Windows.txt` written; the "level settings" pictures equal the stream pictures. RoomGeometry `.spv` rebuilt with dxc. The rest is by hand. |
| TombLib.Data split and selection arrows | failed | TombLib.Data.Tests: PngWriter (item 14) and the reference test (item 14). The Release output check and Pack-Suite check were not run. The Linux workflow has not run on GitHub (not checkable here). |
| Compiler sharing step 3 and P3 half selection | passed (tests) | WindowsGolden tests pass (after writing), TombEngineCollisionGoldenTests (14) and TransformedRoomsFloorDataTests (2) pass. P3-S5 goldens regenerated on QWERTY: no change. Characterization, KeyBindings, HotkeyMigrationTests (4), TombEditorAgentReferenceTests (2), SectorGroupTests pass. |
| Compiler sharing steps 4 and 5 | passed (tests) | RoomVertexGoldenTests (14) and PortalShadeMatchTests (3) pass without regeneration. `Tr4UvRotate.packing.pages.Windows.txt` written. |
| Compiler sharing step 6 and the notifications service | passed (tests) | WindowsGolden tests, CompiledObjectTablesGoldenTests (2), TransformedRoomsFloorDataTests, EditorForwardingTests, TombEditorKeysStartTests (4), Undo and Characterization pass. Composition: items 1 to 3. |
| Detached halves geometry and the smart raise | passed (tests) | The Windows compile goldens of the classic engines are byte-equal at 275b9e3de and at the tip. CommandEffectsTests, CommandEffectsThroughTheHostTests, UndoRoundTripTests and SectorGroupTests pass with the hand-made smart raise goldens, which Windows writes unchanged. |

## Checks by hand, in order

Item 16 has to be fixed before any check of WadTool or SoundTool. In order:

1. After the fix of item 16: start WadTool and SoundTool in Debug; open the agent settings of each (Options) and
   check the switch, the mode and the menus look right without the removed "unavailable" bar.
2. Tomb Editor, the agent bridge: turn the agent on, connect an agent as `docs/agents/connect-an-agent.md` says (read
   it against the real menus), check the bridge starts and stops with the window, run `run_batch` (one question, one
   "Agent: <title>" undo step) and `edit.session-summary` (a batch is one step). Two tools asking at once: the second
   box waits for the first. Then the same `run_batch` in WadTool and SoundTool.
3. Agent file paths: `textures.load`, `importedGeometry.load`, `wads.add`, `soundCatalogs.add` refuse `C:tex.png` and
   `\tex.png`, accept a path relative to the level folder; WadTool agent save/open refuse a non-`.wad2` file.
4. Textures in every format in Tomb Editor (PNG with and without gAMA, TGA 24/32/RLE, BMP, JPEG, GIF, PSD flat, alpha
   and layered, DDS, WMF), a mesh texture in WadTool, pictures on the TombIDE Game page.
5. Level settings defaults: a compiled level's font, sky and TR5 extra pages look as before.
6. Compile by hand: a TR4, a TRNG (the NG header says 1.3.0.7 for CE; launching CE patches nothing and closes no
   window) and a TombEngine level with cameras, sinks, flyby sequences and sound sources in flip rooms; play the
   camera triggers. TombEngine with Compress textures off: the engine loads the RGB atlases.
7. Taskbar progress during a compile (shows, clears; flashes while in the background). Message boxes Yes/No/Cancel and
   Abort/Retry/Ignore return the right button with the same default. Folder pickers: Tomb Editor level settings and
   SoundTool.
8. Selection: rectangles as before; Ctrl/Ctrl+Shift gestures in 2D and 3D; the mask renders in both views; Portal
   Digger and Face Edit Group; shape tools; mode switch with "Discard selection on mode switch" on and off; New/Open
   with a selection; undo/redo of room structure edits.
9. Half selection (P3-S5): click each half of the four splits (floor and ceiling) and a diagonal wall; a small drag
   selects the whole sector; Ctrl+Shift adds/removes halves; Q/A/W/S on a half; drag tool on flat and sloped halves;
   edge/corner arrows act on whole sectors; texture fill and group texturing of a half; Edit > Widen half selection;
   with the option off, whole sectors. Owner: choose 5.3a or 5.3 for the split arrows (contact sheet).
10. Smart raise: the option in Options > 3D window, on by default; a 3x3 sunken area with diagonal steps at the
    corners and a diagonal wall at an edge, raised with Q/A, W/S and the Drag tool: halves follow, nothing tears, one
    Ctrl+Z per key press; with the option off the old behaviour. Detached halves: levels with diagonal steps and walls,
    with the slide-direction and illegal-slope overlays on, look the same; a few slopes (2+2 compound tilts are not
    slides).
11. Imported geometry (TL-20/21): add, move, render, pick, relight, compile; the geometry browser preview.
12. Auto-reload of textures, wads, imported geometry and the configuration file in Tomb Editor; TombIDE: create a
    TombEngine project and run a batch build; the old-install offer and first-start migration.
13. Notifications: toasts (paste with an empty clipboard, Copy Script ID, the fly mode hint, the Room Properties
    "applied" toast), switching to the 2D map clears the toast, a broken key bindings file warns at start, Help >
    Check for Updates.
14. Two monitors: window placement (#932). WadTool FLAC playback. The manual checks of the quick wins ([open-work.md](open-work.md), "Windows checks still open").
15. TombIDE Scripting Studio: if the bridge fails to start, it retries when the window gets the focus again.
16. Release: the output check (1845 files plus TombLib.Data) and the Pack-Suite required-files check; let the new
    Linux workflow `tomblib-data-tests.yml` run on GitHub once.