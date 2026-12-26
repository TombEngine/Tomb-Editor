using TombLib.LevelData.Compilers;
using TombLib.Wad;

namespace TombLib.Tests;

/// <summary>
/// A sound info has at most 15 samples in a compiled level. The compilers refuse one with more, and the message says which sound info it is, how many
/// samples it has and what the limit is, so the user knows what to remove.
/// </summary>
[TestClass]
public class SoundInfoSampleLimitTests
{
    [TestMethod]
    public void FifteenSamplesCompile()
        => SoundInfoSampleLimit.Check(CreateSound(SoundInfoSampleLimit.MaxSamples));

    [TestMethod]
    public void SixteenSamplesAreRefusedWithTheSoundTheCountAndTheLimit()
    {
        var exception = Assert.ThrowsException<InvalidOperationException>(() => SoundInfoSampleLimit.Check(CreateSound(16)));

        StringAssert.Contains(exception.Message, "#42", "The message names the id of the sound info.");
        StringAssert.Contains(exception.Message, "'LARA_PICKUP'", "The message names the sound info.");
        StringAssert.Contains(exception.Message, "has 16 samples", "The message says how many samples the sound info has.");
        StringAssert.Contains(exception.Message, "at most 15", "The message says the limit.");
    }

    private static WadSoundInfo CreateSound(int sampleCount)
    {
        var sound = new WadSoundInfo(42) { Name = "LARA_PICKUP" };

        for (int i = 0; i < sampleCount; i++)
            sound.Samples.Add(new WadSample("pickup_" + i + ".wav"));

        return sound;
    }
}
