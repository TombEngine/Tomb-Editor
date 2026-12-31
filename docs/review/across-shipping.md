# across-shipping: errors a user can meet after the release

Commit 393577b4e. Read only; nothing built, no test run. The PowerShell of finding 2 was reproduced outside the repository, the native imports of finding 3 were read with objdump. All else is from reading the code.

## Verdict

- It can ship after five small fixes (findings 1 to 4 and 6). There is no blocker. The worst one: a failed room export ends Tomb Editor at once and takes the unsaved level with it.
- Merging to master starts the release workflow, so the two packaging findings (2 and 3) belong before the merge.
- Debt: light. The new parts (settings stores, migration, updater, close slot, TombIDE start, agent bridge, event subscriptions) are careful and log their failures.
- What is left sits in old code that the new code calls: the single-instance hand-over, `XmlUtils`, `ReadFromTxt`, bare threads in `EditorActions`.

## Findings

"TE" = TombEditor, "TL" = TombLib.

### 1. A failed room export ends Tomb Editor without a message
- Kind: error. Severity: serious. Proven by reading. When: before the merge.
- Where: TombEditor/EditorActions.cs:3573-3605 (`new Thread` without try/catch); TL/TombLib.Data/GeometryIO/Exporters/Assimp.cs:28-73, Obj.cs:20-24, Metasequoia.cs:16-20 (throw).
- Wrong: `RoomGeometryExporter.ExportRooms` catches its exceptions, `exporter.ExportToFile` does not. An exception on this thread is unhandled, so .NET ends the process. Unsaved work is lost.
- Failing input: export to a file that is read-only or open in another program, to a folder without write access, on a full disk; or as .dae/.gltf on a PC without the VC++ runtime (finding 3), where every such export fails. .dae is the default extension.
- Also: a `false` from `ExportToFile` shows nothing.
- Suggestion: do as WadTool does (`WadMeshFiles.ExportInBackground`): `Task.Run` with a catch that logs and calls `SendMessage(..., PopupType.Error)`. Delete `_proxy.obj/.mtl` in a `finally`.
- Risk: low. Effort: S.

### 2. Pack-Release.ps1 never finds the previous release
- Kind: error. Severity: serious. Proven (reproduced in pwsh 7.6 against a local server). When: before the merge.
- Where: Installer/Velopack/Pack-Release.ps1:79-96, 106-108, 121, 150, 167, 182, 194.
- Wrong: `Invoke-RestMethod` gives the JSON list as one object, so `Where-Object` tests the whole array at once. With two or more releases the test is false for all, so `$hasFeed` is always false.
- Effect from the second Velopack release on: no delta package (every update is the full download), the check "newer than the latest release" is skipped, and the notes always say it is the first release with the new installer.
- Suggestion: `@((Invoke-GitHub 'releases?per_page=100') | Where-Object {...})`; with the parentheses the reproduction found the release.
- Risk: low; it switches on the delta path, which has never run, so watch the first run. Effort: S.

### 3. The setup does not install the VC++ runtime that two native libraries need
- Kind: error. Severity: serious on a clean PC. Imports proven; the failure itself was not seen on a clean Windows. When: before the merge.
- Where: Installer/Velopack/Pack-Suite.ps1:378 (`--framework net10-x64-desktop`). `runtimes/win-x64/native/assimp.dll` imports MSVCP140, VCRUNTIME140 and VCRUNTIME140_1; `DirectXTexNetImpl.dll` imports these and VCOMP140. None is in the package.
- Failing input, without the redistributable: import or export of .dae/.fbx/.gltf in Tomb Editor and WadTool (TL/TombLib.Data/GeometryIO/AssimpRuntime.cs); a TEN compile with "Compress textures" (TL/TombLib.Compilers/LevelData/Compilers/TombEngine/Textures.cs, about line 220; off by default).
- Suggestion: `--framework net10-x64-desktop,vcredist143-x64` (vpk 1.2.161 knows the name).
- The old installer did not check it either. The portable zip still needs a line in the readme.
- Risk: low. Effort: S.

### 4. Tomb Editor does not start while TombIDE builds, and can then crash at start
- Kind: error. Severity: serious. Proven by reading. When: before the merge.
- Where: TombEditor/Program.cs:68, 118, 149-156. The right way: SoundTool/Program.cs:47-57, 75.
- Case a: a batch build (TombIDE, Re-build) started first and owns the mutex. A normal start sees "another copy", sends to a process without a window and ends. The user sees nothing.
- Case b: editor A runs, a batch build B runs (it holds a handle of the mutex and never waits), A is closed (it never releases the mutex), the editor is started again. `WaitOne` throws `AbandonedMutexException` outside any try and before the log exists, on every start until B ends.
- Suggestion: a batch run does not create the mutex; catch `AbandonedMutexException` as "owned"; release it at the end.
- Risk: low. Effort: S.

