# Speed and memory: TombIDE, Scripting Studio, script libraries, DarkUI, shared WPF controls

Read in the code on 2026-12-23, nothing was built or measured. **Every time and size is an estimate and can be off by two or three times. Measure before
you start and before you tell anybody a number** (see [the plan](../speed-and-memory.md)). The code has moved since, so look up a place by its name when the line is wrong.

In short: most of the new studio code is already careful (waits for a typing pause, works on pool threads, shows only visible rows).
The large gains are in a few places where far more is done than is needed. Sorted by the time that users really save.

## Speed

### 1. Selecting a level in TombIDE loads all its wads, textures and models, only to list their names
- **User**: clicks a level in the Level Manager; also imports a project or a level, or scans the levels folder.
- **Where**: `TombLib/TombLib.Data/LevelData/IO/Prj2Loader.cs:82-83` (`LoadFromPrj2OnlySettings` passes `new Settings()`, where nothing is ignored) and
  `:774-797` (loads wads, sound catalogs, textures and imported geometry). Callers: `TombIDE/TombIDE.Core/LevelManager/LevelResources.cs:59`
  (from `LevelDetailsViewModel.OnSelectionChanged`) and `Prj2GameSettings.cs:118` (`NeedsUpdate`, `ListLostFiles`).
- **Why slow**: the callers need paths only. The comment in `Prj2GameSettings` says "the settings alone are quick to read ... textures of a large level
  are not loaded", but they are. `SetPath` of a wad, texture and catalog reads the file; textures also get a palette; geometry is imported one by one.
  On a click it also runs when the Resources tab is hidden, and a load that is out of date is not stopped: ten quick clicks run ten loads at once.
- **How often**: every selection of another level; once per `.prj2` that is checked in an import or a scan (one after the other).
- **Now (guess)**: 1 to 10 s of work on all cores for a level with 100 MB of wads, big textures and models; a project import with 20 levels: 0.5 to 2 min.
  On a click it runs in the background, so the window stays usable, but the list of resources comes late and the computer is busy.
- **After (guess)**: 5 to 50 ms, which is the read of the settings part of the file. **50x to 200x.**
- **Change**: a "paths only" setting for the loader that sets the path (and `ImportedGeometry.Info`) and does not read the file. The existing `Ignore...`
  flags are not enough: with them the path itself stays empty. Also skip the read while the Resources tab is hidden. **Small to medium.**
- **Risk**: low. The callers read paths, the game version and whether files exist. `LoadFromPrj2OnlySettings` is also used by tests, so make a new method.
  Do *not* use it for the full load in `Prj2GameSettings.Update`, which writes the file: a loaded picture sets the size of the footstep and bump grids
  (`ResizeGridsToImage`), and these are saved. Held by `LevelResourcesTests`, `ProjectImportTests`, `Prj2GoldenTests`.
- **Benchmark**: a level with `TombEngine.wad2`, 4 large textures and a sound catalog; time and allocated bytes of `LevelResources.ListAsync`, old and new.
- **Confidence**: certain that the files are loaded (read in the code); the time is a guess.

### 2. A new project and an engine update write every file to the disk and wait for it, one file after the other
- **User**: creates a project, updates the engine, installs a plugin.
- **Where**: IDEKit `Toolkit/Nickelony.Toolkit.ArchiveExtraction/ArchiveExtractor.cs:111-137, 267-293`, which writes each file with
  `AtomicFileWriter` (`AtomicFiles/AtomicFileWriter.cs:548-583`): temporary file, `Flush(flushToDisk: true)`, rename. Used through
  `TombIDE/TombIDE.Core/Extraction/ToolkitArchiveExtractor.cs`, `ProjectSetup/ProjectCreator.cs:244-256`, `EngineUpdate/EngineUpdateService.cs`.
- **Why slow**: the wait for the disk costs about 1 to 10 ms for each file on an SSD and 10 to 30 ms on a hard disk, however small the file is. A new
  TEN project is about 1,640 files (`Sounds/TEN.zip` alone has 1,337), TR4/TRNG about 550, TR1 about 400. Unpacking also uses one core only.
