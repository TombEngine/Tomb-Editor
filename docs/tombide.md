# TombIDE

TombIDE is the project hub of the suite. It creates, imports and opens Tomb Raider level projects for several engines, manages their
levels and plugins, builds levels through Tomb Editor, updates and publishes the engine files, edits the game's launcher and images,
and hosts the Scripting Studio (`docs/scripting-studio.md`) for the project's scripts. Several projects can be open at once. This file
describes the layers, the rules that keep them apart, and the main parts. The theme and the WPF hosting are in `docs/darkui-wpf.md` and
`docs/wpf-apps.md`.

## Layers

| Project | Role | May reference |
| --- | --- | --- |
| `TombIDE.Core` | the domain: engine catalog, project model and persistence, packages, sessions and every service; no UI types | `TombLib`, `LuaApiBuilder`, `TombLib.Scripting` (for the `.tide` state folder rule) |
| `TombIDE.Presentation` | view models for every slice on CommunityToolkit.Mvvm; no WPF types, so a second UI could reuse them | `TombIDE.Core` only |
| `TombIDE` | the application: `Program`, the DI composition, the views, the studio adapter | both layers below, the shared WPF libraries (DarkUI.WPF, TombLib.WPF, TombLib.Theming.Wpf, TombLib.Icons, TombLib.Updates), the workbench libraries, the studio and its hosting contract |
| `TombIDE.ScriptingStudio`, `.Hosting` | the script editor and its hosting contract | see `docs/scripting-studio.md` |
| `TombIDE.Extensions` | what an extension can use in TombIDE alone; no UI and nothing of the program | `TombLib.Extensions` |
| `TombIDE.REGSVR` | a small COM registration helper | |

"UI-free" is a property of the sources and references, not of the target framework: Core and Presentation target the same Windows
framework as `TombLib`, whose types come with it. `Tests/TombIDE.Core.Tests/Architecture` enforces the rules by reading the project
files, the sources as syntax and the compiled assemblies:

- Core and Presentation use no WPF, WinForms or System.Drawing namespace, enable no UI framework in their project file, and reference no
  UI project or package (`DarkUI*`, `TombLib.WPF`, `*.Wpf`). A compiled UI-free assembly references no UI assembly.
- The layers reference each other in one direction: Core references only the projects above; Presentation references Core only; the
  application references the layers below it and the allowed shared libraries only.
- Nothing outside `TombIDE.Core/Engines` branches on an engine or names an engine id. Everything else asks the engine definition what it
  supports. The studio may branch on an engine only where it already did, in a fixed list of places.
- Core and Presentation hold no static project or session state and no global "current project" accessor. Services take the session or the
  project as input; only the shell holds the pointer to the project in front.

Everything is in vertical slices that appear as matching folders in Core and Presentation (and the views in the application): `StartPage`,
`ProjectSetup`, `LevelManager`, `PluginManager`, `Publish`, `EngineUpdate`, `Shell` and `Game`. A slice adds its registrations to
`AddTombIdeCore`, `AddTombIdeStudio` or `AddTombIdeShell` (`TombIdeServiceCollectionExtensions`; the extensions have `AddTombIdeExtensions`), which build on the services that `WPFInitializer` registers
(dialogs, message box, localization, theme). The container is built with `ValidateOnBuild`, with no generic host.

## Engines and packages

An engine is a plain-data `EngineDefinition` in `EngineCatalog` (ids `ten`, `trle`, `trng`, `trngce`, `tr1x`, `tr2x`, `tr3x`, `tr2main`, `tomb3`):
names, folders, executables, script layout, plugin layout, release layout, install layout, update rules, image slots, level defaults,
feature flags. `tr2main` and `tomb3` are not offered for new projects, because TR2X and TR3X replace them; existing projects stay supported. There is no converter to TRX on purpose: very few projects would use it, once each, and it would have to follow every change of TRX. The few true quirks (Tomb Engine fixups and API stubs, TRX identification and version mapping) are small services keyed by
engine in the `Engines` folder (`IEngineQuirks`). There are no community engine files.

