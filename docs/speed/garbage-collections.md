# The seven `GC.Collect()` calls of Tomb Editor: are they still needed?

Read in the code on 2026-12-23, nothing was built or measured. **Every time and size is an estimate and can be off by two or three times. Measure before
you start and before you tell anybody a number** (see [the plan](../speed-and-memory.md)). The code has moved since, so look up a place by its name when the line is wrong.

Paths are relative to `TombEditor/` when no other project is named.

## Answer
Not as they are. Two of the seven (build, agent compile) and the batch clean up real, large garbage. The three at a level change run **too early**: the old level is
still held at that moment, so they cost a full pause and free little of it. The one at save costs a pause at each save, for a few arrays that need not exist.

| # | Place | Runs | What is garbage there | Really free at that moment? | Advice |
|---|---|---|---|---|---|
| 1 | `Commands/LevelFiles/LevelFileServices.cs:144` new level | UI thread | old level | **No** (H1, H2 below) | **Remove**; fix the holders |
| 2 | same file `:168` open | UI thread | old level, loader garbage | Loader garbage yes, old level **no** | **Replace**: fix the holders, then at most one collection later (see "The later collection") |
| 3 | same file `:216` save | UI thread, **every** save, also of an agent | arrays of 3 to 5 times the file size in all | Yes | **Remove**; write the file without the copies |
| 4 | `EditorActions.cs:2648` build | worker thread, dialog still open | all of the compiler | Yes, except pooled blocks (L1) | **Replace** by the later collection, after the dialog closed |
| 5 | `Commands/LevelBuild/LevelBuildServices.cs:268` agent compile | in the `finally` of the compile | the same | Yes, except L1 | **Replace** by the same helper as 4 |
| 6 | `EditorActions.cs:3712` PRJ import | UI thread | old level, import garbage | As 2 | **Replace** as 2 |
| 7 | `BatchBuild/EditorLevelBuilder.cs:115` between levels | worker thread, no window | all of the compiler; not the level just built | Compiler yes, level **no** | **Keep**, but better: move it (below) |

Lines checked. 1 to 4 and 6 come from the classic editor (`Command.cs:681`, `EditorActions.cs:5470, 5129, 4369, 5549`); 5 and 7 are new. The git history here is cut off, so
**why** they were added cannot be shown. A guard against running out of memory fits the code, but it is not proven.

## Facts that hold for all seven
- `GC.Collect()` without arguments is a forced, blocking collection of all generations. All threads of the program wait, so number 4 also stops the window.
- The comments "compact memory" are not true for the big arrays: the large object heap (arrays over 85,000 bytes) is only compacted when
  `GCSettings.LargeObjectHeapCompactionMode` is set, and nobody sets it. The space of dead arrays is freed, the holes stay.
- Everything that is alive moves towards the oldest generation. The live level is there already; young objects that would have died soon can get stuck there.
- Finalizers play no part. The only one in the repository is `BinaryWriterFast` (`TombLib.Data/IO/BinaryWriterFast.cs:37`). Pictures (`ImageC`) are plain `byte[]`,
  and GPU objects are freed by hand with `_device.Destroy`. No call waits for finalizers, so they could not have helped there anyway.
- No other means to the same end: no `GCSettings`, `ConserveMemory`, `RetainVM`, `ServerGC` or `ConcurrentGarbageCollection` in the projects; no
  `WaitForPendingFinalizers` in the programs (only the tool `Tools/ViewRender`). The methods named `GarbageCollect()` of the item previews only empty a renderer cache.
- The CI builds and tests x64 only (`.github/workflows/job_build.yml`), so address space is no reason. (`Directory.Build.props` still offers x86.)

## Proof for each place

### 1, 2, 6: new, open, PRJ import
- **Size.** The old level: rooms and their geometry, decoded textures (4 bytes per pixel: a 256 x 8192 texture is 8 MB, a 4096 x 4096 one 64 MB), wads with pictures and samples,
  undo steps. Hundreds of MB are possible. The loader leaves garbage too.
- **What the services do right.** `LevelSessionHost` closes the old session, `LevelSession.Close` disposes its scope, the services sign off from the messenger,
  `EditorUndoManager.Dispose` drops all steps, and `Editor.TakeSession` replaces every service field. No lasting leak was found in this part.
