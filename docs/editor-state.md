# The state of Tomb Editor

Where the state of the program and of the open level is, how it is announced, and how a panel, a window, a command or
a test gets at it. No object has everything: each class names in its constructor the services that it uses. Paths are
relative to the repository root.

Related: [god-files.md](god-files.md) (how a command runs and where its logic goes).

## 1. The two lifetimes

| One for the program (singleton) | One for each open level (scoped) |
|---|---|
| the settings (`ISettings`) and what announces them (`ISettingsAnnouncer`) | the session itself (`LevelSession`: the level and an id) |
| the messenger (`IMessenger`), `ViewMessages` | the level document (`ILevelDocument`: unsaved mark, change notices, level settings) |
| the notifications (`INotificationService`) | the selection (`ISelectionService`) and its repair (`SelectionRepair`) |
| the mode, the tool, the action, the highlighted split (`IModeService`) | the other picks (`IPickService`: texture, items, bookmark, palette color, flyby sequence) |
| the state of the 3D view (`IViewportService`: fly mode, preview, hidden selection, a running drag) | the undo history (`EditorUndoManager`) |
| the requests to the 3D view (`ICameraRequests`) and to the main window (`IShellCommands`) | the lighting of the rooms (`ILevelLighting`), the fog of the script (`ILevelFogReading`) and the statistics (`ILevelStatistics`) |
| the colors of the sectors (`ISectorColoring`) | the way to rooms and objects (`RoomNavigation`) and the floor that the last selected enemy gets to (`IEnemyReachService`) |
| the autosave (`LevelAutoSave`) | the watcher of the level files (`LevelFileWatcher`) |
| the command host, the command groups, the key bindings, the palette | the classes that edit the level (`Rooms/`, `Objects/`, ...) and the services of the commands |
| the opener of levels (`ILevelOpener`), `DockPanels`, `ToolWindows` | `LevelWindows`, the dialogs that belong to one level |

The state services are in `TombEditor.Core`, one folder per subject with the interface, the service and its messages;
they need no WPF and have their tests in `Tests/TombEditor.Core.Tests`. What needs WPF or the undo history is in
`TombEditor`. Everything is registered in `TombEditor/Composition`, one `AddTombEditor<Slice>` method per file, and in
`TombEditorCoreServiceCollectionExtensions` for Core. `AddTombEditorState` is the state with all that changes it;
`AddTombEditor` adds the settings files, the command host, the palette, the keys and the autosave.

What a user copies implements `IClipboardData` and travels as bytes, because .NET has no binary serializer for other
types; it belongs to no level.

## 2. The level session

`ILevelSessionHost.Current` is the session of the open level, `null` before the first one. A session (`LevelSession`)
holds the level, an id and the scope of its services, and nothing else. It gets no properties for its services: that
would be the one object that has everything.

Every new, opened or imported level and every level of a batch build goes through `ILevelOpener.Open`:

1. The caller loads the level first, so a level that cannot be read leaves the open one alone.
2. The action under way ends.
3. The host makes the new session and makes it the current one. It starts the services that follow a level without
   being asked for (`AddStartedWithLevelSession`) and announces what was selected and picked in the old level and is
   gone (`ILevelSessionHandover`). Then it ends the old session, and with it every service that came from its scope.
4. The opener sends `LevelOpenedMessage`, then the selected room, the list of the rooms, the camera, the lists of the
   resources and the file name, and marks the new level as saved.

`EditorStart` opens the first level before a view is made, so a view always finds an open level.

Two rules keep closed levels out of memory and out of the way:

- A singleton takes no service of a level, but a handle on it, `ICurrent<T>`, and reads `Value` for each piece of
  work. It does not keep the value. A debug build and the tests check the scopes when they build the container.
- A service of a level takes `LevelSession` and the other services of the level directly. It ends with its scope:
  `Dispose` unregisters it and stops its work, and after that it announces nothing.

Work on another thread takes what it needs before the thread starts.

## 3. Messages

State changes in a service, by a method call. The service stores the new state first and then announces it on the one
messenger of the program (`StrongReferenceMessenger`); nobody uses `Messenger.Default`.

- A message is a sealed record of values, named for what happened (`SectorSelectionChangedMessage(Previous,
  Current)`). There are no commands and no questions on the messenger: those are methods.
- One message for each change, none for an equal value.
- A message reaches its recipients in the call that sends it. A recipient may change state again; everybody hears that
  message before the first one goes on. So `Current` in a message can be old, and who needs the latest value asks the
  service.
- No order among recipients is promised. What has to happen first is done by the service before it sends, or by a
  service of the session on the channel below.
