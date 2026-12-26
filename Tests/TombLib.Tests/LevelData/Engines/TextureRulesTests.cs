using TombLib.LevelData;
using TombLib.LevelData.Engines;

namespace TombLib.Tests.LevelData.Engines;

/// <summary>What the squares of a texture have in each engine, as the Texture sounds and Bump maps windows and the commands offer it.</summary>
[TestClass]
public class TextureRulesTests
{
    [TestMethod]
    [DataRow(TRVersion.Game.TR1, false)]
    [DataRow(TRVersion.Game.TR2, false)]
    [DataRow(TRVersion.Game.TR3, true)]
    [DataRow(TRVersion.Game.TR4, true)]
    [DataRow(TRVersion.Game.TombEngine, true)]
    public void FootstepSoundsStartWithTr3(TRVersion.Game version, bool expected)
        => Assert.AreEqual(expected, EngineSpec.Of(version).Textures.HasFootStepSounds);

    [TestMethod]
    [DataRow(TRVersion.Game.TR3, false)]
    [DataRow(TRVersion.Game.TR4, true)]
    [DataRow(TRVersion.Game.TRNG, true)]
    [DataRow(TRVersion.Game.TR5, false)]
    [DataRow(TRVersion.Game.TombEngine, true)]
    public void BumpMapsAreForTr4AndTombEngine(TRVersion.Game version, bool expected)
        => Assert.AreEqual(expected, EngineSpec.Of(version).Textures.HasBumpMaps);

    [TestMethod]
    [DataRow(TRVersion.Game.TR3, TextureFootStep.Type.OldMetal)]
    [DataRow(TRVersion.Game.TR4, TextureFootStep.Type.OldMetal)]
    [DataRow(TRVersion.Game.TRNG, TextureFootStep.Type.Custom2)]
    [DataRow(TRVersion.Game.TRNGCE, TextureFootStep.Type.Custom2)]
    [DataRow(TRVersion.Game.TR3X, TextureFootStep.Type.Custom2)]
    public void TheGamesHaveNoCustomSounds_AndTheirExtensionsHaveTwo(TRVersion.Game version, TextureFootStep.Type last)
        => Assert.AreEqual(last, EngineSpec.Of(version).Textures.FootStepSounds[^1]);

    [TestMethod]
    public void OnlyTombEngineHasTheLastCustomSounds()
    {
        Assert.AreEqual(TextureFootStep.Type.Custom8, EngineSpec.Of(TRVersion.Game.TombEngine).Textures.FootStepSounds[^1]);
        Assert.AreEqual(TextureFootStep.Type.Mud, EngineSpec.Of(TRVersion.Game.TR3).Textures.FootStepSounds[0]);
    }
}
