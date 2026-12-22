# AG-62: session summary

Branch `agents/AG-62`, cut from `38d2da52e`. Built and compiled on Linux only; the full solution builds with 0 errors and
no new warnings in the touched files.

## What was built

### `edit.session-summary` (Tomb Editor)

A Query that lists the undo steps that agents made in this session, oldest first, for the user to review:

- each step: its number in the session, its name as the Edit menu shows it ("Agent: ..."), the id of the command that
  made it, what it changed (the rooms by slot and name, at most 20 with a count of the rest, and counts by kind:
  `geometry`, `roomProperties`, `roomsAdded`, `roomsMoved`, `roomsRestructured`, `objectsAdded`, `objectsDeleted`,
  `objectsMoved`, `objectsChanged`, `levelSettings`, `eventSets`, `luaNames`, `other`), whether it is applied or undone
  now, how many times it was undone and redone, who played it last (`user` or `agent`) and whether it is still in the
  undo history;
- filters `state` (applied or undone) and `room` (slot); paged with `offset` and `limit` (1 to 200, 50 by default);
  the answer counts the applied and undone steps of the whole session, the steps the journal dropped (it keeps the
  newest 1000), whether the session is open, and a fingerprint of its values.

It is on `TombEditorAgentRules.CommandIds` (History and view, after `edit.undo-own`), so it is recommended in Auto. Texts
in `TombEditor.json` (`Commands.AgentSession`); one sentence in the agent instructions names it.

### How the steps are followed

- `TombLib/TombLib.Workbench/AgentBridge/AgentSessionJournal.cs` (+ `AgentSessionStep.cs`): the journal, generic over
  what a tool records about a step and free of any editor type, so WadTool and SoundTool can use it. The history tells
  it of a step by the object that stands for it: `Record` (an agent step), `Played` (undo or redo, with who played it)
  and `Left` (the step left the history). A session opens at `Begin` or at the first step recorded after `End`,
  whichever comes first (the start of a session is posted to the UI thread and can arrive after the first edit), and
  drops the steps of the session before; the steps of an ended session stay readable until the next one.
- `TombEditor/Undo/LegacyUndoBridge.cs`: a new event `StepChanged` (`LegacyStepEventArgs`, `LegacyStepChange`:
  Recorded, Undone, Redone, Removed) raised from `Record`, `MoveEntry` (end of a play) and `ForgetEntry` (the entry was
  disposed by the history: cleared, evicted by depth, redo list ended, obsolete, barrier). `BeginRun` takes the command
  id, which the step (`LegacyStepEntry.CommandId`) records; `TombEditorUndoContributor.BeginRun` passes it. Nothing
  else of the bridge changed.
- `TombEditor/Undo/UndoStepChanges.cs`: reads what a step changed from its undo instances when it is recorded. Rooms
  are exact (slot at that time, or no slot for a room the step deleted); objects are counted per record, which is one
  per object for every command of the editor. To read this, a few `internal` getters were added to existing undo
  instances, with no change of behavior: `EditorUndoRedoBatch.Instances`, `MoveRoomsUndoInstance.MovedRooms`,
  `AddRemoveObjectUndoInstance.IsCreation`, `AddRemoveGhostBlockUndoInstance.IsCreation`,
  `RoomStructureUndoInstance.ChangedRooms`, `ObjectsDeletionUndoInstance.DeletedCount` / `DeletedFrom` (over the new
  `ObjectDeletionRecord.Count` / `Rooms`).
- `TombEditor/Agent/TombEditorAgentSteps.cs`: feeds the journal from `StepChanged` (only steps whose author is the
  agent are recorded; plays and removals of any step are passed on and the journal ignores the ones it does not know).
  The undo contributor attaches the bridge the first time it sees it (an optional constructor argument); the start of
  the bridge (`TombEditorAgentStartup`) makes it follow `TombEditorAgentSession`. It cannot take the session in its
  constructor: the session depends on the command host, whose undo contributor depends on this class.
- Commands in `TombEditor/Commands/AgentSession/` (ids, arguments, results, services, contributor), registered in
  `AddTombEditor`; the journal and `TombEditorAgentSteps` in `AddTombEditorAgent`.

The Editor god object is not touched; the level is read through `ILevelContext` from `EditorAccessor` in one place.

## Tests

Run on Linux:
- `Tests/TombLib.Workbench.Tests/AgentBridge/AgentSessionJournalTests.cs` (new, 4 tests): order and numbers, undo and
  redo with who played them, a step that left the history, unknown entries ignored, a new session and a start notice
  that comes after the first step, the cap and the dropped count. Passed.
