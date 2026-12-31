# TombLib, TombLib.Data and TombLib.Compilers

TombLib is the shared library of the suite: the level and wad data, the level compilers and the support code that the
applications share. It is three projects:

| Project | Folder | Target | Holds |
|---|---|---|---|
| `TombLib.Data` | `TombLib/TombLib.Data` | plain .NET | the level and wad data: reading and writing levels and wads on every platform |
| `TombLib.Compilers` | `TombLib/TombLib.Compilers` | plain .NET | the classic and TombEngine level compilers and the pathfinding generators |
| `TombLib` | `TombLib/TombLib` | plain .NET | the native image decoders, the renderer support, input, user data, and the support code of the applications |

`TombLib.Compilers` and `TombLib` each reference `TombLib.Data` and not each other. Project references pass on, so a
project that references either sees the data too. A program that only reads and writes levels or wads can reference
`TombLib.Data` alone; its tests (`Tests/TombLib.Data.Tests`) reference nothing else and run with a plain `dotnet test`
on Windows, Linux and macOS. Only the applications that build levels (Tomb Editor) and the TombLib tests reference
`TombLib.Compilers`; rendering, the WPF libraries and the other tools reach `TombLib` without the compilers.

## One folder layout, one root namespace

The three projects use the root namespace `TombLib` and the same folder layout, so a folder has the same namespace in
any of them: `Wad/Wad2.cs` is in `TombLib.Data` and in namespace `TombLib.Wad`; `LevelData/Compilers/Rooms.cs` is in
`TombLib.Compilers` and in namespace `TombLib.LevelData.Compilers`. Moving a folder from one project to another changes no
namespace and no `using` directive anywhere.

## The layers

The code is layered into five libraries, from the bottom up. A library may use only itself and the libraries below it.
`TombLib.Data` compiles the first three, `TombLib.Compilers` the fourth and `TombLib` the fifth. `TombLib` stands beside
the compilers rather than on them: its project does not reference `TombLib.Compilers`.

| Rank | Library | Project | Folders | What it is |
|---:|---|---|---|---|
| 0 | Core | `TombLib.Data` | `Types/`, `IO/`, `Utils/`, `Imaging/`, `AgentNotes/`, `Wad/Catalog/`, the cameras, `Spline`, `Material` and `Submesh` in `Graphics/` | primitives, chunk IO, math, the image buffer (`ImageC`), its resizing (`ImageResampler`) and the managed image decoders and encoders, textures, hashing, compression, packers, the engine catalogs, the notes for agents |
| 1 | Wad | `TombLib.Data` | `Wad/`, `GeometryIO/`, `LuaProperties/`, `NG/NgEncryption.cs`, `LevelData/AnimatedTextureSet.cs` | the wad model, WAD2 IO, the WAD and level imports, geometry import and export, Lua properties |
| 2 | LevelData | `TombLib.Data` | `LevelData/`, `NG/`, `ResourcesC/`, `GeometryIO/RoomGeometryExporter.cs` | the level model, sector geometry, PRJ2 and PRJ IO, NG triggers, visual scripting, the analysis over the level model, the embedded default pages |
| 3 | Compilers | `TombLib.Compilers` | `LevelData/Compilers/` | the classic and TombEngine level compilers and the pathfinding generators |
| 4 | TombLib | `TombLib` | the rest of `Graphics/`, `Imaging/Skia*.cs`, `Input/`, `Services/`, `UserData/`, `Wad/WadSoundPlayer.cs`, the application support files of `Utils/` | renderer support, the native image decoders and encoder, input events, user data, logging, configuration, undo, single instance |

The rank is a total order for the source scan, so the scan alone would let a `TombLib` file name a compiler type. What
keeps `TombLib` off the compilers is the project graph (next section): `TombLib.csproj` has no reference to
`TombLib.Compilers`, and the project graph tests fail if one is added.

The map is code: `Tests/TombLib.Tests/Architecture/TombLibLayerMap.cs`. The layering tests next to it scan the sources of
the three projects and fail when a file

- sits in a folder that the map does not place, or in the project that does not compile its library,
- uses a type of a higher library,
- uses a Windows-only or GPU-bound API (GDI+ beyond the `System.Drawing` primitives, SharpDX, DirectXTexNet, the
  registry, platform invoke) outside the files that already do,
- is a new file in `Utils/` that names any other TombLib type,
- is analysis or pathfinding code that names renderer or compiler types (see below).

The known debts are listed in `TombLibLayerExceptions.cs` with what removes each; the lists only shrink. Most of them are
uses of the game version (`TRVersion`, declared with the level enumerations) by wad and catalog code, which is harmless
while the three lower libraries share one assembly.

## The project graph

The libraries of the `TombLib` folder form horizontal layers: the data at the bottom, the compilers and the shared support
code on the data, rendering on the support code, and the WPF libraries on top. The scripting libraries of TombIDE and the
workbench (commands, settings, the agent bridge) stand beside them without user interface, and the WPF libraries build
on them. The applications sit on everything and are the only projects that reference the compilers.

