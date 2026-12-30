#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SoundTool.Extensions;
using SoundTool.ViewModels;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using TestSupport;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Workbench.Commands;

namespace SoundTool.Tests;

/// <summary>
/// The files that an extension opens and writes by their paths: the catalog, the reference project and MAIN.SFX, as the same work by hand does it.
/// </summary>
[TestClass]
[DoNotParallelize]
public class SoundFilesByPathTests
{
    [TestMethod]
    [Timeout(60000)]
    public void ACatalogIsSavedAndOpened_AsByHand()
        => Run(static (host, folder) =>
        {
            var files = host.Provider.GetRequiredService<ICatalogFiles>();
            var catalog = host.Provider.GetRequiredService<IOpenCatalog>();
            string byHand = Path.Combine(folder, "hand.xml"), byExtension = Path.Combine(folder, "extension.xml");

            host.Dialogs.Strict = host.Messages.Strict = true;
            AssertRefused(files.SaveAsync(), RefusalKind.NotPossible, "The catalog has no file yet. Save it under a name first.");

            host.ViewModel.CreateSound(4, "FOUR");
            Assert.AreEqual(OutcomeKind.Done, Wait(files.SaveAsync(byExtension, catalog.Revision)).Kind);
            Assert.AreEqual((byExtension, false), (host.ViewModel.CurrentArchive, host.ViewModel.IsDirty));
            Assert.AreEqual(OutcomeKind.Unchanged, Wait(files.SaveAsync()).Kind);

            host.Dialogs.Strict = false;
            host.Dialogs.SavePath = byHand;
            Assert.AreEqual(CommandEnd.Done, host.ViewModel.SaveAs());
            CollectionAssert.AreEqual(File.ReadAllBytes(byHand), File.ReadAllBytes(byExtension));

            Assert.AreEqual(OutcomeKind.Done, Wait(files.CreateAsync()).Kind);
            Assert.AreEqual((0, null), (host.ViewModel.Sounds.Count, host.ViewModel.CurrentArchive));
            Assert.AreEqual(OutcomeKind.Done, Wait(files.OpenAsync(byExtension)).Kind);
            Assert.AreEqual(("FOUR", byExtension), (host.ViewModel.Sounds.Single().Name, host.ViewModel.CurrentArchive));

            // A file that cannot be read shows no window and leaves the catalog open.
            string broken = Path.Combine(folder, "broken.xml");
            File.WriteAllText(broken, "none");
            AssertRefused(files.OpenAsync(broken), RefusalKind.Failed);
            AssertRefused(files.OpenAsync(Path.Combine(folder, "gone.xml")), RefusalKind.Failed);
            AssertRefused(files.SaveAsync(Path.Combine(folder, "gone", "in.xml")), RefusalKind.Failed);
            Assert.AreEqual(("FOUR", byExtension), (host.ViewModel.Sounds.Single().Name, host.ViewModel.CurrentArchive));

            Assert.ThrowsException<ArgumentException>(() => { files.OpenAsync("sounds.xml"); });
            Assert.ThrowsException<ArgumentException>(() => { files.SaveAsync(Path.Combine(folder, "sounds.txt")); });
            Assert.ThrowsException<TaskCanceledException>(() => Wait(files.CreateAsync(new CancellationToken(canceled: true))));
            Assert.AreEqual(1, host.ViewModel.Sounds.Count);
        });

    [TestMethod]
    [Timeout(60000)]
    [DataRow(-1, "user.xml", true, 2)]
    [DataRow(0, "other.xml", true, 1)]
    [DataRow(1, "other.xml", false, 1)]
    public void UnsavedWorkIsTheDecisionOfTheUser(int answer, string open, bool isLost, int count)
        => Run((host, folder) =>
        {
            var files = host.Provider.GetRequiredService<ICatalogFiles>();
            string other = Path.Combine(folder, "other.xml"), user = Path.Combine(folder, "user.xml");

            host.ViewModel.CreateSound(1);
            Wait(files.SaveAsync(other));
            Wait(files.SaveAsync(user));
            host.ViewModel.CreateSound(2);
            host.Messages.Answer = answer;

            SoundFileOutcome outcome = Wait(files.OpenAsync(other));

            Assert.AreEqual(1, host.Messages.Confirmations);
            Assert.AreEqual(answer < 0 ? (OutcomeKind.Refused, RefusalKind.Declined) : (OutcomeKind.Done, (RefusalKind?)null), (outcome.Kind, outcome.Refusal));
            Assert.AreEqual((Path.Combine(folder, open), count), (host.ViewModel.CurrentArchive, host.ViewModel.Sounds.Count));
            Assert.AreEqual(isLost ? 1 : 2, WadSounds.ReadFromFile(user).SoundInfos.Count);
        });

