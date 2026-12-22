#nullable enable

using SoundTool.Undo;
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace SoundTool.Commands;

/// <summary>
/// Computes a short fingerprint of the content of sounds, so that an agent can tell whether a sound or the catalog changed since it read them.
/// </summary>
/// <remarks>
/// The fingerprint covers everything that <see cref="SoundState"/> compares: two lists of equal states in the same order have the same
/// fingerprint, and any change of a property, a sample or the list gives another one.
/// </remarks>
public static class SoundFingerprint
{
    /// <summary>Computes the fingerprint of one sound.</summary>
    /// <param name="sound">The state of the sound.</param>
    /// <returns>Sixteen hexadecimal digits.</returns>
    public static string Of(SoundState sound)
        => Of([sound]);

    /// <summary>Computes the fingerprint of a list of sounds.</summary>
    /// <param name="sounds">The states of the sounds, in order.</param>
    /// <returns>Sixteen hexadecimal digits.</returns>
    public static string Of(IReadOnlyCollection<SoundState> sounds)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

        Append(hash, sounds.Count);

        foreach (SoundState sound in sounds)
        {
            Append(hash, sound.Id);
            Append(hash, sound.Name);
            Append(hash, sound.Volume);
            Append(hash, sound.PitchFactor);
            Append(hash, sound.RangeInSectors);
            Append(hash, sound.Chance);
            Append(hash, FlagsOf(sound));
            Append(hash, (int)sound.LoopBehaviour);
            Append(hash, sound.Samples.Length);

            foreach (string sample in sound.Samples)
                Append(hash, sample);
        }

        return Convert.ToHexString(hash.GetHashAndReset().AsSpan(0, 8)).ToLowerInvariant();
    }

    private static int FlagsOf(SoundState sound)
        => (sound.RandomizeVolume ? 1 : 0)
            | (sound.RandomizePitch ? 2 : 0)
            | (sound.DisablePanning ? 4 : 0)
            | (sound.Global ? 8 : 0)
            | (sound.Indexed ? 16 : 0);

    private static void Append(IncrementalHash hash, int value)
        => hash.AppendData(BitConverter.GetBytes(value));

    // The length goes first, so that two texts cannot run into each other.
    private static void Append(IncrementalHash hash, string text)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text);

        Append(hash, bytes.Length);
        hash.AppendData(bytes);
    }
}