Engine files come from packages (`EnginePackages`): a zip with an engine id, a version, an optional SHA-256 and an "About this engine" text.
Sources are the packages bundled with the IDE, an "Install from file" source (a zip with an `engine.json` manifest at its root) and the installed
copy of a project; the verifier checks hashes. Extraction always stays inside its target folder (`ConfinedPathResolver`). An engine whose
`InstallLayout` is `DownloadedSeparately` (TRNG Community Edition) has no bundled package: New Project shows it as "Download separately" and says that
its package comes from its makers and is added with Install from File.

Two engines can share an executable: `tomb4.exe` is TRLE, TRNG or TRNG Community Edition. The companion file next to it decides (`Tomb_NextGeneration.dll`,
`TRNGCE.dll`), and an engine that `Extends` another wins when the companion files of both are there.

TR1 and TR1X are one engine: `tr1x`. A project whose layout has no `Engine` folder and no `PLAY.exe` or `launch.exe` launcher has a legacy
project structure, which is a layout notice and has nothing to do with an old engine version.

## Projects

A project is a folder with a `.trproj` file, a levels folder and a script folder, and an optional `Engine` folder. The file is JSON with a
`formatVersion`, a JSON schema (`trproj.schema.json`) and a source-generated serializer, written atomically. It is named after the project
(sanitized), is renamed with it, and stores the engine id. A file whose first character is `<` is the XML format of older releases: `ProjectMigrator`
converts it one way, keeps the original as `<file>.v1.bak`, writes the JSON beside it and tells the user inline in the session. Reading never writes
into level folders.

`ProjectDocument` is the stored document; `Project` is the model every service takes as input. A change goes through one writer per session
(`IProjectDocumentWriter`): a service hands over a change function, the writer takes the turn for the file, reads it as it is, applies the change
and writes atomically, then updates the session's project. Two creations or imports of levels take turns, and a failed one cannot remove the folder of
the one that won.

`ProjectSessionManager` opens a project (the lock first, so a second process is refused before anything is migrated), finds an open session by file or
folder (a project is never opened twice), relocates a moved project, and closes. `ProjectLockService` holds `.tide/project.lock` open without sharing for
the life of the session, so a killed process leaves no lock; the second opener learns who holds the project. A folder that cannot hold the lock opens
unlocked. When the window comes to the front, `ExternalChangeReview` compares each open project file with the session's project and asks once to
reload or keep the open project; a deleted file is a status message. A rename lets go of the lock and takes it again in the new folder.

## The shell

`ShellViewModel` holds the sessions and the project in front; `ProjectSessionViewModel` is one open project (its studio, navigation history and
pages). The window is a title bar, a sidebar, a main content area and a status bar:

- **Title bar.** The logo button opens the project switcher (start page, open projects with their state, recent projects, create, open, import,
  close project, exit). It carries the Launch Game button, the project folder button, the Command Center box and Back and Forward over the session's
  navigation history (50 entries; nearby places in one document merge; going somewhere new drops Forward; an entry that cannot be shown is skipped),
  and a Help menu (updates, About, keyboard shortcuts, extensions). The menu Extensions before it is there while an extension has a command.
- **Command Center.** A quick pick of the Toolkit shown over the box: no prefix goes to a page or file, `>` runs commands, `project ` searches the open and
  recent projects, `?` lists the modes. The studio adds its own modes while a studio is mounted. Commands come from one catalog (`ShellCommandCatalog`) that
  also feeds the key bindings.
- **Sidebar.** One tile for each mode of the project in front: Levels, Script, VS Code (only for an engine whose scripts open in a code editor, from
  engine data), Plugins (only for an engine with plugins) and Game; then user shortcuts to the suite's programs (Tomb Editor, WadTool, SoundTool and others,
  reorderable, kept in `IdeSettings.json`), and FLEP for an engine that has it.
- **Status bar.** The message, the agents that are connected, the items of the extensions, the number of open projects, and the engine and its installed version, which opens the engine
  update page. The bridge of the shell and the bridge of every running studio add their status to one list (`AgentStatusList`), which the bar shows with the
  indicator that every tool uses; a studio takes its status out when its project closes. The status bar of the studio does not show agents.
- **Pages.** A mode page or sub-page is a `ShellPageViewModel` with an `ISessionPageFactory`; sub-pages have the heading with Back and a breadcrumb.
  Dialogs are Toolkit dialog view models registered in `ShellDialogs`; texts come from `Localizer` keys under `TombIDE.*` in `TombIDE.json`
  (`LocalizationKeyTests` check every key of the code and the views).
