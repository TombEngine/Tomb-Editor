# NOTES-AG-51: generated reference

Branch `agents/AG-51`, based on `38d2da52e`. The full solution builds on Linux with 0 errors, and no file this branch
touches has a warning. The tool and the tests that need no WPF ran on Linux (below); no WPF window was run.

## What was built

### The reference of each tool, generated from its catalog

- `docs/agents/<tool id>-commands.md` for Tomb Editor (`tombeditor`), WadTool (`wadtool`), SoundTool (`soundtool`) and
  the projects bridge of TombIDE (`tombide-projects`). Each holds: the entry of the bridge and its relay command, the
  instructions the bridge sends an agent, a table of every reachable command (id, kind, what Auto does with it: runs,
  asks or Full control only, title), then per category every command with its title, availability by mode,
  description, and its arguments (path, type in words, required, default, description) and answer (path, type,
  description) flattened to any depth.
- `TombLib/TombLib.Workbench/AgentBridge/Reference/` (pure, net10.0):
  - `JsonSchemaOutline` + `SchemaField`: flattens the JSON Schema that the command library makes into rows: dotted paths
    with `[]` for array items, `integer or null`, `one of: ...`, `array of (...)`, bounds (`minimum`, `maximum`,
    `minItems`, `maxItems`, `maxLength`), non-null defaults, and a `$ref` named by the path it points to
    (`same shape as wads[]`) instead of being expanded again.
  - `AgentToolReference`: the tool, its instructions, its `AgentPermissionSet` (built by the tool's own
    `CreatePermissions`, so the recommendations are the real ones) and the catalog descriptors. `RequireEvery(ids)`
    fails when the catalog lacks a listed command.
  - `AgentCommandReferenceWriter`: the Markdown, deterministic, LF line endings, cells escaped (`|`, line breaks).
  - `DescribeOnlyService`: a `DispatchProxy` that stands in for a service that only a run of a command would call;
    every call throws.
- Each program composes its catalog for the reference without its window, its dialogs or a graphics device, in its
  `Agent` folder: `TombEditorAgentReference`, `WadToolAgentReference`, `SoundToolAgentReference`,
  `ProjectAgentReference` (TombIDE). Tomb Editor registers the history and `AddTombEditorCommandGroups` (the command
  groups, which `AddTombEditor` registers through the same method) over an editor that does not exist; WadTool
  `AddWadToolCommandContributors` (the tool object, history, operations and the two contributors, shared with
  `AddWadTool`) over settings in memory; SoundTool the contributor over a view model with default settings; TombIDE the
  four agent contributors.
- `AppLocalization.CreateEnglish()` (TombLib.WPF): an adapter of its own with the English texts, so a generated text is
  the same on every machine.
- `Tools/AgentReference` (with README): writes the references, `--check` exits 1 when one is stale. It references the
  programs with `DisableTransitiveFrameworkReferences`, so it runs on the base runtime alone, on Linux and on Windows:
  `dotnet run --project Tools/AgentReference -p:Platform=x64`. It is listed in the Tools folder of the solution,
  not built with it.
- `docs/connect-an-agent.md`: turning the bridge on (switch, Auto / Ask before every edit / Full control, Advanced),
  Copy agent setup and the MCP client formats, the TombIDE pair of bridges, several windows (`list_instances`,
  `select_instance`), the tools an agent sees (`list_commands`, `describe_command`, `run_command`, `query_command`,
  `run_batch`), batches, approvals and the status with Stop, what an agent can and cannot do, and how the references
  are regenerated. `docs/agents.md` links it.

### Found and fixed: `agent.undo` could not be on a rule

`AgentAllowRule` refuses every id with the prefix `agent.` (the bridge controls `agent.toggle` and `agent.copySetup`),
so `TombEditorAgentRules.Create()` and `TombEditorAgentDefinition.CreatePermissions()` threw with `agent.undo` on the
list: the Tomb Editor bridge could not start, and its Windows tests (`TombEditorAgentRulesTests`) would fail. The
first commit renames the id to `edit.undo-own` (constant, instructions, descriptions, golden, roadmap). If another
wave-4 branch renamed it differently, keep one and regenerate the references.

