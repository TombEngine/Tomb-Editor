# Assets: wads, models, textures, sounds, catalogs

Read in the code on 2026-12-23, nothing was built or measured. **Every time and size is an estimate and can be off by two or three times. Measure before
you start and before you tell anybody a number** (see [the plan](../speed-and-memory.md)). The code has moved since, so look up a place by its name when the line is wrong.

Short names: `Data` = `TombLib/TombLib.Data`, `Comp` = `TombLib/TombLib.Compilers`.
The list is sorted by the time that users probably save. "Quadratic" = double the size, four times the time.

## Speed

### 1. Export rooms or meshes (OBJ, glTF, Collada, X3D)
- Where: `Data/GeometryIO/Exporters/Obj.cs:41-128`. The other formats go through the same code first
  (`Exporters/Assimp.cs`). Callers: `TombEditor/LevelResources/RoomGeometryFiles.cs`, mesh export of WadTool.
- Why slow: for each corner of all rooms together, the code searches from the start through a list of all different
  positions found so far. The same again for normals and for texture coordinates. Quadratic.
- Now: est. 1 room < 0.1 s; 20 rooms a few seconds; 200 rooms (about 1 million corners) many minutes or more.
- After: est. a few seconds for 200 rooms. Factor 100 and more for large exports.
- Change: three dictionaries (position + colour, normal, UV) that give the first index. Size: small.
- Risk: the order in the file must stay, so the first index must win. `-0` equals `0` today and a NaN never equals
  anything; the dictionary must do the same (add NaN each time). I found no test that holds the text of a larger OBJ
  file (only mesh exports in `Tests/WadTool.Tests`), so a golden file is needed first.
- Benchmark: `IOModel` with 1, 20, 100 synthetic rooms of 6000 corners each; export; compare the files byte for byte.
- Confidence: loops and callers read; time not measured.
- Next to it, smaller: `RoomGeometryExporter.ExportRooms` searches textures and materials in lists for each face and
  recomputes `UsedMaterials` for each texture page.

### 2. Paste or duplicate rooms in Tomb Editor
- Where: `TombEditor/RoomClipboardData.cs:128-137` (`CreateLevel`), called by `MergeInto`: paste, drop on the 2D map,
  two context menus. The copy writes **all** level settings, because `FilterLevelSettings` is not set (line 63).
- Why slow: a paste reads a small level from memory with `IgnoreWads = true` only. So it loads **every level texture from
  disk** (with its palette, see 3), **every imported geometry** (one after another, see 6) and every sound catalog of the
  level. Then `DependentLevelSettings.Copy` finds that the level already has them and drops the new copies.
- Now: est. close to the time that opening the level needs for textures + models: 1-3 s with some 2048 x 2048 textures, 10 s
  and more with hundreds of models. For each paste, on the UI thread.
- After: est. < 0.1 s when everything is already in the level (the normal case). Factor 10 to 100.
- Change: a load mode that sets path and options but reads no file. After that, read only those textures and models that
  have no equal one in the open level. Size: medium.
- Risk: `IgnoreTextures` as it is now does **not** set the path, so it cannot be used directly: the match would fail.
  `LevelTexture.Equals` also compares the bump and footstep grids, and loading may enlarge them to the picture; so for
  no match, load and compare again as today. Paste into another level must still load. I found no test that covers
  "nothing is read from disk". A test should paste into the same level and into another one, and compare the saved files.
- `ObjectClipboardData` is better (it writes only what the object uses) but pasting an imported geometry object still
  reads its model again (`IgnoreTextures` does not stop `ImportedGeometryUpdate`, `Prj2Loader.cs` ~795).
- Benchmark: level with 8 textures of 2048 x 2048 and 50 small OBJ models; `RoomClipboardData` round trip of 1 room.
  Without a window: the same `Prj2Writer`/`Prj2Loader` calls directly.
- Confidence: path read from paste to drop; time not measured.

### 3. Open a level: the palette of every texture
- Where: `Data/LevelData/LevelTexture.cs` (`Reload`, `image.CalculatePalette()`), `Data/Utils/ImageC.cs:327`.
- Why slow: each texture is copied to a GDI+ bitmap, and the ColorThief library reads it with `GetPixel`, pixel by
  pixel, into a list of bytes, to use only every tenth pixel. The result shows only in the palette panel, for the one
  selected texture (`PaletteViewModel.cs`).
