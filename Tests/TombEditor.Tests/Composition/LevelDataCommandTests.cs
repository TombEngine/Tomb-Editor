using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.IO;
using System.Numerics;
using System.Text.Json;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.Cameras;
using TombEditor.Commands.FlipMaps;
using TombEditor.Commands.ImportedGeometries;
using TombEditor.Commands.LevelGuide;
using TombEditor.Commands.LevelSetup;
using TombEditor.Commands.Objects;
using TombEditor.Commands.Triggers;
using TombEditor.Commands.Volumes;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.AgentGuides;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The command groups of the level data: triggers, volumes and event sets, flip maps, cameras with flyby sequences and sinks, imported geometry, and the level settings with the wads and the sound
/// catalogs, the list of the sounds and the reload of the files. The table of the cores, the effect and the undo of each edit, the refusals of what the game version cannot hold, and the strict-dialog check that no core shows anything.
/// </summary>
[TestClass]
[DoNotParallelize]
public class LevelDataCommandTests
{
    private static readonly GroupCommandRow[] s_rows =
    [
        new(TriggersCommandIds.Options, CommandKind.Query, "Triggers.Options"),
        new(TriggersCommandIds.Add, CommandKind.Action, "Triggers.Add"),
        new(TriggersCommandIds.Edit, CommandKind.Action, "Triggers.Edit"),
        new(VolumesCommandIds.Add, CommandKind.Action, "Volumes.Add"),
        new(VolumesCommandIds.Edit, CommandKind.Action, "Volumes.Edit"),
        new(VolumesCommandIds.AddEventSet, CommandKind.Action, "Volumes.AddEventSet"),
        new(VolumesCommandIds.EditEventSet, CommandKind.Action, "Volumes.EditEventSet"),
        new(VolumesCommandIds.RemoveEventSet, CommandKind.Action, "Volumes.RemoveEventSet"),
        new(FlipMapsCommandIds.List, CommandKind.Query, "FlipMaps.List"),
        new(FlipMapsCommandIds.AddRoom, CommandKind.Action, "FlipMaps.AddRoom"),
        new(FlipMapsCommandIds.RemoveRoom, CommandKind.Action, "FlipMaps.RemoveRoom"),
        new(FlipMapsCommandIds.SetGroup, CommandKind.Action, "FlipMaps.SetGroup"),
        new(CamerasCommandIds.EditCamera, CommandKind.Action, "Cameras.EditCamera"),
        new(CamerasCommandIds.ListFlybys, CommandKind.Query, "Cameras.ListFlybys"),
        new(CamerasCommandIds.AddFlyby, CommandKind.Action, "Cameras.AddFlyby"),
        new(CamerasCommandIds.EditFlyby, CommandKind.Action, "Cameras.EditFlyby"),
        new(CamerasCommandIds.EditSink, CommandKind.Action, "Cameras.EditSink"),
        new(ImportedGeometryCommandIds.List, CommandKind.Query, "ImportedGeometry.List"),
        new(ImportedGeometryCommandIds.Load, CommandKind.Action, "ImportedGeometry.Load"),
        new(ImportedGeometryCommandIds.Remove, CommandKind.Action, "ImportedGeometry.Remove"),
        new(ImportedGeometryCommandIds.Add, CommandKind.Action, "ImportedGeometry.Add"),
        new(ImportedGeometryCommandIds.Edit, CommandKind.Action, "ImportedGeometry.Edit"),
        new(LevelSetupCommandIds.Get, CommandKind.Query, "LevelSetup.Get"),
        new(LevelSetupCommandIds.Edit, CommandKind.Action, "LevelSetup.Edit"),
        new(LevelSetupCommandIds.AddWads, CommandKind.Action, "LevelSetup.AddWads"),
        new(LevelSetupCommandIds.RemoveWad, CommandKind.Action, "LevelSetup.RemoveWad"),
        new(LevelSetupCommandIds.AddSoundCatalog, CommandKind.Action, "LevelSetup.AddSoundCatalog"),
        new(LevelSetupCommandIds.RemoveSoundCatalog, CommandKind.Action, "LevelSetup.RemoveSoundCatalog"),
        new(LevelSetupCommandIds.ListSounds, CommandKind.Query, "LevelSetup.ListSounds"),
        new(LevelSetupCommandIds.ReloadResources, CommandKind.Action, "LevelSetup.ReloadResources")
    ];

    // The selection of the user that the run of a core of the table starts from: the flip room for the delete of the flip room, which moves the selection to its base room; the hall otherwise.
    private static readonly Characterization.Selection s_onFlipRoom = new("flip room", EditorMode.Geometry, [FixtureLevel.FlippedSlot], null, null);

    private static readonly JsonSerializerOptions s_json = new(JsonSerializerDefaults.Web);

    private static readonly Lazy<string> s_files = new(WriteFiles);

