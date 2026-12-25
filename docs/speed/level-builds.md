# Building, opening and saving a level: what could be much faster

Read in the code on 2026-12-23, nothing was built or measured. **Every time and size is an estimate and can be off by two or three times. Measure before
you start and before you tell anybody a number** (see [the plan](../speed-and-memory.md)). The code has moved since, so look up a place by its name when the line is wrong.

Paths: `C/` = `TombLib/TombLib.Compilers/LevelData/Compilers/`, `D/` = `TombLib/TombLib.Data/`.
The order: the classic compiler first (part 1), then opening a level (part 2), then TombEngine (part 3).

"Goldens" below are: `ClassicCompiledOutputGoldenTests` (parts of the file everywhere; the whole file only on Windows, once a Windows golden is committed),
`EngineLevelGoldenTests` (every engine), `TexturePackingGoldenTests`, `TombEngineCompiledOutputGoldenTests`, `PathfindingGoldenTests`.

## Part 1: building a classic level (TR1 to TR5, TRNG, TRX)

### 1. Finding the texture info of each face (rooms and wads)
- **When:** every build, for every face of every room and every polygon of every different wad mesh (`C/Rooms.cs:276-569`, `C/Wad.cs:179`).
- **Where:** `C/Util/TexInfoManager.cs:612` `AddTexture`, `:549` `GetTexInfo`, `:175` `ParametersSimilar`, `:195` `TextureSimilar`.
- **Why slow:** each face goes through all animated textures (10 versions of each set) and then all texture areas so far, one after another.
  - Room faces: each comparison joins two texts and hashes them, for both textures (`D/LevelData/LevelTexture.cs:114`): about 100 ns and garbage.
  - Wad faces: with "remap animated textures" (on by default) each face reads 5 pixels of each animated area and goes through its frames.
- **Estimate now:** 100,000 wad polygons with 20 to 30 animated sets: 6 to 20 s. 100,000 room faces with 500 areas: 5 to 10 s. It grows with faces x areas.
- **After:** well below 1 s (20x or more).
- **Change:** compare the texture object first and work out its hash once; index the areas by texture; remember the answer for a face with the same texture,
  corners, blend mode and flags (forget all answers when a new animated set is used); index animated frames by size and corner pixels. *Medium.*
- **Risk:** the first match must win in the same order. A remembered answer must still set the "waterfall" flag and grow the area of its parent as today.
  Held by the texture packing and compiled output goldens; add a random test old against new. **Confidence:** code certain, seconds not.
- **Benchmark:** `AddTexture` on 25k/50k/100k faces with 0/10/30 animated sets and 200/1000/3000 areas, once wad textures, once level textures; compare all results.

### 2. Dithering the 16-bit textures
- **When:** every build of TR2 to TR5, TRNG and TRX with dithering (default on). For TR4, TR5 and TRNG it stands before the compression in the same task, so it
  is most likely the longest of the four last tasks (`C/Tr4.cs:193`, `C/Tr5.cs:203`).
- **Where:** `C/Textures.cs:220` `PackTextureMap32To16BitDithered`.
- **Why slow:** for each pixel it works out 11 neighbours, with random numbers and divisions. But it never adds the errors up: it always starts from the
  untouched picture, and a later write replaces an earlier one. **Ten of eleven results are thrown away.** The one that stays comes from the pixel to the right
  (the pixel itself at the right edge).
- **Estimate now:** 128 pages 2 to 3 s, 254 pages 4 to 6 s. **After:** 0.3 to 0.8 s (5x to 8x).
- **Change:** draw the same random numbers in the same order, but calculate only the one result that stays. Drawing stays serial, the rest can use all cores. *Small.*
- **Risk:** the count of random numbers depends on the alpha of the neighbour (one more for half transparent pixels) and must stay exact. Easy to prove: old and new
  function on random pictures, byte for byte. The compiled output goldens hold it too. **Confidence:** high (follows from the code).
- **Note:** this shows that the "Stucki" dithering is not a real error diffusion, and green and blue errors are swapped (`:243-244`). To repair that changes the picture: not part of this.
- **Benchmark:** old and new on 16/64/128/254 pages, opaque and with alpha.

