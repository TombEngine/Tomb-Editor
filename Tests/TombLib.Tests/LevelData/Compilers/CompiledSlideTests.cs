using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorCollision;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Tests.Infrastructure;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>
/// The arrows of the slides (<see cref="SlideDirections"/>) against what the engines make of the compiled floor: the words of the floor data go through a copy of <c>GetTiltType</c> and
/// <c>TestLaraSlide</c> (TR3 to TR5, and the same in TRX), and the planes of TombEngine through a copy of its own rule.
/// </summary>
[TestClass]
public class CompiledSlideTests
{
    private const int Click = Level.FullClickHeight;
    private const int X = 2;
    private const int Z = 2;

    private static readonly DiagonalSplit[] s_splits = [DiagonalSplit.XnZn, DiagonalSplit.XnZp, DiagonalSplit.XpZn, DiagonalSplit.XpZp];

    // Places in the triangle at the corner of the lower X and Z, in units: at its three corners and in the middle.
    private static readonly VectorInt2[] s_places = [new(8, 8), new(1000, 8), new(8, 1000), new(300, 300)];

    public static IEnumerable<object[]> Games
        => EngineSpec.All.Select(static engine => new object[] { engine.Version });

    // Every floor of whole clicks, with the fold along both diagonals.
    [TestMethod]
    [DynamicData(nameof(Games))]
    public void AFoldedFloor(TRVersion.Game game)
        => AssertArrows(game, 9 * 9 * 9 * 2, static (room, number) =>
        {
            (int xnZp, int xpZp, int xpZn) = (number % 9, number / 9 % 9, number / 81 % 9);
            room.FloorCorners(X, Z, xnZp * Click, xpZp * Click, xpZn * Click, 4 * Click, splitToggled: number >= 729);
        });

    [TestMethod]
    [DynamicData(nameof(Games))]
    public void AFlatSlope(TRVersion.Game game)
        => AssertArrows(game, 33 * 33, static (room, number) =>
        {
            (int riseX, int riseZ) = ((number % 33) - 16, (number / 33) - 16);
            room.FloorCorners(X, Z, riseZ * Click, (riseX + riseZ) * Click, riseX * Click, 0);
        });

    // Corners up to 22 clicks apart, more than the 15 that the floor data has for a triangle.
    [TestMethod]
    [DynamicData(nameof(Games))]
    public void ASteepFoldedFloor(TRVersion.Game game)
        => AssertArrows(game, 2000, static (room, number) =>
        {
            var random = new Random(number);
            room.FloorCorners(X, Z, random.Next(23) * Click, random.Next(23) * Click, random.Next(23) * Click, random.Next(23) * Click, splitToggled: number % 2 == 0);
        });

    // Steps with a flat half and with heights of their own, also as diagonal walls.
    [TestMethod]
    [DynamicData(nameof(Games))]
    public void ADiagonalStep(TRVersion.Game game)
        => AssertArrows(game, 4000, static (room, number) =>
        {
            var random = new Random(number);
            DiagonalSplit split = s_splits[number % 4];
            SetHeights(room, random, split, unit: Click);

            if (number % 3 == 0)
                room.DiagonalWall(X, Z, split);
        });

    // Heights that are no whole clicks, ghost blocks with a tilt or a diagonal of their own, and quicksand.
    [TestMethod]
    [DynamicData(nameof(Games))]
    public void AFloorWithAnything(TRVersion.Game game)
        => AssertArrows(game, 4000, static (room, number) =>
        {
            var random = new Random(number);
            DiagonalSplit split = random.Next(2) == 0 ? DiagonalSplit.None : s_splits[random.Next(4)];
            SetHeights(room, random, split, unit: Click / 8);

            if (split != DiagonalSplit.None && random.Next(4) == 0)
                room.DiagonalWall(X, Z, split);

            if (random.Next(3) == 0)
            {
                var offsets = new SectorSurface { DiagonalSplit = random.Next(2) == 0 ? DiagonalSplit.None : s_splits[random.Next(4)] };

                for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
                    offsets.SetHeight(corner, random.Next(-3, 4) * Click);

                room.GhostBlock(X, Z, offsets, default);
            }

            if (random.Next(10) == 0)
                room.Room.Properties.Type = RoomType.Quicksand;
        });

    [TestMethod]
    [DynamicData(nameof(Games))]
    public void AFloorOverAPortalInOneTriangle(TRVersion.Game game)
    {
        int slides = 0;

        foreach (DiagonalSplit split in s_splits)
        {
            var builder = new LevelBuilder(game);
            RoomBuilder above = builder.AddRoom("Above", 5, 5);
            RoomBuilder below = builder.AddRoom("Below", 5, 5, new VectorInt3(0, -Room.DefaultHeight, 0));
            above.Portal(new RectangleInt2(X, Z, X, Z), PortalDirection.Floor, below.Room);

            // The main half is open at the height of the ceiling below, and the step half falls to its apex.
            var floor = new SectorSurface { DiagonalSplit = split };
            floor.SetHeight(split.GetApex(), 5 * Click);
            floor.SetStepDiagonal(0, 0);
            above.Room.Sectors[X, Z].Floor = floor;
            builder.Build();

            Assert.AreNotEqual(RoomConnectionType.NoPortal, PortalConnections.OfFloor(above.Room, new VectorInt2(X, Z), true).TraversableType);
            slides += AssertArrows(game, above.Room, $"{split}");
        }

        Assert.AreEqual(EngineSpec.Of(game).Sectors.HasTriangles ? 4 : 0, slides);
    }

