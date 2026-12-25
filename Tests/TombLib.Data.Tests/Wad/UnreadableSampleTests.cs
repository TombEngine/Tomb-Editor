using System.IO;
using TestSupport;
using TombLib.LevelData;
using TombLib.Wad;

namespace TombLib.Data.Tests.Wad;

/// <summary>A sound file that is there and cannot be read is silent in the level, and the build says which one it is.</summary>
[TestClass]
public sealed class UnreadableSampleTests
{
    [ClassInitialize]
    public static void LoadCatalogs(TestContext context)
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    public void AFileThatIsNoSound_IsSilentWithAWarning()
    {
        string folder = Directory.CreateTempSubdirectory("te-sample-").FullName;

        try
        {
            File.WriteAllText(Path.Combine(folder, "broken.wav"), "This is no sound.");

            var settings = new LevelSettings { GameVersion = TRVersion.Game.TR4 };
            settings.WadSoundPaths.Clear();
            settings.WadSoundPaths.Add(new WadSoundPath(folder));

            var reporter = new CollectingProgressReporter();
            var sound = new WadSoundInfo(1) { Samples = [new WadSample("broken.wav")] };
            WadSample sample = WadSample.CompileSamples([sound], settings, onlyIndexed: false, reporter, out bool missing)[0];

            Assert.AreSame(WadSample.NullSample, sample);
            Assert.IsFalse(missing, "The file is there.");
            StringAssert.StartsWith(reporter.Warnings.Single(), "Sample broken.wav could not be read, so it is silent in the level: ");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
