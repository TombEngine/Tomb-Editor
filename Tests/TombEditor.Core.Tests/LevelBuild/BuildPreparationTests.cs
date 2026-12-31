using System.IO;
using TestSupport;
using TombEditor.LevelBuild;
using TombLib;
using TombLib.LevelData;
using TombLib.Wad;

namespace TombEditor.Core.Tests.LevelBuild;

/// <summary>What a build fills in that a level does not have, and what it tells about it.</summary>
[TestClass]
[DoNotParallelize]
public sealed class BuildPreparationTests
{
    private const string Sample = "build_preparation.wav";

    private string _folder = string.Empty;

    [TestInitialize]
    public void CreateFolder()
        => _folder = Directory.CreateTempSubdirectory("te-build-").FullName;

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public void ALevelThatHasEverythingStaysAsItIs()
    {
        Level level = CreateLevel(TRVersion.Game.TR4);

        level.Settings.SoundCatalogs.Add(Catalog());
        level.Settings.SelectedSounds.Add(5);

        Assert.AreEqual(0, BuildPreparation.FillIn(level.Settings, level).Count);
        CollectionAssert.AreEqual(new[] { 5 }, level.Settings.SelectedSounds);
        Assert.AreEqual(1, level.Settings.SoundCatalogs.Count);
    }

    [TestMethod]
    public void SoundsAreAssignedOnlyWhenNoneAreSelectedAndTheLevelAllowsIt()
    {
        Level level = CreateLevel(TRVersion.Game.TR4);

        level.Settings.SoundCatalogs.Add(Catalog());
        level.Rooms[0].AddObject(level, new SoundSourceInstance { SoundId = 700 });
        level.Settings.AutoAssignSoundsIfNoSelection = false;

        Assert.AreEqual(0, BuildPreparation.FillIn(level.Settings, level).Count);
        Assert.AreEqual(0, level.Settings.SelectedSounds.Count);

        // The settings of a build are a copy, which the caller applies.
        LevelSettings copy = level.Settings.Clone();

        copy.AutoAssignSoundsIfNoSelection = true;

        CollectionAssert.AreEqual(new[] { "Sounds were auto-assigned because none were selected." }, BuildPreparation.FillIn(copy, level).ToArray());
        CollectionAssert.Contains(copy.SelectedSounds, 700);
        Assert.AreEqual(0, level.Settings.SelectedSounds.Count);
    }

    [TestMethod]
    public void TheStockSamplesAreTakenOnlyWhenTheyHoldEverySampleThatIsMissing()
        => WithStockSamples("TR4", () =>
        {
            Level level = CreateLevel(TRVersion.Game.TR4);
            LevelSettings settings = level.Settings;
            int folders = settings.WadSoundPaths.Count;

            settings.SelectedSounds.Add(5);
            settings.SoundCatalogs.Add(Catalog(Sample, "nowhere.wav"));

            Assert.AreEqual(0, BuildPreparation.FillIn(settings, level).Count);
            Assert.AreEqual(folders, settings.WadSoundPaths.Count, "The folder does not stay when a sample is still missing.");

            settings.SoundCatalogs[0] = Catalog(Sample);

            CollectionAssert.AreEqual(new[] { "Stock samples were assigned because some samples were missing." }, BuildPreparation.FillIn(settings, level).ToArray());
            Assert.AreEqual(folders + 1, settings.WadSoundPaths.Count);
            Assert.AreEqual("TR4", Path.GetFileName(settings.WadSoundPaths[^1].Path));

            Assert.AreEqual(0, BuildPreparation.FillIn(settings, level).Count, "The samples are there now.");
        });

    [TestMethod]
    public void AnEngineWithoutStockSamplesGetsNone()
        => WithStockSamples("TombEngine", () =>
        {
            Level level = CreateLevel(TRVersion.Game.TombEngine);

            level.Settings.SelectedSounds.Add(5);
            level.Settings.SoundCatalogs.Add(Catalog(Sample));

            Assert.AreEqual(0, BuildPreparation.FillIn(level.Settings, level).Count);
        });

    [TestMethod]
    public void WhatIsFilledInIsToldInItsOrder()
    {
        Level level = CreateLevel(TRVersion.Game.TombEngine);
        LevelSettings settings = level.Settings;
        string platform = Environment.Is64BitOperatingSystem ? "x64" : "x86";

        Directory.CreateDirectory(Path.Combine(_folder, "Bin", platform));
        File.WriteAllText(Path.Combine(_folder, "Bin", platform, "TombEngine.exe"), string.Empty);
        settings.GameDirectory = _folder;
        settings.GameExecutableFilePath = Path.Combine(_folder, "TombEngine.exe");
        settings.SoundCatalogs.Add(Catalog());

        CollectionAssert.AreEqual(
            new[] { "Sounds were auto-assigned because none were selected.", "Also executable path was upgraded to new TEN directory structure." },
            BuildPreparation.FillIn(settings, level).ToArray());
        Assert.AreEqual(Path.Combine(_folder, "Bin", platform, "TombEngine.exe"), settings.MakeAbsolute(settings.GameExecutableFilePath));
    }

    private static Level CreateLevel(TRVersion.Game game)
    {
        CatalogSetup.EnsureLoaded();

        Level level = Level.CreateSimpleLevel(game);

        level.Settings.SelectedSounds.Clear();
        level.Settings.SoundCatalogs.Clear();
        return level;
    }

    private static ReferencedSoundCatalog Catalog(params string[] samples)
    {
        var catalog = new ReferencedSoundCatalog { LoadException = null };
        var sounds = new WadSounds([.. samples.Select(static (sample, index) => new WadSoundInfo(index) { Name = sample, Samples = [new WadSample(sample)] })]);

        typeof(ReferencedSoundCatalog).GetProperty(nameof(ReferencedSoundCatalog.Sounds))?.SetValue(catalog, sounds);
        return catalog;
    }

    private static void WithStockSamples(string engine, Action test)
    {
        string assets = Path.Combine(AppContext.BaseDirectory, "Assets");
        string samples = Path.Combine(assets, "Samples");
        bool madeAssets = !Directory.Exists(assets);

        Assert.IsFalse(Directory.Exists(samples), "The test does not write its samples over others.");
        Directory.CreateDirectory(Path.Combine(samples, engine));
        File.WriteAllBytes(Path.Combine(samples, engine, Sample), []);

        try
        {
            test();
        }
        finally
        {
            Directory.Delete(madeAssets ? assets : samples, recursive: true);
        }
    }
}
