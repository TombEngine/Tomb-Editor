# P35-G: the notifications out of Editor (slice G)

Item: docs/editor-state.md section 5 step 2, slice G (`SendMessage` -> `MessageEvent`), following the section 5 checklist
and the section 3 pattern of P3-S1. Branch `agents/P35-G`, cut from `521e67994`. No agent command was added or changed
and no command id or schema changed; no agent-facing text changed, so the agent references were not regenerated.

## What was built

- `TombEditor.Core/Notifications/` (namespace `TombEditor.Notifications`, no WPF, no Editor, no locator):
  - `INotificationService`: `Notify(text, type, showWhileInactive = false)` and `Clear()`.
  - `NotificationService(IMessenger)`: refuses an empty text (`ArgumentException`; `Clear` is the call that removes
    the message), then sends one message per call. It keeps no state: the same text posted twice is shown twice, as
    before.
  - Messages (sealed records of values): `NotificationPostedMessage(Text, Type, ShowWhileInactive)` and
    `NotificationsClearedMessage`.
- Lifetime: app-wide singleton, registered by `AddTombEditorNotifications` (TryAdd) in
  `TombEditorCoreServiceCollectionExtensions`, which `AddTombEditor` and the editor's own small container call. Why
  app-wide (section 4): a notification holds no level data; its producers are app-wide components (the agent session
  backup, the start of the keys, the update check, the autosave report) that run before the first level or across a
  level change; section 4 puts the message service in the app-wide column. Resolving it from a session scope gives the
  same instance (tested).
- Editor forwards (`TombEditor/Editor.Forwarding.cs`): `SendMessage` moved there and forwards to the service (an
  empty or null text -> `Clear()`, otherwise `Notify`), and the bridge raises the legacy `MessageEvent` from both
  messages through `RaiseBridgedEvent` (new -> legacy only; no echo). `MessageEvent` stays in `Editor.cs` for its
  subscribers (the main window and the tests). The editor's internal uses (mode switch between the map and the 3D view
  clears the message; `EnsureNoResourceChangePending`) call the service. `RegisterSessionMessages` is now
  `RegisterServiceMessages`, since it registers more than the session's messages.
- `Editor` takes `INotificationService` by constructor (after `IMessenger`) in the two public constructors that take
  services; `Program.cs` passes the container's. `new Editor(sync, config, level)` builds it in its own container.
- `IEditorChanges` no longer has `SendMessage`: nothing used it through the interface, and new code takes
  `INotificationService` instead of reaching the notices through the Editor facade.
- Producers migrated to the service by constructor or at their entry point:
  - `TombEditorAgentSessionBackup` takes `INotificationService` instead of `EditorAccessor` (its only use of the editor).
  - `TombEditorKeys.Notify` resolves `INotificationService` from the provider it already gets (it no longer needs the
    editor to exist; with no main window yet nothing shows the message, as before).
  - `MainWindow` resolves `INotificationService` next to its other services (existing composition boundary) and posts
    the autosave failure through it; `UpdateActions.CheckForUpdatesAsync` takes `INotificationService` instead of
    `Editor` (its only use of the editor).
