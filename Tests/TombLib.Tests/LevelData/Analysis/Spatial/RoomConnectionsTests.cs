using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Spatial;

namespace TombLib.Tests.LevelData.Analysis.Spatial;

/// <summary>Two rooms connect through their own portals or through a chain of rooms, and a portal with solid faces is no way through.</summary>
[TestClass]
public class RoomConnectionsTests
{
    [TestMethod]
    public void RoomsConnectDirectly_AndThroughAChain()
    {
        (Room first, Room second, Room third, Room island) = Rooms(PortalOpacity.None);

        RoomConnection direct = RoomConnections.Find(first, second);
        RoomConnection chain = RoomConnections.Find(first, third);

        Assert.AreEqual(2, direct.Direct.Count, "The portal of each side.");
        Assert.AreEqual(1, direct.Route?.Count);
        Assert.AreEqual(0, chain.Direct.Count);
        CollectionAssert.AreEqual(new[] { first, second }, chain.Route?.Select(hop => hop.From).ToArray());
        CollectionAssert.AreEqual(new[] { second, third }, chain.Route?.Select(hop => hop.To).ToArray());
        Assert.IsNull(RoomConnections.Find(first, island).Route);
        Assert.IsNull(RoomConnections.Find(first, island).SolidRoute);
    }

    [TestMethod]
    public void APortalWithSolidFacesIsNoRoute_ButIsReportedAsTheSolidRoute()
    {
        (Room first, Room second, _, _) = Rooms(PortalOpacity.SolidFaces);

        RoomConnection connection = RoomConnections.Find(first, second);

        Assert.IsNull(connection.Route);
        Assert.AreEqual(1, connection.SolidRoute?.Count);
        Assert.IsFalse(connection.Direct[0].IsTraversable, "The portal of the first room has solid faces.");
    }

    private static (Room First, Room Second, Room Third, Room Island) Rooms(PortalOpacity firstPortal)
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder first = builder.AddRoom("First", 6, 5);
        RoomBuilder second = builder.AddRoom("Second", 6, 5, new VectorInt3(4, 0, 0));
        RoomBuilder third = builder.AddRoom("Third", 6, 5, new VectorInt3(8, 0, 0));
        RoomBuilder island = builder.AddRoom("Island", 4, 4, new VectorInt3(30, 0, 30));

        first.Portal(new RectangleInt2(5, 1, 5, 3), PortalDirection.WallPositiveX, second.Room, firstPortal);
        second.Portal(new RectangleInt2(5, 1, 5, 3), PortalDirection.WallPositiveX, third.Room);
        builder.Build();

        return (first.Room, second.Room, third.Room, island.Room);
    }
}
