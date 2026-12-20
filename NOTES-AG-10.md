# AG-10: start the bridge in Tomb Editor

Branch `agents/AG-10`, cut from `c2e46149`. Built and compiled on Linux only; the full solution builds with 0 errors.

## What was built

### The bridge

Tomb Editor now runs the MCP bridge the way WadTool and SoundTool do, and the allow-list in
`TombEditor/Agent/TombEditorAgentRules.cs` is live. Everything uses the shared AG-01 pieces (`AgentToolController`,
`AgentTools.TombEditor`, the shared options view); there is no settings code of Tomb Editor's own and no mode logic.

- `TombLib/TombLib.Workbench/AgentBridge/AgentTool.cs`: Tomb Editor is now available, so its switch and setup show.
- `TombEditor/Composition/TombEditorAgentServiceCollectionExtensions.cs` (`AddTombEditorAgent`): the switch, the suite
  settings store, the run guard, `AgentBridgeHost` (approval prompt wrapped by the guard, `BeginRun`, `IsOpenFor`
  answers queries from the switch, auto mode from the switch), `AgentBridgeUserRequest`, `AgentToolController`, the
  session and the view models of the switch and status indicator. Called from `AddTombEditor`, which takes an optional
  `agentSettingsFile` (defaults to `SuiteUserData.AgentSettingsFile`).
- `TombEditor/Agent/TombEditorAgentDefinition.cs`: the instructions given to the agent and the permission set (every
  listed command is recommended).
- `TombEditor/Agent/TombEditorAgentRelay.cs` and `Program.cs`: `TombEditor.exe --mcp-relay` runs the relay. The
  single-instance mutex is now created after the relay check, so the relay never takes it.
- `TombEditor/Agent/TombEditorAgentStartup.cs`: starts the controller once the main window has rendered, watches the
  settings file, tells the controller when the window is activated and stops the bridge when the window closes.
- `MainWindow.xaml(.cs)`: the status indicator on the menu row; Tools menu items for the switch and "Copy setup".
- Options: a new "AI agents" page (`OptionKind.Agents`) that shows the shared `AgentToolOptionsView`.
- Shared, generic copies of what WadTool has privately, in `TombLib/TombLib.Workbench/AgentBridge/`:
  - `AgentRunOrigin`: marks the async flow of an agent run; `UndoAuthor` is `"agent"` inside it, `"user"` outside.
  - `UserRunActivity`: tracks user command runs so the agent waits for them.
  - `AgentRunGuard` (+ `AgentCallRefusedException`): refuses an agent run while the switch is off or the user is busy
    (a modal dialog, `ComponentDispatcher.IsThreadModal`), waits for a user run before asking for approval, and checks
    the switch again after the prompt.

### Where an agent session starts

`TombEditor/Agent/TombEditorAgentSession.cs` is the one place: `Started` is raised on the UI thread when the first agent
connects (connected agents go from 0 to more), `Ended` when the last one leaves, and `IsActive` tells which. A backup
before the first agent edit can hook `Started` (it is a singleton in the service provider).

### Undo authors and `agent.undo`

- Every undo step now records its author: `LegacyUndoBridge.BeginRun(title, author)` and `LegacyStepEntry.Author`. A
  run started by the agent is recorded as `"agent"` and titled "Agent: <title>" in the Edit menu; a push outside any run
  takes the author of the flow it came from. The bridge exposes `UndoIfAuthorAsync`, `NextUndoAuthor` and
  `CountNewestUndoStepsBy` on top of the Toolkit undo library.
- `agent.undo` (`TombEditorUndoContributor`, arguments in `TombEditor/Commands/AgentUndoArguments.cs`): takes back up
  to `steps` (1 to 100) of the agent's own newest steps, newest first, and stops at the first step that is the user's.
  When the newest step is the user's it is refused with "The next step is not yours". It answers the steps undone, why
  it stopped, how many agent steps are left and the next step. Recommended.
