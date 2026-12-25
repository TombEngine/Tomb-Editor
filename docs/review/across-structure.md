# across-structure: the whole of 

## Verdict

- Can it ship? Yes, after findings 1 to 3. They are small fixes. Finding 1 loses the user's work, so it is a blocker.
- Debt: **medium, not heavy.** TombIDE, SoundTool, TombLib.Compilers and the scripting libraries: light. WadTool: light to medium. Tomb Editor: medium.
- No project cycle, no upward project reference, no WinForms. About 417,000 lines of product code, 277,000 lines of tests.
- What is left is mostly "two generations side by side": two message box libraries, several settings stores, two localization APIs, two event systems, two command tables in Tomb Editor. Each pair works; together they make the code harder to learn.
- Over-layering is real but local: 29 interfaces with one implementation and no test, and the old command table of Tomb Editor.

Read only: nothing was built or run. "Proven" means proven from the source, and for the message box also from the decompiled package (CustomMessageBox.WPF 1.2.1).

## Findings

**1. Closing a question with the X of its title bar counts as "yes, go on"** - error - **blocker** - proven - before the merge
- Cause: `TombLib/TombLib.WPF/UserDialogs.cs:27-31`. `CMessageBox.Show` returns `None` when the box closes without a button (`TResult result = default`). The box has the X (`WPFInitializer.cs:69` gives it `CustomWindowStyle`, whose template always shows `btnClose`, `DarkUI/DarkUI.WPF/Styles/Window.xaml:155`). `MessageBoxEscapeHandler` handles only Escape; Alt+F4 has the same effect as the X.
- Callers that test only for `No` or `Cancel`, so `None` goes on:
  - **`WadTool/Features/Main/WadToolShell.cs:157-162`**: change a wad, close WadTool, close "Do you want to save changes?" with the X. `CanDiscardChanges` returns true, the program ends and **the changes are lost**. New wad and Open destination use the same method, and so does the close for an update.
  - `WadTool/Features/Main/CopyQuestions.cs:83-86`: X on "Do you want to replace it?" replaces the object in the destination.
  - `AnimationEditorFrameTools.DeleteFrame` and `AnimationEditorListTools.DeleteAnimation` of WadTool: X deletes the frames or the animation.
  - `TombEditor/Commands/Objects/ObjectInteractiveCommands.cs:395`: X deletes all lights, and the text says that this cannot be undone.
  - `TombEditor/EditorActions.cs:2531`: X unlocks the rooms. `EditorActions.cs:3090`: X reconnects the other files.
- Callers that are right: `EditorActions.cs:85`, `MeshEditorWindowViewModel.cs:577`, `AnimationEditorWindowViewModel.CanClose`, `GraphicalDialogHandler.cs:69-73`.
- Suggestion: map `None` once, in `UserDialogs.Show`: to `Cancel` if the set has it, else `No`, else `OK`. Add a test of the mapping.
- Risk: none for the callers above; look at sets with Abort/Retry/Ignore. Effort S.

**2. `ShowConfirmation` throws when its box is closed with the X, also inside the crash handler** - error - serious - proven - before the merge
- `TombLib/TombLib.WPF/Services/MessageBoxService.cs:34-39`: without a cancel value, every result other than Yes and No throws `InvalidOperationException("Cancel option is not available.")`.
- Callers: `FlybyTimelineViewModel.Sequence.cs:56`, `KeyboardLayoutWindowViewModel.cs:223`, `NodeEditorViewModel.cs:534`, `EventSetEditorWindowViewModel.cs:732`, `SearchWindowViewModel.cs:330`, `ImportedGeometryListEditor.cs:82`, `SoundTool/ViewModels/MainViewModel.cs:414`, `GeometryIOSettingsWindowViewModel.cs:412`, `AnimatedTexturesWindowViewModel.cs:291`.
- Worst case: `TombEditor/Program.cs:239-251`. The handler for unhandled exceptions asks "Continue running Tomb Editor?" with this method. The X there throws inside the handler, so Tomb Editor ends and the unsaved level is lost.
- Suggestion: `_ => cancelValue ?? noValue`. Same change and test as finding 1. Risk none. Effort S.

