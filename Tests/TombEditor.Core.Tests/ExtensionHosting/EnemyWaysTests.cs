using System.Numerics;
using TestSupport;
using TombEditor.Documents;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Pathfinding;
using TombLib;
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding;
using TombLib.LevelData.Compilers.Pathfinding.Preview;
using TombLib.LevelData.Engines;
using TombLib.Wad;
using EnemyMovement = TombEditor.Extensions.EnemyMovement;
using EnemyReach = TombEditor.Extensions.EnemyReach;
using EnemyReachOutcome = TombEditor.Extensions.EnemyReachOutcome;
using EnemySearch = TombEditor.Extensions.EnemySearch;
using EnemyZone = TombEditor.Extensions.EnemyZone;
using Search = TombLib.LevelData.Compilers.Pathfinding.Preview.EnemyReach;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The pathfinding boxes and the ways of enemies as extensions read them: they are those of the program, whose own tests compare them with the level compilers.
/// </summary>
[TestClass]
public sealed class EnemyWaysTests
{
    // A dog of TR4, which steps one click, and a man who climbs.
    private static readonly WadSlot s_dog = new(WadObjectKind.Moveable, 91);
    private static readonly WadSlot s_climber = new(WadObjectKind.Moveable, 41);

    [TestMethod]
    [DataRow(TRVersion.Game.TR2)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void TheBoxesAreThoseOfTheCompiler_AndEachSectorBelongsToOne(TRVersion.Game version)
    {
        using var rig = new WaysRig();

        foreach (string name in PathfindingLevels.Names)
        {
            Level level = PathfindingLevels.Build(name, version);
            rig.Sessions.Open(level);
            PathfindingPreview expected = PathfindingPreview.Build(level);
            EnemyBoxes boxes = rig.WaitFor(rig.Enemies.ReadBoxesAsync())!;

            Assert.AreEqual(rig.Info.Revision, boxes.Revision);
            Assert.AreEqual(expected.Data.Boxes.Count, boxes.Items.Count, name);
            CollectionAssert.AreEqual(expected.Zones.Select(static zone => zone.ToString()).ToArray(), boxes.Zones.Select(static zone => zone.ToString()).ToArray());

            for (int i = 0; i < boxes.Items.Count; i++)
            {
                PathfindingBox box = expected.Data.Boxes[i];
                EnemyBox read = boxes.Items[i];

                Assert.AreEqual((i, rig.Ids.GetId(box.Room), expected.FloorOf(box)), (read.Number, read.Room, read.Floor), name);
                Assert.AreEqual((box.Slope, box.Blockable, box.Unflipped, box.Flipped), (read.IsSlope, read.IsBlockable, read.IsThere, read.IsThereWhenFlipped), name);
                Assert.AreEqual((expected.IsInWater(i, false), expected.IsInWater(i, true)), (read.IsWater, read.IsWaterWhenFlipped), name);
                Assert.AreEqual((box.Shallow, box.Monkey), (read.IsShallowWater, read.HasMonkeySwing), name);
                CollectionAssert.AreEqual(expected.Zones.Select(zone => (zone.ToString(), expected.ZoneOf(zone, false, i), expected.ZoneOf(zone, true, i))).ToArray(),
                    read.Zones.Select(static zone => (zone.Kind.ToString(), zone.Number, zone.NumberWhenFlipped)).ToArray(), name);

                foreach (EnemyZone kind in Enum.GetValues<EnemyZone>())
                {
                    EnemyBoxZone? zone = read.Zones.Where(zone => zone.Kind == kind).Cast<EnemyBoxZone?>().SingleOrDefault();
                    Assert.AreEqual((read.IsThere ? zone?.Number : null, read.IsThereWhenFlipped ? zone?.NumberWhenFlipped : null), (read.GetZone(kind), read.GetZone(kind, isFlipped: true)), name);
                }
                CollectionAssert.AreEquivalent(expected.OverlapsTo(i).Select(static overlap => (overlap.From, overlap.Jump, overlap.Monkey)).ToArray(),
                    read.Links.Select(static link => (link.Box, link.IsJump, link.IsMonkeySwing)).ToArray(), name);
            }

            foreach (Room room in level.ExistingRooms)
            {
                var covered = new Dictionary<(int X, int Z), int>();

                foreach (EnemyBox box in boxes.Items)
                {
                    foreach (EnemyBoxPart part in box.Parts.Where(part => part.Room == rig.Ids.GetId(room)))
                    {
                        for (int x = part.Sectors.X; x < part.Sectors.X + part.Sectors.Width; x++)
                        {
                            for (int z = part.Sectors.Z; z < part.Sectors.Z + part.Sectors.Length; z++)
                                covered.Add((x, z), box.Number);
                        }
                    }
                }

                for (int x = 0; x < room.NumXSectors; x++)
                {
                    for (int z = 0; z < room.NumZSectors; z++)
                    {
                        int box = expected.BoxAt(room, x, z);

                        Assert.AreEqual(box, covered.GetValueOrDefault((x, z), PathfindingData.NoBox), $"{name}, {x}, {z}");
                        Assert.AreEqual(box, boxes.Find(rig.Place(room, x, z))?.Number ?? PathfindingData.NoBox, $"{name}, {x}, {z}");
                    }
                }
            }
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void WaysAndReachAreThoseOfTheSearch_WithAndWithoutFlipMaps(TRVersion.Game version)
    {
        using var rig = new WaysRig();
        KeyValuePair<uint, TombLib.LevelData.Engines.EnemyMovement>[] kinds
            = [.. EngineSpec.OfOrUnknown(version).Enemies.Movements.Where(static pair => pair.Value.Limits is not null).DistinctBy(static pair => pair.Value.Limits)];
        var random = new Random(1);
        int ways = 0;

        foreach (string name in PathfindingLevels.Names)
        {
            Level level = PathfindingLevels.Build(name, version);
            rig.Sessions.Open(level);
            PathfindingPreview preview = PathfindingPreview.Build(level);
            Room[] rooms = [.. level.ExistingRooms];

            foreach ((uint slot, TombLib.LevelData.Engines.EnemyMovement movement) in kinds)
            {
                bool isFlipped = random.Next(2) == 0;
                (Room Room, int X, int Z) from = Pick(), to = Pick();
                var start = new SectorPlace(PathfindingPreview.RoomIn(from.Room, isFlipped), new VectorInt2(from.X, from.Z)).OnFloor(isFlipped);
                var goal = new SectorPlace(PathfindingPreview.RoomIn(to.Room, isFlipped), new VectorInt2(to.X, to.Z)).OnFloor(isFlipped);
                var startPlace = new EnemyPlace(start.Room, start.Sector.X, start.Sector.Y);
                EnemySearch search = EnemySearch.From(new WadSlot(WadObjectKind.Moveable, slot), rig.Place(from.Room, from.X, from.Z)) with { IsFlipped = isFlipped };

                EnemyReachResult expected = Search.Find(preview, movement.Limits!, isFlipped, startPlace, new EnemyPlace(goal.Room, goal.Sector.X, goal.Sector.Y));
                EnemyWay way = rig.WaitFor(rig.Enemies.FindWayAsync(search, rig.Place(to.Room, to.X, to.Z))).Way!;
                CollectionAssert.AreEqual(expected.Path.Select(static step => (step.Box, step.Rise, step.Jump, step.Monkey, step.Blockable)).ToArray(),
                    way.Steps.Select(static step => (step.Box, step.Rise, step.IsJump, step.IsMonkeySwing, step.IsBlockable)).ToArray());
                Assert.AreEqual(expected.Path.Count > 0, way.End is EnemyWayEnd.Free or EnemyWayEnd.ThroughBlockable);
                ways += way.Steps.Count > 1 ? 1 : 0;

                EnemyReachArea area = Search.FindAll(preview, movement.Limits!, isFlipped, startPlace);
                EnemyReachOutcome reach = rig.WaitFor(rig.Enemies.FindReachAsync(search));
                Assert.AreEqual(area.From.Box == PathfindingData.NoBox, reach.Reach is null);

                if (reach.Reach is { } read)
                {
                    Assert.AreEqual(area.From.Box, read.Start);
                    CollectionAssert.AreEqual(Numbers(area, EnemyBoxAccess.Free), read.Free.ToArray());
                    CollectionAssert.AreEqual(Numbers(area, EnemyBoxAccess.ThroughBlockable), read.ThroughBlockable.ToArray());
                }
            }

            (Room, int, int) Pick()
            {
                Room room = rooms[random.Next(rooms.Length)];

                return (room, random.Next(1, room.NumXSectors - 1), random.Next(1, room.NumZSectors - 1));
            }
        }

        Assert.IsTrue(ways > 10, $"Only {ways} ways were longer than a box.");

        static int[] Numbers(EnemyReachArea area, EnemyBoxAccess access)
            => [.. Enumerable.Range(0, area.Boxes.Count).Where(number => area.Boxes[number] == access)];
    }

    [TestMethod]
    public void AStepThatIsTooHighPartsTheZones_OnlyForThoseWhoDoNotClimbIt()
    {
        using var rig = new WaysRig();
        (Level level, Room room) = CreateStep(height: 512);
        rig.Sessions.Open(level);
        EnemyBoxes boxes = rig.WaitFor(rig.Enemies.ReadBoxesAsync())!;
        EnemyBox low = boxes.Find(rig.Place(room, 1, 2))!, high = boxes.Find(rig.Place(room, 6, 2))!;
        EnemyZone dog = rig.WaitFor(rig.Enemies.ReadMovementAsync(s_dog))!.Zone, climber = rig.WaitFor(rig.Enemies.ReadMovementAsync(s_climber))!.Zone;

        Assert.AreNotEqual(low.GetZone(dog), high.GetZone(dog));
        Assert.AreEqual(low.GetZone(climber), high.GetZone(climber));
        Assert.IsNotNull(low.GetZone(climber));
        Assert.AreEqual(0, boxes.Warnings.Count);
    }

    [TestMethod]
    public void WhatIsWrongWithTheBoxesNamesItsRoom()
    {
        using var rig = new WaysRig();
        (Level level, Room room) = CreateStep(height: 256);
        room.Position = new VectorInt3(-3, 0, 2);
        room.Sectors[2, 2].WallPortal = new PortalInstance(new RectangleInt2(2, 2, 2, 2), PortalDirection.WallPositiveX, room);
        rig.Sessions.Open(level);
        RoomId id = rig.Ids.GetId(room);

        IReadOnlyList<EnemyBoxWarning> warnings = rig.WaitFor(rig.Enemies.ReadBoxesAsync())!.Warnings;

        Assert.AreEqual(new EnemyBoxWarning(EnemyBoxWarningKind.RoomOutsideMap) { Place = new FindingPlace(id) }, warnings.Single(static warning => warning.Kind == EnemyBoxWarningKind.RoomOutsideMap));
        Assert.IsTrue(warnings.Where(static warning => warning.Kind == EnemyBoxWarningKind.PortalLoop).All(warning => warning.Place!.Room == id));

        // A level without a room that enemies could be in.
        var empty = new LevelBuilder(TRVersion.Game.TR1);
        empty.AddRoom("Room", 3, 3);
        rig.Sessions.Open(empty.Build());
        Assert.AreEqual(new EnemyBoxWarning(EnemyBoxWarningKind.TooFewBoxes), rig.WaitFor(rig.Enemies.ReadBoxesAsync())!.Warnings.Single());
    }

    [TestMethod]
    public void TheMovementOfEveryEnemyCanBeReadAndGivenBack()
    {
        CatalogSetup.EnsureLoaded();
        int enemies = 0;

        foreach (EngineSpec engine in EngineSpec.All)
        {
            foreach (EnemyLimits limits in engine.Enemies.Movements.Values.Select(static movement => movement.Limits).OfType<EnemyLimits>())
            {
                Assert.AreEqual(limits, EnemyWayValues.ToLimits(EnemyWayValues.Read(limits)));
                Assert.IsTrue(EnemyWayValues.IsPossible(limits, engine.Version), $"{engine.Version}: {limits}");
                enemies++;
            }
        }

        Assert.IsTrue(enemies > 100);
    }

    [TestMethod]
    public void AnObjectStartsWhereItIs_AndAnotherMovementCanBeTried()
    {
        using var rig = new WaysRig();
        (Level level, Room room) = CreateStep(height: 512);
        var dog = new MoveableInstance { WadObjectId = new WadMoveableId(s_dog.Number), Position = new Vector3(1536, 0, 2560) };
        room.AddObject(level, dog);
        rig.Sessions.Open(level);
        ObjectId id = rig.Ids.GetId(dog);

        EnemyMovement movement = rig.WaitFor(rig.Enemies.ReadMovementAsync(id))!;
        Assert.AreEqual(movement, rig.WaitFor(rig.Enemies.ReadMovementAsync(s_dog)));
        Assert.IsTrue(movement.StepUp < 512);

        EnemySearch search = EnemySearch.From(id);
        EnemyReach low = rig.WaitFor(rig.Enemies.FindReachAsync(search)).Reach!;
        Assert.AreEqual(low.Boxes.Find(rig.Place(room, 1, 2))!.Number, low.Start);
        Assert.IsFalse(low.Free.Contains(low.Boxes.Find(rig.Place(room, 6, 2))!.Number));

        LevelPlace top = rig.Place(room, 6, 2);
        EnemyWayOutcome way = rig.WaitFor(rig.Enemies.FindWayAsync(search, top));
        Assert.AreEqual((OutcomeKind.Done, EnemyWayEnd.OtherZone, 0), (way.Kind, way.Way!.End, way.Way.Steps.Count));

        EnemyMovement climber = rig.WaitFor(rig.Enemies.ReadMovementAsync(s_climber))!;
        way = rig.WaitFor(rig.Enemies.FindWayAsync(search with { Movement = climber }, top));
        Assert.AreEqual((EnemyWayEnd.Free, 512), (way.Way!.End, way.Way.Steps.Sum(static step => step.Rise)));
        Assert.AreEqual(way.Boxes!.Find(top)!.Number, way.Way.Steps[^1].Box);

        // The solid border has no box.
        Assert.AreEqual(EnemyWayEnd.GoalOutside, rig.WaitFor(rig.Enemies.FindWayAsync(search, rig.Place(room, 0, 2))).Way!.End);
        Assert.AreEqual(EnemyWayEnd.StartOutside, rig.WaitFor(rig.Enemies.FindWayAsync(EnemySearch.From(s_dog, rig.Place(room, 0, 2)), top)).Way!.End);
    }

    [TestMethod]
    public void AQuestionThatHasNoAnswerIsRefusedWithAReason()
    {
        using var rig = new WaysRig();
        Assert.IsNull(rig.WaitFor(rig.Enemies.ReadBoxesAsync()));
        Assert.IsNull(rig.WaitFor(rig.Enemies.ReadMovementAsync(s_dog)));
        AssertRefused(RefusalKind.NothingOpen, "NoLevel", EnemySearch.From(s_dog, default));

        (Level level, Room room) = CreateStep(height: 256);
        var lara = new MoveableInstance { WadObjectId = new WadMoveableId(0) };
        room.AddObject(level, lara);
        rig.Sessions.Open(level);
        LevelPlace start = rig.Place(room, 1, 2);
        EnemyMovement movement = rig.WaitFor(rig.Enemies.ReadMovementAsync(s_dog))!;

        AssertRefused(RefusalKind.NotPossible, "UnknownEnemy", EnemySearch.From(rig.Ids.GetId(lara)));
        AssertRefused(RefusalKind.NotPossible, "NoObject", EnemySearch.From(new ObjectId(12345)));
        AssertRefused(RefusalKind.NotPossible, "NoObject", EnemySearch.From(new WadSlot(WadObjectKind.Static, 1), start));
        AssertRefused(RefusalKind.NotPossible, "NoPlace", EnemySearch.From(s_dog, start with { Room = new RoomId(12345) }));
        AssertRefused(RefusalKind.NotPossible, "NoPlace", EnemySearch.From(s_dog, start with { X = room.NumXSectors }));
        AssertRefused(RefusalKind.NotPossible, "OtherMovement", EnemySearch.From(s_dog, start) with { Movement = movement with { Zone = EnemyZone.Amphibious } });
        AssertRefused(RefusalKind.NotPossible, "OtherMovement", EnemySearch.From(s_dog, start) with { Movement = movement with { Drop = -1 } });
        AssertRefused(RefusalKind.NotPossible, "StartOutside", EnemySearch.From(s_dog, rig.Place(room, 0, 0)));
        Assert.AreEqual("NoPlace", rig.WaitFor(rig.Enemies.FindWayAsync(EnemySearch.From(s_dog, start), start with { Z = -1 })).Reason);

        void AssertRefused(RefusalKind refusal, string reason, EnemySearch search)
        {
            EnemyReachOutcome outcome = rig.WaitFor(rig.Enemies.FindReachAsync(search));

            Assert.AreEqual((OutcomeKind.Refused, refusal, reason, null), (outcome.Kind, outcome.Refusal, outcome.Reason, outcome.Reach));
        }
    }

    [TestMethod]
    public void TheBoxesAreMadeAnewOnlyWhenTheyChange()
    {
        using var rig = new WaysRig();
        (Level level, Room room) = CreateStep(height: 256);
        rig.Sessions.Open(level);

        EnemyBoxes first = Read();
        Assert.AreSame(first.Items, Read().Items);

        room.Name = "Another name";
        rig.Document.Announce(new RoomPropertiesChangedMessage(room));
        EnemyBoxes second = Read();
        Assert.AreSame(first.Items, second.Items);
        Assert.IsTrue(second.Revision > first.Revision);

        rig.RaiseFloor(room, 2, 2, 512);
        EnemyBoxes third = Read();
        Assert.AreNotSame(first.Items, third.Items);
        Assert.AreEqual((256, 512), (first.Items.Max(static box => box.Floor), third.Items.Max(static box => box.Floor)));

        EnemyBoxes Read()
            => rig.WaitFor(rig.Enemies.ReadBoxesAsync())!;
    }

    [TestMethod]
    public void AnEditMeanwhileMakesTheAnswerWait_AndItBelongsToTheNewLevel()
    {
        using var rig = new WaysRig();
        (Level level, Room room) = CreateStep(height: 256);
        rig.Sessions.Open(level);
        long before = rig.Info.Revision;
        Task<EnemyBoxes?> read = rig.Enemies.ReadBoxesAsync();
        var heights = new Dictionary<long, int>();

        // The first edit comes before the boxes can, and the others while the next ones are made.
        for (int height = 512; height <= 1024; height += 256)
        {
            rig.RaiseFloor(room, 2, 2, height);
            heights[rig.Info.Revision] = height;
            rig.Pump();
        }

        EnemyBoxes boxes = rig.WaitFor(read)!;
        Assert.IsTrue(boxes.Revision > before);
        Assert.AreEqual(heights[boxes.Revision], boxes.Items.Max(static box => box.Floor));
    }

    [TestMethod]
    public void BoxesThatAreMadeBeforeTheUiThreadHearsOfItAreTheAnswer()
    {
        using var rig = new WaysRig();
        rig.Sessions.Open(CreateStep(height: 256).Level);
        PathfindingPreview made = rig.Boxes.Ask(CancellationToken.None).Boxes.GetAwaiter().GetResult();

        Assert.AreEqual(made.Data.Boxes.Count, rig.WaitFor(rig.Enemies.ReadBoxesAsync())!.Items.Count);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AnotherLevelOrACancelMeanwhileEndsTheQuestion(bool isCancelled)
    {
        using var rig = new WaysRig();
        using var cancellation = new CancellationTokenSource();
        (Level level, Room room) = CreateStep(height: 256);
        rig.Sessions.Open(level);
        var enemy = EnemySearch.From(s_dog, rig.Place(room, 1, 2));

        // It has the level and has asked for the boxes. What it does with them is a step of its own.
        Task<EnemyReachOutcome> search = rig.Begin(() => rig.Enemies.FindReachAsync(enemy, cancellation.Token), steps: 2);

        if (isCancelled)
        {
            cancellation.Cancel();
            rig.WaitForCancel(search);
        }
        else
        {
            rig.Sessions.Open(CreateStep(height: 256).Level);
            Assert.AreEqual(RefusalKind.NothingOpen, rig.WaitFor(search).Refusal);
        }

        Assert.IsNotNull(rig.WaitFor(rig.Enemies.ReadBoxesAsync()));
    }

    // A room whose half at high X is higher.
    private static (Level Level, Room Room) CreateStep(int height)
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder room = builder.AddRoom("Step", 8, 5);
        room.Floor(new RectangleInt2(4, 1, 6, 3), height);

        return (builder.Build(), room.Room);
    }
}
