# NOTES-WT-GOD-7

Slice WT-GOD-7 of docs/wadtool-architecture.md (section 4.5, marked done there; the doc has a status line now): the
tool object `WadToolClass`, its hub, `IWadDocument` and `IWadSelection` are deleted, and their callers read the
services they forwarded to. No agent command was added or changed; `docs/agents/wadtool-commands.md` is current
(`Tools/AgentReference --check` reports every file current).

## What was built

Commits, in order:

1. **Move (own commit)**: `SoundPreviewType` to `WadTool/SoundPreviewType.cs` (namespace `WadTool`, beside the
   configuration that holds it) and `MeshEditingMode` to `WadTool/Controls/MeshEditingMode.cs` (namespace
   `WadTool.Controls`, beside `PanelRenderingMesh`; every user imports that namespace already). Code unchanged. The
   line ceiling of `WadToolClass.cs` followed the file down in the same commit so the ratchet stays green.
2. **WadTool.Core**: `WadTreeSelection.ObjectsOf(IWadWorkspace, WadArea)`, the ids selected in the tree of a role (none
   when the role is empty). It replaces the one expression of the selection facade, which the shell (delete, copy from
   the source), the command contributor (availability) and `SelectionActionCommand` read. Test (Linux):
   `WadTreeSelectionTests.TheSelectionOfARoleIsTheSelectionOfTheWadOpenInIt_AndNoneWhenTheRoleIsEmpty`.
3. **The deletion**, where each forwarder's callers went (section 4.1):
   - `DestinationWad`, `SourceWad`, `GetWad`: `IWadWorkspace` (`Destination`, `Source`, `Get(area)`) in the command
     contributors (`WadAnswers.Summarize` takes the workspace), the shell and the dialogs. The setters had no
     production caller left (the file operations call `WadFileService.Replace`); the tests use it through `TestWads`.
   - `ReferenceLevel`: `IReferenceLevelService.Level` (the command contributor's `reference.load` answer and the
     availability of unload).
   - `MainSelection`: `IWadWorkspace.MainSelection`.
   - `HasUnsavedChanges`, `ToggleUnsavedChanges`, `WadChanged`: `WadDocumentState` of the session (`CanSave` and the
     Save As latch of the shell, `wad.info`, the Lua properties window, the animated texture editor).
   - The hub (`EditorEventRaised`, `IEditorEvent`, `DestinationWadChangedEvent`): its one subscriber, the animated
     texture context, follows `WadSessionChangedMessage` and `WadChangedMessage` of its wad session on the messenger
     itself, which is what the tool object bridged; no new message was needed.
   - `IWadDocument`, `IWadSelection`, `WadWorkspaceDocument`, `WadWorkspaceSelection`: deleted. Nothing implemented them
     twice (no test fake), so no narrow interface earns its keep; the commands take `IWadWorkspace` (and
     `IReferenceLevelService`).
   - The animated texture editor: `WadToolAnimatedTexturesContext(WadSession, IMessenger, userTextures)` is
     `IDisposable` and stops following the messenger when the editor closes; `WpfAnimatedTextureMapView(Wad2, ...)`
     outlines the sets of that wad; `AnimatedTextureChanges.Run(WadSession, editor)` marks that wad's document state.
     `AnimatedTextureChanges.Edit(session, messenger, configuration, userTextures, owner)` is the one place that builds
     and shows the window: the main window (`WadToolDialogs.ShowAnimatedTextures`, on the destination) and the mesh
     editor both call it, where each built it before.
   - The mesh editor's animated textures command (left on the window view model by WT-GOD-6) moved to
     `MeshEditorTextureList.AnimationRangesCommand`, on the wad of the editor session; the texture list takes the
     messenger of the program. The window binds `TextureList.AnimationRangesCommand`. `MeshEditorWindowViewModel` takes
     `IMessenger` where it took the tool object (612 lines, from 623; the ratchet ceiling follows).
   - The Lua properties: `LuaPropertiesLaunch.EditLuaProperties(WadSession? destination, ...)` (the shell passes the
     destination session read at its entry point), `LuaPropertiesWindowViewModel(WadSession, ...)` marks that session's
     document state on accept.
   - `EditorLauncher`, `WadToolShell`, `WadToolDialogs`, `WadToolCommandContributor`, `WadContentCommandContributor`,
     `WadToolCommandBindings`, `SelectionActionCommand`: constructor parameters follow (the tool object and the facades
     out; the workspace, the messenger and the reference level service in, where needed). Stale "tool object"
     comments in `WadContentService`, `WadObjectOperations` and `WadToolAgentReference` now name the document state and
     the workspace.
   - Ratchets: `WadToolGodFileRatchetTests` loses the two measures of `WadToolClass.cs` (lines, nested event types);
     `WadToolAmbientAccessRatchetTests` loses the rules "WadToolClass" and "EditorEventRaised subscriptions" (both
     projects), since the type and its hub no longer exist. The other ceilings are unchanged (service locator 13,
     `DialogHost.Current` 0, mutable static state 2; WadTool.Core all 0).
   - Tests: `TestWads` (`Tests/WadTool.Tests/Infrastructure`) holds what the tests arranged through the tool object:
     the wads by role, set through `WadFileService.Replace` as the file operations set them (a replaced destination
     is marked unsaved; `null` closes the role), `HasUnsavedChanges`, `MarkSaved`, `MarkUnsaved` and
     `NotifyChanged(area)`. `ToolScope` and `WadToolTestHost` expose it as `Wads` (one piece for both hosts);
     `scope.Destination` became `scope.Wads.Destination`. The assertions of the existing tests are unchanged, except:
     `WadToolCompositionTests` drops the check that the tool object is one instance (renamed
     `TheReferenceLevelIsOneInstance_...`, a WPF test: the Linux baseline line is renamed) and the facade test
     `TheSelectionIsWhatTheTreesOfTheOpenWadsReport_...` (its subject is gone; `ObjectsOf` is tested in WadTool.Core;
     its baseline line is removed); `ReferenceLevelServiceTests` drops the line that compared the tool object's level
     with the service's. `WadToolClassForwardingTests` became `Operations/WadFileServiceTests` (a replaced destination
     is announced, then marked unsaved, then the loader clears the mark; a source is not marked) and
     `WadToolAnimatedTexturesContextTests` (Linux: the editor closes once per change of its wad and when another wad
     takes its role, not for the source or a mark alone; a disposed context hears nothing; a wad replaced while the
     editor ran is not marked, nor is its replacement).
