#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SoundTool.ExtensionHosting;
using SoundTool.Extensions;
using SoundTool.Settings;
using SoundTool.ViewModels;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using TestSupport;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Utils;

namespace SoundTool.Tests;

/// <summary>
/// The sample files that an extension finds through the reference project: the ones that SoundTool plays.
/// </summary>
[TestClass]
[DoNotParallelize]
public class SampleFilesTests
{
    private const string MissingSamples = """
        using SoundTool.Extensions;
        using System.IO;
        using System.Linq;

        public sealed class Entry(IOpenCatalog catalog, ISampleFiles samples, IExtensionMessages messages) : IExtension
        {
            public void Register(IExtensionRegistration registration)
                => registration.Add(new ExtensionCommand("Check", "Check samples", async run =>
                {
                    SampleSearch? search = await samples.FindAsync(catalog.Read().Sounds.SelectMany(sound => sound.Samples), run.CancellationToken);

                    messages.Show(search is null
                        ? "no reference"
                        : string.Join(", ", search.Files.OrderBy(file => file.Key).Select(file => file.Key + " " + (file.Value is null ? "missing" : new FileInfo(file.Value).Length))));
                }));
        }
        """;

    [TestMethod]
    [Timeout(60000)]
    public void TheFileIsTheOneThatSoundToolPlays_WhenSeveralFoldersHaveTheName()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using SoundToolTestHost host = Create(folder);
            var files = host.Provider.GetRequiredService<ISampleFiles>();
            string[] both = [Write(folder, "First/Sub/both.wav"), Write(folder, "First/both.wav"), Write(folder, "Second/both.wav")];
            string second = Write(folder, "Second/second.wav");

            host.ViewModel.LoadReference(Save(folder, "level.prj2", "First", "Gone", "Second"));

            SampleSearch search = Wait(files.FindAsync(["both.wav", "second.wav", "none.wav", "", "both.wav"]))!;

            Assert.AreEqual(folder.Combine("level.prj2"), search.ReferenceProject);
            CollectionAssert.AreEqual(new[] { folder.Combine("First/Sub"), folder.Combine("First"), folder.Combine("Second") }, search.Folders.ToArray(), "A folder that does not exist is left out.");
            Assert.AreEqual(4, search.Files.Count);
            Assert.AreEqual((both[0], second, null, null), (search.Files["both.wav"], search.Files["second.wav"], search.Files["none.wav"], search.Files[""]));

            SoundInfoViewModel sound = host.ViewModel.CreateSound(1, "ONE");

            sound.Samples.Add(new SampleViewModel("both.wav"));
            host.ViewModel.SelectedSound = null;
            host.ViewModel.SelectedSound = sound;
            Assert.AreEqual(search.Files["both.wav"], Path.GetFullPath(sound.Samples[0].ResolvedPath), "The list of the window tells the same file.");

