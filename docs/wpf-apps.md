# The WPF applications

Tomb Editor, WadTool and SoundTool are native WPF applications; TombIDE is WPF too (see `docs/tombide.md`). This file
describes how the three editors are put together, how they host the Vulkan views and the dock, and how a window is checked
against the WinForms original it replaced. The theme model is in `docs/darkui-wpf.md`.

## Shape of an application

Every application starts the same way:

1. `WPFInitializer.InitializeWPF` (TombLib.WPF) creates the `Application` with the DarkUI templates merged, loads the English
   localization, creates the `AppThemeService` with the dialogs bridge, lets the application add its theme contributors, applies
   the stored theme, and returns the `ServiceCollection` with the shared services: the dialog catalog (Toolkit dialogs), the
   message box, the localization service and the theme service.
2. The application adds its own composition root on top (`TombEditor.Composition`, `WadTool.Composition`, `SoundTool.Composition`):
   its commands, key bindings and settings stores, all registered lazily so that batch mode and a second instance build the
   container without creating services.
3. The main window and the dialogs are views over view models.

**Views.** In Tomb Editor and WadTool a dialog is a folder under `Features` holding `<Name>Window.xaml`, its code-behind and
`<Name>WindowViewModel`; SoundTool keeps its windows in `Views` and view models in `ViewModels`. View models use CommunityToolkit.Mvvm and reach the world through service interfaces
(`TombLib.WPF.Services.Abstract`, `TombEditor.Services`, `WadTool.Services`), not through window types, so they can be tested without a
window. Dialogs open through the dialog service and a `DialogHost`; ownership, modality, Esc and Enter, initial focus and the
remembered size and position are the host's job. The main windows keep some handlers in code-behind (WadTool's `MainWindow` is split
into partial files for the menu and the tree); new logic goes into view models and services.

**Text and icons.** User-visible text comes from `ILocalizationService` in view models and from the `Localize` markup extension in
XAML. The English files are `TombLib.WPF/Resources/Localization/EN/*.json` (`Common`, `TombLib`, `TombEditor`, `WadTool`, `TombIDE`);
`LocalizationKeyTests` check that every key used in code and XAML exists in them. Icons are SVG files in `TombLib.Icons`, used through the
`tomb:Icon` markup extension; the catalog also generates the bitmap buckets (`@1x` to `@4x`). Icons follow the palette: white glyphs
invert on a light theme. The icon of a command of Tomb Editor stands in one table (`CommandIcons`), which the menu, the toolbar and the
command palette read; a command that no button or menu item shows with an icon has none, and its row in the palette keeps the space.

**Settings.** The programs keep their options in JSON files in the user data folder of the suite, and read the `ConfigurationBase` XML
files of earlier versions once, when their JSON file does not exist yet; the class names of those configuration types are serialized and
are never renamed. Tomb Editor declares each value by id over the workbench settings (`WorkbenchSettingsStore`). WadTool and SoundTool
hold one record each over `JsonRecordStore<T>` of `TombLib.Workbench`, which merges the changes of two open windows, sets a damaged file
aside, leaves the file of a newer version alone and writes a failed change again with the next one or when the window closes; the store
of each tool beside it holds only the shape of its file (defaults, limits, upgrade steps). Window placement, dock layouts and the theme
selection are stored there too. The user's key changes are kept in a JSON file of their own (`TombEditorKeyBindings.json` for Tomb Editor).

**Commands and keys.** Commands are declared in the workbench command catalog (TombLib.Workbench) and bound to keys by
the key binding service with user overrides; the key router of the window feeds it, and a key falls through to the
focused control when the command cannot run or the focus is in a text box. TombIDE has an agent bridge (an MCP relay)
that exposes its commands to an agent. `AddAgentToolController` registers what the window needs for it, and one
`AgentStatusIndicator` element in the status bar shows the connected agent and its Stop. Its height, gaps and visibility
live in that control and nowhere else.

