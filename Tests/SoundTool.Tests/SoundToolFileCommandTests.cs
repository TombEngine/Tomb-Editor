#nullable enable

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Commands;
using SoundTool.Commands;
using SoundTool.ViewModels;
using System;
using System.IO;
using System.Linq;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.IO;

namespace SoundTool.Tests;

/// <summary>
/// The commands that reach files: the reference project, MAIN.SFX, the sample files of a sound, and a catalog that cannot be read.
/// </summary>
[TestClass]
[DoNotParallelize]
public class SoundToolFileCommandTests
{
    private string _folder = string.Empty;

    [ClassInitialize]
    public static void LoadCatalogs(TestContext context)
        => CatalogSetup.EnsureLoaded();

    [TestInitialize]
    public void CreateFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), "soundtool-files-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
    }

    [TestCleanup]
    public void DeleteFolder()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [TestMethod]
    public void AReferenceProjectIsLoaded_AndIsRememberedForTheNextStart()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();
            string project = Path.Combine(_folder, "reference.prj2");

            Prj2Writer.SaveToPrj2(project, Level.CreateSimpleLevel(TRVersion.Game.TR3));

            host.Dialogs.OpenPath = Path.Combine(_folder, "missing.prj2");
            Run(host, SoundToolCommandIds.ReferenceLoad);

            Assert.IsFalse(host.ViewModel.HasReferenceLevel);

            host.Dialogs.OpenPath = project;
            Run(host, SoundToolCommandIds.ReferenceLoad);

            Assert.IsTrue(host.ViewModel.HasReferenceLevel);
            Assert.AreEqual(project, host.Settings.Current.ReferenceProject, "SoundTool loads it again at its next start.");
            Assert.AreEqual(0, host.Messages.Calls, "Nothing is wrong, so no message is shown.");
        });
    }

    [TestMethod]
    public void AMissingSampleIsToldAfterABuildOfMainSfx_AndTheUnpackWritesASilentFileForIt()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();
            string samples = Path.Combine(_folder, "samples");
            string unpacked = Path.Combine(_folder, "unpacked");
            byte[] door = TestWaves.Create(22050, 4, 5, 6);

            Directory.CreateDirectory(samples);
            Directory.CreateDirectory(unpacked);
            File.WriteAllBytes(Path.Combine(samples, "door.wav"), door);

            Run(host, SoundToolCommandIds.SfxBuildTr3);

            Assert.AreEqual(0, host.Dialogs.Calls, "An empty catalog has nothing to build, so no folder is asked for.");

            var sound = host.ViewModel.CreateSound(3, "DOOR");

            sound.Samples.Add(new SampleViewModel("door.wav"));
            sound.Samples.Add(new SampleViewModel("lost.wav"));
            sound.Indexed = true;

            host.Dialogs.FolderPath = samples;
            host.Dialogs.SavePath = Path.Combine(_folder, "MAIN.SFX");
            Run(host, SoundToolCommandIds.SfxBuildTr3);

            StringAssert.Contains(host.Messages.Information[^1], "Some samples were not found");

            host.Dialogs.OpenPath = host.Dialogs.SavePath;
            host.Dialogs.FolderPath = unpacked;
            Run(host, SoundToolCommandIds.SfxUnpack);

            Assert.AreEqual(0, host.Messages.Errors.Count, string.Join(" | ", host.Messages.Errors));
            CollectionAssert.AreEqual(door, File.ReadAllBytes(Path.Combine(unpacked, "door.wav")));
            Assert.IsTrue(File.Exists(Path.Combine(unpacked, "lost.wav")), "The silent sample that the build wrote for the missing file comes back as a file.");
        });
    }

    [TestMethod]
    public void BrowseNamesASampleByItsFile_SkipsANameThatTheSoundHas_AndWarnsAboutAFileOutsideTheSoundFolders()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();
            string samples = Path.Combine(_folder, "samples");
            string outside = Path.Combine(_folder, "outside");
            string door = Wave(samples, "door.wav");
            string step = Wave(samples, "step.wav");
            var sound = host.ViewModel.CreateSound(4, "DOOR");
            var level = Level.CreateSimpleLevel(TRVersion.Game.TR3);

            sound.Samples.Add(new SampleViewModel("door.wav"));
            level.Settings.WadSoundPaths.Clear();
            level.Settings.WadSoundPaths.Add(new WadSoundPath(samples));
            host.ViewModel.SetReferenceLevel(level);

            host.Dialogs.SamplePaths = [door, step, Wave(outside, "STEP.wav")];
            Run(host, SoundToolCommandIds.SampleBrowse);

            CollectionAssert.AreEqual(new[] { "door.wav", "step.wav" }, sound.Samples.Select(sample => sample.FileName).ToArray(), "The names are compared without regard to case.");
            Assert.AreEqual(0, host.Messages.Calls, "The sound folders of the reference project hold both samples.");

            host.Dialogs.SamplePaths = [Wave(outside, "creak.wav")];
            Run(host, SoundToolCommandIds.SampleBrowse);

            CollectionAssert.AreEqual(new[] { "door.wav", "step.wav", "creak.wav" }, sound.Samples.Select(sample => sample.FileName).ToArray());
            StringAssert.Contains(host.Messages.Information.Single(), "outside the reference project");
        });
    }

    [TestMethod]
    public void ATextCatalogThatAnotherProgramHasLocked_IsNotOpened_AndTheUserIsToldWhy()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();
            string catalog = Path.Combine(_folder, "sounds.txt");

            File.WriteAllText(catalog, "LARA_NO: lara_no VOL90\n");
            host.ViewModel.CreateSound(5, "DOOR");

            using (new FileStream(catalog, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                // The question about the unsaved changes is answered with No.
                Run(host, SoundToolCommandIds.FileOpen, new OpenCatalogArguments(catalog));
            }

            Assert.AreEqual(1, host.Messages.Errors.Count, "The user is told that the file could not be opened.");
            Assert.AreEqual("DOOR", host.ViewModel.Sounds.Single().Name, "The catalog stays as it was.");
        });
    }

    private static string Wave(string folder, string name)
    {
        string path = Path.Combine(folder, name);

        Directory.CreateDirectory(folder);
        File.WriteAllBytes(path, TestWaves.Create(22050, 1, 2, 3));

        return path;
    }

    private static CommandRunResult Run(SoundToolTestHost host, string id)
        => host.Host.RunAsync(new CommandRunRequest(id)).GetAwaiter().GetResult();

    private static CommandRunResult Run<TArguments>(SoundToolTestHost host, string id, TArguments arguments)
        => host.Host.RunAsync(CommandRunRequest.Create(id, arguments)).GetAwaiter().GetResult();
}