- **Now (guess)**: TEN 3 to 20 s on an SSD, 20 to 60 s on a hard disk. **After (guess)**: 1 to 3 s. **3x to 10x, many seconds.**
- **Change**: for a folder that is new, write the files without the wait per file, and wait once for all of them at the end (or write 4 to 8 files at
  the same time). A failed creation is undone as a whole anyway. An update has its backup folder, but there I would only write in parallel and keep the
  wait. This needs an option in the package, or an extractor of our own behind `IArchiveExtractor`. **Medium.**
- **Risk**: same bytes and same file times. A later archive may replace a file of an earlier one, so the order must stay for equal paths. The progress
  must still go up evenly. After a power cut in the middle of a creation a file can be empty: that is why the wait at the end stays.
  A `ZipArchive` may not be read by two threads at once: each worker needs its own. Held by `ArchiveExtractionTests`, `ProjectCreationTests`,
  `EngineUpdateServiceTests`.
- **Benchmark**: unpack `Sounds/TEN.zip` and `TEN External DLLs.zip` into an empty folder: as now, without the wait, with 4 and 8 workers. The disk here
  is not a user's disk, so the count of files and waits says more than the milliseconds.
- **Confidence**: certain about the wait per file and the counts (counted from the archives); the time depends on the disk.

### 3. "Publish" compresses the whole game on one core
- **User**: builds the release zip of a finished game.
- **Where**: `TombIDE/TombIDE.Core/Publish/PublishService.cs:106-142` (`CreateEntryFromFile`, `CompressionLevel.Optimal`, one after the other).
- **Now (guess)**: 500 MB to 1 GB of levels and audio at 30 to 60 MB/s = 10 to 30 s. **After**: 3 to 8 s on 4 to 8 cores. **3x to 5x.**
- **Change**: compress several files at the same time and write them into the zip in the planned order. `ZipArchive` cannot take data that is already
  compressed, so a small zip writer is needed (local header, data, central directory, CRC). Bound what waits in memory, for example 256 MB, and stream
  very large files as now. **Medium.**
- **Risk**: order, names, times and contents of the entries must stay. The same deflate gives the same data, but the header bytes of an own writer can
  differ, so the zip may not be equal byte for byte. Zip64 must work above 4 GB. Held by `PublishServiceTests`, `PublishArchivePathTests`.
- **Benchmark**: 250 MB of mixed level-like and WAV-like files in memory streams; one thread against 4 and 8.
- **Confidence**: certain that it is one core; the factor is a guess. Ready formats (MP3, OGG) could also be stored without compression, but that is
  another output, see the end.

### 4. "Type First Available ID" gets out of hand in a large script
- **User**: asks for the next free ID (TRNG scripts). The same code runs when a plugin entry is added.
- **Where**: `TombLib/TombLib.Scripting.IrisScript/Services/IrisScriptIndexService.cs:82-88, 204-223` and `IrisScriptCommandService.cs:293-325, 528-543`.
  Callers: `TombIDE/TombIDE.ScriptingStudio/Languages/IrisScript/IrisScriptCommands.cs:71` (**on the UI thread**), `IrisScriptScriptWriter.cs:79`.
- **Why slow**: three loops in each other. The list of taken IDs is lazy, so `while (list.Contains(next)) next++` reads the section again for each ID.
  For each line it walks back to the section header, although only `Level`, `Cut` and `FMV` need the section. Each step makes a new string.
- **Now (guess)**: 100 taken IDs in 400 lines: about 4 million strings, 0.2 s. 500 IDs in 1,500 lines: about 300 million, 10 to 30 s with a frozen
  window. Worst in one large `[Options]` section and in include files without sections.
- **After**: one pass, under 5 ms. **100x and more in large scripts; nothing to feel in small ones.**
- **Change**: put the taken IDs into a `HashSet<int>` once, and ask for the section name only for the three commands that need it. **Small.**
- **Risk**: the answer is one number. Careful with a file that has no section, and with a command that goes over several lines.
  Held by `IrisScriptIndexServiceTests`, `IrisScriptScriptWriterTests`.
- **Benchmark**: made-up `[Options]` with 100, 300, 500 `TriggerGroup=` lines and comments between; time, bytes, and equal answers for both versions.
- **Confidence**: certain about the loops; time is a guess.

