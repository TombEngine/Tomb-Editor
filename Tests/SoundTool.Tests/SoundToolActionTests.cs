#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Undo;
using SoundTool.Agent;
using SoundTool.Commands;
using SoundTool.ViewModels;
using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using TestSupport;
using TombLib.LevelData;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.Commands;

namespace SoundTool.Tests;

/// <summary>
/// The rule that a command of the kind Action or Query never opens a dialog or a message box: an agent that runs it must not wait for the user. A failure is the
/// failed run, which the window shows to the user when the user started the run.
/// </summary>
[TestClass]
[DoNotParallelize]
public class SoundToolActionTests
{
    [TestMethod]
    public void EveryActionAndQueryRunsWithoutAnyDialogOrMessage()
    {
        StaUiThread.Run(() =>
        {
            string[] ids;

            using (var catalog = new SoundToolTestHost())
            {
                ids = [.. catalog.Host.Catalog.Descriptors.Where(descriptor => descriptor.Kind is not CommandKind.Interactive).Select(descriptor => descriptor.Id)];
            }

            Assert.IsTrue(ids.Length >= 13, "The Actions and the Query were found.");

            foreach (string id in ids)
            {
                using var host = new SoundToolTestHost();

                Prepare(host);
                host.Dialogs.Strict = true;
                host.Messages.Strict = true;

                var result = Run(host, id);

                Assert.AreNotEqual(CommandRunOutcome.NotFound, result.Outcome, id);
                Assert.AreEqual(0, host.Dialogs.Calls, id + " asked for a dialog.");
                Assert.AreEqual(0, host.Messages.Calls, id + " showed a message.");
            }
        });
    }