- Tests:
  - Linux: `Tests/TombEditor.Core.Tests/Notifications/NotificationServiceTests.cs` (real messenger, scope validation):
    one message per post also for the same text, clear sends no post, empty text refused, one instance shared by the
    root and every level session and still working after a session ended.
  - Windows parity (`Tests/TombEditor.Tests/EditorForwardingTests.cs`, rig now over the container's notifications):
    `SendMessage` posts once and raises `MessageEvent` once with the values; a post on the service reaches the legacy
    subscribers every time; `SendMessage()` clears (legacy event with no text, no post); a switch between the map and
    the 3D view clears, a switch between two 3D modes does not.
  - `TombEditorKeysStartTests` (two tests) record `NotificationPostedMessage` on the container's messenger instead of
    the editor's `MessageEvent`, because the keys now post through the container's service.
  - `SurfaceRig` builds the editor over the container's notifications too, so its main window and editor share them.
- `docs/editor-state.md`: status line, the G row of the inventory, `IEditorChanges` in section 0.

## Behavior changes (intended)

- An editor that was disposed has unregistered its bridge, so a `SendMessage` on it no longer reaches its
  `EditorEventRaised` subscribers (the same as for the sector selection since P3-S1).
- `SendMessage("", type, force)` clears with the default kind; before, the empty legacy event carried the given kind
  and `force`. Nothing calls it that way (the only empty call is `SendMessage()`).

## Tests run on Linux

- Full solution build: 0 errors; no new warnings in the touched files (rebuilt the four touched projects with
  `--no-incremental` and checked their warnings; the remaining ones in `Editor.cs` and `MainWindow.xaml.cs` are on
  lines this change did not touch).
- `TombEditor.Core.Tests`: 94 passed, 48 skipped, 0 failed (4 new tests pass).
- `TombEditor.Tests`: no failure outside `Tools/CloudSession/linux-test-baseline.txt` except the 4 new
  `EditorForwardingTests` methods (TypeInitializationException in `KeyboardLayoutDetector`, user32, like the existing
  ones of that class); they are added to the baseline.
- `TombLib.Tests` (including `RepositoryHygieneTests`): no new failure.

## Check by hand on Windows

- Run `Tests/TombEditor.Tests`: `EditorForwardingTests` (all, including the 4 new methods, 6 results),
  `KeyBindings/TombEditorKeysStartTests`, `Surfaces/*` (SurfaceRig changed), `Undo/*` and `Composition/*` tests that
  count `Editor.MessageEvent` (they go through the forwarder and the bridge now), `Characterization/*`.
- In the editor: trigger a toast (paste with an empty clipboard, Copy Script ID of an object, fly mode hint), the
  Room Properties dialog "applied" toast (shown while the dialog is active), switch to the 2D map and back (the toast
  is cleared), break the key bindings file (warning toast at start), Help > Check for Updates up to the download toast,
  and an autosave failure if one can be provoked (read-only folder).

## Left out, and why

- 27 producer files still call `Editor.SendMessage` (the forwarder): `EditorActions` (static, reaches the editor
  through `Editor.Instance`), the legacy command bodies and their helpers that get only `args.Editor` or an `Editor`
  parameter (`Command.cs`, `CommandRefusedException`, `RectangularRegion`, `SectorCommandWrappers`,
  `ObjectLegacyCommands`, `KeyboardDialogLauncher`, `DeletionNotice`, `AmbientLightEditor`, the two WPF context
  menus), the view models and views built with `Editor.Instance` (`FlybyTimelineViewModel` and its preview controller,
  `RoomOptionsViewModel`, `TexturePanelViewModel`, `RoomPropertiesWindowViewModel`, `ItemPropertiesView`), Panel3D and
  the 2D map, the undo classes (`EditorUndoManager`, `LegacyUndoBridge`, `LevelSettingsSnapshot`,
  `ResourceChangeScope`, `RoomStructureUndoInstance`) and `TombLauncher`. None of them can reach the service without a
  new path through the editor, a new locator use in a view, or a constructor change in Panel3D, EditorActions or the
  undo manager (other lanes and later slices rework those); section 3 lets them read through the forwarder until each
  is touched. The forwarder goes with its last caller.
- The main window still shows the toast from the legacy `MessageEvent`, not as a recipient of the messages: the
  legacy event is raised through the editor's synchronization context, so a post from a background thread still
  reaches the window on the UI thread; a direct recipient would need its own marshaling. It moves when the main window
  takes its view state from services.
- No UI-thread debug check in the service (as in P3-S1); the interface states that recipients run on the posting
  thread.

## Library candidates (IDEKit)

None: the messenger is CommunityToolkit.Mvvm and the registration is Microsoft.Extensions.DependencyInjection.
