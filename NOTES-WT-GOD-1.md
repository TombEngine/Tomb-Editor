# NOTES-WT-GOD-1

Slice WT-GOD-1 of docs/wadtool-architecture.md (section 4.5): wad sessions, the two-slot workspace, the shared
session slot and the undo history per wad session. No agent command was added or changed;
`docs/agents/wadtool-commands.md` is current (`Tools/AgentReference --check` reports every file current).

## What was built

Commits, in order:

1. **Shared session slot** (`TombLib/TombLib.Workbench/DependencyInjection`): `SessionSlot<TSession>` (filled once),
   `AddSessionSlot<TSession>()` (TryAdd scoped slot and session; the session throws outside a scope of its kind) and
   `IServiceScopeFactory.CreateSession(create)` (makes the scope, makes the session over it, then fills its slot, so
   `create` must not resolve a service that takes the session; disposes the scope when the session cannot be made). Tomb Editor's `LevelSessionHost` and `AddLevelSessionServices` use it; `LevelSessionSlot` is gone.
   The only visible change in Tomb Editor is the text of the exception for a level service resolved outside a level
   scope (now generic); no test reads it. Test: `SessionScopeExtensionsTests` in `Tests/TombLib.Workbench.Tests`.
2. **Move only**: `WadArea` and `MainSelection` out of `WadToolClass.cs` into the new project `WadTool.Core`
   (net10.0, no WPF, root namespace `WadTool`, so no `using` changed). The solution lists it; WadTool references it.
   The ceiling of `WadToolClass.cs: lines` follows the move (396 to 384).
3. **WadTool.Core sessions** (`WadTool.Core/Sessions`, `WadTool.Core/Composition`):
   - `WadSession`: the wad and its service scope (`Services`, `IsClosed`); it does not know its role.
   - `IWadWorkspace` / `WadWorkspace`: `Destination`, `Source`, `Get(area)`, `MainSelection`, `Open(area, wad)`,
     `Close(area)`. `Open` makes the session, gives it the role, repairs the main selection (kept when the new wad
     holds the object, cleared otherwise), sends `WadSessionChangedMessage(Area, Previous, Current)`, then
     `MainSelectionChangedMessage` when the selection was cleared, then ends the old session. Setting
     `MainSelection` to another value sends `MainSelectionChangedMessage`. Disposing the workspace ends both sessions.
   - `AddWadToolMessenger()` and `AddWadSessionServices()` (TryAdd).
   - `Tests/WadTool.Core.Tests` (net10.0, runs on Linux, added to the solution and to `job_build.yml`):
     `WadWorkspaceTests` (a replace ends and unregisters the old session's services, the other role keeps its session,
     the same file in both roles is two sessions, the old session works while the change is announced, the main
     selection follows its role and wad, no message for a repeated selection or an empty role, a wad service outside
     a wad scope throws, disposing the container ends both sessions) and `WadToolCoreArchitectureTests` (plain .NET
     target; no `UseWPF`, `UseWindowsForms`, `FrameworkReference` or file `Reference`; project references exactly
     `TombLib.Data` and `TombLib.Workbench`; no UI assembly referenced by the compiled assembly).
   - The WadTool ambient ratchets count `WadTool.Core` with zero ceilings. `AmbientAccessScan.AssertProjectIsRead`
     takes the least number of sources as an optional argument (default 11, as before), because WadTool.Core has 8.
