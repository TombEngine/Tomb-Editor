# The `GC.Collect()` calls of Tomb Editor: are they still needed?

Read in the code on 2026-12-23; what is done was taken out. **Every time and size is an estimate and can be off by two or three times. Measure before
you start and before you tell anybody a number** (see [the plan](../speed-and-memory.md)). The code has moved since, so look up a place by its name when the line is wrong.

Paths are relative to `TombEditor/` when no other project is named.

## Answer
Not as they are. The build and the batch clean up real, large garbage. The one at save costs a pause at each save, for a few arrays that need not exist.

A new, opened or imported level is followed by one collection that waits until the program is idle and runs beside it (`CollectClosedLevelLater` in `Commands/LevelFiles/LevelFileServices.cs`). Before, three
calls ran while the running command and the views still held the closed level: they cost 0.1 to 0.2 s at an opening (generated level, Wine) and did not free it.

| # | Place | Runs | What is garbage there | Really free at that moment? | Advice |
|---|---|---|---|---|---|
| 3 | `Commands/LevelFiles/LevelFileServices.cs` save | UI thread, **every** save | arrays of 3 to 5 times the file size in all | Yes | **Remove**; write the file without the copies |
| 4 | `EditorActions.cs:2648` build | worker thread, dialog still open | all of the compiler | Yes, except pooled blocks (L1) | **Replace** by a collection as after an opening, after the dialog closed |
| 7 | `BatchBuild/EditorLevelBuilder.cs:115` between levels | worker thread, no window | all of the compiler; not the level just built | Compiler yes, level **no** | **Keep**, but better: move it (below) |

3 and 4 come from the classic editor (`EditorActions.cs:5129, 4369`); 7 is new. The git history here is cut off, so **why** they were added cannot be shown. A guard against running out of
memory fits the code, but it is not proven.

## Facts that hold for all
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

### 3: save
- **Size.** `Prj2Writer.SaveToPrj2` (`TombLib.Data/LevelData/IO/Prj2Writer.cs:30-46`) writes the level into a `MemoryStream` that grows by doubling, then calls `ToArray()`, then writes that array.
  All arrays together are about 3 to 5 times the file, of which 2 to 3 times are alive at once at the end. A `.prj2` holds paths, not the textures and wads, so this is probably some
  MB to some tens of MB.
- **Garbage?** Yes, all of it. But the price is a walk through the whole live level, on the UI thread, at each Ctrl+S.
- **It is not needed today either.** The autosave (`LevelAutoSave.cs`) makes the same garbage with the same writer and does not collect.
- **Cure.** Smallest: replace `ToArray()` + `Write` by `stream.CopyTo(file)`; same bytes, one copy less. Better: write straight into the `.tmp` file. The chunk writer goes back to fill in
  sizes, so it needs a stream that can seek; a `FileStream` can, but many small seeks may be slower. Measure that first.
  `Wad2Writer.cs:23` has the same pattern.

### 4: build
- **Size.** Classic engines: 256 KB for each texture page, a second array with all pages (`Compilers/Textures.cs:29`) and 16 bit copies (`:165`, `:232`). Tomb Engine:
  atlases as pictures (up to 64 MB each at 4096 x 4096), a full copy for each compression (`TombEngine/Textures.cs`, `image.ToByteArray()`) and the results. Hundreds of MB are possible.
- **Garbage?** Yes. The compiler is a local with `using` inside `CompileLevel`, which has returned; only the small statistics are alive. The native pictures of the compression are disposed at once.
- **Not freed by it:** the pooled blocks of L1.
- **Without it.** The dead arrays stay until the next full collection. Large new arrays trigger one by themselves, so a second build does not simply add up; the memory
  just stays high while the user goes on to test the level in the game. That is a fair reason for **one** collection after a build.
- **Real cure.** Reuse one buffer for the copy in `GetCompressedTexture`; write pages straight to the output instead of joining them first.
- An exception skips it.

### 7: batch
- **Garbage?** The compiler yes. The level just built is still `_editor.Level`, so it is **not** freed here; it can go only after the next level replaced it. The early returns (missing wad, no output file) skip the call.
- **Peak.** Level N is in memory while level N+1 is read and until `_editor.Level = level`.
- **Advice.** No user waits, large graphs die one after the other, so a full collection is right here. Better place: directly after `_editor.Level = level`,
  where both the old level and the old compiler are garbage, before the next compile begins. The run may also be fine without; the measurement shows it.

## What must not hold a closed level
The 3D view, its renderer and the tools stay while levels come and go. One room or placed object is enough to hold a whole level, because `Room.Level` points back to it, and no collection frees a level that
something holds. `ClosedLevelRendererTests`, `ViewportGestureTests`, `ClosedLevelMemoryTests` and `OpenToolTests` open another level and check that the first one is gone.

**L1, not a level:** `TombLib.Compilers/LevelData/Compilers/TombEngine/TombEngine.cs:17` has a static `RecyclableMemoryStreamManager` without options. Its largest
stream takes all textures and sounds of a level (`:297`). By its documentation the limits of the free pools are 0 by default and "all users should set a reasonable value";
from memory, 0 means **no limit**, so the blocks of the largest build stay until the program ends, and `GC.Collect` cannot free them. Verify when it is measured. Cure: set
`MaximumSmallPoolFreeBytes` and `MaximumLargePoolFreeBytes`, or use one manager for each compile.

Not followed to the end: the content and item browsers.

## To measure on Linux
One Release console program with the built libraries, one run under a minute. The WPF editor itself cannot run here, so it uses the loader, writer, compiler
and session classes directly, and the render classes only if a device without a screen works.
1. Build a large level (up to 1024 rooms, many objects, 4096 textures); a small and a middle one to show growth.
2. Steps: open A, edit with undo steps, compile (one classic engine, Tomb Engine if its native parts run here), save 10 times, open B, new level.
3. Variants by turns: as now; without calls; `Optimized`, and `Forced` not blocking.
4. Print after each step: peak of the process, live bytes, heap size with free holes (`GC.GetGCMemoryInfo`), collections of each generation, longest pause, time of the call.
5. Save: time and bytes of `ToArray`, `CopyTo` and direct file writing; the files must be equal byte for byte.
6. L1: size of the free pools of a manager without options after a 300 MB stream, before and after `GC.Collect`.
7. Batch: 5 levels in a row, call at the old place, at the new place, and none; compare the peak.

## To try on Windows
1. A large level, Ctrl+S several times: the pause with and without the call (PerfView or `dotnet-counters`).
2. Open A, turn the 3D view, open B, wait a minute: Task Manager, and `dotnet-gcdump` to count `Level` objects (must be 1). Again in the 2D map.
3. The same after a select brush stroke, a round selection, an object brush and a sector tool, a right click in 3D, and with each tool window open.
4. Build a Tomb Engine level twice: memory after the dialog closed, and whether the window stops at the end of the build.
5. The classic editor with the same steps, for comparison.

## Order of work
1. `CopyTo` in the writer and remove number 3. 2. Limit the pool L1. 3. Decide 4 and 7 with the numbers of the measurements.
