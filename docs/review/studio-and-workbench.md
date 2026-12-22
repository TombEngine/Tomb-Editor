# Studio and workbench: final review (393577b4e)

Area: `TombIDE/TombIDE.ScriptingStudio/**`, `TombLib/TombLib.Scripting*/**`, `TombLib/TombLib.Workbench*/**`. By reading only: nothing was built or run, so "proven" means proven by following the code, not by a running program.

## Verdict

- **It can ship.** I found no blocker, and no path that loses script text on save, conflict, reload, draft or close.
- **Debt: light to medium.** The layers, the composition and the lifetimes are sound. The weight sits in `DocumentSession` (2,459 lines), core code that uses `Features`, and a few hand-made parts that the Toolkit already offers.
- The errors below are mostly about **two projects open at the same time**: the GameFlow compiler folder, the active layout and the settings are shared without enough care.
- The scout is **right** about `ArgumentHintBox`: it is a real leak (finding 4).
- The workbench layer mostly does not repeat the packages. The exceptions are findings 5 and 17; finding 11 is a double path of our own.

Short names: Studio = `TombIDE/TombIDE.ScriptingStudio`, WB = `TombLib/TombLib.Workbench`, GF = `TombLib/TombLib.Scripting.GameFlowScript`. A path that starts with `/` and has no short name takes the short name of the path before it; in finding 7 it is Studio.

## Errors

### 1. Two GameFlow builds share one compiler folder with no turn
- **Kind / severity:** error, serious (rare, but it can put the wrong script in a game with no message)
- **Where:** GF `/Compilers/ScriptCompiler.cs:137-185`; GF `/Building/GameFlowBuilder.cs:115-140`; GF `/Compilers/GameFlowCompilerPaths.cs:38,43`; Studio `/Building/BuildService.cs:225-245`. Counterpart that does it right: `TombLib/TombLib.Scripting/Building/NgCenterGate.cs:20-40`
- **What is wrong:** every build copies its script to the one `TIDE/GFL` or `TIDE/GF3` folder, deletes and reads the compiled file there, and clears the folder at the end. Nothing makes a second build wait. `BuildService` cancels the previous run but does not wait for it, and the token never reaches the compiler process.
- **Failing input A:** projects A and B, both TR2 GameFlow, are built at the same moment. A can copy B's `tombpc.dat` into its own game, or B's clean-up removes A's sources while A compiles.
- **Failing input B:** "keep the compiler window open" is on. Build, leave the window, Build again, then close the first window: its clean-up empties the folder under the second build.
- **Suggestion:** make `NgCenterGate` a gate for any compiler folder and hold it around `RunCompileWorkflow`. Pass the token to the process, and let `BuildService` await the run that it cancelled.
- **Risk:** low. **Effort:** S to M. **Proven** (by reading). **When:** after. It is the first one to take if there is room for one fix before the merge.

### 2. The active layout is shared by all open projects, so a named layout can be overwritten
- **Kind / severity:** error, serious (an arrangement is lost, no script text)
- **Where:** Studio `/Workbench/Layouts/NamedLayoutStore.cs:83,150-175`; Studio `/Workbench/Layouts/StudioLayoutService.cs:77-95,245-253`; Studio `/Workbench/Session/SessionPersistence.cs:193-200`; shared by Studio `/Composition/StudioContainers.cs:40,56`
- **What is wrong:** the store is one for the application and holds `ActiveName`, but each project has its own dock.
- **Failing input:** A shows "Default". In B choose your layout "Mine" (or open B, whose session names it). Go to A and choose "Classic". `KeepActive` sees "Mine" as the active layout and saves A's panels over it. The session file of A can also get B's layout name.
- **Suggestion:** keep the active name in each `StudioLayoutService`; the shared store holds only the layouts, and `KeepActive` takes the name.
- **Risk:** low. **Effort:** S. **Proven.** No test covers two projects here. **When:** after.