**Extensions.** Tomb Editor, WadTool, SoundTool and TombIDE start the extensions of the user before the main window is made (`ExtensionStartup`). `TombLib.Extensions` is what every extension builds
against, `TombLib.Extensions.Wpf` has the panels and windows of extensions, `<Program>.Extensions` has what only one program gives, `TombLib.Extensions.Hosting` finds and runs them, and `TombLib.Workbench.Wpf.Hosting/Extensions` has the menu, the page and
the dialogs. A program adds its `ExtensionEnvironment`, its settings and its messages in one call of its composition (`AddSoundToolExtensions` is the shortest one). In SoundTool an
extension reads the open catalog with what is not saved yet, hears of its changes, changes its sounds as one undo step (`SoundEdits`), and has commands in the menu of the list; the edits go through
`MainViewModel.ApplyChange`, which takes a whole new state of the catalog. In WadTool the changes of an edit are worked out beside the wad (`WadEditPlan`) and go into it as one step of `WadHistory`
when all of them are possible. In TombIDE it reads the open projects and their levels, hears of changes, and opens and closes projects. It also works with the scripts, the Problems list and the builds of a project, and keeps data of its own in the project file (`docs/tombide.md`); the rest of a project it changes only through the commands of the program. A program registers an `IProgramActivity` that keeps those commands out of
what it is in the middle of, such as an open dialog or a build. A start that ends before the main window, such as a batch build or one that hands its file to the running program, starts no
extension.
An extension that runs a command of the program gets a `CommandOutcome` that says what became of it. So the body of a command must say when the user cancelled, when it could not do its work and when it failed:
it returns a `CommandEnd`, and `EndRun` ends the run with it. That is silent, because the command has told the user already. Work that goes on after the run, such as an export that writes its file, belongs into
`CommandEnd.InBackground`: the user goes on at once, and an extension waits for the end of the work (`CommandWork`). In Tomb Editor a body of the command table can also return `false`, and
`InteractiveCommandRunner` then takes the message that the body gave the user (`INotificationService.Refuse`, or one of the type Error) as the reason.
A command that can run without asking the user takes values from an extension: the program registers them with `AddProgramCommandValues`, and they arrive as the arguments of the command.
In Tomb Editor `CommandValues` describes them and `InteractiveCommandValues` carries them: what a key, an arrow of the selection or a question of a window decides for the user (the step height, the corners,
the split, the answers before a merge) is a value there, whose default is what the user has set. An answer that is `null` means that nobody gave one, and the command asks. With the answer no it ends as not possible and says why.
A command that opens, saves, imports or exports takes the paths of its files in the same way. The question about unsaved work is never a value: only the user answers it.
With the value `unattended` the import of an old level leaves no window open, and what it would ask becomes a warning (`LoadReporter`). `Level.LoadWarnings` keeps the warnings of an open or an import, and extensions read them as the `LevelLoadReport` of the level.
Edits outside of a command are one undo step when the extension makes them in `RunGroupAsync` of the edit service. The group is an `ExtensionRun` like that of a command, so an edit joins the newest step as
long as nothing came between: nothing holds the history or the user up while the work waits, and what the user does meanwhile stays a step of its own and splits the group. The group belongs to the file that
was open when it began. Every step has the id of its extension as its author (`null` for the user); steps of two authors never merge, and what an extension changes in the run of another one belongs to the step of that run. `UndoOwnAsync` undoes the newest step only when the asking extension
is its author. `CheckAsync` goes through the same checks as the edit and stops before the step, so a new check belongs in the plan of the edit and not in what carries it out.
A command that names a `ContextMenuPlace` is also in that menu of the right button (`WadMenus`, `LevelMenus`); `ExtensionsMenu.AddTo` adds it after the entries of the program. The command learns from the
selection what it is for. In Tomb Editor a click with the right button selects nothing, so `ExtensionMenuItems` lets the command see what was clicked as selected while it says whether it is available, and
selects it only when the user chooses the command.
What only one kind of object has is in a record of `ObjectSettings`, such as `LightSettings`. `ObjectSettingValues` reads and writes them, `ObjectSettingsCheck` knows their limits, which are those of the windows of the
editor. A value that the type of the object or the engine does not have is `null`, and an edit with it is refused. `ItemPropertyCheck` brings Lua properties into the form in which the panel writes them, because the scripts of
the level hold the text as it is. A ghost block has a sector and a shape and nothing else, so it goes its own way through the edit (`GhostBlockEditCheck`, `GhostBlockEditSteps`).
The settings of the level are a `LevelSetup`. `LevelSetupValues` shows only what the engine uses, by the same questions to `EngineSpec` as the level settings window, and an edit writes a `ChangeSetup` into one copy of the settings
(`LevelEditPlan.Settings`), which the level gets last. So the other changes of the edit are checked with the settings before it. The movement of Lara goes through `MovementProfile.FindProblems`.
The files of a level (`AddLevelFile`, `ReplaceLevelFile`, `MoveLevelFile`, `RemoveLevelFile`) are changed in the same copy, in the order of the edit, with what the level settings window does: the sound catalog beside a wad
comes along, and the wads can switch the engine. A model comes in with one of the import presets of the program, and with a scale and a name of its own when the edit gives them. `LevelFileLoads` reads the files off the UI thread between two visits there, so such an edit does not end at once, and an unreadable file refuses it. The user works on meanwhile, so the second visit looks again for what the edit needs, and the files are read
again when the level has another path or other settings of a texture by then. Reading all files again is
no edit; the commands `ReloadTextures`, `ReloadWads` and `ReloadSounds` do it.
`ChangeTexture` and `ChangeAnimatedTextures` work in the copy too (`TextureEditCheck`). A copy of a texture shares its squares with the original, so `DetachTileMaps` comes before the first change; a frame of an animated texture names
the texture object of the level and not the one of the copy, because the level keeps its own.
Event sets are read apart from the level (`ILevelEventSets`), because their nodes can be many. `EventSetCheck` works on copies of all sets, one change after the other, so the objects of the same edit can name a new set, and
`EventSetsSnapshot.With` makes the state that the level gets. `EventSetOrder` puts the sets in the order of the list, as the window does. An event that stays the same is not checked again.
An extension brings functions for nodes in its folder `NodeCatalogs` (`ExtensionNodeCatalogs`). They join `ScriptingUtils.NodeFunctions` before a level is open, and `GetNodeScripts` gives the compiler their files, whose copies begin with `Ext_` and the id of
the extension; the number after it tells ids apart that differ only in their signs. A batch build takes them too, without starting the extension. A function that no catalog has is named when a level is opened and built, and its nodes stay as they are.
The marks of extensions (`ILevelMarks`) are in `LevelMarks`, by room and by view, and are no part of the level. The 3D view gets texts as labels and lines as `RenderScene.MarkLines`, those of a room out of the picture too, because they can reach into it; a box is twelve lines there. The 2D map and the
2D grid draw theirs with `FlatMarkPainter`, which keeps shaped texts and draws all slanted lines of a color at once. Without marks a view asks one dictionary or finds `null`. `LevelMarksChangedMessage` tells the views to draw
again. A mark without a color gets the one of the outlines on the map, which follows the theme, and black or white in the grid, whichever can be seen on a floor.
A `LevelLine` with a `LevelLineStyle` is drawn by `DrawnLineRenderer` instead of the hairlines: with a width, a soft edge that is dark or light against the color, an arrow head, and faint where a wall hides it. It leaves the gizmo free (`GizmoArea`). A line can also end at an object
(`FromObject`, `ToObject`). `ObjectEnds` finds the place of the object with each picture, so the line follows a drag without another call, and it is gone with either object. While the selection is hidden for the picking of a color, `RenderScene.Shows` leaves out the lines at objects.
`ILevelColors` gives the colors of the color scheme of the views and tells when the user changes one of them. `ILevelSelection.LastSelected` tells whether the objects or the sectors were selected last, because the editor keeps both.
A room of a level has two numbers: `LevelRoom.Number` is its place in the level file, and the place in `LevelContent.CompiledRooms` the one in the compiled level, which `LevelReader` asks the code of the compilers for.
`TurnRooms`, `MergeRooms` and `SplitRoom` are the room work of the menu (`RoomWork`). It runs the same `RoomTransforms`, `RoomMerging` and `RoomSplitting` with `keepsView`, so they send no request to the camera, and `SelectionFollow`
moves the selection to the rooms and sectors that took the place of the selected ones. Such a change is an edit of its own, because it replaces rooms that the other changes would name. A group makes one step of it with others.
An edit names a free number for a new room or a copy; a room that is there keeps its own, as in the room list. `AllowOversized` lets a room be larger than the engine takes, as the box in the windows of the editor does.
A selected half of a sector is a `HalfSector`, named by the same `LevelFace` that an edit textures. Of the commands of the editor, a raise or a lowering of the floor or the ceiling and the texturing change only the
selected half; all others, also the smooth raise and the raise of an extra split, change the whole sector. An edit shapes the main half with
`SurfaceChange.Heights` and the other one with `Step`.
`IOpenLevel.ReadDrawnAsync` gives the faces of a room from `room.Drawn`, so with diagonal steps, folds and portals as the 3D view shows them, and with the light of `PortalLight`, which matches the rooms at their portals as
the compiled level does. Outside the lighting mode the rooms are not lit after a change, so `ILevelLighting.GetLight` calculates the light of an outdated room
for the reader alone. `RoomLight` keeps it until `Room.InvalidateLighting`. Added faces (below) are among the faces, and the ones that they cover are not.
Files by path (`WadFilesByPath`, `CatalogFiles`) go through the operations of the main window, with the question about unsaved work, but a failure goes only to the extension and shows no message box.
The animation tools of an extension (`EditAnimations`) use the same code as the animation editor, on key frames that were never turned into the radians of its 3D view, so an untouched frame keeps its exact values.
With `EditAnimations.MovesFrameLinks`, `AnimationFrameLinks` moves the commands, the state changes and the links of the other animations too; without it, only what the editor moves by hand.
`IOpenWads.ReadPicturesAsync` names the file of a picture only when it is one (`WadTexture.FilePath`): the pages of a converted wad have a name in the image too. `SetPictureFile` gives every face and every frame that shows the picture
one new texture, because the file of the wad keeps each picture once.
What a loader leaves out or repairs goes into the log and into `Wad2.LoadNotes`, which an extension reads as `OpenWad.LoadProblems`.
`ILevelWads` lists what the wads and sound catalogs of the level hold. A model is read on its own (`WadModel`, the same type in WadTool): `WadModelReader` copies the object on the UI thread and turns it and its pictures into
the types of the extensions in the background. `LuaPropertyInfos` makes the records of Lua properties for both programs, and `FindSamplesAsync` looks for the files of samples off the UI thread, by the rules of the compiler (`LevelSettings.GetSoundPaths`).
`ILevelBackups.WriteCopyAsync` writes the level to a file that does not become its own: `LevelCopies` refuses it, and `LevelCopyFile` rewrites the paths for the folder of the copy with the `LevelFileMove` of a save and takes that back at once.
Whether something else has written the file of the level is decided by `DiskFileStamp` alone, for the question before a save (`LevelFileServices.IsOwnFileChanged`) and for `IOpenLevel.ReadFileStateAsync`. `OpenLevelMark` knows which files other windows have open.
`ILevelBuilds.BuildAsync` runs the command `BuildLevel` like the user, so its questions, its checks and the rule that nothing runs beside it are the same. `LevelBuildDialogs` follows every build with a `LevelBuildLog`, which
hands the lines of the window on and keeps them for the `LevelBuildOutcome`; the window of a build that an extension asked for closes by itself, after a failure only with `LevelBuildOptions.ClosesWhenFailed`. `Ended` comes when the window is closed and the level can be changed again.
`ILevelChecks` adds checks to "Check level". `AddedLevelChecks` holds them for the program, and `ExtensionCheckSource` runs them for the list of the problems, after those of the program. A check runs in the background as work that may only
read, and it reads the copies of `IOpenLevel`, so it never sees a level that is half changed. `FoundProblems` looks through what it returns before the UI thread turns it into findings: a room, an object or sectors that the level does not have are left
out, and a finding without a text or with a wrong code is the failure of the check. A check that tells no progress for two minutes counts as failed too. Nothing can end its code, so it is not started again before it has ended by itself. The id of a finding is `<extension>/<check>/<code>`,
by which the level keeps what the user ignores. `LevelCheckAccess` runs all checks with the command `CheckLevel` like the user, and tells the extensions when a run came to its end.
It lists the checks of the next run too, with the name and the description that the list of the problems shows.
`IEnemyWays` reads the pathfinding boxes and searches the ways of enemies over them. `PathfindingBoxes` makes the boxes of the level of a session once for everybody who asks, the 3D view (`EnemyReachService`) among them, and keeps those that it made
last: a copy of the level is taken on the UI thread, and the boxes are built from it in the background. A search takes little time and reads the rooms of the level, so it runs on the UI thread. An edit meanwhile makes a question wait for the boxes of the
new level, so an answer and the revision that it names always belong together. The number of a box means nothing after an edit, and therefore each answer holds the boxes that its numbers belong to.
A box has its zone for each kind of movement of the engine (`EnemyBox.Zones`) and the sectors that belong to it (`EnemyBox.Parts`). What is wrong with the boxes, `PathfindingPreview.Warnings` tells as data, because the preview has no log for the warnings of the generator.
`ILaraWays` asks the movement rules of the way check (`MovementRules`, `JumpReach`, `RouteFinder`). `LevelGround` keeps them over the level of a session until it changes. Bridges and shut trapdoors are floors in them (`BridgedSpace`), doors are not looked at.
There is no copy of a level that the rules could work on. One jump and the moves from one sector are found on the UI thread. A way is searched in the background on the open level with rules of its own, and like the checks of the level it ends without an answer
when the level changes.
`ILaraWays.WalkThroughAsync` plays the level through in the same way (`LevelGround.SearchAsync`). `WalkthroughReader` copies what `PlayabilityCheck.Judge` gives, from which the check makes its messages too, so both say the same. What the check leaves out of its
messages because Lara may get there on a way that it cannot judge is marked as doubtful in the records.
`ILevelTextures` reads parts of the texture pictures and changes their files. A loaded `ImageC` of a texture is never written to, so the pixels are copied in the background. A change is the only place where an extension
writes a file of the user that is not its own, so `LevelTexturePixels` asks the user first, each time, with the name of the extension and of the file. `TextureFilePatch` makes the new content before the question and reads it back like the level, so a format
that cannot hold the pixels is refused. A file whose other pixels would change is refused too (`TextureFileFormat`). The file is no part of the level, so there is no undo step.
`ITriggerCatalog` tells what the values of a trigger can be. It reads the same `TriggerOffers` that the edits are checked with, which are the lists of the trigger window, so what it offers can be given to a trigger.
`ILevelView` moves the camera of the 3D view and searches in it. The view attaches itself to `LevelView` as `IShownView`, as it does to `CameraRequests` for the rest of the editor. `ViewCamera` has the angles of
a flyby camera that looks the same way, not those of the orbit camera. A search goes through the picking of the pointer, so it finds what the user could click; only a ray also finds what is behind the
camera or in a room that is not shown. `FindAll` takes many rays in one visit to the UI thread.
A point that a tool or a search gets (`ToolPoint`) says where on the face it is, which way the surface looks, what texture it shows there, and which keys are held. `PointedFace` finds that out for the one face that was hit
(`FaceSpot`), and only for a stroke or a search: the shape that hangs at the pointer needs just the sector. A stroke of a tool with `LevelTool.KeepsPress` looks nothing up after the press; it gets the ray of the pointer.
`ILevelView.DrawAsync` draws the scene of the view into a picture (`IShownView.Draw`, `LevelPictureRenderer`). It takes a renderer of its own for each picture and collects the rooms on its own too, so the view and what the
pointer finds in it stay as they are. What follows the pointer, and every text but the names of the rooms, is in no picture; what only helps the work is there on request (`Panel3D.SceneFrame`). `ViewContents` are the switches of the view, for a picture and to read them (`ILevelView.State`).
A picture in the lighting mode has the light that the rooms hold, so `ILevelView.LightAsync` lights outdated ones before (`ILevelLighting.LightRooms`).
`IOpenLevel.GetChangesSinceAsync` names the parts, rooms and objects that changed after a revision. `LevelChangeLog` writes them down from the messages of the program, so a new message about a change of the level (`ILevelChange`) needs its part there;
a test asks for every kind. Objects that go or move with something else, such as the triggers of a deleted object, have no message of their own, so the log compares the places of all rooms and objects when it is asked.
The same goes for what shows a name or a file from elsewhere, such as the volumes of a renamed event set and the rooms with a texture of another file: `LevelReadings` holds what the level settings give to an extension, and the log compares it with the reading before. What it cannot name exactly it names too widely, and for a revision that is too old it answers `null`.
`IOpenLevel.ReadObjectsAsync` then reads only the objects that it names.
A command that an extension runs (`IProgramCommands`) belongs to it: `ExtensionRuns.CommandCaller` tells `TombEditorUndoContributor` which extension runs it, and the step of the command gets its name in the history (`UndoWork`). In a group,
the step joins the one of the group. An entry of `ILevelHistory` has the rooms that its step touched, with the names that they had then (`LevelHistoryLog`), which each undo instance names with `FindRooms`.
`ILevelModes` tells the mode, the tool and the shape of the brush. An extension changes them with the commands of the program. `CommandRun.HeldKeys` has the modifier keys of a click. They are read before the values are asked for, and
are none when a key or another command started the run, because the keys of a shortcut are no choice of the user.
A `LevelPiece` is what the clipboard of the editor would hold, with a version, a checksum and a list of what it needs. `ILevelPieces` makes it, and an edit with one `AddPiece` places it through `PiecePlacement`, which calls what a paste of the
user calls. A change of the clipboard format needs a new version of the piece that still reads the old one.
Files that are dropped on the 3D view go to the editor when it knows their kind (`DroppedFiles.IsOwnKind`), and otherwise to the first extension that has asked for the kind (`ILevelDrops`). Its handler starts after the drop.
`ExtensionNotices` calls the handlers of an event on the UI thread, waits for none of them unless the caller does, and names an extension whose handler failed. A service that changes the open
file for an extension does so inside `ChangeAs`; a `NoticeQueue` collects the messages of the program and knows whether one extension made all of the change, which the notice tells it as `IsOwn`. It tells them in a turn of its own. When the user saves a level to go on to another one or to end Tomb Editor, `LevelLeavingMessage` has the waiting ones told at once, while the level is still open; a message loop at that point would let a second Close or another file in.
`IExtensionLog` writes to the log of the program. The column of the logger holds `Extension <id>`, which `ExtensionLogs` sets, so an extension cannot write in the name of another part. A failure that the program notices
(the start, a notice, a command) goes through `ExtensionLog.Fail` and has the same stamp; the page of the extensions then shows a button to the log beside the extension. More than 200 entries in 10 seconds are left out, and the log
says how many; the failures that the program notices are counted apart. The text of an exception is a part of the entry, indented and cut like the rest.
An extension sets its own options with `IExtensionOptions.SetAsync`, and the program saves them in its settings (`IExtensionSettings.ChangeOptionsAsync`). An open page of the options follows (`ExtensionsViewModel.BeginFollow`): each row knows
the stored value, so only what the user has changed there stays, and OK and Apply write only that. An option that several programs have in common is the matter of the extension, which has one data folder for all programs: the
remarks of `IExtensionOptions` say how, and `ExtensionOptionSetTests` does it with two programs.
A `ColorOption` opens the color picker of the program. An option can be grayed by a switch that is off (`EnabledBy`) or by one that is on (`DisabledBy`), and one with `IsOnPage` off is kept like the others but not shown, for a value that a command of the extension changes.
A `ButtonOption` is a button among the options: it has no value, so nothing that reads or stores values sees it. `ExtensionButtons` runs it with the values that the page shows, and `ButtonOptionRow` shows the answer beside it.
The work goes on when the options are closed. Each opening makes a new page, so `ExtensionButtons` keeps the work that goes on: the new page joins it once its window is modal (`JoinRunningButtons`), shows that it goes on, can cancel it and gets its answer, and a second press begins nothing.
`IExtensionQuestions` asks the user. `ExtensionQuestions` lets the questions of all extensions take turns and takes them back when the program ends; `QuestionWindows` shows them with `IMessageBoxService`, the list of `DialogHost` and the dialogs
of Windows. While a window of the program is modal a question is refused as `Busy`, so an extension never blocks what the program is in the middle of. What a `ButtonOption` asks while it runs is the exception: its run (`ExtensionRun.Owner`) names the window that it stands in, and the question opens over that one, or over the main window once that one is closed. When the user opens the options again meanwhile, the question opens over them from the moment their page of extensions is shown; before that it is refused as `Busy`.
A service that asks the user before it changes something for an extension names the extension in the question. It gets one instance for each extension (`ExtensionService.CreateForEach`), as `ScriptEdits` and `ProjectPluginChanges` of TombIDE do; what it shares with the others, such as the notices, is in a
class of its own that the instances hand on. It refuses what cannot be done before it asks, looks again after the answer, and says in its outcome what is left when the work fails half way.
The window of a question opens a moment after the question was asked, and another extension can ask or begin something in every `await`. So one object that all extensions share asks the question, remembers until the answer that one is open, and begins the change directly after it; what takes time to look at again is looked at while the change goes on. In TombIDE `ProjectOpening.AskAsync` does that for the plugins, the levels and the archive of a project.
`IProgram` tells what the program is: its version (that of the solution), the version of the library, the language and whether the theme is dark. `ProgramTheme` follows `AppThemeService`, and the extensions hear only of a change between
light and dark.
Extensions that come with the programs are in the folder `Extensions` beside them (`SuiteUserData.SuppliedExtensionsFolder`), which no program writes to. Their projects are in `Extensions`, and `SuppliedExtensions.targets` copies them into the output and the published folder; a new one also needs a line in the list of
`Installer/Velopack/Pack-Suite.ps1`. `ExtensionFinder` reads both folders. An extension that the user has installed takes the place of a supplied one with the same id, and the supplied one is back when the user removes it. A supplied extension is turned off at first like every other, has no button to remove it, is not announced as new,
and is only listed in the programs that it has a part for. `TombEditor.TriggerLinks` draws arrows from triggers to the objects that they act on. It uses nothing but the libraries for extensions; `LevelFollower` has its copy of the level, and `LinkView` shows the lines when the user has been quiet for a moment.
An extension can come as one file with the ending `.tombext`: a zip archive with the content of its folder, `extension.json` at the top. It has an ending of its own because a zip archive can be anything, and because Windows would unpack it on a
double click instead. `ExtensionPackageReader` unpacks everything once in the memory and refuses it before anything is written: paths out of the folder, names that Windows does not allow, too many files or too many bytes, damaged content, a missing
description file or DLL, and a wrong version of the library. `ExtensionInstaller` then puts the folder into place as a whole. All programs share the folder of the extensions, so what is in use waits in `.changes` for the next start of any program, and so
does each removal. A new extension leaves a note for each of its programs, by which `ExtensionHost` turns it off there whatever the settings still say. The note is written before the extension waits, and what waits stays when the last step fails, so an installation that ends in the middle leaves the older version or the newer one. An author makes the file with `Compress-Archive` or the `ZipDirectory` task of MSBuild.
`ExtensionStartMarks` guards against an extension that ends the process while it starts, which no `catch` sees. While the extensions start, the program holds a file in `.starts` open that names the one that starts now, and empties it afterwards and while one of the command line starts. A file
with an id that nobody holds is of a program that ended there: the extension is blocked in that program until the user tries it again on the page or another version is installed.
For authors, `--extension <folder>` starts the extension of that folder in this run alone, for example from the output folder of its project under a debugger. The switch can stand there several times. The extension takes the place of an installed
one with the same id, is always on, and neither its switch nor its options are stored: its options begin as they are stored and then live in the memory (`RunSettings`). With `--no-extensions` beside it, it is the only one. Its data folder is the one of its id, as always. Tomb Editor and
SoundTool open a window of their own for it, as WadTool always does. TombIDE cannot, because two of them never share a configuration folder: when one runs, it says so and ends with exit code 1, and `--config-dir` names another folder.
`ExtensionStartup.Follow` ends the extensions when the main window has closed: the tokens are cancelled, the handlers of `Ending` get at most five seconds, and the message loop runs until then for what has normal priority, so
a program with this call shuts down in `ExtensionStartup` and not by its `ShutdownMode`. Extensions start with the context of the UI thread in all programs, so an `await` in them goes on there. Whoever calls a method of an extension that returns a task on the UI thread does so with `CallWithNormalPriority`; otherwise its awaits come back with the priority of the caller, and the wait at the end does not let them through.
An extension shows an item in the status bar with `IExtensionStatusBar`. `ExtensionStatusItems` keeps the newest one of each extension and tells the bar at most once at a time, after the input of the user, so an
extension can change its item as often as it likes. `ExtensionStatusBar.Attach` brings the items into the bar of a main window, with the menu of the right click that hides them; what is hidden is in the
settings of the program (`IExtensionSettings.HiddenStatusItems`). A bar that takes items has a `StatusBarPanel` with an `ExtensionStatusItemsView` in it. The panel gives each part its place and its room: the text in the
middle gives way first unless it tells of a failure, then the items, which go behind their "..." button (`OverflowRow`), and the texts at the left last. `StatusBarArrangement` decides that without WPF. A text that gets shorter keeps
its room for a moment and as long as a mouse button is down (`HeldWidth`), so that nothing moves with every number. In TombIDE only the bar of the shell has items, not the one of the studio.
An extension can have panels and windows of its own (`TombLib.Extensions.Wpf`, the only library for extensions with types of WPF, and experimental), such as a panel with notes and to-dos of the open level that stays beside the work, or a
window that shows a preview while the user sets up a generator. A panel is named while the extension registers (`IExtensionPanels.Add`), and `ExtensionPanels` gives it a command, so it has an item in a menu and can have a key.
In Tomb Editor `ExtensionDock` docks it like the panels of the editor and the item is in the Window menu; in WadTool and SoundTool `ToolWindowPanels` shows it in a window beside the main window, with the item in the Extensions menu.
In TombIDE a panel is a pane in the dock of the script editor, and each open project has one with a content of its own: `PanelPlace.ProjectFolder` says which project it is for, and the content ends when the project is closed. `ExtensionPanes` brings the panes into the dock of a project, and `StudioPanels` shows and hides those of
the project in front, for the Extensions menu and for the extension (`ShowAsync` also opens the page of the script editor). Without a project, or before its script editor has started, that is refused. The View menu of the script editor has the panes too. The built-in layouts show none of them, and the start page and the other pages of a project have none.
The layout of Tomb Editor names a panel only once it was shown, and that of the script editor of TombIDE names each panel of the extensions that run. When its extension does not run, the panel is hidden and keeps its place, and its id in the layout ends with `#waiting` if it was shown, so it comes back with the extension; the panel of an extension that is not installed any more goes.
The windows open through `DialogHost`. A dialog of an extension takes turns with the questions, and what the extension asks while it is open comes over it.
Before another layout is loaded, `ExtensionDock` and `ExtensionPanes` take the contents out of the panels one by one, and put them back when the load has ended or failed. So a content that throws while it is hidden cannot leave the window half built.
The content is made with the code of the extension inside an `ExtensionContent`, when it is seen for the first time. It belongs to that one place: an element that is in another panel or window already is refused. What it throws while it is made, laid out or drawn stays there: a text with a button to try again takes its place. An exception in a click, a timer or after an `await`
arrives at the handler of the program for unhandled exceptions, which asks `ExtensionFaults` first. `FaultOrigin` looks for the code nearest to where the exception was thrown: an extension is named and the program goes on, and a fault of the program is asked about as always, also when an extension had called it.
The one exception is an `ArgumentException`, `InvalidOperationException` or `OperationCanceledException` that a method of the program throws itself when an extension calls it: that is how the program refuses a wrong call, so it is a fault of the extension (`FaultOrigin.IsRefusalOfCall`).
After three faults in ten seconds the contents of the extension are taken out. What WPF throws itself, such as for a wrong binding, has no code of an extension nearest on its stack. When WPF threw it while it laid out an element, that element decides: inside an `ExtensionContent` it is a fault of the extension. Any other one is asked about too.
While the focus is inside a content, `TombEditorKeyGate` and `StudioKeyGate` leave the keys without Ctrl and Alt, and those that select, copy and delete, to it. `ProgramResources` has the keys of the colors and distances that extensions can rely on; each of them must keep its key and its type in every theme.
The public types of the six libraries are recorded in `Tests/TombLib.Extensions.Hosting.Tests/Goldens` (`PublicSurfaceTests`, renewed with `TE_UPDATE_GOLDENS=1`). The diff of a record shows what a
change means for the extensions that exist; the project file of `TombLib.Extensions` says which version it raises.

