using System.Numerics;
using TestSupport;
using TombEditor.Extensions;
using TombEditor.Objects;
using TombLib;
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.NG;
using static TombEditor.Tests.ExtensionHosting.TriggerEditsByHandTests;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// What an extension reads of the triggers and what an edit does to them.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class TriggerEditsTests
{
    private static readonly SectorArea s_sector = new(3, 3, 1, 1);

    [TestMethod]
    public void EveryTypeOfTheEditor_HasItsName()
    {
        using var rig = new RoomEditRig();

        string[] types = [.. Enum.GetValues<TriggerType>().Select(type => $"{type}: {Read(trigger => trigger.TriggerType = type).Type}")];
        string[] targetTypes = [.. Enum.GetValues<TriggerTargetType>().Select(type => $"{type}: {Read(trigger => trigger.TargetType = type).TargetType}")];

        CollectionAssert.AreEqual(Enum.GetNames<TriggerType>().Select(static name => $"{name}: {name.Replace("Ng", string.Empty)}").ToArray(), types);
        CollectionAssert.AreEqual(
            Enum.GetNames<TriggerTargetType>().Select(static name => $"{name}: {name.Replace("Ng", string.Empty).Replace("FlyBy", "Flyby").Replace("Timerfield", "TimerField")}").ToArray(), targetTypes);

        LevelTrigger Read(Action<TriggerInstance> write)
        {
            write(rig.ToWolf);
            return Find(rig, rig.ToWolf).Trigger!;
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR2)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void EveryNumberedTriggerOfTheWindow_IsTaken_AndComesBackAsItWasGiven(TRVersion.Game version)
    {
        using var source = new TriggerLevel(version);
        using var rig = new LevelEditRig(source.Level);
        List<TriggerInstance> offered = [.. TriggerLevel.Families.SelectMany(family => family.Numbers.Select(number => Make(source.Level, family, number))).OfType<TriggerInstance>()];

        // The names of the numbers are those of the window too.
        string[] expected = [.. offered.Select(static trigger => $"{trigger} {trigger.Plugin}")];
        LevelEditOutcome outcome = rig.Apply([.. offered.Select(trigger => new AddTrigger(rig.IdOf(source.Hall), s_sector, Convert(rig, trigger)))]);

        Assert.IsTrue(offered.Count > (version == TRVersion.Game.TRNG ? 500 : 5), offered.Count.ToString());
        Assert.AreEqual((LevelEditOutcomeKind.Applied, null), (outcome.Kind, outcome.Reason));
        Assert.AreEqual(string.Join(Environment.NewLine, expected), string.Join(Environment.NewLine, source.Hall.Sectors[3, 3].Triggers.Select(static trigger => $"{trigger} {trigger.Plugin}".Replace($" in '{trigger.Room}'", string.Empty))));
        Assert.IsTrue(source.Hall.Sectors[3, 3].Triggers.All(trigger => NgParameterInfo.TriggerIsValid(source.Level.Settings, trigger)));

        LevelObject[] read = [.. rig.Extension.Read()!.Objects.Where(static read => read.Kind == LevelObjectKind.Trigger)];

        CollectionAssert.AreEqual(outcome.Added.ToArray(), read.Select(static trigger => trigger.Id).ToArray());
        Assert.AreEqual(LevelEditOutcomeKind.Unchanged, rig.Apply([.. read.Select(static trigger => new ChangeTrigger(trigger.Id) { Values = trigger.Trigger, Area = trigger.Area })]).Kind);

        rig.Workspace.Undo.Undo();
        Assert.AreEqual(0, source.Hall.Triggers.Count());
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void OnlyWhatTheWindowTakes_IsTaken(TRVersion.Game version)
    {
        using var source = new TriggerLevel(version);
        using var rig = new LevelEditRig(source.Level);
        List<string> failures = [];
        int taken = 0;

        foreach (TriggerTargetType targetType in Enum.GetValues<TriggerTargetType>())
        {
            foreach ((string name, ITriggerParameter? target) in source.Things)
            {
                foreach ((string timerName, ITriggerParameter? timer) in source.Things)
                {
                    var trigger = new TriggerInstance(default) { TargetType = targetType, Target = target, Timer = timer };
                    LevelEditOutcome outcome = rig.Apply(new AddTrigger(rig.IdOf(source.Hall), s_sector, Convert(rig, trigger)));
                    bool isTaken = outcome.Kind == LevelEditOutcomeKind.Applied;

                    // An edit takes less only where the window has no such number or name in its lists.
                    bool isOffered = NgParameterInfo.TriggerIsValid(source.Level.Settings, trigger)
                        && IsListed(NgParameterInfo.GetTargetRange(source.Level.Settings, trigger.TriggerType, targetType, timer, trigger.Plugin), target)
                        && IsListed(NgParameterInfo.GetTimerRange(source.Level.Settings, trigger.TriggerType, targetType, target, trigger.Plugin), timer);

                    if (isTaken != isOffered)
                        failures.Add($"{targetType}, target {name}, timer {timerName}: {outcome.Kind} {outcome.Reason}");

                    if (!isTaken)
                    {
                        Assert.AreEqual(LevelEditOutcomeKind.Refused, outcome.Kind);
                        continue;
                    }

                    taken++;
                    rig.Workspace.Undo.Undo();
                }
            }
        }

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, failures));
        Assert.IsTrue(taken > 5);

        bool IsListed(NgParameterRange range, ITriggerParameter? parameter)
            => parameter is null or ObjectInstance or Room || range.BuildList(source.Level) is not { } list || list.Any(parameter.Equals);
    }

    [TestMethod]
    public void TheCodeBitsOfAPlugin_FollowItsExtraValue()
    {
        using var source = new TriggerLevel(TRVersion.Game.TRNG);
        using var rig = new LevelEditRig(source.Level);
        int plugin = NgParameterInfo.GetPluginRange(source.Level.Settings).BuildList(source.Level).Cast<TriggerParameterUshort>().Single(static item => item.Key != 0).Key;
        var values = new LevelTrigger { TargetType = LevelTriggerTargetType.FlipEffect, Target = 2, Timer = rig.IdOf(source.Hall), Extra = 32, Plugin = plugin };

        Assert.AreEqual((LevelEditOutcomeKind.Applied, null), End(rig.Apply(new AddTrigger(rig.IdOf(source.Hall), s_sector, values))));
        Assert.AreEqual((true, 0), (source.Hall.Triggers.Single().OneShot, source.Hall.Triggers.Single().CodeBits));
        Assert.AreEqual((LevelEditOutcomeKind.Refused, "The level has no such plugin."), End(rig.Apply(new AddTrigger(rig.IdOf(source.Hall), s_sector, values with { Plugin = plugin + 1 }))));
        Assert.AreEqual((LevelEditOutcomeKind.Refused, "The extra value does not fit the types, the target and the timer of the trigger."), End(rig.Apply(new AddTrigger(rig.IdOf(source.Hall), s_sector, values with { Extra = 2 }))));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void OneEdit_AddsARoomWithAnObjectAndTriggersForBoth(TRVersion.Game version)
    {
        using var rig = new RoomEditRig(version);
        RoomId room = RoomId.CreateNew();
        ObjectId wolf = ObjectId.CreateNew();
        ObjectId trigger = ObjectId.CreateNew();
        string before = rig.Show();

        // The order of the changes does not count.
        LevelEditOutcome outcome = rig.Apply(
            new AddTrigger(room, new SectorArea(1, 1, 4, 4), new LevelTrigger { Target = wolf, Type = LevelTriggerType.Heavy }) { Id = trigger },
            new ChangeTrigger(rig.IdOf(rig.ToBear)) { Values = new LevelTrigger { Target = wolf } },
            new AddObject(LevelObjectKind.Moveable, room, new Vector3(41 * 1024, 0, 1024)) { Slot = new WadSlot(WadObjectKind.Moveable, LevelEditRig.WolfSlot), Id = wolf },
            new AddRoom(new Vector3(40 * 1024, 0, 0), 6, 7, 1024) { Id = room });

        Assert.AreEqual((LevelEditOutcomeKind.Applied, null), End(outcome));
        CollectionAssert.AreEqual(new[] { trigger, wolf }, outcome.Added.ToArray());

        LevelObject added = rig.Base.Extension.Read()!.Objects.Single(read => read.Id == trigger);

        Assert.AreEqual((room, wolf, new SectorArea(1, 1, 4, 4)), (added.Room, added.TargetObject, added.Area));
        Assert.AreEqual(new LevelTrigger { Type = LevelTriggerType.Heavy, TargetType = LevelTriggerTargetType.Object, Target = wolf, Timer = 0, Extra = TriggerValue.None, CodeBits = 31, IsOneShot = false, Plugin = version == TRVersion.Game.TRNG ? 0 : null }, added.Trigger);
        Assert.AreEqual(wolf, Find(rig, rig.ToBear).TargetObject);
        CollectionAssert.AreEqual(new[] { trigger }, rig.Base.Extension.ReadSectors(room)![2, 2].Triggers.ToArray());

        string after = rig.Show();

        rig.Undo.Undo();
        SectorEditRig.AssertSame(before, rig.Show(), "undone");
        rig.Undo.Redo();
        SectorEditRig.AssertSame(after, rig.Show(), "done again");
        Assert.AreEqual(RoomEditRig.Describe(rig.Level), rig.SaveAndLoad());
    }

    [TestMethod]
    public void WhatIsNotPossible_IsRefused_AndNothingChanges()
    {
        using var rig = new RoomEditRig(TRVersion.Game.TR4);
        RoomId hall = rig.IdOf(rig.Hall);
        ObjectId wolf = rig.IdOf(rig.Base.Wolf);
        ObjectId toWolf = rig.IdOf(rig.ToWolf);
        ObjectId toBear = rig.IdOf(rig.ToBear);
        var plain = new LevelTrigger { Target = wolf };
        string before = rig.Show();

        (LevelChange[] Changes, int Refused, string Reason)[] wrong =
        [
            ([new AddTrigger(hall, s_sector, new LevelTrigger())], 0, "The trigger needs a target."),
            ([new AddTrigger(hall, s_sector, plain with { Target = rig.IdOf(rig.Base.Tree) })], 0, "The level has no such target for a trigger of these types."),
            ([new AddTrigger(hall, s_sector, plain with { Target = 5 })], 0, "The level has no such target for a trigger of these types."),
            ([new AddTrigger(hall, s_sector, plain with { Target = ObjectId.CreateNew() })], 0, "The level does not have this object any more."),
            ([new AddTrigger(hall, s_sector, plain with { TargetType = LevelTriggerTargetType.FlipOn, Target = 200 })], 0, "The level has no such target for a trigger of these types."),
            ([new AddTrigger(hall, s_sector, plain with { TargetType = LevelTriggerTargetType.PlayAudio, Target = 70000 })], 0, "A number of a trigger is from -32768 to 65535."),
            ([new AddTrigger(hall, s_sector, plain with { Timer = "soon" })], 0, "The timer does not fit the types and the target of the trigger."),
            ([new AddTrigger(hall, s_sector, plain with { Extra = 1 })], 0, "The extra value does not fit the types, the target and the timer of the trigger."),
            ([new AddTrigger(hall, s_sector, plain with { CodeBits = 32 })], 0, "The code bits of a trigger are from 0 to 31."),
            ([new AddTrigger(hall, s_sector, plain with { Plugin = 1 })], 0, "The level has no such plugin."),
            ([new AddTrigger(hall, s_sector, plain with { Type = LevelTriggerType.Crawl })], 0, "The level has no triggers of the type 'Crawl'."),
            ([new AddTrigger(hall, s_sector, plain with { Type = (LevelTriggerType)99 })], 0, "The level has no triggers of the type '99'."),
            ([new AddTrigger(hall, s_sector, plain with { TargetType = LevelTriggerTargetType.VolumeEvent, Target = "Fire" })], 0, "A trigger of this type cannot have the target type 'VolumeEvent' in this level."),
            ([new AddTrigger(hall, new SectorArea(18, 3, 3, 1), plain)], 0, "The room has 20 by 20 sectors, and this one is outside of it."),
            ([new AddTrigger(hall, new SectorArea(3, 3, int.MaxValue, 1), plain)], 0, "The room has 20 by 20 sectors, and this one is outside of it."),
            ([new ChangeTrigger(toWolf) { Area = new SectorArea(1, 6, 1, int.MaxValue) }], 0, "The room has 8 by 10 sectors, and this one is outside of it."),
            ([new AddTrigger(hall, new SectorArea(3, 3, 0, 1), plain)], 0, "The room has 20 by 20 sectors, and this one is outside of it."),
            ([new DeleteObject(wolf), new AddTrigger(hall, s_sector, plain)], 1, "The edit deletes what the trigger points at."),
            ([new ChangeTrigger(toBear) { Values = plain }, new DeleteRoom(hall) { WithPortals = true, WithTriggers = true }], 0, "The edit deletes what the trigger points at."),
            ([new DeleteTrigger(toWolf), new ChangeTrigger(toWolf) { Values = plain }], 1, "The object is named by two changes."),
            ([new DeleteTrigger(wolf)], 0, "The object is no trigger."),
            ([new ResizeRoom(rig.IdOf(rig.Loft), new SectorArea(0, 0, 5, 5)) { WithPortals = true, WithTriggers = true }, new ChangeTrigger(toBear) { Values = plain }], 1, "The new size of the room takes the trigger away."),
            ([new ResizeRoom(rig.IdOf(rig.Loft), new SectorArea(0, 0, 7, 10)) { WithPortals = true }], 0, "The new size cuts triggers, and the edit does not name them."),
            ([new ChangeTrigger(toBear) { Values = new LevelTrigger { CodeBits = 1 } }, new DeleteRoom(rig.IdOf(rig.Loft)) { WithPortals = true }], 0, "The room is deleted by the same edit.")
        ];

        List<string> failures = [];

        foreach ((LevelChange[] changes, int refused, string reason) in wrong)
        {
            LevelEditOutcome outcome = rig.Apply(changes);

            if ((outcome.Kind, outcome.Reason, outcome.RefusedChange) != (LevelEditOutcomeKind.Refused, reason, refused))
                failures.Add($"{reason} but: {outcome.Kind} {outcome.Reason} {outcome.RefusedChange}");
        }

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, failures));
        SectorEditRig.AssertSame(before, rig.Show(), "after the refusals");
        Assert.IsFalse(rig.Undo.UndoPossible);
    }

    [TestMethod]
    public void ATriggerWithAnotherTarget_DoesNotGoWithTheOldOne()
    {
        using var rig = new RoomEditRig(TRVersion.Game.TRNG);
        ObjectId fox = ObjectId.CreateNew();
        TriggerInstance other = rig.Hall.Triggers.Single();
        TriggerInstance copy = rig.Flipped.Triggers.Single();
        string before = rig.Show();

        // The hall and the flip room have other triggers for the wolf, and the object in the place of the wolf has its name.
        LevelEditOutcome outcome = rig.Apply(
            new DeleteObject(rig.IdOf(rig.Base.Wolf)),
            new ChangeTrigger(rig.IdOf(rig.ToWolf)) { Values = new LevelTrigger { Target = fox } },
            new AddObject(LevelObjectKind.Moveable, rig.IdOf(rig.Hall), rig.Base.Wolf.WorldPosition) { Slot = new WadSlot(WadObjectKind.Moveable, LevelEditRig.BearSlot), Id = fox });

        Assert.AreEqual((LevelEditOutcomeKind.Applied, null), End(outcome));
        CollectionAssert.AreEquivalent(new[] { rig.IdOf(other), rig.IdOf(copy) }, outcome.AlsoDeleted.ToArray());
        Assert.AreEqual(fox, Find(rig, rig.ToWolf).TargetObject);
        AssertUndoAndRedo(rig, before);
        rig.Undo.Undo();

        // The same with a room, whose triggers need no word then.
        LevelChange[] changes =
        [
            new DeleteRoom(rig.IdOf(rig.Hall)) { WithPortals = true },
            new ChangeTrigger(rig.IdOf(rig.ToWolf)) { Values = new LevelTrigger { Target = rig.IdOf(rig.Bear) } }
        ];

        // The flip room has a copy of the trigger.
        Assert.AreEqual("Triggers of other rooms point at the room or into it, and the edit does not name them.", rig.Apply(changes).Reason);
        outcome = rig.Apply([.. changes, new DeleteTrigger(rig.IdOf(rig.Flipped.Triggers.Single()))]);
        Assert.AreEqual((LevelEditOutcomeKind.Applied, null), End(outcome));
        Assert.AreSame(rig.Bear, rig.Attic.Triggers.Single().Target);
        Assert.IsFalse(outcome.AlsoDeleted.Contains(rig.IdOf(rig.ToWolf)));
        AssertUndoAndRedo(rig, before);
    }

    [TestMethod]
    public void ARoomWithAnotherSize_TakesItsTriggersAlong()
    {
        using var rig = new RoomEditRig(TRVersion.Game.TR4);
        ObjectId toBear = rig.IdOf(rig.ToBear);
        RoomId loft = rig.IdOf(rig.Loft);
        ObjectId added = ObjectId.CreateNew();
        string before = rig.Show();

        // The sectors are those of the new size, for a trigger that was there and for a new one.
        LevelEditOutcome outcome = rig.Apply(
            new ResizeRoom(loft, new SectorArea(1, 1, 6, 9)) { WithPortals = true },
            new ChangeTrigger(toBear) { Area = new SectorArea(1, 1, 3, 2), Values = new LevelTrigger { IsOneShot = true } },
            new AddTrigger(loft, new SectorArea(5, 8, 1, 1), new LevelTrigger { Target = rig.IdOf(rig.Bear) }) { Id = added });

        Assert.AreEqual((LevelEditOutcomeKind.Applied, null), End(outcome));
        CollectionAssert.AreEqual(new[] { (toBear, new SectorArea(1, 1, 3, 2), true), (added, new SectorArea(5, 8, 1, 1), false) },
            rig.Base.Extension.Read()!.Objects.Where(read => read.Room == loft && read.Trigger is not null).Select(static read => (read.Id, read.Area!.Value, read.Trigger!.IsOneShot!.Value)).ToArray());
        AssertUndoAndRedo(rig, before);

        // A deleted trigger needs no word either, also when the new size took it already.
        before = rig.Show();
        outcome = rig.Apply(new ResizeRoom(loft, new SectorArea(0, 0, 5, 5)) { WithPortals = true }, new DeleteTrigger(toBear), new DeleteTrigger(added));
        Assert.AreEqual((LevelEditOutcomeKind.Applied, null, 0), (outcome.Kind, outcome.Reason, rig.Loft.Triggers.Count()));
        Assert.IsFalse(outcome.AlsoDeleted.Contains(toBear) || outcome.AlsoDeleted.Contains(added));
        AssertUndoAndRedo(rig, before);
    }

    [TestMethod]
    public void TheTriggersOfASector_KeepTheirOrder()
    {
        using var rig = new RoomEditRig(TRVersion.Game.TR4);
        RoomId cellar = rig.IdOf(rig.Cellar);
        ObjectId[] ids = [.. Enumerable.Range(0, 4).Select(static _ => ObjectId.CreateNew())];

        rig.Apply([.. ids.Select((id, index) => new AddTrigger(cellar, s_sector, new LevelTrigger { TargetType = LevelTriggerTargetType.PlayAudio, Target = index }) { Id = id })]);
        AssertOrder(ids);

        string before = rig.Show();

        rig.Apply(new ChangeTrigger(ids[1]) { Values = new LevelTrigger { Target = 50 } }, new ChangeTrigger(ids[0]) { Area = new SectorArea(3, 3, 2, 1) }, new DeleteTrigger(ids[2]));
        AssertOrder(ids[1], ids[3], ids[0]);
        AssertUndoAndRedo(rig, before);

        rig.Undo.Undo();
        AssertOrder(ids);

        void AssertOrder(params ObjectId[] expected)
            => CollectionAssert.AreEqual(expected, rig.Base.Extension.ReadSectors(cellar)![3, 3].Triggers.ToArray());
    }

    [TestMethod]
    public void WhatTheEngineDoesNotHave_CanStay_AndBeRepaired()
    {
        using var rig = new RoomEditRig(TRVersion.Game.TR4);
        ObjectId trigger = rig.IdOf(rig.ToWolf);

        // As after a change of the engine.
        (rig.ToWolf.TriggerType, rig.ToWolf.TargetType, rig.ToWolf.Target) = (TriggerType.Crawl, TriggerTargetType.VolumeEvent, new TriggerParameterString("Gone"));

        LevelTrigger read = Find(rig, rig.ToWolf).Trigger!;

        Assert.AreEqual((LevelTriggerType.Crawl, LevelTriggerTargetType.VolumeEvent, "Gone"), (read.Type, read.TargetType, read.Target!.Text));
        Assert.AreEqual(LevelEditOutcomeKind.Unchanged, rig.Apply(new ChangeTrigger(trigger) { Values = read }).Kind);
        Assert.AreEqual((LevelEditOutcomeKind.Applied, null), End(rig.Apply(new ChangeTrigger(trigger) { Values = new LevelTrigger { IsOneShot = true } })));
        Assert.AreEqual((LevelEditOutcomeKind.Refused, "The level has no triggers of the type 'Climb'."), End(rig.Apply(new ChangeTrigger(trigger) { Values = new LevelTrigger { Type = LevelTriggerType.Climb } })));
        Assert.AreEqual((LevelEditOutcomeKind.Applied, null), End(rig.Apply(new ChangeTrigger(trigger) { Values = new LevelTrigger { Type = LevelTriggerType.Pad } })));
        Assert.AreEqual((LevelEditOutcomeKind.Applied, null), End(rig.Apply(new ChangeTrigger(trigger) { Values = new LevelTrigger { TargetType = LevelTriggerTargetType.Object, Target = rig.IdOf(rig.Bear) } })));
        Assert.IsTrue(NgParameterInfo.TriggerIsValid(rig.Level.Settings, rig.ToWolf));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, 3)]
    [DataRow(TRVersion.Game.TRNG, 5)]
    [DataRow(TRVersion.Game.TombEngine, 8)]
    public void UndoAndRedo_GoBackAndForth_WithWorkByHandBetween(TRVersion.Game version, int seed)
    {
        using var rig = new RoomEditRig(version);
        var random = new Random(seed);
        RoomId tower = RoomId.CreateNew();
        RoomId flipped = RoomId.CreateNew();
        ObjectId wolf = ObjectId.CreateNew();
        ObjectId first = ObjectId.CreateNew();
        ObjectId second = ObjectId.CreateNew();
        var place = new Vector3(60 * 1024, 0, 0);

        Action[] work =
        [
            () => Edit(new AddRoom(place, 8, 8, 2048) { Id = tower }, new AddObject(LevelObjectKind.Moveable, tower, place + new Vector3(1536, 0, 1536)) { Id = wolf, Slot = new WadSlot(WadObjectKind.Moveable, LevelEditRig.WolfSlot) },
                new AddTrigger(tower, new SectorArea(1, 1, 6, 6), new LevelTrigger { Target = wolf }) { Id = first }, new ChangeTrigger(rig.IdOf(rig.ToBear)) { Values = new LevelTrigger { Target = wolf } }),
            () => Add(rig, Room(tower), new RectangleInt2(2, 2, 3, 3), rig.Bear),
            () => Edit(new AddTrigger(tower, new SectorArea(2, 3, 2, 3), new LevelTrigger { Target = rig.IdOf(rig.Bear), CodeBits = 3 }) { Id = second }, new ChangeTrigger(first) { Values = new LevelTrigger { Timer = 4 } }),
            () => Edit(new AddFlipRoom(tower, 7) { Id = flipped }, new ChangeRoom(tower) { Settings = new RoomSettings { AmbientLight = new Vector3(1, 1, 0.5f), Type = LevelRoomType.Water } }),
            () => Edit([.. Room(flipped).Triggers.Select(trigger => new ChangeTrigger(rig.IdOf(trigger)) { Values = new LevelTrigger { Type = LevelTriggerType.Antitrigger }, Area = new SectorArea(2, 2, 1, 2) })]),
            () => rig.Base.Workspace.Get<ObjectDeletion>().Delete([rig.Bear]),
            () => Edit(new ResizeRoom(tower, new SectorArea(1, 0, 6, 6)) { WithTriggers = true, WithPortals = true }, new ChangeTrigger(first) { Values = new LevelTrigger { Target = rig.IdOf(rig.Base.Wolf) } }, new DeleteObject(wolf)),
            () => Change(rig, Trigger(first), TriggerType.Pad, TriggerTargetType.Object, rig.Base.Wolf, Number(9), null),
            () => Edit(new CopyRoom(tower), new DeleteRoom(rig.IdOf(rig.Hall)) { WithPortals = true, WithTriggers = true }, new DeleteTrigger(first))
        ];

        List<string> states = [rig.Show()];

        foreach (Action step in work)
        {
            step();
            states.Add(rig.Show());

            for (int i = random.Next(3); i > 0; i--)
            {
                rig.Undo.Undo();
                rig.Undo.Redo();
            }

            SectorEditRig.AssertSame(states[^1], rig.Show(), $"after step {states.Count - 1}");
        }

        int now = work.Length;

        for (int i = 0; i < 60; i++)
        {
            bool isUndo = now == work.Length || (now > 0 && random.Next(2) == 0);

            if (isUndo)
                rig.Undo.Undo();
            else
                rig.Undo.Redo();

            now += isUndo ? -1 : 1;
            SectorEditRig.AssertSame(states[now], rig.Show(), $"{(isUndo ? "undo" : "redo")} to {now}");
            Assert.AreEqual(RoomEditRig.Describe(rig.Level), rig.SaveAndLoad(), $"loaded at {now}");
        }

        void Edit(params LevelChange[] changes)
            => Assert.AreEqual((LevelEditOutcomeKind.Applied, null), End(rig.Apply(changes)));

        Room Room(RoomId id)
            => rig.Level.ExistingRooms.Single(room => rig.IdOf(room) == id);

        TriggerInstance Trigger(ObjectId id)
            => rig.Level.ExistingRooms.SelectMany(static room => room.Triggers).Single(trigger => rig.IdOf(trigger) == id);
    }

    // The first trigger of a number that the window can make, or nothing where the engine has none.
    private static TriggerInstance? Make(Level level, TriggerFamily family, ushort number)
    {
        var trigger = new TriggerInstance(default) { TriggerType = family.Type, TargetType = family.TargetType };

        if (family.IsNumberInTarget)
        {
            trigger.Target = Listed(NgParameterInfo.GetTargetRange(level.Settings, family.Type, family.TargetType, null, trigger.Plugin), number);
            trigger.Timer = First(NgParameterInfo.GetTimerRange(level.Settings, family.Type, family.TargetType, trigger.Target, trigger.Plugin));
        }
        else
        {
            trigger.Timer = Listed(NgParameterInfo.GetTimerRange(level.Settings, family.Type, family.TargetType, null, trigger.Plugin), number);
            trigger.Target = First(NgParameterInfo.GetTargetRange(level.Settings, family.Type, family.TargetType, trigger.Timer, trigger.Plugin));
        }

        trigger.Extra = First(NgParameterInfo.GetExtraRange(level.Settings, family.Type, family.TargetType, trigger.Target, trigger.Timer, trigger.Plugin, out _));

        return NgParameterInfo.TriggerIsValid(level.Settings, trigger) ? trigger : null;

        ITriggerParameter? Listed(NgParameterRange range, ushort key)
            => range.IsEmpty ? null : range.BuildList(level) is { } list ? list.OfType<TriggerParameterUshort>().FirstOrDefault(item => item.Key == key) : new TriggerParameterUshort(key);

        ITriggerParameter? First(NgParameterRange range)
            => range.IsEmpty ? null : range.BuildList(level) is { } list ? list.FirstOrDefault() : new TriggerParameterUshort(7);
    }

    private static LevelTrigger Convert(LevelEditRig rig, TriggerInstance trigger) => new()
    {
        Type = Enum.Parse<LevelTriggerType>(trigger.TriggerType.ToString().Replace("Ng", string.Empty)),
        TargetType = Enum.Parse<LevelTriggerTargetType>(trigger.TargetType.ToString().Replace("Ng", string.Empty), ignoreCase: true),
        Target = Convert(rig, trigger.Target),
        Timer = Convert(rig, trigger.Timer),
        Extra = Convert(rig, trigger.Extra)
    };

    private static TriggerValue Convert(LevelEditRig rig, ITriggerParameter? parameter) => parameter switch
    {
        TriggerParameterUshort number => (int)number.Key,
        TriggerParameterString text => text.Value,
        Room room => rig.IdOf(room),
        ObjectInstance instance => rig.IdOf(instance),
        _ => TriggerValue.None
    };

    private static LevelObject Find(RoomEditRig rig, ObjectInstance instance)
        => rig.Base.Extension.Read()!.Objects.Single(read => read.Id == rig.IdOf(instance));

    private static (LevelEditOutcomeKind Kind, string? Reason) End(LevelEditOutcome outcome)
        => (outcome.Kind, outcome.Reason);

    private static void AssertUndoAndRedo(RoomEditRig rig, string before)
    {
        string after = rig.Show();

        rig.Undo.Undo();
        SectorEditRig.AssertSame(before, rig.Show(), "undone");
        rig.Undo.Redo();
        SectorEditRig.AssertSame(after, rig.Show(), "done again");
        Assert.AreEqual(RoomEditRig.Describe(rig.Level), rig.SaveAndLoad());
    }
}
