# TombIDE (Core, Presentation, program), commit 393577b4e

## Verdict

It can ship. I found no blocker and nothing that loses files of the user. The debt is light.
Migration, engine update, publish, plugin install, the locks and the settings stores work on a copy or a backup and put things back when a step fails.
The division into Core, Presentation and the program is right and not too fine: each has one job, the folders match, and tests guard the directions.
One small error is worth a fix before testers get it: a level that stays on "Building" (1).
The debt is mostly parts that were made for later and never came: a second form of every operation (3), a download source (4), a restart (5), page placeholders (6).
The other weak point is that these view models are written by hand while the rest of the suite uses the source generators (7), and that the two shell view models are very large (8).

Paths are below `TombIDE/`. "P/" is `TombIDE.Presentation/`, "C/" is `TombIDE.Core/`, "T/" is `TombIDE/` (the program). Everything was found by reading; nothing was built or run. "Proven" means that I followed the whole path in the code.

## Findings

**1. A level row stays on "Building" when the list is read again during its build**
Kind: error. Severity: minor (Re-build, Rename and Delete stay off for that level until Re-build All Levels or until the project is opened again).
Where: P/LevelManager/LevelListViewModel.cs:518-543 (534), P/LevelManager/BuildOutputViewModel.cs:307 and 341 (the job keeps the row objects), 674-810 (writes to them), P/LevelManager/LevelDetailsViewModel.cs:290-309, P/Shell SessionBusyNotice.RefuseWhileBusy.
What: `Reconcile` replaces a row by a new object when its level, file text or health changed, and copies the build state once. The running build goes on writing to the old object, so the new row never leaves "Running".
Failing input: start Re-build Level, then choose another .prj2 in the Details pane before it ends. `RefuseWhileBusy` looks only at `HasOperation`, which a build does not set. Refresh after Tomb Editor saved a newer .prj2 does the same. The agent command for the same choice does refuse during a build (T/Agent/LevelCommands.cs:408).
Suggestion: keep the row and give it the new level (`row.Update(...)`, as `PluginRowViewModel` does). Add a test that reloads the list during a build.
Risk: low. Effort: S. Proven. When: before the merge.

**2. New Project copies a folder into itself when the script folder is inside the default one**
Kind: error. Severity: minor (rare input).
Where: C/ProjectSetup/ProjectCreator.cs:185-205 (check), 258-263 (`Relocate`), C/FolderOperations.cs:25-35 (`MoveContents`), P/ProjectSetup/NewProjectOptionsViewModel.cs:302-318.
Failing input: a TRNG project with the script folder `<project>\Script\English` (or the plugins folder inside `<project>\Plugins`). The folder exists before the move, so `MoveContents(Script, Script\English)` finds `English` in the source and goes one level deeper each time, until the path is too long. The creation fails with an unclear message after thousands of nested folders.
Same place: script = `<project>\Plugins` with plugins = `<project>\Script` puts both contents into one folder.
Suggestion: refuse a chosen folder inside a default folder that is moved (`FolderPaths.IsSameOrInside`), and refuse one kind's default folder for the other kind; both in `CheckFolders` and on the page.
Risk: low. Effort: S. Proven up to the endless descent; how it ends (path error or stack) is not. When: after.

**3. Every operation of Core exists twice: with a `Project` and with a `Func<Project>`**
Kind: over-engineered. Severity: none.
Where: C/LevelManager/ILevelList.cs (4 pairs), ILevelCreator.cs, ILevelImporter.cs, ILevelRenamer.cs, ILevelFolderScanner.cs, C/PluginManager/IPluginService.cs (5 pairs), C/Publish/IPublishService.cs (2 pairs), and their classes.
What: every caller in the view models and the agent commands passes the function (the project can be renamed while the operation waits). The `Project` form has only test callers, about 80 of them. It is also the wrong one to pick: it can write to the old place.
Also: the constructors that make their own `new ProjectDocumentWriter(EngineCatalog.BuiltIn)` (LevelCreator:28, LevelImporter:31, LevelRenamer:24, LevelFolderScanner:29, LevelListService:26, C/Projects/ProjectFolderService.cs:24). The program uses only the last one, for the agent reference. A second writer does not share the turn with the first.
Suggestion: delete the `Project` forms and these constructors; the tests pass `() => project`.
Risk: low, the compiler finds all. Effort: M. Proven by search. When: after.

