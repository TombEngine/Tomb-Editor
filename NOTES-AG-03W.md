# NOTES-AG-03W: batches in the suite (AG-03 wiring)

`run_batch` of the IDEKit agent bridge now works in Tomb Editor, WadTool and SoundTool. An agent runs several listed
commands as one undo step, which is kept whole or taken back. The user gets one approval question that lists every
command of the batch. `preview: true` runs the commands, answers, and takes the step back. TombIDE offers no batch,
because it adds no undo source to its command host.

## What was built

1. **IDEKit 1.0.0-preview.83.13** (its own commit). The 83.12 files in `Libs/Nickelony` were replaced by the 83.13
   files of the same package ids, `.nupkg` and `.snupkg`, and nothing else was copied from the pack folder.
   `NickelonyVersion` is set in `Directory.Build.props`. The suite built against the new packages with no change.
2. **`CommandHost`** (`TombLib/TombLib.Workbench/Commands/CommandHost.cs`, new `CommandHost.Batches.cs`):
   - `AddBatchUndoSource(Func<string, ICommandUndoHandle?>)` sits beside `AddUndoGroupSource`.
   - `CreateRunner(beginRun, beginBatch)` sets `CommandRunnerOptions.BeginBatchUndo` when a batch source exists at
     the moment the runner is created. The host's own `Runner` is created first, so the keys and the menus run no
     batch, and a tool with no source does not offer `run_batch`.
   - The batch step opens the batch gate first, then every source in order. When any source returns `null`, every
     part that opened is closed again and the whole batch is refused. The step reverts newest source first. When a
     later source fails after an earlier one took its part back, the step throws `InvalidOperationException`, so the
     result is `Revert = Failed` and the message says what stays.
   - **The opt-out passes through the gate.** Inside a batch, when no source opens a group for a command (an undo),
     `OpenGatedGroups` closes the gate and returns `null`. The runner then refuses the run ("keeps no undo step")
     instead of treating the gate as the group. An `AsyncLocal` flag that the host sets when it opens a batch tells
     it that it is inside one. Outside a batch nothing changed: the gate still covers such a run.
3. **Agent bridge** (`TombLib/TombLib.Workbench/AgentBridge`):
   - `AgentBridgeHost` creates its runner with `BeginAgentBatch`. That gate sets the status
     (`ActiveCommandTitle`) to the title of the batch, calls `AgentBridgeOptions.BeginBatch` (new), and gives the
     status back to the batch after each run.
   - `AskAsync` passes `CommandMcpApprovalRequest.Batch` to the prompt as `AgentApprovalRequest.Batch`, an
     `AgentApprovalBatch` (new file) that holds the title, the preview flag, and each command's id, title and
     arguments (cut to 200 characters).
   - The library asks about each distinct command of a batch. The first question shows the whole batch. An allow
     answer is stored per batch (a `ConditionalWeakTable` keyed by the request reference) and answers the later
     questions of the same batch. "Allow once" covers that batch only. "Allow for this session" allows each of its
     commands for the session.
   - `AgentRunGuard.BeginBatch()` (new) refuses while the switch is off or the user is busy, and marks the batch as
     the agent's (`AgentRunOrigin`). WadTool and Tomb Editor pass it as `BeginBatch`. Tomb Editor also makes the
     session backup there, as its run gate does. SoundTool has no run gate today, so it has no batch gate either.
4. **Approval prompt** (`TombLib.Workbench.Wpf.Hosting`):
   - `AgentToolController.FormatBatchApproval` writes the localized question. It lists up to 20 commands
     (`AgentApprovalTexts.MaxListedBatchCommands`) and counts the rest, and has a preview line and the client claim.
   - `AgentApprovalTexts.FormatEnglish` has the same English fallback.
   - New keys under `TombLib.Agent.Approval` in `TombLib.json`: `BatchIntro`, `BatchPreview`, `BatchTitle`,
     `BatchCommand`, `BatchCommandWithArguments`, `BatchMore`. The buttons are unchanged.
