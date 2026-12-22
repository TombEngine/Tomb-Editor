# P35-D: mode, tool, action and highlighted split out of Editor (slice D)

Item: docs/editor-state.md section 5 step 5 (slice D), following the section 5 checklist and the pattern of P35-BC and
P35-G. Branch `agents/P35-D`, cut from `a9f0e93c5`. No agent command was added or changed, no command id or schema
changed and no agent-facing text changed, so there are no command ids and the agent references were not regenerated.

## What was built

Commits, in order:

1. `Move the editor actions to TombEditor.Core` - `TombEditor/EditorAction.cs` (`IEditorAction`,
   `IEditorActionPlace`, `EditorActionPlace`, `EditorActionRelocateCamera`) moves to `TombEditor.Core/EditorAction.cs`
   (git mv only; the namespace `TombEditor` stays, as for `EditorState.cs` beside it). The action is state of the
   service, which needs no WPF.
2. `Move the mode, the tool, the action and the split into a service`
   - `TombEditor.Core/Modes/` (namespace `TombEditor.Modes`, no WPF, no Editor, no locator): `IModeService` /
     `ModeService` (`Mode`, `Tool`, `Action`, `HighlightedSplit`; `SwitchMode`, `SelectTool`, `RestoreTool`,
     `SetAction`, `HighlightSplit`), one immutable state record, one message per change and none for an equal value:
     `ModeChangedMessage`, `ToolChangedMessage`, `ActionChangedMessage`, `HighlightedSplitChangedMessage`. Equality is
     the old setters' (a tool is equal when type, grid size and texture fixer are; an action by `Equals`). A split
     outside 0..9 is refused (`ArgumentOutOfRangeException`; every caller sets 0..9).
   - The reactions of the internal handler moved into the service and run before its message (bus rule 4):
     a switch clears the message between the 2D map and a 3D mode (`INotificationService.Clear`), discards the
     selected sectors of the current session when `InterfaceSettings.DiscardSelectionOnModeSwitch` is on, selects the
     tool that the new mode used last (`LastToolPerMode`, which the service now owns), and ends the sector highlight;
     a tool change is remembered for the mode and ends the highlight. The service reaches the selection of the
     current session at the call (`ILevelSessionHost.Current`), never by constructor (no captive dependency); before
     the first level it touches no selection.
   - The relight of a switch to the lighting mode (slice K, still in Editor) runs in the editor's bridge, on
     `ModeChangedMessage`, before it raises the legacy `ModeChangedEvent`.
   - The reaction of the configuration change ("the tool of the geometry mode, or of the texturing modes") stays in
     the internal handler and calls `RestoreTool`.
   - Registration: `AddTombEditorModes` (Core, TryAddSingleton), called by `AddTombEditor` and by the editor's own
     small container, which now registers the editor's settings.
   - `TombEditor/Composition/EditorServices.cs`: the editor takes its services as one record (`Sessions`, `Messenger`,
     `Notifications`, `Modes`; `EditorServices.From(provider)`), instead of a fourth service parameter; Program.cs,
     `SurfaceRig` and `EditorForwardingTests` pass `EditorServices.From(provider)`. Program resolves them from its
     own provider instead of the locator (three `ServiceLocator` uses fewer).
   - `TombEditor/Editor.Forwarding.cs`: forwarders `Mode`, `Tool`, `Action` (unannotated, as the other forwarders),
     `HighlightedSplit`; bridge (new -> legacy only, no echo): the four messages raise `ModeChangedEvent`,
     `ToolChangedEvent`, `ActionChangedEvent`, `HighlightedSplitChangedEvent`.
   - `TombEditor/Editor.cs`: the fields `_mode`, `_tool`, `_action`, `_highlightedSplit` and `_lastTools` are gone,
     and so are the mode and tool branches of `Editor_EditorEventRaised`. The `Level` setter ends the action through
     the service before the undo clear and the session change, as before.
   - `IEditorMode` no longer has `Mode`, `Tool` and `Action`, and `ISelection` no longer has `HighlightedSplit`:
     nothing used them through the interfaces, and new code takes `IModeService`.
   - Tests (Linux): `Tests/TombEditor.Core.Tests/Modes/ModeServiceTests.cs` (9 methods, 10 results) over the container
     with scope and build validation: one message per change, a grid size is another tool, each mode gets its tool
     back also in a new run, the reactions of a switch before its message and their order, a switch between two 3D
     modes, a tool remembered and the highlight ended before its message, no level yet, one service for every
     session, a split out of range.
   - Tests (Windows parity, `Tests/TombEditor.Tests/EditorForwardingTests.cs`, 4 new): the legacy order of a switch
     (`MessageEvent`, `SelectedSectorsChangedEvent`, `HighlightedSectorChangedEvent`, `ToolChangedEvent`,
     `ModeChangedEvent`) with a view that sees the sectors discarded and the tool restored when it hears the switch;
     the relight before a view hears a switch to the lighting mode; tool, action and split set on the editor are the
     service's and raise their legacy event once; a new level ends the action first while its subscribers see the old
     level, and keeps the mode and the tool. They load WindowsBase and are added to
     `Tools/CloudSession/linux-test-baseline.txt`, as the other methods of that class.
   - `AmbientAccessRatchetTests`: `TombEditor: ServiceLocator` 101 -> 98.