**4. A download source for engines that never exists**
Kind: over-engineered. Severity: none (an agent reads a value that means nothing).
Where: C/EnginePackages/DeferredRemotePackageSource.cs (registered at T/Hosting/TombIdeServiceCollectionExtensions.cs:136), EnginePackageCatalog.cs:50-60, EngineOffer.cs (`Download`, `UnavailableOffline`, `DownloadSize`, `IsRemoteReachable`), PackageException.cs (`SourceUnavailable`), P/ProjectSetup/NewProjectViewModel.cs:63, 150, 323, 340-341, 489-528, T/Agent/ProjectCommands.cs:188, ProjectCommandModels.cs:114-118. Also EnginePackageIndex.cs and PackageVerifier: the repository has no `packages.json` and nothing makes one.
Suggestion: remove the remote source with its states and texts, and keep "download separately" (TRNG Community Edition needs it). Decide about `packages.json` with the installer: ship it, or remove the index and the verifier.
Risk: low. `isRemoteReachable` leaves an agent answer, so its reference changes. Effort: M. Proven; that no release step adds `packages.json` is suspected (I searched this repository only). When: after.

**5. The restart of the application is never used**
Kind: remains. Severity: none.
Where: P/Shell/ShellViewModel.cs:547-556 (`RestartAsync`, called by tests only), IApplicationHost.RequestRelaunch, T/Hosting/WpfApplicationHost.cs:30-46, T/Program.cs:62-100 and every `out ProcessStartInfo? relaunch`, C/Hosting/ApplicationRelaunch.cs, `--wait-for-exit` in CommandLineOptions.cs:34, docs/tombide.md:102.
Suggestion: delete all of it. Program.cs gets clearly shorter. `ConfigDirectorySwitch` stays; the jump list uses it.
Risk: low. Effort: S. Proven by search. When: after.

**6. Placeholders from the time when pages had no content yet**
Kind: over-engineered. Severity: none.
Where: P/Shell/Pages/ModePageFactories.cs (a base class with one subclass), P/Shell/Studio/DeferredStudioMount.cs (one call, always `isPending: true`, StudioMount.cs:76, with tests of its own), `NoSessionStudioFactory` (P/Shell/Studio/ISessionStudio.cs:146, registered at T/Hosting/TombIdeServiceCollectionExtensions.cs:216 and never chosen, because the real factory is registered first), EmptySessionPageFactory/ViewModel/View with their template (tests only).
Suggestion: let `ScriptPageFactory` implement the interface itself; put the three lines of the mount into `StudioMount`; delete the empty studio factory; move the empty page to the tests. Keep `ModePageViewModel`: the Script page shows it when the studio could not be made.
Risk: low. Effort: S. Proven. When: after.

**7. The view models are written by hand; the rest of the suite uses the generators**
Kind: inconsistent. Severity: none.
Where: all of P/: 0 `[ObservableProperty]`, 0 `[RelayCommand]`, 134 `SetProperty(ref ...)`, 154 `new RelayCommand`/`AsyncRelayCommand`. Compare Tomb Editor (345 and 192), Wad Tool (156 and 179), the Scripting Studio (66 and 49).
Also: command properties are typed `ICommand` in some classes and `IRelayCommand` in others, which forces casts: ShellViewModel 246/862, UpdateEnginePageViewModel 490, 526, 590, 591, PublishPageViewModel 428-429, BuildOutputViewModel 594-596, StatusBarViewModel 189, 332, LauncherIconSectionViewModel 579.
Suggestion: the way to keep is the generators. Change a class when it is touched; start with the ones that only hold state. First give every command the `IRelayCommand` type, which removes the casts.
Risk: low to medium (order of notifications). Effort: L for all, S for the types. Proven. When: after.