**3. A failed room export ends Tomb Editor** - error - serious - proven - before the merge
- `TombEditor/EditorActions.cs:3573-3604`: a bare `new Thread` without a `catch`. `RoomGeometryExporter.ExportRooms` catches its own errors, `exporter.ExportToFile` does not (`GeometryIO/Exporters/Obj.cs:20-24`, `Metasequoia.cs:16-20`, `Assimp.cs:28-72`).
- Failing input: export to `room.obj` when `room.mtl` beside it is read-only or held open by another program (the file dialog checks only the `.obj`), a full disk, or a scene that Assimp refuses. The exception on a raw thread is not a dispatcher exception, so the handler never sees it; the process ends and the unsaved level is lost.
- The thread also reads live rooms while the user can edit them.
- Suggestion: as `WadTool/Operations/WadMeshFiles.cs:184` does: `Task.Run` with `try/catch` and an error message. Better: `OperationDialogWindowViewModel`, which also blocks editing. Risk low. Effort S.

**4. The backup is written from the live level on another thread** - error - minor - suspected - after
- `TombEditor/LevelAutoSave.cs:113-140`, `TombEditor.Core/AutoSave/AutoSaveBackups.cs`. `Prj2Writer` walks rooms and objects while the UI thread changes them. Possible result: "Collection was modified" and no backup, or a backup with half of an edit. The real file is not touched.
- Second case: if the program ends during a backup, `Announce` calls `Dispatcher.Invoke` on a dispatcher that has shut down, in the `catch` again, with nothing around it.
- Missing: a run that shows either. Suggestion: write the level into the `MemoryStream` on the UI thread (measure it on a large level) and only the file on the worker; catch around `Announce`. Risk: a short pause of the UI. Effort S to M.

**5. Saving deletes the old project before it moves the new one in place** - error - minor - proven as a window, no failing case seen - after
- `TombLib/TombLib.Data/LevelData/IO/Prj2Writer.cs:48-50`: `File.Delete(filename)`, then `File.Move(tempName, filename)`. If the move fails (a scanner holds the `.tmp`), the project exists only as `.prj2.tmp`.
- Suggestion: `File.Move(tempName, filename, overwrite: true)`. The bytes stay the same. The `filter` argument of the same method is ignored (line 38): remove it. Risk low. Effort S.

**6. Failed background tasks are noticed only in TombIDE; four programs report a crash in four ways** - inconsistent - minor - proven - after
- `TombEditor/Program.cs:239` full exception text and a question; `WadTool/Program.cs:106` full exception text; `SoundTool/Program.cs:98` only the message; TombIDE `Program.cs` around 255-270 uses `UnexpectedErrorReporter`: one sentence, one box at a time, plus `TaskScheduler.UnobservedTaskException`.
- Suggestion: move `UnexpectedErrorReporter` into `TombLib.Workbench.Wpf.Hosting` and use it in all four. Risk low. Effort S to M.

**7. Two message box libraries behind three APIs** - inconsistent - minor - proven - after
- `UserDialogs.Show` (static): Tomb Editor 40 calls in 10 files, WadTool 27 in 14, many in view models, where no test can answer the box. `IMessageService`: Tomb Editor 35, WadTool 10, SoundTool 8, TombLib.WPF 11. `IMessageBoxService` of the Toolkit: TombIDE, ScriptingStudio and the agent approval in every tool.
- So Tomb Editor, WadTool and SoundTool show two styles of box. Findings 1 and 2 come from the old one. `docs/tomblib-architecture.md:237` notes the duplicate, but no lane has it.
- Keep `IMessageBoxService`. First let `UserDialogs` and `MessageBoxService` call the Toolkit box, then move the callers, then drop `CustomMessageBox.WPF`, `MessageBoxEscapeHandler` and the overrides in `WPFInitializer.cs:69-121`. `DarkUI/DarkUI.WPF/DarkUI.WPF.csproj:17` references the package and does not use it. Risk medium (sync to async at the callers). Effort M to L.

