using Microsoft.Extensions.DependencyInjection;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Sessions;
using TombLib.Extensions;
using TombLib.LevelData;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// What an extension reads about triggers is what the trigger window offers, and what an edit takes.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class TriggerCatalogTests
{
    [TestMethod]
    public void AnObjectTrigger_OffersTheObjectsOfTheLevel()
    {
        using var rig = new RoomEditRig(TRVersion.Game.TR4);
        TriggerOffer offer = Read(rig, new LevelTrigger());

        Assert.IsTrue(offer.Targets.Choices.Any(choice => choice.Value == rig.IdOf(rig.Bear) && choice.Text == rig.Bear.ToString()));
        Assert.IsTrue(offer.Types.Contains(LevelTriggerType.Pad) && !offer.Types.Contains(LevelTriggerType.Condition));
        Assert.IsTrue(offer.TargetTypes.Contains(LevelTriggerTargetType.FlipEffect) && !offer.TargetTypes.Contains(LevelTriggerTargetType.VolumeEvent));
        Assert.AreEqual((0, 0), (offer.Extras.Choices.Count, offer.Extras.Numbers.Count));
        Assert.IsTrue(offer.CanBeOneShot);
        Assert.IsTrue(offer.Timers.Numbers.Count > 0);
    }

    [TestMethod]
    public void TheEventSetsOfTheLevel_AreOffered()
    {
        using var rig = new RoomEditRig();
        TriggerOffer offer = Read(rig, new LevelTrigger { TargetType = LevelTriggerTargetType.VolumeEvent });

        CollectionAssert.AreEqual(new[] { "Fire", "Smoke" }, offer.Targets.Choices.Select(static choice => choice.Value.Text).ToArray());
        Assert.IsTrue(offer.Timers.Choices.Count > 1);
        Assert.IsFalse(offer.CanBeOneShot);

        rig.Level.Settings.VolumeEventSets.Clear();
        offer = Read(rig, new LevelTrigger { TargetType = LevelTriggerTargetType.VolumeEvent });
        Assert.AreEqual((0, 0), (offer.Targets.Choices.Count, offer.Targets.Numbers.Count), "There is no event set to name.");
    }

    [TestMethod]
    public void OneValueFollowsFromAnother_InTrng()
    {
        using var rig = new RoomEditRig(TRVersion.Game.TRNG);
        TriggerOffer effects = Read(rig, new LevelTrigger { TargetType = LevelTriggerTargetType.FlipEffect });
        TriggerOffer effect = Read(rig, new LevelTrigger { TargetType = LevelTriggerTargetType.FlipEffect, Target = 160 });
        TriggerOffer condition = Read(rig, new LevelTrigger { Type = LevelTriggerType.Condition });

        Assert.IsTrue(effects.Targets.Choices.Count > 100 && effects.Targets.Choices.All(static choice => choice.Text.Length > 0));
        Assert.IsTrue(effect.Timers.Choices.Any(choice => choice.Value == rig.IdOf(rig.Base.Tree)), "The timer of this effect is a static.");
        CollectionAssert.AreEqual(new[] { LevelTriggerTargetType.Parameter }, condition.TargetTypes.ToArray());
        Assert.IsTrue(condition.Timers.Choices.Count > 10);
        Assert.IsFalse(effect.AreExtrasButtons);
    }

    // Nothing is told that an edit refuses.
    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void WhatIsOffered_IsTakenByAnEdit(TRVersion.Game version)
    {
        using var rig = new RoomEditRig(version);
        var refused = new List<string>();

        foreach (LevelTriggerType type in Read(rig, new LevelTrigger()).Types)
        {
            foreach (LevelTriggerTargetType targetType in Read(rig, new LevelTrigger { Type = type }).TargetTypes)
            {
                var values = new LevelTrigger { Type = type, TargetType = targetType };

                if (targetType is LevelTriggerTargetType.Action or LevelTriggerTargetType.Parameter)
                    values = values with { Timer = Last(Read(rig, values).Timers) };

                if (Last(Read(rig, values).Targets) is not { } target)
                    continue;

                values = values with { Target = target };
                values = values with { Timer = values.Timer ?? Last(Read(rig, values).Timers) ?? TriggerValue.None };
                values = values with { Extra = Last(Read(rig, values).Extras) ?? TriggerValue.None };

                LevelEditOutcome outcome = rig.Apply(new AddTrigger(rig.IdOf(rig.Loft), new SectorArea(5, 5, 1, 1), values));

                if (outcome.Kind != OutcomeKind.Done)
                    refused.Add($"{values}: {outcome.Reason}");
            }
        }

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, refused));
    }

    [TestMethod]
    public void WithoutALevel_ThereIsNoOffer_AndAnUnknownTypeIsAMistake()
    {
        var catalog = new TriggerCatalog(Moq.Mock.Of<ILevelSessionHost>(), new LevelIds());

        Assert.IsNull(catalog.ReadAsync(new LevelTrigger()).Result);
        Assert.ThrowsException<ArgumentException>(() => { _ = catalog.ReadAsync(new LevelTrigger { Type = (LevelTriggerType)1000 }); });
    }

    private static TriggerValue? Last(TriggerValueOffer offer)
        => offer.Choices.Count > 0 ? offer.Choices[^1].Value : offer.Numbers.Count > 0 ? (TriggerValue)offer.Numbers[^1].Last : null;

    private static TriggerOffer Read(RoomEditRig rig, LevelTrigger values)
        => rig.Base.Services.GetRequiredService<ITriggerCatalog>().ReadAsync(values).Result!;
}
