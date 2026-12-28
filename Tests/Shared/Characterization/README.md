# Characterization kit

The helpers that the golden tests of TombLib.Tests, TombEditor.Tests and WadTool.Tests share. Each test project links
the files it needs (`<Compile Include="..\Shared\Characterization\..." Link="..." />`); they are in the namespace
`TestSupport` and use no WPF, so the tests built on them run wherever TombLib runs.

| File | What it does |
|---|---|
| `Golden.cs` | Compares a text with a committed golden file. `TE_UPDATE_GOLDENS=1` rewrites the goldens and fails the run on purpose. |
| `Invariant.cs`, `TextChecksum.cs`, `LineDiff.cs` | Culture-free number formatting, a stable FNV-1a checksum, and a line diff for failure messages. |
| `EngineTable.cs` | A golden table of what the code answers for each engine: a line per question, a column per engine. A failure names the question, the engine and both answers. |
| `EngineTableExtensions.cs` | The same question about several things, a line for each. |
| `LevelTextDump.cs` | A deterministic text form of a `Level`. |
| `WadTextDump.cs` | A deterministic text form of a `Wad2`. |
| `ChunkTreeDump.cs` | The chunk tree of a PRJ2 or WAD2 file: one line per chunk with its size, and a checksum of every leaf. |
| `CatalogSetup.cs` | Loads the engine catalogs once per test process, as the editors do at start-up. |
| `LevelBuilder.cs`, `RoomBuilder.cs` | Build a level in code: rooms, sector shapes, portals, flip rooms, ghost blocks and objects. |
| `RandomRooms.cs` | Small rooms with random sectors that follow the height rules of the editor: slopes, extra splits, walls, diagonal walls and diagonal steps, the same for the same seed. |
| `SectorText.cs` | The heights and the shape of a sector in clicks, for the message of a failed test. |
| `SectorFields.cs` | Every field of a sector and of what it owns as text, read by reflection, and a sector in which none of them has its usual value. |
| `FixtureLevel.cs` | The fixture level of the editor tests, built with `LevelBuilder`: the TombEngine level, or its legacy rooms and objects in any other game version. |
| `PathfindingLevels.cs` | Small levels for the enemy pathfinding goldens: steps, slopes, diagonal splits, jumps, water, monkey swings, portals, flip rooms, ghost blocks and the no-pathfinding flags. |
| `CompiledPathfinding.cs` | Runs the level compiler of a level's engine up to its pathfinding data (by reflection, no wads or game folder needed) and dumps the boxes, overlaps, zones and sector boxes as text. |
| `CompileLevels.cs` | Levels for full compiles: the floor and portal levels of `PathfindingLevels`, ceilings, shading, objects and the levels of `RoomLevels`, every face textured, a wad with Lara, and the sound catalog and sample the objects level needs in the game folder. |
| `RoomLevels.cs` | Three levels for `CompileLevels` with what the compilers do in few rooms only: strengths of light effects and merged statics, lights and rooms that touch at a corner, walls beside portals and rare triggers. |
| `CompiledLevel.cs` | Compiles a level with the compiler of its engine into a temporary game folder and keeps the file and the warnings. |
| `CompiledOutput.cs` | The compiled output as golden text: the sections of the compiler's lists (and the decoded atlases of TombEngine) for every platform, the checksums of the whole file and its blocks for Windows. |
| `CompilerStateText.cs` | Reads, sets and calls private members of a compiler by reflection (also for `CompiledPathfinding`) and writes its lists as lines and checksums. |
| `CollectingProgressReporter.cs` | A progress reporter that keeps the warnings a level compiler reports, for the pathfinding dump and the compiler tests. |
| `WadFixture.cs` | The fixture wads of the WadTool tests, built in code. |

## Building a level

`new LevelBuilder(version)` makes an empty level of a game version with the catalogs loaded. `AddRoom` adds a room
(size in sectors with its border walls, position in sectors on X and Z and in world units on Y, an optional slot) and
returns a `RoomBuilder`. `AddFlipRoom` makes the flip room of a room the way the editor does and returns a
`RoomBuilder` for it, so its shape can then differ from the base room. `Build` rebuilds the geometry of every room
and returns the level. Settings of the level and properties of a room (type, flags, tags) are set directly on
`LevelBuilder.Level` and `RoomBuilder.Room`.

