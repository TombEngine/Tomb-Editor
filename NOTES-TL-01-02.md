# NOTES: TL-01 and TL-02, dead code and drop-in replacements in TombLib

Items TL-01 (section 3.1) and TL-02 (section 3.2) of `docs/tomblib-architecture.md`. No agent command was added or
changed; this lane only deletes and replaces code.

## What was built

One commit per step:

1. **Unused math and collision helpers deleted.** `Utils/Vector3SimdMath.cs` (no caller). In `Utils/Collision.cs` only
   `RayIntersectsPlane`, `RayIntersectsTriangle`, `RayIntersectsBox` and `RayIntersectsSphere` (every overload) have
   callers; the other 30 methods (`ClosestPoint*`, `Distance*`, `PlaneIntersects*`, `Box*`, `Sphere*`,
   `RayIntersectsPoint`, `RayIntersectsRay`) and the `PlaneIntersectionType` and `ContainmentType` enums that only they
   returned are gone. The plan listed 22 of them; the triangle variants (`BoxContainsTriangle`, `BoxIntersectsTriangle`,
   `SphereIntersectsTriangle`, `PlaneIntersectsTriangle`, ...) were unused as well. `MathC` loses `RoundToHalf`,
   `IsOne`, `NextPowerOf2`, `PrevPowerOf2`, the four unused `Matrix4x4Create*LH` builders,
   `QuaternionToEulerAlternative` and `GetVectorAngles`. Waves 1 to 4 have landed (AG-12, AG-27 included) and use none
   of them.
2. **Unused members deleted**: `TextExtensions` `Capitalize`, `ConvertToANSI`, `TrimIndentation`, `UppercaseFirstChar`;
   `XmlUtils.IsXmlDocument`; `ImageC` `GaussianBlur`, `NormalizeContrast`, `HashImageData`, `WriteToStreamRaw`; the
   octree quantizer's `GetColorCount`; `ChunkReader` `ReadChunkDouble`, `ReadChunkSByte`, `ReadChunkUInt`,
   `ReadChunkUshort` (open owner question below: the plan said to keep them if a complete reader is wanted); `TrCatalog`
   `GetVersionString`, `IsSoundFixedByDefault`, `TryGetSoundInfoIdByDescription`;
   `Wad2.GetAllMoveablesReferencingSound`; `Wad2Writer.SaveToBinaryWriterFast`; `WadSample.ReadSound`;
   `SetRotation{X,Y,Roll}Radians`; `MaterialCatalog` `GetMaterialTypeName`, `TryGetDefinition`; `MaterialData`
   `GetPropertyVector`, `SetPropertyValue`; `LuaValueParser.SplitAndParseFloats`; `VectorInt2.FromPoint`;
   `SpriteAllocator`'s `TransformTexCoord`; `SuiteDataMigration.HasMigrated`; `DataVersion.GetCurrent` (the 7 test
   references named other `GetCurrent` methods, such as `WindowsIdentity.GetCurrent`). Test-only and deleted with
   their tests: `SectorFaceExtensions.Is{Positive,Negative}{X,Z}`. The using directives left unused in the touched files
   went with them.
   - **Kept on purpose:** `RoomStructureSnapshot.DescribeFields` is now `internal` instead of deleted. It is not a
     separate piece of logic: it exposes the snapshot's own field classification (`GetLayout`) to the guard tests that
     make every new field of `Sector` and the object types a deliberate decision. Deleting it would delete those guards.
   - `Graphics/SharpDxConversions` was already gone with the new renderer.
3. **Package `K4os.Compression.LZ4.Streams` dropped** from `TombLib.csproj` (no stream type was used; `Utils/LZ4.cs`
   uses `LZ4Codec` of the base package) and from `ExternalResources.md`. Output difference (OUT), checked by deleting
   `Build (x64)` and rebuilding: the shared output folder loses `K4os.Compression.LZ4.Streams.dll` and
   `K4os.Hash.xxHash.dll`; nothing else changes. **`System.IO.Hashing` stays**: AG-29's
   `LevelData/Compilers/Pathfinding/Preview/PathfindingInputStamp.cs` now hashes with it.
4. **`ReferenceEqualityComparer<T>` -> `System.Collections.Generic.ReferenceEqualityComparer.Instance`** in the 7
   remaining TombLib files (both compilers, `Wad.cs`, `Prj2Loader`, `Prj2Writer`); the type is deleted. Same
   `RuntimeHelpers.GetHashCode` and `ReferenceEquals`, so compiled levels and PRJ2 files are unchanged.
