# AG-52: a first-level walkthrough

Branch `agents/AG-52`, cut from `38d2da52e` (the integration commit with AG-00 and waves 1 to 3).

## What was built

- `docs/first-level-walkthrough.md`: the walkthrough, written for a reader (the example that the level-building guide of
  AG-24 should link to). It builds a small Tomb Engine level from an empty editor only through agent commands: a hall
  (`rooms.crop`, `rooms.rename`), a vault from a text blueprint (`rooms.build`) with a ramp to a dais (`build.slope`), a
  passage between them (`build.corridor`), the seams check (`level.check`), gridded walls (`geometry.grid-walls`), a text
  map read back (`rooms.map`), texturing (`textures.load`, `textures.apply`, `textures.check`), lighting
  (`lights.set-room-ambient`, `lights.add`, `lights.set-room-sun`, `lights.relight`, `lights.check`), Lara and a pickup
  found with `placeables.list` and placed with `objects.add`, the route from Lara to the pickup (`space.route`), all level
  checks (`level.check`), the game paths (`levelSettings.edit`), `level.save`, `level.compile`, `level.compile-log` and
  `level.summary`. Each call is the input of an MCP tool, followed by the part of the answer that matters: queries go to
  `query_command` (which runs only queries; the server's own instructions tell an agent to prefer it for reading) and
  edits to `run_command`; the fence of each block names its tool. The four calls of Tomb Editor that Auto mode asks
  about (`level.new`, `wads.add`, `level.save`, `level.compile`) are marked. The play test is the last section: the
  calls of TombIDE's projects server (`levels.import`, `levels.build`, `game.start`, `game.readLog`, `game.stop`),
  marked with the server word `projects` and, for the four that Auto asks about, `asks`. The page states the undo rule
  exactly: every edit is one step named "Agent: " and its title, `level.new` starts a new history, and queries,
  `lights.relight`, `level.save` and `level.compile` make none. Sections are named, not numbered (AGENTS.md).
- The level is clean by every check: no seams (the passage is as high as the rooms, the ramp spans the room from wall to
  wall, and gridding all walls in three keeps the divisions meeting across the portals), no stretched texture (the
  gridded walls show the 64 pixel tile square), no dark or flat room, no level check finding. Those choices were found by
  running the checks on earlier layouts (a 4-click doorway and narrow stairs gave 10 seam warnings; gridded walls with a
  lower doorway gave 13); the page explains them where they are made.
- `Tests/TombEditor.Tests/Agent/FirstLevelWalkthroughTests.cs`, two tests over the Tomb Editor calls of the document:
  - `TheWalkthroughBuildsChecksAndCompilesTheLevel_AndEveryCallAnswersAndLeavesTheUndoStepsAsTheDocumentShows` (needs
    Windows): runs every call in order through the real command host on an editor of the test, through a runner whose
    gate marks each run as an agent's (`AgentRunOrigin.BeginAgentRun`, as the bridge's `AgentRunGuard` does), with the
    repository's `TombEngine.wad2` and `default.png`, a temporary level folder and a game folder with a `Data` folder.
    Each call must be registered with the kind of its tool, complete, and answer the part the document shows. After
    each call it checks the undo rule of the page: a query, `lights.relight`, `level.save` and `level.compile` leave the
    count of steps alone; every other call (but `level.new`, which starts a new history) adds exactly one step, whose
    author is the agent and whose name ends with the title of the command. The editor keeps 100 undo steps
    (`UndoTestSupport.CreateEditor(Configuration)`, a new overload), since the 22 edits of the page pass the default of
    20. At the end the level file and a non-empty compiled `FirstLevel.ten` must exist; the temporary folder is deleted
    best-effort, so a file still held after a failure does not hide the failure.
  - `EveryCallIsACommandOfAnAgent_OfTheKindOfItsTool_WithArgumentsAndAnswersOfItsShape_AndTheCallsThatAutoAsksAboutAreMarked`
    (runs on Linux): every call is on `TombEditorAgentRules.CommandIds`, is marked `asks` exactly when it is on
    `OffByDefault`, goes to `query_command` exactly when the `kind:` line of the golden says `Query`, uses only the
    placeholders the run fills, has arguments that fit the argument schema (unknown or missing required properties,
    types, enums), and every shown answer fits the answer schema (no invented fields or wrong types). The kinds and the
    schemas are read from `Composition/Goldens/AgentCommands.txt`, which `TombEditorAgentRulesTests` pins to the real
    host. It also checks that the page talks to no server but Tomb Editor's and the projects server.
