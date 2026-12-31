using System.Numerics;
using TestSupport;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombLib;
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Playability;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.Wad;
using LaraJump = TombEditor.Extensions.LaraJump;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The jumps, the moves and the ways of Lara as extensions read them: they are those that the program judges a level by.
/// </summary>
[TestClass]
public sealed class LaraWaysTests
{
    private const uint BridgeSlot = 336;
    private const uint TrapdoorSlot = 122;
    private const int Row = 2;

    [TestMethod]
    public void TheJumpLimitsAreThoseOfTheLevel()
    {
        using var rig = new WaysRig();
        Assert.IsNull(rig.WaitFor(rig.Lara.ReadJumpLimitsAsync()));

        Level level = CreatePit(sectors: 2).Level;
        rig.Sessions.Open(level);
        AssertLimits();

        level.Settings.MovementProfile = level.Settings.MovementProfile with { GrabGap = 4.0f, JumpGrabRise = 1536, SafeDropHeight = 1000 };
        AssertLimits();

        void AssertLimits()
        {
            MovementProfile profile = MovementProfile.Of(level.Settings);
            var expected = new JumpLimits(profile);
            IReadOnlyList<LaraJumpLimit> limits = rig.WaitFor(rig.Lara.ReadJumpLimitsAsync())!;

            Assert.IsTrue(limits[0].Rise < 0 && -limits[0].Rise <= profile.SafeDropHeight);
            Assert.AreEqual(profile.LandingGap, limits.Single(static limit => limit.Rise == JumpLimits.ReferenceRise).LandingGap);
            Assert.AreEqual(profile.GrabGap, limits.Single(static limit => limit.Rise == JumpLimits.ReferenceRise).GrabGap);

            foreach (LaraJumpLimit limit in limits)
                Assert.AreEqual((expected.Reach(limit.Rise), expected.Landing(limit.Rise), expected.Grab(limit.Rise), expected.Swing(limit.Rise)), (limit.Gap, limit.LandingGap, limit.GrabGap, limit.SwingGap));
        }
    }

    [TestMethod]
    [DataRow(2, LaraJumpEnd.Lands, LaraJumpObstacle.None)]
    [DataRow(3, LaraJumpEnd.Grabs, LaraJumpObstacle.None)]
    [DataRow(4, LaraJumpEnd.Misses, LaraJumpObstacle.TooFar)]
    public void AJumpOverAPitEndsByItsGap(int sectors, LaraJumpEnd end, LaraJumpObstacle obstacle)
    {
        using var rig = new WaysRig();
        (Level level, Room room) = CreatePit(sectors);
        rig.Sessions.Open(level);
        LevelPlace from = rig.Place(room, 3, Row), to = rig.Place(room, 4 + sectors, Row);

        LaraJump jump = rig.WaitFor(rig.Lara.ReadJumpAsync(from, to))!;

        Assert.AreEqual((end, obstacle, to, sectors, 0), (jump.End, jump.Obstacle, jump.Target, jump.Gap, jump.Rise));
        Assert.AreEqual(end == LaraJumpEnd.Misses, jump.GapMargin < 0.0f);
        Assert.IsNull(jump.BlockedAt);

        LaraMove? move = rig.WaitFor(rig.Lara.ReadMovesAsync(from))!.SingleOrDefault(move => move.To == to);
        Assert.AreEqual(end == LaraJumpEnd.Misses ? null : jump, move?.Jump);
    }

    [TestMethod]
    public void AChangeOfTheLevelOrOfItsLimitsChangesTheAnswer()
    {
        using var rig = new WaysRig();
        (Level level, Room room) = CreatePit(sectors: 4);
        rig.Sessions.Open(level);
        LevelPlace from = rig.Place(room, 3, Row), to = rig.Place(room, 8, Row);
        Assert.AreEqual(LaraJumpEnd.Misses, Judge());

        level.Settings.MovementProfile = level.Settings.MovementProfile with { GrabGap = 5.0f };
        rig.Document.MarkChanged();
        Assert.AreEqual(LaraJumpEnd.Grabs, Judge());

        rig.RaiseFloor(room, 5, Row, 1024);
        LaraJump blocked = rig.WaitFor(rig.Lara.ReadJumpAsync(from, to))!;
        Assert.AreEqual((LaraJumpEnd.Misses, LaraJumpObstacle.Floor, null, rig.Place(room, 5, Row)), (blocked.End, blocked.Obstacle, blocked.Target, blocked.BlockedAt!.Value));

        LaraJumpEnd Judge()
            => rig.WaitFor(rig.Lara.ReadJumpAsync(from, to))!.End;
    }

