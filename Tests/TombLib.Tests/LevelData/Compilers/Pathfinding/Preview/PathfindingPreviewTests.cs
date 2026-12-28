using System.Globalization;
using System.Runtime.CompilerServices;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding;
using TombLib.LevelData.Compilers.Pathfinding.Preview;
using TombLib.LevelData.Engines;
using TombLib.LevelData.RoomEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Compilers.Pathfinding.Preview;

/// <summary>
/// The pathfinding preview runs the generator of the compilers without a compile. These tests hold it to the data the compiler itself writes, and check that its
/// cache follows the level.
/// </summary>
[TestClass]
public class PathfindingPreviewTests
{
    private static readonly string[] s_classicZoneFields = ["GroundZone1", "GroundZone2", "GroundZone3", "GroundZone4", "FlyZone"];

    public static IEnumerable<object[]> Levels
        => PathfindingLevels.Names.Select(name => new object[] { name });

    [TestMethod]
    public void TheRoomsAreInTheOrderOfTheCompiler_WhichPutsVerticallyConnectedRoomsFirstForTheClassicEngines()
    {
        const int rooms = 300;

        foreach (TRVersion.Game version in Enum.GetValues<TRVersion.Game>())
        {
            var builder = new LevelBuilder(version);

            for (int i = 0; i < rooms - 1; i++)
                builder.AddRoom("room " + i, 3, 3, new VectorInt3(i % 20 * 3, 0, i / 20 * 3));

            RoomBuilder last = builder.AddRoom("over room 298", 3, 3, new VectorInt3(298 % 20 * 3, Room.DefaultHeight, 298 / 20 * 3));
            last.Portal(new RectangleInt2(1, 1, 1, 1), PortalDirection.Floor, builder.Level.Rooms[298]!);

            IReadOnlyList<Room?> order = PathfindingPreview.RoomsInEngineOrder(builder.Level);
            Room? first = version == TRVersion.Game.TombEngine ? builder.Level.Rooms[0] : builder.Level.Rooms[298];

            Assert.AreSame(first, order[0], version.ToString());
        }
    }

    [TestMethod]
    [DynamicData(nameof(Levels), DynamicDataSourceType.Property)]
    public void ThePreviewHasTheBoxesOverlapsZonesAndSectorBoxesThatTheCompilerWrites_ForEveryGameVersion(string levelName)
    {
        foreach (TRVersion.Game version in Enum.GetValues<TRVersion.Game>())
        {
            CompiledData compiled = CompiledData.Parse(CompiledPathfinding.Dump(PathfindingLevels.Build(levelName, version)));
            Level level = PathfindingLevels.Build(levelName, version);
            PathfindingPreview preview = PathfindingPreview.Build(level);
            string where = $"{levelName}, {version}";

            Assert.AreEqual(compiled.Boxes.Count, preview.Data.Boxes.Count, where + ": boxes");
            CollectionAssert.AreEqual(compiled.Overlaps, preview.Data.Overlaps.Select(overlap => OverlapText(preview, overlap)).ToArray(), where + ": overlaps");

            for (int box = 0; box < compiled.Boxes.Count; box++)
            {
                IReadOnlyDictionary<string, int> fields = compiled.Boxes[box];
                PathfindingBox data = preview.Data.Boxes[box];

                Assert.AreEqual((fields["Xmin"], fields["Xmax"], fields["Zmin"], fields["Zmax"]), (data.Xmin, data.Xmax, data.Zmin, data.Zmax), $"{where}: bounds of box {box}");
                Assert.AreEqual(fields["TrueFloor"], -preview.FloorOf(data), $"{where}: floor of box {box}");
                Assert.AreEqual(FlagsOf(fields, level.IsTombEngine), (data.Blockable, level.IsTombEngine && data.Water, level.IsTombEngine && data.Shallow), $"{where}: flags of box {box}");

                for (int flip = 0; flip < 2; flip++)
                {
                    for (int zone = 0; zone < preview.Zones.Count; zone++)
                    {
                        int expected = level.IsTombEngine ? compiled.TombEngineZones[box][flip][zone] : compiled.ClassicZones[box][s_classicZoneFields[zone] + (flip == 1 ? "_Alternate" : "_Normal")];
                        Assert.AreEqual(expected, preview.ZoneOf(preview.Zones[zone], flip == 1, box), $"{where}: {preview.Zones[zone]} zone of box {box}, flipped {flip == 1}");
                    }
                }
            }

            foreach (Room room in level.ExistingRooms)
            {
                string[][] rows = compiled.SectorBoxes[room.Name];

                for (int z = 0; z < room.NumZSectors; z++)
                {
                    for (int x = 0; x < room.NumXSectors; x++)
                    {
                        string cell = rows[room.NumZSectors - 1 - z][x];
                        int expected = cell == "." ? PathfindingData.NoBox : int.Parse(cell, CultureInfo.InvariantCulture);
                        Assert.AreEqual(expected, preview.BoxAt(room, x, z), $"{where}: box of sector ({x}, {z}) of {room.Name}");
                    }
                }
            }
        }
    }

