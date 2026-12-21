# NOTES-WT-GOD-5

Slice WT-GOD-5 of docs/wadtool-architecture.md (section 4.5, marked done there): editor sessions, the editors still
modal. A launcher opens every item editor in an editor session on the wad session of its target; each editor session
has its own undo stack and messenger; the editor signals leave the hub of the tool object; the tool windows of the
animation editor belong to its session. No agent command was added or changed; `docs/agents/wadtool-commands.md` is
current (`Tools/AgentReference --check` reports every file current).

## What was built

Commits, in order:

1. **WadTool.Core: editor sessions.**
   - `WadTool.Sessions.EditorTarget` (abstract record: `Session`, `Wad`, `Document`) with `WadObjectTarget(session,
     id)`, `WadTarget(session)` and `ParentEditorTarget(parent)` (a nested editor: the wad session and document of its
     parent).
   - `EditorSession` (`IDisposable`): `Target`, `Services` (its own DI scope), `Messenger` (the keyed scoped messenger
     `EditorSession.MessengerKey`), `IsClosed`. Disposing it ends its nested sessions first, then its scope.
   - `WadEditorSessions` (scoped in the wad session, `WadEditorSessions.Of(session)`): `Open(target)` (refuses a target
     of another wad session, a closed parent, a disposed wad session) and `Sessions`. Replacing a wad ends its editor
     sessions, nested ones first.
   - `AddEditorSessionServices()`: the `EditorSession` slot, `WadEditorSessions`, and the keyed editor messenger, which
     resolves only in an editor session.
   - Tests (`Tests/WadTool.Core.Tests/Sessions/EditorSessionTests.cs`, real messenger, `ValidateScopes`): two editors
     own their state and messengers, no editor signal reaches the program messenger, ending one leaves the other,
     replacing a wad ends its editors (nested ones too) but not the other role's, a nested session ends before its
     parent and has the same document, the target carries the document, an editor is opened by its own wad only, and a
     service that takes its editor session throws in every other scope kind.
2. **WadTool: the editors in editor sessions.**
   - `IEditorLauncher` and `EditorLauncher` (`WadTool/Services`, app singleton):
     `EditObject()`, `EditSkeleton()`, `ShowMeshEditor(focus)`, and the nested `EditMesh(parent, mesh, owner)` and
     `ChooseMesh(parent, owner)` that the static and skeleton editors call. It replaces `WadActions.EditObject`,
     `WadActions.EditSkeleton` (both deleted) and `IWadToolDialogs.ShowMeshEditor` (deleted); `WadToolShell` calls it.
     `Edit` opens the session, shows the editor, ends the session, then, for an accepted editor, reports the change
     (`WadDocumentState.NotifyChanged`), as `WadActions.EditObject` did with `WadChanged`. The mesh editor reports its
     own changes when it closes, as before.
   - `WadToolUndoManager` is scoped in the editor session (`WadToolUndoManager.Of(session)`), takes the editor
     messenger and the configuration, and sends `UndoStackChangedMessage` on that messenger. The tool object no longer
     holds an undo manager; Options no longer resizes one (each editor reads the depth when its session opens).
   - Messages of an editor (`WadTool/Editors`): `UndoStackChangedMessage`, `AnimationChangedMessage`,
     `CurrentAnimationChangedMessage`, `AnimCommandsPreviewedMessage`, `PlaybackToggledMessage`,
     `StateChangePlayedMessage`. The animation editor, its anim commands, state changes, replace anim commands and
     animation fixer windows send and follow them on the messenger of the editor session (`AnimationEditor.Messenger`,
     with `AnimationChanged` and `PlaybackToggled` on the model).
   - Control events replace the hub between a panel and its view model: `PanelRenderingAnimationEditor.MeshSelected`
     and `GizmoPicked`, `PanelRenderingMesh.ElementChanged`, `PanelRenderingSkeleton.BonePicked` and
     `BoneOffsetMoved`, `PanelRenderingStaticEditor.SelectedLightChanged` and `LightsChanged`. The panels take the
     game version of the wad (and the mesh panel the undo stack) instead of the tool object.
   - The reference level reaches the animation editor as `ReferenceLevelChangedMessage` on the program messenger; the
     hub's `ReferenceLevelChangedEvent` is deleted.
   - `EditorToolWindows` (scoped in the editor session, over `DialogHost`): the anim commands and state changes windows
     are shown, found and activated through it, and it closes them when the animation editor closes (before the save,
     as `CloseTools` did) or when the session ends.
   - The editors read their target: the static, skeleton, sprite sequence, animation and mesh editors take the session
     (or its target) instead of a `Wad2` and the tool object's destination; they mark the document of the target
     unsaved instead of `ToggleUnsavedChanges`. The static, skeleton and mesh editors still take the tool object for
     the `WadActions` mesh prompts (`ImportMesh`, `ExportMesh`) and the animated textures, which stay as they are.
   - `WadToolClass` keeps `DestinationWadChangedEvent` (the animated textures context) and its forwarders; every editor
     event, `RaiseEvent`'s editor helpers and `UndoManager` are deleted.
   - Tests (Linux): `Services/EditorLauncherTests` (an accepted editor reports the change once, after its
     session ended; a cancelled editor reports nothing; an editor that throws still ends its session; the undo stack of
     an editor speaks only on its own messenger and ends with its session), `Sessions/WadSessionScopeTests` (every
     scoped service of the program resolves in exactly one kind of session, a wad session or an editor session, and
     throws in a plain scope and the root; the undo stack and messenger of an editor session are its own). The test
     doubles have `TestEditorLauncher` (strict in `ToolScope`); `ToolScope.OpenEditor` and `EditAnimations` and
     `WadToolTestHost.OpenEditor` open editor sessions for the tests that drive an editor. The existing editor,
     characterization and panel tests construct the editors in a session.
