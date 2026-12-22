# AG-04 Agent modes: notes

## What was built

The "Turning it on" control of docs/agents.md, built once in the shared agent code and hosted by every tool.
Merged in wave 2 before Tomb Editor's bridge (AG-10), whose merge changed the shared mode code. "Changed by the merge"
below says what that merge and the wave 2 cleanup (W2-CLEAN) changed; the rest of these notes describes the code as merged.

Model (TombLib.Workbench/AgentBridge):

- `AgentMode` (new): `Auto` (default once the switch is on), `AskBeforeEveryEdit`, `FullControl`.
- `AgentToolSettings` is now `Enabled`, `Mode` and `AutoChoices` (the per-command choices of
  "Customize what Auto allows"). The old per-command allow list is gone.
- `AgentPermissionSet` builds one `Rule` holding every listed command and every command that
  only Full control reaches (`FromCatalog(catalog, commandIds, offByDefault, fullControlOnly)`,
  `AgentPermission.IsFullControlOnly`). `IsReachable(settings, commandId)` says whether an
  agent may see and call a command: the switch is on and, for a Full-control-only command, the
  mode is Full control. `RunsWithoutAsking(settings, commandId)` decides which calls ask:
  nothing out of reach runs, queries never ask, Full control asks about nothing (off-by-default
  commands included), Ask before every edit asks about every action, Auto runs the actions it
  allows (recommendation or the user's choice; never a Full-control-only command) and asks
  about the rest.
- `AgentToolSwitch` now owns the lazy permission set (its constructor takes the factory) and
  has `RunsWithoutAsking(CommandDescriptor)` and `IsOpenFor(commandId)`, which need both the
  cached settings and a fresh read of the file to agree (fail closed, as `IsAllowed` does), and
  `IsOpenBeforeGate(CommandDescriptor)` for a tool whose run gate refuses closed actions: it
  reads the file for queries and Full-control-only commands and leaves other actions to the
  gate.
- `AgentBridgeOptions.IsOpenFor` is per command in every tool: SoundTool, the Scripting Studio
  and TombIDE's projects pass `descriptor => agentSwitch.IsOpenFor(descriptor.Id)`; Tomb Editor
  and WadTool, which run their actions through the shared `AgentRunGuard`, pass
  `agentSwitch.IsOpenBeforeGate`.
- `AgentBridgeOptions.IsAutoMode` is replaced by `RunsWithoutAsking`
  (`Func<CommandDescriptor, bool>`); `AgentBridgeHost` reads it at every call.
- `SuiteAgentSettingsStore` writes `"mode": "auto" | "askBeforeEveryEdit" | "fullControl"` and
  `"autoChoices"`. A missing mode reads as Auto; an unknown mode reads as Ask before every edit
  (the safe side). All migration of earlier settings files was removed (no users yet), together
  with `ReadEarlierAgentSwitch` of WadTool and SoundTool and the earlier-file code of the Studio.

UI (TombLib.Workbench.Wpf.Hosting/AgentBridge):

- `AgentToolOptionsView` / `AgentToolOptionsViewModel` rewritten: switch "Let AI agents work in
  <tool>" (off by default), then the three radio choices with a one-line hint each, disabled
  while the switch is off; then a collapsed "Advanced" disclosure holding
  `AgentPermissionsView` ("Customize what Auto allows": one check box per action with
  Recommended / Asks by default, and "Use recommended"). Full-control-only commands are not
  listed there.
- `AgentSetupView` (new): the one "Copy agent setup" button with its message.
- `AgentSuiteView` (TombIDE AI agents page): one `AgentToolOptionsView` per tool and one
  Copy agent setup. The old column table is gone.
- `AgentStatusIndicator` / `AgentStatusViewModel`: text names the mode, tooltip explains it,
  Full control is SemiBold in `Brush_Text_Warning`. Stop is unchanged in place; Stop now sets
  the mode to Ask before every edit (it used to turn auto mode off).
- `AgentToolController` sets `bridge.AllowRule = Permissions.Rule` once at start; its
  constructor no longer takes the permission factory.
- WadTool, SoundTool and Tomb Editor Options host `AgentToolOptionsView` + `AgentSetupView`.
  Approval prompts are unchanged message boxes.
- Texts in TombLib.json (sections AgentToolOptions, AgentPermissions, AgentSetup, AgentSuite,
  AgentStatus). Every key the XAML and view models ask for was checked by script to resolve.
- Agent instructions of every tool now say that, depending on the mode, an edit may ask first.

Composition of WadTool, SoundTool, Tomb Editor, the Scripting Studio and TombIDE follow the new
constructors and pass `RunsWithoutAsking = agentSwitch.RunsWithoutAsking`.

## Tests

Run on Linux (Tools/CloudSession/run-tests-linux.sh), all pass:

- TombLib.Workbench.Tests: SuiteAgentSettingsTests (mode by name, mode decides, switch reads
  fresh), AgentBridgeHostTests mode test, AgentToolOptionsViewModelTests (new, 2 tests).
  Whole project: the 160 failures are exactly the baseline (WPF / Windows-only tests).
- WadTool.Tests, SoundTool.Tests, TombIDE.Tests: no failure outside the baseline.

Need Windows (WPF):

- WadTool.Tests WadToolAgentSwitchTests (renamed Stop test:
  TheStopOfTheStatusAsksBeforeEveryEditFromNowOnAndListensAgain_...) and WadToolAgentBridgeTests.
- SoundTool.Tests SoundToolAgentBridgeTests.
- TombIDE.ScriptingStudio.Tests Agent/AgentBridgeTests (reworked: mode tests, reset to Auto,
  rule lists every command). Not in the Linux baseline; all fail on Linux for WindowsBase.
- TombLib.Workbench.Tests approval prompt and palette tests (baseline failures on Linux).
- DarkUI.WPF.Tests spacing ratchet / host scans and the localization key tests over the
  changed XAML (AgentToolOptionsView, AgentPermissionsView, AgentSetupView, AgentSuiteView,
  AgentStatusIndicator, both Options windows).

Tools/CloudSession/linux-test-baseline.txt: the renamed Stop test and the removed
earlier-version test of WadTool were updated.

## Review fixes

- WadToolAgentBridgeTests (AnAgentReachesTheListedCommandsOnly_...) and
  SoundToolAgentBridgeTests (AnAgentSeesTheQueriesAndTheActions_...) still expected a
  question before the first run of an undoable edit, which only held while auto mode
  defaulted to off. They now test the default mode: the switch was just turned on, so the
  mode is Auto, the undoable edit (lighting.toVertexColors, sound.create) runs with no
  question, and an off-by-default action (wad.save to a temporary path, file.clearRecent)
  is asked about once and, refused, runs nothing (no file written, no undo step).
- TombIDE.ScriptingStudio.Tests Agent/AgentBridgeTests used editor.getContext, a query
  (queries never ask), as the edit in three tests. The reset test, the mode test
  (Ask / Auto / Auto with the choice off / Full control) and the "asked first" test now use
  editor.goTo (an action Auto runs by default) on the active Script.txt. The "asked first"
  test also checks that editor.getContext asks nothing under Ask before every edit.
- Nit: the status text names the mode "Ask before every edit" like the radio label.
- Nit: the XML doc of the file's tool document says that an unknown mode name is replaced
  by the next write of the tool. Keeping the raw name was rejected on purpose: Stop writes
  Ask before every edit, and keeping a newer version's name there could leave a mode that
  runs more without a question.
- The remarks of WadToolAgentRules, SoundToolAgentRules, AgentAllowRule,
  IAgentApprovalPrompt and AgentBridgeHost no longer say that every first run asks; the
  mode decides.
- After the fixes, on Linux: TombLib.Workbench.Tests filtered to SuiteAgentSettings,
  AgentToolOptionsViewModel, AgentBridgeHostTests and AgentStatus: 35 pass, 1 fails
  (TheSetupTextNamesTheExecutable..., in the baseline). The three fixed test files need
  Windows (WPF) and are not run here.

## What to check on Windows (UI)

- WadTool and SoundTool Options, AI agents page: switch off by default; turning it on picks
  Auto; radio choices disabled while off; Advanced collapsed, opens to the Auto list; Use
  recommended; Copy agent setup; Apply / Cancel / Reset.
- TombIDE Settings, AI agents page: one block per tool, one Copy agent setup, search finds the
  page by "auto", "full control" etc.
- Status indicator in each tool: text per mode, Full control in the warning color, Stop moves
  to Ask before every edit and the Options page shows it.
- With an agent connected: Auto runs undoable edits without a box and asks about save/delete;
  Ask before every edit asks about every edit; Full control asks about nothing. In Tomb Editor,
  `edit.undo` and `edit.redo` show up (in the tool list of the agent) only in Full control.
- Tomb Editor Options, AI agents page: the same control; the Auto list has no undo or redo.

## Left out

- The tool-specific extras slot under Advanced: no tool has extras yet. Add a content slot
  in AgentToolOptionsView when the first tool needs one.
- docs/agents.md was not edited (the coordinator described the modes there after the merge).

## Changed by the merge

- Tomb Editor's bridge (AG-10) adapted to this API at the merge: the switch builds its
  permissions, the controller no longer takes them, and the bridge passes `RunsWithoutAsking`.
- Undo and redo of any step are not off-by-default commands that Auto asks about, as planned
  here, but commands that only Full control reaches: the merge added the fourth list of
  `AgentPermissionSet.FromCatalog`, `AgentPermission.IsFullControlOnly`,
  `AgentPermissionSet.IsReachable`, `AgentToolSwitch.IsOpenFor` and `IsOpenBeforeGate`, and the
  options view leaves such commands out of the Auto list (see "What was built"). The docs of
  `AgentMode`, `AgentPermission` and `AgentPermissionSet` say so; off-by-default now means the
  commands that write files or cannot be undone.
- `AgentBridgeOptions.IsOpenFor` of SoundTool, the Scripting Studio and TombIDE's projects
  went from the bare switch to `IsOpenFor(descriptor.Id)`.
- The shared run guard of AG-10 refuses with a "closed" text (switch off, file unreadable, or
  a Full-control-only command outside Full control): Tomb Editor's key is `Agent.Closed`
  (it was `Agent.SwitchedOff` on the AG-10 branch).
- W2-CLEAN: WadTool dropped its own gate, prompt, run activity and run origin for the shared
  `AgentRunGuard`, `UserRunActivity` and `AgentRunOrigin`, so its gate and question check
  `IsOpenFor` of the command; its refusal key `WadToolCommands.AgentSwitchedOff` is now
  `AgentClosed`. WadTool lists no Full-control-only command. In WadToolAgentSwitchTests the
  bridge test is now TheBridgeOfTheHostAsksThroughTheChecksOfTheGuardAndTheRegisteredPrompt,
  and the nested-scope test moved to TombLib.Workbench.Tests (UserRunActivityTests).