- **Why the old level is still alive at the call.** The call comes in the same call stack as the change. At that moment:
  - H1: the object renderer of the 3D view still points to the old texture atlas, which points to the old level. It is replaced only when the next frame is drawn, and
    that frame cannot start before this method returned.
  - H2: when the level was opened with a menu command, the open **undo run** of that command (`TombEditorUndoContributor.BeginRun`, `LegacyRun`) holds the old
    bridge, that the old undo manager, that the old `LevelSession`, and that the old level. It ends after the command.
  - WPF also lets go of old rows and bindings only at its next layout.
- **The peak is not helped.** Open and import read the new level completely while the old one is still open. The highest point is over before the call.
- **Without it.** After the first frame of the new level the old one is garbage (when H3 to H6 do not hold it), and the runtime takes it at its next full collection. That can be
  minutes later if the user only looks around. In 64 bit this shows in the Task Manager and hurts only on a computer that is short of memory.
- **New** needs nothing: the new level is tiny, and the next real work collects.

### 3: save
- **Size.** `Prj2Writer.SaveToPrj2` (`TombLib.Data/LevelData/IO/Prj2Writer.cs:30-46`) writes the level into a `MemoryStream` that grows by doubling, then calls `ToArray()`, then writes that array.
  All arrays together are about 3 to 5 times the file, of which 2 to 3 times are alive at once at the end. A `.prj2` holds paths, not the textures and wads, so this is probably some
  MB to some tens of MB.
- **Garbage?** Yes, all of it. But the price is a walk through the whole live level, on the UI thread, at each Ctrl+S.
- **It is not needed today either.** The autosave (`LevelAutoSave.cs`) makes the same garbage with the same writer and does not collect.
- **Cure.** Smallest: replace `ToArray()` + `Write` by `stream.CopyTo(file)`; same bytes, one copy less. Better: write straight into the `.tmp` file. The chunk writer goes back to fill in
  sizes, so it needs a stream that can seek; a `FileStream` can, but many small seeks may be slower. Measure that first.
  `Wad2Writer.cs:23` has the same pattern.

### 4, 5: build and agent compile
- **Size.** Classic engines: 256 KB for each texture page, a second array with all pages (`Compilers/Textures.cs:29`) and 16 bit copies (`:165`, `:232`). Tomb Engine:
  atlases as pictures (up to 64 MB each at 4096 x 4096), a full copy for each compression (`TombEngine/Textures.cs`, `image.ToByteArray()`) and the results. Hundreds of MB are possible.
- **Garbage?** Yes. The compiler is a local with `using` inside `CompileLevel`, which has returned; only the small statistics are alive. The native pictures of the compression are disposed at once.
- **Not freed by it:** the pooled blocks of L1.
- **Without it.** The dead arrays stay until the next full collection. Large new arrays trigger one by themselves, so a second build does not simply add up; the memory
  just stays high while the user goes on to test the level in the game. That is a fair reason for **one** collection after a build.
- **Real cure.** Reuse one buffer for the copy in `GetCompressedTexture`; write pages straight to the output instead of joining them first.
- Number 5 is in a `finally`, so it also runs after a cancelled or failed compile. Number 4 does not: an exception skips it. Number 5 at least should use the same helper.

### 7: batch
- **Garbage?** The compiler yes. The level just built is still `_editor.Level`, so it is **not** freed here; it can go only after the next level replaced it. There is no 3D view in a batch, so H1 does
  not hold it. The early returns (missing wad, no output file) skip the call.
- **Peak.** Level N is in memory while level N+1 is read and until `_editor.Level = level`.
- **Advice.** No user waits, large graphs die one after the other, so a full collection is right here. Better place: directly after `_editor.Level = level`,
  where both the old level and the old compiler are garbage, before the next compile begins. The run may also be fine without; the measurement shows it.

### The later collection (for 2, 4, 5, 6)
One small helper instead of five calls: after the dialog closed **and** the first frame of the new level was drawn (dispatcher, priority `ApplicationIdle`), call
`GC.Collect(2, GCCollectionMode.Optimized, blocking: false)`. `Optimized` lets the runtime decide whether it is worth it, so it may do nothing; `Forced` with `blocking: false` does it in the background.
Take it only if the measurement shows a gain; the first choice is no call at all. A setting such as `ConserveMemory` is no first choice: it costs pauses all the time.