## Tests

- New, run on Linux, pass:
  - `TombLib.Workbench.Tests/AgentBridge/Reference/JsonSchemaOutlineTests` (8) and `AgentCommandReferenceWriterTests` (6).
  - `TheCommittedReferenceIsCurrent` in `TombEditor.Tests/Agent/TombEditorAgentReferenceTests`,
    `WadTool.Tests/Agent/WadToolAgentReferenceTests`, `SoundTool.Tests/Agent/SoundToolAgentReferenceTests` and
    `TombIDE.Tests/Agent/ProjectAgentReferenceTests`: the stale check, through `Tests/Shared/AgentReferenceFiles.cs`.
- New, need Windows (WPF host), added to `Tools/CloudSession/linux-test-baseline.txt`:
  `TheReferenceDescribesTheCommandsAsTheProgramDoes` in the Tomb Editor, WadTool and SoundTool tests. Each renders the
  reference from the catalog of the real composition (`GroupHostRig`, `WadToolTestHost`, `SoundToolTestHost`) and
  compares it with the reference catalog, so a command group the program gains and the reference composition lacks fails.
- Full runs on Linux of TombLib.Workbench.Tests, TombEditor.Tests, WadTool.Tests, SoundTool.Tests and TombIDE.Tests:
  no failure outside the baseline, except data rows of `LookCommandTests.ACameraThatCannotBeMadeIsRefusedBeforeTheDeviceIsAsked`
  and `TombEditorPostedKeyTests.TheAccentKeyPostedToThe3DViewRunsItsCommandUnderTheLayout`, which fail for want of WPF
  (FileNotFound of WindowsBase) and are missing from the baseline only because it lists them by method name, not by
  data row. The repository hygiene tests of TombLib.Tests pass.

## Check on Windows

- Run `TombEditor.Tests`: `TombEditorAgentRulesTests` (the rename), `AgentUndoTests`, and the three
  `TheReferenceDescribesTheCommandsAsTheProgramDoes`.
- Run `dotnet run --project Tools/AgentReference -p:Platform=x64 -- --check` on Windows: it must say Current for all four.
- Start Tomb Editor with the switch on and an agent: `edit.undo-own` is listed and takes back an agent step.
- Read `docs/connect-an-agent.md` against the UI: the menu paths (Tools > Editor options in Tomb Editor; the Options
  windows of WadTool and SoundTool; the AI agents page of TombIDE), the words of the switch, the modes and the prompt.

## When merging

- Every branch that adds, removes or rewords an agent command makes the references stale: after merging, run the tool
  and commit `docs/agents`. A branch that adds a Tomb Editor command group in `AddTombEditor` conflicts with this one:
  the groups now sit in `AddTombEditorCommandGroups`, so put the new group there and the reference gets it. The same
  holds for a new WadTool contributor (`AddWadToolCommandContributors`). A new contributor of SoundTool or of the TombIDE
  projects bridge is still registered in its reference by hand; a listed id that a reference catalog lacks makes
  `Create()` throw with the id.
- `run_batch` is described in the guide as offered "when the bridge of the tool runs batches": the packed Toolkit of
  this base (83.12) has no batches; the AG-03 suite wiring brings them.

## Review fixes

- The command groups of Tomb Editor are registered once, in `AddTombEditorCommandGroups`, which `AddTombEditor` and
  `TombEditorAgentReference` both call; the graphics device source is registered there with `TryAdd`, as the recent
  files already were, so the reference registers its describe-only stand-ins first. The level backup of an agent
  session stays in `AddTombEditor`. WadTool shares `AddWadToolCommandContributors` the same way; the contributors keep
  their order after the undo contributor. `--check` reports all four references current, so the catalogs are unchanged.
