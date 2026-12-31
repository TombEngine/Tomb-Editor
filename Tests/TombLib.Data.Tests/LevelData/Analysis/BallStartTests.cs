using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEnums;

namespace TombLib.Data.Tests.LevelData.Analysis;

/// <summary>
/// Where a ball starts that the floor leads: down the exact tilt, against no wall and over no edge, in each engine that has such a ball.
/// </summary>
[TestClass]
public class BallStartTests
{
    private const int Click = Level.FullClickHeight;
    private const int Size = 7;
    private const int Middle = 3;

    // More clicks in a sector than this are a wall for the ball on the one side and an edge on the other one.
    private const int SteepestTilt = 8;

    private static readonly RectangleInt2 s_inside = new(1, 1, Size - 2, Size - 2);

    public static IEnumerable<object[]> Engines
        => EngineSpec.All.Where(static engine => engine.Objects.OpeningMoveables.FloorBalls is not null).Select(static engine => new object[] { engine.Version });

    [TestMethod]
    public void OnlyTheLaterEnginesHaveSuchABall()
        => CollectionAssert.AreEquivalent(
            new[] { TRVersion.Game.TR4, TRVersion.Game.TRNG, TRVersion.Game.TR5, TRVersion.Game.TombEngine },
            Engines.Select(static row => (TRVersion.Game)row[0]).Intersect([TRVersion.Game.TR1, TRVersion.Game.TR2, TRVersion.Game.TR3, TRVersion.Game.TR4, TRVersion.Game.TRNG, TRVersion.Game.TR5, TRVersion.Game.TombEngine]).ToArray());

