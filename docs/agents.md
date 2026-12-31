# Agents and MCP

TombIDE can be used by an AI agent through MCP, so a user can describe what a game needs, by text or by voice, and an
agent writes its scripts, keeps its projects and levels in order, builds them and starts the game. The other tools of
the suite serve no agent. [Connect an agent](connect-an-agent.md) tells a user how to turn a bridge on and set up an
agent.

## Where it stands

| Tool | Bridge | What an agent can do today |
|---|---|---|
| TombIDE (Scripting Studio) | starts from the options | read the active document and its context, list problems, find in files, go to a place, open files, build; edits are proposed and reviewed in a window, or written at once (each one undo step); create, rename, list and read files (`files.read`, with the unsaved text of an open tab) and send one to the recycle bin (`files.delete`; Auto asks first); check the script; read the TombEngine Lua API reference |
| TombIDE (projects) | starts from the options | a second bridge of TombIDE (`tombide-projects`, `TombIDE.exe --mcp-relay projects`), with or without an open project: list, open, close, create and rename projects (`projects.list`, `projects.listTemplates`, `project.get`, `projects.open`, `projects.close`, `projects.create`, `project.rename`); import a game folder as a project and change the script, levels or plugins folder of a project (`projects.getImportPlan`, `projects.import`, `project.setFolder`); read the state of the engine against the latest package and update it or apply it again, with the backup of the Update Engine page (`project.getEngineStatus`, `project.updateEngine`); plan and write the release archive (`project.getPublishPlan`, `project.publish`); list, create and import levels and add or remove their scripts (`levels.list`, `levels.getScript`, `levels.create`, `levels.import`, `levels.addScript`, `levels.removeScript`); rename, move and delete levels as the Level Manager does (`levels.rename`, `levels.move`, `levels.delete`, the folder of a deleted level goes to the recycle bin) and choose the `.prj2` file that a level opens and builds (`levels.setStartupFile`); list, install and uninstall plugins (`plugins.list`, `plugins.install`, `plugins.uninstall`); build the levels and the script (`levels.build`, `project.buildScript`); start and stop the game and read its log or send the logs to the recycle bin (`game.start`, `game.stop`, `game.readLog`, `game.deleteLogs`); rename the launcher, change its icon or add the sizes that it lacks, and set or remove its splash picture as the Game page does (`game.renameLauncher`, `game.changeIcon`, `game.changeSplash`); read and change the bars, colors, accent and time of the splash screen (`game.getSplash`, `game.setSplashSettings`); list the in-game pictures of the engine and set a picture with the fixes of the page, Use Blank or Reset to default, or set and remove the version of a picture for a shape of screen (`game.listImages`, `game.setImage`). Its files are written at once and are not undone |

The bridge itself is `TombLib/TombLib.Workbench/AgentBridge`: it serves the command catalog of a tool over a named pipe
of the current user (no network port), off by default, with an explicit allow-list and an approval prompt. Each running
window and each open project serves a pipe of its own and enters itself in a list of the running instances beside the
suite settings file; the relay that an MCP client starts lists the running instances (`list_instances`) and connects to
the one the agent picks (`select_instance`), or by itself to the only one. TombIDE offers no batch, since its command
hosts have no undo source.

The command references in [`agents`](agents), which `Tools/AgentReference` generates from the catalogs, list what each
bridge offers. A test drives the bridge of the scripts end to end through the relay and the real pipe (list, query,
edit, undo; it needs Windows).

## Design

### What other editors do, and what we take from them

