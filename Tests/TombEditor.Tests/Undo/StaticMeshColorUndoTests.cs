using Microsoft.Extensions.DependencyInjection;
using Moq;
using System.Numerics;
using TombEditor.Commands.Objects;
using TombEditor.Rooms;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.Undo;

[TestClass]
[DoNotParallelize]
public class StaticMeshColorUndoTests
{
    [TestMethod]
    public void RoomLightColorUndoesAndRedoesAsOneStep()
    {
        using var workspace = Workspace.Create();
        var room = workspace.Room;

        room.Properties.AmbientLight = new Vector3(0.5f, 0.25f, 0.125f);

        var first = AddStatic(workspace, room, new Vector3(1.0f, 0.0f, 0.0f));
        var second = AddStatic(workspace, room, new Vector3(0.0f, 1.0f, 0.0f));

        workspace.Get<ObjectInteractiveCommands>().ColorStaticMeshes(null);

        Assert.AreEqual(room.Properties.AmbientLight, first.Color);
        Assert.AreEqual(room.Properties.AmbientLight, second.Color);

        workspace.Undo.Undo();

        Assert.AreEqual(new Vector3(1.0f, 0.0f, 0.0f), first.Color);
        Assert.AreEqual(new Vector3(0.0f, 1.0f, 0.0f), second.Color);
        Assert.IsFalse(workspace.Undo.UndoPossible);
        Assert.IsTrue(workspace.Undo.RedoPossible);

        workspace.Undo.Redo();

        Assert.AreEqual(room.Properties.AmbientLight, first.Color);
        Assert.AreEqual(room.Properties.AmbientLight, second.Color);
        Assert.IsTrue(workspace.Undo.UndoPossible);
        Assert.IsFalse(workspace.Undo.RedoPossible);
    }

    [TestMethod]
    public void MeshesThatAlreadyHaveTheColorAreNotPartOfTheStep()
    {
        using var workspace = Workspace.Create();
        var room = workspace.Room;

        room.Properties.AmbientLight = new Vector3(0.5f);

        var unchanged = AddStatic(workspace, room, room.Properties.AmbientLight);
        var changed = AddStatic(workspace, room, new Vector3(1.0f));

        workspace.Get<ObjectInteractiveCommands>().ColorStaticMeshes(null);
        unchanged.Color = new Vector3(0.1f);

        workspace.Undo.Undo();

        Assert.AreEqual(new Vector3(0.1f), unchanged.Color);
        Assert.AreEqual(new Vector3(1.0f), changed.Color);
    }

    [TestMethod]
    public void NothingToChangePushesNothing()
    {
        using var workspace = Workspace.Create();
        var room = workspace.Room;

        room.Properties.AmbientLight = new Vector3(0.5f);
        AddStatic(workspace, room, room.Properties.AmbientLight);

        workspace.Get<ObjectInteractiveCommands>().ColorStaticMeshes(null);

        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void PushingNoObjectsPushesNothing()
    {
        using var workspace = Workspace.Create();

        workspace.Get<ObjectInteractiveCommands>().ColorStaticMeshes(null);
        workspace.Undo.PushObjectPropertiesChanged([]);
        workspace.Undo.PushRoomPropertiesChanged(Array.Empty<Room>());

        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void EmptyPushDoesNotClearTheRedoStack()
    {
        using var workspace = Workspace.Create();
        var room = workspace.Room;

        workspace.Get<RoomNames>().Rename(room, "Entrance");
        workspace.Undo.Undo();

        workspace.Undo.PushObjectPropertiesChanged([]);
        workspace.Undo.PushRoomPropertiesChanged(Array.Empty<Room>());

        Assert.IsTrue(workspace.Undo.RedoPossible);
    }

    [TestMethod]
    public void PickedColorUndoesAndRedoes()
    {
        var previousProvider = ServiceLocator.Current;

        try
        {
            var picker = new Mock<IColorPickerService>();
            picker.Setup(service => service.PickColor(It.IsAny<Vector3>(), It.IsAny<Action<Vector3>>()))
                .Returns(new Vector3(0.2f, 0.4f, 0.6f));

            ServiceLocator.Configure(new ServiceCollection().AddSingleton(picker.Object).BuildServiceProvider());

            using var workspace = Workspace.Create();
            var room = workspace.Room;
            var mesh = AddStatic(workspace, room, new Vector3(1.0f));

            workspace.Get<ObjectInteractiveCommands>().PickColorOfStaticMeshes();

            Assert.AreEqual(new Vector3(0.2f, 0.4f, 0.6f), mesh.Color);
            Assert.IsTrue(workspace.Undo.UndoPossible);

            workspace.Undo.Undo();

            Assert.AreEqual(new Vector3(1.0f), mesh.Color);

            workspace.Undo.Redo();

            Assert.AreEqual(new Vector3(0.2f, 0.4f, 0.6f), mesh.Color);
        }
        finally
        {
            // An empty provider resolves nothing, like no provider at all, so later tests see the same state as before.
            ServiceLocator.Configure(previousProvider ?? new ServiceCollection().BuildServiceProvider());
        }
    }

    private static StaticInstance AddStatic(Workspace workspace, Room room, Vector3 color)
    {
        var mesh = new StaticInstance { Color = color };
        room.AddObject(workspace.Level, mesh);
        return mesh;
    }
}
