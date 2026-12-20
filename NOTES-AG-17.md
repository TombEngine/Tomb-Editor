# NOTES: AG-17, compile and validate

## What was built

Three commands of Tomb Editor in a new group, Level build (`TombEditor/Commands/LevelBuild`, namespace
`TombEditor.Commands.LevelBuild`):

| Id | Kind | Allow-list | What it does |
|---|---|---|---|
| `level.compile` | Action | listed, off by default (writes the game files) | Compiles the level into its game level file through the editor's own path, without the Build level window. Answers the outcome (`succeeded`, `failed`, `notStarted`, `cancelled`), the compile number, the output file, the time in ms, the compiler statistics (boxes, overlaps, object textures), the errors, the first warnings (`warningLimit`, 20 by default, at most 200) with the total count, what the compile filled in (default sound catalog and so on), the number of log lines, and the number of errors and warnings of each level check. |
| `level.compile-log` | Query | recommended | Pages through the log of the last `level.compile` of this editor session (100 lines by default, at most 500), filtered by kind (info, warning, error) and by text. Answers the compile number and outcome, total, offset, remaining and a fingerprint. Empty, with no compile number, before any compile. |
| `level.check` | Query | recommended | Runs the level checks and answers their findings: check id, severity, room slot and name, sector X and Z (null for the whole room or level), message and suggestion. Filters: check ids, room slot, severity; paged (50 by default, at most 200). Answers every check that ran with its description and its error and warning counts, and a fingerprint. An unknown check id is refused with the list of ids. |

### The compile path

- The checks that Build level of the menu runs before its window opens (missing wads, missing textures, the folder of
  the game level file, its extension) moved from `EditorActions.BuildLevel` into
  `LevelBuildServices.GetBuildRefusal`, which both the menu and `level.compile` call. The words and the order are the
  same, and the menu shows them as before; the event `LevelCompilationCompletedEvent` is raised by
  `LevelBuildServices.RaiseCompleted` from both paths. Nothing else in `BuildLevel` changed.
- `level.compile` then runs `EditorActions.PrepareSettingsForBuild` and `EditorActions.CompileLevel`, exactly as the menu
  and the batch builder do, with a `CompileLog` (an `IProgressReporter` that keeps every message as a log line, the
  lines of a multi-line message joined with a space) instead of the window.
- A compile that cannot start answers `notStarted` with the menu's reason and writes nothing; a compiler exception
  answers `failed` with the message and inner message, as the window shows it, and is logged with NLog.
- The compile runs on the UI thread and the editor waits for it, as `level.open` waits for the load: the menu keeps the
  user from editing during the compile with a modal window, and an agent command opens none, so the level must not be
  changed while the compiler reads it. The cancellation token of the run is passed to the compiler. To get the token,
  `CommandGroupContributor` gained `CancellableCore`, an Action core whose run takes the token (the other cores ignore
  it).

### The level checks and their registry

Pure checks over the level model in `TombLib/TombLib/LevelData/Analysis/Checks` (namespace
`TombLib.LevelData.Analysis.Checks`), no editor, UI or compiler dependency:

- `ILevelCheck` (`Id`, `Description`, `Run(Level)`), `LevelFinding` (check, severity, room, sector, message,
  suggestion) and `LevelFindingSeverity` (`Error`, `Warning`).
- `LevelChecks.All` is the registry; `LevelChecks.Run(level, checks)` runs all or some; `LevelChecks.Find(id)` finds one
  ignoring case.
- `LaraCheck` (`lara`): no Lara placed (error, level-wide); Lara placed but no loaded wad has moveable 0 (error, at her
  sector); several Laras (a warning at each, because both compilers keep one and drop the others:
  `LevelCompilerClassicTR.PrepareItems` and `LevelCompilerTombEngine.PrepareItems`).
- `PortalCheck` (`portals`), one finding per problem of a portal at its first bad sector, all errors: a portal to a room
  that is no longer in the level, a portal to its own room, a disjointed portal (sectors outside the other room; the
  compiler's "Disjointed portal" warning in `LevelCompilerClassicTR.BuildFloorData`), a one-sided portal (the other
  room has no portal back at those sectors), and a recursive wall portal (it leads into a wall portal of the other room
  straight back; the compiler's "Recursive portal setup" warning in
  `LevelCompilerClassicTR.Dec_CanSectorBeReachedAndIsSolid`). Portals of flip rooms are checked too; the portal back is
  looked for in the base room, which is what `PortalInstance.AdjoiningRoom` always names.
- `ReachabilityCheck` (`reachability`): base rooms that no chain of passable portals (all but solid faces, floor and
  ceiling portals included) joins to Lara's start room; a warning, saying whether the room is joined through solid
  portals only. Flip rooms go with their base rooms. It follows the portal graph only, not walking, climbing or
  jumping (that is AG-26). Without a Lara it finds nothing (the `lara` check reports it).

**Adding a check (for AG-27 at merge):** write a class that implements `ILevelCheck` and add one line,
`new SeamCheck(),`, to the list of `LevelChecks.All`. `level.check` and the check counts of `level.compile` pick it up
with no other change; the description of `level.check` in `TombEditor.json` says the checks "include" the three, so it
stays true (add the new one there if wanted). `LevelFinding` has room, sector, message and suggestion; a face can go in
the message, or AG-27 can add an optional field to the record and to `LevelFindingEntry`.