### 3. A setting changed in one open project does not reach the others
- **Kind / severity:** error, minor
- **Where:** WB `/Settings/WorkbenchSettingsStore.cs:67` and `SetValuesAsync` (~105-140); WB `/Settings/SettingsService.cs:62,391`
- **What is wrong:** the user store is shared, but the Toolkit store raises `Changed` only for a load or a reload, not for a plain save. Only the service that wrote tells its listeners.
- **Failing input:** A and B are open. Turn autosave off, or change the font, in the options of A. B keeps the old value until the file is reloaded.
- **Suggestion:** raise `Changed` after a save that succeeded. `SettingsService.Notify` compares values, so the writer does not notify twice.
- **Risk:** low. **Effort:** S. **Proven.** **When:** after.

### 4. The studio of a closed project stays in memory (the scout's suspicion is right)
- **Kind / severity:** error, minor
- **Where:** Studio `/StatusBar/ArgumentHintBox.cs:75-76`. Same pattern outside my area: `TombIDE/TombIDE/Controls/ColorField.xaml.cs:48`
- **What is wrong:** `DependencyPropertyDescriptor.AddValueChanged` keeps the object and the handler in a static table until `RemoveValueChanged`, which is never called. The handler holds the box, the box its visual parents up to the studio view, and an editor view.
- **Failing input:** open and close projects in one TombIDE: each one leaves its studio behind.
- **Suggestion:** a small nested `TextBlock` that overrides `OnPropertyChanged`; then nothing has to be removed.
- **Risk:** none. **Effort:** S. **Proven** by reading, not by a heap dump. **When:** after.
- Checked and fine: `DarkUI.WPF/WatermarkService.cs` and `AvalonDock/FloatingWindowChrome.cs` remove theirs.

### 5. The limit on watcher restarts never trips, in a class that hand-makes what the Toolkit has
- **Kind / severity:** error and over-engineered, minor
- **Where:** WB `/AgentBridge/SuiteAgentSettingsStore.cs:395-397,424-448`
- **What is wrong:** `HandleWatcherError` counts a restart and then calls `HandleFileChanged`, which sets the count to 0. The limit of five is never reached.
- **Failing input:** the settings folder is on a share that keeps failing: the watcher is made and logged again without end.
- **Suggestion:** use `FileWatcher` / `FileWatchSupervisor` of `Nickelony.Toolkit.FileWatching`, as the studio does elsewhere; about 150 lines go. Smallest fix: call the read directly, not the event handler.
- **Risk:** low. **Effort:** S (fix), M (Toolkit). **Proven.** **When:** after.

### 6. A build can stay "Running" after it was cancelled
- **Kind / severity:** error, minor
- **Where:** Studio `/Building/BuildService.cs:308`
- **What is wrong:** the check after the loop returns without setting a state; the `catch` at 293 does set it.
- **Failing input:** the command is cancelled while the last builder is finishing and that builder returns a result instead of throwing (the GameFlow builder never looks at the token once it runs).
- **Suggestion:** set `Idle` there too when the run is still the current one. Also drop output lines of a run that is no longer current: they now go into the new build's output.
- **Risk:** none. **Effort:** S. **Proven.** **When:** after.

### 7. Small lifetime and answer slips
- **Kind / severity:** error, minor. **Effort:** S each. **Risk:** none. **When:** after. **Proven** by reading.
- `/Documents/DocumentSession.cs:596-622`: when `view.OpenAsync` throws (cancelled), the new `ScriptEditorView` is not disposed; only the refused outcome disposes it. Use try/catch around the binding.
- `/Workbench/Session/SessionPersistence.cs:52,244,264`: a restored tab that is closed before it was shown stays in `_pendingFirstLines` until the project closes. Remove it when the view closes.
- `/Documents/DocumentCloseConfirmation.cs:95`: a `false` from `DiscardAsync` is ignored. After "Don't save" the dropped text can come back as a draft. At least log it and drop the draft.
- `/Documents/LegacyBackupRestore.cs:126`: the result of `ReplaceAsync` is ignored, and the backup is then recycled as restored. It can be taken from the recycle bin. Keep the backup unless the replacement was applied.