### 3. Sound samples are converted one after another, each build again
- **When:** every build of TR1, TR4, TR5, TRNG, TombEngine.
- **Where:** `D/Wad/WadSample.cs:361` `CompileSamples`; `D/Wad/WadSounds.cs:103` `TryGetSamplePath`; `D/LevelData/LevelSettings.cs:962` `SelectedAndAvailableSounds`.
- **Why slow:** a sample that is not mono, 16 bit, 22,050 Hz goes through the Windows resampler with its best quality, on one core. Each sample is searched by asking
  Windows in every sound folder and subfolder, and the whole search runs twice per build. The sorted map of all sounds is built again for every selected sound.
- **Estimate now:** 500 samples to convert: 2 to 8 s; samples already in the right format: only the search, 0.2 to 2 s (800 samples, 50 folders).
- **After:** converting about 4x faster on 4 cores; the search about 20x.
- **Change:** read and convert in parallel into an array, then report warnings in the old order; list each folder once and look names up; build the map once. *Small to medium.*
- **Risk:** first folder wins, order of warnings, names without regard to case only on Windows. Resampler in several threads must be checked. Held by
  `Tr5SampleTests` and `SoundSelectionTests`. **Confidence:** search high, resampler time unknown (**Windows only, cannot be measured here**).
- **Benchmark:** search part here with 800 files in 50 folders; converting on Windows through the whole-build benchmark.

### 4. Colours of the vertices at portals
- **When:** every build without fast mode, classic and TombEngine (`C/Rooms.cs:96`, `C/TombEngine/Rooms.cs:77`).
- **Where:** `C/Lighting/PortalShadeMatcher.cs:132-180` `MatchVertices`.
- **Why slow:** every vertex at a portal is compared with **all** vertices of the other room, with a dictionary lookup for each pair, in two passes.
- **Estimate now:** 100 ms for one floor portal between two 32x32 rooms; a level with a hundred such portals 5 to 20 s; small rooms well below 1 s.
- **After:** a few ms (100x for large rooms).
- **Change:** per room one dictionary from position to vertex numbers (ascending); look at those only. *Small.*
- **Risk:** the order of blending must stay (vertex numbers ascending); the float comparison of sums must be used for the key too (room offset + position, -0 equals 0).
  Held by `PortalShadeMatchTests`, `ShadeMatchSignatureTests` and the "Shading" level of the goldens. **Confidence:** high.
- **Benchmark:** two rooms of 10/20/32 sectors with a full floor portal; then a grid of 100 rooms; compare all colours bit for bit.

### 5. Putting vertically connected rooms first
- **When:** levels with at least 255 rooms where such a room lies beyond 255 (`RearrangeVerticalRooms`, default on; TR1 to TR5, TRNG).
- **Where:** `D/LevelData/Level.cs:505`. The sort key builds the full list of vertically connected rooms (`:37`) for **each of the 1024 room places**, and each list goes
  through every sector of the level. Also for each NG trigger parameter that is a room (`D/NG/NgParameterInfo.cs:404`) and for the pathfinding preview.
- **Estimate now:** 300 rooms of 10x10: 0.5 s. 400 of 20x20: 2 to 4 s. 1000 of 32x32: 15 to 30 s. **After:** below 30 ms.
- **Change:** build a `HashSet` once before the sort. *Tiny: two lines.* **Risk:** none, the sort is stable.
  `EngineRulesGoldenTests.Rooms.cs` and `CompiledPathfinding` call it. **Confidence:** high.
- **Benchmark:** `GetRearrangedRooms` with 300/600/1000 rooms; compare the arrays.

### 6. Pictures with 256 colours (TR1, TR2, TR3, TRX)
- **Where:** `C/Textures.cs:310-364`, `D/Utils/ImageQuantizer.cs:158, 985`. Not used by TRNG.
- **Why slow:** each pixel is read with `GetPixel` of Windows, and makes a new object with a `BitArray`; then a tree search for each pixel.
- **Estimate now:** 100 pages 3 to 5 s and 1 GB garbage. **After:** 0.3 to 0.5 s (10x).
- **Change:** read the bytes directly, remember colour -> palette number. *Small.* **Risk:** the tree must get the pixels in the same order. Held by the goldens.
  **Confidence:** high. **Benchmark:** 16/64/128 pages; compare bytes and palette.