**Data of extensions in a file.** An extension of Tomb Editor can keep data in the `.prj2` (`IOwnLevelData`, `ChangeOwnData`) and one of WadTool in the `.wad2` (`IOwnWadData`, `SetOwnData`), both as
`ExtensionData`: a version that the extension chooses, and bytes. It is changed as a part of an edit, so an undo takes it back with the rest, and each extension reaches only its own part, by the id of its description file. One of TombIDE keeps it in the `.trproj` (`IOwnProjectData`, `docs/tombide.md`), which has no undo.
How it is stored is in `docs/tomblib.md`. Rules that follow from it:

- **The data belongs to the file.** Rooms and objects that are copied elsewhere leave it behind, it stays when rooms or objects are deleted, and it does not follow a changed slot of a wad. A conversion to TombEngine
  takes it along as it is, although the slots are other ones then. The extension copes with all of that itself.
- **Rooms and objects of a level** have other ids when it is opened again. So the data of a level comes with a list of rooms and one of objects (`ChangeOwnData.Rooms` and `Objects`), and its bytes name them by their place in
  the list. The list holds the instances while the level is open and the numbers of the file in the file, so it stays right without the extension too. A deleted one is `null`, and an undo of the delete brings it back.
  Where the editor puts another instance in the place of a room, a portal or a trigger, it says so (`ExtensionParts.Follow`): turning and mirroring, merging, cutting with a room, and splitting (the data then
  means one of the pieces). A copy, and an object that was cut and
  pasted, is another one, and so is a trigger or a ghost block that ends up in the new room when a room is split. A wad needs no such list, because an object there is its slot.
