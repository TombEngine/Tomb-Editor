#nullable enable

using Microsoft.VisualStudio.TestTools.UnitTesting;
using SoundTool.Sfx;
using System;
using System.IO;
using System.Linq;
using TestSupport;
using TombLib.LevelData;
using TombLib.Wad;

namespace SoundTool.Tests.Sfx;

/// <summary>
/// The MAIN.SFX file of TR2 and TR3: what a build writes, an unpack gives back sample by sample, in the order of the catalog, and a file that does not match the catalog, or a sample
/// name that leaves the folder, is refused. Pure code, so it runs without WPF.
/// </summary>
[TestClass]
public class MainSfxFileTests
{
    private string _folder = string.Empty;

    [ClassInitialize]
    public static void LoadCatalogs(TestContext context)
        => CatalogSetup.EnsureLoaded();

    [TestInitialize]
    public void CreateFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), "mainsfx-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(_folder, "samples"));
        Directory.CreateDirectory(Path.Combine(_folder, "unpacked"));
    }

    [TestCleanup]
    public void DeleteFolder()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [TestMethod]
    public void AnUnpackGivesBackEverySampleOfTheIncludedSoundsInTheOrderOfTheBuild()
    {
        byte[] door = TestWaves.Create(22050, 1, -1, 300);
        byte[] step = TestWaves.Create(22050, 7, 8, 9, 10);

        File.WriteAllBytes(Path.Combine(_folder, "samples", "door.wav"), door);
        File.WriteAllBytes(Path.Combine(_folder, "samples", "step.wav"), step);

        WadSoundInfo[] sounds = [Sound(1, true, "step.wav", "door.wav"), Sound(2, false, "door.wav"), Sound(5, true, "door.wav")];
        string sfx = Path.Combine(_folder, "MAIN.SFX");

        var built = MainSfxFile.Write(sounds, TRVersion.Game.TR3, Path.Combine(_folder, "samples"), sfx);

        Assert.AreEqual((2, 3), (built.Sounds, built.Samples), "Only the included sounds are written, each sample of them.");
        Assert.AreEqual(0, built.MissingSamples.Count);
        Assert.AreEqual(door.Length * 2 + step.Length, new FileInfo(sfx).Length, "Samples in the format of the game are written as they are.");

        string unpacked = Path.Combine(_folder, "unpacked");
        var extracted = MainSfxFile.Extract(sounds, sfx, unpacked);

        Assert.AreEqual((2, 3), (extracted.Sounds, extracted.Samples));
        CollectionAssert.AreEqual(step, File.ReadAllBytes(Path.Combine(unpacked, "step.wav")));
        CollectionAssert.AreEqual(door, File.ReadAllBytes(Path.Combine(unpacked, "door.wav")));
    }

    [TestMethod]
    public void ASampleThatIsNotFoundIsNamed_AndWrittenAsAnEmptySample()
    {
        File.WriteAllBytes(Path.Combine(_folder, "samples", "door.wav"), TestWaves.Create(22050, 1, 2));
        File.WriteAllText(Path.Combine(_folder, "samples", "broken.wav"), "no wave");

        var built = MainSfxFile.Write([Sound(0, false, "other.wav"), Sound(1, true, "door.wav", "gone.wav", "broken.wav")], TRVersion.Game.TR3, Path.Combine(_folder, "samples"), Path.Combine(_folder, "MAIN.SFX"));

        Assert.AreEqual(3, built.Samples, "A missing sample keeps its place as a silent sample, so the samples after it keep theirs.");
        CollectionAssert.AreEqual(new[] { "gone.wav", "broken.wav" }, built.MissingSamples.ToArray());
    }

    [TestMethod]
    public void AFileOfAnotherCatalogOrANameThatLeavesTheFolderIsRefused()
    {
        File.WriteAllBytes(Path.Combine(_folder, "samples", "door.wav"), TestWaves.Create(22050, 1, 2));

        string sfx = Path.Combine(_folder, "MAIN.SFX");

        MainSfxFile.Write([Sound(0, true, "door.wav")], TRVersion.Game.TR3, Path.Combine(_folder, "samples"), sfx);

        string unpacked = Path.Combine(_folder, "unpacked");

        Assert.ThrowsException<InvalidDataException>(() => MainSfxFile.Extract([Sound(0, true, "door.wav", "more.wav")], sfx, unpacked), "The catalog has more samples than the file.");
        Assert.AreEqual(0, Directory.GetFiles(unpacked).Length, "The samples before the wrong one are not written either.");
        Assert.ThrowsException<InvalidDataException>(() => MainSfxFile.Extract([], sfx, unpacked), "The file has more samples than the catalog.");
        Assert.ThrowsException<InvalidDataException>(() => MainSfxFile.Extract([Sound(0, true, Path.Combine("..", "outside.wav"))], sfx, unpacked), "The name of the sample leaves the folder.");
        Assert.IsFalse(File.Exists(Path.Combine(_folder, "outside.wav")));
        Assert.ThrowsException<ArgumentException>(() => MainSfxFile.Write([Sound(0, true, "door.wav")], TRVersion.Game.TR4, Path.Combine(_folder, "samples"), sfx), "TR4 reads no MAIN.SFX.");
    }

    private static WadSoundInfo Sound(int id, bool included, params string[] samples)
        => new(id) { Indexed = included, Samples = [.. samples.Select(static name => new WadSample(name))] };
}