### 7. Imported geometry in rooms
- **Where:** classic `C/Geometry/ImportedGeometryVertices.cs:26`, TombEngine `C/TombEngine/Rooms.cs:514`.
- **Why slow:** each corner of each triangle is compared with all vertices of the room so far. TombEngine also calculates the light of each corner first (`:489`).
- **Estimate now:** 5,000 triangles in a room 0.1 s; 50,000 triangles 5 to 10 s, growing with the square. **After:** 0.1 s.
- **Change:** a dictionary from position and colour to the first vertex. *Small.* **Risk:** -0 and NaN must compare like today; the first vertex must win.
  Held by `ImportedGeometryVerticesTests` and the "ImportedGeometry" level. **Confidence:** high.
- **Benchmark:** 5k/20k/50k triangles; compare vertex and index lists.

## Part 2: opening a level

### 8. A colour palette for every texture, although only one panel shows it
- **When:** every opening of a level, each new texture, each reload; also batch builds and the tools that read a level.
- **Where:** `D/LevelData/LevelTexture.cs:155` -> `D/Utils/ImageC.cs:327` `CalculatePalette`. Used only by the palette panel (`PaletteViewModel.cs:50`).
- **Why slow:** the picture is copied to a Windows bitmap, and the ColorThief library, as far as its compiled file shows, reads it with `GetPixel` (it has no `LockBits`).
- **Estimate now:** 0.2 to 0.4 s for 512x8192, 1 to 2 s for 4096x4096; textures load in parallel. With 20 large textures 2 to 8 s of opening. **After:** 0.
- **Change:** calculate it when the panel first asks. *Small.* **Risk:** `ImageC` is a struct that shares its palette list, so the "not calculated yet" mark must be
  shared too; the panel waits once. No test for the time; a palette test is needed. **Confidence:** place high, seconds unknown.
- **Benchmark:** load of a 256x4096, 512x8192 and 4096x4096 texture with and without (here through the Linux drawing library, so again on Windows).

### 9. All rooms are lit twice when a level opens
- **Where:** `D/LevelData/IO/Prj2Loader.cs:1247` lights all rooms in high quality on all cores; then `TombEditor/Commands/LevelFiles/LevelFileServices.cs:162` lights
  all again, **one after another in the window thread**, in the preview quality (default: low). The result of the first pass is thrown away. Same after a PRJ import (`EditorActions.cs:3708`).
- **Estimate now:** 1 to 5 s for a big level, window frozen for the second pass. **After:** only one parallel pass: 0.3 to 1 s.
- **Change:** give the wanted quality to the loader and drop the second pass. *Small.* In a batch build the first pass is wasted as well, as the compiler lights again (`C/Rooms.cs:34`).
- **Risk:** other callers of the loader need the high quality; events of the second pass must still come. **Confidence:** high.
- **Benchmark:** one pass serial, one parallel, on 100/300 lit rooms.

### 10. Imported geometry is loaded one after another
- **Where:** `D/LevelData/LevelSettings.cs:753-773` (the code has a TODO for it). Textures and wads are already loaded in parallel.
- **Estimate:** many or large models: several s, about 3x less on 4 cores. *Medium*: which texture is loaded first must stay, and the Assimp library must be safe in threads.
  **Confidence:** medium. **Benchmark:** 20 generated OBJ files with 20k triangles.

## Part 3: building a TombEngine level (items 3, 4 and 7 count here too)

| # | What | Where | Estimate now | After | Change, size | Risk, held by |
|---|---|---|---|---|---|---|
| 11 | Texture info of each face: on a miss all children of all similar areas are tried; a new `HashSet` for each area | `C/TombEngine/TombEngineTexInfoManager.cs:733, 823, 394` | many different faces (UV mapped models): 100k triangles 30 to 60 s; tiled rooms 1 to 3 s | 1 s | index by exact corners and texture; medium | last blend mode written to the parent wins, parent grows; packing goldens |
| 12 | Material pictures (normal, height, roughness ...) are read and decoded again for each group and **each animated set** | same file `:1157`, called `:1525-1536` | 50 sets x 5 pictures of 2048 x 2048: 10 to 25 s | 0.5 to 1 s | one cache for the whole layout; small | warnings now come once per group and must be repeated; peak memory (see memory 2) |
| 13 | Overlaps of boxes: all pairs | `C/Pathfinding/PathfindingGenerator.cs:560` | 50k boxes 15 to 25 s, 10k below 1 s | 0.2 s | grid over X and Z, tested in ascending order; small to medium | order of overlaps; pathfinding goldens |
| 14 | Zones: lists searched by going through | same file `:777, 810` | 20k boxes: several s | 0.05 s | mark arrays; small | order of the stack stays; pathfinding goldens |
| 15 | List of all texture infos copied for each room and each mesh | `C/TombEngine/Rooms.cs:1057`, `Wad.cs:131` | 4000 x 100k infos: 5 to 8 s and 3 GB garbage | 0 | make it once; tiny | none; compiled output goldens |
| 16 | Texture pages written as PNG one after another | `C/TombEngine/Textures.cs:248` | 10 to 20 maps of 4096 x 4096: 3 to 10 s | up to 4x less | encode in parallel, write in order; small | more memory: limit to 2 or 4 at a time; goldens |

