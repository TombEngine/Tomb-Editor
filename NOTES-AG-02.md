# NOTES-AG-02: instances

Branch `agents/AG-02`, based on `a0cdf22c`. The full solution builds on Linux with 0 errors, and no file this
branch touches has a warning. The tests of the new code run on Linux and pass (see below); no WPF window was run.

## What was built

Every running window of a tool serves an agent bridge of its own, and the relay that an MCP client starts lists the
running tools of the suite and connects to the window the agent picks. One MCP client entry per tool still works:
the entries that Copy agent setup writes are unchanged (`WadTool.exe --mcp-relay`, and so on).

### A pipe per window (`TombLib/TombLib.Workbench/AgentBridge/Instances`)

- `AgentInstance.CreateBridgeName(toolId)`: the bridge name of a new window is the tool id, a dot and a random key
  of six base-36 characters (`wadtool.k3x9q2`). The key is random rather than the process id because one TombIDE
  process runs a studio bridge for each open project, and because a process id does not always fit the 24
  characters that a user pipe name allows (`tombide-projects` is 16). Each tool's composition makes one name per
  bridge host; a test can still pass a name of its own.
- `AgentInstanceRegistry`: the list of the running instances, a folder `AgentInstances` beside the agent settings
  file of the suite (`%AppData%\TombEditor\Shared\AgentInstances`, or beside the settings file a test gives). One
  small JSON file per bridge (`<bridge>.json`: bridge, tool, process id, process start time in UTC, document),
  written aside and moved into place. `List()` skips files that cannot be read or that claim another bridge's
  name, and drops and deletes the files of processes that have ended or whose id now belongs to a later process
  (start time compared within one second), and the `.tmp` files of writes older than five minutes (a process
  that ended between the write and the move). A reader opens an entry with `FileShare.ReadWrite | FileShare.Delete`,
  so on Windows a relay that reads the folder never makes the bridge's replace (`File.Move`) or `Withdraw`
  (`File.Delete`) fail with a sharing violation.
- `AgentBridgeOptions.Listing` (`AgentInstanceListing(registry, toolId)`): the bridge host enters itself in the
  list when it starts, rewrites its entry when `AgentBridgeHost.Document` changes, and withdraws it when it stops
  (before the pipe closes). A bridge that cannot write the list still serves, and logs a warning.
- `AgentBridgeHost.Document`: the open file or project folder of the window, set by each tool:
  Each tool sets it before its controller starts the bridge, so the first entry already names the file.
  - Tomb Editor: the level file (`TombEditorAgentStartup`, on `LevelChangedEvent` and `LevelFileNameChangedEvent`).
  - WadTool: the destination wad file (`WadToolStartup`, on `DestinationWadReplacedEvent` and `UnsavedChangesEvent`).
  - SoundTool: the XML catalog (`SoundToolStartup`, on the change of `MainViewModel.Title`; new
    `MainViewModel.CurrentArchive`).
  - TombIDE studio: the project root folder (`AgentBridgeController`).
  - TombIDE projects bridge (shell): none; it serves every open project.

### The relay (`AgentInstanceRelay`, `AgentInstanceRelayTools`, `AgentBridgePipe`)

`AgentBridgeRelay.Run(tool, agentSettingsFile)` now runs an MCP-aware relay instead of the byte copy of the
library. It passes every JSON-RPC line through unchanged, except:

- `initialize`: when exactly one instance of the tool runs, the relay connects to it, makes the agent's handshake
  with it and answers with the bridge's result, with `capabilities.tools.listChanged = true` and the relay's note
  added to the instructions. Otherwise it answers itself (the client's protocol version, tools capability with
  `listChanged`).
- `tools/list`: the relay adds its two tools to the bridge's list, or answers with only them when no window is
  selected.
- `tools/call` of its own tools:
  - `list_instances` (no arguments): JSON with `server` (the tool id of this relay), `selected` (instance id or
    null) and `instances`, each with `instance`, `tool`, `toolName`, `processId`, `document`, `selectable` and
    `selected`, in the order of the AI agents page, oldest first per tool. All tools of the suite are listed;
    only those of the relay's own tool are selectable.
  - `select_instance` (`instance`, the id from the list): connects to that window (new handshake with the agent's
    own `initialize` parameters, then `notifications/initialized`), closes the old connection only after the new
    one works, sends `notifications/tools/list_changed`, and answers `instance`, `toolName`, `processId`,
    `document` and `instructions` (the window's instructions when they differ from those the agent received, else
    null). Errors: `InvalidArguments`, `NotFound`, `Refused` (an instance of another tool, with the name of the
    MCP server that reaches it), `Unreachable`.