- Deleted `TheFileOfAToolIsNamedAfterItsId`, which pinned one value.
- `docs/agents.md` (AG-51) records what remains: the Scripting Studio reference, the answer fields of Tomb Editor with
  no description (88 rows of the generated reference), and the missing shell of `ProjectAgentReference`.
- Nits: `GroupHostRig` and `GroupCommandRow` use `AppLocalization.CreateEnglish()`; the linked
  `AgentReferenceFiles.cs` has an item group and comment of its own in the four test projects; the tool project no
  longer restates the target framework; `AGENTS.md` lists `Tools/AgentReference` among the tools a move must build.
- After the fixes, on Linux: full solution build 0 errors; `Tools/AgentReference --check` all current; full runs of
  TombLib.Workbench.Tests, TombEditor.Tests, WadTool.Tests, SoundTool.Tests and TombIDE.Tests have no failure outside the
  baseline except the same data rows named above; the hygiene tests of TombLib.Tests pass.

## Not done

- No reference for the Scripting Studio bridge of TombIDE (`tombide`). Its commands are registered by the startup steps
  of the studio of an open project (`AgentCommands`, `AgentFileCommands`, `AgentApiCommands`, `AgentCheckCommand`),
  which need the document session, the problems, the build service and the dispatcher of a running studio, and the
  editor commands come from CodeKit's `EditorCommandFactory` over an `EditorContextService`. Composing them without the
  window means giving each of those classes a static factory of its descriptors; that reshapes the studio's agent code
  and was left for a change of its own, recorded under AG-51 in `docs/agents.md`. A partial reference of the suite-owned
  studio contributors was not made: each takes services of the running studio, so it needs the same reshaping. The guide says the agent reads those commands with `list_commands`.
- `ProjectAgentReference` passes a missing shell (`null!`), recorded in `docs/agents.md`: the four TombIDE contributors take the concrete
  `ShellViewModel`, which cannot be made without the window, and read nothing of it while they make their descriptors
  (the existing `ProjectAgentBridgeTests` builds them the same way). Giving the contributors an interface of the shell
  would remove it.

## Library candidates (IDEKit)

- **A readable outline of a command's schemas, and a Markdown reference of a catalog.** `JsonSchemaOutline` and the
  schema tables of `AgentCommandReferenceWriter` work on any `CommandDescriptor`: any app of the command library that
  wants to publish what its commands take and answer (for users, for agents, for a help page) needs the same, and the
  library owns the schema dialect it emits (`$ref` pointers, nullable type arrays, bounds). Proposed API in
  `Nickelony.Toolkit.Commands`: `CommandSchemaOutline.Flatten(JsonElement schema) -> IReadOnlyList<CommandSchemaField>`
  (path, type text, required, default, description) and
  `CommandCatalogMarkdown.Write(IEnumerable<CommandDescriptor>, CommandCatalogMarkdownOptions)` with a hook that adds a
  line per command (the suite would add its Auto availability there). The suite would then keep only
  `AgentToolReference` and the agent-specific parts of the writer (instructions, modes) and call the library for the
  rest; `JsonSchemaOutline` and `SchemaField` would go.
- **Editor command descriptors without a live context.** `EditorCommandFactory.CreateCommands` of
  `Nickelony.CodeKit.Editor.Commands` needs an `EditorContextService` (with a UI dispatcher) and the host hooks, though
  the ids, texts and schemas of the editor commands depend on neither. Any host of the CodeKit editor that publishes a
  reference or a help page of its commands, or lists them before a document is open, needs them without a context.
  Proposed API: `EditorCommandFactory.Describe(EditorCommandOptions?) -> IReadOnlyList<CommandDescriptor>` whose
  handlers refuse to run, or a split of `CreateCommands` into a descriptor table and a binding of handlers to a context
  (reshaping the existing factory). The studio reference of TombIDE would call it for the `editor.*` commands.
