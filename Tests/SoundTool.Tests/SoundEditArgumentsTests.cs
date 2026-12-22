#nullable enable

using Microsoft.VisualStudio.TestTools.UnitTesting;
using SoundTool.Commands;
using SoundTool.Undo;
using System;
using TombLib.Wad;

namespace SoundTool.Tests;

/// <summary>
/// The arguments of <c>sound.edit</c> turn into the new state of the sound: given values change, omitted ones keep their value, and a value outside the range of the
/// window's boxes is refused. Pure code, so it runs without WPF.
/// </summary>
[TestClass]
public class SoundEditArgumentsTests
{
    private static readonly SoundState s_sound = new(
        Id: 12,
        Name: "Door",
        Volume: 80,
        PitchFactor: 5,
        RangeInSectors: 10,
        Chance: 90,
        RandomizeVolume: false,
        RandomizePitch: true,
        DisablePanning: false,
        Global: true,
        Indexed: true,
        LoopBehaviour: WadSoundLoopBehaviour.OneShotWait,
        Samples: ["door_open", "door_close"]);

    [TestMethod]
    public void OmittedValuesKeepTheirValue()
    {
        SoundState result = new SoundEditArguments(12).ApplyTo(s_sound);

        Assert.AreEqual(s_sound.Name, result.Name);
        Assert.AreEqual(s_sound.Volume, result.Volume);
        Assert.AreEqual(s_sound.PitchFactor, result.PitchFactor);
        Assert.AreEqual(s_sound.RangeInSectors, result.RangeInSectors);
        Assert.AreEqual(s_sound.Chance, result.Chance);
        Assert.AreEqual(s_sound.RandomizeVolume, result.RandomizeVolume);
        Assert.AreEqual(s_sound.RandomizePitch, result.RandomizePitch);
        Assert.AreEqual(s_sound.DisablePanning, result.DisablePanning);
        Assert.AreEqual(s_sound.Global, result.Global);
        Assert.AreEqual(s_sound.Indexed, result.Indexed);
        Assert.AreEqual(s_sound.LoopBehaviour, result.LoopBehaviour);
        CollectionAssert.AreEqual(s_sound.Samples, result.Samples, "The samples are not part of the edit.");
    }

    [TestMethod]
    public void GivenValuesChange_IncludedSetsTheIndexedFlag()
    {
        SoundState result = new SoundEditArguments(12, Name: "Gate", Volume: 0, Pitch: -100, Range: 255, Chance: 100, RandomizeVolume: true,
            RandomizePitch: false, DisablePanning: true, Global: false, Included: false, Mode: WadSoundLoopBehaviour.Looped).ApplyTo(s_sound);

        Assert.AreEqual("Gate", result.Name);
        Assert.AreEqual(0, result.Volume);
        Assert.AreEqual(-100, result.PitchFactor);
        Assert.AreEqual(255, result.RangeInSectors);
        Assert.AreEqual(100, result.Chance);
        Assert.IsTrue(result.RandomizeVolume);
        Assert.IsFalse(result.RandomizePitch);
        Assert.IsTrue(result.DisablePanning);
        Assert.IsFalse(result.Global);
        Assert.IsFalse(result.Indexed);
        Assert.AreEqual(WadSoundLoopBehaviour.Looped, result.LoopBehaviour);
    }

    [TestMethod]
    [DataRow(-1, null, null, null, "Volume")]
    [DataRow(101, null, null, null, "Volume")]
    [DataRow(null, -101, null, null, "Pitch")]
    [DataRow(null, 101, null, null, "Pitch")]
    [DataRow(null, null, -1, null, "Range")]
    [DataRow(null, null, 256, null, "Range")]
    [DataRow(null, null, null, -1, "Chance")]
    [DataRow(null, null, null, 101, "Chance")]
    public void ANumberOutsideItsRangeIsRefused(int? volume, int? pitch, int? range, int? chance, string name)
    {
        var arguments = new SoundEditArguments(12, Volume: volume, Pitch: pitch, Range: range, Chance: chance);

        ArgumentOutOfRangeException error = Assert.ThrowsException<ArgumentOutOfRangeException>(() => arguments.ApplyTo(s_sound));

        Assert.AreEqual(name, error.ParamName);
    }

    [TestMethod]
    public void AModeThatIsNotDefinedIsRefused()
    {
        var arguments = new SoundEditArguments(12, Mode: (WadSoundLoopBehaviour)99);

        ArgumentOutOfRangeException error = Assert.ThrowsException<ArgumentOutOfRangeException>(() => arguments.ApplyTo(s_sound));

        Assert.AreEqual("Mode", error.ParamName);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("   ")]
    public void ABlankNameIsRefused(string name)
    {
        ArgumentException error = Assert.ThrowsException<ArgumentException>(() => new SoundEditArguments(12, Name: name).ApplyTo(s_sound));

        Assert.AreEqual("Name", error.ParamName);
    }
}