- **Keys.** The default shell keys are one table (`ShellShortcuts`); the user's changes are kept in `ShellKeyBindings.json` in the configuration folder
  and edited in a shortcuts dialog that refuses a key another command has. A command that cannot run lets its key fall through to the focused control.
  Studio keys are kept separately in `ScriptingStudioKeyBindings.json`.
- **Extensions.** They add commands to TombIDE itself, as in the other programs (`docs/wpf-apps.md`), and are no plugins of a project. Help > Extensions turns them on (`ExtensionsDialogViewModel`);
  the choice is in `IdeSettings.json`. Their keys are with those of the shell, and in the Scripting Studio they get only what the studio lets through (`StudioKeyGate`). Of the commands of the host
  they see the ones of `ShellCommandCatalog`. `IOpenProjects` gives them the open projects with their levels, tells what changes, and opens and closes projects as the user does (`ProjectOpening`): the user is
  asked about unsaved work and can keep the project open, and what cannot be done is a reason for the extension and never a box. `IProjectGame` starts the game of a project, stops one that TombIDE started (`GameRuns` knows them) and names the programs that ended, and
  finds its logs. `IOpenProjects` also renames a project with the checks of the Rename Project dialog (`ProjectRenaming`), and reads the state of its engine with what an update would replace, its languages, the program that starts
  the game, its main script, and the list of the start page; an extension updates no engine. `ProjectDetails` also has what the project lacks (`Project.FindProblem`), what keeps it from being changed, and whether the lock file holds it for
  this TombIDE. `ProjectEngineStatus` has the texts of the Update Engine page: why the version cannot be installed and what is in the way of it now. The state of the engine is some seconds old at most times (`SessionEngineStatus`);
  `readsAgain` reads it after the call, and then a failure is told and not covered by the older state.
  The next points are about the levels, the archive, the plugins, the scripts, the builds and the project file. `--no-extensions` starts without them, and `--extension <folder>` starts one from that folder for this run; a relaunch does not hand the switches on.
- **Levels for extensions.** `IProjectLevels` creates, imports, renames, moves and deletes levels, chooses their startup file, and reads, adds and removes their entries in the scripts. It takes the steps of the Level Manager
  (`LevelSteps`, `LevelScriptSteps`), which the page has too. What cannot be done is refused before anything is written: a name that is taken, a project file that is read-only, a build or another change that runs, or a level that
  Tomb Editor has open when its folder would be renamed or deleted (`OpenLevelFiles`). The folder that moves is searched with everything below it, and one that cannot be read is a reason to refuse. The user is asked before each
  delete, and the folder goes to the recycle bin when the question said so (`LevelOutcome.IsRecycled` tells whether it did). A level whose folder stays in the levels folder comes back with the next scan, which the question and the outcome say. A failure half way says what is left. An import leaves the files of a level that stays in its place as they are, unless the extension asks for the change
  of their game settings. `ReadScriptEntryAsync` also tells which kind of script has the entries, and why TombIDE could not rename or remove the entry: the studio works the edits out and drops them (`CheckLevelChangesAsync`).
  `LevelOutcome.Scripts` tells whether the scripts followed a change, and why not. After an entry was added it is read again, and a part that is missing is told, as in the Level Manager. TombIDE only writes the values of an entry and does not read them, so the sound and the horizon of a level are not told.
- **Archive for extensions.** `IProjectPublishing` reads what the release archive would have in it, and makes it with the steps of the Publish page (`PublishSteps`). TombIDE asks before a file is replaced, and a file that is there
  stays as it was when the work fails or is canceled. A file that comes while the archive is written stays too, and the work fails.
- **Plugins for extensions.** `IProjectPlugins` lists the TRNG plugins of a project as the Plugin Manager does and tells when they may be different (`PluginsChangedMessage`, which `PluginSteps` sends).
  It also tells whether a zip file or a folder has a plugin that a project can take (`IPluginService.FindLibraryAsync`), installs it, and removes a plugin, with the service of the Plugin Manager. Each extension has a
  `ProjectPluginChanges` of its own, because the user is asked before each change and the question names the extension. The question comes last: a source without a plugin, an engine without plugins, a project that is
  busy and a game that runs are refused before it. The project and the game are looked at again after it, and the service refuses a source that has another library by then (`PluginSource.ExpectedLibrary`). A plugin that cannot be removed gets its library in the engine folder back. TombIDE knows no list of plugins that could be installed.
