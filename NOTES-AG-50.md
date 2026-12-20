# AG-50: end-to-end tests

Branch `agents/AG-50`, cut from `38d2da52e`. Tests only: no production code, no command, no allow-list, no
localization and no golden changed. The full solution builds on Linux with 0 errors, and the new files have no
warnings.

## What was built

Every test goes the whole way of an agent: a stock MCP client (`ModelContextProtocol.Client`) talks to the relay of
the tool (`AgentInstanceRelay`, what `<Tool>.exe --mcp-relay` runs), the relay finds the bridge in the list of the
running instances beside the agent settings file of the test, connects to it over its real named pipe, and the
agent lists the commands (every page of `list_commands`), runs a query, runs an edit and the edit is undone, then
the state is read again. Only the standard input and output of the relay are in-memory streams, because the relay
runs in the test process.

- `Tests/Shared/AgentRelayClient.cs` (new, linked into the five test projects below): the agent. `ConnectAsync(tool,
  agentSettingsFile)` starts the relay and connects the client; `ListCommandsAsync` reads every page of
  `list_commands` into ids and kinds; `QueryAsync` (`query_command`), `RunAsync` (`run_command`) and `CallAsync`
  answer an `AgentAnswer` (error flag, text, and the text as JSON).
- `Tests/TombLib.Workbench.Tests/AgentBridge/AgentBridgeEndToEndTests.cs` (new, runs on Linux): the shared pieces
  with no tool and no WPF. A small command host (a query, an edit that records an undo step, an edit the rule
  leaves out, and the Toolkit's `edit.undo`) behind a real `AgentBridgeHost` that marks the runs of an agent
  (`AgentRunOrigin`) and lists itself: the agent sees exactly the listed commands with their kinds, the edit answers
  what it changed and is a step of the author `agent`, `edit.undo` (as Full control would allow) answers that
  author and the query reads the old state; a command off the rule is `NotFound` and `query_command` refuses an
  action. The test project gains a reference to `Nickelony.Toolkit.Undo.Commands` for it.
- `Tests/TombEditor.Tests/Agent/TombEditorAgentEndToEndTests.cs` (new, Windows): the container of the editor
  (`AddTombEditor` with the agent settings file of the test), the steps of `TombEditorAgentStartup.Start` without the
  window, the switch on (Auto). Through the relay of Tomb Editor: `list_instances` shows the one window, selected;
  `list_commands` is exactly `TombEditorAgentRules.CommandIds` (so `edit.undo`, Full control only, is not seen and is
  `NotFound`); `rooms.get` reads room 0, `rooms.rename` renames it, `rooms.get` reads the new name, `agent.undo`
  takes the step back (named "Agent: ...") and `rooms.get` reads the old name. No question is asked, and the redo
  list holds one step of the author `agent`.
- `Tests/WadTool.Tests/Agent/WadToolAgentEndToEndTests.cs` (new, Windows): `WadToolTestHost` with the switch on and
  the fixture wad. Exactly `WadToolAgentRules.CommandIds` listed, `edit.undo` `NotFound`; `objects.list`,
  `object.assignId` (static 6 to 60, labeled "Agent: "), `objects.list`; the user's Undo through the command host
  (an agent of WadTool cannot undo); `objects.list` reads slot 6 again and the wad dump is as before.
- `Tests/SoundTool.Tests/Agent/SoundToolAgentEndToEndTests.cs` (new, Windows): `SoundToolTestHost` with the switch on.
  Exactly the commands of `SoundToolAgentRules.Create` listed, `edit.undo` `NotFound`; `catalog.list`, `sound.create`,
  `catalog.list`; the user's Undo; `catalog.list` is empty again.
- `Tests/TombIDE.ScriptingStudio.Tests/Agent/StudioAgentEndToEndTests.cs` (new, Windows): the studio as the harness
  composes it, with its real bridge (listed beside `user/agents.json`), the switch of TombIDE on. Exactly
  `StudioAgentDefinition.CommandIds` listed; `files.list`, `editor.applyChange` (written and saved at once, answers
  its undo step); the user's Undo of the document takes the write back.
- `Tools/CloudSession/linux-test-baseline.txt`: the three new Windows tests of TombEditor.Tests, WadTool.Tests and
  SoundTool.Tests, so a Linux run does not count them as new failures (TombIDE.ScriptingStudio.Tests is not in the
  list, as before).

## Tests run on Linux

After a Debug x64 build, with `Tools/CloudSession/run-tests-linux.sh`:

- `TombLib.Workbench.Tests`, `AgentBridgeEndToEndTests`: passes (several runs). A scratch run with 150 more
  listed commands checked that `ListCommandsAsync` reads every page (not committed).
- `TombLib.Workbench.Tests`, filter `AgentBridge`: 70 pass; the 10 failures are all in the baseline (WPF).
- `TombLib.Tests`, `RepositoryHygieneTests`: pass.
- The three new tool tests fail on Linux for want of `WindowsBase`/`PresentationFramework`, as every test that
  builds a tool does; they are in the baseline now.

## Check on Windows

1. Run the four Windows tests:
   `TombEditorAgentEndToEndTests`, `WadToolAgentEndToEndTests`, `SoundToolAgentEndToEndTests` and
   `StudioAgentEndToEndTests`. None of them ran anywhere yet. Things that could need a fix:
   - The equality of the listed ids with the list of the tool assumes that in Auto every listed command is offered
     (the ones Auto asks about too) and nothing else. If a tool hides a command for another reason, the failure
     names it.
   - Tomb Editor: the composition is `AddTombEditor` over `UndoTestSupport.CreateEditor()` (a simple Tomb Engine
     level) with a prompt that records and refuses; the test does what `TombEditorAgentStartup.Start` does without
     the window. If the agent session backup or the guard (`ComponentDispatcher.IsThreadModal`) behaves differently on
     the test thread, that is where to look.
   - The studio test waits for the real `AgentBridgeController` to start the bridge after the switch changes, and
     reads the files through `files.list` with no arguments.
2. Run the rest of `TombLib.Workbench.Tests` (`AgentBridge` folder) on Windows as well; the new test needs no WPF but
   the project is a WPF test project.

## Not verified

- No Windows test ran; the four tool tests are compiled only.
- Nothing about the real executables: the relay runs in the test process. Starting `<Tool>.exe --mcp-relay` from an
  MCP client is the manual check of AG-02 and AG-10.

## Left out

- The projects bridge of TombIDE (`TombIDE.exe --mcp-relay projects`): its actions write or remove files and start
  programs, and none of them is an undo step ("Files are changed at once and are not undone with Undo"), so the
  query-edit-undo round of this item has no undo to run there. A test of it would also need the whole shell
  composition; `ProjectAgentBridgeTests` keeps covering its list and permissions.
- An agent of WadTool, SoundTool or the studio cannot undo (their rules leave `edit.undo` out and have no command
  like `agent.undo`), so their tests undo as the user does and the agent reads the state back. Only Tomb Editor's
  test undoes over the pipe.

## Library candidates (IDEKit)

- **A structured answer of `list_commands`** (`Nickelony.Toolkit.Commands.Mcp`, `CommandMcpToolSet.ListCommands`). The
  answer is text lines (`id | kind | title | category | description`) with a "Pass offset N" line for the next page,
  so a client that wants the ids (this test client, a generated reference, any tool built on the server) parses
  text meant for a model. Proposed: keep the text block and add the MCP `structuredContent` of the call, an object
  with `commands` (`id`, `kind`, `title`, `category`) and `nextOffset` (or null), with an `outputSchema` on the tool.
  General purpose: any application that serves its commands this way has clients that read the list; nothing in it
  is shaped around the suite. Suite side: `AgentRelayClient.ListCommandsAsync` would read `structuredContent`
  instead of splitting lines.