    [TestMethod]
    public void TheMovesAreThoseOfTheRouteFinder()
    {
        using var rig = new WaysRig();
        int moves = 0;

        foreach (string name in PathfindingLevels.Names)
        {
            Level level = PathfindingLevels.Build(name, TRVersion.Game.TR4);
            rig.Sessions.Open(level);
            LevelSpace space = BridgedSpace.Create(level);
            var finder = new RouteFinder(new MovementRules(space, MovementProfile.Of(level.Settings)));

            foreach (Room room in level.ExistingRooms.Where(static room => !room.IsAlternate))
            {
                var cell = new RoomCell(room, room.NumXSectors / 2, room.NumZSectors / 2);

                if (cell.Sector.IsFullWall)
                    continue;

                (RoomId, int, int, int, bool)[] expected = [.. finder.StepsFrom(space.Settle(cell)).Select(step => Describe(step.Move.To!.Value, step.Move.Rise, step.Jump is not null))];
                IReadOnlyList<LaraMove> read = rig.WaitFor(rig.Lara.ReadMovesAsync(rig.Place(room, cell.X, cell.Z)))!;

                CollectionAssert.AreEqual(expected, read.Select(static move => (move.To.Room, move.To.X, move.To.Z, move.Rise, move.Kind == LaraMoveKind.Jump)).ToArray(), name);
                moves += expected.Length;
            }
        }

        Assert.IsTrue(moves > 100, $"Only {moves} moves.");

        (RoomId, int, int, int, bool) Describe(RoomCell to, float rise, bool isJump)
            => (rig.Ids.GetId(to.Room), to.X, to.Z, (int)MathF.Round(rise), isJump);
    }

    [TestMethod]
    public void AWayCrossesABridge_AndAPlaceOnItHasAHeight()
    {
        using var rig = new WaysRig();
        (Level level, Room room) = CreatePit(sectors: 4);
        LevelPlace start = rig.Place(room, 1, Row), goal = rig.Place(room, 9, Row);
        rig.Sessions.Open(level);
        LaraWay none = rig.WaitFor(rig.Lara.FindWayAsync(start, goal)).Way!;
        Assert.AreEqual((false, false, 0), (none.IsFound, none.IsCutShort, none.Steps.Count));
        Assert.AreEqual(rig.Ids.GetId(room), none.Closest!.Value.Room);

        for (int x = 4; x < 8; x++)
            AddObject(level, room, x == 5 ? TrapdoorSlot : BridgeSlot, x);

        rig.Document.MarkChanged();
        LaraWay way = rig.WaitFor(rig.Lara.FindWayAsync(start, goal)).Way!;
        Assert.IsTrue(way.IsFound);
        Assert.IsNull(way.Closest);
        Assert.AreEqual((start, goal), (way.Steps[0].From, way.Steps[^1].To));
        Assert.IsTrue(way.Steps.Zip(way.Steps.Skip(1)).All(static pair => pair.First.To == pair.Second.From));

        LevelPlace below = rig.Place(room, 6, Row), above = below with { Height = 0 };
        IReadOnlyList<LaraMove> onBridge = rig.WaitFor(rig.Lara.ReadMovesAsync(above with { Height = -100 }))!;
        IReadOnlyList<LaraMove> underBridge = rig.WaitFor(rig.Lara.ReadMovesAsync(below))!;
        Assert.IsTrue(onBridge.All(move => move.From == above));
        Assert.IsTrue(onBridge.Any(move => move.To == rig.Place(room, 7, Row) with { Height = 0 } && move.Kind == LaraMoveKind.Walk));
        Assert.IsTrue(underBridge.All(move => move.From == below) && underBridge.Any(move => move.To == rig.Place(room, 7, Row)));
        CollectionAssert.AreEqual(underBridge.ToArray(), rig.WaitFor(rig.Lara.ReadMovesAsync(below with { Height = -1500 }))!.ToArray());
    }

    [TestMethod]
    public void ATrapdoorThatIsOpenFromTheBeginningLetsHerThrough()
    {
        using var rig = new WaysRig();
        (Level level, Room room) = CreatePit(sectors: 4);
        MoveableInstance trapdoor = AddObject(level, room, TrapdoorSlot, 4);
        LevelSpace shut = BridgedSpace.Create(level);
        trapdoor.CodeBits = 0x1F;
        LevelSpace open = BridgedSpace.Create(level);

        Assert.AreEqual((true, false), (shut.Decks.Single().Deck!.CanStand, shut.Decks.Single().Deck!.CanPass));
        Assert.AreEqual((true, true), (open.Decks.Single().Deck!.CanStand, open.Decks.Single().Deck!.CanPass));
    }