**8. 29 interfaces with one implementation, one user and no test** - over-engineered - none - proven - after
- `TombEditor/Commands/**/I*Services.cs` (`IAgentSessionServices` to `IVolumeServices`), 1,581 lines. `Tests` never names one of them. Most have only their own contributor as user.
- Suggestion: delete the interfaces and move their comments to the classes. A mechanical change. Risk low. Effort M.
- Same question, one by one, for 12 of 17 interfaces in TombEditor.Core and 17 of 45 in TombIDE.Core; keep those that hide a file, a process or a clock.
- AGENTS.md has no rule on this. Add: "an interface needs a second implementation or a test double".

**9. Tomb Editor wraps its old command table instead of replacing it** - over-engineered - none - proven - after
- Path of one menu item: `EditorSurfaceBindings`/`SurfaceCommand` -> `CommandHost` -> descriptor from `InteractiveCommandDescriptors.Create` -> `CommandGroupContributor.Run` -> `InteractiveCommandDescriptors.Run` -> `CommandObj.Execute(CommandArgs)` from the static `CommandHandler` -> lambda in `*InteractiveCommands` -> `EditorActions` -> services.
- Table, splitter (`CommandGroupClaim`), builder (`InteractiveCommandTable`), `CommandObj` and `CommandArgs` exist only for this wrapping.
- Model to follow: `WadToolCommandContributor`, `SoundToolCommandContributor`: the contributor declares the descriptor directly. Do it group by group; the ids stay (saved shortcuts and tool bars). Risk medium. Effort L.

**10. Two paths to the same change, one for the user and one for agents** - structure - minor - proven for lights - after
- `LightInteractiveCommands.BeginPlacement` (then `EditorActions.PlaceLight`) and `LightServices.Add` both make a light. A rule that is added to one is missing in the other.
- Suggestion: when a command group is touched, let `EditorActions` call the service. Risk low to medium. Effort L in all, S for each action.

**11. Two JSON settings stores that are almost the same file** - inconsistent - none - proven - after
- `WadTool` `WadToolSettingsStore` (447 lines) and `SoundTool` `SoundToolSettingsStore` (368 lines) differ in normalizing, upgrades and `Flush`. `IdeSettingsStore` (174) is a third, smaller one. `ConfigurationThemeStore` exists twice, a window placement type four times.
- Suggestion: one `JsonRecordStore<T>` in `TombLib.Workbench/Settings` with a normalize and an upgrade function. Risk medium (settings of users): keep the file format and reuse the existing tests. Effort M.

**12. A new WadTool setting needs about four edits** - over-engineered - none - proven - after
- `Configuration` (live, mutable, `ConfigurationBase`), `WadToolSettings` (285), `WadToolSettingsMapper` (248), `WadToolSettingsChanges` (75, reflection), `WadToolSettingsSession` (119). The comment in `WadTool/Configuration.cs` that values are saved automatically is no longer true.
- Suggestion: use the record as the live value, as SoundTool does; keep `Configuration` only to read the old XML. Risk medium. Effort M.

**13. TombLib.WPF brings all 3D backends and the updater to every program** - structure - none - proven - after
- `TombLib/TombLib.WPF/TombLib.WPF.csproj`: DX11, OpenGL and Vulkan only for `Controls/Rendering/ViewportDevice.cs`; `TombLib.Updates` only for `Controls/FileTypes` (4 files). SoundTool and TombIDE need no 3D view from it.
- Suggestion: a project `TombLib.WPF.Rendering` for the viewport controls. Do it together with lane L42, not alone. Risk low to medium (XAML names, pack URIs). Effort M.

**14. Three backend projects without a source file of their own** - structure - none - proven - after
- `TombLib.Rendering.Graphics.DX11`, `.OpenGL`, `.Vulkan` compile `..\TombLib.Rendering.Graphics\Backends\*` by link. A developer looks for the code in the wrong folder.
- Suggestion: move the files and shaders into the project that compiles them. Risk low (names of embedded shaders). Effort S.