- Now: est. 0.5-1 s of CPU per 2048 x 2048 texture, 2-4 s per 4096 x 4096. Textures load in parallel, so a level with ten 2048 x 2048
  textures waits about 2-3 s on 4 cores. Also at each reload of a changed picture and at each room paste (2).
- After: est. 0 at open when the palette is made at the first read; or about 10-50 ms per texture when the pixels come
  straight from the byte array.
- Change: make the palette at first use, in a holder that all copies of the `ImageC` struct share. Second step: give the
  sampled pixels to the quantiser directly. Size: small to medium.
- Risk: colours and order must stay the same; no test holds them. A new test should compare old and new on a few
  pictures. With "first use", the panel waits once per texture.
- Benchmark: `LevelTexture.Reload` for 1024 x 1024, 2048 x 2048, 4096 x 4096, with and without the palette call. **Needs Windows** (GDI+).
  On Linux only the part after `GetPixel` can be measured.
- Confidence: our code read; the inner loop of the library known only by the names in its dll.

### 4. Import a 3D mesh in WadTool
- Where: `Data/Wad/WadMesh.cs:689-712` (`ImportFromExternalModel`). Callers: mesh import, skeleton editor.
- Why slow: for each corner of each polygon the code looks through all vertices kept so far. Quadratic.
- Now: est. 20,000 vertices 3-6 s; 60,000 vertices 20-50 s. Low poly meshes of 500 vertices: nothing to feel.
- After: est. < 0.1 s for this step.
- Change: a dictionary from position to the indices with that position; the other comparisons stay as they are.
  Size: small.
- Risk: the first match must win (it decides the vertex order in the wad). Same care with `-0` and NaN. Held by
  `Tests/TombLib.Tests/GeometryIO/Importers` and the WadTool characterization tests, but with small meshes.
- Benchmark: synthetic grid as OBJ with 5k, 20k, 60k vertices; compare the bytes of the saved wad.
- Confidence: read.

### 5. Copy many objects between wads, convert a wad to TombEngine
- Where: `Data/Wad/Wad2.cs` `Add` -> `MergeSimilarTextures` (~250). Callers: `WadTool/Operations/WadObjectCopy.cs:Copy`,
  `WadEngineConversion.cs`, `TombEngineConverter.ConvertProject`.
- Why slow: for **each mesh** that is added, `MeshTexturesUnique` walks over all polygons of the whole destination wad.
  Then, for each polygon with a known texture, `textures.First(...)` searches the set from the start. Quadratic.
- Now: est. 300 moveables with 4500 meshes and 100,000 polygons: 3-10 s. One object into a large wad: 10-50 ms.
- After: est. < 0.2 s for that step.
- Change: keep one set and one dictionary (hash code -> first texture) for the whole batch and add the textures of each
  new object. Size: small to medium (the batch must know when the wad changes in another way).
- Risk: which of two equal textures wins depends on the order of the set and on the **hash code**, not on `Equals`; the
  dictionary must use the same key. Held by `WadOperationCharacterizationTests` and `Wad2GoldenTests`.
- Benchmark: wad with 50, 150, 300 moveables of 15 meshes; copy all; compare saved bytes.
- Next to it: every copy of an older moveable to a TombEngine wad loads the whole reference wad from disk again
  (`WadObjectCopy.Plan`, `WadEngineConversion.cs`). Keep it, keyed by path and file time. Est. 0.2-1 s per copy.
  The kept wad must never be changed by a caller.
- Confidence: read.

### 6. Open a level with many imported models
- Where: `Data/LevelData/LevelSettings.cs:753-775`. The code says itself "TODO Ideally we could load these concurrently".
- Why slow: every model file is read by Assimp, with its textures, one after another. Wads and level textures already
  load in parallel.
- Now: est. 20-100 ms per model; 200 models = 4-20 s.
- After: 3-4 times faster on 4 cores, more on 8. No 10x, but many seconds at each open.
- Change: import in parallel, share one load per texture file, then assign the results in the old order. Size: medium.
- Risk: the shared texture lookup, the order of `Textures`, and the order of the warnings. It must be checked that each
  thread has its own `AssimpContext`. Held in part by the PRJ2 goldens.
- Benchmark: 50 OBJ and 50 glTF files; 1, 2, 4 threads; compare the vertex data.
- Confidence: read.