### 5. A file opened while the tool runs can vanish without a message
- Kind: error. Severity: serious for case a, else minor. Proven by reading. When: after; case a before the merge if agents are announced.
- Where: TL/TombLib/Utils/SingleInstanceManagement.cs (`Send`, `Catch`); TombEditor/Program.cs:149-152 (result of `Send` ignored); TombEditor/MainWindow.Shell.cs:86-91; SoundTool/Program.cs:59-66.
- Case a: `Send` takes the first other process of the same name. The agent relay (`TombEditor.exe --mcp-relay`) and a batch build have the same name and no window; the message goes to window 0 and `Send` answers true.
- Case b: the name is sent in the ANSI code page. A name outside it arrives as `?`. On a double-byte code page the length is wrong as well (characters counted, not bytes).
- Case c: a `.prj` is refused by the extension list, and `LEVEL.PRJ2` by the case-sensitive comparison in line 87. Not even the window comes forward.
- Suggestion: skip processes without a window, send UTF-16 with the byte length, compare without case, call `Bump` when `Send` answers false. Later: the instance gate of the Toolkit, which TombIDE uses.
- Risk: low. Effort: S (gate: M).

### 6. A damaged user.config stops Tomb Editor at every start
- Kind: error, inconsistent. Severity: serious but rare. Proven by reading. When: before the merge.
- Where: TombEditor/Program.cs:203. WadTool/Settings/WadToolSettingsMigration.cs:69-83 and SoundTool/Settings/SoundToolSettingsMigration.cs:86-99 catch exactly this.
- Wrong: `Properties.Settings.Default.RecentProjects` throws `ConfigurationErrorsException` for a damaged file (for example empty after a power loss). It is read on every start, also long after the import, before the log and the handlers exist.
- Suggestion: the same catch as in the other two, and read it only while the import is still to be done.
- Risk: none. Effort: S.

### 7. A sound catalog .txt that is in use breaks the level settings and the compile
- Kind: error. Severity: serious but rare. Proven by reading. When: after.
- Where: TL/TombLib.Data/Wad/WadSounds.cs:222-341 (`catch { return null; }`, `FileShare.None`); TL/TombLib.Data/LevelData/ReferenceSoundsCatalog.cs:49-51 (null counts as loaded); read without a null check in TL/TombLib.Data/LevelData/LevelSettings.cs:162 (`GlobalSoundMap`) and TombEditor/Features/Dialogs/LevelSettings/SoundCatalogRow.cs:48.
- Failing input: a level with a `sounds.txt` that any other program has open, even only for reading, when the level loads or the catalog is reloaded. `Sounds` is null, `LoadException` is null, the row says "loaded", and the level settings, the sound source window and the compile end in a NullReferenceException.
- The watcher does not help: its lock test opens the file with `FileShare.ReadWrite` (TombEditor/FileWatching/FileSystemWatcherManager.cs:452) and passes.
- Suggestion: open with `FileShare.ReadWrite` and let the exception out. `ReferencedSoundCatalog` and the .prj loader catch it already; `MainViewModel.TryLoad` of SoundTool (line 197) expects null, so check its callers.
- Risk: low. Effort: S.

### 8. Saving a level or a wad deletes the old file before the new one is in place
- Kind: error. Severity: serious but rare. Proven by reading. When: after (a one-line change, safe before).
- Where: TL/TombLib.Data/LevelData/IO/Prj2Writer.cs:49-50; TL/TombLib.Data/Wad/Wad2Writer.cs:39-40.
- Failing input: a virus scanner or OneDrive holds the new `.tmp`, or the process ends between the two calls. The level is gone, only `level.prj2.tmp` is left, and nothing tells the user about it.
- Suggestion: `File.Move(tempName, filename, overwrite: true)`. The bytes stay the same.
- With it: the `filter` parameter of the overload with a file name (line 30) is ignored and nobody passes it; remove it.
- Risk: none to low. Effort: S.

### 9. XML files of the user are written in place
- Kind: error. Severity: serious but rare. Proven by reading. When: after.
- Where: TL/TombLib.Data/Utils/XmlUtils.cs:65-69. Hit by it: the sound catalog of SoundTool (WadSounds.cs, `SaveToXml`), the .xml of a wad (Wad2Writer.cs:47), materials (LevelData/MaterialData.cs:130), geometry presets (TL/TombLib.WPF/Services/CustomGeometrySettingsPresetIOService.cs:41). The same fault: WadTool/Operations/WadAnimationFiles.cs:66-67 deletes the old .anim before it serializes the new one.
- Failing input: a full disk, a crash, or an exception of the serializer. The old catalog is cut off.
- Suggestion: serialize to memory in `WriteXmlFile`, then write through the `AtomicFiles` of the Toolkit. One change covers all callers but the .anim.
- Risk: low; the bytes stay the same. Effort: S.