- **Scripts for extensions.** An extension works with the script files through the studio of the project (`IStudioAccess`, `OpenStudios`), which starts when it has to, so it sees what the user sees: `IProjectScripts` lists the
  files of the classic scripts, of Lua and of the game flow of TRX, reads their texts with what is not saved yet, tells which file is in front with its selection, its caret and the lines on the screen, hears of changes and shows a place. A name outside of the script
  folder finds nothing. `IScriptEdits` changes several files at once (`ScriptEditing` in the studio): the whole edit is one undo step; a text that had no unsaved changes is saved with it and one that had some keeps them unsaved;
  an edit with `LeavesUnsaved` saves no text and opens a tab, behind the one in front, for each file that has none;
  and an edit is refused whole, with the number of the change, when a text is not the one that was read (`ExpectedRevision`), a file is read-only, or a place is not there. When a file cannot be written, what was changed
  before it is taken back. `CheckAsync` answers as the edit would and changes nothing; it does not find what the disk says only when a file is written, and the texts can change after it. `ReviewAsync` shows an edit of texts in the window for proposed changes
  first and makes the places that the user chooses, unsaved unless the user agrees to save them. `ScriptReview.Description` is a longer text for the window, so that the title can be a short name for the undo step, and a review that is rejected as a whole names its files too. `DeleteAsync` asks the question of the File
  Explorer and sends a file to the recycle bin (`ScriptEditOutcome.IsRecycled`), which is no undo step. Nothing is deleted for good: a file on a drive without a recycle bin is refused before the question, as in the File Explorer. `IProjectScripts.ShowLineAsync` scrolls to a line and leaves the caret where it is.
- **Problems list.** `IScriptProblems` reads the Problems list of the studio and gives it lines of the extension, which have its name as their source and stay until the extension sets others or the project closes. A line keeps its
  place when the text changes, so the extension sets its lines again after `IProjectScripts.Changed`. A read waits until the languages have checked the open files, for a few seconds or as long as the extension says, and names the files that were not
  checked in time. The classic scripts do not say which text they have checked, so there the list has to stay the same for a moment, and a shorter wait is never taken as complete.
  `CheckAsync` checks files that the extension names, open or not (`ScriptFileCheck` in the studio). The classic scripts are compiled as a whole with the unsaved texts (`IProjectCheck`), the game flows of TRX and of TR2 and TR3 are checked file
  by file, and of Lua the open files are waited for. A closed Lua file is not checked: the language server does not tell when it is done with a file, and opening it there without a tab would take its lines out of the Problems list. Each file that was not checked is named with the reason, such as an error at which the compiler stopped.
- **Builds.** `IProjectBuilds` builds all levels or some, in the build output of the Level Manager as "Rebuild" does (a build that runs is waited for), and the script as the Build command does. Every build that ran is told with
  its end, also those of the user. The ends are those of all programs (`BuildEnd`): one that was cancelled by its token ends as `Cancelled` and does not throw. A build of levels that failed says
  whether a level, the start of Tomb Editor or a crash was the reason (`LevelBuildFailure`), and which levels it did not come to. A build that the end of the IDE cancels is told before the IDE
  ends (`ShellViewModel.AddEndingWork`). The IDE waits only when an extension asked for the build or listens to `LevelBuildEnded`, and opens no project meanwhile.
- **Menu of the script editor.** A command with `ScriptMenus.Editor` stands in the menu of a right click in every text editor of the studio.
- **Data in the project file.** `IOwnProjectData` keeps an `ExtensionData` of the extension in `extensionData` of the `.trproj`: the id, the name, the version and the bytes as Base64. Each extension reaches only its own, and what
  belongs to an extension that does not run stays as it is; the status bar names such extensions when the project opens (`MissingExtensionNotice`). A project without such data has no `extensionData`. A rename of the project
  takes it along.
- **Closing.** The first close is canceled; the shell asks (a Close Projects review, then the studio of each project) and closes again once everyone agrees.

