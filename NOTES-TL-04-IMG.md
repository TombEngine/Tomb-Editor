# NOTES: TL-04-IMG (image decoding by format)

Branch `agents/TL-04-IMG`, cut from `275b9e3de`. Built and tested on Linux only. No agent commands were added: this
item has none.

## What was built

Four commits, then a fifth for the review (see "Review fixes" below):

1. **IDEKit 83.13 TGA and PSD packages** copied into `Libs/Nickelony` (`.nupkg` and `.snupkg`), packed from the same
   IDEKit commit as the other 83.13 packages (the public API was checked against the IDEKit source).
2. **TombLib decodes by format** (`TombLib/TombLib/Imaging/`, `Utils/ImageC.cs`):
   - `Imaging/ImageDecoders.cs` (maps to TombLib.Core): the codec seam. An ordered list of IDEKit `IImageDecoder`s,
     tried with `ImageDecoderOperations`: PNG, BMP, PSD (IDEKit), DDS (Pfim), then the decoders the image layer adds,
     then PCX and TGA (IDEKit, told by header values only, so last). `Options` allows the largest size the IDEKit
     decoders read (16384 on a side). `Add` is how a higher layer adds a decoder.
   - `Imaging/BmpDecoder.cs` (TombLib.Core, added by the review fix): IDEKit `BmpCodec` with the alpha rule of the
     suite, so a 32-bit bitmap is transparent only when its V4 or V5 header states an alpha mask (see "Review fixes").
     `ImageDecoders` uses it in place of `BmpCodec`, and the TombIDE Game page uses it too.
   - `Imaging/DdsDecoder.cs` (TombLib.Core): Pfim behind `IImageDecoder`, DDS only, the same two pixel formats as
     before (32-bit and 24-bit, which the block-compressed formats expand to); other Pfim formats end as `Unsupported`.
   - `Imaging/SkiaImageDecoder.cs` (mapped to the top library `TombLib`, the image layer): JPEG and GIF with SkiaSharp
     (`Rgba8888`, unpremultiplied; first GIF frame; a truncated file gives what is there). A `[ModuleInitializer]`
     adds it to `ImageDecoders` before any code of the TombLib assembly runs (a module initializer runs on the first
     access to code of the module, not when the assembly loads), so no host has to compose anything and the libraries
     below never name it. CA2255 is suppressed there with the reason. This holds only while `ImageDecoders` and
     `SkiaImageDecoder` are in the same assembly. **For the TombLib split:** once `ImageDecoders` is in the data library
     and `SkiaImageDecoder` in the image library, JPEG and GIF decode only after some code of the image library has run;
     hosts must then touch the image library, or call an explicit registration, before they load levels or wads.
   - `ImageC.FromStream` reads the stream to its end and asks `ImageDecoders`, except:
     - an RGB PSD with more than three channels stays on **bzPSD** (see "Differences" below);
     - a PSD in a color mode that IDEKit does not read (`Unsupported`: Lab, Multichannel, Indexed, Duotone, Bitmap)
       goes to **bzPSD** as before, so a Lab PSD keeps loading (review fix); Indexed and Duotone failed in bzPSD before
       and still do;
     - on Windows, a PNG with a `gAMA` chunk stays on **GDI+** (IDEKit ignores `gAMA`, GDI+ applies it);
     - on Windows, data that no decoder recognizes goes to **GDI+** as before (WMF, EMF, and the other GDI+ formats
       such as TIFF and ICO).
     A failure is an `InvalidDataException` with the decoder's message (bzPSD failures are wrapped in one too). On
     Windows, data that no decoder recognizes goes to GDI+, which throws `ArgumentException` or
     `OutOfMemoryException` when it cannot read it either; the XML doc of `FromStream` says so.
   - `ImageC.DecodeTexture` (the viewport textures of `TombLib.Rendering`) now uses `ImageDecoders` alone instead of
     ImageSharp, so it is the same on every platform and also reads PSD, PCX, TGA and DDS.
   - Gone from TombLib: Pfim's TGA path, the hand-written TGA sniffing, ImageSharp decoding, GDI+ decoding of PNG
     (except the `gAMA` case), BMP, JPEG and GIF.
   - Layering: `TombLibLayerMap` places `Imaging/` in TombLib.Core and `Imaging/SkiaImageDecoder.cs` in TombLib (the
     doc puts the codec seam in Core and SkiaSharp outside the lean data layer). New test
     `NativeImageDecoders_StayInTheTopLibrary`: SkiaSharp may be named only by files that map to TombLib.
   - `TombLib.Tests` references `SkiaSharp.NativeAssets.Linux.NoDependencies` so the JPEG and GIF goldens run on Linux
     (Windows builds drop Linux natives in `Directory.Build.targets`).
