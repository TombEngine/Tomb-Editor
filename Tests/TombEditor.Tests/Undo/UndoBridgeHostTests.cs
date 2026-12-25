using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Undo;
using Nickelony.Toolkit.Undo.Commands;
using System.Windows.Threading;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Composition;
using TombEditor.Tests.Composition;
using TombEditor.Tests.Infrastructure;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Workbench.Commands;

namespace TombEditor.Tests.Undo;

/// <summary>
/// The undo commands of the command host (<c>edit.undo</c> and <c>edit.redo</c>, which answer to the legacy names <c>Undo</c> and <c>Redo</c>) and the undo step of a command run, over
/// the history of the editor.
/// </summary>
[TestClass]
[DoNotParallelize]
public class UndoBridgeHostTests
{
    [TestMethod]
    public void TheUndoCommandsAreActionsOfTheToolkit_AndTheInteractiveNamesStayCommandsThatPlayTheSameHistory()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var rig = HostRig.Create(editor);

            foreach (var (id, legacy, title) in new[] { (UndoCommandSet.UndoCommandId, "Undo", "Undo"), (UndoCommandSet.RedoCommandId, "Redo", "Redo") })
            {
                Assert.IsTrue(rig.Host.Catalog.TryGetDescriptor(id, out CommandDescriptor? descriptor), id);
                Assert.AreEqual(CommandKind.Action, descriptor.Kind);
                Assert.AreEqual(title, descriptor.Title);
                Assert.AreEqual(1, rig.Host.Catalog.Descriptors.Count(candidate => candidate.Id == id));

                Assert.IsTrue(rig.Host.Catalog.TryGetDescriptor(legacy, out CommandDescriptor? former), legacy);
                Assert.AreNotSame(descriptor, former, "The keys, the menu and the toolbar still name the interactive commands.");
                Assert.AreEqual(CommandKind.Interactive, former.Kind, "No agent reaches an interactive id.");
            }

