# Every finding of the review

All 364 findings of the eleven reports, 84 of them fixed, 13 in part. Some appear in two reports. [README.md](README.md) sorts the ones that matter most;
the duplicates and the dead code of the four scouts are in their own lists there. Set the state here when an entry is done.

Severity: blocker, serious, minor, or cleanup when no user notices it. Effort: S small, M medium, L large, as the reviewer judged it.

## Whole suite: is it safe to ship

Details: [across-shipping.md](across-shipping.md)

| # | Finding | Severity | Effort | State |
|---|---|---|---|---|
| 1 | A failed room export ends Tomb Editor without a message | serious | S | **fixed** |
| 2 | Pack-Release.ps1 never finds the previous release | serious | S | **fixed** |
| 3 | The setup does not install the VC++ runtime that two native libraries need | serious | S | **fixed** |
| 4 | Tomb Editor does not start while TombIDE builds, and can then crash at start | serious | S | **fixed** |
| 5 | A file opened while the tool runs can vanish without a message | serious | S | **fixed** |
| 6 | A damaged user.config stops Tomb Editor at every start | serious | S | **fixed** |
| 7 | A sound catalog .txt that is in use breaks the level settings and the compile | serious | S | **fixed** |
| 8 | Saving a level or a wad deletes the old file before the new one is in place | serious | S | **fixed** |
| 9 | XML files of the user are written in place | serious | S | **fixed** |
| 10 | A damaged file of geometry presets is replaced without a word | minor | S | **fixed** |
| 11 | The clean-up of autosaves can delete the backups of another level | minor | S | **fixed** |
| 12 | The autosave reads the level while the user edits it | minor | S | open |
| 13 | Closing Tomb Editor during an autosave can end in a crash | minor | S | open |
| 14 | The log of a crash is deleted by the next start | minor | S | **fixed** |
| 15 | Failures of background tasks are not logged in three tools | minor | S | open |
| 16 | The window stays usable while wads load | minor | S to M | open |
| 17 | Errors before the log exists have no message | minor | S | open |
| 18 | Two GameFlow builds at once mix their files | minor | S | **fixed** |
| 19 | NG Center cannot be used when the Windows user name has an accent | minor | S | open |
| 20 | The heading of Changes.txt does not name this version | minor | S | open |
| 21 | A level opened by a relative path stays relative | minor | S | open |
| 22 | The guard of the package does not name NgCatalog.xml | cleanup | S | open |
| 23 | A setting describes the old place of the log | cleanup | S | open |

## Whole suite: structure

Details: [across-structure.md](across-structure.md)

| # | Finding | Severity | Effort | State |
|---|---|---|---|---|
| 1 | Closing a question with the X of its title bar counts as "yes, go on" | blocker | S | **fixed** |
| 2 | `ShowConfirmation` throws when its box is closed with the X, also inside the crash handler | serious | S | **fixed** |
| 3 | A failed room export ends Tomb Editor | serious | S | **fixed** |
| 4 | The backup is written from the live level on another thread | minor | S to M | open |
| 5 | Saving deletes the old project before it moves the new one in place | minor | S | **fixed** |
| 6 | Failed background tasks are noticed only in TombIDE; four programs report a crash in four ways | minor | S to M | open |
| 7 | Two message box libraries behind three APIs | minor | M to L | open |
| 8 | 29 interfaces with one implementation, one user and no test | cleanup | M | open |
| 9 | Tomb Editor wraps its old command table instead of replacing it | cleanup | L | open |
| 10 | Two paths to the same change, one for the user and one for agents | minor | L | open |
| 11 | Two JSON settings stores that are almost the same file | cleanup | M | **fixed** |
| 12 | A new WadTool setting needs about four edits | cleanup | M | open |
| 13 | TombLib.WPF brings all 3D backends and the updater to every program | cleanup | M | open |
| 14 | Three backend projects without a source file of their own | cleanup | S | open |
| 15 | Names that say the opposite | cleanup | M | open |
| 16 | WadTool.Core is a project of 717 lines, while code without UI stays in WadTool | cleanup | M | open |
| 17 | Old events beside the messenger | cleanup |  | open |
| 18 | The service locator grew past its "existing boundaries" | cleanup | M | open |
| 19 | Two localization APIs over one catalog | cleanup |  | open |
| 20 | English texts in code | cleanup |  | open |
| 21 | About 254 lines of COM code for a folder dialog that .NET has | cleanup | S | open |
| 22 | A canceled operation is logged and shown as an error | minor | S | open |
| 23 | Two contracts with the name INotificationService | cleanup | S to M | open |
| 24 | File dialogs inside view models | cleanup | S | open |
| 25 | `new RelayCommand` by hand in TombIDE.Presentation | cleanup |  | open |
| 26 | TombLib.WPF has two layouts at once | cleanup |  | open |
| 27 | Projects at the wrong level of the repository | cleanup | S | open |
| 28 | The WadTool debug menu loads a catalog path that no longer exists | cleanup |  | open |
| 29 | Documents that are no longer true | cleanup |  | open |

