using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.LevelData.Texturing;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Texturing;

/// <summary>
/// The faces that a texturing rule picks from the geometry of a room, and the copy of the texturing of one room onto another.
/// </summary>
[TestClass]
public class FaceSelectorTests
{
    // A room of 8 by 6 sectors: a gentle slope (one click per sector) at x 1-2, a steep slope (three clicks per sector) at x 3-4, the rest flat, and a pillar at (6, 3);
    // with its flip room in slot 1 and a flat room of the same size in slot 2.
    private static (Room Room, Room Flipped, Room Flat) BuildRooms()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        Room room = builder.AddRoom("Slopes", 8, 6, slot: 0)
            .FloorSlope(new RectangleInt2(1, 1, 2, 4), Direction.PositiveX, 256)
            .FloorSlope(new RectangleInt2(3, 1, 4, 4), Direction.PositiveX, 768)
            .Walls(new RectangleInt2(6, 3, 6, 3))
            .Room;
        Room flipped = builder.AddFlipRoom(room, group: 0, slot: 1).Room;
        Room flat = builder.AddRoom("Flat", 8, 6, new VectorInt3(20, 0, 0), slot: 2).Room;

        builder.Build();

        return (room, flipped, flat);
    }

    [TestMethod]
    public void TheSlopeFilterTellsFlatFromGentleFromSteepFloors()
    {
        (Room room, _, _) = BuildRooms();
        RectangleInt2 row = new(1, 2, 5, 2);

        CollectionAssert.AreEqual(new[] { 5 }, Sectors(room, row, FaceSlope.Flat));
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, Sectors(room, row, FaceSlope.Sloped));
        CollectionAssert.AreEqual(new[] { 3, 4 }, Sectors(room, row, FaceSlope.Steep));
    }

    [TestMethod]
    public void WithoutASlopeFilterBothTrianglesOfEveryFloorAreTaken_ButNotTheFloorOfAWall()
    {
        (Room room, _, _) = BuildRooms();

        IReadOnlyList<SectorFaceIdentity> faces = FaceSelector.Select(room, new RectangleInt2(5, 3, 6, 3), new FaceRule(FaceSurfaces.Floor));

        CollectionAssert.AreEqual(
            new[] { new SectorFaceIdentity(5, 3, SectorFace.Floor), new SectorFaceIdentity(5, 3, SectorFace.Floor_Triangle2) },
            faces.ToArray(),
            "The pillar at (6, 3) is a wall and has no floor to texture.");
    }

    [TestMethod]
    public void WallFacesAreTakenOnlyWhereTheRoomDrawsThem_AndByTheirPartAndSide()
    {
        (Room room, _, _) = BuildRooms();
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
    public void ACopyOntoTheFlipRoomTakesTheTexturingWhole_AndAShorterRoomSkipsWhatItDoesNotDraw()
    {
        (Room room, Room flipped, Room flat) = BuildRooms();
        TextureArea texture = new() { Texture = TextureInvisible.Instance, TexCoord0 = new(0, 64), TexCoord2 = new(64, 0), TexCoord3 = new(64, 64) };

        foreach (SectorFaceIdentity face in FaceSelector.Select(room, room.LocalArea, new FaceRule(FaceSurfaces.All)))
            room.Sectors[face.Position.X, face.Position.Y].SetFaceTexture(face.Face, texture);

        RoomTextureCopyPlan whole = RoomTextureCopy.Plan(room, room.LocalArea, flipped, VectorInt2.Zero);
        RoomTextureCopyPlan partial = RoomTextureCopy.Plan(room, room.LocalArea, flat, VectorInt2.Zero);

        Assert.AreEqual(0, whole.Skipped);
        Assert.IsTrue(partial.Skipped > 0, "The flat room has no walls where the slopes and the pillar are.");
        Assert.IsTrue(whole.Writes.All(write => write.Texture == texture));

        RoomTextureCopy.Apply(flat, partial);

        Assert.AreEqual(texture, flat.Sectors[5, 3].GetFaceTexture(SectorFace.Floor));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => RoomTextureCopy.Plan(room, new RectangleInt2(0, 0, 3, 3), flat, new VectorInt2(6, 0)));
    }

    private static int[] Sectors(Room room, RectangleInt2 area, FaceSlope slope)
    {
        return [.. FaceSelector.Select(room, area, new FaceRule(FaceSurfaces.Floor, slope))
            .Select(static face => face.Position.X)
            .Distinct()
            .Order()];
    }
}
