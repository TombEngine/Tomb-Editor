# AG-30 and AG-31: project management, build and play (TombIDE)

## What was built

A second agent bridge in TombIDE, for the shell. The bridge of the studio (`tombide`, `TombIDE.exe --mcp-relay`) lives in the
container of an open project and only reaches the scripts. Creating and opening a project has to work with no project open, so
the new commands are in the command host of the shell and are served by their own bridge:

- name `tombide-projects`, relay `TombIDE.exe --mcp-relay projects` (`TombIDE/TombIDE/Agent/ProjectAgentRelay.cs`; `Program.Main`
  picks the bridge from the arguments before any UI type loads);
- `ProjectAgentController` starts it after the window is shown. It reads the user settings that every studio shares
  (`StudioContainers.UserSettings`, new), follows the same `agent.enabled` switch as the studio bridge, and builds its allow
  rule from `AgentSettings` as the permissions change. If it fails to start (for example, another TombIDE already uses the
  name), the reason is logged and shown in the status bar, not in a message box;
- composition: `AddTombIdeAgent()` (`TombIDE/TombIDE/Hosting/AgentServiceCollectionExtensions.cs`), called in `Program`
  after the shell.

Commands (ids in `AgentCommandIds`, each one reachable only through the permission named):

| Id | Kind | Permission (`agent.allow.*`) |
| --- | --- | --- |
| `projects.list` | Query | `readProjects`: open projects (front one marked) and the start page list |
| `projects.listTemplates` | Query | `readProjects`: engines and packages a new project can use |
| `project.get` | Query | `readProjects`: settings of an open project (folders, engine, version, launcher, fingerprint) |
| `levels.list` | Query | `readProjects` |
| `levels.getScript` | Query | `readProjects`: the level's script entry and string, through the studio |
| `plugins.list` | Query | `readProjects` |
| `projects.create` | Action | `manageProjects`: from an engine package, as New Project does |
| `projects.open` | Action | `manageProjects` |
| `projects.close` | Action | `manageProjects`: refused with unsaved work, a busy page or a running build |
| `project.rename` | Action | `manageProjects`: optionally renames the folder; refused with unsaved work when the folder moves |
| `levels.create` | Action | `manageLevels`: New Level, with the script entry through the studio |
| `levels.import` | Action | `manageLevels`: Import Level (copy or keep in place) |
| `levels.addScript` | Action | `manageLevels`: adds the entry and string of a level that has none |
| `plugins.install` | Action | `managePlugins`: from a zip or a folder |
| `plugins.uninstall` | Action | `managePlugins`: to the recycle bin (`plugins.remove` is already a shell command id) |
| `levels.build` | Action | `buildLevels`: one level or all, queued in the Level Manager's Output pane, answers with the result |
| `game.start` | Action | `playGame`: Launch Game, after pending page work is written |
| `game.stop` | Action | `playGame`: stops the programs that run from the project's engine folder, and the launcher |
| `game.readLog` | Query | `playGame`: lists the logs Delete Logs would remove, newest first, and reads the end of one |

New supporting code:

- Core: `IGameLogReader`/`GameLogReader` (lists the engine's logs, reads the last part of a log, at most 1 MiB, while the game
  still has it open), `IGameStopper`/`GameStopper`.
- Presentation: `BuildOutputViewModel.BuildLevelAsync`/`BuildAllAsync` return the `BuildResult`. A build that waits in the
  queue and is canceled returns `Canceled`. Re-build Level and Re-build All keep their old behavior. A level that is building
  stays shown as running when an agent queues Re-build All behind it.
- ScriptingStudio: six new permission settings in `AgentSettings`, with their texts in `TombIDE.json`.
  `AgentApprovalWording` builds the approval question texts and is now shared by both bridges.
  `StudioContainers.UserSettings` is new.
- Docs: a short section in `docs/tombide.md`.

How the commands behave: a command names a project by its `.trproj` path or by the name of an open project; with neither,
it uses the project in front. It never brings a project to the front or changes the page. Where the UI would ask the user
(unsaved work, a page that is busy), the command refuses and says why instead.

## Not verified (Linux session: nothing was run)

- None of the tests ran. The new and changed tests only compile.
- Nothing was run in TombIDE: the bridge starting, the relay connecting, the approval prompt, and every command against real
  projects, Tomb Editor batch builds and real games.
- `ValidateOnBuild` of the full composition with `AddTombIdeAgent` was not checked at run time (it compiles, and every
  dependency is registered by Core, Shell or Studio as far as I can see).

## To check by hand on Windows

Tests to run:
- `Tests/TombIDE.Core.Tests`: `Launching/GameLogReaderTests` (new), `LevelManagerPages/LevelBuildTests` (two new cases, and
  the old ones for the changed queue code), `Architecture/*` (engine-branching and engine-id rules over the new `Agent` folder).
- `Tests/TombIDE.Tests`: `Hosting/ProjectAgentBridgeTests` (new), `Hosting/MessengerCompositionTests`, `Hosting/AgentRelaySwitchTests`.
- `Tests/TombIDE.ScriptingStudio.Tests`: `Agent/AgentBridgeTests`, the settings and localization key tests (`LiteralKeysTests`
  and the settings slice tests), because `AgentSettings` and `TombIDE.json` changed.

By hand:
1. Start TombIDE and open a studio's Options. On the Agent bridge page, turn the bridge on and allow the new permissions.
   Check that the log says "The agent bridge of the projects is on".
2. Connect an agent with `TombIDE.exe --mcp-relay projects` and check that `list_commands` lists only the allowed commands.
   Answer the approval prompts: are the texts readable, and does "Allow for this session" work?
3. With no project open: `projects.listTemplates`, `projects.create` (TEN), `projects.open`, `project.get`.
4. `levels.create`, then `levels.getScript` (the studio must have started), `levels.build`. Watch the build in the Output
   pane, and try to cancel one there while the agent waits.
5. `game.start`, `game.readLog`, `game.stop` on TEN and on a classic engine (where the launcher exits as soon as the game
   starts).
6. `plugins.install`/`plugins.uninstall` on a TRNG project, with the Plugin Manager page open and with it closed.
7. `projects.close` with unsaved script text (it must refuse) and without.
8. Start a second TombIDE with the bridge on: the status bar should say the name is in use.

## Left out

- Changing the project folders (levels, script, plugins) and the launcher name or icon: these are Game page actions, and
  the item asks for settings to be read; only `project.rename` changes anything. Removing, renaming and reordering levels
  are left out too.
- The script build is the studio's `build.start` (scripting coverage is AG-32). An engine that reads a compiled script needs
  it before `game.start`; the command says so.
- Copy Agent Setup still copies only the studio bridge's setup. A setup entry for the projects bridge and any options page
  text about the two bridges belong to AG-01, which runs in parallel and owns the options UI.
- Undo: these commands change files and projects; the Level Manager and the shell have no undo for those, so there is
  nothing to group.