- **An extension that does not run** (not installed, turned off, failed) loses nothing: its part is written back byte for byte, but for the numbers in these lists. `MissingExtensionNotice` names it when the level or the destination wad opens, once for each file in
  a run of the program. Nothing warns where the file is not edited: a source wad, a reference level, a wad of a level, a batch build, TombIDE and SoundTool.
- **Older programs.** Tomb Editor 2.0.2 opens a level with such data only read-only, but its autosave writes backups without the data. WadTool 2.0.2 warns that the wad is of a newer version and saves it without the data when the user
  goes on; Tomb Editor 2.0.2 warns the same when such a wad is added to a level, uses it, and leaves the file as it is. TombIDE 2.0.2 changes the game settings in the levels of a project that it imports or opens, and writes them without the data and without a warning. A file without such data is no different from before.

**Faces of extensions.** An extension of Tomb Editor can give a floor, a ceiling or a wall faces that are only drawn, lit and compiled (`ChangeAddedFaces`, read with `ILevelAddedFaces`), such as rounded ground or stones. Nothing collides with them.
They belong to the sector (`SectorLooks.AddedFaces`, one `AddedFaceGroup` for each set of an extension on a face) and not to the extension: the editor stores them in the `.prj2`, moves, turns, mirrors, resizes and copies them with the sector, and draws and
builds them without the extension too. `Room.Added` has them as they are drawn now. The types for extensions are experimental (`TESUITE003`), so they can still change with a minor version. Rules that follow from it:

