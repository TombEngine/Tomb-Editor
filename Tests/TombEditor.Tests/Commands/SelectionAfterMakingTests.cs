using System.Numerics;
using TombEditor.Commands;
using TombEditor.Commands.Objects;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Commands;

/// <summary>What the commands that make something leave selected.</summary>
[TestClass]
[DoNotParallelize]
public sealed class SelectionAfterMakingTests
{
    [TestMethod]
    public void ANewPortalEndsTheSelectionOfSectors()
    {
        using Workspace workspace = Workspace.Create(TRVersion.Game.TRNG);

        workspace.Level.Rooms[1] = new Room(workspace.Level, 8, 8, Vector3.Zero, "Upper") { Position = new VectorInt3(4, 3072, 4) };
        workspace.Selection.SelectSectors(new SectorSelection { Region = new RectangleInt2(1, 1, 2, 2) });

        workspace.Get<SectorServices>().AddPortal(workspace.Level.Rooms[0]!, new RectangleInt2(5, 5, 6, 6), null);

        Assert.AreEqual(1, workspace.Level.Rooms[0]!.Portals.Count());
        Assert.IsTrue(workspace.Selection.Sectors.Empty);
    }

    [TestMethod]
    public void ANewObjectIsSelected()
    {
        using Workspace workspace = Workspace.Create();
        Room room = workspace.Level.Rooms[0]!;
        var camera = new CameraInstance();

        workspace.Get<ObjectServices>().Place(room, new VectorInt2(2, 2), camera);

        Assert.AreSame(camera, room.Objects.Single());
        Assert.AreSame(camera, workspace.Selection.Object);
    }

    [TestMethod]
    public void ANewRoomIsSelected()
    {
        Action<RoomServices, Room>[] makes =
        [
            static (rooms, _) => rooms.Add(),
            static (rooms, room) => rooms.Duplicate(room),
            static (rooms, room) => rooms.CreateAdjoining(room, PortalDirection.Ceiling, SectorSelection.None)
        ];

        foreach (Action<RoomServices, Room> make in makes)
        {
            using Workspace workspace = Workspace.Create();

            make(workspace.Get<RoomServices>(), workspace.Room);

            Assert.AreSame(workspace.Level.Rooms[1], workspace.Selection.Room);
        }
    }
}
