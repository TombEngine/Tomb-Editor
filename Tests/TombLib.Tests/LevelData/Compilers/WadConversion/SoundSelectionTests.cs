using System.IO;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;
using TombLib.LevelData.Compilers.WadConversion;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Compilers.WadConversion;

/// <summary>
/// The sounds that the compilers take from the settings of a level: selected sounds whose samples are all missing are left out, and a warning says how many, so a level that lost
/// its sounds does not pass for one that has them.
/// </summary>
[TestClass]
public class SoundSelectionTests
{
    private string _folder = string.Empty;

    [TestInitialize]
    public void SetUp()
        => _folder = Directory.CreateTempSubdirectory("te-sound-selection-").FullName;

    [TestCleanup]
    public void TearDown()
        => Directory.Delete(_folder, recursive: true);

    [DataTestMethod]
    [DataRow(TRVersion.Game.TombEngine)]
    [DataRow(TRVersion.Game.TR4)]
    public void SelectedSoundsWithoutTheirSamplesAreLeftOutWithOneWarning(TRVersion.Game version)
    {
        LevelSettings settings = Settings(version, Sound(1, "FOUND", "found.wav"), Sound(2, "LOST", "lost.wav"), Sound(3, "SILENT"), Sound(4, "NOT_SELECTED", "lost.wav"));
        File.WriteAllBytes(Path.Combine(_folder, "found.wav"), []);
        settings.SelectedSounds = [1, 2, 3];

        var reporter = new CollectingProgressReporter();
        SoundSelection selection = SoundSelection.Of(settings, reporter);

        CollectionAssert.AreEqual(new[] { 1 }, selection.SoundInfos.Select(static sound => sound.Id).ToArray());

        string warning = reporter.Warnings.Single();

        StringAssert.StartsWith(warning, "1 of the 2 selected sounds is left out of the level, because none of its samples were found: #2 LOST.");
        StringAssert.Contains(warning, "#2 LOST");
        Assert.IsFalse(warning.Contains("SILENT", StringComparison.Ordinal), "A sound that names no sample has none to miss.");
        Assert.IsFalse(warning.Contains("NOT_SELECTED", StringComparison.Ordinal));

        Level level = Level.CreateSimpleLevel(version);
        level.ApplyNewLevelSettings(settings);
        LevelFinding[] findings = [.. new SoundCheck().Run(level)];
        LevelFinding finding = findings.Single(static finding => finding.Severity is LevelFindingSeverity.Warning);

        Assert.AreEqual(warning, finding.Message + " " + finding.Suggestion, "The check of the level says the same before the compiler does.");

        LevelFinding silent = findings.Single(static finding => finding.Severity is LevelFindingSeverity.Information);

        StringAssert.Contains(silent.Message.ToString(), "#3 SILENT", "The check also names it, but as information.");
        Assert.AreEqual(2, findings.Length);
    }

    [TestMethod]
    public void ATombEngineLevelWithoutAnySamplesSaysSo_AndNamesOnlyTheFirstSounds()
    {
        LevelSettings settings = Settings(TRVersion.Game.TombEngine, [.. Enumerable.Range(0, 25).Select(static id => Sound(id, "SOUND_" + id, "sample_" + id + ".wav"))]);
        settings.SelectedSounds = [.. Enumerable.Range(0, 25)];

        var reporter = new CollectingProgressReporter();

        Assert.AreEqual(0, SoundSelection.Of(settings, reporter).SoundInfos.Count);

        string warning = reporter.Warnings.Single();

        StringAssert.StartsWith(warning, "25 of the 25 selected sounds");
        StringAssert.Contains(warning, "#9 SOUND_9 and 15 more");
    }

    [TestMethod]
    public void SelectedSoundsThatNoCatalogHasAreNamedInAWarningOfTheirOwn()
    {
        LevelSettings settings = Settings(TRVersion.Game.TombEngine, Sound(1, "FOUND", "found.wav"));
        File.WriteAllBytes(Path.Combine(_folder, "found.wav"), []);
        settings.SelectedSounds = [40, 1, 30];

        var reporter = new CollectingProgressReporter();

        Assert.AreEqual(1, SoundSelection.Of(settings, reporter).SoundInfos.Count);
        StringAssert.StartsWith(reporter.Warnings.Single(), "2 selected sounds are left out of the level, because no loaded sound catalog has them: #30, #40.");

        settings.SelectedSounds = [1, 30];
        reporter = new CollectingProgressReporter();
        _ = SoundSelection.Of(settings, reporter);

        StringAssert.StartsWith(reporter.Warnings.Single(), "The selected sound #30 is left out of the level, because no loaded sound catalog has it.");
    }

    [TestMethod]
    public void ALevelWithAllItsSamplesHasNoWarning()
    {
        LevelSettings settings = Settings(TRVersion.Game.TombEngine, Sound(1, "FOUND", "found.wav"));
        File.WriteAllBytes(Path.Combine(_folder, "found.wav"), []);
        settings.SelectedSounds = [1];

        var reporter = new CollectingProgressReporter();

        Assert.AreEqual(1, SoundSelection.Of(settings, reporter).SoundInfos.Count);
        Assert.AreEqual(0, reporter.Warnings.Count);
    }

    // The settings of a level with one sound catalog, saved as a file as the editor loads it, and one folder for the samples.
    private LevelSettings Settings(TRVersion.Game version, params WadSoundInfo[] sounds)
    {
        string catalog = Path.Combine(_folder, "catalog.xml");

        Assert.IsTrue(WadSounds.SaveToXml(catalog, new WadSounds(sounds)));

        var settings = new LevelSettings { GameVersion = version, WadSoundPaths = [new WadSoundPath(_folder)] };

        settings.SoundCatalogs.Add(new ReferencedSoundCatalog(settings, catalog));
        Assert.IsNull(settings.SoundCatalogs[0].LoadException);

        return settings;
    }

    private static WadSoundInfo Sound(int id, string name, params string[] samples)
    {
        var sound = new WadSoundInfo(id) { Name = name };

        foreach (string sample in samples)
            sound.Samples.Add(new WadSample(sample));

        return sound;
    }
}