5. **Tomb Editor** (`TombEditor/Undo/LegacyUndoBridge.cs`, `TombEditorUndoContributor.cs`):
   - `LegacyUndoBridge.BeginBatch(title, author)` returns an `ICommandUndoHandle`. Every run that begins in the flow
     of the batch (an `AsyncLocal`) is a real run that hands its pushes to the batch when it ends. When the batch is
     kept, it records them as one entry named "Agent: <title>" with the agent as author.
   - `RevertAsync` undoes the collected steps newest first, without redo instances, and changes neither list. It
     refuses (`CommandUndoRefusedException`, the batch is kept) on an undo block, an open run, a newest step that no
     longer fits the level, or any change of the undo list since the batch began (a revision counter bumped on every
     change of the lists). The last case covers a gesture or a command of the user between two runs of the batch,
     which becomes a step of its own because it is not in the batch's flow.
   - A later step that no longer fits gives `CommandUndoIncompleteException`. An undo action that throws ends the
     history (`ClearAll` and the `HistoryEnded` warning), as a failing undo does.
   - Undo and redo are refused while a batch is open.
   - A run that begins in the batch's flow while a foreign run is open throws (`BatchRunOpen`), so it never joins
     the user's run.
   - `LegacyStepEntry.IsStillValid` (internal) is the validity check, with the logging, shared with the revert.
   - New text keys under `TombEditor.Undo`: `BatchRunOpen`, `BatchHistoryMoved`, `BatchObsolete`,
     `BatchPartlyTakenBack`.
   - `TombEditorUndoContributor` adds `BeginBatch` as the batch source. `agent.undo`, `edit.undo` and `edit.redo`
     open no run, so a batch that holds one ends before it runs.
   - The text the model reads says how batches are undone: the agent instructions
     (`TombEditorAgentDefinition.Instructions`) and the `agent.undo` description (`AgentUndoDescription`, the same in
     `LegacyUndoTexts` and the EN `TombEditor.json`) say that an edit outside a batch is one step named "Agent: "
     and the command title, that a `run_batch` is one step named "Agent: " and the batch title, which `agent.undo`
     takes back as one step, and that `agent.undo`, `edit.undo` and `edit.redo` cannot be in a batch (the batch is
     refused and changes nothing).
6. **WadTool and SoundTool**:
   - Their undo contributors add `UndoCommandSet.BeginBatch(title)` as the batch source. WadTool names the step
     "Agent: <title>" for an agent, as it names the step of a run.
   - Neither passes an author, to match the groups of their runs, which pass none.
7. `docs/agents.md`: one sentence under the bridge paragraph says that the three tools offer `run_batch`.

No command ids were added: `run_batch` is a built-in tool of the library, and each command of a batch passes the
allow-list, the mode and the approval as a call of its own. `TombEditorAgentRules.cs` is unchanged.

## Differences from the adoption plan in NOTES-AG-03

- **`BeginRun` still returns `null` when it joins an open run.** The plan asked for a no-op joined handle, so that
  `null` keeps one meaning. That is not needed. The runs of a Tomb Editor batch do not join anything: each one opens
  a run of its own that hands its pushes to the batch. A join happens only when a handler starts another command
  through the host runner, which is not a batch run. The existing test that pins the join to `null` stays.
- **The opt-out fix** applies only inside a batch, through the host's `AsyncLocal` flag. It does not have the agent
  undo command declare anything, and it does not change any run outside a batch. `UserRunActivity.Begin` is a group
  source too, but it returns `null` for an agent run, so it does not hide the opt-out either.
- **WadTool and SoundTool batches pass no author** (the plan said `AgentRunOrigin.AgentAuthor`), to match their run
  groups, which pass none.
- **"Allow for this session"** in a batch question allows every command of the batch for the session, because the
  question listed them all.

## Tests

On Linux, after the full build:

- `TombLib.Workbench.Tests`: all tests ran. 222 passed. Every failure is in
  `Tools/CloudSession/linux-test-baseline.txt` (159 names, WPF).
- New tests, all passing on Linux:
  - `Commands/CommandHostBatchTests` (7). The steps of every source are kept or taken back newest first, under the
    gate. A runner with no source offers no batch. A refusal after a partial revert fails the batch. A source that
    returns `null` refuses the batch whole. A gate that throws runs nothing. An undo in a gated batch is refused,
    while on its own it still runs under its gate.
  - `AgentBridge/AgentBridgeBatchTests` (7), end to end over the pipe with a stock MCP client:
    - `run_batch` is offered only with a batch source.
    - One question lists every command.
    - A refusal runs nothing, and the arguments of each command are shown.
    - "Allow for this session" covers each command; "Allow once" covers that batch only.
    - A preview is marked as one and is taken back.
    - The gate of the batch gets the title and can refuse.
  - `AgentBridge/AgentRunGuardTests.TheGateOfABatchRefusesWhileTheSwitchIsOffOrTheUserIsBusy_AndMarksTheBatchAsTheAgents`.
