# NOTES: WT-EXPORT, the crash of WadTool's mesh export

A bug fix. No agent command was added or changed, and no agent-bridge file was touched.

## Cause

`WadActions.ExportMesh` (the mesh export of the mesh, static and skeleton editors) ran
`WadMesh.PrepareForExport` and `exporter.ExportToFile` on a `new Thread`. On a broken mesh it called
`tool.SendMessage` from that thread. `WadToolClass.RaiseEvent` sends every event through
`SynchronizationContext.Current`, which is null on a thread of its own, so the report threw a `NullReferenceException`
on a background thread and ended the process. An exception of the exporter on that thread (a folder that is gone, a
file that is locked, a failure of the texture packer) was not caught either: the `try` around it covered only the
start of the thread.

## Fix

- `WadActions.ExportMeshInBackground(mesh, tool, fileName, settings)` (internal) captures the synchronization context
  of the calling thread (the UI thread) before it starts, runs the export with `Task.Run` on the thread pool (the
  window is not held up, as before), catches every exception of the work and posts each report to the captured
  context. It throws `InvalidOperationException` when the calling thread has no context, instead of failing later on
  the worker.
- The texts are those of the window: a broken mesh (the exporter answers `false`) shows "Selected mesh is broken and
  can't be exported. Please replace this mesh with another." as before; an exception shows "There was an error
  exporting 3D model. Exception: <message>" as an error, the same text and type as the synchronous path.
  `ReportMeshExportError` is that one report for both paths, and it now logs the exception with NLog (AGENTS.md:
  caught exceptions are logged).
- The work itself is `WadMeshFiles.Write(mesh, fullPath, settings)`, split out of `WadMeshFiles.Export`, the core of
  the agent's `mesh.export` command: one place creates the exporter, prepares the model and writes it. `Write` returns
  `false` for a broken mesh and lets exceptions through; `Export` keeps its texts and wrapping for the agent. The
  exporter is now created on the worker, so an extension that no exporter writes (which the file dialog's filter
  already prevents) is reported through the same path.
- The rest of WadTool has no other `Thread`, `Task.Run`, thread-pool or timer work that calls `SendMessage`,
  `RaiseEvent` or `WadChanged` (searched for `new Thread`, `Task.Run`, `ThreadPool`, `Task.Factory`,
  `BackgroundWorker`, `ContinueWith`, `ConfigureAwait(false)`, `System.Timers` and `System.Threading.Timer`).
- `docs/wadtool-architecture.md`, "The thread of the sender", now describes the export as it is.

## Reuse

- `QueuedSynchronizationContext` (keeps posted callbacks until the test thread runs them) was a nested class of
  `Tests/TombEditor.Tests/Undo/UndoTestSupport.cs`. It moved to `Tests/Shared/QueuedSynchronizationContext.cs`
  (namespace `TestSupport`) in its own commit and is linked by TombEditor.Tests and WadTool.Tests.
- `ToolScope` (the window-free `WadToolClass` of the WadTool tests) takes an optional context for the test thread.
- Similar contexts that were left alone: `PumpContext` in
  `Tests/TombIDE.Core.Tests/PluginManagerPages/PluginSetupAtStartTests.cs` (posts only, pumps until a task ends, tab
  indented) and `UnpumpedContext` in `Tests/TombLib.Workbench.Tests/DependencyInjection/ServiceProviderExitTests.cs`
  do a different job; the eight `ImmediateSynchronizationContext` copies in TombEditor.Tests (send-only, inline) are
  one duplicate that could become a second shared file, out of reach of this item.

## Tests

`Tests/WadTool.Tests/WadActionsMeshExportTests.cs`, both run and pass on Linux:

- `AnExportThatFailsOnTheWorkerIsReportedAsAnError_ThroughTheContextOfTheCaller`: an export into a folder that does
  not exist; the task completes without fault, nothing is shown until the queued context runs the posted report, then
  one error with the window's text. With the report made on the worker (the old shape), the test fails.
- `AGoodMeshIsWritten_WithoutAnyMessage`: the fake cube mesh is written to an `.obj` file, nothing is posted.

Run on Linux, with no failure outside `Tools/CloudSession/linux-test-baseline.txt`: `WadTool.Tests` (the whole
project: 118 pass, the 172 failures are all on the baseline), `ResourceUndoTests` and the `Surfaces` tests of
`TombEditor.Tests` (which use the moved context; 4 pass, the 49 that need WPF fail as on the baseline), and the
`Repository` and `Architecture` tests of `TombLib.Tests` (21 pass). The full solution builds with 0 errors and no new
warning in the touched files.

## Check on Windows

- Run `WadActionsMeshExportTests`, `ResourceUndoTests` and the `Surfaces` tests of TombEditor.Tests (they use the moved
  `QueuedSynchronizationContext`).
- By hand, in WadTool: open a wad, open the mesh editor (or the static editor) and press "Export mesh":
  - export a good mesh to `.obj` and to `.gltf`: the files and their texture pages are written, no message, and the
    window stays usable while a large mesh is written;
  - export to a folder you then make read-only, or to a file that another program holds open: the message "There was
    an error exporting 3D model." with the exception text appears, and WadTool stays open;
  - export a broken mesh (for example one whose polygons point at missing vertices) if one is at hand: the message
    "Selected mesh is broken..." or the error message appears, and WadTool stays open.

## Not done

- The export reads the live mesh on the worker while the editor stays open, as it did before; an edit of the same mesh
  during a long export could race with it. Not changed: the item keeps the export non-blocking, and a snapshot of the
  mesh belongs with the WadTool editor rework in `docs/wadtool-architecture.md`.
- `WadToolClass.RaiseEvent` still uses the context of the calling thread; the item fixes the caller, and the event
  hub's design is part of the planned WadTool rework.
