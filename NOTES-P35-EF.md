# P35-EF: view state, camera requests and shell requests out of Editor (slices E and F)

Item: docs/editor-state.md section 5 step 6 (slices E and F), following the section 5 checklist and the pattern of
P35-BC, P35-G and P35-D. Branch `agents/P35-EF`, cut from `ed1821231`. No agent command was added or changed, no
command id or schema changed and no agent-facing text changed, so there are no command ids and the agent references
were not regenerated. `Command.cs` is untouched; `EditorActions.cs` callers stay on the editor's forwarders.

## What was built

Commits, in order:

1. `Move the camera preview type to TombEditor.Core` - `CameraPreviewType` leaves `TombEditor/Editor.cs` for
   `TombEditor.Core/CameraPreviewType.cs` (namespace `TombEditor` kept), so the view state service can hold it.
2. `Move the shell commands interface to TombEditor.Core` - `TombEditor/Services/IShellCommands.cs` moves (git mv) to
   `TombEditor.Core/Shell/IShellCommands.cs`, namespace `TombEditor.Shell`.
3. `Move the view state and the camera and shell requests off the editor`
   - `TombEditor.Core/RequestTarget.cs` (internal): the one target a request service passes its requests to. The last
     attached target wins; disposing an earlier attachment keeps the later one; with none attached a request does
     nothing (as the legacy events did with no subscriber).
   - `TombEditor.Core/Viewport/` (namespace `TombEditor.Viewport`, no WPF, no Editor, no locator):
     - `IViewportService` / `ViewportService`: `FlyMode`, `CameraPreview`, `SelectionHidden`, set by `SetFlyMode`,
       `SetCameraPreview`, `HideSelection`; one immutable state record, one message per change and none for an equal
       value: `FlyModeChangedMessage`, `CameraPreviewChangedMessage`, `SelectionHiddenChangedMessage`.
     - `ICameraRequests` (`ViewCamera`, `ResetCamera`, `MoveCameraToSector`, `ToggleFlyMode`, `ToggleCameraPreview`)
       and the router `CameraRequests`, to which the 3D view attaches itself (`Attach(ICameraRequests)`).
   - `TombEditor.Core/Shell/`: `IShellCommands` is now the requests to the main window (`Quit`, `ToggleToolWindow`,
     `SwitchLayout`, `ActivateDefaultControl`, `ShowCommandPalette`, `SuspendRendering`, `ResumeRendering`,
     `ShowTexture`); the router `ShellCommands`, to which the main window attaches itself; `ShellActivatedMessage`,
     which the main window sends when it is activated (it was `Editor.Focus()`).
   - The selected flyby sequence is level state: `IPickService.FlybySequence` / `SelectFlybySequence` and
     `FlybySequenceChangedMessage` (session scoped, beside the other picks).
   - Registration: `AddTombEditorViewport` and `AddTombEditorShell` (Core, TryAddSingleton), called by
     `AddTombEditorState` (commit 9). `EditorServices` gained `Viewport`, `Camera` and `Shell`.
   - `TombEditor/Editor.cs`: no longer implements `IShellCommands`; its fields and members for fly mode, camera
     preview, hidden selection, the flyby sequence, the viewport camera and the requests are gone, and so are
     `MoveCameraToSectorEvent`, `SelectTextureAndCenterViewEvent` and `Focus()`. The other legacy event types stay
     for their subscribers.
   - `TombEditor/Editor.Forwarding.cs`: forwarders `SelectedFlybySequence`, `FlyMode`, `CameraPreviewMode`,
     `HiddenSelection`, `ToggleHiddenSelection`, `ViewportCamera` (was `GetViewportCamera`), the camera requests (the
     view first, then the legacy event), the shell requests (the legacy event first, then the window),
     `SelectTextureAndCenterView` (to `ShowTexture`, no legacy event any more); bridges
     `SelectionHiddenChangedMessage` -> `HideSelectionEvent` and `ShellActivatedMessage` -> `EditorFocusedEvent`.
   - `IEditorMode` keeps `FlyMode` and `CameraPreviewMode` read-only for the key gate.
   - `Panel3D` implements `ICameraRequests`, takes `IViewportService` and `CameraRequests` by constructor and attaches
     itself; it sets the view state through the service. Its handlers of the four legacy request events are gone.
     `MoveCameraToSector` moved into `Panel3DCamera.cs`. `CameraPreviewFrameEvent` and `FocusViewEvent` still reach it
     through the legacy hub.
   - `MainWindow` implements `IShellCommands` (in `MainWindow.Shell.cs`), attaches itself to `ShellCommands` and
     takes `Panel3D` from the services; its handlers of the legacy shell events are gone. The services come from one
     read of the locator at the start of the constructor (one `ServiceLocator` use fewer).
   - `TexturePanelViewModel.ShowTexture` replaces the handler of `SelectTextureAndCenterViewEvent`.
   - The rendering suspension in `EditorActions.cs`, `Undo.cs`, `RoomStructureUndoInstance.cs` and
     `LevelSettingsSnapshot.cs` calls `SuspendRendering` / `ResumeRendering` on the editor instead of raising the
     events by hand (same events, then the window).
   - The flyby timeline sets the selected sequence again after it refreshes its list on a new level or game version,
     so the pick of the new session follows what the timeline shows.
   - Tests (Linux, `Tests/TombEditor.Core.Tests`, over the container with scope and build validation):
     `Viewport/ViewportServiceTests.cs`, `Viewport/CameraRequestsTests.cs`, `Shell/ShellCommandsTests.cs`,
     `RequestTargetTests.cs`, and the flyby sequence in `Picks/PickServiceTests.cs`.
   - Tests (Windows parity, `Tests/TombEditor.Tests/EditorForwardingTests.cs`, 6 new): the view state is the
     service's and a hidden selection raises its legacy event once per change; the flyby sequence is the session's and
     a new level starts with none; a camera request reaches the view first and then the legacy subscribers; a shell
     request raises its legacy event first and then reaches the window; the activation of the main window reaches the
     legacy subscribers; requests with nothing attached still raise their legacy events.
   - `AmbientAccessRatchetTests`: `TombEditor: ServiceLocator` 98 -> 97.