## Tomb Editor: windows and panels

Details: [tombeditor-views.md](tombeditor-views.md)

| # | Finding | Severity | Effort | State |
|---|---|---|---|---|
| 1 | The static mesh window sets the OCB to 0 | blocker | S | **fixed** |
| 2 | A click on a folder in the event set editor takes the event set away from the volume | serious | S | **fixed** |
| 3 | The event set editor hides the activators and the volume options when they are needed | serious | S | **fixed** |
| 4 | Undo of a room move in the depth bar moves the room by the wrong height | serious | S | **fixed** |
| 5 | Ctrl+drag in the 2D map leaves an undo step for a move that did not happen | minor | S | **fixed** |
| 6 | Changes that are stored in the level but do not mark it as changed | minor | S | **fixed** |
| 7 | Five object dialogs and the item properties panel make no undo step | minor | M | **fixed** |
| 8 | Cancel in the event set editor restores the wrong volume | minor | S | **fixed** |
| 9 | Closing a dialog by its X keeps the color that was tried out | minor | S | **fixed** |
| 10 | Null reference on imported geometry without a model | minor | S | **fixed** |
| 11 | The clipboard is written directly in nine places | minor | S | **fixed** |
| 12 | OK in the level settings while wads load drops them | minor | S | **fixed** |
| 13 | The flatten tool drops extra ceiling splits | minor | S | open |
| 14 | The texture map stops listening once it is unloaded | minor | S | open |
| 15 | Small wrong results | minor |  | open |
| 16 | The content browser is a view with an application inside | cleanup | L | open |
| 17 | The flyby timeline holds a property editor that nobody can see | cleanup | S | open |
| 18 | Three panels keep their logic in the view | cleanup | M | open |
| 19 | The trigger window computes its parameters in code-behind | cleanup | M | open |
| 20 | Dialogs whose view copies state by hand | cleanup | M | open |
| 21 | Each dialog asks for its own window placement | cleanup | M | open |
| 22 | The end of a dialog has six names | cleanup | M | open |
| 23 | English texts beside translated ones | cleanup | L | open |
| 24 | The toolbox lists its 21 tools three times | cleanup | M | open |
| 25 | The object brush reads 14 settings for every candidate | cleanup | M | open |
| 26 | "Apply to selected rooms" finds properties by their display name | minor | S | open |
| 27 | Dropping objects into the 3D view has two paths | cleanup | S | open |
| 28 | Lines that do nothing: `_ = ...WithKeysFor(this)` | cleanup | S | open |
| 29 | Focus on open is done in two ways | cleanup | S | open |
| 30 | View models are written in mixed styles | cleanup | M | open |
| 31 | Small duplicates | cleanup |  | open |
| 32 | Dead code | cleanup |  | open |
| 33 | Comments that tell the past, and odd names | cleanup |  | open |
| 34 | Four flags guard the event set editor against itself | cleanup | M | open |
| 35 | The 2D map redraws everything at each mouse move | minor | M | open |

## Tomb Editor: commands and undo

Details: [tombeditor-commands.md](tombeditor-commands.md)

