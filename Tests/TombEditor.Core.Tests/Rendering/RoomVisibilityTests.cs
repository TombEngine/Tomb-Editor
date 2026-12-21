using System.Numerics;
using TombEditor.Rendering;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Rendering;

[TestClass]
public sealed class RoomVisibilityTests
{
    [TestMethod]
    public void CyclicPortalsRespectShortestDepthAndRefreshBothEndsAfterRemoval()
    {
        var level = Level.CreateSimpleLevel();
        var a = AddRoom(level, 0, 0, 0);
        var b = AddRoom(level, 1, 8, 0);
        var c = AddRoom(level, 2, 0, 8);
        var d = AddRoom(level, 3, 8, 8);
        var east = new RectangleInt2(9, 1, 9, 8);
        var south = new RectangleInt2(1, 9, 8, 9);
        var ab = new PortalInstance(east, PortalDirection.WallPositiveX, b);
        a.AddObject(level, ab);
        a.AddObject(level, new PortalInstance(south, PortalDirection.WallPositiveZ, c));
        b.AddObject(level, new PortalInstance(south, PortalDirection.WallPositiveZ, d));
        c.AddObject(level, new PortalInstance(east, PortalDirection.WallPositiveX, d));

        var visibility = new RoomVisibility();
        List<Room> Rooms(Room start, int depth) => visibility.Collect(level, start, false, true, depth, Vector3.Zero);

        CollectionAssert.AreEquivalent(new[] { a, b, c }, Rooms(a, 1));
        CollectionAssert.AreEquivalent(new[] { a, b, c, d }, Rooms(a, 2));
        CollectionAssert.AreEquivalent(new[] { a, b, c, d }, Rooms(a, 20));

        a.RemoveObject(level, ab);
        visibility.InvalidatePortals();
        CollectionAssert.AreEquivalent(new[] { a, c }, Rooms(a, 1));
        CollectionAssert.AreEquivalent(new[] { b, d }, Rooms(b, 1));
    }

    [TestMethod]
    public void ShowAllIncludesOnlyOneVersionOfEachRoom()
    {
        var level = Level.CreateSimpleLevel();
        var original = AddRoom(level, 0, 0, 0);
        var alternate = AddRoom(level, 1, 0, 0);
        var other = AddRoom(level, 2, 8, 0);
        original.AlternateRoom = alternate;
        alternate.AlternateBaseRoom = original;
        var visibility = new RoomVisibility();

        CollectionAssert.AreEquivalent(new[] { original, other }, visibility.Collect(level, original, true, true, 1, Vector3.Zero));
        CollectionAssert.AreEquivalent(new[] { alternate, other }, visibility.Collect(level, alternate, true, true, 1, Vector3.Zero));
    }

    [TestMethod]
    public void ChangingViewReusesStorageWithoutDroppingRoomsFromTheTraversal()
    {
        var level = Level.CreateSimpleLevel();
        var near = AddRoom(level, 0, -5, 1);
        var far = AddRoom(level, 1, -5, 12);
        var visibility = new RoomVisibility();
        visibility.Collect(level, near, true, false, 0, Vector3.Zero);
        var projection = Matrix4x4.CreatePerspectiveFieldOfViewLeftHanded(1.0f, 1.0f, 1.0f, 50000.0f);
        var camera = new Vector3(0, 0, 11500);
        var moved = Matrix4x4.CreateTranslation(-camera) * projection;

        CollectionAssert.AreEqual(new[] { far }, visibility.CullAndSort(moved, camera).ToArray());
        CollectionAssert.AreEqual(new[] { far, near }, visibility.CullAndSort(projection, Vector3.Zero).ToArray());

        long before = GC.GetAllocatedBytesForCurrentThread();

        for (int i = 0; i < 100; i++)
        {
            visibility.CullAndSort(moved, camera);
            visibility.CullAndSort(projection, Vector3.Zero);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.AreEqual(0L, allocated);
    }

    [TestMethod]
    public void MovedRoomsAreCulledAndRemainingRoomsStayInBackToFrontOrder()
    {
        var level = Level.CreateSimpleLevel();
        var near = AddRoom(level, 0, -5, 1);
        var far = AddRoom(level, 1, -5, 12);
        var visibility = new RoomVisibility();
        var projection = Matrix4x4.CreatePerspectiveFieldOfViewLeftHanded(1.0f, 1.0f, 1.0f, 50000.0f);

        Room[] Visible()
        {
            visibility.Collect(level, near, true, false, 0, Vector3.Zero);
            return visibility.CullAndSort(projection, Vector3.Zero).ToArray();
        }

        CollectionAssert.AreEqual(new[] { far, near }, Visible());
        far.Position = new VectorInt3(-5, 0, -20);
        visibility.Invalidate(far);
        CollectionAssert.AreEqual(new[] { near }, Visible());
    }

    private static Room AddRoom(Level level, int index, int x, int z)
    {
        var room = new Room(level, 10, 10, Vector3.One) { Position = new VectorInt3(x, 0, z) };
        level.Rooms[index] = room;
        return room;
    }
}