            File.Delete(both[0]);
            Assert.AreEqual(both[1], Wait(files.FindAsync(["both.wav"]))!.Files["both.wav"], "Nothing is kept from an earlier search.");
            Assert.AreEqual(3, Wait(files.FindAsync([]))!.Folders.Count);
        });

    [TestMethod]
    [Timeout(60000)]
    public void WithoutAReferenceNothingIsCalledMissing_AndANoticeTellsWhenItChanges()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            using SoundToolTestHost host = Create(folder);
            var files = host.Provider.GetRequiredService<ISampleFiles>();
            string file = Write(folder, "First/one.wav");
            string level = Save(folder, "level.prj2", "First");
            string empty = Save(folder, "empty.prj2", "Gone");
            int notices = 0;
            string? reference = null;

            files.ReferenceChanged += notice =>
            {
                notices++;
                reference = notice.ReferenceProject;

                return Task.CompletedTask;
            };

            Assert.IsNull(Wait(files.FindAsync(["one.wav"])));

            host.ViewModel.LoadReference(level);
            Settle();
            Assert.AreEqual((1, file), (notices, Wait(files.FindAsync(["one.wav"]))!.Files["one.wav"]));
            Assert.AreEqual(level, reference);

            host.ViewModel.CreateSound(1, "ONE");
            host.ViewModel.New();
            Settle();
            Assert.AreEqual(1, notices, "The catalog is something else.");

            host.ViewModel.LoadReference(empty);
            Settle();

            SampleSearch search = Wait(files.FindAsync(["one.wav"]))!;

            Assert.AreEqual((2, 0, null), (notices, search.Folders.Count, search.Files["one.wav"]));

            host.ViewModel.UnloadReference();
            Settle();
            Assert.AreEqual((3, null), (notices, reference));
            Assert.IsNull(Wait(files.FindAsync(["one.wav"])));
        });

    [TestMethod]
    [Timeout(60000)]
    public void ASearchIsForTheProjectThatItNames_WhenAnotherIsChosenMeanwhile_AndCanBeCanceled()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            using SoundToolTestHost host = Create(folder);
            var files = host.Provider.GetRequiredService<ISampleFiles>();
            string[] first = [.. Enumerable.Range(0, 20).Select(index => Write(folder, $"First/{index}.wav"))];
            string other = Save(folder, "other.prj2", "Second");
            var names = new List<string>(first.Select(static file => Path.GetFileName(file)));

            Write(folder, "Second/0.wav");
            host.ViewModel.LoadReference(Save(folder, "level.prj2", "First"));

            Task<SampleSearch?> running = files.FindAsync(names);

            names.Clear();
            host.ViewModel.LoadReference(other);

            SampleSearch search = Wait(running)!;

            Assert.AreEqual(folder.Combine("level.prj2"), search.ReferenceProject);
            CollectionAssert.AreEquivalent(first, search.Files.Values.ToArray());
            Assert.AreEqual(folder.Combine("Second/0.wav"), Wait(Task.Run(() => files.FindAsync(["0.wav"])))!.Files["0.wav"], "Another thread can ask too.");

            using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

            // Names enough to outlast the time.
            running = files.FindAsync(Enumerable.Range(0, 1_000_000).Select(static index => index + ".none"), cancellation.Token);
            _ = Assert.ThrowsException<OperationCanceledException>(() => Wait(running));
            Assert.IsTrue(running.IsCanceled);
            _ = Assert.ThrowsException<ArgumentException>(() => Wait(files.FindAsync([null!])));
        });

    [TestMethod]
    [Timeout(60000)]
    public void ACommandChecksTheSamplesOfTheWholeCatalog()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            using SoundToolTestHost host = Create(folder, folder.AddFor(["SoundTool"], "Samples", "SoundTool", MissingSamples, typeof(ISampleFiles).Assembly.Location));
            var shown = new List<string>();

            host.Provider.GetRequiredService<SoundToolExtensionMessages>().Shown += (text, _) => shown.Add(text);
            Write(folder, "First/one.wav");
            host.ViewModel.CreateSound(1, "ONE").Samples.Add(new SampleViewModel("one.wav"));
            host.ViewModel.CreateSound(2, "TWO").Samples.Add(new SampleViewModel("two.wav"));

            Assert.AreEqual("Samples: no reference", Run());
            host.ViewModel.LoadReference(Save(folder, "level.prj2", "First"));
            Assert.AreEqual("Samples: one.wav 4, two.wav missing", Run());

            string Run()
            {
                shown.Clear();
                host.Host.Start(host.Host.Catalog.Descriptors.Select(static descriptor => descriptor.Id).Single(static id => id.EndsWith(".Check", StringComparison.Ordinal)));

                while (shown.Count == 0)
                    Settle();

                return shown.Single();
            }
        });

    private static string Write(ExtensionFolder folder, string name)
    {
        string file = folder.Combine(name);

        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, "text");

        return file;
    }

    private static string Save(ExtensionFolder folder, string name, params string[] soundFolders)
    {
        string file = folder.Combine(name);
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);

        level.Settings.WadSoundPaths.Clear();
        level.Settings.WadSoundPaths.AddRange(soundFolders.Select(sounds => new WadSoundPath(folder.Combine(sounds))));
        Prj2Writer.SaveToPrj2(file, level);

        return file;
    }

    // Keeps the UI thread at work, as the program does.
    private static T Wait<T>(Task<T> task)
    {
        while (!task.IsCompleted)
        {
            Settle();
            Thread.Sleep(1);
        }

        return task.GetAwaiter().GetResult();
    }

    private static void Settle()
        => Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);

    private static SoundToolTestHost Create(ExtensionFolder folder, params string[] turnedOn)
    {
        var host = new SoundToolTestHost(new SoundToolSettings { ExtensionsTurnedOn = turnedOn }, configure: services => services.AddSingleton(
            new ExtensionEnvironment(SuiteUserData.SoundTool, "SoundTool", folder.Path, Path.Combine(folder.Path, "Data"), static () => "en") { ProgramLibrary = typeof(IOpenCatalog).Assembly }));
        var extensions = host.Provider.GetRequiredService<ExtensionHost>();

        extensions.Find();
        extensions.StartAsync().GetAwaiter().GetResult();
        Assert.AreEqual(0, extensions.Failures.Count, extensions.Failures.FirstOrDefault()?.Reason);

        return host;
    }
}

/// <summary>Paths in the folder of a test.</summary>
file static class ExtensionFolderPaths
{
    public static string Combine(this ExtensionFolder folder, string name)
        => Path.GetFullPath(Path.Combine(folder.Path, name));
}