    // The floor rises by whole clicks along X and along Z. The ball goes down both at once, not along the steeper one.
    [TestMethod]
    [DynamicData(nameof(Engines))]
    public void OnAnEvenSlope_ItGoesDownTheExactTilt(TRVersion.Game game)
    {
        var builder = new LevelBuilder(game);
        RoomBuilder room = builder.AddRoom("Slope", Size, Size, ceiling: 200 * Click);

        for (int riseX = -SteepestTilt - 1; riseX <= SteepestTilt + 1; riseX++)
        {
            for (int riseZ = -SteepestTilt - 1; riseZ <= SteepestTilt + 1; riseZ++)
            {
                Tilt(room, riseX, riseZ);

                float x = Math.Abs(riseX) <= SteepestTilt ? -riseX : 0.0f;
                float z = Math.Abs(riseZ) <= SteepestTilt ? -riseZ : 0.0f;

                AssertStart(x == 0.0f && z == 0.0f ? null : Vector2.Normalize(new Vector2(x, z)), room, At(Middle, Middle), $"{riseX} {riseZ}");
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(Engines))]
    public void OnTheBorderOfTwoSlopes_BothSidesCount(TRVersion.Game game)
    {
        var builder = new LevelBuilder(game);
        RoomBuilder room = builder.AddRoom("Border", Size, Size, ceiling: 40 * Click);
        Vector3 border = At(Middle, Middle) - new Vector3(Level.HalfSectorSizeUnit, 0.0f, 0.0f);

        // A hollow and a ridge with sides of the same tilt.
        SetSides(4, 4);
        AssertStart(null, room, border, "hollow");
        SetSides(-4, -4);
        AssertStart(null, room, border, "ridge");

        // The steeper side of a hollow pushes more.
        SetSides(2, 4);
        AssertStart(-Vector2.UnitX, room, border, "uneven hollow");
        SetSides(-4, 4);
        AssertStart(-Vector2.UnitX, room, border, "one slope");
        SetSides(0, -4);
        AssertStart(Vector2.UnitX, room, border, "from the level down");

        // The floor rises away from the border with these clicks in a sector.
        void SetSides(int low, int high)
        {
            room.FloorSlope(new RectangleInt2(1, 1, Middle - 1, Size - 2), Direction.NegativeX, low * Click, 16 * Click);
            room.FloorSlope(new RectangleInt2(Middle, 1, Size - 2, Size - 2), Direction.PositiveX, high * Click, 16 * Click);
        }
    }

    [TestMethod]
    [DynamicData(nameof(Engines))]
    public void AWallAndAHighStep_StopItOnlyAlongTheirAxis(TRVersion.Game game)
    {
        var builder = new LevelBuilder(game);
        RoomBuilder room = builder.AddRoom("Wall", Size, Size, ceiling: 80 * Click);

        // 300 units in front of the sector at 5.
        Vector3 place = At(4, Middle) + new Vector3(212.0f, 0.0f, 0.0f);

        AssertStart(null, room, place, "level");
        Tilt(room, -2, 0);
        AssertStart(Vector2.UnitX, room, place, "free");
        room.Walls(new RectangleInt2(5, 1, 5, Size - 2));
        AssertStart(null, room, place, "a wall below the slope");

        room = builder.AddRoom("Corner", Size, Size, new VectorInt3(20, 0, 0), ceiling: 80 * Click);
        Tilt(room, -2, 2);
        room.Walls(new RectangleInt2(5, 1, 5, Size - 2));
        AssertStart(-Vector2.UnitY, room, place, "beside a wall");

        // From the wall it can go away.
        room = builder.AddRoom("Away", Size, Size, new VectorInt3(40, 0, 0), ceiling: 80 * Click);
        Tilt(room, 2, 0);
        room.Walls(new RectangleInt2(5, 1, 5, Size - 2));
        AssertStart(-Vector2.UnitX, room, place, "away from a wall");

        room = builder.AddRoom("Step", Size, Size, new VectorInt3(60, 0, 0), ceiling: 80 * Click);
        room.FloorSlope(new RectangleInt2(1, 1, 4, Size - 2), Direction.PositiveX, -Click, 8 * Click).Floor(new RectangleInt2(5, 1, 5, Size - 2), 10 * Click);
        AssertStart(null, room, place, "a high step below the slope");
    }

    // The middle of a sector is half a sector from the next one, and Tomb Engine looks one unit less far.
    [TestMethod]
    [DynamicData(nameof(Engines))]
    public void FromTheMiddleOfASector_TheNextWallIsJustReached(TRVersion.Game game)
    {
        var builder = new LevelBuilder(game);
        RoomBuilder room = builder.AddRoom("Middle", Size, Size, ceiling: 40 * Click);
        Tilt(room, -2, 0);

        AssertStart(game is TRVersion.Game.TombEngine ? Vector2.UnitX : null, room, At(Size - 2, Middle), "wall ahead");

        Tilt(room, 2, 0);
        AssertStart(-Vector2.UnitX, room, At(1, Middle), "wall behind the border");
    }

    [TestMethod]
    [DynamicData(nameof(Engines))]
    public void ALowEdgeDrawsIt_AndADeepOneDoesNot(TRVersion.Game game)
    {
        var builder = new LevelBuilder(game);
        RoomBuilder room = builder.AddRoom("Edge", Size, Size, ceiling: 40 * Click);

        // 100 units in front of the edge.
        Vector3 place = At(Middle, Middle) + new Vector3(412.0f, 0.0f, 0.0f);

        room.Floor(s_inside, 8 * Click).Floor(new RectangleInt2(Middle + 1, 1, Size - 2, Size - 2), 7 * Click);
        AssertStart(Vector2.UnitX, room, place, "one click");

        room.Floor(new RectangleInt2(Middle + 1, 1, Size - 2, Size - 2), 6 * Click);
        AssertStart(null, room, place, "two clicks");

        // Far enough from it, nothing is felt.
        room.Floor(new RectangleInt2(Middle + 1, 1, Size - 2, Size - 2), 7 * Click);
        AssertStart(null, room, At(Middle, Middle), "the middle of the sector");
    }

    [TestMethod]
    [DynamicData(nameof(Engines))]
    public void OnlyTombEngineFeelsALowCeiling(TRVersion.Game game)
    {
        var builder = new LevelBuilder(game);
        RoomBuilder room = builder.AddRoom("Low", Size, Size, ceiling: 40 * Click);
        room.FloorSlope(s_inside, Direction.PositiveX, Click, 0).Ceiling(new RectangleInt2(1, 1, Middle, Size - 2), 4 * Click);

        // The floor is 2.5 clicks high at the middle of the ball.
        AssertStart(game is TRVersion.Game.TombEngine ? null : -Vector2.UnitX, room, At(Middle, Middle), "low");

        room.Ceiling(s_inside, 8 * Click);
        AssertStart(-Vector2.UnitX, room, At(Middle, Middle), "high");
    }

    [TestMethod]
    [DynamicData(nameof(Engines))]
    public void TheTriangleBelowItCounts_AndTheDiagonalOfAStepIsNotCertain(TRVersion.Game game)
    {
        var builder = new LevelBuilder(game);
        RoomBuilder room = builder.AddRoom("Split", Size, Size, ceiling: 40 * Click);

        // One corner is raised, so one triangle is level and the other one tilts to the opposite corner.
        room.FloorCorners(Middle, Middle, xnZp: 0, xpZp: 4 * Click, xpZn: 0, xnZn: 0, splitToggled: IsToggledForLevelHalf(room));
        AssertStart(null, room, At(Middle, Middle) + new Vector3(-250.0f, 0.0f, -250.0f), "level half");
        AssertStart(Vector2.Normalize(new Vector2(-1.0f, -1.0f)), room, At(Middle, Middle) + new Vector3(200.0f, 0.0f, 200.0f), "raised half");

        room.FloorCorners(Middle, Middle, xnZp: 0, xpZp: 0, xpZn: 0, xnZn: Click, split: DiagonalSplit.XpZp);
        AssertStart(null, room, At(Middle, Middle), "on the diagonal");
    }

    [TestMethod]
    [DynamicData(nameof(Engines))]
    public void ItLooksThroughDoorwaysAndDownToTheFloorBelow(TRVersion.Game game)
    {
        var builder = new LevelBuilder(game);
        RoomBuilder upper = builder.AddRoom("Upper", Size, Size, new VectorInt3(0, 0, 0), ceiling: 40 * Click);
        RoomBuilder next = builder.AddRoom("Next", Size, Size, new VectorInt3(Size - 2, 0, 0), ceiling: 40 * Click);
        RoomBuilder lower = builder.AddRoom("Lower", Size, Size, new VectorInt3(0, -40 * Click, 0), ceiling: 40 * Click);

        PortalInstance doorway = upper.Portal(new RectangleInt2(Size - 1, 1, Size - 1, Size - 2), PortalDirection.WallPositiveX, next.Room);
        next.Floor(s_inside, -Click);

        // 100 units in front of the doorway, behind which the floor is one click lower.
        AssertStart(Vector2.UnitX, upper, At(Size - 2, Middle) + new Vector3(412.0f, 0.0f, 0.0f), "doorway");

        doorway.Opacity = PortalOpacity.SolidFaces;
        AssertStart(null, upper, At(Size - 2, Middle) + new Vector3(412.0f, 0.0f, 0.0f), "a doorway that nobody can pass");

        upper.Portal(new RectangleInt2(1, 1, Middle, Size - 2), PortalDirection.Floor, lower.Room);
        lower.FloorSlope(s_inside, Direction.PositiveZ, 2 * Click, 0);

        AssertStart(-Vector2.UnitY, upper, At(2, Middle), "pit");
    }

    private static bool IsToggledForLevelHalf(RoomBuilder room)
    {
        // The diagonal has to go from the corner at -X and +Z to the one at +X and -Z.
        room.FloorCorners(Middle, Middle, 0, 4 * Click, 0, 0);
        return SurfaceShape.Of(room.Room.Sectors[Middle, Middle].Floor).HeightAt(0.25f, 0.25f) != 0.0f;
    }

    // One even slope over the whole room, with its lowest corner at 0.
    private static void Tilt(RoomBuilder room, int riseX, int riseZ)
    {
        for (int x = 1; x < Size - 1; x++)
        {
            for (int z = 1; z < Size - 1; z++)
            {
                if (!room.Room.Sectors[x, z].IsAnyWall)
                    room.FloorCorners(x, z, HeightAt(x, z + 1), HeightAt(x + 1, z + 1), HeightAt(x + 1, z), HeightAt(x, z));
            }
        }

        int HeightAt(int x, int z)
            => (((riseX * x) + (riseZ * z)) + ((Math.Max(-riseX, 0) + Math.Max(-riseZ, 0)) * Size)) * Click;
    }

    // The middle of a sector, in the space of the room. The ball hangs high above, which changes nothing.
    private static Vector3 At(int x, int z)
        => new((x + 0.5f) * Level.SectorSizeUnit, 5000.0f, (z + 0.5f) * Level.SectorSizeUnit);

    private static void AssertStart(Vector2? expected, RoomBuilder room, Vector3 position, string message)
    {
        Level level = room.Room.Level;
        Vector2? start = BallStart.Find(new LevelSpace(level, null), room.Room, position, level.Settings.Engine.Objects.OpeningMoveables.FloorBalls!);

        if (expected is not { } direction || start is not { } found)
            Assert.AreEqual(expected, start, message);
        else
            Assert.IsTrue(Vector2.Distance(direction, found) < 0.001f, $"{message}: {direction} was expected, {found} was found.");
    }
}
