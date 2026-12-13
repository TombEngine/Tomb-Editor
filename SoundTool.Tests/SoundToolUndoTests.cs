#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.Undo;
using Nickelony.Toolkit.Undo.Commands;
using SoundTool.Commands;
using SoundTool.ViewModels;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using TestSupport;

namespace SoundTool.Tests;

/// <summary>
/// The undo of the catalog: every command that changes it, and the edits that a view makes by a binding, apply, undo and redo through the command host, and the catalog is
/// the same as before after the undo and the same as after after the redo (compared as a canonical dump). One run is one step, the dirty state follows the history, and a
/// text box keeps its own Ctrl+Z.
/// </summary>
[TestClass]
[DoNotParallelize]
public class SoundToolUndoTests
{
    [TestMethod]
    public void EveryCommandThatChangesTheCatalogUndoesAndRedoesThroughTheHost()
    {
        var cases = new (string Id, Action<SoundToolTestHost> Arrange, object? Arguments)[]
        {
            (SoundToolCommandIds.SoundAdd, host => host.Dialogs.Prompts.Enqueue("9"), null),
            (SoundToolCommandIds.SoundCreate, _ => { }, new SoundCreateArguments(7, "CREATED")),
            (SoundToolCommandIds.SoundDelete, host => host.ViewModel.SelectedSounds = [host.ViewModel.SelectedSound!], null),
            (SoundToolCommandIds.SoundPaste, host => host.Clipboard.Data = CopyOfSound(host, 2), null),
            (SoundToolCommandIds.SoundReset, host => host.ViewModel.SelectedSound!.Volume = 23, null),
            (SoundToolCommandIds.SoundIncludeAll, _ => { }, null),
            (SoundToolCommandIds.SoundExcludeAll, host => { foreach (var sound in host.ViewModel.Sounds) sound.Indexed = true; }, null),
            (SoundToolCommandIds.SampleAdd, host => host.Dialogs.Prompts.Enqueue("added"), null),
            (SoundToolCommandIds.SampleBrowse, host => host.Dialogs.SamplePaths = [@"C:\Samples\browsed.wav"], null),
            (SoundToolCommandIds.SampleDelete, host => host.ViewModel.SelectedSamples = [host.ViewModel.SelectedSound!.Samples[0]], null)
        };

        StaUiThread.Run(() =>
        {
            foreach (var (id, arrange, arguments) in cases)
            {
                using var host = new SoundToolTestHost();

                Baseline(host);
                arrange(host);
                host.Provider.GetRequiredService<UndoHistory>().Clear();

                string before = Dump(host.ViewModel);

                Assert.AreEqual(CommandRunOutcome.Completed, Run(host, id, arguments).Outcome, id);

                string after = Dump(host.ViewModel);

                Assert.AreNotEqual(before, after, id + " changed nothing.");
                Assert.IsTrue(host.Host.CanRun(UndoCommandSet.UndoCommandId), id + " left no undo step.");

                Assert.AreEqual(CommandRunOutcome.Completed, Run(host, UndoCommandSet.UndoCommandId).Outcome, id);
                Assert.AreEqual(before, Dump(host.ViewModel), id + " is not undone.");
                Assert.IsFalse(host.Host.CanRun(UndoCommandSet.UndoCommandId), id + " left more than one step.");

                Assert.AreEqual(CommandRunOutcome.Completed, Run(host, UndoCommandSet.RedoCommandId).Outcome, id);
                Assert.AreEqual(after, Dump(host.ViewModel), id + " is not redone.");
            }
        });
    }

    [TestMethod]
    public void AnEditThatAViewMakesByABindingIsAStep_AndTypingOneNameIsOne()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();

            Baseline(host);

            var history = host.Provider.GetRequiredService<UndoHistory>();
            var sound = host.ViewModel.SelectedSound!;
            string before = Dump(host.ViewModel);

            history.Clear();

            // What a text box with UpdateSourceTrigger=PropertyChanged does for each key.
            sound.Name = "O";
            sound.Name = "ON";
            sound.Name = "ONE X";

            string typed = Dump(host.ViewModel);

