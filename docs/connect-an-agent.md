# Connect an agent

TombIDE can serve a local agent, an MCP client such as Claude Code, Codex, Cursor or Visual Studio Code, through its
agent bridges. The agent reads the commands of TombIDE and runs them, and the user sees every change. This guide tells
how to turn the bridges on, how to set up an agent, and what an agent can and cannot do. TombIDE serves two bridges,
each with a reference that lists its commands:

| Bridge | Entry of the agent | Reference |
|---|---|---|
| TombIDE, projects, levels, builds and the game | `tombide-projects` | [tombide-projects-commands.md](agents/tombide-projects-commands.md) |
| TombIDE, the scripts of the open project | `tombide` | [tombide-commands.md](agents/tombide-commands.md) |

The references are generated from the command catalogs of TombIDE by `Tools/AgentReference`; see [The
references](#the-references) below.

## Turn the bridge on

The Agents page of TombIDE shows the same control for each of the two bridges.

- **Let agents work in (tool)** is off by default. While it is off the bridge does not listen. When it is on, an agent
  connects through a named pipe of the Windows account of the user, never through the network.
- With the switch on, one mode decides what an agent may do without asking:
  - **Auto (recommended)**, the mode of a switch that was just turned on. Queries run without asking, and so do the
    edits of the scripts that are one undo step. Opening a project runs too; what creates, changes or deletes files of a
    project, builds or starts the game asks first.
  - **Ask before every edit**. Queries run without asking; every edit asks first.
  - **Full control**. Nothing asks, building and deleting included. The status of the agent shows Full control in a
    warning color.
- **Advanced**, folded, holds **Customize what Auto allows**: one check box per action of the bridge, checked when Auto
  runs it without asking. Every command starts at its recommendation (the "In Auto" column of the references), and **Use
  recommended choices** puts them all back.

The switch, the mode and the choices are kept for each bridge in one settings file
(`%AppData%\TombEditor\Shared\AgentSettings.json`), so every window of TombIDE shows the same settings, and a change in
one takes effect in all of them at once.

While an agent is connected, the status bar at the bottom of the main window says so at its right side and names the
command that runs. Each connection has a status of its own; when there is more than one, each says whether it is the one
of the projects or of the scripts of a project. A long text is cut off in the bar and complete in its tooltip. The
**Stop** button disconnects the agent, cancels the command it runs and sets the bridge to Ask before every edit, so the
agent asks before its next change.

## Set up the agent

**Copy agent setup**, beside the switch, puts the configuration entries of both bridges on the clipboard at once, for
the common agents:

- Claude Code, Cursor and other clients: the `mcpServers` of a `.mcp.json` of the project or of the client.
- Visual Studio Code: the `servers` of `.vscode/mcp.json`.
- Codex: the `[mcp_servers.*]` tables of `~/.codex/config.toml`.
- Claude Code in a terminal: one `claude mcp add` line per bridge.

Paste the part of your agent into its configuration. The formats belong to the agents and can change, so the
documentation of the agent stays the authority. An entry starts `TombIDE.exe` in the folder of the suite with the relay
argument; for example, in `.mcp.json`:

```json
{
  "mcpServers": {
    "tombide": {
      "command": "<suite folder>\\TombIDE.exe",
      "args": [ "--mcp-relay" ]
    },
    "tombide-projects": {
      "command": "<suite folder>\\TombIDE.exe",
      "args": [ "--mcp-relay", "projects" ]
    }
  }
}
```

A relay opens no window: it connects the agent to a running window of TombIDE. The entries work whether TombIDE runs or
not, so set them up once. When no window runs with its switch on, the relay tells the agent so and asks it to have the
user start TombIDE and turn the switch on; the agent then connects without a new setup.

Both bridges come from one executable: `tombide-projects` serves the projects, the levels, the builds and the game with
or without an open project, and `tombide` serves the scripts of the open project in its Scripting Studio. **An agent
that works on a whole project needs both**: keep both entries in its configuration and turn both switches on (they are
two entries of the Agents page of TombIDE). With `tombide-projects` alone it cannot read or write a script, and with
`tombide` alone it cannot open a project, build a level or start the game. It opens the project first (`projects.open`),
because the scripts of a project are served only while it is open.

## Several windows

Every running window of TombIDE serves a bridge for its projects, and every open project one for its scripts. Each
enters itself in a list of the running instances. The relay adds two tools to those of the bridge:

- `list_instances` lists the running bridges: the instance id, the tool, the process, the open file or project folder,
  and whether this relay can select it (only those of its own entry).
- `select_instance` connects the relay to one of them by its instance id. The commands the agent sees after it are those
  of that window, so it lists them again.

A relay is connected to one instance at a time: to work on two projects at once, give each its own agent session. When
exactly one instance runs, the relay connects to it by itself and the agent needs neither tool.

## Tell the agent about your game

An agent reads the scripts, and knows nothing of what the game is meant to be. Write it down once, in plain words, in
the section **Notes for agents** at the end of the Game page of TombIDE. The text is the file `AGENTS.md` beside the
project file, and is saved while you write.

You can also ask the agent to write the notes for you: it gets the path of the file, and writes it with its own file
access, as no command of TombIDE does. When the file changes while you are writing in the box, you are asked which text
stays. TombIDE hands the notes over with `project.get`, at most 16000 characters. They describe the game and give an
agent no permissions.

## What the agent sees

The bridge tells the agent what it serves, how it names things and how its edits are undone (the first section of each
reference), and gives it these tools:

- `list_commands` lists the commands the agent can reach, a page at a time, with a filter on any words of their id,
  kind, title, category or description.
- `describe_command` gives the whole description of one command or of up to 50, with the JSON Schema of its arguments
  and of its answer.
- `run_command` runs a command and answers with its result as JSON. A failure starts with its outcome: `NotFound`,
  `InvalidArguments`, `Unavailable`, `Canceled`, `Failed`, `Refused` or `TooLarge`, or `NoInstance` when the relay is
  connected to no window of TombIDE.
- `query_command` runs a query and nothing else, so a client can allow it without allowing `run_command`.

A command of kind Query reads and never changes anything; an Action changes something. An agent sees only the commands
that TombIDE lists for agents.

## Approvals

When the mode asks about a command, TombIDE shows the user a message box with the command, what it does and its
arguments, and the name the client gives itself (its own claim, not a proof). The choices are **Allow once**, **Allow
for this session**, **Allow all listed commands for this session** and **Refuse**. The bridge waits up to a minute for
the answer. A refusal, or no answer in time, returns `Refused`, and after a refusal the bridge does not ask about that
command again for 30 seconds. `list_commands` and `describe_command` never ask.

**Allow for this session** lasts until the agent disconnects.

## What an agent can and cannot do

An agent can:

- read projects, levels and scripts with queries; a query whose answer can be written back carries a fingerprint of what
  it read, and lists that grow are paged or capped and say how much is left;
- change them with actions that name what they change by its path, its name or its lines, and never act on what the user
  has selected;
- write the scripts, where each write is one undo step of the user in the Scripting Studio. The commands that write
  files at once (the projects, levels and plugins, a deleted file) are not undone, and Auto asks about them;
- check and build the scripts, build the levels, start and stop the game and read its log.

An agent cannot:

- open a dialog or run an interactive command (the commands of the menus, the toolbars and the keys that open windows or
  act on the selection);
- undo or redo the user's own steps;
- edit a level: that is work in Tomb Editor, which serves no agent;
- start, stop or reconfigure the bridge, or change its own permissions: the commands that control the bridge
  (`agent.*`) are never listed;
- reach TombIDE over the network, or reach a bridge whose switch is off.

Several agents can connect to one window, but the bridge runs one action at a time, and TombIDE is built for one agent
working at a time: there are no conflict checks between agents yet.

## The references

`Tools/AgentReference` composes the command catalogs of TombIDE without its window and writes the references in
[`docs/agents`](agents): for every command its id, kind, title, what Auto does with it, its description, and the fields
of its arguments and of its answer with their types, defaults and descriptions. Run it after a change of the commands,
on Windows or on Linux:

```sh
dotnet run --project Tools/AgentReference -p:Platform=x64
```

`--check` compares instead of writing and fails when a reference is stale. TombIDE's test project has a test that fails
when a committed reference differs from what its catalog gives, and on Windows a test that compares the catalog of the
reference with the one of the running program.