### 8. Removing the problems of a language server is quadratic
- **Kind / severity:** error (speed), minor
- **Where:** Studio `/Features/Problems/ProblemsService.cs:306-324`; the batch way is at `:406`
- **What is wrong:** each document is removed by its own call, each raises a change, and each change lists all problems again.
- **Failing input:** the Lua server restarts in a project with problems in hundreds of files: a stall on the UI thread.
- **Suggestion:** one `SetDocumentProblems` batch with empty lists.
- **Risk:** low. **Effort:** S. **Proven** by reading, not measured. **When:** after.

### 9. An in-process script build that was superseded may still write its output
- **Kind / severity:** error, minor
- **Where:** Studio `/Building/BuildService.cs:234`; the NG_Scripter builder of `TombLib.Scripting.IrisScript/Building`
- **What is wrong:** the old run gets the token but is not awaited, so it may be past its last check when the new run starts.
- **Missing:** where the compiler package checks the token around its last write.
- **Suggestion:** covered by awaiting the previous run (finding 1).
- **Risk:** low. **Effort:** S. **Suspected.** **When:** after.

### 10. One question per restored draft whose file changed
- **Kind / severity:** error (usability), minor
- **Where:** Studio `/Documents/DocumentDraftService.cs:143-190`
- **Failing input:** eight drafts are restored after a source-control update changed those files: eight message boxes one after another.
- **Suggestion:** one question with a list, or "do this for all".
- **Risk:** low. **Effort:** M. **Proven.** **When:** after.

## Structure and over-engineering

### 11. Two ways to store key bindings
- **Kind / severity:** over-engineered, inconsistent; minor
- **Where:** WB `/Keys/WorkbenchKeyBindings.cs:53,55,85,128,276-304,422,463-508`; WB `/DependencyInjection/WorkbenchServiceCollectionExtensions.cs:84`; plain path: `WadTool/Composition/WadToolServiceCollectionExtensions.cs:88`, `SoundTool/Composition/SoundToolServiceCollectionExtensions.cs:85`; shared store: `TombEditor/Composition/TombEditorKeyBindingsServiceCollectionExtensions.cs:37-38`, `TombIDE/TombIDE/Hosting/ShellKeyBindingOverrideStore.cs:15`
- **What is wrong:** a refused file is handled in three ways (`_jsonStore`, `IKeyBindingStoreRejection`, `RejectionState`) because two tools use the plain JSON store and two the shared one. WadTool and SoundTool therefore also lack the merge between two running instances.
- **Keep:** `SharedKeyBindingOverrideStore`, made by default from the path. Then `_jsonStore` and its flag go.
- **Risk:** low, well tested. **Effort:** M. **Proven.** **When:** after.

### 12. `DocumentSession` is too large
- **Kind / severity:** structure, none for the user
- **Where:** Studio `/Documents/DocumentSession.cs` (927), `.Saving.cs` (459), `.Edits.cs` (447), `.Renames.cs` (349), `.Designers.cs` (277); settable hooks at `DocumentSession.cs:241-303`; `ApplyEditAsync` at `.Edits.cs:36` is about 170 lines
- **What is wrong:** one class opens, places, saves, edits, renames and closes, and seven properties are filled in later by other classes. The partial files hide the size; every part can reach every field.
- **Suggestion:** first take out the rename follow (it has its own gate and state) and the custom editors as classes. Then group the hover hooks into one interface given by constructor. Not a big rewrite: the class is well tested and correct.
- **Risk:** medium. **Effort:** L (M for the first two). **Proven.** **When:** after.

### 13. Core code of the studio uses `Features`, which AGENTS.md forbids
- **Kind / severity:** structure, none for the user
- **Where** (all under Studio): `Documents/DocumentSession.cs:27-28`; `Editing/StudioFindHost.cs:5`; `Editing/EditCommands.cs:12`; `Building/BuildService.cs:12-13`; `Icons/FileIconImage.cs:4`; `StatusBar/EditorStatusContributor.cs:13`; `Workbench/PaneCommands.cs:7`; `Workbench/Panes/StudioPaneCatalog.cs:6`; `Workbench/Layouts/StudioLayoutService.cs:8`; `Languages/Lua/LuaServerWatcher.cs:9`, `LuaModule.cs:7`; five files in `Languages/IrisScript`
- **What is wrong:** `AGENTS.md:170` says that the core does not depend on `Features`. Most of these want three services that are not features: `ProblemsService`, `OutputService` and the file icons.
- **Suggestion:** move those to `Problems/`, `Building/` and `Icons/`; only the panes stay in `Features`. The scheme name of the reference links moves beside the hover code.
- **Risk:** none (moves). **Effort:** M. **Proven.** **When:** after.

