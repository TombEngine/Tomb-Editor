using CommandRunner = TombEditor.Tests.Characterization.CommandRunner;
using Nickelony.Toolkit.Commands;
using System.Numerics;
using System.Text.Json;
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
using TombLib.LevelData.Analysis;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.LuaProperties;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The Objects command group: the claim, the table of the cores, the addressing by (room, index, fingerprint) and its refusal of a stale address, the effect and the undo of each core, the
/// refusals and bad arguments of each core, and the strict-dialog check that no core shows anything.
/// </summary>
[TestClass]
[DoNotParallelize]
public class ObjectsCommandTests
{
    private static readonly GroupCommandRow[] s_rows =
    [
        new(ObjectsCommandIds.List, CommandKind.Query, "Objects.List"),
        new(ObjectsCommandIds.Get, CommandKind.Query, "Objects.Get"),
        new(ObjectsCommandIds.Rotate, CommandKind.Action, "Objects.Rotate"),
        new(ObjectsCommandIds.Move, CommandKind.Action, "Objects.Move"),
        new(ObjectsCommandIds.MoveToRoom, CommandKind.Action, "Objects.MoveToRoom"),
        new(ObjectsCommandIds.Rename, CommandKind.Action, "Objects.Rename"),
        new(ObjectsCommandIds.Add, CommandKind.Action, "Objects.Add"),
        new(ObjectsCommandIds.AddGhostBlocks, CommandKind.Action, "Objects.AddGhostBlocks"),
        new(ObjectsCommandIds.MoveLara, CommandKind.Action, "Objects.MoveLara"),
        new(ObjectsCommandIds.AssignScriptId, CommandKind.Action, "Objects.AssignScriptId"),
        new(ObjectsCommandIds.GenerateLuaNames, CommandKind.Action, "Objects.GenerateLuaNames"),
        new(ObjectsCommandIds.SplitSectorObject, CommandKind.Action, "Objects.SplitSectorObject"),
        new(ObjectsCommandIds.Delete, CommandKind.Action, "Objects.Delete"),
        new(ObjectsCommandIds.ColorStaticMeshes, CommandKind.Action, "Objects.ColorStaticMeshes"),
        new(ObjectsCommandIds.Edit, CommandKind.Action, "Objects.Edit"),
        new(ObjectsCommandIds.Duplicate, CommandKind.Action, "Objects.Duplicate"),
        new(ObjectsCommandIds.Replace, CommandKind.Action, "Objects.Replace"),
        new(ObjectsCommandIds.GetLuaProperties, CommandKind.Query, "Objects.GetLuaProperties"),
        new(ObjectsCommandIds.SetLuaProperties, CommandKind.Action, "Objects.SetLuaProperties")
    ];

    private static readonly JsonSerializerOptions s_json = new(JsonSerializerDefaults.Web);

    // The door has a Lua property for the class, so the strict run of objects.set-lua-properties has one to set.
    private static IDisposable? s_doorProperties;

    [ClassInitialize]
    public static void GiveTheDoorLuaProperties(TestContext _)
        => s_doorProperties = DoorLuaCatalog.Use(DoorLuaCatalog.Speed);

    [ClassCleanup]
    public static void PutTheCatalogBack()
        => s_doorProperties?.Dispose();

