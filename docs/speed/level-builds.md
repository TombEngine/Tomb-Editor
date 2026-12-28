# Building, opening and saving a level: what could be much faster

Read in the code on 2026-12-23. What was slow in a generated level is fixed since, and "Measured" below holds the numbers. **Every other time and size is an estimate and can be off by two or
three times. Measure before you start and before you tell anybody a number** (see [the plan](../speed-and-memory.md)). The code has moved since, so look up a place by its name when the line is wrong.

Paths: `C/` = `TombLib/TombLib.Compilers/LevelData/Compilers/`, `D/` = `TombLib/TombLib.Data/`.

"Goldens" below are: `ClassicCompiledOutputGoldenTests` (parts of the file everywhere; the whole file only on Windows, once a Windows golden is committed),
`EngineLevelGoldenTests` (every engine), `TexturePackingGoldenTests`, `TombEngineCompiledOutputGoldenTests`, `PathfindingGoldenTests`.

## Measured (generated level, Linux)

`Tools/LevelTimes compare`, Release, three pairs by turns, median, on a computer with 4 cores that was busy with other work. The levels come from `LevelTimes generate`; a real level can differ.
Seconds, and the seconds of the processor in brackets, before and after the work on this page:

| Step | Large TRNG | Large TombEngine | Middle TRNG | Middle TombEngine |
|---|---|---|---|---|
| Open | 2.5 (6.5) -> 1.3 (3.0) | 4.7 (6.5) -> 1.3 (3.3) | 1.2 (2.1) -> 0.5 (1.0) | 1.5 (2.5) -> 0.4 (1.3) |
| Build | 25.9 (29.4) -> 6.1 (9.0) | 21.4 (22.0) -> 6.9 (9.7) | 4.7 (6.5) -> 2.0 (3.1) | 10.8 (12.7) -> 3.4 (5.5) |
| of it, wads | 9.2 (9.6) -> 0.5 (0.6) | 2.3 (2.5) -> 0.5 (0.6) | 1.0 (1.3) -> 0.2 (0.2) | 0.5 (0.8) -> 0.2 (0.2) |
| rooms | 10.2 (10.5) -> 0.6 (0.8) | 7.8 (8.0) -> 1.8 (2.4) | 1.0 (1.2) -> 0.2 (0.2) | 4.8 (5.0) -> 0.5 (0.6) |
| texture packing | 0.3 (0.3) -> 0.3 (0.3) | 5.7 (6.2) -> 0.5 (0.9) | 0.1 (0.1) -> 0.1 (0.1) | 2.5 (2.9) -> 0.3 (0.5) |
| pathfinding | 0.6 (0.7) -> 0.8 (1.0) | 0.7 (0.7) -> 0.7 (1.0) | 0.5 (0.6) -> 0.3 (0.3) | 0.8 (0.8) -> 0.3 (0.3) |
| texture pages | below 0.1 | 1.5 (1.5) -> 0.9 (1.7) | below 0.1 | 1.0 (1.2) -> 0.9 (2.4) |
| sounds, without conversion | 0.4 (0.5) -> 0.2 (0.2) | 0.6 (0.6) -> 0.5 (0.5) | 0.1 (0.1) -> below 0.1 | 0.2 (0.2) -> 0.2 (0.2) |
| compression and writing | 4.9 (7.1) -> 3.0 (5.0) | 0.4 (0.3) -> 0.3 (0.3) | 1.6 (2.5) -> 0.9 (1.9) | 0.1 (0.1) -> 0.1 (0.1) |
| Peak memory after opening, MB | 905 -> 465 | 725 -> 540 | 358 -> 245 | 457 -> 337 |
| Peak memory, MB | 1033 -> 843 | 2493 -> 1740 | 386 -> 346 | 1338 -> 1143 |

- An opening reads the wads, textures, sound catalogs and imported models while it reads the rooms, so these steps have no time of their own any more.
- A middle TR3 level opens in 0.9 (1.0) s instead of 1.9 (2.0) s and builds in 3.2 (3.3) s instead of 7.3 (7.3) s. The files and the messages of all runs were the same.
- What the generated levels hardly show, measured on its own: putting 400 rooms of 20 x 20 in order takes 0.02 s instead of 4.6 s, and the pathfinding of 300 uneven rooms with 43,721 boxes 0.4 s instead
  of 22.9 s (processor).
- Not measured: the conversion of samples, which needs Windows, and textures that DirectXTex compresses.
- The texture pages of TombEngine are encoded on several threads, which shows only on a computer with free cores.
- Looked at and left as it is: the colors of the vertices at portals take less than 0.1 s, also between rooms of 32 x 32.

## Building a level

### 1. Sound samples are converted one after another, each build again
- **When:** every build of TR1, TR4, TR5, TRNG, TombEngine.
- **Where:** `D/Wad/WadSample.cs:361` `CompileSamples`; `D/Wad/WadSounds.cs:103` `TryGetSamplePath`.
- **Why slow:** a sample that is not mono, 16 bit, 22,050 Hz goes through the Windows resampler with its best quality, on one core. Each sample is searched by asking
  Windows in every sound folder and subfolder, and the whole search runs twice per build.
