# Windows report, run 4

Fourth run of the checks of `docs/windows-checks.md` on the same Windows laptop, on 2026-12-21, for the merge with the
renderer branch. Run 3 is in `docs/windows-report-3.md`. Items are numbered for reference. This report was pushed in
parts while the run went on; this version is the finished one.

## Summary

Blockers: one, in Tomb Editor. It is older than the merge.

- **Every keyboard shortcut without Alt that was tried runs twice while the 3D view has the focus** (item 6.1): one Q
  raises the floor by two clicks, one Ctrl+Z takes back two steps. The same on Vulkan, OpenGL and DirectX 11, and in a
  build of `34581434d`, the commit before the merge.

Worth a look first:

- `Skybox.*` was stale like `RoomGeometry.*`, on all three APIs; rebuilt after the run in `fcef45bfb` (item 1.2).
- The "+" of the Imported Geometry panel places an object with no model until the geometry was chosen by hand, though
  the panel shows one (item 6.2).
- Seven failures in the full run and one more in the small run (4.1 to 4.3, 5.1 to 5.3). Four fail when run alone too:
  4.1 and 4.3 look like tests that were not updated, 4.2 passes in the full run, 5.1 did not show by hand. The other
  four passed alone (5.2, 5.3).
- Smaller things seen by hand: items 6.3 to 6.6.

Passed: the room shaders rebuild and are committed (1); Debug and Release build, the four apps start and close (2); the
pixel tests on DirectX 11, OpenGL and Vulkan (3); 77 of the 80 tests of run 3's failures (4); no golden differs (5); the
by-hand checks 4 to 9 of the merge, but for the trimming in item 6, and run 3 items 6.12 and 6.14 (6).

Not run, for the owner: section 7.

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

1.2. **`Skybox.*` was stale too, on all three APIs. Left out during the run, since only `RoomGeometry.*` was asked for;
rebuilt and committed afterwards in `fcef45bfb`, when the owner asked for it.**
`Skybox.hlsl` is `#define LEVEL_OBJECT` and `#include "Object.hlsl"`. `Object.hlsl` got the bit 0x40000000 of the layer
(alpha cutoff at 0.5 for a layer with that bit), and the committed `Skybox` binaries do not have it: they mask the layer
with 0x7FFFFFFF where the source masks it with 0x3FFFFFFF. All six files (`.vs` and `.ps`, each `.spv`, `.glsl` and
`.dxbc`) came out different. Low impact (from reading the code): this shader draws only the horizon of the level, a
moveable of a wad, and only faces of imported geometry carry the bit. The pixel tests of section 3 pass on all three APIs
with the new files too (81 and 43 each).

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
`InvalidateVisual`, and the `UpdateLayout` of the test does not get as far as `UpdateEmptyState`. By hand in the app
it did not show: the message goes when another texture is added or chosen in the list.

5.2. WadTool.Tests `WadToolAgentSwitchTests.TheWindowThatServesStopsAsSoonAsTheFileSaysOff_WithoutAnyCallOfAnAgent`:
"Assert.IsFalse failed. The watcher of the file stopped the bridge." Passed alone, twice of two (21 of 21). Guess: the
file watcher was late with three test processes running.

5.3. TombIDE.ScriptingStudio.Tests `LayoutTests`, three tests: `TheLayoutsOfTheUserSurviveARestartAndTheBuiltInOnesAre`
`SeededAgain`, `EveryPaneOfTheLayoutsIsOfferedWithATitleAndAnEmptyState`, `ASavedPanelText_DoesNotKeepTheTitlesOf`
`AnotherLanguage`: "Assert.IsTrue failed. The WPF test did not complete." The class passed alone, twice of two (15 of
15). Guess: a timeout under load.

## 6. By-hand checks

Debug build, own user data folders, primary monitor at 100 percent, driven with real mouse and key input. The numbers
in the first column are those of "Merge with the renderer branch". Items 4 and 8 were done once per graphics API, the
others on Vulkan.