4. **WadTool onto the workspace**:
   - `WadToolClass` takes `IWadWorkspace`. `DestinationWad` and `SourceWad` read the session of their role and their
     setters open the wad in the role (`Close` for null) and raise the hub events in the order they had
     (`DestinationWadReplacedEvent`, the change events and the unsaved mark, then `MainSelectionChangedEvent` when the
     selection was in that role). `MainSelection` forwards to the workspace.
   - `WadHistory` is a scoped service of the wad session (`WadHistory.Of(session)`), keyed in the tracker by its
     session, made when a command of the destination first needs it, started at the unsaved state of the tool object,
     made the active history, and removed from the tracker when its session ends. The `DestinationWadReplacedEvent`
     case that cleared it is gone. `UndoAsync`/`RedoAsync` are static and act on the history the undo command gives.
   - `WadToolShell` and `WadContentService` take the workspace and read the destination's history at the start of
     each operation. An interactive operation that runs with no destination open (it tells the user and stops before
     its change begins) runs without a history, as it recorded nothing before.
   - Composition: `AddWadToolCommandContributors` registers the messenger and the wad sessions; the history is scoped;
     the undo options no longer resolve a history.
   - Tests: `ToolScope` (characterization) builds the tool, shell and content service from
     `AddWadToolCommandContributors`; `WadToolTestHost` builds with `ValidateScopes`, exposes `Workspace` and resolves
     `WadHistory` from the destination session (a test opens a destination first); tests that made the tool by hand
     use a `TestWorkspace` (a disposable container with the workspace, disposed by the test). Two undo tests changed where they read the history before any wad was open or after
     the destination was closed (`TheHistoryEndsWhenAnotherWadBecomesTheDestination` now checks that no destination
     and no undo command remain; `AnEditorThatCommitsIntoTheWadEndsTheHistory_...` takes the history after the open).
     New Linux tests in `Tests/WadTool.Tests/History/WadHistoryTests.cs`.
   - Ceilings lowered: `WadTool/WadToolClass.cs: lines` 376, `WadTool: WadToolClass` 127.

## Behaviour notes

- Hub events keep their order and count. One difference a subscriber could see: when a replace clears the main
  selection, the selection is already null while `DestinationWadChangedEvent` is delivered (before, the stale id was
  still there until the `MainSelectionChangedEvent` that followed). The stale id named no object of the new wad.
- The history of a new destination is made lazily, so the tracker has no active history between a replace and the
  first command that changes the wad; the undo commands are unavailable then, as they were with the cleared history.
  The new history starts dirty when the tool object's unsaved mark is set (a wad made at the start of the program,
  or a destination set without a save point), so an undo back over its first step keeps the mark, as the old
  `UnsavedChangesEvent` handling did (guarded by `AHistoryThatStartsOnAnUnsavedWad_KeepsTheMarkOverAnUndo`).
- Only the destination's session resolves a history: every change targets the destination and the unsaved mark it
  follows is the destination's. The registration of `WadHistory` enforces it: made in another session (the source),
  it throws `InvalidOperationException` instead of taking the tracker from the destination's history
  (`WadSessionScopeTests.TheSessionOfTheSourceHasNoHistory`).
- `WadToolClass.DestinationWad`/`SourceWad` keep the non-nullable type the callers were written against; the two
  CS8618 warnings of the old fields became two CS8603 warnings on the getters (same count in the file). Declaring
  them `Wad2?` would have added warnings in ten files outside this slice.

## Tests run on Linux

- Full solution build: 0 errors. No new warning in the touched files (compared with a `--no-incremental` build of
  WadTool against the base build; `WadToolClass.cs` as noted above; `WadToolShell.cs` lost two).
- `WadTool.Core.Tests`: 14 pass (`dotnet test`).
- `WadTool.Tests` through `run-tests-linux.sh --new`: no failure outside the baseline; the ratchets, the
  characterization (goldens unchanged), the operation tests and the new `WadHistoryTests` pass.
- `WadTool.Tests/Sessions/WadSessionScopeTests` (Linux): the scope-kind rule of section 4.2 over the real
  registrations. It walks every scoped registration that `ToolScope` builds from `AddWadToolCommandContributors`
  (the slot itself excepted): each resolves in the destination's session and throws `InvalidOperationException` in a
  plain scope and in the root (`ValidateScopes`). The editor-scope half comes with the editor sessions (WT-GOD-5). The
  check covers the registrations of `AddWadToolCommandContributors`, where the wad services are registered; the rest
  of `AddWadTool` registers WPF types, which cannot load on Linux, and has no scoped service today.
