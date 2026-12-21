# NOTES-WT-GOD-3

Slice WT-GOD-3 of docs/wadtool-architecture.md (section 4.5, marked done there): the state of a wad moves off the tool
object into its session, the reference level gets a service, `IWadDocument` and `IWadSelection` read those services,
and the app-wide subscribers of the hub follow messages. No agent command was added or changed;
`docs/agents/wadtool-commands.md` is current (`Tools/AgentReference --check` reports every file current).

## What was built

Commits, in order:

1. **WadTool.Core: the document state and the tree selection of a wad session.**
   - `WadTool.Documents.WadDocumentState` (scoped in the wad session, `WadDocumentState.Of(session)`):
     `HasUnsavedChanges`, `FileName` (null for a wad without a file), `NotifyChanged()` (marks unsaved, then sends
     `WadChangedMessage(Session)` and `UnsavedChangesMarkedMessage(Session, true)`, in that order, the state committed
     first), `MarkUnsaved()` and `MarkSaved()`. Every mark is announced, also to the value it had: a mark set again
     records one more change that no undo step holds (the history needs it to keep the saved point out of reach), and
     a mark cleared again records a save, which can give the wad another file name (the title and the agent instance
     list need it). A new session starts without unsaved changes. The state does not know its role: a change of the
     source marks the source, which nothing reads.
   - `WadTool.Selection.WadTreeSelection` (scoped, `WadTreeSelection.Of(session)`): `Objects` and `Set(ids)`, which
     sends `TreeSelectionChangedMessage(Session, Previous, Current)` only when the ids differ in content or order. A
     replaced wad starts with nothing selected; each role has its own.
   - Both are registered by `AddWadSessionServices` (TryAddScoped); they take their `WadSession` by constructor, so the
     slot makes them throw outside a wad scope.
   - Tests (`Tests/WadTool.Core.Tests`, real messenger, `ValidateScopes` and `ValidateOnBuild`):
     `Documents/WadDocumentStateTests` (order of the two messages with the state committed, every mark announced, a
     replaced wad starts clean and the other role keeps its state, the file name, no state outside a wad scope or after
     the session ended) and `Selection/WadTreeSelectionTests` (only a change is announced, order counts, per role, a
     replaced wad starts empty). The registrations and the recorder of the existing workspace tests moved to
     `Infrastructure/CoreServices.cs`, which the three test classes share.
2. **WadTool: the readers and the hub subscribers onto the services and messages.**
   - `IReferenceLevelService` / `ReferenceLevelService` (`WadTool/Services`, app singleton): `Level`, `Load(path)`
     (loads the project without textures and wads, remembers it in `Configuration.Tool_ReferenceProject`),
     `LoadRememberedProject()` (the start-up load, when the file exists), `Unload()` (forgets the project), and the
     internal `Replace(level)` (the tool object's setter forwarded to it until the review fix, commit 4). A change sends
     `ReferenceLevelChangedMessage(Previous, Current)`, once per real change. It lives in WadTool because it writes the
     configuration, which is a WadTool type.
   - `IWadDocument` and `IWadSelection` are implemented over the services by `WadWorkspaceDocument` and
     `WadWorkspaceSelection` (`WadTool/Services`); `IWadDocument.EditorEventRaised` is gone. The tool object no longer
     implements either.
   - Moved to messages: `WadToolCommandContributor` (follows the six messages once, unregisters in `Dispose`),
     `WadToolShell` (Save As latch; unregisters in `Dispose`), `MainWindow` (trees, statistics, preview, title, reference
     label, recent list; unregisters on close), `WadToolStartup` (the destination file in the agent instance list; a
     small follower that unregisters when the window closes), `WadHistory` (follows `UnsavedChangesMarkedMessage` of
     its own session; `RunUnrecorded` ends the history when the wad was marked unsaved while the operation ran, which
     every change does).
   - Callers migrated in the files touched: `WadToolShell`, `MainWindow` (all three parts; it no longer takes the tool
     object), `WadHistory`, `WadContentService` (no longer takes the tool object), `WadContentCommandContributor`
     (takes `IWadDocument`).
   - The tool object (`WadToolClass`) forwards for `WadActions.cs`, the editors and `WadFileService`:
     `DestinationWad`/`SourceWad` (a destination that it replaces is marked unsaved, as before), `ReferenceLevel`,
     `WadChanged(area)`, `MainSelection`, `HasUnsavedChanges`, `ToggleUnsavedChanges`. It raises the two hub events
     that remaining subscribers follow from the messages: `DestinationWadChangedEvent` (the animated textures context)
     on a change of the destination's content or of the wad in the role, and `ReferenceLevelChangedEvent` (the
     animation editor). Deleted: `Get/SetSelectedObjects`, `IWadChangedEvent`, `DestinationWadReplacedEvent`,
     `SourceWadChangedEvent`, `MainSelectionChangedEvent`, `SelectedObjectsChangedEvent`, `UnsavedChangesEvent`.
   - Tests (Linux, through `ToolScope`): `Services/ReferenceLevelServiceTests`, `WadToolClassForwardingTests` (the
     replace is announced then marked unsaved and the loader clears it; the editors hear one change per change of the
     destination and none for the source), `Features/Main/WadToolShellSaveAsTests` (a recipient of the mark reads Save
     As available, whichever recipient runs first), and two in `History/WadHistoryTests` (a change that no step holds
     keeps the mark over an undo also when the wad was unsaved already; an editor that marks the wad ends the history
     with a barrier, one that changes nothing or changes the source does not). `ToolScope.DestinationChanges` counts
     `WadChangedMessage` of the destination; `WadToolTestHost.SelectInTree` replaces the tool's `SetSelectedObjects`
     in the Windows tests. Two composition tests were rewritten and renamed (Linux baseline updated):
     `TheToolObjectAndTheReferenceLevelAreOneInstanceEach_...` and
     `TheSelectionIsWhatTheTreesOfTheOpenWadsReport_AndTheDocumentIsTheStateOfTheDestination`.