### 5. Trees do the stripes of all rows again for each row that appears
- **User**: opens "Moveables" or "Statics" in WadTool, or changes a wad while such a group is open; opens a group in the mesh editor; the event set
  tree and the function list of Tomb Editor.
- **Where**: `DarkUI/DarkUI.WPF/CustomControls/AlternatingTreeViewItem.cs:9-20` and `Extensions/AlternationExtensions.cs:13-34`.
- **Why slow**: each row runs `SetAlternationIndexRecursively` over the **whole** tree on `Loaded`, `Expanded` and `Collapsed`: 1,000 rows make 1 million
  visits, each with a call by reflection and two new objects (about 60 MB of garbage). These trees also make all their rows at once: `WadTreeView.xaml:96`,
  `MeshEditorWindow.xaml:95`, `EventSetEditorWindow.xaml:80` and `FunctionListWindow.xaml:76` do not set `IsVirtualizing`, and a WPF tree has it off.
- **How often**: each wad change message makes the rows of the wad tree again (`WadTool/MainWindow.xaml.cs:263-300`), and builds its content twice: the setter
  of `Wad` calls `UpdateContent()`, and the next line does so again.
- **Now (guess)**: 1,000 open rows: 0.3 to 1 s for the stripes, plus 0.3 to 1 s to make the rows. 200 rows: about 20 ms for the stripes.
- **After**: a few ms for the stripes (one pass). With virtualization also under 50 ms for the rows. **10x or more on large wads.**
- **Change**: step 1: rows only ask for a pass; one pass per tree runs once the layout is done; call the setter through a delegate, not by reflection
  (**small**). Step 2: virtualize the wad and mesh trees (**medium**), because scroll-to-node, Shift+click and the stripes use the rows that exist.
- **Risk**: same colors after step 1; the pass must run before the frame is drawn, or the stripes flicker. Held by `TreeViewItemStateTests`,
  `DisabledListStripeTests`, `WadTreeViewTests`. No test counts the passes: add one.
- **Benchmark**: needs WPF, so not measurable here. Count the visits for 100, 500, 1,000 rows (a small model of the loop).
- **Confidence**: certain about the quadratic work; time is a guess.

### 6. "Go to symbol in workspace" reads all scripts again for every typed query
- **User**: types in the palette (`#` or Ctrl+T) in a TR4/TRNG, GameFlow or TRX project. TEN projects use the language server and are not touched.
- **Where**: `TombIDE/TombIDE.ScriptingStudio/Features/Palette/StudioPaletteModes.cs:130-152`: a **new** `OutlineWorkspaceSymbolProvider` per call, so its
  cache (`OutlineWorkspaceSymbolProvider.cs:30`) is always empty. Called for each query by IDEKit `WorkspaceSymbolQuickPickProvider.cs:100-110` (after 200 ms).
- **Why slow**: each query goes through the folder, reads, decodes and parses every file. The provider also reads a closed file *before* it asks its
  cache, so even a cache that lives would save only the parse.
- **Now (guess)**: 200 KB of scripts: 20 to 50 ms; 2 MB in many files: 0.3 to 1 s per pause in typing. **After**: 1 to 10 ms. **10x to 50x.**
- **Change**: keep one provider per binding and compare time and length of a closed file before it is read. **Small.** It also ends memory leak M2.
- **Risk**: old symbols if a file changes and keeps time and length; a binding that is made again must get a new provider. The order of the results is the
  order of the folder, unchanged. Held by `PaletteModesTests.AIrisScriptWorkspace_GetsItsSymbolsFromTheOutline_...`.
- **Benchmark**: 100 files of 20 KB, five queries one after the other; time and bytes per query, old and new.
- **Confidence**: certain about the missing cache; time is a guess.

### 7. The outline counts the lines from the top for each symbol
- **User**: types in a long script while the Outline is open (400 ms after the last key, on the UI thread).
- **Where**: `TombIDE/TombIDE.ScriptingStudio/Features/Outline/OutlineViewModel.cs:347` (the static `TextLineMap.GetPositionRange(text, place)`).
- **Now (guess)**: 5,000 lines and 1,000 symbols: 20 ms; 20,000 lines and 5,000 symbols: 0.5 s, felt as a hang. **After**: under 2 ms.
- **Change**: make one `TextLineMap` per refresh, or use the one of the snapshot (`DocumentSymbolSnapshot.LineMap`). **Small.**
- **Risk**: a symbol that ends between CR and LF is placed a little differently by the two methods; compare both. Held by `OutlineTests`.
- **Benchmark**: made-up text, 1,000 to 20,000 lines; both methods, equal positions.
- **Confidence**: certain about the quadratic work; matters only for very long files.