### 14. A studio that "stands alone" exists only for tests
- **Kind / severity:** remains, over-engineered; none
- **Where:** Studio `/Hosting/StudioShellHosting.cs:9-15`; `/Hosting/ProjectScope.cs:25-32,101`; `/Composition/StudioWorkbenchServiceCollectionExtensions.cs:51`; `/Workbench/WorkbenchFactory.cs:111-132`; `/Workbench/WorkbenchView.xaml.cs` (command center, palette); `/Navigation/NavigationCommands.cs:74,131-137`
- **What is wrong:** TombIDE always registers the `Shell` form (`TombIDE/TombIDE/Hosting/StudioServiceCollectionExtensions.cs:71`). Most tests run the other form, so they test a studio that no user sees.
- **Suggestion:** remove the mode and let the harness use the shell form. Keep `CommandCenterBox` and `WorkbenchPalettePresenter`: Tomb Editor uses them.
- **Risk:** low; some tests change. **Effort:** M (about 150 lines less). **Proven.** **When:** after.

### 15. `SettingsService` says the same thing in several write methods
- **Kind / severity:** over-engineered, none
- **Where:** WB `/Settings/SettingsService.cs:103-235`
- **What is wrong:** the set and reset methods repeat the scope check, the write and the notification.
- **Suggestion:** one private batch write (id and value or removal); the public methods become one line each. About 80 lines less.
- **Risk:** low. **Effort:** S. **Proven.** **When:** after.

### 16. `prepareWrite` is never used by the product, and its comment is untrue
- **Kind / severity:** remains, none
- **Where:** WB `/Settings/WorkbenchSettingsStore.cs:38,45-51,117-118`; Studio `/Settings/SettingsStores.cs:14-22`; Studio `/Composition/StudioSettingsServiceCollectionExtensions.cs:59` (passes null); set only in `Tests/TombLib.Workbench.Tests/Settings/SettingsServiceTests.cs:238,333`
- **What is wrong:** the comment says that the project file uses it to make the `.tide` folder; it gets null.
- **Suggestion:** remove the parameter and the two tests. First confirm that a project whose first write is a setting, not a state, also gets its hidden `.tide` folder and `.gitignore`; if it does not, pass the hook instead of removing it.
- **Risk:** low. **Effort:** S. **Proven** (unused). **When:** after.

### 17. Delays by hand beside `DispatcherDebouncer`
- **Kind / severity:** inconsistent, none
- **Where:** Studio `/Workbench/Session/SessionPersistence.cs:279-292` (also a `Post` that is not needed: the callback is on the UI thread already); `/Features/Explorer/ExplorerViewModel.cs:582`; `/Features/Problems/ProblemsViewModel.cs:445`; `/Features/Outline/OutlineViewModel.cs:276,282`; `/Documents/ViewSwitch/EditorViewSwitchHost.xaml.cs:38`
- **Keep:** the Toolkit `DispatcherDebouncer`, as in `Building/BuildOnSaveService.cs:58`, `Navigation/StudioPlaces.cs:272`, `Workbench/DebouncedFilter.cs:31`. Session saving fires at most every delay and does not wait for quiet: keep that where it is wanted.
- **Risk:** low. **Effort:** S. **Proven.** **When:** after.

### 18. Agent file code says the same things twice
- **Kind / severity:** structure, none
- **Where:** Studio `/Agent/AgentChangeReview.cs:241` and `/Agent/AgentDocumentWriter.cs:434` (`CloseUntouchedAsync`); required-file check in `AgentDocumentWriter.cs:219`, `AgentFileCommands.cs:232` and `Features/Explorer/ExplorerFileOperations.cs:84,140-150`
- **Suggestion:** one helper for the tabs that a change opened; one `IsRequiredFile` on the workspace.
- **Risk:** low. **Effort:** S. **Proven.** **When:** after.