**15. Names that say the opposite** - structure - none - proven - after
- `TombLib.Workbench.Wpf.Hosting` is the base (root namespace `TombLib.Workbench.Wpf`); `TombLib.Workbench.Wpf` sits on top of it and adds CodeKit. `TombIDE.ScriptingStudio.Hosting` uses "Hosting" for a contract of 8 files.
- Suggestion: base = `TombLib.Workbench.Wpf`, upper = `TombLib.Workbench.Wpf.CodeKit`; contract = `TombIDE.ScriptingStudio.Contracts`. Risk low to medium (pack URIs). Effort M.

**16. WadTool.Core is a project of 717 lines, while code without UI stays in WadTool** - structure - none - proven - after
- `WadTool/Operations` (28 files) and `WadTool/History` (6) have no window code, apart from `Operations/WadSkeletonEdits.cs` and `History/WadHistory.cs`, which use one type of TombLib.WPF or TombLib.Rendering.
- Suggestion: move both folders into WadTool.Core, or remove WadTool.Core. Moving is better: these tests could then run on Linux. Risk low. Effort M.

**17. Old events beside the messenger** - inconsistent - none - proven, partly on hold - after
- 116 uses of `EditorEventRaised` in 43 files beside `IMessenger`. Every service message is turned into an old event again (`Editor.Forwarding.cs:482-560`). This belongs to emptying `Editor`, which is on hold. For new code: messenger only, as in WadTool.

**18. The service locator grew past its "existing boundaries"** - inconsistent - none - proven - after
- 96 uses in 50 files of Tomb Editor, 12 in 10 of WadTool. Nearly all are `ServiceLocator.ResolveService(localizationService).WithKeysFor(this)` in constructors of dialog view models with an optional argument.
- Suggestion: `DialogViewModel.cs` already makes its own `new LocalizationService().WithKeysFor(this)`. Offer that as a protected `Text` property there and drop the optional arguments. That removes about half of the uses. Risk low. Effort M.

**19. Two localization APIs over one catalog** - inconsistent - none - proven - after
- `ILocalizationService` + `WithKeysFor` (Tomb Editor, WadTool, SoundTool, ScriptingStudio) and `Localizer` of the Toolkit (TombIDE). `AppLocalization` wraps the same `Localizer`. AGENTS.md names only the first, yet calls TombIDE the reference.
- `WithKeysFor` changes the object that it is called on, so a shared instance would mix up the keys of two view models. It works only while the service is transient.
- Suggestion: no mass change. State in AGENTS.md: TombIDE uses `Localizer`, the others `ILocalizationService`. Make `WithKeysFor` return a new object (S, no risk).

**20. English texts in code** - inconsistent - none while English is the only language - proven - after
- Messages with a literal: about 124 in Tomb Editor, 72 in WadTool, 8 in SoundTool. XAML literals: 63 in Tomb Editor (the main menu, `MainWindow.xaml:53` on), 20 in WadTool, 25 in TombLib, 0 in SoundTool and TombIDE. `open-work.md` counts only WadTool.
- Suggestion: decide whether a second language is wanted. If not, write that down and stop the lane.

**21. About 254 lines of COM code for a folder dialog that .NET has** - remains - none - proven - after
- `TombLib/TombLib.WPF/Services/BrowseFolderDialog.cs`, used by `LevelFileDialog.cs:52` and `SoundTool/Services/SoundToolDialogs.cs:56`.
- Replace with `Microsoft.Win32.OpenFolderDialog`. Risk low. Effort S.

**22. A canceled operation is logged and shown as an error** - inconsistent - minor - proven - after
- `TombEditor/Features/Dialogs/Operation/OperationDialogWindowViewModel.cs:98-112`: `OperationCanceledException` runs through `_logger.Error("Operation failed")` and "There was an error. Message: The operation was canceled."
- Suggestion: an own `catch (OperationCanceledException)` with a neutral line. Risk none. Effort S.

**23. Two contracts with the name INotificationService** - inconsistent - none - proven - after
- `TombEditor.Core/Notifications` (`Notify` with `showWhileInactive`, `Clear`) and `WadTool/Notifications` (`Notify`). Tomb Editor still has 82 `Editor.SendMessage` calls. One contract in TombLib.Workbench would do. Risk low. Effort S to M.