## Memory
"Garbage" is memory that is free again soon but makes the collector work.

### M1. Level resources (the same place as speed 1)
- **What**: each click on a level holds all its wads, decoded textures and models for a moment. A 4096 x 4096 texture is 64 MB, a big wad 100 to 300 MB.
  Clicks that follow quickly add up, because old loads run on: several levels can be in memory at once.
- **Size (guess)**: 200 MB to over 1 GB of peak, for a list of some file names. An import does it once per level, one after the other.
- **Cost**: a jump in memory that .NET gives back late, and long collector pauses, in a program that shows a list.
- **Cure**: as speed 1; nothing is read, so nothing is held. **Kind**: peak. **Confidence**: certain that the files are loaded; the sizes are a guess.

### M2. Each query in "Go to symbol in workspace" keeps a copy of all scripts until the project closes
- **Where**: `StudioPaletteModes.cs:60, 146`: each new provider goes into `_outlineProviders`. Nothing reads that list and nothing clears it.
- **Size**: the text of every script (2 bytes per letter) plus the symbols, per query. Scripts of 200 KB: about 0.5 MB per query; scripts of 2 MB: 4 to 6 MB
  per query. A day with 100 queries: 50 to 600 MB that never come back.
- **Cure**: remove the list, or use it as the one cache per binding (speed 6). Do not keep the text of closed files. **Small.**
- **Kind**: memory that stays. **Confidence**: certain (searched for all uses). **Benchmark**: total memory after a full collection, after 1, 10, 50 queries.

### M3. The Game page keeps every picture in full size, twice
- **Where**: `TombIDE/TombIDE.Presentation/Game/ImageSlotViewModel.cs:40-42, 213-230` (picture and all shape versions) and
  `TombIDE/TombIDE/Imaging/RasterImageConverter.cs:18, 46-65` (for each picture that was shown: a second full copy as a WPF bitmap that lives as long as the first, and a third for a moment).
- **Size**: 1920 x 1080 = 8 MB per copy, 4K = 33 MB. TEN: 4 slots and the splash picture, about 60 to 80 MB per open project at HD, 250 MB and more at 4K. The previews
  are 216 pixels high. It stays while the project is open, after the first visit of the page.
- **Cure**: keep the preview at the size that is shown (at the highest zoom of the screens) and the facts of the file, and drop the full picture. Or drop the pictures
  when the page is hidden: `RefreshAsync` reads them again when it is shown. **Medium.** Fixes that need the full picture read the file themselves.
- **Risk**: the preview must look the same, so the scaling must start from the full picture (`PreviewScaler`) with the same crop. No golden for it is known to me.
- **Kind**: stays, plus large arrays. **Confidence**: certain about the copies; the sum depends on the pictures.

### M4. The free-ID search and the tree stripes make huge amounts of garbage
- The same places as speed 4 (hundreds of millions of short strings in a large script, many GB in total) and speed 5 (about 60 MB for 1,000 rows).
- **Cost**: collector pauses, part of the hang. **Cure**: the fixes above; no pool is needed.

### M5. Full copies of the script text after each typing pause
- **Where**: `DocumentSession.Designers.cs:183` (450 ms after a key, only for files that may be a string table),
  `TombLib/TombLib.Scripting.Wpf/Editor/ScriptEditorView.cs:553` (argument hint in the status bar, each time the caret rests, **also when it only moved**),
  `OutlineViewModel.cs:147` (each refresh). `Editor.Text` makes a new string each time.
- **Size**: 2 bytes per letter: a 200 KB script gives 400 KB per copy, 2 to 3 copies per pause, all in the large object heap (above 85,000 bytes).
- **Cost**: small. It is per pause, not per key. It counts for files above about 500 KB. **Cure**: use the text of the document snapshot, which the
  studio has already (`Store.TryGetSnapshot`), when its version is the one of the editor. **Small.**
- **Risk**: the snapshot can be a moment behind the editor, so the version must be compared. **Confidence**: read only; worth it only together with other work there.