    [TestMethod]
    public void TheEnginesNameTheirOwnKindsOfEnemy()
    {
        PathfindingPreview classic = PathfindingPreview.Build(PathfindingLevels.Build("Flat", TRVersion.Game.TR4));
        PathfindingPreview tombEngine = PathfindingPreview.Build(PathfindingLevels.Build("Flat", TRVersion.Game.TombEngine));

        CollectionAssert.AreEqual(new[] { EnemyZone.Skeleton, EnemyZone.Basic, EnemyZone.Crocodile, EnemyZone.Human, EnemyZone.Flyer }, classic.Zones.ToArray());
        CollectionAssert.AreEqual(Enum.GetNames<ClassicZone>(), classic.Zones.Select(static zone => zone.ToString()).ToArray());
        CollectionAssert.AreEqual(Enum.GetNames<TombEngineZone>(), tombEngine.Zones.Select(static zone => zone.ToString()).ToArray());
        Assert.IsFalse(classic.Zones.Contains(EnemyZone.Water));
        Assert.IsFalse(tombEngine.Zones.Contains(EnemyZone.Crocodile));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => classic.ZoneOf(EnemyZone.Amphibious, false, 0));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void TheOverlapsToABoxAreAllThatNameIt(TRVersion.Game version)
    {
        PathfindingPreview preview = PathfindingPreview.Build(PathfindingLevels.Build("WallPortals", version));

        for (int box = 0; box < preview.Data.Boxes.Count; box++)
            CollectionAssert.AreEqual(preview.Data.Overlaps.Where(overlap => overlap.Box == box).ToArray(), preview.OverlapsTo(box).ToArray());
    }

    [TestMethod]
    public void AnEnemyIsInWaterInAWaterRoom_AndInTombEngineOnlyWhereItIsNotShallow()
    {
        foreach (TRVersion.Game version in new[] { TRVersion.Game.TR4, TRVersion.Game.TombEngine })
        {
            Level level = PathfindingLevels.Build("ShallowWater", version);
            PathfindingPreview preview = PathfindingPreview.Build(level);
            bool IsInWater(string name, int x) => preview.IsInWater(preview.BoxAt(level.ExistingRooms.Single(room => room.Name == name), x, 1), flipped: false);

            Assert.IsFalse(IsInWater("Bank", 1));
            Assert.AreEqual(version == TRVersion.Game.TR4, IsInWater("Pool1", 1));
            Assert.IsTrue(IsInWater("Pool8", 1));

            // The preview does not follow the level.
            level.ExistingRooms.Single(static room => room.Name == "Pool8").Properties.Type = RoomType.Normal;
            Assert.IsTrue(IsInWater("Pool8", 1));
        }
    }

    [TestMethod]
    public void TheCacheBuildsAgainOnlyWhenWhatTheGeneratorReadsChanges()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder hall = builder.AddRoom("Hall", 6, 5);
        Level level = builder.Build();
        var cache = new PathfindingPreviewCache();

        PathfindingPreview first = cache.Get(level, out bool built);
        Assert.IsTrue(built, "the first call builds");

        Assert.AreSame(first, cache.Get(level, out built));
        Assert.IsFalse(built, "an unchanged level comes from the cache");

        hall.Room.Name = "Renamed";
        hall.Room.Properties.Hidden = true;
        Assert.AreSame(first, cache.Get(level, out built));
        Assert.IsFalse(built, "the name and the visibility of a room are not read by the generator");