- `Tests/TombIDE.Tests/Agent/PlayTestWalkthroughTests.cs` (runs on Linux): registers the agent commands of the shell as
  `ProjectAgentBridgeTests` does and checks each `projects` call of the page: on `ProjectAgentDefinition.CommandIds`,
  marked `asks` exactly when on `OffByDefault`, `query_command` exactly for a query, no shown answer, and arguments that
  fit the real `ParameterSchema` of the command (closed objects, so a misspelled `prj2File`, `name`, `level` or
  `maxLines` fails).
- Test infrastructure: `Tests/Shared/AgentWalkthrough.cs` (reads the call and answer blocks of a Markdown walkthrough:
  the tool of each call, `asks`, an optional server word; fills its `<placeholder>` paths; any unmarked JSON block is an
  error, so no call escapes the tests) and `Tests/Shared/JsonSchemaCheck.cs` (the subset of JSON Schema the command
  framework writes: type, enum, properties, additionalProperties, required, items, `$ref`), linked into
  `TombEditor.Tests` and `TombIDE.Tests` since both use them. `Tests/TombEditor.Tests/Infrastructure/`: `JsonSubset` (a
  shown answer against the whole answer: properties must match, a non-empty list matches items in order, an empty list
  means empty) and `AgentCommandSchemas` (reads the kind and the schemas of each command from the golden).
- `docs/agents.md`: the AG-52 entry links the page (one line).

No production code changed: every call uses commands that waves 1 to 3 built. No new command, so no allow-list,
localization or golden change.

## Tests run on Linux

After a full `dotnet build "Tomb Editor.slnx" -c Debug -p:Platform=x64` (0 errors, no warnings in the touched files):

- `Tools/CloudSession/run-tests-linux.sh TombEditor.Tests`: 201 pass (the 200 of the base and the Linux walkthrough
  test); the only failure outside `linux-test-baseline.txt` is the Windows walkthrough test, which needs WPF
  (`StaUiThread`).
- `Tools/CloudSession/run-tests-linux.sh TombIDE.Tests`: 34 pass, the new `PlayTestWalkthroughTests` among them; no
  failure outside the baseline.
- The Linux tests were checked to fail on a misspelled argument, on a misspelled answer field, on a call of `wads.add`
  that was not marked `asks`, on a query (`rooms.get`) sent to `run_command`, on `game.start` not marked `asks`, on
  `game.readLog` sent to `run_command`, and on `maxLine` for `maxLines`.
- `TombLib.Tests` repository hygiene tests (ASCII, comments) over the tracked files.

Needs Windows: `TheWalkthroughBuildsChecksAndCompilesTheLevel_AndEveryCallAnswersAndLeavesTheUndoStepsAsTheDocumentShows`.

The whole walkthrough was also run on Linux once, outside the committed tests, to write and check the answers: a
scratch harness (not committed) loaded the managed WPF assemblies of the Windows Desktop runtime pack with ReadyToRun
off, built the editor without its dispatcher timer, stubbed the two `user32` calls the editor constructor makes and gave
the host an inline `IUiDispatcher`. Every call completed and every shown answer matched, except two that Linux cannot do:
`textures.load` (the palette of a level texture uses `ColorThief`, which needs System.Drawing on Windows; the harness
added the texture to the level directly and the texturing calls after it ran for real) and `level.compile` (the texture
packer needs System.Drawing; the compile answered `failed` with that error, and `level.compile-log` showed it).