3. **TombIDE Game page** (`TombIDE/TombIDE.Core/Game/ImageDecoder.cs`): BMP through TombLib's `BmpDecoder` (the
   shared alpha rule; first `BmpCodec`, moved by the review fix), TGA through `TgaCodec`; `TgaDecoder.cs` (Pfim)
   deleted; Pfim and the now unused `Nickelony.Toolkit.Imaging.Bmp` reference removed from `TombIDE.Core.csproj`
   (TombLib brings it). SkiaSharp there reads JPEG and WEBP only. The page keeps its TGA rule on top: a TGA without
   alpha bits in the descriptor is made opaque, so the page gives the pixels it gave with Skia and Pfim.
4. **PNG writing** (`ImageC.SavePngToStreamFast`, PNG case of `ImageC.SaveToFile`): IDEKit `PngCodec.EncodeBgra` in
   `PngEncodeMode.Fast`; `Utils/PngWriter.cs` deleted.

Package references after the change: TombLib keeps Pfim (DDS), bzPSD (one PSD case), ImageSharp (resize, and encoding
BMP, JPEG, GIF in `SaveToFile`; also used by TombLib.Rendering.Graphics and TombEditor.Core), System.Drawing.Common
(the GDI+ cases, `ToBitmap`, ColorThief, ResourcesC, quantizer, compilers); it adds the IDEKit imaging packages and
SkiaSharp. TombIDE.Core drops Pfim.

## G7 comparison (Linux), decoded pixels

Every file of the corpus through the new path, against the old Linux goldens (`Platform.Linux.txt` for
`FromStream`, `Pfim.txt`, `ImageSharp.txt`):

