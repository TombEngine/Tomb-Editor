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
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using TestSupport;
using TombLib.Extensions.Hosting;
using TombLib.Utils;
using TombLib.Wad;

namespace SoundTool.Tests;

/// <summary>
/// What extensions do with the open catalog of SoundTool: they read it, hear of its changes, and learn what is selected in the list.
/// </summary>
[TestClass]
[DoNotParallelize]
public class SoundToolCatalogExtensionTests
{
    private const string Entry = """
        using SoundTool.Extensions;
        using System.Linq;

        public sealed class Entry(IOpenCatalog catalog, ISoundSelection selection, IExtensionMessages messages) : IExtension
        {
            public void Register(IExtensionRegistration registration)
            {
                {{code}}
            }
        }
        """;

    [TestMethod]
    [Timeout(60000)]
    public void AnExtensionReadsTheCatalogWithWhatIsNotSaved_AndItsCopyStaysAsItWas()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using SoundToolTestHost host = Create(folder);
            var catalog = host.Provider.GetRequiredService<IOpenCatalog>();

            Assert.AreEqual(0, catalog.Read().Sounds.Count);

            host.ViewModel.CreateSound(7, "SEVEN");
            host.ViewModel.CreateSound(2, "TWO");

            SoundInfoViewModel sound = host.ViewModel.FindSound(2);

            (sound.Volume, sound.PitchFactor, sound.RangeInSectors, sound.Chance) = (60, -20, 30, 40);
            (sound.RandomizeVolume, sound.DisablePanning, sound.Indexed, sound.LoopBehaviour) = (true, true, true, WadSoundLoopBehaviour.Looped);
            sound.Samples.Add(new SampleViewModel("two.wav"));

            SoundCatalog read = catalog.Read();

            Assert.AreEqual("2, 7", string.Join(", ", read.Sounds.Select(static sound => sound.Id)), "In the order of the list.");
            Assert.AreEqual((true, null, catalog.Revision), (read.HasUnsavedChanges, read.FileName, read.Revision));

            CatalogSound two = read.Sounds[0];

            Assert.AreEqual(("TWO", 60, -20, 30, 40), (two.Name, two.Volume, two.Pitch, two.Range, two.Chance));
            Assert.AreEqual((true, false, true, false, true, SoundLoop.Looped, "two.wav"), (two.RandomVolume, two.RandomPitch, two.DisablePanning, two.Global, two.Indexed, two.Loop, two.Samples.Single()));

            sound.Samples[0].FileName = "other.wav";
            sound.Volume = 1;
            Assert.AreEqual((60, "two.wav"), (two.Volume, two.Samples.Single()));
            Assert.AreNotEqual(read.Revision, catalog.Revision);

            string file = Path.Combine(folder.Path, "sounds.xml");
            long revision = catalog.Revision;

