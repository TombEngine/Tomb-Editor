#nullable enable

using DarkUI.WPF.CustomControls;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Undo;
using SoundTool.ExtensionHosting;
using SoundTool.Extensions;
using SoundTool.Settings;
using SoundTool.ViewModels;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using TestSupport;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Wpf.Extensions;

namespace SoundTool.Tests;

/// <summary>
/// What extensions do with the open catalog of SoundTool: they read it, hear of its changes, change its sounds as one undo step, and learn what is selected in the list.
/// </summary>
[TestClass]
[DoNotParallelize]
public class SoundToolCatalogExtensionTests
{
    private const string Entry = """
        using SoundTool.Extensions;
        using System.Linq;

        public sealed class Entry(IOpenCatalog catalog, ISoundEdits edits, ISoundSelection selection, IExtensionMessages messages, IProgram program) : IExtension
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
    public void ANewSoundOfAnExtensionIsTheOneThatTheUserGets()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using SoundToolTestHost host = Create(folder);

            host.ViewModel.CreateSound(1);

            Assert.AreEqual(OutcomeKind.Done, Apply(host, new AddSound(new CatalogSound(2))).Kind);
            Assert.AreEqual(host.ViewModel.FindSound(1).ToState() with { Id = 2 }, host.ViewModel.FindSound(2).ToState());
        });

    [TestMethod]
    [Timeout(60000)]
    public void TheNoticesTellWhatHappened_AndAnExtensionThatFailsDoesNotStopTheOthers()
        => StaUiThread.Run(static () =>
        {
            const string Follow = """
                catalog.Opened += async _ => messages.Show("Opened " + (await catalog.ReadAsync()).Sounds.Count);
                catalog.Changed += async _ => messages.Show("Changed " + (await catalog.ReadAsync()).Sounds.Count);
                catalog.Saved += async _ => messages.Show("Saved " + (await catalog.ReadAsync()).HasUnsavedChanges);
                """;

            using var folder = new ExtensionFolder();
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            using SoundToolTestHost host = Create(folder, Add(folder, "Faulty", "catalog.Changed += _ => throw new InvalidOperationException(\"No luck.\");"), Add(folder, "Follower", Follow));
            List<string> shown = Listen(host);

            host.ViewModel.CreateSound(1, "ONE");
            host.ViewModel.CreateSound(2, "TWO");
            Assert.AreEqual(0, shown.Count, "They are told in a turn of their own.");
            Settle();
            Assert.AreEqual("The extension Faulty failed: No luck.\nFollower: Changed 2", string.Join("\n", shown), "Several changes in a row are one notice.");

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

    // An extension that keeps a rule edits the catalog when it changes, and must not answer itself.
    [TestMethod]
    [Timeout(60000)]
    public void ANoticeTellsAnExtensionThatTheChangeIsItsOwn_ButNoOtherOne()
        => StaUiThread.Run(static () =>
        {
            const string Follow = "catalog.Changed += async notice => messages.Show(notice.IsOwn + \" \" + (notice.Revision == catalog.Revision));";
            const string Editor = Follow + """

                registration.Add(new ExtensionCommand("Add", "Add", async run =>
                {
                    long revision = catalog.Revision;
                    int id = (await catalog.ReadAsync()).Sounds.Count + 1;

                    await edits.ApplyAsync(new SoundEdit("Add", [new AddSound(new CatalogSound(id))]) { ExpectedRevision = revision });
                }));
                """;

            using var folder = new ExtensionFolder();
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            using SoundToolTestHost host = Create(folder, Add(folder, "Editor", Editor), Add(folder, "Follower", Follow));
            List<string> shown = Listen(host);

            RunAdd();
            AssertShown("Editor: True True\nFollower: False True");

            RunAdd();
            host.ViewModel.CreateSound(9);
            AssertShown("Editor: False True\nFollower: False True");

            host.Host.Start("edit.undo");
            AssertShown("Editor: False True\nFollower: False True");

            void RunAdd()
                => Assert.AreEqual(CommandRunOutcome.Completed, host.Host.RunAsync(new CommandRunRequest("extension.test.editor.add")).GetAwaiter().GetResult().Outcome);

            void AssertShown(string expected)
            {
                Settle();
                Assert.AreEqual(expected, string.Join("\n", shown));
                shown.Clear();
            }
        });

    // Nothing sets the context of the UI thread here, as in a program whose message loop has not begun when the extensions start.
    [TestMethod]
    [Timeout(60000)]
    public void AnExtensionGoesOnInTheThreadOfTheWindow_AndTheWindowWaitsForItsWorker()
        => StaUiThread.Run(static () =>
        {
            const string Worker = """
                Task worker = null;
                int started = Environment.CurrentManagedThreadId;

                StartAsync();
                program.Ready += _ => { worker = Task.Run(WorkAsync); return Task.CompletedTask; };
                program.Ending += async _ => { await worker; messages.Show("ended " + (started == Environment.CurrentManagedThreadId)); };