| Files | Result |
|---|---|
| PNG (all 9, including `gAMA`, gray, gray+alpha, 16-bit, palette+tRNS) | equal |
| BMP rgb24, rgb24 top-down, palette8 | equal |
| `bmp-bgra32.bmp` (32-bit, 40-byte header, alpha bytes in the fourth place) | first equal (alpha kept, as ImageSharp did); after the review fix **opaque**, the pixels of `bmp-rgb24.bmp` (see "Review fixes") |
| GIF (both) | equal |
| TGA rgb24, rgba32-top, rgba32-rle, palette8 | equal to Pfim |
| DDS (all 4) | equal to Pfim |
| PSD rgb8, rgba8-rle (`FromStream`) | equal (rgba8-rle through bzPSD) |
| `tga-gray8.tga` | new: decodes (Pfim threw `NotImplementedException`) |
| `pcx-*.pcx` | new: decodes to the pattern exactly (no path read PCX before) |
| `psd-rgb8-flat.psd` | new: decodes (bzPSD threw on empty sections) |
| JPEG 4:4:4 q95 | differs by at most 2 levels in 12 pixels: equal by design (IDCT rounding is the decoder's) |
| JPEG gray | one pixel differs by 1: equal by design |
| JPEG 4:2:0 and progressive 4:2:0 | 129 pixels differ, up to 69 levels: equal by design. The standard leaves chroma upsampling to the decoder; libjpeg-turbo (Skia) uses the smooth (fancy) upsampling, ImageSharp another; the 13x10 pattern changes color at every pixel, the worst case for 4:2:0. |

Also compared: all 1293 PNG and BMP files in the repository (icons, viewport textures, embedded resources; 284 of the
PNGs have `gAMA`) decode to the same pixels with ImageSharp and with the new decoders. The embedded textures
(`Embedded.txt`, `Embedded.Linux.txt`) and the TombEngine compiled output goldens (pixels of the PNGs in the level
file) are unchanged. `PngWriter.txt`: the decoded pixels of all five pictures are unchanged; the three RGBA pictures
are byte for byte the same; the two opaque ones are now RGB files, so their bytes, IHDR, IDAT and scanlines lines
changed.

Goldens regenerated (deliberate behavior change, stated in the commit messages): `Platform.Linux.txt` (PCX, flat PSD,
JPEG lines; `bmp-bgra32.bmp` by the review fix), `Managed.txt` (`bmp-bgra32.bmp` by the review fix), `PngWriter.txt`
(opaque pictures). Replaced: `Pfim.txt` and `ImageSharp.txt` by `Managed.txt` (PNG, BMP,
PCX, PSD, TGA, DDS through `DecodeTexture`) and `SkiaSharp.txt` (JPEG, GIF), both shared by every platform.

## Differences by design that the corpus does not hold

- **TGA alpha** (checked against Pfim with files made in a scratch test): Pfim always takes the fourth byte of a 32-bit
  pixel as alpha; IDEKit follows the specification. They differ for (a) a file with no alpha bits, no version 2 footer
  and every fourth byte zero: Pfim gave a fully transparent image, IDEKit an opaque one; (b) a version 2 file with no
  alpha bits and no extension area: Pfim kept the fourth byte, IDEKit is opaque; (c) an extension area that says
  premultiplied alpha: IDEKit divides the colors by alpha. Files with alpha bits and no footer (what editors write)
  are the same. The Game page of TombIDE is unchanged in (a) and (b), because it already made files without alpha bits
  opaque; (c) differs there too.
- **PSD**: bzPSD fails on every grayscale PSD (scratch test); IDEKit reads them. Kept on bzPSD: every RGB PSD with an
  extra channel. There bzPSD takes the first extra channel as alpha, IDEKit only when the file marks merged
  transparency (negative layer count), and IDEKit also removes Photoshop's white matte from the merged colors, which
  bzPSD does not. A flat PSD with an "Alpha 1" channel (the classic game-texture habit) would have turned opaque.
- **Truncated TGA** (found by the review, checked by the reviewer with corpus files cut short): Pfim read what was
  there and left the rest black; IDEKit's `TgaCodec` throws `InvalidDataException` ("The pixels of the TGA file are
  truncated.", "A raw packet ... is truncated", "A run ... is truncated"). `tga-rgb24.tga` missing its last 1, 10 or
  204 bytes and `tga-rgba32-rle.tga` missing 1, 10 or 109 bytes loaded before and fail now. So a level texture,
  imported-geometry texture or wad mesh texture in a TGA file that is cut short no longer loads. **Owner decision
  (2026-12-21)**: failing stays the suite's behaviour (a damaged file does not load as if it were whole). IDEKit's
  result-returning decode answers a cut-short file with a distinct incomplete outcome that carries the decoded part,
  never a success, and its helpers that return an image or throw keep throwing; a recovery path in the suite can use
  the incomplete outcome later. No suite workaround (such as a Pfim fallback) was added.
- **BMP alpha** (review fix): a 32-bit bitmap is transparent only when its V4 or V5 header states an alpha mask; a
  plain 32-bit bitmap (40-byte header, BI_RGB) is opaque whatever its fourth bytes hold, as GDI+ is believed to have
  read it on Windows. This is the rule the TombIDE Game page already had, now in one place
  (`TombLib.Imaging.BmpDecoder`). Compared with the old Linux path (ImageSharp, which took those bytes as alpha) and
  with `DecodeTexture` before (ImageSharp everywhere), such a file is now opaque. Also opaque now, for the same rule:
  a 16-bit bitmap with an alpha mask, and a 32-bit bitmap whose alpha mask is in a 40-byte `BI_ALPHABITFIELDS` or
  52/56-byte header (rare writers; the Game page treated them so before).
- **PSD color modes**: Lab and Multichannel PSDs that bzPSD read keep loading through bzPSD (review fix). bzPSD's
  Lab conversion lifts black to a dark gray (about 36), as before.
- **Limits**: an image above 16384 pixels on a side is refused (`TooLarge`); GDI+ had no such limit.
- **Linux only**: data in a format no decoder recognizes (TIFF, WebP, ...) is no longer read (ImageSharp read it).
- **Errors**: unreadable data now throws `InvalidDataException` with the decoder's sentence instead of
  `NotImplementedException`, bzPSD's exceptions and others. On Windows, data that no decoder recognizes still goes
  to GDI+, which throws `ArgumentException` or `OutOfMemoryException` as before. Callers catch `Exception`.
- **Memory**: `FromStream` reads the whole file into memory before decoding; the IDEKit PNG encoder builds the whole
  file in memory (the old writer streamed rows).

## Not verified (needs Windows)

Nothing ran on Windows. GDI+ was the shipped decoder for PNG, BMP, JPEG and GIF there, and no Windows golden exists.

## Check by hand on Windows

1. Tests: run `ImageDecodingGoldenTests`, `PngWriterGoldenTests`, `TombLibLayeringTests`, the TombEngine and classic
   compiled output goldens (TombLib.Tests), and `ImageDecodingTests`, `ImageDecodingFormatTests`, `ImageSlotStore*`,
   `SplashPictureTests`, `LauncherIcon*` (TombIDE.Core.Tests). `Managed.txt`, `SkiaSharp.txt`, `Embedded.txt`,
   `PngWriter.txt` are shared and should pass as they are; if `SkiaSharp.txt` differs, the Windows build of
   libSkiaSharp decodes JPEG differently from the Linux one: split it per platform.
2. Write `Platform.Windows.txt` and `Embedded.Windows.txt` with `TE_UPDATE_GOLDENS=1`, once at `275b9e3de` (GDI+, the
   old behavior) and once at the tip, and diff the two. Expected equal: PNG with `gAMA` (both GDI+), PSD rgba8-rle
   (both bzPSD). Look closely at:
   - `bmp-bgra32.bmp` (32-bit, 40-byte header): GDI+ is believed to ignore its alpha; the suite now makes it opaque
     too (review fix), so the two goldens should agree. If GDI+ kept the alpha after all, drop the opaque rule for
     ImageC (`BmpDecoder`) and keep it for the Game page only. Also check a V5 bitmap with an alpha mask (the
     `BmpDecoderTests` file shape): the suite keeps its alpha; note what GDI+ gives.
   - `png-rgb16.png`, `png-gray-alpha8.png`, `png-palette-trns.png`: GDI+ may convert 16-bit and gray+alpha
     differently.
   - JPEG: compare GDI+ with Skia; differences of a few levels are expected, as on Linux.
   - GIF transparent index: GDI+ and Skia may give different colors under alpha 0.
3. Compile a TombEngine level with **Compress textures off** and run it: the atlases are now RGB PNG files when they
   are opaque (they were RGBA). Check the engine loads them (it should through WIC). Also compile with it on (DDS path
   is unchanged).
4. UI: in Tomb Editor load level textures in PNG (with and without `gAMA`), TGA (24, 32, RLE), BMP, JPEG, GIF, PSD
   (flat, with an alpha channel, layered), DDS and WMF; check they look as before in the texture panel and in the 3D
   view (sector textures and object icons come through `DecodeTexture`). In WadTool import a mesh texture. In TombIDE,
   Game page: load a BMP, a TGA, a JPEG and a WEBP into a slot.
5. Output folder: `SkiaSharp.dll` and `runtimes/win-x64/native/libSkiaSharp.dll` are now needed by every tool that
   loads TombLib (Tomb Editor, WadTool, SoundTool, TombIDE); check they are in the release package; `Pfim.dll` stays.

## Tests run on Linux

- Full solution build: 0 errors, 944 warnings (945 at the base); `ImageC.cs` has 30 warnings (31 at the base), the
  new files none.
- `TombLib.Tests` filtered to `ImageDecodingGoldenTests`, `PngWriterGoldenTests`, `ImageCTests`,
  `Wad2ExternalTexture`, `Architecture`, `Repository`, `CompiledOutputGoldenTests`: all pass (three runs of the image
  goldens, no flicker).
- After the review fixes: `TombLib.Tests` filtered to `BmpDecoderTests` (new), `ImageCTests` (new Lab PSD test),
  `ImageDecodingGoldenTests`, `PngWriterGoldenTests`, `Architecture`, `CompiledOutput`, `Wad2ExternalTexture`: 59
  passed, 27 skipped (Windows only). `TombIDE.Core.Tests` filtered to `Image`, `Splash`, `Launcher`: no failure
  outside the Linux baseline; `ImageDecodingTests` bitmap tests pass (the four failures there are Skia JPEG/WEBP,
  in the baseline).
- `TombLib.Rendering.Graphics.Tests` `ViewportTexturesTests`: passes.
- `newfail.sh` on TombLib.Tests, TombEditor.Core.Tests, TombIDE.Core.Tests, WadTool.Tests: no failure outside the
  Linux baseline. Three TombIDE.Core.Tests in the baseline now pass on Linux (the BMP tests no longer need the native
  Skia library): `A24BitBitmapIsReadAsItIsAndKeepsItsDepth`, `A32BitBitmapWithoutAnAlphaChannelIsOpaque`,
  `ABitmapIsWrittenWithTheRowsPaddedAndTransparencyMixedWithBlack`; the baseline file was left alone (other lanes edit
  it).
- Need Windows: everything in the baseline (WPF, kernel32, Skia native in TombIDE.Core.Tests fixtures) and the GDI+
  comparison above.

## Left out

- `ImageC.FileExtensions` still does not list PCX (or DDS, which was readable before): adding them to the open
  dialogs and drag and drop is an owner choice.
- `ResourcesC` still decodes the embedded PNGs through GDI+ bitmaps (`LevelSettings.LoadFontTexture` and friends):
  that is seam S16 of TL-20.
- WMF/EMF: no replacement; they stay on GDI+ (Windows only) for `ImageC.FileExtensions`, which lists them, so a level
  texture in WMF keeps loading. Listed for the owner.
- `docs/tomblib-architecture.md` still describes the old decoders (sections 1, 3.2, 4.1 packages, 5.3, 10); update
  it when the lanes are merged.
- The Linux test baseline entries that now pass (above).

## Library candidates (IDEKit)

Each is general purpose (any host that reads user images wants the choice) and may reshape the existing API, since
IDEKit has not shipped. A per-format options record passed to a decoder instance (for example
`new PsdDecoder(PsdDecodeOptions)`, with `Instance` the default) would carry them without growing
`ImageDecodeOptions`.

- **PNG gamma**: an option to apply the `gAMA` chunk (file gamma to a display gamma of 2.2, as GDI+, browsers and
  libpng with `png_set_gamma` do), with the rounding documented. Suite switch: delete `PngStatesGamma`/`FromGdiPlus`'s
  gamma branch in `ImageC.FromStream` once the Windows golden shows the option gives GDI+'s pixels.
- **PSD extra channel**: an option for what the first extra channel of an RGB or gray PSD is: merged transparency only
  when the file says so (today), or always (what bzPSD, older tools and the "Alpha 1" texture habit expect); and
  whether to remove the white matte. Suite switch: delete `IsRgbPsdWithExtraChannels`/`FromBzPsd`, the bzPSD reference
  and `Libs/bzPSD.dll`.
- **BMP alpha policy**: mask only, mask or guess (today), or never (GDI+). Suite switch: delete
  `TombLib/TombLib/Imaging/BmpDecoder.cs` (its `Decode` and `StatesAlpha`) and pass the policy to `BmpCodec` in
  `ImageDecoders` and in TombIDE's `DecodeBitmap`; TombIDE's `FileHasAlpha` would then want the decoded image (or the
  result) to say whether alpha came from the file, which is a second general ask: an `ImageDecodeResult` member
  telling whether the file stores transparency.
- **Incomplete data**: an `ImageDecodeOptions` flag (for example `AcceptIncompleteData`) under which a decoder that
  finds the pixel data cut short returns the decoded part with the remaining pixels left empty (transparent black, or
  opaque black for a format without alpha), and says so in the result (an outcome or a flag such as `IsIncomplete`),
  instead of throwing `InvalidDataException`. General purpose: viewers and editors that open user files want a
  partial picture rather than none, as libpng, libjpeg-turbo and SkiaSharp (`SKCodecResult.IncompleteInput`) give.
  Every decoder with row or packet data (TGA, BMP, PCX, PSD, PNG) could honor it; the header must still be whole.
  Suite switch: set it in `ImageDecoders.Options` (`TombLib/TombLib/Imaging/ImageDecoders.cs`), which restores the
  old Pfim behavior for truncated TGA files and matches what `SkiaImageDecoder` already accepts.
- **TGA alpha policy**: specification (today) or "the fourth byte is always alpha" (Pfim). Only if the owner wants the
  Pfim results for the three cases above. Suite switch: none needed besides passing the option in `ImageDecoders`.
- **Pixel order**: a decode into BGRA (or into a caller buffer with a stated channel order). Every Windows and Direct3D
  host holds BGRA; `ImageC` now swaps every decoded image once. Suite switch: `ImageC.FromRasterImage`.
- **SkiaSharp adapter** (optional): a `Nickelony.Toolkit.Imaging.Skia` package with an `IImageDecoder` over SkiaSharp
  for JPEG, GIF and WEBP. Not a decoder written in IDEKit, so it keeps the decision that complex formats stay on proven
  libraries. Suite switch: `TombLib/TombLib/Imaging/SkiaImageDecoder.cs` and `DecodeWithSkia` of TombIDE.Core.

## Review fixes

The independent review asked for these; each was checked before the change.

1. **Truncated TGA** (should): confirmed from IDEKit's `TgaCodec` source (it throws on short pixel and packet data)
   and the reviewer's runs against Pfim. Not changed in code, as the owner decision allows a stated change and a
   fallback to Pfim would be a workaround around a missing library option. Documented under "Differences by design"
   and proposed as "Incomplete data" under "Library candidates (IDEKit)".
2. **32-bit BI_RGB BMP alpha on Windows** (should): confirmed in IDEKit's `BmpHeader.AlphaIsGuessed` (a 32-bit
   bitmap with no masks takes its fourth byte as alpha when any is above zero), while TombIDE made it opaque. Fixed
   with one shared rule: `TombLib/TombLib/Imaging/BmpDecoder.cs` wraps `BmpCodec` and makes a bitmap opaque unless
   it is 32-bit with an alpha mask in a V4 or V5 header (`BmpDecoder.StatesAlpha`, the exact rule TombIDE had).
   `ImageDecoders` (so `ImageC.FromStream` and `ImageC.DecodeTexture`) and TombIDE's `DecodeBitmap` both use it;
   TombIDE's own copy (`BitmapHasAlphaMask`, `Opaque` for BMP) is gone. Tests: `BmpDecoderTests` (plain 32-bit with
   filled fourth bytes is opaque in the decoder, `FromStream` and `DecodeTexture`; V5 with an alpha mask keeps alpha;
   V5 without one is opaque). Goldens `Managed.txt` and `Platform.Linux.txt` changed for `bmp-bgra32.bmp` only.
3. **Lab PSD** (nit, fixed): confirmed (`PsdDecoder` returns `Unsupported` for Lab). `FromStream` now sends a PSD that
   the Toolkit declines as `Unsupported` to bzPSD. Test: `ImageCTests.APsdFileInLabModeIsReadByTheReaderItAlwaysHad`
   (a crafted 2x1 Lab PSD; runs on Linux through libgdiplus).
4. **`FromStream` exceptions** (nit, fixed): the XML doc and the "Errors" line now name the GDI+ exceptions on
   Windows; bzPSD failures are wrapped in `InvalidDataException` so the rest of the documented contract holds.
5. **Module initializer wording** (nit, fixed): the comments in `SkiaImageDecoder` and `ImageDecoders` now say
   "before any code of the TombLib assembly runs", and the ordering dependency after the TombLib split is noted in
   "What was built", item 2.
