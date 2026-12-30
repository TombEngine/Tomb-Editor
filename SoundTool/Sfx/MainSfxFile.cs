#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombLib.IO;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;

namespace SoundTool.Sfx;

/// <summary>What a build of a MAIN.SFX file did.</summary>
/// <param name="Sounds">The number of sounds that are included.</param>
/// <param name="Samples">The number of samples that the file holds, in the order of the included sounds.</param>
/// <param name="MissingSamples">The file names of the samples that were not found in the sample folder or could not be read; the file holds a silent sample for each.</param>
internal sealed record MainSfxBuild(int Sounds, int Samples, IReadOnlyList<string> MissingSamples);

/// <summary>What an unpack of a MAIN.SFX file did.</summary>
/// <param name="Sounds">The number of included sounds whose samples were read.</param>
/// <param name="Samples">The number of sample files that were written.</param>
internal sealed record MainSfxExtraction(int Sounds, int Samples);

/// <summary>
/// Builds the MAIN.SFX file of TR2 and TR3 from a catalog, and unpacks one into sample files. The file is the samples of the included sounds of the catalog, in the order of their ids,
/// one RIFF wave after the other; it names nothing, so only the catalog it was built from can unpack it.
/// </summary>
internal static class MainSfxFile
{
    /// <summary>The game versions that read a MAIN.SFX file.</summary>
    public static IReadOnlyList<TRVersion.Game> Versions { get; } = [TRVersion.Game.TR2, TRVersion.Game.TR3];

    private const int RiffTag = 0x46464952;

    /// <summary>Builds a MAIN.SFX file.</summary>
    /// <param name="sounds">The sounds of the catalog in the order of their ids; only the included ones are written.</param>
    /// <param name="version">The game version, which sets the sample format.</param>
    /// <param name="sampleFolder">The folder, with its subfolders, where the samples are found.</param>
    /// <param name="path">The file to write; an existing file is replaced.</param>
    /// <returns>What was written.</returns>
    /// <exception cref="ArgumentException">The game version does not read a MAIN.SFX file.</exception>
    public static MainSfxBuild Write(IReadOnlyList<WadSoundInfo> sounds, TRVersion.Game version, string sampleFolder, string path)
    {
        if (!Versions.Contains(version))
            throw new ArgumentException("A MAIN.SFX file is built for " + string.Join(" or ", Versions) + ", not " + version + ".", nameof(version));

        var settings = new LevelSettings { GameVersion = version };

        settings.WadSoundPaths.Clear();
        settings.WadSoundPaths.Add(new WadSoundPath(sampleFolder));

        var included = sounds.Where(static sound => sound.Indexed).ToList();
        var samples = WadSample.CompileSamples([.. sounds], settings, true, out _);
        string[] missing = [.. included.SelectMany(static sound => sound.Samples).Where((_, index) => samples[index] == WadSample.NullSample).Select(static sample => sample.FileName).Distinct(StringComparer.OrdinalIgnoreCase)];

        SafeFileWriter.Write(path, stream =>
        {
            foreach (var sample in samples.Values)
                stream.Write(sample.Data, 0, sample.Data.Length);
        });

        return new MainSfxBuild(included.Count, samples.Count, missing);
    }

    /// <summary>Unpacks a MAIN.SFX file into one sample file for each sample of the included sounds of the catalog it was built from.</summary>
    /// <param name="sounds">The sounds of the catalog in the order of their ids.</param>
    /// <param name="sfxFile">The MAIN.SFX file.</param>
    /// <param name="folder">The folder that gets the samples; an existing sample file is replaced.</param>
    /// <returns>What was written.</returns>
    /// <exception cref="InvalidDataException">The file does not match the catalog, or the name of a sample points outside the folder.</exception>
    public static MainSfxExtraction Extract(IReadOnlyList<WadSoundInfo> sounds, string sfxFile, string folder)
    {
        var samples = new List<(string File, long Position, int Length)>();
        int soundCount = 0;
        using var reader = new BinaryReader(File.OpenRead(sfxFile));

        foreach (var sound in sounds)
        {
            if (!sound.Indexed)
                continue;

            foreach (var sample in sound.Samples)
            {
                if (reader.BaseStream.Length - reader.BaseStream.Position < 8 || reader.ReadInt32() != RiffTag)
                    throw new InvalidDataException("Unexpected or missing RIFF header. Check the sound catalog and MAIN.SFX file.");

                int size = reader.ReadInt32();
                if (size == 0)
                    continue;

                if (size < 4 || size > reader.BaseStream.Length - reader.BaseStream.Position)
                    throw new InvalidDataException("Invalid RIFF size in MAIN.SFX.");

                samples.Add((Target(folder, sample.FileName), reader.BaseStream.Position - 8, checked(size + 8)));
                reader.BaseStream.Position += size;
            }

            soundCount++;
        }

        if (reader.BaseStream.Position != reader.BaseStream.Length)
            throw new InvalidDataException("MAIN.SFX is longer than expected. Check that the sound catalog matches.");

        // Only a file that belongs to the catalog as a whole replaces sample files.
        foreach (var (file, position, length) in samples)
        {
            if (Path.GetDirectoryName(file) is { } parent)
                Directory.CreateDirectory(parent);

            reader.BaseStream.Position = position;
            File.WriteAllBytes(file, reader.ReadBytes(length));
        }

        return new MainSfxExtraction(soundCount, samples.Count);
    }

    private static string Target(string folder, string fileName)
    {
        var destination = Path.GetFullPath(Path.Combine(folder, fileName));
        var root = Path.GetFullPath(folder) + Path.DirectorySeparatorChar;

        if (!destination.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Sample filename points outside the destination folder.");

        return destination;
    }
}
