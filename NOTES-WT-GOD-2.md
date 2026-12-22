# NOTES-WT-GOD-2

Slice WT-GOD-2 of docs/wadtool-architecture.md (section 4.5, marked done there): the configuration and the settings
reach their readers by constructor instead of through the tool object, and the messages for the user go through a
notification service per window, so a message is shown only by the window that posted it. No agent command was added
or changed; `docs/agents/wadtool-commands.md` is current (`Tools/AgentReference --check`).

## What was built

### Notifications (WadTool's own copy, `WadTool/Notifications`)

- `INotificationService.Notify(text, type)`: what an operation or a view model posts to. `NotificationService`
  implements it and raises `Posted` (a `Notification(Text, Type)` record) for the window that owns it; an empty text
  throws.
- The main window's service is a singleton of the container (`NotificationService`, also registered as
  `INotificationService`, in `AddWadToolCommandContributors`). `MainWindow` takes it by constructor and shows its posts
  over the main preview. The shell, `ConversionResultReporter` and the startup loads of `Program` post to it.
- Each editor view model owns one (`Notifications`): the mesh, static, skeleton and animation editors. Their windows
  (or, for the animation editor, the view model's own popup) show what is posted to it. The `MessageRaised` events of
  the mesh, static and skeleton editors are gone: their own messages go through `Notifications` too, so a window has
  one way to be told.
- `WadToolClass.SendMessage` and `WadToolClass.MessageEvent` are deleted, with the five hub branches that showed every
  message in every window. The legacy undo stack (`WadToolUndoManager`) no longer forwards its "undo ignored" message
  to the hub; the animation and mesh editors listen to `UndoManager.MessageSent` while they are open and show it.
- The interactive layer reports to the window that called it: every `WadActions` method that reported now takes an
  `INotificationService` (the shell passes the main window's, an editor passes its own). `AnimationEditor` takes the
  notifications of its window by constructor for its integrity checks.
- Cores (`WadFileService`, `WadContentService`, `WadObjectOperations`, ...) reported nothing through the tool object
  before; they still throw or return, and the commands' reporters turn the result into a message.

### Configuration and settings by constructor

- The container registers the live `Configuration` of the settings session (`AddWadToolCommandContributors`).
- `WadToolClass.Configuration` and `WadToolClass.Settings` are deleted. The tool object takes the configuration by
  constructor only to size the editors' undo stack.
- By constructor: `MainWindow` (session), `WadToolShell` (session, notifications), `WadToolDialogs` (session),
  `WadFileService` (session), `WadContentService` (configuration), `OptionsWindowViewModel` (session, in place of the
  tool object), `ConversionResultReporter` (notifications), the editor view models (`MeshEditorWindowViewModel`,
  `StaticEditorWindowViewModel`, `SkeletonEditorWindowViewModel`, `AnimationEditorWindowViewModel`: configuration),
  `AnimationEditor` (configuration and notifications), `WpfAnimatedTextureMapView` (configuration).
- The panels take it in their `InitializeRendering` (their constructor is the parameterless one of a control):
  `PanelRenderingMesh`, `PanelRenderingStaticEditor`, `PanelRenderingSkeleton`, `PanelRenderingAnimationEditor`, and
  `PanelTextureMap.Initialize`. The gizmos of the skeleton and animation editors read the configuration of their panel,
  as the static editor's gizmos already did. The view models no longer set `panel.Configuration` a second time.
- The tool windows of the animation editor (state changes, anim commands, replace anim commands, animation fixer) read
  the configuration of the `AnimationEditor` they are given; their `Tool` property, which only served the window
  placement, is now `Configuration`.
- `WadActions` is static: its methods take the configuration (or the settings session, for the ones that record recent
  files) and the notifications as parameters. Signatures changed: `LoadWad`, `LoadWadOpenFileDialog`, `SaveWad`,
  `LoadReferenceLevel`, `UnloadReferenceLevel`, `ChangeSlot`, `CopyObject`, `EditObject`, `EditLuaProperties`,
  `CreateObject`, `ImportAnimationFromXml` (no tool object any more), `ImportAnimationFromModel` (no tool object any
  more), `EditSkeleton`, `ExportMesh`, `ImportMesh`.

### Behaviour

Unchanged for the user, apart from the point of the slice: a message is shown only by the window that posted it
(before, every open editor and the main window showed every message). The characterization goldens are unchanged.

### Tests

- `AnimationEditor_FrameCountsAndIntegrityCheck` (characterization, Linux) now gives the editor notifications of its
  own and asserts that its warning reaches them and not the main window's: the guard of "shown only by the window that
  posted it".
- `ToolScope` has a detached settings session, its configuration and the main window's notifications; `Messages`
  collects the posts of those notifications (the characterization asserts on it as before).
- `WadToolTestHost.Notifications` gives the main window's notifications of the container.
- `WadToolCompositionTests.TheToolObjectIsOneInstanceThatTheNarrowInterfacesShare_AndTheReadersGetTheLiveConfigurationAndTheNotificationsOfTheMainWindow`
  (renamed, also in the Linux baseline under the new name): the container gives the live configuration of the session,
  and what the operations post is what the main window shows.
- `WadToolSettingsWiringTests`: the test of the session that the tool object carried is now `ADetachedSessionKeepsTheGivenConfigurationInMemory`; the
  test that saved through the tool object's session was deleted (`WadToolSettingsTests.ASessionFillsItsConfigurationFromTheStore_AndSavesOnlyWhatChanged`
  covers the session).
- The other tests follow the new constructors and signatures.

### Ratchets

| Ratchet | Key | Ceiling before | Now |
|---|---|---|---|
| God file | `WadTool/WadToolClass.cs: lines` | 396 | 370 |
| God file | `WadTool/WadToolClass.cs: nested event types` | 21 | 20 |
| God file | `WadTool/WadActions.cs: lines` | 1011 | 1015 (raised) |
| God file | `MeshEditorWindowViewModel.cs: lines` | 1552 | 1560 (raised) |
| God file | `AnimationEditorWindowViewModel*.cs: lines` | 2621 | 2633 (raised) |
| Ambient | `WadTool: WadToolClass` | 128 | 113 |

The three raises are the wiring that the hub did implicitly: `WadActions` names the notifications and the
configuration of its caller (two usings, two parameter lines of `CopyObject`); the mesh and animation editors hold the
configuration and their notifications, and listen to the messages of the undo stack while open. The editor view
models are split in WT-GOD-6, and `WadActions` goes in WT-GOD-4.

## Tests run on Linux

- `WadTool.Tests` through `Tools/CloudSession/run-tests-linux.sh WadTool.Tests`: 131 pass, 16 skip, 176 fail; every
  failure is in `Tools/CloudSession/linux-test-baseline.txt` (the renamed composition test updated there). The
  ratchets, the characterization (goldens unchanged) and the settings tests pass.
- `Tools/AgentReference --check`: every reference current.
- Full solution build: 0 errors; no new warning in the touched files.

## Check on Windows

Appended to `docs/windows-checks.md` ("WadTool configuration by constructor, a notification service per window"):

- Run `WadToolCompositionTests`, `WadToolStartupGraphTests`, `WadToolShellStateTests`, `WadToolActionTests`,
  `MeshEditorWindowViewModelTests`, `WadToolStaticEditorTests`, `WadToolUndoSafetyTests`, `OptionsThemePickerTests`,
  `OptionsLocalizationTests`, `WadToolAgentSwitchTests` and the `Controls` panel tests.
- Start WadTool in Debug: the window opens with its stored placement, the recent wads list fills, the reference project
  of the options loads.
- Messages per window: a copy from the source shows its popup over the main preview; a message of the mesh, static,
  skeleton or animation editor shows in that editor only, not in the main window; an ignored undo in the mesh editor
  shows in the mesh editor.
- Options and editor toggles are kept across a restart; the last used geometry and animation presets are preselected.

## Not verified

- Everything that needs WPF: the windows, the popups and the tests listed above. The routing was checked by reading
  each caller and by the Linux characterization of the animation editor.

## Notes for the merge

- WT-GOD-1 changes the tool object's wad setters, `WadHistory` and composition at the same time. Expected conflicts are
  mechanical: the registration of `WadToolClass` in `AddWadToolCommandContributors` (it now takes `Configuration`),
  the constructor of `WadToolClass`, the constructors of `WadToolShell`, `WadFileService` and `WadContentService`, and
  `ToolScope`. After the merge, run the two WadTool ratchets: a failing one names the new count.
- WT-EXPORT changes `WadActions.ExportMesh`: here only its signature and the two reports changed (the tool object is
  still passed; the configuration and the notifications were added).

## Duplicates and choices

- Tomb Editor's `INotificationService` (TombEditor.Core) posts on the app messenger for its one main window. WadTool's
  copy raises an event of the window's own service instead: every window has a service, so a messenger message would
  need a sender filter in every window, and an editor has no messenger until WT-GOD-5. The owner kept per-app copies.
- Reading the configuration through the settings session (`WadToolShell`, `WadToolDialogs`, `MainWindow`): these
  classes need the session too (recent files, Options, save at close), and the session owns the live configuration;
  registering both and taking both would give two names for one object.
- The view models of the animation editor's tool windows read `AnimationEditor.Configuration` rather than a
  constructor parameter of their own: the `AnimationEditor` is the state of the editor that opened them and is given by
  constructor; WT-GOD-5 makes it an editor session.

## Library candidates (IDEKit)

None.

## Left out

- The thread of the sender: `WadActions.ExportMesh` still reports a failed export from its worker thread (it now posts
  to the notifications of the editor, whose window shows it on the thread that posted); posting off the UI thread
  fails as before. WT-EXPORT reworks that method.
- The `MessageSent` of the legacy undo stack is heard by the editor that is open; the stack itself moves to the editor
  sessions in WT-GOD-5.
