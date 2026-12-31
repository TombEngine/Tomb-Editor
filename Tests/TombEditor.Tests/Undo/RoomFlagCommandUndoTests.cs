using TombEditor.Commands;
using TombEditor.Features.DockableViews.RoomOptionsPanel;
using TombEditor.Sessions;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.WPF.Services;

namespace TombEditor.Tests.Undo;

[TestClass]
[DoNotParallelize]
public class RoomFlagCommandUndoTests
{
    [DataTestMethod]
    [DataRow("LockRoom")]
    [DataRow("HideRoom")]
    [DataRow("SetRoomOutside")]
    [DataRow("SetRoomSkybox")]
    [DataRow("SetRoomNoLensflare")]
    [DataRow("SetRoomNoPathfinding")]
    [DataRow("SetRoomCold")]
    [DataRow("SetRoomNoCaustics")]
    [DataRow("SetRoomDamage")]
    public void FlagCommandUndoesAndRedoes(string commandName)
    {
        using var workspace = Workspace.Create();
        var room = workspace.Room;
        var flag = GetFlag(commandName);

        Assert.IsFalse(flag(room.Properties));
        Assert.IsFalse(workspace.Undo.UndoPossible);

        Execute(workspace, commandName);

        Assert.IsTrue(flag(room.Properties));
        Assert.IsTrue(workspace.Undo.UndoPossible);
        Assert.IsFalse(workspace.Undo.RedoPossible);

        workspace.Undo.Undo();

        Assert.IsFalse(flag(workspace.Level.Rooms[0].Properties));
        Assert.IsFalse(workspace.Undo.UndoPossible);
        Assert.IsTrue(workspace.Undo.RedoPossible);

        workspace.Undo.Redo();

        Assert.IsTrue(flag(workspace.Level.Rooms[0].Properties));
        Assert.IsTrue(workspace.Undo.UndoPossible);
        Assert.IsFalse(workspace.Undo.RedoPossible);
    }

    [TestMethod]
    public void FlagUndoRestoresTheWholePropertySnapshot()
    {
        using var workspace = Workspace.Create();
        var room = workspace.Room;

        room.Properties.Reverberation = 3;
        room.Properties.Tags = ["a", "b"];

        Execute(workspace, "SetRoomOutside");

        room.Properties.Reverberation = 5;
        workspace.Undo.Undo();

        // The snapshot is the state before the command, so the later edit of the reverb is reverted with it.
        Assert.AreEqual(3, workspace.Room.Properties.Reverberation);
        CollectionAssert.AreEqual(new[] { "a", "b" }, workspace.Room.Properties.Tags);
        Assert.IsFalse(workspace.Room.Properties.FlagOutside);
    }

    // A level that was made for another engine can have flags that its engine does not know. The panel and the commands take them off, and do not set them again.
    [TestMethod]
    public void AFlagOfAnotherEngine_CanOnlyBeTakenOff()
    {
        (string Command, Func<RoomOptionsViewModel, bool> CanChange, Action<RoomProperties> Set)[] flags =
        [
            ("SetRoomOutside", static panel => panel.CanChangeWind, static properties => properties.FlagOutside = true),
            ("SetRoomSkybox", static panel => panel.CanChangeSkybox, static properties => properties.FlagHorizon = true),
            ("SetRoomNoLensflare", static panel => panel.CanChangeNoLensflare, static properties => properties.FlagNoLensflare = true),
            ("SetRoomCold", static panel => panel.CanChangeCold, static properties => properties.FlagCold = true),
            ("SetRoomNoCaustics", static panel => panel.CanChangeNoCaustics, static properties => properties.FlagNoCaustics = true),
            ("SetRoomDamage", static panel => panel.CanChangeDamage, static properties => properties.FlagDamage = true)
        ];

        foreach ((string command, Func<RoomOptionsViewModel, bool> canChange, Action<RoomProperties> set) in flags)
        {
            using var workspace = Workspace.Create();
            Func<RoomProperties, bool> flag = GetFlag(command);

            workspace.Level.Settings.GameVersion = TRVersion.Game.TR1;
            set(workspace.Room.Properties);

            var panel = workspace.MakePanel<RoomOptionsViewModel>(new LocalizationService());

            Assert.IsTrue(canChange(panel), command);
            Execute(workspace, command);
            Assert.IsFalse(flag(workspace.Room.Properties), command);
            Assert.IsFalse(canChange(panel), command);
            Execute(workspace, command);
            Assert.IsFalse(flag(workspace.Room.Properties), command);

            panel.Cleanup();
        }
    }

    private static void Execute(Workspace workspace, string commandName)
        => CommandHandler.GetCommand(commandName).Execute(new CommandArgs(null, workspace.Get<LevelSession>()));

    private static Func<RoomProperties, bool> GetFlag(string commandName) => commandName switch
    {
        "LockRoom" => static properties => properties.Locked,
        "HideRoom" => static properties => properties.Hidden,
        "SetRoomOutside" => static properties => properties.FlagOutside,
        "SetRoomSkybox" => static properties => properties.FlagHorizon,
        "SetRoomNoLensflare" => static properties => properties.FlagNoLensflare,
        "SetRoomNoPathfinding" => static properties => properties.FlagExcludeFromPathFinding,
        "SetRoomCold" => static properties => properties.FlagCold,
        "SetRoomNoCaustics" => static properties => properties.FlagNoCaustics,
        "SetRoomDamage" => static properties => properties.FlagDamage,
        _ => throw new ArgumentOutOfRangeException(nameof(commandName), commandName, null)
    };
}