| # | Finding | Severity | Effort | State |
|---|---|---|---|---|
| 1 | A room export that cannot write its file ends the whole editor | serious | S | **fixed** |
| 2 | Cut deletes what Copy refused | serious | S | **fixed** |
| 3 | The edit dialogs of camera, sink, sound source, memo, sprite and trigger make no undo step | serious | S to M | **fixed** |
| 4 | "Import rooms" changes the level without marking it unsaved and without undo | serious | M | **fixed** |
| 5 | Pasting or dropping rooms makes no undo step | minor | M | **fixed** |
| 6 | The "delete all" and "delete missing" commands, and Delete in the Search window, cannot be undone | minor | M | **fixed** |
| 7 | "Do you want to delete all lights in level?" deletes only the lights of the selected rooms | minor | S | **fixed** |
| 8 | Cancelling the colour picker of a light leaves an empty undo step and drops the redo list | minor | S | **fixed** |
| 9 | A failed background load is swallowed, and its undo step is recorded as if it had worked | minor | S | open |
| 10 | "Convert all textures to PNG" stops halfway without telling the views | minor | S | open |
| 11 | A second start with a `.prj` file does nothing | minor | S | open |
| 12 | "Unlock and continue?" unlocks but does not continue | minor | S | **fixed** |
| 13 | Undo of a new room has no redo and drops the redo list | minor | S to M | **fixed** |
| 14 | Realign and convert to quads push an empty undo step when nothing changes | minor | S | **fixed** |
| 15 | Two block-and-reset pairs are not safe against an exception | minor | S | open |
| 16 | A failed undo step warns and then also throws into the old command | minor | S | open |
| 17 | SetPortalOpacity marks the level as changed when nothing changed | minor | S | open |
| 18 | 29 `I...Services` interfaces with one implementation each | cleanup | M | open |
| 19 | Two ways to capture the state of the same object for undo | cleanup | M | open |
| 20 | `FaceTexturing.GetFaces` holds the same 40 lines five times | cleanup | S to M | open |
| 21 | The names "Legacy..." mark the only undo history the editor has | cleanup | M | open |
| 22 | The XML part of `HotkeySets` is used only by tests | cleanup | S to M | open |
| 23 | Dead members and parameters | cleanup | S | open |
| 24 | The rule that switches the game version for a wad is written twice | cleanup | M | open |
| 25 | The lists of what changed are built in three ways | cleanup | S | open |
| 26 | The two "set-flag" commands do not do the same | minor | S | open |
| 27 | The settings change is wrapped by hand in about 14 places | cleanup | S | open |
| 28 | Small rules that exist twice | cleanup | S | open |
| 29 | The contributor base repeats one chain six times, and the interactive table only forwards | cleanup | S | open |
| 30 | Seven or eight files for a group with one command | cleanup | S to M | open |
| 31 | The remarks of `TombEditorAgentRules` retell the command lists by hand | cleanup | S | open |
| 32 | Remarks that tell the past | cleanup | S | open |
| 33 | Fixed English texts beside translated ones | minor | M | open |
| 34 | `LegacyUndoTexts` holds a second copy of the English texts | cleanup | S | open |
| 35 | The layout code of the main window belongs in a class of its own | cleanup | M | open |
| 36 | `LevelSettingsSnapshot` is the hardest file to follow in the undo code | cleanup | M | open |
| 37 | Small slips | cleanup | S | open |

## Tomb Editor: core and renderers

Details: [core-and-rendering.md](core-and-rendering.md)