    [TestMethod]
    public void TheCoresAreDeclaredOnceWithTheirKindAndTheirEnglishTexts()
    {
        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            using var rig = GroupHostRig.Create(workspace, localized: true);

            GroupCommandRow.Verify(rig.Host, s_rows);
        });
    }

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
    public void TheListGivesEachObjectItsIndexKindAndPosition_AndAFingerprintThatMovesWithTheList()
    {
        WithRig(rig =>
        {
            ObjectListResult list = rig.List(FixtureLevel.HallSlot);

            Assert.AreEqual(16, list.Fingerprint.Length);
            Assert.IsTrue(list.Objects.Count >= 11);
            Assert.AreEqual(list.Fingerprint, rig.List(FixtureLevel.HallSlot).Fingerprint, "The same list has the same fingerprint.");

            for (int index = 0; index < list.Objects.Count; index++)
                Assert.AreEqual(index, list.Objects[index].Index);

            ObjectSummary door = list.Objects[0];

            Assert.AreEqual("moveable", door.Kind);
            Assert.AreEqual("door_main", door.LuaName);
            Assert.AreEqual(0u, door.ScriptId);
            Assert.AreEqual(7680.0f, door.Position!.X);
            Assert.AreEqual("light", list.Objects[2].Kind);
            Assert.AreEqual("flybyCamera", list.Objects[7].Kind);
            Assert.IsTrue(list.Objects.Any(item => item.Kind == "portal" && item.Area is not null && item.Position is null), "A sector based object has its sectors and no position.");

            CommandRunResult moved = rig.Run(ObjectsCommandIds.Move, Json(new { target = new { luaName = "door_main" }, x = 8 }));

            moved.AssertCompleted();
            Assert.IsNull(moved.ReadValue<ObjectResult>()!.Notes);

            Assert.AreNotEqual(list.Fingerprint, rig.List(FixtureLevel.HallSlot).Fingerprint, "A position is part of the fingerprint.");
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, rig.Run(ObjectsCommandIds.List, Json(new { room = 99 })).Outcome);
        });
    }

    [TestMethod]
    [DataRow(7680, 0, 0)]
    [DataRow(-7690, 0, 0)]
    [DataRow(0, 0, 20480)]
    [DataRow(0, 30000, 0)]
    [DataRow(0, -30000, 0)]
    public void AMoveThatTakesAnObjectOutOfItsRoomSaysSo(int x, int y, int z)
        => WithRig(rig =>
        {
            CommandRunResult moved = rig.Run(ObjectsCommandIds.Move, Json(new { target = new { luaName = "door_main" }, x, y, z }));

            moved.AssertCompleted();
            StringAssert.Contains(moved.ReadValue<ObjectResult>()!.Notes!.Single(), "outside its room");
        });

    [TestMethod]
    public void AnAddressFromAnOlderListIsRefusedBeforeAnythingChanges_WhenAnotherObjectWasAddedOrDeletedInTheRoom()
    {
        WithRig(rig =>
        {
            ObjectListResult stale = rig.List(FixtureLevel.HallSlot);
            string before = rig.Dump();

            // Another object is added to the room after the list.
            rig.Run(ObjectsCommandIds.Add, Json(new { room = 0, x = 1, z = 1, kind = "sink" })).AssertCompleted();

            string afterAdd = rig.Dump();

            Assert.AreNotEqual(before, afterAdd);

            CommandRunResult refusedAfterAdd = rig.Run(ObjectsCommandIds.Rotate, Json(new { target = Address(stale, 0, stale.Fingerprint), axis = "y", degrees = 30 }));

            Assert.AreEqual(CommandRunOutcome.Unavailable, refusedAfterAdd.Outcome);
            Assert.AreEqual("the room changed; list again", refusedAfterAdd.Message);
            Assert.AreEqual(afterAdd, rig.Dump(), "The refused command changed nothing.");

            // Another object is deleted after the list: every command that takes an address refuses the old fingerprint.
            ObjectListResult second = rig.List(FixtureLevel.HallSlot);

            rig.Run(ObjectsCommandIds.Delete, Json(new { target = new { luaName = "cam_one" } })).AssertCompleted();

            string afterDelete = rig.Dump();

            foreach ((string id, object arguments) in new (string, object)[]
            {
                (ObjectsCommandIds.Rotate, new { target = Address(second, 0, second.Fingerprint), axis = "y", degrees = 30 }),
                (ObjectsCommandIds.Move, new { target = Address(second, 0, second.Fingerprint), x = 8 }),
                (ObjectsCommandIds.MoveToRoom, new { target = Address(second, 0, second.Fingerprint), room = 1 }),
                (ObjectsCommandIds.Rename, new { target = Address(second, 0, second.Fingerprint), name = "renamed" }),
                (ObjectsCommandIds.Delete, new { target = Address(second, 0, second.Fingerprint) }),
                (ObjectsCommandIds.AssignScriptId, new { target = Address(second, 0, second.Fingerprint) })
            })
            {
                CommandRunResult refused = rig.Run(id, Json(arguments));

                Assert.AreEqual(CommandRunOutcome.Unavailable, refused.Outcome, id);
                Assert.AreEqual("the room changed; list again", refused.Message, id);
                Assert.AreEqual(afterDelete, rig.Dump(), id + " changed nothing.");
            }

            // The stale fingerprint wins over an index that is out of range too.
            Assert.AreEqual(CommandRunOutcome.Unavailable, rig.Run(ObjectsCommandIds.Rotate, Json(new { target = Address(stale, 500, stale.Fingerprint), axis = "y", degrees = 1 })).Outcome);

            // A fresh list works, and so does the fingerprint that a command answers with; a Lua name needs no fingerprint at all.
            ObjectListResult fresh = rig.List(FixtureLevel.HallSlot);

            Assert.AreNotEqual(stale.Fingerprint, fresh.Fingerprint);

            CommandRunResult moved = rig.Run(ObjectsCommandIds.Move, Json(new { target = Address(fresh, 0, fresh.Fingerprint), x = 8 }));

            moved.AssertCompleted();

            ObjectResult movedObject = moved.ReadValue<ObjectResult>()!;

            Assert.AreNotEqual(fresh.Fingerprint, movedObject.Fingerprint, "The move changed a position, so the fingerprint is another.");
            Assert.AreEqual(7688.0f, movedObject.Object.Position!.X);

            rig.Run(ObjectsCommandIds.Move, Json(new { target = new { room = 0, index = 0, fingerprint = movedObject.Fingerprint }, x = 8 })).AssertCompleted();
            rig.Run(ObjectsCommandIds.Move, Json(new { target = new { luaName = "door_main" }, x = 8 })).AssertCompleted();

            // A matching fingerprint with an index that does not exist is bad input, not a stale list.
            ObjectListResult current = rig.List(FixtureLevel.HallSlot);

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, rig.Run(ObjectsCommandIds.Rotate, Json(new { target = Address(current, 500, current.Fingerprint), axis = "y", degrees = 1 })).Outcome);
        });
    }

    [TestMethod]
    public void EachCoreIsOneUndoStep_AndTheUndoAndTheRedoRestoreTheLevel()
    {
        // The parity with the interactive commands is carried by the characterization goldens, which the host driver runs for each claimed id; this test is about the undo of the cores.
        foreach ((string name, Func<ObjectsRig, (string Id, string? Arguments)> build) in UndoCases())
        {
            WithRig(rig =>
            {
                (string id, string? arguments) = build(rig);
                string before = rig.Dump();
                int stepsBefore = rig.UndoSteps;

                rig.Run(id, arguments).AssertCompleted(name);

                string after = rig.Dump();

                Assert.AreNotEqual(before, after, name + " changed the level.");
                Assert.AreEqual(stepsBefore + 1, rig.UndoSteps, name + " is one step.");

                rig.RunUi("edit.undo").AssertCompleted(name);

                // The undo of a move to another room puts the object back at the end of the list of its old room, which is how the old command always undid it.
                if (name == "move to room")
                    Assert.IsTrue(rig.List(0).Objects.Any(item => item.LuaName == "door_main"), name + ": the object is back in its room.");
                else
                    Assert.AreEqual(before, rig.Dump(), name + ": the undo restores the level.");

                rig.RunUi("edit.redo").AssertCompleted(name);

                Assert.AreEqual(after, rig.Dump(), name + ": the redo restores the change.");
            });
        }
    }

    [TestMethod]
    public void TheCoresAddEachKindOfObject_AndReportItsAddress()
    {
        WithRig(rig =>
        {
            foreach ((object arguments, string kind) in new (object, string)[]
            {
                (new { room = 0, x = 2, z = 1, kind = "camera" }, "camera"),
                (new { room = 0, x = 3, z = 1, kind = "flybyCamera" }, "flybyCamera"),
                (new { room = 0, x = 4, z = 1, kind = "sink" }, "sink"),
                (new { room = 0, x = 5, z = 1, kind = "memo" }, "memo"),
                (new { room = 0, x = 6, z = 1, kind = "soundSource" }, "soundSource"),
                (new { room = 0, x = 7, z = 1, kind = "boxVolume" }, "boxVolume"),
                (new { room = 0, x = 8, z = 1, kind = "sphereVolume" }, "sphereVolume"),
                (new { room = 0, x = 1, z = 2, kind = "moveable", itemId = 10 }, "moveable"),
                (new { room = 0, x = 1, z = 3, kind = "static", itemId = 3 }, "static"),
                (new { room = 0, x = 1, z = 6, kind = "ghostBlock" }, "ghostBlock")
            })
            {
                CommandRunResult run = rig.Run(ObjectsCommandIds.Add, Json(arguments));

                run.AssertCompleted(kind);

                ObjectResult added = run.ReadValue<ObjectResult>()!;

                Assert.AreEqual(kind, added.Object.Kind);
                Assert.AreEqual(0, added.Object.Room);
                Assert.AreEqual(kind is "moveable" or "static", added.Object.Missing, kind + ": the fixture has no wads, so an item is a missing object and the answer says so.");
                Assert.AreEqual(added.Fingerprint, rig.List(0).Fingerprint, kind + ": the answer carries the fingerprint of the list after the add.");
                Assert.AreEqual(kind, rig.List(0).Objects[added.Object.Index].Kind, kind);
            }

            // A flyby camera can follow another one of its sequence.
            ObjectListResult list = rig.List(0);
            ObjectResult follower = rig.Run(ObjectsCommandIds.Add, Json(new { room = 0, x = 2, z = 5, kind = "flybyCamera", after = Address(list, 7, list.Fingerprint) })).ReadValue<ObjectResult>()!;

            Assert.AreEqual("flybyCamera", follower.Object.Kind);
        });
    }

    [TestMethod]
    public void TheCoresRefuseWhatTheStateCannotTake_WithoutChangingAnything()
    {
        WithRig(rig =>
        {
            ObjectListResult list = rig.List(0);
            int portalIndex = list.Objects.First(item => item.Kind == "portal").Index;
            SectorArea ghostArea = list.Objects.First(item => item.Kind == "ghostBlock").Area!;

            foreach ((string id, object arguments, string message) in new (string, object, string)[]
            {
                (ObjectsCommandIds.Rotate, new { target = new { scriptId = 1 }, axis = "x", degrees = 5 }, "cannot be rotated"),
                (ObjectsCommandIds.Move, new { target = Address(list, portalIndex, list.Fingerprint), x = 8 }, "no position"),
                (ObjectsCommandIds.MoveToRoom, new { target = new { luaName = "door_main" }, room = 0 }, "Object is already in current room"),
                (ObjectsCommandIds.MoveToRoom, new { target = new { luaName = "door_main" }, room = FixtureLevel.FlippedSlot }, "You can't add moveables to a flipped room."),
                (ObjectsCommandIds.Rename, new { target = new { luaName = "door_main" }, name = "cam_one" }, "already used"),
                (ObjectsCommandIds.Add, new { room = 0, x = 1, z = 1, kind = "sprite" }, "Room sprite is not supported in current game version."),
                (ObjectsCommandIds.Add, new { room = FixtureLevel.FlippedSlot, x = 1, z = 1, kind = "moveable", itemId = 10 }, "You can't add moveables to a flipped room."),
                (ObjectsCommandIds.Add, new { room = 0, x = ghostArea.X0, z = ghostArea.Z0, kind = "ghostBlock" }, "You can't place two ghost blocks in one sector."),
                (ObjectsCommandIds.AddGhostBlocks, new { room = 0, area = new { x0 = ghostArea.X0, z0 = ghostArea.Z0, x1 = ghostArea.X0, z1 = ghostArea.Z0 } }, "No ghost blocks were added"),
                (ObjectsCommandIds.SplitSectorObject, new { target = new { luaName = "door_main" }, area = new { x0 = 1, z0 = 1, x1 = 1, z1 = 1 } }, "Only a portal, a trigger or a ghost block")
            })
            {
                string before = rig.Dump();
                CommandRunResult refused = rig.Run(id, Json(arguments));

                Assert.AreEqual(CommandRunOutcome.Unavailable, refused.Outcome, id + ": " + refused.Message);
                StringAssert.Contains(refused.Message, message, id);
                Assert.AreEqual(before, rig.Dump(), id + " changed nothing.");
            }
        });

        // The version of the level decides: the legacy game has no Lua names and no script ids.
        WithRig(
            rig =>
            {
                string before = rig.Dump();
                ObjectListResult list = rig.List(0);
                object door = Address(list, 0, list.Fingerprint);

                CommandRunResult refused = rig.Run(ObjectsCommandIds.AssignScriptId, Json(new { target = door }));

                Assert.AreEqual(CommandRunOutcome.Unavailable, refused.Outcome);
                StringAssert.Contains(refused.Message, "is not supported in current game version.");
                Assert.AreEqual(CommandRunOutcome.Unavailable, rig.Run(ObjectsCommandIds.Rename, Json(new { target = door, name = "x" })).Outcome);
                Assert.AreEqual(CommandRunOutcome.Unavailable, rig.Run(ObjectsCommandIds.GenerateLuaNames).Outcome);
                Assert.AreEqual(before, rig.Dump());
            },
            FixtureKind.Tr2);
    }

    [TestMethod]
    public void TheCoresRejectBadInputAsInvalidArguments()
    {
        WithRig(rig =>
        {
            string before = rig.Dump();
            ObjectListResult list = rig.List(0);

            foreach ((string id, object arguments) in new (string, object)[]
            {
                (ObjectsCommandIds.List, new { room = 99 }),
                (ObjectsCommandIds.Rotate, new { target = new { }, axis = "y", degrees = 1 }),
                (ObjectsCommandIds.Rotate, new { target = new { luaName = "nobody" }, axis = "y", degrees = 1 }),
                (ObjectsCommandIds.Rotate, new { target = new { scriptId = 4000 }, axis = "y", degrees = 1 }),
                (ObjectsCommandIds.Rotate, new { target = new { scriptId = 0, luaName = "door_main" }, axis = "y", degrees = 1 }),
                (ObjectsCommandIds.Rotate, new { target = new { room = 0, index = 0 }, axis = "y", degrees = 1 }),
                (ObjectsCommandIds.Rotate, new { target = new { room = 77, index = 0, fingerprint = list.Fingerprint }, axis = "y", degrees = 1 }),
                (ObjectsCommandIds.Rotate, new { target = new { luaName = "door_main" }, axis = "diagonal", degrees = 1 }),
                (ObjectsCommandIds.MoveToRoom, new { target = new { luaName = "door_main" }, room = 99 }),
                (ObjectsCommandIds.Add, new { room = 99, x = 1, z = 1, kind = "sink" }),
                (ObjectsCommandIds.Add, new { room = 0, x = 500, z = 1, kind = "sink" }),
                (ObjectsCommandIds.Add, new { room = 0, x = 1, z = 1, kind = "moveable" }),
                (ObjectsCommandIds.Add, new { room = 0, x = 1, z = 1, kind = "teapot" }),
                (ObjectsCommandIds.AddGhostBlocks, new { room = 0, area = new { x0 = 5, z0 = 5, x1 = 1, z1 = 1 } }),
                (ObjectsCommandIds.AddGhostBlocks, new { room = 0, area = new { x0 = 1, z0 = 1, x1 = 500, z1 = 1 } }),
                (ObjectsCommandIds.MoveLara, new { room = 0, x = -1, z = 0 }),
                (ObjectsCommandIds.Move, new { target = new { luaName = "door_main" } }),
                (ObjectsCommandIds.Rotate, new { target = new { luaName = "door_main" }, axis = "y", degrees = 0 }),
                (ObjectsCommandIds.ColorStaticMeshes, new { rooms = new[] { 99 } })
            })
            {
                CommandRunResult run = rig.Run(id, Json(arguments));

                Assert.AreEqual(CommandRunOutcome.InvalidArguments, run.Outcome, id + " " + Json(arguments) + ": " + run.Message);
            }

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, rig.Run(ObjectsCommandIds.Rotate).Outcome, "A core with required arguments does not run without them.");
            Assert.AreEqual(before, rig.Dump());
        });
    }

    [TestMethod]
    public void TheNamesAndScriptIdsOfTheCoresWork()
    {
        WithRig(rig =>
        {
            // Rename: the old name is gone, the new one addresses the object.
            ObjectResult renamed = rig.Run(ObjectsCommandIds.Rename, Json(new { target = new { luaName = "door_main" }, name = "door_side" })).ReadValue<ObjectResult>()!;

            Assert.AreEqual("door_side", renamed.Object.LuaName);
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, rig.Run(ObjectsCommandIds.Rotate, Json(new { target = new { luaName = "door_main" }, axis = "y", degrees = 1 })).Outcome);
            rig.Run(ObjectsCommandIds.Rotate, Json(new { target = new { luaName = "door_side" }, axis = "y", degrees = 1 })).AssertCompleted();

            // A script id: the sink has none yet, and the id then addresses it. Only a TRNG level has them.
            rig.Workspace.Level.Settings.GameVersion = TRVersion.Game.TRNG;

            ObjectListResult list = rig.List(0);
            ObjectSummary sink = list.Objects.First(item => item.Kind == "sink");

            Assert.IsNull(sink.ScriptId);

            ObjectResult assigned = rig.Run(ObjectsCommandIds.AssignScriptId, Json(new { target = Address(list, sink.Index, list.Fingerprint) })).ReadValue<ObjectResult>()!;

            Assert.IsNotNull(assigned.Object.ScriptId);
            rig.Run(ObjectsCommandIds.Move, Json(new { target = new { scriptId = assigned.Object.ScriptId }, y = 8 })).AssertCompleted();

            // The sink had no Lua name; it has one now.
            rig.Workspace.Level.Settings.GameVersion = TRVersion.Game.TombEngine;

            Assert.IsNull(sink.LuaName);

            GenerateLuaNamesResult generated = rig.Run(ObjectsCommandIds.GenerateLuaNames).ReadValue<GenerateLuaNamesResult>()!;

            Assert.IsTrue(generated.Offered > 0);
            Assert.IsNotNull(rig.List(0).Objects.First(item => item.Kind == "sink").LuaName);
        });
    }

    [TestMethod]
    public void TheDeleteCoreCountsTheTriggersThatPointedAtTheObject_AndShowsNothing()
    {
        WithRig(rig =>
        {
            var toasts = new List<string>();

            rig.Workspace.Hear(eventObject =>
            {
                if (eventObject is NotificationPostedMessage message)
                    toasts.Add(message.Text);
            });

            // The switch trigger of the fixture points at the door.
            int triggersBefore = rig.Workspace.Level.ExistingRooms.Sum(room => room.Triggers.Count());
            int stepsBefore = rig.UndoSteps;

            Assert.IsNotNull(rig.Handles.SwitchTrigger.Room);

            DeleteObjectResult deleted = rig.Run(ObjectsCommandIds.Delete, Json(new { target = new { luaName = "door_main" } })).ReadValue<DeleteObjectResult>()!;
            int triggersAfter = rig.Workspace.Level.ExistingRooms.Sum(room => room.Triggers.Count());

            Assert.IsTrue(deleted.RemovedTriggers >= 1);
            Assert.AreEqual(triggersBefore - triggersAfter, deleted.RemovedTriggers, "The answer counts exactly the triggers that went.");
            Assert.IsNull(rig.Handles.SwitchTrigger.Room, "The trigger that pointed at the door is gone.");
            Assert.AreEqual(stepsBefore + 1, rig.UndoSteps, "The object and its triggers are one step.");
            Assert.AreEqual(0, toasts.Count, "The count is in the answer, not in a toast.");
            Assert.AreEqual(deleted.Fingerprint, rig.List(0).Fingerprint);

            rig.RunUi("edit.undo").AssertCompleted();

            Assert.AreEqual(triggersBefore, rig.Workspace.Level.ExistingRooms.Sum(room => room.Triggers.Count()), "The undo brings the triggers back.");
            Assert.IsNotNull(rig.Handles.SwitchTrigger.Room);
        });
    }

    [TestMethod]
    public void TwoObjectsAtOnePositionAreToldApart_SoADeleteAndAddOrAMoveAndUndoOutdatesTheAddress()
    {
        const string AddSink = """{"room": 0, "x": 1, "z": 1, "kind": "sink"}""";

        // Delete one of two sinks in a sector and add another: the kinds and positions of the list are the same as before, the objects are not.
        WithRig(rig =>
        {
            rig.Run(ObjectsCommandIds.Add, AddSink).AssertCompleted();
            rig.Run(ObjectsCommandIds.Add, AddSink).AssertCompleted();

            ObjectListResult stale = rig.List(0);
            ObjectSummary[] pair = [.. stale.Objects.Where(item => item.Kind == "sink").GroupBy(item => item.Position).First(group => group.Count() == 2)];

            rig.Run(ObjectsCommandIds.Delete, Json(new { target = Address(stale, pair[0].Index, stale.Fingerprint) })).AssertCompleted();
            rig.Run(ObjectsCommandIds.Add, AddSink).AssertCompleted();

            ObjectListResult current = rig.List(0);
            string before = rig.Dump();

            CollectionAssert.AreEqual(
                stale.Objects.Select(item => (item.Kind, item.Position)).ToArray(),
                current.Objects.Select(item => (item.Kind, item.Position)).ToArray(),
                "Kinds and positions alone cannot tell the two lists apart.");
            Assert.AreNotEqual(stale.Fingerprint, current.Fingerprint, "The identity of the objects does.");

            CommandRunResult refused = rig.Run(ObjectsCommandIds.Delete, Json(new { target = Address(stale, pair[1].Index, stale.Fingerprint) }));

            Assert.AreEqual(CommandRunOutcome.Unavailable, refused.Outcome);
            Assert.AreEqual("the room changed; list again", refused.Message);
            Assert.AreEqual(before, rig.Dump());
        });

        // Move one of two sinks to another room and undo: the undo puts it back at the end of the list, which swaps the two.
        WithRig(rig =>
        {
            rig.Run(ObjectsCommandIds.Add, AddSink).AssertCompleted();
            rig.Run(ObjectsCommandIds.Add, AddSink).AssertCompleted();

            ObjectListResult stale = rig.List(0);
            ObjectSummary[] pair = [.. stale.Objects.Where(item => item.Kind == "sink").GroupBy(item => item.Position).First(group => group.Count() == 2)];

            rig.Run(ObjectsCommandIds.MoveToRoom, Json(new { target = Address(stale, pair[0].Index, stale.Fingerprint), room = 1 })).AssertCompleted();
            rig.RunUi("edit.undo").AssertCompleted();

            ObjectListResult current = rig.List(0);

            CollectionAssert.AreEqual(
                stale.Objects.Select(item => (item.Kind, item.Position)).ToArray(),
                current.Objects.Select(item => (item.Kind, item.Position)).ToArray());
            Assert.AreNotEqual(stale.Fingerprint, current.Fingerprint);

            CommandRunResult refused = rig.Run(ObjectsCommandIds.Rotate, Json(new { target = Address(stale, pair[0].Index, stale.Fingerprint), axis = "y", degrees = 5 }));

            Assert.AreEqual(CommandRunOutcome.Unavailable, refused.Outcome);
        });
    }

    [TestMethod]
    public void TheSplitCoreAnswersWithThePieceItselfEvenWhenAnotherTriggerHasTheSameArea()
    {
        WithRig(rig =>
        {
            Room hall = rig.Handles.Hall;
            var other = new TriggerInstance(new RectangleInt2(6, 2, 6, 2))
            {
                TriggerType = TriggerType.Pad,
                TargetType = TriggerTargetType.FlipEffect,
                Target = new TriggerParameterUshort(160),
                Timer = new TriggerParameterUshort(0)
            };

            hall.AddObject(rig.Workspace.Level, other);

            ObjectResult piece = rig.Run(ObjectsCommandIds.SplitSectorObject, Json(new { target = Target(rig.Workspace, rig.Handles.SwitchTrigger), area = new { x0 = 6, z0 = 2, x1 = 6, z1 = 2 } })).ReadValue<ObjectResult>()!;
            ObjectInstance named = rig.Workspace.Get<ObjectLookup>().Resolve(new ObjectTarget(0, piece.Object.Index, piece.Fingerprint));

            Assert.AreNotSame(other, named, "The trigger with the same area is not the piece.");
            Assert.IsNull(rig.Handles.SwitchTrigger.Room, "The trigger that was split is gone.");

            var trigger = (TriggerInstance)named;

            Assert.AreEqual(TriggerType.Switch, trigger.TriggerType, "The piece is a part of the trigger that was split.");
            Assert.AreEqual(new RectangleInt2(6, 2, 6, 2), trigger.Area);
            Assert.AreEqual(new SectorArea(6, 2, 6, 2), piece.Object.Area);
        });
    }

    [TestMethod]
    public void ALuaNameThatMoreThanOneObjectCarriesRefusesWithTheCountAndTheWayOut()
    {
        WithRig(rig =>
        {
            // A loaded level can carry a duplicate; the editor's own dialogs would not allow it.
            rig.Handles.Door.LuaName = "twin";
            rig.Handles.Camera.LuaName = "twin";

            string before = rig.Dump();
            CommandRunResult refused = rig.Run(ObjectsCommandIds.Rotate, Json(new { target = new { luaName = "twin" }, axis = "y", degrees = 5 }));

            Assert.AreEqual(CommandRunOutcome.Unavailable, refused.Outcome);
            Assert.AreEqual("2 objects have the Lua name twin; use room, index and fingerprint", refused.Message);
            Assert.AreEqual(before, rig.Dump());

            // The address by room, index and fingerprint still names one object.
            ObjectListResult list = rig.List(0);

            rig.Run(ObjectsCommandIds.Rotate, Json(new { target = Address(list, 0, list.Fingerprint), axis = "y", degrees = 5 })).AssertCompleted();
        });
    }

    [TestMethod]
    public void TheRenameAndTheScriptIdAreUndoSteps_ForTheUserAndForAnAgent()
    {
        WithRig(rig =>
        {
            ObjectProperties objects = rig.Workspace.Get<ObjectProperties>();
            PositionAndScriptBasedObjectInstance door = rig.Workspace.Level.GetAllObjects().OfType<PositionAndScriptBasedObjectInstance>().Single(static item => item.LuaName == "door_main");

            objects.Rename(door, "door_side");

            Assert.AreEqual("door_side", door.LuaName);
            Assert.AreEqual(1, rig.UndoSteps, "The rename of the user is a step.");

            rig.Workspace.Level.Settings.GameVersion = TRVersion.Game.TRNG;
            objects.AssignScriptId(rig.Handles.Sink);

            Assert.IsNotNull(rig.Handles.Sink.ScriptId);
            Assert.AreEqual(2, rig.UndoSteps, "The script id of the user is a step.");

            objects.AssignScriptId(rig.Handles.Sink);

            Assert.AreEqual(2, rig.UndoSteps, "An object that has a script id keeps it, so nothing changes.");

            rig.Workspace.Level.Settings.GameVersion = TRVersion.Game.TombEngine;

            rig.Run(ObjectsCommandIds.Rename, Json(new { target = new { luaName = "door_side" }, name = "door_side" })).AssertCompleted();

            Assert.AreEqual(2, rig.UndoSteps, "A rename to the name that the object has changes nothing.");

            rig.Run(ObjectsCommandIds.Rename, Json(new { target = new { luaName = "door_side" }, name = "door_main" })).AssertCompleted();

            Assert.AreEqual(3, rig.UndoSteps, "The rename of an agent is a step.");

            rig.Workspace.Undo.Undo();
            rig.Workspace.Undo.Undo();

            Assert.IsNull(rig.Handles.Sink.ScriptId);

            rig.Workspace.Undo.Undo();

            Assert.AreEqual("door_main", door.LuaName);
        });
    }

    [TestMethod]
    public void EveryCoreRunsWithStrictDialogs_AndShowsNothingWhetherItSucceedsRefusesOrFails()
    {
        foreach ((string id, CommandRunOutcome outcome, Func<Workspace, FixtureHandles, string?> arguments) in StrictCases())
        {
            StrictCoreRun run = RunStrict(id, arguments, Characterization.Selection.InSectors);

            Assert.AreEqual(outcome, run.Result.Outcome, id + ": " + run.Result.Message);
            run.AssertShowedNothing(id);

            if (outcome != CommandRunOutcome.Completed)
                Assert.IsFalse(run.ChangedLevel, id + " changed nothing.");
        }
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
                Assert.AreEqual(CommandRunOutcome.Completed, rig.RunUi(id).Outcome, id);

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

            Assert.AreEqual(CommandRunOutcome.Completed, rig.RunUi("AssignAndClipboardScriptId").Outcome);
            CollectionAssert.AreEqual(new[] { (PopupType.Warning, "Select an object first.") }, toasts, "A TRNG level has script ids.");
        });
    }

    [TestMethod]
    public void TheEditOfAnObjectIsReadBackByGet_AndAKindOrVersionThatLacksAValueIsRefusedWithTheValuesItHas()
    {
        WithRig(rig =>
        {
            ObjectEditResult door = rig.Run(ObjectsCommandIds.Edit, Json(new { target = new { luaName = "door_main" }, ocb = 7, codeBits = 3, invisible = true, clearBody = true, color = new { r = 1.5f, g = 1.0f, b = 0.5f } }))
                .ReadValue<ObjectEditResult>()!;

            CollectionAssert.AreEquivalent(new[] { "ocb", "codeBits", "invisible", "clearBody", "color" }, door.Changed.ToArray());

            ObjectDetailsResult read = rig.Run(ObjectsCommandIds.Get, Json(new { target = new { luaName = "door_main" } })).ReadValue<ObjectDetailsResult>()!;

            Assert.AreEqual((short)7, read.Item!.Ocb);
            Assert.AreEqual(3, read.Item.CodeBits);
            Assert.AreEqual(true, read.Item.Invisible);
            Assert.AreEqual(true, read.Item.ClearBody);
            Assert.AreEqual(1.5f, read.Color!.R);
            Assert.AreEqual(read, door.Object, "The answer of the edit is the object as objects.get reads it.");

            int steps = rig.UndoSteps;

            Assert.AreEqual(0, rig.Run(ObjectsCommandIds.Edit, Json(new { target = new { luaName = "door_main" }, ocb = 7 })).ReadValue<ObjectEditResult>()!.Changed.Count);
            Assert.AreEqual(steps, rig.UndoSteps, "An edit to the values that the object has makes no step.");

            ObjectDetailsResult statue = rig.Run(ObjectsCommandIds.Edit, Json(new { target = Target(rig.Workspace, rig.Handles.Statue), scale = 2.5f })).ReadValue<ObjectEditResult>()!.Object;

            Assert.AreEqual(2.5f, statue.Scale);

            ObjectDetailsResult memo = rig.Run(ObjectsCommandIds.Edit, Json(new { target = Target(rig.Workspace, rig.Handles.Memo), text = "A new note", alwaysDisplay = false })).ReadValue<ObjectEditResult>()!.Object;

            Assert.AreEqual("A new note", memo.Memo!.Text);
            Assert.IsFalse(memo.Memo.AlwaysDisplay);

            ObjectDetailsResult sound = rig.Run(ObjectsCommandIds.Edit, Json(new { target = Target(rig.Workspace, rig.Handles.SoundSource), playMode = "onlyInBaseRoom" })).ReadValue<ObjectEditResult>()!.Object;

            Assert.AreEqual(SoundSourcePlayMode.OnlyInBaseRoom, sound.SoundSource!.PlayMode);

            ObjectDetailsResult portal = rig.Run(ObjectsCommandIds.Edit, Json(new { target = Target(rig.Workspace, rig.Handles.WallPortal), opacity = "solidFaces", mirror = true })).ReadValue<ObjectEditResult>()!.Object;

            Assert.AreEqual(PortalOpacity.SolidFaces, portal.Portal!.Opacity);
            Assert.IsTrue(portal.Portal.Mirror);

            string before = rig.Dump();
            CommandRunResult staticOcb = rig.Run(ObjectsCommandIds.Edit, Json(new { target = Target(rig.Workspace, rig.Handles.Statue), ocb = 1 }));
            CommandRunResult light = rig.Run(ObjectsCommandIds.Edit, Json(new { target = Target(rig.Workspace, rig.Handles.Light), ocb = 1 }));
            CommandRunResult foreign = rig.Run(ObjectsCommandIds.Edit, Json(new { target = new { luaName = "door_main" }, text = "x", scale = 2 }));

            Assert.AreEqual(CommandRunOutcome.Unavailable, staticOcb.Outcome);
            StringAssert.Contains(staticOcb.Message, "TRNG");
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, light.Outcome);
            StringAssert.Contains(light.Message, "lights.edit");
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, foreign.Outcome);
            StringAssert.Contains(foreign.Message, "ocb, codeBits, invisible, clearBody, color");
            Assert.AreEqual(before, rig.Dump(), "The refused edits changed nothing.");
        });
    }

    [TestMethod]
    public void TheCornersOfAGhostBlockAndTheReflectionsOfAPortalAreEditedAndReadBack()
    {
        WithRig(rig =>
        {
            ObjectEditResult ghost = rig.Run(ObjectsCommandIds.Edit, Json(new { target = Target(rig.Workspace, rig.Handles.Ghost), floorCorners = new { xnZn = 256, xpZp = -256 }, ceilingCorners = new { xpZn = -512 } }))
                .ReadValue<ObjectEditResult>()!;

            CollectionAssert.AreEquivalent(new[] { "floorCorners", "ceilingCorners" }, ghost.Changed.ToArray());
            Assert.AreEqual(256, ghost.Object.GhostBlock!.Floor.XnZn);
            Assert.AreEqual(-256, ghost.Object.GhostBlock.Floor.XpZp);
            Assert.AreEqual(-512, ghost.Object.GhostBlock.Ceiling.XpZn);
            Assert.AreEqual(ghost.Object, rig.Run(ObjectsCommandIds.Get, Json(new { target = Target(rig.Workspace, rig.Handles.Ghost) })).ReadValue<ObjectDetailsResult>()!);

            ObjectEditResult portal = rig.Run(ObjectsCommandIds.Edit, Json(new { target = Target(rig.Workspace, rig.Handles.WallPortal), mirror = true, reflectLara = false, reflectLights = false }))
                .ReadValue<ObjectEditResult>()!;

            CollectionAssert.AreEquivalent(new[] { "mirror", "reflectLara", "reflectLights" }, portal.Changed.ToArray());
            Assert.AreEqual(new PortalReflections(false, true, true, true, false), portal.Object.Portal!.Reflections);

            int steps = rig.UndoSteps;

            rig.RunUi("edit.undo").AssertCompleted();

            Assert.AreEqual(new PortalReflections(true, true, true, true, true), rig.Run(ObjectsCommandIds.Get, Json(new { target = Target(rig.Workspace, rig.Handles.WallPortal) })).ReadValue<ObjectDetailsResult>()!.Portal!.Reflections,
                "One undo step takes back the mirror and the reflections together.");
            Assert.AreEqual(steps - 1, rig.UndoSteps);
        });
    }

    [TestMethod]
    public void AGhostBlockIsMadeWithADiagonalStepAndTurnedIntoAWallHalf_AndIsReadBack()
    {
        WithRig(rig =>
        {
            Room room = rig.Workspace.Level.Rooms[0];
            int x = Enumerable.Range(1, room.NumXSectors - 2).First(column => room.Sectors[column, 6] is { HasGhostBlock: false, IsAnyWall: false } sector && sector.Floor.DiagonalSplit == DiagonalSplit.None);
            rig.Run(ObjectsCommandIds.Add, Json(new { room = 0, x, z = 6, kind = "ghostBlock" })).AssertCompleted();
            GhostBlockInstance ghostBlock = room.Sectors[x, 6].GhostBlock;
            int steps = rig.UndoSteps;

            ObjectEditResult step = Edit(new { target = Target(rig.Workspace, ghostBlock), floorSplit = "xnZp", floorCorners = new { xnZn = 512, xnZp = 512, xpZp = 512 }, floorStepHalf = new { atLowXEnd = 256, atHighXEnd = 0 } });

            CollectionAssert.AreEquivalent(new[] { "floorSplit", "floorCorners", "floorStepHalf" }, step.Changed.ToArray());
            Assert.AreEqual(new GhostBlockDetails(new CornerOffsets(512, 0, 512, 512), new CornerOffsets(0, 0, 0, 0), null, DiagonalSplit.XnZp, null, new StepHalfHeights(256, 0)), step.Object.GhostBlock);
            Assert.AreEqual(steps + 1, rig.UndoSteps, "One undo step.");
            Assert.AreEqual((512, 256), (ghostBlock.Floor.GetHeight(SectorEdge.XnZn), ghostBlock.Floor.GetHeight(SectorEdge.XnZn, SurfaceHalf.Step)));

            ObjectEditResult wall = Edit(new { target = Target(rig.Workspace, ghostBlock), wallHalf = true });

            CollectionAssert.AreEquivalent(new[] { "ceilingSplit", "wallHalf" }, wall.Changed.ToArray());
            Assert.IsTrue(ghostBlock.HasWallHalf);
            Assert.IsTrue(wall.Object.GhostBlock!.WallHalf);
            Assert.AreEqual(DiagonalSplit.XnZp, wall.Object.GhostBlock.CeilingSplit);
            Assert.AreEqual(wall.Object, rig.Run(ObjectsCommandIds.Get, Json(new { target = Target(rig.Workspace, ghostBlock) })).ReadValue<ObjectDetailsResult>()!);

            ObjectEditResult turned = Edit(new { target = Target(rig.Workspace, ghostBlock), ceilingSplit = "xpZn" });

            CollectionAssert.AreEquivalent(new[] { "floorSplit", "floorStepHalf", "ceilingSplit" }, turned.Changed.ToArray(), "The wall stands at one corner.");
            Assert.AreEqual(0, Edit(new { target = Target(rig.Workspace, ghostBlock), wallHalf = true, floorSplit = "xpZn" }).Changed.Count);

            ObjectEditResult plain = Edit(new { target = Target(rig.Workspace, ghostBlock), floorSplit = "none", ceilingSplit = "none", wallHalf = false });

            Assert.IsNull(plain.Object.GhostBlock!.FloorSplit);
            Assert.IsFalse(plain.Object.GhostBlock.WallHalf);
            Assert.IsFalse(ghostBlock.HasDiagonal);

            rig.RunUi("edit.undo").AssertCompleted();
            Assert.IsTrue(ghostBlock.HasWallHalf);

            ObjectEditResult Edit(object arguments) => rig.Run(ObjectsCommandIds.Edit, Json(arguments)).ReadValue<ObjectEditResult>()!;
        });
    }

    [TestMethod]
    public void ADiagonalOfAGhostBlockThatDoesNotFitIsRefusedOrNoted()
    {
        WithRig(rig =>
        {
            GhostBlockInstance ghostBlock = rig.Handles.Ghost;
            ghostBlock.SetShape(default, default, wallHalf: false);
            string before = rig.Dump();

            foreach ((object arguments, string expected) in new (object, string)[]
            {
                (new { target = Target(rig.Workspace, ghostBlock), wallHalf = true }, "needs a diagonal"),
                (new { target = Target(rig.Workspace, ghostBlock), wallHalf = true, floorSplit = "xnZp", ceilingSplit = "xpZn" }, "the same corner"),
                (new { target = Target(rig.Workspace, ghostBlock), floorStepHalf = new { atLowXEnd = 256, atHighXEnd = 0 } }, "no step half"),
                (new { target = Target(rig.Workspace, rig.Handles.WallPortal), wallHalf = true }, "has no wallHalf")
            })
            {
                CommandRunResult refused = rig.Run(ObjectsCommandIds.Edit, Json(arguments));

                Assert.AreEqual(CommandRunOutcome.InvalidArguments, refused.Outcome, expected);
                StringAssert.Contains(refused.Message, expected);
            }

            Assert.AreEqual(before, rig.Dump(), "The refused edits changed nothing.");

            // A drawn step along the other line, and then a drawn wall.
            ghostBlock.Sector.Floor = new SectorSurface { XnZp = 256, XpZp = 256, XnZn = 256, DiagonalSplit = DiagonalSplit.XnZp };
            StringAssert.Contains(Notes(new { target = Target(rig.Workspace, ghostBlock), floorSplit = "xpZp" })!.Single(), "along the other line than the drawn fold or step");
            Assert.IsNull(Notes(new { target = Target(rig.Workspace, ghostBlock), floorSplit = "xpZn" }));

            ghostBlock.Sector.Type = SectorType.Wall;
            StringAssert.Contains(Notes(new { target = Target(rig.Workspace, ghostBlock), floorSplit = "xnZp" })!.Single(), "drawn wall");

            IReadOnlyList<string>? Notes(object arguments) => rig.Run(ObjectsCommandIds.Edit, Json(arguments)).ReadValue<ObjectEditResult>()!.Notes;
        });
    }

    [TestMethod]
    public void AGhostBlockGoesOnADiagonalWallButNotInAFullWall_AndTheAnswerNamesTheCornerWithoutEffect()
    {
        WithRig(rig =>
        {
            Room room = rig.Workspace.Level.Rooms[0];

            // A full wall, a diagonal wall and a sector without a wall, side by side.
            int z = Enumerable.Range(1, room.NumZSectors - 2).First(row => Enumerable.Range(1, 3).All(x => !room.Sectors[x, row].HasGhostBlock && !room.Sectors[x, row].IsAnyWall));
            room.Sectors[1, z].Type = SectorType.Wall;
            room.Sectors[2, z].Type = SectorType.Wall;
            room.Sectors[2, z].Floor.DiagonalSplit = room.Sectors[2, z].Ceiling.DiagonalSplit = DiagonalSplit.XpZn;

            CommandRunResult refused = rig.Run(ObjectsCommandIds.Add, Json(new { room = 0, x = 1, z, kind = "ghostBlock" }));

            Assert.AreEqual(CommandRunOutcome.Unavailable, refused.Outcome);
            Assert.AreEqual("A full wall has no floor or ceiling for a ghost block. Make it a diagonal wall first.", refused.Message);

            AddGhostBlocksResult added = rig.Run(ObjectsCommandIds.AddGhostBlocks, Json(new { room = 0, area = new { x0 = 1, z0 = z, x1 = 3, z1 = z } })).ReadValue<AddGhostBlocksResult>()!;

            Assert.AreEqual(2, added.Added);
            Assert.IsFalse(room.Sectors[1, z].HasGhostBlock);

            GhostBlockInstance ghostBlock = room.Sectors[2, z].GhostBlock;
            ObjectEditResult edited = rig.Run(ObjectsCommandIds.Edit, Json(new { target = Target(rig.Workspace, ghostBlock), floorCorners = new { xpZn = 256 } })).ReadValue<ObjectEditResult>()!;

            Assert.AreEqual(256, edited.Object.GhostBlock!.Floor.XpZn, "The offset is kept.");
            Assert.AreEqual("xpZn", edited.Object.GhostBlock.CornersWithoutEffect);
            Assert.IsNull(rig.Run(ObjectsCommandIds.Get, Json(new { target = Target(rig.Workspace, room.Sectors[3, z].GhostBlock) })).ReadValue<ObjectDetailsResult>()!.GhostBlock!.CornersWithoutEffect);
        });
    }

    [TestMethod]
    [DataRow(1, 1, "Each sector of the area has one already.")]
    [DataRow(2, 2, "A full wall has no floor or ceiling for a ghost block. Make it a diagonal wall first.")]
    [DataRow(1, 2, "Each sector of the area has one already or is a full wall, which has no floor or ceiling for a ghost block.")]
    public void AnAreaThatTakesNoGhostBlockSaysWhy_ToTheAgentAndInTheEditor(int x0, int x1, string reason)
    {
        WithRig(rig =>
        {
            Room room = rig.Workspace.Level.Rooms[0];

            // A sector with a ghost block and a full wall, side by side.
            int z = Enumerable.Range(1, room.NumZSectors - 2).First(row => Enumerable.Range(1, 2).All(x => !room.Sectors[x, row].HasGhostBlock && !room.Sectors[x, row].IsAnyWall));
            room.AddObject(rig.Workspace.Level, new GhostBlockInstance { SectorPosition = new VectorInt2(1, z) });
            room.Sectors[2, z].Type = SectorType.Wall;

            CommandRunResult refused = rig.Run(ObjectsCommandIds.AddGhostBlocks, Json(new { room = 0, area = new { x0, z0 = z, x1, z1 = z } }));

            Assert.AreEqual(CommandRunOutcome.Unavailable, refused.Outcome);
            Assert.AreEqual("No ghost blocks were added. " + reason, refused.Message);

            var shown = new List<string>();

            rig.Workspace.Hear(obj =>
            {
                if (obj is NotificationPostedMessage message)
                    shown.Add(message.Text);
            });

            rig.Workspace.Get<RoomNavigation>().SelectRoom(room);
            rig.Workspace.Selection.SelectSectors(new SectorSelection { Region = new RectangleInt2(x0, z, x1, z) });
            rig.Workspace.Get<ObjectPlacementCommands>().AddGhostBlocksToSelection();

            CollectionAssert.AreEqual(new[] { refused.Message }, shown);
        });
    }

    [TestMethod]
    public void TheTrngFlagsOfAStaticMeshAreSetByName_AndTheScaleTakesTheBitsOfTheStandardFlags()
    {
        WithRig(rig =>
        {
            rig.Workspace.Level.Settings.GameVersion = TRVersion.Game.TRNG;

            object statue = Target(rig.Workspace, rig.Handles.Statue);
            ObjectEditResult flags = rig.Run(ObjectsCommandIds.Edit, Json(new { target = statue, ngFlags = new { disableCollision = true, hardShatter = true } })).ReadValue<ObjectEditResult>()!;

            CollectionAssert.AreEqual(new[] { "ngFlags" }, flags.Changed.ToArray());
            Assert.AreEqual((short)(2 | 4 | 1024), flags.Object.Item!.Ocb, "The bit that the statue has and that no flag names stays.");
            Assert.IsTrue(flags.Object.Item.NgFlags!.DisableCollision);
            Assert.IsTrue(flags.Object.Item.NgFlags.HardShatter);
            Assert.IsFalse(flags.Object.Item.NgFlags.Scalable);

            ObjectEditResult scaled = rig.Run(ObjectsCommandIds.Edit, Json(new { target = Target(rig.Workspace, rig.Handles.Statue), ngFlags = new { scale = 150 } })).ReadValue<ObjectEditResult>()!;

            Assert.IsTrue(scaled.Object.Item!.NgFlags!.Scalable);
            Assert.AreEqual(150, scaled.Object.Item.NgFlags.Scale);
            Assert.IsFalse(scaled.Object.Item.NgFlags.DisableCollision, "The standard flags read false while the mesh is scalable.");

            string before = rig.Dump();
            CommandRunResult both = rig.Run(ObjectsCommandIds.Edit, Json(new { target = Target(rig.Workspace, rig.Handles.Statue), ocb = 1, ngFlags = new { hardShatter = true } }));
            CommandRunResult standard = rig.Run(ObjectsCommandIds.Edit, Json(new { target = Target(rig.Workspace, rig.Handles.Statue), ngFlags = new { hardShatter = true } }));
            CommandRunResult tooLarge = rig.Run(ObjectsCommandIds.Edit, Json(new { target = Target(rig.Workspace, rig.Handles.Statue), ngFlags = new { scale = 1024 } }));

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, both.Outcome, both.Message);
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, standard.Outcome, standard.Message);
            StringAssert.Contains(standard.Message, "scalable: false");
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, tooLarge.Outcome, tooLarge.Message);
            Assert.AreEqual(before, rig.Dump(), "The refused edits changed nothing.");

            ObjectEditResult raw = rig.Run(ObjectsCommandIds.Edit, Json(new { target = Target(rig.Workspace, rig.Handles.Statue), ocb = 8 })).ReadValue<ObjectEditResult>()!;

            Assert.IsTrue(raw.Object.Item!.NgFlags!.GlassTransparency, "A raw OCB still works and reads back by name.");
        });
    }

    // By hand the palette and the color command color a room sprite in every version that has them, whatever the game makes of it.
    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TR3X)]
    public void TheTintOfARoomSpriteIsSetWithItsFrame_AndUndoneInOneStep(TRVersion.Game game)
    {
        WithRig(rig =>
        {
            LevelSettings settings = rig.Workspace.Level.Settings;

            settings.GameVersion = game;

            var wad = new Wad2 { GameVersion = game };
            var sequence = new WadSpriteSequence(new WadSpriteSequenceId(1));

            sequence.Sprites.Add(new WadSprite { Texture = new WadTexture(ImageC.Red) });
            sequence.Sprites.Add(new WadSprite { Texture = new WadTexture(ImageC.Black) });
            wad.SpriteSequences.Add(sequence.Id, sequence);
            settings.Wads.Insert(0, InMemoryWad.Create(wad));

            var sprite = new SpriteInstance { Sequence = 1 };

            rig.Workspace.Room.AddObject(rig.Workspace.Level, sprite);

            string before = rig.Dump();
            CommandRunResult run = rig.Run(ObjectsCommandIds.Edit, Json(new { target = Target(rig.Workspace, sprite), spriteFrame = 1, color = new { r = 1.5f, g = 0.5f, b = 0.25f } }));

            Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);

            ObjectEditResult edited = run.ReadValue<ObjectEditResult>()!;

            CollectionAssert.AreEqual(new[] { "spriteFrame", "color" }, edited.Changed.ToArray());
            Assert.AreEqual((1, new Vector3(1.5f, 0.5f, 0.25f)), (sprite.Frame, sprite.Color));

            rig.Workspace.Undo.Undo();
            Assert.AreEqual((0, Vector3.One), (sprite.Frame, sprite.Color));
            Assert.AreEqual(before, rig.Dump());

            rig.Workspace.Undo.Redo();
            Assert.AreEqual((1, new Vector3(1.5f, 0.5f, 0.25f)), (sprite.Frame, sprite.Color));

            CommandRunResult tooBright = rig.Run(ObjectsCommandIds.Edit, Json(new { target = Target(rig.Workspace, sprite), color = new { r = 3.0f, g = 1.0f, b = 1.0f } }));

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, tooBright.Outcome, tooBright.Message);

            // The wads need not have the picture for its color to change.
            settings.Wads.RemoveAt(0);
            run = rig.Run(ObjectsCommandIds.Edit, Json(new { target = Target(rig.Workspace, sprite), color = new { r = 1.0f, g = 1.0f, b = 1.0f } }));

            Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);
            Assert.AreEqual(Vector3.One, sprite.Color);
        });
    }

    [TestMethod]
    public void TheLuaPropertiesOfAMoveableAreSetAsTheirTypesTakeThem_ReadBack_AndUndoneInOneStep()
    {
        LuaPropertyDefinition speed = DoorLuaCatalog.Speed;
        var mode = new LuaPropertyDefinition { InternalName = "Mode", DisplayName = "Mode", Type = LuaPropertyType.Enum, DefaultValue = "0", EnumValues = ["Off", "Slow", "Fast"] };
        var byOcb = new LuaPropertyDefinition { InternalName = "Range", DisplayName = "Range", Type = LuaPropertyType.Float, DefaultValue = "1", ReplacesOCB = true };

        using IDisposable catalog = DoorLuaCatalog.Use(speed, mode, byOcb);

        WithRig(rig =>
        {
            LuaPropertiesResult read = rig.Run(ObjectsCommandIds.GetLuaProperties, Json(new { target = new { luaName = "door_main" } })).ReadValue<LuaPropertiesResult>()!;

            CollectionAssert.AreEqual(new[] { "Speed", "Mode", "Range" }, read.Properties.Select(static entry => entry.Name).ToArray());
            Assert.IsFalse(read.Properties[0].IsSet);
            Assert.AreEqual("5", read.Properties[0].Value);

            int steps = rig.UndoSteps;
            SetLuaPropertiesResult set = rig.Run(ObjectsCommandIds.SetLuaProperties, Json(new { target = new { luaName = "door_main" }, values = new[] { new { name = "speed", value = "8" }, new { name = "Mode", value = "fast" } } }))
                .ReadValue<SetLuaPropertiesResult>()!;

            CollectionAssert.AreEqual(new[] { "Speed", "Mode" }, set.Changed.ToArray());
            Assert.AreEqual("8", set.Properties.Properties[0].Value);
            Assert.AreEqual("2", set.Properties.Properties[1].Value);
            Assert.AreEqual(steps + 1, rig.UndoSteps, "One undo step.");

            // The answers hold lists, so they are compared as an agent reads them.
            LuaPropertiesResult readBack = rig.Run(ObjectsCommandIds.GetLuaProperties, Json(new { target = new { luaName = "door_main" } })).ReadValue<LuaPropertiesResult>()!;

            Assert.AreEqual(Json(set.Properties), Json(readBack), "The answer of the edit is what the read answers.");

            string before = rig.Dump();
            CommandRunResult outOfRange = rig.Run(ObjectsCommandIds.SetLuaProperties, Json(new { target = new { luaName = "door_main" }, values = new[] { new { name = "Speed", value = "11" } } }));
            CommandRunResult unknown = rig.Run(ObjectsCommandIds.SetLuaProperties, Json(new { target = new { luaName = "door_main" }, values = new[] { new { name = "Nope", value = "1" } } }));
            CommandRunResult overridden = rig.Run(ObjectsCommandIds.SetLuaProperties, Json(new { target = new { luaName = "door_main" }, values = new[] { new { name = "Range", value = "2" } } }));

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, outOfRange.Outcome, outOfRange.Message);
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, unknown.Outcome, unknown.Message);
            StringAssert.Contains(unknown.Message, "Speed, Mode, Range");

            Assert.AreEqual(CommandRunOutcome.Unavailable, overridden.Outcome, "The door has OCB 5, which overrides Range: " + overridden.Message);

            Assert.AreEqual(before, rig.Dump(), "The refused changes changed nothing.");

            rig.RunUi("edit.undo").AssertCompleted();

            Assert.IsFalse(rig.Run(ObjectsCommandIds.GetLuaProperties, Json(new { target = new { luaName = "door_main" } })).ReadValue<LuaPropertiesResult>()!.Properties[0].IsSet);
        });
    }

    [TestMethod]
    public void ADuplicateCopiesEveryPropertyButTheTriggersAndTheNames_AndAnswersTheCopies()
    {
        WithRig(rig =>
        {
            DuplicateObjectResult result = rig.Run(
                ObjectsCommandIds.Duplicate,
                Json(new { target = new { luaName = "door_main" }, placements = new object[] { new { room = 0, x = 1, z = 1 }, new { room = 1, x = 2, z = 2, height = 256 } } }))
                .ReadValue<DuplicateObjectResult>()!;

            Assert.AreEqual(2, result.Copies.Count);
            Assert.AreEqual(0, result.Copies[0].Object.Room);
            Assert.AreEqual(1, result.Copies[1].Object.Room);

            var original = (MoveableInstance)rig.Handles.Get("Door");

            foreach (ObjectResult copy in result.Copies)
            {
                ObjectDetailsResult read = rig.Run(ObjectsCommandIds.Get, Json(new { target = new { room = copy.Object.Room, index = copy.Object.Index, fingerprint = copy.Fingerprint } })).ReadValue<ObjectDetailsResult>()!;

                Assert.AreEqual(original.Ocb, read.Item!.Ocb);
                Assert.AreEqual(original.LuaProperties.Count, read.Item.LuaProperties.Count);
                Assert.AreNotEqual("door_main", read.Object.LuaName, "A copy gets a Lua name of its own.");
                Assert.AreEqual(0, read.TriggeredBy.Count, "The triggers are not copied.");
                Assert.AreEqual(original.RotationY, read.Rotation!.Y);
            }

            Room annex = rig.Workspace.Level.Rooms[1]!;
            var raised = (MoveableInstance)annex.Objects.Last(instance => instance is MoveableInstance);

            Assert.AreEqual(annex.GetFloorMidpointPosition(2, 2).Y + 256.0f, raised.Position.Y, "The height raises the copy above the floor.");
            Assert.AreNotSame(original.LuaProperties, raised.LuaProperties, "A copy has Lua properties of its own.");
        });
    }

    [TestMethod]
    public void AReplaceKeepsThePlaceAndTheTriggersOfEachObject_AndCanBeLimitedToRoomsAndAnOcb()
    {
        WithRig(rig =>
        {
            var door = (MoveableInstance)rig.Handles.Get("Door");
            Vector3 position = door.Position;

            ReplaceObjectsResult none = rig.Run(ObjectsCommandIds.Replace, Json(new { kind = "moveable", from = 10, to = 20, ocb = 6 })).ReadValue<ReplaceObjectsResult>()!;

            Assert.AreEqual(0, none.Replaced, "No moveable of id 10 has the OCB 6.");

            ReplaceObjectsResult outside = rig.Run(ObjectsCommandIds.Replace, Json(new { kind = "moveable", from = 10, to = 20, rooms = new[] { 1 } })).ReadValue<ReplaceObjectsResult>()!;

            Assert.AreEqual(0, outside.Replaced, "The door is not in room 1.");

            int triggers = rig.Run(ObjectsCommandIds.Get, Json(new { target = new { luaName = "door_main" } })).ReadValue<ObjectDetailsResult>()!.TriggeredBy.Count;
            ReplaceObjectsResult replaced = rig.Run(ObjectsCommandIds.Replace, Json(new { kind = "moveable", from = 10, to = 20, ocb = 5 })).ReadValue<ReplaceObjectsResult>()!;

            Assert.AreEqual(1, replaced.Replaced);
            Assert.AreEqual(1, replaced.Rooms);
            Assert.AreEqual((1, 0), (replaced.Objects.Count, replaced.More), "The one replaced object is listed.");
            Assert.AreEqual(20u, door.WadObjectId.TypeId);
            Assert.AreEqual(position, door.Position);
            Assert.AreEqual((short)5, door.Ocb, "The OCB is kept.");
            Assert.AreEqual(triggers, rig.Run(ObjectsCommandIds.Get, Json(new { target = new { luaName = "door_main" } })).ReadValue<ObjectDetailsResult>()!.TriggeredBy.Count, "The triggers stay.");
        });
    }

    private static IEnumerable<(string Name, Func<ObjectsRig, (string Id, string? Arguments)> Build)> UndoCases()
    {
        yield return ("rotate", rig => (ObjectsCommandIds.Rotate, Json(new { target = new { luaName = "door_main" }, axis = "y", degrees = 15 })));
        yield return ("rotate tilt", rig => (ObjectsCommandIds.Rotate, Json(new { target = new { luaName = "door_main" }, axis = "x", degrees = 15 })));
        yield return ("move", rig => (ObjectsCommandIds.Move, Json(new { target = new { luaName = "door_main" }, x = 8, y = 16, z = -8 })));
        yield return ("move to room", rig => (ObjectsCommandIds.MoveToRoom, Json(new { target = new { luaName = "door_main" }, room = 1 })));
        yield return ("add sink", rig => (ObjectsCommandIds.Add, Json(new { room = 0, x = 1, z = 1, kind = "sink" })));
        yield return ("add moveable", rig => (ObjectsCommandIds.Add, Json(new { room = 0, x = 1, z = 2, kind = "moveable", itemId = 10 })));
        yield return ("add static", rig => (ObjectsCommandIds.Add, Json(new { room = 0, x = 1, z = 3, kind = "static", itemId = 3 })));
        yield return ("add ghost block", rig => (ObjectsCommandIds.Add, Json(new { room = 0, x = 1, z = 6, kind = "ghostBlock" })));
        yield return ("add ghost blocks", rig => (ObjectsCommandIds.AddGhostBlocks, Json(new { room = 0, area = new { x0 = 2, z0 = 2, x1 = 5, z1 = 4 } })));
        yield return ("move lara", rig => (ObjectsCommandIds.MoveLara, Json(new { room = 0, x = 1, z = 1 })));
        yield return ("generate names", rig => (ObjectsCommandIds.GenerateLuaNames, null));
        yield return ("split trigger", rig => (ObjectsCommandIds.SplitSectorObject, Json(new { target = Target(rig.Workspace, rig.Handles.SwitchTrigger), area = new { x0 = 6, z0 = 2, x1 = 6, z1 = 2 } })));
        yield return ("delete object", rig => (ObjectsCommandIds.Delete, Json(new { target = new { luaName = "door_main" } })));
        yield return ("delete trigger", rig => (ObjectsCommandIds.Delete, Json(new { target = Target(rig.Workspace, rig.Handles.SwitchTrigger) })));
        yield return ("color static meshes", rig => (ObjectsCommandIds.ColorStaticMeshes, Json(new { rooms = new[] { 0 }, color = new { r = 1.0f, g = 0.0f, b = 0.0f } })));
        yield return ("edit moveable", rig => (ObjectsCommandIds.Edit, Json(new { target = new { luaName = "door_main" }, ocb = 7, codeBits = 31, invisible = true, clearBody = true, color = new { r = 1.5f, g = 1.0f, b = 0.5f } })));
        yield return ("edit static", rig => (ObjectsCommandIds.Edit, Json(new { target = Target(rig.Workspace, rig.Handles.Statue), color = new { r = 0.2f, g = 0.4f, b = 0.6f }, scale = 2.5f })));
        yield return ("edit sound source", rig => (ObjectsCommandIds.Edit, Json(new { target = Target(rig.Workspace, rig.Handles.SoundSource), playMode = "onlyInAlternateRoom" })));
        yield return ("edit memo", rig => (ObjectsCommandIds.Edit, Json(new { target = Target(rig.Workspace, rig.Handles.Memo), text = "A new note", alwaysDisplay = false })));
        yield return ("edit portal", rig => (ObjectsCommandIds.Edit, Json(new { target = Target(rig.Workspace, rig.Handles.WallPortal), opacity = "traversableFaces", mirror = true })));
        yield return ("duplicate", rig => (ObjectsCommandIds.Duplicate, Json(new { target = new { luaName = "door_main" }, placements = new object[] { new { room = 0, x = 1, z = 1 }, new { room = 1, x = 2, z = 2, height = 256 } } })));
        yield return ("replace", rig => (ObjectsCommandIds.Replace, Json(new { kind = "moveable", from = 10, to = 20 })));
        yield return ("edit ghost block corners", rig => (ObjectsCommandIds.Edit, Json(new { target = Target(rig.Workspace, rig.Handles.Ghost), floorCorners = new { xnZn = 256, xpZp = -256 }, ceilingCorners = new { xpZn = -512 } })));
        yield return ("set lua properties", rig => (ObjectsCommandIds.SetLuaProperties, Json(new { target = new { luaName = "door_main" }, values = new[] { new { name = "Speed", value = "8" } } })));
        yield return ("rename", rig => (ObjectsCommandIds.Rename, Json(new { target = new { luaName = "door_main" }, name = "door_side" })));
        yield return ("assign script id", rig => (ObjectsCommandIds.AssignScriptId, SinkInTrng(rig.Workspace, rig.Handles)));
        yield return ("add flyby camera between two others", rig => (ObjectsCommandIds.Add, Json(new { room = 0, x = 1, z = 1, kind = "flybyCamera", after = Target(rig.Workspace, rig.Handles.FlybyFirst) })));
        yield return ("edit portal reflections", rig => (ObjectsCommandIds.Edit, Json(new { target = Target(rig.Workspace, rig.Handles.WallPortal), mirror = true, reflectLara = false, reflectLights = false })));
    }

    internal static IEnumerable<(string Id, CommandRunOutcome Outcome, Func<Workspace, FixtureHandles, string?> Arguments)> StrictCases()
    {
        const CommandRunOutcome Done = CommandRunOutcome.Completed;

        yield return (ObjectsCommandIds.List, Done, (_, _) => Json(new { room = 0 }));
        yield return (ObjectsCommandIds.Rotate, Done, (_, _) => Json(new { target = new { luaName = "door_main" }, axis = "y", degrees = 15 }));
        yield return (ObjectsCommandIds.Move, Done, (_, _) => Json(new { target = new { luaName = "door_main" }, x = 8 }));
        yield return (ObjectsCommandIds.MoveToRoom, Done, (_, _) => Json(new { target = new { luaName = "door_main" }, room = 1 }));
        yield return (ObjectsCommandIds.Rename, Done, (_, _) => Json(new { target = new { luaName = "door_main" }, name = "door_side" }));
        yield return (ObjectsCommandIds.Add, Done, (_, _) => Json(new { room = 0, x = 1, z = 1, kind = "sink" }));
        yield return (ObjectsCommandIds.AddGhostBlocks, Done, (_, _) => Json(new { room = 0, area = new { x0 = 2, z0 = 2, x1 = 5, z1 = 4 } }));
        yield return (ObjectsCommandIds.MoveLara, Done, (_, _) => Json(new { room = 0, x = 1, z = 1 }));
        yield return (ObjectsCommandIds.AssignScriptId, Done, SinkInTrng);
        yield return (ObjectsCommandIds.GenerateLuaNames, Done, (_, _) => null);
        yield return (ObjectsCommandIds.SplitSectorObject, Done, (workspace, handles) => Json(new { target = Target(workspace, handles.SwitchTrigger), area = new { x0 = 6, z0 = 2, x1 = 6, z1 = 2 } }));
        yield return (ObjectsCommandIds.Delete, Done, (_, _) => Json(new { target = new { luaName = "door_main" } }));
        yield return (ObjectsCommandIds.ColorStaticMeshes, Done, (_, _) => Json(new { rooms = new[] { 0 } }));
        yield return (ObjectsCommandIds.Edit, Done, (_, _) => Json(new { target = new { luaName = "door_main" }, ocb = 9, invisible = true }));
        yield return (ObjectsCommandIds.Duplicate, Done, (_, _) => Json(new { target = new { luaName = "door_main" }, placements = new[] { new { room = 0, x = 1, z = 1 } } }));
        yield return (ObjectsCommandIds.Replace, Done, (_, _) => Json(new { kind = "static", from = 3, to = 5, rooms = new[] { 0 } }));
        yield return (ObjectsCommandIds.Edit, Done, (workspace, handles) => Json(new { target = Target(workspace, handles.Ghost), floorCorners = new { xnZn = 256 } }));
        yield return (ObjectsCommandIds.Edit, Done, (workspace, handles) => Json(new { target = Target(workspace, handles.WallPortal), reflectSprites = false }));
        yield return (ObjectsCommandIds.GetLuaProperties, Done, (_, _) => Json(new { target = new { luaName = "door_main" } }));
        yield return (ObjectsCommandIds.SetLuaProperties, Done, (_, _) => Json(new { target = new { luaName = "door_main" }, values = new[] { new { name = "Speed", value = "8" } } }));

        // A refusal of the state, bad input and a stale address: nothing is shown and nothing changes.
        yield return (ObjectsCommandIds.Add, CommandRunOutcome.Unavailable, (_, _) => Json(new { room = 0, x = 1, z = 1, kind = "sprite" }));
        yield return (ObjectsCommandIds.AssignScriptId, CommandRunOutcome.Unavailable, (workspace, handles) => Json(new { target = Target(workspace, handles.Sink) }));
        yield return (ObjectsCommandIds.Rotate, CommandRunOutcome.Unavailable, (_, _) => Json(new { target = new { scriptId = 1 }, axis = "x", degrees = 5 }));
        yield return (ObjectsCommandIds.Rotate, CommandRunOutcome.Unavailable, (_, _) => Json(new { target = new { room = 0, index = 0, fingerprint = "0000000000000000" }, axis = "y", degrees = 5 }));
        yield return (ObjectsCommandIds.Rotate, CommandRunOutcome.InvalidArguments, (_, _) => Json(new { target = new { luaName = "nobody" }, axis = "y", degrees = 5 }));
        yield return (ObjectsCommandIds.List, CommandRunOutcome.InvalidArguments, (_, _) => Json(new { room = 99 }));
        yield return (ObjectsCommandIds.Edit, CommandRunOutcome.Unavailable, (workspace, handles) => Json(new { target = Target(workspace, handles.Statue), ocb = 1 }));
        yield return (ObjectsCommandIds.Edit, CommandRunOutcome.InvalidArguments, (_, _) => Json(new { target = new { luaName = "door_main" }, text = "a moveable has no text" }));
        yield return (ObjectsCommandIds.Edit, CommandRunOutcome.InvalidArguments, (_, _) => Json(new { target = new { luaName = "door_main" } }));
        yield return (ObjectsCommandIds.Edit, CommandRunOutcome.InvalidArguments, (_, _) => Json(new { target = new { luaName = "door_main" }, codeBits = 32 }));
        yield return (ObjectsCommandIds.Duplicate, CommandRunOutcome.Unavailable, (workspace, handles) => Json(new { target = Target(workspace, handles.SwitchTrigger), placements = new[] { new { room = 0, x = 1, z = 1 } } }));
        yield return (ObjectsCommandIds.Duplicate, CommandRunOutcome.InvalidArguments, (_, _) => Json(new { target = new { luaName = "door_main" }, placements = new[] { new { room = 0, x = 1, z = 1 }, new { room = 0, x = 500, z = 1 } } }));
        yield return (ObjectsCommandIds.Replace, CommandRunOutcome.InvalidArguments, (_, _) => Json(new { kind = "moveable", from = 10, to = 10 }));
        yield return (ObjectsCommandIds.Replace, CommandRunOutcome.Unavailable, (_, _) => Json(new { kind = "static", from = 3, to = 5, ocb = 2 }));
        yield return (ObjectsCommandIds.Edit, CommandRunOutcome.Unavailable, (workspace, handles) => Json(new { target = Target(workspace, handles.Statue), ngFlags = new { hardShatter = true } }));
        yield return (ObjectsCommandIds.Edit, CommandRunOutcome.InvalidArguments, (workspace, handles) => Json(new { target = Target(workspace, handles.Ghost), reflectLara = true }));
        yield return (ObjectsCommandIds.SetLuaProperties, CommandRunOutcome.InvalidArguments, (_, _) => Json(new { target = new { luaName = "door_main" }, values = Array.Empty<object>() }));
        yield return (ObjectsCommandIds.SetLuaProperties, CommandRunOutcome.Unavailable, (workspace, handles) => Json(new { target = Target(workspace, handles.Light), values = new[] { new { name = "x", value = "1" } } }));
        yield return (ObjectsCommandIds.GetLuaProperties, CommandRunOutcome.Unavailable, (workspace, handles) => Json(new { target = Target(workspace, handles.Light) }));
    }

    // Only the TRNG games have script ids, and the fixture is a level of Tomb Engine.
    private static string SinkInTrng(Workspace workspace, FixtureHandles handles)
    {
        workspace.Level.Settings.GameVersion = TRVersion.Game.TRNG;

        return Json(new { target = Target(workspace, handles.Sink) });
    }

    private static string Json(object value)
        => JsonSerializer.Serialize(value, s_json);

    private static object Address(ObjectListResult list, int index, string fingerprint)
        => new { room = list.Room, index, fingerprint };

    private static object Target(Workspace workspace, ObjectInstance instance)
    {
        ObjectResult described = workspace.Get<ObjectLookup>().Describe(instance);

        return new { room = described.Object.Room, index = described.Object.Index, fingerprint = described.Fingerprint };
    }

    internal static StrictCoreRun RunStrict(string id, Func<Workspace, FixtureHandles, string?> arguments, Characterization.Selection selection)
    {
        using var strict = new DialogServiceScope(strict: true);

        CommandRunResult? result = null;
        var commandCase = new CommandCase("SwitchTool3", string.Empty, selection, Action: (workspace, handles) => result = HostRuns.Run(workspace, id, arguments(workspace, handles), null, strict.Messages, asAgent: true));

        return CommandRunner.Run(
            commandCase,
            execution => new StrictCoreRun(
                result ?? throw new InvalidOperationException("The command did not run: " + execution.Exception),
                execution.Messages,
                execution.RefusedWindows,
                strict.Calls,
                execution.DumpBefore,
                execution.DumpAfter));
    }

    [TestMethod]
    public void TheWholeLevelIsListedPageByPageWithTheFingerprintOfEachRoom_AndByLuaName()
    {
        WithRig(rig =>
        {
            ObjectListResult hall = rig.List(FixtureLevel.HallSlot);
            ObjectListResult first = Read(new { limit = 3 });
            ObjectListResult rest = Read(new { offset = 3, limit = 200 });
            ObjectListResult named = Read(new { luaName = "DOOR_" });

            Assert.IsNull(first.Room);
            Assert.IsNull(first.Fingerprint);
            Assert.AreEqual(3, first.Objects.Count);
            Assert.AreEqual(rest.Objects.Count + rest.Remaining, first.Remaining);
            Assert.IsTrue(rest.Rooms!.Count > 1);
            Assert.AreEqual(hall.Fingerprint, first.Rooms!.Single(static room => room.Room == FixtureLevel.HallSlot).Fingerprint);
            Assert.IsNull(hall.Remaining);

            ObjectSummary door = named.Objects.Single(static item => item.LuaName == "door_main");

            Assert.IsTrue(named.Objects.All(static item => item.LuaName!.Contains("door_", StringComparison.OrdinalIgnoreCase)));
            Assert.AreEqual(hall.Objects[0], door);
            Assert.IsNotNull(door.Ocb);
            Assert.IsNotNull(door.Rotation);
            Assert.IsNull(hall.Objects.First(static item => item.Kind == "portal").Ocb);

            ObjectListResult Read(object arguments)
            {
                CommandRunResult run = rig.Run(ObjectsCommandIds.List, Json(arguments));

                run.AssertCompleted();

                return run.ReadValue<ObjectListResult>()!;
            }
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

    /// <summary>A workspace over the fixture with a command host: the agent runner for the cores, the runner of the surfaces for the interactive ids and the undo.</summary>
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

        public CommandRunResult Run(string id, string? argumentsJson = null)
            => _rig.Host.CreateRunner().RunAsync(GroupHostRig.CreateRequest(id, argumentsJson)).GetAwaiter().GetResult();

        public CommandRunResult RunUi(string id, string? argumentsJson = null)
            => _rig.Run(id, argumentsJson);

        public ObjectListResult List(int room)
            => Run(ObjectsCommandIds.List, Json(new { room })).ReadValue<ObjectListResult>()!;

        public string Dump()
            => LevelTextDump.Create(Workspace.Level, LevelDumpOptions.WithoutUiState);

        public void Dispose()
            => _rig.Dispose();
    }
}

internal static class ObjectsCommandAssertions
{
    public static void AssertCompleted(this CommandRunResult result, string? what = null)
        => Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, (what is null ? string.Empty : what + ": ") + result.Message);
}
