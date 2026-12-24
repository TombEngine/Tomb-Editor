using System.Collections.Generic;
using System.Linq;
using TestSupport;
using TombEditor.Triggers;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Triggers;
using TombLib.Wad;

namespace TombEditor.Tests.Triggers;

/// <summary>What the triggers point at that the user adds for a selected object, and the type that they start with.</summary>
[TestClass]
public sealed class NewTriggersTests
{
    private static readonly RectangleInt2 s_area = new(2, 3, 2, 4);

    // The names of the slots say which moveable is a switch.
    [ClassInitialize]
    public static void LoadCatalogs(TestContext context)
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    [DataRow("moveable", TRVersion.Game.TR4, "Object at the object")]
    [DataRow("flyby camera", TRVersion.Game.TR4, "FlyByCamera at the object")]
    [DataRow("camera", TRVersion.Game.TR4, "Camera at the object")]
    [DataRow("sink", TRVersion.Game.TR4, "Sink at the object")]
    [DataRow("static mesh", TRVersion.Game.TR4, "FlipEffect at nothing")]
    [DataRow("static mesh", TRVersion.Game.TRNG, "FlipEffect at 160, timer at the object")]
    [DataRow("volume", TRVersion.Game.TombEngine, "VolumeEvent at Door")]
    [DataRow("volume", TRVersion.Game.TRNG, "FlipEffect at nothing")]
    [DataRow("volume without an event set", TRVersion.Game.TombEngine, "FlipEffect at nothing")]
    [DataRow("light", TRVersion.Game.TR4, "FlipEffect at nothing")]
    [DataRow("nothing", TRVersion.Game.TR4, "FlipEffect at nothing")]
    public void TheFirstTriggerPointsAtTheObject(string kind, TRVersion.Game game, string expected)
    {
        ObjectInstance? target = kind switch
        {
            "moveable" => new MoveableInstance(),
            "flyby camera" => new FlybyCameraInstance(),
            "camera" => new CameraInstance(),
            "sink" => new SinkInstance(),
            "static mesh" => new StaticInstance(),
            "volume" => new BoxVolumeInstance { EventSet = new VolumeEventSet { Name = "Door" } },
            "volume without an event set" => new BoxVolumeInstance(),
            "light" => new LightInstance(LightType.Point),
            _ => null
        };

        TriggerInstance trigger = NewTriggers.For(new LevelSettings { GameVersion = game }, s_area, target, usesTypeOfTarget: true).Complete().Single();

        Assert.AreEqual(expected, $"{trigger.TargetType} at {Describe(trigger.Target)}{(trigger.Timer is null ? string.Empty : $", timer at {Describe(trigger.Timer)}")}");
        Assert.AreEqual(s_area, trigger.Area);

        string Describe(ITriggerParameter? parameter) => parameter switch
        {
            null => "nothing",
            TriggerParameterUshort number => number.Key.ToString(),
            TriggerParameterString text => text.Value,
            _ => ReferenceEquals(parameter, target) ? "the object" : "another object"
        };
    }

    [TestMethod]
    [DataRow(true, "Switch at 1, Trigger at 0, Trigger at 2")]
    [DataRow(false, "Trigger at 0, Trigger at 1, Trigger at 2")]
    public void AGroupGivesEveryMoveableATrigger_AndASwitchComesFirst(bool usesTypeOfTarget, string expected)
    {
        MoveableInstance[] members = [NewMoveable(null), NewMoveable(TriggerType.Switch), NewMoveable(null)];
        var group = new ObjectGroup([new CameraInstance(), .. members]);

        IReadOnlyList<TriggerInstance> triggers = Plan(group, usesTypeOfTarget).Complete();

        Assert.AreEqual(expected, string.Join(", ", triggers.Select(trigger => $"{trigger.TriggerType} at {members.ToList().IndexOf((MoveableInstance)trigger.Target)}")));
    }

    [TestMethod]
    public void WhatTheUserSets_IsInAllOfThem_ButTheTypeOfASwitch()
    {
        NewTriggers plain = Plan(new ObjectGroup([NewMoveable(null), NewMoveable(null)]), usesTypeOfTarget: true);

        plain.First.TriggerType = TriggerType.Pad;
        plain.First.OneShot = true;

        Assert.IsTrue(plain.Complete().All(static trigger => trigger is { TriggerType: TriggerType.Pad, OneShot: true }));

        NewTriggers withSwitch = Plan(new ObjectGroup([NewMoveable(TriggerType.Switch), NewMoveable(null)]), usesTypeOfTarget: true);

        withSwitch.First.TriggerType = TriggerType.Pad;

        CollectionAssert.AreEqual(new[] { TriggerType.Pad, TriggerType.Trigger }, withSwitch.Complete().Select(static trigger => trigger.TriggerType).ToList());
    }

    [TestMethod]
    public void ATriggerThatTheUserPointsElsewhere_StaysAlone()
    {
        NewTriggers triggers = Plan(new ObjectGroup([NewMoveable(null), NewMoveable(null)]), usesTypeOfTarget: true);

        triggers.First.TargetType = TriggerTargetType.Camera;
        triggers.First.Target = new CameraInstance();

        Assert.AreSame(triggers.First, triggers.Complete().Single());
    }

    private static NewTriggers Plan(ObjectInstance target, bool usesTypeOfTarget)
        => NewTriggers.For(new LevelSettings { GameVersion = TRVersion.Game.TR4 }, s_area, target, usesTypeOfTarget);

    private static MoveableInstance NewMoveable(TriggerType? kind)
        => new() { WadObjectId = new WadMoveableId(Enumerable.Range(0, 1000).Select(static i => (uint)i).First(id => TriggerTypeDefaults.OfMoveable(TRVersion.Game.TR4, id) == kind)) };
}