5. **`TaskbarProgress` -> Toolkit Windowing.** The operation dialog of Tomb Editor
   (`TombEditor/Features/Dialogs/Operation/OperationDialogWindow.xaml.cs`, its only caller) keeps the WPF
   `TaskbarItemInfo` for a WPF owner and uses a `TaskbarProgressHandle` for an owner that is not a WPF window, and a
   `WindowAttentionHandle` to flash the owner's taskbar button when the operation ends while no window of the
   application is active (read from `Window.IsActive` of the WPF windows instead of the foreground window's process).
   The handle is disposed when the owner is activated, not when the dialog closes, because the dialog can close itself
   on success. Behavior difference: the button flashes until the window comes to the front instead of flashing once
   (it stays highlighted either way). This is not the same end result, so a one-time request is listed under the
   library candidates below; until it exists the continuous flash stays, which the owner may accept or not. `Utils/TaskbarProgress.cs` with its user32 and COM interop leaves TombLib, and
   its entries leave the layering test lists.
6. **Dialog enums -> Toolkit MessageBox enums.** Searched first: no code casts the numbers of `DialogButtons`,
   `DialogChoice`, `DialogIcon` or `DialogDefaultButton` (the WPF box in `TombLib.WPF/UserDialogs.cs` converts by
   name with `Enum.Parse`, everything else compares members; no XAML, settings or agent rules name them). The 32
   files in TombLib.WPF, Tomb Editor, WadTool, SoundTool and the tests now use `MessageBoxButtons`,
   `MessageBoxOutcome`, `MessageBoxIcon` and `MessageBoxDefaultButton`; `TombLib.WPF` references
   `Nickelony.Toolkit.MessageBox` (already in the output folder through the Workbench). The one use of the
   `DialogIcon.Exclamation` alias became `MessageBoxIcon.Warning` (same value before). `TombLib/TombLib/Services`
   keeps only `IWindowOwner`. The native folder picker `TombLib.WPF/Services/BrowseFolderDialog` used to answer with
   `DialogChoice`; it now answers `bool` (true when a folder was picked and `Folder` is set) instead of a message box
   outcome, and its two callers (`LevelFileDialog.BrowseFolder`, `SoundToolDialogs.SelectFolder`) test that.
   **This step closes the TL-04 dialog-enum candidate** of `docs/tomblib-architecture.md` (section 3.2 and TL-04): the
   coordinator marks it done there, and no separate lane runs for it.

## Left as they are

- **`ShellLauncher`** (not replaced). `ProcessRunner.Run`/`RunAsync` with `UseShellExecute` wait until the started
  process exits whenever the shell returns a process, and `IProcessLauncher.Start` rejects `UseShellExecute`. Every
  member of `ShellLauncher` (start a program, open a document, folder or address, reveal in Explorer) starts something
  the user keeps open, so `Run` would block the TombIDE and Scripting Studio UI until the game or the editor is closed,
  and `RunAsync` would be a fire-and-forget task. That is not the same end result, and no clean use of the existing API
  gives it. `ShellLauncher` is already the tiny suite helper; it stays (its move out of TombLib is TL-03's).
  See the library candidates below.
- **`SingleInstanceManagement`** stays: it hands the command line over with `WM_COPYDATA` to the window of the running
  instance, while `Nickelony.Toolkit.SingleInstance` uses its own IPC, so an old and a new version would not find
  each other. Not the same end result.
- **`Levenshtein.DistanceSubstring`** stays: it measures substring distance with an end index, where
  `Nickelony.Toolkit.FuzzyMatching` measures whole-string distance with a cap, so the search ranking in Tomb Editor
  would change. Not the same end result.
- `docs/tomblib-architecture.md` still describes the state before this lane (sections 1, 3.1 and 3.2); it is the plan,
  and other lanes edit it, so it is left for the coordinator.

## Library candidates (IDEKit)

- **A shell launch that does not wait.** Proposal: `IProcessLauncher.Launch(ProcessRunRequest request)` (or a
  `ProcessRunner.StartDetached`) returning a `ProcessLaunchResult { Outcome = Started | NoProcessHandle | StartFailed,
  Exception, ProcessId }`, which accepts `UseShellExecute`, starts the process, disposes the `Process` object and
  returns at once. This reshapes the current rule that `Start` rejects `UseShellExecute`: a host that only wants a
  program, a document or an address opened has no process to drive. General purpose: every desktop app that opens a
  link, a document in its associated program or a tool needs it. The suite switches in `ShellLauncher.Start` and
  `ShellLauncher.Open` (TombLib `Utils/ShellLauncher.cs`, callers `TombIDE.Core/Processes/ProgramStarter.cs`,
  `TombIDE.ScriptingStudio/Documents/IFileShell.cs`, `TombLib.Workbench.Wpf/Controls/MarkdownView.cs`).
- **Reveal a file in the file manager.** Proposal: `FileManager.Reveal(string path)` in a Toolkit package
  (`explorer.exe /select,"path"` on Windows, `open -R` on macOS, the `org.freedesktop.FileManager1.ShowItems` D-Bus
  call with an `xdg-open` of the folder as fallback on Linux). General purpose: "Show in Explorer/Finder" is a stock
  command of any editor or IDE. The suite switches in `ShellLauncher.Reveal` and drops `GetRevealArguments` and its
  test (`Tests/TombIDE.Core.Tests/Processes/ShellLauncherTests.cs`).

- **An informational attention request.** Proposal: an option on `WindowAttentionHandle.Request`, for example
  `Request(NativeWindow window, AttentionLevel level = AttentionLevel.Critical)` with `AttentionLevel.Informational`
  and `AttentionLevel.Critical`. Informational marks the window once: on Windows `FlashWindowEx` with `FLASHW_ALL` and a
  small count (the button stays highlighted afterwards), on macOS `NSInformationalRequest` (one Dock bounce); Critical is
  the current behavior (`FLASHW_ALL | FLASHW_TIMERNOFG`, `NSCriticalRequest`). X11 has only the urgency hint for both.
  This reshapes the current single `Request(NativeWindow)`. General purpose: any app that ends a long job in the
  background ("build done", "download finished") wants a nudge that is not an alarm. The suite switches in
  `OperationDialogWindow.RequestAttention` (`TombEditor/Features/Dialogs/Operation/OperationDialogWindow.xaml.cs`),
  which would ask for the informational level and so get back the old flash-once behavior.

## Open owner questions

- **`ChunkReader.ReadChunkDouble`, `ReadChunkSByte`, `ReadChunkUInt`, `ReadChunkUshort`** were deleted because nothing
  calls them (AGENTS.md: unused code is dead). Section 3.1 says to keep them if the owner wants a complete reader, so
  this is the owner's call, not settled. Note that `ChunkWriter.WriteChunkFloat(ChunkId, double)` always writes an
  8-byte double, and the only reader left, `ReadChunkFloat`, narrows it to `float`: a future field that needs double
  precision must bring `ReadChunkDouble` back (it is in the history at `275b9e3de`). Nothing reads such a field today,
  so no file loads differently.

## Checks run (Linux)

- Full solution build: 0 errors after every commit; final build of the tip: 0 errors.
- Tools built on their own with 0 errors: `Tools/DependencyAudit`, `Tools/AgentReference`, `Tools/ViewRender`,
  `Tools/ViewRender/StudioViews`, `Tools/DarkUiAbRender` (`IconPipeline` references no TombLib project).
- Every deleted member was searched by name in all `*.cs`, `*.xaml`, `*.lua`, `*.xml`, `*.json`, project and script
  files of the repository, including `Tools/`, the tests and `LuaApiBuilder`, before the build confirmed it.
- No new IDE0005 (unused using) in the touched files: checked with the rule enabled for one build of the solution.
- Tests on Linux (`Tools/CloudSession/run-tests-linux.sh` through the coordinator's `newfail.sh`, which compares with
  `Tools/CloudSession/linux-test-baseline.txt`): see the results below.

Results at the tip (failures compared with the Linux baseline):

| Project | Passed | Failed | Not in the baseline |
|---|---|---|---|
| TombLib.Tests | 807 of 941 | 99 | 0 |
| TombEditor.Core.Tests | 21 of 66 | 0 | 0 |
| TombIDE.Core.Tests | 1176 of 2705 | 1529 | 0 |
| WadTool.Tests | 117 of 304 | 171 | 0 |
| TombEditor.Tests | 220 of 1523 | 1302 | 7 methods, all `WindowsBase` load failures |

- The goldens are unchanged and pass: PRJ2 (`Prj2GoldenTests`), WAD2, room geometry, image decoding, PNG writer,
  classic and TombEngine compiled output (the rows that run on Linux), and the pathfinding goldens and preview tests.
  `TombLibLayeringTests`, `DependencyLayeringTests`, `RoomStructureSnapshotTests` and `SectorFaceExtensionsTests` pass.
- The 7 TombEditor.Tests methods that the baseline does not list (`CommandEffectsTests.TheCommandDoesWhatTheGoldenSays`,
  `UndoRoundTripTests.UndoAndRedoDoWhatTheGoldenSays`, `UndoRoundTripThroughTheHostTests`, and the `RoomGroupTests` and
  `SectorGroupTests` core tests) fail on Linux because they load WPF (`WindowsBase`). They fail the same way at the base
  commit: run with the same filter at `275b9e3de` and at the tip, all 403 results have the same outcome. The baseline
  is missing them; they need Windows.
- Warnings: a clean build of the solution has no new warning in any touched file (one CA2022 went away with
  `WadSample.ReadSound`).

## Not verified, check on Windows

- **SMOKE, taskbar progress during a Tomb Editor compile:** build a level with Tomb Editor in front: the main window's
  taskbar button shows the progress and clears at the end, and does not flash. Start another build and switch to
  another application before it ends: the button flashes until Tomb Editor is brought to the front. Make a build fail:
  the bar turns red and keeps its last value. (The native `TaskbarProgressHandle` path runs only for an owner that is
  not a WPF window; in Tomb Editor the owner is the WPF main window, so the WPF `TaskbarItemInfo` path is the one seen.)
- Message boxes of Tomb Editor, WadTool and SoundTool: a Yes/No/Cancel prompt (for example closing with unsaved
  changes) and an Abort/Retry/Ignore prompt (a failing wad import in WadTool) still return the button pressed, and the
  default button is the second one where it was before.
- Tests that need Windows or WPF: `TombEditor.Tests` (the room group composition tests touched here), `WadTool.Tests`
  (`WadToolAgentSwitchTests`, `WadToolCommandTests`, `WadToolUndoSafetyTests`, which use the message box test doubles)
  and the TombLib golden and architecture tests, which also run on Linux.
