# P35-R: ratchet architecture tests and composition disposal for Tomb Editor

Item: P3.5, TombIDE survey items 1-2 (docs/editor-state.md is the design of the Editor work; this item adds no slice
move). Branch `agents/P35-R`, cut from `e566aae4a`. No agent command was added or changed, so there are no command ids
and the agent references were not regenerated.

## What was built

Commits, in order:

1. `Add ratchet tests over the ways into Tomb Editor's state`
   - `Tests/TombEditor.Core.Tests/Architecture/AmbientAccessRatchetTests.cs`: for TombEditor and TombEditor.Core, the
     count of each rule must equal its ceiling. A count above fails with every file that holds a use (path, count,
     line and text of each); a count below fails with "lower the ceiling \"<project>: <rule>\" ... to N". Ceilings are
     the counts at the base commit: TombEditor 85 `Editor.Instance`, 83 `EditorAccessor`, 101 `ServiceLocator`, 24
     mutable static members; TombEditor.Core 0 for all four. Also: the project folders hold sources (a missing folder
     would count 0), and every ceiling key names a project and a rule (no stale keys).
   - `Tests/TombEditor.Core.Tests/Infrastructure/AmbientAccessScan.cs`: Roslyn syntax scan (no compilation, runs on
     Linux), parsed as a Debug build (`#if DEBUG` code counts). `Editor.Instance` = a member access named `Instance` on
     a name whose last part is `Editor` (`Editor`, `TombEditor.Editor`, `global::TombEditor.Editor`; `ScriptEditor`
     does not count); `EditorAccessor` and `ServiceLocator` =
     identifier names (declarations, comments, crefs and strings never count). `EditorProjects.cs` finds the projects.
   - `Tests/Shared/StaticStateScan.cs`: the rule of mutable static state (non-readonly static field, static property
     with a setter, empty static mutable collection, concurrent/AsyncLocal/ThreadLocal container, `[ThreadStatic]`,
     and for Tomb Editor also a static field-like event). It was the generic half of the TombIDE rule
     `SourceScanner.FindAmbientProjectState` (Tests/TombIDE.Core.Tests/Architecture/SourceScanner.AmbientState.cs),
     which now adds its project and session reasons to the shared one, with the same messages and the same order of
     reasons (a `[ThreadStatic]` field is reported as thread-static first, as before; a test row of
     `SourceRulesTests` guards it). Both test projects link the file.
   - `Infrastructure/AmbientAccessScanTests.cs`: the rules on sample sources (found / not found).
2. `Make the exit of the root provider independent of the studio`, 3. `Move the exit of the root provider to
   TombLib.Workbench`, 4. `Indent the provider exit as its library does and test it there`: TombIDE's
   `StudioRootExit.DisposeAtExit` (Scripting Studio) is now `ServiceProviderExit.DisposeAtExit<TProvider>` in
   `TombLib/TombLib.Workbench/DependencyInjection/ServiceProviderExit.cs` (generic over `IServiceProvider` +
   `IAsyncDisposable`, so TombLib.Workbench needs no new package). Same behaviour: takes the synchronization context
   away while it waits on `DisposeAsync`, a 10 s cap, logs a give-up or a failure and never throws. TombIDE's
   Program.cs uses it from the new place. Its generic tests moved from
   `Tests/TombIDE.ScriptingStudio.Tests/Workbench/RootExitTests.cs` (which keeps the two named-layout tests) to
   `Tests/TombLib.Workbench.Tests/DependencyInjection/ServiceProviderExitTests.cs` (runs on Linux).