**8. ShellViewModel and ProjectSessionViewModel do too much**
Kind: structure. Severity: none.
Where: P/Shell/ShellViewModel.cs (883 lines: opening, closing, the switcher order, renaming, notices, activation), P/Shell/ProjectSessionViewModel.cs (932 lines: pages, navigation, studio, operations, pending work, stop).
Also: the parts are made first and get the shell later through `Attach(this)` (title bar, sidebar, status bar, start page, switcher, Command Center), and `DialogOwner` and `RenameProjectRequest` are set after creation (ShellViewModel 573-574).
Suggestion: take opening and closing out of the shell, and the page cache out of the session. Leave the rest: it is long but reads well.
Risk: medium. Effort: L. Proven. When: after.

**9. A canceled import does not say what it already changed**
Kind: error. Severity: minor.
Where: C/ProjectSetup/ProjectImporter.cs:95-112, P/ProjectSetup/ImportProjectViewModel.cs:578-588.
What: Import Project first makes the backup, then changes the .prj2 files one by one, then writes the project file. A cancel or a failure in the middle leaves the changed files and the backup folder. The page says only "Importing {0} was canceled." Importing again works, and the backup is complete.
Suggestion: carry the backup folder and the count in the exception and name them in the message. The files need no rollback.
Risk: low. Effort: S. Proven. When: after.

**10. "Open this, and tell the user when it fails" is written about twenty times**
Kind: structure. Severity: none (a few places only log, so the user sees nothing).
Where: `catch (ProcessStartException ...)` in P/: StartPageViewModel:526, GameLogViewModel:95, SplashSectionViewModel:269, ProjectSectionViewModel:172, SessionEngineStatus:323, UpdateEnginePageViewModel:546, 577, PublishPageViewModel:386, TitleBarViewModel:322, ProjectActions:63, 105, CodeEditorWorkflow:177, SidebarViewModel:318, LevelListViewModel:663, 687, LevelDetailsViewModel:408, 422, ScriptSectionViewModel:174, PluginManagerPageViewModel:158, PluginListViewModel:774. `SessionStartup.cs:63` (Show Backup) has no catch at all.
Suggestion: one helper that starts, logs and shows the error (`TryOpenFolderAsync`, `TryOpenAddressAsync`).
Risk: low. Effort: S. Proven. When: after.

**11. The Levels list and the Plugins list have the same reload algorithm twice**
Kind: structure. Severity: none.
Where: P/LevelManager/LevelListViewModel.cs:331-366, 518-568; P/PluginManager/PluginListViewModel.cs:254-270, 339-462 (turns, versions, keeping rows, moving them into the new order); `WithShortcut` too (585 and 224).
Suggestion: one small class for "bring this collection to that order and keep the rows". It would also hold the fix of 1.
Risk: medium (selection and focus). Effort: M. Proven. When: after, with 1.

**12. The agent commands repeat one block for every change**
Kind: structure. Severity: none.
Where: T/Agent/LevelCommands.cs:190-201, 236-247, 321-332, 383-394, 427-438, 463-474 (six times the same two catches) and five times "is the Level Manager page there, then reload it" (261, 340, 396, 443, 478); BrandingCommands.cs (4), PluginCommands.cs (2), ProjectSetupCommands.cs (2).
Suggestion: `RunChangeAsync("The level was not created", () => ...)` and `ReloadLevelsAsync(session, project, folder)`.
Risk: low. Effort: S. Proven. When: after.