3. **Docs**: section 4.5 marks the slice done; `docs/windows-checks.md` has the checks below.
4. **Review fixes.**
   - TombLib.WPF: `DialogHostServiceCollectionExtensions.AddDialogHost(registerDialogs)` registers the dialog catalog,
     the dialog service (also as `IDialogService`) and `DialogHost`, as `WPFInitializer` did inline; `WPFInitializer`
     calls it (no behaviour change), so a test container registers the host the same way instead of a copy.
   - `WadToolCompositionTests` registers the host with `AddDialogHost(WadToolDialogCatalog.Register)`, so
     `ValidateOnBuild` resolves `EditorLauncher` and `EditorToolWindows`; `WadToolTestHost` always registers it (the
     program's catalog with `realDialogs`, so `WadToolStartupGraphTests` resolves the real launcher, or the views that
     a test passes in `registerDialogs`).
   - `AnimationEditorToolsTests` is rewritten against `EditorToolWindows`: the real animation editor view model in an
     editor session of the test host closes the tool windows that its session showed; with none open it changes
     nothing; ending an editor session closes its tool windows and leaves another editor's open. The old tests made
     the view model uninitialized and showed the tools straight on the host, which now throws in `OnClosed`.
   - `EditorLauncher` moved to `WadTool/Services` beside its interface, as `WadToolDialogs` sits beside
     `IWadToolDialogs` (several slices call it, so it is no slice of `Features/Dialogs`); its tests moved to
     `Tests/WadTool.Tests/Services`.
   - `docs/wadtool-architecture.md` (Option D) now says that the mesh chooser is the mesh editor in a nested session.

### Ratchets

| Ratchet | Key | Ceiling before | Now |
|---|---|---|---|
| God file | `WadTool/WadToolClass.cs: lines` | 314 | 144 |
| God file | `WadTool/WadToolClass.cs: nested event types` | 15 | 1 |
| God file | `WadTool/WadActions.cs: lines` | 986 | 919 |
| God file | `WadTool/WadActions.cs: methods` | 19 | 17 |
| God file | `WadTool/Features/Dialogs/MeshEditor/MeshEditorWindowViewModel.cs: lines` | 1560 | 1559 |
| God file | `WadTool/Features/Dialogs/AnimationEditor/AnimationEditorWindowViewModel*.cs: lines` | 2636 | 2633 |
| Ambient | `WadTool: WadToolClass` | 78 | 37 |
| Ambient | `WadTool: EditorEventRaised subscriptions` | 7 | 1 |
| Ambient | `WadTool: DialogHost.Current` | 3 | 0 |

The two view models grew while the hub dispatch became one handler per message; they were trimmed back under their
ceilings (the panel events are not unsubscribed, since the panel and the view model end with the window; the ceiling
comment of WT-GOD-3 went with its raise).

## Behaviour notes

- Same prompts and windows: the editors open over the same owner, inside the same history barriers of the shell, and
  the launcher returns without a message when the main selection is not an object of the destination, as `EditObject`
  did. The "You must have a wad loaded" branch of `EditObject` could not be reached (it ran after the check for a
  selected object) and is gone. `EditSkeleton` threw when nothing or no moveable was selected; the command is
  unavailable then, and the launcher returns instead.
- The change of an accepted editor is reported after its session ended (`WadChangedMessage`, then the unsaved mark),
  so the history's barrier and the views see no open editor. A cancelled editor reports nothing.
- Each editor has its own undo stack: closing the animation editor or the mesh editor no longer calls `ClearAll` on a
  shared stack; the stack ends with the session. A nested mesh editor (Edit mesh in the static or skeleton editor,
  Choose mesh in the skeleton editor) has its own stack too, so its undo no longer mixes with its parent's. The mesh
  editor still clears its own stack when it selects another mesh.
- The undo depth of an editor is read from the configuration when its session opens; Options no longer resizes a live
  stack (no editor is open while Options shows, since the editors are modal).
- The order of the animation editor's reactions is kept per signal (transform fields, timeline, list item; undo flags,
  then the saved mark; gizmo pick, then the saved mark). The tool windows close before the save, as before.
