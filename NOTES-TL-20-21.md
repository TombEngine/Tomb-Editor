# NOTES: TL-20 and TL-21, the lean seams and the imported geometry seam

Items TL-20 (seams S10, S11, S16) and TL-21 (seam S15 with golden G8) of `docs/tomblib-architecture.md`. Branch
`agents/TL-20-21`, cut from `e94866190`. No agent command was added or changed: the items only reshape TombLib code and
tests. Built and tested on Linux only.

## What was built

Commits, in order:

1. **TL-20: `Decode the embedded texture pages of TombLib without System.Drawing`** (S16).
   `ResourcesC` no longer hands out GDI+ `Bitmap`s. `ResourcesC.LoadFontPage()`, `LoadSkyPage()` and
   `LoadTr5ExtraPage()` decode the embedded PNG with `ImageC.DecodeTexture` (the managed decoders, the same pixels on
   every platform) and return a new `ImageC` on each call, because callers may draw on the page they get.
   `LevelSettings.LoadFontTexture`, `LoadSkyTexture` and `LoadTr5ExtraSprites` call them instead of converting a
   bitmap with `ImageC.FromSystemDrawingImage`. The `SystemDrawing` platform exception of `ResourcesC/ResourcesC.cs` is
   gone from `TombLibLayerExceptions`.
   - The plan said `ImageC.FromStream`; `DecodeTexture` is used instead because it never falls back to GDI+, so the
     pages have one set of pixels everywhere and `ResourcesC` stays platform-neutral. For these three files both give
     the same result (they state no gamma, so `FromStream` reads them with the same managed decoder on Windows too).
   - Pixel equality with the old GDI+ path, checked by reading the files: `pcsky.raw.png` and `Extra.Tr5.pc.png` are
     8-bit RGB with no `gAMA` chunk; `Font.pc.png` is 8-bit RGBA whose alpha is only 0 or 255 and whose transparent
     pixels are black, so the GDI+ copy (`new Bitmap(bitmap)` draws onto a transparent 32bppArgb bitmap) gave the
     same bytes. The Linux G7 goldens (`Embedded.Linux.txt`, `Embedded.txt`) and every G4/G5 golden are unchanged.
   - Tests: `Tests/TombLib.Tests/ResourcesC/ResourcesCTests.cs` (each load is an image of its own; runs on Linux).
     `InputAndCoreMigrationTests.EmbeddedReferenceTexturesRemainUsableAfterTheirStreamsClose` (TombEditor.Tests) is
     deleted: it tested that the cached bitmaps outlive their streams, which no longer exist; the pixels are locked by
     G7. The comment of the G7 embedded test now names the managed path.
   - S10 and S11 needed no content change: the Vulkan renderer had already removed `Material.SetStates` (the class is
     plain data with the four name constants) and `IRenderableObject` has no members; `TombLibLayerMap` already places
     both in Core, so they move with TL-22.
2. **TL-21: `Lock the compiled output of imported geometry in golden tests`** (G8, its own commit, first).
   `CompileLevels` (Tests/Shared/Characterization) gets a fourteenth level, `ImportedGeometry`, so the G4 and G5 tests
   compile it for every classic version and for TombEngine. An OBJ model (a box with vertex colors and the `Stone`
   texture, a pane with the `TeBlDS_Glass` material, which the Assimp importer makes additive and double-sided) is
   written to a temporary folder with its two PNG textures and imported while the level is built; the folder is
   deleted again, as the geometry keeps meshes and textures in memory. The hall places it four times (vertex colors;
   lights in the room with rotation, scale 1.5 and sharp edges; tint as ambient with X rotation and roll; no lighting
   with a tint, from a second import without mapped UVs), under a light that reaches imported geometry and one that
   does not. The second room holds a geometry whose file is missing (no model), which the compilers skip.
   New goldens: `Tests/TombLib.Tests/LevelData/Compilers/Goldens/ImportedGeometry.classic.txt` and
   `.../TombEngine/Goldens/ImportedGeometry.tombengine.txt`. Run three more times on Linux without a difference.
   The Windows whole-file goldens of this level (`ImportedGeometry.classic.windows.txt`,
   `ImportedGeometry.tombengine.windows.txt`) are not written yet; their tests report inconclusive until a Windows run
   with `TE_UPDATE_GOLDENS=1` writes them, as for the other levels.
3. **TL-21: `Place the submeshes of imported geometry below the renderer`** (S15, content).
   `Graphics/Submesh.cs` (a material with its triangle indices) is mapped to Core next to `Material` in
   `TombLibLayerMap`, which removes the last layer exception of `LevelData/ImportedGeometry.cs`. The model property
   gets its XML documentation.
4. **TL-21: `Rename ImportedGeometry.DirectXModel to LoadedModel`** (S15, rename only, 19 files, 47 lines).
5. **Docs and these notes**: `docs/tomblib-architecture.md` gets "Done" notes for TL-20 and TL-21 under the seam table
   (4.4), the G8 row (5.2), the imported geometry trap (5.3), status lines for TL-20 and TL-21 (6), the analysis rule
   that named `DirectXModel` (7) and the open point on headless compiles (10).

### Why S15 is smaller than the plan