            Assert.AreEqual(TombEditorUndoContributor.UndoId, UndoCommandSet.UndoCommandId);
            Assert.AreEqual(TombEditorUndoContributor.RedoId, UndoCommandSet.RedoCommandId);
        });
    }

    [TestMethod]
    public void TheContributorClaimsTheInteractiveUndoAndRedo_AsInteractiveWrappersWithTheTitlesOfBefore()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null);

            InteractiveClaim.Verify<TombEditorUndoContributor>(rig, ["Undo", "Redo"]);
        });
    }

    [TestMethod]
    public void ACommandRunIsOneStep_AndUndoRunsItThroughTheInteractiveNameAndTheNewId()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var rig = HostRig.Create(editor);
            var cell = new Cell();

            rig.Add("test.two", "Two pushes...", () =>
            {
                cell.Set(1);
                editor.UndoManager.Push(cell.Instance(0));
                cell.Set(2);
                editor.UndoManager.Push(cell.Instance(1));
            });

            Assert.AreEqual(CommandRunOutcome.Completed, rig.Run("test.two").Outcome);
            CollectionAssert.AreEqual(new[] { "Two pushes" }, editor.UndoManager.Bridge.History.UndoDescriptions.ToArray());
            Assert.AreEqual("Undo Two pushes", GetDescriptor(rig, "edit.undo").GetContextTitle());

            Assert.AreEqual(CommandRunOutcome.Completed, rig.Run("Undo").Outcome, "The interactive command plays the same history.");
            Assert.AreEqual(0, cell.Value, "One undo took back both pushes.");
            Assert.IsFalse(editor.UndoManager.UndoPossible);
            Assert.AreEqual(0, editor.UndoManager.Bridge.History.UndoDescriptions.Count, "The undo recorded no step of its own.");
            Assert.AreEqual("Redo Two pushes", GetDescriptor(rig, "edit.redo").GetContextTitle());

            Assert.AreEqual(CommandRunOutcome.Completed, rig.Run("edit.redo").Outcome);
            Assert.AreEqual(2, cell.Value);

            Assert.AreEqual(CommandRunOutcome.Completed, rig.Run("edit.undo").Outcome);
            Assert.AreEqual(0, cell.Value);

            Assert.AreEqual(CommandRunOutcome.Completed, rig.Run("Redo").Outcome);
            Assert.AreEqual(2, cell.Value);
            Assert.AreEqual(1, editor.UndoManager.Bridge.History.UndoDescriptions.Count, "The undo and redo commands, under both names, record no step of their own.");
        });
    }

    [TestMethod]
    public void ACommandThatPushesNothingMakesNoStep_AndASecondRunnerOpensTheSameRun()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var rig = HostRig.Create(editor);
            var cell = new Cell();

            rig.Add("test.none", "Nothing", () => { });
            rig.Add("test.two", "Two pushes", () =>
            {
                editor.UndoManager.Push(cell.Instance(0));
                editor.UndoManager.Push(cell.Instance(0));
            });

            rig.Run("test.none");

            Assert.IsFalse(editor.UndoManager.UndoPossible);

            // The runner of the agent bridge opens its groups through the host as well.
            var agent = rig.Host.CreateRunner();
            var result = agent.RunAsync(new CommandRunRequest("test.two")).GetAwaiter().GetResult();

            Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome);
            Assert.AreEqual(1, editor.UndoManager.Bridge.History.UndoDescriptions.Count);
        });
    }

    [TestMethod]
    public void APushFromTheNestedMessageLoopOfADialogIsInTheRun_WhateverTheAsyncContext()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var rig = HostRig.Create(editor);
            var dispatcher = Dispatcher.CurrentDispatcher;
            var cell = new Cell();
            var early = new Cell();
            using var gate = new ManualResetEventSlim();

            // A callback that a thread posted from a context that has no run (the OK click of a dialog arrives like this, from the pump of the nested loop).
            var poster = Task.Run(() =>
            {
                gate.Wait();
                dispatcher.BeginInvoke(() => editor.UndoManager.Push(early.Instance(0)));
            });

            rig.Add("test.dialog", "Open a dialog...", () =>
            {
                cell.Set(1);
                editor.UndoManager.Push(cell.Instance(0));

                // The dialog: a nested loop that ends when its OK handler has run.
                var frame = new DispatcherFrame();

                gate.Set();
                poster.Wait();
                dispatcher.BeginInvoke(() => frame.Continue = false, DispatcherPriority.Background);
                Dispatcher.PushFrame(frame);
            });

            Assert.AreEqual(CommandRunOutcome.Completed, rig.Run("test.dialog").Outcome);
            CollectionAssert.AreEqual(new[] { "Open a dialog" }, editor.UndoManager.Bridge.History.UndoDescriptions.ToArray(), "The push of the nested loop is in the step of the command.");

            editor.UndoManager.Undo();

            Assert.AreEqual(0, cell.Value);
            Assert.IsFalse(editor.UndoManager.UndoPossible);
        });
    }

    [TestMethod]
    public void AResourceChangeThatEndsInsideAnotherCommandIsAStepOfItsOwn_AndOneThatBeganInsideItJoinsIt()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var rig = HostRig.Create(editor);
            var dispatcher = Dispatcher.CurrentDispatcher;
            var cell = new Cell();
            var companion = new Cell();
            var inside = new Cell();

            // A background reload began before the command (it holds an undo block in production) and posts the end of its scope, which the nested loop of the dialog delivers.
            var scope = editor.BeginResourceChange();

            scope.AddCompanion(companion.Instance(0));

            rig.Add("test.dialog", "Open a dialog...", () =>
            {
                cell.Set(1);
                editor.UndoManager.Push(cell.Instance(0));

                var frame = new DispatcherFrame();

                dispatcher.BeginInvoke(() => scope.Dispose());

                // A scope of the command itself ends in it.
                using (var own = editor.BeginResourceChange())
                    own.AddCompanion(inside.Instance(0));

                dispatcher.BeginInvoke(() => frame.Continue = false, DispatcherPriority.Background);
                Dispatcher.PushFrame(frame);
            });

            Assert.AreEqual(CommandRunOutcome.Completed, rig.Run("test.dialog").Outcome);
            Assert.AreEqual(2, editor.UndoManager.Bridge.History.UndoDescriptions.Count, string.Join(" | ", editor.UndoManager.Bridge.History.UndoDescriptions));
            Assert.AreEqual("Open a dialog", editor.UndoManager.Bridge.NextUndoDescription);

            editor.UndoManager.Undo();

            Assert.AreEqual(0, cell.Value);
            Assert.IsTrue(editor.UndoManager.UndoPossible, "The step of the reload is still there: it was not part of the command.");
        });
    }

    [TestMethod]
    public void UndoThroughTheHostIsRefusedWhileACommandIsOpen_WithTheReasonAsTheAnswer()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var rig = HostRig.Create(editor);
            var cell = new Cell();
            var warnings = new List<string>();
            UndoCommandResult? answer = null;

            editor.EditorEventRaised += eventObject =>
            {
                if (eventObject is Editor.MessageEvent { Type: PopupType.Warning } message)
                    warnings.Add(message.Message);
            };

            cell.Set(1);
            editor.UndoManager.Push(cell.Instance(0));

            // An agent's undo that arrives while a command waits in a dialog: the host runs it beside the open command.
            rig.Add("test.open", "Open a dialog...", () =>
            {
                cell.Set(2);
                editor.UndoManager.Push(cell.Instance(1));
                answer = rig.Run("edit.undo").ReadValue<UndoCommandResult>();
            });

            Assert.AreEqual(CommandRunOutcome.Completed, rig.Run("test.open").Outcome);
            Assert.AreEqual(UndoOutcome.Refused, answer?.Outcome);
            StringAssert.Contains(answer?.Message, "running");
            Assert.AreEqual(1, warnings.Count);
            Assert.AreEqual(2, cell.Value, "Nothing was undone underneath the open command.");
            Assert.AreEqual(2, editor.UndoManager.Bridge.History.UndoDescriptions.Count);
        });
    }

    [TestMethod]
    public void AnUndoThatFailsAfterAChangeIsAFailedRun_AndTheHistoryIsEmpty()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var rig = HostRig.Create(editor);
            var cell = new Cell();

            rig.Add("test.two", "Two pushes", () =>
            {
                editor.UndoManager.Push(new PlainInstance { UndoAction = () => { }, RedoInstance = () => throw new InvalidOperationException("Failed.") });
                cell.Set(1);
                editor.UndoManager.Push(cell.Instance(0));
            });

            rig.Run("test.two");

            // One more step, undone first, so that there is a redo entry for the failure to end.
            var newer = new Cell();

            newer.Set(1);
            editor.UndoManager.Push(newer.Instance(0));
            rig.Run("edit.undo");

            Assert.IsTrue(rig.Host.CanRun("edit.redo"));

            CommandRunResult result = rig.Run("edit.undo");

            Assert.AreEqual(CommandRunOutcome.Failed, result.Outcome);
            Assert.IsInstanceOfType(result.Exception, typeof(InvalidOperationException));
            Assert.IsFalse(rig.Host.CanRun("edit.undo"));
            Assert.IsFalse(rig.Host.CanRun("edit.redo"));
        });
    }

    [TestMethod]
    public void ARefusedUndoIsAnAnsweredValueAndAWarning_AndTheRunCompletes()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var rig = HostRig.Create(editor);
            var cell = new Cell();
            var warnings = new List<string>();

            editor.EditorEventRaised += eventObject =>
            {
                if (eventObject is Editor.MessageEvent { Type: PopupType.Warning } message)
                    warnings.Add(message.Message);
            };

            cell.Set(1);
            editor.UndoManager.Push(cell.Instance(0));

            using (editor.UndoManager.BlockUndo("The event set editor is open."))
            {
                CommandRunResult result = rig.Run("edit.undo");
                UndoCommandResult? answer = result.ReadValue<UndoCommandResult>();

                Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome);
                Assert.AreEqual(UndoOutcome.Refused, answer?.Outcome);
                Assert.AreEqual("The event set editor is open.", answer?.Message);
                CollectionAssert.AreEqual(new[] { "The event set editor is open." }, warnings, "The user is told why.");
                Assert.IsTrue(rig.Host.CanRun("edit.undo"), "The command stays available: the refusal says what to do.");

                warnings.Clear();
                Assert.AreEqual(CommandRunOutcome.Completed, rig.Run("Undo").Outcome, "The interactive command tells the user as well.");
                CollectionAssert.AreEqual(new[] { "The event set editor is open." }, warnings);
            }

            warnings.Clear();
            cell.Valid = false;

            CommandRunResult dropped = rig.Run("edit.undo");

            Assert.AreEqual(UndoOutcome.Refused, dropped.ReadValue<UndoCommandResult>()?.Outcome);
            Assert.AreEqual(1, warnings.Count);
            StringAssert.Contains(warnings[0], "ignored");
            Assert.IsFalse(editor.UndoManager.UndoPossible, "The step that the level no longer fits is gone.");
        });
    }

    [TestMethod]
    public void TheAvailabilityFollowsTheHistory_AndWithoutAnEditorTheCommandsAreUnavailable()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var rig = HostRig.Create(editor);
            var cell = new Cell();

            Assert.IsFalse(rig.Host.CanRun("edit.undo"));
            Assert.IsFalse(rig.Host.CanRun("edit.redo"));
            Assert.AreEqual(CommandRunOutcome.Unavailable, rig.Run("edit.undo").Outcome);

            cell.Set(1);
            editor.UndoManager.Push(cell.Instance(0));

            Assert.IsTrue(rig.Host.CanRun("edit.undo"));
            Assert.IsFalse(rig.Host.CanRun("edit.redo"));

            rig.Run("edit.undo");

            Assert.IsFalse(rig.Host.CanRun("edit.undo"));
            Assert.IsTrue(rig.Host.CanRun("edit.redo"));

            using var empty = HostRig.Create(null);

            Assert.IsFalse(empty.Host.CanRun("edit.undo"));
            Assert.AreEqual(CommandRunOutcome.Unavailable, empty.Run("edit.undo").Outcome);
        });
    }

    [TestMethod]
    public void TheSurfacesAreToldWhenTheHistoryChanges()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var rig = HostRig.Create(editor);
            var cell = new Cell();
            var noticed = new List<string?>();

            // The first look at the history of the editor connects it to the host, as a menu that asks for the availability does.
            Assert.IsFalse(rig.Host.CanRun("edit.undo"));

            rig.Host.Runner.CommandStateChanged += (_, e) => noticed.Add(e.CommandId);

            cell.Set(1);
            editor.UndoManager.Push(cell.Instance(0));

            CollectionAssert.IsSubsetOf(new[] { "edit.undo", "edit.redo" }, noticed);
        });
    }

    [TestMethod]
    public void TheCommandsBeforeTheEditorExistsCanBeListed()
    {
        StaUiThread.Run(() =>
        {
            using var rig = HostRig.Create(null);

            Assert.IsTrue(rig.Host.Catalog.TryGetDescriptor("edit.undo", out CommandDescriptor? undo));
            Assert.IsNull(undo.GetContextTitle(), "No editor, no next step: the plain title shows.");
        });
    }

    private static CommandDescriptor GetDescriptor(HostRig rig, string id)
    {
        Assert.IsTrue(rig.Host.Catalog.TryGetDescriptor(id, out CommandDescriptor? descriptor));

        return descriptor;
    }

    private sealed class HostRig : IDisposable
    {
        private readonly ServiceProvider _provider;

        private HostRig(ServiceProvider provider)
        {
            _provider = provider;
            Host = provider.GetRequiredService<CommandHost>();
        }

        public CommandHost Host { get; }

        public static HostRig Create(Editor? editor)
        {
            var services = new ServiceCollection();

            services.AddSingleton<Func<IWindowOwner?>>(static () => null);
            services.AddStateOf(editor);
            services.AddTombEditor(() => editor);

            return new HostRig(services.BuildServiceProvider());
        }

        public void Add(string id, string title, Action body)
            => Host.Register("test", [CommandDescriptor.CreateWithoutResult(id, CommandKind.Interactive, (_, _) =>
            {
                body();

                return Task.CompletedTask;
            }).WithTitle(title)]);

        public CommandRunResult Run(string id)
            => Host.RunAsync(new CommandRunRequest(id)).GetAwaiter().GetResult();

        public void Dispose()
            => _provider.Dispose();
    }
}
