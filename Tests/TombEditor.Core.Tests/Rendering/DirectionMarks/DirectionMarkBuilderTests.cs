using System.Numerics;
using TestSupport;
using TombEditor.Rendering;
using TombEditor.Rendering.DirectionMarks;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Tests.Rendering.DirectionMarks;

/// <summary>Where the marks of doors, trapdoors and balls are: on the leaf, and on the floor below a ball.</summary>
[TestClass]
public sealed class DirectionMarkBuilderTests
{
    private const int Click = Level.FullClickHeight;
    private const int Size = 9;
    private const float Radius = 256.0f;

    // The gap between an object and its arrow. The bounds of a pose are one unit larger than its meshes.
    private const float Start = Radius + 1.0f + 32.0f;
    private const float FullLength = MarkShape.ArrowLength;

    private const uint BoulderSlot = 88;
    private const uint FloorBallSlot = 130;
    private const uint DoorSlot = 322;
    private const uint OtherDoorSlot = 323;

    private static readonly RectangleInt2 s_inside = new(1, 1, Size - 2, Size - 2);

    [TestMethod]
    [DataRow(0.0f)]
    [DataRow(90.0f)]
    [DataRow(200.0f)]
    [DataRow(317.0f)]
    public void ABoulderHasAnArrowTheWayItIsTurned(float turn)
    {
        RoomBuilder room = CreateRoom(TRVersion.Game.TR3);
        MoveableInstance ball = AddBall(room, At(4, 4), turn);

        AssertArrow(room, ball, turn, FullLength, static (_, _) => 0.0f);
    }

    [TestMethod]
    public void TheArrowLiesOnASlopeAndOnTheBorderOfTwo()
    {
        RoomBuilder room = CreateRoom(TRVersion.Game.TR3);

        // Down steeply to the border at 5 and less steeply behind it.
        room.FloorSlope(new RectangleInt2(1, 1, 4, 7), Direction.PositiveX, -2 * Click, 12 * Click).FloorSlope(new RectangleInt2(5, 1, 7, 7), Direction.PositiveX, -Click, 4 * Click);
        MoveableInstance ball = AddBall(room, At(4, 4), 90.0f);

        AssertArrow(room, ball, 90.0f, FullLength, Floor);

        ball.Position = At(2, 4);
        AssertArrow(room, ball, 90.0f, FullLength, Floor);

        // Slantwise over the border.
        ball.Position = At(4, 4);
        ball.RotationY = 60.0f;
        AssertArrow(room, ball, 60.0f, FullLength, Floor);

        static float Floor(float x, float z)
            => (x < 5.0f ? 14.0f - (2.0f * x) : 9.0f - x) * Click;
    }

    // The games stop a boulder at once when the floor ahead is higher or a wall. A ball that the floor leads would never be sent there.
    [TestMethod]
    [DataRow(TRVersion.Game.TR1, 38u)]
    [DataRow(TRVersion.Game.TR2, 60u)]
    [DataRow(TRVersion.Game.TR3, 88u)]
    [DataRow(TRVersion.Game.TombEngine, 433u)]
    public void ABoulderThatCannotRoll_HasNoArrow(TRVersion.Game game, uint slot)
    {
        RoomBuilder room = new LevelBuilder(game).AddRoom("Room", Size, Size, ceiling: 80 * Click);
        AddModel(room, OpeningModel.CreateBall(slot, Radius));
        room.FloorSlope(s_inside, Direction.PositiveX, Click);
        MoveableInstance ball = AddBall(room, At(4, 4) + new Vector3(0.0f, 3.5f * Click, 0.0f), 90.0f, slot);

        Assert.AreEqual(0, Build(room, ball).Insides.Count, "up the slope");
        ball.RotationY = 270.0f;
        AssertArrow(room, ball, 270.0f, FullLength, static (x, _) => (x - 1.0f) * Click);

        room.Floor(s_inside, 0).Walls(new RectangleInt2(5, 1, 5, Size - 2));
        ball.Position = At(4, 4) + new Vector3(250.0f, 0.0f, 0.0f);
        AssertArrow(room, ball, 270.0f, FullLength, static (_, _) => 0.0f);
        ball.RotationY = 90.0f;
        Assert.AreEqual(0, Build(room, ball).Insides.Count, "at a wall");
    }