4. `Move the sector coloring off the editor into a service of the program`
   - `TombEditor.Core/Viewport/ISectorColoring.cs` (`Info`, `SetPriority`) and `SectorColoringChangedMessage`.
   - `TombEditor/SectorColoringManager.cs` implements it over a UI timer, takes `ISettings` and `IMessenger`, and
     sends the message on each step of its animation and on a change of the colors in the settings.
   - Registration: `AddTombEditorSectorColoring` (TombEditor, as the manager needs WPF), called by
     `AddTombEditorState`; `EditorServices` gained `Coloring`.
   - Editor forwards `SectorColoringInfo` and `SetSectorColoringPriority`, and bridges the message to the legacy
     `SectorColoringManager.ChangeSectorColoringInfoEvent` (commit 8 put it back on the manager).
   - Callers: the trigger list and the sector options call `SetSectorColoringPriority` and `SectorTileRenderer` reads
     the info, through the forwarders (all three are made by their views, with no constructor injection);
     `Panel3DLevel` and `LookServices` (commit 7) take the coloring by constructor.
   - Test (Windows parity, 1 new in `EditorForwardingTests`): the coloring is the program's, and each step of the
     animation reaches the legacy subscribers.
5. `Detach the main window from the shell requests when it closes` - the attachment ends in `OnClosed`, beside the
   end of the window's subscription to the editor's events.
6. `Write the notes and the Windows checks of the view and shell move` - this file, `docs/windows-checks.md`,
   `docs/editor-state.md` (status line, section 0, rows E and F, the lifetime table of section 4, section 5 step 6).

Review fixes:

7. `Take the sector coloring of the look by injection` - `LookServices` is made by the container, so it takes
   `ISectorColoring` in its constructor instead of reading `Editor.SectorColoringInfo`. The agent reference
   (`TombEditorAgentReference`), whose catalog is described and never run, registers a describe-only coloring for it,
   beside its describe-only graphics device. `Editor.SectorColoringInfo` stays for `SectorTileRenderer`.
8. `Keep the legacy coloring event on the coloring manager` - the earlier commit had moved
   `ChangeSectorColoringInfoEvent` into `Editor` as a new nested type, which adds to the god object. It is
   `SectorColoringManager.ChangeSectorColoringInfoEvent` again, as before the item; the bridge, `Panel3D`,
   `Panel2DGrid` and the parity test name it there.
9. `Register the state services of the editor in one call` - `AddTombEditorState` (TombEditor/Composition) registers
   the messenger, the notifications, the level session host, the modes, the view state, the sector coloring and the
   shell requests: everything `EditorServices.From` reads. `AddTombEditor`, the editor's own small container and the
   rig of `EditorForwardingTests` call it, so the next slice adds its registration in one place.
10. `Share the recording view and window of the request tests` - `RecordingCameraView` and `RecordingShellWindow` in
    `Tests/Shared`, linked by `TombEditor.Core.Tests` and `TombEditor.Tests`, replace the two private copies of each.

## Lifetimes, and why

- Fly mode, camera preview, hidden selection: app-wide. They describe the one 3D view of the program, which outlives
  levels; the `Level` setter never reset them.
- Camera requests and shell requests: app-wide. They are routes to the one 3D view and the one main window, which are
  built once per run and attach themselves.
- Sector coloring: app-wide. It holds colors from the settings and an animation, no level data (section 4 left this
  open until E moved).