### 7. Sound lists: the map of all sounds is built again for each sound
- Where: `LevelSettings.GlobalSoundMap` (`:152`) builds a sorted dictionary and a list at **every** read. These call it
  in a loop:
  - `Data/Wad/WadSounds.cs:62-93` (`GetFormattedList`): twice per sound id. Runs when the animation command editor or the
    static editor of WadTool opens with a reference level. Est. 1200 sounds 0.5-1 s; 4000 sounds 5-10 s.
  - `SelectedAndMissingSounds` (`:960`): once per selected sound. Level Settings reads it several times when the sound
    list fills **and at each click on a check box** of a sound. Est. 300 selected of 1200: 0.1 s per read; 1000 of
    4000: 1 s and more.
  - `SelectedAndAvailableSounds` (`:962`): once per selected sound, in **each level build**.
  - `WadTryGetSoundInfo` (`:937`): in `Data/NG/NgParameterRange.cs:253-262`, 256 to 1024 times for a list of a sound
    trigger (also at each change of a parameter there); once per sound source in a build; and in the 3D view
    **in each frame while a sound source is selected** (`Panel3DLabels.cs:216`). Est. 0.1-0.5 ms per call.
- After: est. all of them below 5 ms.
- Change: read the map once before the loop and use a dictionary (first step, very small). Later perhaps a cached map
  that is dropped when a catalog changes. Size: small.
- Risk: of two sounds with one id the first catalog wins; that stays when the same map is used. A cached map needs safe
  invalidation, so I suggest the first step only. Held by the compiled output goldens for builds; the lists need a test.
- Benchmark: settings with catalogs of 1200 and 4000 sounds; the four calls above; compare the lists.
- Confidence: read, callers checked.

### 8. Build a level: convert the samples
- Where: `Data/Wad/WadSample.cs:360-450` (`CompileSamples`). Used by both compilers and by the MAIN.SFX build of SoundTool.
- Why slow: for each sample: search the file in every folder, read, resample; one after another. The same file used by
  two sounds is converted twice. Nothing is kept for the next build.
- Now: est. 5-20 ms per sample that needs conversion; 500 samples = 3-10 s per build. Samples that are already in the
  right format cost only the read.
- After: est. 3-4 times faster in parallel; near 0 at the next build with a cache.
- Change: convert different files in parallel, results into an array by index; then a cache by path, size, file time, rate
  and bits. Size: medium.
- Risk: `NullSample` and warnings must keep place and order, so collect them per sample and report after. The resampler of
  Windows must give the same bytes from several threads: check this first. Held by the sample tests where they run.
- Benchmark: 300 wave files 44.1 kHz stereo -> 22 kHz mono. **Needs Windows** (MediaFoundation).
- Confidence: read.

### 9. Every change in the main window of WadTool
- Where: `WadTool/MainWindow.xaml.cs` `ShowDestinationTree` (~258-285), called at each `WadChangedMessage`: copy, delete,
  rename, move, undo, redo.
- Why slow: setting `Wad` fills the tree and `UpdateContent()` fills it again. Then the status text needs the number of
  textures and texture infos: two walks over all polygons, with a list of **all** texture areas and `Distinct()`.
- Now: est. 100,000 polygons 50-150 ms per action; a large wad 0.3 s and more.
- After: est. 5-10 ms. Factor about 10.
- Change: keep the counts per mesh and join only the sets; fill the tree once. Size: small to medium.
- Risk: the numbers in the status bar; the selection in the tree after the second fill must stay. No output file changes.
- Benchmark: `MeshTexturesUnique.Count` + `MeshTexInfosUnique.Count` on wads of 20k, 100k, 300k polygons.
- Confidence: read.

### 10. Save a wad
- Where: `Data/Wad/Wad2Writer.cs`, `WriteMesh` (`textureTable.IndexOf` per polygon) and `WriteSpriteSequences`
  (`spriteTable.IndexOf`; `WadSprite` is a struct without its own `Equals`, so each compare is slow).
- Now: est. 100,000 polygons x 2000 textures: 0.3-1 s; 1000 sprites: 0.1 s. After: est. < 20 ms.
- Change: dictionary to the first index. Size: small.
- Risk: the first index must win. Held by `Wad2GoldenTests`.
- Benchmark: save of wads with 100, 1000, 3000 textures; compare bytes.
- Confidence: read.

### 11. Open an old .wad or a game level as a wad
- Where: `Data/Wad/Tr4Wad/Tr4WadOperations.cs` ~133 (`oldWad.Meshes.IndexOf(oldMesh)`) and
  `TrLevels/TrLevelOperations.cs` ~107 (the same).