- `edit.undo` / `edit.redo` stay off the allow-list (withheld in `TombEditorAgentRules`, pinned by
  `TombEditorAgentRulesTests`): they play any step, the user's included, so only Full control may reach them. They now
  carry a description for the model (`Undo.EditUndoDescription` / `EditRedoDescription`) and answer the author of the
  step and the blocking fields, as the Toolkit's own undo commands do.

### `view.focus`

- `TombEditor.Core/Navigation/ViewFocus.cs`: renderer-independent target and distance for a room, an area of a room
  or an object (an object by position, a sector-based object by its area). `Panel3DCamera.ResetCamera` now uses the same
  numbers, so resetting the camera did not change.
- `TombEditor/Commands/Navigation/` (new group, claims no legacy command): `view.focus` takes `room` (with an optional
  `area`) or `object` and selects the room, the sectors or the object, then raises `FocusViewEvent`. `Panel3D` moves the
  camera (animated when "animate camera on relocation" is on; left alone during a camera preview). It records no undo
  step. Recommended.

English texts in `TombLib/TombLib.WPF/Resources/Localization/EN/TombEditor.json` (Undo, Commands.Navigation, Agent,
Options).

## Tests

Run on Linux:
- `Tests/TombLib.Workbench.Tests/AgentBridge/AgentRunGuardTests.cs` (new, 3 tests) with the shared settings tests:
  12 passed.
- `Tests/TombEditor.Core.Tests/Navigation/ViewFocusTests.cs` (new, 2 tests): passed.
- `LegacyUndoBridgeTests.EveryEnglishWordOfTheBridgeIsInTheLanguageFile` (covers the new Undo texts): passed.
- `RepositoryHygieneTests` (TombLib.Tests, checks the comments): passed.

Need Windows (they build the editor on a WPF thread and fail on Linux for want of `WindowsBase`, like the rest of
`TombEditor.Tests`):
- `Tests/TombEditor.Tests/Undo/AgentUndoTests.cs` (new): agent steps record the agent and `agent.undo` stops at the
  user's step; a user step on top refuses at once while a user undo still plays any step; the step count and its range.
- `Tests/TombEditor.Tests/Composition/NavigationCommandTests.cs` (new): focus on an area selects room and sectors,
  raises one `FocusViewEvent` equal to `ViewFocus.OfArea` and makes no undo step; focus on an object; room and object
  together refused.
- `TombEditorAgentRulesTests`: `agent.undo` and `view.focus` are left out of the strict runs (they have tests of their
  own); `edit.undo` and `edit.redo` are withheld with their reasons; new test that every listed command can be allowed
  and is recommended.
- `LegacyCommandContributorTests.TheCatalogHoldsOneUniqueIdForEveryLegacyCommand_AndTheIdsAreTheNamesOfTheGoldenCatalog`:
  now leaves all three commands of the undo contributor (`edit.undo`, `edit.redo`, `agent.undo`) out of the legacy ids.
- `Composition/Goldens/AgentCommands.txt`: the blocks of the two new listed ids (`agent.undo`, `view.focus`) were
  appended with a scratch tool that calls `CommandDescriptor.Create` with the same types as the contributors.
  `TE_UPDATE_GOLDENS=1` could not run here.

## Check on Windows

1. Run `Tests/TombEditor.Tests` (especially the tests above, `LegacyCommandContributorTests`, `LegacyUndoBridgeTests`,
   `UndoBridgeHostTests` and the golden test). If the golden fails, regenerate with `TE_UPDATE_GOLDENS=1` and review the diff.
2. Options: the "AI agents" page shows the shared view; changes apply and survive a restart; Reset to defaults.
3. Tools menu: the switch turns the bridge on and off; "Copy setup" copies a working MCP setup; the status indicator
   shows connected agents.
4. Connect an agent through `TombEditor.exe --mcp-relay` while Tomb Editor runs: the approval prompt shows for
   actions, auto mode skips it, a call is refused while a modal dialog is open, and with the switch off.