- A call of a bridge tool while no window is selected answers a tool error `NoInstance: ...` that says how many
  run and what to call; other requests get a JSON-RPC error. `ping` is answered by the relay then.
- When the relay connects by itself after it has answered `initialize` (the MCP client started before the tool,
  or before its switch was on), the agent got no instructions of the bridge at its handshake. They are owed and
  added, once, as an extra text block after the answer of the agent's next tool call (a bridge command,
  `list_instances`; `select_instance` gives them in its own `instructions` field). The relay's own instructions
  say so.
- When the selected bridge closes (the window closed, the switch went off, the user pressed Stop), the calls that
  still wait end with an error (a tool call with the tool error `Disconnected: ...`, any other request with a
  JSON-RPC error), the agent gets `notifications/tools/list_changed`, and the relay does not
  reconnect by itself: the agent must call `select_instance`. The relay connects by itself only once, while the
  agent has picked nothing and no connection was made, and only to the only instance of its tool. A relay with no
  instance no longer exits with code 1; it stays and says so at each call.
- Races with a closing bridge: a request is registered as waiting on a connection only under the relay's lock and
  only while the connection has not ended; otherwise it is answered at once with the end reason. A connection
  whose reader ended after its handshake never becomes the current one (the check and the swap are under one
  lock), so a dead connection cannot be left current, and `select_instance` always reconnects after an end.
- Nothing but MCP goes to standard output; the relay logs connections and failures to standard error.

### Changed or removed

- Pipe naming: `AgentBridgeOptions.DefaultName` and the `BridgeName` constants of `WadToolAgentRules`,
  `SoundToolAgentRules`, `TombEditorAgentRules` and `ProjectAgentRelay` are gone (no bridge serves under a bare
  tool id any more). `AgentTools.TombIdeId` is the literal `"tombide"`. `AgentBridgeOptions.Name` defaults to empty,
  which `Start` refuses as an invalid name.
- `ProjectAgentRelay.SelectBridge` became `SelectTool` (returns `AgentTools.TombIde` or `AgentTools.TombIdeProjects`).
- `AgentBridgeHost.GetSnippets` and `AgentBridgeOptions.RelayArguments` were removed: only a test used them, and
  the snippets would now name a window's bridge instead of the tool (Copy agent setup uses `AgentSuiteSetup`).
- `~TombLib.Agent.NameInUse` now says that another program uses the name and that a restart picks a new one; with
  a name per window, two windows no longer collide.
- Comments about "the window that served has closed" retries were reworded; `NotifyActivated` still retries a
  failed start.
- Docs: `docs/agents.md` (the bridge paragraph) and `docs/scripting-studio.md` (the Agent bullet).

No new commands were added to any tool, so no allow-list, command id file or golden changed.

## Tests

Run on Linux (after a Debug x64 build, `Tools/CloudSession/run-tests-linux.sh TombLib.Workbench.Tests`), all pass,
six runs in a row without a failure:

- `Tests/TombLib.Workbench.Tests/AgentBridge/Instances/AgentInstanceRegistryTests.cs` (new): bridge names of every
  tool fit a user pipe and differ per window; an entry follows publish, document change and withdrawal; entries of
  an ended process, or of an earlier process with the same id, drop out and their files are deleted; unreadable
  and forged files are no instance.
- `Tests/TombLib.Workbench.Tests/AgentBridge/Instances/AgentInstanceRelayTests.cs` (new): real bridges over real
  pipes (`AgentBridgeTestKit`), an agent over in-memory streams: one window connects by itself and serves both
  tool sets; two windows plus a Tomb Editor are listed, another tool's instance is refused, a pick routes the calls
  to that window and a second pick moves them; a stopped bridge tells the agent and is not reconnected until the
  agent asks; a window that starts after the handshake is connected by itself, its instructions come with the next
  tool call once, and picking it again does not repeat them. These tests also guard the pipe prefix that
  `AgentBridgePipe` repeats from the library.
- `AgentInstanceRegistryTests.TheTemporaryFileOfAWriteThatNeverFinished_IsDeletedOnceItIsOld_AndAWriteUnderWayIsLeftAlone`.
- `AgentBridgeHostTests.ARunningBridgeIsListedWithTheDocumentOfItsWindow_AndLeavesTheListWhenItStops` (new).
- The other `AgentBridge` tests of `TombLib.Workbench.Tests` were run; the only failures are the WPF ones listed in
  `Tools/CloudSession/linux-test-baseline.txt`.

Changed, compiled, not run here (need Windows/WPF):

- `Tests/TombIDE.Tests/Hosting/ProjectAgentBridgeTests.cs` (`SelectTool`; the test that only pinned
  `AgentTools.All` containing the projects bridge was removed).