**13. ImageSlotViewModel has near copies of its own flows**
Kind: structure. Severity: none.
Where: P/Game/ImageSlotViewModel.cs (990 lines): `ChooseFileAsync` 270 and `ChooseVersionFileAsync` 307, `ChangeAsync` 763 and `AddVersionAsync` 781; P/Game/LauncherIconSectionViewModel.cs:247-450 has the same pending, write, undo and error flow.
Suggestion: one "pending change with undo" helper for both; the versions of a picture into a class of their own.
Risk: medium. Effort: M. Proven. When: after.

**14. A failed delete of a level leaves a level without a folder in the list**
Kind: error. Severity: minor (the folder is in the recycle bin, nothing is lost).
Where: C/LevelManager/LevelListService.cs:85-121, P/LevelManager/LevelListViewModel.cs:445-474.
Failing input: the project file is read-only or on a drive that went away. The folder is recycled first, then the save fails. The error is shown, but the list is not read again and looks unchanged.
Suggestion: reload the list in the error case, so the row shows the missing folder.
Risk: low. Effort: S. Proven. When: after.

**15. Reading the engine packages works on the UI thread**
Kind: error. Severity: minor (a short stop when New Project or Import Project opens, longer on a slow disk).
Where: C/EnginePackages/EnginePackageCatalog.cs:46-56 with FilePackageSource.cs:42 (opens the zip and returns a finished task), called from NewProjectViewModel:297, 373 and ImportProjectViewModel:320. NewProjectOptionsViewModel:251, 321-355 opens the music pack again at each change of any field.
Suggestion: `Task.Run` inside the catalog; check the music pack only when its path changes.
Risk: low. Effort: S. Proven in the code; how long it takes is not measured. When: after.

**16. The Details pane reads the resources of a level that nobody looks at**
Kind: error. Severity: minor (work, no wrong result).
Where: P/LevelManager/LevelDetailsViewModel.cs:236. `if (_isResourcesTab || !sameLevel)` reads the settings of the .prj2 at every selection. The comment at 165 says that they are read only when the tab is shown, and the setter (175) reads them again.
Suggestion: `if (_isResourcesTab)`, and clear the old list on another level. First check what `HasNoResources` shows then.
Risk: low. Effort: S. Proven. When: after.

**17. Hooks that nobody sets from outside**
Kind: over-engineered. Severity: none.
Where: P/LevelManager/LevelManagerPageViewModel.cs:158 (`RebuildAllLevelsAsync`) and 171 (`PublishAsync`): settable functions that only the constructor sets, with a "disabled while null" rule. LevelListViewModel.cs:113 and 126: set by the page and by one test.
Suggestion: call the methods directly, or pass them to the constructor of the list.
Risk: low. Effort: S. Proven by search. When: after.

**18. Interfaces with one class and no test double**
Kind: over-engineered. Severity: none.
Where: IProjectOpener, IProjectLockService, IProjectNoticeStore, IProjectDocumentWriter, IProjectSessionManager, IIdeSettingsStore, ILevelFolderScanner, IImageDecoder (C/), IProjectSessionViewModelFactory (P/).
What: the tests use the real classes, which is good. About ten others without a double (IRecentProjectsStore, IGameStopper, ILogCleaner and so on) must stay: `DescribeOnlyService` makes a stand-in of them for the agent reference.
Suggestion: remove an interface when its class is changed anyway; no separate round of work.
Risk: low. Effort: M. Proven by search. When: after.

**19. LevelResources has an old read that only tests call**
Kind: remains. Severity: none.
Where: C/LevelManager/LevelResources.cs:29-46 (`ReadAsync`, `Read`) and 111-114 (`LevelResourceList`). The page uses `ListAsync`.
Suggestion: delete them and move the tests to `ListAsync`. Risk: low. Effort: S. Proven. When: after.

