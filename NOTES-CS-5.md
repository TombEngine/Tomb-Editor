# CS-5: compiler sharing step 5, texture and sprite packing

Item: `docs/tomblib-architecture.md` section 8, step 5. Share what is truly the same between
`LevelData/Compilers/Util/TexInfoManager.cs` and `LevelData/Compilers/TombEngine/TombEngineTexInfoManager.cs`, and between
`Util/SpriteAllocator.cs` and `TombEngine/TombEngineSpriteAllocator.cs`; keep each engine's output format per engine, each
real difference a named per-engine point. All files are in `TombLib/TombLib` (the compilers).

No agent commands: the item is compiler code only.

## Commits

1. **Lock the texture and sprite packing of both compilers** (tests only). What the existing goldens cover on Linux:
   - classic (G4): the object textures and animated textures as written, the UV rotate count, the sprite textures and the
     32-bit texture pages (pixels) are in the portable part. TR1 to TR3 8-bit pages and the font/sky go through GDI+ and are
     Windows only, but they are after the packing.
   - TombEngine (G5): the animated textures as written, the sprite textures, and the decoded pixels of every room, moveable,
     static, animated and sprite atlas (with normal maps) are in the portable part.
   - Not reached by the compile levels: zero and wide padding, pages that overflow, turned, mirrored and slightly moved
     animation frames, animated UV sets (avoided because the classic compiler resamples them through GDI+), wad textures
     remapped onto animations, areas out of bounds or too large, aggressive packing, fast mode, bump mapped tiles, alpha,
     sprites too large, duplicate sprites.
   - New `Tests/TombLib.Tests/LevelData/Compilers/TexturePackingGoldenTests.cs` drives the two texture managers and the two
     sprite allocators directly with one set of faces and sprites (built in the test) in 9 classic cases (TR4 default, no
     padding, wide padding, aggressive, fast mode, animated UV; TR3; TR2; TR5) and 5 TombEngine cases (default, no padding,
     wide padding, fast mode, animated UV; atlas size 512 to keep it small), plus sprites (classic pages; TombEngine atlas at
     padding 0, 8 and 32). Each golden writes which texture info each face gets and how it is turned, the texture infos and
     animated textures (classic: the written bytes in hex; TombEngine: every object texture with exact floats), the page
     counts, the sizes and pixel checksums of the pages and atlases, and the warnings. Goldens:
     `Tests/TombLib.Tests/LevelData/Compilers/Goldens/*.packing.txt`.
   - The classic animated UV case resamples through GDI+, so its pages are in a golden per platform
     (`Tr4UvRotate.packing.pages.Linux.txt`, `Golden.VerifyForPlatform`); everything else of that case is portable.
   - Ran five times on Linux without a difference.
2. **Share how the compilers place pictures on texture pages and atlases**. New folder
   `TombLib/TombLib/LevelData/Compilers/TexturePacking/` (namespace `TombLib.LevelData.Compilers.TexturePacking`):
   - `PagePadding`: the padding of a picture (left, top, right, bottom) and `Fit`, the padding fitted to the tile size (both
     managers, the TombEngine animated atlases and the TombEngine sprites had this copy). The parents of both managers keep
     their padding as a `PagePadding` (was `int[4]`).
   - `PagePacker`: first fit over pages of one size, a new page when nothing fits (both managers and the classic sprites).
   - `GrowingAtlas`: one atlas that grows by a step on both axes and places everything again (TombEngine animated atlases
     and sprites).
   - `EdgePadding.Extend`: the edge pixels repeated into the padding (three copies).
   - One `SpriteAllocator` (sprites collected once, by hash, ordered largest first) with the named point
     `SpritePackingRules`: `ClassicSpritePackingRules` (pages of 256, unpadded, first fit) and
     `TombEngineSpritePackingRules` (one padded atlas growing from 256). `TombEngineSpriteAllocator.cs` is deleted. The
     unused `GetTextureID` and the unused `priorityClass` parameter of both copies are gone.
   - Layering: `TombLibLayeringTests` gets a placement rule for `LevelData/Compilers/TexturePacking/` (no renderer or drawing
     types, no NLog).
3. **Share how the compilers look up texture infos and their animations**:
   - `TexInfoLookupRules.FindRotation`: the search of a texture info at each turn of the corners and the encoding of the turn
     (was `TestUVSimilarity` in both). The named point is how close two corners must be: `ClassicTexInfoLookupRules`
     (each corner within the margin per axis) and `TombEngineTexInfoLookupRules` (squared distances; summed over the four
     corners of a quad, per corner for a triangle).
   - `FaceCorners.Turn`: the turn of the vertex indices by that rotation (`CreateFace3/4` and
     `CreateTombEnginePolygon3/4`).
   - `AnimatedTextureVariations`: the ten shapes of a frame animation the lookup knows (quad, four triangles, mirrored).
