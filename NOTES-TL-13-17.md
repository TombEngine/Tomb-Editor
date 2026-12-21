# NOTES: TL-13 (G3 room geometry) and TL-17 (G7 image codecs)

Tests only: no product code changed. Branch `agents/TL-13-17`, cut from `a5c446820`. Built and run on Linux only.
No agent commands were added (this item has none).

## What was built

### G3: room geometry (`Tests/TombLib.Tests/LevelData/RoomGeometryGoldenTests.cs`)

- `Tests/TombLib.Tests/Infrastructure/RoomGeometryDump.cs`: a text dump of `RoomGeometry` per room, in slot order:
  the `GetGeometryStatistics` counts; the vertex, triangle, double-sided, shared-position and face counts; then every
  entry of `VertexRangeLookup` (sector, `SectorFace`, the face shape from `Room.GetFaceShape`, start and count) with
  one line per triangle: the three positions, the normal the lighting computes (`Normalize(Cross(p1 - p0, p2 - p0))`),
  the three editor UVs, and the texture (index in the level's textures, the four coordinates, blend mode,
  double-sided) when the triangle has one. A triangle whose `TriangleSectorInfo` differs from its lookup key, vertices
  outside every face, and left-over vertices of a range are written when they occur (none do today). The vertex colors
  follow, once per position (sorted), with every distinct color of that position. Floats use the round-trip form
  ("R"); negative zero is written as zero.
- Goldens in `Tests/TombLib.Tests/LevelData/Goldens/RoomGeometry/`, all relit with `RebuildLighting(false)`:
  - `FixtureLevel.txt`: the five rooms of the TombEngine fixture level (slope, diagonal floor step, floor and ceiling
    splits, twisted ceiling, wall, wall portal, ceiling portal with traversable faces, flip room, a point and a spot
    light, textured faces including an invisible one).
  - `DiagonalSplits.txt`, `Slopes.txt`, `Steps.txt`, `Walls.txt`: the AG-29 pathfinding levels (TR4) with diagonal
    floor splits toward every corner, toggled and not, diagonal walls, slopes and steps toward the four directions.
  - `Shapes.txt`: a level built in the test for what the others lack: diagonal ceiling splits toward every corner,
    toggled and not, ceiling slopes and steps, floor steps with extra floor and ceiling splits, a diagonal wall beside
    raised floor, and a textured wall portal to a higher room (floor, middle and ceiling parts). Every face is
    textured, so its statistics count all faces.
  - `Shapes.Legacy.txt`: the same rooms built with `useLegacyCode: true` (the PRJ import path), after giving every
    sector the one extra floor and ceiling split that a PRJ import gives it (see "Found in passing").
  - `Statistics.txt`: `GetGeometryStatistics` of every room of the fixture and of `Shapes` for every `TRVersion.Game`
    (the counts depend on the version: double-sided faces count twice up to TR2, TombEngine allows larger texture
    coordinates).
- `TheGeometryIsTheSameWhenItIsBuiltAgain`: a rebuild and relight of unchanged rooms gives the same dump.

The TR2 fixture was not given its own geometry golden: its geometry equals the TombEngine fixture's (checked; only the
statistics line differs), and the statistics of every version are in `Statistics.txt`.

### G7: image codecs (`Tests/TombLib.Tests/Utils/ImageDecodingGoldenTests.cs`, `PngWriterGoldenTests.cs`)

- Corpus `Tests/TombLib.Tests/Utils/ImageCorpus/` (33 pictures, about 16 KB), made by `make-corpus.py` in the same folder
  from one 13x10 pattern (16x12 for block-compressed DDS); every color channel and five alpha levels vary across the
  picture. PNG, TGA, BMP, PCX, PSD and DDS are written byte by byte; JPEG and GIF with Pillow 13. All lossless files
  were checked against Pillow: each decodes to the pattern exactly. The two run-length encoded files (`tga-rgba32-rle.tga`,
  `psd-rgba8-rle.psd`) use a variant with runs of equal pixels (blocks of 4x2 and 4x1 pixels take the color of their
  first pixel), so they have run packets as well as raw ones; their pixels and checksums differ from the other files on
  purpose. Files: PNG (RGBA8, RGB8, RGB8 with `gAMA`
  45455 and 100000, RGBA8 with `gAMA` 100000, gray8, gray+alpha8, RGB16, palette with `tRNS`), TGA (24-bit
  bottom-up, 32-bit top-down, 32-bit RLE, gray8, palette8), BMP (24-bit bottom-up and top-down, 32-bit with alpha
  bytes, palette8), PCX (palette8, RGB24 in three planes), PSD (RGB raw and RGBA RLE as editors write them, and RGB
  with empty resource and layer sections), DDS (BGRA8, BGR8, DXT1 with some blocks in the 1-bit-alpha mode, DXT5),
  JPEG (4:2:0 q90, 4:4:4 q95, progressive, gray), GIF (palette with transparent index, two-frame animation).
  `.gitattributes` marks the folder binary (the script stays text).
