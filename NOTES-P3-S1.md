# P3-S1: level session skeleton and the sector selection slice out of Editor

Item: docs/editor-state.md section 5 steps 0 and 1 (sections 3 and 4). Branch `agents/P3-S1`, cut from `275b9e3de`.
No agent commands were added or changed (the item adds none); no command ids.

## What was built

Commits, in order:

1. `Move LastSelectionType to TombEditor.Core Selection` - the enum moves unchanged from `TombEditor/Editor.cs` to
   `TombEditor.Core/Selection/LastSelectionType.cs` (namespace `TombEditor.Selection`). The new namespace
   `TombEditor.Selection` hides the test record `TombEditor.Tests.Characterization.Selection` from test files in other
   namespaces (CS0118), so 20 test files name it `Characterization.Selection`. Mechanical, no behavior change.
2. `Add the level session and the sector selection service to TombEditor.Core`
   - `TombEditor.Core/Selection/`: `ISectorSelectionService` (`Selected`, `Highlighted`, `LastKind`, `Select`,
     `Clear`, `Highlight`, `NoteObjectSelected`), `SectorSelectionService` (one immutable state record in one cell,
     `Volatile` reads, commit then send, no message for an equal value, `LastKind = Sector` for an equal non-empty
     selection as before, ignores every change and sends nothing once disposed), `SectorSelectionChangedMessage`,
     `SectorHighlightChangedMessage`.
   - `TombEditor.Core/Sessions/`: `LevelSession` (scope, `Level`, `Id`, `IsClosed`; closed only by the host),
     `ILevelSessionHost` (`Current`, `Open(Level)`), `LevelSessionHost` (new session, set `Current`, send
     `LevelSessionChangedMessage(Previous, Current)`, then close the previous scope; `Dispose` closes the current one),
     `LevelSessionChangedMessage`.
   - `TombEditor.Core/Composition/TombEditorCoreServiceCollectionExtensions.cs`: `AddTombEditorMessenger` (TryAdd
     `StrongReferenceMessenger`) and `AddLevelSessionServices` (TryAdd singleton host, TryAdd scoped selection).
   - `TombEditor.Core.csproj` gains `CommunityToolkit.Mvvm` and `Microsoft.Extensions.DependencyInjection.Abstractions`
     (no WPF); `TombEditor.Core.Tests.csproj` gains `Microsoft.Extensions.DependencyInjection`.
   - Linux tests: `Tests/TombEditor.Core.Tests/Selection/SectorSelectionServiceTests.cs`,
     `Tests/TombEditor.Core.Tests/Sessions/LevelSessionHostTests.cs` (real messenger, scope validation).
3. `Make Editor forward the sector selection to the level session`
   - `Editor` is `partial`; `TombEditor/Editor.Forwarding.cs` holds the forwarders `SelectedSectors`,
     `HighlightedSectors` and `LastSelection` (now get-only) to the current session's `ISectorSelectionService`, and
     the bridge: `Editor` registers on the messenger (lambda registrations, no new public members) and raises
     `SelectedSectorsChangedEvent` / `HighlightedSectorChangedEvent` from the two messages, and rebinds its service on
     `LevelSessionChangedMessage`. Only new-to-legacy; no legacy-to-new rows exist yet, so there is no table.
   - `Editor` takes `ILevelSessionHost` and `IMessenger` by constructor. `Level` reads `Current.Level`; the `Level`
     setter calls `Open(value)` instead of storing a field, and no longer resets the sector selection by hand (the new
     scope starts clean). The fields `_level`, `_selectedSectors`, `_highlightedSectors` and `LastSelection` are gone.
     The internal reactions call the service: room change and `SelectRoom` -> `Clear`, mode switch with
     `UI_DiscardSelectionOnModeSwitch` -> `Clear`, mode/tool change -> `Highlight(None)` (null-tolerant: the
     constructor sets the tool before the first session), `SelectedObject` with a spatial object ->
     `NoteObjectSelected`.
   - `new Editor(sync, config, level)` builds a small Core container of its own, so the fixtures and
     `Tools/ViewRender` compile and behave as before. That container is deliberately not disposed with the editor:
     disposing it would close the session and make `Level` null for views that outlive a disposed editor (the main
     window of the surface tests is never closed). `Editor.Dispose` unregisters the editor from the messenger.
   - `Program.cs` passes the container's host and messenger and builds the provider with `ValidateScopes` in Debug.
     `AddTombEditor` calls `AddTombEditorMessenger` and `AddLevelSessionServices`.
   - Consumers: `Panel3DMouseDown` (the only writer of `LastSelection`) calls `NoteObjectSelected` on the session's
     service, resolved at the click from `ILevelSessionHost`, which `MainWindow` passes to the new
     `Panel3D(ILevelSessionHost)` constructor. All other readers (Panel3D mouse handlers, EditorActions, Command.cs,
     StatusBarViewModel, SectorCommandWrappers, LegacyCommandStates, NavigationServices, ...) still read and write
     through the Editor forwarders, which section 3 allows until each is touched.
   - No new `Editor.Instance` use, no `Editor.Instance.SomeService` accessor, no bus commands or queries.
   - Windows parity tests: `Tests/TombEditor.Tests/EditorForwardingTests.cs`; added to
     `Tools/CloudSession/linux-test-baseline.txt` because `new Configuration()` needs user32.
   - `docs/editor-state.md`: status line, `Open` replaces `Replace`, and the rule for test rigs (below).

