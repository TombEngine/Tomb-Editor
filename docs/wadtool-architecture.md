# WadTool architecture - design

Scope: the structure of WadTool around its open wads, its item editors, its commands and services, and their lifetimes;
what replaces `WadTool/WadToolClass.cs` (the tool object, 419 lines), `WadTool/WadActions.cs` (1,170 lines) and the
shape of the editor view models (`MeshEditorWindowViewModel`, 1,552 lines; the eight partials of
`AnimationEditorWindowViewModel`, 2,621 lines). Paths are relative to the repository root; line numbers and counts are
from when this was written. A use of the tool object is an occurrence of `tool.`, `_tool.` or `Tool.` followed by one
of its members in the sources of `WadTool/` (not `Tests/`), so counts are rough.

Status: built. The slices WT-GOD-0 to WT-GOD-7 of section 4.5 are done: `WadToolClass`, its hub, `WadActions`,
`IWadDocument` and `IWadSelection` are deleted, the open wads live in `IWadWorkspace` and the services of each wad
session (`WadTool.Core`), and the editors run in editor sessions. Sections 1 and 2 describe WadTool as it was when this
was written; what is left is the "later" row of section 4.5.

Related: [editor-state.md](editor-state.md) (Tomb Editor's level session, services and messenger rules),
[god-files.md](god-files.md) (the same three layers in Tomb Editor; its section 5 points here),
[tombide.md](tombide.md) (project sessions), [agents.md](agents.md) (the rules of agent commands),
[tomblib.md](tomblib.md) (where pure wad logic goes).

## 0. In one page

WadTool is a small tool with the same disease as Tomb Editor at a smaller scale: one ambient object
(`WadToolClass`) holds the two wads, the selection, the reference level, the unsaved flag, the user messages, an event
hub of 23 event types and the undo stack of the editors; 457 member uses in 43 files reach it. Unlike Tomb Editor,
WadTool already runs every command through the workbench command host, and half of `WadActions` already has a
dialog-free twin in `WadTool/Operations` that the agent commands use. What is missing is lifetimes: nothing of
WadTool lives shorter than the program except the dialogs, so the state of a replaced wad is reset by hand and the
state of an editor sits on the program-wide hub.

The proposed shape, "the open wads are one session, each item editor is a session of its own", is right about the
editors and needs one correction about the hub. The pair of wads has no lifetime of its own: opening a wad replaces
one side and keeps the other, so a session that holds both either lives as long as the program (and is the root
container under another name) or is rebuilt by hand around the side that stays. The unit that starts and ends is one
open wad. Recommended (option D, section 3):

- **App scope**: the configuration, the commands, the agent bridge, the messenger, the undo tracker, and a small
  **workspace** that holds two role slots, `Destination` and `Source`, plus what spans both (the main selection) and
  the reference level beside it.
- **Wad session** (one DI scope per open wad, Tomb Editor's `LevelSession` pattern): the wad, its history, its unsaved
  state, its tree selection. Replacing a wad ends its session; the other slot is untouched.
- **Editor session** (one DI scope per open editor): its target (a wad session and an object id, or a wad session for
  the wad-wide tools, or a parent editor for the nested mesh editor), its working copy, its own undo stack and its own
  messenger. Editors stay modal, and nothing in the shape depends on that.
- Moving items between wads is an app-level transfer over two sessions that records its step in the destination's
  history. Agents keep addressing wads by role (`area`).

It is Tomb Editor's shape "a little different": two slots where Tomb Editor has one `Current`, and editor sessions
that Tomb Editor does not need. The session plumbing is shared with Tomb Editor; the hosts are not.

## 1. WadTool today

### 1.1 The tool object

`WadToolClass` (`WadTool/WadToolClass.cs`) is a singleton of the container (`AddWadToolCommandContributors`,
`WadTool/Composition/WadToolServiceCollectionExtensions.cs:125-127`), also registered as the narrow views
`IWadDocument` and `IWadSelection` (`WadTool/Services/IWadDocument.cs`, `IWadSelection.cs`) that the command
contributor reads. There is no static `Instance`: the object is passed by constructor or by parameter, so the
problem is not a singleton but one object that every slice of state hangs on.

| Slice | Members (WadToolClass.cs lines) | Uses | Notes |
|---|---|---|---|
| Configuration | `Configuration`, `Settings` (64-65) | 119 | already singletons of the container; the tool object only forwards them |
| Open wads | `DestinationWad` 68-88, `SourceWad` 90-110, `GetWad` 126-136 | 102 | setters raise the events and repair the main selection by hand (80-86, 102-108) |
| Reference level | `ReferenceLevel` 112-124 | 31 | also loaded from inside the animation editor (`AnimationEditorWindowViewModel.Playback.cs:32`, `:40`) |
| Selection | `MainSelection` 160-175 (role and id), `Get/SetSelectedObjects` 182-200 (per tree) | 31 | the main selection spans both wads |
| Document state | `HasUnsavedChanges`, `ToggleUnsavedChanges` 358-367, `WadChanged` 143-157 | 39 | `WadChanged(Destination)` also sets the unsaved flag |
| User messages | `SendMessage` 375-378 | 41 | every window shows every message (below) |
| Event hub | `EditorEventRaised`, `RaiseEvent` 56-61, 23 nested event types | 23 | `SynchronizationContext.Current.Send`, type-switching subscribers, marker `IWadChangedEvent` |
| Editor undo | `UndoManager` 381, `UndoStackChanged` 390-399 | 50 | one legacy `UndoManager` for the animation and mesh editors (`WadTool/Undo.cs:65-80`) |
| Editor signals | `AnimationEditor*`, `ChangeState`, `TogglePlayback`, `MeshEditorElementChanged`, `Bone*`, `Static*Light*` (216-355) | 21 | raised and heard only inside one editor |
| Dead | `SelectedObjectEdited`, `AnimatedTexturesChanged()`, `ReferenceLevelChanged()`, empty `Dispose` (414-417) | 0 | no callers |

The hub is the legacy hub of Tomb Editor in miniature (editor-state.md section 2): synchronous, in subscription order,
on the thread that raises. Thirteen subscriptions (`EditorEventRaised +=`): `MainWindow.xaml.cs:98`,
`WadToolStartup.cs:66`, `WadHistory.cs:55` and `:136`, `WadToolCommandContributor.cs:90`, `WadToolShell.cs:63`,
`WadToolAnimatedTexturesContext.cs:21` and six editor view models. What the code shows about it:

- **Editor state on the program hub.** The 21 editor signals are app-wide events: the panel of the animation editor
  tells its view model which mesh was picked through the hub (`PanelRenderingAnimationEditor` raises
  `AnimationEditorMeshSelected`, the view model hears it at `AnimationEditorWindowViewModel.cs:215-275`). Two editors
  open at once would hear each other.
- **One undo stack for every editor, cleared by hand.** The animation editor clears it when it detaches
  (`AnimationEditorWindowViewModel.cs:211`), the mesh editor at every change of the selected mesh
  (`MeshEditorWindowViewModel.cs:332`) and when it closes (`:1548`), whatever stack another editor might hold.
- **Messages go to every window.** The main window shows every `MessageEvent` (`MainWindow.xaml.cs:197`), and so do
  the animation, mesh, static and skeleton editors (`AnimationEditorWindowViewModel.cs:271`,
  `MeshEditorWindowViewModel.cs:394`, `StaticEditorWindowViewModel.cs:148`, `SkeletonEditorWindowViewModel.cs:127`).
- **Editors read the destination, not their wad.** The editors get the wad they edit, and still read
  `_tool.DestinationWad` (`MeshEditorWindowViewModel.cs:154`, `:742`, `:772`, `:1334-1397`;
  `SkeletonEditorWindowViewModel.cs:82-86`, `:523`, `:550`, `:565`). It works because `EditObject` and `EditSkeleton`
  refuse the source wad (`WadActions.cs:693`, `:1040`); an editor scoped to its target removes the assumption.
- **The thread of the sender.** `RaiseEvent` uses the context of the calling thread, so a message from a thread
  without one throws. The one piece of work that runs on another thread, the mesh export of the window, captures the
  context of the UI thread before it starts and posts its report there (`WadActions.ExportMeshInBackground`). Tests
  set a context by hand (`Tests/WadTool.Tests/Characterization/ToolScope.cs`).

### 1.2 WadActions

A static class of 25 methods that take the tool object and open their own dialogs. Its callers: `WadToolShell` (18
calls), the animation, mesh, skeleton and static editor view models (16), `Program.cs` (2), `MainWindow.xaml.cs` (1),
`WadContentService` (`ReferenceWadPath`) and `WadObjectEdits` (`CreateFakeMesh`).

| Family | Methods (lines) | Callers | Dialog-free twin already in `WadTool/Operations` |
|---|---|---|---|
| Wad files | `LoadWad`, `LoadWadOpenFileDialog`, `SaveWad`, `CreateNewWad` (45-179), `ConvertWad2ToTombEngine` (353-395) | shell 10, Program 1 | `WadFileService` (`CreateNew`, `Open`, `Save`), `WadFiles` |
| Reference level | `LoadReferenceLevel`, `UnloadReferenceLevel` (181-208) | shell 2, Program 1, main window 1, animation editor 2 | none |
| Slots and copies | `ChangeSlot` (210-244), `CopyObject` (452-686), `CreateObject`, `CreateFakeMesh` (747-880) | shell 3, `WadObjectEdits` | `WadObjectOperations.AssignId`, `WadObjectCopy.Plan`/`Copy`, `WadObjectEdits.CreateEmpty` |
| Editors | `EditObject` (688-733), `EditLuaProperties` (735-745), `EditSkeleton` (1038-1052) | shell 3 | none (they are the editors' entry points) |
| Animation files | `ExportAnimationToXml`, `ImportAnimationFrom{Xml,Trw,Model}` (882-1036) | animation editor 6 | `WadAnimationFiles`, `WadAnimationImport` |
| Mesh files | `ExportMesh`, `ImportMesh` (1054-1170) | mesh, skeleton, static editors 8 | `WadMeshFiles` |
| No production caller | `ImportModelAsStaticMesh` (300-351), `ConvertSelectedObject{UVMapping,Lighting}`, `ConsolidateSelectedObjectTextures` (397-447): tests only; `UpdateBoneAbsolutePositions` (246-298): none | | `WadObjectOperations` (the shell uses it) |

So `WadActions` is the interactive half of each operation, written a second time instead of asking its questions
and calling the core. The interactive copy (`CopyObject`, 235 lines) and the plan of `object.copy`
(`WadObjectCopy.Plan`) implement the same slot rules twice; `LoadWad` and `WadFileService.Open` load and install a
wad twice. This is the three-layer split of god-files.md section 2 with the middle layer already built.

### 1.3 Commands, operations and the shell

Every command is a workbench descriptor; there is no legacy table to retire:

- `WadToolCommandContributor` (`WadTool/Commands`, 398 lines): the menu, toolbar and key commands (`file.*`,
  `reference.*`, `object.*`, `tools.*`, `help.about`) over `WadToolShell`, plus the reads `wad.info` and
  `objects.list`; it follows the hub once for the availability of the surfaces (`:82-113`).
- `WadContentCommandContributor` (365 lines): the dialog-free commands of the agents over `WadFileService` and
  `WadContentService`.
- `WadAnimationCommandContributor`: the commands over key frames and whole animations (`animation.getFrames` to
  `animation.importBatch`) over `WadAnimationService`, which shares its edits with the animation editor: they are in
  `TombLib.Wad.AnimationEditing` and `WadAnimationFixer` of TombLib.Data. What names a game frame (animation commands,
  state changes, links of other animations) follows an edit in `WadKeyFrameEdits`, not yet in the editor.
- `WadMeshCommandContributor`: the commands over one skeleton, one mesh or the lights of a static (`skeleton.*`,
  `mesh.getFaces` to `mesh.setProperties`, `static.setLights`) over `WadMeshService`, whose edits are in
  `WadSkeletonEdits` and `WadMeshEdits`. They share `SkeletonEdits`, `MeshFaceEdits`, `MeshVertexEdits` and
  `StaticLighting` of TombLib.Data with the editors.
- `WadModelCommandContributor`: the commands over a whole model, `model.export` and `model.resize`, over `WadModelService`.
  The menus use the same service. The file is written by `MoveableFile` and the new size by `MeshTransform`, both of TombLib.Data;
  what a size changes beside the meshes (bones, key frames, speeds, boxes, animation commands) is in `WadModelResize`.
  A resized object keeps a `WadScaleNote`: its factors since the original size, and the numbers that rounding would lose. Only
  a resize reads it; everything else sees a normal model. `WadScaleMemory` makes the original from it, every resize starts from
  that, and the static editor writes the same note. The wad2 has it in the optional chunk `W2Scale`.
  While its window is open, `IObjectPreview` shows a resized copy in the 3D view of the main window. `MainObjectView` implements it
  and decides everything that the view shows; it makes only the newest copy, and the wad does not change.
  The dialog stays modal: `CameraWindow`, an unseen window over the view that never takes the focus, gives the mouse to the camera and to nothing else.
- `WadLibraryCommandContributor`: what belongs to a wad as a whole: `wad.convertToTombEngine` over `WadFileService`,
  `animatedSets.*` over `WadMeshService`, and `reference.open` and `reference.sounds` over `IReferenceLevelService`.
  A step of the history holds copies of the animated texture sets when a command or the window of the animated
  textures changed them.
- `WadToolUndoContributor`: `edit.undo` and `edit.redo` over the Toolkit `UndoTracker`; every command run is one
  group, a `run_batch` one step.
- `WadToolShell` (`WadTool/Features/Main/WadToolShell.cs`): the operations of the main window. Its interactive half
  calls `WadActions`; its dialog-free half (`ConvertLighting` and after, 285-405) calls `WadObjectOperations` inside
  `WadHistory.RunRecorded`.
- `WadContentService` (482 lines) and `WadObjectEdits` (483 lines): the agent cores; every change is one recorded step
  and puts a new object instance into the slot, so the step can put the old one back (`WadContentService.cs:26-28`).

The ids are in `WadToolCommandIds.cs`; the agent allow-list is `WadTool/Agent/WadToolAgentRules.cs`.

### 1.4 The editors

All are modal: `DialogHost.Show` and then `DialogResult` (`WadActions.cs:706`, `:716`, `:726`, `:1046`,
`WadToolDialogs.cs:144-152`). The shell wraps each in `WadHistory.RunUnrecorded`, which ends the wad history with a
barrier when the editor reported a change (`WadToolShell.cs:170-203`).

| Editor | Opened for | Working copy | Commit | Own undo |
|---|---|---|---|---|
| Animation (`AnimationEditor.cs`, view model 2,621 lines in 8 partials) | a moveable of the destination | its animations, cloned (`AnimationEditor.cs:124-129`) | rewrites `Moveable.Animations` of the wad's instance in place (`:192-208`) | hub `UndoManager` |
| Skeleton (702 lines) | a moveable | the moveable, cloned (`SkeletonEditorWindowViewModel.cs:66`) | replaces the instance in the wad (`:694`) | a stack of its own (`EditorStateHistory`) |
| Static (680 lines) | a static | the static, cloned (`StaticEditorWindowViewModel.cs:90`) | replaces the instance (`:498-506`) | a stack of its own (`EditorStateHistory`) |
| Sprite sequence (351 lines) | a sprite sequence | rows over the wad's instance | rewrites `Sprites` in place (`:241-250`) | a stack of its own (`EditorStateHistory`) |
| Mesh, tree mode (1,552 lines) | the whole destination wad, on a focus object | none: edits the meshes of the wad | live, in place | hub `UndoManager`; each step names its mesh |
| Mesh, single mesh | a mesh that the static or skeleton editor gives (`StaticEditorWindowViewModel.cs:617`, `SkeletonEditorWindowViewModel.cs:565`) | the clone it was given | returns `SelectedMesh` to its parent | hub `UndoManager` |
| Mesh, chooser | the wad (`SkeletonEditorWindowViewModel.cs:523`, `:550`) | none | returns a mesh to its parent | none |
| Lua properties, animated textures | the destination wad | | in place | none |

The animation editor also opens modeless tool windows (`AnimCommandsEditor`, `StateChangesEditor`,
`AnimationEditorWindowViewModel.Editing.cs:247`, `:263`) and closes them by type when it closes, because "a tool that
stays open would outlive the editor, and the next editor would find it still bound to this editor"
(`AnimationEditorWindowViewModel.cs:514-523`): a lifetime that a scope would own. The editor's keyframe clipboard
(`AnimationEditor.cs:40-41`) dies with the editor.

So "an item editor per item" holds for four editors (animation, skeleton, static, sprite sequence). The mesh editor is
three tools: a wad-wide workbench (tree mode), a sub-editor of another editor (single mesh) and a picker (chooser).

### 1.5 Agent commands and how they address wads

An agent names a wad by role: `area` is `destination` (the default) or `source` (`WadAreaArguments`,
`WadToolCommandArguments.cs:78-81`; `WadAnswers.ParseArea`), and `object.copy` takes `from` (`source` or
`destination`). Objects are named by kind and slot, animations and textures by index with the fingerprint of the
list. Every change targets the destination and is one undo step of the user; agents never open an editor (AG-40: no
fine editing). While an editor is open, the user is busy (`UserRunActivity`), so the agent gate refuses changes.
The instance list names the destination file (`WadToolStartup.cs:57-71`).

### 1.6 Composition, startup and shutdown

`Program.cs` builds the container with `WPFInitializer.InitializeWPF` and `AddWadTool`
(`WadToolServiceCollectionExtensions.cs:60-110`), without scope validation (`Program.cs:63`), sets the service
locator, sets the UI synchronization context before it resolves the tool object (the hub needs one), shows the
window, then loads the wad and the reference level of the command line inside a user run (`:116-121`). At exit it
disposes the provider synchronously (`:79`) and exits the process. Tomb Editor and TombIDE build with
`ValidateScopes` and `ValidateOnBuild` and end with `ServiceProviderExit.DisposeAtExit` (`TombEditor/Program.cs:120`,
`:178`; `TombIDE/TombIDE/Program.cs:185`, `:196`). `AddWadToolCommandContributors` is also registered alone by the
agent reference generator (`WadTool/Agent/WadToolAgentReference.cs`).

### 1.7 Undo

- **The wad history** (`WadTool/History/WadHistory.cs`): one Toolkit history keyed "destination wad" in the
  program's `UndoTracker`, set as its active history (`:51-52`). A change snapshots the object instances by id and
  records what differs (`WadChange.cs`). It follows the hub: it clears itself when the destination is replaced
  (`:236-240`) and keeps the unsaved flag and the saved point in step (`:232-269`). Editors end it with a barrier.
- **The editors' stack**: the legacy `UndoManager` of TombLib (`WadToolUndoManager`, `Undo.cs:65-80`), on the tool
  object, shared by the animation and mesh editors and cleared by them. tomblib-architecture.md section 3.2 retires
  `UndoRedoInstance` with the app ports.

The Toolkit tracker is built for more: it holds a keyed set of histories, an `ActiveHistory` that the focus selects,
and `RecordSpanning` for one step over several histories (`UndoTracker` of `Nickelony.Toolkit.Undo`).

## 2. The references

### 2.1 Tomb Editor

| Tomb Editor does | Fits WadTool? |
|---|---|
| Root (app) scope for configuration, commands, agent bridge, messenger, clipboard (editor-state.md section 4) | yes, as it is |
| `LevelSession`: one DI scope per open level, a slot that the scope resolves, `ILevelSessionHost.Open` replaces and disposes (`TombEditor.Core/Sessions`) | yes, per open wad; the host differs: two role slots instead of one `Current` |
| Services per slice with an `Add<Slice>` composition extension, TryAdd so tests register first | yes |
| One app-wide `StrongReferenceMessenger`, sealed past-tense records, owner commits then sends, UI thread only, carry the session | yes for workspace and wad messages |
| A messenger per scope was rejected: app-wide views would need two messengers | the reason does not hold for WadTool's editors: no app-wide view hears an editor's signals, so an editor messenger is worth it |
| Narrow facades (`ISelection`, ...) over the god object while slices move, forwarding members deleted with the last caller | yes: `IWadDocument` and `IWadSelection` already exist and play that role |
| Three layers for the god file: pure rules (TombLib.Data), a service per area, prompts behind an interface per area | yes; WadTool has the middle layer already |
| Legacy command table, command groups claiming families | no: WadTool has no legacy table, every command is a descriptor |
| `AmbientAccessRatchetTests`, `GodFileRatchetTests` (Linux, read the sources) | yes, with WadTool's measures; the scans are shared |
| `TombEditor.Core` (net10.0, no WPF) for the session and state services, tested on Linux | yes: `WadTool.Core` |

### 2.2 TombIDE

| TombIDE does | Fits WadTool? |
|---|---|
| Several projects open at once; `ProjectSessionManager` finds a session by file, never opens one twice | partly: WadTool has two fixed roles, not a list, and it lets the same file open in both roles |
| `ProjectSession` holds no "current project" pointer; only the shell knows which is in front | yes: only the workspace knows which session is in which role |
| A container per session (`SessionStudioFactory`, `StudioContainer`) | no: a studio is an application with its own registrations; a wad session is a handful of services, a scope suffices |
| One app-wide messenger (`AddTombIdeMessenger`), messages carry the session | yes |
| Core and Presentation layers checked by architecture tests (no WPF in Core) | yes, as `WadTool.Core` with the same check |
| Startup: build with validation, show the window; shutdown: ask every session, `DisposeAtExit` | yes; without the hub, the services no longer need the UI context set before they are resolved |
| Project lock, document writer with turns | no: a wad is written whole by one save |

## 3. Options

Common to all options: the configuration and settings are injected (they are singletons already), user messages go
through a notification service, `WadActions` splits into the services of `WadTool/Operations` plus prompts, and the
agent commands keep their ids and arguments.

### A. Tomb Editor's shape: app scope, one workspace session with both wads, a scope per editor

- Lifetimes: the workspace session has no event that ends it. Opening a destination replaces one wad and keeps the
  source; if the session lives for the run, it is the root under another name, and the destination's history, unsaved
  flag and tree selection are still reset by hand (as `WadHistory` does at `:236-240`); if it is rebuilt on each
  replace, the source and its selection are carried over by hand.
- Moving items: trivial, both wads in one scope. Undo: one history, cleared by hand. Agents: unchanged.
- More than two wads: the per-wad state becomes dictionaries inside one session, which is per-wad sessions rebuilt
  by hand. Several editors: as D.
- Migration: like D, without the benefit. Risk: low to medium. Shared with Tomb Editor: the plumbing, but the
  boundary does not match a lifetime, which is the reason for a session.

### B. Wads as documents: one scope per open wad, a list of documents, the hub coordinates

- Lifetimes: each open wad is a session, ended on replace or close; the hub holds a list. Tests open and close
  sessions without windows.
- Moving items: a transfer over two documents; a move that removes from the source would be one step over two
  histories (`UndoTracker.RecordSpanning`).
- Undo: a history per document; the active one follows the focused tree.
- Agents: `area` no longer says which wad when there are several; commands need a wad id (a path or an index).
- More than two wads: free in the core, the cost is in the UI and the commands. Several editors: as D.
- Migration: D plus a generic document list, a focus model for the trees, and new agent arguments. Risk: medium.
  It designs for a workflow (N wads, editing the source) that WadTool does not have: the source is read-only today
  (a legacy source is not even saveable, `WadActions.cs:82`) and every change targets the destination.

### C. Minimal: app scope and services, no sessions; editors stay plain modal dialogs with injected services

- Lifetimes: everything is app-wide; a replaced wad is reset by hand (history, unsaved flag, tree and main
  selection); an editor's state is an object graph made and dropped by its dialog (its own undo stack, its signals
  as plain events of its model).
- Moving items, undo, agents: as today.
- More than two wads: every role-keyed service is rewritten. Several editors: each editor is self-contained already,
  but nothing ties it to its wad (closing a wad cannot find its editors).
- Migration: the smallest (no scope infrastructure). Risk: low. Tests: build objects by hand; nothing proves that a
  replaced wad left nothing behind.
- Shared with Tomb Editor: the least; it keeps the manual resets that the level session was built to end.

### D. Wad sessions in role slots, editor sessions per target (B refined; recommended)

- **App scope**: configuration and settings, command host and contributors, key bindings, agent bridge and run guard,
  the messenger, the `UndoTracker`, the notifications of the main window, the reference level service, and the
  workspace: two slots (`WadArea.Destination`, `WadArea.Source`), `Open(area, wad)` and `Close(area)`, and the main
  selection, which names an area and an id and so spans both slots.
- **Wad session** (scope): the wad, its `WadHistory` (a tracker history keyed by the session), its unsaved state, its
  tree selection, and the registry of the editors opened on it. `Open` builds the new session, sets the slot, repairs
  the main selection, sends `WadSessionChangedMessage(Area, Previous, Current)`, then ends the old session: the old
  history, selection and editors end with it, with no reset by hand.
- **Editor session** (scope): a target record and what the editor owns. Targets: an object of a wad session
  (animation, skeleton, static, sprite sequence editors), a wad session (the mesh editor in tree mode, the Lua
  properties, the animated textures), or a parent editor session (the single-mesh editor, which works on the mesh its
  parent gives and returns it). The scope holds the working copy, the editor's undo stack, its messenger, its
  notifications and its tool windows; disposing it closes them. The skeleton editor's mesh chooser is the mesh editor
  in a nested session on its parent (one view model serves the tree, the single mesh and the chooser), so it has an
  undo stack of its own like the single-mesh editor.
- Moving items: an app-level transfer service takes the two sessions (or one, for a copy inside the destination),
  plans with `WadObjectCopy.Plan` after the prompts have answered, and records one step in the destination's history.
- Undo: per wad session, which is today's behaviour (the history dies with the destination) made structural; per
  editor session for the editors. An editor commit can become one step of the wad history (section 4.7, question 2).
- Agents: unchanged: `area` names the slot, an app-level command resolves the session at its entry point.
- More than two wads later: the slots become a keyed list and the commands gain a wad argument beside `area`; the
  session types do not change. Several editors later: editors become modeless (`DialogHost.ShowTool` exists), the
  wad session's registry refuses or focuses a second editor of the same object, the agent gate claims the objects of
  open editors instead of refusing all changes, and the tracker's active history follows the focused window.
- Migration: medium, in slices (section 4.5), each shippable with the tool object forwarding. Risk: medium, in the
  ordering couplings of the setters (`WadToolClass.cs:80-86`, `:102-108`), which move into `Open`.

### Comparison

| | A | B | C | D |
|---|---|---|---|---|
| A lifetime per real lifetime | no (the pair has none) | yes | no | yes |
| State of a replaced wad ends | by hand | by disposal | by hand | by disposal |
| Editor state off the program hub | yes | yes | yes, by hand | yes |
| Agents unchanged | yes | no (wad ids) | yes | yes |
| More than two wads later | rework | free in the core | rewrite | slots to list, add a wad argument |
| Several editors later | registry per session | registry per session | no tie to the wad | registry per session |
| Migration size | medium | large | small | medium |
| Shared with Tomb Editor | plumbing | plumbing | little | plumbing, rules, ratchets |

## 4. Recommendation

Option D. It gives every lifetime in WadTool a scope (the program, an open wad, an open editor), keeps the
role-based workflow that the UI and the agents use, and reuses what Tomb Editor built. C is the honest alternative if
only cost counts, but it keeps the manual resets and gives the editors no home that ends with their wad; A puts a
boundary where nothing begins or ends; B pays now for a list of documents that the workflow does not want.

### 4.1 Where the tool object goes

| Member | Goes to | Lifetime |
|---|---|---|
| `Configuration`, `Settings` | `Configuration` and `WadToolSettingsSession` by constructor | app |
| `DestinationWad`, `SourceWad`, `GetWad` | `IWadWorkspace` slots; code inside a session takes its `WadSession` | app / wad |
| `ReferenceLevel` | `IReferenceLevelService` (load, unload, the configured project); the one loader, which `ReferenceLevelPrompt.BrowseAndLoad` and the shell call after the file dialog | app |
| `MainSelection` | the workspace (repaired by `Open` and `Close`) | app |
| `Get/SetSelectedObjects` | `WadTreeSelection`, a service of the wad session (`WadTreeSelection.Of(session)`); `TreeSelectionChangedMessage` | wad |
| `HasUnsavedChanges`, `ToggleUnsavedChanges`, `WadChanged` | `WadDocumentState`, the wad session's document state beside its history (`WadDocumentState.Of(session)`); `WadChangedMessage(Session)`, `UnsavedChangesMarkedMessage` | wad |
| `SendMessage` | cores throw or return; the interactive layer reports to the notifications of its window (main window: app; editor: its session) | app / editor |
| `EditorEventRaised`, 23 event types | messages on the app messenger (workspace, wads), messages on the editor's messenger (editor state), plain events of a control (a panel telling its view model what was picked) | |
| `UndoManager` | one stack per editor session | editor |
| `WadArea`, `MainSelection` struct | stay (`area` is the agents' word for a slot) | |
| dead members | deleted | |

`IWadDocument` and `IWadSelection` are the facades while consumers move, re-implemented over the services; they are
deleted with the tool object.

### 4.2 Rules

- **Scope kinds are checked.** One container makes both kinds of scope, and Microsoft's container cannot tell them
  apart: a wad service resolved in an editor scope would silently be a second, empty instance. Every scoped service
  takes its session (`WadSession` or `EditorSession`) by constructor, and the session is resolved from a slot that
  throws when the scope is of the other kind: the shared `SessionSlot<TSession>`
  (`TombLib/TombLib.Workbench/DependencyInjection`), which Tomb Editor's level session uses too. A test resolves
  every scoped registration in a scope of each kind. An editor service that needs a wad service gets it in the
  target record that the launcher fills from the wad session, never by resolving it from the session's provider.
- **Messages** follow editor-state.md section 2: notifications only, past-tense sealed records, the owner commits
  then sends, UI thread only, recipients unregister in `Dispose`, messages that matter across sessions carry the
  session. The app messenger is the registered `IMessenger`; the editor messenger is a keyed scoped `IMessenger` of
  the editor session, whose factory resolves the editor session first, so the check above holds for it. No editor
  signal goes on the app messenger; a signal between a control and its own view model is an event of the control.
- **Entry points.** App-wide code (command contributors, the agent commands, the shell, the main window) reads the
  session from the workspace at its entry point and passes it down; nothing app-wide keeps a field of a session type.
- **Cores and prompts.** A service of `WadTool/Operations` shows nothing and reports by exception or result; a
  prompt interface per area (`IWadFilePrompts`, `IWadObjectPrompts`, ...) asks; the interactive command asks first and
  passes the answers to the core, as `RoomInteractiveCommands` does in Tomb Editor. `IWadToolDialogs` is split along
  those lines.
- **Pure wad logic** that needs no tool state (`WadObjectCopy.Plan`, `WadObjectEdits`, `WadObjectOperations`) belongs
  in `TombLib.Data` beside the wad model (tomblib.md, "Where new code goes"), tested in `Tests/TombLib.Data.Tests`;
  it moves when the TombLib split allows, in move-only commits.

### 4.3 Shared with Tomb Editor and the workbench, and what differs

| Piece | Decision |
|---|---|
| Session plumbing: a slot per session type, its scoped registration that throws outside its kind, create and close of the scope | shared: `SessionSlot<TSession>`, `AddSessionSlot<TSession>()` and `IServiceScopeFactory.CreateSession` in `TombLib.Workbench/DependencyInjection`, used by Tomb Editor's `LevelSession` and WadTool's `WadSession`; each app keeps its typed session classes and its host |
| Session hosts | differ: `ILevelSessionHost` has one `Current`; the workspace has two role slots and the main selection |
| Messenger registration | kept per app: three copies of a three-line `TryAddSingleton<IMessenger>` (`AddTombEditorMessenger`, `AddTombIdeMessenger`, `AddWadToolMessenger`); sharing would need CommunityToolkit.Mvvm in `TombLib.Workbench` (question 5) |
| Notifications | Tomb Editor's `INotificationService` does the same job, but lives in `TombEditor.Core`, and `PopupType` is in `TombLib`, which `TombLib.Workbench` does not reference; WadTool needs one per window. Keep WadTool's own until the type can move (question 5) |
| Exit and validation | share as they are: `ServiceProviderExit.DisposeAtExit`, `ValidateScopes` and `ValidateOnBuild` in Debug |
| Ratchet scans | share: move `GodFileScan` and `AmbientAccessScan` of `Tests/TombEditor.Core.Tests/Infrastructure` to `Tests/Shared` with a rule table per app (`StaticStateScan` is there already) |
| Undo | differ: a history per wad session and per editor session in one tracker; Tomb Editor has one per level |
| Editor sessions | WadTool only: Tomb Editor's dialogs edit the level in place and need no scope |
| Command groups | not needed: WadTool has no legacy table |

### 4.4 Lifetimes and tests

| Scope | Begins | Ends | Owns |
|---|---|---|---|
| App | `Program` builds the container | `DisposeAtExit` | the rest |
| Wad session | `IWadWorkspace.Open(area, wad)` (open, new, save of a new wad, convert) | the next `Open` or `Close` of its slot, or the app | wad, history, document state, tree selection, editor registry |
| Editor session | the editor launcher, before the window shows | the window closes, or its wad session ends | target, working copy, undo stack, messenger, notifications, tool windows |

Tests build the app scope without WPF (`new ServiceCollection().AddWadToolMessenger().AddWadSessionServices()` with
scope validation) and run on Linux from `Tests/WadTool.Core.Tests`: a replace ends the old session's services and
unregisters them, the other slot keeps its session, the main selection follows; two editor sessions on one wad have
their own undo stacks and messengers, a message on one reaches nothing of the other, disposing one leaves the other;
ending a wad session ends its editor sessions; a wad service resolved in an editor scope throws.

### 4.5 Slices

Each slice is one branch (`agents/WT-GOD-n`), builds, keeps the characterization goldens of `Tests/WadTool.Tests`
unchanged, and leaves the tool object forwarding to what moved; a forwarder goes with its last caller.

| Slice | Scope | After |
|---|---|---|
| WT-GOD-0 (done) | Guards: the shared scans to `Tests/Shared` (own commit), the WadTool ratchets of 4.6, scope validation and `DisposeAtExit` in `Program`; delete the dead members and the test-only `WadActions` methods, moving their characterization onto the live path (`WadToolShell`, `WadObjectOperations`) | none |
| WT-GOD-1 (done) | Sessions: `WadTool.Core` (net10.0, no WPF) with `WadSession`, `IWadWorkspace`, `WadSessionChangedMessage`, the messenger; `SessionSlot<T>` in `TombLib.Workbench` with Tomb Editor's slot on it (own commit); the tool object's wad setters forward to `Open`; `WadHistory` per wad session (its clearing on replace goes); the Linux tests of 4.4 for wad sessions | 0 |
| WT-GOD-2 (done) | Fan-out, beside 1: configuration and settings by constructor (119 uses); the notification service and the reporting of cores (41 uses), messages shown only by the window that posted them | 0 |
| WT-GOD-3 (done) | Wad state: document state and `WadChangedMessage`, tree selection, the main selection read from the workspace (which holds it and sends `MainSelectionChangedMessage`), `IReferenceLevelService`; `IWadDocument`/`IWadSelection` over them; the hub subscribers move to messages (`WadToolCommandContributor`, `WadToolShell`, `MainWindow`, `WadToolStartup`, `WadHistory.RunUnrecorded`) | 1, 2 |
| WT-GOD-4 (done) | `WadActions` into cores and prompts: files onto `WadFileService`, slots and copies onto `WadContentService` and `WadObjectCopy` (the interactive copy asks, then runs the plan), reference level onto its service, mesh and animation files onto `WadMeshFiles` and `WadAnimationFiles`; delete `WadActions.cs` | 3 |
| WT-GOD-5 (done) | Editor sessions, editors still modal: the launcher (replaces `EditObject`, `EditSkeleton`, `ShowMeshEditor`), targets, the editor messenger, the editor signals off the hub, one undo stack per editor (no more `ClearAll` on a shared stack), tool windows owned by the scope, editors read their target's wad; the Linux tests of 4.4 for editor sessions | 3 (4 for the file prompts the editors call) |
| WT-GOD-6 (done) | Split `MeshEditorWindowViewModel` along its modes and areas (tree, texture list, vertex tools, face attributes, close), and the animation editor along its own (below) | 5 |
| WT-GOD-7 (done) | Delete the tool object: the last forwarders, the hub, `IWadDocument`, `IWadSelection`, their ratchet measures | 3 to 6 |
| later | Editor commits as wad steps (question 2); editor undo on Toolkit histories; pure wad logic into `TombLib.Data`; modeless or several editors; more than two wads | owner |

The view model of each of the two editors puts together the parts of its window, and the views bind to a part by its path.
A part has the state of its area and gets the parts that it needs by constructor; what all of them need (the model of
the editor, the hosted controls, the popup, the saved mark) is in the context. The parts of the animation editor
(`WadTool/Features/Dialogs/AnimationEditor`):

| Part | Holds |
|---|---|
| `AnimationEditorParameters` | the fields of the current animation: name, state, frames, velocities, blend, root motion |
| `AnimationEditorKeyFrame` | the rotation, the position and the box of the key frame at the cursor |
| `AnimationEditorSkeleton`, `AnimationEditorBoundingBox` | the bones, and the box tools that work on the ticked ones |
| `AnimationEditorTimeline` | the cursor with its game frame, the selection, the status text |
| `AnimationEditorPlayback` | the clock, the chain of animations, the blend, the grid that moves |
| `AnimationEditorList` | the rows, the filter, and the way from a row to the current animation |
| `AnimationEditorListTools`, `AnimationEditorFrameTools` | the changes of animations and of key frames, each with its clipboard |
| `AnimationEditorFiles`, `AnimationEditorDialogs` | import and export; the windows that open on the animations |
| `AnimationEditorSounds`, `AnimationEditorViewOptions` | the sound preview; what the 3D view draws |

The messages of the editor reach `AnimationEditorWindowViewModel` alone, which tells the parts in a fixed order: an undo
step ends the edit that goes on and reads the key frame before the list shows the animation again. A part never registers
for a message.

This replaces the earlier sketch for WT-GOD-1 (an app scope, a "wad pair" service, a scope per editor window): the
pair becomes the workspace over two wad sessions, and the editor scopes come in WT-GOD-5, after the state they read
has left the hub.

### 4.6 Ratchets

Built: in `Tests/WadTool.Tests/Architecture`, with the equal-to-ceiling rule of `GodFileRatchetTests`. The scans, the
reading of a project's sources and the check against a ceiling are shared in `Tests/Shared` (`GodFileScan`,
`AmbientAccessScan`, `ProjectSources`); each application keeps its measures and rules beside its ceilings. They read
files and start no WPF, so they run on Linux through `Tools/CloudSession/run-tests-linux.sh`, as the operation
characterization of that project does; they stay there when `WadTool.Core.Tests` exists, because they measure the WPF
project. The counts below are those of the design, before the dead members were deleted:

- `WadToolGodFileRatchetTests`: `WadTool/WadToolClass.cs` lines (419) and nested event types (23);
  `WadTool/WadActions.cs` lines (1,170) and methods (25); `MeshEditorWindowViewModel.cs` lines (1,552); the lines of
  the `AnimationEditorWindowViewModel` partials (2,621).
- `WadToolAmbientAccessRatchetTests`, per project (WadTool, and WadTool.Core at zero): mentions of `WadToolClass`
  (132 lines in 34 files), subscriptions to `EditorEventRaised` (13), uses of the service locator (12), of
  `DialogHost.Current` (3), mutable static state.
- An architecture test of `WadTool.Core` (`Tests/WadTool.Core.Tests/Architecture`): plain .NET target, no UI
  framework in the project file, references to `TombLib.Data` and `TombLib.Workbench` only, no UI assembly in the
  compiled assembly.

The measures of the tool object (its lines and event types, the mentions of `WadToolClass` and the subscriptions to
`EditorEventRaised`) and of `WadActions.cs` were removed with the files; the ratchets keep the two editor view models,
the service locator, `DialogHost.Current` and the mutable static state.

### 4.7 Open questions

1. **The hub as one session.** This document recommends app-level slots over one session per open wad instead of one
   session for the pair (section 3, option A). **Built this way.**
2. **Editor commits as undo steps.** Today an accepted editor ends the wad history with a barrier. The static and
   skeleton editors already commit by replacing the object instance, which `WadChange` records; the animation and
   sprite sequence editors could do the same with a copy. Then "Edit animations" is one undoable step of the wad,
   and only the mesh editor in tree mode (live edits of shared meshes) keeps a barrier. A behaviour change worth
   making?
3. **`WadTool.Core`.** A new project gives Linux tests and a structural no-WPF rule, as `TombEditor.Core` and
   `TombIDE.Core` do. The alternative is a folder in WadTool checked by a source scan. The project is recommended. **Built.**
4. **Editor undo.** Keep the legacy stack per editor session for now, or move the editors' undo onto Toolkit
   histories (the workbench undo keys would then work in the editors)? Recommended later, as its own slice.
5. **Shared small pieces.** CommunityToolkit.Mvvm in `TombLib.Workbench` for one messenger registration; a neutral
   severity so the notification service can move to `TombLib.Workbench`. Worth it, or keep per-app copies?
6. **The same file in both roles.** Two sessions hold two copies; saving the destination leaves the source stale.
   Acceptable as today, or should the workspace say so?