The plan was written before the Vulkan renderer merged. It proposed an `IImportedGeometryModel` interface in LevelData
plus a factory delegate that the device manager sets, with the SharpDX `Model`/`ImportedGeometryMesh`/`DirectXTexture`
moving to `TombLib`. The renderer already did the substance: `ImportedGeometry.Model` is plain CPU data (vertices,
indices, submeshes by material, bounding box, triangle count, CPU picking), `Update` loads it without a device, there is
no `ImportedGeometry.Device` and no `DirectXTexture`, and the renderers (`TombEditor.Core/Rendering`,
`TombLib.Rendering`) build their GPU buffers from that data. An interface and a factory would now be indirection with a
single implementation, so they were not added. What was left was the layer placement of `Submesh` and the misleading
property name.

Behavior note (not caused by these items): since the renderer change a headless compile includes imported geometry
whose file loads (the plan said it was skipped). G8 locks this current behavior.

## Checks run (Linux)

- Full solution build (`dotnet build "Tomb Editor.slnx" -c Debug -p:Platform=x64`): 0 errors at the tip, also with
  `--no-incremental`. No warning in a touched line; the warnings left in touched files were there before
  (`ImportedGeometryTests.cs` CS8602 at the texture read, `Panel3DPicking.cs` CS8602, `EditorActions.cs` CS8073,
  `LevelSettings.cs` CA2022).
- `newfail.sh` over TombLib.Tests (828 passed of 964), TombEditor.Core.Tests (40/85), TombIDE.Core.Tests, WadTool.Tests
  and TombEditor.Tests: no failure outside `Tools/CloudSession/linux-test-baseline.txt`.
- Tests that ran and passed on Linux: the layering tests (`TombLibLayeringTests`), `ImageDecodingGoldenTests` (G7),
  `ResourcesCTests`, `ImportedGeometryTests` (non-Vulkan ones), `ClassicCompiledOutputGoldenTests` and
  `TombEngineCompiledOutputGoldenTests` (G4, G5 and G8, portable parts; four runs, no flicker).
- The G1 to G7 and pathfinding goldens are byte-identical to the base (the update run rewrote the existing G4/G5 files
  with CRLF only; they were restored and the new goldens committed with LF).
- `Tools/` was searched for `DirectXModel`: no use.

## Not verified

- Anything on Windows: the GDI+ equality of the embedded pages is by reading the files, not by a Windows run; no
  `Embedded.Windows.txt` G7 golden exists yet.
- The Vulkan tests of `ImportedGeometryTests` (need `TOMBEDITOR_VK_VALIDATION=1` and a device).
- Nullable: `LevelSettings.cs` (three lines changed), `Rooms.cs`, `TombEngine/Rooms.cs`, `ImportedGeometryInstance.cs`,
  `EditorActions.cs` and the other files of the rename got no `#nullable enable`: they are legacy files where the
  directive would surface many warnings unrelated to a three-line or rename-only change (the same call as AG-23 made
  for `LevelSettings.cs`). `ResourcesC.cs`, `ImportedGeometry.cs` and `RoomGeometryStatistics.cs` already had it.

## Check on Windows

- Run `TombLib.Tests` with `TE_UPDATE_GOLDENS=1` once for
  `ClassicCompiledOutputGoldenTests.TheCompiledFilesOfEveryClassicVersionAreWhatTheWindowsGoldenSays (ImportedGeometry)`
  and the TombEngine counterpart to write the Windows goldens of G8; review and commit them. Then run the whole
  project without the variable: the portable G8 goldens must pass as on Linux.
- `ImageDecodingGoldenTests.TheEmbeddedTexturesDecodeToThePixelsOfThePlatformGolden`: write `Embedded.Windows.txt`
  with `TE_UPDATE_GOLDENS=1` and check that its "level settings" lines equal the "(stream)" lines and the Linux golden.
- SMOKE in Tomb Editor (section 6 of the plan): add an imported geometry (OBJ with a texture), move it, check that it
  renders with its texture and vertex colors, pick it with the mouse (including the label in the 3D view and the
  triangle count), relight the room, and compile the level for TR4 and TombEngine with it; open the imported geometry
  browser and check its preview; place one with the object brush. Load a level whose imported geometry file is
  missing: the object shows as unloaded and the compile skips it.
- Level defaults: a new TR5 level compiles with the default font, sky and extra pages (they now come from
  `ResourcesC.Load*Page`); the texture dialogs that show the default font or sky look as before.
- WadTool is unaffected: open a wad, preview meshes and import a mesh (it does not use `ImportedGeometry`).

## Left out

- `ResourcesC.font` (the sprite font of the old renderer) has no production reader since the Vulkan renderer; only a
  TombEditor test and the G7 golden read it. Deleting it (and `font.bin`) changes the G7 golden, so it is left for a
  dead-code pass. `ResourcesC.font` and `ResourcesC.palette` keep their lower-case names, which this item did not need
  to touch.
- `IRenderableObject` has no reader (only `WadTexture` implements it, with an empty `Dispose`), and `Submesh.MeshBaseIndex`
  is never read: both are dead remnants of the SharpDX renderer, left for a dead-code pass rather than mixed into the
  seam commits.
- No file moves: the physical move of `Graphics/Material.cs`, `Submesh.cs` and `IRenderableObject.cs` is TL-22.

## Shared files (merge risk)

The rename touches `TombEditor/Controls/Panel3D/Panel3DPicking.cs` (one line) and `Panel3DLabels.cs` (four lines),
`TombEditor/EditorActions.cs`, `TombEditor.Core/Rendering/*`, the compilers' `Rooms.cs` files and
`Tests/Shared/Characterization/CompileLevels.cs`. A parallel lane that edits the Panel3D files may conflict on those
lines; resolve by keeping its change and the name `LoadedModel`.