| # | Finding | Severity | Effort | State |
|---|---|---|---|---|
| 1 | The autosave clean-up deletes the backups of another level | serious | S | **fixed** |
| 2 | A lost graphics device ends all drawing until the program is restarted | serious | S | in part: the first step; the drawing still needs a restart |
| 3 | Any drawing failure turns on safe mode for good, and no option turns it off | minor | S | **fixed** |
| 4 | Smoothing next to a portal ignores the height of the other room | minor | S | open |
| 5 | "Grid walls in squares" writes nonsense heights when no selected wall touches a floor | minor | S | open |
| 6 | A change of the game version leaves the 3D view stale | minor | S | **fixed** |
| 7 | The low memory fallback works on Vulkan only | minor | S | open |
| 8 | DirectX 11 accepts graphics cards that its shaders cannot run on | minor | S | open |
| 9 | Vulkan: one memory allocation per mesh may pass the driver limit | minor | S | open |
| 10 | The graphics abstraction is larger than what the renderers use | cleanup | M | open |
| 11 | Resource bindings promise several slots, Vulkan binds one | cleanup | M | open |
| 12 | `RenderScene` is a struct with about 50 fields and a constructor of about 48 parameters | cleanup | M | open |
| 13 | The renderers unpack the scene into long parameter lists | cleanup | S | open |
| 14 | `WadObjectPreviewRenderer.cs` has 1626 lines and several jobs | cleanup | S | open |
| 15 | `EditorGeometryRenderer.cs` has 1241 lines and draws six unrelated things | cleanup | M | open |
| 16 | Manual optimization that costs readability and may cost speed | cleanup | S | open |
| 17 | Comments that explain the renderer by one that is gone | cleanup | S | open |
| 18 | Wrong statements in comments and in one error text | minor | S | open |
| 19 | The shader set-up for colored vertices is written out five times | cleanup | M | open |
| 20 | `GizmoRenderer` cannot grow, though it looks as if it could | cleanup | S | open |
| 21 | `TextRenderer` keeps a world projection that no program uses | cleanup | S | open |
| 22 | `EditorTool` compares without its grid size | cleanup | S | open |
| 23 | `EditorToolType` works by the order of its values | cleanup | S | open |
| 24 | `SectorTextures.cs`: hundreds of lines of nested switches and a default nobody uses | cleanup | M | open |
| 25 | `SectorRegionRaise.Apply` is one method of about 215 lines with a `goto` | cleanup | M | open |
| 26 | The loop over a region has five spellings | cleanup | S | open |
| 27 | Smaller remains in the OpenGL and Vulkan backends | cleanup | S | open |
| 28 | DirectX takes the first graphics card, Vulkan the fast one | minor | S | open |
| 29 | Two nullability and naming leftovers in `LevelRenderer` | cleanup | S | open |
| 30 | `CameraRequests` and `ShellCommands` only forward (keep them) |  |  | keep as it is |

## WadTool

Details: [wadtool.md](wadtool.md)

| # | Finding | Severity | Effort | State |
|---|---|---|---|---|
| 1 | OK in the skeleton editor drops every edit when the tree is unbalanced | serious | S | **fixed** |
| 2 | Undo in the animation editor can overwrite another animation | serious | S | **fixed** |
| 3 | The open State changes and Animation commands windows write old copies back | serious | M | **fixed** |
| 4 | A damaged reference project keeps WadTool from starting | serious | S | **fixed** |
| 5 | The search of the mesh editor selects nothing in a closed branch, and nothing is scrolled into view | serious | S | **fixed** |
| 6 | Conversion to Tomb Engine drops data and says nothing | serious | S to M | in part: the losses are named, not avoided |
| 7 | Convert to Tomb Engine replaces the open wad without asking about unsaved changes | minor | S | in part: a Tomb Engine wad can still be converted |
| 8 | The skeleton editor keeps two meshes per bone, and changes to one are lost | serious | M | **fixed** |
| 9 | A wad that changed on disk is overwritten without a question | serious | M | **fixed** |
| 10 | Static, sprite and skeleton editors close without asking | serious | M | **fixed** |
| 11 | The names with an exported offset are parsed in a second, unsafe way | minor | S | open |
| 12 | "Next frame" check of the animation editor reads old key frames | minor | S | open |
| 13 | Batch import exists twice, and the one of the window has no limit | minor | M | open |
| 14 | The animation import fails for `.ANIM` and for a file without key frames | minor | S | open |
| 15 | Rejected input leaves an empty undo step and an unsaved mark | minor | S | in part: "Insert (n) frames after current one" still says that the number must be greater than 1 |
| 16 | Replace animation commands reports a wrong number of animations | minor | S | **fixed** |
| 17 | Changing a command with a negative value to Play sound shows an exception | minor | S | open |
| 18 | Remap vertex marks the wad unsaved before the editor is accepted | minor | S | open |
| 19 | A damaged image shows the raw exception box in the mesh editor | minor | S | open |
| 20 | Replace all bones from file has no error handling of its own | minor | S | open |
| 21 | Export of an animation deletes the old file before it writes the new one | minor | S | **fixed** |
| 22 | Small wrong results in the editors, one line each | minor | S | in part: "Set to all" and "Set skin" of the skeleton editor, OK without an edit in the state changes window, and the reverse modes of the animation editor |
| 23 | Selection conversions leave out the skin mesh | minor | S | open |
| 24 | A save that failed is shown in a popup that goes away | minor | S | **fixed** |
| 25 | The animation editor is one large object over several files | cleanup | L | **fixed** |
| 26 | List rules of animations exist twice | cleanup | M | in part: a new frame rate rounds the end frame in the window otherwise than in the command |
| 27 | `WadToolShell` holds operations without any dialog | cleanup | S to M | open |
| 28 | The "Save As" latch | minor | S | open |
| 29 | `MainWindow` does the work of a view model | cleanup | M | open |
| 30 | The same checks for agent requests in five to seven classes | cleanup | S | open |
| 31 | Small copies inside the editors | cleanup | S | open |
| 32 | `AnimCommandEditor` is a WinForms control in WPF | cleanup | M | open |
| 33 | Messages inside operations | cleanup | S | open |
| 34 | Dead parameter and state for tests only | cleanup | S | open |
| 35 | Comments that tell the history | cleanup | S | open |

