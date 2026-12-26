using TombEditor.Documents;
using TombLib.LevelData;

namespace TombEditor.Tests.Documents;

/// <summary>
/// The comparison of two level settings, which decides the views that an apply of new settings reaches: equal settings differ in nothing, and each part is found alone.
/// </summary>
[TestClass]
public sealed class LevelSettingsChangesTests
{
    private static readonly LevelSettingsChanges s_none = new(false, false, false, false, false, false, false, false, false);

    [TestMethod]
    public void ACopyDiffersInNothing()
        => Assert.AreEqual(s_none, LevelSettingsChanges.Between(new LevelSettings(), new LevelSettings().Clone()));

    [TestMethod]
    public void EachPartIsFoundAlone()
    {
        Assert.AreEqual(s_none with { ImportedGeometries = true }, Compare(static next => next.ImportedGeometries.Add(new ImportedGeometry())));
        Assert.AreEqual(s_none with { Wads = true }, Compare(static next => next.Wads.Add(new ReferencedWad())));
        Assert.AreEqual(s_none with { AnimatedTextures = true }, Compare(static next => next.AnimatedTextureSets.Add(new AnimatedTextureSet())));
        Assert.AreEqual(s_none with { LevelFile = true }, Compare(static next => next.LevelFilePath = "C:\\Levels\\other.prj2"));
        Assert.AreEqual(s_none with { GameVersion = true }, Compare(static next => next.GameEnableExtraReverbPresets = true));
        Assert.AreEqual(s_none with { GameVersion = true }, Compare(static next => next.GameVersion = TRVersion.Game.TombEngine));
        Assert.AreEqual(s_none with { LightQuality = true }, Compare(static next => next.OverrideIndividualLightQualitySettings = true));
    }

    private static LevelSettingsChanges Compare(Action<LevelSettings> change)
    {
        var previous = new LevelSettings();
        LevelSettings next = previous.Clone();

        change(next);

        return LevelSettingsChanges.Between(previous, next);
    }
}