            host.Dialogs.SavePath = file;
            host.ViewModel.SaveAs();
            read = catalog.Read();
            Assert.AreEqual((false, file, revision), (read.HasUnsavedChanges, read.FileName, read.Revision), "Saving changes no sound.");
        });

    [TestMethod]
    [Timeout(60000)]
    public void TheNoticesTellWhatHappened_AndAnExtensionThatFailsDoesNotStopTheOthers()
        => StaUiThread.Run(static () =>
        {
            const string Follow = """
                catalog.Opened += () => messages.Show("Opened " + catalog.Read().Sounds.Count);
                catalog.Changed += () => messages.Show("Changed " + catalog.Read().Sounds.Count);
                catalog.Saved += () => messages.Show("Saved " + catalog.Read().HasUnsavedChanges);
                """;

            using var folder = new ExtensionFolder();
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            using SoundToolTestHost host = Create(folder, Add(folder, "Faulty", "catalog.Changed += () => throw new InvalidOperationException(\"No luck.\");"), Add(folder, "Follower", Follow));
            List<string> shown = Listen(host);

            host.ViewModel.CreateSound(1, "ONE");
            host.ViewModel.CreateSound(2, "TWO");
            Assert.AreEqual(0, shown.Count, "They are told in a turn of their own.");
            Settle();
            Assert.AreEqual("The extension Faulty.SoundTool failed: No luck.\nFollower: Changed 2", string.Join("\n", shown), "Several changes in a row are one notice.");

            shown.Clear();
            host.Dialogs.SavePath = Path.Combine(folder.Path, "sounds.xml");
            host.ViewModel.SaveAs();
            Settle();
            host.ViewModel.New();
            Settle();
            host.ViewModel.Open(host.Dialogs.SavePath);
            Settle();
            Assert.AreEqual("Follower: Saved False\nFollower: Opened 0\nFollower: Opened 2", string.Join("\n", shown), "What is opened has not changed.");

            shown.Clear();
            host.Host.Start("edit.undo");
            host.ViewModel.SelectSound(2);
            Settle();
            Assert.AreEqual(0, shown.Count, "Nothing was undone, and a selection is no change.");
        });

    [TestMethod]
    [Timeout(60000)]
    public void ACommandInTheMenuOfTheListKnowsTheSelectedSounds_ButNotTheOnesThatTheSearchHides()
        => StaUiThread.Run(static () =>
        {
            const string Code = """
                selection.Changed += () => messages.Show("Selected " + string.Join(", ", selection.Get()));
                registration.Add(new ExtensionCommand("Name", "Tell the names", _ => { messages.Show("Names " + string.Join(", ", selection.Get())); return Task.CompletedTask; }) { ContextMenus = [SoundMenus.Sound] });
                """;

            using var folder = new ExtensionFolder();
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            using SoundToolTestHost host = Create(folder, Add(folder, "Names", Code));
            MainWindow window = host.Provider.GetRequiredService<MainWindow>();
            List<string> shown = Listen(host);

            Fill(host);
            window.Show();

            try
            {
                Settle();
                shown.Clear();
                window.SoundList.SelectedItems.Clear();
                window.SoundList.SelectedItems.Add(host.ViewModel.FindSound(3));
                window.SoundList.SelectedItems.Add(host.ViewModel.FindSound(1));
                Settle();
                Assert.AreEqual("Names: Selected 3, 1", string.Join("\n", shown), "Several changes in a row are one notice, and the sound that the window shows is the first one.");

                MenuItem item = window.SoundList.ContextMenu!.Items.OfType<MenuItem>().Last();

                Assert.AreEqual("Tell the names", item.Header);
                Assert.IsTrue(window.SoundList.ContextMenu.Items[^2] is Separator);

                shown.Clear();
                host.ViewModel.SearchText = "ONE";
                item.Command.Execute(null);
                Settle();
                Assert.AreEqual("Names: Names 1\nNames: Selected 1", string.Join("\n", shown));

                shown.Clear();
                host.ViewModel.SearchText = "";
                Settle();
                Assert.AreEqual("Names: Selected 3, 1", string.Join("\n", shown));

                shown.Clear();
                host.ViewModel.New();
                Settle();
                Assert.AreEqual("Names: Selected ", string.Join("\n", shown));
            }
            finally
            {
                host.Messages.Answer = 1;
                window.Close();
            }
        });

    private static string Add(ExtensionFolder folder, string name, string code)
        => folder.AddFor(["SoundTool"], name, "SoundTool", Entry.Replace("{{code}}", code), typeof(IOpenCatalog).Assembly.Location);

    private static void Fill(SoundToolTestHost host)
    {
        host.ViewModel.CreateSound(1, "ONE");
        host.ViewModel.CreateSound(2, "TWO");
        host.ViewModel.CreateSound(3, "THREE");
        host.ViewModel.CreateSound(4, "FOUR");
    }

    private static List<string> Listen(SoundToolTestHost host)
    {
        var shown = new List<string>();

        host.Provider.GetRequiredService<SoundToolExtensionMessages>().Shown += (text, _) => shown.Add(text);

        return shown;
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
