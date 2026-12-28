using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombLib.Data.Tests.LevelData.Analysis;

/// <summary>
/// The way that Lara slides on a floor, in every engine: down the steeper axis and along X when both are alike, with the rounding that the engine and the compiled level have. The expected answers are
/// tables written by hand and a small copy of what the engines do with a tilt.
/// </summary>
[TestClass]
public class SlideDirectionsTests
{
    private const int Click = Level.FullClickHeight;
    private const int X = 2;
    private const int Z = 2;
    private const int Steepest = 16;

    private static readonly DiagonalSplit[] s_splits = [DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn];

    public static IEnumerable<object[]> ClassicEngines
        => Engines(static rules => rules.SlideRule == Sector.SlopeCalculationMode.Legacy);

    public static IEnumerable<object[]> EnginesWithTriangles
        => Engines(static rules => rules.SlideRule == Sector.SlopeCalculationMode.Legacy && rules.HasTriangles);

    public static IEnumerable<object[]> EnginesWithOneSlope
        => Engines(static rules => !rules.HasTriangles);

    // The rises in clicks along X and Z, the direction in the classic engines and TRX, and the one in TombEngine, which rounds to whole sectors.
    [TestMethod]
    [DataRow(2, 2, Direction.None, Direction.None)]
    [DataRow(3, 0, Direction.NegativeX, Direction.NegativeX)]
    [DataRow(-3, 0, Direction.PositiveX, Direction.PositiveX)]
    [DataRow(0, 3, Direction.NegativeZ, Direction.NegativeZ)]
    [DataRow(0, -3, Direction.PositiveZ, Direction.PositiveZ)]
    [DataRow(3, 3, Direction.NegativeX, Direction.NegativeX)]
    [DataRow(-3, 3, Direction.PositiveX, Direction.PositiveX)]
    [DataRow(2, 3, Direction.NegativeZ, Direction.NegativeX)]
    [DataRow(1, 3, Direction.NegativeZ, Direction.NegativeZ)]
    [DataRow(4, 5, Direction.NegativeZ, Direction.NegativeX)]
    [DataRow(4, -5, Direction.PositiveZ, Direction.NegativeX)]
    [DataRow(5, 6, Direction.NegativeZ, Direction.NegativeX)]
    [DataRow(4, 6, Direction.NegativeZ, Direction.NegativeZ)]
    [DataRow(5, 4, Direction.NegativeX, Direction.NegativeX)]
    [DataRow(-7, 9, Direction.NegativeZ, Direction.PositiveX)]
    [DataRow(-7, 10, Direction.NegativeZ, Direction.NegativeZ)]
    public void AFlatSlopeSlidesAsTheTableSays(int riseX, int riseZ, Direction classic, Direction tombEngine)
    {
        foreach (EngineSpec engine in EngineSpec.All)
        {
            RoomBuilder room = CreateRoom(engine.Version);
            SetFloor(room, riseX, riseZ);

            Assert.AreEqual(engine.Sectors.SlideRule == Sector.SlopeCalculationMode.TombEngine ? tombEngine : classic, Slides(room)[0], engine.Name);
        }
    }

    [TestMethod]
    [DynamicData(nameof(ClassicEngines))]
    public void EveryPairOfTiltsOfAFlatSlope_IsWhatTheClassicEnginesDo(TRVersion.Game game)
    {
        RoomBuilder room = CreateRoom(game);

        foreach ((int riseX, int riseZ) in Tilts(Steepest))
        {
            SetFloor(room, riseX, riseZ);
            CollectionAssert.AreEqual(new[] { ClassicSlide(riseX, riseZ), Direction.None }, Slides(room), $"{riseX} {riseZ}");
        }
    }