- **Sets.** An extension can have several sets on one face, each with a name (`ChangeAddedFaces.Set`), and a change replaces one of them. The names are compared exactly. When two sets cover the same face, both are drawn, which flickers; a later version can draw only one of them, so an extension covers a face
  once and looks for the sets of others first.
- **Data.** A set can hold up to 64 KB of the extension (`AddedFaces.Data`), so that a command can find its own work again and change it, such as the seed of its stones or the ends of a cable. The editor cannot turn what is in there. `AddedFaces.Turn` says how the sector was mirrored and turned since the set was
  made, and `SetTurn.Apply` turns a direction the same way. A set that is read and written with a change keeps both.
- **Halves.** Only a diagonal step gives a surface two halves with added faces of their own. A floor that is folded is one face for them, and a name of one of its halves means all of it.
- **A corner is a place on the face of the sector and an offset.** So the faces follow when the user moves the corners of the sector. While the sector does not have the face, for example after a diagonal step was removed, the group rests: it is
  stored and not drawn, and comes back with the face.
- **The light and the texture come from the face of the sector** where the extension gives nothing else. A corner at the outer edge without an offset has exactly the light of the edge, so a covered floor shows no edge to the next one. A part of a sector that has a
  texture of its own does not change when the user textures the sector.
- **Clicks, the texture tools, the sector grid, collision, footsteps, pathfinding and the seam check** know only the face of the sector.
- **The tools of extensions and `ILevelView`** find what is drawn. A set that covers a face is the surface there. The other sets, such as plants, are only hit with `ToolTargets.AddedFaces`, so a brush for the ground does not climb onto them. The geometry mode does not draw
  added faces, so none is hit there. At one place an added face is hit before the one of the sector, and of two added ones in one room the one that the view draws later: on one face the set
  that was added later, where a set that is replaced keeps its place (`DrawnFacePicker`). The view can still draw a face with holes, with blending or with an animation over the one that is hit. `AddedRoomFaces.Pick` makes its lookup for the first ray after each build of the room, one for the covering sets and one for the others.
