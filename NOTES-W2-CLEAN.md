# W2-CLEAN: wave 2 cleanup

Branch `agents/W2-CLEAN`, cut from `a0cdf22c`. Built and tested on Linux only; the full solution builds with 0 errors.
No agent command was added or changed (no new ids, no allow-list or golden change).

## What was built

### One SurfaceShape (AG-12 and AG-13)

- Move commit: `TombLib/TombLib/LevelData/Analysis/Spatial/SurfaceShape.cs` moved to
  `TombLib/TombLib/LevelData/Analysis/SurfaceShape.cs` (namespace `TombLib.LevelData.Analysis`), its tests to
  `Tests/TombLib.Tests/LevelData/Analysis/SurfaceShapeTests.cs`. The commit holds the moves and their namespace
  lines (and the tests' `using TombLib.LevelData.Analysis;`), nothing else; TombLib.Tests builds at that commit. The
  spatial code needs no `using`: its namespace is a child of the new one.
- Edit commit: the static `TextViews/SurfaceShape` is deleted. The text views use the shared record:
  - `SurfaceShape.FlatPartHeight` (new property): the height of the flat triangle of a diagonal split, the corner
    opposite the named one; without a split, the corner of the lower X and Z (as the old text-view helper did).
    `HeightAt` uses it too.
  - The height cell of the map (`h`, `a>b`, `a<b`, `a^b`, `avb`, `a~b`) is `ClickText.HeightCell(SurfaceShape)`; it is
    text formatting, so it stays in `TextViews`.
  - `RoomTextMap` and `RoomTextSection` call `SurfaceShape.Of(...)` and the members above.
- The two readers were not the same on one line: the diagonal of a diagonal step, a vertical face with two heights.
  The spatial reader gives a point on it to the triangle of the higher Z (`v >= u`, `u + v >= 1`, as `IsOnSideOf`
  does), so for a step at the corner XpZn or XnZn it reads the flat triangle there; the text-view reader always read
  the step. The section samples the middle of the sector, which lies on that diagonal, so the difference shows in a
  section (a step whose diagonal corners are lower than the flat triangle). To keep both outputs unchanged,
  `HeightAt(u, v, diagonalOnStep = false)` takes a flag, and the section passes `true`. Off the diagonal the two
  readers give the same triangle; on it both planes of the step agree, so the order of the float operations does not
  matter for the samples the section uses (multiples of 0.25 and integer heights, exact in float).
- Tests (TombLib.Tests, run on Linux):
  - `SurfaceShapeTests.APointOnTheDiagonalOfADiagonalStepIsReadOnTheStepWhenAsked_AndOtherwiseOnTheTriangleOfTheHigherZ`:
    pins both readings at all four corners and `FlatPartHeight`.
  - `RoomTextSectionTests.ACutThroughTheMiddleOfADiagonalStepReadsTheStepWhereItCrossesTheDiagonal`: a section along
    X and along Z through an XpZn step that reaches down to 0 on its diagonal beside a flat triangle 3 clicks high.
    It fails with `diagonalOnStep: false` (checked), and it is what the old text-view reader drew (the old code read
    `v <= u` / `u + v <= 1` on the step side). No earlier test covered this line.

### WadTool on the shared agent run guard

- Deleted `WadTool/Agent/WadToolAgentGate.cs` (and its `AgentRunRefusedException`), `WadToolAgentPrompt.cs`,
  `WadToolRunActivity.cs` and `WadTool/Commands/WadToolRunOrigin.cs`.
- `WadToolServiceCollectionExtensions.AddAgent` registers `UserRunActivity` and an `AgentRunGuard` (texts
  `~WadToolCommands.AgentClosed` and `~WadToolCommands.AgentBusy`, no extra busy check), wraps the approval prompt with
  `guard.Wrap(inner)` and passes `BeginRun = guard.Begin`. `IsOpenFor = agentSwitch.IsOpenBeforeGate` and
  `RunsWithoutAsking` were already there.
- `WadToolUndoContributor`, `WadToolShell`, `Program` and the doc of `WadHistory.IsRecording` use `UserRunActivity` and
  `AgentRunOrigin`.
- Behavior that changes: the gate and the question check `AgentToolSwitch.IsOpenFor(commandId)` instead of
  `IsAllowed()`, so a command that only Full control reaches is closed in the other modes, as in Tomb Editor; the
  refusal type is `AgentCallRefusedException`; the refusal text is the new key `AgentClosed` ("Agent access is off,
  the settings cannot be read, or the command runs only in Full control and the mode of WadTool is another. Nothing
  was changed."), replacing `AgentSwitchedOff`. WadTool lists no Full-control-only command, so for every command
  WadTool lists, `IsOpenFor` is open exactly when `IsAllowed` was.
- Behavior kept: the busy refusal and its text, the wait for the user before the question, the check after the wait
  and after a yes, a Deny passed through, the "Agent:" label of agent steps (`AgentRunOrigin.IsAgentRun`), the user
  scopes of the close question and of the loads at startup. The guard's `isUserBusy` is left out, so a modal dialog
  that no run counts does not refuse an agent in WadTool (it did not before either).

### Notes brought up to date

- `NOTES-AG-04.md` and `NOTES-AG-10.md`: the stale lines are rewritten and each has a "Changed by the merge" section:
  the Full-control-only commands (`FromCatalog`'s fourth list, `IsFullControlOnly`, `IsReachable`, `IsOpenFor`,
  `IsOpenBeforeGate`, the Auto list without them, `edit.undo`/`edit.redo` on `TombEditorAgentRules.FullControlOnly`),
  the key `TombEditor.Agent.SwitchedOff` now `Agent.Closed` (`closedText`), the per-command `IsOpenFor` of SoundTool,
  the Studio and TombIDE, the level backup of AG-09 in `BeginRun`, and the WadTool move above.
- `NOTES-AG-12.md` and `NOTES-AG-13.md`: a "Changed by W2-CLEAN" line each where they name `SurfaceShape`, pointing to
  `TombLib.LevelData.Analysis.SurfaceShape` and `ClickText.HeightCell`.

## Review fixes

- The move commit held only the renames, and the namespaces changed in the edit commit. The two commits are rebuilt:
  the move commit now holds the moves with their namespace and `using` lines, the edit commit only the content
  changes. The tree at the tip is the same as before.
- `NOTES-AG-12.md` and `NOTES-AG-13.md` are brought up to date (above).
- Not changed: the `diagonalOnStep` flag of `HeightAt`. The review agrees it is correct and needs nothing for this
  item; it can go once one reading of a step's diagonal is chosen (see the last point below).

## Tests

Run on Linux (`Tools/CloudSession/run-tests-linux.sh`):

- TombLib.Tests: `LevelData.Analysis` (Spatial, TextViews, SurfaceShape), the architecture and repository hygiene tests:
  all pass. Whole project: no failure outside `Tools/CloudSession/linux-test-baseline.txt`.
- TombLib.Workbench.Tests: `UserRunActivityTests` (new, 2 tests: nested scopes and the wait, an agent run not
  counted, a scope that ends once) and `AgentRunGuardTests` pass. Whole project: no failure outside the baseline.
- WadTool.Tests: no failure outside the baseline.

Need Windows (WPF; they fail on Linux like the rest of their files):

- `Tests/WadTool.Tests/WadToolAgentSwitchTests.cs`: the gate and question tests now use `AgentRunGuard` and
  `AgentCallRefusedException`; `TheBridgeOfTheHostAsksThroughTheChecksOfTheGuardAndTheRegisteredPrompt` (renamed in the
  baseline) asks through the prompt of the bridge and checks that the registered prompt answers and that the guard
  refuses once the file says off, instead of reading private field names. The nested-scope test moved to
  TombLib.Workbench.Tests.
- `WadToolAgentBridgeTests.AnAgentRunIsRefusedWhileTheUserRunsACommandOfTheirOwn_AndWorksAfterwards`,
  `WadToolUndoTests` (the agent label through `AgentRunOrigin`) and `WadToolCommandTests` (the key list of the command
  file: `AgentClosed`).

## Check on Windows

1. Run `Tests/WadTool.Tests` (above all `WadToolAgentSwitchTests`, `WadToolAgentBridgeTests`, `WadToolUndoTests`,
   `WadToolCommandTests`) and `Tests/TombLib.Workbench.Tests`.
2. WadTool with an agent connected: an edit runs (Auto) and shows "Agent: ..." in the Edit menu; while the user runs a
   command or has an editor open the agent is refused with the busy text; with the switch turned off in another
   window, the next action is refused with the new closed text; the approval box never shows over a dialog of the user.

## Not verified / left out

- Nothing ran in the real WadTool.
- WadTool lists no command that only Full control reaches. docs/agents.md says that in Full control an agent can undo
  and redo the user's steps; for WadTool that would be `edit.undo` and `edit.redo` (the Toolkit's `UndoCommandSet`) on a
  `WadToolAgentRules.FullControlOnly` list passed to `FromCatalog` and the rule, as Tomb Editor does. It changes what an
  agent can reach, and WadTool's steps record no author yet (`UndoTracker.BeginGroup(title)`; the Toolkit has
  `BeginGroup(title, author)`), so the answer would not say whose step was undone. Left for a decision.
- WadTool does not pass `ComponentDispatcher.IsThreadModal` as `isUserBusy`, unlike Tomb Editor: its dialogs and
  editors open inside command runs, which the activity counts. Adding it would refuse an agent during any modal box.
- Should one reading of the diagonal of a step win in both places, the flag can go: the section could read both
  heights there (it draws a vertical face), or the spatial queries could read the step. That is a behavior change and
  was not made.