**24. File dialogs inside view models** - structure - none - proven - after
- WadTool `SpriteSequenceEditorWindowViewModel.cs:171`, `:214`, `:268`; `SkeletonEditor` `:527`; `MeshEditorTextureList` `:323`; Tomb Editor `EditorActions.cs:3535`, `:3615`.
- WadTool already has the pattern: `IWadFilePrompts`, `MeshFilePrompts`. Effort S for each.

**25. `new RelayCommand` by hand in TombIDE.Presentation** - inconsistent - none - proven - after
- 154 in 37 files, while the other programs use `[RelayCommand]` (about 360). Both work; choose the attribute for new code, no mass change.

**26. TombLib.WPF has two layouts at once** - structure - none - proven - after
- 26 files in its root and `Views/`, `ViewModels/`, `Features/`, `Dialogs/`, `Controls/`, `CustomControls/` side by side. Lane L42 has it. It is the one folder move worth doing: every program uses this library.

**27. Projects at the wrong level of the repository** - structure - none - proven - after
- `LuaApiBuilder` is a library that TombIDE references, but lies at the root beside the programs: move it to `TombLib/`. `NgXmlBuilder` and `TombLib/TombLib.Icons/Tools/IconPipeline` are tools: move them to `Tools/`. TombIDE groups its projects in one folder, Tomb Editor and WadTool have theirs at the root; leave that. Risk low (CI paths). Effort S.

**28. The WadTool debug menu loads a catalog path that no longer exists** - remains - none (shown only with a debugger) - proven - after
- `WadTool/MainWindow.Menu.cs:18-21`: "Editor\\TRCatalog.xml". Use `DefaultPaths.EngineCatalogsDirectory` or delete the menu.

**29. Documents that are no longer true** - remains - none - proven - after: see "AGENTS.md and the plans".

Good as it is: the split of the scripting libraries; `CommandHost` as the one way to run a command; the settings of Tomb Editor and ScriptingStudio; TombIDE.Core and Presentation; SoundTool as a whole; disposal in all four programs.

## 1. Project structure

```
no project reference:  DarkUI.WPF | TombLib.Data | TombLib.Rendering.Graphics | TombLib.Updates | TombLib.Workbench | TombLib.Scripting
TombLib.Compilers -> Data
TombLib -> Data
TombLib.Rendering -> TombLib, Rendering.Graphics
Rendering.Graphics.{DX11,OpenGL,Vulkan} -> Rendering.Graphics
TombLib.Icons, TombLib.Theming.Wpf -> DarkUI.WPF
TombLib.WPF -> DarkUI.WPF, Icons, Theming.Wpf, TombLib, Rendering, all three backends (!), Updates (!)
Workbench.Wpf.Hosting -> DarkUI.WPF, Icons, TombLib.WPF, Workbench
Workbench.Wpf -> Workbench.Wpf.Hosting, Theming.Wpf, TombLib
Scripting.{Iris,GameFlow,Lua,TRX} -> Scripting;  Scripting.Engines -> all four;  Scripting.Wpf -> Scripting, Theming.Wpf
TombEditor.Core -> Compilers, Rendering, Rendering.Graphics, TombLib, Workbench;  TombEditor -> Core + shared WPF
WadTool.Core -> Data, Workbench;  WadTool -> Core + shared WPF
SoundTool -> DarkUI.WPF, Icons, Updates, TombLib.WPF, TombLib, Workbench, Workbench.Wpf.Hosting
TombIDE.Core -> TombLib, LuaApiBuilder, Scripting;  Presentation -> Core
ScriptingStudio.Hosting (contract);  ScriptingStudio;  TombIDE (shell) on top
```

