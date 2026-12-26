using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.LevelData.Texturing;
using TombLib.Tests.LevelData.Analysis;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Texturing;

/// <summary>
/// The faces that a texturing rule picks from the geometry of a room.
/// </summary>
[TestClass]
public class FaceSelectorTests
{
    // A room of 8 by 6 sectors: a gentle slope (one click per sector) at x 1-2, a steep slope (three clicks per sector) at x 3-4, the rest flat, and a pillar at (6, 3).
    private static Room BuildRoom()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        Room room = builder.AddRoom("Slopes", 8, 6, slot: 0)
            .FloorSlope(new RectangleInt2(1, 1, 2, 4), Direction.PositiveX, 256)
            .FloorSlope(new RectangleInt2(3, 1, 4, 4), Direction.PositiveX, 768)
            .Walls(new RectangleInt2(6, 3, 6, 3))
            .Room;

        builder.Build();

        return room;
    }

    [TestMethod]
    public void TheSlopeFilterTellsFlatFromGentleFromSteepFloors()
    {
        Room room = BuildRoom();
        RectangleInt2 row = new(1, 2, 5, 2);

        CollectionAssert.AreEqual(new[] { 5 }, Sectors(room, row, FaceSlope.Flat));
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, Sectors(room, row, FaceSlope.Sloped));
        CollectionAssert.AreEqual(new[] { 3, 4 }, Sectors(room, row, FaceSlope.Steep));
    }

    [TestMethod]
    public void WithoutASlopeFilterBothTrianglesOfEveryFloorAreTaken_ButNotTheFloorOfAWall()
    {
        Room room = BuildRoom();

        IReadOnlyList<SectorFaceIdentity> faces = FaceSelector.Select(room, new RectangleInt2(5, 3, 6, 3), new FaceRule(FaceSurfaces.Floor));

        CollectionAssert.AreEqual(
            new[] { new SectorFaceIdentity(5, 3, SectorFace.Floor), new SectorFaceIdentity(5, 3, SectorFace.Floor_Triangle2) },
            faces.ToArray(),
            "The pillar at (6, 3) is a wall and has no floor to texture.");
    }

    [TestMethod]
    public void WallFacesAreTakenOnlyWhereTheRoomDrawsThem_AndByTheirPartAndSide()
    {
        Room room = BuildRoom();
        RectangleInt2 all = room.LocalArea;

        IReadOnlyList<SectorFaceIdentity> walls = FaceSelector.Select(room, all, new FaceRule(FaceSurfaces.Wall));
        IReadOnlyList<SectorFaceIdentity> north = FaceSelector.Select(room, all, new FaceRule(FaceSurfaces.Wall, Sides: WallSides.PositiveZ));
        IReadOnlyList<SectorFaceIdentity> middles = FaceSelector.Select(room, all, new FaceRule(FaceSurfaces.Wall, Parts: WallParts.Middle));

        Assert.IsTrue(walls.Count > 0);
        Assert.IsTrue(walls.All(face => face.Face.IsWall() && room.IsFaceDefined(face.Position.X, face.Position.Y, face.Face)));
        Assert.IsTrue(north.Count > 0 && north.All(static face => face.Face.GetDirection() == Direction.PositiveZ));
        Assert.IsTrue(middles.Count > 0 && middles.All(static face => face.Face.IsMiddleWall()));
        Assert.IsTrue(walls.Count > north.Count && walls.Count > middles.Count);
        CollectionAssert.IsSubsetOf(north.ToList(), walls.ToList());
    }

    [TestMethod]
    public void TheOpeningFilterTellsTheWaterFromTheSolidHalfBesideIt()
    {
        Room deck = PoolFixture.Build(DiagonalSplit.XpZn).Deck;
        SectorFaceIdentity[] water = Edge(FaceOpening.Portal);
        SectorFaceIdentity[] ground = Edge(FaceOpening.Solid);

        Assert.AreEqual(1, water.Length);
        Assert.AreEqual(1, ground.Length);
        CollectionAssert.AreEquivalent(Edge(FaceOpening.Any), water.Concat(ground).ToArray());
        CollectionAssert.AreEqual(new[] { SectorFace.Floor }, water.Select(static face => face.Face).ToArray(), "The first face of a split along X = Z lies at the corner XnZp, where the pool is open.");

        SectorFaceIdentity[] Edge(FaceOpening opening)
            => [.. FaceSelector.Select(deck, new RectangleInt2(PoolFixture.Edge, PoolFixture.Edge, PoolFixture.Edge, PoolFixture.Edge), new FaceRule(FaceSurfaces.Floor, Opening: opening))];
    }

    [TestMethod]
    public void AnEdgeOfAPoolThatIsDrawnAsOneSquareCountsAsWater()
    {
        Room deck = PoolFixture.Build().Deck;
        RectangleInt2 edge = new(PoolFixture.Edge, PoolFixture.Edge, PoolFixture.Edge, PoolFixture.Edge);

        Assert.AreEqual(0, FaceSelector.Select(deck, edge, new FaceRule(FaceSurfaces.Floor, Opening: FaceOpening.Solid)).Count);
        Assert.AreEqual(2, FaceSelector.Select(deck, edge, new FaceRule(FaceSurfaces.Floor, Opening: FaceOpening.Portal)).Count);
    }

    [TestMethod]
    public void TheHalfFilterTakesTheTopOrTheFootOfATriangularStep_AndNothingOfALevelFloor()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        Room room = builder.AddRoom("Step", 5, 5).FloorCorners(2, 2, xnZp: 512, xpZp: 512, xpZn: 0, xnZn: 512, split: DiagonalSplit.XnZp).Room;
        builder.Build();

        CollectionAssert.AreEqual(new[] { new SectorFaceIdentity(2, 2, SectorFace.Floor) }, Half(FaceHalf.Higher));
        CollectionAssert.AreEqual(new[] { new SectorFaceIdentity(2, 2, SectorFace.Floor_Triangle2) }, Half(FaceHalf.Lower));

        SectorFaceIdentity[] Half(FaceHalf half)
            => [.. FaceSelector.Select(room, room.LocalArea, new FaceRule(FaceSurfaces.Floor, Half: half))];
    }

    private static int[] Sectors(Room room, RectangleInt2 area, FaceSlope slope)
    {
        return [.. FaceSelector.Select(room, area, new FaceRule(FaceSurfaces.Floor, slope))
            .Select(static face => face.Position.X)
            .Distinct()
            .Order()];
    }
}