    [TestMethod]
    public void APlaceInAFlipRoomTurnsItsFlipMapOn()
    {
        using var rig = new WaysRig();
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder room = builder.AddRoom("Pit", 13, 5);
        room.Floor(new RectangleInt2(4, 1, 7, 3), -2048);
        RoomBuilder flipped = builder.AddFlipRoom(room.Room, group: 3);
        flipped.Floor(new RectangleInt2(4, 1, 7, 3), 0);
        rig.Sessions.Open(builder.Build());

        Assert.IsFalse(IsFound(room.Room, room.Room));
        Assert.IsTrue(IsFound(flipped.Room, flipped.Room));
        Assert.IsTrue(IsFound(room.Room, flipped.Room));

        LaraWay way = rig.WaitFor(rig.Lara.FindWayAsync(rig.Place(room.Room, 1, Row), rig.Place(flipped.Room, 9, Row))).Way!;
        Assert.IsTrue(way.Steps.All(step => step.From.Room == rig.Ids.GetId(flipped.Room)));

        bool IsFound(Room from, Room to)
            => rig.WaitFor(rig.Lara.FindWayAsync(rig.Place(from, 1, Row), rig.Place(to, 9, Row))).Way!.IsFound;
    }

    [TestMethod]
    public void AQuestionThatHasNoAnswerIsRefusedWithAReason()
    {
        using var rig = new WaysRig();
        AssertNone(RefusalKind.NothingOpen, "NoLevel", default);

        (Level level, Room room) = CreatePit(sectors: 2);
        rig.Sessions.Open(level);
        AssertNone(RefusalKind.NotPossible, "NoPlace", default);
        AssertNone(RefusalKind.NotPossible, "NoPlace", rig.Place(room, -1, Row));
        AssertNone(RefusalKind.NotPossible, "NoPlace", rig.Place(room, 1, room.NumZSectors));
        AssertNone(RefusalKind.NotPossible, "InWall", rig.Place(room, 0, Row));
        Assert.IsNull(rig.WaitFor(rig.Lara.ReadJumpAsync(rig.Place(room, 1, Row), rig.Place(room, 1, Row))));

        LaraWay stays = rig.WaitFor(rig.Lara.FindWayAsync(rig.Place(room, 1, Row), rig.Place(room, 1, Row))).Way!;
        Assert.AreEqual((true, 0), (stays.IsFound, stays.Steps.Count));

        void AssertNone(RefusalKind refusal, string reason, LevelPlace place)
        {
            LaraWayOutcome outcome = rig.WaitFor(rig.Lara.FindWayAsync(place, place));

            Assert.AreEqual((OutcomeKind.Refused, refusal, reason, null), (outcome.Kind, outcome.Refusal, outcome.Reason, outcome.Way));
            Assert.IsNull(rig.WaitFor(rig.Lara.ReadMovesAsync(place)));
            Assert.IsNull(rig.WaitFor(rig.Lara.ReadJumpAsync(place, place)));
        }
    }

    [TestMethod]
    [DataRow("edit")]
    [DataRow("choice")]
    [DataRow("other level")]
    [DataRow("cancel")]
    public void OnlyAChangeOfTheLevelOrACancelMeanwhileEndsASearch(string what)
    {
        using var rig = new WaysRig();
        using var cancellation = new CancellationTokenSource();
        (Level level, Room room) = CreatePit(sectors: 2);
        rig.Sessions.Open(level);
        LevelPlace start = rig.Place(room, 1, Row), goal = rig.Place(room, 9, Row);
        Task<LaraWayOutcome> search = rig.Lara.FindWayAsync(start, goal, cancellation.Token);
        Assert.IsFalse(search.IsCompleted);

        switch (what)
        {
            case "edit":
                rig.RaiseFloor(room, 9, 1, 256);
                break;

            case "choice":
                rig.Document.MarkChoiceChanged();
                break;

            case "other level":
                rig.Sessions.Open(CreatePit(sectors: 2).Level);
                break;

            default:
                cancellation.Cancel();
                rig.WaitForCancel(search);
                return;
        }

        LaraWayOutcome outcome = rig.WaitFor(search);
        Assert.AreEqual(what == "choice" ? (OutcomeKind.Done, null) : (OutcomeKind.Refused, RefusalKind.Changed), (outcome.Kind, outcome.Refusal));

        if (what == "edit")
            Assert.IsTrue(rig.WaitFor(rig.Lara.FindWayAsync(start, goal)).Way!.IsFound);
    }

    // A room of thirteen by five sectors with a deep pit across it from sector 4 on.
    private static (Level Level, Room Room) CreatePit(int sectors)
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder room = builder.AddRoom("Pit", 13, 5);
        room.Floor(new RectangleInt2(4, 1, 3 + sectors, 3), -2048);

        return (builder.Build(), room.Room);
    }

    // An object over the pit, whose top is as high as the floor beside it.
    private static MoveableInstance AddObject(Level level, Room room, uint slot, int x)
    {
        var id = new WadMoveableId(slot);
        var moveable = new MoveableInstance { WadObjectId = id, Position = new Vector3((x + 0.5f) * Level.SectorSizeUnit, 0.0f, (Row + 0.5f) * Level.SectorSizeUnit) };
        InMemoryWad.AddMoveable(level.Settings, id);
        room.AddObject(level, moveable);

        return moveable;
    }
}