- The characterization goldens are unchanged.

## Tests run on Linux

- `WadTool.Core.Tests` (`dotnet test`): 30 pass.
- `WadTool.Tests` through `Tools/CloudSession/run-tests-linux.sh --new WadTool.Tests`: no failure outside
  `Tools/CloudSession/linux-test-baseline.txt` except the new Windows test
  `EndingAnEditorSessionClosesItsToolWindows_AndLeavesThoseOfAnotherEditorOpen` (WPF windows), which is added to the
  baseline. The other new tests pass on Linux.
- `TombLib.Tests` repository hygiene (`--filter FullyQualifiedName~Repository`): pass.
- `dotnet run --project Tools/AgentReference -p:Platform=x64 -- --check`: every reference current.
- Full solution build: 0 errors; no new warning in the touched files (WadTool compared with a build of the base
  commit: `WadToolClass.cs` lost five, `WadActions.cs` four).

## Check on Windows

Appended to `docs/windows-checks.md` ("WadTool editor sessions (WT-GOD-5)"):

- Run `WadTool.Tests` in full, especially `WadToolCompositionTests` (the launcher and `EditorToolWindows` under
  `ValidateOnBuild`), `WadToolStartupGraphTests` (the real launcher through the command host),
  `AnimationEditorToolsTests` (the tool windows of an editor session), `WadToolStaticEditorTests`, `WadToolUndoSafetyTests`, `WadToolAgentBridgeTests`,
  `WadToolCommandTests`, and with `TOMBEDITOR_VK_VALIDATION=1` `MeshEditorWindowViewModelTests`,
  `PanelRenderingAnimationEditorTests` (the gizmo pick is counted through `GizmoPicked`), `PanelRenderingSkeletonTests`
  and `PanelRenderingStaticEditorTests` (the panels take the game version; the tests pass TombEngine, which keeps the
  vertex luminance off as the null destination did).
- By hand in WadTool (Debug), each editor from the main window: a static (move a light, select another light, Edit
  mesh: undo in the mesh editor, accept), a moveable (animations: transform a bone, undo and redo, pick the gizmo, open
  Anim commands and State changes, play a state change with chained playback, load the reference level from the sound
  toggle, accept), a sprite sequence, the skeleton editor (pick a bone, move its offset, Choose mesh, Edit mesh), the
  mesh editor of the Tools menu and the debug one. Accept: the history ends with the barrier and the title shows the
  mark; cancel: neither. Reopen the animation editor: its undo is empty and its tool windows are closed.

## Not verified

- Everything that needs WPF or a GPU: the windows of the editors, the tool windows, the panels, and the Windows tests
  above. The routing was checked by reading each sender and recipient and by the Linux tests of the sessions, the
  launcher's order and the undo stacks.
- `EditorToolWindows` is registered by `AddWadTool` (it needs the `DialogHost` of TombLib.WPF), so the Linux scope test
  does not resolve it; `WadToolCompositionTests` (Windows) builds it with `ValidateOnBuild`, and
  `AnimationEditorToolsTests` (Windows) resolves it in editor sessions of the test host.
- `WPFInitializer` now registers the dialog host through `AddDialogHost`; every program start on Windows and the WPF
  test hosts (`TombLib.Workbench.Tests`) go through it.

## Duplicates and choices

- The launcher and its interface live in `WadTool/Services` with the other dialog services (`WadToolDialogs`).
  `WadActions.cs` no longer has `EditObject` and `EditSkeleton`; WT-GOD-4 moves the rest of that file.
- The registration of the dialog host was written once in `WPFInitializer`; the review fix pulled it into
  `AddDialogHost` (TombLib.WPF, its own commit) instead of copying it into the WadTool test containers.
- The skeleton editor's mesh chooser is the mesh editor in a nested session (the mesh view model is one class for the
  tree, the single mesh and the chooser), so it gets its own stack like the other nested editor.
- Messages for the signals inside an editor, control events for the signals between a panel and its view model, the
  program messenger for the reference level. The animation editor model sends its two common messages through
  `AnimationChanged` and `PlaybackToggled`.
- `EditorToolWindows` keeps the tool windows of one editor session and closes them with it, so a tool window can no
  longer outlive its editor or be found by the next one.

## Library candidates (IDEKit)

None. `EditorToolWindows` (tool windows owned by a DI scope) is generic over `DialogHost`; if another app gets editor
sessions, its home would be TombLib.WPF or TombLib.Workbench, not IDEKit.

## Left out

- The `WadActions` mesh and animation prompts that the editors call (`ImportMesh`, `ExportMesh`, the animation import
  and export) stay as they are and still take the tool object (WT-GOD-4).
- `LuaPropertiesWindowViewModel` and `WadActions.EditLuaProperties` are not an item editor of this slice and keep the
  tool object.
- The animated textures context still follows `DestinationWadChangedEvent` on the hub (WT-GOD-7 deletes the hub).
- Splitting the mesh and animation editor view models is WT-GOD-6.