                async void StartAsync()
                {
                    await Task.Delay(1);
                    messages.Show("started " + (started == Environment.CurrentManagedThreadId));
                }

                async Task WorkAsync()
                {
                    try
                    {
                        await Task.Delay(Timeout.Infinite, program.CancellationToken);
                    }
                    catch (OperationCanceledException)
                    {
                        // The program still answers.
                        messages.Show("read " + (await catalog.ReadAsync()).Sounds.Count);
                    }
                }
                """;

            SynchronizationContext.SetSynchronizationContext(null);
            using var folder = new ExtensionFolder();
            string id = Add(folder, "Worker", Worker);
            using SoundToolTestHost host = Build(folder, id);
            List<string> shown = Listen(host);
            ExtensionStartup startup = ActivatorUtilities.CreateInstance<ExtensionStartup>(host.Provider);

            startup.Start([]);
            Assert.IsNull(SynchronizationContext.Current);
            WaitUntil(() => shown.Count > 0);

            MainWindow window = host.Provider.GetRequiredService<MainWindow>();
            startup.Follow(window);
            window.Show();
            WaitUntil(() => host.Provider.GetRequiredService<ExtensionProgram>().IsReady);

            bool isIdle = false;

            _ = Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => isIdle = true);
            window.Close();

            Assert.IsFalse(isIdle, "What the program does with the shown window in an idle moment would find it closed.");
            Assert.AreEqual("Worker: started True\nWorker: read 0\nWorker: ended True", string.Join("\n", shown));
        });

    // The handler of a shown window, a click on a menu and a click that closes the window all have a lower priority than the wait at the end lets through.
    [TestMethod]
    [Timeout(60000)]
    [DataRow(false, DispatcherPriority.Normal)]
    [DataRow(false, DispatcherPriority.Input)]
    [DataRow(true, DispatcherPriority.Normal)]
    [DataRow(true, DispatcherPriority.Input)]
    public void WhatAnExtensionStartedInTheUiThread_EndsWithTheProgram(bool isCommand, DispatcherPriority closing)
        => StaUiThread.Run(() =>
        {
            const string Work = """
                async Task WorkAsync(CancellationToken token)
                {
                    try
                    {
                        await Task.Delay(Timeout.Infinite, token);
                    }
                    catch (OperationCanceledException)
                    {
                        messages.Show("saved");
                    }
                }
                """;

            string start = isCommand
                ? "registration.Add(new ExtensionCommand(\"Watch\", \"Watch\", run => work = WorkAsync(run.CancellationToken)));"
                : "program.Ready += _ => { work = WorkAsync(program.CancellationToken); return Task.CompletedTask; };";

            SynchronizationContext.SetSynchronizationContext(null);
            using var folder = new ExtensionFolder();
            string id = Add(folder, "Worker", $"Task work = Task.CompletedTask;\nprogram.Ending += async _ => {{ await work; await Task.Delay(1); messages.Show(\"ended\"); }};\n{start}\n{Work}");
            using SoundToolTestHost host = Build(folder, id);
            List<string> shown = Listen(host);
            ExtensionStartup startup = ActivatorUtilities.CreateInstance<ExtensionStartup>(host.Provider);

            startup.Start([]);

            MainWindow window = host.Provider.GetRequiredService<MainWindow>();
            startup.Follow(window);
            window.Show();
            WaitUntil(() => host.Provider.GetRequiredService<ExtensionProgram>().IsReady);
            Settle();

            if (isCommand)
            {
                var item = (MenuItem)window.ExtensionsMenuItem.Items[0];

                ((IInvokeProvider)new MenuItemAutomationPeer(item)).Invoke();
                Settle();
            }

            Dispatcher.CurrentDispatcher.Invoke(window.Close, closing);

            Assert.AreEqual("Worker: saved\nWorker: ended", string.Join("\n", shown));
        });

    [TestMethod]
    [Timeout(60000)]
    public void AnEditIsOneStepAndGivesTheFileThatTheSameWorkByHandGives()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using SoundToolTestHost byHand = Create(folder);
            using SoundToolTestHost host = Create(folder);

            Fill(byHand);
            Fill(host);

            string before = Save(host, folder, "before.xml");
            var history = host.Provider.GetRequiredService<UndoHistory>();
            int steps = history.UndoDescriptions.Count;
            CatalogSound three = host.Provider.GetRequiredService<IOpenCatalog>().Read().Sounds.Single(static sound => sound.Id == 3);

            host.ViewModel.SelectSound(1);

            SoundEditOutcome outcome = Apply(
                host,
                new ChangeSoundId(1, 2),
                new ChangeSoundId(2, 1),
                new SetSound(three with { Volume = 25, Samples = ["a.wav", "b.wav"] }),
                new ChangeSoundId(3, 30),
                new DeleteSound(4),
                new AddSound(new CatalogSound(4) { Name = "NEW" }));

            Assert.AreEqual((OutcomeKind.Done, null), (outcome.Kind, outcome.Reason));
            Assert.AreEqual(host.Provider.GetRequiredService<IOpenCatalog>().Revision, outcome.Revision);
            Assert.AreEqual(steps + 1, history.UndoDescriptions.Count);
            Assert.AreEqual("Rework", history.NextUndoDescription);
            Assert.AreEqual("ONE", host.ViewModel.SelectedSound?.Name, "The selection stays on its sound.");

            byHand.ViewModel.AssignId(1, 100);
            byHand.ViewModel.AssignId(2, 1);
            byHand.ViewModel.AssignId(100, 2);
            byHand.ViewModel.FindSound(3).Volume = 25;
            byHand.ViewModel.Edit(() =>
            {
                byHand.ViewModel.FindSound(3).Samples.Clear();
                byHand.ViewModel.FindSound(3).Samples.Add(new SampleViewModel("a.wav"));
                byHand.ViewModel.FindSound(3).Samples.Add(new SampleViewModel("b.wav"));
            });
            byHand.ViewModel.AssignId(3, 30);
            byHand.ViewModel.SelectedSounds = [byHand.ViewModel.FindSound(4)];
            byHand.ViewModel.SelectSound(4);
            byHand.ViewModel.DeleteSounds();
            byHand.ViewModel.CreateSound(4, "NEW");

            string after = Save(host, folder, "after.xml");
            Assert.AreEqual(Save(byHand, folder, "hand.xml"), after);

            host.Host.Start("edit.undo");
            Assert.IsTrue(host.ViewModel.IsDirty);
            Assert.AreEqual(before, Save(host, folder, "undone.xml"));
            Assert.AreEqual("ONE", host.ViewModel.SelectedSound?.Name);

            host.Host.Start("edit.redo");
            Assert.AreEqual(after, Save(host, folder, "redone.xml"));
        });

    [TestMethod]
    [Timeout(60000)]
    public void AnEditThatIsNotPossible_LeavesTheCatalogAsItIs()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using SoundToolTestHost host = Create(folder);

            Fill(host);

            var history = host.Provider.GetRequiredService<UndoHistory>();
            string before = Save(host, folder, "before.xml");
            int steps = history.UndoDescriptions.Count;
            CatalogSound one = host.Provider.GetRequiredService<IOpenCatalog>().Read().Sounds[0];
            long revision = host.Provider.GetRequiredService<IOpenCatalog>().Revision;

            Refuse("No sound info has the ID 9.", new SetSound(new CatalogSound(9)));
            Refuse("No sound info has the ID 9.", new DeleteSound(9));
            Refuse("No sound info has the ID 9.", new ChangeSoundId(9, 10));
            Refuse("The sound info 1 is named by two changes.", new SetSound(one), new SetSound(one));
            Refuse("The sound info 1 is named by two changes.", new SetSound(one), new DeleteSound(1));
            Refuse("The sound info 1 is named by two changes.", new DeleteSound(1), new ChangeSoundId(1, 9));
            Refuse("The sound info 1 is named by two changes.", new ChangeSoundId(1, 8), new ChangeSoundId(1, 9));
            Refuse("Another sound info would have the ID 2 too.", new ChangeSoundId(1, 2));
            Refuse("Another sound info would have the ID 1 too.", new AddSound(one));
            Refuse("The ID of a sound info cannot be negative.", new AddSound(new CatalogSound(-1)));
            Refuse("The ID of a sound info cannot be negative.", new ChangeSoundId(1, -1));
            Refuse("The volume of a sound info is from 0 to 100.", new SetSound(one with { Volume = 101 }));
            Refuse("The pitch of a sound info is from -100 to 100.", new SetSound(one with { Pitch = -101 }));
            Refuse("The range of a sound info is from 0 to 255 sectors.", new SetSound(one with { Range = 256 }));
            Refuse("The chance of a sound info is from 0 to 100.", new AddSound(new CatalogSound(9) { Chance = -1 }));
            Refuse("There is no such mode of a sound info.", new SetSound(one with { Loop = (SoundLoop)4 }));
            Refuse("A name cannot have line breaks and other control characters.", new SetSound(one with { Name = "A\0B" }));
            Refuse("A name cannot have line breaks and other control characters.", new SetSound(one with { Samples = ["a\uD800.wav"] }));
            Refuse("A sample needs a file name.", new SetSound(one with { Samples = [" "] }));

            SoundEditOutcome failed = Apply(host, new DeleteSound(2), new SetSound(one with { Name = null! }));
            Assert.AreEqual(OutcomeKind.Refused, failed.Kind);
            StringAssert.StartsWith(failed.Reason, "The change failed: ");

            Assert.AreEqual(OutcomeKind.Unchanged, Apply(host, new SetSound(one)).Kind);
            Assert.AreEqual(OutcomeKind.Unchanged, Apply(host).Kind);
            Assert.AreEqual((steps, false, revision), (history.UndoDescriptions.Count, host.ViewModel.IsDirty, host.Provider.GetRequiredService<IOpenCatalog>().Revision));
            Assert.AreEqual(before, Save(host, folder, "after.xml"));

            // The changes before the one that is not possible are fine, and are not made either.
            void Refuse(string reason, params SoundChange[] changes)
            {
                SoundEditOutcome outcome = Apply(host, [new DeleteSound(4), .. changes]);

                Assert.AreEqual((RefusalKind.NotPossible, reason, changes.Length, revision), (outcome.Refusal, outcome.Reason, outcome.RefusedChange, outcome.Revision));
            }
        });

    [TestMethod]
    [Timeout(60000)]
    public void AnOldFileKeepsItsStrangeValues_AndAnEditDoesNotGuessWhichSoundItMeans()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using SoundToolTestHost host = Create(folder);
            var old = new WadSounds();
            string file = Path.Combine(folder.Path, "old.xml");

            old.SoundInfos.AddRange([new WadSoundInfo(1) { Name = "LOUD", Volume = 150 }, new WadSoundInfo(5) { Name = "FIRST" }, new WadSoundInfo(5) { Name = "SECOND" }]);
            WadSounds.SaveToXml(file, old);
            host.ViewModel.Open(file);

            CatalogSound loud = host.Provider.GetRequiredService<IOpenCatalog>().Read().Sounds[0];

            Assert.AreEqual("Several sound infos have the ID 5. Change the ID of one of them first.", Apply(host, new DeleteSound(5)).Reason);
            Assert.AreEqual(OutcomeKind.Refused, Apply(host, new SetSound(loud with { Volume = 151 })).Kind);
            Assert.AreEqual(OutcomeKind.Done, Apply(host, new SetSound(loud with { Name = "STILL_LOUD" }), new ChangeSoundId(1, 6)).Kind);
            Assert.AreEqual("6 STILL_LOUD 150, 5 FIRST 100, 5 SECOND 100", string.Join(", ", host.ViewModel.Sounds.Select(static sound => $"{sound.Id} {sound.Name} {sound.Volume}")));
        });

    [TestMethod]
    [Timeout(60000)]
    public void AnEditThatFailsInTheMiddle_IsTakenBack()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using SoundToolTestHost host = Create(folder);

            Fill(host);

            string before = Save(host, folder, "before.xml");
            var history = host.Provider.GetRequiredService<UndoHistory>();
            int steps = history.UndoDescriptions.Count;

            host.ViewModel.Sounds.CollectionChanged += FailOnce;

            SoundEditOutcome outcome = Apply(host, new DeleteSound(1), new AddSound(new CatalogSound(9)));

            Assert.AreEqual((RefusalKind.Failed, "The change failed: No luck."), (outcome.Refusal, outcome.Reason));
            Assert.AreEqual((steps, false), (history.UndoDescriptions.Count, host.ViewModel.IsDirty));
            Assert.AreEqual(before, Save(host, folder, "after.xml"));

            void FailOnce(object? sender, NotifyCollectionChangedEventArgs e)
            {
                if (e.Action != NotifyCollectionChangedAction.Add)
                    return;

                host.ViewModel.Sounds.CollectionChanged -= FailOnce;

                throw new InvalidOperationException("No luck.");
            }
        });

    [TestMethod]
    [Timeout(60000)]
    public void TheEditsOfOneCommandAreOneStep_UntilTheUserDoesSomethingInBetween()
        => StaUiThread.Run(static () =>
        {
            const string Code = """
                registration.Add(new ExtensionCommand("Quiet", "Make quieter...", async _ =>
                {
                    foreach (int step in new[] { 1, 2, 3 })
                    {
                        SoundCatalog content = await catalog.ReadAsync();
                        SoundEditOutcome outcome = await Task.Run(() => edits.ApplyAsync(new SoundEdit("Step", [.. content.Sounds.Select(sound => new SetSound(sound with { Volume = sound.Volume - 10 }))]) { ExpectedRevision = content.Revision }));

                        messages.Show(outcome.Kind + " " + step);

                        if (step == 2)
                            await Task.Delay(1);
                    }
                }));
                """;

            using var folder = new ExtensionFolder();
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            using SoundToolTestHost host = Create(folder, Add(folder, "Quiet", Code));
            var history = host.Provider.GetRequiredService<UndoHistory>();
            var shown = new List<string>();

            Fill(host);

            int steps = history.UndoDescriptions.Count;

            Run(3);
            Assert.AreEqual((steps + 1, "Make quieter", 70), (history.UndoDescriptions.Count, history.NextUndoDescription, host.ViewModel.FindSound(1).Volume));
            host.Host.Start("edit.undo");
            Assert.AreEqual((steps, 100), (history.UndoDescriptions.Count, host.ViewModel.FindSound(1).Volume));

            host.Provider.GetRequiredService<SoundToolExtensionMessages>().Shown += (text, _) =>
            {
                if (text.EndsWith('2'))
                    host.ViewModel.FindSound(2).Name = "BY_HAND";
            };
            Run(6);
            Assert.AreEqual((steps + 3, "Make quieter"), (history.UndoDescriptions.Count, history.NextUndoDescription), "The step of the user stays between the two of the command.");

            void Run(int count)
            {
                if (shown.Count == 0)
                    shown = Listen(host);

                // The command cannot start again before its run has ended, which is later than its last message.
                Task run = host.Host.RunAsync(new CommandRunRequest("extension.test.quiet.quiet"));

                WaitUntil(() => run.IsCompleted && shown.Count == count);
            }
        });

    [TestMethod]
    [Timeout(60000)]
    public void AGroupIsOneStep_AndTheExtensionUndoesOnlyItsOwnNewestOne()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using SoundToolTestHost host = Create(folder);
            ISoundEdits edits = host.Provider.GetForExtension<ISoundEdits>();
            var history = host.Provider.GetRequiredService<UndoHistory>();

            Fill(host);

            string before = Save(host, folder, "before.xml");
            int steps = history.UndoDescriptions.Count;
            var pause = new TaskCompletionSource();
            var second = new TaskCompletionSource();
            SoundEditOutcome? late = null;

            Task group = edits.RunGroupAsync("Import the list", async () =>
            {
                Assert.AreEqual(OutcomeKind.Done, Apply(host, new DeleteSound(1)).Kind);
                await pause.Task;
                Assert.AreEqual(OutcomeKind.Done, Apply(host, new DeleteSound(2)).Kind);
                await second.Task;
                late = Apply(host, new DeleteSound(3));
            });

            pause.SetResult();
            Assert.AreEqual((steps + 1, new UndoStep("Import the list", true)), (history.UndoDescriptions.Count, Read()[0]));
            Assert.AreEqual(RefusalKind.NotPossible, host.Provider.GetForExtension<ISoundEdits>("Other").UndoOwnAsync().Result.Refusal);
            Assert.AreEqual(OutcomeKind.Done, edits.UndoOwnAsync().Result.Kind);
            Assert.AreEqual(before, Save(host, folder, "after.xml"));

            SoundEditOutcome refused = edits.UndoOwnAsync().Result;

            Assert.AreEqual((RefusalKind.NotPossible, "The newest undo step was not made by this extension."), (refused.Refusal, refused.Reason));
            Assert.AreEqual((steps, false), (history.UndoDescriptions.Count, Read()[0].IsOwn));

            // The same sounds in another file.
            host.ViewModel.Open(Path.Combine(folder.Path, "before.xml"));
            second.SetResult();
            Assert.IsTrue(group.IsCompletedSuccessfully);
            Assert.AreEqual((RefusalKind.NothingOpen, "The catalog that these changes belong to is not open any more."), (late!.Refusal, late.Reason));
            Assert.AreEqual((4, 0), (host.ViewModel.Sounds.Count, Read().Count));

            IReadOnlyList<UndoStep> Read()
                => edits.ReadUndoStepsAsync().Result;
        });

    [TestMethod]
    [Timeout(60000)]
    public void AnEditForAnotherCatalogOrWhileAWindowWaitsIsRefused_AndOneCanBeCancelled()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using SoundToolTestHost host = Create(folder);
            var edits = host.Provider.GetForExtension<ISoundEdits>();
            var catalog = host.Provider.GetRequiredService<IOpenCatalog>();

            Fill(host);
            host.Messages.Answer = 1;

            SoundCatalog closed = catalog.Read();
            string file = Path.Combine(folder.Path, "same.xml");

            Save(host, folder, "same.xml");
            host.ViewModel.Open(file);

            Task<SoundEditOutcome> stale = edits.ApplyAsync(new SoundEdit("Late", [new SetSound(closed.Sounds[0] with { Volume = 1 })]) { ExpectedRevision = closed.Revision });
            Assert.AreEqual((RefusalKind.Changed, "The catalog has changed since it was read."), (stale.Result.Refusal, stale.Result.Reason), "The sounds of a catalog that was closed do not go into the next one.");

            SoundEditOutcome? whileOpen = null;
            var window = new Window { Width = 100.0, Height = 100.0, Left = -10000.0, Top = -10000.0, ShowInTaskbar = false };

            window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
            {
                whileOpen = Apply(host, new DeleteSound(1));
                window.Close();
            });
            window.ShowDialog();
            Assert.AreEqual((RefusalKind.Busy, "Close the window that is open over the main window of SoundTool first."), (whileOpen!.Refusal, whileOpen.Reason));

            Assert.IsTrue(edits.ApplyAsync(new SoundEdit("Never", [new DeleteSound(1)]), new CancellationToken(canceled: true)).IsCanceled);
            Assert.ThrowsException<ArgumentException>(() => { _ = edits.ApplyAsync(new SoundEdit(" ", [])); });
            Assert.IsFalse(host.ViewModel.IsDirty);
        });

    [TestMethod]
    [Timeout(60000)]
    public void ACommandInTheMenuOfTheListKnowsTheSelectedSounds_ButNotTheOnesThatTheSearchHides()
        => StaUiThread.Run(static () =>
        {
            const string Code = """
                selection.Changed += async notice => messages.Show("Selected " + string.Join(", ", notice.Sounds));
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
                Assert.AreEqual("Names: Names \nNames: Selected ", string.Join("\n", shown), "The list shows no selection while the search hides the sound whose values the window shows.");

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

