using System.Numerics;
using TombEditor.Commands;
using TombEditor.Objects;
using TombEditor.Rendering;
using TombEditor.Rooms;
using TombEditor.Tests.RoomStructureUndo;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.LevelData.Lighting.Objects;

namespace TombEditor.Tests.Controls.Panel3D;

/// <summary>
/// The lights that reach the objects of a room in TombEngine come from the rooms behind its portals, which the 3D view remembers. After each edit of the rooms, and after its undo and redo, they are
/// what a view that was opened just now would find.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class GameLightsOfEditedRoomsTests
{
    private const int LastSector = Room.DefaultRoomDimensions - 1;

    [TestMethod]
    public void APortalIsDeleted()
        => AssertCurrent(static scenario => scenario.Workspace.Get<ObjectDeletion>().Delete([scenario.Room0.Portals.Single()]));

    [TestMethod]
    public void APortalIsMade()
        => AssertCurrent(static scenario => scenario.Workspace.Get<RoomPortals>()
            .Create(scenario.Room2, new RectangleInt2(LastSector, 1, LastSector, LastSector - 1), PortalDirection.WallPositiveX, scenario.Room3), prepare: static scenario =>
            {
                scenario.Room3.Position = scenario.Room2.Position + new VectorInt3(LastSector - 1, 0, 0);
            });

    [TestMethod]
    public void ARoomIsDeleted()
        => AssertCurrent(static scenario => scenario.Workspace.Get<RoomDeletion>().Delete([scenario.Room1]));

    [TestMethod]
    public void ARoomIsMadeBesideAnother()
        => AssertCurrent(static scenario => scenario.Workspace.Get<AdjoiningRooms>()
            .Make(scenario.Room3, new SectorSelection { Region = new RectangleInt2(3, 3, 6, 6) }, PortalDirection.Ceiling, grid: false, depth: 4));

    [TestMethod]
    public void ARoomIsMovedOutOfTheRow()
        => AssertCurrent(static scenario => scenario.Workspace.Get<RoomMoves>().Move([scenario.Room0, scenario.Room1, scenario.Room2], new VectorInt3(0, 1024, 0)), hasUndo: false);

    [TestMethod]
    public void ARoomGetsAFlipRoom()
        => AssertCurrent(static scenario => scenario.Workspace.Get<FlipRooms>().Make(scenario.Room1, 1));

    [TestMethod]
    public void AFlipRoomIsDeleted()
        => AssertCurrent(static scenario => scenario.Workspace.Get<FlipRooms>().Delete(scenario.Room1), prepare: static scenario => scenario.AddFlipRoomWithoutTriggers(scenario.Room1));

    [TestMethod]
    public void APortalOfAFlipRoomIsDeleted()
        => AssertCurrent(static scenario => scenario.Workspace.Get<ObjectDeletion>().Delete([scenario.Room0.Portals.Single()]),
            prepare: static scenario => scenario.AddFlipRoomWithoutTriggers(scenario.Room1));

    [TestMethod]
    public void RoomsAreJoined()
        => AssertCurrent(static scenario => scenario.Workspace.Get<RoomStructureCommands>().Merge([scenario.Room1, scenario.Room2], null));

    [TestMethod]
    public void ARoomIsSplit()
        => AssertCurrent(static scenario => scenario.Workspace.Get<RoomSplitting>().Split(scenario.Room1, new RectangleInt2(1, 1, 5, LastSector - 1)));

    [TestMethod]
    public void ARoomIsCropped()
        => AssertCurrent(static scenario => scenario.Workspace.Get<RoomCropping>().Crop(scenario.Room1, new RectangleInt2(2, 2, 15, 15), true));

    [TestMethod]
    public void RoomsAreTurned()
        => AssertCurrent(static scenario => Assert.IsNotNull(scenario.Workspace.Get<RoomTransforms>().Transform([scenario.Room1], new RectTransformation { MirrorX = true }, static _ => true)));

    private static void AssertCurrent(Action<RoomStructureScenario> edit, Action<RoomStructureScenario>? prepare = null, bool hasUndo = true)
    {
        using var scenario = new RoomStructureScenario(TRVersion.Game.TombEngine);

        prepare?.Invoke(scenario);

        // Each room is known by the color of its light.
        foreach (Room room in scenario.Level.ExistingRooms)
        {
            room.AddObject(scenario.Level, new LightInstance(LightType.Point)
            {
                Color = new Vector3(0.1f * (1 + Array.IndexOf(scenario.Level.Rooms, room))),
                Position = new Vector3(4096.0f, 512.0f, 4096.0f),
                IsDynamicallyUsed = true
            });
        }

        var view = new GameLightCollector();
        IReadOnlyList<RoomGameLights> before = Check(scenario.Level, view);

        edit(scenario);

        Assert.IsFalse(before.SequenceEqual(Check(scenario.Level, view)), "The edit changed no light.");

        if (!hasUndo)
            return;

        for (int round = 0; round < 2; round++)
        {
            scenario.Workspace.Undo.Undo();
            Assert.IsTrue(before.SequenceEqual(Check(scenario.Level, view)), "The undo did not bring the lights back.");

            scenario.Workspace.Undo.Redo();
            Check(scenario.Level, view);
        }
    }

    // Draws a frame, and gives the lights for all rooms.
    private static IReadOnlyList<RoomGameLights> Check(Level level, GameLightCollector view)
    {
        var fresh = new GameLightCollector();

        view.BeginFrame();
        fresh.BeginFrame();

        foreach (Room room in level.ExistingRooms)
            Assert.AreEqual(fresh.Of(room), view.Of(room), room.Name);

        return [.. level.ExistingRooms.Select(view.Of)];
    }
}
