using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.LevelData.Texturing;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Texturing;

/// <summary>
/// The copy of the texturing of an area of one room onto another room: whole where the rooms have the same shape, with the faces that the target does not draw skipped.
/// </summary>
[TestClass]
public class RoomTextureCopyTests
{
    // A room of 8 by 6 sectors with two floor slopes and a pillar at (6, 3), its flip room in slot 1 (the same shape) and a flat room of the same size in slot 2.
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
}