4. **Docs**: section 4.5 marks the slice done, a status line under the scope, a paragraph in 4.6 on the removed
   measures; `docs/god-files.md` section 9 says the slices are done; `docs/windows-checks.md` has the checks below.

## Behaviour and what to know

- What the user sees is unchanged: the same prompts, messages, unsaved marks and history barriers. The messages are
  the ones the services sent before; only the tool object as a recipient is gone. The orders a view depends on are
  pinned: the workspace's open, replace and close order (`WadWorkspaceTests`), a change before its mark
  (`WadDocumentStateTests`), a replaced destination announced before it is marked unsaved
  (`WadFileServiceTests`), the reference level messages (`ReferenceLevelServiceTests`). No order among recipients is
  promised (editor-state.md section 2), and the animated texture context only closes its window.
- The animated texture editor is bound to the wad session it opened on (before: whatever wad had the destination role
  at each read). The two differ only if the destination is replaced while the modal editor is open, which the user
  cannot do (the main window is disabled) and an agent cannot do (the bridge refuses changes while the user is busy).
  Even then the editor closes as before; what differs is that the replacement wad is no longer compared with the
  snapshot of the old one and wrongly marked unsaved, and that the outlines are those of the edited wad until the
  window closes.
- The context unsubscribes when its editor closes. Before, every context stayed subscribed to the hub for the life of
  the program and invoked the close of a window that was gone at every later change of the destination.
- The Lua properties window marks the session it was opened on, which is the destination for the same reason.
- `WadToolAnimatedTexturesContext` sets its two callbacks to no-ops instead of leaving them null (the interface
  declares them non-null; the view model sets both in its constructor).

## Verified on Linux

- Full solution build: 0 errors. No warning in a touched file (the full build lists none for them; an IDE0005 build of
  WadTool, WadTool.Core and their test projects lists no unused using that this change added; the unused usings it
  found in the touched production files were removed, and the test projects' long-standing ones that duplicate the
  implicit usings were left).