### 19. Interfaces with one class and no test double
- **Kind / severity:** over-engineered, none
- **Where:** `IIrisScriptLineService`, `IIrisScriptCommandService`, `IIrisScriptIndexService` (`TombLib.Scripting.IrisScript`); `IGameFlowScriptLineService`, `IGameFlowScriptDocumentService` (GF); `ITRXLineService`, `ITRXDocumentService` (`TombLib.Scripting.TRX`); `ISettingsRegistry` (WB); `IStudioUnsavedWorkSource` (Studio)
- **What is wrong:** each has one implementation, and the tests use the real class. A reader has to go through one more file to find the code. The doc of `IIrisScriptCommandService.GetCommandSyntaxDefinitions` even says that it is kept for tests and interfaces.
- **Suggestion:** use the classes directly. The other interfaces I counted have several implementations or a test double, or let a language or feature plug in, and should stay.
- **Risk:** none. **Effort:** S. **Proven.** **When:** after.

### 20. Inline values without a debugger
- **Kind / severity:** over-engineered, none
- **Where:** `TombLib/TombLib.Scripting.Wpf/Features/ScriptEditorSession.cs:61,175`; `TombLib/TombLib.Scripting.Lua/LuaLanguage.cs:117`; `TombLib/TombLib.Scripting.Wpf/Editor/ScriptEditorSettings.cs:129`
- **What is wrong:** the feature shows values while a program is stopped; the code gives it a made-up frame number.
- **Suggestion:** drop the feature and its setting, or say in the setting what it shows.
- **Risk:** low. **Effort:** S. **Suspected:** I did not see what the Lua server answers. **When:** after.

### 21. Two parts that belong in the packages
- **Kind / severity:** structure, none
- **Where:** WB `/AgentBridge/Instances/AgentInstanceRelay.cs` (835 lines, several running programs behind one agent connection); Studio `/Documents/DocumentSession.Renames.cs` (349 lines, files renamed outside the studio, with rollback)
- **What is wrong:** nothing is wrong and nothing is doubled: the Toolkit relay serves one program. They are general, though, and heavy to maintain here.
- **Suggestion:** a wish for the Toolkit and CodeKit.
- **Risk:** medium. **Effort:** L. **Proven.** **When:** after.

## Inconsistency, remains, readability

### 22. English reasons in a translated program
- **Kind / severity:** inconsistent, minor
- **Where:** Studio `/Documents/DocumentSession.Saving.cs:118,128,186,247,263,286,348,456-457`; `/Documents/DocumentSession.Edits.cs:46,58,154`; `/Automation/ScriptRequestRouter.cs:108`; GF `/Building/GameFlowBuilder.cs:26-27`; `TombLib/TombLib.Scripting.IrisScript/Building/NgScripterDiagnosticsSource.cs:240-241`
- **What is wrong:** these end up in message boxes, the undo list, the output or the problem list, beside translated text.
- **Keep:** an outcome value from the lower layer, and the words from `ILocalizationService` in the studio. Texts that only an agent reads can stay English.
- **Risk:** none. **Effort:** M. **Proven** in code; I did not follow each one to the screen. **When:** after.

### 23. `NewFileService` knows the comment sign of each language
- **Kind / severity:** inconsistent, none
- **Where:** Studio `/Documents/NewFileService.cs:134,206,230-232`
- **What is wrong:** the language configuration already names the line comment, and the matcher is made anew twice although `LanguageBindingRegistry.Matcher` (`Languages/LanguageBindingRegistry.cs:49`) exists.
- **Suggestion:** read both from there.
- **Risk:** none. **Effort:** S. **Proven.** **When:** after.

### 24. The size of the options window has its own hand-made file
- **Kind / severity:** inconsistent, none
- **Where:** Studio `/Settings/OptionsService.cs:274`
- **What is wrong:** `File.WriteAllText` of a small JSON, beside the state stores that write safely.
- **Keep:** `JsonSettingsStore`, as every other state file.
- **Risk:** none. **Effort:** S. **Proven.** **When:** after.

