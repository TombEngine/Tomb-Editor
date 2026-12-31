using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Localization;
using System.Reflection;
using TombEditor.Composition;
using TombEditor.Notifications;
using TombEditor.Rooms;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombEditor.Undo;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Workbench.Commands;
using TombLib.WPF;

namespace TombEditor.Tests.Undo;

/// <summary>
/// The legacy undo manager of the editor over the history of the Toolkit: what a push, an undo, a redo, a block, a clear and a change of the depth do, and what a command run makes of
/// its pushes. Every test of the other undo classes runs through the bridge as well, because the manager of the editor is a front of it.
/// </summary>
[TestClass]
[DoNotParallelize]
public class LegacyUndoBridgeTests
{
    [TestMethod]
    public void APushOutsideARunIsAStepOfItsOwn_NamedByWhatItChanges()
    {
        using var workspace = Workspace.Create();
        var bridge = workspace.Undo.Bridge;

        workspace.Get<RoomNames>().Rename(workspace.Room, "Entrance");
        workspace.Get<RoomNames>().Rename(workspace.Room, "Hall");

        CollectionAssert.AreEqual(new[] { "Change room properties", "Change room properties" }, bridge.History.UndoDescriptions.ToArray());
        Assert.AreEqual(2, CountUndoSteps(workspace));
    }

    [TestMethod]
    public void ARunMakesOneStepOfAllItsPushes_AndUndoesTheNewestFirst()
    {
        using var workspace = Workspace.Create();
        var cell = new Cell();

        using (workspace.Undo.Bridge.BeginRun("Do two things..."))
        {
            cell.Set(1);
            workspace.Undo.Push(cell.Instance(0));
            cell.Set(2);
            workspace.Undo.Push(cell.Instance(1));
        }

        Assert.AreEqual("Do two things", workspace.Undo.Bridge.NextUndoDescription);

        workspace.Undo.Undo();

        Assert.AreEqual(0, cell.Value);
        CollectionAssert.AreEqual(new[] { "value 2 -> 1", "value 1 -> 0" }, cell.Log);
        Assert.IsFalse(workspace.Undo.UndoPossible, "The run was one step.");
        Assert.IsTrue(workspace.Undo.RedoPossible);

        cell.Log.Clear();
        workspace.Undo.Redo();

        Assert.AreEqual(2, cell.Value);
        CollectionAssert.AreEqual(new[] { "value 0 -> 1", "value 1 -> 2" }, cell.Log, "A redo plays the pushes in the order they were made.");

        cell.Log.Clear();
        workspace.Undo.Undo();

        Assert.AreEqual(0, cell.Value);
        CollectionAssert.AreEqual(new[] { "value 2 -> 1", "value 1 -> 0" }, cell.Log);
    }

    [TestMethod]
    public void TheStepsOfARunPlayLikeTheStepsOfTheLegacyManager()
    {
        // The same pushes outside a run are two steps, and one undo of each in turn leaves the same log as one undo of the run.
        using var workspace = Workspace.Create();
        var separate = new Cell();
        var grouped = new Cell();

        separate.Set(1);
        workspace.Undo.Push(separate.Instance(0));
        separate.Set(2);
        workspace.Undo.Push(separate.Instance(1));
        workspace.Undo.Undo();
        workspace.Undo.Undo();

        using (workspace.Undo.Bridge.BeginRun("Run"))
        {
            grouped.Set(1);
            workspace.Undo.Push(grouped.Instance(0));
            grouped.Set(2);
            workspace.Undo.Push(grouped.Instance(1));
        }

        workspace.Undo.Undo();

        CollectionAssert.AreEqual(separate.Log, grouped.Log);
        Assert.AreEqual(separate.Value, grouped.Value);
    }

    [TestMethod]
    public void ARunThatPushesNothingMakesNoStep_AndANestedRunJoinsTheOpenOne()
    {
        using var workspace = Workspace.Create();
        var bridge = workspace.Undo.Bridge;
        var cell = new Cell();

        using (bridge.BeginRun("Nothing"))
        {
        }

        Assert.IsFalse(workspace.Undo.UndoPossible);

        using (bridge.BeginRun("Outer"))
        {
            Assert.IsNull(bridge.BeginRun("Inner"), "A run that begins inside a run joins it.");

            cell.Set(1);
            workspace.Undo.Push(cell.Instance(0));
        }

        Assert.AreEqual("Outer", bridge.NextUndoDescription);
        Assert.AreEqual(1, CountUndoSteps(workspace));
    }

