using System.Numerics;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombLib.Data.Tests.LevelData;

/// <summary>
/// Rooms that are turned or mirrored together keep their places to each other, so that their portals still meet, wherever on the map they are.
/// </summary>
[TestClass]
public class TurnedRoomPlacesTests
{
    private static readonly VectorInt2 s_farAway = new(100, 100);

    [TestMethod]
    [DataRow(false, 1)]
    [DataRow(false, 2)]
    [DataRow(false, 3)]
    [DataRow(true, 0)]
    [DataRow(true, 1)]
    [DataRow(true, 2)]
    [DataRow(true, 3)]
    public void TheRooms_KeepTheirPlacesToEachOther_AlsoBesideTheOriginOfTheMap(bool isMirrored, int quarterTurns)
    {
        var transformation = new RectTransformation { MirrorX = isMirrored, QuadrantRotation = quarterTurns };
        VectorInt2[] expected = Turn(s_farAway, transformation);

        for (int x = -14; x <= 3; x++)
        {
            for (int z = -14; z <= 3; z++)
                CollectionAssert.AreEqual(expected, Turn(new VectorInt2(x, z), transformation), $"{x}, {z}");
        }
    }

    // Turns a hall, the room at its east end and the room in its floor, and gets their places from the hall.
    private static VectorInt2[] Turn(VectorInt2 place, RectTransformation transformation)
    {
        var level = new Level();
        Room hall = Add(9, 12, place, 0);
        Room beside = Add(6, 7, place + new VectorInt2(7, 3), 0);
        Room below = Add(8, 5, place + new VectorInt2(-1, 5), -Room.DefaultHeight);

        hall.AddObject(level, new PortalInstance(new RectangleInt2(8, 4, 8, 7), PortalDirection.WallPositiveX, beside));
        hall.AddObject(level, new PortalInstance(new RectangleInt2(2, 6, 4, 8), PortalDirection.Floor, below));

        IReadOnlyList<Room> turned = level.TransformRooms([hall, beside, below], transformation);

        foreach (PortalInstance portal in turned.SelectMany(static room => room.Portals))
        {
            PortalInstance? opposite = portal.FindOppositePortal(portal.Room);

            Assert.IsNotNull(opposite, $"{place}: {portal}");
            Assert.AreSame(portal, opposite.FindOppositePortal(opposite.Room), $"{place}: {portal}");
        }

        Assert.AreEqual(4, turned.Sum(static room => room.Portals.Count()));
        CollectionAssert.AreEqual(new[] { 0, 0, -Room.DefaultHeight }, turned.Select(static room => room.Position.Y).ToArray());

        return [.. turned.Select(room => room.SectorPos - turned[0].SectorPos)];

        Room Add(int width, int length, VectorInt2 sector, int height)
        {
            var room = new Room(level, width, length, Vector3.One) { Position = new VectorInt3(sector.X, height, sector.Y) };

            level.AssignRoomToFree(room);

            return room;
        }
    }
}