    private static void SetHeights(RoomBuilder room, Random random, DiagonalSplit split, int unit)
    {
        int range = 9 * Click / unit;
        var floor = new SectorSurface { DiagonalSplit = split, SplitDirectionToggled = random.Next(2) == 0 };

        for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
            floor.SetHeight(corner, random.Next(range) * unit);

        if (split != DiagonalSplit.None && random.Next(2) == 0)
            floor.SetStepDiagonal(random.Next(range) * unit, random.Next(range) * unit);

        room.Room.Sectors[X, Z].Floor = floor;
    }

    private static void AssertArrows(TRVersion.Game game, int count, Action<RoomBuilder, int> shape)
    {
        int slides = 0;

        // One room for all floors, because a level takes longer to make than to ask.
        RoomBuilder room = new LevelBuilder(game).AddRoom("Room", 5, 5);

        for (int number = 0; number < count; number++)
        {
            foreach (GhostBlockInstance ghostBlock in room.Room.GhostBlocks.ToArray())
                room.Room.RemoveObject(room.Room.Level, ghostBlock);

            room.Room.Sectors[X, Z].Type = SectorType.Floor;
            room.Room.Properties.Type = RoomType.Normal;
            shape(room, number);
            slides += AssertArrows(game, room.Room, $"{number}");
        }

        Assert.IsTrue(slides > count / 10, $"Floors that slide: {slides} of {count}.");
    }

    /// <summary>Checks the arrow of each face of the test sector and gets how many there are.</summary>
    private static int AssertArrows(TRVersion.Game game, Room room, string message)
    {
        var position = new VectorInt2(X, Z);
        SurfaceTriangles drawn = SurfaceTriangles.Of(room, X, Z, floor: true)!;
        Direction[] arrows = SlideDirections.OfFloor(room, position);

        // A face of two triangles, and one that lies over both triangles of a collision that is cut the other way, shows the slide that there is.
        bool isTombEngine = game == TRVersion.Game.TombEngine;
        RoomSectorShape shape = RoomSectorShape.Read(room, position, isTombEngine ? SectorShapeRules.TombEngine : SectorShapeRules.OfClassic(EngineSpec.Of(game).Sectors)).Floor;
        SectorEdge first = shape.SplitDirectionIsXEqualsZ ? SectorEdge.XnZp : SectorEdge.XnZn;
        SectorEdge second = shape.SplitDirectionIsXEqualsZ ? SectorEdge.XpZn : SectorEdge.XpZp;
        Direction[] inGame = [SlideAt(first), SlideAt(second)];

        SectorSurface floor = room.Sectors[X, Z].Floor;
        string text = $"{message}: floor {floor.XnZp} {floor.XpZp} {floor.XpZn} {floor.XnZn} {floor.DiagonalSplit}, in the game {inGame[0]} at {first} and {inGame[1]} at {second}, arrows {arrows[0]} {arrows[1]}";

        if (drawn.IsOneFace || (drawn.First.Corner != first && drawn.First.Corner != second))
        {
            Direction shown = inGame[0] != Direction.None ? inGame[0] : inGame[1];
            Assert.AreEqual(shown, arrows[0], text);
            Assert.AreEqual(drawn.IsOneFace ? Direction.None : shown, arrows[1], text);
        }
        else
        {
            Assert.AreEqual(inGame[drawn.First.Corner == first ? 0 : 1], arrows[0], text);
            Assert.AreEqual(inGame[drawn.Second.Corner == first ? 0 : 1], arrows[1], text);
        }

        return arrows.Count(static arrow => arrow != Direction.None);

        Direction SlideAt(SectorEdge corner)
        {
            // An open triangle has no floor here, and a wall has none at all.
            bool isFirst = corner == first;
            bool hasTriangles = EngineSpec.Of(game).Sectors.HasTriangles;

            if (isFirst ? shape.SplitWallFirst : shape.SplitWallSecond)
                return Direction.None;

            if (hasTriangles ? isFirst ? shape.SplitPortalFirst : shape.SplitPortalSecond : shape.HasPortal)
                return Direction.None;

            if (room.Properties.Type == RoomType.Quicksand && game is TRVersion.Game.TombEngine or TRVersion.Game.TR1X or TRVersion.Game.TR2X or TRVersion.Game.TR3X)
                return Direction.None;

            return isTombEngine ? TombEngineSlide(shape.IsSplit ? shape.GetSplitPlane(corner is SectorEdge.XnZp or SectorEdge.XpZp, room.Position.Y) : shape.GetPlane(room.Position.Y))
                : ClassicSlide(game, room, shape, corner);
        }
    }