### 25. Two message box services
- **Kind / severity:** inconsistent, none
- **Where:** `IMessageBoxService` (workbench and studio) and `TombLib/TombLib.WPF/Services/Abstract/IMessageService.cs` with `MessageBoxService.cs`
- **Keep:** `IMessageBoxService`, which is asynchronous and used by the new code. Move the older dialogs when they are touched next.
- **Risk:** low. **Effort:** M. **Proven.** **When:** after.

### 26. Dead entry points of the GameFlow compiler
- **Kind / severity:** remains, none
- **Where:** GF `/Compilers/ScriptCompiler.cs:28,62`; GF `/Compilers/GameFlowCompilerPaths.cs:15` (`Default`, used only by those two)
- **What is wrong:** no caller in the product or the tests.
- **Suggestion:** delete them and drop "Core" from the names of the two that are used.
- **Risk:** none. **Effort:** S. **Proven.** **When:** after.

### 27. Hooks and counters for tests in product classes
- **Kind / severity:** readability, none
- **Where:** Studio `/Documents/DocumentSession.Renames.cs:43,49,54`; `/Documents/DocumentReloadService.cs:121-141,287`; `/Features/Problems/ProblemsService.cs:102`; `TombLib/TombLib.Scripting.Wpf/Highlighting/SyntaxHighlightingFeature.cs` (`HintResolverCount`, `ViewportTokenizedProbe`)
- **What is wrong:** they are honest and internal, but `DocumentReloadService` keeps a set of names only for tests.
- **Suggestion:** remove that set and the counters; keep the rename hooks, which test real races.
- **Risk:** low. **Effort:** S. **Proven.** **When:** after.

### 28. Comments that tell what WinForms did
- **Kind / severity:** readability, none
- **Where:** 70 lines name WinForms. Most: Studio `/Features/ScriptCatalog/ReferenceDescriptionService.cs` and `/Commands/CoreKeyBindings.cs` (4 each); `StudioLayoutPresets`, `HelpCommands`, `EditCommands`, `TabCommands`, `NewFileService`, `LegacyBackupRestore`, `DocumentPrompts` (3 each)
- **Suggestion:** say what the code does now and why; keep the few that explain a file format or an old backup.
- **Risk:** none. **Effort:** S. **Proven.** **When:** after.

### 29. Comments that are wrong
- **Kind / severity:** readability, none. **Risk:** none. **Effort:** S. **Proven.** **When:** after.
- Studio `/Languages/LanguageActivationStep.cs:26` says that it runs before the window is built. Its stage is `Modules` (400), after `Window` (300).
- Studio `/Composition/StudioWorkbenchServiceCollectionExtensions.cs:34` says that steps run in registration order. They run by stage, and only inside a stage by registration.
- GF `/Compilers/ScriptCompiler.cs:175` names cancellation, which cannot happen there today (finding 1).

## Good as it is

- **Unsaved work:** save, conflict, external change, draft, autosave and close keep the text in every path I followed. Edits by agents check versions, refuse conflicts and use the recycle bin.
- **Lifetimes:** apart from findings 4 and 7, the services, panes, status items, editor sessions and view models I read remove what they add. One container per project keeps projects apart.
- **Language server:** the provider and its process end with the binding. One edge remains: `ActiveBinding.DisposeAsync` during a restart does not wait for the old server to stop.
- **NG Center build:** takes turns across programs; it is the model for finding 1.
- **Workbench over the packages:** command host, palette, key router and shortcut texts are thin layers over the Toolkit. The session scope helper is small and has two users in WadTool. The write-behind, routed and cached settings stores serve only Tomb Editor but are small and tested.

## What I did not look at

- No build, no test, no running program, no memory dump.
- Read only in part or not at all: the view models of References, Results, Outline and the shortcut table; most XAML; the readers and writers of `TombLib.Scripting.IrisScript` and `.TRX`; the JSON schema code; `WorkbenchSurfaceEmitter`; the theme bridge; `AgentInstanceRegistry`; the pages of the options window beyond the main view model.
- The inside of the Nickelony packages, except where I compared a feature or an event.
- How the four applications use the workbench, beyond their registration code.
- The small items of the scout files; I repeat only the `ArgumentHintBox` one, to confirm it.
