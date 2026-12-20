#nullable enable

using Microsoft.VisualStudio.TestTools.UnitTesting;
using SoundTool.Commands;
using SoundTool.Undo;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Wad;

namespace SoundTool.Tests;

/// <summary>
/// The fingerprint that the agent answers carry: equal content gives the same one, and every property, every sample and the order of the sounds change it. Pure code, so
/// it runs without WPF.
/// </summary>
[TestClass]
public class SoundFingerprintTests
{
    private static readonly SoundState s_sound = new(
        Id: 12,
        Name: "Door",
        Volume: 80,
        PitchFactor: 0,
        RangeInSectors: 10,
        Chance: 100,
        RandomizeVolume: false,
        RandomizePitch: false,
        DisablePanning: false,
        Global: false,
        Indexed: true,
        LoopBehaviour: WadSoundLoopBehaviour.None,
        Samples: ["door_open", "door_close"]);

    [TestMethod]
    public void EqualContentGivesTheSameFingerprint_OfSixteenLowercaseHexDigits()
    {
        string fingerprint = SoundFingerprint.Of(s_sound);

        Assert.AreEqual(fingerprint, SoundFingerprint.Of(s_sound with { Samples = [.. s_sound.Samples] }), "The samples are compared by content, not by array.");
        Assert.AreEqual(16, fingerprint.Length);
        Assert.IsTrue(fingerprint.All(static character => character is (>= '0' and <= '9') or (>= 'a' and <= 'f')), fingerprint);
    }

    [TestMethod]
    public void EveryPropertyAndEverySampleChangesTheFingerprint()
    {
        SoundState[] changed =
        [
            s_sound with { Id = 13 },
            s_sound with { Name = "Door2" },
            s_sound with { Volume = 81 },
            s_sound with { PitchFactor = 1 },
            s_sound with { RangeInSectors = 11 },
            s_sound with { Chance = 99 },
            s_sound with { RandomizeVolume = true },
            s_sound with { RandomizePitch = true },
            s_sound with { DisablePanning = true },
            s_sound with { Global = true },
            s_sound with { Indexed = false },
            s_sound with { LoopBehaviour = WadSoundLoopBehaviour.Looped },
            s_sound with { Samples = ["door_open"] },
            s_sound with { Samples = ["door_close", "door_open"] },

            // The length of each text is hashed first, so two samples cannot run into each other.
            s_sound with { Samples = ["door_ope", "ndoor_close"] }
        ];

        var fingerprints = new HashSet<string>(StringComparer.Ordinal) { SoundFingerprint.Of(s_sound) };

        foreach (SoundState sound in changed)
            Assert.IsTrue(fingerprints.Add(SoundFingerprint.Of(sound)), sound.ToString());
    }

    [TestMethod]
    public void TheFingerprintOfTheCatalogFollowsTheSetAndTheOrderOfTheSounds()
    {
        SoundState other = s_sound with { Id = 20, Name = "Wind" };

        string catalog = SoundFingerprint.Of([s_sound, other]);

        Assert.AreEqual(catalog, SoundFingerprint.Of([s_sound, other with { Samples = [.. other.Samples] }]));
        Assert.AreNotEqual(catalog, SoundFingerprint.Of([other, s_sound]));
        Assert.AreNotEqual(catalog, SoundFingerprint.Of([s_sound]));
        Assert.AreNotEqual(SoundFingerprint.Of(Array.Empty<SoundState>()), SoundFingerprint.Of([s_sound]));
    }
}
