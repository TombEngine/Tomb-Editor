using System.Numerics;
using System.Runtime.CompilerServices;
using TombEditor.Rendering;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Lighting.Objects;

namespace TombEditor.Tests.Rendering;

/// <summary>The lights that the 3D view remembers for the objects of each room, while the lights and the portals of the rooms change.</summary>
[TestClass]
public sealed class GameLightCollectorTests
{
    private readonly Level _level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
    private readonly GameLightCollector _lights = new();

    [TestMethod]
    public void TheLightsStayTheSameInstance_WhileNothingChanges()
    {
        (Room room, Room next) = CreateRooms();

        AddPortal(room, next);

        RoomGameLights found = Frame(room);
        Assert.AreSame(found, Frame(room));

        // The number of the geometry changes, but not the portals.
        room.BuildGeometry();
        Assert.AreSame(found, Frame(room));

        room.AddObject(_level, new CameraInstance());
        Assert.AreSame(found, Frame(room));
    }

    [TestMethod]
    public void EachChangeOfALight_IsSeenInTheNextFrame_AlsoBehindAPortal()
    {
        (Room room, Room next) = CreateRooms();

        AddPortal(room, next);

        LightInstance light = next.Objects.OfType<LightInstance>().Single();
        var other = new LightInstance(LightType.Point);

        AssertChanges(room, () => light.Position += Vector3.UnitX);
        AssertChanges(room, () => light.Intensity *= 2.0f);
        AssertChanges(room, () => next.Position += new VectorInt3(0, 256, 0));
        AssertChanges(room, () => next.AddObject(_level, other));
        AssertChanges(room, () => next.RemoveObject(_level, light));
        AssertChanges(room, () => other.Enabled = false);
        AssertChanges(room, () => room.Properties.AmbientLight *= 0.5f);
        Assert.AreEqual(0, Frame(room).Lights.Count(static known => known.IsOfNeighbor));
    }

    [TestMethod]
    public void APortalThatIsAddedOrRemoved_IsSeen()
    {
        (Room room, Room next) = CreateRooms();
        Assert.AreEqual(1, Frame(room).Lights.Length);

        PortalInstance portal = AddPortal(room, next);
        Assert.AreEqual(2, Frame(room).Lights.Length);
        Assert.AreEqual(2, Frame(next).Lights.Length);

        // Not everybody who removes a portal builds the room behind it again.
        room.RemoveObject(_level, portal);
        Assert.AreEqual(1, Frame(room).Lights.Length);
        Assert.AreEqual(1, Frame(next).Lights.Length);
    }

    // The view keeps its collector when another level is opened. The rooms of a TR4 level do not look behind their portals.
    [TestMethod]
    [DataRow(TRVersion.Game.TombEngine)]
    [DataRow(TRVersion.Game.TR4)]
    public void ALevelThatWasClosed_IsLetGo(TRVersion.Game next)
    {
        WeakReference closed = LookAtALevel(TRVersion.Game.TombEngine);

        _lights.Clear();
        _ = LookAtALevel(next);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.IsFalse(closed.IsAlive);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private WeakReference LookAtALevel(TRVersion.Game version)
    {
        Level level = Level.CreateSimpleLevel(version);
        _ = Frame(level.Rooms[0]);

        return new WeakReference(level);
    }

    private void AssertChanges(Room room, Action change)
    {
        RoomGameLights before = Frame(room);

        change();

        var fresh = new GameLightCollector();
        fresh.BeginFrame();

        Assert.AreNotEqual(before, Frame(room));
        Assert.AreEqual(fresh.Of(room), Frame(room));
    }

    private RoomGameLights Frame(Room room)
    {
        _lights.BeginFrame();
        return _lights.Of(room);
    }

    // As the editor does it: the portal is an opening in both rooms, so both are built again.
    private PortalInstance AddPortal(Room room, Room next)
    {
        int last = room.NumXSectors - 1;
        var portal = new PortalInstance(new RectangleInt2(last, 5, last, 6), PortalDirection.WallPositiveX, next);

        room.AddObject(_level, portal);
        room.BuildGeometry();
        next.BuildGeometry();
        return portal;
    }

    private (Room Room, Room Next) CreateRooms()
    {
        Room room = _level.Rooms[0];
        var next = new Room(_level, 20, 20, Vector3.One) { Position = new VectorInt3(room.NumXSectors - 2, 0, 0) };

        _level.Rooms[1] = next;
        room.AddObject(_level, new LightInstance(LightType.Point) { Position = new Vector3(2048.0f, 512.0f, 2048.0f) });
        next.AddObject(_level, new LightInstance(LightType.Spot) { Position = new Vector3(2048.0f, 512.0f, 2048.0f) });
        return (room, next);
    }
}