- **Bent quads** are two triangles, cut from the first to the third corner, in the view and in every engine.
- **Limits.** A group has 4096 corners and 4096 faces at most. The files of the classic engines count 65,535 vertices, quads and triangles for a room, and much smaller numbers are already too many for the original games, which the build says. A group that no longer fits, or has a
  corner at a place that the file has no number for, is left out as a whole with a warning, and the faces of the sector that it covers are written instead, so there is no hole. Stay within half a sector around the room: what is farther away can vanish while the
  room is not in view. `AddedFacesCheck` names such sectors in the list of the problems of the level.
- **Animated textures.** The frames play on the parts of a divided face, but they are dear in the classic engines: every different part is an animation of its own. A floor in 256 parts with an animation of 3 frames takes 6 texture pages and 1,536 texture infos in TR4. A texture that
  scrolls or plays a video stands still on a part, because the engines move only a whole picture; `AddedFacesCheck` names these too.
- **Drawn faces.** `ReadDrawnAsync` has the added faces and leaves out those that they cover. `DrawnFace.Added` tells the extension, the set and the place of the face in it, so an extension that exports or measures a room can leave them out.
- **Copies.** Copied sectors and rooms have their added faces, with the data. Sectors that a newer version of the editor copied with something unknown are not pasted, and for such rooms the user is told that something was lost.
- **Export.** Rooms that are exported as a 3D model have the added faces, without the faces that they cover.
- **The user** can take them all away with "Remove added faces" in the Rooms menu, which is there while a selected room has some.
- **Older programs.** Tomb Editor 2.0.2 does not know the faces, so it opens such a level only read-only and without them. A level without added faces is no different from before.
- **Newer programs.** Whatever a later version adds to a set gets a flag of its own in `AddedFaceGroupBytes`, also a value that only leaves its old range. A version that does not know the flag opens the level read-only, and never takes the set for a damaged one, which a save would lose.

