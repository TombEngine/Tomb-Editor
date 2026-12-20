# NOTES-AG-01: agent settings and auto mode

Branch `agents/AG-01`, based on `f6d21cad`. The full solution builds on Linux with
0 errors. The only warnings in touched files were there before (CS8602 in
`WadTool/MainWindow.xaml.cs`, CS9113 `scope` in `TombIDE.ScriptingStudio/Settings/OptionsService.cs`).
No test and no WPF window was run: the container is Linux.

## What was built

### One settings file for the suite

- `%AppData%\TombEditor\Shared\AgentSettings.json` (`SuiteUserData.AgentSettingsFile`).
  One entry per tool: `{ "enabled": bool, "autoMode": bool, "commands": { "<id>": bool } }`.
  `commands` keeps only the choices that differ from the recommendation, so a later
  version can change a recommendation for users who never touched it. Unknown
  properties are kept on write (JSON extension data).
- `TombLib.Workbench/AgentBridge/SuiteAgentSettingsStore.cs`: load, fresh read
  (fail closed: an unreadable or newer file reads as "off"), `Update` (merge on the
  latest file, conflict reload and retry once), file watcher (`StartWatching`,
  `Changed`), `MoveInEarlierSettings` (runs once per tool: only when the file has
  no entry for it yet).
- Tools: `AgentTools` = `tombeditor` (entry and switch definition only,
  `IsAvailable = false`), `wadtool`, `soundtool`, `tombide`. The id is also the
  bridge name: `WadToolAgentRules.BridgeName` and `SoundToolAgentRules.BridgeName`
  are `AgentTools.WadToolId` and `AgentTools.SoundToolId`, and `tombide` is
  `AgentBridgeOptions.DefaultName`. `TombEditorAgentRules.BridgeName` is still the
  literal `"tombeditor"` (equal to the id); the Tomb Editor bridge item should make
  it `AgentTools.TombEditorId` (left alone here because the parallel Tomb Editor
  command item edits that file).
- `AgentPermissionSet.FromCatalog(catalog, ids, offByDefault)`: recommended
  permissions. Every listed query and every listed edit that the user reviews or
  can undo is on by default; the ids in `offByDefault` (destructive or file-writing
  commands) start off. Per tool:
  - WadTool: `WadToolAgentDefinition.OffByDefault` is empty today (its command list
    is being extended by the WadTool command item; that item should add its
    file-writing ids there).
  - SoundTool: `file.clearRecent`, `reference.unload` start off
    (`SoundToolAgentDefinition`).
  - TombIDE: `build.start` starts off (`StudioAgentDefinition.OffByDefault`); context, diagnostics, find, open, go to, select,
    reveal and propose change start on.
- Earlier settings move in on first run:
  - WadTool and SoundTool: the raw `agentBridgeEnabled` value of their own settings
    file (`ReadEarlierAgentSwitch`); the property is no longer written.
  - TombIDE: `agent.enabled` and `agent.allow.*` of the per-account
    `AgentBridgeSettings.json` (`StudioAgentDefinition.ReadEarlierSettings`), mapped
    to explicit command choices. The account-routed settings store and
    `AgentSettings` keys were removed from the studio settings.

### Bridge behavior (`AgentBridgeHost`)

- Queries never prompt once the master switch is on.
- Auto mode (opt-in per tool, off by default, `AgentBridgeOptions.IsAutoMode`, read
  at every call): listed actions run without a question.
- Approval prompt has a fourth choice, "Allow all listed commands for this session"
  (`AgentApprovalDecision.AllowAllForSession`); it holds for the connected client
  until an agent connects or leaves, or the bridge starts or stops. The library
  (`Nickelony.Toolkit.Commands.Mcp`) asks one question at a time and calls the
  approval callback of a request only when its turn comes; the host decides it
  then (`DecideWithoutAsking`), so a request queued behind "Allow all" (or behind
  a box while auto mode was turned on) shows no box of its own.
- `ActiveCommandTitle` and `StateChanged` feed the status indicator.

### Shared UI (`TombLib.Workbench.Wpf.Hosting/AgentBridge`)

- `AgentToolController`: starts and stops the bridge of one tool from the switch,
  follows the file, shows a start failure only when the user asked.
  `StopAgentsAsync` (the Stop button of the status indicator) turns auto mode off
  in the file (read fresh, so a change of another window counts), then closes the
  pipe and listens again as a step of the controller's queue, on the UI thread,
  only while the switch is on in this window and in the file. A switch that goes
  off while the pipe closes therefore leaves it closed.
- `AgentToolOptionsView`/`AgentToolOptionsViewModel`: master switch, auto mode,
  permission list with recommended defaults, reset, Copy agent setup. A reset
  drops every stored command choice of the tool (`WithRecommendedCommands`),
  including commands the page does not list; choices made after the reset are
  applied on top.
- `AgentSuiteView`/`AgentSuiteViewModel`: every tool of the suite on one page (the
  TombIDE AI agents page). Its reset also drops the command choices of the tools
  that this process does not run.