### 10. A damaged file of geometry presets is replaced without a word
- Kind: error. Severity: minor. Proven by reading. When: after.
- Where: TL/TombLib.WPF/Services/CustomGeometrySettingsPresetIOService.cs:22-29, 33-47.
- Wrong: a file that cannot be read gives an empty list without a log line, and the next save writes that list over the file. A failed save is not logged either.
- Suggestion: log both; set the bad file aside, as `WadToolSettingsStore` does.
- Risk: none. Effort: S.

### 11. The clean-up of autosaves can delete the backups of another level
- Kind: error. Severity: minor (backups only). Proven by reading; the old editor did it too. When: after.
- Where: TombEditor.Core/AutoSave/AutoSaveBackups.cs:62-76; defaults in TombEditor.Core/Settings/GeneralSettings.cs:74-92 (date first, separator is a space, keep 10).
- Failing input, with the defaults: `cave.prj2` and `Old cave.prj2` in one folder. The pattern `* cave.backup.prj2` also matches the backups of `Old cave`, and the oldest beyond ten of both together are deleted.
- Suggestion: take only names whose rest parses with the date format (`DateTime.TryParseExact`).
- Risk: low. Effort: S.

### 12. The autosave reads the level while the user edits it
- Kind: error. Severity: minor. Proven by reading; the remark in the code says so. Not in open-work. When: after.
- Where: TombEditor/LevelAutoSave.cs:120-143; TombEditor.Core/AutoSave/AutoSaveBackups.cs:33-36.
- Wrong: an edit during the write can throw ("Autosave failed ... restart Tomb Editor" for a harmless race) or give a backup that does not load.
- Suggestion: serialize to a `MemoryStream` on the UI thread and write that stream on the worker. Measure the time on a large level first.
- Risk: low, but a short pause is possible. Effort: S.

### 13. Closing Tomb Editor during an autosave can end in a crash
- Kind: error. Severity: minor. Suspected: `Dispatcher.Invoke` after the end of the dispatcher throws `TaskCanceledException`; the time window is short and nobody saw it. When: after.
- Where: TombEditor/LevelAutoSave.cs:120-156.
- Wrong: the catch block calls `Announce` a second time, which throws again, now unhandled on a bare thread.
- Suggestion: `BeginInvoke` in `Announce`, and nothing after shutdown has started.
- Risk: none. Effort: S.

### 14. The log of a crash is deleted by the next start
- Kind: error. Severity: minor (it costs you the bug reports). Proven by reading. When: before the merge helps the testers; else after.
- Where: TL/TombLib/Utils/Logging.cs:48-58; the default 0 in GeneralSettings.cs:108-110, WadToolSettings.cs:41, SoundToolSettings.cs:49, TombIDE/TombIDE/Program.cs:141.
- Wrong: with 0 archives `DeleteOldFileOnStartup` removes the log. A user who starts the tool again before sending the log has nothing to send.
- Suggestion: a default of 3 in the four places.
- Suspected with it: a second copy of the same tool (WadTool always allows one; every TombIDE build starts Tomb Editor) deletes the log that the first copy still writes. Needs a look on Windows. A batch run should log to a file of its own.
- Risk: none. Effort: S.

### 15. Failures of background tasks are not logged in three tools
- Kind: inconsistent. Severity: minor. Proven by reading. When: after.
- Where: `TaskScheduler.UnobservedTaskException` is handled only in TombIDE/TombIDE/Program.cs:265. Results that nobody looks at: TombEditor/EditorActions.cs:2884 and 2911 (wads), 3145-3166 (replaced files; the undo step is closed as if all went well).
- Suggestion: the same handler (log only) in the other three; in the two loops call `loadingTask.GetAwaiter().GetResult()` after the wait.
- Most other tasks that nobody waits for catch and log inside; I followed those of Tomb Editor.
- Risk: none. Effort: S.

### 16. The window stays usable while wads load
- Kind: error. Severity: minor. Suspected: I did not check whether a caller blocks the commands. When: after.
- Where: TombEditor/EditorActions.cs:2884-2940 with TL/TombLib.WPF/Threading/DispatcherEvents.cs.
- Failing input: add several large wads and press Ctrl+O meanwhile. `AddWadsToLevel` then adds them to the level that is open at that moment.
- Suggestion: show the operation dialog, as "Open level" does.
- Risk: low. Effort: S to M.

### 17. Errors before the log exists have no message
- Kind: error. Severity: minor. Proven that no handler is there; the inputs are rare. When: after.
- Where: TombEditor/Program.cs:61-122; WadTool/Program.cs:47-76, and 85 (`TrCatalog.LoadCatalog` outside any try; a damaged catalog ends WadTool, while Tomb Editor shows a message); SoundTool/Program.cs:36-67 and 88-95; TombIDE/TombIDE/Program.cs:109-141 (`Directory.CreateDirectory` on a folder that refuses writing).
- Suggestion: one helper in TombLib.WPF around the body of `Main` that shows a message box and writes the exception to the log folder.
- Risk: low. Effort: S.