- Selected flyby sequence: session scoped. It names a sequence of the level's flyby cameras; a sequence number of one
  level means nothing in the next. The flyby timeline sets it again when it refreshes its list on a new level.

## Behaviour changes (intended or accepted)

- `HideSelectionEvent` is no longer raised when the hidden selection is set to the value it has, so the 3D view
  redraws less often during a color pick.
- The selected flyby sequence starts empty in a new level session; the timeline sets it from what it shows, as above.
- `MoveCameraToSector` with no selected room does nothing (it threw a null reference before).
- A request made directly on `ICameraRequests` or `IShellCommands` does not raise the legacy event; only the
  forwarders of the editor do, for the subscribers that remain.
- `MoveCameraToSectorEvent` and `SelectTextureAndCenterViewEvent` had no subscriber left but the view, and are gone.
- The editor's own small container (fixtures without a host) is never disposed, so its sector coloring keeps its
  settings subscription after the editor is disposed (the manager was disposed with the editor before). The program
  disposes it with its container. Kept after review: disposing that container would end the level session, which
  views that outlive a disposed editor still read, and the editor does not own the coloring in the program, so it
  cannot dispose it alone either. The cost is one settings handler per fixture editor.
- `view.look` in a test rig over `AddTombEditor` draws with the coloring of the rig's container instead of the one of
  the editor's own container; in the program both are the same one.

## What is left

- `CameraPreviewFrameEvent` (the frames of a flyby preview; it carries `FlybyFrameState` of the WPF flyby feature)
  and `FocusViewEvent` still go through the legacy hub.
- The callers of `ToggleCameraPreview` stay on the editor while the flyby timeline listens to
  `ToggleCameraPreviewEvent`; moving them means the timeline listens to `CameraPreviewChangedMessage` instead.
- `IEditorMode` stays for the key gate (fly mode and camera preview read-only).
- Callers that have no constructor injection (`PaletteGrid`, `FindTexturesWindowViewModel`,
  `MaterialObjectWpfContextMenu`, `Panel2DGrid.Input`, `Panel2DMap.Input`, `FlybyTimelineViewModel.Timeline`) stay on
  the forwarders.

## Tests run on Linux

- Full solution build: 0 errors; no new warnings in the touched files.
- `TombEditor.Core.Tests`: all pass (the Vulkan tests skip as before), again after the review fixes
  (`CameraRequestsTests` and `ShellCommandsTests` over the shared doubles).
- `Tools/CloudSession/run-tests-linux.sh --new TombLib.Tests TombEditor.Core.Tests TombEditor.Tests`: no failure
  outside the baseline. The 7 new `EditorForwardingTests` load WindowsBase and are added to
  `Tools/CloudSession/linux-test-baseline.txt`, as the other methods of that class.
- `TombLib.Tests` architecture and hygiene tests: pass. `Tools/ViewRender` builds.
- After the review fixes: full solution build, 0 errors; `run-tests-linux.sh --new TombEditor.Core.Tests` and
  `--new TombEditor.Tests`: no failure outside the baseline; `TombEditorAgentReferenceTests`: the three that run on
  Linux pass (the reference resolves `LookServices` over its describe-only coloring), the fourth is in the baseline;
  `Tools/AgentReference` builds.

## Check on Windows

- Run `EditorForwardingTests` (7 new methods, written on Linux and never run).
- Run `Agent/TombEditorAgentReferenceTests` (the reference and the program compose `LookServices` with different
  colorings) and `Composition/LookCommandTests`.
- Run `Characterization/*`, `CommandEffectsTests`, `CommandEffectsThroughTheHostTests` and `UndoRoundTripTests`
  without regenerating: no golden may change (`ToggleFlyMode`, `ShowCommandPalette`, the `Show*` tool windows,
  `SwitchLayout*`, `Quit`, the commands that reset the camera, the commands that suspend and resume rendering).
- Run `Surfaces/*`, `Composition/*`, `KeyBindings/*`, `Undo/*` and `Controls/Panel3D/LevelViewportTests`.
- By hand: fly mode with the key and the toolbar; camera preview from the context menu of a camera, the key, the flyby
  timeline and the flyby camera dialog; double-click reset camera; move the camera to a sector from the 2D grid, Find
  Textures and a trigger's context menu; a color pick hides the selection; pick a face's texture (the texture panel
  shows and centers it); the Window menu toggles and its check marks; the Layouts menu; File > Exit and the quit key;
  the command palette; the default control keys; a geometry drag (rendering pauses and resumes); switching to another
  program and back (the 3D view redraws); the sector coloring animation in the trigger list and the sector options;
  select a flyby sequence, open another level, then paste or add a flyby camera.

## Library candidates (IDEKit)

- None. `RequestTarget<T>` is small and specific to the request services of the editor.
