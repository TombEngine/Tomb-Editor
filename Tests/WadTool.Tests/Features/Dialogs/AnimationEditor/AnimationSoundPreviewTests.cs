using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;
using TombLib.Wad;
using WadTool.Features.Dialogs.AnimEditor;

namespace WadTool.Tests.Features.Dialogs.AnimationEditor;

/// <summary>
/// The rules of the sound preview of the animation editor: which sounds a frame plays under each condition, and the cycle of the condition button.
/// </summary>
[TestClass]
public sealed class AnimationSoundPreviewTests
{
    private const int MaterialSound = 77;

    [TestMethod]
    public void AFramePlaysTheSoundsWhoseEnvironmentMatchesTheCondition_AndAFootstepPlaysTheMaterialOnLandWithMaterial()
    {
        var animation = new WadAnimation();
        animation.AnimCommands.Add(Sound(frame: 5, id: 10, WadSoundEnvironmentType.Land));
        animation.AnimCommands.Add(Sound(frame: 5, id: 11, WadSoundEnvironmentType.Water));
        animation.AnimCommands.Add(Sound(frame: 5, id: 12, WadSoundEnvironmentType.Always));
        animation.AnimCommands.Add(new WadAnimCommand { Type = WadAnimCommandType.FlipEffect, Parameter1 = 5, Parameter2 = 32 });
        animation.AnimCommands.Add(Sound(frame: 6, id: 13, WadSoundEnvironmentType.Land));

        CollectionAssert.AreEqual(new[] { 10, 12 }, Sounds(animation, SoundPreviewType.Land, TRVersion.Game.TR4));
        CollectionAssert.AreEqual(new[] { 10, 12, MaterialSound }, Sounds(animation, SoundPreviewType.LandWithMaterial, TRVersion.Game.TR4));
        CollectionAssert.AreEqual(new[] { 10, 12 }, Sounds(animation, SoundPreviewType.LandWithMaterial, TRVersion.Game.TR2), "Footsteps have material sounds from TR3 on.");
        CollectionAssert.AreEqual(new[] { 11, 12 }, Sounds(animation, SoundPreviewType.Water, TRVersion.Game.TR4));
        CollectionAssert.AreEqual(new[] { 12 }, Sounds(animation, SoundPreviewType.Underwater, TRVersion.Game.TombEngine));
    }

    [TestMethod]
    public void TheConditionButtonCyclesThroughTheConditionsOfTheGame()
    {
        Assert.AreEqual(SoundPreviewType.LandWithMaterial, AnimationSoundPreview.Next(SoundPreviewType.Land, hasLiquidConditions: false));
        Assert.AreEqual(SoundPreviewType.Water, AnimationSoundPreview.Next(SoundPreviewType.LandWithMaterial, hasLiquidConditions: false));
        Assert.AreEqual(SoundPreviewType.Land, AnimationSoundPreview.Next(SoundPreviewType.Water, hasLiquidConditions: false));
        Assert.AreEqual(SoundPreviewType.Quicksand, AnimationSoundPreview.Next(SoundPreviewType.Water, hasLiquidConditions: true));
        Assert.AreEqual(SoundPreviewType.Underwater, AnimationSoundPreview.Next(SoundPreviewType.Quicksand, hasLiquidConditions: true));
        Assert.AreEqual(SoundPreviewType.Land, AnimationSoundPreview.Next(SoundPreviewType.Underwater, hasLiquidConditions: true));
        Assert.AreEqual(SoundPreviewType.Land, AnimationSoundPreview.Next(SoundPreviewType.Quicksand, hasLiquidConditions: false), "A TombEngine condition left over from another wad starts the cycle again.");
    }

    [TestMethod]
    [Timeout(30000)]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    public void AFootstepTakesEveryMaterialSoundOfTheLevel(int count)
    {
        int[] ids = [.. Enumerable.Range(MaterialSound, count)];
        var level = new Level();
        level.Settings.SoundCatalogs.Add(Catalog(ids.Select(static id => new WadSoundInfo(id) { Name = "FOOTSTEPS_" + id })));

        var animation = new WadAnimation();
        animation.AnimCommands.Add(new WadAnimCommand { Type = WadAnimCommandType.FlipEffect, Parameter1 = 5, Parameter2 = 32 });

        // The level has the sounds and has not selected them, so each one that would play is reported.
        var preview = new AnimationSoundPreview();
        var played = new List<int>();

        for (int tick = 0; tick < 20000; tick++)
            preview.Play(level, animation, 5, SoundPreviewType.LandWithMaterial, TRVersion.Game.TR4, (_, arguments) => played.Add((int)arguments[0]));

        CollectionAssert.AreEquivalent(ids, played.Distinct().ToArray());
    }

    private static ReferencedSoundCatalog Catalog(IEnumerable<WadSoundInfo> sounds)
    {
        var catalog = new ReferencedSoundCatalog { LoadException = null };

        typeof(ReferencedSoundCatalog).GetProperty(nameof(ReferencedSoundCatalog.Sounds))?.SetValue(catalog, new WadSounds([.. sounds]));
        return catalog;
    }

    private static WadAnimCommand Sound(int frame, int id, WadSoundEnvironmentType environment)
        => new() { Type = WadAnimCommandType.PlaySound, Parameter1 = (short)frame, Parameter2 = (short)id, Parameter3 = (short)environment };

    private static int[] Sounds(WadAnimation animation, SoundPreviewType condition, TRVersion.Game gameVersion)
        => [.. AnimationSoundPreview.SoundsAt(animation, 5, condition, gameVersion, MaterialSound)];
}