| Do | What | Why |
|---|---|---|
| Split | TombLib.WPF: viewport controls into an own project | finding 13 |
| Fill or remove | WadTool.Core | finding 16 |
| Move files | the sources of the three backends into their projects | finding 14 |
| Move projects | LuaApiBuilder, NgXmlBuilder, IconPipeline | finding 27 |
| Rename | Workbench.Wpf.Hosting, Workbench.Wpf, ScriptingStudio.Hosting | finding 15 |
| Merge | nothing. The four language libraries are small (1,200 to 9,000 lines), but each is one language and depends only on Scripting | |

Wrong directions: none between projects. TombLib.WPF -> backends and Updates is the only edge that costs something.

## 2. Ten common jobs

| Job | Tomb Editor | WadTool | SoundTool | TombIDE and Studio | Way to keep |
|---|---|---|---|---|---|
| Show a message | `UserDialogs`, `IMessageService`, `Editor.SendMessage` | `UserDialogs`, `IMessageService`, `INotificationService` | `IMessageService` | `IMessageBoxService` | `IMessageBoxService`; popups by one `INotificationService` (7, 23) |
| Open a dialog | static `DialogHost.Show(vm, owner)` | the same | the same | Presentation: injected `IDialogService`; Studio: some `window.ShowDialog()` | injected `IDialogService`; `DialogHost` is a fair adapter for the older code |
| Run a command | host around the old table | contributor | contributor | contributor; `RelayCommand` in pages | contributor with descriptors (9) |
| Save settings | `ISettings` | record + mapper + live `Configuration` | record + store | `IdeSettings` record; Studio `ISettings` | `ISettings` for many settings, one record with one shared store for few (11, 12) |
| Report an error | text and question | exception text | message only | `UnexpectedErrorReporter` | TombIDE's (6) |
| Log | NLog | NLog | NLog | NLog; Studio, Workbench: `ILogger<T>` | both are fine: libraries `ILogger<T>`, programs NLog. Write it into AGENTS.md. Field names differ (`logger`, `Logger`, `s_logger`) |
| Background work with progress and cancel | `OperationDialog` + `IProgressReporter`; three raw threads (`EditorActions.cs:3573`, `LevelAutoSave.cs:120`, `TombLauncher.cs:65`) | loads on the UI thread; `ExportInBackground` without cancel | on the UI thread (small files) | `async` + `IProgress<T>` + `CancellationToken` | TombIDE's for new code; the compilers keep `IProgressReporter`; no raw threads (3, 4) |
| Localize | `ILocalizationService` + literals | the same | the same | `Localizer`; Studio `ILocalizationService` | one per program, written down (19, 20) |
| Follow the document | `EditorEventRaised` and `IMessenger` | `IMessenger` | `PropertyChanged` of one view model | session objects with events, `IMessenger` for the shell | `IMessenger` with a message record (17) |
| Dispose a view model | the window calls `Dispose`/`Cleanup`; `MainWindow.xaml.cs:485-508` lists 20 panels by hand | `Dispose` on close | not needed | `IDisposable` by the owner | `IDisposable`. Every subscriber of `EditorEventRaised` in Tomb Editor that can close has an unsubscribe; I found no leak by search. Four names (`Dispose`, `Cleanup`, `Detach`, `OnClosed`) should be one. A new panel is easily forgotten in the list: let `DialogViewModel` and the panel host dispose |

## 3. From a click to the data

