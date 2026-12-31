using Nickelony.Toolkit.Commands;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.LevelSetup;
using TombEditor.Commands.Objects;
using TombEditor.Navigation;
using TombEditor.Notifications;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The Objects command group: the interactive ids that it claims, the toasts of its wrappers, the ghost blocks of an area, and the undo steps of the names and the script ids.
/// </summary>
[TestClass]
[DoNotParallelize]
public class ObjectsCommandTests
{
    [TestMethod]
    public void TheGroupClaimsTheObjectsCommandsAndTheObjectCommandsOfTheEditMenu_AndLeavesTheAssetCommandsToTheLevelSetupGroup()
    {
        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            using var rig = GroupHostRig.Create(workspace);

            string[] editCommands = ["Delete", "SelectAll", "DeleteMissingObjects", "DeleteAllObjects", "DeleteAllTriggers", "DeleteAllLights", "SearchAndReplaceObjects"];
            string[] expected =
            [
                .. CommandHandler.Commands
                    .Where(command => command.Type == CommandType.Objects || editCommands.Contains(command.Name))
                    .Select(static command => command.Name)
                    .Except(LevelSetupCommandContributor.InteractiveCommandIds)
            ];

            Assert.IsTrue(expected.Length > 50, "The group holds the whole Objects section of the menu.");
            InteractiveClaim.Verify<ObjectsCommandContributor>(rig, expected);
        });
    }

    [TestMethod]
    public void AGhostBlockGoesOnADiagonalWallButNotInAFullWall()
    {
        WithRig(rig =>
        {
            Room room = rig.Workspace.Level.Rooms[0];

            // A full wall, a diagonal wall and a sector without a wall, side by side.
            int z = Enumerable.Range(1, room.NumZSectors - 2).First(row => Enumerable.Range(1, 3).All(x => !room.Sectors[x, row].HasGhostBlock && !room.Sectors[x, row].IsAnyWall));
            room.Sectors[1, z].Type = SectorType.Wall;
            room.Sectors[2, z].Type = SectorType.Wall;
            room.Sectors[2, z].Floor.DiagonalSplit = room.Sectors[2, z].Ceiling.DiagonalSplit = DiagonalSplit.XpZn;

            rig.Workspace.Get<ObjectServices>().AddGhostBlocks(room, new RectangleInt2(1, z, 3, z));

            CollectionAssert.AreEqual(new[] { false, true, true }, Enumerable.Range(1, 3).Select(x => room.Sectors[x, z].HasGhostBlock).ToArray());
            Assert.AreEqual(1, rig.UndoSteps);
        });
    }

    [TestMethod]
    [DataRow(1, 1, "Each sector of the area has one already.")]
    [DataRow(2, 2, "A full wall has no floor or ceiling for a ghost block. Make it a diagonal wall first.")]
    [DataRow(1, 2, "Each sector of the area has one already or is a full wall, which has no floor or ceiling for a ghost block.")]
    public void AnAreaThatTakesNoGhostBlockSaysWhy(int x0, int x1, string reason)
    {
        WithRig(rig =>
        {
            Room room = rig.Workspace.Level.Rooms[0];

            // A sector with a ghost block and a full wall, side by side.
            int z = Enumerable.Range(1, room.NumZSectors - 2).First(row => Enumerable.Range(1, 2).All(x => !room.Sectors[x, row].HasGhostBlock && !room.Sectors[x, row].IsAnyWall));
            room.AddObject(rig.Workspace.Level, new GhostBlockInstance { SectorPosition = new VectorInt2(1, z) });
            room.Sectors[2, z].Type = SectorType.Wall;

            var shown = new List<string>();

            rig.Workspace.Hear(obj =>
            {
                if (obj is NotificationPostedMessage message)
                    shown.Add(message.Text);
            });

            rig.Workspace.Get<RoomNavigation>().SelectRoom(room);
            rig.Workspace.Selection.SelectSectors(new SectorSelection { Region = new RectangleInt2(x0, z, x1, z) });
            rig.Workspace.Get<ObjectPlacementCommands>().AddGhostBlocksToSelection();

            CollectionAssert.AreEqual(new[] { "No ghost blocks were added. " + reason }, shown);
        });
    }

    [TestMethod]
    public void TheRenameAndTheScriptIdAreUndoSteps()
    {
        WithRig(rig =>
        {
            ObjectProperties objects = rig.Workspace.Get<ObjectProperties>();
            PositionAndScriptBasedObjectInstance door = rig.Workspace.Level.GetAllObjects().OfType<PositionAndScriptBasedObjectInstance>().Single(static item => item.LuaName == "door_main");

            objects.Rename(door, "door_side");

            Assert.AreEqual("door_side", door.LuaName);
            Assert.AreEqual(1, rig.UndoSteps, "The rename is a step.");

            rig.Workspace.Level.Settings.GameVersion = TRVersion.Game.TRNG;
            objects.AssignScriptId(rig.Handles.Sink);

            Assert.IsNotNull(rig.Handles.Sink.ScriptId);
            Assert.AreEqual(2, rig.UndoSteps, "The script id is a step.");

            objects.AssignScriptId(rig.Handles.Sink);

            Assert.AreEqual(2, rig.UndoSteps, "An object that has a script id keeps it, so nothing changes.");

            rig.Workspace.Level.Settings.GameVersion = TRVersion.Game.TombEngine;

            objects.Rename(door, "door_side");

            Assert.AreEqual(2, rig.UndoSteps, "A rename to the name that the object has changes nothing.");

            rig.Workspace.Undo.Undo();

            Assert.IsNull(rig.Handles.Sink.ScriptId);

            rig.Workspace.Undo.Undo();

            Assert.AreEqual("door_main", door.LuaName);
        });
    }

    [TestMethod]
    public void TheInteractiveWrappersShowTheToastsOfTheOldCommands()
    {
        WithRig(rig =>
        {
            var toasts = new List<(PopupType Type, string Text)>();

            rig.Workspace.Hear(eventObject =>
            {
                if (eventObject is NotificationPostedMessage message)
                    toasts.Add((message.Type, message.Text));
            });

            foreach (string id in new[] { "AddSprite", "AddItem", "AssignAndClipboardScriptId", "MoveObjectToCurrentRoom", "RotateObjectLeft" })
                Assert.AreEqual(CommandRunOutcome.Unavailable, rig.RunUi(id).Outcome, id);

            CollectionAssert.AreEqual(
                new[]
                {
                    (PopupType.Info, "Room sprite is not supported in current game version."),
                    (PopupType.Error, "Select an item first."),
                    (PopupType.Info, "This feature is not supported in current game version.")
                },
                toasts);

            Assert.IsNull(rig.Workspace.Modes.Action, "None of them started a placement.");
            Assert.AreEqual(CommandRunOutcome.Completed, rig.RunUi("AddBoxVolume").Outcome, "A Tomb Engine level has volumes.");
            Assert.AreEqual("EditorActionPlace", rig.Workspace.Modes.Action?.GetType().Name, "AddBoxVolume starts the placement mode.");

            toasts.Clear();
            rig.Workspace.Level.Settings.GameVersion = TRVersion.Game.TRNG;

            Assert.AreEqual(CommandRunOutcome.Unavailable, rig.RunUi("AssignAndClipboardScriptId").Outcome);
            CollectionAssert.AreEqual(new[] { (PopupType.Warning, "Select an object first.") }, toasts, "A TRNG level has script ids.");
        });
    }

    private static void WithRig(Action<ObjectsRig> body, FixtureKind kind = FixtureKind.TombEngine)
        => StaWorker.Run(
            "An objects test",
            () =>
            {
                using var guard = new WindowCreationGuard();

                (Workspace workspace, FixtureHandles handles) = FixtureWorkspace.Create(kind);

                try
                {
                    using var rig = new ObjectsRig(workspace, handles);

                    body(rig);

                    return 0;
                }
                finally
                {
                    workspace.Dispose();
                }
            });

    /// <summary>A workspace over the fixture with a command host.</summary>
    private sealed class ObjectsRig : IDisposable
    {
        private readonly GroupHostRig _rig;

        public ObjectsRig(Workspace workspace, FixtureHandles handles)
        {
            Workspace = workspace;
            Handles = handles;
            _rig = GroupHostRig.Create(workspace);
        }

        public Workspace Workspace { get; }

        public FixtureHandles Handles { get; }

        public int UndoSteps
            => Workspace.Undo.Bridge.History.UndoDescriptions.Count;

        public CommandRunResult RunUi(string id)
            => _rig.Run(id);

        public void Dispose()
            => _rig.Dispose();
    }
}