    [TestMethod]
    [Timeout(60000)]
    public void AnotherCatalogThatOpensMeanwhile_IsNotSaved()
        => Run(static (host, folder) =>
        {
            var files = host.Provider.GetRequiredService<ICatalogFiles>();
            var sfx = host.Provider.GetRequiredService<IMainSfxFiles>();
            var catalog = host.Provider.GetRequiredService<IOpenCatalog>();
            ISoundEdits edits = host.Provider.GetForExtension<ISoundEdits>();
            string file = Path.Combine(folder, "first.xml");

            host.ViewModel.CreateSound(1);
            long revision = catalog.Revision;

            Task group = edits.RunGroupAsync("All", async () =>
            {
                host.ViewModel.New();
                host.ViewModel.CreateSound(9);
                AssertRefused(files.SaveAsync(file), RefusalKind.NothingOpen);
                await Task.CompletedTask;
            });

            Wait(group);
            AssertRefused(files.SaveAsync(file, revision), RefusalKind.Changed, "The catalog has changed since it was read.");
            Assert.AreEqual(RefusalKind.Changed, Wait(sfx.BuildAsync(Path.Combine(folder, "MAIN.SFX"), "TR3", folder, revision)).Refusal);
            Assert.AreEqual(0, Directory.GetFiles(folder, "*.xml").Length + Directory.GetFiles(folder, "*.SFX").Length);
        });