- Why slow: the search compares large structs with the slow built-in `Equals` (reflection). The caller knows the index.
- Now: est. 1000 meshes 0.3-1 s; 3000 meshes 3-8 s. After: 0 for this part.
- Change: pass the index. Size: small.
- Risk: two different meshes that compare equal would now keep their own index; the arrays inside are compared by
  reference, so this can only happen for the same mesh. The import goldens must hold the names.
- Benchmark: synthetic wad with 300, 1000, 3000 meshes.
- Confidence: read.

### 12. Pack textures (Consolidate textures, export with packed textures)
- Where: `Data/Wad/WadMesh.cs:350-383` (`CropTextures`): one new picture and one hash for **each polygon**, although many
  polygons use the same piece of texture; `PrepareForExport` walks over all materials for each polygon.
- Now: est. 50,000 polygons 0.3-1 s and hundreds of MB of short-lived pictures. After: est. 5-10 times faster.
- Change: remember the cropped texture by (source texture, rectangle). Size: small.
- Risk: none for pixels; equal pieces already end as one texture by their hash. Held by the characterization tests.
- Benchmark: 50,000 polygons on 500 pieces. Confidence: read.

### 13. Build a level with bump or normal maps
- Where: `Comp` `TexInfoManager.cs` ~945-985 with `ImageC.ApplyKernel`; `TombEngineTexInfoManager.cs` ~1335-1380.
- Why slow: several `GetPixel` calls per pixel, one texture after another. The extra maps of TombEngine (normal, height,
  roughness and so on) are also decoded one after another. Only levels that use them.
- Now: est. 0.2-0.5 s per 2048 x 2048 page. After: 4-10 times faster with row access and `Parallel.For`.
- Size: medium. Risk: rounding must stay; held by the compiled output goldens only if one has bump levels (check first).
- Benchmark: one 2048 x 2048 page for each filter. Confidence: read. Overlaps with the area `compile`.

### 14. SoundTool and sound preview: search the sample folders
- Where: `LevelSettings.GetRecursiveListOfSoundPaths` (~304). SoundTool calls it at each selection, each edit of the
  selected sound and each played sample; the animation preview at each played sound.
- Why slow: it walks through the whole folder tree on the disk each time, then `File.Exists` per folder and sample.
- Now: est. 1-5 ms on an SSD with few folders; 0.1-1 s on a network drive or with thousands of folders.
- Change: keep the list for a short time or watch the folders. Size: small. Risk: a new folder is seen later.
- Benchmark: trees of 10, 500, 5000 folders. Confidence: read.

## Smaller ones

| Where | What | Est. gain |
|---|---|---|
| `WadMoveable.ReplaceDummyMeshes` (75-125) | hashes all bone meshes again when nothing repeats | some ms per call |
| `WadMesh.Hash` | computed at every read; `Compilers/Wad.cs` and `WadMeshEdits.cs` read it | 10-100 ms per build |
| `WadMeshFiles.cs:110`, skeleton editor | `MeshTexInfosUnique.FirstOrDefault()`: walks the whole wad for one item | 50 ms per import |
| `Wad2Loader.LoadTextures` | textures are hashed one after another; could be parallel | 0.1-0.3 s per large wad |
| `Prj2GameSettings.Update` (Tomb IDE) | loads all wads, textures and models to change paths; needs the mode of 2 | seconds per level, seldom |
| Mesh editor, painting of effects | each painted vertex builds the whole vertex buffer again | felt from about 20k vertices |
| `Prj2Loader.cs` ~2093-2105 | three searches in the node list per trigger node | 10-50 ms per open |
| `LevelTexture.GetHashCode` | joins two strings per call; key in compiler dictionaries | small, but called often |
| `Exporters/Metasequoia.cs` ~75-95 | same search as in 1, but per mesh only | large single meshes |
| `WadTreeView.Select` | nodes x ids with `ToString` | 10-50 ms for large selections |
| `TrCatalog` name searches | linear search per call | only as part of a loop |
| Catalogs at start (TrCatalog, NG, nodes, Lua) | XML read once per program, the last two only when needed | est. 0.1-0.3 s once |

## Memory

### M1. Level textures at open (peak and garbage)
The palette call (3) makes for **each** texture: a GDI+ copy (4 bytes per pixel), a byte list that grows by doubling
(4-8 bytes per pixel) and a small array per sampled pixel (about 4 bytes per pixel). One 2048 x 2048 texture: est. 60-80 MB for
a picture of 16 MB; 4096 x 4096: 250-300 MB. Four at a time in parallel -> est. up to 1 GB peak for a moment, all of it in the
large object heap. Cure: the same change as in 3. A room paste (2) does all of it again **and** decodes all textures a
second time while the first ones stay in use.

