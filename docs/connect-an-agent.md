# Connect an agent

Every tool of the suite (Tomb Editor, WadTool, SoundTool and TombIDE) can serve a local agent, an MCP client such as
Claude Code, Codex, Cursor or Visual Studio Code, through its agent bridge. The agent reads the commands of the tool,
runs them, and the user sees every change in the tool and can undo it. This guide tells how to turn the bridge on, how
to set up an agent, and what an agent can and cannot do. The commands of each tool are listed in its reference:

| Tool | Entry of the agent | Reference |
|---|---|---|
| Tomb Editor | `tombeditor` | [tombeditor-commands.md](agents/tombeditor-commands.md) |
| WadTool | `wadtool` | [wadtool-commands.md](agents/wadtool-commands.md) |
| SoundTool | `soundtool` | [soundtool-commands.md](agents/soundtool-commands.md) |
| TombIDE, projects, levels, builds and the game | `tombide-projects` | [tombide-projects-commands.md](agents/tombide-projects-commands.md) |
| TombIDE, the scripts of the open project | `tombide` | [tombide-commands.md](agents/tombide-commands.md) |

The references are generated from the command catalogs of the tools by `Tools/AgentReference`; see
[The references](#the-references) below.

## Turn the bridge on

Each tool has the same control: in Tomb Editor on the Agents page of Tools > Editor options, in WadTool and SoundTool on
the Agents page of their Options window, and in TombIDE on its Agents page, which shows the control once for every
tool of the suite. The Tools menu of Tomb Editor, WadTool and SoundTool also has the switch and **Copy agent setup**.

- **Let agents work in (tool)** is off by default. While it is off the tool does not listen. When it is on, an agent
  connects through a named pipe of the Windows account of the user, never through the network.
- With the switch on, one mode decides what an agent may do without asking:
  - **Auto (recommended)**, the mode of a switch that was just turned on. Queries run without asking, and so do the edits
    that are one undo step and, in Tomb Editor, the agent undoing its own steps, except the edits that reload the wads
    or the sound catalogs of a level. Saving the work of the user, opening or replacing a document, building, deleting
    files and exporting ask first. So does an edit of the level settings that changes the game folder, the compiled level
    file or the game executable, whatever Auto allows otherwise. Undo and redo of the user's own steps are out of reach.
  - **Ask before every edit**. Queries run without asking; every edit asks first. Undo and redo of the user's steps are
    out of reach.
  - **Full control**. Nothing asks, saving and building included. In Tomb Editor only here can an agent undo and redo
    any step, the user's included; WadTool and SoundTool offer no undo or redo to an agent in any mode. The status of
    the agent shows Full control in a warning color.
- **Advanced**, folded, holds **Customize what Auto allows**: one check box per action of the tool, checked when Auto
  runs it without asking. Every command starts at its recommendation (the "In Auto" column of the references), and
  **Use recommended choices** puts them all back. The commands that only Full control reaches are not on the list.

The switch, the mode and the choices are kept for every tool in one settings file of the suite
(`%AppData%\TombEditor\Shared\AgentSettings.json`), so every window of a tool and the Agents page of TombIDE show the
same settings, and a change in one takes effect in all of them at once.

While an agent is connected, the status bar at the bottom of the main window says so at its right side and names the
command that runs. WadTool shows a status bar only for this. In TombIDE each connection has a status of its own; when
there is more than one, each says whether it is the one of the projects or of the scripts of a project. A long text is
cut off in the bar and complete in its tooltip. The **Stop** button disconnects the agent, cancels the command it runs and sets the tool to Ask before every edit, so the
agent asks before its next change.

## Set up the agent

**Copy agent setup**, beside the switch, puts the configuration entries of every tool of the suite on the clipboard at
once, for the common agents:

- Claude Code, Cursor and other clients: the `mcpServers` of a `.mcp.json` of the project or of the client.
- Visual Studio Code: the `servers` of `.vscode/mcp.json`.
- Codex: the `[mcp_servers.*]` tables of `~/.codex/config.toml`.
- Claude Code in a terminal: one `claude mcp add` line per tool.

Paste the part of your agent into its configuration. The formats belong to the agents and can change, so the
documentation of the agent stays the authority. An entry starts the executable of the tool in the folder of the suite
with the relay argument; for example, in `.mcp.json`:

```json
{
  "mcpServers": {
    "tombeditor": {
      "command": "<suite folder>\\TombEditor.exe",
      "args": [ "--mcp-relay" ]
    },
    "tombide-projects": {
      "command": "<suite folder>\\TombIDE.exe",
      "args": [ "--mcp-relay", "projects" ]
    }
  }
}
```

A relay opens no window: it connects the agent to a running window of the tool. The entries work whether the tool runs
or not, so set them up once. When no window of the tool runs with its switch on, the relay tells the agent so and asks
it to have the user start the tool and turn the switch on; the agent then connects without a new setup.

TombIDE serves two bridges from one executable: `tombide-projects` serves the projects, the levels, the builds and the
game with or without an open project, and `tombide` serves the scripts of the open project in its Scripting Studio.
**An agent that works on a whole project needs both**: keep both entries in its configuration and turn both switches on
(they are two entries of the Agents page of TombIDE). With `tombide-projects` alone it cannot read or write a script, and
with `tombide` alone it cannot open a project, build a level or start the game. It opens the project first
(`projects.open`), because the scripts of a project are served only while it is open.

Work inside a level is the bridge of Tomb Editor. `levels.openInTombEditor` of `tombide-projects` opens a level there
and answers with the instance id of that window, which the agent selects on its `tombeditor` entry
(`select_instance`). When the switch of Tomb Editor is off, the answer says so and the user turns it on.

## Several windows

Every running window of a tool serves a bridge of its own (each open project, in TombIDE), and enters itself in a list of
the running instances of the suite. The relay adds two tools to those of the bridge:

- `list_instances` lists the running tools of the suite with their bridge on: the instance id, the tool, the process,
  the open file or project folder, and whether this relay can select it (only the windows of its own tool).
- `select_instance` connects the relay to one window by its instance id. The commands the agent sees after it are those
  of that window, so it lists them again.

To work on two levels at once, open each in a window of its own and give each window its own agent session: a relay is
connected to one window at a time. `levels.openInTombEditor` with `newWindow` opens the level in a new window. A user
turns on "Allow multiple instances" in the options of Tomb Editor for the same. One level in two windows is not a way to
share the work, because the window that saves last replaces what the other one saved: `level.open` refuses a level that
another window has open.

When exactly one window of the tool runs, the relay connects to it by itself and the agent needs neither tool.

## Tell the agent about your game

An agent reads the level, and knows nothing of what the game is meant to be. Write it down once, in plain words:

- For one level: Level Settings, page **Agents**. The text is the file `AGENTS.md` beside the level file, so save the
  level first. Levels in one folder share the file. OK and Apply write it.
- For the whole project: the section **Notes for agents** at the end of the Game page of TombIDE. The text is the file
  `AGENTS.md` beside the project file, and is saved while you write.

You can also ask the agent to write the notes for you: it gets the path of both files, and writes them with its own file
access, as no command of the tools does. When a file changes while you are writing in the box, you are asked which text
stays. Tomb Editor hands the notes over with its building guide (`rules.guide`) and TombIDE with `project.get`, at most
16000 characters of each file. Tomb Editor finds the project of a level through the game directory of the level settings,
when the project file is in that folder or directly above it. The notes of the level win where the two disagree. They
describe the game and give an agent no permissions.

Two boxes on the **Gameplay** page of the level settings are rules and no notes: whether Lara can crawl, which the checks
and the agent count on, and whether agents keep floors and ceilings square. The second one refuses triangles that you did
not ask for, and never limits you.

## What the agent sees

The bridge tells the agent what the tool is, how it addresses and measures things and how its edits are undone (the
first section of each reference), and gives it these tools:

- `list_commands` lists the commands the agent can reach, a page at a time, with a filter on any words of their id,
  kind, title, category or description.
- `describe_command` gives the whole description of one command or of up to 50, with the JSON Schema of its arguments
  and of its answer.
- `run_command` runs a command and answers with its result as JSON. A failure starts with its outcome: `NotFound`,
  `InvalidArguments`, `Unavailable`, `Canceled`, `Failed`, `Refused` or `TooLarge`, or `NoInstance` when the relay is
  connected to no window of the tool.
- `query_command` runs a query and nothing else, so a client can allow it without allowing `run_command`.
- `run_batch` runs several commands as one change (below). Tomb Editor, WadTool and SoundTool offer it; the bridges of
  TombIDE do not.

A command of kind Query reads and never changes anything; an Action changes something. An agent sees only the commands
that the tool lists for agents, and the commands that only Full control reaches only in Full control.

## Batches

The bridges of Tomb Editor, WadTool and SoundTool list `run_batch`, which runs up to 100 commands in order as one change:

- All or nothing: when a command does not complete, the commands before it are taken back, and the error names the
  command that failed, starting with its outcome.
- One undo step: the user undoes the whole batch in one step, named after the `title` the agent gives (at most 100
  characters), or after its commands. Tomb Editor and WadTool name it "Agent: " and the title; in Tomb Editor
  `edit.undo-own` takes it back as one step.
- No command that cannot be undone: a batch or a preview that holds one (new, open, save, build, export, reload,
  `level.play`, `edit.undo-own`, `edit.undo` or `edit.redo`) is refused before any command runs, and the answer names the
  command, to be run on its own.
- A query in a batch reads the state that the commands before it left.
- Every command is checked before any runs, and each needs the approval that it needs in `run_command`. When the
  mode asks about any of them, the user gets one question. It lists the commands that need the approval first, all of
  them, each with its place in the batch and its arguments; then the others, until the list holds 20, and a count of the
  rest. It says when the batch is a preview. **Allow once** covers that batch; **Allow for
  this session** allows each of its commands for the session, as below.
- With `preview` set, the batch runs, answers what each command returned and is taken back, so nothing is kept.

## Approvals

When the mode asks about a command, the tool shows the user a message box with the command, what it does and its
arguments, and the name the client gives itself (its own claim, not a proof). In Tomb Editor the question for
`level.play` names the full path of the program that starts and of the level file that is written, the one for
`level.compile` that file, and the one for `levelSettings.edit` each game path that changes, before and after. The
choices are **Allow once**, **Allow for this session**, **Allow all listed commands for this session** and **Refuse**.
The bridge waits up to a minute for the answer. A refusal, or no answer in time, returns `Refused`, and after a refusal
the bridge does not ask about that command again for 30 seconds. `list_commands` and `describe_command` never ask.

**Allow for this session** lasts until the agent disconnects. For the three commands of Tomb Editor whose question names a
path it covers the same paths only, so another program or another file asks again, and it ends when any agent connects or
disconnects; while several agents are connected it covers that one call.

## What an agent can and cannot do

An agent can:

- read the state of the tool with queries, which carry a fingerprint of what they read; most lists that grow with the
  level are paged or capped and say how much is left (in Tomb Editor `offset` and `limit`, answering `total`, `offset`
  and `remaining`); the lists of rooms, of the objects of a room and of event sets answer everything;
- change it with actions that name what they change by id (rooms by slot, sectors by room and coordinates, objects by
  id, textures by name and index) and never act on what the user has selected; in Tomb Editor `view.focus` moves the
  selection and the camera of the user on purpose, so the user can follow, and `view.look` draws the level from a camera
  of the agent's own without moving the view of the user;
- see what you mean: say "this texture is misaligned, fix it" in Tomb Editor while you look at the texture or have the mouse
  on it. `view.current` tells the agent your camera, the face or object in the middle of the 3D view, the one where your
  mouse last rested or clicked, and on request a picture of the same view. Rest the mouse on the place for a moment before
  you go to the chat window; in fly mode the crosshair in the middle marks the place instead. Leave the 3D view open: the
  agent sees nothing while the 2D map is open or the window is minimized;
- undo its own work: an edit of the document of a tool (a level, a wad, a sound catalog, a script) is one undo step of
  the user, named after its command ("Agent: ..." in Tomb Editor and WadTool), and in Tomb Editor `edit.undo-own` takes
  back the agent's own newest steps and stops at the first step of the user. The commands that write files at once (saving,
  exporting, building, the projects, levels and plugins of TombIDE) are not undone, and Auto asks about them;
