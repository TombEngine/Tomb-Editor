# TombLib: dependency map, cleanup and split plan

Scope: `TombLib/TombLib` (270 C# files, about 79,000 lines, one assembly, `net10.0-windows`, `Nullable` off) and how the
rest of the suite depends on it. Everything below was measured from the code on 2026-12-20 (scripts: a type-reference scan
over `using` directives and identifiers, spot-checked by reading; a trial build of a copy of TombLib retargeted to plain
`net10.0`). Items marked **(unsure)** were not verified and need a check before they are relied on.

## Decisions (owner, 2026-12-20)

- **C7 is lifted for TombLib core.** The split and the cleanup may move TombLib files; conflicts with later fixes on
  `develop` are resolved by hand when it is merged (see C7 in `cleanup-lanes.md`).
- **Phase 0, the goldens and the lean split (`TombLib.Data`) are approved.** The full split (TL-30 to TL-34) stays
  optional.
- **Replacements by the Toolkit (TL-04) are taken wherever the functional end result is the same** (owner, evening of
  2026-12-20; this replaces "only where the Toolkit is truly better"). Differences in error reporting or logging do not
  count. Where IDEKit lacks something needed for the same end result, IDEKit gets a generic option or feature, never a
  Tomb Editor flavor. Each lane states its behavior change in its report and in the commit message, and existing
  user files stay readable.
- **Image decoding leaves TombLib by format:**
  - PNG, BMP, PCX, PSD and TGA: the IDEKit imaging decoders (the `.Tga` and `.Psd` packages get published for this).
  - DDS: stays on Pfim (MIT, already used). Pfim is used for DDS only: its TGA path goes away everywhere.
  - JPEG and GIF: move off GDI+ to SkiaSharp. No JPEG or GIF decoder is written in IDEKit; complex formats stay on
    proven external libraries. SkiaSharp is already a suite dependency (TombIDE.Core, `SkiaSharpVersion` in
    `Directory.Build.props`; only the x64 Windows native library ships, per `Directory.Build.targets`), and an
    Avalonia port would use it anyway. TombLib references it directly, outside the lean data layer, so a PRJ2 or WAD2
    reader needs no native library: decoding sits in the image layer.
  - TombIDE follows the same split (owner, 2026-12-20): the Game page's BMP decoding moves from SkiaSharp and its TGA
    decoding from Pfim to the IDEKit decoders, so SkiaSharp there reads only JPEG and WEBP.
  - A damaged or truncated image fails to load; it does not load as if it were whole (owner, 2026-12-21, about TGA files,
    which Pfim read as far as they went). No fallback in the suite brings the partial picture back. `SkiaImageDecoder`
    still takes a truncated JPEG or GIF as far as it goes.
  - G7 compares the decoded pixels of the old and new decoders on the same corpus; the GDI+ comparison runs on Windows.
  - Compiled TombEngine levels embed PNGs, so wherever the encoder changes the goldens compare decoded pixels, not bytes.
- **AG-23 writes its PRJ2 chunk only when the movement profile differs from the default**, so existing files stay
  byte-identical (G1).
- **The compilers share only code that is truly the same**, one piece at a time with byte-identical goldens (section 8).

## 0. Recommendation in one page

1. **Phase 0 first (about 3 sessions).** Delete dead code, replace the few true drop-in duplicates (framework and IDEKit),
   and send single-user code to its one user. Most TombLib code that overlaps IDEKit is *not* a drop-in (different file
   formats, different IPC, different image decoders, different search ranking): those replacements change behavior, so
   they are owner decisions listed separately and are not on the critical path of the split.
2. **Golden safety net (about 5 to 7 sessions, mostly parallel).** PRJ2 and WAD2 byte round trips, room geometry, image
   codecs, compiled output per engine, and the pathfinding goldens that AG-29 adds anyway.
3. **Lean split (about 4 to 5 sessions after the agent waves).** Extract **one** platform-neutral assembly,
   `TombLib.Data` (`net10.0`): primitives, IO, image buffer, engine catalogs, WAD model and WAD2/TR import, geometry
   import/export, Lua properties, level model and PRJ2/PRJ IO. It needs only four seams, one of them real work
   (imported geometry holds SharpDX objects). The compilers, the SharpDX graphics and the app-support code stay in
   `TombLib` (`net10.0-windows`), which references `TombLib.Data`, so **no consumer project changes a single line**.
   This gives the stated goal (read and write PRJ2/WAD2 alone, on Linux) for about 12 to 15 sessions in total.
4. **Full split (optional, +5 to 6 sessions).** Split `TombLib.Data` further into `TombLib.Core`, `TombLib.Wad`,
   `TombLib.LevelData`, and move the compilers into `TombLib.LevelData.Compilers`. The seams for that are listed (all
   small, mechanical) so the lean cut does not block it.

The honest answer to "does it fit a couple of days": phase 0 plus the lean split plus the goldens it needs fits in two to
three days of parallel agent sessions; the full split does not, and its extra value (a WAD-only library, a separately
versioned compiler) is small until someone asks for it.

Two things the owner must decide first:

- **C7 says "TombLib core is upstream legacy: never move or rename it in this cleanup".** The split contradicts that
  rule. Moves done with `git mv` and no content change in the same commit keep rename detection working when `develop`
  is merged, but every later TombLib fix on `develop` lands on a moved path. Lift C7 for TombLib explicitly (or decide to
  wait until `develop` is merged into this line).
- **Behavior-changing replacements** (section 3.2): which of them to take, and when.

## 1. TombLib today

| Folder | Files | Notes |
|---|---:|---|
| `Types/` | 8 | `VectorInt2/3`, `Rectangle2`, `RectangleInt2`, `BoundingBox`, `BoundingSphere`, `Ray`, `BezierCurve2`; namespace `TombLib` (7 files) and `TombLib.Types` (1) |
| `IO/` | 7 | chunk reader/writer, `BinaryReaderEx/WriterEx/WriterFast`, `LEB128`, `ChunkId` |
| `Utils/` | 45 | everything else: math (`MathC`, `Collision`), image (`ImageC`, `ImageQuantizer`, `PngWriter`), `Texture`/`TextureArea`, hashing, compression, plus suite and app support (logging, configuration, single instance, taskbar, undo, install scanners, user data) |
| `Graphics/` | 25 + 9 | SharpDX models, meshes, gizmo, primitives, `WadRenderer`, plus four SharpDX-free classes (`Camera`, `ArcBallCamera`, `FreeCamera`, `Spline`) |
| `GeometryIO/` | 17 | Assimp and Metasequoia import/export, `RoomGeometryExporter` |
| `Wad/` | 32 | WAD model, WAD2 IO, `Tr4Wad` and `TrLevels` import, `Catalog/TrCatalog`, sample handling, `WadSoundPlayer` |
| `LevelData/` | 100 | level model (19), `Instances` (17), `Sector*` (25), `VisualScripting` (2), `IO` (6: PRJ2, PRJ, TEN converter), `Compilers` (31: classic and TombEngine) |
| `LuaProperties/` | 6 | Lua property catalogs and values (used by wads and levels) |
| `NG/` | 7 | TRNG trigger parameters, `NgEncryption`, `TRGFile` |
| `Services/`, `Input/` | 5 + 8 | framework-neutral dialog enums, `IWindowOwner`, editor key and pointer event types |
| `ResourcesC/` | 1 | embedded PNG and binary resources, loaded as `System.Drawing.Bitmap` |

Packages: AssimpNet, DirectXTexNet, Blake3, K4os LZ4 (+Streams), ColorThief, NAudio (Core, Wasapi, WinMM, Vorbis, Flac by
file), NLog, Pfim, RecyclableMemoryStream, System.IO.Hashing, System.Drawing.Common 6.0, bzPSD (file), SharpDX (files).
Catalog files under `Catalogs/` are copied to the output by `TombLib.csproj`; `DefaultPaths` (linked
`SharedSources/GlobalPaths.cs`) finds them next to the assembly.

### 1.1 Platform reality (measured)

A copy of `TombLib.csproj` retargeted to plain `net10.0` **builds with 0 errors**. The only new warnings are CA1416
(Windows-only API), concentrated in 8 files:

| File | CA1416 hits | What |
|---|---:|---|
| `Utils/ImageQuantizer.cs` | 120 | `Bitmap`, `BitmapData`, `PixelFormat` (octree quantizer reads pixels through GDI+) |
| `Utils/ImageC.cs` | 102 | decode/encode through GDI+ (PNG, BMP, JPEG, GIF, WMF), PSD via bzPSD to `Bitmap`, `ToBitmap`, `Resize`, `CalculatePalette` (ColorThief on a `Bitmap`) |
| `LevelData/Compilers/Util/ScrollingPicture.cs` | 24 | UVRotate "squeeze and duplicate" with GDI+ `HighQualityBicubic` |
| `ResourcesC/ResourcesC.cs` | 16 | embedded PNGs decoded to `Bitmap` |
| `Utils/LegacyInstallLocator.cs` | 12 | registry |
| `LevelData/Compilers/TombEngine/Textures.cs` | 10 | debug-only atlas dump (`#if DEBUG`) |
| `Wad/WadSample.cs` | 4 | `FlacReader` (NAudio.Flac is referenced from its `net5.0-windows` folder) |
| `LevelData/Compilers/Textures.cs` | 2 | TR1-3 palette quantization through a `Bitmap` |

Windows-only at run time but not flagged by the analyzer: SharpDX (`Graphics/` 23 files and `LevelData/ImportedGeometry.cs`),
DirectXTexNet (only `Compilers/TombEngine/Textures.cs`: BCn compression of TombEngine textures; the package ships
win-x64/x86 natives only), NAudio `MediaFoundationResampler` and `AcmMp3FrameDecompressor` (`WadSample.cs`), `WaveOutEvent`
(`WadSoundPlayer.cs`), P/Invoke to user32/shell32 (`SingleInstanceManagement.cs`, `TaskbarProgress.cs`,
`DefaultPaths.SystemDirectory`). Neutral: AssimpNet (has linux-x64 and osx natives), Blake3, LZ4, Pfim, NAudio.Core and
Vorbis, NLog, RecyclableMemoryStream. `System.Drawing.Primitives` types (`Color`, `Point`, `Size`, `Rectangle`) are
neutral; most `using System.Drawing` lines (Tr1/Tr2/Trx compilers, `ObjectInstance`, `VectorInt2`, `Ray`, `Frustum`,
`PointerEventArgs`) only use those.

Consequence: the code is far closer to platform-neutral than the folder structure suggests. Reading and writing PRJ2
and WAD2 touches no Windows API as long as textures are not decoded from files (`Prj2Loader.Settings.IgnoreTextures`
already exists; WAD2 stores raw BGRA pixels). The real blockers are SharpDX inside the level model (imported geometry),
GDI+ image decoding, and DirectXTex in the TombEngine compiler.

## 2. The real dependency graph

Folder-to-folder edges from type references (false positives from duplicate type names such as `VariableType`,
`Model`, `Game` and `Result` removed). "A -> B (n)" means n files of A use types of B.

```
Types        -> Utils(1: Rectangle2 uses MathC), Graphics(1: Ray.GetPickRay(ArcBallCamera))
IO           -> Utils(3: Hash, ZLib), Types(1)
Utils        -> Types(7), LevelData(4), LevelData/SectorEnums(1), LevelData/VisualScripting(1), Wad/Tr4Wad(1)
Graphics     -> Utils(10), Types(9), Wad(5), LevelData(1: FreeCamera uses Level.SectorSizeUnit)
GeometryIO   -> Utils(8), Types(3), Graphics(1), LevelData(2), Wad(1: Assimp importer creates WadTexture)
LuaProperties-> Utils(3: LuaSyntax, TextExtensions), Wad/Catalog(1), LevelData(1: TRVersion)
Wad/Catalog  -> LevelData(1: TRVersion)
Wad          -> IO(5), Types(10), Utils(13), Wad/Catalog(6), LuaProperties(2), GeometryIO(1: WadMesh), Graphics(2),
                LevelData(9: TRVersion, AnimatedTextureSet, LevelSettings, Level), Wad/Tr4Wad(2), Wad/TrLevels(1)
Wad/TrLevels -> NG(1: NgEncryption), Wad, IO, Utils, LevelData(TRVersion)
NG           -> LevelData(2), LevelData/Instances(5), IO(1), Utils(1), Wad(1)
LevelData/*  -> Utils, Types, IO, Wad, Wad/Catalog, LuaProperties, GeometryIO(1: ImportedGeometry), Graphics(1: ImportedGeometry),
                Compilers(1: Room.GetGeometryStatistics)
Compilers    -> everything of the level model, Wad, NG, LuaProperties, IO, Utils, Types, Graphics(1: Spline)
Services, Input -> nothing in TombLib (leaves)
```

### 2.1 Cycles (each with the exact files that close it)

| # | Cycle | Closing edges |
|---|---|---|
| C-a | Utils <-> LevelData | `Utils/IDialogDescription.cs` (three `DialogDescripton*Unloadable` classes name `LevelSettings`, `LevelTexture`, `ReferencedWad`, `ReferencedSoundCatalog`, `Tr4Wad`); `Utils/ImageC.cs` and `Utils/Texture.cs` (`TRVersion`; `Texture.BlendModeUserNames(LevelSettings)`); `Utils/ScriptingUtils.cs` (visual scripting node types); `Utils/RectTransformation.cs` (`TransformValueQuad(Dictionary<SectorFace, ...>)`) |
| C-b | Wad <-> LevelData | `TRVersion` (in `LevelData/Enumerations.cs`) used by 9 Wad files; `AnimatedTextureSet` in `Wad2`, `Wad2Loader`, `Wad2Writer`; `LevelSettings` in `WadSample.CompileSamples` (3 overloads) and `WadSoundInfo.SampleCount`; `Level` in `WadSounds.GetFormattedList` and `WadSoundPlayer` |
| C-c | Wad/Catalog <-> LevelData | `TrCatalog` uses `TRVersion` |
| C-d | LevelData <-> Compilers | `Room.GetGeometryStatistics` (one caller, `TombEditor/Editor.cs`) calls `LevelCompilerClassicTR.GetOrAddVertex` and uses `tr_room_vertex` |
| C-e | LevelData <-> Graphics | `ImportedGeometry` holds a SharpDX `Model<ImportedGeometryMesh, ImportedGeometryVertex>` (`DirectXModel`), `ImportedGeometryTexture.DirectXTexture` (`Texture2D`) and a static `GraphicsDevice Device` set by `TombLib.Rendering/Graphics/DeviceManager.cs`; `FreeCamera` uses `Level.SectorSizeUnit` |
| C-f | Wad <-> GeometryIO | `WadMesh` imports and exports through GeometryIO; `GeometryIO/Importers/Assimp.cs` creates `WadTexture` for embedded textures |
| C-g | GeometryIO <-> LevelData | `IOSettingsPresets` uses `Level.SectorSizeUnit`; `RoomGeometryExporter` exports rooms; `ImportedGeometry` imports |
| C-h | Wad <-> Graphics | `WadMesh` uses the `Material.Material_*` string constants (16 uses); `WadTexture : IRenderableObject`; Graphics renders wads |
| C-i | Wad -> NG -> LevelData -> Wad | `TrLevel` uses `NgEncryption` (which depends only on IO); the rest of NG is trigger parameters over level instances |
| C-j | LuaProperties <-> LevelData/Utils | `LuaValueParser` and `LuaPropertyScriptBuilder` use `LuaSyntax`, which sits in `Utils/ScriptingUtils.cs` next to visual-scripting code |
| C-k | Types <-> Utils, Types <-> Graphics | `Rectangle2 -> MathC`; `Ray.GetPickRay(ArcBallCamera)` (both ends are neutral and land in the same layer) |

No cycle involves `Services/`, `Input/`, the suite-support files in `Utils/`, or `WadSoundPlayer`: nothing below them
uses them, so they can stay in a top layer without a seam.

### 2.2 Who uses what (type use, files)

| Consumer | TombLib folders it uses |
|---|---|
| TombEditor | LevelData 439, Instances 439, Utils 237, Wad 96, LevelData/IO 88, Graphics 85, Types 79, SectorEnums 55, Services 46, Input 24, VisualScripting 23, Compilers 9, GeometryIO 9, SectorStructs 9, NG 5 |
| WadTool | Wad 230, Graphics 118, Utils 96, LevelData 62, Services 47, Types 37, LevelData/IO 24, Input 21, GeometryIO 9 |
| SoundTool | Wad 16, Utils 13, LevelData/IO 10, LevelData 7 (PRJ2 load with `IgnoreTextures` and `IgnoreWads`) |
| TombIDE.Core | LevelData 15 (`Prj2Loader.LoadFromPrj2OnlySettings`, `Prj2Writer`, `Level`, `LevelTexture`), Utils 11 (`SuiteUserData`, `SuiteDataMigration`, `OldInstallScanner`, `ShellLauncher`, `DirectoryUtils`, `ZLib`), `BatchCompileList` |
| TombIDE, TombIDE.ScriptingStudio | `Logging`, `SuiteUserData`, `SuiteDataMigration`, `ShellLauncher` only |
| TombLib.Workbench.Wpf | `ShellLauncher` only (but references the whole of TombLib) |
| TombLib.Rendering | Utils 22, LevelData 21, Types 19, Instances 14, SectorEnums 9, Graphics 6, Wad 5, Compilers 3; declares `TombLib.Graphics.DeviceManager` |
| TombLib.WPF | Utils 53, LevelData 48, Services 20, Input 20, Wad 14, Graphics 12, LuaProperties 10, GeometryIO 5 |
| NgXmlBuilder | NG 7, LevelData 2 |
| TombLib.Scripting.*, Workbench, Updates, Icons, Theming.Wpf | nothing |

Reading of the table: the apps are coupled to almost everything, so any split must keep the apps compiling without edits
(section 4.3: `TombLib` stays as a facade that references the new libraries). The small consumers (SoundTool,
TombIDE.Core, NgXmlBuilder) use only the data stack plus suite support, which is exactly what a neutral data library
would serve.

## 3. Phase 0: remove before moving

### 3.1 Dead code (no caller outside tests; AGENTS.md: a type whose only callers are tests is dead)

**Done (TL-01):** every candidate below is deleted, except `RoomStructureSnapshot.DescribeFields` (now internal: the
snapshot guard tests use it) and `System.IO.Hashing` (the pathfinding preview hashes with it).

Certain (whole type unused):

- `Utils/Vector3SimdMath.cs` (internal static class, no reference anywhere).

Candidates (public members with no reference outside their declaring file; confirm each by deleting and building the
solution plus `Tools/`, and by searching XAML, reflection strings and the Lua API builder):

- `Utils/Collision.cs`: 22 methods (`BoxContainsBox`, `BoxContainsPoint`, `BoxContainsSphere`, `BoxIntersectsBox`,
  `ClosestPoint*` (4), `Distance*` (5), `PlaneIntersects*` (3), `RayIntersectsPoint`, `RayIntersectsRay`,
  `SphereContains*` (3), `SphereIntersectsSphere`). This file is a port of SharpDX's collision helpers.
- `Utils/MathC.cs`: `GetVectorAngles`, `IsOne`, `Matrix4x4Create{Orthographic,OrthographicOffCenter,Perspective,PerspectiveOffCenter}LH`, `NextPowerOf2`, `PrevPowerOf2`, `QuaternionToEulerAlternative`, `RoundToHalf`.
- `Utils/ImageC.cs`: `GaussianBlur`, `NormalizeContrast`, `HashImageData`, `WriteToStreamRaw`; `ImageQuantizer.GetColorCount`.
- `Utils/TextExtensions.cs`: `Capitalize`, `ConvertToANSI`, `TrimIndentation`, `UppercaseFirstChar`; `XmlUtils.IsXmlDocument`.
- `IO/ChunkReader.cs`: `ReadChunkDouble`, `ReadChunkSByte`, `ReadChunkUInt`, `ReadChunkUshort` (format API symmetry; keep if the owner wants a complete reader).
- `Wad/Catalog/TrCatalog.cs`: `GetVersionString`, `IsSoundFixedByDefault`, `TryGetSoundInfoIdByDescription`; `Wad2.GetAllMoveablesReferencingSound`; `Wad2Writer.SaveToBinaryWriterFast`; `WadSample.ReadSound`.
- `LevelData`: `ObjectInstance.SetRotation{X,Y,Roll}Radians`, `MaterialCatalog.GetMaterialTypeName`, `MaterialCatalog.TryGetDefinition`, `MaterialData.GetPropertyVector`, `MaterialData.SetPropertyValue`, `LuaValueParser.SplitAndParseFloats`, `VectorInt2.FromPoint`, `SpriteAllocator.TransformTexCoord`, `SuiteDataMigration.HasMigrated`.
- Test-only (dead by the rule, delete with their tests): `RoomStructureSnapshot.DescribeFields`; `SectorFaceExtensions.Is{Positive,Negative}{X,Z}` (tested only); `DataVersion.GetCurrent` has 7 test references and no production caller **(unsure: check whether it is reached through reflection or the WadTool build)**.
- `Graphics/SharpDxConversions.ToSystem` (unused half of a pair).
- Package reference `System.IO.Hashing`: no type of it is used in TombLib (`PngWriter` has its own CRC). **(unsure: it may be kept as a version anchor for the shared output folder; check before removing.)** `K4os.Compression.LZ4.Streams`: no stream type is used.

Do not delete the math and collision candidates before AG-12 and AG-27 have landed: spatial queries and the seam check
may want exactly those helpers. Delete what is still unused after wave 3.

### 3.2 Duplicates of IDEKit or the framework

| TombLib type | Replacement | Call sites | Behavior | Drop-in? |
|---|---|---|---|---|
| `Utils/ReferenceEqualityComparer<T>` | `System.Collections.Generic.ReferenceEqualityComparer.Instance` (framework) | 21 files (TombLib 9, TombEditor 5, WadTool 2, TombIDE 1, Tools 1, tests 4) | identical: `RuntimeHelpers.GetHashCode` and `ReferenceEquals` | **yes** (contravariant `IEqualityComparer<object?>`) |
| `Utils/TaskbarProgress` | `Nickelony.Toolkit.Windowing` `TaskbarProgressHandle`, `WindowAttentionHandle` | 1 (TombEditor) | same COM taskbar calls; handle-based instead of static | near (TombLib.WPF already references Windowing) |
| `Utils/ShellLauncher` | `Nickelony.Toolkit.Subprocess` `ProcessRunner.Run` with `UseShellExecute` | 4 (TombIDE.Core, ScriptingStudio, Workbench.Wpf, TombLib.WPF) | Toolkit reports `ProcessRunOutcome` instead of throwing; `Reveal` (`explorer.exe /select,"path"`) has no Toolkit counterpart; the working-folder default differs | no, small |
| `Utils/PngWriter` | `Nickelony.Toolkit.Imaging.Png` `PngWriter` in fast mode | 1 (inside `ImageC`), but its output is written into compiled TombEngine levels (`Compilers/TombEngine/Textures.cs` via `SavePngToStreamFast`) | both use the Sub filter and `ZLibStream` at `Fastest`; chunk layout and BGRA-to-RGBA handling not compared **(unsure)** | only if a byte golden proves equal output |
| `Utils/ImageC` decoding (`FromStream`: GDI+ for PNG, BMP, JPEG, GIF, WMF/EMF; bzPSD for PSD; Pfim for TGA and DDS) | `Nickelony.Toolkit.Imaging` + `.Png`, `.Bmp`, `.Pcx` (packaged in `Libs/Nickelony`); `.Tga` and `.Psd` exist in IDEKit source but are **not packaged** | 18 call sites of `FromFile`/`FromStream` (TombLib 13, Rendering 4, WadTool 4, TombEditor 1) | GDI+ applies a PNG `gAMA` chunk, the Toolkit decoder probably does not **(unsure)**; no JPEG, GIF, WMF or DDS decoder in IDEKit | by format (Decisions): Toolkit for PNG, BMP, PCX, PSD, TGA; Pfim for DDS; SkiaSharp for JPEG and GIF |
| `Utils/SingleInstanceManagement` (WM_COPYDATA to the other process's window) | `Nickelony.Toolkit.SingleInstance` (already used by TombIDE and TombLib.Updates) | 4 (TombEditor 2, SoundTool 2) | different IPC; an old and a new version of a tool would no longer find each other | no; app work, owner's call |
| `Utils/Undo.cs` (`UndoManager`, `UndoRedoInstance`) | `Nickelony.Toolkit.Undo` | TombEditor 29+13 files, WadTool 15+3, tests 32 | TombEditor (`Undo/LegacyUndoBridge.cs`) and WadTool (`History/WadHistory.cs`) already keep their steps in a Toolkit history; `UndoRedoInstance` is still the step model of about 16 app files | no; retire with the app ports, never move into a new library |
| `Utils/FileSystemWatcherManager` | `Nickelony.Toolkit.FileWatching` | 2 (`LevelSettingsWatcher`, one TombEditor file) | TombLib's retries reloads per object; Toolkit coalesces file changes | no; move with `LevelSettingsWatcher` to TombEditor (already lane L39) |
| `Utils/Levenshtein.DistanceSubstring` | `Nickelony.Toolkit.FuzzyMatching` (`EditDistanceCalculator`, `ApproximateMatcher`) | 3 (TombEditor); DarkUI has its own copy | substring distance with an end index vs. whole-string distance with a cap; search ranking would change | no |
| `Services/DialogButtons`, `DialogChoice`, `DialogIcon`, `DialogDefaultButton` | `Nickelony.Toolkit.MessageBox` `MessageBoxButtons`, `MessageBoxOutcome`, `MessageBoxIcon` | 19, 30, 20 files | `DialogButtons` values equal `MessageBoxButtons`; `DialogChoice.TryAgain/Continue` are 10/11 (Win32) where `MessageBoxOutcome` has 8/9; `DialogDefaultButton` uses Win32 values | only where no code casts the numbers **(unsure: not searched)** |
| `Utils/DirectoryUtils.DeepCopy` | `Nickelony.Toolkit.FileOperations` | 1 (TombIDE.Core) | different conflict and error policy | no; move to TombIDE.Core |
| `Utils/Configuration.cs` (`ConfigurationBase`, XML, persisted by type name) | `Nickelony.Toolkit.Settings` (JSON) | all three apps | different file format of the users' settings | no |
| `Utils/RecentFileList`, `NaturalComparer`, `Logging` | none in IDEKit | | | keep |
| `PathC.GetRelativePath` | `System.IO.Path.GetRelativePath` | 11 TombLib + 10 app files | PRJ2 stores these relative paths; separator and case handling not compared **(unsure)** | only with the PRJ2 golden |

Done:

- `ReferenceEqualityComparer<T>` and `TaskbarProgress` are replaced (TL-02); `ShellLauncher` stays, because the Toolkit
  runner waits for the process it starts.
- `PngWriter` and the `ImageC` decoding are replaced by format as the Decisions say (TL-04).
- The dialog enums are replaced by the Toolkit MessageBox enums (no code cast their numbers; done with TL-02).

Outside TombLib core, noticed in passing: `TombLib.WPF/Services/MessageBoxService.cs` uses the `CustomMessageBox.WPF`
box, not `Nickelony.Toolkit.MessageBox`; `TombLib.WPF/Services/BrowseFolderDialog.cs` is a hand-written COM
`IFileDialog` wrapper next to `Nickelony.Toolkit.Dialogs` folder pickers. Both are UI-layer duplicates for the TombLib.WPF
lanes, not for this plan.

Nothing here is a candidate for moving into IDEKit: what is general (PNG writing, path helpers, natural sort) already
exists there or is too small; what is left is suite-specific.

### 3.3 Misplaced single-user code (moves out of TombLib, not into a new library)

- `LevelData/LevelSettingsWatcher.cs` and `Utils/FileSystemWatcherManager.cs` -> TombEditor (L39 already plans the first).
- `Utils/DirectoryUtils.cs` -> TombIDE.Core (its only caller).
- `Room.GetGeometryStatistics` -> an extension method next to the classic compiler (seam S14 below; one caller).
- `Utils/SuiteUserData`, `SuiteDataMigration`, `OldInstallScanner`, `LegacyInstallLocator` -> `TombLib/TombLib/UserData/`
  with namespace kept (L39). They stay in the Windows `TombLib`.

**Done (TL-03):** the watchers are in `TombEditor/FileWatching/` (namespace `TombEditor.FileWatching`), `DirectoryUtils`
is in TombIDE.Core (namespace `TombIDE.Core`), the user data helpers are in `UserData/` (namespace `TombLib.Utils`), and
`GetGeometryStatistics` is the extension method of S14.

After phase 0, what is left to split is about 255 files.

## 4. Target architecture

### 4.1 End state (full split)

```
                     TombEditor   WadTool   SoundTool   TombIDE.*   NgXmlBuilder
                          \          |          |          |           /
                TombLib.WPF ---- TombLib.Rendering                     |
                          \          |                                 |
            TombLib  (net10.0-windows: SharpDX Graphics, app support, facade referencing all below)
                          |
            TombLib.LevelData.Compilers  (net10.0-windows: classic + TombEngine + Pathfinding; DirectXTex, GDI+ resample)
                          |
            TombLib.LevelData  (net10.0: level model, sector geometry, PRJ2/PRJ IO, NG triggers, visual scripting,
                          |                RoomGeometryExporter, ResourcesC, analysis code of the agents)
            TombLib.Wad  (net10.0: WAD model, WAD2 IO, Tr4Wad and TrLevels import, GeometryIO, LuaProperties,
                          |            NgEncryption, AnimatedTextureSet, sample data)
            TombLib.Core  (net10.0: Types, IO, math, ImageC buffer and codecs seam, Texture/TextureArea, hashing,
                                       compression, packers, TRVersion, TrCatalog, Camera/ArcBallCamera/FreeCamera/Spline,
                                       Material data, IRenderableObject, IProgressReporter/IDialogHandler)
```

| Library | TFM | May reference | Files (approx.) | Lines | Packages |
|---|---|---|---:|---:|---|
| `TombLib.Core` | net10.0 | nothing of the suite | 50 | 11,300 | NLog, Blake3, K4os LZ4, Pfim, ColorThief, System.Drawing.Common (until the codec decision), bzPSD |
| `TombLib.Wad` | net10.0 | Core | 54 (Wad 31, GeometryIO 16, LuaProperties 6, NgEncryption, AnimatedTextureSet) | 12,400 | AssimpNet, NAudio.Core/Vorbis/Flac/Wasapi/WinMM (sample conversion is Windows-only at run time) |
| `TombLib.LevelData` | net10.0 | Core, Wad | 76 | 24,500 | NLog |
| `TombLib.LevelData.Compilers` | net10.0-windows | Core, Wad, LevelData | 30 | 23,600 | DirectXTexNet, RecyclableMemoryStream |
| `TombLib` | net10.0-windows | all four | 60 (Graphics 30, support 30) | 7,300 | SharpDX (files), NAudio for playback |

Why GeometryIO sits in `TombLib.Wad`: `WadMesh` imports and exports through it and its Assimp importer creates
`WadTexture` (C-f). Merging removes the cycle at no cost; the alternative seam (a texture factory callback, as
`BaseGeometryImporter.CreateForFile` already takes for texture paths) is possible later if someone wants GeometryIO alone.

Why the compilers stay `net10.0-windows`: BCn compression through DirectXTexNet has no neutral replacement, and the GDI+
bicubic resampling of UVRotate textures cannot be reproduced byte for byte by hand. The classic compilers could become
`net10.0` later behind an `IImageResampler` seam with the GDI+ implementation injected on Windows; not worth it now.

Why SharpDX Graphics stays in `TombLib` and does not move to `TombLib.Rendering`: the renderer rewrite on Silk.NET will
replace it; moving it now is wasted work. `TombLib.Rendering` already references `TombLib`.

### 4.2 Lean first cut (recommended now)

`TombLib.Data` (net10.0) = Core + Wad + LevelData of the table above, as one assembly (about 180 files, 48,000 lines;
`TombLib` keeps about 90 files: compilers, SharpDX graphics, app support). Cycles inside one assembly do not
block anything, so only the edges *out of* the neutral set need seams: S10, S11, S14, S15 (and S16 for Linux use of
ResourcesC). The compilers stay in `TombLib`. Later, if wanted, `TombLib.Data` splits into Core, Wad and LevelData with
seams S1 to S9, S12, S13; the folder layout below makes that a pure `git mv` plus csproj work.

### 4.3 Rules that keep the moves mechanical

- **`RootNamespace` = `TombLib` in every new project, folders copied as they are.** `TombLib/TombLib/Wad/Wad2.cs`
  becomes `TombLib/TombLib.Data/Wad/Wad2.cs` with namespace `TombLib.Wad` unchanged, so "namespace equals folder" still
  holds and no `using` changes anywhere. For the compiler project, `RootNamespace` = `TombLib.LevelData.Compilers` and
  the contents of `LevelData/Compilers/` go to the project root. Add one line to the AGENTS.md namespace exceptions
  (precedent: `TombLib.Workbench.Wpf.Hosting`).
- **`TombLib.csproj` stays and references the new projects.** SDK project references are transitive, so TombEditor,
  WadTool, SoundTool, TombIDE.*, TombLib.WPF, TombLib.Rendering, NgXmlBuilder and the tests compile without edits.
  Consumers that want less (SoundTool, TombIDE.Core, NgXmlBuilder) can switch their reference later, one at a time.
- **Seam extension methods take the namespace of their folder**: a method that must leave a type becomes an extension
  method in the higher library, in the namespace of the folder it lands in, and the callers add the `using` of that
  namespace. Where the folder's namespace is the type's own, call sites keep compiling as written
  (`material.SetStates(...)`, `soundInfo.SampleCount(settings)`, `transformation.TransformValueQuad(...)`); S14
  `room.GetGeometryStatistics(...)` lives in `LevelData/Compilers/`, so it is in `TombLib.LevelData.Compilers` and its
  callers import that namespace.
- **Catalog files do not move** (AGENTS.md: externally curated). The new library that loads them gets `None` items with
  `Link` pointing at `..\TombLib\Catalogs\...`, so a standalone consumer of the library gets them too; the output paths
  stay identical (check with OUT).
- **`DefaultPaths`**: each library that uses it sets `LinkGlobalPaths` (it is compiled per assembly). All libraries write
  to the shared output folder, so `ProgramDirectory` is unchanged.
- **Embedded resources**: `ResourcesC` opens `TombLib.ResourcesC.<name>`; the manifest name follows `RootNamespace` +
  folder, so with `RootNamespace=TombLib` it is unchanged. Set `LogicalName` anyway to make it explicit. `Logging.cs`
  reads a `version` resource from `Assembly.GetExecutingAssembly()`: it stays in `TombLib`.
- **`InternalsVisibleTo TombLib.Tests`** on each new project. Internals that cross the new boundaries: none found that
  would (the internal members of `Tr4Wad`, `TrLevels` and `TrCatalog` stay inside their library) **(compile will confirm)**.
- **Persisted names**: `ConfigurationBase` types are not in the moved set. XML serialization of catalogs and settings
  does not record assembly names. No `BinaryFormatter`, `Type.GetType` or assembly-qualified names were found in TombLib
  or the apps' level code.

### 4.4 Seams (content commits before the move commits)

| Id | Seam | Files | Needed for | Risk |
|---|---|---|---|---|
| S1 | Split `TRVersion` out of `LevelData/Enumerations.cs` into `LevelData/TRVersion.cs` (namespace kept); `TextureFootStep.GetNames(LevelSettings)` stays in LevelData | 1 file | full | low |
| S2 | Split `Utils/IDialogDescription.cs`: `IDialogHandler`, `IDialogDescription` stay low; the three `DialogDescripton*Unloadable` classes go to LevelData (folder `Utils/`, namespace kept) | 1 file | full | low |
| S3 | `TextureExtensions.BlendModeUserNames(LevelSettings)` and its `TRVersion` overload -> LevelData | `Utils/Texture.cs`; 5 callers (TombLib 3, TombEditor 1, WadTool 1) | full | low |
| S4 | `RectTransformation.TransformValueQuad(Dictionary<SectorFace, ...>)` -> extension method in LevelData, same namespace | 6 internal callers, unchanged | full | low |
| S5 | `Level.SectorSizeUnit` used by `FreeCamera` and `IOSettingsPresets`: a constant of the same value in Core, `Level.SectorSizeUnit` defined from it | 3 files | full | low |
| S6 | `LuaSyntax` out of `Utils/ScriptingUtils.cs` into its own file in Core | 1 file | full | low |
| S7 | `WadSample.CompileSamples` (3 overloads; 7 TombLib callers, SoundTool 1) -> a static class in LevelData or the compilers; `WadSoundInfo.SampleCount(LevelSettings)` -> extension in LevelData; `WadSounds.GetFormattedList(Level, ...)` (WadTool 2 callers) -> LevelData | 3 files | full | low |
| S8 | `AnimatedTextureSet.cs` (depends on Utils only) placed in the Wad library, folder `LevelData/`, namespace kept | 0 content | full | low |
| S9 | `NgEncryption.cs` placed in the Wad library, folder `NG/` | 0 content | full | low |
| S10 | Split `Graphics/Material.cs`: data and the four name constants -> Core; `SetStates(GraphicsDevice, bool)` -> extension in `TombLib` (7 callers unchanged) | 1 file | lean | low |
| S11 | `Graphics/IRenderableObject.cs` (empty marker interface) -> Core | 0 content | lean | low |
| S12 | (optional) GeometryIO alone: texture factory callback instead of `new WadTexture` in the Assimp importer | 1 file | only if GeometryIO is split from Wad | medium |
| S14 | `Room.GetGeometryStatistics` -> extension method in the compiler code (`LevelData/Compilers/RoomGeometryStatistics.cs`), namespace `TombLib.LevelData.Compilers` (its folder's); callers add the `using` | `Room.cs`, 1 caller | lean | low |
| S15 | **Imported geometry without SharpDX in the model.** Today `ImportedGeometry.DirectXModel` is both the GPU model and the CPU mesh data the compilers read (`Rooms.cs`, `TombEngine/Rooms.cs`), and `Update` returns early when `ImportedGeometry.Device` is null, so a headless compile skips imported geometry. Proposal: an interface in LevelData (`IImportedGeometryModel`: meshes with vertices, indices and materials, bounding box, triangle count) plus a factory delegate that `DeviceManager` sets where it sets `Device` today; the SharpDX `Model`/`ImportedGeometryMesh` and the `DirectXTexture` part move to `TombLib` and implement it. With the factory unset the behavior equals `Device == null` today. `DirectXModel` has 32 references (TombLib 17, TombEditor 12, Rendering 3), `DirectXTexture` 10. | `ImportedGeometry.cs` + consumers | lean | **high**: rendering, picking and compile of imported geometry; needs a Windows smoke test |
| S16 | `ResourcesC` returns `ImageC` decoded through `ImageC.FromStream` instead of a GDI+ `Bitmap` (LevelSettings converts the bitmap to `ImageC` today; `DeviceManager` uses the font bytes only) | 2 files | Linux use of LevelSettings defaults | low on Windows (same decoder); needs the codec golden |

**Done (TL-20):** S10 and S11 needed no content change: the Vulkan renderer took the device code out of `Material` (it
has no `SetStates`) and `IRenderableObject` has no members, and the layering map already places both in Core; they move
with TL-22. S16: `ResourcesC.LoadFontPage`, `LoadSkyPage` and `LoadTr5ExtraPage` decode the embedded PNG with the
managed texture decoder (`ImageC.DecodeTexture`, the same pixels on every platform) into a new `ImageC` on each call, so
the level settings defaults need no System.Drawing. The pages state no gamma and their transparent pixels are black, so
the pixels equal the GDI+ ones; the G7 goldens are unchanged.

**Done (TL-21):** S15 turned out smaller than planned: the Vulkan renderer had already taken SharpDX out of imported
geometry. `ImportedGeometry.Model` is plain mesh data (vertices, indices, submeshes by material, bounding box, triangle
count, CPU picking), loaded without a device, and the renderers build their GPU buffers from it, so no interface or
factory delegate is needed. What was left: `Submesh` (a material with its triangle indices) is placed with `Material` in
Core by the layering map, which removes the last layer exception of imported geometry, and the property
`ImportedGeometry.DirectXModel` is renamed to `LoadedModel`. G8 came first and is unchanged by both.

### 4.5 Guards

- A layering test (lane TL-00) keeps the map honest while the agent waves add code.
- After the split: an assembly-reference test like `Tests/TombLib.Tests/Architecture/DependencyLayeringTests.cs` (the
  neutral libraries reference no `-windows` assembly, no SharpDX, no DirectXTexNet, and only the allowed TombLib
  libraries); `Tools/DependencyAudit` needs no change.
- A short durable `docs/tomblib.md` describing the layers and the "where does new code go" rule.

## 5. Golden safety net

### 5.1 What exists

- `Tests/Shared/Characterization/Golden.cs` (`TE_UPDATE_GOLDENS=1` rewrites and fails on purpose; diffs are written to a
  temp folder), `LevelTextDump.cs` (deterministic text form of a `Level`, TombLib types only), `TextChecksum.cs` (FNV-1a),
  `LineDiff.cs`, `Invariant.cs`.
- `Tests/Shared/Characterization/FixtureLevel.cs`: a level built in code for TombEngine and TR2 (portals, splits, ghost
  block, triggers, Lua properties, event sets, imported geometry that never loads), goldens `FixtureLevel.txt` and
  `FixtureLevelTr2.txt` in TombEditor.Tests. It is built with `LevelBuilder.cs` and `RoomBuilder.cs`, the one level
  builder for new synthetic levels (rooms, slopes, steps, splits, walls, flags, portals, flip rooms, ghost blocks,
  objects). The editor part is `FixtureEditor.Create` in `Tests/TombEditor.Tests/Characterization/`.
- `Tests/Shared/Characterization/WadFixture.cs` and `WadTextDump.cs`: a wad built in code and a text dump; save and
  reload round trips (`WadSaveReloadCharacterizationTests` in WadTool.Tests).
- `Tests/Shared/Characterization/ChunkTreeDump.cs`: the chunk tree of a PRJ2 or WAD2 file with a checksum per leaf;
  `CatalogSetup.cs` loads the engine catalogs once. TombLib.Tests links the whole kit (see its `README.md`).
- `Tests/Shared/ClassicFloorData.cs`: reaches the classic compiler's floor data builder by reflection.
- `Tests/Shared/Characterization/CompileLevels.cs`, `CompiledLevel.cs`, `CompiledOutput.cs` and `CompilerStateText.cs`
  (G4/G5): levels for full compiles (the floor and portal levels of AG-29 plus ceilings, shading and objects, every face
  textured, a wad with Lara), a compile into a temporary game folder, and the text of the output: sections of the
  compiler's lists for every platform, whole-file and block checksums for Windows. Goldens in
  `Tests/TombLib.Tests/LevelData/Compilers/Goldens/` and `.../Compilers/TombEngine/Goldens/`.
- `TombEditor/Resources/assets/Wads/TombEngine.wad2`: the only real WAD2 in the repository. There is no `.prj2`, `.prj`,
  `.tr4`, `.wad` or `.tr2` fixture.
- Linux: `Tools/CloudSession/run-tests-linux.sh TombLib.Tests` runs a built test project without the Windows Desktop
  runtime and with the Unix build of System.Drawing.Common 6.0 (`libgdiplus`); 706 of 813 TombLib.Tests pass on Linux
  (8 are inconclusive there), the rest need WPF (`linux-test-baseline.txt`).

### 5.2 What to lock

Every golden is text: a readable dump plus checksums, so a failing comparison says *where* it differs.

| Id | Behavior | How | Platform |
|---|---|---|---|
| G1 | PRJ2 save and load | For the fixture level in every game version (TR1, TR2, TR3, TR4, TRNG, TR5, TR1X, TR2X, TR3X, TombEngine): save to a `MemoryStream`, golden = byte length + checksum + a **chunk tree dump** (chunk id, size, checksum of each leaf, walked with `ChunkReader`); reload, compare `LevelTextDump` with the source dump; save again, bytes identical (idempotence). Also `LoadFromPrj2OnlySettings` and `SaveToPrj2OnlyObjects`. | Linux and Windows |
| G2 | WAD2 save and load | `WadFixture` and `TombEngine.wad2`: load -> `WadTextDump` golden; save with a pinned `Timestamp` (it defaults to `DateTime.Now`) -> bytes checksum + chunk tree dump; reload and save again identical. | Linux and Windows |
| G3 | Room geometry | For each fixture room: `RoomGeometry` vertex positions, colors, normals and the `VertexRangeLookup` per `SectorFaceIdentity`, face shapes, plus `GetGeometryStatistics`. Floats printed round-trip ("R"). | Linux, then confirm on Windows |
| G4 | Classic compiled output | Compile the fixture for TR1-TR5, TRNG and TRX into a temp folder; golden = whole-file checksum and section checksums taken by reflection from the compiler's intermediate lists (rooms, floor data, boxes, overlaps, zones, object textures, meshes, animations, sound map). Needs a minimal wad with Lara built in code and a temp game folder (nothing has to exist in the game folder: section 10). Avoid UVRotate textures in the Linux fixture (GDI+ bicubic). | Windows authoritative; Linux for the non-texture sections |
| G5 | TombEngine compiled output | As G4; the texture block goes through DirectXTex, so Linux compares every section except textures. | Windows authoritative |
| G6 | Pathfinding (boxes, overlaps, zones) | **Owned by AG-29** (its first step is exactly these goldens for every game version). Reuse its synthetic levels for G4/G5. | Linux |
| G7 | Image codecs | Decode the five `ResourcesC` resources and a small committed corpus (PNG with and without `gAMA`, TGA, BMP, PSD, DDS, JPEG) -> pixel checksums; `PngWriter` output bytes for fixed images. Tells whether a replacement gives the same decoded pixels (encoder output is compared as decoded pixels, see Decisions). | per platform, tagged |
| G8 | Imported geometry (for S15) | The `ImportedGeometry` level of the G4/G5 compile levels: an OBJ model written in code and imported at build time, placed in every lighting model, turned, scaled and tinted, imported once more without mapped UVs; and a geometry whose file is missing (no model, skipped). | Linux and Windows (no device needed); whole-file checksums on Windows |

Not coverable without fixture files the repository does not have: legacy `.prj` import (`PrjLoader`), `Tr4Wad` (`.wad`)
and `TrLevel` import. Ask the owner for small redistributable samples, or leave them uncovered and do not move-edit them
(pure `git mv` only).

### 5.3 Determinism traps found

- `Wad2.Timestamp = DateTime.Now`: pin it in G2.
- `Parallel.For`/`ForEach` in `Prj2Writer` (per room), `Compilers/Rooms.cs` (3), `TextureAlpha`,
  `Compilers/Wad.cs` (samples): if any of them writes to shared ordered state, the golden will
  flicker. Run each new golden five times in the lane that adds it.
- `Compilers/Textures.cs` uses `new Random(31459)` (seeded, fine).
- Floating point: `MathF` transcendental functions go to the C runtime, which differs between Windows and glibc in the
  last bit. If Linux and Windows goldens differ, keep the Windows golden authoritative and print floats in dumps with a
  fixed precision, never rounding integer data.
- Imported geometry needs no device since the Vulkan renderer: a headless compile (tests, TombIDE batch builds) includes
  every imported geometry whose file loads, and skips one whose file did not load (no model) without a warning. G8 locks
  both.
- `Prj2Writer.SaveToPrj2OnlyObjects` (the editor's object clipboard) gives each object an id made of its room and
  `GetHashCode()` cut to 22 bits, and `LoadFromPrj2OnlyObjects` finds trigger targets in the level by that id. The bytes
  differ from run to run (G1 shows the object chunks without sizes or checksums and compares the objects read back),
  and two objects of one room whose cut hash codes agree get the same id: the loader keeps the first (`TryAdd`) and the
  other is missing from the paste. Not fixed.
- `Wad2Writer` keeps the file of the last `SaveToFile` in a static field, and `SaveToStream` writes the relative path
  of a texture file against it: process-wide state, so the bytes of a wad with texture files depend on what was saved
  before. The wads of G2 have no texture files (the test checks it).
- The default paths of `LevelSettings` (game folder, level file, executable, Lua script, sample folders) are built with
  `Path.DirectorySeparatorChar`, so a new level saved on Linux has other PRJ2 bytes than on Windows. G1 writes them with
  `\` before saving, which changes nothing on Windows.
- `SetArbitaryRotationsYX` (the PRJ2 loader of lights, flyby cameras and imported geometry) turns a stored X rotation of
  exactly -90 degrees into -90 plus 180 degrees on Y (it tests `> 270` after normalizing -90 to 270). A spot light of
  the fixture that points straight down comes back turned around Y at every load, so a save of a loaded level is not
  the same bytes (G1 locks this). A light keeps its direction; a flyby camera that looks straight down would turn its
  picture by 180 degrees. Not fixed.
- A full PRJ2 load of a TombEngine level sets `RemapAnimatedTextures` to false; `LoadFromPrj2OnlySettings` (TombIDE)
  keeps the stored value, so the two reads of one file disagree (G1 locks both).
- G3 found no nondeterminism: the room geometry and its relight give the same dump on every run and after a rebuild.
  The geometry is float arithmetic and square roots only; the relight of a spot or sun light also calls `Math.Cos`
  and `Math.Sin` (C runtime), so the colors of a room with such a light are the part to confirm on Windows. The dump
  writes negative zero as zero: its sign follows the order of the operations, not the geometry.
- `RoomGeometry.Build(room, useLegacyCode: true)` throws `ArgumentOutOfRangeException` for a sector without an extra
  floor split (`LegacyWallGeometry` reads `ExtraFloorSplits[0]`). Only the PRJ import calls it, and a PRJ sector always
  has one; the G3 legacy golden gives every sector the splits a PRJ import would.
- G7 found no nondeterminism, but what the decoders read differs. `ImageC.FromStream` throws `NotImplementedException`
  for a gray TGA (Pfim's 8-bit gray format is not mapped); bzPSD returns before the pixels of a PSD whose image
  resource section or layer section is empty, so such a file throws `NullReferenceException` (wrapped by
  `Parallel.For`); no current path reads PCX. On Windows `ImageC.FromStream` reads a PNG that states its `gAMA`
  through GDI+, which applies it; elsewhere the managed decoder ignores it, so those pixels have one golden per platform.
- `PngWriter` output bytes come from the zlib inside the .NET runtime (level `Fastest`); a runtime with another zlib
  can change the compressed bytes while the filtered scanlines and the decoded pixels stay equal. The G7 golden
  records all three.
- A level, a wad, a compiled level, an `.anim` file and every XML file that `XmlUtils.WriteXmlFile` writes to a path go
  through `SafeFileWriter` (over `Nickelony.Toolkit.AtomicFiles`): a new file beside the old one, which takes its place
  only when it is complete. Code that saves a file of the user uses it too.
- Found by G4/G5 (TL-14/15), none of them fixed:
  - The TombEngine level header holds the version of the TombLib assembly and `Environment.MachineName.GetHashCode()`,
    which .NET randomizes per process, so two compiles of the same level never give the same file. The goldens checksum
    the file without those eight bytes (offsets 4 to 11).
  - A Debug build of the compilers writes diagnostic files into the working folder: `Portals.txt` (opened with
    `File.OpenWrite`, which does not truncate, so a shorter dump keeps the tail of a longer one) and
    `OutputDebug\*.png` (on Linux these are file names with a backslash in the working folder). The goldens run the
    compile with the working folder set to the temporary game folder.
  - Every compile relights all rooms (`Parallel.ForEach` over the rooms; each room writes only its own data). The
    goldens ran five times on Linux without a difference, whole files included.
  - The classic compilers quantize the TR1 to TR3 pages to 8 bits through a GDI+ `Bitmap` and read the default font, sky
    and TR5 extra pages through GDI+ (`ResourcesC`); TombEngine reads its default sky the same way. On Linux this needs
    `libgdiplus` and the Unix build of System.Drawing.Common 6.0: `Tools/CloudSession/run-tests-linux.sh` copied the
    stub assembly of the package (`lib/net6.0`, which throws `PlatformNotSupportedException`) and now copies
    `runtimes/unix/lib/net6.0`.
  - TR5 compresses its samples to MS-ADPCM through the Windows audio codecs (`WaveFormatConversionStream`), so a TR5
    level with sounds cannot be compiled on Linux; the G4 levels give TR5 no sound.

### 5.4 Where the tests live

Before the split: `Tests/TombLib.Tests/` in folders that mirror the source (`LevelData/IO/`, `Wad/`, `LevelData/`,
`LevelData/Compilers/`, `Utils/`), goldens in a `Goldens/` folder next to them, fixtures moved to
`Tests/Shared/Characterization/` (TE level builder part of `FixtureLevel`, `WadFixture`, `WadTextDump`, the catalog
setup) so TombLib.Tests, TombEditor.Tests and WadTool.Tests share one copy. After the split: one `net10.0` test project
`Tests/TombLib.Data.Tests` (or one per library in the full split) that runs on Linux with a plain `dotnet test`, and the
goldens move with their tests in a move commit. The goldens started in TombLib.Tests because `TombLib` targeted
`net10.0-windows` then; `TombLib.Data.Tests` references `TombLib.Data` alone, so the goldens of compiler code stay in
TombLib.Tests.

## 6. Lanes

Same conventions and check codes as `docs/cleanup-lanes.md` (B, T(...), OUT, GREP, SMOKE, Gate). "Now" = can run during the
agent waves; everything that moves or edits shared TombLib files waits until wave 4 is merged into `agents/integration`.

### Phase 0

#### TL-00. Layering ratchet test (now)

- Goal: stop new cross-layer edges while the agent waves add code.
- Scope: `Tests/TombLib.Tests/Architecture/TombLibLayeringTests.cs`: a source scan of `TombLib/TombLib` that maps each
  folder (and the named single files of section 4.4) to its target library, and fails on a reference to a higher layer
  or on a new use of `System.Drawing` (beyond the primitives), SharpDX, DirectXTexNet, `Microsoft.Win32` or P/Invoke in
  a file not already on the list. Today's edges (section 2.1) are the named exceptions; the list only shrinks.
- Risk: low. Check: B, T(TombLib.Tests) on Linux.
- Depends on: none.

#### TL-01. Dead code (after wave 3)

- Scope: section 3.1, each member confirmed by deletion and build; tests of test-only members deleted with them;
  `System.IO.Hashing` and `K4os.Compression.LZ4.Streams` references if confirmed unused.
- Risk: low. Check: B, TOOLS, T(TombLib.Tests, TombEditor.Tests, WadTool.Tests, TombIDE.Core.Tests), OUT (a removed
  package changes the output: list it).
- Depends on: AG-12, AG-27 merged.
- Status: done.

#### TL-02. Drop-in replacements (after wave 4)

- Scope: `ReferenceEqualityComparer<T>` -> framework comparer (21 files) and delete the type; `TaskbarProgress` ->
  Toolkit Windowing; `ShellLauncher` -> Toolkit Subprocess only if the owner accepts the outcome-instead-of-exception
  change (otherwise leave it).
- Risk: low. Check: B, T-CI, SMOKE (taskbar progress during a TombEditor compile).
- Depends on: TL-01.
- Status: done; `ShellLauncher` is left as it is (section 3.2).

#### TL-03. Single-user relocations (after wave 4; overlaps L39)

- Scope: section 3.3 plus the L39 items that touch TombLib core (`TombEngineTexInfoManager` namespace, `BatchCompileList`
  file move, install helpers into `UserData/`).
- Risk: medium [PATH]. Check: B, TOOLS, T(TombLib.Tests, TombEditor.Tests, TombIDE.Core.Tests), OUT.
- Depends on: TL-02. Replaces the TombLib part of L39.
- Status: done (section 3.3); `BatchCompileList` is in `LevelData/`, `TombEngineTexInfoManager` in the TombEngine
  compiler namespace.

#### TL-04. Behavior-changing replacements (owner decision, not on the critical path)

- Candidates: `SingleInstanceManagement` -> Toolkit SingleInstance; `Levenshtein` -> FuzzyMatching; dialog enums ->
  Toolkit MessageBox enums; `PngWriter` -> Toolkit Png (pixel-equal decoded output, see Decisions); `ImageC` codecs ->
  Toolkit Imaging for PNG, BMP, PCX, PSD and TGA, Pfim for DDS, SkiaSharp for JPEG and GIF (see Decisions); retiring
  `Utils/Undo.cs` with the app undo ports.
- Each is taken when the functional end result is the same (Decisions); WMF/EMF has no replacement yet and is listed
  for the owner if a caller needs it.
- One lane per accepted item; each states its behavior change in its report and in the commit message.
- Status: the dialog enums, `PngWriter` and the `ImageC` codecs are done; the other candidates are open.

### Goldens

#### TL-10. Shared fixtures (now)

- Scope: move the level-building part of `FixtureLevel`, `WadFixture`, `WadTextDump` and the catalog setup into
  `Tests/Shared/Characterization/`, link them into TombLib.Tests; add a chunk tree dump helper (`ChunkReader` walk).
  Coordinate with AG-29, which builds synthetic pathfinding levels: one level builder, not two.
- Risk: low [PATH] (existing goldens must stay byte-equal). Check: T(TombEditor.Tests, WadTool.Tests, TombLib.Tests)
  with goldens unchanged.
- Depends on: none (touches tests only). Conflicts possible with AG-29 test files: sequence after AG-29 lands or agree on
  the location with that session.

#### TL-11. G1 PRJ2 and TL-12. G2 WAD2 (now, parallel)

- Scope: section 5.2. Tests in `Tests/TombLib.Tests/LevelData/IO/` and `Tests/TombLib.Tests/Wad/`.
- Risk: low. Check: T(TombLib.Tests) on Linux with the script and on Windows; five runs, no flicker.
- Depends on: TL-10.

#### TL-13. G3 geometry and TL-17. G7 codecs (now, parallel)

- Check: as above; G7 also commits the small image corpus (generated or license-free images only).
- Depends on: TL-10.

#### TL-14. G4 classic compile and TL-15. G5 TombEngine compile (after AG-29)

- Scope: section 5.2; reuse AG-29's levels and its reflection access to compiler state.
- Risk: medium (fixtures that satisfy the compiler, determinism). Check: T(TombLib.Tests) on Windows (authoritative)
  and Linux (non-texture sections).
- Depends on: TL-10, AG-29.

G6 needs no lane (AG-29). G8 is part of TL-21.

### Split (after the agent waves and the goldens)

#### TL-20. Lean seams (content only)

- Scope: S10, S11, S16 (section 4.4). No file moves. S14 is done: `GetGeometryStatistics` is an extension method in
  `LevelData/Compilers/RoomGeometryStatistics.cs`.
- Risk: low. Check: B, T-all goldens unchanged.
- Depends on: TL-03, TL-11 to TL-13, TL-14.
- Status: done (section 4.4).

#### TL-21. Imported geometry seam (S15)

- Scope: section 4.4, S15; G8 added first in the same lane (separate commit).
- Risk: high. Check: B, T-all, SMOKE on Windows (add, move, render, pick, relight and compile imported geometry in
  TombEditor; geometry browser preview; WadTool unaffected), G4/G5/G8 unchanged.
- Depends on: TL-20.
- Status: done (section 4.4); the Windows SMOKE is open.

#### TL-22. Create `TombLib.Data` (moves only)

- Scope: new `TombLib/TombLib.Data/TombLib.Data.csproj` (`net10.0`, `RootNamespace` TombLib, `Nullable` disable,
  `AllowUnsafeBlocks`, `LinkGlobalPaths`, IVT TombLib.Tests, linked catalog items, the packages of section 4.1 for
  Core+Wad+LevelData); `git mv` of the folders and files of Core, Wad and LevelData; `TombLib.csproj` references it and
  drops the moved packages; solution entry. One commit with moves and project files only; AGENTS.md exception line in
  a separate commit.
- Risk: medium [PATH] (catalog copy, embedded resources, shared output). Check: B, TOOLS, T-all, OUT (identical file set
  and sizes except the new `TombLib.Data.dll`), GREP (`TombLib/TombLib/` paths in Tests, Tools, .github, Installer).
- Depends on: TL-21.
- Status: done. TombLib itself had become `net10.0` with the Vulkan renderer, so both projects target plain .NET.
  The compile found two internals that cross the boundary (`TextGrid` and `QuantizationHelper.ConvertAlpha`, used by the
  compilers), so `TombLib.Data` also lets `TombLib` see its internals. `TombLib` no longer links `GlobalPaths`, which
  only the moved code uses. OUT: the same files with the same catalogs, plus `TombLib.Data.dll`, `.pdb` and
  `.deps.json`; the assemblies that reference `TombLib.Data` and every `.deps.json` change in size.

#### TL-23. Neutral test project and Linux run

- Scope: `Tests/TombLib.Data.Tests` (`net10.0`), move the goldens of TL-11 to TL-13 and TL-17 into it; assembly-reference
  architecture test; a Linux CI job for it (optional).
- Risk: low [PATH]. Check: `dotnet test` on Linux without the script; T-CI on Windows.
- Depends on: TL-22.
- Status: done for G1, G2 and the managed part of G7, byte for byte the same goldens; a Linux workflow
  (`tomblib-data-tests.yml`) and a step of the Windows build run the project. G3 stays in TombLib.Tests: every room
  geometry dump holds the counts of `GetGeometryStatistics`, which is compiler code in `TombLib`, so it moves with the
  compiler tests of the full split. The SkiaSharp and platform decoder goldens of G7 stay too, as they need the image
  layer of `TombLib`.

#### TL-24. Documentation

- Scope: `docs/tomblib.md` (layers, what goes where, the seams), AGENTS.md pointer, work-plan update (C7 for TombLib,
  L39 superseded parts), the layering test's map updated to the new projects.
- Depends on: TL-22.
- Status: done. The layering map names the project of each library, and a test keeps every file in it.

#### Optional full split: TL-30 to TL-34

- TL-30 seams S1 to S9 (content only, low risk); TL-31 `TombLib.Core`, TL-32 `TombLib.Wad`, TL-33 `TombLib.LevelData`
  (each a `git mv` out of `TombLib.Data`, which then disappears); TL-34 `TombLib.LevelData.Compilers`
  (`RootNamespace` `TombLib.LevelData.Compilers`, contents at project root). Same checks as TL-22, plus G4 and G5
  unchanged.
- Status of TL-34: done as `TombLib.Compilers` (TL-SPLIT), on `TombLib.Data` alone, with the folder
  `LevelData/Compilers/` and the namespaces kept (root namespace `TombLib`); the namespace rename and the flattening
  of the folder are a separate scripted change. `TombLib` no longer references the compilers, so `TombLib.Rendering`,
  `TombLib.WPF` and the workbench do not link them; `Tests/TombLib.Tests/Architecture/TombLibProjectGraph.cs` pins the
  project graph.

## 7. Placing new code during the agent waves

So that nothing the agents add has to move later:

- **Pure analysis over the level model** (AG-12 spatial queries, AG-26 playability, AG-27 seam check, AG-20 light
  estimates): new folder `TombLib/TombLib.Data/LevelData/Analysis/` (namespace `TombLib.LevelData.Analysis`), one
  sub-folder per capability if large (`Spatial/`, `Seams/`). Allowed dependencies: the level model, Wad model, Types,
  `MathC`/`Collision`. Not allowed: `Graphics`, `Compilers`, `System.Drawing` (beyond `Color`/`Point`), NLog singletons
  (imported geometry is read through `ImportedGeometry.LoadedModel`, plain mesh data of the level model). Results are
  plain records, so the editor tint of AG-27 and the agent answers both use them.
- **AG-23 movement profile as level data**: the profile type in `LevelData/` (namespace `TombLib.LevelData`),
  a property of `LevelSettings`, a new PRJ2 chunk in `Prj2Chunks`/`Prj2Writer`/`Prj2Loader`. To keep existing files
  byte-identical (G1), write the chunk only when the profile differs from the default **(owner/AG-23 decision)**; if it
  is always written, G1 is regenerated in the AG-23 commit with the reason.
- **AG-28/AG-29 pathfinding**: shared generator code in `LevelData/Compilers/Pathfinding/` (namespace
  `TombLib.LevelData.Compilers.Pathfinding`), per-engine differences as named points; the on-demand preview entry
  point there too (it needs compiled room data, so it belongs with the compilers). No reference to `Graphics` or
  `System.Drawing`. The preview and its zone layer for the text map live together in
  `LevelData/Compilers/Pathfinding/Preview/`; the layer draws on the grid of `Analysis.TextViews` (the Compilers layer may
  use Analysis), so it is tested on Linux against the generator, and TombEditor only wraps it in queries. Golden tests in
  `Tests/TombLib.Tests/LevelData/Compilers/`, synthetic level builder in `Tests/Shared/Characterization/` so TL-14
  reuses it.
- **Anything UI, settings or process related** (AG-01 suite settings, AG-02 instances): not in TombLib or TombLib.Data; it
  belongs in `TombLib.Workbench` (already `net10.0`) or the apps.
- **No new code in `Utils/`** unless it is pure and has no TombLib dependency; no new members on `Room`, `Level` or
  `LevelSettings` that reference compiler or graphics types.
- TL-00 enforces most of this automatically once it lands.

## 8. Shared compiler code

The classic compiler (`LevelData/Compilers`) and the TombEngine compiler (`LevelData/Compilers/TombEngine`) began as
copies of each other, so a fix to one often has to be made in the other too. They are not one compiler with two
outputs, though: much of their code writes the file format of its engine. The rule (owner, 2026-12-20) is to share only
what is truly the same:

- **One shared core per piece of work, and each real difference a named per-engine point** (a member of a small rules
  object, as `PathfindingRules` is for the pathfinding), not a deep inheritance chain between the compilers.
- **Goldens first, byte-identical at every step.** Each piece is locked by golden tests of the compiled output before
  it is touched, and every commit leaves them byte for byte the same. A change that alters one byte of the output is a
  fix, not a sharing step, and goes in its own change with the reason.
- **One concern per change.** Sharing, renames and moves are separate commits (the move rules of `AGENTS.md`).

In P1, with the agent work:

1. **Pathfinding (AG-29, done).** Golden tests of the boxes, overlaps and zones for every game version came first; then
   one generator in `LevelData/Compilers/Pathfinding/` with `PathfindingRules` per engine replaced the two copies. The
   places where it disagrees with the engines are listed in [pathfinding.md](pathfinding.md) and not fixed here.
2. **Names that describe the work.** The two copies were `PathfindingDecompiled.cs`, with `dec_` prefixes left from the
   decompiled TRLE tools; the generator names its boxes, overlaps and zones and the steps that build them for what they
   are, and the `PathfindingDecompiled` files are gone. Anything in the compilers still named after the decompile is
   renamed the same way: a rename-only commit, with the goldens byte-identical.

In P2, after the goldens that lock the compiled output (TL-10, with G4 and G5 of TL-14 and TL-15) and after the project
move (TL-22), so that no file is shared and moved in the same breath. In this order:

3. **Floor data and collision** (`FloorData.cs` and `TombEngine/FloorData.cs`): share how a sector is read (its shape,
   its splits and portals) and the plane math. The encoders stay per engine: the classic floor data words and the
   TombEngine collision planes and materials are different formats.
   Status: done (CS-3). `Collision/RoomSectorShape` reads the floor and ceiling of a sector for both compilers (and the
   TRX triangulation), with `SectorShapeRules` naming the two differences: the height unit (clicks or world units) and
   the step half of a diagonal step (a step per diagonal corner for TombEngine; one step for both corners, the walkable
   half of a diagonal wall and the approximated sloped step for the classic encoding). TombEngine's plane math is on the
   shared shape; the classic encoder writes corner values and offsets, not planes, so it has no plane math to share.
   A golden of the TombEngine collision planes with exact float bits came first; the floor data words were already
   written in full. The trigger words and the full-wall portals stay per engine (formats and object tables differ).
4. **Rooms** (`Rooms.cs` and `TombEngine/Rooms.cs`, about 58% alike): the vertex merge (`GetOrAddVertex` over
   `Geometry/VertexMerger`) and the portal shading (`MatchDoorShades` with `FindConnectedRooms`). The open PR #1210
   (portal shade interpolation) changes both copies, so it lands, or is ported, before this step.
   Status: the vertex merge is shared (CS-4); the portal shading followed in step 7. `Geometry/RoomGeometryFaces` walks
   the faces of a room's own geometry that both compilers write (the faces left out with their warnings, the corner
   order, the front and back textures), `Geometry/RoomVertexMerger` adds their corners through `VertexMerger`, and
   `Geometry/RoomGeometryRules` names the differences: the vertex type and how a point becomes one, the comparer and the
   texture span (256 or 1024 pixels). `RoomGeometryStatistics` uses the same walk. A golden of the room vertices with
   exact float bits came first. PR #1210 was not ported: its edge test drops the vertices of the rooms whose portal lies
   one unit off the plane where the rooms meet (negative-side wall portals, ceiling portals), so every portal between
   rooms of other light gets a seam (`PortalShadeMatchTests`). The shading itself is shared since step 7, so a fix
   to it is made once. `FindConnectedRooms` had no caller in either compiler and is deleted.
5. **Texture and sprite packing**: `Util/TexInfoManager.cs` and `TombEngine/TombEngineTexInfoManager.cs` (about 43%
   alike), `Util/SpriteAllocator.cs` and `TombEngine/TombEngineSpriteAllocator.cs` (about 49%).
   Status: done (CS-5). `LevelData/Compilers/TexturePacking/` holds what both do alike: the padding fitted to a tile
   (`PagePadding`), first-fit pages (`PagePacker`), the atlas that grows by 256 pixels (`GrowingAtlas`), the edge pixels
   repeated into the padding (`EdgePadding`), the lookup of a texture info at any turn of the corners and the turn of the
   face (`TexInfoLookupRules.FindRotation`, `FaceCorners`), the ten shapes of an animation that the lookup knows
   (`AnimatedTextureVariations`), the child areas of a parent (`ChildTextureArea`), the alpha scan (`TextureAlpha`) and
   one `SpriteAllocator`. The named differences: `SpritePackingRules` (classic pages of 256 pixels, unpadded; one padded
   TombEngine atlas) and `TexInfoLookupRules` (how close two corners must be). The parent areas with
   their search and merges (`TextureAreaCollection`, `ParentTextureArea`, `EqualPictures`) and the animations
   (`TextureAnimations`) are shared too; the texture info formats, the pages with bump maps and the atlases with normal
   and material maps stay per engine ([texture-packing.md](texture-packing.md)).
   Goldens of the packing with padding, overflowing pages, animations and sprites (`TexturePackingGoldenTests`) came
   first; the animated UV pages of the classic compiler (GDI+) have a golden per platform.
6. **The compile driver**: `LevelCompilerClassicTR` and `LevelCompilerTombEngine` (about 51% alike): the order of the
   steps, the rooms reachable through portals, the sound sources, the cameras and the sinks (the follow-up table of
   [pathfinding.md](pathfinding.md) gives the copies with their lines).
   Status: done (CS-6). `LevelData/Compilers/Objects/` numbers what both drivers number alike: `CameraTables` (cameras,
   flyby cameras and sinks in the order of the rooms, with `ObjectTableRules.SinksFollowCameras` naming the one
   difference: the classic sinks follow the cameras in one list, TombEngine numbers them from 0), `SoundSources` (the
   sources the file holds and the rooms of a flip pair each plays in), `EnginePosition` and `FlybyCameraEntry` (the
   rounded positions and flyby values both write, and the warning about a camera number used twice) and
   `TriggerParameterEncoder` (the old `GetTriggerParameter` of both floor data files, over the tables each compiler gives
   it). The structures, flags and sink boxes of each file format stay in each compiler. The rooms reachable through
   portals had no reader in either compiler and are deleted. The order of the steps stays per compiler: the six steps
   they run alike in the middle (pathfinding, sound sources, items, cameras and sinks, floor data) sit between steps that
   only one of them has (NG plugins and five level writers; the engine version check, materials, sprites, buckets, the
   Lua property script and the node scripts), so a shared order would be a template method with abstract steps on
   `LevelCompiler` or a list of delegates, which hides the order without removing code. A golden of the object tables
   and trigger words of a level built for them (`CompiledObjectTablesGoldenTests`) came first.

7. **The pieces the compilers still carried in copies** after steps 3 to 6: in the rooms, the wad conversion and the
   texture managers.
   Status: done (CS-7). `LevelData/Compilers/Lighting/` holds the portal shading (`PortalShadeMatcher` over
   `ShadeMatchRoom` views, with `ShadeColorRules` naming how each compiler reads, blends and writes a vertex color:
   16-bit, NG 24-bit or TR5 32-bit words for the classic compiler, float colors for TombEngine), the light effect,
   water scheme and interpolation of a room (`RoomLighting`), the four sectors around a grid corner (`PortalCorner`) and
   the light of merged geometry (`MergedGeometryLight`). `LevelData/Compilers/WadConversion/` holds the mesh trees
   (`MeshTrees`, with the skin bones each compiler takes), the sounds a level holds (`SoundSelection`) and the sound
   map and TR3 sound record (`SoundDetails`). Smaller pieces joined the folders of steps 3 to 6: the footstep sound
   of a sector (`Collision/SectorFootstep`), the triggers of a sector (`Objects/SectorTriggers`), the portals of a
   room in sector order (`Geometry/PortalBuilder`), the room header and alternate kind (`CompiledRoomHeader`), the
   growth of a parent texture area (`TexturePacking/ParentTextureAreaBounds`) and the walk over the sprite sequences
   (`TexturePacking/SpriteSequences`). Code that no caller reached went with it: the recursive mesh tree builder, the
   debug Wad.txt dumps, the auxiliary sectors and `tr_meshtree`. What stays per engine differs on purpose: the light
   conversion, the vertex effects, the static mesh merge, the imported geometry light, the animations, the trigger type
   codes (TombEngine has no skeleton trigger).

8. **The rooms and the walls of each compiler as named steps.** `BuildRoom` of both compilers calls the same steps under the same names; the two stay
   two families, without a shared base. The faces of a room are built by `RoomMeshes/ClassicRoomMesh` and `RoomMeshes/TombEngineRoomMesh` in the steps
   `AddOwnFaces`, `AddMergedStatics` and `AddImportedGeometry`, and the effects of its vertices by `Lighting/ClassicVertexEffects` and
   `Lighting/TombEngineVertexEffects`. TombEngine has two pieces more: `TombEngineRoomTextures` (blend mode, material and texture info of a face) and
   `TombEngineRoomNormals` (normals and tangents of all rooms, after their texture coordinates are known). The room above a wall and the rooms behind it
   are found in one place for each compiler: `Collision/ClassicWallNeighbors` and `Collision/TombEngineWallNeighbors`.
   Status: done.

Status of section 8: done. Each step shared what the two compilers do alike, with the differences as named rules and the
formats per engine; every golden stayed byte for byte the same at every sharing commit. The copies that are left are
listed in the follow-up table of [pathfinding.md](pathfinding.md) and under "Left as they are" below; the places where
the two compilers disagree are in section 8.1, kept as they were for the owner.

Left as they are:

- **The rest of `Structs.cs`, `Wad.cs` and `Textures.cs`** of both compilers. They write the format of each engine; what
  looks alike now is the shape of the code (the static bounding box clamps into two structs, the animation dispatches,
  the texture page writers), not the same job, and a shared layer would be a switch per engine in every method.
- **The `tr_*` binary structs.** Their names mirror the engines' own structures and the names the community tools and
  documentation use, so a reader can match them field for field; they keep those names, outside the naming rules.

### 8.1 Where the two compilers disagree

Found while sharing the code and not changed, because each change alters compiled levels and is the owner's call. Those of
the pathfinding are in [pathfinding.md](pathfinding.md).

Floor data and collision:

- **Split direction.** The classic compiler reads the direction of the split of a surface from its heights in clicks,
  TombEngine from world units. With heights between two clicks the classic one can split along the other diagonal than the
  editor draws.
- **Ghost blocks** change the heights but not the split direction, in both.
- **Full walls next to portals.** The two choose in different ways which neighbouring portal a full wall leads through; not
  compared in depth.

Rooms:

- **Portal shading.** TombEngine compares vertices as floats but stores the matched color under the position cut to whole
  units, so of two vertices less than a unit apart (merged statics, imported geometry) the later one decides both.

Textures:

- **Which quad belongs to an animation.** The classic lookup accepts each corner within 5 pixels on each axis; TombEngine adds
  up the squared distances of the four corners, so a frame moved by 2 pixels both ways is found by the classic one only.
- **Faces outside of the texture**, or spanning more than 256 pixels, are skipped by the classic compiler and not checked by
  TombEngine.
- **Wad textures that equal a frame of an animated level texture** get the animation in the classic compiler
  (`TextureSimilar`, with `RemapAnimatedTextures`) and never in TombEngine.
- **Padding of 0.** The atlas of an animated texture in TombEngine still reserves 1 pixel around each frame, but
  `CreateAtlas` is called for it with `forceMinimumPadding` false and fills none, so that pixel stays empty. The
  atlases of rooms, moveables and statics fill theirs. Textures that move their UVs have no padding at all.

Objects:

- **Sniper cameras.** The classic compiler marks them locked and leaves out their move timer; TombEngine has no flag for them
  and compiles a plain camera.
- **Flyby sequences and numbers above 255** wrap in a classic file, which stores them in a byte, while the trigger holds
  ten bits: a trigger of sequence 256 finds nothing. The editor allows such numbers.
- **AI objects in TR3 and TR3X.** The catalog marks them, but the classic compiler keeps them apart from TR4 on only. They
  compile as items, and a trigger on one warns and names item 0.

## 9. Effort

| Part | Sessions | Parallel? |
|---|---:|---|
| Phase 0 (TL-00 to TL-03) | 3 to 4 | TL-00 now; the rest sequential after the waves |
| Goldens (TL-10 to TL-15, TL-17) | 5 to 7 | TL-11, 12, 13, 17 in parallel after TL-10; TL-14/15 after AG-29 |
| Lean split (TL-20 to TL-24) | 4 to 5 | sequential; TL-21 needs a Windows session for SMOKE |
| **Lean total** | **12 to 16** | about 2 to 3 days with 3 to 4 parallel sessions |
| Full split extra (TL-30 to TL-34) | 5 to 6 | sequential |
| Behavior-changing replacements (TL-04) | 1 each | independent |

The long pole is not code volume but Windows verification (TL-14/15 authority, TL-21 smoke) and waiting for the agent
waves, which touch TombLib in AG-12, AG-23, AG-27, AG-28 and AG-29.

## 10. Open points and uncertainties

- Whether the Toolkit PNG decoder honors `gAMA` like GDI+, and whether the Toolkit fast PNG writer gives the same
  decoded pixels as `Utils/PngWriter.cs`: G7 answers both.
- What the compilers need from a game folder for a full compile in a test (G4, answered by TL-14/15): nothing has to
  exist. The classic compiler looks for `Tomb_NextGeneration.dll` next to the game executable for TRNG (without it, a
  warning and TRNG 1.3.0.6 is assumed); empty font, sky and TR5 extra paths take the pages embedded in TombLib. The
  TombEngine compiler reads the version of the game executable (without it, a warning) and copies the node scripts of
  the editor catalogs into `Scripts/Engine/NodeCatalogs` of the game folder. Samples are looked up in the sound paths
  of the level settings (the test points them at `Sound/Samples` of the game folder, where it writes a generated WAV),
  and a sound catalog is a file the level references. From a wad the compilers need nothing in particular: a wad built
  in code with Lara (`WadFixture` moveables, statics and sprites) compiles for every engine. Textures must be on every
  face (an untextured face is skipped), the engine catalogs and the TRNG trigger catalog (`NgCatalog`) must be loaded,
  and the TombEngine compiler keys its materials by the file name of each level texture image, so an in-memory texture
  needs `ImageC.FileName` set.
- Whether any app code casts `DialogChoice`/`DialogDefaultButton` numbers (blocks the MessageBox enum swap).
- `DataVersion.GetCurrent`, `System.IO.Hashing`: confirm before deleting.
- The type-reference scan is lexical (identifiers plus visible namespaces). It found every edge that the spot checks
  confirmed, but an edge through `var` inference with no named type (for example a method returning a `Graphics` type
  used only via `var`) can hide; the build of each new project is the final check.
- Headless compiles include imported geometry since the Vulkan renderer (section 5.3); whether TombIDE batch builds
  gave other output before that change was not checked.