- The whole of `TombLib.Workbench.Tests`: no failure outside `Tools/CloudSession/linux-test-baseline.txt`.
- `RepositoryHygieneTests` (TombLib.Tests): passed.

Need Windows (they build the editor and fail on Linux for want of `WindowsBase`, like the rest of `TombEditor.Tests`):
- `Tests/TombEditor.Tests/Composition/AgentSessionQueryTests.cs` (new): the English text and kind; steps of agents in
  order with command, rooms and kinds, user steps left out, no undo step of its own; undo by `edit.undo-own` and redo by
  the user followed with who played them, an undone step whose redo list a user step ended; filters, pages and refusals.
- `Tests/TombEditor.Tests/Undo/UndoStepChangesTests.cs` (new): objects created or deleted by the direction of their
  instance, a batch read instance by instance, the rooms of a move in slot order with a room outside the level last.
- `TombEditorAgentRulesTests`: `edit.session-summary` is counted as a Query and as a history command (left out of the strict
  runs, which need a run table entry; it has tests of its own).
- `Composition/Goldens/AgentCommands.txt`: the block of `edit.session-summary` was inserted after `edit.undo-own` with a scratch
  tool that calls `CommandDescriptor.Create` with the real argument and answer types from the built `TombEditor.dll`
  (the same tool reproduces the `seams.list` block of the golden byte for byte). `TE_UPDATE_GOLDENS=1` could not run here.
- `LegacyUndoBridgeTests`, `AgentUndoTests`, `UndoBridgeHostTests`: unchanged, but the bridge now raises an event from
  `Record`, `MoveEntry` and `ForgetEntry`; run them.

## Check on Windows

1. Run `Tests/TombEditor.Tests` (the tests above, the golden test, `LegacyCommandContributorTests`). If the golden fails,
   regenerate with `TE_UPDATE_GOLDENS=1` and review the diff: only the `edit.session-summary` block should be new.
2. Connect an agent, make a few edits (`rooms.add`, `geometry.raise`, `objects.add`, `objects.delete`, `rooms.move`),
   then `edit.session-summary`: the steps, their commands, rooms and kinds. Undo one with Ctrl+Z, redo it, undo it and
   make a change of your own: the summary follows (undone by user, then no longer in the undo history). `edit.undo-own`
   shows as played by agent. Disconnect and reconnect the agent: the next session starts empty.
3. `level.open` or `level.new` by the agent: the earlier steps show as no longer in the undo history.

## Left out / not verified

- WadTool and SoundTool: not done. Their undo is the Toolkit history directly, which tells no one when a given entry is
  undone, redone or dropped (only `Changed` without arguments and `RunCompleted` with a description), and WadTool does
  not record authors (`WadToolUndoContributor` opens its groups with `BeginGroup(title)`, without the author of the
  run). Following each step would need wrappers around every entry or a diff of the description lists, which is not
  cheap or reliable; see the library candidate below. The journal is ready for them.
- Objects are not named one by one (the undo instances keep their object private); the counts say how many.
- The command id of a step comes from the run; a step that no command run made (a gesture of the user) has none, but
  such steps are never an agent's.
- Nothing ran in the real app.
- `docs/agents.md` ("Where it stands") is left to the coordinator.

## Library candidates (IDEKit)

- **Entry notifications on `UndoHistory`** (`Nickelony.Toolkit.Undo`). Wanted: an event such as
  `UndoHistory.EntryChanged` with arguments `{ IUndoEntry Entry, UndoEntryChange Change (Recorded, Undone, Redone,
  Removed) }`, raised for each entry that is recorded, played or leaves the history (eviction, redo list ended, clear,
  barrier, obsolete), with the entry as a stable identity. General purpose: a history panel, a review of what an
  automation changed, telemetry or a collaborative history all need to follow single entries, and today a host can do
  it only by owning the entry class (as Tomb Editor's `LegacyStepEntry` does) or by diffing `UndoDescriptions`. It may
  reshape `Changed` (which has no arguments) into this event. Suite side: WadTool and SoundTool would feed
  `AgentSessionJournal` from it (with WadTool passing the author of the run to `BeginGroup`, which is suite work), and
  `LegacyUndoBridge.StepChanged` could be dropped in favor of it.
- **Who played a step.** `RunCompletedEventArgs` and the proposed event could carry the author of the play (the
  author the host gives to `UndoAsync`/`RedoAsync`, as `UndoIfAuthorAsync` takes one), so a host does not read it from
  an ambient value. Suite side: `LegacyStepEventArgs.Actor`, which reads `AgentRunOrigin.UndoAuthor` today.
