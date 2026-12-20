# AG-09: level files for agents

## What was built

Three Actions in a new command group, `TombEditor/Commands/LevelFiles` (contributor id `level-files`, category
"Level files", texts in `TombLib.WPF/Resources/Localization/EN/TombEditor.json` under `Commands.LevelFiles`):

- `level.new` (`gameVersion?`, `discardUnsavedChanges`): replaces the level with a new level of one room, of the given
  game version (the names that `level.summary` answers as its engine) or the default of the options.
- `level.open` (`path`, `discardUnsavedChanges`): opens a `.prj2` by its full path in place of the level and adds it
  to the recent files. A level of a newer editor opens read-only and the answer warns of it; a level of the old sound
  system is refused with the editor's message.
- `level.save` (`path?`, `overwrite`): saves to the level's own file, or with a path to another `.prj2` (save as),
  which becomes the level's file and joins the recent files. A level that was never saved needs a path; an existing
  other file is replaced only with `overwrite`; a read-only level is refused with the editor's message.

Each answers `LevelFileResult`: the level after the command as `level.summary` gives it (its `paths.level` is the
file) and a list of warnings. Every argument and answer field has a description.

The unsaved-work rule is the editor's own (`ContinueOnFileDrop`): New and Open refuse while the level has unsaved
changes, unless `discardUnsavedChanges` is given; a read-only level is replaced without asking, as the menu does.
The refusal (outcome Unavailable) and the argument descriptions tell the agent to ask the user first, as WadTool's
`wad.*` commands do. Bad paths (missing, relative, not `.prj2`, missing folder, existing file without `overwrite`)
end as InvalidArguments; a file that cannot be read ends as Failed and keeps the level.