    [TestMethod]
    public void TheArrowBendsWhereTheTwoTrianglesOfASectorMeet()
    {
        RoomBuilder room = CreateRoom(TRVersion.Game.TR3);

        foreach (bool isToggled in new[] { false, true })
        {
            room.FloorCorners(5, 4, xnZp: 0, xpZp: -2 * Click, xpZn: 0, xnZn: 0, splitToggled: isToggled);
            SectorSurface floor = room.Room.Sectors[5, 4].Floor;
            MoveableInstance ball = AddBall(room, At(4, 4) + new Vector3(350.0f, 0.0f, 0.0f), 90.0f);

            AssertArrow(room, ball, 90.0f, FullLength, (x, z) => HeightAt(x - 5.0f, z - 4.0f));

            // One diagonal has a level triangle and the other one does not.
            float HeightAt(float u, float v)
                => u < 0.0f ? 0.0f : -2.0f * Click * (floor.SplitDirectionIsXEqualsZ ? MathF.Min(u, v) : MathF.Max(u + v - 1.0f, 0.0f));
        }
    }

    [TestMethod]
    public void AStepUp_AWall_AndADeepEdge_ShortenTheArrow()
    {
        RoomBuilder room = CreateRoom(TRVersion.Game.TR3);
        room.Floor(s_inside, 4 * Click);

        // The border at 5 is 412 units away.
        MoveableInstance ball = AddBall(room, At(4, 4) + new Vector3(100.0f, 4 * Click, 0.0f), 90.0f);
        var ahead = new RectangleInt2(5, 1, 5, Size - 2);

        // One click down is no obstacle.
        room.Floor(ahead, 3 * Click);
        AssertArrow(room, ball, 90.0f, FullLength, static (x, _) => x < 5.0f ? 4.0f * Click : 3.0f * Click);

        ball.Position = At(4, 4) + new Vector3(0.0f, 4 * Click, 0.0f);

        foreach (int height in new[] { 5, 9, 2, 0 })
        {
            room.Floor(ahead, height * Click);
            AssertArrow(room, ball, 90.0f, 512.0f - Start, static (_, _) => 4.0f * Click);
        }

        room.Walls(ahead);
        AssertArrow(room, ball, 90.0f, 512.0f - Start, static (_, _) => 4.0f * Click);

        // Too near for a head, the arrow is a flat one at the bottom of the ball.
        ball.Position = At(4, 4) + new Vector3(100.0f, 4 * Click, 0.0f);
        AssertArrow(room, ball, 90.0f, FullLength, static (_, _) => (4.0f * Click) - 1.0f);
    }

    [TestMethod]
    public void ADiagonalStepAndADiagonalWallEndTheArrowOnTheirDiagonal()
    {
        // Half of the width of the head comes to the diagonal first.
        float length = 512.0f + 512.0f - 250.0f - MarkShape.ArrowReach - Start;

        foreach (bool isWall in new[] { false, true })
        {
            RoomBuilder room = CreateRoom(TRVersion.Game.TR3);

            // The half on the far side is the higher step, or the main half, which is solid in a diagonal wall.
            if (isWall)
                room.DiagonalWall(5, 4, DiagonalSplit.XpZp);
            else
                room.FloorCorners(5, 4, xnZp: 0, xpZp: 2 * Click, xpZn: 0, xnZn: 0, split: DiagonalSplit.XnZn);

            MoveableInstance ball = AddBall(room, At(4, 4) + new Vector3(250.0f, 0.0f, 0.0f), 90.0f);
            AssertArrow(room, ball, 90.0f, length, static (_, _) => 0.0f, tolerance: 1.0f);
        }
    }

    [TestMethod]
    public void TheArrowGoesThroughDoorwaysAndDownToTheRoomBelow()
    {
        var builder = CreateBuilder(TRVersion.Game.TR3);
        RoomBuilder room = builder.AddRoom("Room", Size, Size, new VectorInt3(3, 4 * Click, 2), ceiling: 20 * Click);
        RoomBuilder next = builder.AddRoom("Next", Size, Size, new VectorInt3(3 + Size - 2, 4 * Click, 2), ceiling: 20 * Click);
        RoomBuilder below = builder.AddRoom("Below", Size, Size, new VectorInt3(3, -16 * Click, 2), ceiling: 20 * Click);

        PortalInstance doorway = room.Portal(new RectangleInt2(Size - 1, 1, Size - 1, Size - 2), PortalDirection.WallPositiveX, next.Room);
        next.FloorSlope(s_inside, Direction.PositiveX, 2 * Click);

        // The slope begins behind the doorway, at 8.
        MoveableInstance ball = AddBall(room, At(7, 4), 90.0f);
        AssertArrow(room, ball, 90.0f, FullLength, static (x, _) => MathF.Max(x - 8.0f, 0.0f) * 2.0f * Click);

        doorway.Opacity = PortalOpacity.SolidFaces;
        AssertArrow(room, ball, 90.0f, 512.0f - Start, static (_, _) => 0.0f);

        room.Portal(new RectangleInt2(1, 1, 3, Size - 2), PortalDirection.Floor, below.Room);
        ball.Position = At(4, 4);
        ball.RotationY = 270.0f;
        AssertArrow(room, ball, 270.0f, 512.0f - Start, static (_, _) => 0.0f);

        // The floor of the room below is one click under the edge.
        below.Floor(new RectangleInt2(1, 1, 3, Size - 2), 19 * Click);
        AssertArrow(room, ball, 270.0f, FullLength, static (x, _) => x < 4.0f ? -Click : 0.0f);
    }