            Assert.AreEqual(1, history.UndoDescriptions.Count, "The keys of one name are one step.");
            StringAssert.Contains(history.NextUndoDescription ?? string.Empty, "name");

            Run(host, UndoCommandSet.UndoCommandId);

            Assert.AreEqual(before, Dump(host.ViewModel));

            Run(host, UndoCommandSet.RedoCommandId);

            Assert.AreEqual(typed, Dump(host.ViewModel));

            sound.Volume = 55;
            sound.Chance = 40;

            Assert.AreEqual(3, history.UndoDescriptions.Count, "Two other properties are two more steps.");

            Run(host, UndoCommandSet.UndoCommandId);
            Run(host, UndoCommandSet.UndoCommandId);

            Assert.AreEqual(typed, Dump(host.ViewModel));
        });
    }

    [TestMethod]
    public void AChangeThatTheUndoMakesIsNotRecordedAgain()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();

            Baseline(host);
            host.ViewModel.SelectedSound!.Volume = 55;

            var history = host.Provider.GetRequiredService<UndoHistory>();

            Run(host, UndoCommandSet.UndoCommandId);

            Assert.IsFalse(history.CanUndo, "The undo restored the volume through the same property, and left no step.");
            Assert.IsTrue(history.CanRedo);
        });
    }

    [TestMethod]
    public void OneRunIsOneStep_WhetherTheUserOrAnAgentStartsIt()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();

            Baseline(host);
            host.Host.Register("test", [CommandDescriptor.CreateWithoutResult("test.two", CommandKind.Action, (_, _) =>
            {
                host.ViewModel.CreateSound(10);
                host.ViewModel.CreateSound(11);

                return Task.CompletedTask;
            }).WithTitle("Two sounds")]);

            var history = host.Provider.GetRequiredService<UndoHistory>();

            foreach (var runner in new[] { host.Host.Runner, host.Host.CreateRunner() })
            {
                history.Clear();

                string before = Dump(host.ViewModel);

                Assert.AreEqual(CommandRunOutcome.Completed, runner.RunAsync(new CommandRunRequest("test.two")).GetAwaiter().GetResult().Outcome);
                Assert.AreEqual(1, history.UndoDescriptions.Count, "Two changes of one run are one step.");
                Assert.AreEqual("Two sounds", history.NextUndoDescription, "The step has the name of the command.");

                Run(host, UndoCommandSet.UndoCommandId);

                Assert.AreEqual(before, Dump(host.ViewModel));
            }
        });
    }

    [TestMethod]
    public void TheSelectionComesBackWithTheUndo()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();

            Baseline(host);
            host.ViewModel.SelectedSounds = [host.ViewModel.SelectedSound!];
            host.Provider.GetRequiredService<UndoHistory>().Clear();

            Run(host, SoundToolCommandIds.SoundDelete);

            Assert.AreEqual(2, host.ViewModel.SelectedSound?.Id, "After the delete the first sound that is left is selected.");

            Run(host, UndoCommandSet.UndoCommandId);

            Assert.AreEqual(1, host.ViewModel.SelectedSound?.Id, "The undo selects the sound that came back.");

            Run(host, UndoCommandSet.RedoCommandId);

            Assert.AreEqual(2, host.ViewModel.SelectedSound?.Id);
        });
    }

    [TestMethod]
    public void TheDirtyStateAndSaveFollowTheUndo()
    {
        StaUiThread.Run(() =>
        {
            string folder = Path.Combine(Path.GetTempPath(), "soundtool-undo-test-" + Guid.NewGuid().ToString("N"));

            Directory.CreateDirectory(folder);

            try
            {
                using var host = new SoundToolTestHost();

                Baseline(host);
                host.Dialogs.SavePath = Path.Combine(folder, "catalog.xml");

                Run(host, SoundToolCommandIds.FileSaveAs);

                var viewModel = host.ViewModel;

                Assert.IsFalse(viewModel.IsDirty);
                Assert.IsFalse(viewModel.CanSave, "The catalog is the file.");
                Assert.IsFalse(viewModel.Title.EndsWith('*'));

                viewModel.SelectedSound!.Volume = 55;

                Assert.IsTrue(viewModel.IsDirty);
                Assert.IsTrue(viewModel.CanSave);
                Assert.IsTrue(viewModel.Title.EndsWith('*'));

                Run(host, UndoCommandSet.UndoCommandId);

                Assert.IsFalse(viewModel.IsDirty, "Back at the saved state.");
                Assert.IsFalse(viewModel.CanSave);
                Assert.IsFalse(viewModel.Title.EndsWith('*'));

                Run(host, UndoCommandSet.RedoCommandId);

                Assert.IsTrue(viewModel.IsDirty);
                Assert.IsTrue(viewModel.CanSave);

                Run(host, SoundToolCommandIds.FileSave);
                Run(host, UndoCommandSet.UndoCommandId);

                Assert.IsTrue(viewModel.IsDirty, "An undo past the save is a change of the file.");
                Assert.IsTrue(viewModel.CanSave);
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        });
    }

    [TestMethod]
    public void TheHistoryIsClearedByNewAndOpen()
    {
        StaUiThread.Run(() =>
        {
            string folder = Path.Combine(Path.GetTempPath(), "soundtool-undo-test-" + Guid.NewGuid().ToString("N"));

            Directory.CreateDirectory(folder);

            try
            {
                using var host = new SoundToolTestHost();
                var history = host.Provider.GetRequiredService<UndoHistory>();

                Baseline(host);
                host.Dialogs.SavePath = Path.Combine(folder, "catalog.xml");
                Run(host, SoundToolCommandIds.FileSaveAs);
                host.Messages.Answer = 0;

                host.ViewModel.SelectedSound!.Volume = 55;
                Assert.IsTrue(history.CanUndo);

                Run(host, SoundToolCommandIds.FileNew);

                Assert.IsFalse(history.CanUndo, "A new catalog has no history.");
                Assert.IsFalse(host.Host.CanRun(UndoCommandSet.UndoCommandId));
                Assert.IsFalse(host.ViewModel.IsDirty);

                host.ViewModel.CreateSound(3);
                Assert.IsTrue(history.CanUndo);

                var opened = Run(host, SoundToolCommandIds.FileOpen, new OpenCatalogArguments(Path.Combine(folder, "catalog.xml")));

                Assert.AreEqual(CommandRunOutcome.Completed, opened.Outcome, opened.Message);
                Assert.IsFalse(history.CanUndo, "An opened catalog has no history.");
                Assert.IsFalse(host.ViewModel.IsDirty);
                Assert.AreEqual(2, host.ViewModel.Sounds.Count);
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        });
    }

    [TestMethod]
    public void AnImportedCatalogStartsUnsaved_SoItCanBeSavedAsXml()
    {
        StaUiThread.Run(() =>
        {
            string folder = Path.Combine(Path.GetTempPath(), "soundtool-undo-test-" + Guid.NewGuid().ToString("N"));

            Directory.CreateDirectory(folder);

            try
            {
                using var host = new SoundToolTestHost();
                string xml = Path.Combine(folder, "catalog.xml");
                string txt = Path.Combine(folder, "catalog.txt");

                Baseline(host);
                host.Dialogs.SavePath = xml;
                Run(host, SoundToolCommandIds.FileSaveAs);
                File.Copy(xml, txt);

                Run(host, SoundToolCommandIds.FileOpen, new OpenCatalogArguments(txt));

                Assert.IsTrue(host.ViewModel.IsDirty, "A file that is not XML is not the file of the catalog.");
                Assert.IsTrue(host.ViewModel.CanSave);
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        });
    }

    [TestMethod]
    public void ATextBoxKeepsItsOwnUndo_ButAnythingElseUndoesTheCatalog()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();

            Baseline(host);
            host.ViewModel.SelectedSound!.Volume = 55;

            IInputElement? focused = new TextBox();
            var keys = SoundToolKeyBindingTests.CreateKeys(host, new SoundEditingFocus(() => focused));
            var ctrlZ = new KeyStroke(KeyCode.Z, KeyModifiers.Control);
            var ctrlY = new KeyStroke(KeyCode.Y, KeyModifiers.Control);
            var ctrlShiftZ = new KeyStroke(KeyCode.Z, KeyModifiers.Control | KeyModifiers.Shift);

            Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, keys.Dispatch(ctrlZ), "The text box keeps Ctrl+Z.");
            Assert.AreEqual(55, host.ViewModel.SelectedSound!.Volume);

            focused = new Button();

            Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(ctrlZ));
            Assert.AreEqual(100, host.ViewModel.SelectedSound!.Volume);

            focused = new TextBox();

            Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, keys.Dispatch(ctrlY), "The text box keeps Ctrl+Y.");

            focused = new Button();

            Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(ctrlShiftZ), "Ctrl+Shift+Z is the second key of Redo.");
            Assert.AreEqual(55, host.ViewModel.SelectedSound!.Volume);
            Assert.AreEqual("Ctrl+Z", keys.GetDisplayText(UndoCommandSet.UndoCommandId));
            StringAssert.StartsWith(keys.GetDisplayText(UndoCommandSet.RedoCommandId), "Ctrl+");
        });
    }

    [TestMethod]
    public void TheUndoCommandsNameTheNextStepAndAreUnavailableWhenThereIsNoStep()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();

            Baseline(host);
            host.Provider.GetRequiredService<UndoHistory>().Clear();

            Assert.IsFalse(host.Host.CanRun(UndoCommandSet.UndoCommandId));
            Assert.AreEqual(CommandRunOutcome.Unavailable, Run(host, UndoCommandSet.UndoCommandId).Outcome);

            host.ViewModel.SelectedSound!.Volume = 55;

            Assert.IsTrue(host.Host.Catalog.TryGetDescriptor(UndoCommandSet.UndoCommandId, out CommandDescriptor? undo));
            Assert.AreEqual(CommandKind.Action, undo.Kind);
            Assert.AreEqual("Undo Edit volume", undo.GetContextTitle());
        });
    }

    // Two sounds, the first selected with a sample, which is the state that the history starts from.
    private static void Baseline(SoundToolTestHost host)
    {
        var viewModel = host.ViewModel;
        var first = viewModel.CreateSound(1, "ONE");

        first.Samples.Add(new SampleViewModel("one.wav"));
        viewModel.CreateSound(2, "TWO");
        viewModel.SelectedSound = first;

        var history = host.Provider.GetRequiredService<UndoHistory>();

        history.Clear();
        history.MarkSaved();
    }

    // The bytes that Copy puts on the clipboard for another sound of the catalog, so Paste has a different sound to take.
    private static byte[] CopyOfSound(SoundToolTestHost host, int id)
    {
        var selected = host.ViewModel.SelectedSound;

        host.ViewModel.SelectSound(id);
        host.ViewModel.SelectedSound!.Volume = 77;
        host.ViewModel.Copy();
        host.ViewModel.SelectedSound.Volume = 100;
        host.ViewModel.SelectedSound = selected;

        return host.Clipboard.Data ?? throw new AssertFailedException("Copy put nothing on the clipboard.");
    }

    private static string Dump(MainViewModel viewModel)
        => string.Join(
            "\n",
            viewModel.Sounds
                .Select(sound => sound.ToState())
                .Select(state => string.Join("|", state.Id, state.Name, state.Volume, state.PitchFactor, state.RangeInSectors, state.Chance, state.RandomizeVolume, state.RandomizePitch,
                    state.DisablePanning, state.Global, state.Indexed, state.LoopBehaviour, string.Join(",", state.Samples))))
        + "\nselected=" + viewModel.SelectedSound?.Id;

    private static CommandRunResult Run(SoundToolTestHost host, string id, object? arguments = null)
        => host.Host.RunAsync(arguments is null ? new CommandRunRequest(id) : ToRequest(id, arguments)).GetAwaiter().GetResult();

    private static CommandRunRequest ToRequest(string id, object arguments)
        => arguments switch
        {
            SoundCreateArguments create => CommandRunRequest.Create(id, create),
            OpenCatalogArguments open => CommandRunRequest.Create(id, open),
            _ => throw new ArgumentException("Unknown arguments.", nameof(arguments))
        };
}