    [TestMethod]
    [DataRow(Click, Steepest)]
    [DataRow(Click / 2, 24)]
    [DataRow(Click / 8, 72)]
    public void EveryPairOfTiltsOfAFlatSlope_IsWhatTombEngineDoes(int unit, int steepest)
    {
        RoomBuilder room = CreateRoom(TRVersion.Game.TombEngine);

        foreach ((int riseX, int riseZ) in Tilts(steepest))
        {
            room.FloorCorners(X, Z, xnZp: riseZ * unit, xpZp: (riseX + riseZ) * unit, xpZn: riseX * unit, xnZn: 0);
            CollectionAssert.AreEqual(new[] { TombEngineSlide(riseX * unit, riseZ * unit), Direction.None }, Slides(room), $"{riseX * unit} {riseZ * unit}");
        }
    }

    // One triangle has every tilt while the other one is flat, and the other way round. The corners of a triangle go up to 15 clicks over the lowest one in the classic floor data.
    [TestMethod]
    [DynamicData(nameof(EnginesWithTriangles))]
    [DataRow(TRVersion.Game.TombEngine)]
    public void EachTriangleOfAFoldedFloorSlidesByItsOwnTilt(TRVersion.Game game)
    {
        RoomBuilder room = CreateRoom(game);
        int seen = 0;

        foreach ((int riseX, int riseZ) in Tilts(7))
        {
            foreach (SectorEdge corner in new[] { SectorEdge.XnZp, SectorEdge.XpZp, SectorEdge.XpZn, SectorEdge.XnZn })
            {
                SectorSurface floor = Folded(corner, riseX, riseZ, out Direction otherSlide, game);
                room.Room.Sectors[X, Z].Floor = floor;

                if (floor.IsQuad)
                    continue;

                SurfaceTriangles drawn = SurfaceTriangles.Of(room.Room, X, Z, floor: true)!;
                int index = drawn.First.Corner == corner ? 0 : 1;
                Direction[] slides = Slides(room);

                Assert.AreEqual(corner, (index == 0 ? drawn.First : drawn.Second).Corner, "The fold is along the diagonal that the test wants.");
                Assert.AreEqual(Slide(game, riseX, riseZ), slides[index], $"{corner}: {riseX} {riseZ}");
                Assert.AreEqual(otherSlide, slides[1 - index], $"beside {corner}: {riseX} {riseZ}");
                seen++;
            }
        }

        Assert.IsTrue(seen > 700, $"{seen}");
    }

    // TR1 and TR2 write one slope for the whole floor, which they take from the corners beside the one of the lower X and Z.
    [TestMethod]
    [DynamicData(nameof(EnginesWithOneSlope))]
    public void AFoldedFloorSlidesOneWayWhereTheEngineHasOneSlope(TRVersion.Game game)
    {
        RoomBuilder room = CreateRoom(game);

        room.FloorCorners(X, Z, xnZp: 0, xpZp: 5 * Click, xpZn: 0, xnZn: 0);
        CollectionAssert.AreEqual(new[] { Direction.None, Direction.None }, Slides(room), "A raised corner of the higher X and Z is not in the slope.");

        room.FloorCorners(X, Z, xnZp: 0, xpZp: 0, xpZn: 0, xnZn: 5 * Click);
        CollectionAssert.AreEqual(new[] { Direction.PositiveX, Direction.PositiveX }, Slides(room), "A raised corner of the lower X and Z tilts the whole floor.");

        room.FloorCorners(X, Z, xnZp: 5 * Click, xpZp: 0, xpZn: 0, xnZn: 0);
        CollectionAssert.AreEqual(new[] { Direction.NegativeZ, Direction.NegativeZ }, Slides(room), "The whole floor falls toward the lower Z.");
    }

