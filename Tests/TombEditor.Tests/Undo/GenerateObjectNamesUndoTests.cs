using System.Numerics;
using TombEditor.Commands;
using TombEditor.Sessions;
using TombLib.LevelData;

namespace TombEditor.Tests.Undo;

[TestClass]
[DoNotParallelize]
public class GenerateObjectNamesUndoTests
{
    [TestMethod]
    public void GeneratedNamesUndoAndRedoInOneStep()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var (room, unnamed, named) = AddObjects(editor);

        Execute(editor);

        var generated = unnamed.Select(instance => instance.LuaName).ToList();

        Assert.IsTrue(generated.All(name => !string.IsNullOrEmpty(name)), "The command did not name the objects.");
        Assert.AreEqual("keep_me", named.LuaName);
        Assert.IsTrue(editor.UndoManager.UndoPossible);

        for (int round = 0; round < 2; round++)
        {
            editor.UndoManager.Undo();

            Assert.IsTrue(unnamed.All(instance => string.IsNullOrEmpty(instance.LuaName)), $"Undo (round {round + 1}) left names.");
            Assert.AreEqual("keep_me", named.LuaName);
            Assert.IsFalse(editor.UndoManager.UndoPossible, "The command pushed more than one step.");

            editor.UndoManager.Redo();

            CollectionAssert.AreEqual(generated, unnamed.Select(instance => instance.LuaName).ToList(), $"Redo (round {round + 1}) named the objects differently.");
        }

        Assert.AreSame(room, unnamed[0].Room);
    }

    [TestMethod]
    public void CommandThatNamesNothingPushesNothing()
    {
        using var editor = UndoTestSupport.CreateEditor();

        AddObjects(editor);
        Execute(editor);
        editor.UndoManager.ClearAll();

        Execute(editor);

        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void UndoIsRefusedWhenAGeneratedNameWasChangedSince()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var (_, unnamed, _) = AddObjects(editor);
        var messages = new List<string>();

        editor.UndoManager.MessageSent += (_, e) => messages.Add(e.Message);

        Execute(editor);

        unnamed[0].LuaName = "renamed_by_the_user";

        editor.UndoManager.Undo();

        Assert.AreEqual("renamed_by_the_user", unnamed[0].LuaName);
        Assert.IsFalse(string.IsNullOrEmpty(unnamed[1].LuaName));
        Assert.AreEqual(1, messages.Count);
        StringAssert.Contains(messages[0], "ignored");
    }

    [TestMethod]
    public void RedoIsRefusedWhenAnotherObjectTookTheGeneratedName()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var (room, unnamed, _) = AddObjects(editor);
        var messages = new List<string>();

        editor.UndoManager.MessageSent += (_, e) => messages.Add(e.Message);

        Execute(editor);

        var generated = unnamed[0].LuaName;

        editor.UndoManager.Undo();

        var thief = new CameraInstance { Position = new Vector3(5120.0f, 0.0f, 5120.0f), LuaName = generated };

        room.AddObject(editor.Level, thief);
        editor.UndoManager.Redo();

        Assert.IsTrue(unnamed.All(instance => string.IsNullOrEmpty(instance.LuaName)));
        Assert.AreEqual(1, messages.Count);
    }

    private static void Execute(Editor editor)
        => CommandHandler.GetCommand("GenerateObjectNames").Execute(new CommandArgs(null, editor.Service<LevelSession>()));

    private static (Room Room, List<PositionAndScriptBasedObjectInstance> Unnamed, CameraInstance Named) AddObjects(Editor editor)
    {
        var room = editor.Level.Rooms[0];
        var unnamed = new List<PositionAndScriptBasedObjectInstance>
        {
            new SinkInstance { Position = new Vector3(1536.0f, 0.0f, 1536.0f) },
            new CameraInstance { Position = new Vector3(2560.0f, 0.0f, 2560.0f) }
        };
        var named = new CameraInstance { Position = new Vector3(3584.0f, 0.0f, 3584.0f), LuaName = "keep_me" };

        foreach (var instance in unnamed)
            room.AddObject(editor.Level, instance);

        room.AddObject(editor.Level, named);
        return (room, unnamed, named);
    }
}