    [TestMethod]
    [DataRow(88u, 4, 250, true)]
    [DataRow(112u, 4, 64, true)]
    [DataRow(126u, 4, 128, true)]
    [DataRow(89u, 9, 250, true)]
    [DataRow(112u, 5, 252, true)]
    [DataRow(112u, 5, 256, false)]
    [DataRow(112u, 6, 256, true)]
    [DataRow(112u, 4, 256, false)]
    public void ABoulderOfTR3ThatTheGamePutsDownFirst_HasTheHeadroomFromTheFloor(uint slot, int ceiling, int above, bool rolls)
    {
        RoomBuilder room = new LevelBuilder(TRVersion.Game.TR3).AddRoom("Room", Size, Size, ceiling: ceiling * Level.FullClickHeight);

        AddModel(room, OpeningModel.CreateBall(slot, 256));
        MoveableInstance ball = AddMoveable(room, slot, At(4, 4) + new Vector3(0.0f, above, 0.0f), 90.0f);

        Assert.AreEqual(rolls, Build(room, ball).Insides.Count > 0);
    }

    // The surface is the floor that the game knows first, so the boulder does not move up before it is put down.
    [TestMethod]
    [DataRow(88u, 3)]
    [DataRow(89u, 8)]
    [DataRow(112u, 3)]
    [DataRow(112u, 4)]
    [DataRow(126u, 4)]
    public void ABoulderOfTR3OnTheSurfaceOfShallowWater_IsPutDownFirst(uint slot, int ceiling)
    {
        var builder = new LevelBuilder(TRVersion.Game.TR3);
        RoomBuilder room = builder.AddRoom("Room", Size, Size, ceiling: ceiling * Click);
        RoomBuilder below = builder.AddRoom("Below", Size, Size, new VectorInt3(0, -Click, 0), ceiling: Click);

        room.Portal(s_inside, PortalDirection.Floor, below.Room);
        AddModel(room, OpeningModel.CreateBall(slot, 256));

        Assert.AreNotEqual(0, Build(room, AddMoveable(room, slot, At(4, 4), 90.0f)).Insides.Count);
        Assert.AreEqual(0, Build(room, AddMoveable(room, slot, At(4, 4) + new Vector3(0.0f, 1.0f, 0.0f), 90.0f)).Insides.Count);
    }

    // One click over the middle of a slope of two clicks is level with the highest corner of the sector.
    [TestMethod]
    [DataRow(0, true)]
    [DataRow(1, false)]
    public void ABoulderOfTR3OverASlope_IsPutDownFirst_WhenNoCornerIsBelowIt(int higher, bool rolls)
    {
        RoomBuilder room = new LevelBuilder(TRVersion.Game.TR3).AddRoom("Room", Size, Size, ceiling: 80 * Click);
        room.FloorSlope(s_inside, Direction.PositiveX, 2 * Click);

        Vector3 middle = room.Room.GetFloorMidpointPosition(4, 4);
        room.Ceiling(s_inside, (int)middle.Y + (4 * Click) + 255);
        AddModel(room, OpeningModel.CreateBall(112, 256));

        Assert.AreEqual(rolls, Build(room, AddMoveable(room, 112, middle + new Vector3(0.0f, Click + higher, 0.0f), 270.0f)).Insides.Count > 0);
    }

    // The editor puts a boulder on the drawn floor, but the level file has the floor of the ghost block, one click below it.
    [TestMethod]
    [DataRow(4, false)]
    [DataRow(5, true)]
    public void ABoulderOfTR3OverAFloorThatAGhostBlockLowers_MovesUpFirst(int ceiling, bool rolls)
    {
        RoomBuilder room = new LevelBuilder(TRVersion.Game.TR3).AddRoom("Room", Size, Size, ceiling: ceiling * Click);
        var lower = new SectorSurface { XnZn = -Click, XnZp = -Click, XpZn = -Click, XpZp = -Click };

        for (int x = 1; x < Size - 1; x++)
        {
            for (int z = 1; z < Size - 1; z++)
                room.GhostBlock(x, z, lower, default);
        }

        AddModel(room, OpeningModel.CreateBall(112, 256));

        Assert.AreEqual(rolls, Build(room, AddMoveable(room, 112, room.Room.GetFloorMidpointPosition(4, 4), 90.0f)).Insides.Count > 0);
    }