### Smaller memory points
| Where | What | Cure |
|---|---|---|
| `TombIDE.ScriptingStudio/Workbench/Session/SessionPersistence.cs:52, 244` | A restored tab that is closed before it was ever shown keeps its whole editor until the project closes (`_pendingFirstLines`) | Remove the entry when the view closes |
| `TombIDE.Core/LevelManager/Prj2GameSettings.cs:97-106` | The level is written to a `MemoryStream` and copied again with `ToArray()`: twice the file (large levels: 2 x 20 to 100 MB) | `GetBuffer()` as `ReadOnlyMemory`, or write through `WriteStreamAsync`; same bytes |
| `BuildOutputViewModel` (TombIDE.Presentation) | The lines of the build output have no upper limit | Keep the last 20,000 lines (this changes what is shown) |

## Table of smaller speed points
| Where | What | Gain |
|---|---|---|
| `TombIDE.Core/Game/ImageSlotStore.cs:453, 628` and `ImageSlotViewModel.cs:213` | First visit of the Game page decodes each picture twice, one slot after the other | 2x to 5x of about 1 s, in the background |
| `TombIDE.Core/EngineUpdate/UpdateBackup.cs:42-51` | The backup copies the files one by one | 2x on an SSD, some 100 ms |
| `TombIDE.Core/LevelManager/Prj2GameSettings.cs:54` | A level that needs new paths is loaded in full with wads, though they are not needed to write it. Textures must stay loaded (grid sizes) | 2x to 5x per level at import, after speed 1 |
| `TombLib.WPF/CustomControls/WadTreeView.xaml.cs:206-211` | `Select(list)` compares texts of all nodes with all ids; both are made again for each pair | 100x, but only for hundreds of selected ids (500 x 1,000 pairs: about 0.3 s) |
| `WadTool/MainWindow.xaml.cs:267-268, 296-297` | The content of the tree is built twice per change | 2x; two lines |
| `ScriptCatalogViewModel.cs:341-356` | Search adds the rows one by one with an event each; `ResultRowCollection.ResetTo` exists | 2x to 5x of some ms |
| `IrisScriptProjectContext.cs:116-262` | Each opened script reads `Script.txt` and its includes again | some ms per tab, in the background |

## Only possible with another output
- Publish: store files that are already compressed (MP3, OGG, PNG, JPG) without compressing them. The zip gets a little larger and other bytes. Saves most of
  the time for games with much audio.
- Build output with a limit on the number of lines (see above).

## Looked at and found fine
- **After each key**: IrisScript, TRX and GameFlow colors, errors, symbols, folding, completion and hover: one parse per version, on pool threads, linear.
  The studio waits for a pause before the outline, the status bar and the designer check.
- **Find in Files**: reads as a stream, limit of 2 MB per file and 20,000 results. One core, but script folders are small.
- **Lists**: results, problems, string table, catalog, `SearchableComboBox`, trigger list, rooms and object list show only visible rows. The plain combo boxes
  that I listed hold short lists.
- **Closed documents**: the editor is disposed, the undo history goes with the last tab, answers about designers are limited to 32.
- **Closed projects**: every subscription to a service of the whole application that I found (theme, settings, sessions, start page, switcher,
  sidebar, agent) is removed again. Read only; a `WeakReference` test for a closed project would prove it, and there is none for the studio.
- **Static caches**: weak tables or limited (`BoundedCache`), or bounded by the number of icons, themes and grammars.
- **Texture map** (`TextureMapBase`): the bitmaps have no limit, but the texture panel clears them when textures change and when a level opens.
- **Start of TombIDE**: one small settings file, one language file (130 KB); updates, agent and theme watcher start after the first frame.
  I saw no obvious waste; a real profile on Windows would be needed.
- **Others**: game log (last 1 MB only), layouts and session files (one write per burst), drafts (after a pause), plugins, recent projects, launcher icon,
  project files, level list, theme change.

## Not looked at closely
`TenApiStubs` (how often the stubs are made), `NgCenterSetup` and the NG Center build path, the material editor and the Lua property grid of TombLib.WPF,
`DataGridColumnPriority`, `AgentChangeModel`, and the inside of the IrisScript compiler (another repository).