**Start.** `Program` first checks for the agent relay switch (`--mcp-relay`, followed by `projects` for the bridge of the shell; it creates no window and loads no UI type), then resolves the
configuration folder, takes the single-instance lock (a later start hands its command line over and exits), builds the services and shows the window.
The command line takes a project file to open, `--config-dir` and `--wait-for-exit` (a relaunch waits for the old process). The configuration folder is,
in order, `--config-dir`, the `TOMBIDE_CONFIG_DIR` environment variable (its earlier name `TOMBIDE_WPF_CONFIG_DIR` is still read), and the TombIDE folder in the
user data of the suite (`%AppData%\TombEditor\TombIDE`). The `Configs` folder of the program belongs to the old IDE and is refused whatever way it is named,
so this IDE never reads or writes its `TombIDEProjects.xml`. The first start in the default folder copies the settings of the preview
(`SuiteDataMigration`). Recent projects keep the old list format (`TombIDEProjects.xml`, a list of project paths) with the time of the last opening in a
file beside it; an entry whose file is gone stays listed as missing. The jump list shows the recent projects by name.

**Opening a project** runs `SessionStartup` behind a loading view with a progress bar and Cancel: read the project file, convert it if needed, check the
launcher (`LauncherUpdater` replaces an older bundled `PLAY.exe` and keeps its icons), complete the project files through the engine quirk (the Tomb Engine
API stubs), and prepare the studio. The studio's files are made off the UI thread and the studio mounts when the view has offered its container, whichever of
the two comes last (`DeferredStudioMount`).

## Slices

- **Start page and project setup.** Recent projects grouped by last opening, with a filter; New Project, Import Project and Open Project pages. Project
  creation (`ProjectCreator`) validates first, installs the layers of the engine's `InstallLayout` as one confined extraction with progress and cancellation,
  relocates a custom script or plugins folder, adds the music pack and original audio where the engine has them, applies the quirks, writes the launcher with
  its icon, and writes the `.trproj`. Import (`ProjectImporter`) detects the engine and suggests a levels folder, backs the `.prj2` files up and sets their game
  settings from the engine's level defaults. Opening a project with a missing folder offers browsing and the nearest existing folder.
- **Level Manager.** The list of levels (reorder, remove to the recycle bin only inside the levels folder and never a link, a folder behind one or a folder that another level is in too (`LevelRemovalPlan`; the scan of the levels folder lists such a level again, which the question says; it sets the game settings of a new level, and tells which files could not be set, and which levels behind a link have other settings than those of the project), choose the main `.prj2`), the details of a
  level (files, latest file, health, resources of the main `.prj2`), New Level (folder, `.prj2` from a template, project entry; a failed or
  canceled creation is undone), Import Level (copy with progress, or keep in place), Rename Level (the folder, the file and the entry, with the script
  rename for the studio), the build output and log cleaning.