3. **Docs**: section 4.5 marks the slice done; `docs/windows-checks.md` has the checks below.
4. **Review fixes: one reference level loader, and the shell reads the facades.**
   - The reference level has one loader, `IReferenceLevelService`. `WadActions.LoadReferenceLevel(referenceLevel,
     owner, path)` asks for the project when no path is given and calls `Load(path)`; `WadActions.UnloadReferenceLevel`
     is deleted and the shell calls `Unload()`. The callers that loaded through the tool object's setter now load
     through the service: the shell's Load/Unload reference commands, `Program.cs` (the `-r` argument, which has a
     path, calls `Load` directly) and the animation editor's sound toggles (the view model takes the service from
     `WadActions.EditObject`). The tool object's `ReferenceLevel` is a `Level?` getter only, so no second way to set
     the level remains; `ReferenceLevelService.Replace` stays internal for `Load`, `Unload` and the tests that need a
     level without a project file.
   - `WadToolShell` takes `IWadDocument`, `IWadSelection` and `IReferenceLevelService`: delete and copy read the tree
     selection through `IWadSelection.GetSelectedObjects`, and `CanSave` and the Save As latch read the unsaved mark
     through `IWadDocument`. The tool object's `HasUnsavedChanges` forwards to `IWadDocument`, so the expression lives
     once, in `WadWorkspaceDocument`.
   - Test: `ReferenceLevelServiceTests.TheCommandsOfTheMainWindowLoadAndUnloadThroughTheService_...` writes a project,
     loads it with the shell's command and unloads it: the tool object reads the loaded level, the project is
     remembered and then forgotten, and each change is announced once. `WadActionsCoverageTests` drops the deleted
     operation.

### Ratchets

| Ratchet | Key | Ceiling before | Now |
|---|---|---|---|
| God file | `WadTool/WadToolClass.cs: lines` | 352 | 314 |
| God file | `WadTool/WadToolClass.cs: nested event types` | 20 | 15 |
| God file | `WadTool/WadActions.cs: lines` | 1015 | 1021 (see below) |
| God file | `WadTool/WadActions.cs: methods` | 20 | 21 (see below) |
| God file | `WadTool/Features/Dialogs/AnimationEditor/AnimationEditorWindowViewModel*.cs: lines` | 2633 | 2636 (raised on purpose) |
| Ambient | `WadTool: WadToolClass` | 112 | 78 |
| Ambient | `WadTool: EditorEventRaised subscriptions` | 13 | 7 |

The two `WadActions.cs` ceilings were red at the base commit: the merge of WT-EXPORT added `ExportMeshInBackground` and
`ReportMeshExportError` (1,035 lines, 22 methods) and did not move them. The ceilings are set to the measures, which
the review fix lowered (one reference level loader). The animation editor's view model grew by three lines on purpose:
it takes the reference level service (a using, a field, the assignment), so its sound toggles load through the one
loader.

## Behaviour notes

- The order a view depends on is kept: a replace through the tool object announces the session
  (`WadSessionChangedMessage`, then `MainSelectionChangedMessage` when the selection left), then marks the new
  destination unsaved; the loader clears the mark after. A change of the content sends `WadChangedMessage` before the
  mark (pinned in `WadDocumentStateTests` and `WadToolClassForwardingTests`). No order among recipients is promised
  (editor-state.md section 2, rule 4): the one place that depended on it, the Save As latch of the shell read by the
  command availability, now updates itself when it is read as well as on the messages (pinned by
  `WadToolShellSaveAsTests`).
- The unsaved mark belongs to the destination's session: with no destination open, `HasUnsavedChanges` is false (the
  tool object kept a mark set by the last close). Nothing shows it then: Save is unavailable and the title is
  "WadTool". Closing the destination no longer sets a mark; the main window updates its title on the session change.
- The tree selection belongs to the session: a replaced wad starts with nothing selected, until its tree reports.
  Before, the ids of the old wad stayed readable until then. A test that selects and then replaces the wad (a save of a
  new wad reloads it) now reads an empty selection; none was found in the Windows tests, which can only be run there.