TR4 and TRNG allow only 2048 boxes, so 13 and 14 save only some 10 ms there. **Confidence:** 13 to 15 high, 11, 12, 16 medium (seconds depend on the level).
**Benchmarks:** 11: 20k/50k/100k triangles with different corners. 12: 5/25/50 sets with 4 pictures of 1024 x 1024 and 2048 x 2048. 13, 14: grid levels with 2k/10k/50k boxes.
15: 500/2000/4000 meshes x 10k/100k infos. 16: encode 4 and 16 pages, serial and parallel. For each one compare the full output.

## Smaller ones (2x to 5x, or little time)

| What | Where | Estimate |
|---|---|---|
| Classic: texture infos written with `ElementAt(i)` of a sorted dictionary, twice; go through `Values` instead (tiny change) | `C/Util/TexInfoManager.cs:1163, 1224` | 8k infos 0.4 s, 32k 5 s -> 0. **Counts for an asset-heavy TRNG level** |
| Boxes: each sector grows its box again; flat rooms area x area | `PathfindingGenerator.cs:90, 217` | 0.2 to 3 s; 4x in parallel, more with a cache; also the preview |
| Page packing tries every full page again for each texture; remember which size failed on a page | `C/TexturePacking/PagePacker.cs:30`, `D/Utils/RectPackerTree.cs:22` | 8k textures, 100 pages: 0.3 to 1 s -> 0.1 s |
| Map of all sounds built again for each sound source, trigger or label | `D/LevelData/LevelSettings.cs:152, 937`, `D/Wad/WadSounds.cs:82` | 0.1 to 0.5 s |
| Aggressive floor data packing sums all keys for each new sequence (option off by default) | `C/FloorData.cs:355` | 1 s |
| Classic bump maps, one pixel at a time | `D/Utils/ImageC.cs:349` | 100 pages 0.5 to 1 s |
| `HasAlpha` for each face, material name searched in a list | `C/TombEngine/Rooms.cs:227-579`, `Wad.cs:85-90` | 0.2 to 2 s |
| `Console.WriteLine` for each animated polygon, left from debugging | `C/TombEngine/Rooms.cs:1072` | ms to 0.5 s in a console |
| Removing a texture lights every room again | `D/LevelData/Level.cs:527` | 1 to 5 s, seldom |

## Only possible with other bytes in the file (the level itself stays the same)
- **TR4/TR5/TRNG compression** (`C/Tr4.cs:186`): the highest zlib level, one core for each of the four blocks. 128 to 254 pages take an estimated 1 to 4 s. A lower level is 2x to 4x
  faster and gives a file a few percent larger. Cutting a block in parts for all cores also gives a valid zlib stream. After item 2 this is what is left at the end of a build.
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

**M4. Large garbage in each build.** (a) TombEngine item 15: 800 KB x rooms and meshes, up to 3 GB for each build. (b) Item 6: about 150 bytes for each pixel, 1 GB at 100 pages.
(c) Item 1: two texts for each comparison, 10 million comparisons are about 1 to 2 GB of short-lived objects. Each goes away with its speed finding. Cost: pauses of the collector during the build.

**M5. Opening a level: each picture is held three times for a moment.** Item 8: decoded bytes, a Windows bitmap and the pixel array of ColorThief: for 4096 x 4096 64 MB + 64 MB + 64 MB,
several at once. Goes away with item 8.

**M6. Peak of a classic build: 250 to 400 MB at 254 pages.** Room, object and bump pages stay after they were copied to `_texture32Data` (66 MB twice), the 16-bit copy (33 MB),
the compressed blocks grow by doubling and are copied with `ToArray` (`D/Utils/ZLib.cs:17`), all samples in memory. Cure: drop the pages after the copy; hand over the
stream, not an array. *Small.* It matters only on small computers, and for batch builds.