## What holds the old level (leaks found on the way)
| | Holder | How long | Cure |
|---|---|---|---|
| H1 | `TombEditor.Core/Rendering/ObjectRenderer.cs:34` `_atlas` -> `TextureAtlas._level` (`TextureAtlas.cs:53`). `InvalidateAll` (`:209`) does not clear it | until the next 3D frame; in the 2D map with the 3D view hidden until the user goes back to 3D | `_atlas = null` in `InvalidateAll` |
| H2 | the open command run, and `TombEditorUndoContributor._listening` (old undo bridge -> manager -> session -> level) | until the command ended and the menus read the undo state again, or the next command | nothing for the timing; the bridge could drop its owner when the manager is disposed |
| H3 | static `_strokeProcessedObjects`, `Features/Panel3D/ObjectBrush/Actions.cs:30`: filled by the select and deselect brush, cleared only when the **next** stroke begins | **without limit** | clear it in `EndBrushStroke`, whose own comment says that the fields must not keep the level alive |
| H4 | `LevelRenderer._selectionMaskRoom` (`TombEditor.Core/Rendering/LevelRenderer.cs:82`, set at `:551`): after a selection with a shape or with halves | **without limit**, until the next such selection | set it and `_selectionMaskRegion` to null in `InvalidateAllRooms` (`:769`) |
| H5 | 3D view: `_brushCursorRoom` (`Controls/Panel3D/Panel3DObjectBrush.cs:33`), and `ReferenceRoom` of `ToolHandler` (`ToolHandler.cs`; `Disengage` leaves it) | **without limit**, until that tool is used again | clear both on the level change |
| H6 | 3D view: `_currentWpfContextMenu` (`Controls/Panel3D/Panel3D.cs:189`): the menu items hold the clicked object or room | **without limit**, until the next right click | null on the level change or when the menu closes |

H3 to H6 each hold **one** old level, not a growing number. One room or placed object is enough to hold everything, because `Room.Level` points back to the level.
They matter more than the seven calls: **no** collection frees a level that they hold.

**L1, not a level:** `TombLib.Compilers/LevelData/Compilers/TombEngine/TombEngine.cs:17` has a static `RecyclableMemoryStreamManager` without options. Its largest
stream takes all textures and sounds of a level (`:297`). By its documentation the limits of the free pools are 0 by default and "all users should set a reasonable value";
from memory, 0 means **no limit**, so the blocks of the largest build stay until the program ends, and `GC.Collect` cannot free them. Verify when it is measured. Cure: set
`MaximumSmallPoolFreeBytes` and `MaximumLargePoolFreeBytes`, or use one manager for each compile.

Not followed to the end: the open tool windows (Find textures, Room properties, Replace object, Search), the content and item browsers. Several listen to the level change; whether each drops every old object is open.

## To measure on Linux
One Release console program with the built libraries, one run under a minute. The WPF editor itself cannot run here, so it uses the loader, writer, compiler
and session classes directly, and the render classes only if a device without a screen works.
1. Build a large level (up to 1024 rooms, many objects, 4096 textures); a small and a middle one to show growth.
2. Steps: open A, edit with undo steps, compile (one classic engine, Tomb Engine if its native parts run here), save 10 times, open B, new level.
3. Variants by turns: as now; without calls; the later collection (`Optimized`, and `Forced` not blocking).
4. Print after each step: peak of the process, live bytes, heap size with free holes (`GC.GetGCMemoryInfo`), collections of each generation, longest pause, time of the call.
5. `WeakReference` to level A: does it die, and after which step? Then set each of H1, H3 and H4 by hand and show that the level stays.
6. Save: time and bytes of `ToArray`, `CopyTo` and direct file writing; the files must be equal byte for byte.
7. L1: size of the free pools of a manager without options after a 300 MB stream, before and after `GC.Collect`.
8. Batch: 5 levels in a row, call at the old place, at the new place, and none; compare the peak.

## To try on Windows
1. A large level, Ctrl+S several times: the pause with and without the call (PerfView or `dotnet-counters`).
2. Open A, turn the 3D view, open B, wait a minute: Task Manager, and `dotnet-gcdump` to count `Level` objects (must be 1). Again in the 2D map.
3. The same after a select brush stroke (H3), a round selection (H4), an object brush and a sector tool (H5), a right click in 3D (H6), and with each tool window open.
4. Build a Tomb Engine level twice: memory after the dialog closed, and whether the window stops at the end of the build.
5. The classic editor with the same steps, for comparison.

## Order of work
1. Clear H1 and H3 to H6 (a few lines, no change of output) with a test that a `WeakReference` to the level dies. 2. `CopyTo` in the writer and remove number 3. 3. Remove number 1.
4. Limit the pool L1. 5. Decide 2, 4, 5, 6 and 7 with the numbers of the measurements.