    [TestMethod]
    [Timeout(60000)]
    public void TheReferenceProjectIsLoadedByItsPath_AndUnloaded()
        => Run(static (host, folder) =>
        {
            var samples = host.Provider.GetRequiredService<ISampleFiles>();
            string project = Path.Combine(folder, "level.prj2");
            Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);

            level.Settings.WadSoundPaths.Clear();
            level.Settings.WadSoundPaths.Add(new WadSoundPath(folder));
            Prj2Writer.SaveToPrj2(project, level);
            File.WriteAllText(Path.Combine(folder, "door.wav"), "wave");
            host.Dialogs.Strict = host.Messages.Strict = true;

            Assert.AreEqual(OutcomeKind.Unchanged, Wait(samples.UnloadReferenceAsync()).Kind);
            Assert.AreEqual(OutcomeKind.Done, Wait(samples.LoadReferenceAsync(project)).Kind);
            Assert.AreEqual(project, host.Settings.Current.ReferenceProject, "It is there at the next start.");

            SampleSearch search = Wait(samples.FindAsync(["door.wav"]))!;
            Assert.AreEqual((project, folder, Path.Combine(folder, "door.wav")), (search.ReferenceProject, search.Folders.Single(), search.Files["door.wav"]));

            AssertRefused(samples.LoadReferenceAsync(Path.Combine(folder, "gone.prj2")), RefusalKind.Failed);
            AssertRefused(samples.LoadReferenceAsync(Path.Combine(folder, "door.wav")), RefusalKind.Failed);
            Assert.AreEqual(project, Wait(samples.FindAsync([]))!.ReferenceProject);
            Assert.ThrowsException<ArgumentException>(() => { samples.LoadReferenceAsync("level.prj2"); });

            Assert.AreEqual(OutcomeKind.Done, Wait(samples.UnloadReferenceAsync()).Kind);
            Assert.IsNull(Wait(samples.FindAsync(["door.wav"])));
        });

    [TestMethod]
    [Timeout(60000)]
    public void MainSfxIsTheFileThatTheCommandBuilds_AndItUnpacks()
        => Run(static (host, folder) =>
        {
            var sfx = host.Provider.GetRequiredService<IMainSfxFiles>();
            string samples = Path.Combine(folder, "samples"), byHand = Path.Combine(folder, "hand.sfx"), byExtension = Path.Combine(folder, "extension.sfx"), unpacked = Path.Combine(folder, "unpacked");

            Directory.CreateDirectory(samples);
            File.WriteAllBytes(Path.Combine(samples, "door.wav"), TestWaves.Create(22050, 1, -1, 300));

            Assert.AreEqual((RefusalKind.NotPossible, "The catalog has no sounds."), Describe(Wait(sfx.BuildAsync(byExtension, "TR3", samples))));

            SoundInfoViewModel sound = host.ViewModel.CreateSound(1);
            (sound.Indexed, host.ViewModel.CreateSound(2).Indexed) = (true, false);
            sound.Samples.Add(new SampleViewModel("door.wav"));
            sound.Samples.Add(new SampleViewModel("gone.wav"));

            (host.Dialogs.FolderPath, host.Dialogs.SavePath) = (samples, byHand);
            Assert.AreEqual(CommandEnd.Done, host.ViewModel.BuildTr3());
            host.Dialogs.Strict = host.Messages.Strict = true;

            MainSfxOutcome built = Wait(sfx.BuildAsync(byExtension, "TR3", samples));

            Assert.AreEqual((OutcomeKind.Done, 1, 2, "gone.wav"), (built.Kind, built.SoundCount, built.SampleCount, built.SilentSamples.Single()), built.Reason);
            CollectionAssert.AreEqual(File.ReadAllBytes(byHand), File.ReadAllBytes(byExtension));

            MainSfxOutcome read = Wait(sfx.UnpackAsync(byExtension, unpacked));
            Assert.AreEqual((OutcomeKind.Done, 1, 2), (read.Kind, read.SoundCount, read.SampleCount), read.Reason);
            Assert.AreEqual(2, Directory.GetFiles(unpacked).Length);

            // With another sound included, the file does not belong to the catalog.
            host.ViewModel.FindSound(2).Indexed = true;
            host.ViewModel.FindSound(2).Samples.Add(new SampleViewModel("more.wav"));
            File.Delete(Path.Combine(unpacked, "door.wav"));
            Assert.AreEqual(RefusalKind.Failed, Wait(sfx.UnpackAsync(byExtension, unpacked)).Refusal);
            Assert.IsFalse(File.Exists(Path.Combine(unpacked, "door.wav")));

            Assert.AreEqual((RefusalKind.NotPossible, "The folder of the samples does not exist."), Describe(Wait(sfx.BuildAsync(byExtension, "TR3", Path.Combine(folder, "none")))));
            Assert.AreEqual(RefusalKind.Failed, Wait(sfx.BuildAsync(Path.Combine(folder, "none", "MAIN.SFX"), "TR3", samples)).Refusal);
            CollectionAssert.AreEqual(File.ReadAllBytes(byHand), File.ReadAllBytes(byExtension));
            Assert.ThrowsException<ArgumentException>(() => { sfx.BuildAsync(byExtension, "TR4", samples); });
            Assert.ThrowsException<ArgumentException>(() => { sfx.UnpackAsync("MAIN.SFX", samples); });

            static (RefusalKind?, string?) Describe(MainSfxOutcome outcome)
                => (outcome.Refusal, outcome.Reason);
        });

    [TestMethod]
    [Timeout(60000)]
    public void MainSfxDoesNotReplaceTheFileOfTheCatalog()
        => Run(static (host, folder) =>
        {
            string file = Path.Combine(folder, "sounds.xml");

            host.ViewModel.CreateSound(1).Indexed = true;
            Assert.AreEqual(OutcomeKind.Done, Wait(host.Provider.GetRequiredService<ICatalogFiles>().SaveAsync(file)).Kind);

            byte[] saved = File.ReadAllBytes(file);

            foreach (string spelling in new[] { file, Path.Combine(folder, "none", "..", "SOUNDS.xml") })
            {
                MainSfxOutcome outcome = Wait(host.Provider.GetRequiredService<IMainSfxFiles>().BuildAsync(spelling, "TR3", folder));

                Assert.AreEqual((OutcomeKind.Refused, RefusalKind.NotPossible, "This is the file of the open catalog."), (outcome.Kind, outcome.Refusal, outcome.Reason));
                CollectionAssert.AreEqual(saved, File.ReadAllBytes(file));
            }
        });

    private static void Run(Action<SoundToolTestHost, string> body)
        => StaUiThread.Run(() =>
        {
            CatalogSetup.EnsureLoaded();
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());

            using var folder = new ExtensionFolder();
            using var host = new SoundToolTestHost();

            body(host, Path.GetFullPath(folder.Path));
        });

    private static void AssertRefused(Task<SoundFileOutcome> call, RefusalKind kind, string? reason = null)
    {
        SoundFileOutcome outcome = Wait(call);

        Assert.AreEqual((OutcomeKind.Refused, kind), (outcome.Kind, outcome.Refusal), outcome.Reason);
        Assert.IsFalse(string.IsNullOrWhiteSpace(outcome.Reason));

        if (reason is not null)
            Assert.AreEqual(reason, outcome.Reason);
    }

    private static T Wait<T>(Task<T> task)
    {
        Wait((Task)task);

        return task.GetAwaiter().GetResult();
    }

    // Keeps the UI thread at work, as the program does.
    private static void Wait(Task task)
    {
        while (!task.IsCompleted)
        {
            Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);
            Thread.Sleep(1);
        }

        task.GetAwaiter().GetResult();
    }
}
