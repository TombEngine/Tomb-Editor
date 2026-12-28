using Microsoft.Extensions.DependencyInjection;
using Moq;
using Nickelony.Toolkit.Dialogs;
using TombEditor.Commands.Objects;
using TombEditor.Extensions;
using TombEditor.Features.Dialogs.Trigger;
using TombEditor.Objects;
using TombEditor.Triggers;
using TombLib;
using TombLib.LevelData;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// An edit of triggers gives the level that the trigger window and the other work by hand give, also after an undo and a redo.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class TriggerEditsByHandTests
{
    private static readonly TRVersion.Game[] s_all = [TRVersion.Game.TR4, TRVersion.Game.TRNG, TRVersion.Game.TombEngine];

    private static readonly (string Name, TRVersion.Game[] Versions, Func<RoomEditRig, LevelChange[]> Edit, Action<RoomEditRig> ByHand)[] s_pairs =
    [
        ("add", s_all,
            static rig =>
            [
                new AddTrigger(rig.IdOf(rig.Hall), new SectorArea(1, 2, 3, 1), new LevelTrigger { Target = rig.IdOf(rig.Bear) }),
                new AddTrigger(rig.IdOf(rig.Hall), new SectorArea(1, 2, 3, 1), new LevelTrigger { TargetType = LevelTriggerTargetType.Camera, Target = rig.IdOf(rig.Base.Camera) })
            ],
            static rig =>
            {
                Add(rig, rig.Hall, new RectangleInt2(1, 2, 3, 2), rig.Bear);
                Add(rig, rig.Hall, new RectangleInt2(1, 2, 3, 2), rig.Base.Camera);
            }),
        ("add to a flip room", s_all,
            static rig => [new AddTrigger(rig.IdOf(rig.Flipped), new SectorArea(2, 2, 1, 1), new LevelTrigger { Target = rig.IdOf(rig.Base.Wolf) })],
            static rig => Add(rig, rig.Flipped, new RectangleInt2(2, 2, 2, 2), rig.Base.Wolf)),
        ("change", s_all,
            static rig =>
            [
                new ChangeTrigger(rig.IdOf(rig.ToWolf)) { Values = new LevelTrigger { Type = LevelTriggerType.Pad, Target = rig.IdOf(rig.Bear), Timer = -3, CodeBits = 6, IsOneShot = true } },
                new ChangeTrigger(rig.IdOf(rig.ToBear)) { Values = new LevelTrigger { TargetType = LevelTriggerTargetType.FlipOn, Target = 3 } }
            ],
            static rig =>
            {
                Change(rig, rig.ToWolf, TriggerType.Pad, TriggerTargetType.Object, rig.Bear, Number(-3), null, static window => (window.Bit1, window.Bit4, window.Bit5, window.OneShot) = (false, false, false, true));
                Change(rig, rig.ToBear, TriggerType.Trigger, TriggerTargetType.FlipOn, Number(3), null, null);
            }),
        ("delete", s_all,
            static rig => [new DeleteTrigger(rig.IdOf(rig.ToWolf)), new DeleteTrigger(rig.IdOf(rig.ToBear))],
            static rig => rig.Base.Workspace.Get<ObjectDeletion>().Delete([rig.ToWolf, rig.ToBear])),
        ("a flip effect, an action and a condition", [TRVersion.Game.TRNG],
            static rig =>
            [
                new ChangeTrigger(rig.IdOf(rig.ToBear)) { Values = new LevelTrigger { TargetType = LevelTriggerTargetType.FlipEffect, Target = 160, Timer = rig.IdOf(rig.Base.Tree) } },
                new ChangeTrigger(rig.IdOf(rig.ToWolf)) { Values = new LevelTrigger { TargetType = LevelTriggerTargetType.Action, Timer = 1, Extra = 2 } },
                new AddTrigger(rig.IdOf(rig.Loft), new SectorArea(5, 5, 1, 1), new LevelTrigger { Type = LevelTriggerType.Condition, Timer = 9, Target = 5, Extra = 1 })
            ],
            static rig =>
            {
                Change(rig, rig.ToBear, TriggerType.Trigger, TriggerTargetType.FlipEffect, Number(160), rig.Base.Tree, null);
                Change(rig, rig.ToWolf, TriggerType.Trigger, TriggerTargetType.ActionNg, rig.Base.Wolf, Number(1), Number(2));
                rig.Base.Workspace.Get<TriggerPlacing>().Place(rig.Loft, new RectangleInt2(5, 5, 5, 5), [new TriggerInstance(default) { TriggerType = TriggerType.ConditionNg, TargetType = TriggerTargetType.ParameterNg, Timer = Number(9), Target = Number(5), Extra = Number(1) }]);
            }),
        ("an event set", [TRVersion.Game.TombEngine],
            static rig => [new ChangeTrigger(rig.IdOf(rig.ToBear)) { Values = new LevelTrigger { TargetType = LevelTriggerTargetType.VolumeEvent, Target = "Smoke", Timer = 1 } }],
            static rig => Change(rig, rig.ToBear, TriggerType.Trigger, TriggerTargetType.VolumeEvent, new TriggerParameterString("Smoke"), Number(1), null))
    ];

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AnEditIsTheSameAsTheWorkByHand(TRVersion.Game version)
    {
        IEnumerable<string> failures = s_pairs.Where(pair => pair.Versions.Contains(version)).SelectMany(pair => RoomEditRig.CompareWithWorkByHand(pair.Name, version, pair.Edit, pair.ByHand));

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, failures));
    }

    /// <summary>Puts a trigger for an object on sectors as the trigger window begins with it.</summary>
    internal static void Add(RoomEditRig rig, Room room, RectangleInt2 area, ObjectInstance target)
    {
        var triggers = NewTriggers.For(rig.Level.Settings, area, target, usesTypeOfTarget: true);

        triggers.First.Timer ??= Number(0);
        rig.Base.Workspace.Get<TriggerPlacing>().Place(room, area, triggers.Complete());
    }

    /// <summary>Changes a trigger in the trigger window. A timer that is not given stays.</summary>
    internal static void Change(RoomEditRig rig, TriggerInstance trigger, TriggerType type, TriggerTargetType targetType, ITriggerParameter target, ITriggerParameter? timer, ITriggerParameter? extra, Action<TriggerWindowViewModel>? tick = null)
    {
        var window = new TriggerWindowViewModel(trigger, rig.Level, Mock.Of<IDialogService>(), Mock.Of<IMessageService>(), rig.Base.Services.GetRequiredService<ILocalizationService>());

        window.LoadTrigger(trigger);

        rig.Base.Workspace.Get<ObjectWindowEditing>().Edit(trigger, window, () =>
        {
            window.SetCurrentParameters(type, targetType, trigger.Plugin, target, timer ?? trigger.Timer, extra);
            tick?.Invoke(window);
            window.ConfirmCommand.Execute(null);
        });
    }

    internal static TriggerParameterUshort Number(int number)
        => new(unchecked((ushort)number));
}