`RoomBuilder` shapes sectors by their coordinates in the room. Areas are inclusive `RectangleInt2` values, heights are
world units relative to the room (256 is one click), and the shaping methods return the builder so a room reads as one
chain:

| Method | Shape |
|---|---|
| `Floor`, `Ceiling` | A flat floor or ceiling at one height over an area. |
| `FloorSteps`, `CeilingSteps` | Flat rows that rise by a step height toward a direction; two sectors make one step. |
| `FloorSlope`, `CeilingSlope` | One even slope that rises by a height per sector toward a direction. |
| `FloorCorners`, `CeilingCorners` | The four corners of one sector, with a diagonal split and the split direction. |
| `FloorSplit`, `CeilingSplit` | An extra floor or ceiling split of one sector. |
| `Walls`, `DiagonalWall` | Wall sectors and diagonal walls as the editor makes them: border walls stay as they are. |
| `Flags` | Sector flags: monkey swing, the box and not-walkable flags that keep enemies out, death, climbing. |
| `Portal` | A wall, floor or ceiling portal to another room; the opposite portal is added too. |
| `GhostBlock` | A ghost block on one sector, with corner offsets for its floor and ceiling. |
| `Add` | Any object, trigger or volume, added the way the editor adds it. |

A room next to another one overlaps it by two columns or rows, so that the border wall of each room lies inside the
other; the wall portal sits on the border of the first room. A water room is a room whose type is `RoomType.Water`;
a room left out of pathfinding has `FlagExcludeFromPathFinding` set.

```csharp
var builder = new LevelBuilder(TRVersion.Game.TR4);
RoomBuilder start = builder.AddRoom("Start", 8, 6);
RoomBuilder pool = builder.AddRoom("Pool", 6, 6, new VectorInt3(6, -1024, 0));

start.FloorSteps(new RectangleInt2(1, 1, 3, 1), Direction.PositiveX, 256)
    .FloorSlope(new RectangleInt2(1, 3, 3, 3), Direction.NegativeX, 768)
    .FloorCorners(4, 4, xnZp: 512, xpZp: 0, xpZn: 0, xnZn: 0, split: DiagonalSplit.XnZp)
    .Flags(new RectangleInt2(4, 1, 4, 1), SectorFlags.Monkey)
    .Flags(new RectangleInt2(5, 1, 5, 1), SectorFlags.Box);
start.Portal(new RectangleInt2(7, 1, 7, 4), PortalDirection.WallPositiveX, pool.Room);
start.GhostBlock(2, 2, new SectorSurface { XnZp = 256 }, new SectorSurface());
pool.Room.Properties.Type = RoomType.Water;

builder.AddFlipRoom(start.Room, group: 1).Floor(new RectangleInt2(1, 1, 3, 1), 1024);

Level level = builder.Build();
```

## Dumping a chunk file

`ChunkTreeDump.Create(bytes, magicNumber, knownIds)` walks a file with `ChunkReader`. A chunk is shown with its
children when its bytes end in chunks whose ids the format knows; `ChunkTreeDump.IdsOf(typeof(Wad2Chunks))` collects
the ids a format declares, and `Prj2Chunks.ChunkList` has those of PRJ2. Sizes and checksums are those of the
inflated chunk stream, so a compressed file gives the same tree. `maxDepth` shows the deeper parents as single leaves,
which keeps the dump of a large file short.

## Goldens that only Windows writes

Some output goes through GDI+, DirectXTex or the Windows audio codecs, or carries float bits that the C runtimes of
Windows and Linux can compute differently. A test keeps that part in its own golden, named `<case>.windows.txt`, marks
the test with `[TestCategory("WindowsGolden")]` and ends as inconclusive on other platforms. Those goldens are written
on Windows with `TE_UPDATE_GOLDENS=1`; the other goldens of the same test are compared on every platform. The compiled
output goldens (`CompiledOutput`) are split this way. Such a test compares through `Golden.VerifyOnceWritten`: until
its golden is committed, it ends as inconclusive on Windows too (and the CI test job stays green), with a message that
says how to write it.