- `Tests/TombEditor.Tests/Composition/TombEditorAgentRulesTests.cs` (the bridge-name assert removed; renamed
  `TheRuleHoldsTheListAndNothingElse`).
- `AgentBridgeHostTests.TheSetupTextNamesTheExecutableTheRelayArgumentAndTheBridge` removed with `GetSnippets`.

## Check by hand on Windows

1. Run `TombLib.Workbench.Tests` (AgentBridge folder), `WadTool.Tests`, `SoundTool.Tests`, `TombEditor.Tests`
   (agent composition and rules), `TombIDE.Tests` (`ProjectAgentBridgeTests`) and `TombIDE.ScriptingStudio.Tests`
   (`Agent/AgentBridgeTests`, `Hosting/TwoRunningStudiosTests`): the studio's `AgentBridgeController` takes the
   project source now, and each studio's bridge gets its own name.
2. Start two WadTools (or two Tomb Editors) with AI agents on, each with a different file open. Both must serve
   (no "name in use" box). Check `%AppData%\TombEditor\Shared\AgentInstances` holds one file per window, that the
   file follows Open and Save As, and that it disappears when the window closes or the switch goes off.
3. With Claude Code (or another client) configured by Copy agent setup: with one window, the tools work as before;
   with two, `list_instances` lists both with their files, the tool list holds only the two relay tools until
   `select_instance`, and after it the client refreshes its tools (needs a client that honours
   `notifications/tools/list_changed`). Press Stop in the status indicator: the next call says no window is
   selected; `select_instance` reconnects and the edit asks again (Ask before every edit).
4. TombIDE with two projects open: `TombIDE.exe --mcp-relay` lists one studio per project with its folder;
   `TombIDE.exe --mcp-relay projects` connects to the shell by itself.
5. Kill a tool from the Task Manager and call `list_instances`: its entry is gone and its file deleted.
6. Elevated and normal windows of the same tool: a relay that is not elevated cannot read the start time of the
   elevated process, so it does not list that window and keeps its file (the pipe could not be opened anyway, its
   owner differs). Check that this holds and that the elevated window's file goes when it closes.

## Not verified

- The two close-time races of the relay (a bridge that ends between the choice of the connection and the
  registration of a request, or between the handshake and the swap) are fixed by reading, not by a test: they
  need a bridge that closes inside a window of a few instructions, which no test can hit reliably.
- The reader's sharing mode only matters on Windows (Linux never blocks a rename or delete over an open file), so
  no Linux test can guard it; step 2 of the Windows checks covers it in use.

- No WPF app was run; the document wiring of each tool (events, threads) is compiled only.
- Clients that ignore `notifications/tools/list_changed` keep the relay-only tool list after a pick made after the
  first `tools/list`; they need a reconnect. Claude Code honours the notification; others were not tried.
- The protocol version the relay answers when it handshakes on its own is the client's; a bridge connected later
  negotiates with the same parameters. A client and a bridge that disagree on the version were not tried.

## Left out

- No status indicator or UI shows the instance name of a window to the user; the list is for agents.
- The relay does not watch the folder: the agent asks with `list_instances`.

## Library candidates (IDEKit)

1. **A multi-instance relay in `Nickelony.Toolkit.Commands.Mcp`.** Any desktop app that can run twice has the same
   problem: one MCP client entry, several running windows. Proposed API: `CommandMcpRelay.RunAsync(CommandMcpRelayOptions)`
   with `ListInstances: Func<IReadOnlyList<CommandMcpInstance>>` (name, display name, process id, document, a
   selectable flag), and the two tools (`list_instances`, `select_instance`) served by the relay, the handshake
   replay, the merge of `tools/list`, `listChanged` and the error answers as built here; and on the server side an
   optional `CommandMcpServerOptions.Registry` that enters a started server in a per-user instance list
   (`CommandMcpInstanceRegistry`, folder-based as here, or keyed by the user pipe tag). This reshapes the current
   `CommandMcpRelay.RunAsync(string name)`, which would become the special case of a fixed name. The suite code to
   replace is `AgentInstanceRelay`, `AgentInstanceRelayTools`, `AgentInstanceRegistry` and `AgentBridgePipe` (the
   tool ids, display names and the order of the AI agents page stay in the suite as the instance metadata).
2. **At least: a public way to connect to a bridge by name.** `AgentBridgePipe` repeats the internal pipe prefix
   `nmcp` of `CommandMcpPipe`, because the library's relay only connects once, over the console streams. A public
   `CommandMcpRelay.ConnectAsync(string name, TimeSpan timeout, CancellationToken)` returning the verified,
   connected stream (or `CommandMcpPipe.PipeName` made public) would remove that copy; `AgentBridgePipe.ConnectAsync`
   would switch to it. The relay tests connect to real library servers, so a change of the prefix fails them.