- **Estimate now:** 500 samples to convert: 2 to 8 s; samples already in the right format: only the search, 0.2 to 2 s (800 samples, 50 folders).
- **After:** converting about 4x faster on 4 cores; the search about 20x.
- **Change:** read and convert in parallel into an array, then report warnings in the old order; list each folder once and look names up. *Small to medium.*
- **Risk:** first folder wins, order of warnings, names without regard to case only on Windows. Resampler in several threads must be checked. Held by
  `Tr5SampleTests` and `SoundSelectionTests`. **Confidence:** search high, resampler time unknown (**Windows only, cannot be measured here**).
- **Benchmark:** search part here with 800 files in 50 folders; converting on Windows through the whole-build benchmark.

## Opening a level

### 2. All rooms are lit twice when a level opens
- **Where:** `D/LevelData/IO/Prj2Loader.cs:1247` lights all rooms in high quality on all cores; then `TombEditor/Commands/LevelFiles/LevelFileServices.cs:162` lights
  all again, **one after another in the window thread**, in the preview quality (default: low). The result of the first pass is thrown away. Same after a PRJ import (`EditorActions.cs:3708`).
- **Measured (generated level, Wine):** the second pass takes 0.1 to 0.4 s of the large levels, window frozen. **After:** nothing of it.
- **Change:** give the wanted quality to the loader and drop the second pass. *Small.* In a batch build the first pass is wasted as well, as the compiler lights again (`C/Rooms.cs:34`).
- **Risk:** other callers of the loader need the high quality; events of the second pass must still come. **Confidence:** high.
- **Benchmark:** one pass serial, one parallel, on 100/300 lit rooms.

### 3. A new room makes geometry that nobody sees
- **Where:** the constructor of `Room` builds and lights the geometry of an empty flat room. The loader makes each room with it, and builds the geometry again at the end.
- **Measured (generated level, Linux):** in a profile 40 to 50 percent of the time in which the rooms are read, est. 0.2 to 0.3 s of a large level.
- **Change:** build it when it is first asked for, or let the loader say that it builds it. *Small.* **Risk:** callers that read the geometry of a new room at once.

### 4. The code of the editor is compiled while it runs
- **Why slow:** an opening runs most of its code for the first time, and compiling it is about half of the processor time.
- **Measured (generated level, Linux, five pairs):** compiled ahead (`-r <platform> -p:PublishReadyToRun=true`), the large TRNG level opens in 0.8 (1.8) s instead of 1.3 (3.1) s, the large TombEngine
  level in 1.2 (2.0) s instead of 1.8 (3.1) s.
- **Change:** the packaging of the release (`Installer/Velopack/Pack-Suite.ps1`). *Small*, but native files move to another folder and the download grows, so it needs a test on Windows.
- `TieredPGO=false` alone takes a quarter off the processor time of the first opening, and makes repeated builds up to 13 percent slower. Not worth it.

### 5. Imported geometry is loaded one after another
- **Where:** `D/LevelData/LevelSettings.cs:753-773` (the code has a TODO for it). Textures and wads are already loaded in parallel.
- **Estimate:** many or large models: several s, about 3x less on 4 cores. *Medium*: which texture is loaded first must stay.
- **Not possible yet:** Assimp 6 keeps the text of its last error in one variable for all threads, without a lock (`gLastErrorString` in its C interface, which AssimpNetter calls). Two broken models at the
  same time could end the program. The wrapper must first be able to use the importer objects of the library.
  **Benchmark:** 20 generated OBJ files with 20k triangles.

## Smaller ones (2x to 5x, or little time)

| What | Where | Estimate |
|---|---|---|
| Boxes: each sector grows its box again; flat rooms area x area | `PathfindingGenerator.cs:90, 217` | 0.2 to 3 s; 4x in parallel, more with a cache; also the preview |
| Page packing tries every full page again for each texture; remember which size failed on a page | `C/TexturePacking/PagePacker.cs:30`, `D/Utils/RectPackerTree.cs:22` | 8k textures, 100 pages: 0.3 to 1 s -> 0.1 s |
| Map of all sounds built again for each sound source, trigger or label | `D/LevelData/LevelSettings.cs:152, 937`, `D/Wad/WadSounds.cs:82` | 0.1 to 0.5 s |
| Aggressive floor data packing sums all keys for each new sequence (option off by default) | `C/FloorData.cs:355` | 1 s |
| Classic bump maps, one pixel at a time | `D/Utils/ImageC.cs:349` | 100 pages 0.5 to 1 s |
| `HasAlpha` for each face, material name searched in a list | `C/TombEngine/Rooms.cs:227-579`, `Wad.cs:85-90` | 0.2 to 2 s |
| Removing a texture lights every room again | `D/LevelData/Level.cs:527` | 1 to 5 s, seldom |