4. **Share the child texture areas of the compilers' texture managers**: `ChildTextureArea` (texture info, corners relative
   and absolute, blend mode; made from a face, moved to another parent, placed under a parent elsewhere, copied, shifted) and
   `TextureAlpha.Resolve` (the alpha scan of a parent). The TombEngine field `TextureId` of the child is `TexInfoIndex` now.
5. **Move the shared sprite allocator next to the texture packing** (`git mv` of `Util/SpriteAllocator.cs` to
   `TexturePacking/`, namespace and usings only).
6. **Docs and notes**: section 8 status line, `docs/tomblib.md` (where the shared packing lives), this file.
7. **Review fixes**:
   - The classic goldens hold a warning that the texture manager builds by concatenating `Vector2` values, whose list
     separator follows the current culture, so the goldens failed on a non-English locale (checked: `de_DE` gave
     `<0. 200>`). The test now builds every texture manager description under the invariant culture through the new shared
     helper `Invariant.InInvariantCulture` (`Tests/Shared/Characterization/Invariant.cs`), the same switch
     `LevelTextDump.Create` makes. The goldens are byte-identical.
   - `ClassicSpritePackingRules`: the page size is a constant (256); the optional constructor parameter nothing passed is
     gone.
   - `TexturePacking/SpriteAllocator.cs`: the UTF-8 BOM carried over from `Util/` is dropped.

Every sharing commit left the texture packing goldens, the classic and TombEngine compiled output goldens (G4/G5, with the
ImportedGeometry level), the TombEngine collision goldens and the pathfinding goldens unchanged (checked after each
commit). No golden was regenerated after the first commit.

## What was not shared, and why

- **The parent areas and what works on them** (`ParentTextureArea`, `ParentAnimatedTexture`, `GetTexInfo`,
  `TryToAddToExisting`, `AddParent`, the internal `AddTexture`, `GenerateAnimTexture`, `PrepareAnimatedTextures`,
  `CleanUp`). They differ in how a parent is keyed, merged and searched (see the disagreements below): a shared parent would
  need a rule in nearly every method, which section 8 calls the wrong outcome. What they do alike to their children is shared
  (`ChildTextureArea`).
- **The formats**: `ObjectTexture` and `WriteTextureInfos` (classic 8.8 texture infos with the TR4/TR5 flags; TombEngine
  float UVs and atlas indices), `WriteAnimatedTextures`, the classic pages with bump pages (`BuildTextureMap`, emboss) and
  the TombEngine atlases with normal, material and emissive maps (`CreateAtlas`, sidecar loading, Sobel), and the `Result`
  structs (classic faces against TombEngine polygons; only the turn of the corners is shared).
- **The bump level of a parent**: the classic one only for TR4 and later, TombEngine always; small and tied to the two
  outputs.

## Disagreements between the copies (for the owner, not fixed)

Kept as they are, each as a named rule or in the per-engine code:

- **How close two corners must be** (now `TexInfoLookupRules`): with the five pixels of the animation lookup, the classic
  rule accepts each corner within 5 pixels on each axis; the TombEngine rule sums the squared distances of the four corners
  of a quad, so a quad whose corners are all 2 pixels off on both axes (sum 32 > 25) is not found as an animation in
  TombEngine but is in the classic compiler (the packing goldens show it: "first frame moved by two pixels"). Triangles are
  checked per corner in both, with a round margin in TombEngine and a square one in the classic compiler.
- **Areas out of bounds**: the classic manager ignores a face whose corners leave the texture or span more than 256 pixels,
  and resets a parent area larger than the tile; the TombEngine manager checks neither.
- **Remapping wad textures onto animations**: the classic manager finds a wad or imported texture whose pixels equal an
  animated level texture area and gives it the animation (`TextureSimilar`, with `RemapAnimatedTextures`). TombEngine has a
  copy of `TextureSimilar` (with a faster hash) that nothing calls, so it never remaps. Its `TexturePage` class is unused
  too.
- **Keys of a parent**: classic: the room flag, then the texture hash or `GetHashCode`. TombEngine: three destinations
  (room, moveable, static), then the same instance, then the absolute paths compared without case, then the hash.
- **Merging parents**: the classic manager moves the children in order and keeps the topmost flag; the TombEngine one moves
  them from the last to the first (swap-remove) and takes the blend mode of the last merged parent. The order of children
  decides which of two equal children a later lookup finds.