| Program | Action | Steps | Not missed by a new developer |
|---|---|---|---|
| Tomb Editor | Menu: add a light | 9 to 10: binding, host, runner, descriptor, contributor, `InteractiveCommandDescriptors`, `CommandObj`, lambda, `EditorActions`, `Editor`/undo, room | contributor to lambda (4 steps, finding 9) |
| Tomb Editor | Room flag in Room Options | 3: view model property, undo push, room + `RoomPropertiesChange` | none; good |
| Tomb Editor | Paint a texture | 4: mouse handler, tool switch, `FaceTexturing.ApplyTexture`, undo + face | none; the length of the mouse handlers is the difficulty, not the depth |
| WadTool | Delete an object | 6 to 7: binding, host, descriptor, `WadToolShell`, `WadContentService` with history, wad, message | none; `WadToolShell` takes 13 services and is the class to watch |
| WadTool | Change a slot | 5 to 6, the same path with a prompt | none |
| WadTool | Save | 5: host, shell, file service, writer, `WadDocumentState` | none |
| SoundTool | Delete a sound | 4 to 5: host, descriptor, `MainViewModel.DeleteSounds`, `Remove` with undo, collection | none; good |
| SoundTool | Edit a field | 2 to 3 | none |
| SoundTool | Save | 4: host, view model, `WriteArchive`, `WadSounds.SaveToXml` | none |
| TombIDE | Rename a level | 6: `LevelListViewModel.RenameCommand`, a `Func` set by the page, `LevelRenameFlow`, dialog, `LevelRenamer`, `ProjectDocumentWriter` | the `Func` property: give the list the flow directly |
| TombIDE | Build a level | 4 to 5: command, `BuildOutputViewModel` job, `BuildService`, editor in batch mode | none; clean progress and cancel |
| TombIDE | Change a setting | 2 to 3: view model, `IIdeSettingsStore.UpdateAsync(current => ...)` | none; the best of the four |

The agent (MCP) code is about 45,000 to 50,000 lines, more than a tenth of the product and about a third of the TombEditor project. It is regular and tested, but it is the largest single cost of upkeep. If features are frozen, freeze the agent commands too.

## 4. AGENTS.md and the plans

**AGENTS.md: mostly true.** To correct:
- It calls TombIDE the reference, but its UI section prescribes `ILocalizationService` and `GeometryIOSettingsWindow` from TombLib.WPF. TombIDE uses `Localizer`, `IDialogService` and `IMessageBoxService`. Name the way for each program.
- "Service locator only at existing boundaries": 96 uses in Tomb Editor show that the rule describes a wish.
- The reason given for the names of `ConfigurationBase` holds only for the import of old XML files now.
- Missing: a rule for interfaces (finding 8), no raw threads (finding 3), which logger where, which message box.
- `docs/wpf-apps.md:33` is **false**: it says that Tomb Editor, WadTool and SoundTool keep their options as XML in `Configs` beside the program. They write JSON into the user data folder and read the XML once.

**docs/work-plan.md: no longer the right list.** Its open lanes L39 to L53 are folder moves: high risk of conflicts, no gain for users.
- Keep: L42 (TombLib.WPF), L48 in the smaller form of finding 16, the formatter, the test sweep.
- Drop or do only when a file is touched anyway: L43 to L47, L49 to L53. L55 is done; most of L39 and C3 is.
- L45 names `EditorDialogs.cs`; the file is `EditorDialogCatalog.cs`.
- Add: findings 7, 8, 9, 11 and 12. They reduce debt; the moves do not.

**docs/open-work.md: the right list and accurate where I checked it.** Add findings 1 to 5 to its faults, or fix them now.

**The scout reports:** I found nothing wrong in them.

## Is this code base still in heavy debt?

No. Heavy debt would mean that a change in one place breaks another without a warning, that nothing can be tested, or that nobody can say where code belongs. None of the three holds: the projects have one direction, the rules are in Core projects, 277,000 lines of tests stand behind it.

It is medium because of Tomb Editor: `EditorActions`, `Editor`, the static command table and the old events are the old design with a new layer around it. That layer is well made, but a developer has to learn both. The other three programs are in good order.

If only three things are done after the release: one message box (7), delete the 29 interfaces (8), replace the command table (9). The remaining folder moves can wait for ever without harm.

The new code tends to add a layer rather than to replace one. For the time after this review: no new service, interface or store unless it deletes an old one.

## Not looked at

- The inside of single classes beyond the traced paths; other agents have the folders.
- Nothing was run. The X of the message box was proven from the style and the decompiled package, not on a screen.
- The empty `catch` blocks (about 50 by a text search) were counted, not judged one by one.
- Which strings are missing in the catalogs, XAML resources, shaders, installer, CI scripts, and Tools apart from their place.
- TombEditor.Core and TombIDE.Core interfaces were counted by script; I did not check each for being useful.
- "WadTool Save" and "SoundTool edit a field" in the click table were read in part only; their step counts are close, not exact.