```
applications   TombEditor, WadTool, SoundTool, TombIDE, NgXmlBuilder
                  |                           |
WPF               | (Tomb Editor only)        TombLib.WPF, TombLib.Workbench.Wpf(.Hosting),
                  |                           TombLib.Scripting.Wpf, TombLib.Theming.Wpf, TombLib.Icons
                  |                           |
rendering         |                           TombLib.Rendering, TombLib.Rendering.Graphics(.Vulkan, .DX11, .OpenGL)
                  |                           |
compilers and     TombLib.Compilers           TombLib, TombLib.Updates
support           |                           |
data              TombLib.Data <--------------+

beside the layers, without user interface: TombLib.Scripting and its languages, TombLib.Workbench
```

`Tests/TombLib.Tests/Architecture/TombLibProjectGraph.cs` lists every project of the folder with its layer and the
projects it references, and what each layer may use. `TombLibProjectReferenceTests` reads the project files and fails
when a project of the folder is not in the graph, when a project references anything the graph does not pin, when a
pinned reference crosses the layers, or when any library of the folder reaches `TombLib.Compilers`, directly or through
another project. A new reference goes into the graph only when the layers allow it.

`Tests/TombLib.Data.Tests/Architecture/TombLibDataReferenceTests.cs` checks the built assembly: `TombLib.Data` targets
plain .NET, references no other assembly of the suite, no renderer, user interface framework or native image decoder, and
no Windows-only assembly but NAudio.Flac (FLAC samples).

## Where new code goes

- **Level and wad data, IO, and pure logic over them**: `TombLib.Data`, in the folder of what it works on.
- **What an engine can do**: the spec of the engine, `LevelData/Engines/` of `TombLib.Data` ([engine-spec.md](engine-spec.md)). Ask
  `LevelSettings.Engine`, and do not compare game versions.
- **Pure analysis over the level model** (spatial queries, checks, estimates, text views): `LevelData/Analysis/` of
  `TombLib.Data`, one sub-folder per capability. It uses the level and wad model, the types, `MathC` and `Collision`; no
  renderer or compiler types, no `System.Drawing` beyond `Color` and `Point`, no NLog: problems go into the result,
  which is a plain record.
- **Code that needs compiled room data**: `LevelData/Compilers/` of `TombLib.Compilers`; pathfinding in
  `LevelData/Compilers/Pathfinding/`, with no renderer, image or drawing types. The compilers may use the analysis code.
- **The classic and the TombEngine compiler** share only what is truly the same, one piece at a time, with the compiled
  output goldens byte for byte unchanged; each real difference is a named point of a small rules object (as
  `PathfindingRules` is for the pathfinding). How both read the floor and ceiling of a sector (`RoomSectorShape`, with
  `SectorShapeRules`) is in `LevelData/SectorCollision/` of `TombLib.Data`, where the analysis code can read it too, and
  the step half of a diagonal step (`StepHalfShape`) is in `LevelData/Compilers/Collision/`, both with no renderer,
  drawing or logging code; the floor data words and the collision planes each engine writes from it
  stay in its compiler. Which faces of a room's own geometry
  they write and how their corners become merged vertices (`RoomGeometryFaces`, `RoomVertexMerger`, with
  `RoomGeometryRules`) is in `LevelData/Compilers/Geometry/`, under the same rules; the polygons stay in each compiler.
  The vertices and polygons that each compiler makes of a room, its merged static meshes and its imported geometry are in
  `LevelData/Compilers/RoomMeshes/`, one class for each compiler with the same steps; these read the submeshes of imported models.
  The room portals are built there too (`PortalBuilder`, with `PortalRules`: planes in clicks or in world units); each
  compiler keeps its portal struct, and TombEngine its mirrors and the joining of the quads of one opening. What the
  engines expect from a compiled portal is in [portals.md](portals.md).
  How both place pictures on texture
  pages and atlases, look up texture infos and their animations, and collect sprites (`SpriteAllocator`, with
  `SpritePackingRules` and `TexInfoLookupRules`) is in `LevelData/Compilers/TexturePacking/`, with no renderer, drawing
  or logging code; the packers that place, draw and write the textures stay in each compiler
  ([texture-packing.md](texture-packing.md)).
  How both number their cameras, flyby cameras and sinks, read their sound sources and turn trigger parameters into
  numbers (`CameraTables` with `ObjectTableRules`, `SoundSources`, `FlybyCameraEntry`, `TriggerParameterEncoder`) is in
  `LevelData/Compilers/Objects/`, with no renderer, drawing or logging code; the structures and flags of each level file
  and the trigger words stay in each compiler, and so does the order of each compiler's steps. The footstep sound of a
  sector (`SectorFootstep`) is in `Collision/`, the triggers of a sector (`SectorTriggers`) in `Objects/`, and the walk
  over the sprite sequences (`SpriteSequences`) and the growth of a parent texture area (`ParentTextureAreaBounds`) in
  `TexturePacking/`.
  How both light a room (the portal shading by `PortalShadeMatcher`, with `ShadeColorRules` for the color words of each
  compiler; the light effect, water scheme and interpolation in `RoomLighting`; the sectors around a grid corner in
  `PortalCorner`; the light of merged geometry in `MergedGeometryLight`) is in `LevelData/Compilers/Lighting/`, with no
  renderer, drawing or logging code; the light conversion stays in each compiler, and the vertex effects have a class for each
  (`ClassicVertexEffects`, `TombEngineVertexEffects`).
  How both convert the wads (the mesh trees in `MeshTrees`, the sounds a level holds in `SoundSelection`, the sound map
  and the TR3 sound record in `SoundDetails`) is in `LevelData/Compilers/WadConversion/`, under the same rules; the
  meshes, animations and static meshes stay in each compiler.