5. `Compose Tomb Editor per slice and end its root provider at exit`
   - Composition per slice, as the Scripting Studio does (`AddStudio<Slice>` per file): `AddTombEditor` is the accessor
     plus a chain of `AddTombEditorMessenger`, `AddTombEditorNotifications`, `AddLevelSessionServices` (Core),
     `AddTombEditorCommandHost`, `AddTombEditorCommandGroups` (unchanged, same file), `AddTombEditorSurfaces`,
     `AddTombEditorCommandPalette`, `AddTombEditorKeyBindings`, `AddTombEditorAgent` (now also registers
     `LevelAgentBackup`). New `AddTombEditorDialogServices(getColorScheme)` takes the two registrations Program.cs made
     by hand (`ICustomGeometrySettingsPresetIOService`, `IColorPickerService`). Registration order is unchanged where it
     matters (contributors, groups, key binding contributors), so the command catalog order is the same.
   - Program.cs: the provider is built with `ValidateScopes` and `ValidateOnBuild` in a Debug build (one constant
     `ValidateServices`). After the editor is disposed (its watchers and autosave stop), `EndServices` disposes the
     root through `DisposeAtExit` (the agent bridge waits for its stop and withdraws its instance listing, the agent
     settings watcher stops, the level session closes), then `AppThemeService` (registered as an instance by
     WPFInitializer, so not owned by the container; its themes-folder watcher stops), all before `Logging` writes
     "exited cleanly". The second-instance paths (send file / bump) resolve no service and dispose nothing.
   - `CommandPaletteLauncher.Detach` is public and the main window calls it when it closes (next to
     `_stateRelay.Detach()`): the container may finish its disposal on a pool thread once the agent bridge's
     asynchronous stop is awaited, and the palette popup must not be touched there.
   - Windows tests in `Tests/TombEditor.Tests/Composition/TombEditorCompositionTests.cs`:
     `TheServicesOfTheProgram_PassTheChecksOfADebugBuild_WhenTheContainerIsBuilt` and
     `TheExit_StopsTheAgentBridge_AndClosesTheLevelSession`.
   - docs/editor-state.md section 0 (composition, exit, ratchets) and the checklist line on registration.

Ratchet counts after this branch: unchanged (85 / 83 / 101 / 24; Core 0).

## Checked on Linux

- Full solution build: 0 errors; no warnings in the files this branch touched.
- `TombEditor.Core.Tests` `AmbientAccess*`: 42 passed.
- `TombIDE.Core.Tests` `Architecture`: 220 passed (after the review fix, with the new thread-static order row), the 2
  failures are `OnlyTheEnginesFolderOfCoreIsExemptFromTheEngineRules` (baseline, backslash paths).
- `TombLib.Workbench.Tests` `ServiceProviderExit*`: 4 passed.
- New failures against `Tools/CloudSession/linux-test-baseline.txt`: none in TombLib.Tests (853 passed),
  TombEditor.Core.Tests (136 passed, 49 skipped without Vulkan), TombIDE.Core.Tests and TombLib.Workbench.Tests (247
  passed). In TombEditor.Tests the only new failures were the two new `TombEditorCompositionTests` (PresentationCore and
  WindowsBase cannot load on Linux); they are added to the baseline.
- `dotnet test Tests/TombLib.Data.Tests`: 78 passed.
- Vulkan render tests on Lavapipe with validation (`TombEditor.Core.Tests`): 185 of 185 passed.

## Not verified

- Nothing of the WPF side ran: the Debug start with `ValidateOnBuild`, the exit path of Program.cs, the palette detach,
  and the two new tests of `TombEditorCompositionTests`. ValidateOnBuild was checked by reading every constructor of
  the services that the composition registers by type: each finds its parameters or has a default.
- The studio's `RootExitTests` (WPF host) did not run.

## Check on Windows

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

## Left out, and why

- The error exits of Program.cs (`ExitBatch`, the catalog failure, "Continue running Tomb Editor?" answered No) still end
  with `Environment.Exit` and dispose nothing: they leave after a failure, where the state of the services is unknown.
- No ceiling per file (DarkUI's host ratchets have them): a count per project is robust to the planned file moves of
  TombEditor, and the growth message lists every file with its uses. A move plus a new use in the same change can hide
  one use; review sees the change.
- WadTool and SoundTool still dispose their providers synchronously (`using`/`Dispose`); they could use
  `ServiceProviderExit` too, but they are outside this item.
- No Editor slice was moved.

## Library candidates (IDEKit)

None: the exit helper and the rules are suite code over Microsoft.Extensions.DependencyInjection and Roslyn.