### M2. Undo of the mesh editor (stays while the editor is open)
`WadTool/Undo.cs`, `MeshUndoInstance`: each stroke copies **all** lists of the mesh, also when one vertex changed. Mesh
with 100,000 vertices: est. 10-25 MB per step; 30 steps (default) 300-750 MB; the setting allows 1000 steps. Small game
meshes: nothing to feel. `AnimationUndoInstance` copies the whole animation in the same way. Cure: copy only the list that
the tool changes and share the others. Risk: a tool that changes a shared list in place would change the undo step, so each
tool must be checked. Size: medium.

### M3. Save a wad (peak)
`Wad2Writer.SaveToFile` writes the wad into a `MemoryStream` that doubles its size, then `ToArray()` makes one more copy
only to write it. A wad of 200 MB needs est. 450-700 MB for a moment. Cure in one line: `stream.WriteTo(file)`, which saves
the last copy (200 MB). Second step: write straight into the `.tmp` file, which is already there to protect the old file.
Risk: an error in the middle leaves a broken `.tmp`, never a broken wad. The bytes stay the same (`Wad2GoldenTests`).
`Prj2Writer.SaveToPrj2(filename)` has the same pattern.

### M4. Decode a picture (peak)
`ImageC.FromStream` holds the bytes of the file, the decoded picture and a second picture with red and blue swapped. For
4096 x 4096 that is 128 MB + the file, where 64 MB are needed; DDS has one copy more. Times the number of parallel loads. Cure:
swap in place when the decoder gives us its own array. Size: small. Held by the image decoder tests.

### M5. Samples in a build (peak)
`CompileSamples` holds all converted samples at once, which the callers need, but a file used by two sounds is read,
converted and held twice. Cure: one `WadSample` per path; it must not be changed later by a caller. Gain: only the
duplicates, est. some MB to some tens of MB. It comes for free with 8.

### M6. Smaller ones
| Where | What | Cure |
|---|---|---|
| `WadMesh.ToByteArray` for `Hash` | growing stream + `ToArray` per mesh and call | feed the hasher from a pooled buffer; hash only the written length, never the old rest |
| `MeshTexInfosUnique` (9) | list of all texture areas, est. 10 MB per 100,000 polygons, at each action | goes away with 9 |
| `CropTextures` (12) | one picture per polygon | goes away with 12 |
| `Obj.cs` | one small array per vertex, est. 48 bytes | struct; goes away with 1 |
| `VertexWeight` | two arrays per vertex, est. 100 bytes instead of 32; only skinned meshes | fixed fields; medium change |
| `TrLevelOperations` | the 32 bit texture map of the level is copied twice | read it once |
| Reference wad (5) | loaded fully for each copy | a cache saves garbage but **keeps** the wad in memory: use a `WeakReference` |
| SoundTool undo | each step holds a snapshot of all sounds, est. 0.2-0.3 MB for 1200 sounds | share unchanged sounds; low need |

No clear leak found, but I did not follow every event. The measurement should check the old wad after a reload (`WeakReference`).

## Only with a different output (not proposed)
- Palette from a smaller picture: faster, other colours.
- Stop writing the embedded copy of linked textures in a wad: smaller files, but older versions could not read them.

## Seen on the way (not speed)
- `Prj2Writer.SaveToPrj2(string, Level, Filter)` ignores its `filter`. No caller passes one there today.
- `Wad2Writer._filename` is static: two saves at the same time could mix the relative texture paths.

## Looked at and found fine
`ImageC.CopyFrom`, `HasAlpha`, `ReplaceColor`, area hash; image decoders; PNG writer; `Hash`; `WadTexture` (hash once);
zlib/LZ4 wrappers; undo history of the main window of WadTool (references, with limits); `WadTreeView.UpdateList` itself;
animation pose; imported geometry picking index and `BuildModel`; upload of the wad preview (pooled); colour painting in
the mesh editor; `LevelSounds.Of` apart from 7; parallel load of wads, catalogs and textures; undo speed, archive and sort
code of SoundTool; what the catalogs keep (est. a few MB).

## Not looked at closely
`ImageQuantizer.cs` (used by `Comp/.../Textures.cs`, area `compile`), `WadToolAnimatedTexturesContext`, `WadValidation`,
`MaterialCatalog`.

## Order for the measurements
On Linux: 1, 4, 5, 7, 10, 11, 9, 2 (without palette), 12, 6, M3, M4. On Windows only: 3 + M1, 8.