    [TestMethod]
    [Timeout(60000)]
    public void TheSelectedSoundsAreTheOnesThatDeleteTakes_WhileTheSearchHidesSomeOfThem()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using SoundToolTestHost host = Create(folder);
            var selection = host.Provider.GetRequiredService<ISoundSelection>();
            MainWindow window = Show(host);

            try
            {
                window.SoundList.SelectedItems.Clear();
                window.SoundList.SelectedItems.Add(host.ViewModel.FindSound(3));
                window.SoundList.SelectedItems.Add(host.ViewModel.FindSound(1));
                Settle();
                Assert.AreEqual("3, 1", string.Join(", ", selection.Get()));

                host.ViewModel.SearchText = "ONE";
                Settle();
                host.ViewModel.DeleteSounds();
                Assert.AreEqual((0, 0, 4), (window.SoundList.SelectedItems.Count, selection.Get().Count, host.ViewModel.Sounds.Count), "The search hides the sound whose values the window shows.");

                host.ViewModel.SearchText = "THREE";
                Settle();
                Assert.AreEqual("3", string.Join(", ", selection.Get()));
                host.ViewModel.DeleteSounds();
                Assert.AreEqual("1, 2, 4", string.Join(", ", host.ViewModel.Sounds.Select(static sound => sound.Id)));
            }
            finally
            {
                Close(host, window);
            }
        });

    [TestMethod]
    [Timeout(60000)]
    public void AnExtensionSelectsSounds_AsClicksDo()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using SoundToolTestHost host = Create(folder);
            var selection = host.Provider.GetRequiredService<ISoundSelection>();
            MainWindow window = Show(host);

            try
            {
                long revision = host.Provider.GetRequiredService<IOpenCatalog>().Revision;

                selection.Select([3, 1]);
                AssertSelected(3, 1);

                // The sound that stays keeps its place in the selection of the grid, and the other one goes.
                selection.Select([1, 2]);
                AssertSelected(1, 2);
                selection.Select([1]);
                AssertSelected(1);

                host.ViewModel.SearchText = "ONE";
                Settle();
                Assert.ThrowsException<ArgumentException>(() => selection.Select([4, 99]));
                Assert.AreEqual("ONE", host.ViewModel.SearchText);
                AssertSelected(1);

                selection.Select([1, 4]);
                AssertSelected(1, 4);
                Assert.AreEqual(string.Empty, host.ViewModel.SearchText);

                selection.Select([]);
                AssertSelected();
                Assert.AreEqual(revision, host.Provider.GetRequiredService<IOpenCatalog>().Revision);

                selection.Select([2, 4]);
                host.ViewModel.DeleteSounds();
                Assert.AreEqual("1, 3", string.Join(", ", host.ViewModel.Sounds.Select(static sound => sound.Id)));
            }
            finally
            {
                Close(host, window);
            }

            void AssertSelected(params int[] ids)
            {
                Settle();
                CollectionAssert.AreEqual(ids, selection.Get().ToArray(), string.Join(", ", selection.Get()));
                CollectionAssert.AreEquivalent(ids, window.SoundList.SelectedItems.OfType<SoundInfoViewModel>().Select(static sound => sound.Id).ToArray());
                Assert.AreEqual(ids.Length == 0 ? null : ids[0], host.ViewModel.SelectedSound?.Id);
            }
        });

    [TestMethod]
    [DataRow("Quieter", "Typing: Done 25")]
    [DataRow("Rename", "Typing: Done 50")]
    [Timeout(60000)]
    public void ACommandThatIsStartedWhileANumberIsTyped_WorksWithThatNumber(string command, string expected)
        => StaUiThread.Run(() =>
        {
            const string Code = """
                registration.Add(new ExtensionCommand("Quieter", "Quieter", async _ =>
                {
                    SoundCatalog content = await catalog.ReadAsync();
                    var selected = selection.Get();

                    await ShowAsync(await edits.ApplyAsync(new SoundEdit("Halve", [.. content.Sounds.Where(sound => selected.Contains(sound.Id)).Select(sound => new SetSound(sound with { Volume = sound.Volume / 2 }))]) { ExpectedRevision = content.Revision }));
                }));
                registration.Add(new ExtensionCommand("Rename", "Rename", async _ => await ShowAsync(await edits.ApplyAsync(new SoundEdit("Rename", [.. (await catalog.ReadAsync()).Sounds.Select(sound => new SetSound(sound with { Name = sound.Name.ToLowerInvariant() }))])))));

                async Task ShowAsync(SoundEditOutcome outcome)
                    => messages.Show(outcome.Kind + " " + outcome.Reason + (await catalog.ReadAsync()).Sounds[3].Volume);
                """;

            using var folder = new ExtensionFolder();
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            using SoundToolTestHost host = Create(folder, Add(folder, "Typing", Code));
            var history = host.Provider.GetRequiredService<UndoHistory>();
            var catalog = host.Provider.GetRequiredService<IOpenCatalog>();
            List<string> shown = Listen(host);
            MainWindow window = Show(host);

            try
            {
                TextBox volume = Focus(window, nameof(SoundInfoViewModel.Volume));
                int steps = history.UndoDescriptions.Count;

                volume.Text = "50";
                Assert.AreEqual(100, catalog.Read().Sounds[3].Volume, "What reads by itself does not cut into the typing.");

                // A key of an extension starts its command this way, and the keyboard stays in the box.
                host.Host.Start(host.Host.Catalog.Descriptors.Select(static descriptor => descriptor.Id).Single(id => id.EndsWith("." + command, StringComparison.OrdinalIgnoreCase)));
                WaitUntil(() => shown.Count > 0);

                Assert.IsTrue(volume.IsKeyboardFocused);
                Assert.AreEqual(expected, shown.Single());
                Assert.AreEqual(steps + 2, history.UndoDescriptions.Count, "The number of the user is a step of its own.");

                host.Host.Start("edit.undo");
                Assert.AreEqual(("FOUR", 50), (host.ViewModel.FindSound(4).Name, host.ViewModel.FindSound(4).Volume));
                host.Host.Start("edit.undo");
                Assert.AreEqual(100, host.ViewModel.FindSound(4).Volume);
            }
            finally
            {
                Close(host, window);
            }
        });

    [TestMethod]
    [Timeout(60000)]
    public void AnEditWhileANumberIsHalfTyped_LeavesTheText_AndAWholeNumberIsAStepOfTheUser()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            using SoundToolTestHost host = Create(folder);
            MainWindow window = Show(host);

            try
            {
                TextBox pitch = Focus(window, nameof(SoundInfoViewModel.PitchFactor));

                foreach (string text in new[] { "-", "" })
                {
                    pitch.Text = text;
                    Assert.AreEqual(OutcomeKind.Done, Apply(host, new SetSound(new CatalogSound(1) { Name = "OTHER" + text })).Kind);
                    Assert.AreEqual(OutcomeKind.Refused, Apply(host, new DeleteSound(99)).Kind);
                    Assert.AreEqual((text, 0), (pitch.Text, host.ViewModel.FindSound(4).PitchFactor));
                }

                pitch.Text = "-20";
                Assert.AreEqual(OutcomeKind.Done, Apply(host, new DeleteSound(1)).Kind);
                Assert.AreEqual(("-20", -20), (pitch.Text, host.ViewModel.FindSound(4).PitchFactor));
            }
            finally
            {
                Close(host, window);
            }
        });

    [TestMethod]
    [Timeout(60000)]
    public void AnEditKeepsTheSelectedOneOfTwoSoundsWithTheSameId()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using SoundToolTestHost host = Create(folder);
            var old = new WadSounds();
            string file = Path.Combine(folder.Path, "old.xml");

            old.SoundInfos.AddRange([new WadSoundInfo(1) { Name = "ONE" }, new WadSoundInfo(5) { Name = "FIRST" }, new WadSoundInfo(5) { Name = "SECOND" }]);
            WadSounds.SaveToXml(file, old);
            host.ViewModel.Open(file);

            SoundInfoViewModel second = host.ViewModel.Sounds[2];
            var passed = new List<string?>();

            host.ViewModel.SelectedSound = second;
            host.ViewModel.PropertyChanged += (_, e) => passed.Add(e.PropertyName == nameof(MainViewModel.SelectedSound) ? host.ViewModel.SelectedSound?.Name : null);

            Assert.AreEqual(OutcomeKind.Done, Apply(host, new SetSound(new CatalogSound(1) { Name = "OTHER" })).Kind);
            Assert.AreEqual(OutcomeKind.Done, Apply(host, new DeleteSound(1)).Kind);
            Assert.AreSame(second, host.ViewModel.SelectedSound);
            Assert.IsTrue(passed.All(static name => name is null), "It does not go to the other one in between.");
        });

    [TestMethod]
    [Timeout(60000)]
    public void TwoReadsOfASoundThatNobodyChangedAreEqual()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using SoundToolTestHost host = Create(folder);
            var catalog = host.Provider.GetRequiredService<IOpenCatalog>();

            Assert.AreEqual(OutcomeKind.Done, Apply(host, new AddSound(new CatalogSound(1) { Samples = ["a.wav", "b.wav"] }), new AddSound(new CatalogSound(2) { Samples = ["a.wav"] })).Kind);

            IReadOnlyList<CatalogSound> before = catalog.Read().Sounds;

            Assert.AreEqual(OutcomeKind.Done, Apply(host, new SetSound(before[1] with { Samples = ["b.wav"] })).Kind);

            IReadOnlyList<CatalogSound> after = catalog.Read().Sounds;

            Assert.AreEqual(before[0], after[0]);
            Assert.AreEqual(before[0].GetHashCode(), after[0].GetHashCode());
            Assert.AreNotEqual(before[1], after[1]);
            Assert.AreNotEqual(before[0], before[0] with { Samples = ["b.wav", "a.wav"] });

            // A value that is forgotten in the comparison would hide a change.
            foreach (var property in typeof(CatalogSound).GetProperties().Where(static property => property.CanWrite))
            {
                var other = before[0] with { };

                property.SetValue(other, property.GetValue(other) switch
                {
                    bool value => !value,
                    int value => value + 1,
                    string value => value + "x",
                    SoundLoop => SoundLoop.Looped,
                    _ => Array.Empty<string>()
                });

                Assert.AreNotEqual(before[0], other, property.Name);
            }
        });

    private static MainWindow Show(SoundToolTestHost host)
    {
        MainWindow window = host.Provider.GetRequiredService<MainWindow>();

        Fill(host);
        window.Show();
        _ = window.Activate();
        Settle();
        window.SoundList.SelectedItems.Clear();
        host.ViewModel.SelectedSound = host.ViewModel.FindSound(4);
        Settle();

        return window;
    }

    private static void Close(SoundToolTestHost host, MainWindow window)
    {
        host.Messages.Answer = 0;
        window.Close();
    }

    private static TextBox Focus(MainWindow window, string property)
    {
        NumericUpDown box = Descendants(window).OfType<NumericUpDown>().Single(box => box.GetBindingExpression(NumericUpDown.ValueProperty)?.ParentBinding.Path.Path == property);

        _ = Keyboard.Focus(box.TextBox);
        Assert.IsTrue(box.TextBox!.IsKeyboardFocused);

        return box.TextBox;
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, index);

            yield return child;

            foreach (DependencyObject below in Descendants(child))
                yield return below;
        }
    }

    private static string Add(ExtensionFolder folder, string name, string code)
        => folder.AddFor(["SoundTool"], name, "SoundTool", Entry.Replace("{{code}}", code), typeof(IOpenCatalog).Assembly.Location);

    private static void Fill(SoundToolTestHost host)
    {
        host.ViewModel.CreateSound(1, "ONE");
        host.ViewModel.CreateSound(2, "TWO");
        host.ViewModel.CreateSound(3, "THREE");
        host.ViewModel.CreateSound(4, "FOUR");
    }

    // A trial of the edit before says the same.
    private static SoundEditOutcome Apply(SoundToolTestHost host, params SoundChange[] changes)
    {
        ISoundEdits edits = host.Provider.GetForExtension<ISoundEdits>();
        var edit = new SoundEdit("Rework", changes);
        SoundEditOutcome trial = edits.CheckAsync(edit).GetAwaiter().GetResult();
        SoundEditOutcome outcome = edits.ApplyAsync(edit).GetAwaiter().GetResult();

        // An edit that fails while it is made has passed its checks.
        if (outcome.Refusal != RefusalKind.Failed)
            Assert.AreEqual((outcome.Kind, outcome.Refusal, outcome.Reason, outcome.RefusedChange), (trial.Kind, trial.Refusal, trial.Reason, trial.RefusedChange), "The trial.");

        return outcome;
    }

    private static string Save(SoundToolTestHost host, ExtensionFolder folder, string name)
    {
        host.Dialogs.SavePath = Path.Combine(folder.Path, name);
        Assert.AreEqual(CommandEnd.Done, host.ViewModel.SaveAs());

        return File.ReadAllText(host.Dialogs.SavePath);
    }

    private static List<string> Listen(SoundToolTestHost host)
    {
        var shown = new List<string>();

        host.Provider.GetRequiredService<SoundToolExtensionMessages>().Shown += (text, _) => shown.Add(text);

        return shown;
    }

    private static MenuItem Menu(SoundToolTestHost host)
        => host.Provider.GetRequiredService<MainWindow>().ExtensionsMenuItem;

    private static void Settle()
        => Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);

    private static void WaitUntil(Func<bool> condition)
    {
        while (!condition())
        {
            Settle();
            Thread.Sleep(5);
        }
    }

    private static SoundToolTestHost Build(ExtensionFolder folder, params string[] turnedOn)
        => new(new SoundToolSettings { ExtensionsTurnedOn = turnedOn }, configure: services => services.AddSingleton(
            new ExtensionEnvironment(SuiteUserData.SoundTool, "SoundTool", folder.Path, Path.Combine(folder.Path, "Data"), static () => "en") { ProgramLibrary = typeof(IOpenCatalog).Assembly }));

    private static SoundToolTestHost Create(ExtensionFolder folder, params string[] turnedOn)
    {
        SoundToolTestHost host = Build(folder, turnedOn);
        var extensions = host.Provider.GetRequiredService<ExtensionHost>();

        extensions.Find();
        extensions.StartAsync().GetAwaiter().GetResult();
        Assert.AreEqual(0, extensions.Failures.Count, extensions.Failures.FirstOrDefault()?.Reason);

        return host;
    }
}