## Check on Windows

- Run `FirstLevelWalkthroughTests` (both tests) and `PlayTestWalkthroughTests`. The Windows one compiles a Tomb Engine level with the repository wad, as
  `EditorLevelBuilderTests.ALevelProjectWithAWad_...` does; expect it to take some seconds. Not verified anywhere yet:
  - `textures.load` answering `{"index": 0, "name": "default", "loaded": true, "width": 64, "height": 64}`;
  - `level.compile` answering `succeeded` with no errors (the missing engine executable is only a warning), and
    `level.compile-log` with no error lines;
  - the undo check: every edit one step of the agent named after its command, and no step from the queries,
    `lights.relight`, `level.save` and `level.compile` (read from the command code and the existing undo tests of each
    group, not run);
  - the editor of the test has the default configuration but a deeper undo history (autosave and the file watcher
    on), as the other host tests use; the scratch run had both off.
- By hand, with the bridge on in Auto mode: follow the page with an MCP client against a running Tomb Editor (replace
  the placeholders with real paths). Check that exactly the four marked calls ask, that the queries also work through
  `query_command`, that the Edit menu shows one "Agent: ..." step per edit, and look at the level in the 3D view (the gridded walls, the ramp, the lamps and the sun).
- The play test section by hand: a TombIDE project of the Tomb Engine open, the projects bridge on, then
  `levels.import`, `levels.build`, `game.start`, `game.readLog` and `game.stop` with the arguments of the page.
  `PlayTestWalkthroughTests` checks their ids, kinds, `asks` marks and arguments against the real descriptors; nothing
  in the repository runs these calls.

## Left out

- The play test is not run by any test (its calls are checked, see above): it needs TombIDE, an installed engine and a project, and the game itself.
  AG-18 (play test through TombIDE) is not built; the page uses the TombIDE commands of AG-31 directly.
- The playability check of AG-26 (built in parallel) is not in the walkthrough; `space.route` from Lara to the pickup
  stands in for it. When AG-26 is merged, a call of its check after `level.check` belongs under "Check that the level
  plays".
- The page is not served by the MCP server; AG-24 serves the guide, which should link to this page.
- `view.look` (an image of the level) is not used: it needs Vulkan, and the page stays text.

## Notes for the integrator

- AG-24's guide should link to `docs/first-level-walkthrough.md` as its worked example.
- If a merged command changes an argument or an answer field that the page uses, the Linux test names the call and the
  field; fix the page (both tests read it).
- AG-50 (end-to-end tests over the real pipe) could reuse `AgentWalkthrough` (now in `Tests/Shared`) to drive the same
  calls over the pipe, sending each to the tool its fence names.
- Add `TheWalkthroughBuildsChecksAndCompilesTheLevel_AndEveryCallAnswersAndLeavesTheUndoStepsAsTheDocumentShows` to
  `Tools/CloudSession/linux-test-baseline.txt` at its next regeneration (it needs WPF).

## Review fixes

- Queries now go to `query_command`, as the MCP server's instructions tell agents; the Linux test checks each tool
  against the kind in the golden, the Windows test against the registered descriptor.
- The undo claim was narrowed to what is true (`lights.relight`, `level.save` and `level.compile` make no step, queries
  change nothing) and the Windows test checks it after every call, with the runner now marking its runs as an agent's
  so the steps are the agent's steps the page describes.
- The play-test calls are marked (`projects`, `asks`), the overview names the four TombIDE calls that ask, and a Linux
  test in `TombIDE.Tests` checks them against `ProjectAgentDefinition` and the real argument schemas.
- The temporary folder of the Windows test is deleted best-effort.
- Section numbers were dropped; the text refers to sections by name.

## Library candidates (IDEKit)

None. The walkthrough uses the command host and runner as they are. `JsonSchemaCheck` checks only the shapes that the
command framework writes and lives with the tests; a general schema validator is not a need of the library.