## SoundTool and the shared controls

Details: [soundtool-and-shared-ui.md](soundtool-and-shared-ui.md)

| # | Finding | Severity | Effort | State |
|---|---|---|---|---|
| 1 | NumericUpDown rounds a value that nobody edited | serious | S | **fixed** |
| 2 | A second start loses the file while an agent relay runs, or when the path has certain characters | serious | S | **fixed** |
| 3 | Saving a sound catalog can destroy the only copy | serious | S | **fixed** |
| 4 | Custom geometry presets vanish without a word | serious | S | **fixed** |
| 5 | WadTreeView edits wads that should be read only | minor | S | open |
| 6 | Undo overwrites a sound in a catalog with duplicate ids | minor | S | open |
| 7 | A sound file that cannot be read opens silently as nothing | minor | S | in part: only .txt catalogs |
| 8 | The sample folders are searched again on every keystroke | minor | S | open |
| 9 | Stop does not stop a rewound sound | minor | S | open |
| 10 | The window place is forgotten on a monitor left of or above the main one | minor | S | **fixed** |
| 11 | Unpack MAIN.SFX overwrites samples without asking | minor | S | open |
| 12 | A Yes/No box closed without an answer may throw | minor |  | **fixed** |
| 13 | Two message boxes in one suite | cleanup | M | open |
| 14 | The settings store exists twice | cleanup | M | **fixed** |
| 15 | Four own ways to write a file safely | cleanup | S | in part: `SuiteThemeFile` keeps its own |
| 16 | BrowseFolderDialog: 254 lines of COM for a class that .NET has | cleanup | S | open |
| 17 | MainViewModel of SoundTool has several jobs | cleanup | M | open |
| 18 | One sound, five mappings | cleanup | S | open |
| 19 | View models that hold views | cleanup | S to M | open |
| 20 | WadTreeView is a control with everything in code-behind | cleanup | M | open |
| 21 | `WithKeysFor` changes the object it is called on | cleanup | S | open |
| 22 | Shared code that one program uses | cleanup | M | open |
| 23 | ControlChrome can fade, and nothing fades | cleanup | S | open |
| 24 | Tools for tests live in the shipped library | cleanup | S | open |
| 25 | Two owners of every size | cleanup | S to M | open |
| 26 | ThemeManager is built for several dictionaries and has two events | cleanup | S | open |
| 27 | ResourceLease and CompositeLease without a user | cleanup | S | open |
| 28 | Dead code not in the scout lists | cleanup | S | in part: `SaveTo` and the unused color aliases are left |
| 29 | RenderingPanel.Compatibility keeps the shape of a WinForms control | cleanup | S | open |
| 30 | Own RelayCommand and Levenshtein in DarkUI | cleanup | S | open |
| 31 | Two watermark mechanisms | cleanup | S to M | open |
| 32 | IconPipeline is half a finished migration | cleanup | S | open |
| 33 | Comments that tell a past | cleanup | S | open |
| 34 | English texts in code beside a full translation catalog | minor | M | open |
| 35 | Loggers have four names | cleanup | S | open |
| 36 | Small things in SoundTool's XAML | cleanup | S | open |
| 37 | Geometry settings are listed four times by hand | cleanup | S | open |
| 38 | DebouncedFolderWatcher beside Nickelony.Toolkit.FileWatching | cleanup | M | open |