    [TestMethod]
    public void TheCoresHaveTheirKindsAndEnglishTexts_AndOnlyTheLevelSetupAndVolumesGroupsClaimInteractiveCommands()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null, localized: true);

            GroupCommandRow.Verify(rig.Host, s_rows);

            ICommandGroup[] groups = [.. rig.Services.GetServices<ICommandGroup>().Where(static group =>
                group is TriggersCommandContributor or FlipMapsCommandContributor or CamerasCommandContributor or ImportedGeometryCommandContributor)];

            Assert.AreEqual(4, groups.Length);
            Assert.IsTrue(groups.All(static group => group.ClaimedIds.Count == 0));

            // The Volumes group claims the two event set editors of the Edit menu.
            InteractiveClaim.Verify<VolumesCommandContributor>(rig, ["EditVolumeEventSets", "EditGlobalEventSets"]);
        });
    }

    [TestMethod]
    public void TheLevelSetupGroupClaimsTheWadAndSoundCatalogCommands_AsInteractiveWrappersWithTheTitlesOfBefore()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null);

            InteractiveClaim.Verify<LevelSetupCommandContributor>(rig, LevelSetupCommandContributor.InteractiveCommandIds);

            foreach (string id in LevelSetupCommandContributor.InteractiveCommandIds)
                Assert.AreEqual(CommandType.Objects, CommandHandler.GetCommand(id).Type, id);
        });
    }

    [TestMethod]
    public void EachEditIsOneUndoStep_AndTheUndoAndTheRedoRestoreTheLevel()
    {
        foreach ((string name, Func<DataRig, (string Id, string? Arguments)> build) in UndoCases())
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

                Assert.AreEqual(before, rig.Dump(), name + ": the undo restores the level.");

                rig.RunUi("edit.redo").AssertCompleted(name);

                Assert.AreEqual(after, rig.Dump(), name + ": the redo restores the change.");
            });
        }
    }

    [TestMethod]
    public void TheCoresRefuseWhatTheGameVersionCannotHold_OrBadInput_WithoutChangingAnything()
    {
        foreach ((string name, FixtureKind kind, CommandRunOutcome outcome, Func<DataRig, (string Id, string Arguments)> build) in RefusalCases())
        {
            WithRig(rig =>
            {
                (string id, string arguments) = build(rig);
                string before = rig.Dump();
                int steps = rig.UndoSteps;
                CommandRunResult run = rig.Run(id, arguments);

                Assert.AreEqual(outcome, run.Outcome, name + ": " + run.Message);
                Assert.IsFalse(string.IsNullOrWhiteSpace(run.Message), name + " says why.");
                Assert.AreEqual(before, rig.Dump(), name + " changed nothing.");
                Assert.AreEqual(steps, rig.UndoSteps, name + " made no undo step.");
            }, kind);
        }
    }

    [TestMethod]
    public void AnAddedTriggerCoversItsArea_AndAnEditToTheSameValuesMakesNoUndoStep()
    {
        WithRig(rig =>
        {
            TriggerResult added = rig.Run(TriggersCommandIds.Add, Json(new
            {
                room = 0,
                area = new { x0 = 1, z0 = 5, x1 = 2, z1 = 5 },
                type = "trigger",
                targetType = "flipEffect",
                target = new { number = 5 }
            })).ReadValue<TriggerResult>()!;

            TriggerInstance trigger = rig.Handles.Hall.Triggers.Single(candidate => candidate.Area == new RectangleInt2(1, 5, 2, 5));

            Assert.AreEqual(TriggerTargetType.FlipEffect, trigger.TargetType);
            var target = trigger.Target as TriggerParameterUshort;

            Assert.IsNotNull(target);
            Assert.AreEqual(5, target.Key);
            Assert.IsTrue(rig.Handles.Hall.Sectors[1, 5].Triggers.Contains(trigger), "The sectors of the area hold the trigger.");
            Assert.AreEqual(TriggerTargetType.FlipEffect, added.Trigger.Trigger.TargetType);

            int steps = rig.UndoSteps;
            TriggerResult same = rig.Run(TriggersCommandIds.Edit, Json(new { trigger = Target(rig.Workspace, trigger), target = new { number = 5 } })).ReadValue<TriggerResult>()!;

            Assert.AreEqual(0, same.Changed.Count);
            Assert.AreEqual(steps, rig.UndoSteps, "Nothing changed, so there is no undo step.");

            TriggerResult moved = rig.Run(TriggersCommandIds.Edit, Json(new { trigger = Target(rig.Workspace, trigger), area = new { x0 = 1, z0 = 6, x1 = 1, z1 = 6 } })).ReadValue<TriggerResult>()!;

            CollectionAssert.AreEqual(new[] { "area" }, moved.Changed.ToArray());
            Assert.IsFalse(rig.Handles.Hall.Sectors[2, 5].Triggers.Contains(trigger), "The trigger left the sectors of its old area.");
            Assert.IsTrue(rig.Handles.Hall.Sectors[1, 6].Triggers.Contains(trigger));
        });
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR2, TriggerType.Trigger, TriggerTargetType.FlipMap, 12, CommandRunOutcome.InvalidArguments, "has room for 0 to 9")]
    [DataRow(TRVersion.Game.TR4, TriggerType.Trigger, TriggerTargetType.FlipOn, 14, CommandRunOutcome.InvalidArguments, "has room for 0 to 9")]
    [DataRow(TRVersion.Game.TR1, TriggerType.Antitrigger, TriggerTargetType.FlipMap, 1, CommandRunOutcome.Unavailable, "does not have it and takes it as Trigger")]
    [DataRow(TRVersion.Game.TR5, TriggerType.Trigger, TriggerTargetType.Secret, 2, CommandRunOutcome.Unavailable, "does nothing with it")]
    [DataRow(TRVersion.Game.TR5, TriggerType.Trigger, TriggerTargetType.FinishLevel, 3, CommandRunOutcome.InvalidArguments, "always goes to the next level")]
    public void AnEditOfATriggerWithAValueThatIsNotOfferedKeepsIt_WithANote_AndANewOneIsRefused(
        TRVersion.Game version, TriggerType type, TriggerTargetType targetType, int target, CommandRunOutcome refusal, string note)
    {
        WithRig(rig =>
        {
            rig.Workspace.Level.Settings.GameVersion = version;

            var trigger = new TriggerInstance(new RectangleInt2(1, 5, 1, 5))
            {
                TriggerType = type,
                TargetType = targetType,
                Target = new TriggerParameterUshort((ushort)target),
                Timer = new TriggerParameterUshort(0)
            };

            rig.Handles.Hall.AddObject(rig.Workspace.Level, trigger);

            TriggerResult edited = rig.Run(TriggersCommandIds.Edit, Json(new { trigger = Target(rig.Workspace, trigger), codeBits = 3 })).ReadValue<TriggerResult>()!;

            CollectionAssert.AreEqual(new[] { "codeBits" }, edited.Changed.ToArray());
            Assert.IsTrue(edited.Notes.Any(text => text.Contains(note, StringComparison.Ordinal)), string.Join(" ", edited.Notes));

            string another = Json(new { room = 0, area = new { x0 = 2, z0 = 5, x1 = 2, z1 = 5 }, type = EnumNames.Of(type), targetType = EnumNames.Of(targetType), target = new { number = target } });

            Assert.AreEqual(refusal, rig.Run(TriggersCommandIds.Add, another).Outcome);
        }, FixtureKind.Tr2);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void WithoutATargetType_TheOptionsTellWhatEveryTargetTypeTakes(TRVersion.Game version)
    {
        WithRig(rig =>
        {
            rig.Workspace.Level.Settings.GameVersion = version;

            foreach (TriggerType type in Options(rig, new { }).Types)
            {
                TriggerOptionsResult options = Options(rig, new { type = EnumNames.Of(type) });

                CollectionAssert.AreEqual(options.TargetTypes.ToArray(), options.Overview.Select(static entry => entry.TargetType).ToArray(), type.ToString());
                Assert.IsTrue(options.Overview.All(static entry => entry.Target.Length > 0 && entry.Timer.Length > 0), type.ToString());
            }

            TriggerTargetTypeInfo[] overview = [.. Options(rig, new { }).Overview];
            TriggerTargetTypeInfo door = overview.Single(static entry => entry.TargetType == TriggerTargetType.Object);
            TriggerTargetTypeInfo effect = overview.Single(static entry => entry.TargetType == TriggerTargetType.FlipEffect);

            Assert.AreEqual("an object (moveable)", door.Target);
            Assert.AreEqual("a number from -128 to 255", door.Timer);
            Assert.IsNull(door.Extra);
            Assert.IsNull(door.Plugin);
            Assert.AreEqual(version != TRVersion.Game.TombEngine, effect.Timer.StartsWith("depends on the target", StringComparison.Ordinal), effect.Timer);
            Assert.AreEqual(version == TRVersion.Game.TRNG, effect.Plugin is not null);

            if (version == TRVersion.Game.TombEngine)
                Assert.AreEqual("the name of a volume event set", overview.Single(static entry => entry.TargetType == TriggerTargetType.VolumeEvent).Target);

            if (version == TRVersion.Game.TRNG)
                StringAssert.StartsWith(Options(rig, new { type = "conditionNg" }).Overview.Single().Target, "depends on the timer");

            Assert.AreEqual(0, Options(rig, new { targetType = "object" }).Overview.Count, "A question about one target type is answered in full instead.");
        });
    }

    [TestMethod]
    public void TheOptionsOfAPluginAreThoseOfItsTrgFile_AndATriggerTakesThem()
    {
        string folder = Directory.CreateTempSubdirectory("te-plugin-").FullName;

        try
        {
            string game = Path.Combine(folder, "Game");
            string script = Path.Combine(folder, "Script");

            TriggerLevel.WritePlugin(game);
            _ = Directory.CreateDirectory(script);

            WithRig(rig =>
            {
                LevelSettings settings = rig.Workspace.Level.Settings;

                settings.GameVersion = TRVersion.Game.TRNG;
                settings.GameDirectory = game;
                settings.ScriptDirectory = script;

                string[] Names(object arguments)
                    => [.. Options(rig, arguments).Choices!.Choices.Select(static choice => $"{choice.Number}: {choice.Name}")];

                string ofThePlugin = Json(new { targetType = "flipEffect", plugin = TriggerLevel.PluginNumber });

                Assert.AreEqual(CommandRunOutcome.InvalidArguments, rig.Run(TriggersCommandIds.Options, ofThePlugin).Outcome, "The script does not name the plugin yet.");

                File.WriteAllLines(Path.Combine(script, "Script.txt"), ["[Options]", $"Plugin= {TriggerLevel.PluginNumber}, Plugin_Test, IGNORE"]);

                CollectionAssert.AreEqual(new[] { "0: Tomb_NextGeneration", "3: Plugin_Test" }, Names(new { targetType = "flipEffect", choices = "plugin" }));
                CollectionAssert.AreEqual(new[] { "1: Plugin effect (F1)", "2: Plugin buttons (F2)" }, Names(new { targetType = "flipEffect", plugin = 3, choices = "target" }));
                CollectionAssert.AreEqual(new[] { "0: First timer", "4: Second timer" }, Names(new { targetType = "flipEffect", plugin = 3, target = 1, choices = "timer" }));
                CollectionAssert.AreEqual(new[] { "1: Plugin action (A1)" }, Names(new { targetType = "actionNg", plugin = 3, choices = "timer" }));
                CollectionAssert.AreEqual(new[] { "1: Extra one", "3: Extra three" }, Names(new { targetType = "actionNg", plugin = 3, timer = 1, choices = "extra" }));
                CollectionAssert.AreEqual(new[] { "1: Plugin condition (C1)" }, Names(new { type = "conditionNg", targetType = "parameterNg", plugin = 3, choices = "timer" }));
                Assert.AreNotEqual(2, Options(rig, new { targetType = "flipEffect", choices = "target" }).Choices!.Total, "Without a plugin the lists are those of TRNG itself.");

                _ = rig.Run(TriggersCommandIds.Add, Json(new
                {
                    room = 0,
                    area = new { x0 = 2, z0 = 5, x1 = 2, z1 = 5 },
                    type = "trigger",
                    targetType = "flipEffect",
                    target = new { number = 1 },
                    timer = new { number = 4 },
                    extra = new { number = 2 },
                    plugin = new { number = 3 }
                })).ReadValue<TriggerResult>()!;

                TriggerInstance trigger = rig.Handles.Hall.Sectors[2, 5].Triggers.Single();

                Assert.AreEqual((ushort)3, (trigger.Plugin as TriggerParameterUshort)?.Key);
                Assert.AreEqual((ushort)4, (trigger.Timer as TriggerParameterUshort)?.Key);

                settings.GameVersion = TRVersion.Game.TR4;

                Assert.AreEqual(CommandRunOutcome.InvalidArguments, rig.Run(TriggersCommandIds.Options, ofThePlugin).Outcome, "Only TRNG has plugins.");
            });
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static TriggerOptionsResult Options(DataRig rig, object arguments)
        => rig.Run(TriggersCommandIds.Options, Json(arguments)).ReadValue<TriggerOptionsResult>()!;

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void ATimerCanBeNegative_AsInTheTriggerWindow_AndAnotherEditKeepsIt(TRVersion.Game version)
    {
        WithRig(rig =>
        {
            rig.Workspace.Level.Settings.GameVersion = version;

            object New(int timer, string targetType = "object", ObjectInstance? target = null)
                => new { room = 0, area = new { x0 = 2, z0 = 5, x1 = 2, z1 = 5 }, type = "trigger", targetType, target = new { @object = Target(rig.Workspace, target ?? rig.Handles.Door) }, timer = new { number = timer } };

            TriggerResult added = rig.Run(TriggersCommandIds.Add, Json(New(-5))).ReadValue<TriggerResult>()!;
            TriggerInstance trigger = rig.Handles.Hall.Sectors[2, 5].Triggers.Single();

            Assert.AreEqual((-5, "-5"), (added.Trigger.Trigger.Timer?.Number, added.Trigger.Trigger.Timer?.Name));
            Assert.AreEqual(new TriggerParameterUshort(0xFFFB), trigger.Timer);
            Assert.IsFalse(added.Notes.Any(static note => note.Contains("timer", StringComparison.Ordinal)), string.Join(" ", added.Notes));

            TriggerResult edited = rig.Run(TriggersCommandIds.Edit, Json(new { trigger = Target(rig.Workspace, trigger), codeBits = 3 })).ReadValue<TriggerResult>()!;

            CollectionAssert.AreEqual(new[] { "codeBits" }, edited.Changed.ToArray());
            Assert.AreEqual(-5, edited.Trigger.Trigger.Timer?.Number);

            trigger.Timer = new TriggerParameterUshort(300);
            edited = rig.Run(TriggersCommandIds.Edit, Json(new { trigger = Target(rig.Workspace, trigger), codeBits = 5 })).ReadValue<TriggerResult>()!;
            Assert.AreEqual(300, edited.Trigger.Trigger.Timer?.Number, "A number of the trigger window that the commands do not take stays too.");

            foreach (int refused in new[] { -129, 256, 100000 })
            {
                CommandRunResult result = rig.Run(TriggersCommandIds.Add, Json(New(refused)));

                Assert.AreEqual(CommandRunOutcome.InvalidArguments, result.Outcome);

                if (refused < 1000)
                    StringAssert.Contains(result.Message, "a number from -128 to 255");
            }

            TriggerResult camera = rig.Run(TriggersCommandIds.Add, Json(New(-5, "camera", rig.Handles.Camera))).ReadValue<TriggerResult>()!;

            Assert.IsTrue(camera.Notes.Any(static note => note.Contains("reads it as 251", StringComparison.Ordinal)), string.Join(" ", camera.Notes));
        });
    }

    [TestMethod]
    public void AFlybySequenceThatTheEngineHasNoRoomForIsRefused_ButACameraKeepsTheOneItHas()
    {
        WithRig(rig =>
        {
            rig.Workspace.Level.Settings.GameVersion = TRVersion.Game.TR4;
            rig.Handles.FlybyFirst.Sequence = 12;

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, rig.Run(CamerasCommandIds.AddFlyby, Json(new { room = 0, x = 4, z = 4, sequence = 8 })).Outcome);
            rig.Run(CamerasCommandIds.AddFlyby, Json(new { room = 0, x = 4, z = 4, sequence = 7 })).AssertCompleted();

            FlybyResult edited = rig.Run(CamerasCommandIds.EditFlyby, Json(new { camera = Target(rig.Workspace, rig.Handles.FlybyFirst), sequence = 12, timer = 7 })).ReadValue<FlybyResult>()!;

            CollectionAssert.AreEqual(new[] { "timer" }, edited.Changed.ToArray());
            Assert.IsTrue(edited.Notes.Any(static note => note.StartsWith("The flyby sequence 12 is above 7", StringComparison.Ordinal)), string.Join(" ", edited.Notes));
        });
    }

    [TestMethod]
    public void ALevelReadsTheGuideOfAnotherEngine_AndRefusesOneThatThereIsNot()
    {
        WithRig(rig =>
        {
            EngineGuideAnswer own = rig.Run(LevelGuideCommandIds.ReadEngine).ReadValue<EngineGuideAnswer>()!;
            EngineGuideAnswer other = rig.Run(LevelGuideCommandIds.ReadEngine, Json(new { engine = "TRNG", scripting = true })).ReadValue<EngineGuideAnswer>()!;
            CommandRunResult refused = rig.Run(LevelGuideCommandIds.ReadEngine, Json(new { engine = "TR9" }));

            Assert.AreEqual(TRVersion.Game.TombEngine, own.Engine);
            Assert.AreEqual((TRVersion.Game.TRNG, true), (other.Engine, other.Scripting));
            StringAssert.StartsWith(other.Text, "# TRNG: scripting in depth");
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, refused.Outcome);
            StringAssert.Contains(refused.Message, "TR1X, TR2X, TR3X, TRNG");
        });
    }

    [TestMethod]
    public void TheCallsInTheGuideOnTombEngineMakeAVolumeThatRunsAScriptFunctionOnce()
    {
        WithRig(rig =>
        {
            string guide = EngineGuide.Of(TRVersion.Game.TombEngine)!.Whole;

            Run<EventSetResult>(VolumesCommandIds.AddEventSet);
            Run<VolumeResult>(VolumesCommandIds.Add);

            VolumeInstance volume = rig.Handles.Hall.Objects.OfType<VolumeInstance>().Last();
            Event entered = volume.EventSet!.Events[EventType.OnVolumeEnter];

            Assert.AreEqual(("Scene", 1, true), (entered.Function, entered.CallCounter, entered.Enabled));
            Assert.AreEqual(VolumeActivators.Player, ((VolumeEventSet)volume.EventSet).Activators);
            Assert.AreEqual(new Vector3(3072.0f, 512.0f, 1024.0f), ((BoxVolumeInstance)volume).Size);

            void Run<T>(string id)
                => Assert.IsNotNull(rig.Run(id, guide.Split('\n').Single(line => line.StartsWith(id + " {", StringComparison.Ordinal))[id.Length..]).ReadValue<T>(), id);
        });
    }

    [TestMethod]
    public void ARenameOfAnEventSetListsTheTriggersThatKeepTheOldName_AndARemoveClearsTheVolumes()
    {
        WithRig(rig =>
        {
            EventSetResult renamed = rig.Run(VolumesCommandIds.EditEventSet, Json(new { kind = "volume", set = new { name = "Trap events" }, name = "Trap events 2" })).ReadValue<EventSetResult>()!;

            CollectionAssert.AreEqual(new[] { "name" }, renamed.Changed.ToArray());
            Assert.AreEqual("Trap events 2", renamed.Set.Name);
            Assert.AreEqual(1, renamed.TriggersWithOldName.Count, "The string trigger names the set by its old name.");

            RemoveEventSetResult removed = rig.Run(VolumesCommandIds.RemoveEventSet, Json(new { kind = "volume", set = new { index = 0 } })).ReadValue<RemoveEventSetResult>()!;

            Assert.IsTrue(removed.Volumes > 0, "The box volume ran the set.");
            Assert.IsNull(rig.Handles.BoxVolume!.EventSet);
            Assert.AreEqual(0, rig.Workspace.Level.Settings.VolumeEventSets.Count);
        });
    }

    [TestMethod]
    public void AFlybyCameraAddedAtANumberMovesTheLaterCamerasUp_InOneStep()
    {
        WithRig(rig =>
        {
            int steps = rig.UndoSteps;
            FlybyResult result = rig.Run(CamerasCommandIds.AddFlyby, Json(new { room = 0, x = 4, z = 4, sequence = 1, number = 1, height = 512 })).ReadValue<FlybyResult>()!;

            Assert.AreEqual(steps + 1, rig.UndoSteps);
            Assert.AreEqual(1, result.Renumbered);
            Assert.AreEqual(1, result.Camera.Flyby.Number);
            Assert.AreEqual(0, rig.Handles.FlybyFirst.Number);
            Assert.AreEqual(2, rig.Handles.FlybySecond.Number, "The camera that had the number moved up.");
            Assert.AreEqual(rig.Handles.FlybyFirst.Fov, result.Camera.Flyby.Fov, "The new camera takes the view of the camera before it.");

            FlybyListResult list = rig.Run(CamerasCommandIds.ListFlybys, Json(new { sequence = 1 })).ReadValue<FlybyListResult>()!;

            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, list.Sequences.Single().Cameras.Select(static camera => camera.Flyby.Number).ToArray());
            Assert.AreEqual(0, list.Sequences.Single().DuplicateNumbers.Count);
        });
    }

    [TestMethod]
    public void TheStrengthOfASinkIsGivenAsTheSinkWindowShowsIt()
    {
        WithRig(rig =>
        {
            SinkResult result = rig.Run(CamerasCommandIds.EditSink, Json(new { sink = Target(rig.Workspace, rig.Handles.Sink), strength = 10 })).ReadValue<SinkResult>()!;

            Assert.AreEqual(9, rig.Handles.Sink.Strength, "The level stores one less.");
            Assert.AreEqual(10, result.Strength);
            Assert.IsTrue(result.Changed);
        });
    }

    [TestMethod]
    public void AFlipRoomIsAddedInAFreeSlot_AndItsGroupIsListedWithItsTriggers()
    {
        WithRig(rig =>
        {
            FlipRoomResult added = rig.Run(FlipMapsCommandIds.AddRoom, Json(new { room = 1, group = 2 })).ReadValue<FlipRoomResult>()!;
            Room flip = rig.Workspace.Level.Rooms[added.Pair.FlipRoom]!;

            Assert.AreSame(rig.Handles.Annex.AlternateRoom, flip);
            Assert.AreEqual(2, rig.Handles.Annex.AlternateGroup);
            Assert.AreNotSame(flip, rig.Workspace.Selection.Room, "The new flip room is not selected.");

            FlipMapListResult list = rig.Run(FlipMapsCommandIds.List, "{}").ReadValue<FlipMapListResult>()!;

            CollectionAssert.AreEqual(new[] { 0, 2 }, list.Groups.Select(static group => group.Group).ToArray());
            Assert.AreEqual(254, list.MaxGroup);
        });
    }

    [TestMethod]
    public void TheLevelSettingsAreReadBack_AndAWadAndASoundCatalogAreLoadedWithoutADialog()
    {
        WithRig(rig =>
        {
            LevelSettingsResult before = rig.Run(LevelSetupCommandIds.Get).ReadValue<LevelSettingsResult>()!;

            Assert.AreEqual(TRVersion.Game.TombEngine, before.Engine);

            LevelResourcesResult wads = rig.Run(LevelSetupCommandIds.AddWads, Json(new { paths = new[] { WadFile } })).ReadValue<LevelResourcesResult>()!;

            Assert.AreEqual(before.Wads.Count + 1, wads.Wads.Count);
            Assert.IsTrue(wads.Wads[0].Loaded, wads.Wads[0].Error);
            Assert.IsFalse(wads.EngineChanged);

            LevelResourcesResult catalogs = rig.Run(LevelSetupCommandIds.AddSoundCatalog, Json(new { path = CatalogFile, selectAllSounds = true })).ReadValue<LevelResourcesResult>()!;

            Assert.AreEqual(before.SoundCatalogs.Count + 1, catalogs.SoundCatalogs.Count);
            Assert.IsTrue(rig.Workspace.Level.Settings.SelectedSounds.Contains(42), "The sounds of the catalog are selected.");

            LevelResourcesResult removed = rig.Run(LevelSetupCommandIds.RemoveWad, Json(new { index = 0, fingerprint = catalogs.Fingerprint })).ReadValue<LevelResourcesResult>()!;

            Assert.AreEqual(before.Wads.Count, removed.Wads.Count);
        });
    }

    [TestMethod]
    public void AWadOfAGameVersionThatNobodyKnows_LeavesTheGameVersionOfTheLevel()
    {
        WithRig(rig =>
        {
            rig.Workspace.Level.Settings.Wads.Clear();

            // Asked of the service, because the answer of the command cannot hold the number of the wad.
            LevelResourcesResult wads = rig.Workspace.Get<ILevelSetupServices>().AddWads(new AddWadsArguments([NewerWadFile]));

            Assert.IsTrue(wads.Wads[0].Loaded, wads.Wads[0].Error);
            Assert.IsFalse(wads.EngineChanged);
            Assert.AreEqual(TRVersion.Game.TombEngine, rig.Workspace.Level.Settings.GameVersion);
        });
    }

    [TestMethod]
    public void SampleFoldersAreAddedAndRemovedInOneStep_AndAFolderThatIsMissingOrUnknownIsRefused()
    {
        string folder = Directory.CreateTempSubdirectory("te-samples-").FullName;

        try
        {
            WithRig(rig =>
            {
                int before = rig.Run(LevelSetupCommandIds.Get).ReadValue<LevelSettingsResult>()!.SampleFolders.Count;
                int steps = rig.UndoSteps;

                EditLevelSettingsResult added = rig.Run(LevelSetupCommandIds.Edit, Json(new { addSampleFolders = new[] { folder } })).ReadValue<EditLevelSettingsResult>()!;

                CollectionAssert.AreEqual(new[] { "sampleFolders" }, added.Changed.ToArray());
                Assert.AreEqual(before + 1, added.Settings.SampleFolders.Count);
                Assert.AreEqual(folder, Path.TrimEndingDirectorySeparator(added.Settings.SampleFolders[^1].Resolved!));
                CollectionAssert.Contains(rig.Workspace.Level.Settings.GetRecursiveListOfSoundPaths(), rig.Workspace.Level.Settings.MakeAbsolute(rig.Workspace.Level.Settings.WadSoundPaths[^1].Path), "The compiler looks there.");
                Assert.AreEqual(steps + 1, rig.UndoSteps);

                EditLevelSettingsResult again = rig.Run(LevelSetupCommandIds.Edit, Json(new { addSampleFolders = new[] { folder } })).ReadValue<EditLevelSettingsResult>()!;

                Assert.AreEqual(0, again.Changed.Count, "The level has the folder already.");
                Assert.AreEqual(1, again.Notes.Count, "The answer says why nothing changed.");
                Assert.AreEqual(steps + 1, rig.UndoSteps);

                foreach (object bad in new object[] { new { addSampleFolders = new[] { Path.Combine(folder, "missing") } }, new { removeSampleFolders = new[] { Path.Combine(folder, "missing") } }, new { addSampleFolders = new[] { " " } } })
                    Assert.AreEqual(CommandRunOutcome.InvalidArguments, rig.Run(LevelSetupCommandIds.Edit, Json(bad)).Outcome);

                EditLevelSettingsResult removed = rig.Run(LevelSetupCommandIds.Edit, Json(new { removeSampleFolders = new[] { folder } })).ReadValue<EditLevelSettingsResult>()!;

                Assert.AreEqual(before, removed.Settings.SampleFolders.Count);
                Assert.AreEqual(steps + 2, rig.UndoSteps);

                // In a saved level the default list has the same folder below the level folder under a variable; only the entry that is named goes.
                rig.Workspace.Level.Settings.LevelFilePath = Path.Combine(folder, "samples.prj2");

                string named = Path.Combine("Sound", "Samples");
                string[] stored = [.. removed.Settings.SampleFolders.Select(static path => path.Stored!)];

                CollectionAssert.Contains(stored, named);
                Assert.IsTrue(
                    rig.Workspace.Level.Settings.WadSoundPaths.Any(path => path.Path != named && rig.Workspace.Level.Settings.MakeAbsolute(path.Path) == Path.Combine(folder, named)),
                    "Another entry leads to that folder.");

                EditLevelSettingsResult one = rig.Run(LevelSetupCommandIds.Edit, Json(new { removeSampleFolders = new[] { named } })).ReadValue<EditLevelSettingsResult>()!;

                CollectionAssert.AreEqual(stored.Where(path => path != named).ToArray(), one.Settings.SampleFolders.Select(static path => path.Stored).ToArray());

                // The full path that is listed names an entry too, also one that depends on the current folder.
                PathValue listed = one.Settings.SampleFolders.First(static path => path.Stored is { } text && !text.StartsWith("$(", StringComparison.Ordinal) && !Path.IsPathFullyQualified(text));
                EditLevelSettingsResult byFullPath = rig.Run(LevelSetupCommandIds.Edit, Json(new { removeSampleFolders = new[] { listed.Resolved } })).ReadValue<EditLevelSettingsResult>()!;

                Assert.IsFalse(byFullPath.Settings.SampleFolders.Any(path => path.Resolved == listed.Resolved));
            });
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    public void TheSoundListNamesEachSoundWithItsCatalog_AndTheSelectedSoundsThatNoCatalogHolds()
    {
        WithRig(rig =>
        {
            SoundListResult before = ListSounds(rig, "{}");

            CollectionAssert.AreEqual(new[] { 3, 7 }, before.Sounds.Select(static sound => sound.Id).ToArray(), "The fixture selects the sounds 3 and 7 and loads no catalog.");
            Assert.IsTrue(before.Sounds.All(static sound => sound.Catalog is null && sound.Selected && sound.SamplesFound is null));
            Assert.AreEqual(0, before.InCatalogs);
            Assert.AreEqual(2, before.SelectedNotInCatalogs);

            LevelResourcesResult added = rig.Run(LevelSetupCommandIds.AddSoundCatalog, Json(new { path = CatalogFile })).ReadValue<LevelResourcesResult>()!;
            int catalog = added.SoundCatalogs.Count - 1;
            int steps = rig.UndoSteps;

            SoundEntry sound = ListSounds(rig, Json(new { catalog })).Sounds.Single();

            Assert.AreEqual(42, sound.Id);
            Assert.AreEqual("NEW_SOUND", sound.Name);
            Assert.AreEqual(catalog, sound.Catalog);
            Assert.IsFalse(sound.Selected, "The catalog was added without selecting its sounds.");
            Assert.AreEqual(0, sound.Samples);
            Assert.IsNull(sound.SamplesFound, "A sound without samples has no count of found samples.");

            Assert.AreEqual((100, 10, 100, null), (sound.Volume, sound.Range, sound.Chance, sound.Note), "The values of a new sound.");
            Assert.IsTrue(before.Sounds.All(static entry => entry.Volume is null && entry.Range is null && entry.Chance is null && entry.Note is null));

            rig.Workspace.Level.Settings.SoundCatalogs[catalog].Sounds.SoundInfos.Single().Chance = 60;

            SoundEntry uncertain = ListSounds(rig, Json(new { catalog })).Sounds.Single();

            Assert.AreEqual(60, uncertain.Chance);
            StringAssert.Contains(uncertain.Note, "TombEngine plays the sound in about 60 of 100 calls");

            CollectionAssert.AreEqual(new[] { 42 }, ListSounds(rig, Json(new { name = "new_" })).Sounds.Select(static entry => entry.Id).ToArray(), "The name filter ignores case.");
            CollectionAssert.AreEqual(new[] { 3, 7 }, ListSounds(rig, Json(new { selectedOnly = true })).Sounds.Select(static entry => entry.Id).ToArray());

            SoundListResult page = ListSounds(rig, Json(new { offset = 1, limit = 1 }));

            CollectionAssert.AreEqual(new[] { 7 }, page.Sounds.Select(static entry => entry.Id).ToArray(), "The sounds are ordered by id.");
            Assert.AreEqual(3, page.Total);
            Assert.AreEqual(1, page.Remaining);
            Assert.AreEqual(1, page.InCatalogs);
            Assert.AreEqual(steps, rig.UndoSteps, "A list makes no undo step.");
        });
    }

    [TestMethod]
    public void AReloadReadsTheFilesAgainWithoutAnUndoStep_AndListsTheFilesThatDidNotLoad()
    {
        WithRig(rig =>
        {
            rig.Run(LevelSetupCommandIds.AddWads, Json(new { paths = new[] { WadFile } })).AssertCompleted();
            rig.Run(LevelSetupCommandIds.AddSoundCatalog, Json(new { path = CatalogFile })).AssertCompleted();

            LevelSettings settings = rig.Workspace.Level.Settings;
            string missing = Path.Combine(s_files.Value, "missing.wad2");

            settings.Wads.Add(new ReferencedWad(settings, missing));

            int steps = rig.UndoSteps;
            ReloadResourcesResult reloaded = rig.Run(LevelSetupCommandIds.ReloadResources, Json(new { kinds = new[] { "wads", "soundCatalogs" } })).ReadValue<ReloadResourcesResult>()!;

            Assert.AreEqual(2, reloaded.Wads);
            Assert.AreEqual(1, reloaded.SoundCatalogs);
            Assert.AreEqual(0, reloaded.Textures, "The textures were not asked for.");

            ReloadFailure failure = reloaded.Failed.Single();

            Assert.AreEqual(ReloadedResource.Wads, failure.Kind);
            Assert.AreEqual(1, failure.Index);
            StringAssert.EndsWith(failure.Path.Resolved, "missing.wad2");
            Assert.IsFalse(string.IsNullOrWhiteSpace(failure.Error), "The answer says why the file did not load.");
            Assert.IsNull(settings.Wads[0].LoadException, "The wad on the disk loaded again.");
            Assert.AreEqual(steps, rig.UndoSteps, "A reload makes no undo step.");
            CollectionAssert.AreEqual(new[] { 0 }, reloaded.UnchangedWads?.ToArray(), "The file is the one that was loaded when the wad was added.");

            File.SetLastWriteTimeUtc(WadFile, File.GetLastWriteTimeUtc(WadFile).AddMinutes(1));

            Assert.IsNull(rig.Run(LevelSetupCommandIds.ReloadResources, Json(new { kinds = new[] { "wads" } })).ReadValue<ReloadResourcesResult>()!.UnchangedWads, "Another program wrote the file.");

            settings.Textures.Add(new LevelTexture());

            ReloadResourcesResult textures = rig.Run(LevelSetupCommandIds.ReloadResources, Json(new { kinds = new[] { "textures" } })).ReadValue<ReloadResourcesResult>()!;

            Assert.AreEqual(2, textures.Textures);
            Assert.AreEqual(0, textures.Wads);
            Assert.AreEqual(2, textures.Failed.Count, "The texture of the fixture is held in memory, and no file on the disk holds it; the texture without a path has nothing to read.");
            Assert.IsTrue(textures.Failed.All(static failed => failed.Kind == ReloadedResource.Textures));

            ReloadFailure withoutPath = textures.Failed[1];

            Assert.AreEqual(1, withoutPath.Index);
            Assert.IsNull(withoutPath.Path.Resolved);
            Assert.IsTrue(settings.Textures[1].IsUnavailable, "The texture without a path shows the placeholder, and the answer lists it.");
            Assert.AreEqual(steps, rig.UndoSteps);
        });
    }

    [TestMethod]
    public void ARemovedModelLeavesItsObjectsWithoutAModel_AndTheListFilterAndFingerprintCoverEveryPage()
    {
        WithRig(rig =>
        {
            LoadImportedGeometryResult loaded = rig.Run(ImportedGeometryCommandIds.Load, Json(new { path = ModelFile, name = "Floor quad" })).ReadValue<LoadImportedGeometryResult>()!;
            ImportedGeometryListResult filtered = rig.Run(ImportedGeometryCommandIds.List, Json(new { filter = "QUAD" })).ReadValue<ImportedGeometryListResult>()!;
            ImportedGeometryListResult secondPage = rig.Run(ImportedGeometryCommandIds.List, Json(new { offset = 1, limit = 1 })).ReadValue<ImportedGeometryListResult>()!;

            CollectionAssert.AreEqual(new[] { "Floor quad" }, filtered.Models.Select(static model => model.Name).ToArray(), "The filter matches the name or the path, ignoring case.");
            Assert.AreEqual(1, filtered.Total);
            Assert.AreEqual(loaded.Fingerprint, filtered.Fingerprint, "The fingerprint covers every model, whatever the filter.");
            Assert.AreEqual(loaded.Fingerprint, secondPage.Fingerprint, "The fingerprint covers every model, whatever the page.");

            RemoveImportedGeometryResult removed = rig.Run(ImportedGeometryCommandIds.Remove, Json(new { index = 0, fingerprint = secondPage.Fingerprint })).ReadValue<RemoveImportedGeometryResult>()!;

            Assert.AreEqual("Crate", removed.Removed.Name);
            Assert.AreEqual(2, removed.ObjectsWithoutModel, "The fixture places the crate in the hall, and the flip room of the hall holds its copy.");
            Assert.IsNull(rig.Handles.Imported!.Model, "The object stays without a model.");
            Assert.IsNull(rig.Handles.Flipped.Objects.OfType<ImportedGeometryInstance>().Single().Model, "The copy in the flip room stays without a model too.");
            Assert.IsNotNull(rig.Handles.Imported.Room, "The object stays in its room.");
            CollectionAssert.AreEqual(new[] { "Floor quad" }, removed.List.Models.Select(static model => model.Name).ToArray(), "The later model moved down to index 0.");
        });
    }

    [TestMethod]
    public void EveryCoreRunsWithStrictDialogs_AndShowsNothing()
    {
        foreach ((string id, CommandRunOutcome outcome, Func<Workspace, FixtureHandles, string?> arguments) in StrictCases())
        {
            StrictCoreRun run = ObjectsCommandTests.RunStrict(id, arguments, SelectionFor(id));

            Assert.AreEqual(outcome, run.Result.Outcome, id + ": " + run.Result.Message);
            run.AssertShowedNothing(id);
        }
    }

    /// <summary>The selection of the user that the run of a core starts from in the tables of the agent rules.</summary>
    /// <param name="id">The id of the core.</param>
    /// <returns>The selection.</returns>
    internal static Characterization.Selection SelectionFor(string id)
        => id == FlipMapsCommandIds.RemoveRoom ? s_onFlipRoom : Characterization.Selection.InRoom;

    internal static IEnumerable<(string Id, CommandRunOutcome Outcome, Func<Workspace, FixtureHandles, string?> Arguments)> StrictCases()
    {
        const CommandRunOutcome Done = CommandRunOutcome.Completed;

        yield return (TriggersCommandIds.Options, Done, (_, _) => Json(new { type = "trigger", targetType = "flipEffect", choices = "target", limit = 5 }));
        yield return (TriggersCommandIds.Add, Done, (_, _) => Json(new { room = 0, area = new { x0 = 1, z0 = 5, x1 = 2, z1 = 5 }, type = "trigger", targetType = "flipEffect", target = new { number = 5 } }));
        yield return (TriggersCommandIds.Edit, Done, (workspace, handles) => Json(new { trigger = Target(workspace, handles.SwitchTrigger), oneShot = false, codeBits = 31 }));
        yield return (VolumesCommandIds.Add, Done, (_, _) => Json(new { room = 0, x = 4, z = 6, shape = "box", size = new { x = 2048, y = 512, z = 1024 }, eventSet = new { name = "Trap events" } }));
        yield return (VolumesCommandIds.Edit, Done, (workspace, handles) => Json(new { volume = Target(workspace, handles.BoxVolume!), enabled = false }));
        yield return (VolumesCommandIds.AddEventSet, Done, (_, _) => Json(new { kind = "global", name = "Agent set", events = new[] { new { type = "onLevelStart", function = "Begin" } } }));
        yield return (VolumesCommandIds.EditEventSet, Done, (_, _) => Json(new { kind = "volume", set = new { index = 0 }, folder = "agent" }));
        yield return (VolumesCommandIds.RemoveEventSet, Done, (_, _) => Json(new { kind = "global", set = new { index = 0 } }));
        yield return (FlipMapsCommandIds.List, Done, (_, _) => "{}");
        yield return (FlipMapsCommandIds.AddRoom, Done, (_, _) => Json(new { room = 1, group = 1 }));
        yield return (FlipMapsCommandIds.RemoveRoom, Done, (_, _) => Json(new { room = FixtureLevel.FlippedSlot }));
        yield return (FlipMapsCommandIds.SetGroup, Done, (_, _) => Json(new { room = 0, group = 3 }));
        yield return (CamerasCommandIds.EditCamera, Done, (workspace, handles) => Json(new { camera = Target(workspace, handles.Camera), mode = "default", moveTimer = 2 }));
        yield return (CamerasCommandIds.ListFlybys, Done, (_, _) => "{}");
        yield return (CamerasCommandIds.AddFlyby, Done, (_, _) => Json(new { room = 0, x = 4, z = 4, sequence = 2 }));
        yield return (CamerasCommandIds.EditFlyby, Done, (workspace, handles) => Json(new { camera = Target(workspace, handles.FlybyFirst), fov = 60, setFlags = new[] { 2 } }));
        yield return (CamerasCommandIds.EditSink, Done, (workspace, handles) => Json(new { sink = Target(workspace, handles.Sink), strength = 10 }));
        yield return (ImportedGeometryCommandIds.List, Done, (_, _) => "{}");
        yield return (ImportedGeometryCommandIds.Load, Done, (_, _) => Json(new { path = ModelFile, scale = 1 }));
        yield return (ImportedGeometryCommandIds.Remove, Done, (workspace, _) => Json(new { index = 0, fingerprint = ModelsFingerprint(workspace) }));
        yield return (ImportedGeometryCommandIds.Add, Done, (_, _) => Json(new { room = 0, x = 4, z = 4, model = new { index = 0 } }));
        yield return (ImportedGeometryCommandIds.Edit, Done, (workspace, handles) => Json(new { geometry = Target(workspace, handles.Imported!), scale = 2, hidden = true }));
        yield return (LevelSetupCommandIds.Get, Done, (_, _) => null);
        yield return (LevelSetupCommandIds.Edit, Done, (_, _) => Json(new { fastMode = true, texturePadding = 16 }));
        yield return (LevelSetupCommandIds.AddWads, Done, (_, _) => Json(new { paths = new[] { WadFile } }));
        yield return (LevelSetupCommandIds.RemoveWad, Done, (workspace, _) => WithFile(workspace, static settings =>
        {
            settings.Wads.Add(new ReferencedWad(settings, WadFile));

            return settings.Wads.Count - 1;
        }));
        yield return (LevelSetupCommandIds.AddSoundCatalog, Done, (_, _) => Json(new { path = CatalogFile }));
        yield return (LevelSetupCommandIds.RemoveSoundCatalog, Done, (workspace, _) => WithFile(workspace, static settings =>
        {
            settings.SoundCatalogs.Add(new ReferencedSoundCatalog(settings, CatalogFile));

            return settings.SoundCatalogs.Count - 1;
        }));
        yield return (LevelSetupCommandIds.ListSounds, Done, (_, _) => Json(new { name = "a", limit = 5 }));
        yield return (LevelSetupCommandIds.ReloadResources, Done, (_, _) => Json(new { kinds = new[] { "wads", "soundCatalogs", "textures" } }));

        // Bad input and refusals: nothing is shown.
        yield return (VolumesCommandIds.Edit, CommandRunOutcome.InvalidArguments, (workspace, handles) => Json(new { volume = Target(workspace, handles.BoxVolume!), diameter = 512 }));
        yield return (FlipMapsCommandIds.AddRoom, CommandRunOutcome.Unavailable, (_, _) => Json(new { room = 0, group = 1 }));
        yield return (LevelSetupCommandIds.RemoveWad, CommandRunOutcome.Unavailable, (_, _) => Json(new { index = 0, fingerprint = "0000000000000000" }));
        yield return (ImportedGeometryCommandIds.Remove, CommandRunOutcome.Unavailable, (_, _) => Json(new { index = 0, fingerprint = "0000000000000000" }));
    }

    private static IEnumerable<(string Name, Func<DataRig, (string Id, string? Arguments)> Build)> UndoCases()
    {
        yield return ("add trigger", static rig => (TriggersCommandIds.Add, Json(new { room = 0, area = new { x0 = 1, z0 = 5, x1 = 2, z1 = 5 }, type = "trigger", targetType = "flipEffect", target = new { number = 5 } })));
        yield return ("edit trigger", static rig => (TriggersCommandIds.Edit, Json(new { trigger = Target(rig.Workspace, rig.Handles.SwitchTrigger), area = new { x0 = 1, z0 = 6, x1 = 1, z1 = 6 }, codeBits = 31 })));
        yield return ("add volume", static rig => (VolumesCommandIds.Add, Json(new { room = 0, x = 4, z = 6, shape = "sphere", diameter = 2048 })));
        yield return ("edit volume", static rig => (VolumesCommandIds.Edit, Json(new { volume = Target(rig.Workspace, rig.Handles.BoxVolume!), size = new { x = 2048, y = 256, z = 512 }, clearEventSet = true })));
        yield return ("add event set", static rig => (VolumesCommandIds.AddEventSet, Json(new { kind = "volume", name = "Doors", activators = new[] { "npcs" }, events = new[] { new { type = "onVolumeEnter", function = "OpenDoors" } } })));
        yield return ("rename event set", static rig => (VolumesCommandIds.EditEventSet, Json(new { kind = "volume", set = new { name = "Trap events" }, name = "Traps" })));
        yield return ("remove event set", static rig => (VolumesCommandIds.RemoveEventSet, Json(new { kind = "volume", set = new { index = 0 } })));
        yield return ("add flip room", static rig => (FlipMapsCommandIds.AddRoom, Json(new { room = 1, group = 1 })));
        yield return ("remove flip room", static rig => (FlipMapsCommandIds.RemoveRoom, Json(new { room = 0 })));
        yield return ("set flip group", static rig => (FlipMapsCommandIds.SetGroup, Json(new { room = FixtureLevel.FlippedSlot, group = 3 })));
        yield return ("edit camera", static rig => (CamerasCommandIds.EditCamera, Json(new { camera = Target(rig.Workspace, rig.Handles.Camera), mode = "default", moveTimer = 2 })));
        yield return ("insert flyby", static rig => (CamerasCommandIds.AddFlyby, Json(new { room = 0, x = 4, z = 4, sequence = 1, number = 0 })));
        yield return ("edit flyby", static rig => (CamerasCommandIds.EditFlyby, Json(new { camera = Target(rig.Workspace, rig.Handles.FlybySecond), number = 5, flags = 3, depthOfField = new { mode = "front", distance = 2048, range = 512, strength = 0.5 } })));
        yield return ("edit sink", static rig => (CamerasCommandIds.EditSink, Json(new { sink = Target(rig.Workspace, rig.Handles.Sink), strength = 32 })));
        yield return ("load model", static rig => (ImportedGeometryCommandIds.Load, Json(new { path = ModelFile })));
        yield return ("remove model", static rig => (ImportedGeometryCommandIds.Remove, Json(new { index = 0, fingerprint = ModelsFingerprint(rig.Workspace) })));
        yield return ("add imported geometry", static rig => (ImportedGeometryCommandIds.Add, Json(new { room = 0, x = 4, z = 4, model = new { name = "Crate" }, height = 256, rotationY = 90 })));
        yield return ("edit imported geometry", static rig => (ImportedGeometryCommandIds.Edit, Json(new { geometry = Target(rig.Workspace, rig.Handles.Imported!), color = new { r = 0.5, g = 0.5, b = 1 }, lightingModel = "noLighting" })));
        yield return ("edit level settings", static rig => (LevelSetupCommandIds.Edit, Json(new { fastMode = true, texturePadding = 16, selectSounds = new[] { 9 }, deselectSounds = new[] { 3 } })));
        yield return ("add wad", static rig => (LevelSetupCommandIds.AddWads, Json(new { paths = new[] { WadFile } })));
        yield return ("add sound catalog", static rig => (LevelSetupCommandIds.AddSoundCatalog, Json(new { path = CatalogFile, selectAllSounds = true })));
    }

    private static IEnumerable<(string Name, FixtureKind Kind, CommandRunOutcome Outcome, Func<DataRig, (string Id, string Arguments)> Build)> RefusalCases()
    {
        const FixtureKind Ten = FixtureKind.TombEngine;
        const FixtureKind Tr2 = FixtureKind.Tr2;
        const CommandRunOutcome Invalid = CommandRunOutcome.InvalidArguments;
        const CommandRunOutcome Refused = CommandRunOutcome.Unavailable;

        yield return ("a volume in TR2", Tr2, Refused, static rig => (VolumesCommandIds.Add, Json(new { room = 0, x = 4, z = 6, shape = "box" })));
        yield return ("an event set in TR2", Tr2, Refused, static rig => (VolumesCommandIds.AddEventSet, Json(new { kind = "volume", name = "Set" })));
        yield return ("a flyby camera in TR2", Tr2, Refused, static rig => (CamerasCommandIds.AddFlyby, Json(new { room = 0, x = 4, z = 4, sequence = 0 })));
        yield return ("a locked camera in TR2", Tr2, Refused, static rig => (CamerasCommandIds.EditCamera, Json(new { camera = Target(rig.Workspace, rig.Handles.Camera), mode = "locked" })));
        yield return ("a glide out outside TRNG", Ten, Refused, static rig => (CamerasCommandIds.EditCamera, Json(new { camera = Target(rig.Workspace, rig.Handles.Camera), glideOut = true })));
        yield return ("a flip group above 14 in TR2", Tr2, Invalid, static rig => (FlipMapsCommandIds.AddRoom, Json(new { room = 1, group = 20 })));
        yield return ("a second flip group in TR2", Tr2, Invalid, static rig => (FlipMapsCommandIds.AddRoom, Json(new { room = 1, group = 1 })));
        yield return ("a second flip room", Ten, Refused, static rig => (FlipMapsCommandIds.AddRoom, Json(new { room = FixtureLevel.FlippedSlot, group = 1 })));
        yield return ("a room without a flip room", Ten, Refused, static rig => (FlipMapsCommandIds.RemoveRoom, Json(new { room = 1 })));
        yield return ("a box too small", Ten, Invalid, static rig => (VolumesCommandIds.Add, Json(new { room = 0, x = 4, z = 6, shape = "box", size = new { x = 16, y = 512, z = 512 } })));
        yield return ("a sphere too large", Ten, Invalid, static rig => (VolumesCommandIds.Add, Json(new { room = 0, x = 4, z = 6, shape = "sphere", diameter = 20000 })));
        yield return ("an event set name taken", Ten, Invalid, static rig => (VolumesCommandIds.AddEventSet, Json(new { kind = "volume", name = "Trap events" })));
        yield return ("a volume event in a global set", Ten, Invalid, static rig => (VolumesCommandIds.AddEventSet, Json(new { kind = "global", name = "Set", events = new[] { new { type = "onVolumeEnter", function = "F" } } })));
        yield return ("a sink strength of 0", Ten, Invalid, static rig => (CamerasCommandIds.EditSink, Json(new { sink = Target(rig.Workspace, rig.Handles.Sink), strength = 0 })));
        yield return ("a flyby number above 255", Ten, Invalid, static rig => (CamerasCommandIds.EditFlyby, Json(new { camera = Target(rig.Workspace, rig.Handles.FlybyFirst), number = 256 })));
        yield return ("a one shot volume event", Ten, Invalid, static rig => (TriggersCommandIds.Edit, Json(new { trigger = Target(rig.Workspace, rig.Handles.StringTrigger), oneShot = true })));
        yield return ("an unknown event set", Ten, Invalid, static rig => (TriggersCommandIds.Edit, Json(new { trigger = Target(rig.Workspace, rig.Handles.StringTrigger), target = new { text = "No such set" } })));
        yield return ("an option that Tomb Engine does not use", Ten, Refused, static rig => (LevelSetupCommandIds.Edit, Json(new { fastMode = true, quickStart = true })));
        yield return ("a model removed with a stale fingerprint", Ten, Refused, static rig =>
        {
            string fingerprint = ModelsFingerprint(rig.Workspace);

            rig.Run(ImportedGeometryCommandIds.Load, Json(new { path = ModelFile })).AssertCompleted();

            return (ImportedGeometryCommandIds.Remove, Json(new { index = 0, fingerprint }));
        });
        yield return ("a sound catalog that the level does not have", Ten, Invalid, static rig => (LevelSetupCommandIds.ListSounds, Json(new { catalog = 3 })));
        yield return ("a reload of no kind of file", Ten, Invalid, static rig => (LevelSetupCommandIds.ReloadResources, Json(new { kinds = Array.Empty<string>() })));
        yield return ("a texture padding above 128", Ten, Invalid, static rig => (LevelSetupCommandIds.Edit, Json(new { texturePadding = 200 })));
        yield return ("a missing wad file", Ten, Invalid, static rig => (LevelSetupCommandIds.AddWads, Json(new { paths = new[] { Path.Combine(s_files.Value, "missing.wad2") } })));
        yield return ("an imported model loaded twice", Ten, Refused, static rig =>
        {
            rig.Run(ImportedGeometryCommandIds.Load, Json(new { path = ModelFile })).AssertCompleted();

            return (ImportedGeometryCommandIds.Load, Json(new { path = ModelFile }));
        });
    }

    private static string WadFile
        => Path.Combine(s_files.Value, "empty.wad2");

    private static string NewerWadFile
        => Path.Combine(s_files.Value, "newer.wad2");

    private static string CatalogFile
        => Path.Combine(s_files.Value, "sounds.xml");

    private static string ModelFile
        => Path.Combine(s_files.Value, "quad.obj");

    // The files that the loads take: an empty Tomb Engine wad, an empty wad of a game version that nobody knows, a catalog of one sound (id 42) and a textured quad.
    private static string WriteFiles()
    {
        string folder = Directory.CreateTempSubdirectory("te-level-data-").FullName;

        Wad2Writer.SaveToFile(new Wad2 { GameVersion = TRVersion.Game.TombEngine }, Path.Combine(folder, "empty.wad2"));
        Wad2Writer.SaveToFile(new Wad2 { GameVersion = (TRVersion.Game)19 }, Path.Combine(folder, "newer.wad2"));
        WadSounds.SaveToXml(Path.Combine(folder, "sounds.xml"), new WadSounds([new WadSoundInfo(42)]));
        ImageC.Black.SaveToFile(Path.Combine(folder, "floor.png"));
        File.WriteAllText(Path.Combine(folder, "quad.mtl"), "newmtl Floor\nmap_Kd floor.png\n");
        File.WriteAllText(Path.Combine(folder, "quad.obj"), "mtllib quad.mtl\no Floor\nusemtl Floor\nv 0 0 0\nv 100 0 0\nv 100 100 0\nv 0 100 0\nvt 0 0\nvt 1 0\nvt 1 1\nvt 0 1\nf 1/1 2/2 3/3 4/4\n");

        return folder;
    }

    // The fingerprint of the models of the level, which importedGeometry.remove checks.
    private static string ModelsFingerprint(Workspace workspace)
        => workspace.Get<IImportedGeometryServices>().List(new ImportedGeometryListArguments()).Fingerprint;

    // Adds a wad or a catalog to the level of a run and gives the arguments of its removal: its index with the fingerprint of the settings.
    private static string WithFile(Workspace workspace, Func<LevelSettings, int> add)
    {
        int index = add(workspace.Level.Settings);
        string fingerprint = workspace.Get<ILevelSetupServices>().Get().Fingerprint;

        return Json(new { index, fingerprint });
    }

    private static SoundListResult ListSounds(DataRig rig, string arguments)
    {
        CommandRunResult run = rig.Run(LevelSetupCommandIds.ListSounds, arguments);

        run.AssertCompleted();

        return run.ReadValue<SoundListResult>()!;
    }

    private static string Json(object value)
        => JsonSerializer.Serialize(value, s_json);

    private static object Target(Workspace workspace, ObjectInstance instance)
    {
        ObjectResult described = workspace.Get<ObjectLookup>().Describe(instance);

        return new { room = described.Object.Room, index = described.Object.Index, fingerprint = described.Fingerprint };
    }

    private static void WithRig(Action<DataRig> body, FixtureKind kind = FixtureKind.TombEngine)
        => StaWorker.Run(
            "A level data test",
            () =>
            {
                using var guard = new WindowCreationGuard();

                NgCatalogLoader.EnsureLoaded();

                (Workspace workspace, FixtureHandles handles) = FixtureWorkspace.Create(kind);

                try
                {
                    using var rig = new DataRig(workspace, handles);

                    body(rig);

                    return 0;
                }
                finally
                {
                    workspace.Dispose();
                }
            });

    /// <summary>A workspace over the fixture with a command host: the agent runner for the cores and the runner of the surfaces for the undo.</summary>
    private sealed class DataRig : IDisposable
    {
        private readonly GroupHostRig _rig;

        public DataRig(Workspace workspace, FixtureHandles handles)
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

        public string Dump()
            => LevelTextDump.Create(Workspace.Level, LevelDumpOptions.WithoutUiState);

        public void Dispose()
            => _rig.Dispose();
    }
}