    [TestMethod]
    [DynamicData(nameof(EnginesWithTriangles))]
    public void AStepHalfThatIsDrawnFlatSlidesWhereTheEngineHasOneStep(TRVersion.Game game)
    {
        foreach (DiagonalSplit split in s_splits)
        {
            (Direction[] classic, int main) = SlopedAlongTheDiagonal(game, split);
            (Direction[] exact, _) = SlopedAlongTheDiagonal(TRVersion.Game.TombEngine, split);

            Assert.AreNotEqual(Direction.None, classic[main], $"{split}");
            Assert.AreNotEqual(Direction.None, classic[1 - main], $"{split}: the level file has one step for both ends of the diagonal, so the half that is drawn flat tilts.");
            Assert.AreEqual(classic[main], exact[main], $"{split}");
            Assert.AreEqual(Direction.None, exact[1 - main], $"{split}: TombEngine has both halves as they are drawn.");
        }

        static (Direction[], int Main) SlopedAlongTheDiagonal(TRVersion.Game game, DiagonalSplit split)
        {
            RoomBuilder room = CreateRoom(game);
            (SectorEdge atLowXEnd, _) = split.GetDiagonalCorners();
            var floor = new SectorSurface { DiagonalSplit = split };
            floor.SetHeight(split.GetMainCorner(), 0);
            floor.SetHeight(atLowXEnd, 4 * Click);
            room.Room.Sectors[X, Z].Floor = floor;

            return (Slides(room), floor.HalfOf(SectorFace.Floor) == SurfaceHalf.Main ? 0 : 1);
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR1X)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void ADetachedStepHalfThatTiltsSlidesOnItsOwnFace(TRVersion.Game game)
    {
        // The step half falls four clicks along the diagonal at both ends alike, so every engine with triangles holds it exactly; the main half is flat.
        foreach (DiagonalSplit split in s_splits)
        {
            RoomBuilder room = CreateRoom(game);
            var floor = new SectorSurface { DiagonalSplit = split };
            floor.SetHeight(split.GetApex(), -4 * Click);
            floor.SetStepDiagonal(-Click, -Click);
            room.Room.Sectors[X, Z].Floor = floor;

            Direction[] slides = Slides(room);
            int step = floor.HalfOf(SectorFace.Floor) == SurfaceHalf.Step ? 0 : 1;

            // The way down is toward the apex, and along X because both tilts are three clicks.
            Direction down = split.GetApex() is SectorEdge.XnZp or SectorEdge.XnZn ? Direction.NegativeX : Direction.PositiveX;
            Assert.AreEqual(down, slides[step], $"{split}");
            Assert.AreEqual(Direction.None, slides[1 - step], $"{split}: the main half is flat.");
        }
    }

    // The level file has each corner in whole clicks, so a rise of three clicks begins half a click above two.
    [TestMethod]
    [DataRow(0, 640, Direction.None)]
    [DataRow(0, 641, Direction.NegativeX)]
    [DataRow(-120, 512, Direction.None)]
    [DataRow(-130, 512, Direction.NegativeX)]
    [DataRow(100, 800, Direction.NegativeX)]
    [DataRow(120, 630, Direction.None)]
    public void AHeightBetweenTwoClicksCountsAsTheCompiledLevelHasIt(int low, int high, Direction expected)
    {
        foreach (object[] engine in ClassicEngines)
        {
            RoomBuilder room = CreateRoom((TRVersion.Game)engine[0]);
            room.FloorCorners(X, Z, xnZp: low, xpZp: high, xpZn: high, xnZn: low);

            Assert.AreEqual(expected, Slides(room)[0], $"{engine[0]}");
        }
    }

    // The floor data has 4 bits for a corner of a triangle: what is more than 15 clicks over the lowest corner counts as 15, so that the two tilts are alike.
    [TestMethod]
    [DynamicData(nameof(EnginesWithTriangles))]
    public void ACornerOfATriangleCountsUpTo15Clicks(TRVersion.Game game)
    {
        Assert.AreEqual(Direction.NegativeZ, SlideAtTheLowCorner(game, 14, 15));
        Assert.AreEqual(Direction.NegativeX, SlideAtTheLowCorner(game, 15, 16));
        Assert.AreEqual(Direction.NegativeX, SlideAtTheLowCorner(game, 16, 20));

        // A flat slope has a signed byte for each tilt.
        RoomBuilder room = CreateRoom(game);
        SetFloor(room, 16, 20);
        Assert.AreEqual(Direction.NegativeZ, Slides(room)[0]);

        static Direction SlideAtTheLowCorner(TRVersion.Game game, int riseX, int riseZ)
        {
            RoomBuilder room = CreateRoom(game);
            var floor = new SectorSurface { XpZn = riseX * Click, XnZp = riseZ * Click };
            floor.SplitDirectionIsXEqualsZ = false;
            room.Room.Sectors[X, Z].Floor = floor;

            // Without a diagonal along X = Z, the second face is the triangle at the corner of the lower X and Z.
            return Slides(room)[1];
        }
    }

    [TestMethod]
    public void QuicksandHoldsLaraInTrxAndTombEngine()
    {
        foreach (EngineSpec engine in EngineSpec.All)
        {
            RoomBuilder room = CreateRoom(engine.Version);
            SetFloor(room, 5, 0);
            room.Room.Properties.Type = RoomType.Quicksand;

            bool isHeld = engine.Version is TRVersion.Game.TR1X or TRVersion.Game.TR2X or TRVersion.Game.TR3X or TRVersion.Game.TombEngine;
            Assert.AreEqual(isHeld ? Direction.None : Direction.NegativeX, Slides(room)[0], engine.Name);
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR2)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR3X)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void TheGhostBlockIsWhatSheSlidesOn(TRVersion.Game game)
    {
        RoomBuilder room = CreateRoom(game);
        room.GhostBlock(X, Z, new SectorSurface { XnZp = 4 * Click, XpZp = 4 * Click }, default);

        Assert.AreEqual(Direction.NegativeZ, Slides(room)[0], "The drawn floor is flat, and the ghost block tilts.");

        SetFloor(room, 0, -4);
        Assert.AreEqual(Direction.None, Slides(room)[0], "The ghost block makes the drawn slope flat.");
    }

    [TestMethod]
    public void AWallAndAnOpenPortalHaveNoSlide()
    {
        foreach (EngineSpec engine in EngineSpec.All)
        {
            var builder = new LevelBuilder(engine.Version);
            RoomBuilder above = builder.AddRoom("Above", 6, 6);
            RoomBuilder below = builder.AddRoom("Below", 6, 6, new VectorInt3(0, -Room.DefaultHeight, 0));
            PortalInstance portal = above.Portal(new RectangleInt2(X, Z, X, Z), PortalDirection.Floor, below.Room, PortalOpacity.TraversableFaces);
            SetFloor(above, 0, 0);
            builder.Build();

            CollectionAssert.AreEqual(new[] { Direction.None, Direction.None }, Slides(above), $"{engine.Name}: open");

            // A solid portal can be sloped by the ghost block only: its floor has to meet the ceiling below.
            portal.Opacity = PortalOpacity.SolidFaces;
            above.GhostBlock(X, Z, new SectorSurface { XpZp = 4 * Click, XpZn = 4 * Click }, default);
            Assert.AreEqual(Direction.NegativeX, Slides(above)[0], $"{engine.Name}: solid");

            above.FloorCorners(1, 1, xnZp: 0, xpZp: 5 * Click, xpZn: 5 * Click, xnZn: 0);
            above.Walls(new RectangleInt2(1, 1, 1, 1));
            CollectionAssert.AreEqual(new[] { Direction.None, Direction.None }, SlideDirections.OfFloor(above.Room, new VectorInt2(1, 1)), $"{engine.Name}: wall");
        }
    }

    // Why the 3D view renews the rooms beyond the portals of a room together with it.
    [TestMethod]
    public void AGhostBlockInTheRoomBelowClosesASlopedPortal()
    {
        foreach (EngineSpec engine in EngineSpec.All)
        {
            var builder = new LevelBuilder(engine.Version);
            RoomBuilder above = builder.AddRoom("Above", 6, 6);
            RoomBuilder below = builder.AddRoom("Below", 6, 6, new VectorInt3(0, -Room.DefaultHeight, 0));
            above.Portal(new RectangleInt2(X, Z, X, Z), PortalDirection.Floor, below.Room, PortalOpacity.TraversableFaces);
            SetFloor(above, 4, 0);
            below.CeilingCorners(X, Z, xnZp: Room.DefaultHeight, xpZp: Room.DefaultHeight + (4 * Click), xpZn: Room.DefaultHeight + (4 * Click), xnZn: Room.DefaultHeight);
            builder.Build();

            Assert.AreEqual(Direction.None, Slides(above)[0], $"{engine.Name}: open");

            var lowered = new SectorSurface();
            lowered.SetHeight(-Click);
            below.GhostBlock(X, Z, default, lowered);
            Assert.AreEqual(Direction.NegativeX, Slides(above)[0], $"{engine.Name}: closed");
        }
    }

    [TestMethod]
    [DynamicData(nameof(ClassicEngines))]
    [DataRow(TRVersion.Game.TombEngine)]
    public void InFrontOfADiagonalWallOnlyTheOpenHalfSlides(TRVersion.Game game)
    {
        foreach (DiagonalSplit split in s_splits)
        {
            RoomBuilder room = CreateRoom(game);
            var floor = new SectorSurface { DiagonalSplit = split };
            floor.SetHeight(split.GetApex(), -4 * Click);
            floor.SetStepDiagonal(0, 0);
            room.Room.Sectors[X, Z].Floor = floor;
            room.DiagonalWall(X, Z, split);

            Direction[] slides = Slides(room);
            int step = floor.HalfOf(SectorFace.Floor) == SurfaceHalf.Step ? 0 : 1;

            Assert.AreNotEqual(Direction.None, slides[step], $"{split}");
            Assert.AreEqual(Direction.None, slides[1 - step], $"{split}: the wall");
        }
    }

    [TestMethod]
    [DynamicData(nameof(EnginesWithTriangles))]
    public void ASecondTriangleMoreThanTwoClicksOverTheHeightOfTheSectorIsFlatForLara(TRVersion.Game game)
    {
        // The step half of this split is the triangle with an offset; the main half gives the sector its height.
        Assert.AreEqual(Direction.None, SlideOfRaisedStep(game, 6));
        Assert.AreEqual(Direction.PositiveX, SlideOfRaisedStep(game, 5), "The lowest corner is one click above the main half.");
        Assert.AreEqual(Direction.PositiveX, SlideOfRaisedStep(TRVersion.Game.TombEngine, 6), "TombEngine has no such limit.");

        static Direction SlideOfRaisedStep(TRVersion.Game game, int rise)
        {
            RoomBuilder room = CreateRoom(game);
            var floor = new SectorSurface { DiagonalSplit = DiagonalSplit.XnZn };
            floor.SetHeight(SectorEdge.XpZp, (rise - 4) * Click);
            floor.SetStepDiagonal(rise * Click, rise * Click);
            room.Room.Sectors[X, Z].Floor = floor;

            return Slides(room)[0];
        }
    }

    private static Direction[] Slides(RoomBuilder room)
        => SlideDirections.OfFloor(room.Room, new VectorInt2(X, Z));

    private static RoomBuilder CreateRoom(TRVersion.Game game)
        => new LevelBuilder(game).AddRoom("Room", 6, 6);

    private static void SetFloor(RoomBuilder room, int riseX, int riseZ)
        => room.FloorCorners(X, Z, xnZp: riseZ * Click, xpZp: (riseX + riseZ) * Click, xpZn: riseX * Click, xnZn: 0);

    // A floor whose triangle at a corner has two tilts. The other triangle is flat along Z at one side and has the rest; its own slide is worked out from its corners.
    private static SectorSurface Folded(SectorEdge corner, int riseX, int riseZ, out Direction otherSlide, TRVersion.Game game)
    {
        // The corners of the triangle, from its own corner at 0.
        bool isAtHighX = corner is SectorEdge.XpZp or SectorEdge.XpZn;
        bool isAtHighZ = corner is SectorEdge.XnZp or SectorEdge.XpZp;
        int besideAlongX = isAtHighX ? -riseX : riseX;
        int besideAlongZ = isAtHighZ ? -riseZ : riseZ;
        int across = Math.Min(besideAlongX, besideAlongZ);
        var floor = new SectorSurface();

        SectorEdge atOtherX = Corner(!isAtHighX, isAtHighZ);
        SectorEdge atOtherZ = Corner(isAtHighX, !isAtHighZ);
        floor.SetHeight(atOtherX, besideAlongX * Click);
        floor.SetHeight(atOtherZ, besideAlongZ * Click);
        floor.SetHeight(Corner(!isAtHighX, !isAtHighZ), across * Click);

        // The triangles meet along the line between the two neighbors of the corner.
        floor.SplitDirectionIsXEqualsZ = corner is SectorEdge.XnZp or SectorEdge.XpZn;

        int otherRiseX = isAtHighX ? besideAlongZ - across : across - besideAlongZ;
        int otherRiseZ = isAtHighZ ? besideAlongX - across : across - besideAlongX;
        otherSlide = Slide(game, otherRiseX, otherRiseZ);

        return floor;

        static SectorEdge Corner(bool highX, bool highZ)
            => highX ? highZ ? SectorEdge.XpZp : SectorEdge.XpZn : highZ ? SectorEdge.XnZp : SectorEdge.XnZn;
    }

    private static Direction Slide(TRVersion.Game game, int riseX, int riseZ)
        => game == TRVersion.Game.TombEngine ? TombEngineSlide(riseX * Click, riseZ * Click) : ClassicSlide(riseX, riseZ);

    // TestLaraSlide of TR3 to TR5 and Lara_Col_TestSlide of TRX, with the tilts of the floor data.
    private static Direction ClassicSlide(int tiltX, int tiltZ)
    {
        if (Math.Abs(tiltX) <= 2 && Math.Abs(tiltZ) <= 2)
            return Direction.None;

        Direction direction = Direction.PositiveZ;

        if (tiltX > 2)
            direction = Direction.NegativeX;
        else if (tiltX < -2)
            direction = Direction.PositiveX;

        if (tiltZ > 2 && tiltZ > Math.Abs(tiltX))
            direction = Direction.NegativeZ;
        else if (tiltZ < -2 && -tiltZ > Math.Abs(tiltX))
            direction = Direction.PositiveZ;

        return direction;
    }

    // ConvertFakePlaneToPlane, GetSurfaceSlopeAngle, GetSurfaceTilt and GetLegacySlideHeadingAngle of TombEngine, with single precision as there. The level file has the slopes of a plane through three
    // corners, which can differ from the exact numbers in the last digit, so a tilt of one and a half sectors is rounded to one sector or to two.
    private static Direction TombEngineSlide(int riseX, int riseZ)
    {
        Vector3 inFile = Plane.CreateFromVertices(Vector3.Zero, new Vector3(1024, -riseX, 0), new Vector3(0, -riseZ, 1024)).Normal;
        inFile = new Vector3(-inFile.X, 0.0f, -inFile.Z) / inFile.Y;

        (float x, float y, float z) = (inFile.X, -1.0f, inFile.Z);
        float length = MathF.Sqrt(((x * x) + (y * y)) + (z * z));
        (x, y, z) = (x / length, y / length, z / length);

        if (Math.Round(Math.Acos(-y) * 65536.0 / (2.0 * Math.PI)) < Math.Round(36.0 * 65536.0 / 360.0))
            return Direction.None;

        float scale = 1.0f / y;
        int tiltX = (int)MathF.Round(x * scale, MidpointRounding.AwayFromZero) * 4;
        int tiltZ = (int)MathF.Round(z * scale, MidpointRounding.AwayFromZero) * 4;

        return ClassicSlide(tiltX, tiltZ);
    }

    private static IEnumerable<(int RiseX, int RiseZ)> Tilts(int steepest)
    {
        for (int riseX = -steepest; riseX <= steepest; riseX++)
        {
            for (int riseZ = -steepest; riseZ <= steepest; riseZ++)
                yield return (riseX, riseZ);
        }
    }

    private static IEnumerable<object[]> Engines(Func<SectorRules, bool> filter)
        => EngineSpec.All.Where(engine => filter(engine.Sectors)).Select(static engine => new object[] { engine.Version });
}