    // The engines take no tilt from a floor that is far above the height of the sector, so a slope can slide in its lower part only: an arrow is right when she slides anywhere on the triangle.
    private static Direction ClassicSlide(TRVersion.Game game, Room room, RoomSectorShape shape, SectorEdge corner)
    {
        var compiler = new LevelCompilerClassicTR(room.Level, "level.tr4", new CollectingProgressReporter());
        var ceiling = new RoomSectorShape(room.Sectors[X, Z], false, RoomConnectionType.NoPortal, room.Sectors[X, Z].IsAnyWall, SectorShapeRules.OfClassic(EngineSpec.Of(game).Sectors));
        var words = new List<ushort>();
        int lastFunction = -1;

        compiler.BuildFloorDataCollision(shape, ceiling.Max, false, words, ref lastFunction, room, new VectorInt2(X, Z), game);

        // The engines count heights downward.
        int sectorHeight = -LevelCompilerClassicTR.SectorHeightOf(shape, isCeiling: false);
        Direction[] slides = [.. s_places.Select(SlideAt).Where(static slide => slide != Direction.None).Distinct()];
        Assert.IsTrue(slides.Length <= 1, "A triangle has one tilt.");

        return slides.Length == 0 ? Direction.None : slides[0];

        Direction SlideAt(VectorInt2 place)
        {
            int x = corner is SectorEdge.XpZp or SectorEdge.XpZn ? 1024 - place.X : place.X;
            int z = corner is SectorEdge.XnZp or SectorEdge.XpZp ? 1024 - place.Y : place.Y;

            // Lara stands on the floor.
            (float acrossX, float acrossZ) = (x / 1024.0f, z / 1024.0f);
            float lara = -ClassicSurfaceReader.HeightAt(sectorHeight, words, false, acrossX, acrossZ, acrossX, acrossZ) * Click;
            (int tiltX, int tiltZ) = GetTiltType(words, sectorHeight, x, (int)MathF.Round(lara), z);

            return TestLaraSlide(tiltX, tiltZ);
        }
    }

    // GetTiltType of TR3 to TR5.
    private static (int X, int Z) GetTiltType(List<ushort> words, int floor, int x, int y, int z)
    {
        if (y + 512 < floor << 8 || words.Count == 0)
            return (0, 0);

        int type = words[0] & 0x1F;

        if (type == 2)
            return ((sbyte)(words[1] & 0xFF), (sbyte)(words[1] >> 8));

        (int t0, int t1, int t2, int t3) = (words[1] & 0xF, (words[1] >> 4) & 0xF, (words[1] >> 8) & 0xF, (words[1] >> 12) & 0xF);

        // SPLIT1, NOCOLF1T and NOCOLF1B are cut along X = -Z.
        if (type is 0x07 or 0x0B or 0x0C)
            return x > 0x400 - z ? (t3 - t2, t3 - t0) : (t0 - t1, t2 - t1);

        return x > z ? (t0 - t1, t3 - t0) : (t3 - t2, t2 - t1);
    }

    // TestLaraSlide of TR3 to TR5: an angle of a quarter turn is along X.
    private static Direction TestLaraSlide(int tiltX, int tiltZ)
    {
        if (Math.Abs(tiltX) <= 2 && Math.Abs(tiltZ) <= 2)
            return Direction.None;

        int angle = 0;

        if (tiltX > 2)
            angle = -0x4000;
        else if (tiltX < -2)
            angle = 0x4000;

        if (tiltZ > 2 && tiltZ > Math.Abs(tiltX))
            angle = -0x8000;
        else if (tiltZ < -2 && -tiltZ > Math.Abs(tiltX))
            angle = 0;

        return angle switch
        {
            0 => Direction.PositiveZ,
            0x4000 => Direction.PositiveX,
            -0x4000 => Direction.NegativeX,
            _ => Direction.NegativeZ
        };
    }

    // ConvertFakePlaneToPlane, IsSteepFloor and GetLegacySlideHeadingAngle of TombEngine.
    private static Direction TombEngineSlide(Vector3 plane)
    {
        (float x, float y, float z) = (plane.X, -1.0f, plane.Y);
        float length = MathF.Sqrt(((x * x) + (y * y)) + (z * z));
        (x, y, z) = (x / length, y / length, z / length);

        // The engine has angles of 16 bits.
        if (Math.Round(Math.Acos(-y) * 65536.0 / (2.0 * Math.PI)) < Math.Round(36.0 * 65536.0 / 360.0))
            return Direction.None;

        float scale = 1.0f / y;
        return TestLaraSlide((int)MathF.Round(x * scale, MidpointRounding.AwayFromZero) * 4, (int)MathF.Round(z * scale, MidpointRounding.AwayFromZero) * 4);
    }
}
