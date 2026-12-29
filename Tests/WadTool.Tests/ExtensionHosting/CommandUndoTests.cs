#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Undo;
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;
using TestSupport;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Wad;
using WadTool.ExtensionHosting;
using WadTool.Extensions;
using WadTool.History;
using WadTool.Tests.Characterization;

namespace WadTool.Tests.ExtensionHosting;

/// <summary>
/// The undo steps while a command of an extension runs: the user works and undoes as without it, and the edits of one run are one step as long as nothing comes between them.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class CommandUndoTests
{
    [TestMethod]
    [Timeout(60000)]
    public void AnEdit_IsAStepAtOnce_AndTheWorkOfTheUserAfterItAnother()
        => Run(static work =>
        {
            string before = work.Dump();

            work.Move(5, 40);
            Assert.AreEqual("Sort the slots", work.Steps());

            work.Host.RemoveObjects(new WadStaticId(40));
            string afterDelete = work.Dump();

            work.Undo();
            Assert.IsTrue(work.Has(40));
            work.EndCommand();
            work.Undo();
            Assert.AreEqual(before, work.Dump());

            work.Redo();
            work.Redo();
            Assert.AreEqual(afterDelete, work.Dump());
        });

    [TestMethod]
    [Timeout(60000)]
    public void TheEditsOfOneRun_AreOneStep()
        => Run(static work =>
        {
            string before = work.Dump();

            work.Move(5, 40);
            work.Edit(static edit =>
            {
                edit.SetLighting(new WadSlot(WadObjectKind.Static, 40), WadLighting.Dynamic);
                edit.Delete(new WadSlot(WadObjectKind.Static, 6));
            });
            work.Edit(static edit => edit.SetLighting(new WadSlot(WadObjectKind.Moveable, WadFixture.RichMoveableId), WadLighting.Dynamic));
            work.Edit(static edit => edit.SetLighting(new WadSlot(WadObjectKind.Moveable, WadFixture.RichMoveableId), WadLighting.Static));
            work.Move(40, 41);
            work.EndCommand();

            string after = work.Dump();

            Assert.AreEqual("Sort the slots", work.Steps());
            work.Undo();
            Assert.AreEqual(before, work.Dump());
            work.Redo();
            Assert.AreEqual(after, work.Dump());
            work.Undo();
            Assert.AreEqual(before, work.Dump());
        });

    [TestMethod]
    [Timeout(60000)]
    public void AfterAnythingElse_TheNextEditStartsAnotherStep()
        => Run(static work =>
        {
            work.Move(5, 40);
            work.Host.RemoveObjects(new WadStaticId(6));
            work.Move(40, 41);
            Assert.AreEqual(3, work.Host.History.UndoDescriptions.Count);

            work.Undo();
            work.Redo();
            work.Move(41, 42);
            Assert.AreEqual(4, work.Host.History.UndoDescriptions.Count);

            work.Host.Wads.MarkSaved();
            work.Move(42, 43);
            Assert.AreEqual(5, work.Host.History.UndoDescriptions.Count);
            Assert.IsTrue(work.Host.Wads.HasUnsavedChanges);
            work.Undo();
            Assert.IsFalse(work.Host.Wads.HasUnsavedChanges);
        });

    [TestMethod]
    [Timeout(60000)]
    public void AfterAnUndo_TheNextEditStartsAnotherStep()
        => Run(static work =>
        {
            work.Move(5, 40);
            work.Host.RemoveObjects(new WadStaticId(6));
            work.Undo();
            work.Move(40, 41);
            Assert.AreEqual(2, work.Host.History.UndoDescriptions.Count);

            work.Undo();
            Assert.IsTrue(work.Has(40));
        });

    // The wad still uses the textures of the removed objects, so they are no part of the sizes.
    [TestMethod]
    [Timeout(60000)]
    public void AStepThatGrows_CountsForTheLimitOfTheHistory()
    {
        Wad2 wad = WadFixture.Create();
        long removed = WadObjectSize.Estimate(wad.Statics[new WadStaticId(5)]) + WadObjectSize.Estimate(wad.Statics[new WadStaticId(6)]) + WadObjectSize.Estimate(wad.Moveables[new WadMoveableId(37)]);

        Run(
            static work =>
            {
                work.Edit(static edit => edit.Delete(new WadSlot(WadObjectKind.Static, 6)));
                work.Edit(static edit => edit.Delete(new WadSlot(WadObjectKind.Moveable, 37)));
                Assert.AreEqual("Sort the slots", work.Steps());

                work.Host.RemoveObjects(new WadStaticId(5));
                Assert.AreEqual(1, work.Host.History.UndoDescriptions.Count, "The step of the command was dropped.");
                work.Undo();
                Assert.IsTrue(work.Has(5));
            },
            new WadHistoryOptions(MaxEstimatedBytes: removed - 1));
    }

    [TestMethod]
    [Timeout(60000)]
    public void ACommandThatChangesNothing_LeavesNoStep()
        => Run(static work =>
        {
            work.EndCommand();
            Assert.AreEqual(string.Empty, work.Steps());
        });

    private static void Run(Action<Work> body, WadHistoryOptions? history = null)
        => StaUiThread.Run(() =>
        {
            var command = new LongCommand("Sort the slots...", static () => Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.Background));
            var extension = new RunningExtension(new("Test.A", "A", "1.0", "Someone", string.Empty, "A.dll"), AppContext.BaseDirectory, [command.Command], []);

            using var host = new WadToolTestHost(history: history, configure: services => services.AddSingleton(new ExtensionCommands([extension])));

            host.Wads.Destination = WadFixture.Create();
            host.Wads.MarkSaved();

            var work = new Work(host, command);

            body(work);
            work.EndCommand();
        });

    private sealed class Work(WadToolTestHost host, LongCommand command)
    {
        private readonly WadEdits _edits = ActivatorUtilities.CreateInstance<WadEdits>(host.Provider, ExtensionServiceAccess.Describe("A"));
        private readonly Task<CommandRunResult> _run = host.Host.RunAsync(new CommandRunRequest("extension.Test.A.Long"));

        public WadToolTestHost Host => host;

        public void Move(uint from, uint to)
            => Edit(edit => edit.Move(new WadSlot(WadObjectKind.Static, from), new WadSlot(WadObjectKind.Static, to)));

        public void Edit(Action<IWadEdit> change)
            => command.Do(() => Assert.AreEqual(WadEditOutcomeKind.Done, _edits.Run("Change", change).Kind));

        public bool Has(uint number)
            => host.Wads.Destination.Statics.ContainsKey(new WadStaticId(number));

        public string Dump()
            => WadTextDump.Dump(host.Wads.Destination);

        public string Steps()
            => string.Join(", ", host.History.UndoDescriptions);

        public void Undo()
            => Assert.AreEqual(UndoOutcome.Applied, host.History.UndoAsync().AsTask().GetAwaiter().GetResult().Outcome);

        public void Redo()
            => Assert.AreEqual(UndoOutcome.Applied, host.History.RedoAsync().AsTask().GetAwaiter().GetResult().Outcome);

        public void EndCommand()
        {
            if (_run.IsCompleted)
                return;

            command.End(_run);
            Assert.AreEqual(CommandRunOutcome.Completed, _run.Result.Outcome, _run.Result.Exception?.ToString());
        }
    }
}