- open, save and build, with full paths and no dialog, where the tool lists such commands; Auto asks first about the
  ones that write files or replace the open document.
  In Tomb Editor, a backup copy of each level is saved next to its file before the first action of an agent on it; a
  copy that equals the newest one is skipped, and the five newest are kept.

An agent cannot:

- open a dialog or run an interactive command (the commands of the menus, the toolbars and the keys that open windows or
  act on the selection);
- undo or redo the user's own steps, except in Full control in Tomb Editor;
- start, stop or reconfigure the bridge, or change its own permissions: the commands that control the bridge
  (`agent.*`) are never listed;
- in Tomb Editor and WadTool, change anything while the user runs a command or has a dialog open: its change is refused,
  and it tries again later;
- reach the tool over the network, or reach a tool whose switch is off.

Several agents can connect to one window, but the bridge runs one action at a time, and the tools are built for one
agent working at a time: there are no conflict checks between agents yet.

## The references

`Tools/AgentReference` composes the command catalog of each tool without its window and writes the references in
[`docs/agents`](agents): for every command its id, kind, title, what Auto does with it, its description, and the fields
of its arguments and of its answer with their types, defaults and descriptions. Run it after a change of the commands,
on Windows or on Linux:

```sh
dotnet run --project Tools/AgentReference -p:Platform=x64
```

`--check` compares instead of writing and fails when a reference is stale. Each tool's test project has a test that
fails when its committed reference differs from what its catalog gives, and on Windows a test that compares the catalog
of the reference with the one of the running program.
