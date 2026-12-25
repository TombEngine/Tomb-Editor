using Microsoft.Extensions.DependencyInjection;
using Moq;
using System.Numerics;
using TombEditor.Commands.Objects;
using TombEditor.Rooms;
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
        using var editor = UndoTestSupport.CreateEditor();
        var room = editor.SelectedRoom;

        room.Properties.AmbientLight = new Vector3(0.5f, 0.25f, 0.125f);

        var first = AddStatic(editor, room, new Vector3(1.0f, 0.0f, 0.0f));
        var second = AddStatic(editor, room, new Vector3(0.0f, 1.0f, 0.0f));

        ObjectInteractiveCommands.ColorStaticMeshes(editor, null);

        Assert.AreEqual(room.Properties.AmbientLight, first.Color);
        Assert.AreEqual(room.Properties.AmbientLight, second.Color);

        editor.UndoManager.Undo();

        Assert.AreEqual(new Vector3(1.0f, 0.0f, 0.0f), first.Color);
        Assert.AreEqual(new Vector3(0.0f, 1.0f, 0.0f), second.Color);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
        Assert.IsTrue(editor.UndoManager.RedoPossible);

        editor.UndoManager.Redo();

        Assert.AreEqual(room.Properties.AmbientLight, first.Color);
        Assert.AreEqual(room.Properties.AmbientLight, second.Color);
        Assert.IsTrue(editor.UndoManager.UndoPossible);
        Assert.IsFalse(editor.UndoManager.RedoPossible);
    }

    [TestMethod]
    public void MeshesThatAlreadyHaveTheColorAreNotPartOfTheStep()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var room = editor.SelectedRoom;

        room.Properties.AmbientLight = new Vector3(0.5f);

        var unchanged = AddStatic(editor, room, room.Properties.AmbientLight);
        var changed = AddStatic(editor, room, new Vector3(1.0f));

        ObjectInteractiveCommands.ColorStaticMeshes(editor, null);
        unchanged.Color = new Vector3(0.1f);

        editor.UndoManager.Undo();

        Assert.AreEqual(new Vector3(0.1f), unchanged.Color);
        Assert.AreEqual(new Vector3(1.0f), changed.Color);
    }

    [TestMethod]
    public void NothingToChangePushesNothing()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var room = editor.SelectedRoom;

        room.Properties.AmbientLight = new Vector3(0.5f);
        AddStatic(editor, room, room.Properties.AmbientLight);

        ObjectInteractiveCommands.ColorStaticMeshes(editor, null);

        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void PushingNoObjectsPushesNothing()
    {
        using var editor = UndoTestSupport.CreateEditor();

        ObjectInteractiveCommands.ColorStaticMeshes(editor, null);
        editor.UndoManager.PushObjectPropertiesChanged([]);
        editor.UndoManager.PushRoomPropertiesChanged(Array.Empty<Room>());

        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void EmptyPushDoesNotClearTheRedoStack()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var room = editor.SelectedRoom;

        editor.Service<RoomNames>().Rename(room, "Entrance");
        editor.UndoManager.Undo();

        editor.UndoManager.PushObjectPropertiesChanged([]);
        editor.UndoManager.PushRoomPropertiesChanged(Array.Empty<Room>());

        Assert.IsTrue(editor.UndoManager.RedoPossible);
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

            using var editor = UndoTestSupport.CreateEditor();
            var room = editor.SelectedRoom;
            var mesh = AddStatic(editor, room, new Vector3(1.0f));

            ObjectInteractiveCommands.PickColorOfStaticMeshes(editor);

            Assert.AreEqual(new Vector3(0.2f, 0.4f, 0.6f), mesh.Color);
            Assert.IsTrue(editor.UndoManager.UndoPossible);

            editor.UndoManager.Undo();

            Assert.AreEqual(new Vector3(1.0f), mesh.Color);

            editor.UndoManager.Redo();

            Assert.AreEqual(new Vector3(0.2f, 0.4f, 0.6f), mesh.Color);
        }
        finally
        {
            // An empty provider resolves nothing, like no provider at all, so later tests see the same state as before.
            ServiceLocator.Configure(previousProvider ?? new ServiceCollection().BuildServiceProvider());
        }
    }

    private static StaticInstance AddStatic(Editor editor, Room room, Vector3 color)
    {
        var mesh = new StaticInstance { Color = color };
        room.AddObject(editor.Level, mesh);
        return mesh;
    }
}