4. `Fix the review findings of the level session item` (review of the three commits above)
   - `SurfaceRig` builds its container first and the editor over the container's `ILevelSessionHost` and
     `IMessenger` (scope validation on), so the editor, the main window and the 3D view share one session, as in the
     program. Before, the 3D view of the rig (and the Vulkan `LevelViewportTests`, which take the rig's host) read a
     host with no session, and a click on a spatial object never made it the last selection there. The rig disposes
     the editor before the container.
   - `Panel3DMouseDown` no longer skips `NoteObjectSelected` silently when the host has no session: a picked object
     means the editor has a level, so a missing session is a wiring error and throws `InvalidOperationException`
     with a message that says so. The file gains `#nullable enable`; its two warnings are fixed (`Room? newRoom`,
     and the gizmo branch uses the matched `PickingResultGizmo` and `_gizmo?.`, as the gizmo picking comes only from
     an existing gizmo).
   - `Editor.Forwarding.cs`: the editor takes the selection service of a session that its host already has (an
     editor built over a host whose current session is for the same level gets no `LevelSessionChangedMessage`);
     the registrations are wrapped; the bridge raises through `RaiseBridgedEvent`, which in Debug counts the depth of
     nested message-to-event chains and logs (NLog, Debug level) a chain deeper than 4 (design bus rule 5). The
     counter is debug-only state of the bridge that the design asks for, not new editor state.
   - `docs/editor-state.md` section 4: the `Level` setter calls `Open(value)` (no `Replace` any more).

## Behavior changes (intended)

- Replacing the level no longer raises a `SelectedSectorsChangedEvent` (selection -> None) before
  `LevelChangedEvent`; the new session simply starts with nothing selected. Every subscriber of that event
  (LegacyCommandStates, Panel3D, StatusBarViewModel, TriggerListViewModel, Panel2DGrid) also refreshes on
  `LevelChangedEvent` or the `SelectedRoomChangedEvent` that the level change raises. Check by hand (below).
- `LastSelection` resets to `None` with a new level (it used to survive a level change).
- A selection service whose session ended ignores changes silently (design section 4: dropped at the source).

## Tests run on Linux

- `TombEditor.Core.Tests`: all pass (32 passed, 45 skipped as before), including the 11 new tests.
- `TombEditor.Tests`: full run; the only failures outside the baseline were the 8 new `EditorForwardingTests` results
  (TypeInitializationException in `KeyboardLayoutDetector`, user32), now listed in the baseline.
- `TombLib.Tests`: not affected by this change (no TombLib file touched).
- Full solution build: 0 errors; no new warnings in touched files (rechecked after the review fixes).
- After the review fixes: `TombEditor.Core.Tests` again 32 passed, 45 skipped; `TombEditor.Tests` fails exactly the
  same 1295 results (all WPF or user32 loads) as at the commit before the fixes, compared result by result from trx.
- `SurfaceRig` and `Panel3DMouseDown` changes of commit 4 need Windows (WPF, and Vulkan for `LevelViewportTests`):
  run `Surfaces/*` and `Controls/Panel3D/LevelViewportTests` there; a click on an already selected spatial object
  must now make it the last selection in the rig.

## Check by hand on Windows

- Run `Tests/TombEditor.Tests` `EditorForwardingTests` (8 results) and the whole project, especially
  `Surfaces/*` (SurfaceParityTests, CommandStateRelayTests), `RoomStructureUndo/*`, `Characterization/*` and
  `Controls/Panel3D/LevelViewportTests` (Vulkan-gated; its `LevelPanel` now gets the rig container's host).
- In the editor: select sectors, Ctrl-click and plain click spatial objects, then raise/lower with the keys (the
  target follows the last selection: sectors vs object); switch modes with "Discard selection on mode switch" on and
  off; New/Open a level with sectors selected and check the status bar, the sector options panel and the trigger list
  show no stale selection; undo/redo room structure edits that restore a selection.
- Debug build start-up: `ValidateScopes` is on; any root resolution of a scoped service now throws.

## Left out, and why

- App-wide entry points still read the selection through the Editor forwarders (`EditorAccessor` command groups,
  `LegacyCommandStates`, `SectorCommandWrappers`, `NavigationServices.cs`, `CommandStateRelay`, the agent commands).
  Moving them to `ILevelSessionHost` needs the test rigs to share one host with their editor: `SurfaceRig` does now
  (its 3D view reads the host), but `GroupHostRig`, `HostRuns`, `FixtureEditor` and the tests that build `new XServices(new EditorAccessor(() => editor))`
  create the editor with its own small container, so a command group that read the container's host would see no
  session there. The rule is now in docs/editor-state.md section 4; do the rig change together with the first such
  consumer (the selection mask item reworks these readers anyway).
- Panel3D's 79 reads (mouse handlers, Panel3DLevel, ToolHandler) are not rebound to a `_sectors` field on
  `LevelSessionChangedMessage`; only the one write that had to change moved. Same for `StatusBarViewModel` (session
  view-model factory) and `EditorActions` (selection as a parameter).
- Undo instances restore through `Editor.SelectedSectors`, which forwards to the service, so messages are sent; they
  were not changed to take the service.
- The UI-thread debug check of design rule 3 is not added: test rigs create the editor on one thread and run commands
  on a dispatcher thread, and that cannot be verified here.
- `SectorSelection` keeps its shape (no `Region`); the selection mask is the next item.

## Library candidates (IDEKit)

None: the messenger is CommunityToolkit.Mvvm and the scopes are Microsoft.Extensions.DependencyInjection.