- `Tests/TombLib.Tests/Infrastructure/ImageCorpus.cs`: the file lists by format and `ImageCorpus.Dump(files,
  decode)`, which writes for every file its size, a pixel checksum and every pixel as `RRGGBBAA`, or `not decoded:
  <exception type>`. `Infrastructure/ImageDump.cs` writes pixels or, for large images, a checksum per band of rows.
- Goldens in `Tests/TombLib.Tests/Utils/Goldens/ImageCodecs/`:
  - `Pfim.txt` (shared by every platform): `ImageC.FromStream` on the TGA and DDS files (Pfim, managed code).
  - `ImageSharp.txt` (shared): `ImageC.DecodeTexture`, the decoder of the viewports, on every file.
  - `Platform.Linux.txt`: `ImageC.FromStream` on PNG, BMP, PCX, PSD, JPEG and GIF. On Linux that is ImageSharp, and
    bzPSD with libgdiplus for PSD; on Windows GDI+.
  - `Embedded.Linux.txt`: the three embedded textures through `LevelSettings.LoadFontTexture`, `LoadSkyTexture` and
    `LoadTr5ExtraSprites` (the `ResourcesC` bitmaps, System.Drawing) and through `ImageC.FromStream` on the embedded
    stream (what seam S16 would use). On Linux both paths give the same pixels.
  - `Embedded.txt` (shared): the three textures through `DecodeTexture`, `font.bin` and `palette.bin` (length and
    checksum) and the default palette (`LevelSettings.LoadPalette`).
  - `PngWriter.txt` (shared): five pictures made in code (1x1; 37x23 with varied alpha, so rows end in a partial
    vector; 64x64; 16x16 with colors under zero alpha; 300x3 noise), written with `ImageC.SavePngToStreamFast` (the
    path of compiled TombEngine levels): byte length and checksum, signature, every chunk with length and CRC, the
    IHDR bytes, a checksum of the inflated (filtered) scanlines, and the decoded pixel checksum. The test also
    asserts that every file decodes (ImageSharp) to exactly the source picture.
- Per platform: `Platform.<OS>` and `Embedded.<OS>` are chosen by `OperatingSystem`. When the golden of the running
  platform does not exist and `TE_UPDATE_GOLDENS` is not set, the test is **inconclusive** with a message saying how
  to write it, so Windows stays green until the owner generates its goldens.
- For the replacement lane (IDEKit for PNG, BMP, PCX, PSD, TGA; Pfim for DDS; SkiaSharp for JPEG, GIF): run
  `ImageCorpus.Dump(ImageCorpus.Png, newDecoder)` (and so on per format) and compare with `Platform.Windows.txt`
  (the GDI+ behavior, once generated), `Pfim.txt` for TGA, and `Embedded.*.txt` for the textures; for a new PNG
  encoder, compare the `decoded:` and `scanlines:` lines of `PngWriter.txt` (bytes may differ, pixels may not).

### Other changes

- `Tools/CloudSession/run-tests-linux.sh` copied `lib/net6.0/System.Drawing.Common.dll`, which is the build of the
  package that throws `PlatformNotSupportedException` everywhere but Windows, so no Linux test could make a
  `Bitmap`. It now copies `runtimes/unix/lib/net6.0/System.Drawing.Common.dll` (libgdiplus). With it, 11 entries
  of `Tools/CloudSession/linux-test-baseline.txt` no longer fail, and they are removed from it: TombEditor.Tests
  `EmbeddedReferenceTexturesRemainUsableAfterTheirStreamsClose` passes, and nine WadTool.Tests and one more
  TombEditor.Tests case now reach their own check for the Vulkan validation layers and report inconclusive instead of
  failing on the first `Bitmap`. All eleven test projects of the baseline were run with the fixed script: no test
  fails that is not in the list. `docs/tomblib-architecture.md` section 5.1 has the new TombLib.Tests count.
- `docs/tomblib-architecture.md` section 5.3: what G3 and G7 found (below).
- `.gitignore`: `__pycache__/`, so running `make-corpus.py` cannot add Python's bytecode cache to the corpus.

## Tests run (Linux)

- New tests: 15 (G3: 9 cases in 6 methods; G7: 6). Run five times with
  `Tools/CloudSession/run-tests-linux.sh TombLib.Tests -- --filter "FullyQualifiedName~RoomGeometryGoldenTests|FullyQualifiedName~ImageDecodingGoldenTests|FullyQualifiedName~PngWriterGoldenTests"`:
  15 of 15 passed every time; no flicker.