- **Builds.** `BuildService` runs Tomb Editor in batch mode through a process runner and parses its standard output. Batch mode shows no window; it writes a tab-separated report
  (start, level, progress, info, warning, result, error, end) and exits with 0 success, 1 unexpected error, 2 invalid arguments, 3 at least one level not built, 4 canceled,
  5 startup failed (`BatchExitCodes`, compared with the editor's list by a test). The parser never throws on an unknown line. Cancel kills the process tree.
- **Plugin Manager** (engines with plugins, such as TRNG). `PluginService` installs from a zip or folder (staged in a temp folder first, so an unsafe entry or a cancel
  changes nothing), deploys libraries into the engine folder and script files into the plugin mnemonics folder, removes to the recycle bin, and migrates the old
  `plugins.parc`. A script request tells the studio to add the plugin entry and string. Everything that differs by engine is a file pattern in `PluginLayout`.
- **Engine update.** `EngineUpdateService` reports a status (not supported, package unavailable, blocked by the version, available, up to date, newer than the
  package), checks every blocker in one list (no `Engine` folder, a program of the project running, locked or read-only files), backs up each file it replaces
  or deletes under `_UPDATE_BACKUP`, replaces, and on failure restores every file or says that it could not and keeps the backup. The rules are data in `UpdateRules`;
  the step after the files is the engine quirk (Tomb Engine regenerates its API stubs).
- **Publish.** `PublishService` writes a release archive of the files the engine's `ReleaseLayout` names, with the launcher and README at its root; the `.tide`
  folder never ships and nothing outside `Engine` is reached. The zip is written beside its final place and moved when complete.
- **Game page.** One scrolling page with five sections (Project, Launcher icon, Splash screen, In-game images, Notes for agents) and a jump bar that counts the problems of each.
  The notes are the file `AGENTS.md` beside the project file, saved a moment after a change (`AgentNotesSectionViewModel`). Before the page is left and before the project
  closes the page settles what is in no file yet (`ShellPageViewModel.RequestLeaveAsync`), always before the studio asks about its documents; the launch of the game and a
  release write what they can (`RegisterPendingWork`) and ask nothing. The box has the font of the script editors, which the studio hands on (`ISessionStudio.EditorFont`). The image slots come from engine data. The page cannot be left while it writes
  something, reads project files again when shown, and steps through problems with F8.
- **Agent bridge of the shell.** A second agent bridge (`tombide-projects`, relayed by `TombIDE.exe --mcp-relay projects`) serves the commands of the
  projects, levels, plugins, builds and game (`TombIDE/Agent`) over the command host of the shell, with or without an open project. It is a tool of its own in
  the agent settings of the suite (`AgentTools.TombIdeProjects`, read through the store that `StudioContainers.AgentSettings` shares), with its own switch,
  mode and command list (`ProjectAgentDefinition`), which the Agents page of every studio shows beside the studio's (`HostAgentTools`), and is off until the
  user turns it on.
  A command names a project by its `.trproj` path or open name (the project in front by default). A command that acts on an open project does not bring it to the
  front; `projects.open` and `projects.create` bring the project they open to the front, as opening one in the UI does. A command refuses while the project has
  unsaved work or a page is busy instead of asking. Levels are built through the Output pane of the Level Manager, queued with the user's builds; the script
  is built by the project's own studio (`project.buildScript`), so a named project can be built whichever studio serves the scripts bridge.
  A command and the page of the same operation share one implementation: the archive path and the content of a release (`PublishArchivePath`, `PublishPlan`),
  the engine state and update (`SessionEngineStatus`), the change of a folder (`ProjectFolderService.Plan`, `ProjectSessionViewModel.ChangeFolderAsync`) and the
  start of Tomb Editor for a level (`LevelEditorLauncher`). An operation that runs without a page holds the project with `ProjectSessionViewModel.BeginOperation`:
  the project cannot be closed or renamed under it, and an action of a page that writes into the project asks `RefuseWhileBusy` first (again after a dialog),
  so that no level build, plugin, level, launcher or picture changes until it ends. The studio asks through its shell link before it builds the script
  (`IScriptingStudioShellLink.RefuseBuild`, answered by the session through `SessionBusyRequest`), also while a page runs an operation. Not covered: a script
  build that runs already when an operation starts, and a game that the user starts by hand meanwhile.

## The studio in TombIDE

`ISessionStudioFactory` (the real one is `SessionStudioFactory`) makes one `ISessionStudio` per session from `IScriptingStudioHostFactory`; the Script mode's view
attaches and detaches its container each time it loads and unloads. `ProjectSessionScriptingSource` is the adapter that reads the project model for the studio,
and `StudioRequestMapper` turns shell requests (register a level, rename, add a plugin entry) into `IScriptingStudioRequests`. The shell gives the studio its quick
pick and navigation history, forwards "window activated" so the studio can check changed files, and asks every studio before closing. Two studios run in one process.

## Tests

- `Tests/TombIDE.Core.Tests`: the architecture rules, every service on generated fixtures (installs of every offered engine from fixture packages and from the packages
  that ship, updates with failure injection, publishing, project migration, locking with a killed process, level and plugin operations), and the shell view models.
- `Tests/TombIDE.Fixtures`: generated project fixtures for every engine and the expected results of detection, level setup and level rename, shared by the test projects.
- `Tests/TombIDE.Tests`: the views, loaded offscreen on an STA thread, and the composition.
- `Tests/TombIDE.ScriptingStudio.Tests`: the studio, including two studios in one process.
- Tests stay GPU-free; they use temp folders and never touch real projects or the user's configuration.