| Check | Result |
| --- | --- |
| 4, Tomb Editor per API | passed on Vulkan, OpenGL and DirectX 11, chosen in the options and restarted: the title names the API; rectangle, Ctrl+Shift shape, diagonal half, arrows, split highlights and half markers show. See 6.6 |
| 5, seam cracks | passed: the two wall faces beside a step are tinted; painting one invisible takes the tint away, undo brings it back |
| 5, double-sided face | passed: the front walls show their back in the texture view and not in the geometry view |
| 5, object brush wheel | passed: per notch, Alt turns by 5 degrees, Shift changes the radius by 1/16, Ctrl+Shift the density by 0.1; the camera does not zoom |
| 6, missing files | passed for texture, wad and imported geometry: one message, the whole path in the tooltip, a click opens the file dialog and the new file loads. Trimming in a narrower panel not checked: the panels did not get narrower than 286 pixels with my drags. See 6.3 and 6.4 |
| 7, imported geometry | passed: lighting model, faster alpha testing and hide in editor change with OK; one undo takes all three back, redo brings them again |
| 7, flyby depth of field | passed: mode, distance, range and strength, the same way |
| 8, WadTool per API | passed on Vulkan, OpenGL and DirectX 11, with the same numbers: title, field of view, picking and gizmos in the animation, skeleton, mesh and static editors, undo of a sphere drag (redo on Vulkan only). See 6.5 |
| 9, old configuration | passed: `Rendering3D_Backend` = `OpenGL` imports as OpenGL, and the title shows it |
| Run 3 item 6.12 | passed: no `JsonException` in the log when a wad opens |
| Run 3 item 6.14 | passed: Anim commands closed with the title bar or Cancel, and State changes with Cancel, leave no `*`; a command added and not confirmed is gone; with OK it gives `*`, and Undo takes it back |

6.1. **Shortcuts run twice in Tomb Editor while the 3D view has the focus (blocker).** Click into the 3D view and press
a shortcut once. The log then has the command twice, in the same millisecond: `RaiseQA1Click` (Q), `Undo` (Ctrl+Z),
`Redo` (Ctrl+Y), `SwitchGeometryMode` (F2), `SwitchFaceEditMode` (F3), `CancelAnyAction` (Escape). It is not only the
log: after one Q the floor was two clicks higher, and one "Undo" of the Edit menu took back only one of them. With the
focus in another panel (Objects in Room) F2 runs once. The keys were sent by a script in two ways (`SendKeys` and
`keybd_event`), with the same result; a real keyboard was not tried.

- Not from the merge: `34581434d`, built and tried the same way, does the same. The logs kept from the earlier runs have
  no command run twice, but those runs hardly used shortcuts with the view focused.
- Cause, in part a guess: `TombEditorKeyGate.Check` answers `DispatchAndPassOn` for most keys without Alt, so the router
  runs the command and leaves the event unhandled. The key seems to arrive twice, once from the message preprocessing of
  WPF and once from `RenderingPanel.WndProc` (`DispatchKey`, `RaiseKey`), and nothing stops the second. Going by its
  message, `c07ec4015` (2026-12-13) made a key that ran its command go on to the control.
- `TombEditorPostedKeyTests` pass because they post the key to a window that is not active, where WPF drops the first
  way. WadTool uses no gate and marks the key as handled, so it should not have the fault (from reading, not tried).

6.2. **Tomb Editor: "+" of the Imported Geometry panel places "Imported Geometry: None"** when the geometry was just
loaded: the panel shows it as selected, but `RebuildList` selects it without telling the editor, and the command takes
the model from `ChosenItems`. Seen twice. After a click on the geometry in the Content Browser it works. Not from the
merge (from the history of the file).

6.3. Tomb Editor, missing files: the Content Browser says "Click here to load a WAD file." when the wad of the level is
missing, while the Items panel names the file. After opening the level the texture panel shows only the first line of its
message; chosen from the list again, it shows all lines with the path.

6.4. Tomb Editor: "Reload" on a texture whose file has just gone, then Cancel in the file dialog: the texture panel stays
empty, with no message, until the texture is chosen again. Seen once.

6.5. WadTool, static editor: the label "Rotation:" prints only the X angle (`PanelRenderingStaticEditor.cs`, line 273),
so a turn around Y or Z shows 0. Old, since 2017. In the mesh editor's sphere mode the arrow heads are outside the view
at the default zoom; one wheel notch out shows them.

6.6. Tomb Editor per API, pictures of the same level compared with Vulkan: DirectX 11 differs by at most 2 of 255 for the
rectangle and the shape; OpenGL differs by more than 32 in about 1,040 of 198,000 pixels, on edges. With split highlights
it is 1,954 pixels on DirectX 11 and 4,058 on OpenGL: the thin blue split lines are strongest on OpenGL and weakest on
Vulkan. Cosmetic.

## 7. For the owner

7.1. WadTool.Tests `ToolBarSeparatorTests` with the primary monitor at 125 percent.

7.2. Item 6: a message trimmed in a panel narrower than 286 pixels, for example a floating one.

7.3. Item 6.1 on a real keyboard, a held key included, and the same in WadTool.

7.4. The feel of the views on each API: flying, orbiting and gizmo drags over a real level.

7.5. Still open from run 3: the portal, Texture sounds and Bump maps windows (its items 6.27 to 6.29), and a level build
and play (6.30).