- `TombLib.Tests` `FullyQualifiedName~Repository` (the hygiene checks): passed.
- `TombEditor.Tests` `EveryEnglishWordOfTheBridgeIsInTheLanguageFile`: passed. It covers the new `TombEditor.Undo` keys,
  and it ran again after the review fix to the `AgentUndoDescription` text. `TombEditorAgentRulesTests` (which
  read the agent definition) fail on Linux at `WindowsBase`, as in the baseline.

Need Windows (they start WPF, or the editor reaches `user32`); they compile on Linux:

- `TombEditor.Tests/Undo/LegacyUndoBridgeBatchTests` (7):
  - A kept batch is one agent step.
  - A revert goes newest first and leaves no step.
  - A user run between two batch runs refuses the revert, and the batch is kept.
  - A later invalid step gives Incomplete; a newest invalid step gives Refused.
  - Undo is refused while a batch is open; no batch opens inside a run or another batch.
  - An agent batch through the command host: kept, failed, holding `agent.undo`, and preview.
- `WadTool.Tests/WadToolAgentSwitchTests.ABatchOfAnAgentIsOneStepNamedForTheAgent_AndABatchThatDoesNotCompleteChangesNothing`.
- `SoundTool.Tests/SoundToolAgentBridgeTests.ABatchOfAnAgentIsOneUndoStep_AndAPreviewLeavesNothing`, over the pipe.
- The rest of `TombEditor.Tests`, `WadTool.Tests` and `SoundTool.Tests`, to check that nothing else moved (for
  example `AgentUndoTests`, `LegacyUndoBridgeTests`, `WadToolUndoTests` and `SoundToolUndoTests`).

## What to check by hand on Windows

- In each tool, turn on "Let AI agents work in <tool>" with the mode "Ask before every edit". Have an MCP client
  call `run_batch` with two or three edits.
  - One message box should list them, with arguments, and with the preview line when `preview` is true.
  - Edit > Undo should then show one step "Agent: <title>". In SoundTool the step is the title alone, with no
    "Agent:" prefix.
- In the same batch, add a command that fails, such as a wrong room or object id.
  - The answer should name that command.
  - The level or wad should be unchanged, with no new undo or redo entry.
- In Tomb Editor, click in the 3D view while a long batch runs (for example 50 `sectors.*` edits).
  - The click must be its own undo step.
  - A failing batch should then answer that it was not taken back, and the batch should stay as one step.
- While a batch runs, the status indicator should show the batch title between commands and each command's title
  while that command runs.
- Check how a 100-command question reads in the message box, which shows 20 lines and "... and N more."

## Not verified

- None of the WPF paths ran here: the message box, the WPF dispatcher between batch runs, the real Tomb Editor
  commands inside a batch, or a nested dispatcher frame (a command that opens a dialog inside a batch would wait for
  the user, and the agent rules keep interactive commands out).
- Tomb Editor commands that change state through a channel the undo history does not hold are not taken back by a
  revert or a preview, as the library documents. Examples are saving, the clipboard, a compile, or settings files.
  `level.save` and `level.compile` stay off by default as before. An agent that puts them in a preview gets them run.

## Left out

- A batch-level event (the library has none) and an "Allow all" button wording that is specific to batches.
- SoundTool has no agent run gate, so its batches are not marked as the agent's. Its runs are not marked either; that
  is a separate change.

## Library candidates (IDEKit)

- **A run that keeps no step, seen through a gate.** A host that puts a gate in front of `BeginUndoGroup` returns a
  handle even when no history opened a group, so the runner cannot tell that the command keeps no step. Two possible
  APIs: `CommandDescriptor.KeepsNoUndoStep` (declared by `UndoCommandSet` for its two commands, and readable by a
  host), or a `BeginRunGate` option that the runner keeps apart from `BeginUndoGroup`, so `null` from the group
  alone means "opts out". This is general: any host that marks the author of a run through the same hook hits it. The
  suite would drop the `AsyncLocal` flag and the batch branch of `CommandHost.OpenGatedGroups`. The proposal adds or
  reshapes runner options.
- **One approval for a batch.** The MCP bridge asks the host once for each distinct (id, arguments) entry of a
  batch. A host that shows the whole batch in one question has to remember its answer by the batch reference.
  Proposal: a batch-level callback (`CommandMcpServerOptions.ApproveBatchAsync(CommandBatchRequest, ...)`) that the
  bridge calls once before the per-entry checks. Its answer would cover every entry: allow once for this batch, or
  allow its commands for the session. This is general: any host with a prompt wants one question per batch. The suite
  would drop `_batchApprovals` in `AgentBridgeHost.AskAsync` and move the batch question there. The proposal changes
  how `CommandMcpApprovalRequest.Batch` is used.
