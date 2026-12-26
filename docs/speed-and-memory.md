# Speed and memory: the plan

Faster builds, opening and editing with the same output, and less memory. Nothing of it is built. It comes after the rework of the room geometry (order of 2026-12-25; see
[work-plan.md](work-plan.md)). The details, with the places in the code, the causes, risks and tests, are in the folder [speed](speed).

**Nothing is measured yet.** The files in the folder hold estimates from reading the code, which can be off by two or three times. Measure first, and give no number to anybody that does
not come from a measurement.

What is promised: levels and wads stay the same byte for byte, unless an entry says otherwise and the maintainers agreed.

## 1. Building a level ([level-builds.md](speed/level-builds.md))

| What is slow | Games | Size |
|---|---|---|
| The texture of each face is searched in all animated textures and texture areas | TR1 to TR5, TRNG, TRX | M |
| Colors of the vertices where rooms meet: each vertex is compared with all of the other room | all | M |
| Dithering to 16 bit calculates about eleven results for a pixel and keeps one | TR2 to TR5, TRNG, TRX | S |
| Sound samples are converted one after another, all again at each build | all with converted samples | M |
| The texture list is written by position from a sorted list | TR1 to TR5, TRNG, TRX | S |
| Rearranging of vertical rooms, only with that option and rooms beyond the limit | TR1 to TR5, TRNG | S |
| The plugin file is read for every question about a trigger | TRNG | S to M |
| The texture of each face, and the material pictures that are decoded again for each animated set | TombEngine | M |
| Overlaps and zones of the pathfinding boxes | TombEngine | M |

## 2. Opening, saving, importing and exporting ([wads-models-textures.md](speed/wads-models-textures.md))

| What is slow | Size |
|---|---|
| Export of many rooms as a 3D model | S, needs a reference file first |
| Import of a large 3D model in WadTool | S |
| Opening a level: a color palette of every texture, which one panel uses for one texture | S to M |
| Opening a level: imported models are read one after another | M |
| Opening a level: all rooms are lit twice, and the content browser is built three times | S |
| Conversion of a wad to TombEngine, copies of many objects | S to M |
| Saving a wad, opening an old one | S |

## 3. Editing ([tomb-editor.md](speed/tomb-editor.md), [3d-view-and-panels.md](speed/3d-view-and-panels.md))

| What is slow | Size |
|---|---|
| Deleting or merging rooms, deleting many objects, undo of a paste or over several rooms | M |
| Paste or duplicate of rooms: all textures and sounds are read from the disk again | M, needs tests first |
| Removing one texture builds every room again | M |
| Find textures; the group texture tool on walls | S |
| Content browser: search and filter | M |
| Adding, deleting, renaming or undoing a room builds the whole 3D scene again | M |
| The search window at each key; the 2D map with very many rooms | S to M |
| A selected object and the fly mode in a very large level | S |
| The trigger window reads the plugin files of TRNG at every change of a field (`TriggerWindow.UpdateDialog`, `NgParameterInfo.GetPluginRange`). Reading them once for each opening is enough | S |

## 4. TombIDE and WadTool ([tombide.md](speed/tombide.md))

| What is slow | Size |
|---|---|
| Publishing a game. The zip may differ in its bytes, not in its content | M |
| "Type First Available ID" with many IDs | S |
| New project, engine update, plugins: a wait for the disk after each file | M, in IDEKit |
| Selecting a level loads its wads, textures and sounds only for their names | S to M |
| Trees with many open rows; "Go to symbol in workspace"; the outline of a very large script | S |

## 5. Memory

| What | Cure |
|---|---|
| **The old level stays in memory after another one is opened**, held by a few leftover references ([garbage-collections.md](speed/garbage-collections.md)) | a few lines, with a test that the level is gone |
| A TombEngine build fills a pool of buffers that is probably never emptied | a limit |
| The peak of a TombEngine build | work page by page |
| Undo steps keep old wads and textures alive after a reload | drop them and read them again at an undo, which then shows the new file |
| The mesh editor copies the whole mesh for each stroke | keep what changed |
| Saving holds a file two or three times | one line each |
| Graphics buffers that are kept after an upload; pictures of the Game page in full size; scripts kept by symbol queries | small |

## 6. The seven forced garbage collections ([garbage-collections.md](speed/garbage-collections.md))

Those at save and at a new level go. Those at opening and importing run too early, while the old level is still held: first the leftover references, then at most one gentle collection later.
Those after a build move behind the end of the dialog. The one of the batch build stays, a few lines later.

## 7. Order

1. A tool that times whole builds of any level, and the best candidates of each area.
2. Level builds: dithering, room sort and texture list, then the texture search, the colors at portals and the samples.
3. The old levels in memory and the forced collections.
4. Editing: delete, paste, undo, content browser, 3D scene, 2D map.
5. The rest in small groups.

For the team: the same large level, built by the last WinForms release, by the WPF version before this work and after it, on the same computer, in Release, several times, with the median, and the files
compared byte by byte. One level for the classic engines and one for TombEngine.

## 8. To decide

A lower or parallel zip compression would write TR4, TR5, TRNG and TombEngine levels faster, but the file would no longer be the same byte for byte. It is kept apart from everything above.

Lighting rooms only in the lighting mode stays for now (2026-12-25). A single edit is lit fast enough to do it always, but a whole level still takes seconds. Measure again after this work,
and then decide whether the rule still has a purpose.