### Touched shared files (merge)

- `TombEditor/Agent/TombEditorAgentRules.cs`: the three ids (a "Level build" block after "Level files"),
  `level.compile` in `OffByDefault`, and a few words in the remarks.
- `TombEditor/Composition/TombEditorServiceCollectionExtensions.cs`: two registration lines and a using.
- `TombEditor/Commands/CommandGroupContributor.cs`: `CancellableCore` and a using.
- `TombEditor/EditorActions.cs`: `BuildLevel` calls `GetBuildRefusal` and `RaiseCompleted`; a using.
- `TombLib/TombLib.WPF/Resources/Localization/EN/TombEditor.json`: a `LevelBuild` block after `Placeables`.
- `Tests/TombEditor.Tests/Composition/TombEditorAgentRulesTests.cs`: the two queries in `s_queries`, three runs in
  `Runs()` (the compile run points the game level file at a folder that does not exist, so it never writes files) and
  the helper `NoCompile`.
- `Tests/TombEditor.Tests/Composition/Goldens/AgentCommands.txt`: three blocks after `level.save`.

## Tests

Run on Linux:

- `Tests/TombLib.Tests/LevelData/Analysis/Checks/LevelChecksTests.cs` (new, 10 tests, all pass): no Lara; Lara missing
  from the wads at her sector; several Laras each named; a portal made the editor's way passes, flip room and ceiling
  portal included; one-sided, disjointed (2 of 3 sectors), recursive and gone-room portals; unreachable rooms with the
  solid-faces wording, flip room not reported; unique ids, `Find` ignores case, a run of some checks gives only theirs.
  The recursive test was checked to fail with the recursive detection turned off.
- The whole of TombLib.Tests and TombEditor.Tests: no failure outside `Tools/CloudSession/linux-test-baseline.txt`
  except the three new `LevelBuildCommandTests`, which start WPF (`WindowsBase`).
- The service itself was exercised on Linux with a scratch test (not committed) on the fixture level, building the
  editor without its constructor: the log query before a compile, a compile into a missing folder (`notStarted`, the
  menu's reason, nothing written), the error filter of the log, the checks before and after placing Lara (Lara missing
  from the wads at the hall (7, 7), the island unreachable, paging with limit 1, room filter, unknown id refused), and a
  real compile into an existing folder without wads, which the Tomb Engine compiler stops with "A wad must be loaded
  to compile the final level." (`failed`, with the default sound catalog filled in first).
- The three golden blocks of `AgentCommands.txt` were generated on Linux with a scratch test (not committed) that calls
  `CommandDescriptor.Create` for the three ids, the call the contributor makes; the other blocks are unchanged.

Need Windows:

- `Tests/TombEditor.Tests/Composition/LevelBuildCommandTests.cs` (new): the group's kinds and English texts; a compile
  that cannot start answers the menu's reason, writes nothing, makes no undo step, and its log is read by the log query
  of the same host; the checks on the fixture with filters, paging, fingerprint and the refused unknown id.
- `TombEditorAgentRulesTests` (golden, query set, strict runs and the selection tests now include the three ids). If
  `TheListOfTheCommandsOfAnAgentIsPinned...` fails, regenerate with `TE_UPDATE_GOLDENS=1` and review the diff.
- `LocalizationKeyTests`, `CommandGroupSeamTests`, `TombEditorCompositionTests`.

## Check by hand on Windows

1. Build level from the menu on a real level with a missing wad, a missing texture, a game level path in a folder that
   does not exist, and one with no extension: the same messages as before. Then a good build: the window, the log and
   the statistics as before.
2. With the bridge on, `level.compile` on the same good level: the editor waits (no window), the answer has
   `succeeded`, the output file, statistics matching the window's last line, and the warnings; compare
   `level.compile-log` with the window's log. Try a level with many missing textures to see the warning cap and paging.
3. Cancel a long `level.compile` from the agent client and check the answer is `cancelled` and the old game file stays.
4. `level.check` on a level with a deleted room that a portal led to, a room moved after its portal was made, two
   Laras, and an unconnected room; use `view.focus` on the findings to see the place.
5. In Auto mode `level.compile` asks first (off by default); `level.check` and `level.compile-log` run without a prompt.

## Not verified / left out

- A successful compile was not run here: the compilers build Windows paths (`LevelCompiler` joins the temporary file
  with a backslash), and a real compile needs a wad with Lara. Check on Windows (above).
- The compiler's warnings are answered as text. They often name a room by its name and a sector in parentheses, but
  their wording is free text, so no room slot or sector is parsed out of them; the level checks give structured places.
- The log of a compile that the user starts from the menu is not kept for `level.compile-log`; only the agent's last
  compile is.
- `level.compile` writes to the game level file of the level settings; there is no argument for another output path.
- Other compile-time checks (room out of map bounds, too many lights or vertices, missing sounds) stay compiler
  warnings; the registry has the three checks the item names.
- `docs/agents.md` ("Where it stands") was not updated, to keep the shared file out of the merge.

## Library candidates (IDEKit)

None: the cancellable core uses the existing `CommandDescriptor.Create` overload that passes the token.
