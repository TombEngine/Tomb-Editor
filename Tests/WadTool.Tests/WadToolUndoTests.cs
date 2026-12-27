using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.KeyBindings;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using TestSupport;
using TombLib.Wad;
using WadTool.Commands;
using WadTool.History;
using WadTool.Operations;

namespace WadTool.Tests;

/// <summary>
/// The undo of the destination wad: every operation that changes it undoes and redoes through the command host and gives the wad back exactly (compared as the canonical dump of the
/// characterization tests), one run is one step, the unsaved mark follows the history, the history ends with the wad, and a text box keeps its own Ctrl+Z.
/// </summary>
[TestClass]
[DoNotParallelize]
public class WadToolUndoTests
{
    private static readonly WadObjectIdArgument[] s_everything =
    [
        new(WadObjectIdArgument.Moveable, 35), new(WadObjectIdArgument.Moveable, 37), new(WadObjectIdArgument.Moveable, 39),
        new(WadObjectIdArgument.Static, 5), new(WadObjectIdArgument.Static, 6)
    ];

    // The commands that change the wad and have a case below, and those that do not, each with the reason.
    private static readonly Dictionary<string, string> s_notRecorded = new()
    {
        [WadToolCommandIds.FileClearRecent] = "changes the settings, not the wad",
        [WadToolCommandIds.ReferenceUnload] = "unloads the reference level, which is not part of the wad",
        ["edit.undo"] = "is the undo",
        ["edit.redo"] = "is the redo"
    };

    [TestMethod]
    public void EveryActionThatChangesTheWadUndoesAndRedoesThroughTheHost_AndTheWadIsTheSameAfterEachStep()
    {
        var cases = new (string Name, Action<WadToolTestHost> Arrange, Action<WadToolTestHost> Run)[]
        {
            ("create an object", _ => { }, host => Content(host).CreateObject(new WadMoveableId(50))),
            ("copy objects", host => host.Wads.Source = WadFixture.CreateSource(), host => Copy(host, new WadMoveableId(WadFixture.SourceMoveableId), new WadStaticId(WadFixture.SourceStaticId))),
            ("resize a model", _ => { }, host => host.Provider.GetRequiredService<WadModelService>().Resize(new WadMoveableId(35), new Vector3(2.0f, 0.5f, 1.0f), movement: true)),
            ("remove objects", _ => { }, host => host.RemoveObjects(new WadMoveableId(37), new WadStaticId(5))),
            ("move an object to another slot", _ => { }, host => host.Shell.AssignId(new WadStaticId(6), new WadStaticId(60))),
            Conversion(WadToolCommandIds.LightingToVertexColors),
            Conversion(WadToolCommandIds.LightingToNormals),
            Conversion(WadToolCommandIds.UvToUvMapped),
            Conversion(WadToolCommandIds.UvToTiled, host => Convert(host, WadToolCommandIds.UvToUvMapped)),
            Conversion(WadToolCommandIds.TexturesConsolidate)
        };

        StaUiThread.Run(() =>
        {
            using var catalogHost = new WadToolTestHost();

            string[] changing = [.. catalogHost.Host.Catalog.Descriptors.Where(descriptor => descriptor.Kind is CommandKind.Action).Select(descriptor => descriptor.Id)];
            string[] unclassified = [.. changing.Where(id => !cases.Any(entry => entry.Name == id) && !s_notRecorded.ContainsKey(id))];

            Assert.AreEqual(string.Empty, string.Join(", ", unclassified), "An Action that changes the wad needs a case here, or a reason in the list of those that are not recorded.");
        });

        foreach (var (name, arrange, run) in cases)
            CheckUndoAndRedo(name, arrange, run);
    }

    // Runs one case: one step, undone exactly, redone exactly, twice.
    private static void CheckUndoAndRedo(string name, Action<WadToolTestHost> arrange, Action<WadToolTestHost> run)
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            host.Wads.Destination = WadFixture.Create();
            host.Wads.MarkSaved();
            arrange(host);
            host.Wads.MarkSaved();

            string before = WadTextDump.Dump(host.Wads.Destination);
            int steps = host.History.UndoDescriptions.Count;

            run(host);

            string after = WadTextDump.Dump(host.Wads.Destination);

            Assert.AreNotEqual(before, after, name + " changed nothing, so the case proves nothing.");
            Assert.AreEqual(steps + 1, host.History.UndoDescriptions.Count, name + " is one step.");
            Assert.IsTrue(host.Wads.HasUnsavedChanges);