3. `Write the notes and the Windows checks of the mode and tool move` - this file, `docs/windows-checks.md`,
   `docs/editor-state.md` (status line, section 0 `IEditorMode`, row D, the lifetime table of section 4, the editor
   constructor recipe of section 4, section 5 step 5).

## Lifetimes, and why

- Mode and tool: app-wide. The `Level` setter never reset them, so they survive a new level; the tool of each mode
  is kept in the settings (`UiStateSettings.Last*Tool`); section 4 puts them in the app-wide column.
- Highlighted split: app-wide. It follows a key that is held down and is no level state (section 1); the `Level`
  setter never reset it.
- Action: app-wide, ended by the `Level` setter before the session changes. A session-scoped action would die with its
  session, but the legacy `ActionChangedEvent` must still come before the undo clear and the session change, so its
  subscribers see the old level (the review fix of P35-BC); a scoped service could only announce the end once the new
  session is current, or would need the same explicit call in the setter. The action is also set and read by
  app-wide entry points only (the legacy commands, Panel3D, `ObjectServices`), which can take an app-wide service by
  constructor.

## Behaviour changes (intended or accepted)

- A switch to the lighting mode that keeps the tool, while sectors are highlighted and rooms wait for a relight, now
  sends the highlight event before the room lighting events (it came after them). Every reaction still runs before
  the views hear the switch. When the tool changes, the order is the same as before (the tool's highlight end came
  first already). The command goldens have no highlight, so they cannot see it.
- A split outside 0..9 throws.
- The service starts with the tool that the geometry mode used last, so the editor no longer raises a
  `ToolChangedEvent` during its own construction (only its internal handler was subscribed then).
- An editor that was disposed has unregistered its bridge, so changes made on the service no longer reach its legacy
  subscribers (as for the other moved slices).
- `SurfaceRig` registers the settings of its editor in its container; before, a resolve of `ISettings` from that
  container started the settings host of the user's files.

## Tests run on Linux

- Full solution build: 0 errors. `Tools/ViewRender` (not in the solution) builds. No new warnings in the touched files
  (TombEditor rebuilt with `--no-incremental`; the CS8632 warnings of `Editor.cs` are on `BeginResourceChange`, which
  this change did not touch).
- `TombEditor.Core.Tests`: 272 passed, 49 skipped (Vulkan), 0 failed, ratchets included; the 10 new results pass.
- `TombEditor.Tests` through `run-tests-linux.sh --new`: no failure outside the baseline (the 4 new
  `EditorForwardingTests` methods are in it now).
- `TombLib.Tests` RepositoryHygiene and Architecture: 21 passed.

## Check on Windows

Tools: Git and the .NET 10 SDK x64; a GPU driver with Vulkan 1.1 to start the editor.

- Run `Tests/TombEditor.Tests` `EditorForwardingTests` (all; the 4 new methods were written on Linux and never run).
- Run the characterization goldens without `TE_UPDATE_GOLDENS` (`Characterization/*`, `CommandEffectsTests`,
  `CommandEffectsThroughTheHostTests`, `UndoRoundTripTests`): no golden may change; in particular `Switch2DMode` and
  the other `Switch*Mode` goldens (`SwitchLightingMode` holds the tool event, the room lighting events, then the mode
  event), `CancelAnyAction*`, `HighlightSplit1` to `9`, `SwitchTool1` to `14` and `NewLevel`. A difference is a bug of
  this change: report it, do not regenerate.
- Run `Surfaces/*` (`SurfaceRig` changed), `Composition/*` (the program's services, including `IModeService`, pass
  the checks of a Debug build), `KeyBindings/*`, `Undo/*`, `EditorLightingGatewayTests`, `WpfLightingRegressionTests`,
  `Controls/Panel3D/LevelViewportTests` (Vulkan).
- By hand: see docs/windows-checks.md, "Mode, tool, action and highlighted split".

## Left out, and why

- Call sites: Mode (about 50 uses in 14 files), Tool (about 182 in 27) and Action (19 in 8) still read and write
  through the Editor forwarders. Most are in `Command.cs`, `EditorActions.cs` and the Panel3D partials (the GF lanes
  rework those; GF-09 moves the Modes group and `SwitchToolOrdered` into this service), in view models built with
  `Editor.Instance` (`ToolboxViewModel`, `ObjectBrushToolboxViewModel`; they need services from a view-model factory)
  and in command groups over `EditorAccessor` (`ObjectServices`, `NavigationServices`, `LegacyCommandStates`). A
  command group cannot take the container's `IModeService` yet: the test rigs `GroupHostRig` and `HostRuns` pair an
  editor that has its own small container with a container of their own, so the group would change another mode than
  the editor shows. That moves when those rigs build their editors over the container's services.
- `ObjectBrushSettingsChange` (and `ObjectBrushSettingsChangedEvent`) stays on Editor. It holds no state: it is a notice
  that the brush settings changed, and the settings (`ISettings.SettingChanged`) already announce that. Its five
  callers and three subscribers (`Panel3D`, `ToolboxViewModel`, `ObjectBrushToolboxViewModel`) move to the settings'
  own notices together, which changes how the toolboxes refresh and can only be checked on Windows; it is not mode or
  tool state, so it was left for a change of its own (with the toolbox view models).
- No UI-thread debug check in the service (as in the other slices).

## Library candidates (IDEKit)

None: the messenger is CommunityToolkit.Mvvm and the registration is Microsoft.Extensions.DependencyInjection.