5. Make an edit through the agent: the Edit menu shows "Agent: ..."; `agent.undo` takes it back; with a user edit on
   top it is refused; Ctrl+Z still undoes everything.
6. `view.focus` on a room, an area and an object: the selection and the 3D camera move there (animated or not per
   the option); the 2D map keeps working. Reset camera still frames the room as before.
7. Start a second Tomb Editor: the single-instance check still works now that the mutex is taken later.

## Review fixes

- `LegacyCommandContributorTests` would have failed on Windows: `agent.undo` is a command of the undo contributor, not
  a core of a group, so it was counted as a legacy id. The test now leaves out all three commands of the undo
  contributor.
- `edit.undo` and `edit.redo` are back off the allow-list, as the item says (outside Full control an agent never takes
  back the user's work); the per-command list therefore cannot switch them on. `OffByDefault` is gone, the instructions
  no longer name the two commands, and their golden blocks are removed.
- `edit.undo` and `edit.redo` now have a description for the model and answer the author of the step. Field
  descriptions of their answer are a library proposal (below).
- Nits: the indentation of the new Undo keys in the language file, a blank line in `LegacyUndoBridge.ExecuteAsync`,
  and the remark in `TombEditorAgentRules` about the commands of the history and the view. The WadTool copies of the
  run guard pieces stay (see below); `docs/agents.md` is left to the coordinator (see "For the coordinator").

## Left out / not verified

- The bindings of the Tools menu use `AgentSwitchViewModel` as it is; the mode work running in parallel may rename them.
- The item lets an agent undo and redo any step in Full control. Full control does not exist yet, so `edit.undo` and
  `edit.redo` stay off the allow-list for now. The mode work needs a way to list commands that only Full control
  reaches (a list beside `TombEditorAgentRules.CommandIds`, hidden from the per-command list in the other modes) and
  then adds these two ids to it.
- WadTool keeps its own `WadToolRunActivity`, gate, prompt and run origin; they are near copies of the shared
  `UserRunActivity`, `AgentRunGuard` and `AgentRunOrigin` and can move to them later.
- A dialog opened by a gesture is seen only through `ComponentDispatcher.IsThreadModal`; a modeless tool window does not
  block the agent.
- Nothing ran in the real app; camera animation and UI layout are unchecked.

## For the coordinator

- The Tomb Editor row of "Where it stands" in `docs/agents.md` is stale once this lands; it was left alone to avoid
  conflicts with the other items of the wave. Suggested text: "starts from the options | about 50 commands (rooms,
  sectors, objects, level queries) plus `agent.undo` (the agent's own newest steps only) and `view.focus`; `edit.undo`
  and `edit.redo` stay off the list".

## Library candidates (IDEKit)

Undo authors (`UndoIfAuthorAsync`, `NextUndoAuthor`, `CountNewestUndoStepsBy`) are already in the Toolkit undo library
and were used as they are.

- **Descriptions on `UndoCommandResult`** (`Nickelony.Toolkit.Undo.Commands`). Its properties (`Outcome`,
  `Description`, `Message`, `Author`, `BlockingDescription`, `BlockingEntryCount`) carry no `[Description]`, so the
  answer schema of `edit.undo`/`edit.redo` that the MCP layer gives an agent has no field descriptions. The API wanted:
  `[property: Description(...)]` on the record's parameters and `[Description]` on its init properties (and on the
  members of `UndoOutcome`, if the schema generator reads them), in plain words for a model ("the name of the step",
  "who made the step", "why it did not apply"). General purpose: any app that exposes the Toolkit's undo commands over
  MCP answers this record. Suite side: nothing to switch; `TombEditorUndoContributor` already answers the record, and
  the golden gains the descriptions when the package moves. Until then the gap matters only once Full control lists
  `edit.undo`/`edit.redo`; the command descriptions are already given.