- Every load of the reference level (the start-up load of the remembered project, the menu and the label, the `-r`
  argument and the animation editor's sound toggles) goes through `IReferenceLevelService.Load`, which loads with a
  `ProgressReporterSimple` instead of the null reporter of the old `WadActions` load: the loader's notes go to the log,
  and a warning of the room loader, which takes a non-null reporter, is logged instead of throwing. A failed load
  still throws to the caller and changes nothing, as before.
- The characterization goldens are unchanged.

## Tests run on Linux

- `WadTool.Core.Tests` (`dotnet test`): 22 pass.
- `WadTool.Tests` through `Tools/CloudSession/run-tests-linux.sh --new WadTool.Tests`: no failure outside
  `Tools/CloudSession/linux-test-baseline.txt`. The ratchets, the characterization (goldens unchanged),
  `WadSessionScopeTests` (which now also resolves the document state and the tree selection in every scope kind), the
  history and the new tests pass.
- `dotnet run --project Tools/AgentReference -p:Platform=x64 -- --check`: every reference current.
- Full solution build: 0 errors; no new warning in the touched files (WadTool built with `--no-incremental` and compared
  with the base build: `MainWindow.xaml.cs` lost two, `WadToolClass.cs` lost its CS8618; after the review fix the
  reference level getter is `Level?`, so no CS8603 replaces it, and the new lines of `WadActions.cs`, `WadToolShell.cs`
  and the animation editor add none).

## Check on Windows

Appended to `docs/windows-checks.md` ("WadTool wad state on services and messages (WT-GOD-3)"):

- Run `WadTool.Tests` in full, especially `WadToolCompositionTests` (two renamed tests), `WadToolShellStateTests`,
  `WadToolCommandTests`, `WadToolActionTests`, `WadToolUndoTests`, `WadToolUndoSafetyTests`, `WadToolKeyBindingTests`,
  `WadToolAgentBridgeTests`, `WadToolAgentSwitchTests`, `WadToolAgentEndToEndTests`, `WadToolStartupGraphTests` and
  `WadToolWindowBindingTests`.
- By hand in WadTool (Debug): with "make empty wad at startup" the title reads "WadTool - Untitled*"; open a
  destination: tree, statistics, title and recent list follow; select in both trees: preview, buttons and the
  Selection menu follow; change, save, Save As to another name: title and the agents' instance list show the new name;
  load and unload the reference project (menu and label), restart: it loads again; accept an editor: the history ends
  with the barrier, cancel one: it does not; change the notes after an undoable change, undo: the title keeps the mark;
  Tools > Animated textures still follows a change of the destination; the animation editor sees a reference level
  loaded from its playback.

## Not verified

- Everything that needs WPF: the main window, the Windows tests listed above, the agent instance list. The routing was
  checked by reading each subscriber and by the Linux tests of the services, the forwarders and the history.

## Duplicates and choices

- `WadDocumentState` and `WadTreeSelection` are concrete classes with a static `Of(session)`, the shape of
  `WadHistory.Of`; the design's `IWadTreeSelection` name became the class, since nothing needs a second implementation.
- `IReferenceLevelService` is in WadTool, not WadTool.Core: it remembers the project in WadTool's `Configuration`.
- `WadWorkspaceDocument` and `WadWorkspaceSelection` are the facades of section 4.1 over the services; they read the
  sessions at each call and keep no session.
- The tool object raises its two remaining hub events from the messages (new to legacy only, no echo), as Tomb
  Editor's `Editor.Forwarding.cs` does. It invokes the hub directly, since the messages are sent on the UI thread.
- TombIDE's messenger pattern (explicit `Register<TRecipient, TMessage>` with static handlers, `UnregisterAll` at the
  end of the recipient) is followed. The source generator of `RegisterAll` cannot reach a private nested recipient,
  so the startup follower registers explicitly too.

## Library candidates (IDEKit)

None.

## Left out

- `WadFileService` still reads and replaces the wads through the tool object's forwarders: its open, new and save move
  with the file operations of `WadActions` (WT-GOD-4), where the replace-time unsaved mark that the Save As latch
  relies on can be redesigned with them. The rule has two more homes that WT-GOD-4 should redesign together with it:
  `MainWindow.ShowInitialState` marks the start-up empty wad unsaved itself (`WadDocumentState.Of(...).MarkUnsaved()`),
  and `MainWindow.Tree.cs` (`treeDestWad_MetadataChanged`) sets the mark through `ToggleUnsavedChanges`.
- `WadToolAnimatedTexturesContext`, `AnimatedTextureChanges`, `WadToolDialogs`, `Program.cs` and the editors keep using
  the tool object (dialogs and editors are WT-GOD-4 and WT-GOD-5); the animated textures context and the animation
  editor hear the bridged hub events.
- The six editor view models keep their hub subscriptions (editor signals, WT-GOD-5).