- Messages are sent on the UI thread. A service whose callers work on other threads passes its messages to the
  `IUiDispatcher` of the container.
- What moves with the pointer (the highlight, the camera) has message types of its own.

**The channel of a session.** A change of the level is announced by its document (`ILevelDocument.Announce`, and the
named methods in `LevelDocumentNotices`), which marks the level as changed and then sends the message twice: first on
the channel of the session (`LevelSessionChannel`), where the services of that level hear it, then to everybody. So
the selection is repaired and the statistics are asked for before a view hears of the change, and the services of
another level never hear it. The selected rooms, the mode, applied settings and a finished compile go the same way
(`SendThroughSession`).

**A service of a session registers only on the channel (`RegisterInSession`), never plainly.** The messenger gives the
place of a recipient that left to the next one that registers. A plain registration that ends with its level would
leave a place in front of the views, and the next window that opens would hear a change before them.
`SessionServiceRegistrationTests` checks the rule.

**Views** hear messages through `ViewMessages`:

    messages.For(this)
        .On<ObjectSelectionChangedMessage>(static (view, message) => view.Show(message.Current))
        .On<LevelOpenedMessage>(static (view, _) => view.Reload());

A handler runs on the UI thread, and its exception goes to the program, so the next view still hears the message. Only
`LevelOpenedMessage` runs directly in the call, so the caller that opens a level gets the exception. The messenger
holds the view until `ViewMessages.Stop`, which its `Cleanup` or `Dispose` calls. Views hear a message in the order in
which they registered, but one that registers later takes the place of one that left; `ViewReactionTests` and the
other reaction tests record what the views of the window do in which order.

## 4. How new code gets its services

**An edit of the level** is a small class in the folder of its area, registered with `TryAddScoped` in the file of
that area. Its constructor takes the services of the level that it uses. It is given what it changes and does not read
the selection ([god-files.md](god-files.md), section 2).

**A command.** The entry of the command table names the class that does the work
(`InteractiveCommandTable.Body<RoomTagsDialog>(...)`), and the table gets it from the session of the open level when
the command runs. A command group lives as long as the program: it takes `ICurrent<IRoomServices>` and reads it in
each run.

**A window that belongs to one level** (the user ends it before the main window works again) is made by
`LevelWindows`: its view model takes the services of the level by constructor. What no container has, such as the
edited object, is an argument of `Create`.

**A window that stays open** while another level is opened is made by `ToolWindows`, from the container of the
program. Its view model takes `ICurrent<T>`, hears `LevelOpenedMessage` and ends its registrations in `Dispose`.

**A panel of the main window** is made by XAML with nothing in it. `DockPanels` attaches it: it makes the view model
with the services that its constructor names and hands it to `Attach`. The panel works from there until `Cleanup`,
also while it floats or its tab is hidden, and outlives levels, so its view model takes `ICurrent<T>`. A new panel
gets an `Attach` method in `DockPanels` and a line in `AttachTo`; the place of the line is the place in which it hears
messages.

**New state** goes to the service of its subject. If it has none, decide the lifetime by one question: is it still
right when another level is opened? Then write the interface, the service and its messages in a folder of
`TombEditor.Core`, with tests there.

Not wanted: a static way to the level or its services, a class whose purpose is to hand out several services, and a
service locator in new code. `AmbientAccessRatchetTests` and `SessionServiceAccessTests`
(`Tests/TombEditor.Core.Tests/Architecture`) fail when one appears.

## 5. How a test does it

- **A service of Core:** build a container from the `Add...` methods that it needs, with `ValidateScopes`, open
  `Level.CreateSimpleLevel()` in the host and record messages with a recipient of the test. These tests run on Linux.
- **Anything over the open level:** `Workspace` (`Tests/TombEditor.Tests/Infrastructure`) starts the services as the
  program does and opens a level. `Workspace.Create()` has a level with one room, `FixtureWorkspace.Create()` one with
  a bit of everything. `Get<T>()` gives a service of the open level or of the program, `Open` opens another level, and
  `MessageLog` records what a view would hear.
- **A command through the host:** `GroupHostRig` and `HostRuns`, over the services of a `Workspace`.
- **A view model or a panel:** `MakeWindow`, `MakeTool` and `MakePanel` make it as the program does.
- **The whole main window:** `SurfaceRig`.

A test asks the workspace for the service that it means and calls that. `Workspace` has short names for the services
that most tests need; it gets no methods for what a service can do.

`ClosedLevelMemoryTests` and `NoPanelKeepsAClosedLevelAlive` hold that nothing keeps a closed level in memory, and
`SecondLevelTests` that a view which was made in the first level works in the second.