**The editor's own paths.** The steps after the dialogs moved into `LevelFileServices` and the menu runs them too:
`CreateLevel` (New), `Install` (Open, after the file was read in the progress dialog and checked with
`GetIncompatibility`), `RequireSavable` and `WriteTo` (Save and Save as). `EditorActions.SaveLevel`,
`EditorActions.OpenLevel` and the `NewLevel` body in `Command.cs` call them; their dialogs, messages and toasts are
unchanged. The recent files moved from two private helpers of `EditorActions` to `RecentLevelFiles`
(`IRecentLevelFiles`, registered with `TryAdd` so tests register their own and never write the user's list).

**Allow-list.** The three ids are on `TombEditorAgentRules.CommandIds` and in a new
`TombEditorAgentRules.OffByDefault`: New and Open replace the level and end its undo history, Save writes files.
None of the three is an undo step (a new or opened level clears the history; a save changes no level data).

**Backup at agent session start.**

- `TombLib/TombLib.Workbench/AgentBridge/AgentSessionBackup.cs`: the small service, no UI. Where: next to the
  document's file, or in an untitled folder (created on demand) for a document without a file. Name:
  `<name>.agent-<yyyyMMdd-HHmmss-fff>.backup<ext>`, local time; the `.backup` ending makes TombIDE treat it as a backup
  (`Prj2Files.IsBackup`), and the `.agent-` part keeps it apart from the editor's timed backups, so neither cleanup
  deletes the other's files. How many: the newest 5 per document (configurable); only files whose whole name parses
  as a backup of that document are ever removed. The backup just written is never removed, even when other backups
  carry a later time (the clock was set back: a corrected clock, a time zone change, the repeated hour of DST); then
  it stays with the newest 4 others. A failed write removes the file it started and nothing else (a failure to remove
  it is logged, and the writer's exception is the one thrown); two backups in one millisecond get distinct names.
- `TombEditor/Agent/LevelAgentBackup.cs`: `BackUp()` writes the level as the editor holds it (unsaved changes
  included) with `Prj2Writer` (built in memory, then written straight to the backup path, so a failed write leaves
  no `.tmp` file beside it as the file overload of `Prj2Writer` would), next to the level file, or to `%AppData%\TombEditor\TombEditor\AgentBackups` for a
  level that was never saved. It writes nothing for a level with nothing to lose (never saved and unchanged) or a
  read-only level (writing it would drop its unknown data, and nobody can save over its file). It does not change
  the level, its file or its unsaved state. Registered as a singleton.
- `TombLib/TombLib.Workbench/AgentBridge/AgentFilePaths.cs`: the path checks of agent commands (full path,
  extension, folder exists, existing file only with overwrite, same-file comparison), throwing
  `CommandInvalidArgumentsException`.

## Wiring for the integrator

The Tomb Editor bridge controller is AG-10's. After merging it:

1. Call the backup when an agent session starts. Prefer the gate's `BeginRun`, before the first action of a session:
   it is the hook that guarantees the backup precedes the first edit. The `StateChanged` hook below depends on the
   order of the dispatcher's queue. `AgentBridgeHost` raises `StateChanged` (any thread) when an agent
   connects; take the start of a session as `ConnectedAgents` rising from 0, and run the backup on the UI thread,
   which owns the level:

   ```csharp
   bridge.StateChanged += (_, _) =>
   {
       int agents = bridge.ConnectedAgents;

       if (Interlocked.Exchange(ref _lastAgents, agents) == 0 && agents > 0)
           dispatcher.Post(() => backup.BackUp());
   };
   ```

   `BackUp()` throws `IOException` or `UnauthorizedAccessException` when it cannot write (a level folder that is
   gone or read-only); catch those there, log them, and tell the user (a toast warning). Whether a failed backup
   should also stop the agent is the integrator's choice. Without this call the item's backup does not run at all.
2. `TombEditorAgentDefinition.OffByDefault` (if AG-10 copies WadTool's shape) should be
   `TombEditorAgentRules.OffByDefault`, or the list should move there; the three ids must start off.
3. The instructions of the Tomb Editor bridge should mention the level files: `level.new` and `level.open` replace the
   level and refuse while it has unsaved changes unless told (ask the user first), `level.save` saves or saves as,
   every path is a full path, and a backup of the level is saved when the session starts.

## Tests

Ran on Linux (after a full Debug x64 build of the solution, 0 errors, no warnings in touched files):

- `TombLib.Workbench.Tests`: `AgentSessionBackupTests` (8) and `AgentFilePathsTests` (2) pass. The other
  `AgentBridge` tests: 49 pass, 11 fail, all in `linux-test-baseline.txt` (WPF).
- `TombLib.Tests` `RepositoryHygiene`/architecture filter: 18 pass.
- `TombEditor.Tests` in full: 200 pass as at the base; the 7 new tests fail on Linux only because they need WPF
  (`WindowsBase`), like every editor test.

Need Windows (not run):

- `Tests/TombEditor.Tests/Composition/LevelFileCommandTests.cs` (5) and `Tests/TombEditor.Tests/Agent/LevelAgentBackupTests.cs` (2).
- `TombEditorAgentRulesTests`: the golden `Composition/Goldens/AgentCommands.txt` gained the three entries, generated
  on Linux with the same `CommandDescriptor.Create<TArgs, TResult>` call (a scratch test, not committed, that also
  reproduced the existing `level.summary` lines byte for byte). If it differs, regenerate with `TE_UPDATE_GOLDENS=1`
  and review. The strict-dialog test runs the three (open reads a level file written by the test; save writes into a
  temp folder deleted at class cleanup); the two selection tests leave out `level.new` and `level.open`, which
  replace the level and with it the selection and the view.
- The characterization and undo suites of `TombEditor.Tests`, since `SaveLevel`, `OpenLevel` and `NewLevel` now run
  through `LevelFileServices`.

By hand on Windows:

- The menu: New (with and without unsaved changes, with "Grid new room" on), Open (a level, a level of a newer
  editor: read-only toast; a level of the old sound system: the error box; a missing recent file: removed from the
  list), Save, Save as (title bar and Open recent update), Save of a read-only level (the warning toast).
- Through MCP once AG-10 is merged: each command, the refusals and their messages, and the backup file next to the
  level when an agent connects (and in `AgentBackups` for an untitled level with changes); the backups stay out of
  TombIDE's level file list.

## Known limits

- `level.open` reads the file on the UI thread with no cancellation (`LevelFileServices.Load`): a large level holds
  the editor for the whole load and the run's token cannot stop it. The menu loads in the progress dialog on a worker
  thread. A later change can pass the run's token once the command is async and the load is safe off the UI thread.

## Review fixes

- `AgentSessionBackup.Write` could remove the backup it had just written when five or more backups of the document
  carried a later time than the clock (a clock set back), and still return its path. It now removes only among the
  other backups (the newest `Keep - 1` of them stay) and never the new one; test
  `AClockSetBack_NeverRemovesTheBackupJustWritten`.
- A failed write left `<backup>.tmp` beside the level, from the file overload of `Prj2Writer`; `LevelAgentBackup`
  now writes straight to the backup path. Removing the started file no longer hides the writer's exception.
- The UI-thread load of `level.open` is documented (above and at `LevelFileServices.Load`).

## Library candidates (IDEKit)

- **File path arguments.** `AgentFilePaths` is general: any app whose commands take file paths from an agent wants
  "full path only, this extension, existing file / writable folder, replace only with overwrite", answered as invalid
  arguments. Proposed API in `Nickelony.Toolkit.Commands`: `CommandArguments.RequireExistingFile(string? path, string
  what, string? extension)`, `RequireWritableFile(...)`, `RequireFreeOrOverwrite(string fullPath, bool overwrite)`,
  and a platform-aware `IsSameFile`. The suite would switch `AgentFilePaths` (and WadTool's `WadFiles` helpers, which
  duplicate three of them) to it.

## Left out

- WadTool's `WadFiles.RequireWritablePath`, `RequireExistingFile` and `RequireFreeOrOverwrite` duplicate
  `AgentFilePaths`; switching WadTool is outside this item's folders.
- Importing a TRLE `.prj` and the TombEngine converter: the item covers `.prj2` levels only.
- The group claims no legacy command: New, Open, Save and Save as of the menu keep their legacy ids and dialogs.
