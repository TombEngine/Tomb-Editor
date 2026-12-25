using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Localization;
using System.Reflection;
using TombEditor.Composition;
using TombEditor.Rooms;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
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
        using var editor = UndoTestSupport.CreateEditor();
        var bridge = editor.UndoManager.Bridge;

        editor.Service<RoomNames>().Rename(editor.SelectedRoom, "Entrance");
        editor.Service<RoomNames>().Rename(editor.SelectedRoom, "Hall");

        CollectionAssert.AreEqual(new[] { "Change room properties", "Change room properties" }, bridge.History.UndoDescriptions.ToArray());
        Assert.AreEqual(2, CountUndoSteps(editor));
    }

    [TestMethod]
    public void ARunMakesOneStepOfAllItsPushes_AndUndoesTheNewestFirst()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var cell = new Cell();

        using (editor.UndoManager.Bridge.BeginRun("Do two things..."))
        {
            cell.Set(1);
            editor.UndoManager.Push(cell.Instance(0));
            cell.Set(2);
            editor.UndoManager.Push(cell.Instance(1));
        }

        Assert.AreEqual("Do two things", editor.UndoManager.Bridge.NextUndoDescription);

        editor.UndoManager.Undo();

        Assert.AreEqual(0, cell.Value);
        CollectionAssert.AreEqual(new[] { "value 2 -> 1", "value 1 -> 0" }, cell.Log);
        Assert.IsFalse(editor.UndoManager.UndoPossible, "The run was one step.");
        Assert.IsTrue(editor.UndoManager.RedoPossible);

        cell.Log.Clear();
        editor.UndoManager.Redo();

        Assert.AreEqual(2, cell.Value);
        CollectionAssert.AreEqual(new[] { "value 0 -> 1", "value 1 -> 2" }, cell.Log, "A redo plays the pushes in the order they were made.");

        cell.Log.Clear();
        editor.UndoManager.Undo();

        Assert.AreEqual(0, cell.Value);
        CollectionAssert.AreEqual(new[] { "value 2 -> 1", "value 1 -> 0" }, cell.Log);
    }

    [TestMethod]
    public void TheStepsOfARunPlayLikeTheStepsOfTheLegacyManager()
    {
        // The same pushes outside a run are two steps, and one undo of each in turn leaves the same log as one undo of the run.
        using var editor = UndoTestSupport.CreateEditor();
        var separate = new Cell();
        var grouped = new Cell();

        separate.Set(1);
        editor.UndoManager.Push(separate.Instance(0));
        separate.Set(2);
        editor.UndoManager.Push(separate.Instance(1));
        editor.UndoManager.Undo();
        editor.UndoManager.Undo();

        using (editor.UndoManager.Bridge.BeginRun("Run"))
        {
            grouped.Set(1);
            editor.UndoManager.Push(grouped.Instance(0));
            grouped.Set(2);
            editor.UndoManager.Push(grouped.Instance(1));
        }

        editor.UndoManager.Undo();

        CollectionAssert.AreEqual(separate.Log, grouped.Log);
        Assert.AreEqual(separate.Value, grouped.Value);
    }

    [TestMethod]
    public void ARunThatPushesNothingMakesNoStep_AndANestedRunJoinsTheOpenOne()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var bridge = editor.UndoManager.Bridge;
        var cell = new Cell();

        using (bridge.BeginRun("Nothing"))
        {
        }

        Assert.IsFalse(editor.UndoManager.UndoPossible);

        using (bridge.BeginRun("Outer"))
        {
            Assert.IsNull(bridge.BeginRun("Inner"), "A run that begins inside a run joins it.");

            cell.Set(1);
            editor.UndoManager.Push(cell.Instance(0));
        }

        Assert.AreEqual("Outer", bridge.NextUndoDescription);
        Assert.AreEqual(1, CountUndoSteps(editor));
    }

    [TestMethod]
    public void APushOfAnotherThreadDuringARunIsAStepOfItsOwn()
    {
        // The bridge belongs to the UI thread; this is the defense for a push that comes from another one anyway, not a supported use.
        using var editor = UndoTestSupport.CreateEditor();
        var cell = new Cell();
        var other = new Cell();

        using (editor.UndoManager.Bridge.BeginRun("Run"))
        {
            cell.Set(1);
            editor.UndoManager.Push(cell.Instance(0));
            Task.Run(() => editor.UndoManager.Push(other.Instance(0))).GetAwaiter().GetResult();
        }

        Assert.AreEqual(2, editor.UndoManager.Bridge.History.UndoDescriptions.Count);
    }

    [TestMethod]
    public void TheRedoStepIsBuiltBeforeTheUndoRuns_SoARedoPutsTheStateBack()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var cell = new Cell();

        cell.Set(5);
        editor.UndoManager.Push(cell.Instance(0));

        editor.UndoManager.Undo();
        Assert.AreEqual(0, cell.Value);

        editor.UndoManager.Redo();
        Assert.AreEqual(5, cell.Value);
    }

    [TestMethod]
    public void AStepThatTheLevelNoLongerFitsIsDroppedWithTheMessage_AndTheRedoListStays()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var first = new Cell();
        var second = new Cell();
        var messages = new List<string>();

        editor.UndoManager.MessageSent += (_, e) => messages.Add(e.Message);

        first.Set(1);
        editor.UndoManager.Push(first.Instance(0));
        second.Set(1);
        editor.UndoManager.Push(second.Instance(0));
        editor.UndoManager.Undo();

        Assert.IsTrue(editor.UndoManager.RedoPossible);

        first.Valid = false;
        editor.UndoManager.Undo();

        Assert.AreEqual(1, first.Value, "The step that does not fit changed nothing.");
        CollectionAssert.AreEqual(new[] { "Level state changed. Undo action ignored." }, messages);
        Assert.IsFalse(editor.UndoManager.UndoPossible, "The step is dropped, not kept.");
        Assert.IsTrue(editor.UndoManager.RedoPossible, "The redo list is not touched by a step that does not run.");
    }

    [TestMethod]
    public void AnOlderStepOfARunThatNoLongerFitsEndsThePlay_AndTheNewerStepsStayRedoable()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var cell = new Cell();
        var other = new Cell();
        var messages = new List<string>();

        editor.UndoManager.MessageSent += (_, e) => messages.Add(e.Message);

        using (editor.UndoManager.Bridge.BeginRun("Run"))
        {
            cell.Set(1);
            editor.UndoManager.Push(cell.Instance(0));
            other.Set(1);
            editor.UndoManager.Push(other.Instance(0));
        }

        cell.Valid = false;
        editor.UndoManager.Undo();

        Assert.AreEqual(0, other.Value, "The newest step ran.");
        Assert.AreEqual(1, cell.Value, "The older step did not fit and did not run.");
        Assert.AreEqual(1, messages.Count);
        StringAssert.Contains(messages[0], "ignored");

        cell.Valid = true;
        editor.UndoManager.Redo();

        Assert.AreEqual(1, other.Value);
        Assert.AreEqual(1, cell.Value, "The step that was dropped is not redone.");
    }

    [TestMethod]
    public void AStepThatHasNoWayBackEndsTheRedoListWhenItIsUndone_AndShowsAsIrreversible()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var irreversible = new Cell();
        var reversible = new Cell();

        irreversible.Set(1);
        editor.UndoManager.Push(irreversible.Instance(0, reversibleStep: false));
        reversible.Set(1);
        editor.UndoManager.Push(reversible.Instance(0));

        Assert.IsTrue(editor.UndoManager.UndoReversible);

        editor.UndoManager.Undo();

        Assert.IsTrue(editor.UndoManager.RedoPossible);
        Assert.IsTrue(editor.UndoManager.RedoReversible);
        Assert.IsFalse(editor.UndoManager.UndoReversible, "The next undo has no way back.");

        editor.UndoManager.Undo();

        Assert.AreEqual(0, irreversible.Value);
        Assert.IsFalse(editor.UndoManager.RedoPossible, "Undoing a step with no way back ends the redo list, as it did before.");
        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void ABlockKeepsTheStepsAndTheUserIsToldWhy()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var cell = new Cell();
        var warnings = new List<string>();

        editor.EditorEventRaised += eventObject =>
        {
            if (eventObject is Editor.MessageEvent { Type: PopupType.Warning } message)
                warnings.Add(message.Message);
        };

        cell.Set(1);
        editor.UndoManager.Push(cell.Instance(0));

        using (editor.UndoManager.BlockUndo("Close the editor first."))
        {
            Assert.IsFalse(editor.UndoManager.UndoPossible);

            editor.UndoManager.Undo();
            editor.UndoManager.Redo();

            Assert.AreEqual(1, cell.Value);
            CollectionAssert.AreEqual(new[] { "Close the editor first.", "Close the editor first." }, warnings);
        }

        Assert.IsTrue(editor.UndoManager.UndoPossible, "The step was kept.");

        editor.UndoManager.Undo();

        Assert.AreEqual(0, cell.Value);
    }

    [TestMethod]
    public void AGrownDepthKeepsTheUndoStepsAndDropsTheRedoList_AndTheStepsStillPlay()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var cell = new Cell();

        editor.UndoManager.Resize(5);

        for (int i = 1; i <= 4; i++)
        {
            cell.Set(i);
            editor.UndoManager.Push(cell.Instance(i - 1));
        }

        editor.UndoManager.Undo();

        Assert.IsTrue(editor.UndoManager.RedoPossible);

        editor.UndoManager.Resize(10);

        Assert.IsFalse(editor.UndoManager.RedoPossible, "The redo entries do not move to the new history.");
        Assert.AreEqual(3, CountUndoSteps(editor));
        Assert.AreEqual(0, cell.Value, "Counting the steps undid them.");
    }

    [TestMethod]
    public void AMovedStepUndoesAndRedoesInTheNewHistory()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var cell = new Cell();

        cell.Set(1);
        editor.UndoManager.Push(cell.Instance(0));
        editor.UndoManager.Resize(7);

        Assert.IsTrue(editor.UndoManager.UndoPossible);

        editor.UndoManager.Undo();

        Assert.AreEqual(0, cell.Value);

        editor.UndoManager.Redo();

        Assert.AreEqual(1, cell.Value);
        Assert.IsTrue(editor.UndoManager.UndoReversible);
        Assert.AreSame(editor.UndoManager.Bridge.History, editor.UndoManager.Bridge.Tracker.ActiveHistory);
    }

    [TestMethod]
    public void AShrunkDepthKeepsTheNewestSteps()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var cell = new Cell();

        editor.UndoManager.Resize(6);

        for (int i = 1; i <= 5; i++)
        {
            cell.Set(i);
            editor.UndoManager.Push(cell.Instance(i - 1));
        }

        editor.UndoManager.Resize(2);

        Assert.AreEqual(2, CountUndoSteps(editor));
        Assert.AreEqual(3, cell.Value, "The two newest steps were undone, down to the state of the third.");
    }

    [TestMethod]
    public void TheDepthLimitsTheHistory_AndTheOldestStepGoes()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var cell = new Cell();

        editor.UndoManager.Resize(3);

        for (int i = 1; i <= 5; i++)
        {
            cell.Set(i);
            editor.UndoManager.Push(cell.Instance(i - 1));
        }

        Assert.AreEqual(3, CountUndoSteps(editor));
        Assert.AreEqual(2, cell.Value);
    }

    [TestMethod]
    public void TheSameDepthDoesNothing_AndEveryOperationRaisesTheEventOnce()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var cell = new Cell();
        int raised = 0;

        editor.EditorEventRaised += eventObject =>
        {
            if (eventObject is Editor.UndoStackChangedEvent)
                raised++;
        };

        int Count(Action action)
        {
            raised = 0;
            action();
            return raised;
        }

        int depth = editor.Settings.Get(GeneralSettings.UndoDepth);

        Assert.AreEqual(0, Count(() => editor.UndoManager.Resize(depth)), "The depth did not change.");

        cell.Set(1);

        Assert.AreEqual(1, Count(() => editor.UndoManager.Push(cell.Instance(0))), "One push, one event.");
        Assert.AreEqual(1, Count(() => editor.UndoManager.Undo()));
        Assert.AreEqual(1, Count(() => editor.UndoManager.Redo()));
        Assert.AreEqual(1, Count(() => editor.UndoManager.Resize(depth + 3)));
        Assert.AreEqual(1, Count(() => editor.UndoManager.ClearAll()));
        Assert.AreEqual(0, Count(() => editor.UndoManager.Undo()), "Nothing to undo, nothing to tell.");

        Assert.AreEqual(1, Count(() =>
        {
            using (editor.UndoManager.Bridge.BeginRun("Run"))
            {
                editor.UndoManager.Push(cell.Instance(1));
                editor.UndoManager.Push(cell.Instance(1));
            }
        }), "A run raises the event when its step is recorded.");
    }

    [TestMethod]
    public void APushWhileAStepPlaysIsNotRecorded_AndTheRedoListSurvives()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var cell = new Cell();
        var stray = new Cell();

        cell.Set(1);
        editor.UndoManager.Push(cell.Instance(0, onUndo: () => editor.UndoManager.Push(stray.Instance(0))));
        editor.UndoManager.Undo();

        Assert.AreEqual(1, editor.UndoManager.Bridge.RejectedPushCount);
        Assert.IsTrue(editor.UndoManager.RedoPossible, "The push did not end the redo list that the undo built.");
        Assert.IsFalse(editor.UndoManager.UndoPossible);

        editor.UndoManager.Redo();

        Assert.AreEqual(1, cell.Value);
    }

    [TestMethod]
    public void AClearForgetsEverythingIncludingWhatARunCollected()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var cell = new Cell();

        cell.Set(1);
        editor.UndoManager.Push(cell.Instance(0));
        editor.UndoManager.Undo();

        using (editor.UndoManager.Bridge.BeginRun("Run"))
        {
            editor.UndoManager.Push(cell.Instance(0));
            editor.UndoManager.ClearAll();
        }

        Assert.IsFalse(editor.UndoManager.UndoPossible);
        Assert.IsFalse(editor.UndoManager.RedoPossible);
        Assert.IsFalse(editor.UndoManager.UndoReversible);
    }

    [TestMethod]
    public void ANewLevelClearsTheHistory()
    {
        using var editor = UndoTestSupport.CreateEditor();

        editor.Service<RoomNames>().Rename(editor.SelectedRoom, "Entrance");

        Assert.IsTrue(editor.UndoManager.UndoPossible);

        editor.Level = TombLib.LevelData.Level.CreateSimpleLevel(TombLib.LevelData.TRVersion.Game.TombEngine);

        Assert.IsFalse(editor.UndoManager.UndoPossible);
        Assert.IsFalse(editor.UndoManager.RedoPossible);
    }

    [TestMethod]
    public void UndoNeverClearsTheUnsavedMark_NotEvenBackAtTheStateOfTheFile()
    {
        // The mark follows the events of the editor and nothing else: an undo that puts the level back as it was saved still leaves the mark set, as before the bridge.
        using var editor = UndoTestSupport.CreateEditor();
        var cell = new Cell();

        editor.HasUnsavedChanges = false;
        cell.Set(1);
        editor.UndoManager.Push(cell.Instance(0));
        editor.HasUnsavedChanges = true;

        editor.UndoManager.Undo();

        Assert.IsTrue(editor.HasUnsavedChanges, "A level that was changed after the save stays marked when the undo puts it back.");

        editor.UndoManager.Redo();
        editor.UndoManager.Undo();
        editor.UndoManager.Resize(editor.Settings.Get(GeneralSettings.UndoDepth) + 1);
        editor.UndoManager.ClearAll();

        Assert.IsTrue(editor.HasUnsavedChanges, "Neither a new depth nor a clear of the history clears the mark.");
    }

    [TestMethod]
    public void ARefusedUndoLeavesTheUnsavedMarkAlone()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var cell = new Cell();

        cell.Set(1);
        editor.UndoManager.Push(cell.Instance(0));
        editor.HasUnsavedChanges = true;
        cell.Valid = false;

        editor.UndoManager.Undo();

        Assert.IsTrue(editor.HasUnsavedChanges);

        editor.HasUnsavedChanges = false;
        cell.Set(2);
        editor.UndoManager.Push(cell.Instance(1));

        using (editor.UndoManager.BlockUndo("Blocked."))
            editor.UndoManager.Undo();

        Assert.IsFalse(editor.HasUnsavedChanges, "A refusal changes nothing, so it does not set the mark either.");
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
        using var editor = UndoTestSupport.CreateEditor();
        var irreversible = new Cell();
        var reversible = new Cell();
        var newer = new Cell();

        using (editor.UndoManager.Bridge.BeginRun("Add a room and change it"))
        {
            irreversible.Set(1);
            editor.UndoManager.Push(irreversible.Instance(0, reversibleStep: false));
            reversible.Set(1);
            editor.UndoManager.Push(reversible.Instance(0));
        }

        newer.Set(1);
        editor.UndoManager.Push(newer.Instance(0));
        editor.UndoManager.Undo();

        Assert.IsTrue(editor.UndoManager.RedoPossible);
        Assert.IsFalse(editor.UndoManager.UndoReversible, "The icon shows the rule before the undo: one step of the run has no way back.");

        editor.UndoManager.Undo();

        Assert.AreEqual(0, irreversible.Value);
        Assert.AreEqual(0, reversible.Value);
        Assert.IsFalse(editor.UndoManager.RedoPossible, "The step with no way back ended the redo list, as it did when the steps were separate.");
        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void ARunThatCanGoBackKeepsTheRedoListThatItBuilt()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var cell = new Cell();
        var newer = new Cell();

        using (editor.UndoManager.Bridge.BeginRun("Run"))
        {
            cell.Set(1);
            editor.UndoManager.Push(cell.Instance(0));
            cell.Set(2);
            editor.UndoManager.Push(cell.Instance(1));
        }

        newer.Set(1);
        editor.UndoManager.Push(newer.Instance(0));
        editor.UndoManager.Undo();
        editor.UndoManager.Undo();

        Assert.IsTrue(editor.UndoManager.RedoPossible);
        Assert.IsTrue(editor.UndoManager.RedoReversible);

        editor.UndoManager.Redo();
        editor.UndoManager.Redo();

        Assert.AreEqual(2, cell.Value);
        Assert.AreEqual(1, newer.Value);
    }

    [TestMethod]
    public void ARedoWhoseInstancesHaveNoWayBackLeavesNothingToUndoAndNoFailure()
    {
        using var editor = UndoTestSupport.CreateEditor();
        int value = 1;

        editor.UndoManager.Push(new PlainInstance
        {
            UndoAction = () => value = 0,
            RedoInstance = () => new PlainInstance { UndoAction = () => value = 1 }
        });

        editor.UndoManager.Undo();

        Assert.IsTrue(editor.UndoManager.RedoPossible);
        Assert.IsFalse(editor.UndoManager.RedoReversible, "The redo of this step has no way back, so the redo list says so.");

        editor.UndoManager.Redo();

        Assert.AreEqual(1, value);
        Assert.IsFalse(editor.UndoManager.UndoPossible, "The redo built no way back, so the undo list ended (as the legacy manager did).");

        editor.UndoManager.Undo();

        Assert.AreEqual(1, value, "There is nothing to undo, and nothing fails.");
    }

    [TestMethod]
    public void AFailureBeforeAnyChangeRemovesTheStepAndKeepsTheOlderOnes()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var older = new Cell();
        var messages = new List<string>();
        bool acted = false;

        older.Set(1);
        editor.UndoManager.Push(older.Instance(0));
        editor.UndoManager.MessageSent += (_, e) => messages.Add(e.Message);
        editor.UndoManager.Push(new PlainInstance
        {
            UndoAction = () => acted = true,
            RedoInstance = () => throw new InvalidOperationException("The state could not be read.")
        });

        editor.UndoManager.Undo();

        Assert.IsFalse(acted, "Nothing changed.");
        Assert.AreEqual(1, messages.Count);
        StringAssert.Contains(messages[0], "The state could not be read.");
        StringAssert.Contains(messages[0], "removed");
        Assert.AreEqual(1, editor.UndoManager.Bridge.History.UndoDescriptions.Count, "The step that cannot be played is gone, and not in the way of the older one.");

        editor.UndoManager.Undo();

        Assert.AreEqual(0, older.Value, "The older step can still be undone.");
        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void AValidityCheckThatThrowsRemovesTheStepAndKeepsTheOlderOnes()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var older = new Cell();
        var messages = new List<string>();
        bool acted = false;

        older.Set(1);
        editor.UndoManager.Push(older.Instance(0));
        editor.UndoManager.Push(new PlainInstance
        {
            Valid = () => throw new InvalidOperationException("The room is gone."),
            UndoAction = () => acted = true
        });
        editor.UndoManager.MessageSent += (_, e) => messages.Add(e.Message);

        editor.UndoManager.Undo();

        Assert.IsFalse(acted);
        Assert.AreEqual(1, messages.Count);
        StringAssert.Contains(messages[0], "The room is gone.");
        Assert.AreEqual(1, editor.UndoManager.Bridge.History.UndoDescriptions.Count, "No barrier: the older step is still there.");

        editor.UndoManager.Undo();

        Assert.AreEqual(0, older.Value);
    }

    [TestMethod]
    public void ARedoThatLosesAWayBackEndsTheUndoListAsTheLegacyManagerDid()
    {
        // The redo of the run builds an undo step for the first step but not for the second, so the next undo would take back half of the command. The legacy manager cleared the undo stack.
        using var editor = UndoTestSupport.CreateEditor();
        var older = new Cell();
        int first = 0;
        int second = 0;

        older.Set(1);
        editor.UndoManager.Push(older.Instance(0));

        using (editor.UndoManager.Bridge.BeginRun("Run"))
        {
            first = 1;
            second = 1;
            editor.UndoManager.Push(new PlainInstance { UndoAction = () => first = 0, RedoInstance = () => new PlainInstance { UndoAction = () => first = 1, RedoInstance = () => new PlainInstance { UndoAction = () => first = 0 } } });
            editor.UndoManager.Push(new PlainInstance { UndoAction = () => second = 0, RedoInstance = () => new PlainInstance { UndoAction = () => second = 1 } });
        }

        editor.UndoManager.Undo();
        editor.UndoManager.Redo();

        Assert.AreEqual(1, first);
        Assert.AreEqual(1, second, "The redo ran in full.");
        Assert.IsFalse(editor.UndoManager.UndoPossible, "The undo list ended: neither the half step nor the older step is left.");
        Assert.AreEqual(1, older.Value);
    }

    [TestMethod]
    public void AChangeThatBeganInAnEarlierRunIsAStepOfItsOwnInTheNextRun()
    {
        // The production path: a background change begins inside the command that starts it, the command ends, and the push arrives while another command is open.
        using var editor = UndoTestSupport.CreateEditor();
        var bridge = editor.UndoManager.Bridge;
        var inSecond = new Cell();
        var late = new Cell();
        LegacyRunMark mark;

        using (bridge.BeginRun("First"))
            mark = bridge.CaptureRun();

        using (bridge.BeginRun("Second"))
        {
            inSecond.Set(1);
            editor.UndoManager.Push(inSecond.Instance(0));
            bridge.Push([late.Instance(0)], mark);
        }

        CollectionAssert.AreEqual(new[] { "Second", "Edit" }, bridge.History.UndoDescriptions.ToArray());
    }

    [TestMethod]
    public void AFailureAfterAChangeEndsTheHistory_TheExceptionGoesOn_AndTheUserIsTold()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var cell = new Cell();
        var warnings = new List<string>();
        int stackEvents = 0;

        using (editor.UndoManager.Bridge.BeginRun("Run"))
        {
            // The older step is played second: its redo instance is built after the newer step changed the level.
            editor.UndoManager.Push(new PlainInstance
            {
                UndoAction = () => { },
                RedoInstance = () => throw new InvalidOperationException("The older step failed.")
            });
            cell.Set(1);
            editor.UndoManager.Push(cell.Instance(0));
        }

        editor.UndoManager.Push(cell.Instance(0));
        editor.EditorEventRaised += eventObject =>
        {
            if (eventObject is Editor.MessageEvent { Type: PopupType.Warning } message)
                warnings.Add(message.Message);
            else if (eventObject is Editor.UndoStackChangedEvent)
                stackEvents++;
        };

        editor.UndoManager.Undo();
        stackEvents = 0;

        var exception = Assert.ThrowsException<InvalidOperationException>(() => editor.UndoManager.Undo());

        Assert.AreEqual("The older step failed.", exception.Message);
        Assert.AreEqual(1, stackEvents, "One event for the end of the history.");
        Assert.IsFalse(editor.UndoManager.UndoPossible);
        Assert.IsFalse(editor.UndoManager.RedoPossible);
        Assert.AreEqual(1, warnings.Count);
        StringAssert.Contains(warnings[0], "history was cleared");
        StringAssert.Contains(warnings[0], "The older step failed.");
    }

    [TestMethod]
    public void AnUndoThatIsRequestedWhileAStepPlaysIsRefusedAndChangesNothing()
    {
        // An undo action that pumps messages could deliver a second undo while the first step plays. The play refuses it: the history and the level stay as the first step leaves them.
        using var editor = UndoTestSupport.CreateEditor();
        var older = new Cell();
        var newer = new Cell();
        var warnings = new List<string>();

        editor.EditorEventRaised += eventObject =>
        {
            if (eventObject is Editor.MessageEvent { Type: PopupType.Warning } message)
                warnings.Add(message.Message);
        };

        older.Set(1);
        editor.UndoManager.Push(older.Instance(0));
        newer.Set(1);
        editor.UndoManager.Push(newer.Instance(0, onUndo: () => editor.UndoManager.Undo()));

        editor.UndoManager.Undo();

        Assert.AreEqual(0, newer.Value, "The step that played did its change.");
        Assert.AreEqual(1, older.Value, "The older step was not undone underneath the play.");
        CollectionAssert.AreEqual(new[] { "Undo and redo are unavailable while a command is running." }, warnings);
        Assert.AreEqual(1, editor.UndoManager.Bridge.History.UndoDescriptions.Count, "The older step is still the one to undo.");
        Assert.IsTrue(editor.UndoManager.RedoPossible);

        editor.UndoManager.Undo();

        Assert.AreEqual(0, older.Value, "The older step plays when it is asked for after the play.");
    }

    [TestMethod]
    public void ARedoThatLosesAWayBackKeepsTheRedoListOfTheNewerSteps()
    {
        // The undo list ends (legacy: the counter stack was cleared), but the steps that were undone before it are still to be redone.
        using var editor = UndoTestSupport.CreateEditor();
        var older = new Cell();
        var newer = new Cell();
        int first = 0;
        int second = 0;

        older.Set(1);
        editor.UndoManager.Push(older.Instance(0));

        using (editor.UndoManager.Bridge.BeginRun("Run"))
        {
            first = 1;
            second = 1;
            editor.UndoManager.Push(new PlainInstance { UndoAction = () => first = 0, RedoInstance = () => new PlainInstance { UndoAction = () => first = 1, RedoInstance = () => new PlainInstance { UndoAction = () => first = 0 } } });
            editor.UndoManager.Push(new PlainInstance { UndoAction = () => second = 0, RedoInstance = () => new PlainInstance { UndoAction = () => second = 1 } });
        }

        newer.Set(1);
        editor.UndoManager.Push(newer.Instance(0));

        // The newest step is undone first, so it waits under the run in the redo list.
        editor.UndoManager.Undo();
        editor.UndoManager.Undo();

        Assert.AreEqual(0, newer.Value);
        Assert.AreEqual(0, first);

        editor.UndoManager.Redo();

        Assert.AreEqual(1, first);
        Assert.AreEqual(1, second);
        Assert.IsFalse(editor.UndoManager.UndoPossible, "The undo list ended: neither the half step nor the older step is left.");
        Assert.AreEqual(0, editor.UndoManager.Bridge.History.UndoDescriptions.Count);
        Assert.IsTrue(editor.UndoManager.RedoPossible, "The step that was undone before the run is still in the redo list.");

        editor.UndoManager.Redo();

        Assert.AreEqual(1, newer.Value, "The kept redo list plays.");
        Assert.IsFalse(editor.UndoManager.RedoPossible);
    }

    [TestMethod]
    public void UndoAndRedoAreRefusedWhileARunIsOpen_AndWorkAfterIt()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var cell = new Cell();
        var warnings = new List<string>();

        editor.EditorEventRaised += eventObject =>
        {
            if (eventObject is Editor.MessageEvent { Type: PopupType.Warning } message)
                warnings.Add(message.Message);
        };

        cell.Set(1);
        editor.UndoManager.Push(cell.Instance(0));

        using (editor.UndoManager.Bridge.BeginRun("Dialog"))
        {
            cell.Set(2);
            editor.UndoManager.Push(cell.Instance(1));
            editor.UndoManager.Undo();
            editor.UndoManager.Redo();

            Assert.AreEqual(2, cell.Value, "Nothing was undone underneath the change of the run.");
            CollectionAssert.AreEqual(new[] { "Undo and redo are unavailable while a command is running.", "Undo and redo are unavailable while a command is running." }, warnings);
        }

        Assert.AreEqual(2, editor.UndoManager.Bridge.History.UndoDescriptions.Count);

        editor.UndoManager.Undo();

        Assert.AreEqual(1, cell.Value);
    }

    [TestMethod]
    public void AChangeThatBeganOutsideTheOpenRunIsAStepOfItsOwn_AndOneThatBeganInsideJoinsIt()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var bridge = editor.UndoManager.Bridge;
        var inRun = new Cell();
        var late = new Cell();
        var early = new Cell();
        LegacyRunMark beganOutside = bridge.CaptureRun();

        using (bridge.BeginRun("Command"))
        {
            LegacyRunMark beganInside = bridge.CaptureRun();

            inRun.Set(1);
            editor.UndoManager.Push(inRun.Instance(0));
            bridge.Push([late.Instance(0)], beganOutside);
            bridge.Push([early.Instance(0)], beganInside);
        }

        CollectionAssert.AreEqual(new[] { "Command", "Edit" }, bridge.History.UndoDescriptions.ToArray(), "Newest first: the command is one step, and the change of no run was recorded when it came.");
    }

    [TestMethod]
    public void TheContributorStopsListeningWhenItIsDisposed()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var services = new ServiceCollection();

        services.AddSingleton<Func<IWindowOwner?>>(static () => null);
        services.AddStateOf(editor);
        services.AddTombEditor(() => editor);

        var provider = services.BuildServiceProvider();
        var host = provider.GetRequiredService<CommandHost>();

        Assert.IsFalse(host.CanRun("edit.undo"));

        var field = typeof(LegacyUndoBridge).GetField(nameof(LegacyUndoBridge.StackChanged), BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("The event field was not found.");
        int Listeners() => ((Delegate?)field.GetValue(editor.UndoManager.Bridge))?.GetInvocationList().Length ?? 0;

        Assert.AreEqual(1, Listeners());

        provider.Dispose();

        Assert.AreEqual(0, Listeners());
    }

    private static int CountUndoSteps(Editor editor)
    {
        int steps = 0;

        while (editor.UndoManager.UndoPossible && steps < 1000)
        {
            editor.UndoManager.Undo();
            steps++;
        }

        return steps;
    }
}