- **`Utils/`** takes only pure files that name no other TombLib type.
- **No new members** on `Room`, `Level` or `LevelSettings` that reference compiler or renderer types. A method of a data
  type that needs a higher library becomes an extension method in that library, in the namespace of its folder (for
  example `RoomGeometryStatistics.GetGeometryStatistics` in `LevelData/Compilers/`).
- **Settings, processes and user interface**: not in TombLib. They go to `TombLib.Workbench` or the applications.

## How the parts are put together

- **Image decoding.** `Imaging/ImageDecoders` in `TombLib.Data` reads PNG, BMP, PCX, PSD and TGA with the managed
  decoders of the Toolkit and DDS with Pfim, so reading levels and wads needs no native library. JPEG and GIF are read by
  `SkiaImageDecoder` in `TombLib`, which adds itself to `ImageDecoders` with a module initializer when code of the
  `TombLib` assembly first runs. The applications use `TombLib` from the start of `Main`; a program or test that uses
  `TombLib.Data` alone, or `TombLib.Data` with `TombLib.Compilers`, reads neither format unless it adds that decoder.
- **Data of extensions.** `IO/ExtensionParts` reads and writes the one section that extensions have in a level (`TeExtensionData`) and in a wad (`W2ExtensionData`). It is the last chunk of the file and is only written
  when there is data, never for rooms or objects in the clipboard. It holds one `ExtensionPart` chunk for each extension: the id and the name as UTF-8 with their lengths, the version, the bytes with their length, and the numbers of the
  rooms and of the objects that the bytes name, each list with its count (-1 is one that is gone; a wad has two empty lists); all numbers are LEB128. The numbers are those that rooms and objects have in the rest of the
  file, and are the only bytes of a part that a save can change. New values go behind these, and new kinds of chunks beside them: what a version does not know or cannot read is kept and written back as it was, and does not make the file read-only. A file that was
  cut off in the section opens with all that came before it, marked as damaged.
- **Image encoding.** `ImageC.SaveToFile` writes the format that the file extension names through `Imaging/ImageEncoders`.
  PNG and 24-bit BMP are written in managed code; `SkiaJpegEncoder` in `TombLib` writes JPEG and adds itself the way the
  decoder does. The names of other image formats, such as GIF, TGA and DDS, are refused with an error; a name of no known
  image format gives a PNG file.
- **Image resizing.** `Imaging/ImageResampler` resizes in managed code with a box or a bicubic filter. Texture atlases and
  pixel comparisons depend on its exact bytes, which are the same on every machine, so stored checksums guard them.
- **Catalogs.** The engine, sound, NG, material, node and property catalogs stay in `TombLib/TombLib/Catalogs`, which an
  external team curates (see `AGENTS.md`). `TombLib.Data` links them and copies them to `Catalogs/` next to the
  executable, where `DefaultPaths` finds them.
- **`DefaultPaths`** (`SharedSources/GlobalPaths.cs`) is compiled into each assembly that sets `LinkGlobalPaths`; only
  `TombLib.Data` needs it. Every library and application writes to the shared output folder, so the program folder is
  the same for all.
- **Embedded resources.** The default font, sky and TR5 extra pages and the default palette are embedded in
  `TombLib.Data` (`ResourcesC/`) under their `TombLib.ResourcesC.*` names.
- **Internals.** `TombLib.Data` lets `TombLib.Compilers` see its internals: the compilers draw the pathfinding preview
  on `TextGrid` of the level text views and quantize textures with `QuantizationHelper.ConvertAlpha`. The test projects
  see the internals of the libraries they test.

## Tests

- `Tests/TombLib.Data.Tests` (plain .NET, `TombLib.Data` alone): the PRJ2 and WAD2 save and load goldens, the goldens of
  the managed image decoders, of the embedded pages and of the PNG writer, and the reference guard. It runs on Linux in
  the TombLib.Data workflow and on Windows in the build.
- `Tests/TombLib.Tests` (Windows desktop, references everything): the layering and project graph tests, the room
  geometry goldens (their dumps include the counts of `GetGeometryStatistics`, a compiler method), the compiled output
  and pathfinding goldens, the goldens of the native image decoders, and the other TombLib tests. On Linux the tests
  that need no WPF run through `Tools/CloudSession/run-tests-linux.sh`.
- The fixtures, dumps and golden helpers shared by these and the application tests are in `Tests/Shared/Characterization`.