- `AgentStatusIndicator`/`AgentStatusViewModel`: shows a connected agent, auto mode
  and the running command, with a Stop button.
- `AgentSwitchViewModel`: master switch and Copy agent setup for a menu.
- `AgentSetupClipboard`/`AgentSuiteSetup`: one Copy agent setup text for the whole
  suite (Claude Code/Cursor JSON, VS Code `.vscode/mcp.json`, Codex TOML, Claude
  Code terminal commands) naming every available tool.
- Texts in `TombLib.WPF/Resources/Localization/EN/TombLib.json` (sections `Agent`,
  `AgentToolOptions`, `AgentPermissions`, `AgentSuite`, `AgentStatus`,
  `AgentSwitch`).

### Per tool

- WadTool: Options, "AI agents" tab; Tools menu: "Allow AI agents to use WadTool"
  (check item) and "Copy agent setup"; status indicator at the right of the menu bar.
- SoundTool: Options, "AI agents" page; Tools menu switch and Copy agent setup;
  status indicator in the status bar.
- TombIDE: Options, "AI agents" page (whole suite, Order 91); menu commands
  `agent.toggle` (new, check item, Preferences group) and `agent.copySetup`
  (now copies the setup of the whole suite); status bar segment `agent.status`
  (right zone).
- Tomb Editor: only its entry in the suite file and its `AgentTools.TombEditor`
  definition (shown disabled on the suite page).

## Tests changed or added (compile only, not run)

- `Tests/TombLib.Workbench.Tests/AgentBridge/SuiteAgentSettingsTests.cs` (new),
  `AgentBridgeHostTests.cs` (a request queued behind "Allow all" shows no box; a
  stop and start drop the approvals), `AgentApprovalPromptTests.cs`.
- `Tests/WadTool.Tests`: `WadToolAgentSwitchTests.cs` (rewritten; includes the Stop
  of the status: auto mode off, listens again, stays closed when the file says off),
  `WadToolAgentBridgeTests.cs`, `WadToolTestHost.cs`, `TestDoubles.cs`.
- `Tests/SoundTool.Tests`: `SoundToolAgentBridgeTests.cs`, `SoundToolSettingsTests.cs`,
  `OptionsThemeTests.cs`, `SoundToolTestHost.cs`, `TestDoubles.cs`.
- `Tests/TombIDE.ScriptingStudio.Tests`: `Agent/AgentBridgeTests.cs` (includes the
  reset of the AI agents page for every tool),
  `Composition/SettingsSliceTests.cs`, `Hosting/TwoRunningStudiosTests.cs`,
  `Localization/LiteralKeysTests.cs`, harness files; `AgentAccountSettingsTests.cs`
  removed (the account-routed store is gone).

## Check by hand on Windows

1. Run `TombLib.Workbench.Tests`, `WadTool.Tests`, `SoundTool.Tests`,
   `TombIDE.ScriptingStudio.Tests` and `DarkUI.WPF.Tests` (including the
   localization key, menu access key and context menu icon tests).
2. Spacing ratchet: `SoundTool/Views/OptionsWindow.xaml` lost its one exemption
   (count 1 -> 0). The scan of the ratchet (`SpacingScan`, pure XML) was run here in
   a console against the baseline: no count goes up, including the new agent
   views. The baseline in `Goldens/spacing-ratchet.json` can be lowered with
   `SPACING_RATCHET_UPDATE=1` (not edited by hand here).
3. Open each tool:
   - Options, AI agents: switch, auto mode, permission list, reset, Copy agent setup.
   - Tools menu (WadTool, SoundTool) or the Preferences group (TombIDE): the switch
     check item follows changes made in another tool within a second.
   - Connect an agent (`<tool>.exe --mcp-relay`): a query runs without a prompt; an
     action prompts with four buttons; "Allow all" stops further prompts until the
     agent reconnects; auto mode runs actions without a prompt; the status
     indicator shows the agent and Stop disconnects it.
   - First run with an earlier `agentBridgeEnabled: true` (WadTool, SoundTool) or an
     earlier TombIDE `AgentBridgeSettings.json`: the switch is on in the suite file
     once, and later changes are not overwritten.
4. Check the layout of the new views at 100% and 150% DPI in light and dark themes
   (`AgentToolOptionsView`, `AgentSuiteView`, `AgentStatusIndicator`).

## Left out

- Tomb Editor bridge, controller, relay, options page and menu (next wave item for
  the Tomb Editor bridge). Its suite entry exists and is disabled.
- Instance list and choosing a running instance (separate item).
- WadTool `OffByDefault` list is empty until the WadTool command item adds
  file-writing commands; its rules are untouched.
- The TombIDE goldens and view-render scenes were not regenerated (only
  `Tools/ViewRender/StudioViews/StudioScenes.cs` was adapted to the new
  `StudioSettingsOptions` constructor).