**Command palette.** Tomb Editor opens a command palette with Ctrl+Shift+P, from the View menu, or from the search box at the right
end of the menu bar, which shows the current key of the command. The key is the default of the command mode of the shared palette
(`PaletteCommands`), the same as in TombIDE. The palette lists the interactive command table (`CommandHandler.Commands`) with the shortcut
of each command, recently used first, and nothing else of the command host. It follows the rules of the main menu: a command the
menu hides is not listed and one the menu dims is dimmed. It opens with `>` typed, and a text with no prefix lists the commands
too, because Tomb Editor has no files mode; `?` lists the modes. The other palette modes of the workbench (files, symbols, line)
are not offered there. When the key is pressed in a floating dock window, the main window comes forward and the palette opens over it. The
Enter that runs a command ends with the palette: the 3D view, which keeps the Windows focus under it, takes the character message of a key
out of the queue before it hands the key on (`RenderingPanel`), and `EnterOnce` drops the repeats of a held Enter, or either would press the
default button of the dialog that the command opened. The quick pick of TombIDE uses `EnterOnce` too.

## Rendering views

The 3D viewports share a graphics device per WPF dispatcher through the rendering hardware interface (RHI).
The portable graphics assembly provides the RHI and shared rendering code. Each backend owns its bindings and
shaders in a separate assembly. Vulkan is portable. Direct3D 11 and OpenGL use Windows-specific window integration.
The settings list backends whose assemblies and managed bindings are installed. The default order is Vulkan,
OpenGL, then Direct3D 11. The title shows the active device.

The portable rendering tests use Vulkan with `TOMBEDITOR_VK_VALIDATION=1`. On Windows, set
`TOMBEDITOR_RHI` to `DX11` or `OpenGL` and run the following commands to compare level geometry,
WAD previews and viewport text on the selected backend. The tests create the requested device
directly so that an unavailable backend cannot silently fall back to another one.

```powershell
dotnet test Tests/TombEditor.Core.Tests -p:WindowsRendererTests=true --filter TestCategory=LevelRendering
dotnet test Tests/TombLib.Rendering.Graphics.Tests -p:WindowsRendererTests=true --filter TestCategory=PreviewRendering
```

To distribute only Vulkan, publish each application to a fresh directory, for example
`dotnet publish TombEditor/TombEditor.csproj -c Release -p:VulkanOnly=true -o publish/TombEditor`.
The property applies to the WPF applications. The solution also builds the backend projects and graphics tests independently.
`TombLib.WPF.Controls.Rendering.RenderingPanel` is an
`HwndHost` that owns a native child window, manages the rendering surface and forwards input.

- Input is translated to presentation-neutral types (`TombLib.Input`) so that the editor code does not depend on a UI framework; the
  numeric values and aliases of serialized shortcuts are preserved.
- DPI follows the monitor (`RenderingDpi`, per-monitor DPI awareness in the manifests); drawing is requested by a frame clock
  (`DisplayRefresh`) and the camera timers run through `MovementTimer`.
- Drag and drop uses OLE, so a file or an editor object dragged into the view arrives with its identity intact; the drag
  lifecycle (enter, over, leave, drop, rejected payloads, effect masks) is covered by tests.
- A device or swap-chain failure is reported with recovery guidance and logged; the panel releases its native resources
  deterministically when it is disposed.
- `OffscreenItemRenderer` and `PanelItemPreview` render previews of objects for lists and dialogs.

`Tools/DependencyAudit` reads each executable's dependency manifest and follows the managed references of local assemblies.
It rejects Windows Forms and SharpDX, including indirect references from third-party libraries.
Run `dotnet run --project Tools/DependencyAudit -- <paths of the three dlls>` to check a build.

## Empty panels

A panel that has nothing to show until a file is loaded shows the DarkUI `EmptyState`: a centered message in the muted
text color, not a button. The wad trees of WadTool and of the wad preview, the Content Browser, the item and imported
geometry previews (`ResourcePreviewView`) and the texture maps all use it. The panel owns the click: a click anywhere on
the empty panel opens the load dialog, or the replace dialog for a resource that failed to load, and the empty panel
shows the hand cursor. The texts are in the `LoadHint` section of `TombLib.json`, and
`TombLib.WPF.ResourceLoadHint` composes the text of a panel from the kind of resource and the resource that failed:
why it failed, that a click chooses a replacement, and the path. A text that does not fit the panel is trimmed, and the tooltip of the empty panel shows all of it.
`TextureMapBase` draws itself, so it hosts the `EmptyState` as its one visual child, which takes no hits; the click
reaches the map under it.

## Docking

The docked panels use AvalonDock with the `DarkUIDockTheme`, which merges `Styles/AvalonDock/Theme.xaml` into every docking manager
and floating window, so the dock reads the same tokens as every other control. DarkUI.WPF adds the shared dock behavior:

- `DockFlyoutSizing`: a collapsing pane opens its auto-hide flyout at the size it had while docked; a pane with no size opens at the
  default of its side; a stored size that cannot be used is raised to the minimum.
- `DockFloatingWindows`: one place that learns about every floating window of a manager, restored or dragged out, so key routing and
  similar host duties attach once. `FloatingWindowPlacement` and `FloatingWindowRescuer` keep a floating window on a screen that exists.
- `DockMinimumSizes`: the smallest size of the panels. Each view states its own smallest usable size once, as `MinWidth` and `MinHeight` in
  its XAML; `DockMinimumSizes.Attach` holds it for the docked panes (the largest tab of a pane counts), the floating windows and the flyouts,
  also after a layout was loaded or reset. When the sizes do not fit the window, the panes share the space.
- `DockPanelScrollHost`: part of the template of every panel; it scrolls a panel that is smaller than the size its view states, and does
  nothing otherwise. A view needs no scroll viewer of its own for that, and a list or a 3D view in it keeps its own scrolling.
- `DockLayoutHelper`: reading and writing layouts, and the panels that keep their height.

Tomb Editor serializes the layout with `XmlLayoutSerializer` into its configuration and supports named layouts (the Window > Layouts
menu: save as, switch, delete, default). WadTool's Animation Editor is a docked window of its own: its panels (animation list, current animation, blending, skeleton,
transform, root motion, bounding box, timeline) are `LayoutAnchorable`s around the 3D view, the layout is stored with a version
number so that a layout saved for an older arrangement is dropped, and the panels with a fixed set of controls get the height that those need.

To add or change a panel: state the smallest size at which every control is whole and a list shows about four rows, with a few pixels to
spare, since the tests measure texts in another font than Windows. `SmallestSizeTests` of each application lays every panel and every
resizable dialog out at its smallest size and names what is cut off, and scrolls each panel at half of it. A row of buttons that may not
fit wraps (`SpacedWrapPanel`), or is a `ToolBar`, which has an overflow menu.

Behaviors to keep: the flyby timeline is a dockable panel (it was a fixed control in WinForms); the tool palette only
floats over the 3D view (WinForms could also dock it, which nobody used by default); the item properties are a tab next to the textures, as
in WinForms; hiding and showing a panel from the Window menu restores a usable size.