    [TestMethod]
    public void EveryActionThatCanRunHereCompletes_WhenNothingFails()
    {
        StaUiThread.Run(() =>
        {
            foreach (string id in new[] { SoundToolCommandIds.SoundCopy, SoundToolCommandIds.SoundPaste, SoundToolCommandIds.SoundReset, SoundToolCommandIds.SoundPlay, SoundToolCommandIds.SoundStop,
                SoundToolCommandIds.SoundIncludeAll, SoundToolCommandIds.SoundExcludeAll, SoundToolCommandIds.SampleDelete, SoundToolCommandIds.FileClearRecent, SoundToolCommandIds.ReferenceUnload,
                SoundToolCommandIds.CatalogList })
            {
                using var host = new SoundToolTestHost();

                Prepare(host);
                host.Dialogs.Strict = true;
                host.Messages.Strict = true;

                var result = Run(host, id);

                Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, id + ": " + result.Message);
            }
        });
    }

    [TestMethod]
    public void EveryActionOfAnAgentIsTakenBackByAPreview_OrIsRefusedByOne()
    {
        StaUiThread.Run(() =>
        {
            string sample = Path.Combine(Path.GetTempPath(), "soundtool-preview-" + Guid.NewGuid().ToString("N") + ".wav");

            File.WriteAllBytes(sample, []);

            try
            {
                string[] ids;

                using (var catalog = new SoundToolTestHost())
                    ids = [.. SoundToolAgentRules.Create(catalog.Host).CommandIds.Where(id => catalog.Host.Catalog.TryGetDescriptor(id, out var descriptor) && descriptor.Kind is CommandKind.Action)];

                foreach (string id in ids)
                    PreviewLeavesNothing(id, sample);
            }
            finally
            {
                File.Delete(sample);
            }
        });
    }

    private static void PreviewLeavesNothing(string id, string sample)
    {
        using var host = new SoundToolTestHost();

        Prepare(host);
        host.ViewModel.CreateSound(2, "TWO");

        CommandRunRequest request = id switch
        {
            SoundToolCommandIds.SoundCreate => CommandRunRequest.Create(id, new SoundCreateArguments(3, "THREE")),
            SoundToolCommandIds.SoundSelect => CommandRunRequest.Create(id, new SoundSelectArguments(2)),
            SoundToolCommandIds.SoundEdit => CommandRunRequest.Create(id, new SoundEditArguments(1, "ONCE", Volume: 12)),
            SoundToolCommandIds.SoundSetSamples => CommandRunRequest.Create(id, new SoundSamplesArguments(1, ["other.wav"])),
            SoundToolCommandIds.SoundAssignId => CommandRunRequest.Create(id, new SoundAssignIdArguments(1, 9)),
            SoundToolCommandIds.SoundRemove => CommandRunRequest.Create(id, new SoundRemoveArguments([1])),
            SoundToolCommandIds.SoundSetIncluded => CommandRunRequest.Create(id, new SoundSetIncludedArguments([1, 2], true)),
            SoundToolCommandIds.SampleAddFiles => CommandRunRequest.Create(id, new AddSampleFilesArguments(1, [sample])),
            SoundToolCommandIds.CatalogOpen => CommandRunRequest.Create(id, new OpenCatalogFileArguments(sample)),
            SoundToolCommandIds.CatalogSaveAs => CommandRunRequest.Create(id, new SaveCatalogAsArguments(sample)),
            SoundToolCommandIds.ReferenceOpen => CommandRunRequest.Create(id, new OpenReferenceArguments(sample)),
            SoundToolCommandIds.SfxBuild => CommandRunRequest.Create(id, new BuildSfxArguments("TR2", sample, sample)),
            SoundToolCommandIds.SfxExtract => CommandRunRequest.Create(id, new ExtractSfxArguments(sample, sample)),
            _ => new CommandRunRequest(id)
        };

        var history = host.Provider.GetRequiredService<UndoHistory>();
        string before = Read(host);
        int steps = history.UndoDescriptions.Count;

        var preview = host.Host.CreateRunner(static _ => null, static _ => null)
            .RunBatchAsync(new CommandBatchRequest([request]) { Preview = true })
            .GetAwaiter()
            .GetResult();

        var expected = SoundToolAgentDefinition.CannotBeUndone.Contains(id) ? CommandRunOutcome.Unavailable : CommandRunOutcome.Completed;

        Assert.AreEqual(expected, preview.Outcome, id + ": " + preview.Message);
        Assert.AreEqual(before, Read(host), id + " left a change behind.");
        Assert.AreEqual(steps, history.UndoDescriptions.Count, id + " left a step behind.");
    }

    // The catalog as an agent reads it: the list, and the details of each sound.
    private static string Read(SoundToolTestHost host)
        => string.Join('\n', host.ViewModel.Sounds
            .Select(static sound => CommandRunRequest.Create(SoundToolCommandIds.SoundGet, new SoundArguments(sound.Id)))
            .Prepend(new CommandRunRequest(SoundToolCommandIds.CatalogList))
            .Select(request => host.Host.RunAsync(request).GetAwaiter().GetResult().Value?.ToString()));

    [TestMethod]
    public void ACopyAndAPasteOfASoundRoundTripThroughTheClipboard()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();

            var sound = Prepare(host);

            sound.Volume = 42;

            Assert.AreEqual(CommandRunOutcome.Completed, Run(host, SoundToolCommandIds.SoundCopy).Outcome);
            Assert.IsNotNull(host.Clipboard.Data);

            sound.Volume = 7;

            Assert.AreEqual(CommandRunOutcome.Completed, Run(host, SoundToolCommandIds.SoundPaste).Outcome);
            var pasted = host.ViewModel.SelectedSound ?? throw new AssertFailedException("No sound is selected after the paste.");

            Assert.AreEqual(42, pasted.Volume);
            Assert.AreEqual(1, pasted.Id, "The pasted sound keeps the id of the selected one.");
        });
    }

    [TestMethod]
    public void AFailingClipboardOrPlayerIsAFailedRun_NotADialog()
    {
        StaUiThread.Run(() =>
        {
            Failure(SoundToolCommandIds.SoundCopy, host => host.Clipboard.SetFailure = new InvalidOperationException("The clipboard is busy."));
            Failure(SoundToolCommandIds.SoundPaste, host => host.Clipboard.GetFailure = new COMException("The clipboard is busy."));
            Failure(SoundToolCommandIds.SoundPaste, host => host.Clipboard.Data = [1, 2, 3, 4]);
            Failure(SoundToolCommandIds.SoundPaste, host => host.Clipboard.Data = "<WadSoundInfo><unclosed>"u8.ToArray());
            Failure(SoundToolCommandIds.SoundPlay, host => host.Player.PlayFailure = new IOException("The sample cannot be played."));
            Failure(SoundToolCommandIds.SoundStop, host => host.Player.StopFailure = new IOException("The player is gone."));
        });

        static void Failure(string id, Action<SoundToolTestHost> inject)
        {
            using var host = new SoundToolTestHost();

            Prepare(host);
            inject(host);
            host.Dialogs.Strict = true;
            host.Messages.Strict = true;

            var result = Run(host, id);

            Assert.AreEqual(CommandRunOutcome.Failed, result.Outcome, id);
            Assert.IsNotNull(result.Exception, id);
            Assert.AreEqual(0, host.Dialogs.Calls, id + " asked for a dialog.");
            Assert.AreEqual(0, host.Messages.Calls, id + " showed a message.");
            Assert.AreEqual(1, host.ViewModel.Sounds.Count, "The catalog is as it was.");
        }
    }

    [TestMethod]
    public void AFailedRunThatTheUserStartedIsShownOnce_ButNotARunOfAnAgent()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();

            _ = host.Provider.GetRequiredService<CommandFailureReporter>();
            Prepare(host);
            host.Clipboard.SetFailure = new InvalidOperationException("The clipboard is busy.");

            // The agent bridge runs through a runner of its own.
            var agentResult = host.Host.CreateRunner().RunAsync(new CommandRunRequest(SoundToolCommandIds.SoundCopy)).GetAwaiter().GetResult();

            Assert.AreEqual(CommandRunOutcome.Failed, agentResult.Outcome);
            Assert.AreEqual(0, host.Messages.Calls, "An agent never causes a message box; it gets the failed result.");

            // A menu, a button or a key runs through the host, as the command of the window does.
            var command = host.Provider.GetRequiredService<HostCommands>()[SoundToolCommandIds.SoundCopy];

            command.Execute(null);

            Assert.AreEqual(1, host.Messages.Errors.Count);
            Assert.IsTrue(host.Host.Catalog.TryGetDescriptor(SoundToolCommandIds.SoundCopy, out var descriptor));
            Assert.AreEqual(descriptor?.Title + ": The clipboard is busy.", host.Messages.Errors[0], "The box names the command that failed, then the reason.");

            host.Clipboard.SetFailure = null;
            command.Execute(null);

            Assert.AreEqual(1, host.Messages.Errors.Count, "A run that succeeds shows nothing.");
        });
    }

    [TestMethod]
    public void TheKeyProbeOfTheCompositionRootIsTheSoundEditingFocus()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();

            Assert.IsInstanceOfType(host.Provider.GetRequiredService<IEditorFocusProbe>(), typeof(SoundEditingFocus));
        });
    }

    // A catalog with one selected sound that has a sample, and a reference project, so every command of the table has something to act on.
    private static SoundInfoViewModel Prepare(SoundToolTestHost host)
    {
        var sound = host.ViewModel.CreateSound(1, "ONE");

        sound.Samples.Add(new SampleViewModel("one.wav"));
        host.ViewModel.SelectedSounds = [sound];
        host.ViewModel.SetReferenceLevel(new Level());

        return sound;
    }

    private static CommandRunResult Run(SoundToolTestHost host, string id)
        => host.Host.RunAsync(id switch
        {
            SoundToolCommandIds.SoundCreate => CommandRunRequest.Create(id, new SoundCreateArguments(2, "TWO")),
            SoundToolCommandIds.SoundSelect => CommandRunRequest.Create(id, new SoundSelectArguments(1)),
            _ => new CommandRunRequest(id)
        }).GetAwaiter().GetResult();
}
