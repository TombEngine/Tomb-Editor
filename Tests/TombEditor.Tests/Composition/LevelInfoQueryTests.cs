using CommandRunner = TombEditor.Tests.Characterization.CommandRunner;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.Numerics;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.LevelInfo;
using TombEditor.Commands.Objects;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The queries that read the level as a whole and one object in full (<c>level.summary</c>, <c>portals.list</c>, <c>triggers.list</c>, <c>lights.list</c>, <c>volumes.list</c>,
/// <c>eventSets.list</c>, <c>textures.list</c> and <c>objects.get</c>): the values that they answer on the fixture level, the addresses in their answers that the objects commands take, and the
/// fingerprints that follow a change.
/// </summary>
[TestClass]
[DoNotParallelize]
public class LevelInfoQueryTests
{
    private static readonly GroupCommandRow[] s_rows =
    [
        new(LevelInfoCommandIds.Summary, CommandKind.Query, "LevelInfo.Summary"),
        new(LevelInfoCommandIds.ListPortals, CommandKind.Query, "LevelInfo.ListPortals"),
        new(LevelInfoCommandIds.ListTriggers, CommandKind.Query, "LevelInfo.ListTriggers"),
        new(LevelInfoCommandIds.ListLights, CommandKind.Query, "LevelInfo.ListLights"),
        new(LevelInfoCommandIds.ListVolumes, CommandKind.Query, "LevelInfo.ListVolumes"),
        new(LevelInfoCommandIds.ListEventSets, CommandKind.Query, "LevelInfo.ListEventSets"),
        new(LevelInfoCommandIds.ListTextures, CommandKind.Query, "LevelInfo.ListTextures")
    ];

    [TestMethod]
    public void TheCoresOfTheGroupAreQueriesWithTheirEnglishTexts_AndTheGroupClaimsNoInteractiveCommand()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null, localized: true);

            GroupCommandRow.Verify(rig.Host, s_rows);
            Assert.AreEqual(0, rig.Services.GetServices<ICommandGroup>().OfType<LevelInfoCommandContributor>().Single().ClaimedIds.Count);
        });
    }

    [TestMethod]
    public void TheSummaryCountsTheRoomsAndTheObjectsOfTheLevel_AndNamesItsEngine()
    {
        (LevelSummaryResult summary, int objects, LevelSummaryResult afterChange) = WithFixture(static workspace =>
        {
            LevelSummaryResult first = Run<LevelSummaryResult>(workspace, LevelInfoCommandIds.Summary, null);
            int count = workspace.Level.ExistingRooms.Sum(static room => ObjectList.Of(room).Count);

            workspace.Level.Settings.DefaultAmbientLight = new Vector3(0.5f, 0.5f, 0.5f);

            return (first, count, Run<LevelSummaryResult>(workspace, LevelInfoCommandIds.Summary, null));
        });

        Assert.AreEqual(TRVersion.Game.TombEngine, summary.Engine);
        Assert.AreEqual(5, summary.Rooms);
        Assert.AreEqual(Level.MaxNumberOfRooms, summary.MaxRooms);
        CollectionAssert.AreEqual(new[] { 0 }, summary.FlipGroups.ToArray());
        Assert.IsNull(summary.LaraRoom, "The fixture has no Lara.");
        Assert.AreEqual(objects, summary.Objects.Sum(static kind => kind.Count), "Every object of every room is counted once.");
        Assert.AreEqual(2, summary.Objects.Single(static kind => kind.Kind == "flybyCamera").Count);
        Assert.AreEqual(1, summary.Textures);
        Assert.AreEqual(1, summary.AnimatedTextureSets);
        Assert.AreEqual(1, summary.VolumeEventSets);
        Assert.AreNotEqual(summary.Fingerprint, afterChange.Fingerprint, "The fingerprint follows a change of a setting that the summary holds.");
    }

    [TestMethod]
    public void TheTriggersOfARoomNameTheirTargetsByAddresses_ThatObjectsGetResolvesToTheTargetInFull()
    {
        (TriggerListResult triggers, ObjectDetailsResult door, string annexFingerprint) = WithFixture(static workspace =>
        {
            TriggerListResult list = Run<TriggerListResult>(workspace, LevelInfoCommandIds.ListTriggers, "{\"room\": 0}");
            TriggerParameter target = list.Triggers.Single(static entry => entry.Trigger.Type == TriggerType.Switch).Trigger.Target!;
            string json = "{\"target\": {\"room\": " + target.Object!.Room + ", \"index\": " + target.Object.Index + ", \"fingerprint\": \"" + target.Fingerprint + "\"}}";
            ObjectListResult annex = Run<ObjectListResult>(workspace, ObjectsCommandIds.List, "{\"room\": " + FixtureLevel.AnnexSlot + "}");

            return (list, Run<ObjectDetailsResult>(workspace, ObjectsCommandIds.Get, json), annex.Fingerprint);
        });

        Assert.IsTrue(triggers.Triggers.All(static entry => entry.Object.Room == FixtureLevel.HallSlot && entry.Object.Kind == "trigger"));
        Assert.AreEqual(5, triggers.Triggers.Count, "The fixture has five triggers in the hall and one in the annex.");

        TriggerDetails flipMap = triggers.Triggers.Single(static entry => entry.Trigger.TargetType == TriggerTargetType.FlipMap).Trigger;
        TriggerDetails text = triggers.Triggers.Single(static entry => entry.Trigger.TargetType == TriggerTargetType.VolumeEvent).Trigger;
        TriggerDetails effect = triggers.Triggers.Single(static entry => entry.Trigger.TargetType == TriggerTargetType.FlipEffect).Trigger;

        Assert.AreEqual((TriggerParameterKind.Room, (int?)FixtureLevel.UpperSlot), (flipMap.Target?.Kind, flipMap.Target?.Room));
        Assert.AreEqual((TriggerParameterKind.Text, "Trap events"), (text.Target?.Kind, text.Target?.Text));
        Assert.AreEqual("extra 'text'", text.Extra?.Text);
        Assert.AreEqual((TriggerParameterKind.Number, (int?)5), (effect.Target?.Kind, effect.Target?.Number));

        Assert.AreEqual("moveable", door.Object.Kind);
        Assert.AreEqual("door_main", door.Object.LuaName);
        Assert.AreEqual(10u, door.Item?.ItemId);
        Assert.AreEqual((short)5, door.Item?.Ocb);
        Assert.AreEqual(new ColorValue(0.5f, 0.5f, 1.0f), door.Color);
        Assert.AreEqual(90.0f, door.Rotation?.Y);
        CollectionAssert.AreEquivalent(new[] { "health", "locked" }, door.Item!.LuaProperties.Select(static property => property.Name).ToArray());
        Assert.IsNull(door.Light, "Only the parts of the kind of the object are set.");
        CollectionAssert.AreEquivalent(
            new[] { FixtureLevel.HallSlot, FixtureLevel.AnnexSlot },
            door.TriggeredBy.Select(static trigger => trigger.Object.Room).ToArray(),
            "The switch in the hall and the heavy trigger in the annex point at the door.");
        Assert.AreEqual(triggers.Triggers[0].Fingerprint, door.TriggeredBy.Single(static trigger => trigger.Object.Room == FixtureLevel.HallSlot).Fingerprint,
            "Each trigger that points at the door comes with the fingerprint of the object list of its room.");
        Assert.AreEqual(annexFingerprint, door.TriggeredBy.Single(static trigger => trigger.Object.Room == FixtureLevel.AnnexSlot).Fingerprint,
            "A trigger in another room comes with the fingerprint of that room, so it can be edited without listing that room first.");
        Assert.AreEqual(TriggerType.Switch, door.TriggeredBy.Single(static trigger => trigger.Object.Room == FixtureLevel.HallSlot).Trigger.Type);
    }

    [TestMethod]
    public void ObjectsGetRefusesAStaleAddress_AndItsStateFingerprintFollowsAChangeThatKeepsTheListFingerprint()
    {
        (CommandRunResult stale, ObjectDetailsResult before, ObjectDetailsResult after) = WithFixture(static workspace =>
        {
            ObjectListResult list = Run<ObjectListResult>(workspace, ObjectsCommandIds.List, "{\"room\": 0}");
            string address = "{\"target\": {\"room\": 0, \"index\": 0, \"fingerprint\": \"" + list.Fingerprint + "\"}}";
            ObjectDetailsResult first = Run<ObjectDetailsResult>(workspace, ObjectsCommandIds.Get, address);

            ((MoveableInstance)workspace.Level.Rooms[FixtureLevel.HallSlot]!.Objects[0]).Ocb = 9;

            ObjectDetailsResult second = Run<ObjectDetailsResult>(workspace, ObjectsCommandIds.Get, address);

            HostRuns.RunToCompletion(workspace, ObjectsCommandIds.Add, "{\"room\": 0, \"x\": 2, \"z\": 5, \"kind\": \"sink\"}");

            return (HostRuns.Run(workspace, ObjectsCommandIds.Get, address, asAgent: true), first, second);
        });

        Assert.AreEqual(before.Fingerprint, after.Fingerprint, "The OCB is no part of the identity of the object list.");
        Assert.AreNotEqual(before.StateFingerprint, after.StateFingerprint, "The state fingerprint follows the OCB.");
        Assert.AreEqual((short)9, after.Item?.Ocb);
        Assert.AreEqual(CommandRunOutcome.Unavailable, stale.Outcome, "An index of a list that changed since is refused, as the edits refuse it.");
    }

    [TestMethod]
    public void ThePortalsOfTheLevelAreListedFromBothSides_AndARoomFilterListsOneRoom()
    {
        (PortalListResult all, PortalListResult annex, CommandRunResult missing) = WithFixture(static workspace => (
            Run<PortalListResult>(workspace, LevelInfoCommandIds.ListPortals, "{}"),
            Run<PortalListResult>(workspace, LevelInfoCommandIds.ListPortals, "{\"room\": 1}"),
            HostRuns.Run(workspace, LevelInfoCommandIds.ListPortals, "{\"room\": 9}", asAgent: true)));

        CollectionAssert.AreEqual(all.Portals.Select(static portal => portal.Object.Room).Order().ToArray(), all.Portals.Select(static portal => portal.Object.Room).ToArray(), "The portals come by room.");

        PortalEntry fromAnnex = annex.Portals.Single();

        Assert.AreEqual(FixtureLevel.AnnexSlot, fromAnnex.Object.Room);
        Assert.AreEqual(FixtureLevel.HallSlot, fromAnnex.Portal.Destination);
        Assert.AreEqual(PortalDirection.WallNegativeX, fromAnnex.Portal.Direction);
        Assert.IsTrue(all.Portals.Any(static portal => portal.Object.Room == FixtureLevel.HallSlot && portal.Portal.Destination == FixtureLevel.AnnexSlot), "The hall lists its side of the same portal.");
        Assert.AreEqual(CommandRunOutcome.InvalidArguments, missing.Outcome);
    }

    [TestMethod]
    public void TheLightsAndTheVolumesAreListedWithTheirSettingsInTheirUnits()
    {
        (LightListResult lights, LightListResult upperLights, VolumeListResult volumes) = WithFixture(static workspace => (
            Run<LightListResult>(workspace, LevelInfoCommandIds.ListLights, "{}"),
            Run<LightListResult>(workspace, LevelInfoCommandIds.ListLights, "{\"room\": 2}"),
            Run<VolumeListResult>(workspace, LevelInfoCommandIds.ListVolumes, "{}")));

        LightEntry point = lights.Lights.First(static light => light.Object.Room == FixtureLevel.HallSlot);
        LightEntry spot = upperLights.Lights.Single();

        Assert.AreEqual(LightType.Point, point.Light.Type);
        Assert.AreEqual((2.0f, 6.0f), (point.Light.InnerRange, point.Light.OuterRange), "The ranges are in sectors, as the editor stores them.");
        Assert.AreEqual(new ColorValue(1.0f, 0.9f, 0.7f), point.Light.Color);
        Assert.AreEqual(new ObjectPosition(4608.0f, 1536.0f, 4608.0f), point.Object.Position);
        Assert.AreEqual(LightType.Spot, spot.Light.Type);
        Assert.AreEqual(-90.0f, spot.Rotation.X);

        VolumeEntry box = volumes.Volumes.Single(static volume => volume.Object.LuaName == "vol_trap");
        VolumeEntry sphere = volumes.Volumes.Single(static volume => volume.Object.LuaName == "vol_sphere");

        Assert.AreEqual(VolumeShape.Box, box.Volume.Shape);
        Assert.AreEqual(new ObjectSize(2048.0f, 1024.0f, 1024.0f), box.Volume.Size);
        Assert.AreEqual(45.0f, box.Rotation?.Y);
        Assert.AreEqual(("Trap events", (int?)0), (box.Volume.EventSet, box.Volume.EventSetIndex));
        Assert.AreEqual(VolumeShape.Sphere, sphere.Volume.Shape);
        Assert.AreEqual(512.0f, sphere.Volume.Diameter, "A sphere of scale 4 is 4 times 128 units across.");
        Assert.IsNull(sphere.Volume.Size);
    }

    [TestMethod]
    public void TheEventSetsListTheEventsThatDoSomething_AndTheVolumesThatRunThem()
    {
        (EventSetListResult sets, int volumes) = WithFixture(static workspace => (
            Run<EventSetListResult>(workspace, LevelInfoCommandIds.ListEventSets, null),
            workspace.Level.ExistingRooms.SelectMany(static room => room.Volumes).Count(volume => ReferenceEquals(volume.EventSet, workspace.Level.Settings.VolumeEventSets[0]))));

        EventSetInfo trap = sets.VolumeEventSets.Single();

        Assert.AreEqual((0, "Trap events", "traps"), (trap.Index, trap.Name, trap.Folder));
        CollectionAssert.AreEqual(new[] { VolumeActivator.Player, VolumeActivator.Npcs }, trap.Activators?.ToArray());
        Assert.AreEqual(volumes, trap.Volumes);
        CollectionAssert.AreEqual(new[] { EventType.OnVolumeEnter, EventType.OnVolumeLeave }, trap.Events.Select(static item => item.Type).ToArray(), "The empty event onVolumeInside is left out.");

        EventInfo enter = trap.Events[0];
        EventInfo leave = trap.Events[1];

        Assert.AreEqual((EventSetMode.LevelScript, "OnTrapEnter", "1, 2"), (enter.Mode, enter.Function, enter.Argument));
        Assert.AreEqual((EventSetMode.NodeEditor, 2, 2), (leave.Mode, leave.Nodes, leave.CallCounter));
        Assert.IsNull(leave.Function);
    }

    [TestMethod]
    public void TheTexturesAreListedByIndex_WithTheFramesOfTheAnimatedSets()
    {
        TextureListResult textures = WithFixture(static workspace => Run<TextureListResult>(workspace, LevelInfoCommandIds.ListTextures, null));

        LevelTextureInfo texture = textures.Textures.Single();
        AnimatedSetInfo water = textures.AnimatedSets.Single();

        Assert.AreEqual((0, "fixture", "textures/fixture.png"), (texture.Index, texture.Name, texture.Path));
        Assert.AreEqual(("Water", AnimatedTextureAnimationType.Frames, 8.0f), (water.Name, water.Type, water.Fps));
        Assert.AreEqual(2, water.Frames.Count);
        Assert.AreEqual(new AnimatedFrameInfo(0, new TextureRect(0.0f, 0.0f, 64.0f, 64.0f), 2), water.Frames[0]);
        Assert.AreEqual(new AnimatedFrameInfo(0, new TextureRect(64.0f, 0.0f, 128.0f, 64.0f), 1), water.Frames[1]);
    }

    private static T Run<T>(Workspace workspace, string id, string? argumentsJson)
    {
        CommandRunResult run = HostRuns.Run(workspace, id, argumentsJson, asAgent: true);

        Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, id + ": " + run.Message);

        return run.ReadValue<T>()!;
    }

    private static T WithFixture<T>(Func<Workspace, T> body)
    {
        T? value = default;
        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InRoom, Action: (workspace, _) => value = body(workspace));
        Exception? failure = CommandRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, failure?.ToString());

        return value!;
    }
}