- **Lookup order in TombEngine**: candidates from a grid index of the children first (in hash set order), then a linear
  scan; the classic manager scans linearly. The copies of animation parents in TombEngine are not put into the grid, so
  their lookups always fall back to the linear scan.
- **Clean-up of duplicate areas**: same idea, other hashes (`Hash.FromByteArray` of the area against `GetHashOfAreaFast`),
  and the merged flag differs (topmost against blend mode).
- **Fixed-point corners**: the classic texture info packs the fraction as `frac * 255` into 8 bits. TombEngine computes its
  integer corners as `frac * (tileSize - 1)`, which overflows the 8 fraction bits for its 4096-pixel tiles; TombEngine
  writes the float UVs, so the integers only feed `GetRect` and a Debug check.
- **Padding inside TombEngine**: an animated atlas reserves at least 1 pixel of padding when the level padding is 0, but the
  atlas builder then fills none (`forceMinimumPadding: false`), so that pixel stays empty. A TombEngine sprite is copied at
  the full level padding even where the padding was fitted smaller for a sprite almost as large as the atlas, and the whole
  sprite picture (not its area) is repeated into the padding; sprites are always whole pictures today, so only the first can
  happen.
- **Page size of the classic packer**: classic parents are packed on pages of 256 pixels while their padding is fitted to
  the tile size of the engine catalog (`Limit.TexPageSize`); they agree as long as the catalogs say 256.
- **A top without padding** (`PagePadding.Fit`): when an area is taller than the tile, the classic compiler keeps a top of
  zero and TombEngine splits the negative space. Unreachable in practice (areas are at most a tile); the classic call passes
  `unpaddedTop` for its topmost areas and for a padding of zero, which is exactly its old formula.

## Nullable

The new files under `TexturePacking/` have `#nullable enable` and no warnings. The large legacy files that were edited
(`TexInfoManager.cs`, `TombEngineTexInfoManager.cs`, the two `Textures.cs`) did not get the directive: enabling it there
would raise warnings in hundreds of untouched lines (as for `FloorData.cs` in CS-3). The full solution build has the same
warning count as the base commit (963), none new in touched files.

## Tests run on Linux

- Full solution build: 0 errors, 963 warnings (the base commit has 963).
- `Tools/CloudSession/run-tests-linux.sh TombLib.Tests` with the texture packing, compiled output, collision, pathfinding
  and architecture tests, after every commit: all pass (the `WindowsGolden` tests end inconclusive off Windows, as before).
- After the review fixes: `TexturePackingGoldenTests` with `LANG=LC_ALL=de_DE.UTF-8`: 17 of 17 pass; the
  `LevelData.Compilers`, `Architecture` and `RepositoryHygiene` tests of TombLib.Tests: 135 passed, 0 failed, 29 skipped.
- `newfail.sh` over TombLib.Tests, TombEditor.Core.Tests, TombIDE.Core.Tests, WadTool.Tests: see the end of this file.

## To check on Windows

- `TombLib.Tests`, filter `TexturePackingGoldenTests`: the portable goldens were written on Linux. They hold no GDI+ output
  and no transcendental math (the TombEngine Sobel filter uses square roots, which are exact), so they should pass as they
  are. `TheClassicAnimatedUvPagesAreWhatThePlatformGoldenSays` ends inconclusive until its Windows golden is written: run it
  once with `TE_UPDATE_GOLDENS=1` and commit `Tr4UvRotate.packing.pages.Windows.txt` (it holds the GDI+ bicubic resampling
  of the animated UV pages). The goldens no longer depend on the locale of the machine.
- `CompiledOutputGoldenTests` (`WindowsGolden` category) as in NOTES-TL-14-15: when the Windows goldens are written, they
  can be written from this branch, since no sharing step changed a byte on Linux.
- Compile a real level with animated textures (frames and UVRotate), sprites and a texture padding of 0 and of 8 for TR4 and
  for TombEngine in Tomb Editor and look at it in the game if you want an end-to-end check. No UI changed.

## Library candidates (IDEKit)

None: the item is suite compiler code.

## Linux test results

`newfail.sh` (failures not in `Tools/CloudSession/linux-test-baseline.txt`) on the last code commit:

- TombLib.Tests: passed 834 of 970, failed 99, new failures 0.
- TombEditor.Core.Tests: passed 90 of 138, failed 0, new failures 0.
- TombIDE.Core.Tests: passed 1184 of 2705, failed 1521, new failures 0.
- WadTool.Tests: passed 116 of 303, failed 171, new failures 0.

All failures are in the Linux baseline (Windows-only parts); the rest of the counts are skipped or inconclusive tests.
