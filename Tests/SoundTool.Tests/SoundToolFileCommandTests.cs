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
/// The commands that reach the files for agents: the catalog, the reference project and MAIN.SFX by full path, without a dialog, with the same rules as the menus and an argument
/// instead of each question.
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
    public void ACatalogIsSavedAndOpenedByPath_AndUnsavedChangesAreNeverDroppedUnlessSaid()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();
            string catalog = Path.Combine(_folder, "catalog.xml");
            string other = Path.Combine(_folder, "other.xml");

            Run(host, SoundToolCommandIds.SoundCreate, new SoundCreateArguments(5, "DOOR"));

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, SoundToolCommandIds.CatalogSave).Outcome, "A new catalog has no file to save to.");
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, SoundToolCommandIds.CatalogSaveAs, new SaveCatalogAsArguments("catalog.xml")).Outcome, "A path is a full path.");
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, SoundToolCommandIds.CatalogSaveAs, new SaveCatalogAsArguments(Path.Combine(_folder, "catalog.txt"))).Outcome, "A catalog is saved as XML.");

            var saved = Read(Run(host, SoundToolCommandIds.CatalogSaveAs, new SaveCatalogAsArguments(catalog)));

            Assert.AreEqual((catalog, false), (saved.File, saved.HasUnsavedChanges));
            Assert.IsTrue(File.Exists(catalog));

            File.WriteAllText(other, "<keep />");
            Run(host, SoundToolCommandIds.SoundCreate, new SoundCreateArguments(6, "WIND"));

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, SoundToolCommandIds.CatalogSaveAs, new SaveCatalogAsArguments(other)).Outcome, "Another file is replaced only with overwrite.");
            Assert.AreEqual("<keep />", File.ReadAllText(other));
            Assert.IsFalse(Read(Run(host, SoundToolCommandIds.CatalogSave)).HasUnsavedChanges, "The catalog is saved to its own file without being told.");

            Assert.IsFalse(Read(Run(host, SoundToolCommandIds.CatalogNew)).Sounds.Any(), "A saved catalog is replaced without a question.");

            Run(host, SoundToolCommandIds.SoundCreate, new SoundCreateArguments(9));

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, SoundToolCommandIds.CatalogOpen, new OpenCatalogFileArguments(catalog)).Outcome, "Unsaved changes refuse an open.");
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, SoundToolCommandIds.CatalogNew).Outcome, "Unsaved changes refuse a new catalog.");
            CollectionAssert.AreEqual(new[] { 9 }, host.ViewModel.Sounds.Select(sound => sound.Id).ToArray(), "A refused command changed the catalog.");

            var opened = Read(Run(host, SoundToolCommandIds.CatalogOpen, new OpenCatalogFileArguments(catalog, DiscardUnsavedChanges: true)));

            Assert.AreEqual((catalog, false), (opened.File, opened.HasUnsavedChanges));
            CollectionAssert.AreEqual(new[] { 5, 6 }, opened.Sounds.Select(sound => sound.Id).ToArray(), "The file holds what catalog.save wrote.");
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, SoundToolCommandIds.CatalogOpen, new OpenCatalogFileArguments(Path.Combine(_folder, "missing.xml"))).Outcome);

            Assert.AreEqual(0, host.Dialogs.Calls, "No dialog was asked.");
            Assert.AreEqual(0, host.Messages.Calls, "No message was shown.");
        });
    }

    [TestMethod]
    public void AReferenceProjectIsLoadedByPath_AndAnswersWhereTheSamplesAreFound()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();
            string samples = Path.Combine(_folder, "sounds");
            string project = Path.Combine(_folder, "reference.prj2");
            var level = Level.CreateSimpleLevel(TRVersion.Game.TR3);

            Directory.CreateDirectory(samples);
            level.Settings.WadSoundPaths.Clear();
            level.Settings.WadSoundPaths.Add(new WadSoundPath(samples));
            Prj2Writer.SaveToPrj2(project, level);

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, SoundToolCommandIds.ReferenceOpen, new OpenReferenceArguments(Path.Combine(_folder, "missing.prj2"))).Outcome);
            Assert.IsFalse(host.ViewModel.HasReferenceLevel);

            var result = Run(host, SoundToolCommandIds.ReferenceOpen, new OpenReferenceArguments(project));
            var reference = result.ReadValue<ReferenceResult>() ?? throw new AssertFailedException("reference.open answered nothing: " + result.Message);

            Assert.AreEqual(project, reference.Path);
            CollectionAssert.Contains(reference.SampleFolders.Select(Path.GetFullPath).ToArray(), Path.GetFullPath(samples));
            Assert.IsTrue(host.ViewModel.HasReferenceLevel);
            Assert.AreEqual(project, host.Settings.Current.ReferenceProject, "SoundTool loads it again at its next start.");
            Assert.AreEqual(0, host.Dialogs.Calls + host.Messages.Calls, "Nobody was asked.");
        });
    }

    [TestMethod]
    public void MainSfxIsBuiltAndUnpackedByPath_AndAFileIsReplacedOnlyWhenSaid()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();
            string samples = Path.Combine(_folder, "samples");
            string unpacked = Path.Combine(_folder, "unpacked");
            string sfx = Path.Combine(_folder, "MAIN.SFX");
            byte[] door = TestWaves.Create(22050, 4, 5, 6);

            Directory.CreateDirectory(samples);
            Directory.CreateDirectory(unpacked);
            File.WriteAllBytes(Path.Combine(samples, "door.wav"), door);

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, SoundToolCommandIds.SfxBuild, new BuildSfxArguments("TR3", samples, sfx)).Outcome, "An empty catalog has nothing to build.");

            Run(host, SoundToolCommandIds.SoundCreate, new SoundCreateArguments(3, "DOOR"));
            Run(host, SoundToolCommandIds.SoundSetSamples, new SoundSamplesArguments(3, ["door", "lost"]));
            Run(host, SoundToolCommandIds.SoundSetIncluded, new SoundSetIncludedArguments([3], true));

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, SoundToolCommandIds.SfxBuild, new BuildSfxArguments("TR4", samples, sfx)).Outcome, "Only TR2 and TR3 read MAIN.SFX.");
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, SoundToolCommandIds.SfxBuild, new BuildSfxArguments("TR3", Path.Combine(_folder, "none"), sfx)).Outcome, "The sample folder exists.");

            var built = Run(host, SoundToolCommandIds.SfxBuild, new BuildSfxArguments("tr3", samples, sfx)).ReadValue<SfxBuildResult>() ?? throw new AssertFailedException("sfx.build answered nothing.");

            Assert.AreEqual((sfx, "TR3", 1, 2), (built.Path, built.GameVersion, built.Sounds, built.Samples));
            Assert.AreEqual(1, built.MissingSampleCount);
            CollectionAssert.AreEqual(new[] { "lost.wav" }, built.MissingSamples.ToArray(), "The sample that was not found is named.");
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, SoundToolCommandIds.SfxBuild, new BuildSfxArguments("TR3", samples, sfx)).Outcome, "An existing file is replaced only with overwrite.");
            Assert.AreEqual(CommandRunOutcome.Completed, Run(host, SoundToolCommandIds.SfxBuild, new BuildSfxArguments("TR3", samples, sfx, Overwrite: true)).Outcome);

            var extracted = Run(host, SoundToolCommandIds.SfxExtract, new ExtractSfxArguments(sfx, unpacked)).ReadValue<SfxExtractResult>() ?? throw new AssertFailedException("sfx.extract answered nothing.");

            Assert.AreEqual((unpacked, 1, 2), (extracted.Folder, extracted.Sounds, extracted.Samples));
            CollectionAssert.AreEqual(door, File.ReadAllBytes(Path.Combine(unpacked, "door.wav")));
            Assert.IsTrue(File.Exists(Path.Combine(unpacked, "lost.wav")), "The silent sample that the build wrote for the missing file comes back as a file.");
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, SoundToolCommandIds.SfxExtract, new ExtractSfxArguments(sfx, unpacked)).Outcome, "A sample file of the folder is replaced only with overwrite.");
            Assert.AreEqual(CommandRunOutcome.Completed, Run(host, SoundToolCommandIds.SfxExtract, new ExtractSfxArguments(sfx, unpacked, Overwrite: true)).Outcome);

            Assert.AreEqual(0, host.Dialogs.Calls + host.Messages.Calls, "Nobody was asked.");
        });
    }

    [TestMethod]
    public void SampleFilesAreAddedByPathAsBrowseAddsThem_AndTheAnswerNamesWhatTheReferenceProjectDoesNotFind()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();
            string samples = Path.Combine(_folder, "samples");
            string outside = Path.Combine(_folder, "outside");
            string door = Wave(samples, "door.wav");
            string other = Wave(outside, "ONE.wav");
            string creak = Wave(outside, "creak.wav");
            string otherDoor = Wave(outside, "door.wav");
            string text = Path.Combine(samples, "notes.txt");

            File.WriteAllText(text, "not a sample");
            Run(host, SoundToolCommandIds.SoundCreate, new SoundCreateArguments(4, "DOOR"));
            Run(host, SoundToolCommandIds.SoundSetSamples, new SoundSamplesArguments(4, ["one.wav"]));

            Refused(new AddSampleFilesArguments(4, []), "At least one file is named.");
            Refused(new AddSampleFilesArguments(4, ["door.wav"]), "A path is a full path.");
            Refused(new AddSampleFilesArguments(4, [door, text]), "A sample is a .wav file, and one bad file refuses the whole list.");
            Refused(new AddSampleFilesArguments(4, [Path.Combine(samples, "missing.wav")]), "The file exists.");
            Refused(new AddSampleFilesArguments(9, [door]), "The sound exists.");

            var result = AddFiles(host, new AddSampleFilesArguments(4, [door, other, creak, otherDoor]));

            CollectionAssert.AreEqual(new[] { "one.wav", "door.wav", "creak.wav" }, result.Sound.Samples.ToArray(), "The samples come after the ones that the sound has, named by their files.");
            CollectionAssert.AreEqual(new[] { "door.wav", "creak.wav" }, result.Added.ToArray());
            CollectionAssert.AreEqual(new[] { "ONE.wav", "door.wav" }, result.Skipped.ToArray(), "A name that the sound has, in any case, or that the list gave before is skipped.");
            Assert.IsNull(result.NotInSampleFolders, "Without a reference project nothing can be said of the sample folders.");

            var level = Level.CreateSimpleLevel(TRVersion.Game.TR3);

            level.Settings.WadSoundPaths.Clear();
            level.Settings.WadSoundPaths.Add(new WadSoundPath(samples));
            host.ViewModel.SetReferenceLevel(level);

            var again = AddFiles(host, new AddSampleFilesArguments(4, [door]));

            Assert.AreEqual(0, again.Added.Count, "A file whose name the sound has adds nothing.");
            CollectionAssert.AreEqual(new[] { "one.wav", "creak.wav" }, again.NotInSampleFolders?.ToArray(), "The samples that the sound folders of the reference project lack are named.");

            var created = Run(host, SoundToolCommandIds.SoundCreate, new SoundCreateArguments(5, "CREAK", [creak, creak]));

            Assert.AreEqual(new SoundSummary(5, "CREAK", 1, false), created.ReadValue<SoundSummary>(), "A new sound takes its sample files in the same step.");
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, SoundToolCommandIds.SoundCreate, new SoundCreateArguments(6, null, [text])).Outcome, "A new sound takes .wav files only.");
            Assert.IsFalse(host.ViewModel.Sounds.Any(sound => sound.Id == 6), "A refused sound is not created.");
            Assert.AreEqual(0, host.Dialogs.Calls + host.Messages.Calls, "Nobody was asked.");

            void Refused(AddSampleFilesArguments arguments, string message)
            {
                string[] before = [.. host.ViewModel.FindSound(4).Samples.Select(sample => sample.FileName)];

                Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, SoundToolCommandIds.SampleAddFiles, arguments).Outcome, message);
                CollectionAssert.AreEqual(before, host.ViewModel.FindSound(4).Samples.Select(sample => sample.FileName).ToArray(), message + " Nothing changed.");
            }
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
            Run(host, SoundToolCommandIds.SoundCreate, new SoundCreateArguments(5, "DOOR"));

            using (new FileStream(catalog, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Assert.AreNotEqual(CommandRunOutcome.Completed, Run(host, SoundToolCommandIds.CatalogOpen, new OpenCatalogFileArguments(catalog, DiscardUnsavedChanges: true)).Outcome);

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

    private static SampleFilesResult AddFiles(SoundToolTestHost host, AddSampleFilesArguments arguments)
    {
        var result = Run(host, SoundToolCommandIds.SampleAddFiles, arguments);

        return result.ReadValue<SampleFilesResult>() ?? throw new AssertFailedException("sample.addFiles answered nothing: " + result.Outcome + " " + result.Message);
    }

    private static CatalogSummary Read(CommandRunResult result)
        => result.ReadValue<CatalogSummary>() ?? throw new AssertFailedException("The command answered no catalog: " + result.Outcome + " " + result.Message);

    private static CommandRunResult Run(SoundToolTestHost host, string id)
        => host.Host.RunAsync(new CommandRunRequest(id)).GetAwaiter().GetResult();

    private static CommandRunResult Run<TArguments>(SoundToolTestHost host, string id, TArguments arguments)
        => host.Host.RunAsync(CommandRunRequest.Create(id, arguments)).GetAwaiter().GetResult();
}