        hall.Floor(new RectangleInt2(2, 2, 2, 2), 256);
        PathfindingPreview raised = cache.Get(level, out built);
        Assert.IsTrue(built, "a raised floor is read by the generator");
        Assert.AreNotEqual(first.Data.Boxes.Count, raised.Data.Boxes.Count, "the raised sector splits the box of the hall");

        hall.Flags(new RectangleInt2(1, 1, 1, 1), TombLib.LevelData.SectorEnums.SectorFlags.Monkey);
        Assert.AreNotSame(raised, cache.Get(level, out built));
        Assert.IsTrue(built, "a monkey swing is read by the generator");

        builder.AddRoom("Annex", 4, 4, new VectorInt3(10, 0, 0));
        cache.Get(level, out built);
        Assert.IsTrue(built, "a new room is read by the generator");

        cache.Get(PathfindingLevels.Build("Flat", TRVersion.Game.TR4), out built);
        Assert.IsTrue(built, "another level is built");
    }

    [TestMethod]
    public void TheCacheBuildsAgainWhenOnlyTheStepHalfOfADetachedCeilingChanges()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder hall = builder.AddRoom("Hall", 6, 5);
        hall.CeilingCorners(2, 2, 9 * 256, 9 * 256, 9 * 256, 10 * 256, DiagonalSplit.XpZp);
        Level level = builder.Build();
        ref SectorSurface ceiling = ref hall.Room.Sectors[2, 2].Ceiling;
        ceiling.SetStepDiagonal(11 * 256, 11 * 256);
        var cache = new PathfindingPreviewCache();

        cache.Get(level, out bool built);
        Assert.IsTrue(built, "the first call builds");

        // The generator takes the ceiling of a sector from its highest corner, and the step half's own diagonal heights count for it.
        ceiling.SetStepDiagonal(12 * 256, 11 * 256);
        Assert.AreEqual(12 * 256, ceiling.Max, "the raised step half is the highest point of the ceiling");
        cache.Get(level, out built);
        Assert.IsTrue(built, "a detached step half of a ceiling is read by the generator");

        ceiling.JoinStepHalf();
        cache.Get(level, out built);
        Assert.IsTrue(built, "joining the step half to its apex lowers the ceiling the generator reads");
    }

    [TestMethod]
    public void TheCacheDoesNotKeepAClosedLevelAlive()
    {
        var cache = new PathfindingPreviewCache();
        WeakReference closed = PreviewOfAClosedLevel(cache);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.IsFalse(closed.IsAlive, "the cache holds its levels weakly, so a level nothing else holds is collected with its rooms");
    }

    [TestMethod]
    public void ThePreviewKeepsTheRoomOrderItWasBuiltWith()
    {
        Level level = PathfindingLevels.Build("Flat", TRVersion.Game.TombEngine);
        PathfindingPreview preview = PathfindingPreview.Build(level);
        Room flat = level.Rooms[0];

        level.Rooms[0] = null;

        Assert.AreSame(flat, preview.Rooms[0], "the preview copied the list of rooms of the level");
        Assert.AreNotEqual(PathfindingData.NoBox, preview.BoxAt(flat, 2, 2));
    }

    // An overlap as the dump of the compiled level prints it. The level file marks jumps and monkey swings from TR4 on, and in TombEngine the overlaps for amphibious enemies.
    private static string OverlapText(PathfindingPreview preview, PathfindingOverlap overlap)
    {
        bool isTombEngine = preview.GameVersion == TRVersion.Game.TombEngine;
        bool hasMarks = isTombEngine || preview.GameVersion.Native() >= TRVersion.Game.TR4;
        int flags = overlap.End ? 0x8000 : 0;

        if (hasMarks && overlap.Jump)
            flags |= 0x0800;

        if (hasMarks && overlap.Monkey)
            flags |= 0x2000;

        if (!isTombEngine)
            return "0x" + (flags | overlap.Box).ToString("X4", CultureInfo.InvariantCulture);

        if (TombEnginePathfindingRules.IsAmphibiousTraversable(preview.Data.Boxes[overlap.From], preview.Data.Boxes[overlap.Box]))
            flags |= 0x4000;

        return $"Box={overlap.Box} Flags={flags}";
    }

    // The flags of a box in the level file: in the classic engines only the one for the Box flag, in the top bit of the index of the overlaps.
    private static (bool Blockable, bool Water, bool Shallow) FlagsOf(IReadOnlyDictionary<string, int> compiledBox, bool isTombEngine)
    {
        int flags = compiledBox[isTombEngine ? "Flags" : "OverlapIndex"];
        return ((flags & 0x8000) != 0, isTombEngine && (flags & 0x0200) != 0, isTombEngine && (flags & 0x0400) != 0);
    }

    [TestMethod]
    public void ARoomOfAnotherSizeThanInThePreviewIsInNoBox()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder hall = builder.AddRoom("Hall", 6, 5);
        Level level = builder.Build();
        PathfindingPreview preview = PathfindingPreview.Build(level);
        Assert.AreNotEqual(PathfindingData.NoBox, preview.BoxAt(hall.Room, 2, 2));

        RoomArea.Resize(hall.Room, level, new RectangleInt2(0, 0, 9, 7));

        Assert.AreEqual(PathfindingData.NoBox, preview.BoxAt(hall.Room, 8, 2));
        Assert.AreEqual(PathfindingData.NoBox, preview.BoxAt(hall.Room, 2, 2), "the sectors of the room can have moved");
    }

    // In a method of its own, so no local of the test holds the level.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference PreviewOfAClosedLevel(PathfindingPreviewCache cache)
    {
        Level level = PathfindingLevels.Build("Flat", TRVersion.Game.TR4);

        cache.Get(level);
        return new WeakReference(level);
    }

    // The pathfinding data of one game version as CompiledPathfinding writes it.
    private sealed record CompiledData(
        List<Dictionary<string, int>> Boxes,
        List<string> Overlaps,
        List<Dictionary<string, int>> ClassicZones,
        List<int[][]> TombEngineZones,
        Dictionary<string, string[][]> SectorBoxes)
    {
        public static CompiledData Parse(string dump)
        {
            string[] lines = dump.Split('\n').Select(static line => line.TrimEnd('\r')).ToArray();
            int index = 0;

            var boxes = Section(lines, ref index, "boxes: ").Select(Fields).ToList();
            List<string> overlaps = Section(lines, ref index, "overlaps: ");
            List<string> zoneLines = Section(lines, ref index, "zones: ");
            bool tombEngine = zoneLines.Count > 0 && zoneLines[0].Contains('|');

            List<Dictionary<string, int>> classicZones = tombEngine ? [] : [.. zoneLines.Select(Fields)];
            List<int[][]> tombEngineZones = tombEngine
                ? [.. zoneLines.Select(static line => line.Split('|').Select(static half => half.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(static value => int.Parse(value, CultureInfo.InvariantCulture)).ToArray()).ToArray())]
                : [];

            while (lines[index] != "sector boxes:")
                index++;

            var sectorBoxes = new Dictionary<string, string[][]>(StringComparer.Ordinal);
            string? room = null;
            var rows = new List<string[]>();

            for (index++; index < lines.Length && lines[index].Length > 0; index++)
            {
                string line = lines[index];

                if (line.StartsWith("   ", StringComparison.Ordinal))
                {
                    rows.Add(line.Split(' ', StringSplitOptions.RemoveEmptyEntries));
                    continue;
                }

                if (room is not null)
                    sectorBoxes[room] = [.. rows];

                room = line.Trim()[..line.Trim().LastIndexOf(" (footstep sounds", StringComparison.Ordinal)];
                rows.Clear();
            }

            if (room is not null)
                sectorBoxes[room] = [.. rows];

            return new CompiledData(boxes, overlaps, classicZones, tombEngineZones, sectorBoxes);
        }

        // The entries of a list such as "boxes: 3", each without its "  i: " prefix.
        private static List<string> Section(string[] lines, ref int index, string title)
        {
            while (!lines[index].StartsWith(title, StringComparison.Ordinal))
                index++;

            int count = int.Parse(lines[index][title.Length..], CultureInfo.InvariantCulture);
            var entries = new List<string>(count);

            for (int entry = 1; entry <= count; entry++)
            {
                string line = lines[index + entry];
                entries.Add(line[(line.IndexOf(": ", StringComparison.Ordinal) + 2)..]);
            }

            index += count + 1;
            return entries;
        }

        private static Dictionary<string, int> Fields(string entry)
        {
            return entry.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(static field => field.Split('='))
                .ToDictionary(static pair => pair[0], static pair => int.Parse(pair[1], CultureInfo.InvariantCulture), StringComparer.Ordinal);
        }
    }
}