## TombLib.Data

Details: [tomblib-data.md](tomblib-data.md)

| # | Finding | Severity | Effort | State |
|---|---|---|---|---|
| 1 | A long object name or event set name stops the level from being saved | serious | S | **fixed** |
| 2 | A damaged part of a level or wad is skipped without a word, and the next save makes the loss final | serious | S to M | **fixed** |
| 3 | A sound catalog in .txt format that cannot be read leads to a crash later | serious | S | **fixed** |
| 4 | Paste does nothing when one trigger target is gone | minor | S | **fixed** |
| 5 | A trigger target that is not in the copied rooms is written as object 0 | minor | S | **fixed** |
| 6 | XML files are written straight over the old file | minor | S | **fixed** |
| 7 | Level and wad save each have their own "temp file, delete, move" | minor | S | **fixed** |
| 8 | `PathC.TryFindFile` joins paths with `Union` (scout bug: CONFIRMED) | minor | S | **fixed** |
| 9 | Metasequoia export turns the brightest vertices black | minor | S | open |
| 10 | Room export mixes up two textures with the same file name | minor | S | open |
| 11 | The TombEngine converter skips the stopwatch and overwrites files | minor | S to M | in part: the stopwatch is added, files are still overwritten |
| 12 | 3D import: wrong texture or an unclear error for some files | minor | M | in part: the strongest bones are kept |
| 13 | A Lua text value or name can break the property script of the level | minor | S | open |
| 14 | NG: a room number is written and read with two different counts | minor | S | open |
| 15 | NG: the list "all extra NG strings" shows only two strings | minor | S | open |
| 16 | WadTool: "first free static slot" returns an occupied slot | minor | S | **fixed** |
| 17 | The function list of the event editor can lose functions of a script | minor | S | open |
| 18 | Decrypting a TRNG level writes next to the user's file | minor | S | open |
| 19 | Negative numbers in the level file can get a wrong size | minor | S | open |
| 20 | Old levels with mist and reflection get reflection instead of mist | minor | S | **fixed** |
| 21 | Extra textures with an upper-case ending cannot be loaded | minor | S | open |
| 22 | The hand-written SIMD in `ImageC` replaces what the runtime does | cleanup | S to M | open |
| 23 | Dialog types and unused reporters in the data library | cleanup | M | open |
| 24 | `LevelSettings` does six jobs | cleanup | M to L | open |
| 25 | TRNG plugin files are read again for every question | minor | S | open |
| 26 | `TrCatalog`: the same lookup fourteen times, and a fallback that cannot work | cleanup | M | open |
| 27 | `LevelData/Level.cs`: "keep the loaded resource" four times | cleanup | S | open |
| 28 | Mesh and room exporters repeat code and are slow | minor | M | open |
| 29 | `PrjLoader` keeps the texture offset in static fields | cleanup | S | open |
| 30 | Two ways to make a relative path | cleanup | S | open |
| 31 | Small own helpers that .NET has | cleanup | S | open |
| 32 | `SaveToPrj2` ignores its filter, `MaterialData.SaveToXml` has no caller | cleanup | S | open |
| 33 | The sound file next to a wad fails without a trace | minor | S | open |
| 34 | Checksum and sample conversion live in the data library | cleanup | S to M | open |
| 35 | Very large wads cannot be saved | minor | S | open |
| 36 | An event node with fewer parameters than before loses its chain | minor | S | open |
| 37 | Paste of rooms at the limit of 1024 rooms can leave rooms behind | minor | S | open |
| 38 | Imported geometry is compared by name instead of by file | minor | S | open |
| 39 | The list of sound names builds the whole sound map again for every row | minor | S | open |

## Level compilers

Details: [compilers.md](compilers.md)