**20. The size of a file is written in three ways**
Kind: inconsistent. Severity: minor ("1.5 MB" on one page is "2 MB" on another).
Where: P/ProjectSetup/SetupPageViewModelBase.cs:49, P/Publish/PublishPageViewModel.cs:411, P/EngineUpdate/UpdateEnginePageViewModel.cs:346.
Suggestion: keep the one of Publish (it knows bytes and GB) with one decimal for MB, in one place. Risk: low. Effort: S. Proven. When: after.

**21. "Which projects are open" is worked out four times, and compared with case**
Kind: inconsistent. Severity: none.
Where: StartPageViewModel:265, SwitcherViewModel:202 and 294, ProjectsQuickPickProvider:76. The set compares with case, while everything else uses `FolderPaths.IsSame`. I looked for a wrong result: the recents store takes the spelling of the project that opens, so I found none.
Suggestion: `Shell.IsOpen(projectFile)`. Risk: low. Effort: S. Proven. When: after.

**22. `RefuseWhileBusy()` is wrapped again in about nine classes**
Kind: structure. Severity: none.
Where: SplashSectionViewModel:246, ImageSlotViewModel:858, ProjectSectionViewModel:124, LauncherIconSectionViewModel:283, LevelListViewModel:477, BuildOutputViewModel:281, LogCleaningFlow:89, LevelRenameFlow:85, PluginListViewModel:238, each with the same comment.
Suggestion: call the extension directly, and put the comment there. Decide in the same step whether a running build counts as busy (see 1).
Risk: low. Effort: S. Proven. When: after.

**23. File names of the program are repeated and compared in different ways**
Kind: inconsistent. Severity: none.
Where: "launch.exe" and "PLAY.exe": C/Projects/ProjectStructure.cs:17-18, 89 (`==`), C/Launching LauncherUpdater.cs:81, 110 (ordinal), GameLauncher.cs:68 (ignores case), C/ProjectSetup/ProjectCreator.cs:304 (its own text). ".trproj": ShellViewModel:42, LegacyTombIdeImporter:54, ProjectRelocation:37, next to `TrprojFormat.Extension`.
Suggestion: one constant each, and compare without case, as Windows does. Risk: low. Effort: S. Proven. When: after.

**24. Writing the .trlvl file may fail in three places and not in the fourth**
Kind: inconsistent. Severity: minor.
Where: C/LevelManager/LevelImporter.cs:175 has no catch; LevelRenamer:129-137, LevelListService:148-154 and LevelFolderScanner:149-158 go on, because "the level file only helps the releases that read it".
What: with "keep in place" the .prj2 files are already updated when this write fails, and the level is then not in the project.
Suggestion: one `LevelRecords.TryWriteLevelFile` for all four. Risk: low. Effort: S. Proven in the code. When: after.

**25. Small remains**
Kind: remains. Severity: none. All proven; risk low; effort S; after.
- C/Hosting/ConfigFolder.cs:14, 27: the old name `TOMBIDE_WPF_CONFIG_DIR`, also in docs/tombide.md:103. It is the name from before the rename of the project; I did not check whether a preview that users got had it.
- C/Engines/TombEngineQuirks.cs:70 is the only user of `DirectoryUtils.DeepCopy`; the folder copy of `FolderOperations` or the Toolkit can do it.
- P/Shell/Studio/DeferredStudioMount.cs:7 and C/Hosting/ApplicationRelaunch.cs:14 tell history (they go with 5 and 6).
- T/Program.cs:129: an English text in the code; the message box above it reads its text from the localization.
- T/Hosting/TombIdeServiceCollectionExtensions.cs: the settings store is registered at the start of `AddTombIdeCore` and replaced in `AddTombIde`. Pass it in instead.
- C/LevelManager/LevelRecords.cs:86-109: `IndexOf` and `IndexOfFolder`, done again in LevelListService:167 and LevelRenamer:83.
- C/Recents/RecentProjectsStore.cs: the same six lines (gate, process lock, read the list) in every change; one `ChangeAsync` holds them.
- BuildOutputViewModel.cs:260-277: `RebuildLevelAsync` and `RebuildAllAsync` give back a finished task while the build runs. Rename them to `Start...` and return nothing.
- StatusBarViewModel.cs:44: the owner of a status is `object`, but always a project session.