- Whole TombLib.Tests: 706 pass, 99 fail, 8 inconclusive; every failure is in `linux-test-baseline.txt`. The
  other ten projects of the baseline (DarkUI.WPF, SoundTool, TombEditor, TombIDE.Core, TombIDE, TombLib.Scripting,
  TombLib.Scripting.Wpf, TombLib.Theming.Wpf, TombLib.Workbench, WadTool): no failure outside the baseline.
- Need Windows: the GDI+ goldens (`Platform.Windows.txt`, `Embedded.Windows.txt`, see below) and every test in the
  baseline list (WPF, COM, user32).
- RepositoryHygieneTests and the architecture tests pass.
- Full solution build: 0 errors; no warnings in the files of this change.

## Check on Windows

- Run `RoomGeometryGoldenTests`, `ImageDecodingGoldenTests`, `PngWriterGoldenTests` in TombLib.Tests without
  `TE_UPDATE_GOLDENS`:
  - `RoomGeometryGoldenTests` should pass unchanged. If `FixtureLevel.txt` differs only in the colors of room 2
    (Upper, spot light) or room 0 or 3, the C runtime's `Math.Cos`/`Math.Sin` differs in the last bit; then follow
    section 5.3 (Windows authoritative, fixed precision for colors).
  - `TheFormatsThatThePlatformReadsDecodeToThePixelsOfThePlatformGolden` and
    `TheEmbeddedTexturesDecodeToThePixelsOfThePlatformGolden` are inconclusive until `Platform.Windows.txt` and
    `Embedded.Windows.txt` exist. Run them once with `TE_UPDATE_GOLDENS=1` (they fail on purpose), review and commit
    the two files. Things to look at in the diff against the Linux files: the `gAMA` PNGs (GDI+ is expected to
    change their pixels, ImageSharp does not), the palette PNG with `tRNS`, gray+alpha and 16-bit PNG, the BMP with
    alpha bytes (GDI+ may drop the alpha), PCX (expected not decoded), the GIFs (transparent index), and the
    progressive and gray JPEGs.
  - `Pfim.txt`, `ImageSharp.txt`, `Embedded.txt`, `PngWriter.txt` are shared: they should pass on Windows as they
    are. If `PngWriter.txt` differs only in `bytes=`/`fnv=`/`IDAT` lines, the runtime's zlib differs; the
    `scanlines:` and `decoded:` lines must stay equal.
- No UI to open.

## Found in passing (not changed)

- `RoomGeometry.Build(room, useLegacyCode: true)` throws `ArgumentOutOfRangeException` in
  `LegacyWallGeometry.GetVerticalFloorPartFaces` for any sector without an extra floor split. Only `PrjLoader` calls
  it, after giving every sector one; harmless today, but the legacy path cannot build PRJ2-style rooms.
- `ImageC.FromStream` throws `NotImplementedException` for an 8-bit gray TGA: `FromPfimImage` maps only Pfim's
  `Rgba32` and `Rgb24`. ImageSharp reads the same file. (Pfim reads the palette TGA as `Rgb24`, so that one works.)
- bzPSD `PsdFile.Load` returns before reading the pixels when the image resource section or the layer section is
  empty; `ImageDecoder.DecodeImage` then throws `NullReferenceException` inside `Parallel.For`, so `ImageC.FromStream`
  throws `AggregateException` for such a PSD. Files with a resource and an (empty) layer section decode.
- PCX is read by no current path (`FromStream` sends it to ImageSharp on Linux and GDI+ on Windows; neither reads
  PCX), although the decision lists it for the IDEKit decoders.
- On Linux, `ImageC.FromStream` decodes PNG, BMP, JPEG and GIF with ImageSharp, which ignores `gAMA`; whether GDI+
  applies it is what the Windows golden will show (open point of section 10).
- `ImageSharp.txt`: `DecodeTexture` reads none of PCX, PSD or DDS, so the viewports cannot show such textures.

## Not verified

- Nothing ran on Windows: GDI+ results, the Windows colors of the spot light, and the runtime zlib on Windows.
- `PngWriter` was run on one CPU (AVX2); its SSSE3 and scalar channel swaps were not forced (they give the same bytes
  by construction).
- WMF/EMF (listed by `ImageC.FileExtensions`) are not in the corpus: no license-free sample was made, and no
  replacement is planned for them.

## Left out

- Interlaced (Adam7) PNG: the generator writes PNG by hand and Pillow cannot write interlaced PNG.
- High-quality relight (`RebuildLighting(true)`) is not dumped; it differs only in the sample count of the
  obstruction test.

## Library candidates (IDEKit)

None.
