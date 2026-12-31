using System.Numerics;
using TombEditor.Commands;
using TombEditor.Sessions;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;

namespace TombEditor.Tests.Undo;

[TestClass]
[DoNotParallelize]
public class GenerateObjectNamesUndoTests
{
    [TestMethod]
    public void GeneratedNamesUndoAndRedoInOneStep()
    {
        using var workspace = Workspace.Create();
        var (room, unnamed, named) = AddObjects(workspace);

        Execute(workspace);

        var generated = unnamed.Select(instance => instance.LuaName).ToList();

        Assert.IsTrue(generated.All(name => !string.IsNullOrEmpty(name)), "The command did not name the objects.");
        Assert.AreEqual("keep_me", named.LuaName);
        Assert.IsTrue(workspace.Undo.UndoPossible);

        for (int round = 0; round < 2; round++)
        {
            workspace.Undo.Undo();

            Assert.IsTrue(unnamed.All(instance => string.IsNullOrEmpty(instance.LuaName)), $"Undo (round {round + 1}) left names.");
            Assert.AreEqual("keep_me", named.LuaName);
            Assert.IsFalse(workspace.Undo.UndoPossible, "The command pushed more than one step.");

            workspace.Undo.Redo();

            CollectionAssert.AreEqual(generated, unnamed.Select(instance => instance.LuaName).ToList(), $"Redo (round {round + 1}) named the objects differently.");
        }

        Assert.AreSame(room, unnamed[0].Room);
    }

    [TestMethod]
    public void CommandThatNamesNothingPushesNothing()
    {
        using var workspace = Workspace.Create();

        AddObjects(workspace);
        Execute(workspace);
        workspace.Undo.ClearAll();

        Execute(workspace);

        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void UndoIsRefusedWhenAGeneratedNameWasChangedSince()
    {
        using var workspace = Workspace.Create();
        var (_, unnamed, _) = AddObjects(workspace);
        var messages = new List<string>();

        workspace.Undo.MessageSent += (_, e) => messages.Add(e.Message);

        Execute(workspace);

        unnamed[0].LuaName = "renamed_by_the_user";

        workspace.Undo.Undo();

        Assert.AreEqual("renamed_by_the_user", unnamed[0].LuaName);
        Assert.IsFalse(string.IsNullOrEmpty(unnamed[1].LuaName));
        Assert.AreEqual(1, messages.Count);
        StringAssert.Contains(messages[0], "ignored");
    }

    [TestMethod]
    public void RedoIsRefusedWhenAnotherObjectTookTheGeneratedName()
    {
        using var workspace = Workspace.Create();
        var (room, unnamed, _) = AddObjects(workspace);
        var messages = new List<string>();

        workspace.Undo.MessageSent += (_, e) => messages.Add(e.Message);

        Execute(workspace);

        var generated = unnamed[0].LuaName;

        workspace.Undo.Undo();

        var thief = new CameraInstance { Position = new Vector3(5120.0f, 0.0f, 5120.0f), LuaName = generated };

        room.AddObject(workspace.Level, thief);
        workspace.Undo.Redo();

        Assert.IsTrue(unnamed.All(instance => string.IsNullOrEmpty(instance.LuaName)));
        Assert.AreEqual(1, messages.Count);
    }

    private static void Execute(Workspace workspace)
        => CommandHandler.GetCommand("GenerateObjectNames").Execute(new CommandArgs(null, workspace.Get<LevelSession>()));

    private static (Room Room, List<PositionAndScriptBasedObjectInstance> Unnamed, CameraInstance Named) AddObjects(Workspace workspace)
    {
        var room = workspace.Level.Rooms[0];
        var unnamed = new List<PositionAndScriptBasedObjectInstance>
        {
            new SinkInstance { Position = new Vector3(1536.0f, 0.0f, 1536.0f) },
            new CameraInstance { Position = new Vector3(2560.0f, 0.0f, 2560.0f) }
        };
        var named = new CameraInstance { Position = new Vector3(3584.0f, 0.0f, 3584.0f), LuaName = "keep_me" };

        foreach (var instance in unnamed)
            room.AddObject(workspace.Level, instance);

        room.AddObject(workspace.Level, named);
        return (room, unnamed, named);
    }
}