| # | Finding | Severity | Effort | State |
|---|---|---|---|---|
| 1 | The size of the room geometry is cut to 16 bits | serious | S | **fixed** |
| 2 | A cancelled classic compile can be reported as a success | serious | S | **fixed** |
| 3 | Texture areas with equal pixels but another shape are merged | serious | S | **fixed** |
| 4 | Counts of dispatches and animation commands include entries that are left out | serious | S | **fixed** |
| 5 | Every TombEngine compile warns that the engine is too old | minor | S | open |
| 6 | Large TombEngine levels stop at 65,535 trigger words although the format allows more | minor | S | open |
| 7 | Floor data over the classic limit: silent wrap or a message nobody understands | minor | S | open |
| 8 | Other limits end in a bare overflow message | minor | M | open |
| 9 | A room with more than 65,536 vertices only gets a warning | minor | S | open |
| 10 | The new level file does not replace the old one in one step | minor | S | **fixed** |
| 11 | Objects in several wads: the last Lua properties win, the editor shows the first | minor | S | open |
| 12 | A TRX sound with 16 or more samples breaks the sound block | minor | S | open |
| 13 | A custom bump map never loads in the TombEngine compiler | minor | S | **fixed** |
| 14 | A merged static without normals ends the compile with an index error | minor | S | open |
| 15 | Pictures larger than a page are placed cut, without a message | minor | S | open |
| 16 | Cancel reacts slowly | minor | S | open |
| 17 | Triggers on AI objects may point to the wrong object | minor | S | open |
| 18 | The version of TRNG is read without care | minor | S | open |
| 19 | Smaller silent limits | minor | S | open |
| 20 | The pathfinding of TombEngine has no guard against looping portals | minor | S | open |
| 21 | The compilers are hard to follow where they were not split | cleanup | L | in part: the rooms of both; the texture managers were split before |
| 22 | What is left in TombLib/TombLib | cleanup | M | open |
| 23 | SingleInstanceManagement is an old part with a Toolkit alternative already in use | minor | M | open |
| 24 | The log always says that the Git revision is missing | cleanup | S | open |
| 25 | Debug output in the released compiler | cleanup | S | in part: debug builds still write `Portals.txt` |
| 26 | Animated textures of TombEngine are deduplicated into a local variable | cleanup | S | open |
| 27 | The copied "UVRotate hack" does nothing in TombEngine | cleanup | S | open |
| 28 | The grid of TombEngine's texture lookup does not pay for itself | cleanup | M | open |
| 29 | Lookups by position in dictionaries | cleanup | S | open |
| 30 | The quick check for similar textures never filters by the center | cleanup | S | open |
| 31 | Two channels are swapped in the dithering | minor | S | open |
| 32 | The warning about lights counts lights that are left out | minor | S | open |
| 33 | Fields and methods that nobody reads | cleanup | S | open |
| 34 | `SetEffects` tests the wrong field | cleanup | S | **fixed** |
| 35 | Comments that are wrong or not in English | cleanup | S | open |
| 36 | The material file of a texture is read twice, and only one place names a broken file | minor | S | open |
| 37 | The generator of the Lua API writes everything twice | cleanup | S | open |
| 38 | One-property interfaces in LuaApiBuilder | cleanup | S | open |
| 39 | The TRNG text files exist twice | cleanup | S | open |

## TombIDE

Details: [tombide.md](tombide.md)