- `Tools/CloudSession/run-tests-linux.sh --new WadTool.Tests WadTool.Core.Tests`: the only failure outside the
  baseline was the renamed WPF composition test, now in the baseline under its new name. This includes the WadTool
  ratchets, the characterization goldens (unchanged), `WadSessionScopeTests`, the history tests and the new tests.
- `WadTool.Core.Tests`: 31 pass. `WadTool.Tests` filtered to the new tests, the ratchets, the history and the
  characterization: 69 pass.
- `TombLib.Tests` `RepositoryHygieneTests` and the architecture tests: pass.
- `dotnet run --project Tools/AgentReference -p:Platform=x64 -- --check`: every reference current.
- `Tools/ViewRender` builds (it names the WadTool dialog catalog).
- `host-allowlists.json`: no moved or changed file holds a color literal; its WadTool keys are unchanged.

## Not verified (needs Windows)

- Everything that needs WPF: the main window, the editors, the animated texture window, drag and drop, and the
  WadTool.Tests that the Linux baseline lists (`WadToolCompositionTests`, `WadToolUndoSafetyTests`,
  `WadToolCommandTests`, the shell and key binding tests and the others below).

## Check on Windows

Appended to `docs/windows-checks.md` ("WadTool without the tool object (WT-GOD-7)"):

- Run `WadTool.Tests` in full, especially `WadToolCompositionTests` (one test renamed), `WadToolShellStateTests`,
  `WadToolCommandTests`, `WadToolActionTests`, `WadToolUndoTests`, `WadToolUndoSafetyTests` (the animated texture,
  mesh editor and Lua properties tests), `WadToolKeyBindingTests`, `WadToolAgentBridgeTests`,
  `WadToolAgentSwitchTests`, `WadToolAgentEndToEndTests`, `WadToolStartupGraphTests`, `WadToolWindowBindingTests`,
  `AnimationEditorPanelTests` and `MeshEditorWindowViewModelTests`; watch the debug output of the mesh editor for
  binding errors (`TextureList.AnimationRangesCommand`).
- By hand in WadTool (Debug): New, Open (destination and source), Save, Save As, closing with unsaved changes; title,
  trees, statistics and the Save items follow. The recent list: open from it, clear it.
- Drag and drop: the WPF main window has no drop handler for wad files (no `Drop` or `AllowDrop` in `WadTool`), so a
  wad dropped onto a tree or the window does nothing, as before this change; check that it still does nothing.
- Reference level: load from the menu and the label, unload, restart (loads again); the animation editor's sound
  preview with it.
- Every editor window opening and accepting, and cancelling: animation, skeleton, static, sprite sequence, the mesh
  editor of the Tools menu and of an object, the nested mesh editor and chooser of the static and skeleton editors,
  the Lua properties (accept after an edit marks the wad; the close box restores the values).
- Tools > Animated textures and the mesh editor's Animated textures button (TombEngine wad): change a set and close,
  the wad is marked unsaved; close without a change, it is not.
- Selection menu conversions run on the destination tree's selection and are unavailable while the main selection
  is in the source tree; Delete and copy from the source take the selected objects.

## Duplicates and choices

- `TestWads` is one piece for both test hosts rather than the same members on each.
- The rule "unsaved changes or no file yet" is written three times: `WadToolShell.CanSave`, the shell's Save As latch,
  and `WadFileService.RequireCanReplaceDestination` (which adds "not empty"). Each read `IWadDocument` or the document
  state before; a property of `WadDocumentState` could hold it. Left as it is: it is outside the deletion and the
  latch differs on purpose (it stays set while a destination exists).
- Tomb Editor's animated texture context is a separate piece on purpose: it works on the level's textures and
  sets, through the editor's services; the window and the painter are already shared in TombLib.WPF.
- TombIDE has no counterpart of these facades or of the animated texture editor; nothing was taken from it.

## Left out

- Nothing of the slice. The "later" row of section 4.5 (editor commits as wad steps, editor undo on Toolkit
  histories, pure wad logic into `TombLib.Data`, modeless or several editors, more than two wads) is owner work.

## Library candidates (IDEKit)

None.