**M7. Collector called by hand.** These calls stop everything for 50 to 500 ms on a big level, mostly in the window thread: `LevelFileServices.cs:144, 168, 216` (after new, open and **each save**),
`LevelBuildServices.cs:268`, `EditorActions.cs:2648, 3712`, `EditorLevelBuilder.cs:115`, `ViewCatalog.cs:117, 119`. After M1 to M4 most have no reason left. See [garbage-collections.md](garbage-collections.md).

Pooled buffers: a buffer from `ArrayPool` can be longer than asked and holds old bytes, so each write must use the real length; do not share one between the four tasks of `Tr4.cs`.

## Measuring a whole build
- **Program:** Release console program. Argument: any `.prj2`. It opens the level (`Prj2Loader`), builds it with the old and the new code **by turns**, at least 5 pairs, the
  first pair shown apart, and prints the median, the seconds saved and the percent. It has to run on Windows with a real level; sounds, dithering and fonts then count fully.
- **Old and new in one process:** two builds of the compiler library, each in its own `AssemblyLoadContext`, so nothing in the repository changes. If that fails: two processes by turns.
- **Steps:** the progress messages of the compiler give the borders (wads, light, rooms, portal colours, packing, pathfinding, floor data, texture pages, sounds, compression and writing).
  The compression tasks run at once, so each gets its own time, and only the longest one counts for the total.
- **Same output:** both files compared byte by byte. TRNG: the header has the engine version, no difference is expected, and any one is an error. TombEngine: compiler version and a hash of the
  computer name; the same inside one process.
- **Also:** peak memory of the process, bytes allocated, collections of generation 2.
- **Levels:**
  - **Large TRNG (first):** about 150 rooms of 10x10 to 20x20, spread over the whole old map (0 to 100 sectors), stacked and side by side with portals, slopes, flip rooms, water; 12 level textures of
    256x8192 and 512x8192, bump maps, 25 animated sets (4 with UVRotate); 3 wads with 150 moveables and 250 statics (about 100,000 polygons, 3,000 pictures), 1,500 placed objects, 800 samples in 40 folders.
  - **Middle TRNG:** a third of it. **Large and middle TombEngine (second):** the same shape, plus materials and two imported models of 20,000 triangles.
  - Generated levels are a stand-in; every number must say so. Here on Linux the resampler does not run, so samples are in the right format and that step is marked "not measured".
- **Before the fixes:** first only the old code with the steps, to see which items are worth a prototype. Prototypes in this order: 2, 5 and `ElementAt` (tiny and safe), then 1, then 4.

**Which gains add up (they are in different steps):**
- TRNG build: 1 (wads, rooms) + 4 (portal colours) + 5 (start) + 7 (rooms) + 3 (sounds) + `ElementAt` (writing) add up.
- Item 2 runs beside the 32-bit compression: it saves only until the 32-bit task becomes the longest. So 2 and the compression level **overlap**.
- TombEngine build: 11 + 12 + 13 + 14 + 15 + 16 + 4 + 7 + 3 add up; 15 and M4a are the same change.
- Items 8, 9 and 10 make **opening** faster, not building; in a batch build they count once for each level. 8 and M5 are the same change.
- No number for the whole build may be the sum of these estimates; only the program above gives it.

## Looked at and fine
- Room lighting (done before), room geometry, `ObjectCounts`, portals, edge padding, alpha of areas (parallel), merging of vertices, sprites, cameras, sound sources (but the map, see table).
- Wad meshes: found again by hash, so equal meshes are done once; animations and frames. Clean-up of equal pictures (hash, about 0.1 s). The NG header and tables.
- Floor data and collision of both compilers, averaging of normals, property script, structure writers. TR5 sample compression (parallel).
- Reading of `.prj2` rooms and faces, and of old `.prj` files: linear, small objects only. Writing of `.prj2`: fast (but M3). Comparing of picture bytes (`HasAlpha`, `CopyFrom`) already uses SIMD.
- Oddities seen, not performance: `Prj2Writer.SaveToPrj2(filename, ...)` ignores its filter; `TombEngineTexInfoManager.cs:1272` loads the normal map where the bump path was checked.
- Not read: `TombEngineConverter`, `LegacyRepair`, `LevelFileMove`; loading of wads belongs to another area.
