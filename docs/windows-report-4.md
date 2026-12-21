# Windows report, run 4

Fourth run of the checks of `docs/windows-checks.md` on the same Windows laptop, on 2026-12-21, for the merge with the
renderer branch. Run 3 is in `docs/windows-report-3.md`. Items are numbered for reference. This report is pushed in
parts while the run goes on; a section marked "in progress" is not finished.

## Summary

(in progress)

## Machine and commit

- Windows 11 Pro 10.0.26300 x64, the machine of run 3: NVIDIA GeForce RTX 3050 Laptop GPU (driver 32.0.16.1091) and an
  Intel UHD Graphics, .NET SDK 10.0.405, Vulkan SDK 1.4.370.0, Windows SDK 10.0.26100.0.
- Commit tested: `c73c5327f` ("Answer a missing graphics API as the refusal that callers expect; document the Graphics
  API option"), the tip of `claude/optimistic-cray-u36w42`, plus `6c6f5b8e5` (the room shaders of section 1). The merge
  into `claude/windows-checks` was a fast-forward.
- Two monitors, 1920x1080: the primary at 100 percent, the second at 125 percent.
- Tests with `TOMBEDITOR_VK_VALIDATION=1`. Up to three test processes ran side by side.

## 1. Room shaders

1.1. `dotnet build -t:CompileDesktopShaders` in `TombLib/TombLib.Rendering.Graphics`: passed, exit 0. The six
`RoomGeometry.*` files changed and are committed in `6c6f5b8e5`, pushed before the rest.

1.2. **`Skybox.*` is stale too, on all three APIs. Not committed, since only `RoomGeometry.*` was asked for.**
`Skybox.hlsl` is `#define LEVEL_OBJECT` and `#include "Object.hlsl"`. `Object.hlsl` got the bit 0x40000000 of the layer
(alpha cutoff at 0.5 for a layer with that bit), and the committed `Skybox` binaries do not have it: they mask the layer
with 0x7FFFFFFF where the source masks it with 0x3FFFFFFF. All six files (`.vs` and `.ps`, each `.spv`, `.glsl` and
`.dxbc`) come out different. Low impact (from reading the code): this shader draws only the horizon of the level, a
moveable of a wad, and only faces of imported geometry carry the bit. To fix: run the target and commit `Skybox.*`.

1.3. The other `.glsl` files (Gizmo, LevelObject, Object, ServiceSprite, Skinned, Sprite, Text) come out with one more
empty line at the end and no other change: the spirv-cross of this SDK. Put back, not committed.

1.4. For the document: the Windows SDK folder with `fxc` also has a `dxc` without SPIR-V support. When that folder comes
before the Vulkan SDK on the path, the target fails with MSB3073 on the first `dxc -spirv`. The Vulkan SDK must come
first.

## 2. Builds, start and close

| Build | Result |
| --- | --- |
| `Tomb Editor.slnx` Debug x64 | 0 errors, 884 warnings |
| `Tomb Editor.slnx` Release x64 | 0 errors, 879 warnings |

The four apps were started together on fresh user data folders, their windows read after 25 seconds, then closed with
`CloseMainWindow`. No warning or error in the logs besides those of the catalogs.

| App | Debug | Release |
| --- | --- | --- |
| TombIDE | passed: responding, closed (exit 0) | passed, same |
| Tomb Editor | passed: title "... [Vulkan] - Untitled", responding, closed (exit 0) | passed, same |
| WadTool | passed: title "WadTool [Vulkan]", responding, closed (exit 0) | passed, same |
| SoundTool | passed: responding, closed (exit 0) | passed, same |

## 3. Pixel tests per graphics API

`-p:WindowsRendererTests=true`, `TOMBEDITOR_RHI` set per run. Built once, then run with `--no-build`.

| Tests | DX11 | OpenGL | Vulkan (reference) |
| --- | --- | --- | --- |
| TombEditor.Core.Tests, `LevelRendering` | 81 passed | 81 passed | 81 passed |
| TombLib.Rendering.Graphics.Tests, `PreviewRendering` | 43 passed | 43 passed | 43 passed |

`SelectionMaskTests`, `SelectionHalvesRenderingTests` and `SplitArrowRenderingTests` are among them. Checked that each
run used its own API: the runs loaded the `net10.0-windows` build; with `TOMBEDITOR_VK_VALIDATION` unset,
`SelectionMaskTests` passes on DX11 and OpenGL and is skipped on Vulkan; an unknown name in `TOMBEDITOR_RHI` fails.


## 4. The tests that failed in run 3

Release build, primary monitor at 100 percent. 77 of 80 passed: ScriptingStudio `DockPanelMenuIconTests` 4 of 4, the
WadTool.Tests set 17 of 18, the TombEditor.Tests set 56 of 58. The new `ConversionResultReporterTests`,
`AnimationToolWindowDiscardTests` and `SectorTriggerPlacesTests` passed. `ToolBarSeparatorTests` passed at 100 percent;
at 125 percent it was not run (the owner has to change the scale). Still failing:

4.1. TombEditor.Tests `FirstLevelWalkthroughTests.TheWalkthroughBuildsChecksAndCompilesTheLevel_AndEveryCallAnswersAnd`
`LeavesTheUndoStepsAsTheDocumentShows`: "Assert.AreEqual failed. Expected:<21>. Actual:<22>. level.compile (line 379)
made no undo step." A later point than in run 3. Also in the full run. Cause (from reading): a stale expectation in the
test. The document says that the compile makes one step when it fills in missing settings, but the test's list of
commands without an undo step still names the compile.

4.2. TombEditor.Tests `PortalWindowViewModelTests.OkIsOneStepNamedAfterTheWindow_ThatRestoresTheEffectAndTheReflections_`
`AndRedoesThem`: "Assert.IsFalse failed.", line 31, `string.IsNullOrEmpty(viewModel.Title)`. Fails in the small run and
passes in the full run, so it depends on the tests before it. Guess: the texts of the localization are not loaded yet.

4.3. WadTool.Tests `MeshListSearchBoxTests.TheMeshListSearchIsASearchBoxThatSubmitsTheSearchAndKeepsEscapeForTheDialog`:
"Assert.AreEqual failed. Expected:<SearchText>. Actual:<Tree.SearchText>." Also in the full run. Cause (from reading):
the test expects the old binding path of the text.

## 5. Every test project

Release, Vulkan, `TOMBEDITOR_VK_VALIDATION=1`, three processes side by side; ScriptingStudio in three parts by class.

| Project | Passed | Failed | Skipped | Total |
| --- | --- | --- | --- | --- |
| DarkUI.WPF.Tests | 608 | 0 | 0 | 608 |
| SoundTool.Tests | 140 | 0 | 0 | 140 |
| TombEditor.Core.Tests | 425 | 0 | 0 | 425 |
| TombEditor.Tests | 2070 | 2 | 0 | 2072 |
| TombIDE.Core.Tests | 2716 | 0 | 1 | 2717 |
| TombIDE.ScriptingStudio.Tests | 1211 | 3 | 2 | 1216 |
| TombIDE.Tests | 330 | 0 | 0 | 330 |
| TombLib.Data.Tests | 106 | 0 | 0 | 106 |
| TombLib.Rendering.Graphics.Tests | 60 | 0 | 4 | 64 |
| TombLib.Scripting.Tests | 1385 | 0 | 1 | 1386 |
| TombLib.Scripting.Wpf.Tests | 443 | 0 | 2 | 445 |
| TombLib.Tests | 1218 | 0 | 0 | 1218 |
| TombLib.Theming.Wpf.Tests | 200 | 0 | 0 | 200 |
| TombLib.Workbench.Tests | 463 | 0 | 0 | 463 |
| WadTool.Core.Tests | 32 | 0 | 0 | 32 |
| WadTool.Tests | 386 | 2 | 0 | 388 |

Seven failures: 4.1, 4.3, and these. No golden differs and none was written; the working tree was clean after the run.

5.1. TombEditor.Tests `WpfTextureMapViewTests.MissingTextureOverlayKeepsTheReplacementMessageInsideTheMap`:
"Assert.AreEqual failed. Expected:<Collapsed>. Actual:<Visible>.", line 77: after another texture is chosen, the message
about the missing one is still visible. Fails alone too, twice of two. Guess: `ResetVisibleTexture` calls only
`InvalidateVisual`, and the `UpdateLayout` of the test does not get as far as `UpdateEmptyState`. In the app the message
may then go one layout pass later; not seen by hand.

5.2. WadTool.Tests `WadToolAgentSwitchTests.TheWindowThatServesStopsAsSoonAsTheFileSaysOff_WithoutAnyCallOfAnAgent`:
"Assert.IsFalse failed. The watcher of the file stopped the bridge." Passed alone, twice of two (21 of 21). Guess: the
file watcher was late with three test processes running.

5.3. TombIDE.ScriptingStudio.Tests `LayoutTests`, three tests: `TheLayoutsOfTheUserSurviveARestartAndTheBuiltInOnesAre`
`SeededAgain`, `EveryPaneOfTheLayoutsIsOfferedWithATitleAndAnEmptyState`, `ASavedPanelText_DoesNotKeepTheTitlesOf`
`AnotherLanguage`: "Assert.IsTrue failed. The WPF test did not complete." The class passed alone, twice of two (15 of
15). Guess: a timeout under load.
