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
| `levels.build` | Action | `buildProject`: one level or all, queued in the Level Manager's Output pane, answers with the result |
| `project.buildScript` | Action | `buildProject`: the script, through the project's own Scripting Studio (its Build command), answers with the outcome and the problems |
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
  `IScriptingStudioHost.BuildScriptAsync` (new, with `ScriptBuildReport` in the hosting contract) runs the studio's Build command
  for the host; `ScriptingSessionStudio.BuildScriptAsync` forwards it, and `project.buildScript` uses it.
  `AgentApprovalWording` builds the approval question texts and is now shared by both bridges.
  `StudioContainers.UserSettings` is new.
- Docs: a short section in `docs/tombide.md`.

How the commands behave: a command names a project by its `.trproj` path or by the name of an open project; with neither,
it uses the project in front. A command that acts on an open project does not bring it to the front or change the page;
`projects.open` and `projects.create` bring the project they open to the front, as opening one in the UI does. Where the UI would ask the user
(unsaved work, a page that is busy), the command refuses and says why instead.

## Review fixes

- `levels.create`, `levels.import` and `levels.addScript` clean a data file name as the pages do (`LevelNames.ValidateDataFileName`,
  plain text only), also the one derived from the level name, so `levels.addScript` can no longer write a name that is not
  variable-style into the scripts. A negative `ambientSoundId` is refused, as the page accepts only numbers from 0.
- `levels.create` and `levels.import` reload the Level Manager list (selecting the new level) before they answer, as the pages do.
  `levels.build` reads the list once more before it refuses a level that the list does not show yet.
- The docs and the `AgentProjects` remarks now say that `projects.open` and `projects.create` bring the project to the front.
- Build the project: `project.buildScript` builds the script of a named project through that project's own studio, so it works
  with several projects open (the scripts bridge serves only one studio per user). `game.start` names it when an engine needs a
  compiled script. The permission `buildLevels` became `buildProject` (setting `agent.allow.buildProject`) and covers both builds.
- Nits taken: `project.get` and the other callers read the session state on the UI thread and only the files on a pool thread;
  `game.stop` says that a program of the project folder outside the engine folder is not stopped; `ProjectAgentBridgeTests` no
  longer pins the id list, the name length or the service registrations. Nits left: `GameStopper` still enumerates processes
  on its own beside `GameProcessProbe`, `ProjectAgentController` still repeats parts of the studio's `AgentBridgeController`,
  and `project.rename` repeats the recents follow-up of `ProjectRenameFlow`.

## Merged with AG-01

AG-01 moved the agent switches and permissions out of the studio settings into the agent settings of the suite
(`%AppData%\TombEditor\Shared\AgentSettings.json`). At the wave 1 integration the projects bridge became a tool of its own
there: `AgentTools.TombIdeProjects` (id `tombide-projects`, relay arguments `--mcp-relay projects`), with its own switch, auto
mode and command list (`TombIDE/TombIDE/Agent/ProjectAgentDefinition.cs`). The queries, `projects.open` and `projects.close`
are recommended; the commands that write or remove files, build, or start and stop the game start off. The shell runs it
with `AgentToolController` over the store that `StudioContainers.AgentSettings` shares; the AI agents page of every studio
lists its commands beside the studio's (`HostAgentTools`), and Copy Agent Setup names it. `AgentSettings`,
`AgentApprovalWording` and `StudioContainers.UserSettings` of this branch are gone; the approval question uses the shared
texts of AG-01, and a start that fails is logged (no status bar text any more).

## Tests

Run on Linux at the wave 1 integration (`Tools/CloudSession/run-tests-linux.sh TombIDE.Tests TombIDE.Core.Tests`):

- Pass on Linux: `Hosting/ProjectAgentBridgeTests` (rewritten at the merge for the tool of the suite: the relay argument,
  the command list against the catalog of the shell, the recommendations, the setup entry), `Hosting/AgentRelaySwitchTests`,
  two of three `Hosting/MessengerCompositionTests`, and the `Architecture/*` tests of TombIDE.Core.Tests (the engine rules
  over the new `Agent` folder) apart from two data rows with Windows paths that already failed before.
- Need Windows: `Launching/GameLogReaderTests` and the two new cases of `LevelManagerPages/LevelBuildTests` (the fixture
  projects stamp version resources through `kernel32.dll`), `Studio/ScriptingSessionStudioTests` and the third messenger
  test (WPF). They are listed in `Tools/CloudSession/linux-test-baseline.txt`.

## Not verified (Linux session)

- Only the tests named above as passing ran.
- Nothing was run in TombIDE: the bridge starting, the relay connecting, the approval prompt, and every command against real
  projects, Tomb Editor batch builds and real games.
- `ValidateOnBuild` of the full composition with `AddTombIdeAgent` was not checked at run time (it compiles, and every
  dependency is registered by Core, Shell or Studio as far as I can see).

## To check by hand on Windows

Tests to run:
- `Tests/TombIDE.Core.Tests`: `Launching/GameLogReaderTests` (new), `LevelManagerPages/LevelBuildTests` (two new cases, and
  the old ones for the changed queue code), `Architecture/*` (engine-branching and engine-id rules over the new `Agent` folder).
- `Tests/TombIDE.Tests`: `Hosting/ProjectAgentBridgeTests` (new), `Hosting/MessengerCompositionTests`, `Hosting/AgentRelaySwitchTests`,
  `Studio/ScriptingSessionStudioTests` (its recording host implements the new `BuildScriptAsync`).
- `Tests/TombIDE.ScriptingStudio.Tests` (not run on Linux: memory): `Agent/AgentBridgeTests` (the AI agents page now takes the
  commands of every tool the program serves) and `Localization/LiteralKeysTests`, because `TombIDE.json` changed.

By hand:
1. Start TombIDE and open a studio's Options. On the AI agents page, turn on "TombIDE projects" and allow the commands that
   start off. Check that the log says that the agent bridge of `tombide-projects` is on.
2. Connect an agent with `TombIDE.exe --mcp-relay projects` and check that `list_commands` lists only the allowed commands.
   Answer the approval prompts: are the texts readable, and does "Allow for this session" work?
3. With no project open: `projects.listTemplates`, `projects.create` (TEN), `projects.open`, `project.get`.
4. `levels.create`, then `levels.getScript` (the studio must have started), `levels.build` at once (the new level must be
   found). Watch the build in the Output pane, and try to cancel one there while the agent waits. `levels.addScript` with a
   level named `Moss-Garden` must register `Moss_Garden`.
5. `project.buildScript` on a TRNG or TR4 project with a script error and without, with two projects open; then on an
   engine without a script build, which must be refused.
6. `game.start`, `game.readLog`, `game.stop` on TEN and on a classic engine (where the launcher exits as soon as the game
   starts).
7. `plugins.install`/`plugins.uninstall` on a TRNG project, with the Plugin Manager page open and with it closed.
8. `projects.close` with unsaved script text (it must refuse) and without.
9. Start a second TombIDE with the bridge on: the log says the name is in use, and the bridge starts when the first TombIDE
   has closed and the second window is activated.

## Left out

- Changing the project folders (levels, script, plugins) and the launcher name or icon: these are Game page actions, and
  the item asks for settings to be read; only `project.rename` changes anything. Removing, renaming and reordering levels
  are left out too.
- The status indicator of a connected agent in the TombIDE status bar follows the studio bridge only; an agent of the
  projects bridge shows no status there yet.
- Undo: these commands change files and projects; the Level Manager and the shell have no undo for those, so there is
  nothing to group.