**26. The bags of services are handed to pages that need two of them**
Kind: structure. Severity: none.
Where: `LevelManagerServices` (19 members) and `GameServices` (16), which also go to the Publish, Engine Update, New Level and Import Level pages.
Suggestion: leave them for the Level Manager and the Game page; give the other pages what they use. Risk: low. Effort: M. Proven. When: after.

**27. Closing several projects can stop half way**
Kind: error. Severity: minor.
Where: P/Shell/ShellViewModel.cs:501-531. The review asks once, then each project asks again. A cancel at the third leaves the first two closed. The comment says that this is meant.
Suggestion: ask all studios first, then close all. Risk: medium. Effort: M. Proven that it happens; whether it bothers anybody is the owner's choice. When: after.

**28. A failure while a project opens or closes may leave its lock or its studio**
Kind: error. Severity: minor.
Where: P/Shell/ShellViewModel.cs:571 (`_sessionFactory.Create` throws: the session of the manager stays open, so the project reads as open without a page), P/Shell/ProjectSessionViewModel.cs:578-612 (a page that throws in `Dispose` skips `_studio.StopAsync()`).
Missing for a proof: I found no page or constructor that throws. Suggestion: a `try` that closes the session, and a `try/finally` around the pages.
Risk: low. Effort: S. Suspected. When: after.

**29. A level file whose name looks like a date counts as a backup**
Kind: error. Severity: minor.
Where: C/LevelManager/Prj2Files.cs:25-57. The first or last 7 or 9 characters are given to `DateTime.TryParse`, which takes far more than the backup names of Tomb Editor. A file like `April 4.prj2` is then no level file.
It is the rule of the old IDE. Missing for a proof: a run with such names. Suggestion: `TryParseExact` with the formats that Tomb Editor writes or wrote.
Risk: low to medium (old backups must stay hidden). Effort: S. Suspected. When: after.

**30. An engine update that the system ends in the middle leaves no hint**
Kind: error. Severity: minor.
Where: C/EngineUpdate (EngineUpdateService), folder `_UPDATE_BACKUP` (C/ProjectFolderNames.cs:18). When the process is killed between the delete and the extraction, the backup is complete, but I saw nothing on the next start that names it.
Suggestion: a marker file during the replacement, and a notice when it is there at the next open.
Risk: low. Effort: M. Suspected (nothing was run). When: after.

## Good, no change needed

- Project migration, engine update, publish and plugin install: staged, with a backup, clear about the point after which a cancel no longer works.
- Program.cs: single instance, start with a project, unhandled errors and the order of the shutdown are right. A second start hands its project over even while the first window still opens.
- Picture slots, launcher icon and splash settings: atomic writes, a real undo, and the files go back when the script refuses. The small JSON5 and Lua scanners are the only ones in the repository and are needed (they must keep the text of the user).
- The engine definitions as data (BuiltInEngines.cs): easy to read and to extend.
- The code-behind of the views holds only what a view must do. No TODO is left.

## What I did not look at

- Not read or only searched: most of T/Agent (read: LevelCommands, ProjectAgentReference; parts of AgentProjects and PlayCommands), T/Controls, T/Imaging and T/Converters, most XAML, and in C/Game the picture decoder, checker, encoder and splash colors.
- TombIDE.ScriptingStudio and its hosting project: another area.
- The tests: only searched for callers and doubles, and read around the level list and the build.
- Nothing was built, run or measured, so no finding was seen in the running program.
- No small duplicate of the scout reports is repeated here, and I found none of them wrong; I only searched those reports for TombIDE.
