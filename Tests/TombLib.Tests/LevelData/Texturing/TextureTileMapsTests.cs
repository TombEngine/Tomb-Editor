using TombLib.LevelData;
using TombLib.LevelData.Texturing;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Texturing;

/// <summary>
/// The footstep sounds and bump levels of the squares of a level texture, as the Texture sounds and Bump maps windows and <c>textures.set-footstep</c> and <c>textures.set-bump</c>
/// set them: which versions have them, which sounds a version offers, the count of changed squares, and that a clone of a texture can change its squares without changing the original,
/// which the undo step of the level settings keeps.
/// </summary>
[TestClass]
public class TextureTileMapsTests
{
    [TestMethod]
    [DataRow(TRVersion.Game.TR1, false)]
    [DataRow(TRVersion.Game.TR2, false)]
    [DataRow(TRVersion.Game.TR3, true)]
    [DataRow(TRVersion.Game.TR4, true)]
    [DataRow(TRVersion.Game.TombEngine, true)]
    public void FootstepSoundsStartWithTr3(TRVersion.Game version, bool expected)
        => Assert.AreEqual(expected, TextureTileMaps.HasFootStepSounds(version));

    [TestMethod]
    [DataRow(TRVersion.Game.TR3, false)]
    [DataRow(TRVersion.Game.TR4, true)]
    [DataRow(TRVersion.Game.TRNG, true)]
    [DataRow(TRVersion.Game.TR5, false)]
    [DataRow(TRVersion.Game.TombEngine, true)]
    public void BumpMapsAreForTr4AndTombEngine(TRVersion.Game version, bool expected)
        => Assert.AreEqual(expected, TextureTileMaps.HasBumpMaps(version));

    [TestMethod]
    public void OnlyTombEngineHasTheLastCustomSounds()
    {
        Assert.AreEqual(TextureFootStep.Type.Custom2, TextureTileMaps.FootStepSounds(TRVersion.Game.TR4)[^1]);
        Assert.AreEqual(TextureFootStep.Type.Custom8, TextureTileMaps.FootStepSounds(TRVersion.Game.TombEngine)[^1]);
        Assert.AreEqual(TextureFootStep.Type.Mud, TextureTileMaps.FootStepSounds(TRVersion.Game.TR3)[0]);
    }

    [TestMethod]
    public void SettingSoundsCountsTheSquaresThatChanged()
    {
        LevelTexture texture = CreateTexture(4, 4);

        int first = TextureTileMaps.SetFootStepSounds(texture, new TextureTileRange(0, 2, 0, 2), TextureFootStep.Type.Grass);
        int second = TextureTileMaps.SetFootStepSounds(texture, new TextureTileRange(1, 3, 0, 1), TextureFootStep.Type.Grass);

        Assert.AreEqual(4, first);
        Assert.AreEqual(1, second, "Square (1, 0) had grass already.");
        Assert.AreEqual(TextureFootStep.Type.Grass, texture.GetFootStepSound(2, 0));
        Assert.AreEqual(TextureFootStep.Type.Stone, texture.GetFootStepSound(3, 3), "The squares outside the range keep their sound.");
    }

    [TestMethod]
    public void SettingBumpLevelsCountsTheSquaresThatChanged()
    {
        LevelTexture texture = CreateTexture(2, 2);

        Assert.AreEqual(2, TextureTileMaps.SetBumpMappingLevels(texture, new TextureTileRange(0, 1, 0, 2), BumpMappingLevel.Level2));
        Assert.AreEqual(0, TextureTileMaps.SetBumpMappingLevels(texture, new TextureTileRange(0, 1, 0, 2), BumpMappingLevel.Level2));
        Assert.AreEqual(BumpMappingLevel.None, texture.GetBumpMapLevel(1, 1));
    }

    [TestMethod]
    public void ReadingGivesTheSquaresOfTheRangeRowByRow()
    {
        LevelTexture texture = CreateTexture(4, 3);

        texture.SetFootStepSound(2, 1, TextureFootStep.Type.Ice);
        texture.SetBumpMappingLevel(1, 2, BumpMappingLevel.Level1);

        IReadOnlyList<IReadOnlyList<TextureFootStep.Type>> sounds = TextureTileMaps.GetFootStepSounds(texture, new TextureTileRange(1, 4, 1, 3));
        IReadOnlyList<IReadOnlyList<BumpMappingLevel>> levels = TextureTileMaps.GetBumpMappingLevels(texture, new TextureTileRange(0, 2, 1, 3));

        Assert.AreEqual(2, sounds.Count, "Rows 1 and 2.");
        Assert.AreEqual(3, sounds[0].Count, "Columns 1 to 3.");
        Assert.AreEqual(TextureFootStep.Type.Ice, sounds[0][1], "Square (2, 1) is row 0, entry 1 of the range.");
        Assert.AreEqual(TextureFootStep.Type.Stone, sounds[1][2]);
        Assert.AreEqual(BumpMappingLevel.Level1, levels[1][1], "Square (1, 2) is row 1, entry 1 of the range.");
        Assert.AreEqual(BumpMappingLevel.None, levels[0][0]);
    }

    [TestMethod]
    public void ADetachedCloneChangesItsSquaresAlone()
    {
        LevelTexture original = CreateTexture(2, 2);
        var clone = (LevelTexture)original.Clone();

        clone.DetachTileMaps();
        TextureTileMaps.SetFootStepSounds(clone, new TextureTileRange(0, 2, 0, 2), TextureFootStep.Type.Water);
        TextureTileMaps.SetBumpMappingLevels(clone, new TextureTileRange(0, 2, 0, 2), BumpMappingLevel.Level3);

        Assert.AreEqual(TextureFootStep.Type.Stone, original.GetFootStepSound(0, 0), "The original keeps its sounds: they are the state that an undo restores.");
        Assert.AreEqual(BumpMappingLevel.None, original.GetBumpMapLevel(0, 0));

        original.Assign(clone);

        Assert.AreEqual(TextureFootStep.Type.Water, original.GetFootStepSound(1, 1), "Applying the settings assigns the squares of the clone.");
        Assert.AreEqual(BumpMappingLevel.Level3, original.GetBumpMapLevel(1, 1));
    }

    private static LevelTexture CreateTexture(int columns, int rows)
    {
        var texture = new LevelTexture();

        texture.ResizeFootStepSounds(columns, rows);
        texture.ResizeBumpMappingInfos(columns, rows);

        return texture;
    }
}