| # | Finding | Severity | Effort | State |
|---|---|---|---|---|
| 1 | A level row stays on "Building" when the list is read again during its build | minor | S | **fixed** |
| 2 | New Project copies a folder into itself when the script folder is inside the default one | minor | S | open |
| 3 | Every operation of Core exists twice: with a `Project` and with a `Func<Project>` | cleanup | M | open |
| 4 | A download source for engines that never exists | cleanup | M | open |
| 5 | The restart of the application is never used | cleanup | S | open |
| 6 | Placeholders from the time when pages had no content yet | cleanup | S | open |
| 7 | The view models are written by hand; the rest of the suite uses the generators | cleanup | L | open |
| 8 | ShellViewModel and ProjectSessionViewModel do too much | cleanup | L | open |
| 9 | A canceled import does not say what it already changed | minor | S | open |
| 10 | "Open this, and tell the user when it fails" is written about twenty times | cleanup | S | open |
| 11 | The Levels list and the Plugins list have the same reload algorithm twice | cleanup | M | open |
| 12 | The agent commands repeat one block for every change | cleanup | S | open |
| 13 | ImageSlotViewModel has near copies of its own flows | cleanup | M | open |
| 14 | A failed delete of a level leaves a level without a folder in the list | minor | S | open |
| 15 | Reading the engine packages works on the UI thread | minor | S | open |
| 16 | The Details pane reads the resources of a level that nobody looks at | minor | S | open |
| 17 | Hooks that nobody sets from outside | cleanup | S | open |
| 18 | Interfaces with one class and no test double | cleanup | M | open |
| 19 | LevelResources has an old read that only tests call | cleanup | S | open |
| 20 | The size of a file is written in three ways | minor | S | open |
| 21 | "Which projects are open" is worked out four times, and compared with case | cleanup | S | open |
| 22 | `RefuseWhileBusy()` is wrapped again in about nine classes | cleanup | S | open |
| 23 | File names of the program are repeated and compared in different ways | cleanup | S | open |
| 24 | Writing the .trlvl file may fail in three places and not in the fourth | minor | S | **fixed** (the file is not written any more) |
| 25 | Small remains | cleanup | S | open |
| 26 | The bags of services are handed to pages that need two of them | cleanup | M | open |
| 27 | Closing several projects can stop half way | minor | M | open |
| 28 | A failure while a project opens or closes may leave its lock or its studio | minor | S | open |
| 29 | A level file whose name looks like a date counts as a backup | minor | S | open |
| 30 | An engine update that the system ends in the middle leaves no hint | minor | M | open |

## Scripting Studio and workbench

Details: [studio-and-workbench.md](studio-and-workbench.md)

| # | Finding | Severity | Effort | State |
|---|---|---|---|---|
| 1 | Two GameFlow builds share one compiler folder with no turn | serious | S to M | **fixed** |
| 2 | The active layout is shared by all open projects, so a named layout can be overwritten | serious | S | **fixed** |
| 3 | A setting changed in one open project does not reach the others | minor | S | open |
| 4 | The studio of a closed project stays in memory (the scout's suspicion is right) | minor | S | open |
| 5 | The limit on watcher restarts never trips, in a class that hand-makes what the Toolkit has | minor | S | open |
| 6 | A build can stay "Running" after it was cancelled | minor | S | open |
| 7 | Small lifetime and answer slips | minor | S | open |
| 8 | Removing the problems of a language server is quadratic | minor | S | open |
| 9 | An in-process script build that was superseded may still write its output | minor | S | open |
| 10 | One question per restored draft whose file changed | minor | M | open |
| 11 | Two ways to store key bindings | minor | M | open |
| 12 | `DocumentSession` is too large | cleanup | L | open |
| 13 | Core code of the studio uses `Features`, which AGENTS.md forbids | cleanup | M | open |
| 14 | A studio that "stands alone" exists only for tests | cleanup | M | open |
| 15 | `SettingsService` says the same thing in several write methods | cleanup | S | open |
| 16 | `prepareWrite` is never used by the product, and its comment is untrue | cleanup | S | open |
| 17 | Delays by hand beside `DispatcherDebouncer` | cleanup | S | open |
| 18 | Agent file code says the same things twice | cleanup | S | open |
| 19 | Interfaces with one class and no test double | cleanup | S | open |
| 20 | Inline values without a debugger | cleanup | S | open |
| 21 | Two parts that belong in the packages | cleanup | L | open |
| 22 | English reasons in a translated program | minor | M | open |
| 23 | `NewFileService` knows the comment sign of each language | cleanup | S | open |
| 24 | The size of the options window has its own hand-made file | cleanup | S | open |
| 25 | Two message box services | cleanup | M | open |
| 26 | Dead entry points of the GameFlow compiler | cleanup | S | open |
| 27 | Hooks and counters for tests in product classes | cleanup | S | open |
| 28 | Comments that tell what WinForms did | cleanup | S | open |
| 29 | Comments that are wrong | cleanup | S | open |
