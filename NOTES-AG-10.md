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
- `TombEditor/Agent/TombEditorAgentDefinition.cs`: the instructions given to the agent and the permission set
  (`edit.undo` and `edit.redo` start off; everything else of the list is recommended).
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
- `edit.undo` / `edit.redo` are on the list but off by default: they play any step, so only Full control should turn
  them on.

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

Need Windows (they build the editor on a WPF thread and fail on Linux for want of `WindowsBase`, like the rest of
`TombEditor.Tests`):
- `Tests/TombEditor.Tests/Undo/AgentUndoTests.cs` (new): agent steps record the agent and `agent.undo` stops at the
  user's step; a user step on top refuses at once while a user undo still plays any step; the step count and its range.
- `Tests/TombEditor.Tests/Composition/NavigationCommandTests.cs` (new): focus on an area selects room and sectors,
  raises one `FocusViewEvent` equal to `ViewFocus.OfArea` and makes no undo step; focus on an object; room and object
  together refused.
- `TombEditorAgentRulesTests`: the history/view ids are excluded from the strict runs; new test that `edit.undo` and
  `edit.redo` start off and every other id is recommended.
- `Composition/Goldens/AgentCommands.txt`: the blocks of the four new ids were appended with a scratch tool that calls
  `CommandDescriptor.Create` with the same types as the contributors. `TE_UPDATE_GOLDENS=1` could not run here.

## Check on Windows

1. Run `Tests/TombEditor.Tests` (especially the tests above, `LegacyUndoBridgeTests`, `TombEditorUndoContributor`
   tests and the golden test). If the golden fails, regenerate with `TE_UPDATE_GOLDENS=1` and review the diff.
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

## Left out / not verified

- The bindings of the Tools menu use `AgentSwitchViewModel` as it is; the mode work running in parallel may rename them.
- Full control turning on the off-by-default `edit.undo`/`edit.redo` depends on the mode work letting listed but
  switched-off commands run.
- WadTool keeps its own `WadToolRunActivity`, gate, prompt and run origin; they are near copies of the shared
  `UserRunActivity`, `AgentRunGuard` and `AgentRunOrigin` and can move to them later.
- A dialog opened by a gesture is seen only through `ComponentDispatcher.IsThreadModal`; a modeless tool window does not
  block the agent.
- Nothing ran in the real app; camera animation and UI layout are unchecked.

## Library candidates (IDEKit)

None needed: undo authors (`UndoIfAuthorAsync`, `NextUndoAuthor`, `CountNewestUndoStepsBy`) are already in the Toolkit
undo library and were used as they are.