            Assert.AreEqual(CommandRunOutcome.Completed, Run(host, "edit.undo").Outcome, name);
            Assert.AreEqual(before, WadTextDump.Dump(host.Wads.Destination), name + " is undone exactly.");
            Assert.IsFalse(host.Wads.HasUnsavedChanges, "Back at the saved point the wad has no unsaved changes.");

            Assert.AreEqual(CommandRunOutcome.Completed, Run(host, "edit.redo").Outcome, name);
            Assert.AreEqual(after, WadTextDump.Dump(host.Wads.Destination), name + " is redone exactly.");
            Assert.IsTrue(host.Wads.HasUnsavedChanges);

            Run(host, "edit.undo");
            Run(host, "edit.redo");

            Assert.AreEqual(after, WadTextDump.Dump(host.Wads.Destination), name + " survives a second round.");
        });
    }

    [TestMethod]
    public void TheStepIsNamedByTheCommand_AndTheMenuShowsTheNextStep()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            host.Wads.Destination = WadFixture.Create();
            host.SelectInTree(WadArea.Destination, [new WadStaticId(5)]);
            Run(host, WadToolCommandIds.ObjectDelete);

            Assert.AreEqual("Delete selected objects", host.History.NextUndoDescription, "The title of the command names the step.");

            Assert.IsTrue(host.Host.Catalog.TryGetDescriptor("edit.undo", out CommandDescriptor? undo));
            Assert.AreEqual("Undo Delete selected objects", undo.GetContextTitle(), "The title of the menu names the step that the undo takes back.");
        });
    }

    [TestMethod]
    public void TheObjectsComeBackAsTheSameInstances()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            host.Wads.Destination = WadFixture.Create();

            var moveable = host.Wads.Destination.Moveables[new WadMoveableId(35)];

            host.RemoveObjects(new WadMoveableId(35));
            Assert.IsFalse(host.Wads.Destination.Moveables.ContainsKey(new WadMoveableId(35)));

            Run(host, "edit.undo");
            Assert.AreSame(moveable, host.Wads.Destination.Moveables[new WadMoveableId(35)], "The undo puts back the object that was there, not a copy that loses bone links.");

            Run(host, "edit.redo");
            Assert.IsFalse(host.Wads.Destination.Moveables.ContainsKey(new WadMoveableId(35)));
        });
    }

    [TestMethod]
    public void TheInteractiveCommandsThatChangeTheWadAreOneStepEach_AndUndoToo()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            host.Wads.Destination = WadFixture.Create();
            host.Wads.Source = WadFixture.CreateSource();
            host.Wads.MarkSaved();

            string before = WadTextDump.Dump(host.Wads.Destination);

            // Copy from the source wad: no slot is taken, so nothing is asked.
            host.SelectInTree(WadArea.Source, [new WadMoveableId(41), new WadStaticId(7)]);
            Run(host, WadToolCommandIds.ObjectCopyFromSource);

            Assert.IsTrue(host.Wads.Destination.Moveables.ContainsKey(new WadMoveableId(41)));

            string copied = WadTextDump.Dump(host.Wads.Destination);

            Assert.AreEqual("Copy selected source objects", host.History.NextUndoDescription);

            // Delete the objects that are selected in the destination tree, after the confirmation.
            host.SelectInTree(WadArea.Destination, [new WadMoveableId(41)]);
            Run(host, WadToolCommandIds.ObjectDelete);

            Assert.IsFalse(host.Wads.Destination.Moveables.ContainsKey(new WadMoveableId(41)));
            Assert.AreEqual("Delete selected objects", host.History.NextUndoDescription);

            Run(host, "edit.undo");
            Assert.AreEqual(copied, WadTextDump.Dump(host.Wads.Destination));

            Run(host, "edit.undo");
            Assert.AreEqual(before, WadTextDump.Dump(host.Wads.Destination));
            Assert.IsFalse(host.Wads.HasUnsavedChanges);

            Run(host, "edit.redo");
            Assert.AreEqual(copied, WadTextDump.Dump(host.Wads.Destination));
        });
    }

    [TestMethod]
    public void ARunThatChangesNothingIsNoStep_AndAFailedRunIsNone()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            host.Wads.Destination = WadFixture.Create();

            host.RemoveObjects();
            Assert.ThrowsException<ArgumentException>(() => host.RemoveObjects(new WadMoveableId(999)));
            Run(host, WadToolCommandIds.LightingToNormals, new ObjectIdsArguments([new(WadObjectIdArgument.Static, 6)]));

            Assert.IsFalse(host.History.CanUndo, "An empty list, an unknown id and a conversion that finds the type already set change nothing.");

            // Two runs of the same operation are two steps: nothing merges, because no command of the window repeats an edit that belongs together.
            host.RemoveObjects(new WadStaticId(5));
            host.RemoveObjects(new WadStaticId(6));

            Assert.AreEqual(2, host.History.UndoDescriptions.Count);
        });
    }

    [TestMethod]
    public void TheOldestStepsAreDroppedWhenTheHistoryOutgrowsItsBudget()
    {
        StaUiThread.Run(() =>
        {
            var wad = WadFixture.Create();
            long a = WadObjectSize.Estimate(wad.Moveables[new WadMoveableId(35)]);
            long b = WadObjectSize.Estimate(wad.Moveables[new WadMoveableId(37)]);
            long c = WadObjectSize.Estimate(wad.Moveables[new WadMoveableId(39)]);

            Assert.IsTrue(a > 1000 && b > 1000 && c > 500, "The estimate counts the data of the objects.");

            // The budget cannot hold the three removed objects: the oldest step goes, and the newest two stay.
            using var host = new WadToolTestHost(history: new WadHistoryOptions(MaxDepth: 100, MaxEstimatedBytes: a + b + c - 1));

            host.Wads.Destination = wad;

            foreach (uint id in new uint[] { 35, 37, 39 })
                host.RemoveObjects(new WadMoveableId(id));

            Assert.AreEqual(2, host.History.UndoDescriptions.Count, "The step of the first removal was dropped.");

            Run(host, "edit.undo");
            Run(host, "edit.undo");

            Assert.IsTrue(wad.Moveables.ContainsKey(new WadMoveableId(37)));
            Assert.IsTrue(wad.Moveables.ContainsKey(new WadMoveableId(39)));
            Assert.IsFalse(wad.Moveables.ContainsKey(new WadMoveableId(35)), "The first removal can no longer be undone.");
            Assert.IsFalse(host.History.CanUndo);
        });
    }

    [TestMethod]
    public void TheDepthIsTheOtherLimit()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost(history: new WadHistoryOptions(MaxDepth: 2));

            host.Wads.Destination = WadFixture.Create();

            foreach (uint id in new uint[] { 35, 37, 39 })
                host.RemoveObjects(new WadMoveableId(id));

            Assert.AreEqual(2, host.History.UndoDescriptions.Count);
        });
    }

    [TestMethod]
    public void TheHistoryEndsWhenAnotherWadBecomesTheDestination()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            host.Wads.Destination = WadFixture.Create();
            host.RemoveObjects(new WadStaticId(5));
            Run(host, "edit.undo");

            Assert.IsTrue(host.History.CanRedo);

            host.Wads.Destination = WadFixture.CreateSource();

            Assert.IsFalse(host.History.CanUndo);
            Assert.IsFalse(host.History.CanRedo, "The redo list of the old wad is gone too.");
            Assert.IsFalse(host.Host.CanRun("edit.undo"));

            host.Wads.Destination = null;

            Assert.IsNull(host.Workspace.Destination, "No wad, no history.");
            Assert.IsFalse(host.Host.CanRun("edit.undo"));
        });
    }

    [TestMethod]
    public void TheUnsavedMarkFollowsTheSavedPoint()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            host.Wads.Destination = WadFixture.Create();
            host.Wads.MarkSaved();

            host.RemoveObjects(new WadStaticId(5));
            Assert.IsTrue(host.Wads.HasUnsavedChanges);

            // A save marks the point: an undo past it is unsaved again, and a redo back to it is saved.
            host.Wads.MarkSaved();
            Assert.IsFalse(host.Wads.HasUnsavedChanges);

            Run(host, "edit.undo");
            Assert.IsTrue(host.Wads.HasUnsavedChanges);

            Run(host, "edit.redo");
            Assert.IsFalse(host.Wads.HasUnsavedChanges);

            // A change that no step records (the notes in the tree) keeps the mark: the undo back to the old point does not clear it.
            host.Wads.MarkUnsaved();
            Run(host, "edit.undo");
            Run(host, "edit.redo");
            Assert.IsTrue(host.Wads.HasUnsavedChanges, "There is no saved point to undo back to.");
        });
    }

    [TestMethod]
    public void AnEditorThatCommitsIntoTheWadEndsTheHistory_AndOneThatChangesNothingDoesNot()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            host.Wads.Destination = WadFixture.Create();
            host.RemoveObjects(new WadStaticId(5));

            var history = host.WadHistory;

            history.RunUnrecorded("Edit object", static () => { });

            Assert.IsTrue(host.History.CanUndo, "The editor was cancelled: nothing changed.");

            history.RunUnrecorded("Edit object", () => host.Wads.NotifyChanged(WadArea.Destination));

            Assert.IsFalse(host.History.CanUndo, "An undo of the removal would act on a wad that the editor changed.");
            Assert.IsTrue(host.Wads.HasUnsavedChanges);
        });
    }

    [TestMethod]
    public void CtrlZInATextBoxIsTheTextBoxs_AndInTheDestinationTreeItIsTheUndoOfTheWad()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            host.Wads.Destination = WadFixture.Create();
            host.RemoveObjects(new WadStaticId(5));

            var tree = new StackPanel();
            var inTree = new Button();
            var textBox = new TextBox();

            tree.Children.Add(inTree);
            tree.Children.Add(textBox);

            IInputElement? focused = textBox;
            var keys = WadToolKeyBindingTests.CreateKeys(host, new WadTreeFocus(() => focused, () => tree));
            var ctrlZ = new KeyStroke(KeyCode.Z, KeyModifiers.Control);
            var ctrlY = new KeyStroke(KeyCode.Y, KeyModifiers.Control);

            Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, keys.Dispatch(ctrlZ), "The text box keeps Ctrl+Z for its text.");
            Assert.IsFalse(host.Wads.Destination.Statics.ContainsKey(new WadStaticId(5)));

            focused = new Button();

            Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, keys.Dispatch(ctrlZ), "Nor does the rest of the window take it: the 3D view and the source tree have no wad undo.");

            focused = inTree;

            Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(ctrlZ));
            Assert.IsTrue(host.Wads.Destination.Statics.ContainsKey(new WadStaticId(5)));
            Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(ctrlY));
            Assert.IsFalse(host.Wads.Destination.Statics.ContainsKey(new WadStaticId(5)));
            Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, keys.Dispatch(ctrlY), "Nothing is left to redo, so the key goes on to the control.");
        });
    }

    [TestMethod]
    public void UndoAndRedoAreAvailableOnlyWhenTheHistoryHasAStep_AndTheViewsAreTold()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var commands = host.Provider.GetRequiredService<WadToolCommandBindings>();
            int notices = 0;

            commands["edit.undo"].CanExecuteChanged += (_, _) => notices++;
            host.Wads.Destination = WadFixture.Create();

            Assert.IsFalse(commands["edit.undo"].CanExecute(null));
            Assert.IsFalse(commands["edit.redo"].CanExecute(null));

            host.RemoveObjects(new WadStaticId(5));

            Assert.IsTrue(commands["edit.undo"].CanExecute(null));
            Assert.IsTrue(notices > 0, "The menu reads the availability again.");

            Run(host, "edit.undo");

            Assert.IsFalse(commands["edit.undo"].CanExecute(null));
            Assert.IsTrue(commands["edit.redo"].CanExecute(null));
        });
    }

    private static CommandRunResult Run(WadToolTestHost host, string id)
        => WadToolCommandTests.Run(host, id);

    private static CommandRunResult Run<TArguments>(WadToolTestHost host, string id, TArguments arguments)
        => WadToolCommandTests.Run(host, id, arguments);

    private static (string Name, Action<WadToolTestHost> Arrange, Action<WadToolTestHost> Run) Conversion(string id, Action<WadToolTestHost>? arrange = null)
        => (id, arrange ?? (static _ => { }), host => Convert(host, id));

    private static void Convert(WadToolTestHost host, string id)
    {
        var result = Run(host, id, new ObjectIdsArguments(s_everything));

        Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, id + ": " + result.Message);
    }

    private static void Copy(WadToolTestHost host, params IWadObjectId[] ids)
    {
        var content = Content(host);

        _ = content.RunCopy(WadArea.Source, content.PlanCopy(WadArea.Source, [.. ids.Select(static id => new CopyRequest(id, null))], false, false), false);
    }

    private static WadContentService Content(WadToolTestHost host)
        => host.Provider.GetRequiredService<WadContentService>();
}
