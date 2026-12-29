using TombLib.LevelData;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace LevelTimes.Generated;

/// <summary>
/// Writes the sounds of a generated level: a catalog of sounds with two samples each, and the samples in forty folders. The samples have the rate and the bits of the engine, so the compilers
/// take them without a conversion.
/// </summary>
internal static class GeneratedSounds
{
    private const int FolderCount = 40;

    /// <summary>Writes the sounds, adds them to the level and selects all of them.</summary>
    public static void Add(LevelSettings settings, string folder, LevelSize size)
    {
        var random = new Random(29);
        string samples = Path.Combine(folder, "Samples");
        string catalog = Path.Combine(folder, "sounds.xml");
        int rate = TrCatalog.GetLimit(settings.GameVersion, Limit.SoundSampleRate);
        var sounds = new List<WadSoundInfo>();

        for (int id = 0; id < size.Sounds; id++)
        {
            var sound = new WadSoundInfo(id) { Name = $"SOUND_{id}", Samples = [new WadSample($"s{id}a.wav"), new WadSample($"s{id}b.wav")] };

            foreach (WadSample sample in sound.Samples)
            {
                string target = Path.Combine(samples, $"Folder{random.Next(FolderCount):D2}");
                Directory.CreateDirectory(target);
                WriteTone(Path.Combine(target, sample.FileName), rate, count: random.Next(rate / 4, rate * 2), random);
            }

            sounds.Add(sound);
        }

        WadSounds.SaveToXml(catalog, new WadSounds(sounds));

        settings.WadSoundPaths = [new WadSoundPath(settings.MakeRelative(samples, VariableType.LevelDirectory))];
        settings.SoundCatalogs.Add(new ReferencedSoundCatalog(settings, settings.MakeRelative(catalog, VariableType.LevelDirectory)));
        settings.SelectedSounds.AddRange(sounds.Select(sound => sound.Id));
    }

    // A wave file of one channel with 16 bits, of a noisy tone.
    private static void WriteTone(string path, int rate, int count, Random random)
    {
        using var writer = new BinaryWriter(File.Create(path));

        writer.Write("RIFF"u8);
        writer.Write(36 + count * 2);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(rate);
        writer.Write(rate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(count * 2);

        for (int i = 0; i < count; i++)
            writer.Write((short)(8000.0 * Math.Sin(i * 0.05) + random.Next(-1000, 1000)));
    }
}