The panel of the level problems is a tab beside the content browser and the palette. "Check level" runs the registered level checks
(`ILevelCheckSource`; those of the program are `ILevelCheck`, those of extensions `LevelCheck`) once, on another thread, while the user goes on. A line under the buttons
says which check runs, how far it is and for how long, with a Stop button. The checks read the open level itself. That does no harm to
the level, but a check that reads while an edit is made can find nonsense or throw. So a change of the level stops the run, and after
each check the list looks on the UI thread whether the level changed before it believes anything (`LevelProblemList`). A run that was
stopped shows nothing of what it found: the old list stays, with a note that says why and that it is older. The list stays until the
next check or another level (`ILevelProblemList`, one per level session); after a change of the level it says that it is older. While
all checks are shown, each lists only its first rows, because the seams can be hundreds.
A problem at several places (`LevelFinding.Places`) is one row that expands to a row for each place; the numbers count the
problems. The panel orders the rows itself, since the grid would tear the places from their problem.
A check that fails is a warning in the list and takes nothing from the others.

A message of the checks can be ignored in the level or in one room, with an optional note that says why (the menu of a row). It is known by
the kind of its text (`LevelFinding.Id`, `FindingFormat.Kind`): the texts for one place and for several, or for another engine, are one kind.
A problem in several rooms (`LevelFinding.OtherRooms`) is ignored by its rooms when all of them ignore it, so it comes back when it reaches another room.
A kind never changes once it is released; `Goldens/FindingIds.txt` holds them all, except `CheckFailed.<check>`, which every check can have, and those of extensions. The level file
keeps the ids and the notes with the settings of the level and with each room (`LevelSettings.IgnoredFindings`, `Room.IgnoredFindings`),
also those that this version does not know. The checks find ignored problems as before; the panel and the status bar leave them out, and
"Show ignored" lists them greyed. Ignoring is an undo step, and it does not make the list older, since no check looks at it.

The rows selected in the object list are the selection of the editor (`ISelectionService.SelectObjects`): several rows are the same group
that Ctrl+click makes in the 3D view, so every command acts on all of them, and a group picked in the 3D view selects its rows. Ghost blocks
cannot be in a group; they are selected beside it (`ISelectionService.Objects`), and the delete takes them while a move or a copy leaves
them. With nothing but ghost blocks selected, the raise and lower keys reshape all of them in one undo step (the selected corner of a ghost
block, else the whole surface), and copy and cut take a single one: several are refused with a message, and nothing is cut. When a delete
leaves one member of the group, that object itself is selected, no group of one. Selecting rows drops what was selected in other rooms, and
a plain click in the 3D view selects the clicked object alone. In WinForms only the delete button of the panel took several rows.

## Checking a window against the WinForms original

The WPF windows replaced WinForms forms and must not differ noticeably from them. The method used to
check it, and to extend it when a window changes:

**Reference.** The WinForms build of the `develop` branch, built from its own worktree into its own output folder. Never edit it; both builds
open copies of the same input file (a level, a wad2, a sound catalog) and share the same configuration baseline.

**Visual pass.** Capture both windows in the same state (default size, enlarged, minimum size when resizable) and compare against the
checklist: window size and startup position, colors, group and separator looks, control order and grouping, tab order, label alignment,
row density, fonts and trimming, list and grid styles, button size and position, special content (viewports, timelines, curves, texture
panels), and DPI at 100 percent and 150 percent. Differences are ranked S1 (noticeable at first glance), S2 (visible on comparison)
and S3 (a pixel or two); S1 and S2 are fixed.

**Fix in this order**, cleanest first: the window's own layout through shared styles and resources; a DarkUI.WPF theme resource; a
DarkUI.WPF primitive, only when the same gap shows in three or more windows (then re-check the most complex windows); never an inline
pixel size, color or hard-coded size just to match WinForms. A WinForms design that was worse stays WPF, and each such case is noted
as an intentional divergence, never a silent drop of a feature.

**Functional pass** (runs after every visual change to a window): list every user-visible action and rule of the form (buttons, menus,
shortcuts, context menus, double-click and drag behavior, validation and limits, enable conditions, default and cancel buttons, tab
order, persisted state, messages), map each to its WPF equivalent, then drive both builds with real input and compare the result. Check
Apply, OK and Cancel semantics, values committed on lost focus or on every key, clamps, commands disabled without a selection, hint texts
that change with state, multi-selection, and what the form wrote to the configuration.

**Behavior test dimensions** for each window or dialog checked, each recorded as pass, fixed, difference or not applicable:

| Dimension | Covers |
| --- | --- |
| D1 Look | layout, labels, texts, sizes, enabled state, tab order, icons, default and minimum size |
| D2 Initial state | values, selection, focus and default button, with empty data and with big data |
| D3 Mouse | click, double click, context menu, drag, drag and drop, wheel, tool tips, click on empty area |
| D4 Keyboard | shortcuts, Tab order, Enter and Esc, arrows, typing in fields |
| D5 Input rules | validation, limits, rounding, invalid text, paste, error messages and their wording |
| D6 Dialog flow | OK, Cancel, close, Esc, Apply, dirty prompts, undo and redo |
| D7 Persistence | window size and position, last values, settings saved, state after reopening |
| D8 Data result | the same edit in both builds saves the same level, wad or catalog data (compare the saved files or their hashes) |
| D9 DPI | sharp text and icons at 100, 125, 150 and 200 percent |

**Test data and harness rules.** Use copies, never the originals; use the same configuration file in both builds; drive windows with real
mouse and keyboard through a guarded harness (the target must be the foreground window; stop if the user is active); capture only the
target window with `PrintWindow`, never the whole screen. Evidence (screenshots, hashes) is kept outside the repository.

**Automated coverage** sits beside the manual passes. View tests load every dialog and control offscreen on an STA thread with the DarkUI
theme (`TombEditor.Tests` `DialogViewTests` and `TombLibWpfViewTests`, `WadTool.Tests`, `SoundTool.Tests`); `Tests/WadTool.Tests/Characterization`
records the data produced by each wad operation as text goldens and checks save and reload; `TombEditor.Tests` cover input and
configuration compatibility, undo, lighting, docking, key bindings and old layout files; `Tools/ViewRender` renders views to PNG and
compares two renders pixel by pixel. A GPU-free path is required for everything CI runs.

## Intentional divergences

- The dockable flyby timeline, the extra Rooms panel and the 2D/3D tabs, pin and drop-down buttons in dock headers, and extra status bar
  fields in Tomb Editor.
- A dark custom title bar (DarkUI window style) instead of the system caption, with caption buttons that carry accessible names.
- SoundTool: the details pane is always visible and disabled without a selection; a Stop preview button; the copy and paste commands act
  on the selected sound, and text boxes keep normal clipboard behavior.
- Dialogs size to their content where the WinForms form had a fixed size (for example the sink and camera object dialogs).
- Anything where docking, resizing, DPI scaling or localization behave better in WPF stays WPF.