## Only possible with other bytes in the file (the level itself stays the same)
- **TR4/TR5/TRNG compression** (`C/Tr4.cs:186`): the highest zlib level, one core for each of the four blocks. 128 to 254 pages take an estimated 1 to 4 s. A lower level is 2x to 4x
  faster and gives a file a few percent larger. Cutting a block in parts for all cores also gives a valid zlib stream. In a large level this is most of what is left at the end of a build.
- **TombEngine LZ4** (`D/Utils/LZ4.cs`): parts of 256 MB on one core. Parts of 4 MB on all cores: about 3x. The engine must be checked first.

## Memory (second list, sorted by what a user would feel)

**M1. The TombEngine build keeps its buffers until the editor closes.** `C/TombEngine/TombEngine.cs:17`: the pool of `RecyclableMemoryStreamManager` is static and
has, with these settings, no limit for what it keeps. The stream with all pictures and sounds (200 MB to 1 GB) goes back to the pool, not to the system; `GC.Collect` cannot free it.
Cure: a pool for each build, or set `MaximumSmallPoolFreeBytes`. *Tiny.* No risk for the output. The default must be confirmed when it is measured (total memory after a full collection).

**M2. Peak of a TombEngine build: 1 to 3 GB for big levels.** Each page of 4096 x 4096 is 64 MB for each map: always colour and normal, also when no texture has a normal map
(`TombEngineTexInfoManager.cs:1365`), and two more with materials. All pages of all groups stay until the end; on top come the pictures as PNG in one stream, a read
buffer up to 256 MB and an output buffer up to 257 MB (`D/Utils/LZ4.cs:27, 46`), and copies with `ToArray` (`TombEngine.cs:139, 287`). Cure: drop each page once it is
written; read straight from the stream; make the neutral normal map only when it is written. *Small to medium.* The 256 MB parts must stay or the bytes change.

**M3. Saving holds the level about three times.** `D/LevelData/IO/Prj2Writer.cs:30-51`: the level goes to a stream that grows by doubling, then `ToArray` copies it only to write it.
A 50 MB level needs 114 MB plus the growing steps, all on the large object heap, at every save **and every auto save**. Cure: `stream.WriteTo(file)` (one line, saves
the second copy), or write straight to the `.tmp` file. Same bytes; `Prj2GoldenTests` hold them. *Tiny.*

**M4. Peak of a classic build: 250 to 400 MB at 254 pages.** Room, object and bump pages stay after they were copied to `_texture32Data` (66 MB twice), the 16-bit copy (33 MB),
the compressed blocks grow by doubling and are copied with `ToArray` (`D/Utils/ZLib.cs:17`), all samples in memory. Cure: drop the pages after the copy; hand over the
stream, not an array. *Small.* It matters only on small computers, and for batch builds.

**M5. Collector called by hand.** These calls stop everything for 50 to 500 ms on a big level, mostly in the window thread: `LevelFileServices.cs:144, 168, 216` (after new, open and **each save**),
`LevelBuildServices.cs:268`, `EditorActions.cs:2648, 3712`, `EditorLevelBuilder.cs:115`, `ViewCatalog.cs:117, 119`. After M1 to M3 most have no reason left. See [garbage-collections.md](garbage-collections.md).

Pooled buffers: a buffer from `ArrayPool` can be longer than asked and holds old bytes, so each write must use the real length; do not share one between the four tasks of `Tr4.cs`.

## Measuring a whole build
- **Program:** `Tools/LevelTimes` (Release). `run` opens and builds any `.prj2` and prints the seconds, the processor time and the allocated memory of each step, and the peak memory. `compare` runs two
  versions of the program by turns, prints the median, and compares the level files and the messages. `generate` writes a large or middle level for TRNG or TombEngine.
- **On Windows with a real level** sounds, dithering and fonts count fully. A number of a generated level must say that it is one.
- The four compression tasks run at once, so only the longest one counts for the total.

## Looked at and fine
- Room lighting (done before), room geometry, `ObjectCounts`, portals, edge padding, alpha of areas (parallel), merging of vertices, sprites, cameras, sound sources (but the map, see table).
- Wad meshes: found again by hash, so equal meshes are done once; animations and frames. Clean-up of equal pictures (hash, about 0.1 s). The NG header and tables.
- Floor data and collision of both compilers, averaging of normals, property script, structure writers. TR5 sample compression (parallel).
- Reading of `.prj2` rooms and faces, and of old `.prj` files: linear, small objects only. Writing of `.prj2`: fast (but M3). Comparing of picture bytes (`HasAlpha`, `CopyFrom`) already uses SIMD.
- Oddities seen, not performance: `Prj2Writer.SaveToPrj2(filename, ...)` ignores its filter; `TombEngineTexInfoManager.cs:1272` loads the normal map where the bump path was checked.
- Not read: `TombEngineConverter`, `LegacyRepair`, `LevelFileMove`; loading of wads belongs to another area.