### 18. Two GameFlow builds at once mix their files
- Kind: inconsistent. Severity: minor. Proven by reading. When: after.
- Where: TL/TombLib.Scripting.GameFlowScript/Compilers/ScriptCompiler.cs:137-185. NG Center has `NgCenterGate` for the same case.
- Failing input: two TR2/TR3 projects built at the same time. Both copy to the same folder of the install and clear it, so a project can get the `tombpc.dat` of the other.
- Suggestion: use the same gate.
- Risk: low. Effort: S.

### 19. NG Center cannot be used when the Windows user name has an accent
- Kind: error. Severity: minor (NG Center is opt-in). Proven by reading. When: after.
- Where: TL/TombLib.Scripting.IrisScript/Compilers/NgCenterSetup.cs:41-50; the setup always installs below `%LocalAppData%`.
- Wrong: the message says to remove the symbols from the path, which the user cannot do there.
- Suggestion: the message names the way out: the portable version in a plain folder.
- Risk: none. Effort: S.

### 20. The heading of Changes.txt does not name this version
- Kind: remains. Severity: minor. Proven. When: before the merge.
- Where: Installer/Changes.txt:1 (`Version 2.0.3`); Directory.Build.props:29 (`2.1`); Installer/Velopack/Pack-Release.ps1:12, 156-159.
- Wrong: the script takes the section only when the heading names the version, so the written list of changes does not reach the release notes.
- Suggestion: write the 2.1 section. Risk: none. Effort: S.

### 21. A level opened by a relative path stays relative
- Kind: error. Severity: minor. Suspected: a file dialog must first change the current folder, which I could not try. When: after.
- Where: TombEditor/Program.cs:224-231 to `EditorActions.OpenLevel` (3725) and Prj2Loader.cs:176 (`LevelFilePath = thisPath`). TombIDE uses `Path.GetFullPath` (its Program.cs:350).
- Failing input: `TombEditor.exe level.prj2` from a console, then Save after the current folder changed: the level goes to the other folder.
- Suggestion: `Path.GetFullPath` in `GetStartFile`; the same in WadTool and SoundTool.
- Risk: none. Effort: S.

### 22. The guard of the package does not name NgCatalog.xml
- Kind: error (gap). Severity: none today, the file ships. Proven. When: after.
- Where: Installer/Velopack/Pack-Suite.ps1:129. Tomb Editor ends at start without this file (TombEditor/Program.cs:278).
- Suggestion: one more line in `$required`. Risk: none. Effort: S.

### 23. A setting describes the old place of the log
- Kind: remains. Severity: none. Proven. When: after.
- Where: TombEditor.Core/Settings/GeneralSettings.cs:106 says "in the folder of the program"; the log is in `%AppData%\TombEditor\TombEditor` (Logging.cs:95-96).
- Suggestion: change the text. Risk: none. Effort: S.

## Good

- **Package:** all that the programs load at run time is published (catalogs, languages, themes, assets, TIDE, native libraries, LuaLS); shaders are embedded. Finding 3 is the one gap.
- **Settings:** the stores of all tools write atomically, keep a damaged file and take over changes of a second copy. Migration is guarded and logged (but for finding 6).
- **Culture:** exporters write invariant numbers; `Logging` sets en-US for the process; the code before it parses nothing with the culture of the system.
- **async void:** six places; each catches, or ends in the handler of the dispatcher.
- **Events:** each class that subscribes to `EditorEventRaised` or a theme event also unsubscribes, or lives as long as the program.
- **Threads:** editor events from workers go through the synchronization context.
- **Current folder:** only debug output and finding 21.
- **TombIDE:** start, second copy, relaunch and exit are the model for the other three.
- **Updates:** updater, close slot, file associations and removal of the old install handle and log their failures.
- **Empty catches:** I opened the ones in Tomb Editor, WadTool and TombLib.Data that looked risky; besides findings 7 and 10 they roll back and rethrow, or give a sensible default.

## Not looked at

- Nothing ran on Windows: no installer, no update, no clean PC, no second copy.
- The published releases on GitHub (no access from this session).
- The compilers beyond file output and catches; the three rendering backends beyond a list of their catches; DarkUI beyond its static events.
- Fire-and-forget tasks of TombIDE and the script editor: read as a list, only some followed.
- Undisposed objects: files, streams, processes and watchers only; no graphics resources, no memory profile.
- `docs/work-plan.md` was searched for these topics, not read in full. I found nothing wrong in the scout reports, but did not check them entry by entry.