- **Roblox Studio** ships its MCP server inside the editor and turns it on with one switch ("Enable Studio as MCP
  server" in the assistant panel). With several Studio windows open, the agent lists them and picks the active one. We
  take: one obvious switch per bridge, and an instance list so an agent can tell two open projects apart.
- **Unity, Godot and Unreal MCP projects** group many small tools into families (assets, scenes, materials, scripts,
  editor) and expose the console and play mode. We take: commands grouped by family with consistent names (`projects.*`,
  `levels.*`, `files.*`, `game.*`), and the build output and game log as readable data.

### Rules every agent command follows

- **No dialogs.** An agent command never opens a window, never needs the mouse and never depends on the current selection
  unless it says so. Interactive commands stay off the allow-list.
- **Addressed by name.** Projects by the path of their file or their name, levels by name or folder, script files by
  path.
- **One undo step** per command that edits a script, named after the command, so the user can undo an agent's work step
  by step.
- **Read back what changed.** An edit answers with the changed state (or its fingerprint), so the agent does not have to
  query again. Queries and edits carry a fingerprint of what they read, which is the foundation for conflict checks.
- **Units stated.** Every number says its unit.
- **Described for the model.** Every command, argument and answer field has a description, because the agent reads
  them to decide what to call.
- **Bounded answers.** A list that can grow is paged or capped, says how much is left, and has a filter, so one answer
  never floods the agent's context.
- **Engine support stated.** A command or argument that the engine of the project does not support refuses with an
  answer that says so, not a vague failure.

### Turning it on

- **One switch, then a mode.** Each bridge shows the same settings control on the **Agents** page of TombIDE, with the
  same layout and words. Like Roblox Studio's one switch:
  - **Let agents work in <tool>**: off by default, since turning it on opens a connection. Off, the bridge does not
    listen.
  - When on, one mode, and no other choice is needed:
    - **Auto** (recommended, the default once the switch is on): queries and the recommended edits run without a prompt:
      every edit that is one undo step, including the file writes of the scripts. Creating and changing projects and
      levels, building, starting the game and deleting files still ask.
    - **Ask before every edit**: queries run; every edit asks, with "Allow once", "Allow for this session" and "Allow
      all listed commands for this session".
    - **Full control**: nothing asks, building and deleting included.
  - **Advanced**, collapsed: "Customize what Auto allows" (the per-command list, with the recommended choices and a
    reset). Most users never open it.
- The settings live in one suite settings file. One **Copy agent setup** writes the MCP client entries for both bridges
  at once.
- The same status indicator shows for each bridge that an agent is working, with a Stop button; in Full control it says
  so in a stronger color.
- Approval prompts stay message boxes. A slim Allow/Deny bar is a later idea, not built now.

### How the projects are changed

The commands on projects run the operations of the pages: the project is busy while one runs (it cannot be closed, and
the pages refuse whatever writes into it), and an operation that a page would ask about is an argument or a refusal. A
removed script entry is only what the integration of the engine is sure of; the answer reads the status back.
`project.publish` takes the README and the path, which is all that the page offers: neither chooses files.

### What an agent knows about the engine and the game

- **The guides on the engines** ([engine-guides](engine-guides), `TombLib.AgentGuides`) say what an engine can do for a
  script: one each for TombEngine, TRX and TRNG, handed over by `project.getEngineGuide`; the argument `engine` asks for
  the one of another engine. The guide on TRNG has a second part, [trng-scripting.md](engine-guides/trng-scripting.md),
  on scripting in depth, which the command answers only with `scripting` true. They hold facts read from TombEngine
  2.0.2, TRX (develop, 18 Dec 2026) and TRNG 1.3.1.0, each checked by a second reader (the second part on TRNG not yet)
  but not tried in a running game; only the last section of each, "Common practice", holds suggestions. The original
  games have none.
- **The Lua API of TombEngine**, which `LuaApiBuilder` generates, is served as the queries `api.list`, `api.read` and
  `api.search`, so an agent writes level scripts against the real API.
- **The notes of the user** (`TombLib.AgentNotes`): `AGENTS.md` beside the project file, edited on the Game page of
  TombIDE and written by no command. `project.get` hands them over.

Serving these as MCP resources as well waits for the library proposal in [open-work.md](open-work.md#commands-and-mcp).

## Open

What is left is in [open-work.md](open-work.md#agent-commands). Two things on the references:

- The one of the Scripting Studio (mostly the `editor.*` commands of CodeKit) shows answer fields with no description,
  against the "Described for the model" rule: describe them in the answer records of the commands and regenerate.
- `ProjectAgentReference` passes no shell to the project contributors, which take the concrete `ShellViewModel` and read
  it only when a command runs; a narrow interface of the shell would let a describe-only stand-in take its place.