    // The level file has the height of the half on negative X for the whole sector.
    [TestMethod]
    [DataRow(DiagonalSplit.XnZn, false)]
    [DataRow(DiagonalSplit.XnZp, false)]
    [DataRow(DiagonalSplit.XpZn, true)]
    [DataRow(DiagonalSplit.XpZp, true)]
    public void ABoulderOfTR3OverTheLowerHalfOfADiagonalStep_IsPutDownFirst_WhenTheOtherHalfIsOnNegativeX(DiagonalSplit split, bool rolls)
    {
        RoomBuilder room = new LevelBuilder(TRVersion.Game.TR3).AddRoom("Room", Size, Size, ceiling: 5 * Click);
        ref SectorSurface floor = ref room.Room.Sectors[4, 4].Floor;

        floor.DiagonalSplit = split;

        // The half with this corner is the higher one, and the boulder is over the other.
        floor.SetHeight(split.GetApex(), Click);
        AddModel(room, OpeningModel.CreateBall(112, 256));

        float side = rolls ? 100.0f : -100.0f;
        Vector3 place = At(4, 4) + new Vector3(side, Click, 0.0f);
        Assert.AreEqual(0.0f, new RoomSpace(room.Room).GetFloor(place), "The boulder is one click over the lower half.");

        Assert.AreEqual(rolls, Build(room, AddMoveable(room, 112, place, rolls ? 90.0f : 270.0f)).Insides.Count > 0);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR3, 88u)]
    [DataRow(TRVersion.Game.TR4, 130u)]
    [DataRow(TRVersion.Game.TR5, 114u)]
    [DataRow(TRVersion.Game.TombEngine, 383u)]
    public void ABallWithoutFaces_HasNoArrow(TRVersion.Game game, uint slot)
    {
        RoomBuilder room = new LevelBuilder(game).AddRoom("Room", Size, Size, ceiling: 80 * Click);
        WadMoveable model = OpeningModel.CreateBall(slot, 256);

        model.Bones[0].Mesh = WadMesh.Empty.Clone();
        AddModel(room, model);
        room.FloorSlope(s_inside, Direction.NegativeX, Level.FullClickHeight);

        Assert.AreEqual(0, Build(room, AddMoveable(room, slot, At(4, 4) + new Vector3(0.0f, 1000.0f, 0.0f), 270.0f)).Insides.Count);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, 322u)]
    [DataRow(TRVersion.Game.TR5, 284u)]
    [DataRow(TRVersion.Game.TombEngine, 850u)]
    public void ARaisedDoorWithoutFaces_HasNoArrow(TRVersion.Game game, uint slot)
    {
        RoomBuilder room = new LevelBuilder(game).AddRoom("Room", Size, Size, ceiling: 80 * Click);
        WadMoveable model = OpeningModel.CreateBall(slot, 256);

        model.Bones[0].Mesh = WadMesh.Empty.Clone();
        AddModel(room, model);

        MoveableInstance door = AddMoveable(room, slot, At(4, 4), 0.0f);
        door.Ocb = OpeningMoveables.RaisedOcb;

        Assert.AreEqual(0, Build(room, door).Insides.Count);
    }

    [TestMethod]
    public void AHangingBoulderHasAFlatArrowBelowIt()
    {
        RoomBuilder room = CreateRoom(TRVersion.Game.TR3);
        room.FloorSlope(s_inside, Direction.PositiveX, Click);
        MoveableInstance ball = AddBall(room, At(4, 4) + new Vector3(0.0f, 9 * Click, 0.0f), 270.0f);

        AssertArrow(room, ball, 270.0f, FullLength, static (_, _) => (9.0f * Click) - 1.0f);
    }

    [TestMethod]
    [DataRow(0.0f, 0.0f)]
    [DataRow(125.0f, 0.0f)]
    [DataRow(270.0f, 2000.0f)]
    public void ABallThatTheFloorLeadsHasItsArrowDownTheTilt_HoweverItIsTurned(float turn, float above)
    {
        RoomBuilder room = CreateRoom(TRVersion.Game.TR4);

        for (int x = 1; x < Size - 1; x++)
        {
            for (int z = 1; z < Size - 1; z++)
                room.FloorCorners(x, z, HeightAt(x, z + 1), HeightAt(x + 1, z + 1), HeightAt(x + 1, z), HeightAt(x, z));
        }

        MoveableInstance ball = AddBall(room, At(4, 4) + new Vector3(0.0f, HeightAt(4, 4) + above, 0.0f), turn, FloorBallSlot);

        // It falls by 2 clicks along X and by 1 along Z.
        AssertArrow(room, ball, float.RadiansToDegrees(MathF.Atan2(2.0f, 1.0f)), FullLength, static (x, z) => ((30.0f - (2.0f * x)) - z) * Click);

        room.Floor(s_inside, Click);
        Assert.AreEqual(0, Build(room, ball).Insides.Count, "On a level floor it stays.");

        static int HeightAt(int x, int z)
            => (30 - (2 * x) - z) * Click;
    }

    // The ball lies on the bridge and not on the slope below it, and the game takes the height of the bridge for the floor.
    [TestMethod]
    [DataRow(TRVersion.Game.TR4, 130u, 336u)]
    [DataRow(TRVersion.Game.TR4, 130u, 337u)]
    [DataRow(TRVersion.Game.TR4, 130u, 122u)]
    [DataRow(TRVersion.Game.TR5, 114u, 448u)]
    [DataRow(TRVersion.Game.TombEngine, 383u, 1340u)]
    [DataRow(TRVersion.Game.TombEngine, 383u, 435u)]
    public void ABallThatFeelsABridge_HasNoArrow(TRVersion.Game game, uint slot, uint bridgeSlot)
    {
        var builder = new LevelBuilder(game);
        RoomBuilder room = builder.AddRoom("Room", Size, Size, new VectorInt3(3, 4 * Click, 5), ceiling: 80 * Click);
        RoomBuilder below = builder.AddRoom("Below", Size, Size, new VectorInt3(3, -36 * Click, 5), ceiling: 40 * Click);
        AddModel(room, OpeningModel.CreateBall(slot, Radius));
        room.FloorSlope(s_inside, Direction.PositiveX, Click);

        MoveableInstance ball = AddBall(room, At(4, 4) + new Vector3(0.0f, 10 * Click, 0.0f), 0.0f, slot);
        MoveableInstance bridge = AddMoveable(room, bridgeSlot, At(4, 4) + new Vector3(0.0f, 10 * Click, 0.0f), 0.0f);
        Assert.IsFalse(HasArrow(), "below the ball");

        // Its side looks at the next sector, and the one behind that is too far away.
        bridge.Position = At(5, 4) + new Vector3(0.0f, 5 * Click, 0.0f);
        ball.Position = At(4, 4) + new Vector3(100.0f, 5 * Click, 0.0f);
        Assert.IsFalse(HasArrow(), "beside the ball");
        bridge.Position = At(6, 4) + new Vector3(0.0f, 5 * Click, 0.0f);
        Assert.IsTrue(HasArrow(), "too far away");

        bridge.Position = At(4, 4) + new Vector3(0.0f, 30 * Click, 0.0f);
        Assert.IsTrue(HasArrow(), "high above the ball");

        // The bridge belongs to the room below, in which the ball would fall.
        room.Floor(s_inside, 0).Portal(s_inside, PortalDirection.Floor, below.Room);
        below.FloorSlope(s_inside, Direction.PositiveX, Click);
        room.Room.RemoveObject(room.Room.Level, bridge);
        Assert.IsTrue(HasArrow(), "without a bridge");
        AddMoveable(below, bridgeSlot, At(4, 4) + new Vector3(0.0f, 20 * Click, 0.0f), 0.0f);
        Assert.IsFalse(HasArrow(), "in the room below");

        bool HasArrow()
            => Build(room, ball).Insides.Count > 0;
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, 38u, 68u, 48u)]
    [DataRow(TRVersion.Game.TR2, 60u, 117u, 67u)]
    [DataRow(TRVersion.Game.TR3, 88u, 142u, 97u)]
    [DataRow(TRVersion.Game.TombEngine, 433u, 1340u, 435u)]
    public void ABoulderStartsOnABridge_ButNotAgainstABlock(TRVersion.Game game, uint slot, uint bridgeSlot, uint blockSlot)
    {
        RoomBuilder room = new LevelBuilder(game).AddRoom("Room", Size, Size, ceiling: 80 * Click);
        AddModel(room, OpeningModel.CreateBall(slot, Radius));
        AddModel(room, OpeningModel.CreateBall(blockSlot, 512.0f));

        // The floor below rises in the direction of the boulder and has no effect.
        room.FloorSlope(s_inside, Direction.PositiveX, Click);
        var high = new Vector3(0.0f, 10 * Click, 0.0f);
        MoveableInstance ball = AddBall(room, At(4, 4) + high, 90.0f, slot);
        ball.Position += new Vector3(300.0f, 0.0f, 0.0f);
        Assert.AreEqual(0, Build(room, ball).Insides.Count, "up the slope");

        MoveableInstance bridge = AddMoveable(room, bridgeSlot, At(4, 4) + high, 0.0f);
        AssertArrow(room, ball, 90.0f, FullLength, static (_, _) => (10.0f * Click) - 1.0f);

        MoveableInstance next = AddMoveable(room, bridgeSlot, At(5, 4) + high, 0.0f);
        AssertArrow(room, ball, 90.0f, FullLength, static (_, _) => (10.0f * Click) - 1.0f);

        next.Position += new Vector3(0.0f, Click / 2.0f, 0.0f);
        Assert.AreEqual(0, Build(room, ball).Insides.Count, "a higher bridge ahead");

        room.Room.RemoveObject(room.Room.Level, next);
        room.Room.RemoveObject(room.Room.Level, bridge);
        room.Floor(s_inside, 0);
        ball.Position -= high;
        AssertArrow(room, ball, 90.0f, FullLength, static (_, _) => 0.0f);

        AddMoveable(room, blockSlot, At(5, 4), 0.0f);
        Assert.AreEqual(0, Build(room, ball).Insides.Count, "a block ahead");
    }

    [TestMethod]
    public void AHingeHasABarOnBothSidesOfTheLeaf_WhichTurnsWithTheDoor()
    {
        RoomBuilder room = CreateRoom(TRVersion.Game.TR4);
        AddModel(room, OpeningModel.CreateHinged(DoorSlot));
        AddModel(room, OpeningModel.CreateHinged(OtherDoorSlot, onRight: true, degrees: -90.0f));

        MoveableInstance door = AddMoveable(room, DoorSlot, At(4, 4), 0.0f);
        AssertBounds(room, door, new Vector3(-512, 0, 444), new Vector3(-484, 1024, 516), triangles: 4);

        door.RotationY = 90.0f;
        AssertBounds(room, door, new Vector3(444, 0, 484), new Vector3(516, 1024, 512), triangles: 4);

        AssertBounds(room, AddMoveable(room, OtherDoorSlot, At(2, 2), 0.0f), new Vector3(484, 0, 444), new Vector3(512, 1024, 516), triangles: 4);
    }

    [TestMethod]
    public void ADoubleDoorHasTwoBars_AndATrapdoorOneAlongItsEdge()
    {
        RoomBuilder room = CreateRoom(TRVersion.Game.TR4);
        AddModel(room, OpeningModel.CreateDouble(DoorSlot));
        AddModel(room, OpeningModel.CreateTrapdoor(OtherDoorSlot));

        AssertBounds(room, AddMoveable(room, DoorSlot, At(4, 4), 0.0f), new Vector3(-512, 0, 444), new Vector3(512, 1024, 516), triangles: 8);
        AssertBounds(room, AddMoveable(room, OtherDoorSlot, At(4, 4), 0.0f), new Vector3(-512, -36, 484), new Vector3(512, 4, 512), triangles: 4);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, 335u)]
    [DataRow(TRVersion.Game.TR5, 326u)]
    [DataRow(TRVersion.Game.TombEngine, 894u)]
    public void TheDoubleDoorsThatLaraPushes_HaveTwoBars(TRVersion.Game game, uint slot)
    {
        RoomBuilder room = new LevelBuilder(game).AddRoom("Room", Size, Size, ceiling: 80 * Click);
        WadMoveable model = OpeningModel.CreateDouble(slot);
        model.Animations.RemoveAt(0);
        model.Animations[0] = OpeningModel.CreateAnimation("Opening", 0, 1, model.Animations[0].KeyFrames);
        model.Animations[1] = OpeningModel.CreateAnimation("Open", 1, 1, model.Animations[1].KeyFrames);
        AddModel(room, model);

        AssertBounds(room, AddMoveable(room, slot, At(4, 4), 0.0f), new Vector3(-512, 0, 444), new Vector3(512, 1024, 516), triangles: 8);
    }

    [TestMethod]
    public void ASlidingDoorHasAnArrowBesideIt_OrOnItWhereThereIsNoSpace()
    {
        const float Head = MarkShape.ArrowReach - 5.0f;

        RoomBuilder room = CreateRoom(TRVersion.Game.TR4);
        AddModel(room, OpeningModel.CreateSliding(DoorSlot, new Vector3(0, 1024, 0)));
        AddModel(room, OpeningModel.CreateSliding(OtherDoorSlot, new Vector3(1024, 0, 0)));

        MoveableInstance lifting = AddMoveable(room, DoorSlot, At(4, 4), 0.0f);
        MoveableInstance sliding = AddMoveable(room, OtherDoorSlot, At(4, 4), 0.0f);

        AssertBounds(room, lifting, new Vector3(-Head, 1056, 480), new Vector3(Head, 1568, 480), triangles: 3);
        AssertBounds(room, sliding, new Vector3(544, 512 - Head, 480), new Vector3(1056, 512 + Head, 480), triangles: 3);

        room.Ceiling(s_inside, 4 * Click).Walls(new RectangleInt2(5, 1, 5, Size - 2));
        AssertBounds(room, lifting, new Vector3(-Head, 480, 444), new Vector3(Head, 992, 516), triangles: 6);
        AssertBounds(room, sliding, new Vector3(-32, 512 - Head, 444), new Vector3(480, 512 + Head, 516), triangles: 6);
    }

    [TestMethod]
    public void ADoorThatMovesAlongItsThickness_HasTwoArrowsThatCross()
    {
        RoomBuilder room = CreateRoom(TRVersion.Game.TR4);
        AddModel(room, OpeningModel.CreateSliding(DoorSlot, new Vector3(0, 0, 1024)));

        const float Head = MarkShape.ArrowReach - 5.0f;
        AssertBounds(room, AddMoveable(room, DoorSlot, At(4, 4), 0.0f), new Vector3(-Head, 512 - Head, 544), new Vector3(Head, 512 + Head, 1056), triangles: 6);
    }

    [TestMethod]
    public void AnOcbOfOneRaisesADoorInThePlaceOfItsAnimation()
    {
        RoomBuilder room = CreateRoom(TRVersion.Game.TR4);
        AddModel(room, OpeningModel.CreateHinged(DoorSlot));
        MoveableInstance door = AddMoveable(room, DoorSlot, At(4, 4), 0.0f);
        door.Ocb = 1;

        const float Head = MarkShape.ArrowReach - 5.0f;
        AssertBounds(room, door, new Vector3(-Head, 1056, 480), new Vector3(Head, 1568, 480), triangles: 3);
    }

    // Only the height of the door changes, however it is tilted.
    [TestMethod]
    [DataRow(0.0f, 0.0f)]
    [DataRow(90.0f, 0.0f)]
    [DataRow(-90.0f, 0.0f)]
    [DataRow(0.0f, 90.0f)]
    [DataRow(0.0f, 180.0f)]
    [DataRow(25.0f, 40.0f)]
    public void ATiltedDoorThatIsRaised_GoesStraightUpInTheLevel(float rotationX, float roll)
    {
        const uint Slot = 850;

        RoomBuilder room = new LevelBuilder(TRVersion.Game.TombEngine).AddRoom("Room", Size, Size, ceiling: 80 * Click);
        AddModel(room, OpeningModel.CreateHinged(Slot));
        MoveableInstance door = AddMoveable(room, Slot, At(4, 4) + new Vector3(0.0f, 10 * Click, 0.0f), 70.0f);
        door.RotationX = rotationX;
        door.Roll = roll;
        door.Ocb = 1;

        BoundingBox leaf = OpeningModel.Leaf;
        Vector3[] corners = [.. Enumerable.Range(0, 8).Select(i => new Vector3((i & 1) == 0 ? leaf.Minimum.X : leaf.Maximum.X, (i & 2) == 0 ? leaf.Minimum.Y : leaf.Maximum.Y, (i & 4) == 0 ? leaf.Minimum.Z : leaf.Maximum.Z))];
        float top = corners.Max(corner => Vector3.Transform(corner, door.ObjectMatrix).Y);
        Vector3 middle = Vector3.Transform(leaf.Center, door.ObjectMatrix);

        List<Vector3> arrow = Build(room, door).Insides;
        Vector3 tip = arrow.MaxBy(static corner => corner.Y);

        Assert.AreEqual(top + 32.0f, arrow.Min(static corner => corner.Y), 2.5f, "It begins above the door.");
        Assert.AreEqual(top + 32.0f + FullLength, tip.Y, 2.5f, "Its tip is up.");
        Assert.IsTrue(Vector2.Distance(new Vector2(middle.X, middle.Z), new Vector2(tip.X, tip.Z)) < 0.1f, "It is above the middle.");
    }

    [TestMethod]
    public void WhatHasNoCertainDirection_HasNoMark()
    {
        RoomBuilder room = CreateRoom(TRVersion.Game.TR4);
        AddModel(room, OpeningModel.CreateSliding(DoorSlot, Vector3.Zero));
        AddModel(room, OpeningModel.CreateHinged(400));

        Assert.AreEqual(0, Build(room, AddMoveable(room, DoorSlot, At(4, 4), 0.0f)).Insides.Count, "a door that stays");
        Assert.AreEqual(0, Build(room, AddMoveable(room, 400, At(4, 4), 0.0f)).Insides.Count, "another object");
        Assert.AreEqual(0, Build(room, AddMoveable(room, OtherDoorSlot, At(4, 4), 0.0f)).Insides.Count, "a model that is missing");
    }

    // The arrow starts beside the ball, points the way it should, is whole, and has the height of the floor everywhere.
    private static void AssertArrow(RoomBuilder room, MoveableInstance ball, float turn, float length, Func<float, float, float> floor, float tolerance = 0.1f)
    {
        MarkTriangles triangles = Build(room, ball);
        Vector3 origin = room.Room.WorldPos;
        var direction = new Vector2(MathF.Sin(float.DegreesToRadians(turn)), MathF.Cos(float.DegreesToRadians(turn)));
        var middle = new Vector2(ball.Position.X, ball.Position.Z);

        Vector3[] corners = [.. triangles.Insides.Select(corner => corner - origin)];
        float[] distances = [.. corners.Select(corner => Vector2.Dot(new Vector2(corner.X, corner.Z) - middle, direction))];

        Assert.AreNotEqual(0, corners.Length);
        Assert.AreEqual(Start, distances.Min(), 0.1f, "start");
        Assert.AreEqual(Start + length, distances.Max(), tolerance, "tip");

        Vector3 tip = corners[Array.IndexOf(distances, distances.Max())];
        Assert.IsTrue(Vector2.Distance(middle + (direction * (Start + length)), new Vector2(tip.X, tip.Z)) <= tolerance, "The tip is ahead of the ball.");

        AssertWhole(triangles.Insides, MarkShape.CreateArrow(length).Inside, MathF.Max(0.002f, tolerance * 0.003f));

        // In front of an obstacle, the rim round the tip is cut.
        AssertWhole(triangles.Edges, MarkShape.CreateArrow(length).Edge, 0.01f);

        // A corner between two levels may have either height, so each triangle is asked at its middle.
        foreach (Vector3 point in triangles.Insides.Concat(triangles.Edges).Chunk(3).Select(static part => (part[0] + part[1] + part[2]) / 3.0f))
        {
            Vector3 place = point - origin;
            Assert.AreEqual(floor(place.X / Level.SectorSizeUnit, place.Z / Level.SectorSizeUnit) + MarkTriangles.Lift, place.Y, 0.3f, "height at " + place);
        }
    }

    // Seen from above, the triangles cover as much as the shape, so nothing is missing and nothing is there twice.
    private static void AssertWhole(IReadOnlyList<Vector3> corners, IReadOnlyList<IReadOnlyList<Vector2>> shape, float missingPart)
    {
        float covered = corners.Chunk(3).Sum(static part => Area(part[0].X, part[0].Z, part[1].X, part[1].Z, part[2].X, part[2].Z));
        float whole = shape.Sum(static part => Enumerable.Range(2, part.Count - 2).Sum(i => Area(part[0].X, part[0].Y, part[i - 1].X, part[i - 1].Y, part[i].X, part[i].Y)));

        Assert.AreEqual(whole, covered, whole * missingPart);

        static float Area(float ax, float az, float bx, float bz, float cx, float cz)
            => MathF.Abs(((bx - ax) * (cz - az)) - ((cx - ax) * (bz - az))) * 0.5f;
    }

    private static void AssertBounds(RoomBuilder room, MoveableInstance instance, Vector3 low, Vector3 high, int triangles)
    {
        List<Vector3> corners = Build(room, instance).Insides;
        Vector3 origin = instance.WorldPosition;

        Assert.AreEqual(triangles * 3, corners.Count);
        Vector3 foundLow = corners.Aggregate(Vector3.Min) - origin;
        Vector3 foundHigh = corners.Aggregate(Vector3.Max) - origin;

        Assert.IsTrue(Vector3.Distance(low, foundLow) < 1.5f && Vector3.Distance(high, foundHigh) < 1.5f, $"From {foundLow} to {foundHigh}.");
    }

    private static MarkTriangles Build(RoomBuilder room, MoveableInstance instance)
    {
        var builder = new DirectionMarkBuilder(new WadSceneGeometry(), room.Room);
        builder.Add(instance);

        return builder.Triangles;
    }

    private static LevelBuilder CreateBuilder(TRVersion.Game game)
    {
        var builder = new LevelBuilder(game);
        var wad = new Wad2 { GameVersion = game };
        uint ball = game is TRVersion.Game.TR3 ? BoulderSlot : FloorBallSlot;
        wad.Moveables.Add(new WadMoveableId(ball), OpeningModel.CreateBall(ball, Radius));
        builder.Level.Settings.Wads.Add(InMemoryWad.Create(wad));

        return builder;
    }

    private static RoomBuilder CreateRoom(TRVersion.Game game)
        => CreateBuilder(game).AddRoom("Room", Size, Size, ceiling: 80 * Click);

    private static void AddModel(RoomBuilder room, WadMoveable model)
    {
        LevelSettings settings = room.Room.Level.Settings;
        var wad = new Wad2 { GameVersion = settings.GameVersion };
        wad.Moveables.Add(model.Id, model);
        settings.Wads.Add(InMemoryWad.Create(wad));
    }

    private static MoveableInstance AddBall(RoomBuilder room, Vector3 position, float turn, uint slot = BoulderSlot)
        => AddMoveable(room, slot, position, turn);

    private static MoveableInstance AddMoveable(RoomBuilder room, uint slot, Vector3 position, float turn)
        => room.Add(new MoveableInstance { WadObjectId = new WadMoveableId(slot), Position = position, RotationY = turn });

    private static Vector3 At(int x, int z)
        => new((x + 0.5f) * Level.SectorSizeUnit, 0.0f, (z + 0.5f) * Level.SectorSizeUnit);
}