    [TestMethod]
    public void APushOfAnotherThreadDuringARunIsAStepOfItsOwn()
    {
        // The bridge belongs to the UI thread; this is the defense for a push that comes from another one anyway, not a supported use.
        using var workspace = Workspace.Create();
        var cell = new Cell();
        var other = new Cell();

        using (workspace.Undo.Bridge.BeginRun("Run"))
        {
            cell.Set(1);
            workspace.Undo.Push(cell.Instance(0));
            Task.Run(() => workspace.Undo.Push(other.Instance(0))).GetAwaiter().GetResult();
        }

        Assert.AreEqual(2, workspace.Undo.Bridge.History.UndoDescriptions.Count);
    }

    [TestMethod]
    public void TheRedoStepIsBuiltBeforeTheUndoRuns_SoARedoPutsTheStateBack()
    {
        using var workspace = Workspace.Create();
        var cell = new Cell();

        cell.Set(5);
        workspace.Undo.Push(cell.Instance(0));

        workspace.Undo.Undo();
        Assert.AreEqual(0, cell.Value);

        workspace.Undo.Redo();
        Assert.AreEqual(5, cell.Value);
    }

    [TestMethod]
    public void AStepThatTheLevelNoLongerFitsIsDroppedWithTheMessage_AndTheRedoListStays()
    {
        using var workspace = Workspace.Create();
        var first = new Cell();
        var second = new Cell();
        var messages = new List<string>();

        workspace.Undo.MessageSent += (_, e) => messages.Add(e.Message);

        first.Set(1);
        workspace.Undo.Push(first.Instance(0));
        second.Set(1);
        workspace.Undo.Push(second.Instance(0));
        workspace.Undo.Undo();

        Assert.IsTrue(workspace.Undo.RedoPossible);

        first.Valid = false;
        workspace.Undo.Undo();

        Assert.AreEqual(1, first.Value, "The step that does not fit changed nothing.");
        CollectionAssert.AreEqual(new[] { "Level state changed. Undo action ignored." }, messages);
        Assert.IsFalse(workspace.Undo.UndoPossible, "The step is dropped, not kept.");
        Assert.IsTrue(workspace.Undo.RedoPossible, "The redo list is not touched by a step that does not run.");
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AStepOfARunThatNoLongerFits_RefusesTheWholeRun(bool isUndo)
    {
        using var workspace = Workspace.Create();
        var before = new Cell();
        Cell[] cells = [new(), new(), new()];
        var messages = new List<string>();

        workspace.Undo.MessageSent += (_, e) => messages.Add(e.Message);
        before.Set(1);
        workspace.Undo.Push(before.Instance(0));

        using (workspace.Undo.Bridge.BeginRun("Run"))
        {
            foreach (Cell cell in cells)
            {
                cell.Set(1);
                workspace.Undo.Push(cell.Instance(0));
            }
        }

        if (!isUndo)
            workspace.Undo.Undo();

        // The last one to play, after two that fit.
        cells[isUndo ? 0 : 2].Valid = false;

        if (isUndo)
            workspace.Undo.Undo();
        else
            workspace.Undo.Redo();

        CollectionAssert.AreEqual(Enumerable.Repeat(isUndo ? 1 : 0, 3).ToArray(), cells.Select(static cell => cell.Value).ToArray(), "Nothing of the run is left played.");
        StringAssert.Contains(messages.Single(), "ignored");
        Assert.IsFalse(workspace.Undo.RedoPossible);
        Assert.AreEqual(1, workspace.Undo.Bridge.History.UndoDescriptions.Count);

        workspace.Undo.Undo();
        Assert.AreEqual(0, before.Value, "The older step can still be undone.");
    }

    [TestMethod]
    public void AnOlderStepOfARunThatNoLongerFitsEndsThePlay_WhenANewerOneHasNoWayBack()
    {
        using var workspace = Workspace.Create();
        var cell = new Cell();
        var other = new Cell();
        var messages = new List<string>();

        workspace.Undo.MessageSent += (_, e) => messages.Add(e.Message);

        using (workspace.Undo.Bridge.BeginRun("Run"))
        {
            cell.Set(1);
            workspace.Undo.Push(cell.Instance(0));
            other.Set(1);
            workspace.Undo.Push(other.Instance(0, reversibleStep: false));
        }

        cell.Valid = false;
        workspace.Undo.Undo();

        Assert.AreEqual(0, other.Value, "The newest step ran.");
        Assert.AreEqual(1, cell.Value, "The older step did not fit and did not run.");
        Assert.AreEqual(1, messages.Count);
        StringAssert.Contains(messages[0], "ignored");
    }

    [TestMethod]
    public void AStepThatHasNoWayBackEndsTheRedoListWhenItIsUndone_AndShowsAsIrreversible()
    {
        using var workspace = Workspace.Create();
        var irreversible = new Cell();
        var reversible = new Cell();

        irreversible.Set(1);
        workspace.Undo.Push(irreversible.Instance(0, reversibleStep: false));
        reversible.Set(1);
        workspace.Undo.Push(reversible.Instance(0));

        Assert.IsTrue(workspace.Undo.UndoReversible);

        workspace.Undo.Undo();

        Assert.IsTrue(workspace.Undo.RedoPossible);
        Assert.IsTrue(workspace.Undo.RedoReversible);
        Assert.IsFalse(workspace.Undo.UndoReversible, "The next undo has no way back.");

        workspace.Undo.Undo();

        Assert.AreEqual(0, irreversible.Value);
        Assert.IsFalse(workspace.Undo.RedoPossible, "Undoing a step with no way back ends the redo list, as it did before.");
        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void ABlockKeepsTheStepsAndTheUserIsToldWhy()
    {
        using var workspace = Workspace.Create();
        var cell = new Cell();
        var warnings = new List<string>();

        workspace.Hear(eventObject =>
        {
            if (eventObject is NotificationPostedMessage { Type: PopupType.Warning } message)
                warnings.Add(message.Text);
        });

        cell.Set(1);
        workspace.Undo.Push(cell.Instance(0));

        using (workspace.Undo.BlockUndo("Close the editor first."))
        {
            Assert.IsFalse(workspace.Undo.UndoPossible);

            workspace.Undo.Undo();
            workspace.Undo.Redo();

            Assert.AreEqual(1, cell.Value);
            CollectionAssert.AreEqual(new[] { "Close the editor first.", "Close the editor first." }, warnings);
        }

        Assert.IsTrue(workspace.Undo.UndoPossible, "The step was kept.");

        workspace.Undo.Undo();

        Assert.AreEqual(0, cell.Value);
    }

    [TestMethod]
    public void AGrownDepthKeepsTheUndoStepsAndDropsTheRedoList_AndTheStepsStillPlay()
    {
        using var workspace = Workspace.Create();
        var cell = new Cell();

        workspace.Undo.Resize(5);

        for (int i = 1; i <= 4; i++)
        {
            cell.Set(i);
            workspace.Undo.Push(cell.Instance(i - 1));
        }

        workspace.Undo.Undo();

        Assert.IsTrue(workspace.Undo.RedoPossible);

        workspace.Undo.Resize(10);

        Assert.IsFalse(workspace.Undo.RedoPossible, "The redo entries do not move to the new history.");
        Assert.AreEqual(3, CountUndoSteps(workspace));
        Assert.AreEqual(0, cell.Value, "Counting the steps undid them.");
    }

    [TestMethod]
    public void AMovedStepUndoesAndRedoesInTheNewHistory()
    {
        using var workspace = Workspace.Create();
        var cell = new Cell();

        cell.Set(1);
        workspace.Undo.Push(cell.Instance(0));
        workspace.Undo.Resize(7);

        Assert.IsTrue(workspace.Undo.UndoPossible);

        workspace.Undo.Undo();

        Assert.AreEqual(0, cell.Value);

        workspace.Undo.Redo();

        Assert.AreEqual(1, cell.Value);
        Assert.IsTrue(workspace.Undo.UndoReversible);
        Assert.AreSame(workspace.Undo.Bridge.History, workspace.Undo.Bridge.Tracker.ActiveHistory);
    }

    [TestMethod]
    public void AShrunkDepthKeepsTheNewestSteps()
    {
        using var workspace = Workspace.Create();
        var cell = new Cell();

        workspace.Undo.Resize(6);

        for (int i = 1; i <= 5; i++)
        {
            cell.Set(i);
            workspace.Undo.Push(cell.Instance(i - 1));
        }

        workspace.Undo.Resize(2);

        Assert.AreEqual(2, CountUndoSteps(workspace));
        Assert.AreEqual(3, cell.Value, "The two newest steps were undone, down to the state of the third.");
    }

    [TestMethod]
    public void TheDepthLimitsTheHistory_AndTheOldestStepGoes()
    {
        using var workspace = Workspace.Create();
        var cell = new Cell();

        workspace.Undo.Resize(3);

        for (int i = 1; i <= 5; i++)
        {
            cell.Set(i);
            workspace.Undo.Push(cell.Instance(i - 1));
        }

        Assert.AreEqual(3, CountUndoSteps(workspace));
        Assert.AreEqual(2, cell.Value);
    }

    [TestMethod]
    public void TheSameDepthDoesNothing_AndEveryOperationRaisesTheEventOnce()
    {
        using var workspace = Workspace.Create();
        var cell = new Cell();
        int raised = 0;

        workspace.Hear(eventObject =>
        {
            if (eventObject is UndoStackChangedMessage)
                raised++;
        });

        int Count(Action action)
        {
            raised = 0;
            action();
            return raised;
        }

        int depth = workspace.Settings.Get(GeneralSettings.UndoDepth);

        Assert.AreEqual(0, Count(() => workspace.Undo.Resize(depth)), "The depth did not change.");

        cell.Set(1);

        Assert.AreEqual(1, Count(() => workspace.Undo.Push(cell.Instance(0))), "One push, one event.");
        Assert.AreEqual(1, Count(() => workspace.Undo.Undo()));
        Assert.AreEqual(1, Count(() => workspace.Undo.Redo()));
        Assert.AreEqual(1, Count(() => workspace.Undo.Resize(depth + 3)));
        Assert.AreEqual(1, Count(() => workspace.Undo.ClearAll()));
        Assert.AreEqual(0, Count(() => workspace.Undo.Undo()), "Nothing to undo, nothing to tell.");

        Assert.AreEqual(1, Count(() =>
        {
            using (workspace.Undo.Bridge.BeginRun("Run"))
            {
                workspace.Undo.Push(cell.Instance(1));
                workspace.Undo.Push(cell.Instance(1));
            }
        }), "A run raises the event when its step is recorded.");
    }

    [TestMethod]
    public void APushWhileAStepPlaysIsNotRecorded_AndTheRedoListSurvives()
    {
        using var workspace = Workspace.Create();
        var cell = new Cell();
        var stray = new Cell();

        cell.Set(1);
        workspace.Undo.Push(cell.Instance(0, onUndo: () => workspace.Undo.Push(stray.Instance(0))));
        workspace.Undo.Undo();

        Assert.AreEqual(1, workspace.Undo.Bridge.RejectedPushCount);
        Assert.IsTrue(workspace.Undo.RedoPossible, "The push did not end the redo list that the undo built.");
        Assert.IsFalse(workspace.Undo.UndoPossible);

        workspace.Undo.Redo();

        Assert.AreEqual(1, cell.Value);
    }

    [TestMethod]
    public void AClearForgetsEverythingIncludingWhatARunCollected()
    {
        using var workspace = Workspace.Create();
        var cell = new Cell();

        cell.Set(1);
        workspace.Undo.Push(cell.Instance(0));
        workspace.Undo.Undo();

        using (workspace.Undo.Bridge.BeginRun("Run"))
        {
            workspace.Undo.Push(cell.Instance(0));
            workspace.Undo.ClearAll();
        }

        Assert.IsFalse(workspace.Undo.UndoPossible);
        Assert.IsFalse(workspace.Undo.RedoPossible);
        Assert.IsFalse(workspace.Undo.UndoReversible);
    }

    [TestMethod]
    public void ANewLevelClearsTheHistory()
    {
        using var workspace = Workspace.Create();

        workspace.Get<RoomNames>().Rename(workspace.Room, "Entrance");

        Assert.IsTrue(workspace.Undo.UndoPossible);

        workspace.Open(TombLib.LevelData.Level.CreateSimpleLevel(TombLib.LevelData.TRVersion.Game.TombEngine));

        Assert.IsFalse(workspace.Undo.UndoPossible);
        Assert.IsFalse(workspace.Undo.RedoPossible);
    }

    [TestMethod]
    public void UndoNeverClearsTheUnsavedMark_NotEvenBackAtTheStateOfTheFile()
    {
        // The mark follows the events of the editor and nothing else: an undo that puts the level back as it was saved still leaves the mark set, as before the bridge.
        using var workspace = Workspace.Create();
        var cell = new Cell();

        workspace.Document.MarkSaved();
        cell.Set(1);
        workspace.Undo.Push(cell.Instance(0));
        workspace.Document.MarkChanged();

        workspace.Undo.Undo();

        Assert.IsTrue(workspace.Document.HasUnsavedChanges, "A level that was changed after the save stays marked when the undo puts it back.");

        workspace.Undo.Redo();
        workspace.Undo.Undo();
        workspace.Undo.Resize(workspace.Settings.Get(GeneralSettings.UndoDepth) + 1);
        workspace.Undo.ClearAll();

        Assert.IsTrue(workspace.Document.HasUnsavedChanges, "Neither a new depth nor a clear of the history clears the mark.");
    }

    [TestMethod]
    public void ARefusedUndoLeavesTheUnsavedMarkAlone()
    {
        using var workspace = Workspace.Create();
        var cell = new Cell();

        cell.Set(1);
        workspace.Undo.Push(cell.Instance(0));
        workspace.Document.MarkChanged();
        cell.Valid = false;

        workspace.Undo.Undo();

        Assert.IsTrue(workspace.Document.HasUnsavedChanges);

        workspace.Document.MarkSaved();
        cell.Set(2);
        workspace.Undo.Push(cell.Instance(1));

        using (workspace.Undo.BlockUndo("Blocked."))
            workspace.Undo.Undo();

        Assert.IsFalse(workspace.Document.HasUnsavedChanges, "A refusal changes nothing, so it does not set the mark either.");
    }

    [TestMethod]
    public void EveryEnglishWordOfTheBridgeIsInTheLanguageFile()
    {
        Localizer localizer = AppLocalization.CreateLocalizer(AppLocalization.FindFolder());

        Assert.IsTrue(localizer.LoadLanguage("en"), "The English files were not found in " + AppLocalization.FindFolder() + ".");

        foreach (var (key, english) in LegacyUndoTexts.English)
        {
            Assert.IsTrue(localizer.TryGetValue("TombEditor.Undo." + key, out string? text), key);
            Assert.AreEqual(english, text, key);
        }
    }

    [TestMethod]
    public void ARunWhoseOlderStepHasNoWayBackEndsTheRedoListWhenItIsUndone()
    {
        // A room that was added has no redo instance, and the geometry after it has one: the legacy manager undid the geometry first (a redo entry) and the room second, which cleared the redo list.
        using var workspace = Workspace.Create();
        var irreversible = new Cell();
        var reversible = new Cell();
        var newer = new Cell();

        using (workspace.Undo.Bridge.BeginRun("Add a room and change it"))
        {
            irreversible.Set(1);
            workspace.Undo.Push(irreversible.Instance(0, reversibleStep: false));
            reversible.Set(1);
            workspace.Undo.Push(reversible.Instance(0));
        }

        newer.Set(1);
        workspace.Undo.Push(newer.Instance(0));
        workspace.Undo.Undo();

        Assert.IsTrue(workspace.Undo.RedoPossible);
        Assert.IsFalse(workspace.Undo.UndoReversible, "The icon shows the rule before the undo: one step of the run has no way back.");

        workspace.Undo.Undo();

        Assert.AreEqual(0, irreversible.Value);
        Assert.AreEqual(0, reversible.Value);
        Assert.IsFalse(workspace.Undo.RedoPossible, "The step with no way back ended the redo list, as it did when the steps were separate.");
        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void ARunThatCanGoBackKeepsTheRedoListThatItBuilt()
    {
        using var workspace = Workspace.Create();
        var cell = new Cell();
        var newer = new Cell();

        using (workspace.Undo.Bridge.BeginRun("Run"))
        {
            cell.Set(1);
            workspace.Undo.Push(cell.Instance(0));
            cell.Set(2);
            workspace.Undo.Push(cell.Instance(1));
        }

        newer.Set(1);
        workspace.Undo.Push(newer.Instance(0));
        workspace.Undo.Undo();
        workspace.Undo.Undo();

        Assert.IsTrue(workspace.Undo.RedoPossible);
        Assert.IsTrue(workspace.Undo.RedoReversible);

        workspace.Undo.Redo();
        workspace.Undo.Redo();

        Assert.AreEqual(2, cell.Value);
        Assert.AreEqual(1, newer.Value);
    }

    [TestMethod]
    public void ARedoWhoseInstancesHaveNoWayBackLeavesNothingToUndoAndNoFailure()
    {
        using var workspace = Workspace.Create();
        int value = 1;

        workspace.Undo.Push(new PlainInstance
        {
            UndoAction = () => value = 0,
            RedoInstance = () => new PlainInstance { UndoAction = () => value = 1 }
        });

        workspace.Undo.Undo();

        Assert.IsTrue(workspace.Undo.RedoPossible);
        Assert.IsFalse(workspace.Undo.RedoReversible, "The redo of this step has no way back, so the redo list says so.");

        workspace.Undo.Redo();

        Assert.AreEqual(1, value);
        Assert.IsFalse(workspace.Undo.UndoPossible, "The redo built no way back, so the undo list ended (as the legacy manager did).");

        workspace.Undo.Undo();

        Assert.AreEqual(1, value, "There is nothing to undo, and nothing fails.");
    }

    [TestMethod]
    public void AFailureBeforeAnyChangeRemovesTheStepAndKeepsTheOlderOnes()
    {
        using var workspace = Workspace.Create();
        var older = new Cell();
        var messages = new List<string>();
        bool acted = false;

        older.Set(1);
        workspace.Undo.Push(older.Instance(0));
        workspace.Undo.MessageSent += (_, e) => messages.Add(e.Message);
        workspace.Undo.Push(new PlainInstance
        {
            UndoAction = () => acted = true,
            RedoInstance = () => throw new InvalidOperationException("The state could not be read.")
        });

        workspace.Undo.Undo();

        Assert.IsFalse(acted, "Nothing changed.");
        Assert.AreEqual(1, messages.Count);
        StringAssert.Contains(messages[0], "The state could not be read.");
        StringAssert.Contains(messages[0], "removed");
        Assert.AreEqual(1, workspace.Undo.Bridge.History.UndoDescriptions.Count, "The step that cannot be played is gone, and not in the way of the older one.");

        workspace.Undo.Undo();

        Assert.AreEqual(0, older.Value, "The older step can still be undone.");
        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void AValidityCheckThatThrowsRemovesTheStepAndKeepsTheOlderOnes()
    {
        using var workspace = Workspace.Create();
        var older = new Cell();
        var messages = new List<string>();
        bool acted = false;

        older.Set(1);
        workspace.Undo.Push(older.Instance(0));
        workspace.Undo.Push(new PlainInstance
        {
            Valid = () => throw new InvalidOperationException("The room is gone."),
            UndoAction = () => acted = true
        });
        workspace.Undo.MessageSent += (_, e) => messages.Add(e.Message);

        workspace.Undo.Undo();

        Assert.IsFalse(acted);
        Assert.AreEqual(1, messages.Count);
        StringAssert.Contains(messages[0], "The room is gone.");
        Assert.AreEqual(1, workspace.Undo.Bridge.History.UndoDescriptions.Count, "No barrier: the older step is still there.");

        workspace.Undo.Undo();

        Assert.AreEqual(0, older.Value);
    }

    [TestMethod]
    public void ARedoThatLosesAWayBackEndsTheUndoListAsTheLegacyManagerDid()
    {
        // The redo of the run builds an undo step for the first step but not for the second, so the next undo would take back half of the command. The legacy manager cleared the undo stack.
        using var workspace = Workspace.Create();
        var older = new Cell();
        int first = 0;
        int second = 0;

        older.Set(1);
        workspace.Undo.Push(older.Instance(0));

        using (workspace.Undo.Bridge.BeginRun("Run"))
        {
            first = 1;
            second = 1;
            workspace.Undo.Push(new PlainInstance { UndoAction = () => first = 0, RedoInstance = () => new PlainInstance { UndoAction = () => first = 1, RedoInstance = () => new PlainInstance { UndoAction = () => first = 0 } } });
            workspace.Undo.Push(new PlainInstance { UndoAction = () => second = 0, RedoInstance = () => new PlainInstance { UndoAction = () => second = 1 } });
        }

        workspace.Undo.Undo();
        workspace.Undo.Redo();

        Assert.AreEqual(1, first);
        Assert.AreEqual(1, second, "The redo ran in full.");
        Assert.IsFalse(workspace.Undo.UndoPossible, "The undo list ended: neither the half step nor the older step is left.");
        Assert.AreEqual(1, older.Value);
    }

    [TestMethod]
    public void AChangeThatBeganInAnEarlierRunIsAStepOfItsOwnInTheNextRun()
    {
        // The production path: a background change begins inside the command that starts it, the command ends, and the push arrives while another command is open.
        using var workspace = Workspace.Create();
        var bridge = workspace.Undo.Bridge;
        var inSecond = new Cell();
        var late = new Cell();
        LegacyRunMark mark;

        using (bridge.BeginRun("First"))
            mark = bridge.CaptureRun();

        using (bridge.BeginRun("Second"))
        {
            inSecond.Set(1);
            workspace.Undo.Push(inSecond.Instance(0));
            bridge.Push([late.Instance(0)], mark);
        }

        CollectionAssert.AreEqual(new[] { "Second", "Edit" }, bridge.History.UndoDescriptions.ToArray());
    }

    [TestMethod]
    public void AFailureAfterAChangeEndsTheHistory_TheExceptionGoesOn_AndTheUserIsTold()
    {
        using var workspace = Workspace.Create();
        var cell = new Cell();
        var warnings = new List<string>();
        int stackEvents = 0;

        using (workspace.Undo.Bridge.BeginRun("Run"))
        {
            // The older step is played second: its redo instance is built after the newer step changed the level.
            workspace.Undo.Push(new PlainInstance
            {
                UndoAction = () => { },
                RedoInstance = () => throw new InvalidOperationException("The older step failed.")
            });
            cell.Set(1);
            workspace.Undo.Push(cell.Instance(0));
        }

        workspace.Undo.Push(cell.Instance(0));
        workspace.Hear(eventObject =>
        {
            if (eventObject is NotificationPostedMessage { Type: PopupType.Warning } message)
                warnings.Add(message.Text);
            else if (eventObject is UndoStackChangedMessage)
                stackEvents++;
        });

        workspace.Undo.Undo();
        stackEvents = 0;

        var exception = Assert.ThrowsException<InvalidOperationException>(() => workspace.Undo.Undo());

        Assert.AreEqual("The older step failed.", exception.Message);
        Assert.AreEqual(1, stackEvents, "One event for the end of the history.");
        Assert.IsFalse(workspace.Undo.UndoPossible);
        Assert.IsFalse(workspace.Undo.RedoPossible);
        Assert.AreEqual(1, warnings.Count);
        StringAssert.Contains(warnings[0], "history was cleared");
        StringAssert.Contains(warnings[0], "The older step failed.");
    }

    [TestMethod]
    public void AnUndoThatIsRequestedWhileAStepPlaysIsRefusedAndChangesNothing()
    {
        // An undo action that pumps messages could deliver a second undo while the first step plays. The play refuses it: the history and the level stay as the first step leaves them.
        using var workspace = Workspace.Create();
        var older = new Cell();
        var newer = new Cell();
        var warnings = new List<string>();

        workspace.Hear(eventObject =>
        {
            if (eventObject is NotificationPostedMessage { Type: PopupType.Warning } message)
                warnings.Add(message.Text);
        });

        older.Set(1);
        workspace.Undo.Push(older.Instance(0));
        newer.Set(1);
        workspace.Undo.Push(newer.Instance(0, onUndo: () => workspace.Undo.Undo()));

        workspace.Undo.Undo();

        Assert.AreEqual(0, newer.Value, "The step that played did its change.");
        Assert.AreEqual(1, older.Value, "The older step was not undone underneath the play.");
        CollectionAssert.AreEqual(new[] { "Undo and redo are unavailable while a command is running." }, warnings);
        Assert.AreEqual(1, workspace.Undo.Bridge.History.UndoDescriptions.Count, "The older step is still the one to undo.");
        Assert.IsTrue(workspace.Undo.RedoPossible);

        workspace.Undo.Undo();

        Assert.AreEqual(0, older.Value, "The older step plays when it is asked for after the play.");
    }

    [TestMethod]
    public void ARedoThatLosesAWayBackKeepsTheRedoListOfTheNewerSteps()
    {
        // The undo list ends (legacy: the counter stack was cleared), but the steps that were undone before it are still to be redone.
        using var workspace = Workspace.Create();
        var older = new Cell();
        var newer = new Cell();
        int first = 0;
        int second = 0;

        older.Set(1);
        workspace.Undo.Push(older.Instance(0));

        using (workspace.Undo.Bridge.BeginRun("Run"))
        {
            first = 1;
            second = 1;
            workspace.Undo.Push(new PlainInstance { UndoAction = () => first = 0, RedoInstance = () => new PlainInstance { UndoAction = () => first = 1, RedoInstance = () => new PlainInstance { UndoAction = () => first = 0 } } });
            workspace.Undo.Push(new PlainInstance { UndoAction = () => second = 0, RedoInstance = () => new PlainInstance { UndoAction = () => second = 1 } });
        }

        newer.Set(1);
        workspace.Undo.Push(newer.Instance(0));

        // The newest step is undone first, so it waits under the run in the redo list.
        workspace.Undo.Undo();
        workspace.Undo.Undo();

        Assert.AreEqual(0, newer.Value);
        Assert.AreEqual(0, first);

        workspace.Undo.Redo();

        Assert.AreEqual(1, first);
        Assert.AreEqual(1, second);
        Assert.IsFalse(workspace.Undo.UndoPossible, "The undo list ended: neither the half step nor the older step is left.");
        Assert.AreEqual(0, workspace.Undo.Bridge.History.UndoDescriptions.Count);
        Assert.IsTrue(workspace.Undo.RedoPossible, "The step that was undone before the run is still in the redo list.");

        workspace.Undo.Redo();

        Assert.AreEqual(1, newer.Value, "The kept redo list plays.");
        Assert.IsFalse(workspace.Undo.RedoPossible);
    }

    [TestMethod]
    public void UndoAndRedoAreRefusedWhileARunIsOpen_AndWorkAfterIt()
    {
        using var workspace = Workspace.Create();
        var cell = new Cell();
        var warnings = new List<string>();

        workspace.Hear(eventObject =>
        {
            if (eventObject is NotificationPostedMessage { Type: PopupType.Warning } message)
                warnings.Add(message.Text);
        });

        cell.Set(1);
        workspace.Undo.Push(cell.Instance(0));

        using (workspace.Undo.Bridge.BeginRun("Dialog"))
        {
            cell.Set(2);
            workspace.Undo.Push(cell.Instance(1));
            workspace.Undo.Undo();
            workspace.Undo.Redo();

            Assert.AreEqual(2, cell.Value, "Nothing was undone underneath the change of the run.");
            CollectionAssert.AreEqual(new[] { "Undo and redo are unavailable while a command is running.", "Undo and redo are unavailable while a command is running." }, warnings);
        }

        Assert.AreEqual(2, workspace.Undo.Bridge.History.UndoDescriptions.Count);

        workspace.Undo.Undo();

        Assert.AreEqual(1, cell.Value);
    }

    [TestMethod]
    public void AChangeThatBeganOutsideTheOpenRunIsAStepOfItsOwn_AndOneThatBeganInsideJoinsIt()
    {
        using var workspace = Workspace.Create();
        var bridge = workspace.Undo.Bridge;
        var inRun = new Cell();
        var late = new Cell();
        var early = new Cell();
        LegacyRunMark beganOutside = bridge.CaptureRun();

        using (bridge.BeginRun("Command"))
        {
            LegacyRunMark beganInside = bridge.CaptureRun();

            inRun.Set(1);
            workspace.Undo.Push(inRun.Instance(0));
            bridge.Push([late.Instance(0)], beganOutside);
            bridge.Push([early.Instance(0)], beganInside);
        }

        CollectionAssert.AreEqual(new[] { "Command", "Edit" }, bridge.History.UndoDescriptions.ToArray(), "Newest first: the command is one step, and the change of no run was recorded when it came.");
    }

    [TestMethod]
    public void TheContributorStopsListeningWhenItIsDisposed()
    {
        using var workspace = Workspace.Create();
        var services = new ServiceCollection();

        services.AddSingleton<Func<IWindowOwner?>>(static () => null);
        services.AddStateOf(workspace);
        services.AddTombEditor();

        var provider = services.BuildServiceProvider();
        var host = provider.GetRequiredService<CommandHost>();

        Assert.IsFalse(host.CanRun("edit.undo"));

        var field = typeof(LegacyUndoBridge).GetField(nameof(LegacyUndoBridge.StackChanged), BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("The event field was not found.");
        int Listeners() => ((Delegate?)field.GetValue(workspace.Undo.Bridge))?.GetInvocationList().Length ?? 0;

        Assert.AreEqual(1, Listeners());

        provider.Dispose();

        Assert.AreEqual(0, Listeners());
    }

    private static int CountUndoSteps(Workspace workspace)
    {
        int steps = 0;

        while (workspace.Undo.UndoPossible && steps < 1000)
        {
            workspace.Undo.Undo();
            steps++;
        }

        return steps;
    }
}
