using TestSupport;
using TombLib.LevelData.Compilers.WadConversion;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Compilers.WadConversion;

/// <summary>
/// The sound map and sound detail records both compilers write. No compile golden holds a sound info, so these pin the encoding: TR1 orders its loop
/// codes differently from later games, chance 100 means always (stored as 0), and a negative pitch wraps into the upper half of the byte.
/// </summary>
[TestClass]
public class SoundDetailsTests
{
    [TestMethod]
    public void TR1TakesItsOwnLoopCodesAndLaterGamesTheLoopBehaviourItself()
    {
        var tr1Codes = new Dictionary<WadSoundLoopBehaviour, ushort>
        {
            [WadSoundLoopBehaviour.None] = 1,
            [WadSoundLoopBehaviour.OneShotWait] = 0,
            [WadSoundLoopBehaviour.OneShotRewound] = 1,
            [WadSoundLoopBehaviour.Looped] = 2,
        };

        foreach (var (behaviour, tr1Code) in tr1Codes)
        {
            var sound = new WadSoundInfo(1) { LoopBehaviour = behaviour };

            Assert.AreEqual(tr1Code, SoundDetails.CharacteristicsOf(sound, tr1LoopCodes: true), behaviour + " in TR1");
            Assert.AreEqual((ushort)behaviour, SoundDetails.CharacteristicsOf(sound, tr1LoopCodes: false), behaviour + " after TR1");
        }
    }

    [TestMethod]
    public void TheCharacteristicsHoldTheSampleCountAndTheFlags()
    {
        var sound = new WadSoundInfo(1) { LoopBehaviour = WadSoundLoopBehaviour.Looped, DisablePanning = true, RandomizePitch = true, RandomizeVolume = true };
        for (int i = 0; i < 3; i++)
            sound.Samples.Add(new WadSample("sample_" + i + ".wav"));

        Assert.AreEqual((ushort)(3 | 3 << 2 | 0x1000 | 0x2000 | 0x4000), SoundDetails.CharacteristicsOf(sound, tr1LoopCodes: false));
    }

    [TestMethod]
    public void TheRecordScalesVolumeChanceAndPitchToBytes()
    {
        var sound = new WadSoundInfo(1) { Volume = 100, Chance = 50, RangeInSectors = 10, PitchFactor = 50 };

        var details = SoundDetails.Tr3Of(sound, tr1LoopCodes: false);

        Assert.AreEqual((byte)255, details.Volume);
        Assert.AreEqual((byte)127, details.Chance);
        Assert.AreEqual((byte)10, details.Range);
        Assert.AreEqual((byte)64, details.Pitch);
        Assert.AreEqual((ushort)0, details.Sample, "The caller sets the index of the first sample.");
    }

    [TestMethod]
    public void FullChanceIsStoredAsZeroAndANegativePitchWraps()
    {
        var sound = new WadSoundInfo(1) { Chance = 100, PitchFactor = -50 };

        var details = SoundDetails.Tr3Of(sound, tr1LoopCodes: false);

        Assert.AreEqual((byte)0, details.Chance);
        Assert.AreEqual((byte)192, details.Pitch);
    }

    [TestMethod]
    public void TheMapPointsEachIdAtItsSoundInfoAndLeavesOutIdsBeyondIt()
    {
        var sounds = new List<WadSoundInfo> { new(5), new(2), new(9) };
        var reporter = new CollectingProgressReporter();

        short[] map = SoundDetails.MapOf(sounds, 8, reporter);

        CollectionAssert.AreEqual(new short[] { -1, -1, 1, -1, -1, 0, -1, -1 }, map);
        Assert.AreEqual(1, reporter.Warnings.Count);
        StringAssert.Contains(reporter.Warnings[0], "#9");
    }
}
