#nullable enable

using System.IO;

namespace SoundTool.Tests;

/// <summary>Makes small wave files: mono 16-bit PCM, which a game of that sample rate takes as it is.</summary>
internal static class TestWaves
{
    /// <summary>Makes a wave file.</summary>
    /// <param name="sampleRate">The sample rate, in samples per second.</param>
    /// <param name="samples">The 16-bit samples.</param>
    /// <returns>The bytes of the file.</returns>
    public static byte[] Create(int sampleRate, params short[] samples)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);

        writer.Write(0x46464952);
        writer.Write(36 + samples.Length * 2);
        writer.Write(0x45564157);
        writer.Write(0x20746D66);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(sampleRate);
        writer.Write(sampleRate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write(0x61746164);
        writer.Write(samples.Length * 2);

        foreach (short sample in samples)
            writer.Write(sample);

        writer.Flush();

        return stream.ToArray();
    }
}
