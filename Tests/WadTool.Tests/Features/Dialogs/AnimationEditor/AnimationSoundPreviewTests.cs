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

    private static WadAnimCommand Sound(int frame, int id, WadSoundEnvironmentType environment)
        => new() { Type = WadAnimCommandType.PlaySound, Parameter1 = (short)frame, Parameter2 = (short)id, Parameter3 = (short)environment };

    private static int[] Sounds(WadAnimation animation, SoundPreviewType condition, TRVersion.Game gameVersion)
        => [.. AnimationSoundPreview.SoundsAt(animation, 5, condition, gameVersion, MaterialSound)];
}
