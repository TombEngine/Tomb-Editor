using TombLib.LevelData;
using TombLib.Wad;

namespace TombLib.Data.Tests.LevelData;

/// <summary>The selected sounds of a level keep their order when the ones with a sample and the ones without a catalog are looked up.</summary>
[TestClass]
public sealed class SelectedSoundsTests
{
    [TestMethod]
    public void TheSelectedSoundsAreLookedUpInTheCatalogs()
    {
        string folder = Directory.CreateTempSubdirectory().FullName;

        try
        {
            File.WriteAllText(Path.Combine(folder, "step.wav"), string.Empty);

            var settings = new LevelSettings { GameVersion = TRVersion.Game.TR4, WadSoundPaths = [new WadSoundPath(folder)] };

            // The second catalog is not used for a sound that the first one has.
            settings.SoundCatalogs.Add(Catalog(Sound(7, "step.wav"), Sound(3, "missing.wav"), Sound(5)));
            settings.SoundCatalogs.Add(Catalog(Sound(3, "step.wav"), Sound(1, "missing.wav", "step.wav")));
            settings.SelectedSounds = [9, 7, 5, 3, 1, 8, 7];

            CollectionAssert.AreEqual(new[] { 7, 1, 7 }, settings.SelectedAndAvailableSounds);
            CollectionAssert.AreEqual(new[] { 9, 8 }, settings.SelectedAndMissingSounds);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    private static WadSoundInfo Sound(int id, params string[] samples)
        => new(id) { Samples = [.. samples.Select(sample => new WadSample(sample))] };

    private static ReferencedSoundCatalog Catalog(params WadSoundInfo[] sounds)
    {
        var catalog = new ReferencedSoundCatalog { LoadException = null };

        typeof(ReferencedSoundCatalog).GetProperty(nameof(ReferencedSoundCatalog.Sounds))?.SetValue(catalog, new WadSounds([.. sounds]));
        return catalog;
    }
}