- `TombEditor.Core.Tests`, `TombLib.Workbench.Tests` (`SessionScopeExtensionsTests` pass): no new failure.
- `TombEditor.Tests` and `TombLib.Tests` (`--new`, which includes the repository hygiene rules): no failure outside the
  baseline.
- `dotnet run --project Tools/AgentReference -p:Platform=x64 -- --check`: every reference current.

## Check on Windows

Appended to `docs/windows-checks.md` ("WadTool wad sessions (WT-GOD-1)"):

- Run `WadTool.Tests` in full, especially the host tests that use the history and the wads: `WadToolUndoTests`,
  `WadToolUndoSafetyTests`, `WadToolShellStateTests`, `WadToolCommandTests`, `WadToolActionTests`,
  `WadToolAgentBridgeTests`, `WadToolAgentSwitchTests`, `WadToolAgentEndToEndTests`, `WadToolCompositionTests` (the
  container now has a scoped history; `ValidateOnBuild` and `ValidateScopes`), `WadToolStartupGraphTests`,
  `OptionsThemePickerTests`, `OptionsLocalizationTests`, `WadToolSettingsWiringTests`. Run `TombEditor.Tests`
  (`EditorForwardingTests` and the level session tests) and `TombLib.Workbench.Tests`.
- By hand in WadTool (Debug, so the container checks run): start with "make empty wad at startup"; remove an object,
  undo, redo; open another destination: Edit > Undo is unavailable and the title shows no unsaved mark; change it and
  undo back: the mark follows the saved point. Open a source: the undo of the destination stays. Select an object in
  the destination, open another wad that has the same slot: the selection stays; one without it: the selection and
  the preview clear. Select in the source and replace the destination: the source selection stays. Open the same
  file as destination and source and copy between them. Edit an object in the animation editor and accept: the
  history ends with the barrier as before. Save a new wad (it is reloaded): its old steps are gone. Close WadTool:
  the process ends.

## Not verified

- The WPF host tests and the program itself (Windows only).
- The disposal of the wad sessions at exit inside `DisposeAtExit` (it runs on a pool thread after the UI loop ended;
  a session's history leaves the tracker then, which raises its events with no window left).

## Duplicates and choices

- `WadSession` has the shape of `LevelSession` (wad or level, scope, `Services`, `IsClosed`, internal `Close`).
  Only the slot and the making of the scope are shared, as decided; each app keeps its typed session class and its
  host (`LevelSessionHost` has one current session, the workspace has two roles and the main selection). A shared base
  class would be the next step if a third session type appears.
- The messenger registration now exists three times (`AddTombEditorMessenger`, `AddTombIdeMessenger`,
  `AddWadToolMessenger`), kept per app as decided.
- `MainSelectionChangedMessage` is new beside `WadSessionChangedMessage`: the workspace owns the main selection, so
  it announces changes of it. Nothing listens yet; the hub subscribers move to it in WT-GOD-3.
- The workspace and the sessions follow TombIDE's rule that only the shell knows which session is in front: a
  session does not know its role.

## Library candidates (IDEKit)

None. The Toolkit tracker's keyed histories (`CreateHistory` with the session as key, `RemoveHistory`) covered the
history per session.

## Left out

Nothing of the slice. The hub subscribers still follow the tool object's events (WT-GOD-3), and the tool object
still forwards its wads and main selection to the workspace until its callers move.

## Review fixes

- Should: the scope-kind test over the real registrations is added (`WadSessionScopeTests`, above).
- Nit: the source session can no longer make a history (the registration checks the destination).
- Nit: the summaries of `CreateSession` and `SessionSlot` now say that the slot is filled after `create` returns.
- Nit: `TestWorkspace` is disposable, so the tests that make the tool by hand dispose its container.
